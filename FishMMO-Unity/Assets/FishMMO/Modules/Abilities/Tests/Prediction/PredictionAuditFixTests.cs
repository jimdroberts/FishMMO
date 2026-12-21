using System.Collections.Generic;
using FishNet.Managing.Timing;
using FishNet.Object.Prediction;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using FishMMO.UnitTests.Harness;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The pure rules added by the eighth prediction audit (the Prediction README lists them): each is the smallest statement
	/// of a fix, tested without a server.
	/// </summary>
	public class PredictionAuditFixTests
	{
		// ── The tick an owner stamps on its input ─────────────────────────

		private const uint TickRate = 30;
		private const uint Window = TickRate * ReplicateTickGuard.WindowSeconds;
		private const uint Settle = TickRate * ReplicateTickGuard.SettleSeconds;
		private const uint CatchUp = TickRate * ReplicateTickGuard.CatchUpSeconds;

		private static bool Accept(ref ReplicateTickGuard guard, uint inputTick, uint serverTick)
		{
			return guard.Accept(inputTick, serverTick, Window, ReplicateTickGuard.CreepIntervalTicks, Settle, CatchUp);
		}

		/// <summary>
		/// An owner given the object on <paramref name = "begin"/> sends one input a tick from a few ticks after it; the inputs
		/// sent in the first <paramref name = "hitchTicks"/> reach the server <paramref name = "lateTicks"/> late, the rest on
		/// time. The server reads everything that has arrived, oldest first, and refuses what the guard refuses.
		/// </summary>
		private static int RefusedWhenLateAtFirst(ref ReplicateTickGuard guard, uint tickRate, uint begin, int lateTicks, int hitchTicks, int inputs)
		{
			uint window = tickRate * ReplicateTickGuard.WindowSeconds;
			uint settle = tickRate * ReplicateTickGuard.SettleSeconds;
			uint catchUp = tickRate * ReplicateTickGuard.CatchUpSeconds;
			const uint StampBase = 5000;
			const int StartAfterBegin = 5;
			SortedDictionary<uint, List<uint>> arrivals = new SortedDictionary<uint, List<uint>>();
			for (int k = 0; k < inputs; ++k)
			{
				uint at = (uint)(begin + StartAfterBegin + k + (k < hitchTicks ? lateTicks : 0));
				if (!arrivals.TryGetValue(at, out List<uint> stamps))
				{
					arrivals[at] = stamps = new List<uint>();
				}
				stamps.Add((uint)(StampBase + k));
			}
			uint lastRead = 0;
			int refused = 0;
			foreach (KeyValuePair<uint, List<uint>> read in arrivals)
			{
				read.Value.Sort();
				foreach (uint stamp in read.Value)
				{
					if (stamp <= lastRead)
					{
						continue;
					}
					if (!guard.Accept(stamp, read.Key, window, ReplicateTickGuard.CreepIntervalTicks, settle, catchUp))
					{
						refused++;
						continue;
					}
					lastRead = stamp;
				}
			}
			return refused;
		}

		/// <summary>
		/// The live defect: the client still hitching after its scene opened, so the inputs of its first second reached the
		/// server a second late, then on time. The reference was taken from that second and was low by the lateness, and
		/// every on-time input read as that far ahead: at 20 ticks a second, inputs 21 ticks late at first were refused every
		/// other tick for three and a half seconds, and 30 ticks late refused nearly everything for 25 s. Covered up to the
		/// window and the catch-up budget late (four seconds).
		/// </summary>
		[TestCase(10, 60)]
		[TestCase(21, 60)]
		[TestCase(25, 60)]
		[TestCase(30, 60)]
		[TestCase(40, 60)]
		[TestCase(60, 60)]
		[TestCase(21, 25)]
		[TestCase(21, 120)]
		[TestCase(21, 200)]
		[TestCase(30, 600)]
		[TestCase(70, 300)]
		[TestCase(79, 300)]
		public void InputsReadLateWhileTheStreamSettled_AreNotRefusedOnceOnTime(int lateTicks, int hitchTicks)
		{
			ReplicateTickGuard guard = default;
			guard.Begin(1000);
			int refused = RefusedWhenLateAtFirst(ref guard, 20, 1000, lateTicks, hitchTicks, hitchTicks + 1200);
			LogAssert.AreEqual(0, refused, $"inputs {lateTicks} ticks late for the first {hitchTicks} ticks, then on time: {refused} refused");
		}

		[Test]
		public void TheCatchUp_IsTheSameAtThirtyTicksASecond()
		{
			ReplicateTickGuard guard = default;
			guard.Begin(1000);
			int refused = RefusedWhenLateAtFirst(ref guard, TickRate, 1000, (int)(TickRate * 3 / 2), (int)TickRate * 2, 1800);
			LogAssert.AreEqual(0, refused, "a second and a half late while the stream settled, at 30 ticks a second");
		}

		/// <summary>
		/// A server stall: no tick runs for seconds, and the frame after runs every tick it owes. Incoming data is read on the
		/// first of them, so every input sent during the stall, on time, read as far ahead as the stall was long. Read against
		/// the tick real time has reached, they are where they always were, and the catch-up budget is not touched.
		/// </summary>
		[TestCase(2)]
		[TestCase(5)]
		[TestCase(20)]
		public void AServerStall_LeavesEveryInputSentDuringItAtItsUsualOffset(int stallSeconds)
		{
			ReplicateTickGuard guard = default;
			guard.Begin(990);
			uint input = 5000;
			uint server = 1000;
			for (; server < 1300; ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "steady");
			}
			// The stall: the owner keeps sending, nothing is read. The next frame owes every tick of it and one more.
			int owed = stallSeconds * (int)TickRate + 1;
			uint readTick = TimeManager.LastTickOfFrame(server, owed);
			for (int i = 0; i < owed; ++i)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, readTick), $"input {i} sent during a {stallSeconds} s stall was refused");
			}
			server += (uint)owed;
			for (int i = 0; i < 300; ++i, ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "steady after the stall");
			}
			LogAssert.AreEqual(0L, guard.CaughtUp, "the stall was carried by the real-time tick, not by the catch-up");
		}

		[Test]
		public void TheLastTickOfAFrame_IsTheTickRealTimeHasReached()
		{
			LogAssert.AreEqual(100u, TimeManager.LastTickOfFrame(100, 0), "a frame that runs no tick");
			LogAssert.AreEqual(100u, TimeManager.LastTickOfFrame(100, 1), "the usual frame");
			LogAssert.AreEqual(159u, TimeManager.LastTickOfFrame(100, 60), "a frame after a two-second stall at 30 ticks a second");
			LogAssert.AreEqual(3u, TimeManager.LastTickOfFrame(uint.MaxValue - 1, 6), "the counter wraps");
		}

		/// <summary>The catch-up is one budget for the whole stream, and it never lets the counter outrun real time.</summary>
		[Test]
		public void TheCatchUp_IsOneBudget_AndKeepsToRealTime()
		{
			ReplicateTickGuard guard = default;
			guard.Begin(500);
			// The first input read late: the owner's counter started on time, at the Begin.
			uint input = 5000;
			uint server = 1000;
			for (; server < 1100; ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "steady");
			}
			// Real time allows this owner up to 500 ticks more, the budget only CatchUp.
			LogAssert.IsTrue(Accept(ref guard, input + CatchUp, server++), "a jump the budget covers, inside real time");
			LogAssert.AreEqual((long)CatchUp, guard.CaughtUp, "the whole budget is spent");
			input += CatchUp + 1;
			LogAssert.IsFalse(Accept(ref guard, input + Window + 1, server), "and once spent it is gone");
			for (int i = 0; i < 300; ++i, ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "the honest stream at the raised reference");
			}

			// An owner whose counter started as its first input was read has no real time to catch up into.
			ReplicateTickGuard prompt = default;
			prompt.Begin(999);
			input = 5000;
			for (server = 1000; server < 1100; ++server)
			{
				LogAssert.IsTrue(Accept(ref prompt, input++, server), "steady");
			}
			LogAssert.IsFalse(Accept(ref prompt, input + Window + 2, server), "ahead of real time: the budget does not cover it");
			LogAssert.AreEqual(0L, prompt.CaughtUp);
		}

		/// <summary>
		/// The live defect: a long frame at world entry. The client catches up its ticks at once and the first input read is
		/// the oldest of the burst; anchored there, every input after it read as too far ahead and the character stood at
		/// the spawn point, pulled back to it by every correction.
		/// </summary>
		[TestCase(6)]
		[TestCase(10)]
		[TestCase(30)]
		public void ALongFrameAtWorldEntry_NeverLocksTheOwnerOut(int frameSeconds)
		{
			uint burst = (uint)(frameSeconds * TickRate);
			ReplicateTickGuard guard = default;
			const uint Spawned = 1000;
			guard.Begin(Spawned);
			// The client processed the spawn at the start of the long frame and caught up its ticks at its end.
			uint firstInput = 5000;
			uint read = Spawned + burst + 3;
			// The burst arrives over a few server ticks (pacing), oldest first.
			for (uint i = 0; i <= burst; ++i)
			{
				uint at = read + i * 4 / burst;
				LogAssert.IsTrue(Accept(ref guard, firstInput + i, at), $"{frameSeconds} s frame: burst input {i} of {burst} was refused");
			}
			// Then the steady stream: one input a tick, a few seconds of it, and the settling period passed.
			uint input = firstInput + burst + 1;
			for (uint s = read + 5; s < read + 5 + 30 * 20; ++s)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, s), $"{frameSeconds} s frame: the steady input read on server tick {s} was refused");
			}
		}

		[Test]
		public void WithoutABegin_AWholeBurstReadAtOnceIsAccepted()
		{
			ReplicateTickGuard guard = default;
			for (uint i = 0; i < 400; ++i)
			{
				LogAssert.IsTrue(Accept(ref guard, 5000u + i, 2000u), "every input read on the first server tick is one burst");
			}
			uint input = 5400;
			for (uint s = 2001; s < 2600; ++s)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, s));
			}
		}

		[Test]
		public void AnHonestOwner_IsNeverRefused_ThroughFreezesLatencyAndLateReads()
		{
			ReplicateTickGuard guard = default;
			guard.Begin(990);
			uint input = 5000;
			uint server = 1000;
			for (; server < 1600; ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "steady");
			}
			// The client freezes for eight seconds (a hidden tab), then catches its ticks up in one burst.
			server += 240;
			for (int i = 0; i < 240; ++i)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "a burst after a freeze reads low, never high");
			}
			// Two minutes of three seconds' extra latency, then it recovers.
			for (int i = 0; i < 3600; ++i, ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server + 90), "late reads");
			}
			for (int i = 0; i < 600; ++i, ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "a reference that followed the latency down refused the owner when it recovered");
			}
			// A counter that falls behind for good (a process suspended without catching up) is never refused.
			input -= 900;
			for (int i = 0; i < 300; ++i, ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server), "slow is never refused");
			}
		}

		[Test]
		public void ATickFarAhead_IsRefused_AndDoesNotBuyTheNextOnes()
		{
			ReplicateTickGuard guard = default;
			guard.Begin(990);
			uint input = 5000;
			uint server = 1000;
			for (; server < 1100; ++server)
			{
				LogAssert.IsTrue(Accept(ref guard, input++, server));
			}
			// A minute ahead: every cooldown and timed debuff on this character would have ended on the spot.
			LogAssert.IsFalse(Accept(ref guard, input + 1800u, server), "a tick the owner's clock cannot have reached is refused");
			LogAssert.IsTrue(Accept(ref guard, input++, server++), "and the honest input for that tick is still good: the forgery moved nothing");
			int accepted = 0;
			for (uint i = 0; i < 300; ++i, ++server)
			{
				if (Accept(ref guard, input + i + 1800u, server))
				{
					accepted++;
				}
			}
			LogAssert.AreEqual(0, accepted, "ten seconds of asking does not make a minute's jump acceptable");
		}

		[Test]
		public void ACounterRunFast_GainsTheWindowOnce_ThenTwoPercent()
		{
			ReplicateTickGuard guard = default;
			guard.Begin(999);
			uint input = 5000;
			LogAssert.IsTrue(Accept(ref guard, input, 1000u));
			uint lastAccepted = input;
			const uint Span = 30 * 600;
			for (uint server = 1001; server <= 1000 + Span; ++server)
			{
				input += 2;
				if (Accept(ref guard, input, server))
				{
					lastAccepted = input;
				}
				else
				{
					input = lastAccepted;
				}
			}
			long gained = (long)lastAccepted - 5000 - Span;
			long allowed = Window + Settle + Span / ReplicateTickGuard.CreepIntervalTicks + 2;
			// Rule 3 lets it no further: the counter was started as its first input was read, so real time leaves nothing to catch up into.
			LogAssert.IsTrue(gained <= allowed, $"ten minutes of running the counter at double speed gained {gained} ticks; the bound is {allowed}");
		}

		// ── Body heading over the shoulder ────────────────────────────────

		[Test]
		public void TheBodysTurnOverTheShoulder_IsTheSameSmallAngle_AtAnyPitch()
		{
			Vector3 drawn = new Vector3(0f, 1.5f, 0f);
			foreach (float pitch in new[] { 0f, 30f, 60f, 75f, 85f, 89f })
			{
				Quaternion view = Quaternion.Euler(pitch, 0f, 0f);
				Vector3 forward = view * Vector3.forward;
				// Over the shoulder: 0.55 m right, 0.2 m up, 2.5 m back.
				Vector3 camera = drawn + view * new Vector3(0.55f, 0.2f, -2.5f);
				// The crosshair rests on something very near (the ground at the character's feet).
				Vector3 body = AimConvergence.BodyPoint(camera, forward, drawn, 0.5f, drawn);
				Vector3 heading = AimConvergence.BodyHeading(drawn, body, forward);
				float turn = Mathf.Abs(Vector3.SignedAngle(Vector3.forward, heading, Vector3.up));
				// 5.2 degrees wherever the floor applies; at the very limit of the pitch the far end of the ray is all there is (7.2).
				LogAssert.IsTrue(turn < 8f, $"looking {pitch} degrees down the body turns {turn:0.0} degrees off the view; it was 19 at 75 and 45 at 85");
			}
		}

		/// <summary>
		/// The aim is never bent to fit the body's heading: the offset covers the whole circle, so the shot stays on the
		/// crosshair and the body still faces where it should, even when the aim's own heading points backwards.
		/// </summary>
		[Test]
		public void AnAimWhoseHeadingPointsBackwards_StillGivesTheBodyItsOwn_AndIsLeftOnTheCrosshair()
		{
			Vector3 bodyHeading = Vector3.forward;
			// Looking almost straight down, with the eye a few centimetres ahead of where the body is drawn: the aim's
			// ground-plane part points BACKWARDS.
			Vector3 aim = AimDirectionCompression.Quantize(new Vector3(0.01f, -1f, -0.03f).normalized);
			float needed = AimConvergence.HeadingOffsetDegrees(aim, bodyHeading);
			LogAssert.IsTrue(Mathf.Abs(needed) > 135f, $"Sanity: the body is {needed:0} degrees from the aim's heading.");

			short sent = AimConvergence.EncodeHeadingOffset(needed);
			Vector3 forward = AimConvergence.MovementRotation(AimDirectionCompression.ToRotation(aim), sent) * Vector3.forward;
			// The motor takes the heading from the rotation's forward on the ground plane (KCCController.SetInputs).
			float rebuilt = Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(forward, Vector3.up), Vector3.up);
			LogAssert.IsTrue(Mathf.Abs(rebuilt) < 0.5f, $"The server rebuilds the body's heading from the aim and the offset ({rebuilt:0.00} degrees off).");

			string player = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			StringAssert.Contains("aimDirection = AimDirectionCompression.Quantize(aim);", player,
				"The aim sent is the crosshair's, never turned to make the body's heading fit: that moved shots 15 to 20 degrees.");
		}

		[Test]
		public void LookingStraightDown_TheAimStillHasItsHeading()
		{
			foreach (float yaw in new[] { 0f, 90f, 200f, 315f })
			{
				foreach (float pitch in new[] { 85f, 88.5f, 89.5f, -88.5f, -89.5f })
				{
					Quaternion view = Quaternion.Euler(pitch, yaw, 0f);
					Quaternion rebuilt = AimDirectionCompression.ToRotation(view * Vector3.forward);
					float off = Vector3.Angle(view * Vector3.right, rebuilt * Vector3.right);
					LogAssert.IsTrue(off < 2f,
						$"pitch {pitch} yaw {yaw}: right is {off:0.0} degrees from the camera's; above 88.2 degrees it was a fixed world axis whichever way the camera faced");
				}
			}
		}

		// ── Observed cast animations ──────────────────────────────────────

		[Test]
		public void AnObservedCastWaitsOnlyForAClockItBelongsTo()
		{
			LogAssert.IsTrue(AbilityController.ObservedCastIsNear(1005u, 1000.4d, 30), "A cast written a few ticks ahead of the playback clock waits for it.");
			LogAssert.IsTrue(AbilityController.ObservedCastIsNear(900u, 1000d, 30), "One already behind it does not wait at all (it is played).");
			LogAssert.IsFalse(AbilityController.ObservedCastIsNear(2000000u, 300000d, 30),
				"A tick from another server's counter is not this clock's to reach: waiting on it held every later cast behind it.");
			LogAssert.IsFalse(AbilityController.ObservedCastIsNear(1000u + 61u, 1000d, 30), "Two seconds is the limit.");
		}

		[Test]
		public void TheObservedCastQueue_IsClearedWithTheConnection_AndNothingWaitsWithoutAClock()
		{
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Ability/AbilityController.Activation.cs");
			StringAssert.Contains("networkManager.TransportManager.ConnectionLocalStateChanged += OnObservedCastConnectionState;", source,
				"The queue outlives the connection it was filled on.");
			StringAssert.Contains("if (headTick > drawTick && ObservedCastIsNear(headTick, drawTick, observedCastClock.TickRate))", source,
				"A stale head must not hold the queue.");
		}

		// ── What a correction must leave alone, and put back ──────────────

		[Test]
		public void ResourceValues_AreComparedExactly_NotWithinAThousandth()
		{
			string source = ProjectFiles.ReadAllText(
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterAttributeResourceStateSerializer.cs");
			StringAssert.DoesNotContain("FLOAT_EPSILON", source,
				"A value too close to the baseline to send is rebuilt as the baseline: health 0.0008 against the server's 0.");
			StringAssert.Contains("!prev.Health.Equals(next.Health)", source);
		}

		[Test]
		public void TheFixesAreWiredWhereTheAuditFoundTheGaps()
		{
			string controller = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Ability/AbilityController.cs");
			StringAssert.Contains("endedAbility.DestroyAbilityObjectsBetween(reconcileTick, castEnd);", controller,
				"A cast the server ended early leaves the owner's later projectile flying as a ghost.");
			StringAssert.Contains("predictionController.RequestReconcileSends();", controller,
				"A cast cancelled for missing input is not told to the owner until its input returns.");
			StringAssert.Contains("localInputFlags.DisableBit(AbilityActivationFlags.IsConsumable);", controller,
				"The consumable flag outlives the id it describes, and every later ability press goes out as a consumable.");

			string ability = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Ability/AbilityObject.cs");
			StringAssert.Contains("TruncateLastSweep(hitPoint);", ability, "A recorded step runs on past the wall that ended the object.");
			StringAssert.Contains("if (SceneryBetween(self.scene.GetPhysicsScene(), ClosestPointOnSegment(sweep.From, sweep.To, point), point,", ability,
				"A claim is granted on distance alone, through cover.");
			StringAssert.Contains("DamageMitigation.TryDeflect(victim, headingTransform.forward, normal, mutate: true, out _)", ability,
				"A claim against an ended object skips the victim's parry and shield.");
			StringAssert.Contains("FastForward((uint)(behind - 1));", ability, "A copy first seen in mid-flight steps through every tick it missed.");

			string player = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			StringAssert.Contains("CarryOnBlankTick(kccInput.GetTick());", player, "A rider is left behind by the deck on a tick with no input.");

			string fishnet = ProjectFiles.ReadAllText("Assets/Plugins/FishNet/Runtime/Object/NetworkBehaviour/NetworkBehaviour.Prediction.cs");
			StringAssert.Contains("if (!(isServerStarted && TryStartHolding(requireRepeat: true)))", fishnet,
				"The server holds on any empty queue, and runs late input a second time.");
			StringAssert.Contains("if (!_replicateTickGuard.Accept(tick, guardTick,", fishnet, "The owner's tick is taken on trust.");
			StringAssert.Contains("uint guardTick = guardClock.IncomingReadTick;", fishnet,
				"The guard reads the tick the server is about to run: after a stall every input sent during it looks early.");
			string timeManager = ProjectFiles.ReadAllText("Assets/Plugins/FishNet/Runtime/Managing/Timing/TimeManager.cs");
			StringAssert.Contains("_incomingReadTick = LastTickOfFrame(LocalTick,", timeManager, "The real-time tick is not set as the frame's ticks begin.");
		}
	}
}
