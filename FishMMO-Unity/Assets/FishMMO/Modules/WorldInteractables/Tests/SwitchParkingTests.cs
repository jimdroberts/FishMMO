using System;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A parked door: the switch's state through the parked row (what a late arrival is sent on the tick it wakes is what
	/// it would have been sent on the tick it parked), and the mover parking only at rest.
	/// </summary>
	[TestFixture]
	public class SwitchParkingTests
	{
		/// <summary>A timed target with plain fields, as SwitchTargetMover keeps them.</summary>
		private sealed class TimedTarget : ITimedSwitchTarget
		{
			public bool IsActivated { get; set; }
			public uint ChangeTick { get; set; }
			public float ChangeTravel { get; set; }
			public uint SolidTick { get; set; }
			public int SetStateCalls;

#pragma warning disable CS0067
			public event Action<ITimedSwitchTarget> SolidDecided;
#pragma warning restore CS0067

			public void Activate(IPlayerCharacter activator) => throw new InvalidOperationException("history is never replayed");

			public void Deactivate(IPlayerCharacter activator) => throw new InvalidOperationException("history is never replayed");

			public void SnapTo(bool activated) => throw new InvalidOperationException("a timed target takes the whole change");

			public void SetState(bool activated, uint changeTick, float changeTravel, uint solidTick)
			{
				SetStateCalls++;
				IsActivated = activated;
				ChangeTick = changeTick;
				ChangeTravel = changeTravel;
				SolidTick = solidTick;
			}
		}

		/// <summary>A target with only a state (SwitchTargetObject).</summary>
		private sealed class PlainTarget : ISwitchTarget
		{
			public bool IsActivated { get; set; }
			public int Snaps;

			public void Activate(IPlayerCharacter activator) => throw new InvalidOperationException("history is never replayed");

			public void Deactivate(IPlayerCharacter activator) => throw new InvalidOperationException("history is never replayed");

			public void SnapTo(bool activated)
			{
				Snaps++;
				IsActivated = activated;
			}
		}

		[Test]
		public void AnOpenedDoor_ComesBackOpen_FromItsParkedRow()
		{
			var door = new TimedTarget { IsActivated = true, ChangeTick = 4200u, ChangeTravel = 0.35f, SolidTick = 1u };
			ParkedSceneState row = SwitchParkedState.Capture(door);

			Assert.IsTrue(row.Flag);
			Assert.AreEqual(4200u, row.Tick);
			Assert.AreEqual(0.35f, row.Value);
			Assert.AreEqual(1u, row.SecondTick);
			Assert.IsTrue(SwitchParkedState.Matches(door, row));
			Assert.IsFalse(SwitchParkedState.Restore(door, row), "kept in its fields while parked: nothing to put back");
			Assert.AreEqual(0, door.SetStateCalls);
		}

		[Test]
		public void ADoorThatDriftedWhileParked_IsPutBackToItsRow_AsTheWholeChange()
		{
			var door = new TimedTarget { IsActivated = true, ChangeTick = 4200u, ChangeTravel = 0f, SolidTick = 1u };
			ParkedSceneState row = SwitchParkedState.Capture(door);

			door.IsActivated = false;
			door.ChangeTick = 0u;
			Assert.IsFalse(SwitchParkedState.Matches(door, row));
			Assert.IsTrue(SwitchParkedState.Restore(door, row));
			Assert.AreEqual(1, door.SetStateCalls, "set as a client sets it from the payload, never activated");
			Assert.IsTrue(door.IsActivated);
			Assert.AreEqual(4200u, door.ChangeTick);
			Assert.IsTrue(SwitchParkedState.Matches(door, row));
		}

		[Test]
		public void APlainTarget_IsSnapped_NotActivated()
		{
			var lever = new PlainTarget { IsActivated = true };
			ParkedSceneState row = SwitchParkedState.Capture(lever);
			Assert.IsFalse(SwitchParkedState.Restore(lever, row));

			lever.IsActivated = false;
			Assert.IsTrue(SwitchParkedState.Restore(lever, row));
			Assert.AreEqual(1, lever.Snaps);
			Assert.IsTrue(lever.IsActivated);
		}

		[Test]
		public void NoTarget_NothingToCarry()
		{
			Assert.AreEqual(default(ParkedSceneState), SwitchParkedState.Capture(null));
			Assert.IsTrue(SwitchParkedState.Matches(null, default));
			Assert.IsFalse(SwitchParkedState.Restore(null, default));
		}

		[Test]
		public void AMover_ParksOnlyAtRest()
		{
			// Shut and made solid: at rest.
			Assert.IsTrue(SwitchTargetMover.IsAtRest(false, 0f, false, 1u));
			// Still swinging shut.
			Assert.IsFalse(SwitchTargetMover.IsAtRest(false, 0.4f, false, 0u));
			// Shut, but the server has not yet found the doorway clear to make it solid (someone stood in it).
			Assert.IsFalse(SwitchTargetMover.IsAtRest(false, 0f, false, 0u));
			// Open: a door's open pose never blocks, so there is nothing to decide.
			Assert.IsTrue(SwitchTargetMover.IsAtRest(true, 1f, false, 0u));
			// A drawbridge lowered: its open pose blocks, so it waits for that decision too.
			Assert.IsFalse(SwitchTargetMover.IsAtRest(true, 1f, true, 0u));
			Assert.IsTrue(SwitchTargetMover.IsAtRest(true, 1f, true, 5000u));
			// Swinging open.
			Assert.IsFalse(SwitchTargetMover.IsAtRest(true, 0.99f, false, 0u));
		}

		[Test]
		public void EveryBehaviourOnAGeneratedDoor_AgreesToParking()
		{
			// A generated door's hierarchy holds a Switch, a SceneObjectNamer and a SwitchTargetMover: all three must opt in,
			// or the parking host keeps every door in the world.
			Assert.IsTrue(typeof(IParkableSceneBehaviour).IsAssignableFrom(typeof(Switch)));
			Assert.IsTrue(typeof(IParkableSceneBehaviour).IsAssignableFrom(typeof(SceneObjectNamer)));
			Assert.IsTrue(typeof(IParkableSceneBehaviour).IsAssignableFrom(typeof(SwitchTargetMover)));
		}
	}
}
