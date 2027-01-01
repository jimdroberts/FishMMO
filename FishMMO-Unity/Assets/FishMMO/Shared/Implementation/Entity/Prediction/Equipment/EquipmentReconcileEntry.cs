using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Lightweight reconcile entry for a single equipped item slot.
	/// Only filled slots are carried — empty slots are omitted.
	/// </summary>
	/// <remarks>
	/// Every field is a whole number, so a list member carries the entry exactly and the checksum agrees on both peers.
	/// </remarks>
	[NetworkType]
	public struct EquipmentReconcileEntry : IEquatable<EquipmentReconcileEntry>
	{
		/// <summary>Maximum number of equipment entries per reconcile payload.</summary>
		public const int MaxEntries = 64;

		/// <summary>Item template ID (0 = empty slot, omitted from reconcile).</summary>
		public int TemplateID;
		/// <summary>Equipment slot index (byte cast of ItemSlot).</summary>
		public byte Slot;
		/// <summary>Item generation seed (0 if not generated).</summary>
		public int Seed;
		/// <summary>
		/// The item's identity — its <c>character_item</c> row id, and the same value the attribute
		/// ledger keys its contribution by.
		/// </summary>
		/// <remarks>
		/// This used to be called <c>InstanceID</c> and carried a number that could not identify an
		/// item: rows were keyed <c>(character_id, slot)</c> across three tables with three identity
		/// sequences, so it changed when the item moved and collided across containers. The owner's
		/// reconcile could therefore not match a runtime item to its entry, and materialised a clone
		/// into the slot while the original stayed in the inventory. One table, one identity, and the
		/// match works.
		/// <para>
		/// Zero for an item the database has not written yet. <c>EquipmentController</c> treats that
		/// as "cannot be matched" rather than as a value.
		/// </para>
		/// </remarks>
		public long ItemID;
		/// <summary>
		/// The colour the item is dyed, for an item that has to be built from the entry. Not part of the checksum or of
		/// equality: a dye is not predicted, so one that differs is no reason to replay.
		/// </summary>
		public int Dye;

		/// <summary>Returns true if this entry matches the other entry on all fields.</summary>
		/// <param name="other">The other entry to compare.</param>
		/// <returns>True if all fields match.</returns>
		public bool Equals(EquipmentReconcileEntry other)
		{
			return TemplateID == other.TemplateID
				&& Slot == other.Slot
				&& Seed == other.Seed
				&& ItemID == other.ItemID;
		}

		/// <summary>Returns true if obj is an EquipmentReconcileEntry with matching fields.</summary>
		/// <param name="obj">The object to compare.</param>
		/// <returns>True if obj is an identical EquipmentReconcileEntry.</returns>
		public override bool Equals(object obj)
		{
			return obj is EquipmentReconcileEntry other && Equals(other);
		}

		/// <summary>Returns a hash code combining all fields for use in dictionaries and sets.</summary>
		/// <returns>Hash code for this entry.</returns>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = 17;
				hash = hash * 31 + TemplateID;
				hash = hash * 31 + Slot;
				hash = hash * 31 + Seed;
				hash = hash * 31 + ItemID.GetHashCode();
				return hash;
			}
		}

		/// <summary>
		/// The checksum of an equipment array, the same on every peer (<see cref="ReconcileArrayReuse.Mix(uint, int)"/>):
		/// <see cref="ReconcileArrayReuse.EmptyChecksum"/> for none, else the count and every entry's fields in order.
		/// </summary>
		/// <param name="entries">The array, in socket order; null is empty.</param>
		/// <returns>The checksum.</returns>
		public static uint Checksum(EquipmentReconcileEntry[] entries)
		{
			int count = entries != null ? entries.Length : 0;
			if (count == 0)
			{
				return ReconcileArrayReuse.EmptyChecksum;
			}
			uint checksum = ReconcileArrayReuse.Mix(ReconcileArrayReuse.ChecksumBasis, count);
			for (int i = 0; i < count; i++)
			{
				EquipmentReconcileEntry entry = entries[i];
				checksum = ReconcileArrayReuse.Mix(checksum, entry.TemplateID);
				checksum = ReconcileArrayReuse.Mix(checksum, (int)entry.Slot);
				checksum = ReconcileArrayReuse.Mix(checksum, entry.Seed);
				checksum = ReconcileArrayReuse.Mix(checksum, entry.ItemID);
			}
			return checksum;
		}
	}
}