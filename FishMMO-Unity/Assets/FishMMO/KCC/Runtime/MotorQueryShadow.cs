using System.Collections.Generic;
using System.Diagnostics;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace KinematicCharacterController
{
	/* FISHMMO EDIT: batch-equivalence shadow for the character motor. */
	/// <summary>
	/// Checks, on a live server, that the character motor's physics queries give the same answers when run as Unity batch
	/// commands on the job workers as they do run one at a time on the main thread, and times the batch.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A batched motor (every character's queries of one round in one job) is only safe if a batched query returns exactly
	/// what the immediate one did: the same colliders, distances, points and normals, and for overlaps the same order, since
	/// the motor resolves the first overlap it finds. Client prediction runs the immediate queries, so any difference would
	/// show as corrections. This records the raw results of every motor query on a chosen tick (before the motor filters
	/// them), runs the same queries as <see cref="OverlapCapsuleCommand"/>, <see cref="CapsulecastCommand"/> and
	/// <see cref="RaycastCommand"/> batches when the tick's player steps are done, and compares.
	/// </para>
	/// <para>
	/// Off unless the server turns it on (<see cref="EveryTicks"/> above 0). A diagnostic: it allocates while recording.
	/// </para>
	/// </remarks>
	public static class MotorQueryShadow
	{
		/// <summary>Records one tick in this many; 0 turns the shadow off.</summary>
		public static int EveryTicks;

		/// <summary>True while a tick's motor queries are being recorded.</summary>
		internal static bool Recording;

		/// <summary>The kind of a recorded query.</summary>
		public enum Kind : byte { Overlap, Capsulecast, Raycast }

		/// <summary>One recorded motor query and where its raw results sit in <see cref="Hits"/> or <see cref="Colliders"/>.</summary>
		public struct Query
		{
			public Kind Kind;
			public PhysicsScene Scene;
			public Vector3 A;
			public Vector3 B;
			public float Radius;
			public Vector3 Direction;
			public float Distance;
			public int Mask;
			public QueryTriggerInteraction Triggers;
			public int HitStart;
			public int HitCount;
		}

		private static readonly List<Query> queries = new List<Query>();
		private static readonly List<RaycastHit> hits = new List<RaycastHit>();
		private static readonly List<Collider> colliders = new List<Collider>();

		/// <summary>The checked tick's queries, valid during <see cref="Recorded"/>.</summary>
		public static IReadOnlyList<Query> Queries => queries;
		/// <summary>Raw sweep and raycast hits of the checked tick (<see cref="Query.HitStart"/>, <see cref="Query.HitCount"/>).</summary>
		public static IReadOnlyList<RaycastHit> Hits => hits;
		/// <summary>Raw overlap results of the checked tick.</summary>
		public static IReadOnlyList<Collider> Colliders => colliders;

		/// <summary>
		/// Raised at the end of a checked tick, after the batch comparison, while <see cref="Queries"/> still hold the tick's
		/// queries: another collision engine can answer the same queries and compare.
		/// </summary>
		public static event System.Action Recorded;

		/// <summary>Whether the PhysX batch comparison runs on checked ticks (it can be left to <see cref="Recorded"/> alone).</summary>
		public static bool BatchCheck = true;

		/// <summary>Another check's report line, appended to <see cref="Describe"/> (null when there is none).</summary>
		public static System.Func<string> DescribeOther;

		/// <summary>Queries compared since the process started.</summary>
		public static long Compared;
		/// <summary>Same hits in the same order.</summary>
		public static long Identical;
		/// <summary>Same hits in another order.</summary>
		public static long Reordered;
		/// <summary>Different hits.</summary>
		public static long Differ;
		/// <summary>Queries whose immediate result filled the motor's buffer, so either answer may have been cut short.</summary>
		public static long FullBuffer;
		/// <summary>Ticks recorded and checked.</summary>
		public static long Ticks;
		/// <summary>Wall time of the batches (schedule to complete), all checked ticks.</summary>
		public static double BatchMilliseconds;
		/// <summary>The first difference found, described; null when none.</summary>
		public static string FirstDifference;

		/// <summary>Starts recording when <paramref name="tick"/> is one the shadow checks.</summary>
		public static void BeginTick(uint tick)
		{
			Recording = EveryTicks > 0 && tick % (uint)EveryTicks == 0;
			if (Recording)
			{
				queries.Clear();
				hits.Clear();
				colliders.Clear();
			}
		}

		internal static void RecordOverlap(PhysicsScene scene, Vector3 point0, Vector3 point1, float radius, int mask,
			QueryTriggerInteraction triggers, Collider[] results, int count)
		{
			queries.Add(new Query
			{
				Kind = Kind.Overlap, Scene = scene, A = point0, B = point1, Radius = radius, Mask = mask, Triggers = triggers,
				HitStart = colliders.Count, HitCount = count,
			});
			for (int i = 0; i < count; ++i)
			{
				colliders.Add(results[i]);
			}
		}

		internal static void RecordCapsulecast(PhysicsScene scene, Vector3 point1, Vector3 point2, float radius, Vector3 direction,
			float distance, int mask, QueryTriggerInteraction triggers, RaycastHit[] results, int count)
		{
			queries.Add(new Query
			{
				Kind = Kind.Capsulecast, Scene = scene, A = point1, B = point2, Radius = radius, Direction = direction,
				Distance = distance, Mask = mask, Triggers = triggers, HitStart = hits.Count, HitCount = count,
			});
			for (int i = 0; i < count; ++i)
			{
				hits.Add(results[i]);
			}
		}

		internal static void RecordRaycast(PhysicsScene scene, Vector3 origin, Vector3 direction, float distance, int mask,
			QueryTriggerInteraction triggers, RaycastHit[] results, int count)
		{
			queries.Add(new Query
			{
				Kind = Kind.Raycast, Scene = scene, A = origin, Direction = direction, Distance = distance, Mask = mask,
				Triggers = triggers, HitStart = hits.Count, HitCount = count,
			});
			for (int i = 0; i < count; ++i)
			{
				hits.Add(results[i]);
			}
		}

		/// <summary>Ends a recorded tick: runs its queries as batches and compares. Nothing when the tick was not recorded.</summary>
		public static void EndTick()
		{
			if (!Recording)
			{
				return;
			}
			Recording = false;
			if (queries.Count == 0)
			{
				return;
			}
			if (BatchCheck)
			{
				Ticks++;
				CheckBatches();
			}
			Recorded?.Invoke();
		}

		/// <summary>Runs the tick's queries as PhysX batch commands and compares.</summary>
		private static void CheckBatches()
		{

			int overlaps = 0, casts = 0, rays = 0;
			for (int i = 0; i < queries.Count; ++i)
			{
				switch (queries[i].Kind)
				{
					case Kind.Overlap: overlaps++; break;
					case Kind.Capsulecast: casts++; break;
					default: rays++; break;
				}
			}

			const int MaxHits = KinematicCharacterMotor.MaxHitsBudget;
			bool backfaces = Physics.queriesHitBackfaces;
			var overlapCommands = new NativeArray<OverlapCapsuleCommand>(overlaps, Allocator.TempJob);
			var overlapResults = new NativeArray<ColliderHit>(overlaps * MaxHits, Allocator.TempJob);
			var castCommands = new NativeArray<CapsulecastCommand>(casts, Allocator.TempJob);
			var castResults = new NativeArray<RaycastHit>(casts * MaxHits, Allocator.TempJob);
			var rayCommands = new NativeArray<RaycastCommand>(rays, Allocator.TempJob);
			var rayResults = new NativeArray<RaycastHit>(rays * MaxHits, Allocator.TempJob);
			try
			{
				int o = 0, c = 0, r = 0;
				for (int i = 0; i < queries.Count; ++i)
				{
					Query q = queries[i];
					var parameters = new QueryParameters(q.Mask, false, q.Triggers, backfaces);
					switch (q.Kind)
					{
						case Kind.Overlap:
							overlapCommands[o++] = new OverlapCapsuleCommand(q.Scene, q.A, q.B, q.Radius, parameters);
							break;
						case Kind.Capsulecast:
							castCommands[c++] = new CapsulecastCommand(q.Scene, q.A, q.B, q.Radius, q.Direction, parameters, q.Distance);
							break;
						default:
							rayCommands[r++] = new RaycastCommand(q.Scene, q.A, q.Direction, parameters, q.Distance);
							break;
					}
				}

				long started = Stopwatch.GetTimestamp();
				JobHandle overlapJob = OverlapCapsuleCommand.ScheduleBatch(overlapCommands, overlapResults, 8, MaxHits);
				JobHandle castJob = CapsulecastCommand.ScheduleBatch(castCommands, castResults, 8, MaxHits);
				JobHandle rayJob = RaycastCommand.ScheduleBatch(rayCommands, rayResults, 8, MaxHits);
				JobHandle.CombineDependencies(overlapJob, castJob, rayJob).Complete();
				BatchMilliseconds += (Stopwatch.GetTimestamp() - started) * 1000d / Stopwatch.Frequency;

				o = c = r = 0;
				for (int i = 0; i < queries.Count; ++i)
				{
					Query q = queries[i];
					Compared++;
					CountedByKind[(int)q.Kind]++;
					if (q.HitCount >= MaxHits)
					{
						FullBuffer++;
					}
					switch (q.Kind)
					{
						case Kind.Overlap:
							// Overlaps have no distance: the motor sees what the query returned.
							Verdict overlap = CompareOverlap(q, overlapResults, o++ * MaxHits, MaxHits);
							Tally(overlap, q, false);
							Tally(overlap, q, true);
							break;
						case Kind.Capsulecast:
							Tally(CompareHits(q, castResults, c * MaxHits, MaxHits, false), q, false);
							Tally(CompareHits(q, castResults, c++ * MaxHits, MaxHits, true), q, true);
							break;
						default:
							Tally(CompareHits(q, rayResults, r * MaxHits, MaxHits, false), q, false);
							Tally(CompareHits(q, rayResults, r++ * MaxHits, MaxHits, true), q, true);
							break;
					}
				}
			}
			finally
			{
				overlapCommands.Dispose();
				overlapResults.Dispose();
				castCommands.Dispose();
				castResults.Dispose();
				rayCommands.Dispose();
				rayResults.Dispose();
			}
		}

		private enum Verdict { Identical, Reordered, Differ }

		/// <summary>Queries compared, by kind (overlap, capsulecast, raycast).</summary>
		public static readonly long[] CountedByKind = new long[3];
		/// <summary>Raw differences, by kind.</summary>
		public static readonly long[] DifferByKind = new long[3];
		/// <summary>
		/// The motor's view: every sweep and raycast filter drops hits at distance 0 or less (shapes already touching at the
		/// start) before using them, so a batch that leaves only those out changes nothing the motor does.
		/// </summary>
		public static long MotorIdentical, MotorReordered, MotorDiffer;
		/// <summary>Differences in the motor's view, by kind.</summary>
		public static readonly long[] MotorDifferByKind = new long[3];
		/// <summary>The first difference in the motor's view, by kind; null when none.</summary>
		public static readonly string[] FirstMotorDifference = new string[3];

		private static void Tally(Verdict verdict, Query q, bool motorView)
		{
			switch (verdict)
			{
				case Verdict.Identical:
					if (motorView) MotorIdentical++; else Identical++;
					break;
				case Verdict.Reordered:
					if (motorView) MotorReordered++; else Reordered++;
					break;
				default:
					string described = $"{q.Kind} from {q.A} r {q.Radius} dir {q.Direction} dist {q.Distance} mask {q.Mask}: {lastDetail}";
					if (motorView)
					{
						MotorDiffer++;
						MotorDifferByKind[(int)q.Kind]++;
						FirstMotorDifference[(int)q.Kind] ??= described;
					}
					else
					{
						Differ++;
						DifferByKind[(int)q.Kind]++;
						FirstDifference ??= described;
					}
					break;
			}
		}

		private static string lastDetail;

		/// <summary>Whether a hit is compared: every hit, or in the motor's view only those past distance 0.</summary>
		private static bool Kept(RaycastHit hit, bool motorView) => !motorView || hit.distance > 0f;

		private static Verdict CompareOverlap(Query q, NativeArray<ColliderHit> results, int start, int maxHits)
		{
			int count = 0;
			while (count < maxHits && !ReferenceEquals(results[start + count].collider, null))
			{
				count++;
			}
			if (count != q.HitCount)
			{
				lastDetail = $"immediate found {q.HitCount}, batch {count}";
				return Verdict.Differ;
			}
			bool ordered = true;
			for (int i = 0; i < count; ++i)
			{
				if (!ReferenceEquals(results[start + i].collider, colliders[q.HitStart + i]))
				{
					ordered = false;
					break;
				}
			}
			if (ordered)
			{
				return Verdict.Identical;
			}
			for (int i = 0; i < count; ++i)
			{
				Collider wanted = colliders[q.HitStart + i];
				bool found = false;
				for (int j = 0; j < count && !found; ++j)
				{
					found = ReferenceEquals(results[start + j].collider, wanted);
				}
				if (!found)
				{
					lastDetail = $"{(wanted != null ? wanted.name : "null")} only in the immediate result";
					return Verdict.Differ;
				}
			}
			return Verdict.Reordered;
		}

		private static readonly List<RaycastHit> keptImmediate = new List<RaycastHit>();
		private static readonly List<RaycastHit> keptBatch = new List<RaycastHit>();

		/// <summary>
		/// Compares a sweep's or raycast's hits: all of them, or (<paramref name="motorView"/>) only those the motor keeps.
		/// </summary>
		private static Verdict CompareHits(Query q, NativeArray<RaycastHit> results, int start, int maxHits, bool motorView)
		{
			keptImmediate.Clear();
			keptBatch.Clear();
			for (int i = 0; i < q.HitCount; ++i)
			{
				if (Kept(hits[q.HitStart + i], motorView))
				{
					keptImmediate.Add(hits[q.HitStart + i]);
				}
			}
			for (int i = 0; i < maxHits && !ReferenceEquals(results[start + i].collider, null); ++i)
			{
				if (Kept(results[start + i], motorView))
				{
					keptBatch.Add(results[start + i]);
				}
			}
			int count = keptBatch.Count;
			if (count != keptImmediate.Count)
			{
				lastDetail = $"immediate found {keptImmediate.Count} ({Distances(keptImmediate)}), batch {count} ({Distances(keptBatch)})";
				return Verdict.Differ;
			}
			bool ordered = true;
			for (int i = 0; i < count; ++i)
			{
				if (!Same(keptBatch[i], keptImmediate[i]))
				{
					ordered = false;
					break;
				}
			}
			if (ordered)
			{
				return Verdict.Identical;
			}
			for (int i = 0; i < count; ++i)
			{
				RaycastHit wanted = keptImmediate[i];
				bool found = false;
				for (int j = 0; j < count && !found; ++j)
				{
					found = Same(keptBatch[j], wanted);
				}
				if (!found)
				{
					lastDetail = $"hit on {(wanted.collider != null ? wanted.collider.name : "null")} at {wanted.distance:R} {Exactly(wanted.point)} n {Exactly(wanted.normal)} only in the immediate result" +
						(count > 0 ? $"; batch's first {(keptBatch[0].collider != null ? keptBatch[0].collider.name : "null")} at {keptBatch[0].distance:R} {Exactly(keptBatch[0].point)} n {Exactly(keptBatch[0].normal)}" : "");
					return Verdict.Differ;
				}
			}
			return Verdict.Reordered;
		}

		private static string Distances(List<RaycastHit> list)
		{
			var text = new System.Text.StringBuilder();
			for (int i = 0; i < list.Count; ++i)
			{
				text.Append(i == 0 ? "" : ", ").Append(list[i].collider != null ? list[i].collider.name : "null").Append(" at ").Append(list[i].distance.ToString("R"));
			}
			return text.ToString();
		}

		private static string Exactly(Vector3 v) => $"({v.x:R}, {v.y:R}, {v.z:R})";

		/// <summary>Bit for bit: Vector3's == is approximate, and prediction needs the exact answer.</summary>
		private static bool Same(RaycastHit a, RaycastHit b) =>
			ReferenceEquals(a.collider, b.collider) && a.distance == b.distance && Exact(a.point, b.point) && Exact(a.normal, b.normal);

		private static bool Exact(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;

		/// <summary>One line for a report; null when the shadow never ran.</summary>
		public static string Describe()
		{
			string other = DescribeOther?.Invoke();
			if (Ticks == 0)
			{
				return other;
			}
			var text = new System.Text.StringBuilder();
			text.Append($"Batch shadow: {Compared} motor queries over {Ticks} ticks ({ByKind(CountedByKind)}). Raw: {Identical} identical, ")
				.Append($"{Reordered} same hits in another order, {Differ} different ({ByKind(DifferByKind)}). As the motor filters ")
				.Append($"(hits past distance 0): {MotorIdentical} identical, {MotorReordered} reordered, {MotorDiffer} different ")
				.Append($"({ByKind(MotorDifferByKind)}). {FullBuffer} filled the buffer; batches took {BatchMilliseconds / Ticks:0.00} ms a tick for ")
				.Append($"{(double)Compared / Ticks:0} queries ({Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount} workers).");
			if (FirstDifference != null)
			{
				text.Append($" First raw difference: {FirstDifference}.");
			}
			for (int kind = 0; kind < FirstMotorDifference.Length; ++kind)
			{
				if (FirstMotorDifference[kind] != null)
				{
					text.Append($" First motor-view {(Kind)kind} difference: {FirstMotorDifference[kind]}.");
				}
			}
			if (other != null)
			{
				text.Append('\n').Append(other);
			}
			return text.ToString();
		}

		private static string ByKind(long[] counts) => $"overlaps {counts[0]}, capsulecasts {counts[1]}, raycasts {counts[2]}";
	}
}
