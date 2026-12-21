using System;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents the current state of a character's resource attributes (health, mana, stamina) and regeneration timer.
	/// Used for synchronizing resource values and regeneration progress between client and server: the prediction
	/// controller carries each field in a Validate member (<c>CharacterReconcileDataComponent</c>).
	/// </summary>
	public struct CharacterAttributeResourceState : IEquatable<CharacterAttributeResourceState>
	{
		/// <summary>
		/// Absolute simulation tick at which the next resource-regeneration pulse should fire.
		/// Reconciled so both client and server advance regeneration from the same tick,
		/// eliminating the modulo-scheduling race that occurs when TickDelta changes at runtime
		/// (a new modulo interval can produce an immediate spurious pulse or a long gap).
		/// Zero means regeneration has not been scheduled yet (controller not yet started).
		/// </summary>
		public uint NextRegenTick;
		
		/// <summary>
		/// The current health value of the character.
		/// </summary>
		public float Health;

		/// <summary>
		/// The current maximum health cap (final value) of the character.
		/// </summary>
		public int MaxHealth;

		/// <summary>
		/// The current mana value of the character.
		/// </summary>
		public float Mana;

		/// <summary>
		/// The current maximum mana cap (final value) of the character.
		/// </summary>
		public int MaxMana;

		/// <summary>
		/// The current stamina value of the character.
		/// </summary>
		public float Stamina;

		/// <summary>
		/// The current maximum stamina cap (final value) of the character.
		/// </summary>
		public int MaxStamina;

		/// <summary>
		/// Seconds of breath the character has left under water. Its maximum is not carried: both peers derive it
		/// from the same attributes (CharacterAttributeController.MaxBreathSeconds).
		/// </summary>
		public float Breath;

		/// <summary>
		/// Tick health was last spent, or zero. With the two below, this is the regeneration lockout: replaying from
		/// a reconcile needs it to know whether a pulse in the replayed ticks fires.
		/// </summary>
		public uint HealthConsumedTick;

		/// <summary>Tick mana was last spent, or zero.</summary>
		public uint ManaConsumedTick;

		/// <summary>Tick stamina was last spent, or zero.</summary>
		public uint StaminaConsumedTick;

		/// <summary>
		/// Field by field, without boxing. The prediction controller compares two of these on every idle reconcile; the
		/// default struct equality boxed both sides each time.
		/// </summary>
		public bool Equals(CharacterAttributeResourceState other) =>
			NextRegenTick == other.NextRegenTick &&
			Health.Equals(other.Health) && MaxHealth == other.MaxHealth &&
			Mana.Equals(other.Mana) && MaxMana == other.MaxMana &&
			Stamina.Equals(other.Stamina) && MaxStamina == other.MaxStamina &&
			Breath.Equals(other.Breath) &&
			HealthConsumedTick == other.HealthConsumedTick &&
			ManaConsumedTick == other.ManaConsumedTick &&
			StaminaConsumedTick == other.StaminaConsumedTick;

		public override bool Equals(object obj) => obj is CharacterAttributeResourceState other && Equals(other);

		public override int GetHashCode() =>
			HashCode.Combine(HashCode.Combine(NextRegenTick, Health, MaxHealth, Mana, MaxMana, Stamina, MaxStamina),
				Breath, HealthConsumedTick, ManaConsumedTick, StaminaConsumedTick);
	}
}