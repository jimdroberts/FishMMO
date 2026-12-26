using System;
using System.Collections.Generic;
using FishMMO.Auth.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests.NPCs
{
	/// <summary>
	/// The NPC ability cap (<see cref="NpcStorageCaps.MaxAbilities"/>): no shipped NPC prefab's kit exceeds it, the
	/// designer's validation refuses a kit that would, and at run time an NPC keeps only the first ones of a kit that got
	/// through (warning once) and learns nothing past the cap. Players are not capped.
	/// </summary>
	[TestFixture]
	public class NpcAbilityCapTests
	{
		private readonly List<AbilityTemplate> templates = new List<AbilityTemplate>();
		private readonly List<GameObject> gameObjects = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			for (int i = 0; i < templates.Count; ++i)
			{
				templates[i].RemoveFromCache();
				Object.DestroyImmediate(templates[i]);
			}
			templates.Clear();
			for (int i = 0; i < gameObjects.Count; ++i)
			{
				if (gameObjects[i] != null)
				{
					Object.DestroyImmediate(gameObjects[i]);
				}
			}
			gameObjects.Clear();
		}

		[Test]
		public void TheCap_IsSixteen()
		{
			Assert.AreEqual(16, NpcStorageCaps.MaxAbilities);
		}

		// ── Authoring ────────────────────────────────────────────────────────────────

		[Test]
		public void EveryNpcPrefab_HasAKitWithinTheCap()
		{
			List<string> problems = NpcAbilityKitValidation.FindOverCapPrefabs(out int checkedCount);
			// The project ships dozens of NPC prefabs (monsters, wildlife, townsfolk, pets, mercenaries); finding none means the scan broke.
			Assert.Greater(checkedCount, 40, "The scan found too few NPC prefabs to be looking at the real set.");
			Assert.IsEmpty(problems, string.Join("\n", problems));
		}

		[Test]
		public void TheScan_FindsPetsAndMercenaries()
		{
			List<string> paths = NpcAbilityKitValidation.FindNpcPrefabPaths();
			Assert.IsTrue(paths.Exists(p => p.Contains("/Mercenaries/")), "Mercenary prefabs (an NPC subclass) are NPC prefabs too.");
			Assert.IsTrue(paths.Exists(p => p.Contains("/Wildlife/")));
		}

		[Test]
		public void Validation_NamesAnOverCapKit()
		{
			Assert.IsNull(NpcAbilityKitValidation.DescribeOverCap(NpcStorageCaps.MaxAbilities));
			Assert.IsNull(NpcAbilityKitValidation.DescribeOverCap(4));
			StringAssert.Contains("at most 16", NpcAbilityKitValidation.DescribeOverCap(NpcStorageCaps.MaxAbilities + 1));
		}

		[Test]
		public void TheFactory_RefusesARecipeOverTheCap()
		{
			NPCRecipe recipe = new NPCRecipe();
			for (int i = 0; i < NpcStorageCaps.MaxAbilities + 1; ++i)
			{
				recipe.Abilities.Add(MakeTemplate($"Factory_{i:00}"));
			}
			List<string> problems = new List<string>();
			Assert.IsFalse(NPCPrefabFactory.Validate(recipe, problems));
			Assert.IsTrue(problems.Exists(p => p.Contains($"at most {NpcStorageCaps.MaxAbilities}")), string.Join("\n", problems));

			recipe.Abilities.RemoveAt(recipe.Abilities.Count - 1);
			problems.Clear();
			NPCPrefabFactory.Validate(recipe, problems);
			Assert.IsFalse(problems.Exists(p => p.Contains($"at most {NpcStorageCaps.MaxAbilities}")), "Sixteen is within the cap.");
		}

		// ── Run time ─────────────────────────────────────────────────────────────────

		[Test]
		public void TakeKit_KeepsTheFirstSixteenUsable_InAuthoredOrder()
		{
			List<CachedScriptableObject> kit = new List<CachedScriptableObject>();
			for (int i = 0; i < 20; ++i)
			{
				kit.Add(MakeTemplate($"Kit_{i:00}"));
			}
			// A null and a duplicate are not abilities of their own.
			kit.Insert(3, null);
			kit.Insert(5, kit[0]);

			List<AbilityTemplate> kept = new List<AbilityTemplate>();
			Assert.IsTrue(AbilityGrantsInstaller.TakeKit(kit, NpcStorageCaps.MaxAbilities, kept));
			Assert.AreEqual(NpcStorageCaps.MaxAbilities, kept.Count);
			for (int i = 0; i < kept.Count; ++i)
			{
				Assert.AreSame(templates[i], kept[i], $"Slot {i} is the {i}th usable template authored.");
			}
			Assert.AreEqual(20, AbilityGrantsInstaller.CountUsableAbilities(kit));

			kit.RemoveRange(10, kit.Count - 10);
			Assert.IsFalse(AbilityGrantsInstaller.TakeKit(kit, NpcStorageCaps.MaxAbilities, kept), "Within the cap: nothing left out.");
		}

		[Test]
		public void WarnOverCap_LogsOncePerKit()
		{
			string kit = "NpcAbilityCapTests_" + Guid.NewGuid().ToString("N");
			Assert.IsTrue(AbilityGrantsInstaller.WarnOverCapOnce(kit, 20, 16));
			Assert.IsFalse(AbilityGrantsInstaller.WarnOverCapOnce(kit, 20, 16));
		}

		[Test]
		public void Equip_TeachesAnNpcOnlyTheFirstSixteen()
		{
			(StubCharacter npc, AbilityController abilities) = MakeNpc("Equip");
			List<CachedScriptableObject> kit = new List<CachedScriptableObject>();
			for (int i = 0; i < 20; ++i)
			{
				kit.Add(MakeTemplate($"Equip_{i:00}"));
			}

			AbilityGrantsInstaller.Equip(npc, kit);

			Assert.AreEqual(NpcStorageCaps.MaxAbilities, abilities.KnownAbilities.Count);
			for (int i = 0; i < NpcStorageCaps.MaxAbilities; ++i)
			{
				Assert.IsTrue(abilities.KnownAbilities.ContainsKey(templates[i].ID), $"The {i}th authored ability is kept.");
			}
			Assert.IsFalse(abilities.KnownAbilities.ContainsKey(templates[16].ID), "The 17th is left out.");
		}

		[Test]
		public void LearnAbility_RefusesAnNpcAnAbilityPastTheCap_ButReplacesAKnownOne()
		{
			(_, AbilityController abilities) = MakeNpc("Learn");
			for (int i = 0; i < NpcStorageCaps.MaxAbilities; ++i)
			{
				AbilityTemplate template = MakeTemplate($"Learn_{i:00}");
				abilities.LearnAbility(new Ability(template.ID, template));
			}
			AbilityTemplate extra = MakeTemplate("Learn_Extra");
			abilities.LearnAbility(new Ability(extra.ID, extra));
			Assert.AreEqual(NpcStorageCaps.MaxAbilities, abilities.KnownAbilities.Count);
			Assert.IsFalse(abilities.KnownAbilities.ContainsKey(extra.ID));

			Ability relearned = new Ability(templates[0].ID, templates[0]);
			abilities.LearnAbility(relearned);
			Assert.AreSame(relearned, abilities.KnownAbilities[templates[0].ID], "Re-learning a known ability takes no new slot.");
		}

		[Test]
		public void ThePlayerCap_DoesNotExist()
		{
			Dictionary<long, Ability> full = new Dictionary<long, Ability>();
			for (long i = 1; i <= NpcStorageCaps.MaxAbilities; ++i)
			{
				full[i] = null;
			}
			Assert.IsTrue(AbilityController.ExceedsNpcAbilityCap(new StubCharacter { ID = 1 }, full, 999L));
			Assert.IsFalse(AbilityController.ExceedsNpcAbilityCap(new PlayerProbe(), full, 999L), "Players are not capped.");
			Assert.IsFalse(AbilityController.ExceedsNpcAbilityCap(new StubCharacter { ID = 1 }, full, 1L), "Re-learning takes no slot.");
			full.Remove(1L);
			Assert.IsFalse(AbilityController.ExceedsNpcAbilityCap(new StubCharacter { ID = 1 }, full, 999L), "Room left.");
		}

		// ── Helpers ──────────────────────────────────────────────────────────────────

		private AbilityTemplate MakeTemplate(string name)
		{
			AbilityTemplate template = ScriptableObject.CreateInstance<AbilityTemplate>();
			template.name = "NpcAbilityCap_" + name;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		/// <summary>An unspawned ability controller on a character that is not a player.</summary>
		private (StubCharacter, AbilityController) MakeNpc(string name)
		{
			GameObject host = new GameObject("NpcAbilityCap_" + name);
			gameObjects.Add(host);
			AbilityController abilities = host.AddComponent<AbilityController>();
			if (abilities.KnownAbilities == null)
			{
				abilities.OnAwake();
			}
			StubCharacter npc = new StubCharacter { ID = 1, Behaviour = abilities };
			abilities.InitializeOnce(npc);
			return (npc, abilities);
		}

		/// <summary>A player: never capped.</summary>
		private sealed class PlayerProbe : IPlayerCharacter
		{
			public long ID { get; set; } = 2;
			public string Name => "NpcAbilityCapPlayer";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Nucleus.Connections.Connection Owner => null;
			public Nucleus.Integrations.Unity.Systems.NetworkSystemObject NetworkObject => null;
			public Nucleus.Systems.NetworkSystem NetworkSystem => null;
			public HashSet<Nucleus.Connections.Connection> Observers { get; } = new HashSet<Nucleus.Connections.Connection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
			public string CharacterName { get; set; }
			public string CharacterNameLower { get; set; }
			public long WorldServerID { get; set; }
			public string Account { get; set; }
			public long Version { get; set; }
			public DateTime TimeCreated { get; set; }
			public AccessLevel AccessLevel { get; set; }
			public string TeleporterName { get; set; }
			public int RaceID { get; set; }
			public RaceTemplate RaceTemplate => null;
			public string RaceName => null;
			public int ModelIndex { get; set; }
			public CharacterGender Gender { get; set; }
			public string BindScene { get; set; }
			public Vector3 BindPosition { get; set; }
			public string SceneName { get; set; }
			public long SceneHandle { get; set; }
			public long InstanceID { get; set; }
			public string InstanceSceneName { get; set; }
			public long InstanceSceneHandle { get; set; }
			public Vector3 InstancePosition { get; set; }
			public Quaternion InstanceRotation { get; set; }
			public Vector3 LastWorldPosition { get; set; }
			public Quaternion LastWorldRotation { get; set; }
			public bool IsInInstance() => false;
			public string CurrentSceneName() => null;
			public bool IsLoaded() => true;
			public KinematicCharacterMotor Motor => null;
			public KCCController CharacterController => null;
			public KCCPlayer KCCPlayer => null;
			public void Teleport(string teleporterName) { }
		}
	}
}
