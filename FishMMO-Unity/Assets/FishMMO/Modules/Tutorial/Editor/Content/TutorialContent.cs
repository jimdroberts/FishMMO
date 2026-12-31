#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Nucleus.Integrations.Unity.Systems;
using FishMMO.Client;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Biomes;
using static FishMMO.Tutorials.TutorialAssets;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// Every race's tutorial as data: its steps and words, its two easy enemies, what they carry, the shop's extra stock, and
	/// the module's own assets (the server system, the windows). Made again, everything stays the same asset.
	/// </summary>
	/// <remarks>The scenes are made by their own builders. The abilities come from Generate Starting Abilities, which runs first.</remarks>
	public static class TutorialContent
	{
		public const string SystemPath = Root + "/Server/TutorialSystem.asset";

		private const string Items = "Assets/FishMMO/Modules/Items/Templates";
		private const string Abilities = "Assets/FishMMO/Modules/Abilities/Templates";
		private const string Starting = Abilities + "/Types/Starting";
		private const string Brains = "Assets/FishMMO/Modules/NPCs/Templates/AI";
		private const string Attributes = "Assets/FishMMO/Templates/Entity/CharacterAttributes";
		private const string Races = "Assets/FishMMO/Templates/Entity/Races";
		private const string EnemyFolder = TemplateFolder + "/Enemies";
		private const string AnimalFolder = "Assets/Prefabs/Shared/Entity/NPCs/Wildlife";
		private const string BoarSpecies = "Assets/FishMMO/Modules/Wildlife/Templates/Wildlife/Boar.asset";

		/// <summary>The races that have a prologue.</summary>
		internal static IEnumerable<TutorialPrologue> Prologues()
		{
			yield return HarrowsEndContent.Prologue();
			yield return LanternBoughsContent.Prologue();
			yield return BlackQuarryContent.Prologue();
		}

		/// <summary>Where a race's tutorial is.</summary>
		public static string PathOf(string title) => $"{TemplateFolder}/{title}.asset";

		/// <summary>The starting abilities in the order they are offered, with the line that says what each is good for.</summary>
		private static readonly (string Name, string GoodFor)[] Offered =
		{
			("Cleave", "Melee. Several enemies at once."),
			("Lunge", "Melee. Closing the distance."),
			("Pommel Strike", "Melee. Stopping a caster."),
			("Rend", "Melee. Long fights."),
			("Ember Dart", "Fire. Plain damage from afar."),
			("Frost Shard", "Water. Keeping them away."),
			("Stone Spike", "Earth. Groups."),
			("Gale Palm", "Wind. Edges and escapes."),
			("Grave Siphon", "Death. Staying alive."),
		};

		/// <summary>What every race's tutorial hands out or is about.</summary>
		private sealed class Taught
		{
			public BaseItemTemplate Sword, Shield, Potion;
			public KnowledgeScrollTemplate Scroll;
			public AbilityTemplate Orb, Blow;
			public AbilityOnTickEvent Forward;
			public LootTableTemplate Nothing;
			public AIArchetypeTemplate Slow, Keen, Still;
		}

		[DashboardTool(TutorialDashboard.Page, "Build Tutorial Content", Order = 10,
			Tooltip = "Writes every race's tutorial: steps, enemies, loot and shop stock, the tutorial system and the tutorial windows, and registers them. Run Generate Starting Abilities first; the scenes have their own builders.")]
		public static void Build()
		{
			Taught taught = Teach();
			var enemies = new List<TutorialEncounter>();
			var tutorials = new List<TutorialTemplate>();
			foreach (TutorialPrologue prologue in Prologues())
			{
				tutorials.Add(Make(prologue, taught, enemies));
			}
			TutorialSystem system = Write<TutorialSystem>(Root + "/Server", "TutorialSystem", made => made.Author(enemies,
				Need<GameObject>("Assets/Prefabs/Shared/Entity/Interactables/World Items/Small World Item.prefab").GetComponent<NetworkSystemObject>(),
				Need<CharacterAttributeTemplate>(Attributes + "/Misc/Currency.asset")));
			Register(system, ServerGroup, "SceneServer_Systems");
			Window<UITKTutorial>("UITutorial", releasesCursor: false);
			Window<UITKTutorialWindow>("UITutorialWindow", releasesCursor: true);

			AssetDatabase.SaveAssets();
			List<string> problems = tutorials.SelectMany(tutorial => TutorialCheck.Problems(tutorial, system)).ToList();
			foreach (string problem in problems)
			{
				Debug.LogWarning($"[Tutorial] {problem}");
			}
			Debug.Log($"[Tutorial] Content built: {string.Join(", ", tutorials.Select(tutorial => $"{tutorial.name} ({tutorial.Steps.Count} steps)"))}; " +
				$"{system.Encounters.Count} enemies, {problems.Count} problems.");
		}

		private static Taught Teach()
		{
			var taught = new Taught
			{
				Orb = Need<AbilityTemplate>(Starting + "/Ember Orb.asset"),
				Forward = Need<AbilityOnTickEvent>(Abilities + "/Events/Move/Forward Motion.asset"),
				Blow = Need<AbilityTemplate>(Starting + "/Clumsy Blow.asset"),
				Sword = Need<BaseItemTemplate>(Items + "/Primary/Swords/Rusty Sword.asset"),
				Shield = Need<BaseItemTemplate>(Items + "/Secondary/Worn Shield.asset"),
				Potion = Need<BaseItemTemplate>(Items + "/Consumables/Minor Healing Potion.asset"),
				Slow = Brain("Slow Scout", TutorialPrologue.FirstSight),
				Keen = Brain("Keen Scout", TutorialPrologue.SecondSight),
				Nothing = Write<LootTableTemplate>(EnemyFolder, "No Loot", made => Fill(made)),
			};
			taught.Still = Write<AIArchetypeTemplate>(EnemyFolder, "Straw Figure", made =>
			{
				EditorUtility.CopySerialized(taught.Slow, made);
				made.name = "Straw Figure";
				made.Description = "Stands there and is hit.";
				made.InitialState = made.IdleState = made.WanderState = made.PatrolState = Sees("Straw Idle State", 0.1f);
				made.AttackingState = null;
				made.ReturnHomeState = null;
				made.RetreatState = null;
			});
			taught.Scroll = Copy(Need<KnowledgeScrollTemplate>(Items + "/Consumables/Scroll of Projectile Motion.asset"), TemplateFolder, "Scroll of Ember Orb", made =>
			{
				made.AbilityEvents = new List<AbilityEvent>();
				made.AbilityTemplates = new List<BaseAbilityTemplate> { taught.Orb };
				made.ActivationTime = 1f;
				made.Cooldown = 1f;
			});
			Register(taught.Scroll, SharedGroup);
			Register(taught.Nothing, SharedGroup);
			return taught;
		}

		/// <summary>One race's tutorial. Without its scene it is only the choice its new characters make on arrival.</summary>
		private static TutorialTemplate Make(TutorialPrologue prologue, Taught taught, List<TutorialEncounter> enemies)
		{
			RaceTemplate race = Need<RaceTemplate>($"{Races}/Humanoid/{prologue.Race}.asset");
			bool playable = AssetDatabase.FindAssets($"\"{prologue.Title}\" t:Scene").Select(AssetDatabase.GUIDToAssetPath)
				.Any(path => System.IO.Path.GetFileNameWithoutExtension(path) == prologue.Title);
			if (!playable)
			{
				Debug.LogWarning($"[Tutorial] '{prologue.Title}' has no scene yet: new characters of that race choose an ability on arrival. Build the scene, then the content again.");
			}

			CraftingMaterialTemplate trinket = Copy(Need<CraftingMaterialTemplate>(Items + "/Materials/Copper Ore.asset"), TemplateFolder, prologue.Trinket, made =>
			{
				made.Family = "Loot";
				made.Tier = 1;
				made.MaxStackSize = 1;
				made.Price = 60;
				made.Description = prologue.TrinketDescription;
			});
			LootTableTemplate full = Write<LootTableTemplate>(EnemyFolder, prologue.LootName, made => Fill(made, taught.Scroll, taught.Shield, trinket));
			LootTableTemplate again = Write<LootTableTemplate>(EnemyFolder, prologue.LootName + " Again", made => Fill(made, taught.Scroll));

			TutorialTemplate tutorial = Write<TutorialTemplate>(TemplateFolder, prologue.Title, made =>
			{
				made.Race = race;
				made.Title = prologue.Title;
				made.SceneName = playable ? prologue.Title : string.Empty;
				made.Weapon = taught.Sword;
				made.StartingAbilities = Offered.Select(offer => new TutorialAbilityOption
				{
					Ability = Need<AbilityTemplate>($"{Starting}/{offer.Name}.asset"),
					GoodFor = offer.GoodFor,
				}).ToList();
				made.OpeningLines = prologue.OpeningLines;
				made.LeavingLines = prologue.LeavingLines;
				made.Shouts = prologue.Shouts;
				made.Chasers = playable ? prologue.Chasers() : new List<TutorialFigure>();
				made.Steps = playable ? prologue.Steps(taught.Sword, taught.Potion, taught.Scroll, trinket, taught.Orb, taught.Forward) : new List<TutorialStep>();
			});
			foreach (UnityEngine.Object made in new UnityEngine.Object[] { trinket, full, again, tutorial })
			{
				Register(made, SharedGroup);
			}
			if (playable)
			{
				Enemies(prologue, taught, full, again, enemies);
				Stock(prologue, taught);
			}
			return tutorial;
		}

		// ── Who stands in the way ───────────────────────────────────────────────────────────────

		private static void Enemies(TutorialPrologue prologue, Taught taught, LootTableTemplate full, LootTableTemplate again, List<TutorialEncounter> enemies)
		{
			NetworkSystemObject raider = Need<GameObject>("Assets/Prefabs/Shared/Entity/NPCs/Settlement/a raider.prefab").GetComponent<NetworkSystemObject>();
			RaceTemplate figure = Need<RaceTemplate>($"{Races}/{prologue.PracticeRace}.asset");
			GiveBody(figure, prologue.PracticeBody);

			bool animal = prologue.EnemyAnimal != null;
			NetworkSystemObject enemy = animal ? prologue.EnemyAnimal() : raider;
			// An animal is of no race's side: it hunts whoever it sees.
			RaceTemplate race = animal ? null : Need<RaceTemplate>($"{Races}/Humanoid/{prologue.EnemyRace}.asset");
			var brigands = Need<ScriptableObject>("Assets/FishMMO/Modules/Factions/Templates/NonRace/Brigands.asset") as CachedScriptableObject;
			CachedScriptableObject side = animal ? null
				: Need<ScriptableObject>($"Assets/FishMMO/Modules/Factions/Templates/NonRace/{prologue.EnemySide}.asset") as CachedScriptableObject;

			TutorialEncounter Fighter(string id, string marker, AIArchetypeTemplate brain, int health, LootTableTemplate loot, LootTableTemplate later) =>
				One(id, marker, enemy, brain, health, loot, later, race, side, taught.Blow);
			TutorialEncounter Target(string id, string marker) =>
				One(id, marker, raider, taught.Still, 60, taught.Nothing, taught.Nothing, figure, brigands, null);
			enemies.Add(Target(prologue.Practice, "Dummy"));
			enemies.Add(Fighter(prologue.First, "Scout1", taught.Slow, 15, taught.Nothing, taught.Nothing));
			enemies.Add(Fighter(prologue.Second, "Scout2", taught.Keen, 20, full, again));
			enemies.Add(Target(prologue.PracticeAgain, "Dummy2"));
		}

		/// <summary>An enemy; without a <paramref name="blow"/> it is something to practise on.</summary>
		private static TutorialEncounter One(string id, string marker, NetworkSystemObject prefab, AIArchetypeTemplate brain, int health,
			LootTableTemplate loot, LootTableTemplate later, RaceTemplate race, CachedScriptableObject side, AbilityTemplate blow)
		{
			bool practice = blow == null;
			return new TutorialEncounter
			{
				Id = id,
				Marker = marker,
				Race = race,
				Allegiance = side,
				ForPractice = practice,
				LootAgain = later,
				Entry = new NPCSpawnableSettings
				{
					NetworkObject = prefab,
					ArchetypeOverride = brain,
					AttributeBonusOverride = Health(health),
					LootTableOverride = loot,
					ReplacePrefabAbilities = true,
					AdditionalAbilities = practice ? new List<AbilityTemplate>() : new List<AbilityTemplate> { blow },
					EmptyCorpseDecayDurationOverride = practice ? 1f : 0f,
					CorpseDecayDurationOverride = practice ? 1f : 600f,
				},
			};
		}

		private static void Stock(TutorialPrologue prologue, Taught taught)
		{
			MerchantTemplate keeper = AssetDatabase.LoadAssetAtPath<MerchantTemplate>(prologue.Keeper);
			if (keeper == null)
			{
				Debug.LogWarning($"[Tutorial] '{prologue.Title}' has no shopkeeper at '{prologue.Keeper}': build the scene, then the content again.");
				return;
			}
			if (!keeper.AbilityEvents.Contains(taught.Forward))
			{
				keeper.AbilityEvents.Add(taught.Forward);
			}
			if (!keeper.Items.Contains(taught.Potion))
			{
				keeper.Items.Add(taught.Potion);
			}
			EditorUtility.SetDirty(keeper);
			Register(keeper, SharedGroup);
		}

		private static void Fill(LootTableTemplate table, params BaseItemTemplate[] items)
		{
			table.Entries = items.Select(item => new LootTableEntry { ItemTemplate = item, DropChance = 1f, MinimumAmount = 1, MaximumAmount = 1 }).ToList();
			table.MinimumCurrency = 0;
			table.MaximumCurrency = 0;
		}

		private static NPCAttributeDatabase Health(int health)
		{
			return Write<NPCAttributeDatabase>(EnemyFolder, $"Health {health}", made => made.Attributes = new List<NPCAttribute>
			{
				new NPCAttribute(false, false, health, health, Need<CharacterAttributeTemplate>(Attributes + "/Resource/Health.asset")),
			});
		}

		private static BaseAIState Sees(string name, float metres)
		{
			return Copy(Need<BaseAIState>(Brains + "/States/Movement/Shared Idle State.asset"), EnemyFolder, name, made => made.DetectionRadius = metres);
		}

		/// <summary>An enemy that stands where it is, sees so far, strikes slowly and never runs away.</summary>
		private static AIArchetypeTemplate Brain(string name, float sight)
		{
			BaseAIState idle = Sees(name + " Idle State", sight);
			BaseAIState attack = Copy(Need<BaseAIState>(Brains + "/States/Attack/Critter Attack State.asset"), EnemyFolder, name + " Attack State", made =>
			{
				made.DetectionRadius = sight;
				if (made is BaseAttackingState attacking)
				{
					attacking.AttackCooldown = 2.6f;
					attacking.AttackCooldownJitter = 0.4f;
				}
			});
			return Copy(Need<AIArchetypeTemplate>(Brains + "/Archetypes/Enemy - Pathetic Critter.asset"), EnemyFolder, name, made =>
			{
				made.Description = $"A tutorial enemy: stands still, sees {sight:0} m, strikes slowly, does not flee.";
				made.InitialState = made.IdleState = made.WanderState = made.PatrolState = idle;
				made.AttackingState = attack;
				made.Personality = Need<AICombatPersonality>(Brains + "/Personalities/Balanced Personality.asset");
				made.EnemySweepRate = 0.6f;
				made.CanClimb = false;
			});
		}

		// ── The practice figures' bodies ────────────────────────────────────────────────────────

		/// <summary>Gives a practice figure's race its body: <paramref name="body"/>, made with the scene; none for the fields' own scarecrow.</summary>
		private static void GiveBody(RaceTemplate race, string body)
		{
			string path = body == null ? Scarecrow() : $"{TemplateFolder}/{body}.prefab";
			Register(Need<GameObject>(path), SharedDynamicGroup);
			race.PlaceholderModel = new AssetReference(AssetDatabase.AssetPathToGUID(path));
			EditorUtility.SetDirty(race);
		}

		/// <summary>The fields' scarecrow, without what a structure has besides its looks.</summary>
		private static string Scarecrow()
		{
			const string path = TemplateFolder + "/Scarecrow.prefab";
			GameObject body = UnityEngine.Object.Instantiate(Need<GameObject>("Assets/Prefabs/Shared/Biomes/Generated/Prefabs/Structures/Structure_Scarecrow_0.prefab"));
			try
			{
				body.name = "Scarecrow";
				foreach (Component component in body.GetComponentsInChildren<Component>(true).Reverse())
				{
					if (!(component is Transform || component is Renderer || component is MeshFilter || component is LODGroup))
					{
						UnityEngine.Object.DestroyImmediate(component);
					}
				}
				foreach (Transform part in body.GetComponentsInChildren<Transform>(true))
				{
					GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
				}
				PrefabUtility.SaveAsPrefabAsset(body, path);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(body);
			}
			return path;
		}

		// ── Blighted boars ──────────────────────────────────────────────────────────────────────

		/// <summary>The boar the blight has taken: a species of its own that hunts whoever it sees and is never placed in the wild.</summary>
		private static WildlifeTemplate BlightedSpecies()
		{
			GameObject model = Need<GameObject>(TemplateFolder + "/Blighted Boar.prefab");
			if (model.GetComponent<WildlifeModel>() == null)
			{
				throw new InvalidOperationException("The blighted boar's model is no animal: it needs the boar's WildlifeModel.");
			}
			Register(model, ClientGroup, ClientGroup, "Blighted Boar.prefab");
			return Copy(Need<WildlifeTemplate>(BoarSpecies), EnemyFolder, "Blighted Boar", made =>
			{
				made.Role = WildlifeRole.Predator;
				made.Model = new AssetReferenceGameObject(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(model)));
				made.RunSpeed = 3.2f;
				made.CorpseSeconds = 600f;
				made.Habitats = BiomeHabitat.None;
				made.GroupsPerKm2 = 0f;
				made.GroupMin = made.GroupMax = 1;
			});
		}

		internal static NetworkSystemObject BlightedBoar()
		{
			const string name = "a blighted boar";
			string path = $"{AnimalFolder}/{name}.prefab";
			WildlifeTemplate species = BlightedSpecies();
			if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
			{
				NPCRecipe recipe = NPCPrefabFactory.RecipeFrom(Need<GameObject>(AnimalFolder + "/a boar.prefab"));
				recipe.Name = name;
				recipe.Folder = AnimalFolder;
				recipe.IsAggressive = true;
				recipe.RegisterAddressable = true;
				NPCPrefabFactory.Create(recipe);
			}
			GameObject boar = PrefabUtility.LoadPrefabContents(path);
			try
			{
				boar.GetComponent<NPC>().Wildlife = species;
				PrefabUtility.SaveAsPrefabAsset(boar, path);
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(boar);
			}
			return Need<GameObject>(path).GetComponent<NetworkSystemObject>();
		}

		/// <summary>The boars that run after an elf.</summary>
		internal static List<TutorialFigure> BlightedHerd()
		{
			WildlifeTemplate species = BlightedSpecies();
			return Enumerable.Range(0, 3).Select(_ => new TutorialFigure { Animal = species }).ToList();
		}

		/// <summary>Three ragged people of a race with rusty weapons: who runs after a human or an orc.</summary>
		internal static List<TutorialFigure> Gang(string raceName)
		{
			RaceTemplate race = Need<RaceTemplate>($"{Races}/Humanoid/{raceName}.asset");
			List<EquippableItemTemplate> Wears(params string[] pieces) => pieces.Select(piece => Need<EquippableItemTemplate>($"{Items}/{piece}.asset")).ToList();
			return new List<TutorialFigure>
			{
				new TutorialFigure { Race = race, Gender = CharacterGender.Male, Wears = Wears("Head/Ripped Cloth Hood", "Chest/Ripped Cloth Tunic", "Legs/Ripped Cloth Pants", "Feet/Ripped Cloth Shoes", "Primary/Swords/Rusty Sword") },
				new TutorialFigure { Race = race, Gender = CharacterGender.Female, Wears = Wears("Shoulders/Ripped Cloth Mantle", "Chest/Ripped Cloth Tunic", "Legs/Ripped Cloth Pants", "Feet/Ripped Cloth Shoes", "Primary/Swords/Rusty Sword") },
				new TutorialFigure { Race = race, Gender = CharacterGender.Male, Wears = Wears("Head/Ripped Cloth Hood", "Hands/Ripped Cloth Gloves", "Chest/Ripped Cloth Tunic", "Legs/Ripped Cloth Pants", "Feet/Ripped Cloth Shoes", "Secondary/Worn Shield") },
			};
		}
	}
}
#endif
