using Nucleus.Connections;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Rate limited a FishNet <c>NetworkTransform</c>'s unreliable updates <b>per observer</b> by how far
	/// that observer is from the object, so a spectator across the zone stops paying full rate for
	/// something it can barely see while a spectator standing next to it still gets every tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Inert.</b> Nothing bands observers and nothing reads a band: <see cref="GetBanding"/> answers
	/// full rate, not engaged, for everyone. The component keeps its authored table, and the band rules
	/// (<see cref="ResolveBand"/>, <see cref="IntervalForBand"/>), so prefabs keep their data and the rules can be
	/// applied again later. What follows describes the FishNet behaviour.
	/// </para>
	/// <para>
	/// <b>Why per observer and not <c>NetworkTransform.SetInterval</c>.</b> The transform's
	/// own interval is one value for the whole object, changed through a buffered observers RPC, so
	/// the best it could do was follow the <i>nearest</i> observer — useless in a crowd, where
	/// somebody is always close to everything. It also fought the per-observer streaming filter:
	/// with the transform sending every Nth tick and the filter passing every Mth tick per
	/// observer, an observer only heard from the object when both gates coincided, which for
	/// coprime intervals happens once in N×M ticks. This component therefore never touches the
	/// transform's interval (it stays at 1) and instead answers, per observer and per send,
	/// through FishNet's observer send filter hook. Skipping an unreliable update is
	/// indistinguishable from packet loss to the receiver, and reliable sends (the settle after a
	/// stop, a teleport) are never filtered, so every observer still converges on the true pose.
	/// </para>
	/// <para>
	/// <b>Composition with the observer cap.</b> Characters registered with
	/// <see cref="ObserverStreamingRegistry"/> already have a per-observer filter,
	/// <see cref="ObserverStreamingEntry"/>, that rate limits everything beyond a viewer's
	/// full-rate cap. That entry reads this component and applies the <i>larger</i> of the two
	/// intervals, so the two never multiply and never starve anyone. Objects without an entry —
	/// world items, static interactables — install this component as the object's filter directly.
	/// </para>
	/// <para>
	/// <b>Owner.</b> The owner never counts. Its own character is at distance zero from itself and
	/// would have pinned every object at full rate; more to the point a server-authoritative
	/// transform with SendToOwner off does not send to its owner at all
	/// (<c>NetworkBehaviour.ExcludeOwnerFromUnbufferedObserversRpcs</c>, internal to FishNet).
	/// </para>
	/// <para>
	/// <b>Hysteresis.</b> Bands are evaluated on a slow timer and each observer holds its band
	/// until it clears the edge by <see cref="hysteresis"/>, so an observer hovering on a boundary
	/// sees a steady sample spacing rather than one that flips every evaluation. Changing an
	/// observer's interval is free on the wire now (it is a dictionary write, not an RPC), but an
	/// interpolator fed at an abruptly changing rate can hitch, which is what the margin protects.
	/// </para>
	/// </remarks>
	public class NetworkTransformDistanceLod : MonoBehaviour
	{
		/// <summary>
		/// One distance band: everything nearer than <see cref="MaximumDistance"/> and not covered by
		/// a nearer band synchronises every <see cref="Interval"/> ticks.
		/// </summary>
		[System.Serializable]
		public struct Band
		{
			[Tooltip("Observer must be within this distance for this band to apply.")]
			public float MaximumDistance;

			[Tooltip("Ticks between transform sends to an observer in this band. 1 is every tick.")]
			[Range(1, 60)]
			public byte Interval;
		}

		/// <summary>
		/// Bands in ascending distance order. The first whose <see cref="Band.MaximumDistance"/> the
		/// observer is inside wins; beyond the last band, the last band's interval is used.
		/// </summary>
		/// <remarks>
		/// Defaults are deliberately conservative — full rate out to twenty metres, which covers
		/// melee range and most of what a player actually watches, then progressively coarser. Tune
		/// against how your camera frames the world rather than against the byte counts.
		/// </remarks>
		[Header("Level of detail")]
		[Tooltip("Ascending distance bands. An observer inside a band receives that band's interval.")]
		[SerializeField]
		/* NO INTERVAL HERE MAY EXCEED ObserverStreamingPolicy.MaxSendInterval, which mirrors
		 * NetworkTransform's `_interpolation` (2 on every prefab). IntervalForBand clamps to it,
		 * NetworkTransformLodBufferTests pins the prefabs against it, and the policy's own cap
		 * bands obey the same ceiling — they are the SECOND throttle table (applied beyond the
		 * 24th character a viewer sees), and the one the first two retunes of this one missed.
		 *
		 * Why the ceiling, precisely. The client queues received goals, each spanning the tick
		 * difference to the one before it, so a throttled stream does not starve in steady state:
		 * an N-tick goal takes N ticks to play and the next arrives N ticks later. What scales
		 * with N is everything around steady state. The client waits for `_interpolation` goals
		 * before it moves, and again whenever the queue runs dry — up to 2N ticks standing still
		 * at every restart. When goals pile up after jitter it drops to the newest and snaps — a
		 * jump of everything skipped, N times larger. And formerly the first packet after a
		 * reliable settle was played as ONE tick of motion whatever the observer's interval (see
		 * NetworkBehaviour.SendObserversRpc), an N× lurch at every stop-and-go. Those three, at
		 * intervals of 4 and 8, are what the live "NPCs teleporting or rubber banding" reports
		 * were describing.
		 *
		 * History: 20/1, 40/3, 80/6 originally; 40/1, 80/2, 140/4; the far band
		 * capped at 2. Bandwidth in the far field is the visibility budget's job
		 * (ObserverStreamingPolicy.VisibilityBudget), not this table's. intervalScale remains the
		 * crowd lever, under the same ceiling. */
		private Band[] bands =
		{
			new Band { MaximumDistance = 40f, Interval = 1 },
			new Band { MaximumDistance = 80f, Interval = 2 },
			new Band { MaximumDistance = 140f, Interval = 2 },
		};

		/// <summary>
		/// Multiplies whichever band interval is selected. Raise it for dense scenes.
		/// </summary>
		/// <remarks>
		/// Per-observer distance already handles a crowd far better than the old nearest-observer
		/// rule did, but a capital can still have dozens of observers inside the first band of
		/// every object. Raising the scale for that scene trades some smoothness for a
		/// proportional cut across every object in it. Settable at runtime so a zone can raise it
		/// on entry.
		/// </remarks>
		[Tooltip("Multiplier applied to the selected band's interval. Raise for crowded scenes.")]
		[Range(1, 8)]
		[SerializeField]
		private int intervalScale = 1;

		/// <summary>Seconds between band evaluations.</summary>
		/// <remarks>
		/// Deliberately slow. The thing being decided — roughly how far away each observer is —
		/// does not move meaningfully within a few hundred milliseconds, and the evaluation walks
		/// every observer of every object carrying this component.
		/// </remarks>
		[Tooltip("Seconds between evaluations, rounded to whole ticks when the server starts. Low values cost CPU without improving the decision.")]
		[Range(0.1f, 5f)]
		[SerializeField]
		private float evaluateInterval = 0.5f;

		/// <summary>
		/// Fraction a band edge is extended by before an observer is allowed to leave that band.
		/// </summary>
		[Tooltip("Hysteresis on band edges, as a fraction of the edge distance.")]
		[Range(0f, 0.5f)]
		[SerializeField]
		private float hysteresis = 0.15f;

		/// <summary>Multiplier applied to the selected band. See <see cref="intervalScale"/>.</summary>
		public int IntervalScale
		{
			get => intervalScale;
			set => intervalScale = Mathf.Clamp(value, 1, 8);
		}

		/// <summary>The authored seconds between band evaluations. Nothing evaluates bands (see the class remarks).</summary>
		public float EvaluateInterval => evaluateInterval;

		/// <summary>Number of observers currently held below full rate by distance.</summary>
		public int LimitedObserverCount
		{
			get
			{
				int count = 0;
				ObserverLod[] records = lodBySlot;
				for (int i = 0; i < records.Length; i++)
				{
					if (records[i].Stamp != 0u && records[i].Interval > 1)
					{
						count++;
					}
				}
				return count;
			}
		}

		/// <summary>Per-observer state: the band it is currently held in and the interval that maps to.</summary>
		private struct ObserverLod
		{
			/// <summary>
			/// The holder's <see cref="ObserverSlots.Holder.ObserverSlotStamp"/> when this was written; 0 for an empty record. A
			/// record whose stamp is not its slot's current holder's was written for someone else and reads as empty.
			/// </summary>
			public uint Stamp;
			public byte Band;
			public byte Interval;
			/// <summary>Pass number this observer was last seen on; 0 for none, which holds no band.</summary>
			public uint Pass;
			/// <summary>
			/// True while this observer is close enough to attack the object, so its transform is
			/// sent every tick and lag compensation can rewind to a real tick sample.
			/// </summary>
			public bool Engaged;
		}

		/// <summary>
		/// Per-observer records by the observer's slot in <see cref="lodTable"/> (see <see cref="ObserverSlots"/>): a
		/// dictionary keyed by client id cost a lookup and a store per observer per evaluation, and a lookup per send.
		/// </summary>
		private ObserverLod[] lodBySlot = System.Array.Empty<ObserverLod>();

		/// <summary>The slot table <see cref="lodBySlot"/> is indexed by: this object's scene instance's, or null.</summary>
		private ObserverSlots.Table lodTable;

		/// <summary>The pass records are written on: never 0, so a record <see cref="BandObserver"/> wrote holds its band.</summary>
		private uint pass = 1u;

		/* FishNet's server start and stop hooks, the per-tick evaluation list and the evaluation pass over the object's
		 * observers are gone: they existed to feed the send filter, which is gone too (see the class remarks), and would
		 * cost a pass per observed object for answers nothing reads. */

		/// <summary>Empties every record, keeping the array.</summary>
		private void ClearRecords()
		{
			System.Array.Clear(lodBySlot, 0, lodBySlot.Length);
		}

		/// <summary>Forgets every observer's band as the object goes away or back to its pool.</summary>
		private void OnDisable()
		{
			ClearRecords();
			lodTable = null;
		}


		/// <summary>Points the records at <paramref name="table"/>, forgetting them when it is another table, and sizes them to it.</summary>
		private void BindTable(ObserverSlots.Table table)
		{
			if (!ReferenceEquals(table, lodTable))
			{
				ClearRecords();
				lodTable = table;
			}
			if (table != null && lodBySlot.Length < table.Capacity)
			{
				System.Array.Resize(ref lodBySlot, table.Capacity);
			}
		}

		/// <summary>
		/// This object's record for <paramref name="connection"/>, when it has one: the connection holds a slot in this
		/// object's table and the record there was written for this holding of it.
		/// </summary>
		/// <remarks>Reads only.</remarks>
		private bool TryGetRecord(Connection connection, out ObserverLod lod)
		{
			if (lodTable != null && ObserverSlots.TryGetHolder(connection, out ObserverSlots.Holder holder) &&
				ReferenceEquals(holder.ObserverSlotTable, lodTable))
			{
				int slot = holder.ObserverSlot;
				ObserverLod[] records = lodBySlot;
				if ((uint)slot < (uint)records.Length)
				{
					lod = records[slot];
					if (lod.Stamp != 0u && lod.Stamp == holder.ObserverSlotStamp)
					{
						return true;
					}
				}
			}
			lod = default;
			return false;
		}

		/// <summary>This object's scene.</summary>
		private UnityEngine.SceneManagement.SceneHandle SceneHandleNow => gameObject.scene.handle;

		/// <summary>
		/// Bands one observer from a distance given by the caller, giving it a slot in this object's scene instance if it has
		/// none there. Nothing calls it outside tests: nothing bands observers (see the class remarks).
		/// </summary>
		internal void BandObserver(Connection connection, float sqrDistance, float engagementSqrDistance = 0f)
		{
			ObserverSlots.Table table = ObserverSlots.Assign(connection, SceneHandleNow);
			BindTable(table);
			ObserverSlots.Holder holder = ObserverSlots.HolderOf(connection);
			BandSlot(holder.ObserverSlot, holder.ObserverSlotStamp, sqrDistance, engagementSqrDistance);
		}

		/// <summary>Bands the holder of <paramref name="slot"/> for the current pass.</summary>
		private void BandSlot(int slot, uint stamp, float sqrDistance, float engagementSqrDistance)
		{
			ObserverLod lod = lodBySlot[slot];
			if (lod.Stamp != stamp)
			{
				// Written for an earlier holder of the slot: this observer starts fresh.
				lod = default;
			}
			int previousBand = lod.Pass == 0 ? -1 : lod.Band;
			int band = ResolveBand(bands, hysteresis, sqrDistance, previousBand);

			/* Inside the observer's engagement radius nothing is throttled.
			 *
			 * A throttled transform arrives every 3, 6 or 8 ticks and the client interpolates across
			 * the gap, so the pose it renders existed on no server tick and lag compensation cannot
			 * reproduce it however precise the rewind. Full rate makes the rendered pose a tick
			 * sample again. Deliberately checked against the raw distance rather than the banded one:
			 * the bands carry hysteresis, and a target flickering between engaged and throttled at
			 * the boundary is exactly the case where the compensation has to be right.
			 * See ObserverStreamingPolicy.EngagementRange. */
			bool engaged = engagementSqrDistance > 0f && sqrDistance <= engagementSqrDistance;

			lod.Stamp = stamp;
			lod.Band = (byte)band;
			lod.Interval = engaged ? (byte)1 : IntervalForBand(bands, band, intervalScale);
			lod.Engaged = engaged;
			lod.Pass = pass;
			lodBySlot[slot] = lod;
		}

		/// <summary>
		/// True while this object is close enough to <paramref name="connection"/> for that client to
		/// attack it, so no throttle of any kind may apply.
		/// </summary>
		/// <remarks>
		/// Read by <c>ObserverStreamingEntry</c> as well, because the per-observer CAP throttles
		/// independently of distance and would otherwise reintroduce the gap this closes.
		/// </remarks>
		public bool IsEngaged(Connection connection)
		{
			return TryGetRecord(connection, out ObserverLod lod) && lod.Engaged;
		}

		/// <summary>Band an observer is currently held in, or -1 when it is not tracked.</summary>
		public int GetBand(Connection connection)
		{
			return TryGetRecord(connection, out ObserverLod lod) ? lod.Band : -1;
		}

		/// <summary>
		/// <see cref="GetInterval"/> and <see cref="IsEngaged"/> from one lookup. Every update to every observer asks both.
		/// </summary>
		public void GetBanding(Connection connection, out byte interval, out bool engaged)
		{
			if (!TryGetRecord(connection, out ObserverLod lod))
			{
				interval = 1;
				engaged = false;
				return;
			}
			interval = lod.Interval < 1 ? (byte)1 : lod.Interval;
			engaged = lod.Engaged;
		}

		/// <summary>Send interval currently applied to an observer by distance; 1 when unlimited.</summary>
		public byte GetInterval(Connection connection)
		{
			if (!TryGetRecord(connection, out ObserverLod lod))
			{
				return 1;
			}
			return lod.Interval < 1 ? (byte)1 : lod.Interval;
		}

		/* FishNet's send filter (ShouldSend, ShouldSendFramed) and the first-send claim it kept per observer are gone with the
		 * filter hook; ObserverStreamingPolicy.ShouldSendToObserver keeps the rule. */

		/// <summary>
		/// Picks the band for one observer's squared distance, holding <paramref name="currentBand"/>
		/// until the distance clears that band's edge by <paramref name="hysteresis"/>.
		/// </summary>
		/// <param name="bands">Ascending bands; must have at least one element.</param>
		/// <param name="hysteresis">Fraction each held band's edge is widened by.</param>
		/// <param name="sqrDistance">Squared distance from the object to the observer.</param>
		/// <param name="currentBand">Band the observer is currently held in, or -1 for none.</param>
		/// <returns>Band index. Distances beyond the last band clamp to it.</returns>
		public static int ResolveBand(Band[] bands, float hysteresis, float sqrDistance, int currentBand)
		{
			if (bands == null || bands.Length < 1)
			{
				return -1;
			}

			for (int i = 0; i < bands.Length; i++)
			{
				float edge = bands[i].MaximumDistance;

				// Widen the edge of the band the observer is already in, so sitting on a boundary
				// settles instead of changing every evaluation.
				if (i == currentBand)
				{
					edge *= 1f + hysteresis;
				}

				if (sqrDistance <= edge * edge)
				{
					return i;
				}
			}

			return bands.Length - 1;
		}

		/// <summary>Interval for a band after scaling, clamped to <see cref="ObserverStreamingPolicy.MaxSendInterval"/>; 1 for no band.</summary>
		public static byte IntervalForBand(Band[] bands, int band, int scale)
		{
			if (bands == null || band < 0 || band >= bands.Length)
			{
				return 1;
			}
			int scaled = Mathf.Clamp(bands[band].Interval * Mathf.Max(1, scale), 1, 255);
			// The interpolation ceiling applies here too, so a runtime IntervalScale cannot outrun it.
			return ObserverStreamingPolicy.ClampInterval((byte)scaled);
		}
	}
}
