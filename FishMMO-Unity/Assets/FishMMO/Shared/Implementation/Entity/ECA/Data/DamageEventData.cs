using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA event data for damage-related triggers. Carries the damage amount and
	/// damage attribute type. The damaged character is exposed on <see cref="EventData.TargetCharacter"/>.
	/// </summary>
	public class DamageEventData : EventData
	{
		/// <summary>
		/// The amount of damage dealt after modifiers.
		/// </summary>
		public int Amount { get; private set; }

		/// <summary>
		/// The damage attribute type (e.g. physical, fire) used in this damage event.
		/// </summary>
		public DamageAttributeTemplate DamageAttribute { get; private set; }

		/// <summary>
		/// Creates a new DamageEventData.
		/// </summary>
		/// <param name="initiator">The character whose triggers are being invoked.</param>
		/// <param name="target">The other character involved in the damage interaction.</param>
		/// <param name="amount">The damage amount after modifiers.</param>
		/// <param name="damageAttribute">The damage attribute type.</param>
		public DamageEventData(ICharacter initiator, ICharacter target, int amount, DamageAttributeTemplate damageAttribute)
			: base(initiator, target)
		{
			Amount = amount;
			DamageAttribute = damageAttribute;
		}

		/// <summary>
		/// Makes this instance what <c>new DamageEventData(initiator, target, amount, damageAttribute)</c> would be, for a
		/// hit's triggers. See <see cref="EventData.ResetEventData"/> for why that is safe.
		/// </summary>
		public void Reuse(ICharacter initiator, ICharacter target, int amount, DamageAttributeTemplate damageAttribute)
		{
			ResetEventData(initiator);
			TargetCharacter = target;
			Target = target?.GameObject;
			Amount = amount;
			DamageAttribute = damageAttribute;
		}
	}
}