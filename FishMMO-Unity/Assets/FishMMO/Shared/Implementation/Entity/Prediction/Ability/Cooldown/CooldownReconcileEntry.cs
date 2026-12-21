using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// A single cooldown entry as it rides the reconcile: an element of
	/// <c>CooldownControllerComponent.Cooldowns</c> (the Abilities module), checked through
	/// <c>CooldownControllerComponent.CooldownsChecksum</c>.
	/// Implements <see cref="IEquatable{T}"/>: the list member discards an entry equal to the one it holds.
	/// </summary>
	/// <remarks>
	/// Producers emit entries in a stable order (the cooldown set's own): the list member is written entry by entry over
	/// what it holds (<see cref="ReconcileArrayReuse.Write{T}"/>), so an unstable order would send every entry on every change.
	/// </remarks>
	[NetworkType]
	public struct CooldownReconcileEntry : IEquatable<CooldownReconcileEntry>
	{
		/// <summary>The ability ID this cooldown is associated with.</summary>
		public long AbilityID;

		/// <summary>The absolute network tick at which this cooldown started.</summary>
		public uint StartTick;

		/// <summary>The duration of this cooldown in ticks.</summary>
		public uint DurationTicks;

		/// <summary>
		/// Compares all fields for equality. Used by the list member to tell which entries changed.
		/// </summary>
		public bool Equals(CooldownReconcileEntry other)
		{
			return AbilityID == other.AbilityID &&
				   StartTick == other.StartTick &&
				   DurationTicks == other.DurationTicks;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is CooldownReconcileEntry other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = AbilityID.GetHashCode();
				hash = (hash * 397) ^ StartTick.GetHashCode();
				hash = (hash * 397) ^ DurationTicks.GetHashCode();
				return hash;
			}
		}

		/// <summary>
		/// The checksum of a cooldown array, the same on every peer (<see cref="ReconcileArrayReuse.Mix(uint, int)"/>):
		/// <see cref="ReconcileArrayReuse.EmptyChecksum"/> for none, else the count and every entry's fields in order.
		/// </summary>
		/// <param name="entries">The array, in the order the snapshot holds it; null is empty.</param>
		public static uint Checksum(CooldownReconcileEntry[] entries)
		{
			int count = entries != null ? entries.Length : 0;
			if (count == 0)
			{
				return ReconcileArrayReuse.EmptyChecksum;
			}
			uint checksum = ReconcileArrayReuse.Mix(ReconcileArrayReuse.ChecksumBasis, count);
			for (int i = 0; i < count; i++)
			{
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].AbilityID);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].StartTick);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].DurationTicks);
			}
			return checksum;
		}
	}
}