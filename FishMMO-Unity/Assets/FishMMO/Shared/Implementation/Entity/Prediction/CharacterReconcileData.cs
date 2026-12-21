using KinematicCharacterController;

namespace FishMMO.Shared
{
	/// <summary>
	/// Reconcile data for the full character prediction state: motor state, ability activation and
	/// resource attributes.
	/// Includes the current RNG seed so the client can detect prediction mismatches
	/// and roll back erroneously spawned ability objects.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The tick's result as the parts write and read it (<see cref="IPredictableController.OnCreateReconcile"/>,
	/// <see cref="IPredictableController.OnReconcile"/>). It travels as Validate members, one per field
	/// (<see cref="CharacterReconcileDataComponent"/>, <see cref="KinematicCharacterMotorStateComponent"/>,
	/// <see cref="CharacterMotorPoseComponent"/>): <see cref="CharacterPredictionController"/> records them after every
	/// simulated tick on every peer that simulated it, Nucleus compares the client's with the server's for the same client tick,
	/// and a restore hands the server's back to the parts.
	/// </para>
	/// <para>
	/// <b>No arrays.</b> The cooldown, buff, equipment, attribute and exposure snapshots it once carried left with FishNet:
	/// each of those parts keeps its array in a component of its own.
	/// </para>
	/// <para>
	/// Activation phase is implicit and reconstructible from existing fields:
	/// <list type="bullet">
		/// <item><description>AbilityID == <see cref="AbilityController.NO_ABILITY"/> (0) → idle (no ability active).</description></item>
		/// <item><description>AbilityID != <see cref="AbilityController.NO_ABILITY"/>, RemainingTicks &gt; 0, IsHeld not set → casting.</description></item>
		/// <item><description>AbilityID != <see cref="AbilityController.NO_ABILITY"/>, RemainingTicks &gt; 0, IsHeld set → channeling (held cast in progress).</description></item>
		/// <item><description>AbilityID != <see cref="AbilityController.NO_ABILITY"/>, RemainingTicks == 0, IsHeld set → charged/holding (awaiting release).</description></item>
	/// <item><description>IsConsumable flag set → consumable activation (same RemainingTicks logic, no IsHeld).</description></item>
	/// </list>
	/// No explicit phase enum is needed.
	/// </remarks>
	public struct CharacterReconcileData
	{
		// ── Motor state ──

		/// <summary>
		/// Full kinematic character motor state (position, rotation, velocity, grounding, etc.).
		/// Populated by the movement controller, restored during reconcile to correct misprediction.
		/// </summary>
		public KinematicCharacterMotorState MotorState;

		// ── Ability state ──

		/// <summary>
		/// The ID of the ability instance, or consumable template ID.
		/// Typed as long to match <see cref="Ability.ID"/> (database-generated).
		/// A value of 0 (<see cref="AbilityController.NO_ABILITY"/>) indicates idle state.
		/// </summary>
		public long AbilityID;

		/// <summary>
		/// The remaining activation time in ticks (deterministic, avoids float drift).
		/// </summary>
		public uint RemainingTicks;

		/// <summary>
		/// How many ticks a charged ability has been held past full charge.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Predicted state, and it has to travel for the same reason <see cref="RemainingTicks"/>
		/// does. The owner increments it once per invocation of the replicate body, and a reconcile
		/// replays every tick since the correction — so without an authoritative value the owner
		/// counts each replayed tick a second time, runs two to four times the server's rate, and
		/// cancels its own charge well before the server does. What the player sees is the cast bar
		/// dropping and the ability then firing by itself when the server's own counter expires.
		/// </para>
		/// <para>
		/// Carried rather than derived: it counts ticks since <c>RemainingTicks</c> reached zero,
		/// and the tick that happened on is not in the reconcile either.
		/// </para>
		/// </remarks>
		public uint ChargedHoldTicks;

		/// <summary>
		/// The current deterministic RNG seed for ability spawning.
		/// Used by the client to detect prediction mismatches and roll back predicted ability objects.
		/// </summary>
		public int Seed;

		/// <summary>
		/// The resource state associated with the ability.
		/// </summary>
		public CharacterAttributeResourceState ResourceState;

		/// <summary>
		/// Packed field combining activation flags and consumable slot to reduce bandwidth.
		/// <list type="bullet">
		/// <item><description>Bits 0–15: persistent activation flags (IsHeld, IsConsumable, IsMount, etc.).
		/// Maps to <c>AbilityController.replicatedFlags</c>. Local input flags are intentionally
		/// NOT included so that inputs queued between ticks survive reconcile.</description></item>
		/// <item><description>Bits 16–31: consumable inventory slot as a signed short, or -1 if none.</description></item>
		/// </list>
		/// Use <see cref="UnpackFlags"/> and <see cref="UnpackConsumableSlot"/> to read.
		/// </summary>
		public int PackedFlagsAndSlot;

		/// <summary>
		/// Full xoshiro128** internal state of the ability seed generator.
		/// Required because the 128-bit RNG state cannot be reconstructed from
		/// the 32-bit <see cref="Seed"/> output alone. Without this, a single
		/// prediction mismatch permanently desynchronizes the generator,
		/// causing a cascade of mismatches on every subsequent ability activation.
		/// </summary>
		public uint RngS0;

		/// <summary>
		/// Second xoshiro128** state word. See <see cref="RngS0"/>.
		/// </summary>
		public uint RngS1;

		/// <summary>
		/// Third xoshiro128** state word. See <see cref="RngS0"/>.
		/// </summary>
		public uint RngS2;

		/// <summary>
		/// Fourth xoshiro128** state word. See <see cref="RngS0"/>.
		/// </summary>
		public uint RngS3;

		/// <summary>
		/// Extracts the activation flags from the lower 16 bits of <see cref="PackedFlagsAndSlot"/>.
		/// This is a computed property — each access performs a bitmask operation.
		/// </summary>
		public int UnpackFlags => PackedFlagsAndSlot & 0xFFFF;

		/// <summary>
		/// Extracts the consumable slot from the upper 16 bits of <see cref="PackedFlagsAndSlot"/> as a signed short.
		/// Returns -1 when no consumable is active.
		/// This is a computed property — each access performs a shift operation.
		/// </summary>
		public short UnpackConsumableSlot => (short)(PackedFlagsAndSlot >> 16);

		/// <summary>
		/// Packs activation flags (lower 16 bits) and consumable slot (upper 16 bits) into a single int.
		/// </summary>
		/// <param name="flags">Activation flags. Only the lower 16 bits are used.</param>
		/// <param name="consumableSlot">Inventory slot, or -1 if none.</param>
		/// <returns>The packed int.</returns>
		public static int Pack(int flags, int consumableSlot)
		{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			if ((flags & ~0xFFFF) != 0)
				throw new System.ArgumentOutOfRangeException(nameof(flags),
					$"CharacterReconcileData.Pack flags 0x{flags:X} exceed 16-bit storage.");
			if (consumableSlot < short.MinValue || consumableSlot > short.MaxValue)
				throw new System.ArgumentOutOfRangeException(nameof(consumableSlot),
					$"CharacterReconcileData.Pack consumableSlot {consumableSlot} exceeds signed 16-bit storage.");
#endif
			// The bitmask and cast inherently clamp out-of-range values in release builds,
			// so the above throws are development-only guards — not production safety nets.
			return (flags & 0xFFFF) | (((short)consumableSlot) << 16);
		}

		/// <summary>The tick the result belongs to, in the controlling client's tick numbers (not sent: each peer sets it).</summary>
		private uint tick;

		/// <summary>
		/// Gets the network tick value.
		/// </summary>
		/// <returns>The tick value.</returns>
		public uint GetTick() => tick;

		/// <summary>
		/// Sets the network tick value.
		/// </summary>
		/// <param name="value">Tick value.</param>
		public void SetTick(uint value) => tick = value;
	}
}