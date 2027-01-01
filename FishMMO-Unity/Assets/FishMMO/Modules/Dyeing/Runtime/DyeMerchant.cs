using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>An NPC that dyes equipment.</summary>
	[RequireComponent(typeof(SceneObjectNamer))]
	public class DyeMerchant : Interactable
	{
		/// <summary>What one dye costs, before the merchant's opinion of the customer (<see cref="PriceFor"/>).</summary>
		[Min(0)] public int DyePrice = 50;

		/// <inheritdoc />
		public override string Title => "Dye Merchant";

		/// <inheritdoc />
		public override Color TitleColor => TinyColor.ToUnityColor(TinyColor.lavender);

		/// <summary>What one dye costs <paramref name="character"/> here.</summary>
		public int PriceFor(IPlayerCharacter character) => Mathf.Max(0, InteractionGates.BuyPrice(character, this, DyePrice));
	}
}
