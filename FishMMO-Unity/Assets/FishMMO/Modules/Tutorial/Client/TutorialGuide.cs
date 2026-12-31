using System;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>The windows of the game, the key each opens with, and the short explanations a player meets once.</summary>
	public static class TutorialGuide
	{
		/// <summary>A window or a key worth knowing.</summary>
		public readonly struct Entry
		{
			/// <summary>The input action, whose key is shown.</summary>
			public readonly string Action;
			public readonly string Name;
			public readonly string About;
			/// <summary>The control it opens, or null for a key that opens none.</summary>
			public readonly string Window;

			public Entry(string action, string name, string about, string window = null)
			{
				Action = action;
				Name = name;
				About = about;
				Window = window;
			}
		}

		public static readonly Entry[] Entries =
		{
			new Entry("Inventory", "Inventory", "What you carry", "UIInventory"),
			new Entry("Equipment", "Equipment", "What you wear, and your numbers", "UIEquipment"),
			new Entry("Abilities", "Abilities", "What you can do, and the parts you know", "UIAbilities"),
			new Entry("WorldMap", "World map", "Where you are, and where to go", "UIMap"),
			new Entry("Minimap", "Small map", "Shows or hides it", "UIMinimap"),
			new Entry("Achievements", "Achievements", "What you have done", "UIAchievements"),
			new Entry("Factions", "Factions", "Who likes you, and who does not", "UIFactions"),
			new Entry("Lore", "Lore", "What you have found out", "UILore"),
			new Entry("Guild", "Guild", "The guild you belong to", "UIGuild"),
			new Entry("Party", "Party", "Who travels with you", "UIParty"),
			new Entry("Friends", "Friends", "Who is online", "UIFriendList"),
			new Entry("Pet", "Pet", "Orders for your companion", "UIPetControl"),
			new Entry("Options", "Options", "Keys, picture, sound", "UIOptions"),
			new Entry("Menu", "Game menu", "Everything else, and this guide", "UIMenu"),
			new Entry("CarriedLight", "Carried light", "Lights or puts out your torch"),
			new Entry("PinTarget", "Keep target", "Keeps the one you look at in view"),
			new Entry("Crouch", "Crouch", "Harder to notice"),
			new Entry("ToggleMouseMode", "Free the mouse", "To click on windows"),
			new Entry("Chat", "Chat", "Talk to others"),
			new Entry("CloseLastUI", "Close a window", "The one opened last"),
		};

		/// <summary>A short explanation, shown the first time its window opens or its moment comes.</summary>
		public readonly struct Tip
		{
			/// <summary>Its bit in the character's record (0 to 62). Never used again for another.</summary>
			public readonly byte Bit;
			/// <summary>The control whose opening brings it.</summary>
			public readonly string Window;
			/// <summary>Otherwise, when it comes.</summary>
			public readonly Func<IPlayerCharacter, bool> When;
			public readonly string Title;
			public readonly string Text;

			public Tip(byte bit, string window, Func<IPlayerCharacter, bool> when, string title, string text)
			{
				Bit = bit;
				Window = window;
				When = when;
				Title = title;
				Text = text;
			}
		}

		/// <summary>The welcome at the starting location: a tip like the others, so that it comes once.</summary>
		public const byte WelcomeBit = 62;

		public static readonly Tip[] Tips =
		{
			new Tip(0, "UIBank", null, "The bank", "What you leave here is safe, and the same in every town. Drag items between the two windows."),
			new Tip(1, "UIMail", null, "Mail", "Letters wait for whoever is away, and can carry an item or coins. What you send leaves your bag at once."),
			new Tip(2, "UIAuctionHouse", null, "The auction house", "Sell to other players for the price you ask. Coins and unsold items come to you by mail. The deposit is not returned."),
			new Tip(3, "UIHousingPlot", null, "A plot of land", "Buy it, build on it, and choose who may come in. Pay the rent ahead: a plot whose rent runs out is lost."),
			new Tip(4, null, character => character.TryGet(out ICharacterMount mount) && mount.IsMounted, "In the saddle", "Riding is faster than running and spares your stamina. Attacking, being hit, deep water or a roof overhead puts you back on your feet."),
			new Tip(5, "UIDungeonFinder", null, "Dungeons", "Bring friends or a mercenary, and a light: it is dark down there."),
			new Tip(6, "UIMercenary", null, "Mercenaries", "They fight beside you and take a place in your party. One who falls is gone for good, but the gear you gave stays yours."),
		};
	}
}
