#if UNITY_EDITOR
using System.Collections.Generic;
using FishMMO.Shared;
using static FishMMO.Tutorials.TutorialAssets;

namespace FishMMO.Tutorials
{
	/// <summary>The Elf prologue, The Lantern Boughs: a village high in old trees, on the night the blight reaches it.</summary>
	internal static class LanternBoughsContent
	{
		public static TutorialPrologue Prologue() => new TutorialPrologue
		{
			Race = "Elf",
			Title = "The Lantern Boughs",
			Keeper = TemplateFolder + "/NPCs/Lantern Boughs Herbalist.asset",
			OpeningLines = new List<string>
			{
				"The Lantern Boughs. Trees older than any kingdom, and lights grown from seed.",
				"No lantern here has gone out in living memory.",
				"Tonight they are going out one by one, from the roots up.",
				"Something violet is climbing the trunks, and the beasts below have changed.",
			},
			LeavingLines = new List<string> { "The gate opens for whoever is left.", "Behind you, the last lanterns. Ahead, another place's morning." },
			// Boars do not shout: it is the village that calls out.
			Shouts = new List<string> { "They are on the bridges!", "Run! Do not look down!", "The blight is in them!", "To the glade! Quickly!" },
			Chasers = TutorialContent.BlightedHerd,
			Trinket = "Tarnished Seed Lantern",
			TrinketDescription = "A lantern grown from a seed, gone dark. Its silver rim is still worth something to a herbalist.",
			LootName = "Blighted Boar Loot",
			PracticeRace = "Construct/Wood Golem",
			PracticeBody = "Carved Guardian",
			EnemyAnimal = TutorialContent.BlightedBoar,
			KnownCard = "The scroll taught you a template: Ember Orb, a flame that only hangs in the air. It needs an effect to fly.",
			BindstoneCard = "The stone among the roots is a bindstone. Use one in a town, and that is where you wake up after you fall.",
			Words = new Dictionary<string, (string, string)>
			{
				["jump"] = ("Press [Jump] to leap to the next bough.", "Keep running and jump at the edge. If you fall, you start again from the last bough."),
				["chapel"] = ("They cannot follow you here. Go on into the seed glade.", "Follow the arrow."),
				["sword"] = ("A sword, held in the roots of the fallen guardian. Go to it and press [Interact] to take it.", "Look straight at it from close by."),
				["practice"] = ("Face the carved guardian and press the ability's number.", "Windows open? [ToggleMouseMode] gives you the view back. Punch works too: it costs nothing."),
				["fold"] = ("The way out leads through the hollow. Go and look.", ""),
				["enemy1"] = ("The blight has taken this boar. It attacks when you come too close: it sees as far as the ring. Face it and attack!", "The number on the bar shows when you can use the ability again. Use your fists in between."),
				["enemy2"] = ("This one has seen you! Look at it and press [PinTarget] to keep it as your target.", "Keep facing it and use your ability whenever it is ready."),
				["search"] = ("A courier's satchel hangs from its tusks. Search the body with [Interact], and take everything.", "Go to the boar you beat last and look at the body."),
				["read"] = ("Read the courier's scroll: right-click it in your inventory. It teaches you a part of an ability.", "[Inventory] opens the inventory. Stand still while you read."),
				["camp"] = ("There is light inside the great root. Some of your people are still alive.", ""),
				["sell"] = ("Talk to the herbalist with [Interact], and sell the dead lantern.", "Choose Sell in the herbalist's window, then the lantern."),
				["effect"] = ("Buy the effect Forward Motion from the herbalist.", "It is under Effects."),
				["craft"] = ("The elder joins them. Choose Ember Orb, add Forward Motion, and craft.", "Talk to the elder at the pool of light with [Interact]."),
				["throw"] = ("Your own ability! Put it on the bar and throw it at the carved guardian.", "[Abilities] opens your abilities. Aim with the middle of the screen."),
				["ferry"] = ("It is time to go. The moon gate will not stay open for long.", ""),
			},
		};
	}
}
#endif
