#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using static FishMMO.Tutorials.TutorialAssets;

namespace FishMMO.Tutorials
{
	/// <summary>The Human prologue, Harrow's End: a farming village on the morning the raiders come.</summary>
	internal static class HarrowsEndContent
	{
		public static TutorialPrologue Prologue() => new TutorialPrologue
		{
			Race = "Human",
			Title = "Harrow's End",
			Keeper = TemplateFolder + "/NPCs/Harrow's End Baker.asset",
			OpeningLines = new List<string>
			{
				"Harrow's End. The last village before the river, and the first wheat of the year.",
				"The militia marched north nine days ago. Nobody has heard from them.",
				"The raiders have.",
				"At first light they come over the fields with fire.",
			},
			LeavingLines = new List<string> { "The ferry takes whoever is left.", "Behind you, smoke. Ahead, a town that has never heard your name." },
			Shouts = new List<string> { "There! On the roof!", "Don't let that one get away!", "Cut them off at the mill!", "After them!" },
			Chasers = () => TutorialContent.Gang("Human"),
			Trinket = "Stolen Candlestick",
			TrinketDescription = "Brass, from somebody's table in Harrow's End. Worth more to a merchant than to you.",
			LootName = "Raider Scout Loot",
			PracticeRace = "Construct/Scarecrow",
			EnemyRace = "Human",
			EnemySide = "Brigands",
			KnownCard = "Your scroll taught you a template: Ember Orb, a flame that only hangs in the air. It needs an effect to fly.",
			BindstoneCard = "The stone by the wagons is a bindstone. Use one in a town, and that is where you wake up after you fall.",
			Words = new Dictionary<string, (string, string)>
			{
				["jump"] = ("Press [Jump] to jump across.", "Keep running and jump at the edge. If you fall, you start again from the last roof."),
				["chapel"] = ("They lost you. Get into the militia chapel.", "Follow the arrow."),
				["sword"] = ("A sword! Go to it and press [Interact] to pick it up.", "Look straight at it from close by."),
				["practice"] = ("Face the straw figure and press the ability's number.", "Windows open? [ToggleMouseMode] gives you the view back. Punch works too: it costs nothing."),
				["fold"] = ("The road runs through the sheepfold. Go and look.", ""),
				["enemy1"] = ("Enemies attack when you come too close. This one sees as far as the ring. Face it and attack!", "The number on the bar shows when you can use the ability again. Use your fists in between."),
				["enemy2"] = ("This one has seen you! Look at it and press [PinTarget] to keep it as your target.", "Keep facing it and use your ability whenever it is ready."),
				["search"] = ("Search the body with [Interact], and take everything.", "Go to the scout you beat last and look at the body."),
				["read"] = ("Read the scroll: right-click it in your inventory. It teaches you a part of an ability.", "[Inventory] opens the inventory. Stand still while you read."),
				["camp"] = ("There is smoke of a camp fire down the road. Friends, this time.", ""),
				["sell"] = ("Talk to the baker with [Interact], and sell the candlestick.", "Choose Sell in the baker's window, then the candlestick."),
				["effect"] = ("Buy the effect Forward Motion from the baker.", "It is under Effects."),
				["craft"] = ("The hedge mage joins them. Choose Ember Orb, add Forward Motion, and craft.", "Talk to the mage at the glowing table with [Interact]."),
				["throw"] = ("Your own ability! Put it on the bar and throw it at the straw figure.", "[Abilities] opens your abilities. Aim with the middle of the screen."),
				["ferry"] = ("It is time to go. The last ferry is waiting at the river.", ""),
			},
		};
	}
}
#endif
