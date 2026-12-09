using System.Diagnostics;
using System.Text;

namespace FishMMO.Shared
{
	/// <summary>
	/// Main-thread time spent in the parts of server combat, for the simulate report: where an ability object's step goes
	/// (its tick events, placing the rewound stand-ins, the physics queries, ordering, hits), what spawning one costs, and
	/// the casters' ability replicates.
	/// </summary>
	/// <remarks>
	/// Off unless a run turns it on (<see cref="Enabled"/>): off, <see cref="Start"/> returns zero and <see cref="Stop"/>
	/// does nothing, so the parts cost one static read each. Main thread only: the counts are plain adds.
	/// </remarks>
	public static class CombatPartClock
	{
		/// <summary>The parts timed.</summary>
		public enum Part
		{
			/// <summary>An object's OnTick chain: what moves it.</summary>
			ObjectEvents,
			/// <summary>Placing the stand-ins of the characters near the step, where they were.</summary>
			ObjectPlace,
			/// <summary>The step's overlap and cast against the live scene.</summary>
			ObjectLiveQueries,
			/// <summary>The step's overlap and cast against the stand-ins.</summary>
			ObjectStandInQueries,
			/// <summary>Ordering what the step touched, and refining character hits by their bones.</summary>
			ObjectOrder,
			/// <summary>Putting the stand-ins' characters back (a rewound pose read by a hit).</summary>
			ObjectUnpose,
			/// <summary>The hits of a step: OnHit chains, damage and messages.</summary>
			ObjectHits,
			/// <summary>An object whose lifetime ran out, ended.</summary>
			ObjectExpiry,
			/// <summary>A step whose stand-ins were declined, swept with the characters themselves moved back.</summary>
			ObjectRewindFallback,
			/// <summary>Spawning an object.</summary>
			ObjectSpawn,
			/// <summary>A caster's ability replicate on the server.</summary>
			CasterReplicate,
			/// <summary>Inside it: the aim origin of the tick.</summary>
			CasterAim,
			/// <summary>Inside it: the prediction bookkeeping of the activation.</summary>
			CasterPrediction,
			/// <summary>Inside it: a hit the owner claims.</summary>
			CasterHitClaim,
			/// <summary>Inside it: starting an ability.</summary>
			CasterStart,
			/// <summary>Inside it: a cast under way (spawns included).</summary>
			CasterActive,
			/// <summary>Inside placing: the caster's own stand-in.</summary>
			PlaceCaster,
			/// <summary>Inside placing: the search of the recorded grid, the moves included (<see cref="PlaceMove"/> is those alone).</summary>
			PlaceSearch,
			/// <summary>Inside placing: moving the stand-ins.</summary>
			PlaceMove,
			/// <summary>Inside the queries: deciding what each thing touched is (own parts, rewound away, stand-in to body).</summary>
			QueryResolve,
			/// <summary>Inside the queries: a touched thing's point in its body's space.</summary>
			QueryBodyLocal,
			/// <summary>A cast's finish: the target trace, the broadcast, the spawn and the rest.</summary>
			CasterFinish,
			/// <summary>Inside the finish: the target trace (a rewound ray).</summary>
			CasterTarget,
			/// <summary>Inside the finish: telling observers of the cast.</summary>
			CasterBroadcast,
			/// <summary>Inside placing: the search along a ray (the target trace's), the moves included.</summary>
			PlaceRaySearch,
			/// <summary>Inside the search: one character near enough to be asked whether the rewind moves it.</summary>
			PlaceCandidate,
			/// <summary>Inside the search: working out every recorded body's reach, once a pass (the first query of a tick pays it).</summary>
			PlaceReaches,
		}

		private const int PartCount = (int)Part.PlaceReaches + 1;

		/// <summary>True while a run is timing combat.</summary>
		public static bool Enabled;

		private static readonly long[] ticks = new long[PartCount];
		private static readonly long[] calls = new long[PartCount];

		/// <summary>Times the rest of a block as <paramref name="part"/> (a <c>using</c> declaration); nothing while off.</summary>
		public static Scope Time(Part part) => new Scope(part, Start());

		/// <summary>A part being timed; ends with the block that declared it.</summary>
		public readonly struct Scope : System.IDisposable
		{
			private readonly Part part;
			private readonly long start;

			public Scope(Part part, long start)
			{
				this.part = part;
				this.start = start;
			}

			public void Dispose() => Stop(part, start);
		}

		/// <summary>The time now, or zero while off.</summary>
		public static long Start() => Enabled ? Stopwatch.GetTimestamp() : 0L;

		/// <summary>Adds the time since <paramref name="start"/> to <paramref name="part"/>; nothing for a zero start.</summary>
		public static void Stop(Part part, long start)
		{
			if (start == 0L)
			{
				return;
			}
			ticks[(int)part] += Stopwatch.GetTimestamp() - start;
			calls[(int)part]++;
		}

		/// <summary>Every part's total time and count so far: time first, then counts.</summary>
		public static long[] Snapshot()
		{
			var values = new long[PartCount * 2];
			System.Array.Copy(ticks, 0, values, 0, PartCount);
			System.Array.Copy(calls, 0, values, PartCount, PartCount);
			return values;
		}

		/// <summary>
		/// Each part between two snapshots: milliseconds of every second, how many a second and microseconds each; parts not
		/// reached are left out.
		/// </summary>
		public static string Describe(long[] before, long[] after, double seconds)
		{
			if (before == null || after == null || seconds <= 0.0)
			{
				return "Combat parts: not measured.";
			}
			var line = new StringBuilder("Combat parts (ms of every second, a second, us each):");
			bool any = false;
			for (int i = 0; i < PartCount; i++)
			{
				long count = after[PartCount + i] - before[PartCount + i];
				if (count <= 0)
				{
					continue;
				}
				double milliseconds = (after[i] - before[i]) * 1000.0 / Stopwatch.Frequency;
				line.Append(any ? "; " : " ");
				line.Append(((Part)i).ToString()).Append(' ')
					.Append((milliseconds / seconds).ToString("0.00")).Append(" ms, ")
					.Append((count / seconds).ToString("0")).Append("/s, ")
					.Append((milliseconds * 1000.0 / count).ToString("0.0")).Append(" us");
				any = true;
			}
			return any ? line.Append('.').ToString() : "Combat parts: nothing timed.";
		}
	}
}
