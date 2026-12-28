using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where a trap hurts. Every trap can be seen and walked round: it takes the middle of a corridor's floor and leaves a way
	/// along the wall on both sides. Its pieces are the kit's (<see cref="DungeonRole.TrapFrame"/> and on).
	/// </summary>
	public static class DungeonTraps
	{
		/// <summary>Half the width of the floor a trap takes, metres. A corridor is 2.2 m from its middle to its wall.</summary>
		public const float HalfWidth = 1.05f;

		/// <summary>The box a trap hurts in: centre and size, metres from the grid's corner.</summary>
		public static Bounds Zone(DungeonTrap trap) => Zone(trap, DungeonPlan.World(trap.Cell));

		/// <summary>The same for one on a raised floor.</summary>
		/// <param name="at">The middle of the floor it is in.</param>
		public static Bounds Zone(DungeonTrap trap, Vector3 at)
		{
			float height = trap.Kind == TrapKind.Fire ? 2.2f : trap.Kind == TrapKind.Darts ? 1.8f : 1.2f;
			return new Bounds(at + Vector3.up * height * 0.5f, new Vector3(HalfWidth * 2f, height, HalfWidth * 2f));
		}

		/// <summary>The piece in the middle of a trap.</summary>
		public static DungeonRole Role(TrapKind kind)
		{
			switch (kind)
			{
				case TrapKind.Spikes: return DungeonRole.TrapSpikes;
				case TrapKind.Darts: return DungeonRole.TrapDarts;
				case TrapKind.Fire: return DungeonRole.TrapFire;
				default: return DungeonRole.TrapFalling;
			}
		}
	}
}
