#if UNITY_EDITOR
using System.Collections.Generic;
using FishMMO.Shared;
using static FishMMO.Tutorials.TutorialAssets;

namespace FishMMO.Tutorials
{
	/// <summary>The Orc prologue, The Black Quarry: a slavers' pit under a volcano, on the night it breaks.</summary>
	internal static class BlackQuarryContent
	{
		public static TutorialPrologue Prologue() => new TutorialPrologue
		{
			Race = "Orc",
			Title = "The Black Quarry",
			Keeper = TemplateFolder + "/NPCs/Black Quarry Smuggler.asset",
			OpeningLines = new List<string>
			{
				"The Black Quarry. The slavers say nobody has ever walked out of it.",
				"You have broken stone here for so long that you have stopped counting.",
				"Tonight the mountain breaks instead.",
				"And with it, your chain.",
			},
			LeavingLines = new List<string> { "The longship takes whoever is left.", "Behind you, the mountain comes down. Ahead, nobody owns you." },
			Shouts = new List<string> { "That one's loose! Stop them!", "Back to your chain!", "The master wants that one alive!", "Go round! Cut them off!" },
			Chasers = () => TutorialContent.Gang("Orc"),
			Trinket = "Overseer's Signet",
			TrinketDescription = "A heavy ring with the slavers' mark. A smuggler will not ask where it came from.",
			LootName = "Overseer Loot",
			PracticeRace = "Construct/Animated Armor",
			PracticeBody = "Armour Post",
			EnemyRace = "Orc",
			EnemySide = "Slavers",
			KnownCard = "The overseer's scroll taught you a template: Ember Orb, a flame that only hangs in the air. It needs an effect to fly.",
			BindstoneCard = "The stone at the back of the cave is a bindstone. Use one in a town, and that is where you wake up after you fall.",
			Words = new Dictionary<string, (string, string)>
			{
				["jump"] = ("Press [Jump] to jump to the next pillar.", "Keep running and jump at the edge. If you fall, you start again from the last pillar."),
				["chapel"] = ("The rocks have cut them off. Go in among the old stones.", "Follow the arrow."),
				["sword"] = ("A sword, by the anvil where they made the chains. Go to it and press [Interact] to pick it up.", "Look straight at it from close by."),
				["practice"] = ("That is an overseer's armour on the post. Face it and press the ability's number.", "Windows open? [ToggleMouseMode] gives you the view back. Punch works too: it costs nothing."),
				["fold"] = ("The only way out leads through the fighting pit. Go and look.", ""),
				["enemy1"] = ("Overseers attack when you come too close. This one is counting coins, and sees as far as the ring. Face it and attack!", "The number on the bar shows when you can use the ability again. Use your fists in between."),
				["enemy2"] = ("This one has seen you! Look at it and press [PinTarget] to keep it as your target.", "Keep facing it and use your ability whenever it is ready."),
				["search"] = ("Search the body with [Interact], and take everything. They owe you.", "Go to the overseer you beat last and look at the body."),
				["read"] = ("Read the scroll: right-click it in your inventory. It teaches you a part of an ability.", "[Inventory] opens the inventory. Stand still while you read."),
				["camp"] = ("There is firelight in the cave by the sea. Others got out before you.", ""),
				["sell"] = ("Talk to the smuggler with [Interact], and sell the signet.", "Choose Sell in the smuggler's window, then the signet."),
				["effect"] = ("Buy the effect Forward Motion from the smuggler.", "It is under Effects."),
				["craft"] = ("The shaman joins them. Choose Ember Orb, add Forward Motion, and craft.", "Talk to the shaman at the fire with [Interact]."),
				["throw"] = ("Your own ability! Put it on the bar and throw it at the armour on the post.", "[Abilities] opens your abilities. Aim with the middle of the screen."),
				["ferry"] = ("It is time to go. The longship is waiting at the jetty.", ""),
			},
		};
	}
}
#endif
