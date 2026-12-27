namespace FishMMO.Abilities
{
	/// <summary>
	/// A character's ability activation as plain numbers: what it is casting, how far the cast has run, the seed its spawns
	/// read, and the one-shot reports its next reconcile carries. The ability controller's own state (its fields are a view
	/// onto one of these), and a component on the character's Core entity that the controller publishes it to.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The controller is the only writer. It keeps its copy as a field, so every read and write in its replicate is a plain
	/// field access, and on the server it copies the whole value onto the entity (the Abilities module gives one to every
	/// player and NPC) after each step and after each change made from outside a step (an interrupt, a reset, a reconcile).
	/// The entity's copy is therefore the state as of the controller's last step: what the player-state stage's systems and
	/// <see cref="AbilityActivationRules"/> read, never written back.
	/// </para>
	/// <para>
	/// Everything a cast touches that is not a plain number (the abilities, the spawned objects, the event graph, the hit
	/// claims) stays with the controller, on the main thread.
	/// </para>
	/// </remarks>
	public struct AbilityActivation
	{
		/// <summary>The ability being activated (its instance id, or a consumable's template id); <see cref="None"/> for none.</summary>
		public long AbilityId;

		/// <summary>Ticks left before the activation completes.</summary>
		public uint RemainingTicks;

		/// <summary>Ticks a charged ability has been held past full charge.</summary>
		public uint ChargedHoldTicks;

		/// <summary>The seed the activation's spawns read.</summary>
		public int Seed;

		/// <summary>The activation flags the replicate carries over between ticks (held, consumable, mount), as bits.</summary>
		public int Flags;

		/// <summary>The inventory slot a consumable use has locked; -1 for none.</summary>
		public int ConsumableSlot;

		/// <summary>The number of the last press acted on, started or refused; 0 before the first (<see cref="AbilityPressOffer"/>).</summary>
		public byte PressTaken;

		/// <summary>Consecutive server ticks without input while a cast was running.</summary>
		public int BlankTicksInCast;

		/// <summary>Ticks a one-shot report has ridden reconciles without an input running after it.</summary>
		public int StickyBlankTicks;

		/// <summary>The server tick a cast's spawn produced nothing on, for the next reconcile; 0 for none.</summary>
		public uint SpawnedNothingTick;

		/// <summary>True when the server's last replicate of the character ran without input.</summary>
		public bool ServerTickWasBlank;

		/// <summary>True when the server refused an activation on the last tick, for the next reconcile.</summary>
		public bool WasDenied;

		/// <summary>True while a refusal report rides the reconciles.</summary>
		public bool StickyDenied;

		/// <summary>True while a no-spawn report rides the reconciles.</summary>
		public bool StickyNoSpawn;

		/// <summary>No activation.</summary>
		public const long None = 0;

		/// <summary>Nothing activating and nothing to report: a character that has never cast.</summary>
		public static AbilityActivation Idle => new AbilityActivation { ConsumableSlot = -1 };
	}

	/// <summary>Reading an <see cref="AbilityActivation"/>. Pure.</summary>
	public static class AbilityActivationRules
	{
		/// <summary>True while an ability or consumable is being activated.</summary>
		public static bool IsActivating(in AbilityActivation activation) => activation.AbilityId != AbilityActivation.None;

		/// <summary>True while a report is waiting for, or riding, the reconciles (a refusal or a spawn that made nothing).</summary>
		public static bool HasPendingReport(in AbilityActivation activation) =>
			activation.WasDenied || activation.StickyDenied || activation.StickyNoSpawn || activation.SpawnedNothingTick != 0u;

		/// <summary>
		/// True when the server's replicate of a character in <paramref name="activation"/>'s state does nothing a later tick
		/// can see until an input asks for something (an activation, an interrupt or a hit claim): nothing is activating, no
		/// report is waiting for the reconcile, and no count of ticks without input is running.
		/// </summary>
		/// <remarks>
		/// <para>
		/// In that state a tick with no activation request in its input starts nothing, cancels nothing and spawns nothing.
		/// What it still writes is whether the tick had input, and that is read only by the reports (a report rides until
		/// an input runs after it), of which there are none; the count of ticks without input is read only while a cast
		/// runs, and a cast only starts on a tick with input, which sets the count to zero first.
		/// </para>
		/// <para>
		/// So the server's batched step may skip the controller (<c>PlayerStateWake</c>) on every tick until an input asks
		/// for something or something outside the step changes the state.
		/// </para>
		/// </remarks>
		public static bool IsQuietUntilInput(in AbilityActivation activation) =>
			!IsActivating(in activation) && !HasPendingReport(in activation) && activation.BlankTicksInCast == 0;
	}
}
