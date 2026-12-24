using System;
using System.Reflection;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Coverage for the rewind that makes aimed and projectile abilities accurate at high latency.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Without compensation a hit resolves against where a character is now, while the shooter aimed
	/// at where it was rendered — its interpolation buffer plus its own latency in the past. The
	/// measured gap runs from 0.45&#160;m on a same-city connection to 2.2&#160;m at 300&#160;ms,
	/// against ability hitboxes authored at half a metre, so at any real latency the shooter's aim
	/// and the server's answer are describing different worlds.
	/// </para>
	/// <para>
	/// These tests exercise the ring buffer's resolution and the arithmetic that decides how far
	/// back to look. They do not stand up two networked peers, so they establish that the mechanism
	/// resolves the right tick and returns characters afterwards — not that it feels right in a live
	/// session.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class LagCompensationTests
	{
		private GameObject go;
		private CharacterPositionHistory history;
		private MethodInfo allocate;
		private MethodInfo record;

		[SetUp]
		public void CreateHistory()
		{
			go = new GameObject("HistoryTest");
			go.AddComponent<BoxCollider>();
			history = go.AddComponent<CharacterPositionHistory>();

			Type t = typeof(CharacterPositionHistory);
			allocate = t.GetMethod("AllocateBuffer", BindingFlags.Instance | BindingFlags.NonPublic);
			record = t.GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);

			LogAssert.IsNotNull(allocate, "AllocateBuffer must exist; the ring is allocated through it.");
			LogAssert.IsNotNull(record, "Record must exist; the ring is written through it.");
		}

		[TearDown]
		public void DestroyHistory()
		{
			LagCompensationRegistryClear();
			if (go != null)
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		private static void LagCompensationRegistryClear()
		{
			MethodInfo clear = typeof(LagCompensationRegistry)
				.GetMethod("Clear", BindingFlags.Static | BindingFlags.NonPublic);
			clear?.Invoke(null, null);
		}

		private void Allocate(int ticks) => allocate.Invoke(history, new object[] { ticks });

		private void Record(uint tick, Vector3 position)
			=> record.Invoke(history, new object[] { tick, position, Quaternion.identity });

		/// <summary>Records a straight-line walk, one tick per metre travelled at <paramref name="speed"/>.</summary>
		private void RecordWalk(uint firstTick, int ticks, float speed, float tickDelta)
		{
			for (int i = 0; i < ticks; i++)
			{
				Record(firstTick + (uint)i, new Vector3(0f, 0f, speed * tickDelta * i));
			}
		}

		#region Ring buffer.

		/// <summary>
		/// Starting a pooled character again with the same rewind window reuses its ring rather than
		/// allocating a new one on every spawn, and the reused ring starts empty.
		/// </summary>
		[Test]
		public void History_ReallocatingTheSameWindow_ReusesTheRingEmpty()
		{
			FieldInfo bufferField = typeof(CharacterPositionHistory).GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(bufferField, "The ring is held in the 'buffer' field.");

			Allocate(16);
			object first = bufferField.GetValue(history);
			Record(100, new Vector3(0f, 0f, 1f));
			LogAssert.IsTrue(history.TryResolve(100, out _), "A recorded tick resolves before the restart.");

			Allocate(16);
			LogAssert.IsTrue(ReferenceEquals(first, bufferField.GetValue(history)), "The same window must reuse the same array.");
			LogAssert.IsFalse(history.TryResolve(100, out _), "A reused ring must start empty: nothing from the previous life resolves.");

			Allocate(24);
			LogAssert.IsFalse(ReferenceEquals(first, bufferField.GetValue(history)), "A different window needs a ring of its own length.");
		}

		/// <summary>
		/// The box a rewind is culled by holds every position in the ring at every moment, whatever the ring's length, and lets
		/// a position go within a block of it leaving the ring.
		/// </summary>
		[Test]
		public void RecordedBox_HoldsEveryPositionInTheRing_AndLetsOldOnesGo()
		{
			foreach (int length in new[] { 5, 8, 16, 21, 48 })
			{
				Allocate(length);
				LogAssert.IsFalse(history.TryGetRecordedBox(out _, out _), "an empty ring has no box");
				var random = new System.Random(length);
				var recorded = new System.Collections.Generic.List<Vector3>();
				for (int i = 0; i < length * 4; i++)
				{
					// Walking steadily, so what has left the ring is behind the box.
					var position = new Vector3(i + (float)random.NextDouble(), (float)random.NextDouble() * 9f - 4f, -i * 0.5f);
					recorded.Add(position);
					Record(100u + (uint)i, position);
					LogAssert.IsTrue(history.TryGetRecordedBox(out Vector3 min, out Vector3 max), "recorded");
					for (int j = System.Math.Max(0, i + 1 - length); j <= i; j++)
					{
						Vector3 p = recorded[j];
						LogAssert.IsTrue(p.x >= min.x && p.y >= min.y && p.z >= min.z && p.x <= max.x && p.y <= max.y && p.z <= max.z,
							$"ring of {length}, after {i + 1} records: position {j} is outside the box.");
					}
					int oldestKept = System.Math.Max(0, i + 1 - length - 8);
					LogAssert.IsTrue(min.x >= oldestKept, $"ring of {length}, after {i + 1} records: the box still reaches back to {min.x}.");
				}
			}
			Allocate(48);
			LogAssert.IsFalse(history.TryGetRecordedBox(out _, out _), "a ring started again has no box");
			Record(900u, new Vector3(7f, 7f, 7f));
			LogAssert.IsTrue(history.TryGetRecordedBox(out Vector3 only, out Vector3 same) && only == same && only == new Vector3(7f, 7f, 7f),
				"nothing of the last life is in the box");
		}

		/// <summary>The box kept between asks is exactly the one put together from the blocks, after every record and every ask pattern.</summary>
		[Test]
		public void RecordedBox_Kept_IsExactlyTheBoxOfTheBlocks()
		{
			const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
			FieldInfo blockMinField = typeof(CharacterPositionHistory).GetField("blockMin", hidden);
			FieldInfo blockMaxField = typeof(CharacterPositionHistory).GetField("blockMax", hidden);
			FieldInfo replacedMinField = typeof(CharacterPositionHistory).GetField("replacedMin", hidden);
			FieldInfo replacedMaxField = typeof(CharacterPositionHistory).GetField("replacedMax", hidden);
			foreach (int length in new[] { 5, 8, 16, 21, 48 })
			{
				Allocate(length);
				var random = new System.Random(length * 3);
				for (int i = 0; i < length * 5; i++)
				{
					var position = new Vector3((float)random.NextDouble() * 200f - 100f, (float)random.NextDouble() * 20f, (float)random.NextDouble() * 200f - 100f);
					Record(100u + (uint)i, position);
					// Asked on some records only, so the kept box is grown across records it was not asked about too.
					if (random.Next(3) == 0)
					{
						continue;
					}
					var blockMin = (Vector3[])blockMinField.GetValue(history);
					var blockMax = (Vector3[])blockMaxField.GetValue(history);
					Vector3 expectedMin = (Vector3)replacedMinField.GetValue(history);
					Vector3 expectedMax = (Vector3)replacedMaxField.GetValue(history);
					for (int b = 0; b < blockMin.Length; b++)
					{
						expectedMin = Vector3.Min(expectedMin, blockMin[b]);
						expectedMax = Vector3.Max(expectedMax, blockMax[b]);
					}
					LogAssert.IsTrue(history.TryGetRecordedBox(out Vector3 min, out Vector3 max), "recorded");
					LogAssert.IsTrue(min == expectedMin && max == expectedMax && min.Equals(expectedMin) && max.Equals(expectedMax),
						$"ring of {length}, after {i + 1} records: kept {min}..{max}, blocks {expectedMin}..{expectedMax}.");
				}
			}
		}

		/// <summary>How far a body reaches is read again when it is told the body changed, and by itself within a second or so.</summary>
		[Test]
		public void BodyReach_IsReadAgain_WhenTheBodyChangesSize()
		{
			// One capsule on the root, as every character is built.
			UnityEngine.Object.DestroyImmediate(go.GetComponent<BoxCollider>());
			CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
			capsule.radius = 0.5f;
			capsule.height = 2f;
			float standing = history.BodyReach();
			LogAssert.IsTrue(standing >= 1f && standing < 10f, $"a person's reach, got {standing}");

			capsule.height = 6f;
			history.ForgetBodyReach();
			float tall = history.BodyReach();
			LogAssert.IsTrue(tall > standing + 1f, "told of the change, it is read at once");

			capsule.height = 2f;
			float untold = tall;
			for (int i = 0; i < 40; i++)
			{
				untold = history.BodyReach();
			}
			LogAssert.IsTrue(Mathf.Approximately(untold, standing), "untold, it is read again before long");
		}

		/// <summary>A crouch inside the motor step tells the history from a worker thread, where no engine call may be made.</summary>
		[Test]
		public void CrouchingOnAWorkerThread_TellsTheHistory()
		{
			KCCController controller = go.AddComponent<KCCController>();
			controller.Motor = go.AddComponent<KinematicCharacterController.KinematicCharacterMotor>();
			controller.PositionHistory = history;
			FieldInfo held = typeof(KinematicCharacterController.KinematicCharacterMotor).GetField("_holdUnityWrites", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(held, "The motor holds its engine writes back while it is stepped off the main thread.");
			held.SetValue(controller.Motor, true);
			history.BodyReach();
			FieldInfo uses = typeof(CharacterPositionHistory).GetField("bodyReachUses", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsTrue((int)uses.GetValue(history) > 0, "the reach is kept");

			MethodInfo resize = typeof(KCCController).GetMethod("ApplyCapsuleDimensions", BindingFlags.Instance | BindingFlags.NonPublic);
			System.Exception thrown = null;
			var worker = new System.Threading.Thread(() =>
			{
				try
				{
					resize.Invoke(controller, new object[] { true });
				}
				catch (System.Exception ex)
				{
					thrown = ex;
				}
			});
			worker.Start();
			worker.Join();
			LogAssert.IsNull(thrown, $"off the main thread: {thrown}");
			LogAssert.AreEqual(0, (int)uses.GetValue(history), "the next reach is read again");
			held.SetValue(controller.Motor, false);
		}

		/// <summary>
		/// A recorded tick resolves to the position that was recorded for it.
		/// </summary>
		[Test]
		public void History_ResolvesARecordedTick_Exactly()
		{
			Allocate(16);
			for (uint i = 0; i < 10; i++)
			{
				Record(100 + i, new Vector3(0f, 0f, i));
			}

			LogAssert.IsTrue(history.TryResolve(105, out CharacterPositionHistory.Snapshot s),
				"Tick 105 was recorded and must resolve.");
			LogAssert.IsTrue(Mathf.Abs(s.Position.z - 5f) < 0.001f,
				$"Tick 105 was recorded at z=5 but resolved to z={s.Position.z}.");
		}

		/// <summary>
		/// The ring evicts oldest-first, clamps a tick a little past the window, and refuses one
		/// wildly past it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The two out-of-window cases answer different questions and must not share an answer.
		/// </para>
		/// <para>
		/// <b>A little past the window is a real client that is simply slower than the recording.</b>
		/// Refusing it was a cliff, not a defence: the ceiling on how far back anybody can shoot is
		/// the recording itself, and an attacker reaches that ceiling by claiming a value just INSIDE
		/// the window — which was always accepted. Refusing only rejected claims that overshot, and
		/// those buy strictly less, so the rule deterred nobody and cut off honest high-latency
		/// players entirely.
		/// </para>
		/// <para>
		/// <b>Wildly past it is a tick-domain error</b>, and clamping that would hand back a
		/// real-looking pose for a tick nobody recorded. See
		/// <see cref="History_AndCompensationAnchor_ShareOneTickDomain"/>, which is the test that
		/// depends on this half.
		/// </para>
		/// </remarks>
		[Test]
		public void History_EvictsOldest_ClampsNearMissesAndRefusesFarOnes()
		{
			Allocate(8);
			for (uint i = 0; i < 20; i++)
			{
				Record(100 + i, new Vector3(0f, 0f, i));
			}

			LogAssert.AreEqual(8, history.Capacity, "The ring must not grow past its allocation.");
			LogAssert.AreEqual(8, history.RecordedTicks, "A saturated ring holds exactly its capacity.");

			// Oldest held is 112 (ticks 112..119). 100 is 12 ticks past it, inside one window of grace.
			LogAssert.IsTrue(history.TryResolve(100, out CharacterPositionHistory.Snapshot clamped),
				"Tick 100 has been evicted but is within one window of the oldest sample, so it must " +
				"clamp rather than decline — refusing it is the cliff that cut off high-ping players.");
			LogAssert.IsTrue(Mathf.Abs(clamped.Position.z - 12f) < 0.001f,
				$"A clamped resolve must return the OLDEST held sample (z=12), not z={clamped.Position.z}.");

			LogAssert.IsFalse(history.TryResolve(50, out _),
				"Tick 50 is more than one window past the oldest sample. Nothing a latency claim can " +
				"produce reaches that far — only a tick-domain error does — so it must be refused.");

			LogAssert.IsTrue(history.TryResolve(115, out CharacterPositionHistory.Snapshot recent),
				"A tick still inside the window must resolve.");
			LogAssert.IsTrue(Mathf.Abs(recent.Position.z - 15f) < 0.001f,
				$"Tick 115 was recorded at z=15 but resolved to z={recent.Position.z}.");
		}

		/// <summary>
		/// Asking for the present or the future resolves to the newest sample.
		/// </summary>
		[Test]
		public void History_ResolvesFutureTicks_ToThePresent()
		{
			Allocate(16);
			for (uint i = 0; i < 5; i++)
			{
				Record(100 + i, new Vector3(0f, 0f, i));
			}

			LogAssert.IsTrue(history.TryResolve(999, out CharacterPositionHistory.Snapshot s),
				"A future tick must resolve rather than fail.");
			LogAssert.IsTrue(Mathf.Abs(s.Position.z - 4f) < 0.001f,
				"A future tick must resolve to the newest recorded position, not extrapolate.");
		}

		#endregion

		#region What compensation actually buys.

		/// <summary>
		/// The error a rewind removes, across the latency range the design targets.
		/// </summary>
		/// <remarks>
		/// The result this whole mechanism exists for. A character walking in a straight line is
		/// recorded per tick; the test then compares where an uncompensated query would find it
		/// (its live position) against where the shooter saw it, and against what the rewind
		/// resolves. The residual is interpolation error within a tick, not latency error.
		/// </remarks>
		[Test]
		public void Measure_RewindRemovesLatencyError_UpTo300ms()
		{
			const float tickDelta = 1f / 30f;
			const float speed = 6f;
			const uint firstTick = 1000;
			const int ticks = 40;

			Allocate(64);
			RecordWalk(firstTick, ticks, speed, tickDelta);

			uint nowTick = firstTick + (uint)ticks - 1;
			float livePosition = speed * tickDelta * (ticks - 1);

			TestContext.WriteLine("MEASURE peer walking a straight line at 6 m/s, 30Hz history");

			foreach (int oneWayMs in new[] { 8, 20, 40, 75, 130, 200, 300 })
			{
				// What the shooter saw: interpolation buffer plus one-way latency, in ticks.
				uint staleTicks = (uint)Mathf.RoundToInt(
					(oneWayMs / 1000f + LagCompensationTick.SpectatorInterpolationTicks * tickDelta) / tickDelta);
				uint rewindTick = nowTick - staleTicks;

				float whatShooterSaw = speed * tickDelta * (rewindTick - firstTick);
				float uncompensatedError = Mathf.Abs(livePosition - whatShooterSaw);

				LogAssert.IsTrue(history.TryResolve(rewindTick, out CharacterPositionHistory.Snapshot s),
					$"History must cover a {oneWayMs}ms rewind; it is sized for the design's 300ms target.");
				float compensatedError = Mathf.Abs(s.Position.z - whatShooterSaw);

				TestContext.WriteLine(
					$"MEASURE one-way {oneWayMs,3}ms -> uncompensated error {uncompensatedError:F2}m, " +
					$"after rewind {compensatedError:F3}m");

				LogAssert.IsTrue(compensatedError < 0.01f,
					$"At {oneWayMs}ms the rewind left {compensatedError:F3}m of error; it should resolve " +
					"to the recorded position almost exactly.");
			}

			LogAssert.IsTrue(history.Capacity >= 30,
				"The default window must cover 300ms at 30Hz with margin, or the target latency is unreachable.");
		}

		/// <summary>
		/// Sub-tick positions interpolate between the bracketing samples rather than snapping.
		/// </summary>
		/// <remarks>
		/// Matters because a client's view offset is rarely a whole number of ticks. Snapping to the
		/// nearest recorded sample would leave up to one tick of error — 0.2&#160;m at 6&#160;m/s and
		/// 30&#160;Hz, which is most of a hitbox.
		/// </remarks>
		[Test]
		public void History_InterpolatesBetweenRecordedTicks()
		{
			Allocate(16);
			Record(100, new Vector3(0f, 0f, 0f));
			Record(110, new Vector3(0f, 0f, 10f));

			LogAssert.IsTrue(history.TryResolve(105, out CharacterPositionHistory.Snapshot s),
				"A tick between two samples must resolve.");
			LogAssert.IsTrue(Mathf.Abs(s.Position.z - 5f) < 0.001f,
				$"Tick 105 sits midway between z=0 and z=10 and must resolve to z=5, got z={s.Position.z}.");
		}

		#endregion

		#region Rewind scope safety.

		/// <summary>
		/// A rewind scope restores the character even when the body throws.
		/// </summary>
		/// <remarks>
		/// The reason the API is a scope and not a pair of calls. A query that throws mid-rewind
		/// without restoring would strand every character in the scene at a past position — the
		/// server would then simulate, record and broadcast from there, turning a transient error
		/// into permanent corruption.
		/// </remarks>
		[Test]
		public void RewindScope_RestoresEvenWhenTheBodyThrows()
		{
			Allocate(16);
			for (uint i = 0; i < 10; i++)
			{
				Record(100 + i, new Vector3(0f, 0f, i));
			}

			go.transform.position = new Vector3(0f, 0f, 9f);
			Vector3 live = go.transform.position;

			MethodInfo rewind = typeof(CharacterPositionHistory)
				.GetMethod("Rewind", BindingFlags.Instance | BindingFlags.NonPublic);
			MethodInfo restore = typeof(CharacterPositionHistory)
				.GetMethod("Restore", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(rewind, "Rewind must exist.");
			LogAssert.IsNotNull(restore, "Restore must exist.");

			try
			{
				bool moved = (bool)rewind.Invoke(history, new object[] { new RewindTarget(103u) });
				LogAssert.IsTrue(moved, "Rewinding to a recorded tick must displace the transform.");
				LogAssert.IsTrue(Mathf.Abs(go.transform.position.z - 3f) < 0.001f,
					$"Rewound to tick 103 the transform should sit at z=3, got z={go.transform.position.z}.");
				throw new InvalidOperationException("simulated query failure");
			}
			catch (InvalidOperationException)
			{
				// The scope's finally does this in production; done explicitly here.
				restore.Invoke(history, null);
			}

			LogAssert.IsTrue((go.transform.position - live).sqrMagnitude < 1e-6f,
				$"The character must return to its live position, got {go.transform.position} vs {live}.");
			LogAssert.IsTrue(!history.IsRewound, "The rewound flag must clear on restore.");
		}

		/// <summary>
		/// Recording is suppressed while displaced.
		/// </summary>
		/// <remarks>
		/// Without this a tick boundary landing inside a rewind scope would write the rewound
		/// position into history as though the character had really been there, and every later
		/// rewind would compound the error.
		/// </remarks>
		[Test]
		public void History_DoesNotRecord_WhileRewound()
		{
			Allocate(16);
			for (uint i = 0; i < 5; i++)
			{
				Record(100 + i, new Vector3(0f, 0f, i));
			}
			int before = history.RecordedTicks;

			MethodInfo rewind = typeof(CharacterPositionHistory)
				.GetMethod("Rewind", BindingFlags.Instance | BindingFlags.NonPublic);
			MethodInfo recordTick = typeof(CharacterPositionHistory)
				.GetMethod("RecordTick", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(recordTick, "RecordTick must exist.");

			go.transform.position = new Vector3(0f, 0f, 4f);
			rewind.Invoke(history, new object[] { new RewindTarget(101u) });

			recordTick.Invoke(history, null);

			LogAssert.AreEqual(before, history.RecordedTicks,
				"A tick that fires while the character is displaced must not be recorded.");
		}

		#endregion

		#region Compensation arithmetic.

		/// <summary>
		/// The history is keyed in the same tick domain the rewind measures back from.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is the invariant the whole subsystem rests on, and it was broken silently. The
		/// anchor was taken from <c>CharacterPredictionController.CurrentReplicateTickSnapshot</c>,
		/// which on the server is the OWNING CLIENT'S own tick — an
		/// unsynchronised counter that restarts at zero when that client connects, while the history
		/// is keyed by the server's own tick, which has been running since the process started.
		/// </para>
		/// <para>
		/// The failure has no symptom at the call site. Every <c>TryResolve</c> declines, so every
		/// <c>Rewind</c> declines, so <c>LagCompensationRegistry.Rewind</c> hands back an inactive
		/// scope and the query runs against live positions — the exact behaviour compensation exists
		/// to remove, reached without a single log line. This pins the two domains to one function
		/// so they cannot be edited apart again.
		/// </para>
		/// </remarks>
		[Test]
		public void History_AndCompensationAnchor_ShareOneTickDomain()
		{
			/* A server that has been up for two hours at 30 tps, which is unremarkable, and a client
			 * that connected a minute ago. Those are the two numbers that used to be subtracted from
			 * each other. */
			const uint serverTickNow = 216_000u;
			const uint clientDomainTick = 1_800u;

			Allocate(16);
			for (uint i = 0; i < 16; i++)
			{
				Record(serverTickNow - 15u + i, new Vector3(0f, 0f, i));
			}

			// The server's own domain resolves, and resolves to the sample that was recorded for it.
			LogAssert.IsTrue(
				history.TryResolve(new RewindTarget(serverTickNow - 2u), out CharacterPositionHistory.Snapshot inDomain),
				"A target measured back from the server's tick must resolve; this is the normal path.");
			LogAssert.IsTrue(Mathf.Abs(inDomain.Position.z - 13f) < 0.001f,
				$"Expected the sample recorded for tick {serverTickNow - 2u} (z=13) but resolved to z={inDomain.Position.z}.");

			/* The owning client's domain does not, and must not be quietly clamped to the oldest
			 * sample either — that would hand back a real-looking pose for a tick nobody recorded,
			 * turning a dead subsystem into a silently wrong one.
			 *
			 * This is the half of the out-of-window rule that survives the clamp added for
			 * high-latency clients: a near miss clamps, but a domain error overshoots by the
			 * client's entire uptime and is still refused. The separation is enormous and not a
			 * tuned threshold — see History_EvictsOldest_ClampsNearMissesAndRefusesFarOnes. */
			LogAssert.IsFalse(
				history.TryResolve(new RewindTarget(clientDomainTick), out _),
				"A target built from the owning client's replicate tick is not in this history's domain " +
				"and must be refused outright, not clamped.");

			TestContext.WriteLine(
				$"MEASURE server-domain anchor {serverTickNow} resolves; client-domain anchor {clientDomainTick} " +
				$"is {serverTickNow - clientDomainTick} ticks outside the window and is refused.");
		}

		/// <summary>
		/// <see cref="CharacterPositionHistory"/> stamps its samples with
		/// <see cref="LagCompensationTick.ServerTickDomain"/>, the same call the rewind anchors on.
		/// </summary>
		/// <remarks>
		/// Asserting the shared helper rather than the value it returns is the point: a future edit
		/// that reaches for another clock on one side only is what this is here to
		/// stop, and a value comparison would pass right up until the two peers differed.
		/// </remarks>
		[Test]
		public void RecordTick_StampsThroughTheSharedDomainHelper()
		{
			string source = ProjectFiles.ReadAllText(
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/LagCompensation/CharacterPositionHistory.cs");

			LogAssert.IsTrue(source.Contains("LagCompensationTick.ServerTickDomain(networkLoopManager)"),
				"CharacterPositionHistory.RecordTick must key the ring through " +
				"LagCompensationTick.ServerTickDomain so it cannot drift out of the domain the rewind " +
				"anchors in. Reading another clock directly here is how that drift starts.");

			string tickSource = ProjectFiles.ReadAllText(
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/LagCompensation/LagCompensationTick.cs");

			LogAssert.IsFalse(tickSource.Contains("CurrentReplicateTickSnapshot"),
				"LagCompensationTick must not anchor on CurrentReplicateTickSnapshot. That value is the " +
				"owning client's tick and cannot index a history keyed by the server's — using it " +
				"disables compensation entirely, with nothing logged.");
		}

		/// <summary>
		/// Every hittable character prefab carries a history component.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Asset-level guard. The component was attached by editing prefab YAML directly, so this
		/// asserts the result imported as a live component rather than a missing script — a
		/// malformed block leaves <c>GetComponent</c> returning null while the file still contains
		/// the GUID and looks correct to a grep.
		/// </para>
		/// <para>
		/// It also catches the quieter failure: a character with no history is not an error, it just
		/// resolves uncompensated. Hits against it would be off by the shooter's full latency while
		/// everything else in the scene was accurate, which reads as "that one enemy feels wrong"
		/// rather than as a bug with an obvious cause.
		/// </para>
		/// </remarks>
		[Test]
		public void EveryCharacterPrefab_CarriesPositionHistory()
		{
			string[] roots =
			{
				"Assets/Prefabs/Shared/Entity/PlayableCharacters",
				"Assets/Prefabs/Shared/Entity/NPCs",
			};

			int checkedPrefabs = 0;

			foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", roots))
			{
				string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
				GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
				if (prefab == null)
				{
					continue;
				}

				// Only characters are rewound; props and spawners have no history to keep.
				if (prefab.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>() == null)
				{
					continue;
				}
				if (prefab.GetComponent<CharacterPredictionController>() == null)
				{
					continue;
				}

				checkedPrefabs++;
				/* Compared to null rather than passed to IsNotNull: the assert stringifies whatever it
				 * is given, and a networked script's ToString() may dereference spawn-time state that
				 * does not exist on a prefab asset, so a PASSING assert would throw while building its
				 * own message. */
				bool hasHistory = prefab.GetComponent<CharacterPositionHistory>() != null;
				LogAssert.IsTrue(hasHistory,
					$"'{prefab.name}' is a predicted character with no CharacterPositionHistory, so hits " +
					"against it resolve against live positions and are off by the shooter's full latency.");
			}

			TestContext.WriteLine($"MEASURE predicted character prefabs carrying position history: {checkedPrefabs}");
			LogAssert.IsTrue(checkedPrefabs > 0,
				"No predicted character prefab was found — this guard is not actually checking anything.");
		}

		#endregion

		#region View offset composition.

		/// <summary>
		/// The client's claim covers the FULL round trip, not half of it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The offset is subtracted from the server tick at which the replicate body RUNS. Two
		/// network trips separate that instant from the one the client built the input on: the state
		/// it was looking at travelled server → client, and the input travelled client → server.
		/// Half the round trip covered only the first, so every shot resolved against a world a
		/// one-way trip newer than the one the shooter aimed in — an error that grew with ping, on
		/// exactly the connections compensation exists for.
		/// </para>
		/// <para>
		/// Pinned against the source rather than by calling <c>KCCPlayer.ResolveViewOffset</c>, which is a
		/// private instance method on a networked script that needs a live connection to say anything at
		/// all. The arithmetic itself is one line and reverting it is one token.
		/// </para>
		/// </remarks>
		[Test]
		public void ViewOffset_UsesFullRoundTrip_NotHalf()
		{
			string source = ReadSource(
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");

			LogAssert.IsFalse(source.Contains("RoundTripTimeMilliseconds / 2") || source.Contains("RoundTripTimeMilliseconds * 0.5"),
				"KCCPlayer must not build the view offset from half the round trip. The anchor is the " +
				"tick the input RUNS on, so the input's own trip to the server is part of the gap " +
				"and both halves of the round trip count.");
			LogAssert.IsTrue(source.Contains("serverConnection.RoundTripTimeMilliseconds, networkLoopManager.TickDelta()"),
				"The view offset must be built from the full round trip.");
		}

		/// <summary>
		/// The client's claim is capped: an over-cap claim buys exactly what a claim at the cap buys.
		/// </summary>
		/// <remarks>
		/// <see cref="LagCompensationTick.MaximumCompensationTicks"/> bounds the attacker-controlled claim; the
		/// rewind is counted back from the server's own tick, which no client can move.
		/// </remarks>
		[Test]
		public void ViewOffset_CapsTheClaim()
		{
			const uint anchor = 100_000;
			byte overCap = (byte)(LagCompensationTick.MaximumCompensationTicks + 50);

			LogAssert.IsTrue(LagCompensationTick.ResolveAnchor(anchor, 5, 0, out RewindTarget five),
				"A claim of five ticks must resolve.");
			LogAssert.AreEqual(anchor - 5u, five.Tick, "The rewind is the client's claim.");

			LogAssert.IsTrue(
				LagCompensationTick.ResolveAnchor(anchor, overCap, 0, out RewindTarget target),
				"An over-cap claim must still resolve; it simply buys no more than the cap.");
			LogAssert.AreEqual(anchor - LagCompensationTick.MaximumCompensationTicks, target.Tick,
				"MaximumCompensationTicks must cap the client's claim.");

			LogAssert.IsTrue(
				LagCompensationTick.ResolveAnchor(anchor, (byte)LagCompensationTick.MaximumCompensationTicks,
					0, out RewindTarget atCap),
				"A claim exactly at the cap must resolve.");
			LogAssert.AreEqual(atCap.Tick, target.Tick,
				"A claim above the cap must buy exactly what a claim at the cap buys, and no more.");
		}

		/// <summary>
		/// The exact claim names the tick on screen: one tick before the state applied, plus the frame's place in the tick.
		/// </summary>
		/// <remarks>
		/// <para>
		/// An observed character's graphic slides from the previous tick's pose toward the applied one over the following
		/// tick, so between ticks the screen shows <c>applied - 1 + SubtickPercentage</c>. Claiming the applied tick itself
		/// rewound every target a whole tick less than the shooter saw.
		/// </para>
		/// <para>
		/// <c>KCCPlayer.ResolveViewTick</c> is a private instance method that reads the session's loop and the controller's
		/// applied tick, so its one line of arithmetic is pinned against the source and the rest is checked through the pure
		/// wire halves it feeds (<see cref="LagCompensationTick.EncodeViewTick"/> and the server's resolve).
		/// </para>
		/// </remarks>
		[Test]
		public void ExactViewClaim_IsTheTickBeforeTheAppliedState_PlusTheSubtick()
		{
			LogAssert.AreEqual(1u, KCCPlayer.ObservedSmoothingTicks, "the playable prefabs' graphical smoother slides over one tick");

			string source = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs").Replace("\r\n", "\n");
			LogAssert.IsTrue(source.Contains(
					"double drawn = controller.CurrentRemoteTick - (double)ObservedSmoothingTicks + networkLoopManager.SubtickPercentage;"),
				"ResolveViewTick claims the applied tick less the smoothing ticks, plus the frame's place in the tick.");

			// A client whose newest applied state is tick `applied`, a quarter of the way into the next tick.
			const uint serverNow = 5_000_000u;
			const uint applied = serverNow - 3u;
			const double subtick = 0.25;
			double drawn = applied - (double)KCCPlayer.ObservedSmoothingTicks + subtick;
			LagCompensationTick.EncodeViewTick(drawn, out ushort whole, out byte fraction);
			LogAssert.IsTrue(LagCompensationTick.ResolveExactViewTick(serverNow, whole, fraction, out RewindTarget target), "the claim resolves");
			LogAssert.IsTrue(Math.Abs(target.AsFractionalTick - drawn) < 1d / 254d,
				$"the server rewinds to the tick on screen ({target.AsFractionalTick}, drawn {drawn})");
			LogAssert.IsTrue(target.AsFractionalTick < applied - 0.5,
				"which is behind the applied state's tick, by the smoothing tick less the subtick");
		}

		/// <summary>
		/// A client holds observed state for exactly the ticks lag compensation assumes it does.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Run against an idle session (no transport started, so not a server): its system manager's playback delay is set
		/// to <see cref="LagCompensationTick.ClientStateBufferTicks"/>, whatever it was authored with, and setting it
		/// again changes nothing. The server and host case leaves the setting alone; that needs a started server and is
		/// pinned against the source instead.
		/// </para>
		/// </remarks>
		[Test]
		public void APureClient_HoldsObservedStateForTheTicksCompensationAssumes()
		{
			Assert.DoesNotThrow(() => LagCompensationTick.EnforceObservedPlaybackDelay(null), "no session is nothing to do");

			Nucleus.Managers.Core.CoreManager session = NucleusStandIns.IdleCoreManager();
			try
			{
				LogAssert.IsFalse(session.TransportManager.IsServerStarted, "an idle session is not a server");
				session.SystemManager.StateInterpolationTicks = 5;
				LagCompensationTick.EnforceObservedPlaybackDelay(session);
				LogAssert.AreEqual((byte)(LagCompensationTick.SpectatorInterpolationTicks - LagCompensationTick.TransportHoldTicks), session.SystemManager.StateInterpolationTicks,
					"a client draws its peers the ticks behind that the estimate and the history assume");
				LagCompensationTick.EnforceObservedPlaybackDelay(session);
				LogAssert.AreEqual((byte)(LagCompensationTick.SpectatorInterpolationTicks - LagCompensationTick.TransportHoldTicks), session.SystemManager.StateInterpolationTicks,
					"and calling it again, as every character start does, keeps it there");
			}
			finally
			{
				session.Deinitialize();
			}

			string tick = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/LagCompensation/LagCompensationTick.cs").Replace("\r\n", "\n");
			int enforce = tick.IndexOf("public static void EnforceObservedPlaybackDelay(CoreManager coreManager)", StringComparison.Ordinal);
			LogAssert.IsTrue(enforce > 0, "LagCompensationTick.EnforceObservedPlaybackDelay must exist");
			int guard = tick.IndexOf("coreManager.TransportManager.IsServerStarted", enforce, StringComparison.Ordinal);
			int write = tick.IndexOf("coreManager.SystemManager.StateInterpolationTicks = ticks;", enforce, StringComparison.Ordinal);
			LogAssert.IsTrue(guard > enforce && write > guard,
				"A server or host returns before the write: there the setting is the wait on a client's own states, which the exact claim measures.");

			string player = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs").Replace("\r\n", "\n");
			int start = player.IndexOf("public override void OnStartClient()", StringComparison.Ordinal);
			LogAssert.IsTrue(start > 0 && player.IndexOf("LagCompensationTick.EnforceObservedPlaybackDelay(base.NetworkManager);", start, StringComparison.Ordinal) > start,
				"every character start on a client enforces it");
		}

		private static string ReadSource(string relativePath)
		{
			string path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), relativePath);
			LogAssert.IsTrue(ProjectFiles.Exists(path), $"Expected source at {path}.");
			return ProjectFiles.ReadAllText(path);
		}

		#endregion
	}
}