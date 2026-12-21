using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// A single buff entry of the reconcile: an entry of <see cref="BuffControllerOwnerComponent.Buffs"/>, checked through
	/// <see cref="BuffControllerOwnerComponent.BuffsChecksum"/>.
	/// Uses tick-based timing fields (<see cref="ExpiryTick"/>, <see cref="NextTickTick"/>)
	/// mirroring <see cref="CooldownReconcileEntry"/>'s immutable tick design.
	/// Tick values are absolute ticks in the controlling client's tick domain, so they are stable between structural
	/// changes (add/remove/stack): the list member writes only the entries that changed
	/// (<see cref="ReconcileArrayReuse.Write{T}"/>). Every field is a whole number, so the member carries them exactly and
	/// <see cref="Checksum"/> agrees on both peers.
	/// </summary>
	[NetworkType]
	public struct BuffReconcileEntry : IEquatable<BuffReconcileEntry>
	{
		/// <summary>The buff template ID.</summary>
		public int TemplateID;

		/// <summary>Absolute network tick at which this buff expires.</summary>
		public uint ExpiryTick;

		/// <summary>Absolute network tick at which the next OnTick fires.</summary>
		public uint NextTickTick;

		/// <summary>Current stack count for this buff.</summary>
		public int Stacks;

		/// <summary>Number of ticks remaining for periodic effects.</summary>
		public int TickCount;

		/// <summary>
		/// Running sum of <c>(1 + Stacks)</c> for each tick that has fired on this buff.
		/// See <see cref="Buff.CumulativeTickMultiplier"/> for the rationale.
		/// Carried in the reconcile entry so rollback replay and post-reconcile
		/// buff removal both reverse exactly the cumulative modifier applied.
		/// </summary>
		public int CumulativeTickMultiplier;

		/// <summary>
		/// What is left of a spendable buff — see <see cref="Buff.RemainingCharges"/>.
		/// </summary>
		/// <remarks>
		/// Here for the same reason <see cref="CumulativeTickMultiplier"/> is: it is per-buff state
		/// the owner and the server can move independently. The server SPENDS it as hits land, while
		/// the owner REFILLS it every time a channelled block re-applies its buff — so left out, the
		/// owner's shield would read full for the whole channel while the server's was already
		/// empty, and the player would keep blocking against a barrier that was not there.
		/// </remarks>
		public int RemainingCharges;

		/// <summary>
		/// Compares all fields for equality.
		/// </summary>
		public bool Equals(BuffReconcileEntry other)
		{
			return TemplateID == other.TemplateID &&
				   ExpiryTick == other.ExpiryTick &&
				   NextTickTick == other.NextTickTick &&
				   Stacks == other.Stacks &&
				   TickCount == other.TickCount &&
				   CumulativeTickMultiplier == other.CumulativeTickMultiplier &&
				   RemainingCharges == other.RemainingCharges;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is BuffReconcileEntry other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = TemplateID;
				hash = (hash * 397) ^ ExpiryTick.GetHashCode();
				hash = (hash * 397) ^ NextTickTick.GetHashCode();
				hash = (hash * 397) ^ Stacks;
				hash = (hash * 397) ^ TickCount;
				hash = (hash * 397) ^ CumulativeTickMultiplier;
				hash = (hash * 397) ^ RemainingCharges;
				return hash;
			}
		}

		/// <summary>
		/// The checksum of a buff array, the same on every peer (<see cref="ReconcileArrayReuse.Mix(uint, int)"/>):
		/// <see cref="ReconcileArrayReuse.EmptyChecksum"/> for none, else the count and every entry's fields in order.
		/// </summary>
		/// <param name="entries">The array, in the controller's key order; null is empty.</param>
		public static uint Checksum(BuffReconcileEntry[] entries)
		{
			int count = entries != null ? entries.Length : 0;
			if (count == 0)
			{
				return ReconcileArrayReuse.EmptyChecksum;
			}
			uint checksum = ReconcileArrayReuse.Mix(ReconcileArrayReuse.ChecksumBasis, count);
			for (int i = 0; i < count; i++)
			{
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].TemplateID);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].ExpiryTick);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].NextTickTick);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].Stacks);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].TickCount);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].CumulativeTickMultiplier);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].RemainingCharges);
			}
			return checksum;
		}
	}
}