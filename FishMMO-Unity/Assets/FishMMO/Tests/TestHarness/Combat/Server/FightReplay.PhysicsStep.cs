#if UNITY_EDITOR
using FishMMO.Server.Implementation;

namespace FishMMO.TestHarness
{
	public sealed partial class FightReplay
	{
		/// <summary>
		/// The live server's physics step for both fights of a switch: a sync a tick, the teleporters polled, and a full step for
		/// each copy only now and then (<see cref="PhysicsTicker.StepMode.SyncOnly"/>). A fight otherwise steps each copy every
		/// tick. Put back to what it was after the fight, as every switch is.
		/// </summary>
		public static FightSwitch SyncOnlyPhysics() => FightSwitch.Of("PhysicsTicker.Mode", () => PhysicsTicker.Mode,
			mode => PhysicsTicker.Configure(mode.ToString()), PhysicsTicker.StepMode.SyncOnly, PhysicsTicker.StepMode.SyncOnly);
	}
}
#endif
