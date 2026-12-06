using System;

namespace FishMMO.Core
{
	/// <summary>What a character's motor reported with its pose (<see cref="MotorState.Flags"/>).</summary>
	[Flags]
	public enum MotorStateFlags : byte
	{
		/// <summary>Nothing set.</summary>
		None = 0,

		/// <summary>The ground probe found any ground under the character.</summary>
		FoundAnyGround = 1 << 0,

		/// <summary>The character stands stably on that ground (walkable slope).</summary>
		StableOnGround = 1 << 1,

		/// <summary>The character swims.</summary>
		Swimming = 1 << 2,

		/// <summary>The character climbs.</summary>
		Climbing = 1 << 3,

		/// <summary>The character flies.</summary>
		Flying = 1 << 4,

		/// <summary>The character crouches.</summary>
		Crouching = 1 << 5,

		/// <summary>
		/// The pose came from a carry on a tick with no input (a deck moving under a rider whose input was late), not from a
		/// motor step: the velocity is the last step's.
		/// </summary>
		Carried = 1 << 6,
	}

	/// <summary>
	/// A character's motor pose as plain data: where the motor left it after its latest step, which way it faces, how fast
	/// it moves and what it stands on. Written by the movement controller after every motor step on the peer that steps it;
	/// read by any system that wants a character's position without asking the engine for its transform.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Who writes it.</b> The movement controller (KCCPlayer), on the main thread, right after the step's pose is final:
	/// the server's own step (batched or inline) and, on a client, the owner's prediction and every replayed tick (the last
	/// replayed tick leaves the latest). Never written from a worker: the store's arrays grow when an entity is spawned, and
	/// that happens on the main thread.
	/// </para>
	/// <para>
	/// <b>What it is not.</b> It is the pose as of the latest step. A teleport, a reconcile or any other direct move of the
	/// character between steps shows here only at the next step (or the next blank-tick carry, which sets
	/// <see cref="MotorStateFlags.Carried"/>). <see cref="Tick"/> tells a reader which step it is looking at, and
	/// <see cref="Steps"/> whether anything was written since it last looked.
	/// </para>
	/// <para>
	/// Components are floats, not an engine vector type, because Core references no engine. The values are the motor's own
	/// floats, copied bit for bit: a reader that rebuilds a vector from them has exactly the motor's.
	/// </para>
	/// </remarks>
	public struct MotorState
	{
		/// <summary>World position (the motor's transient position after the step).</summary>
		public float PositionX, PositionY, PositionZ;

		/// <summary>World rotation, as a quaternion (x, y, z, w).</summary>
		public float RotationX, RotationY, RotationZ, RotationW;

		/// <summary>World velocity, metres per second: the motor's own velocity plus what it stands on conveys.</summary>
		public float VelocityX, VelocityY, VelocityZ;

		/// <summary>Grounding and movement mode (<see cref="MotorStateFlags"/>).</summary>
		public MotorStateFlags Flags;

		/// <summary>The input tick of the step that wrote this (the replicate's tick on the peer that stepped it).</summary>
		public uint Tick;

		/// <summary>How many times this has been written since the entity was made: a change counter, never a clock.</summary>
		public uint Steps;
	}

	/// <summary>Reading and writing a <see cref="MotorState"/>. Pure.</summary>
	public static class MotorStateRules
	{
		/// <summary>True when <paramref name="state"/> has been written at least once.</summary>
		public static bool HasPose(in MotorState state) => state.Steps != 0u;

		/// <summary>True when every flag in <paramref name="flags"/> is set on <paramref name="state"/>.</summary>
		public static bool Has(in MotorState state, MotorStateFlags flags) => (state.Flags & flags) == flags;

		/// <summary>True when the character stands stably on ground.</summary>
		public static bool IsStableOnGround(in MotorState state) => Has(state, MotorStateFlags.StableOnGround);

		/// <summary>
		/// Squared distance on the ground plane (x, z) from <paramref name="state"/>'s position to (<paramref name="x"/>,
		/// <paramref name="z"/>): the measure distance-banded systems compare against a squared radius.
		/// </summary>
		public static float DistanceSquaredXZ(in MotorState state, float x, float z)
		{
			float dx = state.PositionX - x;
			float dz = state.PositionZ - z;
			return dx * dx + dz * dz;
		}

		/// <summary>
		/// Writes a pose into <paramref name="state"/> and counts the write. The one writer every engine-side publisher goes
		/// through, so <see cref="MotorState.Steps"/> always moves with the pose.
		/// </summary>
		public static void Write(ref MotorState state,
			float positionX, float positionY, float positionZ,
			float rotationX, float rotationY, float rotationZ, float rotationW,
			float velocityX, float velocityY, float velocityZ,
			MotorStateFlags flags, uint tick)
		{
			state.PositionX = positionX;
			state.PositionY = positionY;
			state.PositionZ = positionZ;
			state.RotationX = rotationX;
			state.RotationY = rotationY;
			state.RotationZ = rotationZ;
			state.RotationW = rotationW;
			state.VelocityX = velocityX;
			state.VelocityY = velocityY;
			state.VelocityZ = velocityZ;
			state.Flags = flags;
			state.Tick = tick;
			// Zero means "never written"; a wrap past it skips to one.
			state.Steps = state.Steps == uint.MaxValue ? 1u : state.Steps + 1u;
		}
	}
}
