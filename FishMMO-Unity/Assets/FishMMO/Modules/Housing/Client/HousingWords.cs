using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The server's housing answers in words, for every housing window.
	/// </summary>
	public static class HousingWords
	{
		/// <summary>What an answer means to the player who asked.</summary>
		public static string Describe(HousingResult result)
		{
			switch (result)
			{
				case HousingResult.Success: return "Done.";
				case HousingResult.Disabled: return "Housing is not open on this server.";
				case HousingResult.UnknownPlot: return "This plot is still being surveyed. Try again in a moment.";
				case HousingResult.NotTheOwner: return "Only the owner can do that.";
				case HousingResult.NotPermitted: return "You are not allowed to do that here.";
				case HousingResult.WrongState: return "The plot has changed since you looked. Look again.";
				case HousingResult.CannotAfford: return "You cannot afford it.";
				case HousingResult.AlreadyClaimed: return "Somebody else owns this plot now.";
				case HousingResult.AlreadyOwnsLand: return "You already own land. One house each.";
				case HousingResult.DoesNotFit: return "It does not fit on the plot there.";
				case HousingResult.NothingStored: return "That is no longer in your vault.";
				case HousingResult.PriceChanged: return "The price has changed. Check it and try again.";
				case HousingResult.TooFar: return "You are too far away.";
				case HousingResult.NoSuchCharacter: return "No character of that name lives on this world.";
				case HousingResult.NoRoom: return "There is no room in your bank or bags.";
				case HousingResult.NotRetrievable: return "That cannot be taken out of the vault.";
				case HousingResult.GateClosed: return "The gate that brought you here has closed.";
				case HousingResult.SpaceTaken: return "Another building is in the way.";
				case HousingResult.GroundNotLevel: return "The ground is too uneven there.";
				case HousingResult.BadRequest: return "That cannot be built.";
				case HousingResult.PlotFull: return "There is no room for more buildings on this plot.";
				case HousingResult.TooFast: return "Too fast. Wait a moment and try again.";
				case HousingResult.CannotAct: return "You cannot do that right now.";
				case HousingResult.BlocksPost: return "That would block the deed post.";
				case HousingResult.SomeoneBuilding: return "Somebody else is building here.";
				case HousingResult.NotBuilding: return "Building here has been closed. Open it again from the deed post.";
				case HousingResult.NoKit: return "You carry no kit of that building.";
				case HousingResult.NoSuchStructure: return "That building is already gone.";
				default: return "Something went wrong. Nothing was changed.";
			}
		}

		/// <summary>True for an answer that says nothing about the plot: asking again at once would only be refused again.</summary>
		public static bool IsRefusedUnread(HousingResult result)
		{
			return result == HousingResult.TooFast || result == HousingResult.CannotAct;
		}

		/// <summary>What the money is called.</summary>
		public static string Currency(int currencyTemplateID)
		{
			CharacterAttributeTemplate template = currencyTemplateID != 0
				? CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(currencyTemplateID)
				: null;
			// The shipped currency attribute is named "Currency", which reads as a label rather than a coin.
			return template == null || string.IsNullOrEmpty(template.Name) || template.Name == "Currency" ? "gold" : template.Name;
		}

		/// <summary>A structure's size, as wide by deep by high.</summary>
		public static string Size(PlotStructureTemplate template)
		{
			Vector2 footprint = template.SafeFootprint;
			return $"{footprint.x:0.#} x {footprint.y:0.#} m, {template.SafeHeight:0.#} m tall";
		}
	}
}
