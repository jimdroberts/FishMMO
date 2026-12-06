namespace FishMMO.Core
{
	/// <summary>
	/// One of a character's resource pools (health, mana or stamina) as the regeneration rules see it: the value, its
	/// ceiling, the regeneration rate, and the consumption sample the lockout reads.
	/// </summary>
	/// <remarks>
	/// Plain numbers and byte flags only, so a Burst job can step it (a bool field in a struct passed by reference breaks a
	/// Burst direct call in player builds). <see cref="Current"/>, <see cref="Max"/> and <see cref="Regen"/> are inputs the
	/// owner refreshes before a step; the sample fields belong to the rules.
	/// </remarks>
	public struct VitalPool
	{
		/// <summary>The pool's current value.</summary>
		public float Current;

		/// <summary>The pool's ceiling: the resource attribute's final value.</summary>
		public int Max;

		/// <summary>The regeneration attribute's final value: the amount restored over <see cref="VitalsRules.RegenAuthoringWindowSeconds"/>.</summary>
		public int Regen;

		/// <summary>1 when the character has this resource.</summary>
		public byte Present;

		/// <summary>1 when the resource has a regeneration attribute.</summary>
		public byte RegenPresent;

		/// <summary>1 once <see cref="LastObserved"/> holds a sample.</summary>
		public byte HasObserved;

		/// <summary>1 once a drop below the last sample has been seen; <see cref="ConsumedTick"/> says when.</summary>
		public byte HasConsumed;

		/// <summary>The value at the last sample.</summary>
		public float LastObserved;

		/// <summary>The tick of the last drop below a sample.</summary>
		public uint ConsumedTick;
	}

	/// <summary>
	/// A character's resources and the regeneration clock that restores them: the per-tick part of the attribute
	/// controller, as data.
	/// </summary>
	public struct CharacterVitals
	{
		/// <summary>Health.</summary>
		public VitalPool Health;

		/// <summary>Mana.</summary>
		public VitalPool Mana;

		/// <summary>Stamina.</summary>
		public VitalPool Stamina;

		/// <summary>Ticks between regeneration beats; 0 while unknown (nothing regenerates).</summary>
		public uint RegenInterval;

		/// <summary>Ticks after a drop during which that resource does not regenerate.</summary>
		public uint LockoutTicks;

		/// <summary>The tick of the next regeneration beat, valid when <see cref="HasNextRegenTick"/> is 1.</summary>
		public uint NextRegenTick;

		/// <summary>The last tick stepped, valid when <see cref="HasLastProcessedRegenTick"/> is 1.</summary>
		public uint LastProcessedRegenTick;

		/// <summary>1 once <see cref="NextRegenTick"/> is set.</summary>
		public byte HasNextRegenTick;

		/// <summary>1 once <see cref="LastProcessedRegenTick"/> is set.</summary>
		public byte HasLastProcessedRegenTick;

		/// <summary>1 when values are held to <see cref="VitalPool.Max"/> (the character has finished loading).</summary>
		public byte ClampToMax;

		/// <summary>Seconds between regeneration beats.</summary>
		public float RegenTickRate;
	}

	/// <summary>Which pools a step changed.</summary>
	[System.Flags]
	public enum VitalChanges : byte
	{
		/// <summary>Nothing changed.</summary>
		None = 0,

		/// <summary>Health changed.</summary>
		Health = 1,

		/// <summary>Mana changed.</summary>
		Mana = 2,

		/// <summary>Stamina changed.</summary>
		Stamina = 4,
	}

	/// <summary>
	/// The regeneration rules over <see cref="CharacterVitals"/>: one tick's consumption sample and, on a beat, each pool's
	/// regeneration. The single implementation every caller steps (a character's own replicate and replays, and the
	/// batched pass), so they cannot disagree.
	/// </summary>
	/// <remarks>
	/// Pure and allocation-free: no engine, no managed references, so the same code runs in a job.
	/// </remarks>
	public static class VitalsRules
	{
		/// <summary>The window a regeneration rate is authored over: a rate of R restores R per this many seconds.</summary>
		public const float RegenAuthoringWindowSeconds = 5.0f;

		/// <summary>Values at or below this count as empty.</summary>
		public const float EmptyThreshold = 0.001f;

		/// <summary>
		/// Steps one tick: samples each pool for consumption and, when a beat is due and the character is not at zero
		/// health, regenerates each pool outside its lockout. Returns the pools whose <see cref="VitalPool.Current"/> changed.
		/// </summary>
		/// <param name="vitals">The character's vitals; values refreshed by the caller.</param>
		/// <param name="tick">The replicate tick being stepped.</param>
		public static VitalChanges Regenerate(ref CharacterVitals vitals, uint tick)
		{
			if (vitals.RegenInterval == 0u)
			{
				return VitalChanges.None;
			}
			if (vitals.HasLastProcessedRegenTick != 0 && (int)(tick - vitals.LastProcessedRegenTick) <= 0)
			{
				return VitalChanges.None;
			}

			vitals.LastProcessedRegenTick = tick;
			vitals.HasLastProcessedRegenTick = 1;

			NoteConsumption(ref vitals.Health, tick);
			NoteConsumption(ref vitals.Mana, tick);
			NoteConsumption(ref vitals.Stamina, tick);

			if (vitals.HasNextRegenTick == 0)
			{
				vitals.NextRegenTick = tick + vitals.RegenInterval;
				vitals.HasNextRegenTick = 1;
			}

			if ((int)(tick - vitals.NextRegenTick) < 0)
			{
				return VitalChanges.None;
			}
			vitals.NextRegenTick += vitals.RegenInterval;

			if (IsHealthDepleted(in vitals))
			{
				return VitalChanges.None;
			}

			bool clamp = vitals.ClampToMax != 0;
			VitalChanges changed = VitalChanges.None;
			if (RegeneratePool(ref vitals.Health, vitals.RegenTickRate, vitals.LockoutTicks, clamp, tick))
			{
				changed |= VitalChanges.Health;
			}
			if (RegeneratePool(ref vitals.Mana, vitals.RegenTickRate, vitals.LockoutTicks, clamp, tick))
			{
				changed |= VitalChanges.Mana;
			}
			if (RegeneratePool(ref vitals.Stamina, vitals.RegenTickRate, vitals.LockoutTicks, clamp, tick))
			{
				changed |= VitalChanges.Stamina;
			}
			return changed;
		}

		/// <summary>True when the character has health and it is at zero.</summary>
		public static bool IsHealthDepleted(in CharacterVitals vitals) =>
			vitals.Health.Present != 0 && vitals.Health.Current <= 0.0f;

		/// <summary>Records a drop below the last sample as consumption, then takes a new sample.</summary>
		public static void NoteConsumption(ref VitalPool pool, uint tick)
		{
			if (pool.Present == 0)
			{
				return;
			}
			float current = pool.Current;
			if (pool.HasObserved != 0 && current < pool.LastObserved)
			{
				pool.HasConsumed = 1;
				pool.ConsumedTick = tick;
			}
			pool.HasObserved = 1;
			pool.LastObserved = current;
		}

		/// <summary>True while a drop seen <paramref name="lockoutTicks"/> or fewer ticks ago holds the pool's regeneration.</summary>
		public static bool IsWithinLockout(in VitalPool pool, uint lockoutTicks, uint tick) =>
			pool.HasConsumed != 0 && (int)(tick - pool.ConsumedTick) < (int)lockoutTicks;

		/// <summary>
		/// A value as the pool holds it: empty at or below <see cref="EmptyThreshold"/>, and no higher than the ceiling once
		/// <paramref name="clampToMax"/> applies.
		/// </summary>
		public static float Clamp(float value, int max, bool clampToMax)
		{
			if (value <= EmptyThreshold)
			{
				return 0.0f;
			}
			if (clampToMax && value >= max)
			{
				return max;
			}
			return value;
		}

		/// <summary>One beat of a pool's regeneration; true when its value changed. Samples the result either way.</summary>
		private static bool RegeneratePool(ref VitalPool pool, float regenTickRate, uint lockoutTicks, bool clampToMax, uint tick)
		{
			if (pool.Present == 0 || pool.RegenPresent == 0 || IsWithinLockout(in pool, lockoutTicks, tick))
			{
				return false;
			}

			float perSecond = pool.Regen / RegenAuthoringWindowSeconds;
			float amount = perSecond * regenTickRate * 1;
			float clamped = Clamp(pool.Current + amount, pool.Max, clampToMax);
			bool changed = clamped != pool.Current;
			pool.Current = clamped;

			pool.HasObserved = 1;
			pool.LastObserved = pool.Current;
			return changed;
		}
	}
}
