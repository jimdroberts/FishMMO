using System;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The masks of a character's controller sleeps (<see cref="PlayerStateSleepSet"/>) against the rule asked of each
	/// controller on its own (<see cref="PlayerStateWake.Sleeps"/>): the same controllers are called on every tick.
	/// </summary>
	public class PlayerStateSleepSetTests
	{
		private const int Controllers = 8;

		[Test]
		public void TheMasks_CallTheControllersTheRuleCalls()
		{
			var until = new uint[Controllers];
			var inputs = new byte[Controllers];
			var set = new PlayerStateSleepSet(Controllers);
			var wakes = new PlayerStateWake[Controllers];
			for (int i = 0; i < Controllers; i++)
			{
				wakes[i] = new PlayerStateWake(set, i);
			}

			var random = new Random(41);
			// Across the tick counter's wrap.
			uint tick = uint.MaxValue - 5000u;
			int skipped = 0;
			for (int step = 0; step < 20000; step++, tick++)
			{
				byte inputWakes = random.Next(6) == 0 ? (byte)(1 << random.Next(3)) : (byte)0;
				uint call = ~set.Asleep | set.Due(tick, inputWakes);
				for (int i = 0; i < Controllers; i++)
				{
					bool expected = !PlayerStateWake.Sleeps(until[i], inputs[i], tick, inputWakes);
					LogAssert.AreEqual(expected, (call & (1u << i)) != 0u, $"tick {tick}, controller {i}");
					skipped += expected ? 0 : 1;
				}

				int index = random.Next(Controllers);
				switch (random.Next(4))
				{
					case 0:
						wakes[index].Wake();
						until[index] = PlayerStateWake.Awake;
						break;
					case 1:
					case 2:
						uint due = random.Next(4) == 0 ? PlayerStateWake.NoDueTick : tick + (uint)random.Next(1, 40);
						var wakeOn = (PlayerStateInputWake)(random.Next(3) == 0 ? 1 << random.Next(3) : 0);
						wakes[index].SleepUntil(due, wakeOn);
						until[index] = due == PlayerStateWake.Awake ? 1u : due;
						inputs[index] = (byte)wakeOn;
						break;
				}
				LogAssert.AreEqual(until[index] != PlayerStateWake.Awake, wakes[index].IsAsleep, "the handle reads the same sleep");
			}
			LogAssert.IsTrue(skipped > 20000, "Controllers slept, or this proves nothing.");
		}

		[Test]
		public void WakeAll_LeavesNothingAsleepOrDue()
		{
			var set = new PlayerStateSleepSet(3);
			new PlayerStateWake(set, 0).SleepUntil(10u, PlayerStateInputWake.Activation);
			new PlayerStateWake(set, 2).SleepUntil(PlayerStateWake.NoDueTick);
			LogAssert.AreEqual(0b101u, set.Asleep);

			set.WakeAll();
			LogAssert.AreEqual(0u, set.Asleep);
			LogAssert.AreEqual(0u, set.Due(100u, 0xFF), "Nobody sleeps, so nobody is due.");
		}

		[Test]
		public void AControllerWokenMidTick_IsSeenByTheNextRead()
		{
			var set = new PlayerStateSleepSet(4);
			var later = new PlayerStateWake(set, 3);
			later.SleepUntil(PlayerStateWake.NoDueTick);
			LogAssert.AreEqual(1u << 3, set.Asleep);
			later.Wake();
			LogAssert.AreEqual(0u, set.Asleep, "A cast that starts a cooldown wakes it for this same tick.");
		}

		[Test]
		public void MoreControllersThanBits_AreRefused()
		{
			Assert.Throws<ArgumentException>(() => new PlayerStateSleepSet(PlayerStateSleepSet.MaxControllers + 1));
			LogAssert.AreEqual(0u, new PlayerStateSleepSet(PlayerStateSleepSet.MaxControllers).Asleep);
		}

		[Test]
		public void OnlyControllersWithServerWork_AreHooked()
		{
			// Each of these leaves its hook empty; one that gains work must say so, or it is never called.
			foreach ((string path, bool runs) in new[]
			{
				("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Weather/WeatherExposureController.cs", false),
				("Assets/FishMMO/Modules/Items/Runtime/EquipmentController.cs", false),
				("Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.cs", false),
				("Assets/FishMMO/Modules/Abilities/Runtime/Ability/Cooldown/CooldownController.cs", false),
				("Assets/FishMMO/Modules/Buffs/Runtime/Region/BuffVolumeController.cs", false),
				("Assets/FishMMO/Modules/Buffs/Runtime/Buff/BuffController.cs", true),
				("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterAttributeController.cs", true),
				("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs", true),
			})
			{
				string code = SourceScanPins.ReadCode(path);
				string body = SourceScanPins.Body(code, "public void OnServerTick()");
				bool hasWork = body.IndexOf(';') >= 0;
				LogAssert.AreEqual(runs, hasWork, $"{path}: the hook's body");
				LogAssert.AreEqual(!runs, code.Contains("public bool RunsServerTick => false;"), $"{path}: what it says of the hook");
			}
		}
	}
}
