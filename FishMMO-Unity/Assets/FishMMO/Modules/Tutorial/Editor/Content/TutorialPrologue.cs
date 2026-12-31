#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// What makes one race's prologue its own: its scene, its words, who stands in the way and who chases. What is taught, and
	/// in which order, is the same for every race (<see cref="Steps"/>).
	/// </summary>
	internal sealed class TutorialPrologue
	{
		/// <summary>The race's asset name, and the name its enemies go by in the tutorial system.</summary>
		public string Race;
		/// <summary>The title, the scene's name and the asset's name.</summary>
		public string Title;
		/// <summary>The shopkeeper's stock, written by the scene's builder.</summary>
		public string Keeper;

		public List<string> OpeningLines, LeavingLines, Shouts;
		public Func<List<TutorialFigure>> Chasers;

		/// <summary>What is sold to the shopkeeper: its name, its description, and nothing else that matters.</summary>
		public string Trinket, TrinketDescription;
		/// <summary>The name of the last enemy's loot.</summary>
		public string LootName;

		/// <summary>The practice figure: a race nothing else in the game stands for yet, and the body it gets.</summary>
		public string PracticeRace, PracticeBody;
		/// <summary>The species the enemies are, for a race that fights animals; else they are <see cref="EnemyRace"/> sworn to <see cref="EnemySide"/>.</summary>
		public Func<Nucleus.Integrations.Unity.Systems.NetworkSystemObject> EnemyAnimal;
		public string EnemyRace, EnemySide;

		/// <summary>The race's own words for the steps that tell its story: a step's name, its text and its later hint. Every name of <see cref="Told"/>.</summary>
		public Dictionary<string, (string Text, string Hint)> Words;
		/// <summary>The one card that names the race's bindstone, and the one that names what taught the first template.</summary>
		public string BindstoneCard, KnownCard;

		public string Practice => Race + " Practice";
		public string First => Race + " First";
		public string Second => Race + " Second";
		public string PracticeAgain => Race + " Practice Again";

		/// <summary>The steps whose words are the race's own.</summary>
		public static readonly string[] Told =
		{
			"jump", "chapel", "sword", "practice", "fold", "enemy1", "enemy2", "search", "read", "camp", "sell", "effect", "craft", "throw", "ferry",
		};

		/// <summary>How far the two enemies see, metres. The first is walked up to; the second sees whoever enters.</summary>
		public const float FirstSight = 7f, SecondSight = 26f;

		/// <summary>The lessons, in the order every race learns them.</summary>
		public List<TutorialStep> Steps(BaseItemTemplate sword, BaseItemTemplate potion, BaseItemTemplate scroll, BaseItemTemplate trinket,
			AbilityTemplate orb, AbilityEvent forward)
		{
			TutorialCard Card(string title, string text, string highlight = "") => new TutorialCard { Title = title, Text = text, Highlight = highlight };
			var steps = new List<TutorialStep>
			{
				// ── Run ─────────────────────────────────────────────────────────────────────────
				new TutorialStep { Id = "film", Phase = 1, Goal = TutorialGoal.WatchFilm },
				new TutorialStep
				{
					Id = "run", Phase = 1, Goal = TutorialGoal.Reach, Marker = "RunEnd",
					Text = "Run! Hold [Move/up] and look around with the mouse.",
					Hint = "[Move/left] and [Move/right] step aside, [Move/down] goes back.", HintSeconds = 6f,
				},
				new TutorialStep { Id = "jump", Phase = 1, Goal = TutorialGoal.Reach, Marker = "AfterShortGaps", HintSeconds = 12f },
				new TutorialStep
				{
					Id = "sprint", Phase = 1, Goal = TutorialGoal.Reach, Marker = "AfterWideGaps", Highlight = "stamina",
					Text = "Too wide? Hold [Sprint] to sprint, then jump at the edge.",
					Hint = "Sprinting and jumping use stamina. It comes back when you slow down.", HintSeconds = 10f,
				},
				// ── Arm yourself ────────────────────────────────────────────────────────────────
				new TutorialStep { Id = "chapel", Phase = 2, Checkpoint = true, ReturnTo = "AfterWideGaps", Goal = TutorialGoal.Reach, Marker = "Chapel", HintSeconds = 10f },
				new TutorialStep { Id = "sword", Phase = 2, Checkpoint = true, ReturnTo = "Chapel", Goal = TutorialGoal.HaveItem, Subject = sword, Marker = "Sword" },
				new TutorialStep
				{
					Id = "windows", Phase = 2, Goal = TutorialGoal.OpenWindows, Windows = new List<string> { "UIInventory", "UIEquipment" }, Count = 2,
					Text = "Open your inventory with [Inventory] and your equipment with [Equipment].",
				},
				new TutorialStep
				{
					Id = "equip", Phase = 2, Goal = TutorialGoal.WearItem, Subject = sword, Highlight = "UIInventory,UIEquipment",
					Text = "Drag the sword onto the weapon slot.",
					Hint = "Windows closed? [Inventory] and [Equipment] open them. [ToggleMouseMode] frees the mouse.", HintSeconds = 12f,
				},
				new TutorialStep
				{
					Id = "choose", Phase = 2, Checkpoint = true, ReturnTo = "Chapel", Goal = TutorialGoal.ChooseAbility,
					Text = "Choose how you fight.",
				},
				new TutorialStep
				{
					Id = "bar", Phase = 2, Goal = TutorialGoal.AbilityOnBar, Highlight = "UIAbilities,hotbar",
					Text = "Open your abilities with [Abilities]. Drag the new one to the bar below.",
					Hint = "Hold the left mouse button on its picture, move it over a free slot, and let go.",
				},
				new TutorialStep
				{
					Id = "practice", Phase = 2, Goal = TutorialGoal.Hit, Count = 3, Encounter = Practice, Marker = "Dummy", Highlight = "hotbar",
					Brings = new List<string> { Practice },
				},
				// ── Fight ───────────────────────────────────────────────────────────────────────
				new TutorialStep
				{
					Id = "bars", Phase = 3, Checkpoint = true, ReturnTo = "Chapel", Goal = TutorialGoal.ReadCards,
					Cards = new List<TutorialCard>
					{
						Card("Health", "Health keeps you alive. At nothing you fall, and wake up at the last safe place.", "health"),
						Card("Mana", "Mana pays for magic. It comes back by itself.", "mana"),
						Card("Stamina", "Stamina pays for sprinting, jumping and melee attacks. It comes back faster when you rest.", "stamina"),
					},
				},
				new TutorialStep { Id = "fold", Phase = 3, Goal = TutorialGoal.Reach, Marker = "Fold" },
				new TutorialStep
				{
					Id = "enemy1", Phase = 3, Goal = TutorialGoal.Defeat, Encounter = First, Marker = "Scout1", Ring = FirstSight,
					Brings = new List<string> { First }, HintSeconds = 12f,
				},
				new TutorialStep
				{
					Id = "enemy2", Phase = 3, Checkpoint = true, ReturnTo = "Fold", Goal = TutorialGoal.Defeat, Encounter = Second, Marker = "Scout2",
					Brings = new List<string> { Second }, HintSeconds = 10f,
				},
				new TutorialStep
				{
					Id = "recover", Phase = 3, Goal = TutorialGoal.ReadCards,
					Cards = new List<TutorialCard> { Card("Well fought", "Out of danger, health, mana and stamina come back by themselves. Food and potions are faster.", "health") },
				},
				// ── Learn the trade ─────────────────────────────────────────────────────────────
				new TutorialStep
				{
					Id = "search", Phase = 4, Checkpoint = true, ReturnTo = "Fold", Goal = TutorialGoal.HaveItem, Subject = scroll, Encounter = Second, Marker = "Scout2",
					Brings = new List<string> { Second },
				},
				new TutorialStep { Id = "read", Phase = 4, Goal = TutorialGoal.KnowTemplate, Subject = orb, Highlight = "UIInventory" },
				new TutorialStep { Id = "camp", Phase = 4, Checkpoint = true, ReturnTo = "Fold", Goal = TutorialGoal.Reach, Marker = "Camp" },
				new TutorialStep
				{
					Id = "sell", Phase = 4, Checkpoint = true, ReturnTo = "Camp", Goal = TutorialGoal.SellItem, Subject = trinket, Marker = "Merchant", Highlight = "UIMerchant",
				},
				new TutorialStep
				{
					Id = "buy", Phase = 4, Goal = TutorialGoal.ItemOnBar, Subject = potion, Marker = "Merchant", Highlight = "UIMerchant,hotbar",
					Text = "Buy a Minor Healing Potion, and drag it from your inventory to the bar.",
					Hint = "Anything you use often belongs on the bar.",
				},
				new TutorialStep
				{
					Id = "parts", Phase = 4, Goal = TutorialGoal.ReadCards,
					Cards = new List<TutorialCard>
					{
						Card("Ready to use, or parts", "Merchants sell abilities in two ways. Under Abilities they are ready to use. Templates and Effects are parts, for making your own."),
						Card("The one you know", KnownCard),
					},
				},
				new TutorialStep { Id = "effect", Phase = 4, Goal = TutorialGoal.KnowEffect, Subject = forward, Marker = "Merchant", Highlight = "UIMerchant" },
				new TutorialStep
				{
					Id = "craft", Phase = 4, Checkpoint = true, ReturnTo = "Camp", Goal = TutorialGoal.CraftAbility, Subject = orb, Marker = "Crafter", Highlight = "UIAbilityCraft",
				},
				new TutorialStep
				{
					Id = "throw", Phase = 4, Goal = TutorialGoal.Hit, Count = 1, Encounter = PracticeAgain, Marker = "Dummy2", Highlight = "hotbar",
					Brings = new List<string> { PracticeAgain },
				},
				new TutorialStep
				{
					Id = "map", Phase = 4, Goal = TutorialGoal.OpenWindows, Windows = new List<string> { "UIMap" }, Count = 1, Highlight = "minimap",
					Text = "[WorldMap] opens the map. [Minimap] shows or hides the small one.",
				},
				new TutorialStep
				{
					Id = "guide", Phase = 4, Goal = TutorialGoal.OpenWindows, Count = 3,
					Windows = new List<string> { "UIAchievements", "UIFactions", "UILore", "UIGuild", "UIParty", "UIFriendList", "UIOptions", "UIMenu" },
					Text = "Every window has its key. Open any three.",
					Hint = "This list stays in the game menu as the field guide.", HintSeconds = 8f,
				},
				new TutorialStep
				{
					Id = "chat", Phase = 4, Goal = TutorialGoal.ReadCards,
					Cards = new List<TutorialCard>
					{
						Card("Talking", "Press [Chat] to write to others, and again to send it.", "chat"),
						Card("Bindstones", BindstoneCard),
					},
				},
				// ── Escape ──────────────────────────────────────────────────────────────────────
				new TutorialStep { Id = "ferry", Phase = 5, Checkpoint = true, ReturnTo = "Camp", Goal = TutorialGoal.Reach, Marker = "Ferry" },
				new TutorialStep { Id = "leave", Phase = 5, Checkpoint = true, ReturnTo = "Ferry", Goal = TutorialGoal.Leave },
			};
			foreach (string id in Told)
			{
				TutorialStep step = steps.First(one => one.Id == id);
				(step.Text, step.Hint) = Words[id];
			}
			string unknown = Words.Keys.FirstOrDefault(id => !Told.Contains(id));
			if (unknown != null)
			{
				throw new ArgumentException($"{Title} has words for the step '{unknown}', which tells no story.");
			}
			return steps;
		}
	}
}
#endif
