using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// A single non-resource character attribute entry, as the attribute members carry it
	/// (<see cref="CharacterAttributeControllerOwnerComponent.Attributes"/>,
	/// <see cref="CharacterAttributeControllerComponent.ObservedAttributes"/>). The list member sends only the entries that
	/// changed, so unchanged attributes contribute zero network bytes.
	/// <para>
	/// Resource attributes (HP/MP/Stamina) are NOT carried by this entry — they ride
	/// <see cref="CharacterAttributeResourceState"/> on the reconcile payload because they
	/// also need <c>CurrentValue</c> + <c>RegenTickAccum</c> state that base attributes do not have.
	/// </para>
	/// <para>
	/// Only <see cref="Value"/> (authoritative base) and <see cref="ExternalModifier"/>
	/// (sum of buff / equipment / region contributions) are reconciled.
	/// <c>FormulaModifier</c> is intentionally recomputed locally via the dependency graph
	/// (<c>CharacterAttribute.ApplyChildren</c>): replicating it would (a) cost bandwidth for a
	/// derived value and (b) potentially overwrite a more up-to-date local computation.
	/// </para>
	/// </summary>
	[NetworkType]
	public struct AttributeReconcileEntry : IEquatable<AttributeReconcileEntry>
	{
		/// <summary>The attribute template ID.</summary>
		public int TemplateID;

		/// <summary>Authoritative base value (pre-modifier).</summary>
		public int Value;

		/// <summary>Authoritative external modifier (sum of buff / equip / region contributions).</summary>
		public int ExternalModifier;

		/// <inheritdoc/>
		public bool Equals(AttributeReconcileEntry other)
		{
			return TemplateID == other.TemplateID &&
				   Value == other.Value &&
				   ExternalModifier == other.ExternalModifier;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is AttributeReconcileEntry other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = TemplateID;
				hash = (hash * 397) ^ Value;
				hash = (hash * 397) ^ ExternalModifier;
				return hash;
			}
		}

		/// <summary>
		/// The checksum of an attribute snapshot (<see cref="CharacterAttributeControllerOwnerComponent.AttributesChecksum"/>):
		/// the same on every peer and platform, so a wrong prediction of the snapshot alone opens a replay.
		/// </summary>
		/// <param name="entries">The snapshot, sorted by <see cref="TemplateID"/>; null or empty is 0.</param>
		/// <returns><see cref="ReconcileArrayReuse.EmptyChecksum"/> for none, else FNV-1a over the count and every field.</returns>
		public static uint Checksum(AttributeReconcileEntry[] entries)
		{
			if (entries == null || entries.Length == 0)
			{
				return ReconcileArrayReuse.EmptyChecksum;
			}
			uint checksum = ReconcileArrayReuse.Mix(ReconcileArrayReuse.ChecksumBasis, entries.Length);
			for (int i = 0; i < entries.Length; i++)
			{
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].TemplateID);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].Value);
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].ExternalModifier);
			}
			return checksum;
		}
	}
}