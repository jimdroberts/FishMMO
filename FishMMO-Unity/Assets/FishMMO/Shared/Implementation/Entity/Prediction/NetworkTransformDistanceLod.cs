using System.Collections.Generic;
using FishNet.Component.Transforming;
using FishNet.Connection;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Observing;
using FishNet.Transporting;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Rate limits a <see cref="NetworkTransform"/>'s unreliable updates <b>per observer</b> by how far
	/// that observer is from the object, so a spectator across the zone stops paying full rate for
	/// something it can barely see while a spectator standing next to it still gets every tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why per observer and not <see cref="NetworkTransform.SetInterval"/>.</b> The transform's
	/// own interval is one value for the whole object, changed through a buffered observers RPC, so
	/// the best it could do was follow the <i>nearest</i> observer — useless in a crowd, where
	/// somebody is always close to everything. It also fought the per-observer streaming filter:
	/// with the transform sending every Nth tick and the filter passing every Mth tick per
	/// observer, an observer only heard from the object when both gates coincided, which for
	/// coprime intervals happens once in N×M ticks. This component therefore never touches the
	/// transform's interval (it stays at 1) and instead answers, per observer and per send,
	/// through FishNet's <see cref="IObserverSendFilter"/> hook. Skipping an unreliable update is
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
	[RequireComponent(typeof(NetworkTransform))]
	public class NetworkTransformDistanceLod : NetworkBehaviour, IObserverSendFilter, FishNet.Observing.IFramedObserverSendFilter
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
			/// The holder's <see cref="NetworkConnection.ObserverSlotStamp"/> when this was written; 0 for an empty record. A
			/// record whose stamp is not its slot's current holder's was written for someone else and reads as empty.
			/// </summary>
			public uint Stamp;
			public byte Band;
			public byte Interval;
			/// <summary>Pass number this observer was last seen on, for pruning departed observers.</summary>
			public uint Pass;
			/// <summary>
			/// True while this observer is close enough to attack the object, so its transform is
			/// sent every tick and lag compensation can rewind to a real tick sample.
			/// </summary>
			public bool Engaged;
			/// <summary>
			/// True once this object has sent to this observer since it became one. See
			/// <see cref="ClaimFirstSend"/>.
			/// </summary>
			public bool Served;
		}

		/// <summary>
		/// Per-observer records by the observer's slot in <see cref="lodTable"/> (see <see cref="ObserverSlots"/>): a
		/// dictionary keyed by client id cost a lookup and a store per observer per evaluation, and a lookup per send.
		/// </summary>
		private ObserverLod[] lodBySlot = System.Array.Empty<ObserverLod>();

		/// <summary>The slot table <see cref="lodBySlot"/> is indexed by: this object's scene instance's, or null.</summary>
		private ObserverSlots.Table lodTable;

		/// <summary>
		/// <see cref="evaluateInterval"/> converted to whole ticks, resolved once from
		/// <c>TimeManager.TickDelta</c> when the server starts.
		/// </summary>
		/// <remarks>
		/// The inspector field stays in seconds because that is the unit the decision is authored
		/// in, but nothing at runtime measures elapsed seconds: the conversion happens once and
		/// every comparison after it is integer tick arithmetic. Same pattern as
		/// <c>BuffController.tickDelta</c>.
		/// </remarks>
		private uint evaluateIntervalTicks = 1;

		/// <summary>Tick the next evaluation pass is due on.</summary>
		private uint nextEvaluateTick;

		/// <summary>This component's transform, once asked for (<see cref="Evaluate"/>).</summary>
		private Transform ownTransform;

		private uint pass;

		public override void OnStartServer()
		{
			base.OnStartServer();

			ClearRecords();

			/* Tick driven, not frame driven.
			 *
			 * This used to run from Update() against Time.time. Nothing about the decision is
			 * wrong on a wall clock -- it only chooses how often each observer hears from this
			 * transform -- but it made the cadence depend on the server's frame rate, which on a
			 * headless build is neither fixed nor related to the tick rate the sends are actually
			 * gated on (ShouldSend is `tick % interval`). Driving it from OnPostTick puts the
			 * scheduler and the thing it schedules in the same clock, and matches
			 * ObserverStreamingRegistry, which reschedules from the same event. */
			evaluateIntervalTicks = ResolveEvaluateIntervalTicks();
			nextEvaluateTick = 0u;

			/* Only while someone observes it: with no observers there is nobody to band. The object joins the shared
			 * post-tick list when it gains its first observer and leaves when it loses its last. */
			if (base.NetworkObject != null)
			{
				base.NetworkObject.OnObserversActive += NetworkObject_OnObserversActive;
				observersHooked = true;
				if (base.NetworkObject.Observers.Count > 0)
				{
					ObservedLodList.Join(this);
				}
			}

			/* Objects that are not characters never get an ObserverStreamingEntry, so this is the
			 * only per-observer filter they will have. Characters may register their entry before
			 * or after this runs; either way the entry reads this component, so whichever filter
			 * ends up installed produces the same decision. */
			if (base.NetworkObject != null && base.NetworkObject.ObserverSendFilter == null)
			{
				base.NetworkObject.ObserverSendFilter = this;
			}
		}

		public override void OnStopServer()
		{
			ObservedLodList.Leave(this);
			if (observersHooked && base.NetworkObject != null)
			{
				base.NetworkObject.OnObserversActive -= NetworkObject_OnObserversActive;
			}
			observersHooked = false;
			if (base.NetworkObject != null && ReferenceEquals(base.NetworkObject.ObserverSendFilter, this))
			{
				base.NetworkObject.ObserverSendFilter = null;
			}
			ClearRecords();
			lodTable = null;
			base.OnStopServer();
		}

		/// <summary>
		/// Converts the authored <see cref="evaluateInterval"/> into whole ticks, never below one.
		/// </summary>
		/// <remarks>
		/// Falls back to one tick when the TimeManager is unavailable or reports a non-positive
		/// tick delta: evaluating every tick is wasteful but correct, where a zero interval would
		/// divide by zero and a large one would freeze every observer in whatever band it first
		/// landed in.
		/// </remarks>
		private uint ResolveEvaluateIntervalTicks()
		{
			double tickDelta = base.TimeManager != null ? base.TimeManager.TickDelta : 0d;
			if (tickDelta <= 0d)
			{
				return 1u;
			}
			int ticks = Mathf.RoundToInt(evaluateInterval / (float)tickDelta);
			return ticks < 1 ? 1u : (uint)ticks;
		}

		/// <summary>Whether <see cref="NetworkObject_OnObserversActive"/> is subscribed.</summary>
		private bool observersHooked;

		/// <summary>The list this object is on (<see cref="ObservedLodList"/>), or null.</summary>
		private ObservedLodList lodList;

		/// <summary>Index in <see cref="lodList"/>, for removal in constant time.</summary>
		private int lodListIndex;

		/// <summary>An object gained its first observer (bands at once) or lost its last (forgets every band).</summary>
		private void NetworkObject_OnObserversActive(NetworkObject networkObject)
		{
			if (networkObject != null && networkObject.Observers.Count > 0)
			{
				nextEvaluateTick = 0u;
				ObservedLodList.Join(this);
			}
			else
			{
				ObservedLodList.Leave(this);
				ClearRecords();
			}
		}

		/// <summary>
		/// The server's observed objects, re-banded from one post-tick subscription.
		/// </summary>
		/// <remarks>
		/// Each object used to hold its own subscription, so every object in a loaded scene was called every tick even
		/// with nobody in the scene to band. An object joins when it gains its first observer and leaves when it loses
		/// its last, which happens often as players move; a list costs nothing to join or leave, where adding to or
		/// removing from a tick event copies all of its thousands of subscribers.
		/// </remarks>
		private sealed class ObservedLodList
		{
			private static readonly Dictionary<TimeManager, ObservedLodList> lists = new Dictionary<TimeManager, ObservedLodList>();

			private readonly List<NetworkTransformDistanceLod> members = new List<NetworkTransformDistanceLod>();

			/// <summary>The TimeManager this list runs from.</summary>
			private TimeManager timeManager;

			public static void Join(NetworkTransformDistanceLod lod)
			{
				if (lod.lodList != null)
				{
					return;
				}
				TimeManager timeManager = lod.TimeManager;
				if (timeManager == null)
				{
					return;
				}
				if (!lists.TryGetValue(timeManager, out ObservedLodList list))
				{
					list = new ObservedLodList { timeManager = timeManager };
					lists[timeManager] = list;
					timeManager.OnPostTick += list.PostTick;
				}
				lod.lodList = list;
				lod.lodListIndex = list.members.Count;
				list.members.Add(lod);
			}

			public static void Leave(NetworkTransformDistanceLod lod)
			{
				ObservedLodList list = lod.lodList;
				if (list == null)
				{
					return;
				}
				lod.lodList = null;
				int index = lod.lodListIndex;
				int last = list.members.Count - 1;
				if (index < 0 || index > last || !ReferenceEquals(list.members[index], lod))
				{
					return;
				}
				if (index != last)
				{
					NetworkTransformDistanceLod moved = list.members[last];
					list.members[index] = moved;
					moved.lodListIndex = index;
				}
				list.members.RemoveAt(last);
			}

			private void PostTick()
			{
				// Nothing joins or leaves from inside a pass: banding changes no observer set.
				TickPhaseClock.Stamp start = TickPhaseClock.Now();
				// Every observer's position and reach, read once for the tick rather than once per object that bands it.
				if (members.Count > 0 && timeManager != null && timeManager.NetworkManager != null && timeManager.NetworkManager.ServerManager != null)
				{
					ObserverSlots.Refresh(timeManager.NetworkManager.ServerManager.Clients, timeManager.LocalTick);
				}
				// The clock read once for every member, which all joined from it: each read is a chain of network properties.
				uint localTick = timeManager.LocalTick;
				for (int i = 0; i < members.Count; i++)
				{
					members[i].PostTick(localTick);
				}
				TickPhaseClock.AddSpot(TickPhaseClock.Spot.TransformLod, start);
			}
		}

		/// <summary>
		/// Re-bands observers on a fixed tick cadence.
		/// </summary>
		/// <remarks>
		/// <see cref="TimeManager.OnPostTick"/> rather than <c>OnTick</c>: the pass reads every
		/// observer's transform position, and post-tick is after the motor has moved characters for
		/// this tick, so a band is chosen from where things actually are rather than from where
		/// they were when the tick began.
		/// </remarks>
		/// <param name="localTick">The server's tick, read once for every member of the list.</param>
		private void PostTick(uint localTick)
		{
			/* Unsigned wrap-safe comparison: (int)(a - b) < 0 stays correct across uint overflow,
			 * where `a < b` would stall the scheduler for the rest of the session at wrap. Same
			 * form ObservedResourcePushScheduler uses. */
			if (nextEvaluateTick != 0u && (int)(localTick - nextEvaluateTick) < 0)
			{
				return;
			}
			// Asked after the cadence, which on most ticks has already answered: nothing here changes while it waits.
			if (bands == null || bands.Length < 1 || !base.IsServerStarted || base.TimeManager == null)
			{
				return;
			}
			nextEvaluateTick = localTick + evaluateIntervalTicks;

			Evaluate();
		}

		/// <summary>
		/// Re-bands every current observer. Public so a server can force a pass after a bulk
		/// change (a teleport, a load boundary) and so tests can drive it.
		/// </summary>
		public void Evaluate()
		{
			NetworkObject nob = base.NetworkObject;
			if (nob == null || bands == null || bands.Length < 1)
			{
				return;
			}

			pass++;
			ObserverSlots.Table table = ObserverSlots.TableFor(SceneHandleNow);
			BindTable(table);
			if (table == null)
			{
				// Nobody holds a slot in this scene instance, so nobody here has a body to band: every record is cleared.
				return;
			}

			// The component's own transform, kept: asking for it is an engine call, and it never changes.
			Transform own = ownTransform;
			if (own is null)
			{
				own = ownTransform = transform;
			}
			Vector3 position = own.position;
			NetworkConnection owner = nob.Owner;
			bool hasOwner = owner != null && owner.IsValid;
			Vector3[] positions = table.Positions;
			float[] engagementSqr = table.EngagementSqr;
			bool[] present = table.Present;

			HashSet<NetworkConnection> observers = nob.Observers;
			if (observers != null)
			{
				foreach (NetworkConnection connection in observers)
				{
					if (connection == null)
					{
						continue;
					}
					if (hasOwner && connection == owner)
					{
						// The owner is never rate limited, and would otherwise sit at distance zero.
						continue;
					}

					/* No slot here (between scenes) or no body yet (still loading in): left out, so the prune below forgets
					 * whatever it had and it is answered at full rate rather than banded on a position it does not have.
					 * The radius comes from the OBSERVER's reach, not this object's: the question is whether that client
					 * could attack this character, and so whether its view of it has to be tick-exact. */
					int slot = table.SlotOf(connection);
					if (slot < 0 || !present[slot])
					{
						continue;
					}
					BandSlot(slot, connection.ObserverSlotStamp, (positions[slot] - position).sqrMagnitude, engagementSqr[slot]);
				}
			}

			/* Forget observers that left, so a reconnecting client starts fresh — both its band and its first-send exemption
			 * (see ClaimFirstSend), which is what makes the exemption apply again on a range re-entry rather than only once
			 * per object lifetime. */
			ObserverLod[] records = lodBySlot;
			for (int i = 0; i < records.Length; i++)
			{
				if (records[i].Stamp != 0u && records[i].Pass != pass)
				{
					records[i] = default;
				}
			}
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

		/// <summary>Empties every record, keeping the array.</summary>
		private void ClearRecords()
		{
			System.Array.Clear(lodBySlot, 0, lodBySlot.Length);
		}

		/// <summary>
		/// This object's record for <paramref name="connection"/>, when it has one: the connection holds a slot in this
		/// object's table and the record there was written for this holding of it.
		/// </summary>
		/// <remarks>Read on the job workers during the frame fan-out, while the main thread waits: reads only.</remarks>
		private bool TryGetRecord(NetworkConnection connection, out ObserverLod lod)
		{
			if (connection is not null && lodTable != null && ReferenceEquals(connection.ObserverSlotTable, lodTable))
			{
				int slot = connection.ObserverSlot;
				ObserverLod[] records = lodBySlot;
				if ((uint)slot < (uint)records.Length)
				{
					lod = records[slot];
					if (lod.Stamp != 0u && lod.Stamp == connection.ObserverSlotStamp)
					{
						return true;
					}
				}
			}
			lod = default;
			return false;
		}

		/// <summary>This object's scene, read once a tick (<see cref="NetworkObject.SceneThisTick"/>), or from the engine without a network object.</summary>
		private UnityEngine.SceneManagement.SceneHandle SceneHandleNow
		{
			get
			{
				NetworkObject networkObject = base.NetworkObject;
				return !ReferenceEquals(networkObject, null) ? networkObject.SceneThisTick.handle : gameObject.scene.handle;
			}
		}

		/// <summary>
		/// Bands one observer for the current pass from a distance given by the caller, giving it a slot in this object's
		/// scene instance if it has none there. For tests, which have no spawned NetworkObject and live connections to
		/// evaluate; <see cref="Evaluate"/> bands from the slot table's columns.
		/// </summary>
		internal void BandObserver(NetworkConnection connection, float sqrDistance, float engagementSqrDistance = 0f)
		{
			ObserverSlots.Table table = ObserverSlots.Assign(connection, SceneHandleNow);
			BindTable(table);
			BandSlot(connection.ObserverSlot, connection.ObserverSlotStamp, sqrDistance, engagementSqrDistance);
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
		public bool IsEngaged(NetworkConnection connection)
		{
			return TryGetRecord(connection, out ObserverLod lod) && lod.Engaged;
		}

		/// <summary>Band an observer is currently held in, or -1 when it is not tracked.</summary>
		public int GetBand(NetworkConnection connection)
		{
			return TryGetRecord(connection, out ObserverLod lod) ? lod.Band : -1;
		}

		/// <summary>
		/// <see cref="GetInterval"/> and <see cref="IsEngaged"/> from one lookup. Every update to every observer asks both.
		/// </summary>
		public void GetBanding(NetworkConnection connection, out byte interval, out bool engaged)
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
		public byte GetInterval(NetworkConnection connection)
		{
			if (!TryGetRecord(connection, out ObserverLod lod))
			{
				return 1;
			}
			return lod.Interval < 1 ? (byte)1 : lod.Interval;
		}

		/// <summary>
		/// Claims the one unshaped send an observer is entitled to when it becomes an observer.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A fresh observer's previous goal is the reliable spawn baseline, whose tick is 0, and
		/// <c>NetworkTransform.GetTickDifference</c> reads a zero predecessor as exactly ONE tick of
		/// motion. Shape that observer's first packet and its next one carries N ticks of motion to be
		/// played in one — the same lurch FishNet's <c>_observersRpcSettled</c> latch removes for the
		/// reliable→unreliable transition, except that latch is per BEHAVIOUR and is re-armed only by
		/// a reliable send or <c>ResetState</c>, never by an observer being ADDED.
		/// </para>
		/// <para>
		/// Kept in the per-observer record rather than in a set of its own, so the departure prune in
		/// <see cref="Evaluate"/> re-arms it for free. A record created here carries pass 0 and is
		/// either re-banded by the next evaluation or pruned by it, which is exactly the lifetime the
		/// flag wants.
		/// </para>
		/// </remarks>
		/// <param name="connection">The observer.</param>
		/// <returns>True when this is the first send to that observer. Always true for one with no slot in this object's
		/// scene instance, which is unbanded and so sent every update anyway.</returns>
		private bool ClaimFirstSend(NetworkConnection connection)
		{
			if (lodTable == null || !ReferenceEquals(connection.ObserverSlotTable, lodTable))
			{
				return true;
			}
			int slot = connection.ObserverSlot;
			if (slot < 0)
			{
				return true;
			}
			if (slot >= lodBySlot.Length)
			{
				System.Array.Resize(ref lodBySlot, lodTable.Capacity > slot ? lodTable.Capacity : slot + 1);
			}
			ObserverLod lod = lodBySlot[slot];
			if (lod.Stamp != connection.ObserverSlotStamp)
			{
				lod = default;
				lod.Stamp = connection.ObserverSlotStamp;
			}
			if (lod.Served)
			{
				return false;
			}
			lod.Served = true;
			lodBySlot[slot] = lod;
			return true;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Used directly only when the object has no <see cref="ObserverStreamingEntry"/>; the entry
		/// otherwise folds <see cref="GetInterval"/> into its own decision — including the first-send
		/// exemption, which both filters have to honour because either one can be the installed
		/// filter. Reliable sends are never declined: the settle after a stop must reach every
		/// observer.
		/// </remarks>
		public bool ShouldSendFramed(NetworkObject networkObject, NetworkConnection connection, bool firstSend, uint tick)
		{
			// As ShouldSend, decided on a job worker (see ObserverStreamingEntry.ShouldSendFramed): reads only.
			if (connection == null || networkObject == null)
			{
				return true;
			}
			return ObserverStreamingPolicy.ShouldSendToObserver(Channel.Unreliable, connection == networkObject.Owner, firstSend,
				GetInterval(connection), tick, connection.ClientId);
		}

		public bool ShouldSend(NetworkObject networkObject, NetworkConnection connection, Channel channel)
		{
			if (connection == null || networkObject == null)
			{
				return true;
			}
			bool isOwner = connection == networkObject.Owner;
			bool firstSend = !isOwner && channel == Channel.Unreliable && ClaimFirstSend(connection);
			return ObserverStreamingPolicy.ShouldSendToObserver(
				channel,
				isOwner,
				firstSend,
				GetInterval(connection),
				networkObject.TimeManager != null ? networkObject.TimeManager.LocalTick : 0u,
				connection.ClientId);
		}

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
