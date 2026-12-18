#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.Shared
{
	/// <summary>
	/// Makes the lairs' boss, a raider's warlord with a scripted fight, and everything it uses: its fight
	/// (<see cref="BossScript"/>), its enrage buff, its stat bonuses and its loot table. The point-of-interest NPC table's Boss row
	/// names the warlord; a lair copies it for its own race.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The fight.</b> The warlord opens alone, calls two of its raiders at two thirds of its health and three more at one third,
	/// each with a yell; stuns, knocks back and rallies on timers; enrages after four minutes (its timers twice as fast, and it
	/// runs faster); and, when the party that pulled it is dead or gone, heals and starts over after twenty quiet seconds. Its
	/// adds fight as its own race and side (<c>BossScriptState.AddSettings</c>). Its death is announced.
	/// </para>
	/// <para>
	/// Idempotent: an asset that exists is kept as a designer left it (delete it to have it made again); the warlord's catalogue
	/// entry is always pointed at the fight.
	/// </para>
	/// </remarks>
	public static class BossNpcBuilder
	{
		public const string WarlordPath = "Assets/Prefabs/Shared/Entity/NPCs/Settlement/a warlord.prefab";
		public const string ScriptPath = "Assets/FishMMO/Modules/NPCs/Templates/AI/Boss/Warlord.asset";
		public const string EnragedPath = "Assets/FishMMO/Modules/Buffs/Templates/Enraged.asset";
		public const string EnragedSourcePath = "Assets/FishMMO/Modules/Buffs/Templates/Minor Increase Move Speed.asset";
		public const string LootPath = "Assets/FishMMO/Modules/NPCs/Templates/Loot/Warlord Loot.asset";
		public const string LootSourcePath = "Assets/FishMMO/Modules/WorldInteractables/Templates/Containers/Dungeon Chest Loot.asset";
		public const string BonusPath = "Assets/Prefabs/Shared/Entity/NPCs/Attributes/Monsters/Bosses/a warlord.asset";
		public const string ArchetypePath = "Assets/FishMMO/Modules/NPCs/Templates/AI/Archetypes/Enemy - Melee.asset";
		public const string HealthPath = "Assets/FishMMO/Templates/Entity/CharacterAttributes/Resource/Health.asset";
		public const string SprintSpeedPath = "Assets/FishMMO/Templates/Entity/CharacterAttributes/Speed/Sprint Speed.asset";
		public const string StunningBlowPath = "Assets/FishMMO/Modules/Abilities/Templates/Types/Control/Stunning Blow.asset";
		public const string AreaKnockbackPath = "Assets/FishMMO/Modules/Abilities/Templates/Types/Area/Area Knockback.asset";
		public const string WarCryPath = "Assets/FishMMO/Modules/Abilities/Templates/Types/Orc/Orc War Cry.asset";

		/// <summary>
		/// The warlord's health, percent of the base (100): fifteen players' worth. Abilities deal fixed damage (a slam 9), so a party of
		/// four brings it down in about half a minute and one player in a few minutes, against its four-minute enrage.
		/// </summary>
		public const int HealthPercent = 1500;

		/// <summary>Seconds of fighting before the warlord enrages.</summary>
		public const float EnrageSeconds = 240f;

		/// <summary>Seconds a started fight may stay quiet before the warlord heals and starts over.</summary>
		public const float CalmResetSeconds = 20f;

		/// <summary>How fast the enraged warlord runs, percent of move speed added (the buff lasts a few seconds, renewed while enraged).</summary>
		public const int EnragedMoveSpeed = 25;

		/// <summary>Makes whatever is missing. <paramref name="raiderPath"/> is the raider the warlord is made from and calls as adds.</summary>
		/// <returns>One line per step; a line starting "FAILED" means the boss is not whole.</returns>
		public static List<string> Build(string raiderPath)
		{
			var notes = new List<string>();
			GameObject raider = AssetDatabase.LoadAssetAtPath<GameObject>(raiderPath);
			if (raider == null)
			{
				notes.Add($"FAILED: no raider at {raiderPath} (run Build site NPCs first).");
				return notes;
			}
			ScriptableObject enraged = EnsureEnraged(notes);
			LootTableTemplate loot = EnsureLoot(notes);
			NPCAttributeDatabase bonuses = EnsureBonuses(notes);
			BossScript script = EnsureScript(raider, enraged, notes);
			if (script == null)
			{
				return notes;
			}
			GameObject warlord = EnsureWarlord(raider, loot, bonuses, notes);
			if (warlord == null)
			{
				return notes;
			}
			if (AIBrainCatalogueEditorUtility.GetBossScript(warlord) != script)
			{
				AIBrainCatalogueEditorUtility.SetBossScript(warlord, script);
				notes.Add($"The warlord's catalogue entry now runs {ScriptPath}.");
			}
			AssetDatabase.SaveAssets();
			return notes;
		}

		/// <summary>The enrage buff: a copy of the move speed buff, short and renewed while the boss is enraged.</summary>
		private static ScriptableObject EnsureEnraged(List<string> notes)
		{
			ScriptableObject existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(EnragedPath);
			if (existing != null)
			{
				notes.Add($"Kept {EnragedPath}.");
				return existing;
			}
			if (!AssetDatabase.CopyAsset(EnragedSourcePath, EnragedPath))
			{
				notes.Add($"FAILED: could not copy {EnragedSourcePath} to {EnragedPath}; the boss will not show its rage.");
				return null;
			}
			ScriptableObject buff = AssetDatabase.LoadAssetAtPath<ScriptableObject>(EnragedPath);
			var serialized = new SerializedObject(buff);
			Set(serialized, "Description", p => p.stringValue = "Enraged: moves faster, and its fighting tricks come twice as often.");
			Set(serialized, "Duration", p => p.floatValue = 3f);
			Set(serialized, "MaxStacks", p => p.intValue = 0);
			Set(serialized, "IsPermanent", p => p.boolValue = false);
			Set(serialized, "IsDebuff", p => p.boolValue = false);
			SerializedProperty bonus = serialized.FindProperty("BonusAttributes");
			if (bonus != null && bonus.isArray && bonus.arraySize > 0)
			{
				bonus.arraySize = 1;
				Set(serialized, "BonusAttributes.Array.data[0].Value", p => p.intValue = EnragedMoveSpeed);
			}
			serialized.ApplyModifiedPropertiesWithoutUndo();
			NPCPrefabFactory.RegisterAddressableLike(EnragedPath, EnragedSourcePath);
			notes.Add($"Made {EnragedPath} (move speed +{EnragedMoveSpeed}%).");
			return buff;
		}

		/// <summary>The warlord's corpse: the dungeon chest's goods at better odds, and coin.</summary>
		private static LootTableTemplate EnsureLoot(List<string> notes)
		{
			LootTableTemplate existing = AssetDatabase.LoadAssetAtPath<LootTableTemplate>(LootPath);
			if (existing != null)
			{
				notes.Add($"Kept {LootPath}.");
				return existing;
			}
			EnsureFolder(Path.GetDirectoryName(LootPath));
			if (!AssetDatabase.CopyAsset(LootSourcePath, LootPath))
			{
				notes.Add($"FAILED: could not copy {LootSourcePath} to {LootPath}; the warlord drops nothing.");
				return null;
			}
			LootTableTemplate loot = AssetDatabase.LoadAssetAtPath<LootTableTemplate>(LootPath);
			foreach (LootTableEntry entry in loot.Entries)
			{
				if (entry == null)
				{
					continue;
				}
				// Five times the chest's chance at a rare piece, and the common goods all but certain.
				entry.DropChance = Mathf.Clamp01(entry.DropChance >= 0.5f ? 1f : entry.DropChance * 5f);
				entry.MaximumAmount = Mathf.Max(entry.MinimumAmount, entry.MaximumAmount);
			}
			loot.MaximumItemDrops = 8;
			loot.MinimumCurrency = 50;
			loot.MaximumCurrency = 150;
			EditorUtility.SetDirty(loot);
			NPCPrefabFactory.RegisterAddressableLike(LootPath, LootSourcePath);
			notes.Add($"Made {LootPath}.");
			return loot;
		}

		/// <summary>
		/// The warlord's rolled stats: <see cref="HealthPercent"/> of the base health (a raider has about a third of the base, a player
		/// all of it) and a quicker run than its raiders.
		/// </summary>
		private static NPCAttributeDatabase EnsureBonuses(List<string> notes)
		{
			NPCAttributeDatabase existing = AssetDatabase.LoadAssetAtPath<NPCAttributeDatabase>(BonusPath);
			if (existing != null)
			{
				notes.Add($"Kept {BonusPath}.");
				return existing;
			}
			CharacterAttributeTemplate health = AssetDatabase.LoadAssetAtPath<CharacterAttributeTemplate>(HealthPath);
			CharacterAttributeTemplate sprint = AssetDatabase.LoadAssetAtPath<CharacterAttributeTemplate>(SprintSpeedPath);
			if (health == null || sprint == null)
			{
				notes.Add($"FAILED: no Health or Sprint Speed template; the warlord rolls no bonuses.");
				return null;
			}
			EnsureFolder(Path.GetDirectoryName(BonusPath));
			var bonuses = ScriptableObject.CreateInstance<NPCAttributeDatabase>();
			bonuses.Attributes.Add(new NPCAttribute(true, false, HealthPercent, HealthPercent, health));
			bonuses.Attributes.Add(new NPCAttribute(true, true, 115, 120, sprint));
			AssetDatabase.CreateAsset(bonuses, BonusPath);
			notes.Add($"Made {BonusPath}.");
			return bonuses;
		}

		/// <summary>The fight (see the class remarks).</summary>
		private static BossScript EnsureScript(GameObject raider, ScriptableObject enraged, List<string> notes)
		{
			BossScript existing = AssetDatabase.LoadAssetAtPath<BossScript>(ScriptPath);
			if (existing != null)
			{
				notes.Add($"Kept {ScriptPath}.");
				return existing;
			}
			AbilityTemplate stun = AssetDatabase.LoadAssetAtPath<AbilityTemplate>(StunningBlowPath);
			AbilityTemplate knockback = AssetDatabase.LoadAssetAtPath<AbilityTemplate>(AreaKnockbackPath);
			AbilityTemplate warCry = AssetDatabase.LoadAssetAtPath<AbilityTemplate>(WarCryPath);
			if (stun == null || knockback == null || warCry == null)
			{
				notes.Add("FAILED: the Stunning Blow, Area Knockback or Orc War Cry ability is missing; no boss fight made.");
				return null;
			}

			EnsureFolder(Path.GetDirectoryName(ScriptPath));
			BossScript script = ScriptableObject.CreateInstance<BossScript>();
			script.Phases.Add(new BossPhase { HealthThreshold = 1f });
			script.Phases.Add(new BossPhase
			{
				HealthThreshold = 0.66f,
				SpawnOnEnter = new List<GameObject> { raider, raider },
				SpawnOffsets = new List<Vector3> { new Vector3(3f, 0f, 3f), new Vector3(-3f, 0f, 3f) },
				PhaseAnnouncement = "{boss} bellows: To me, raiders! Defend the lair!",
			});
			script.Phases.Add(new BossPhase
			{
				HealthThreshold = 0.33f,
				SpawnOnEnter = new List<GameObject> { raider, raider, raider },
				SpawnOffsets = new List<Vector3> { new Vector3(4f, 0f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0f, 0f, -4f) },
				PhaseAnnouncement = "{boss} roars: None of you leave this place alive!",
			});
			script.TimedMechanics.Add(new BossTimedMechanic { Interval = 12f, AbilityTemplateID = NPCPrefabFactory.ComputeTemplateID(stun) });
			script.TimedMechanics.Add(new BossTimedMechanic
			{
				Interval = 18f,
				AbilityTemplateID = NPCPrefabFactory.ComputeTemplateID(knockback),
				ActivePhases = new List<int> { 1, 2 },
			});
			script.TimedMechanics.Add(new BossTimedMechanic { Interval = 25f, AbilityTemplateID = NPCPrefabFactory.ComputeTemplateID(warCry) });
			script.MaxLiveAdds = 6;
			script.ResetOnLeash = true;
			script.EnrageSeconds = EnrageSeconds;
			script.EnrageMechanicRate = 2f;
			script.CalmResetSeconds = CalmResetSeconds;
			script.PullAnnouncement = "{boss} shouts: Intruders in the lair! Cut them down!";
			script.EnrageAnnouncement = "{boss} flies into a killing rage!";
			script.DefeatAnnouncement = "{boss} has fallen. The lair is broken.";
			script.FillDefaults();
			AssetDatabase.CreateAsset(script, ScriptPath);

			// The buff lists are the Buffs module's type, which this assembly does not name: set through the serialized list.
			if (enraged != null)
			{
				var serialized = new SerializedObject(script);
				SerializedProperty list = serialized.FindProperty("EnrageBuffs");
				list.arraySize = 1;
				list.GetArrayElementAtIndex(0).objectReferenceValue = enraged;
				serialized.ApplyModifiedPropertiesWithoutUndo();
			}
			EditorUtility.SetDirty(script);
			notes.Add($"Made {ScriptPath}.");
			return script;
		}

		/// <summary>The warlord: the raider's recipe with the boss's kit, stats and loot.</summary>
		private static GameObject EnsureWarlord(GameObject raider, LootTableTemplate loot, NPCAttributeDatabase bonuses, List<string> notes)
		{
			GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(WarlordPath);
			if (existing != null)
			{
				notes.Add($"Kept {WarlordPath}.");
				return existing;
			}
			NPCRecipe recipe = NPCPrefabFactory.RecipeFrom(raider);
			AIArchetypeTemplate archetype = AssetDatabase.LoadAssetAtPath<AIArchetypeTemplate>(ArchetypePath);
			if (recipe == null || archetype == null)
			{
				notes.Add($"FAILED: the raider is not an NPC prefab, or there is no archetype at {ArchetypePath}.");
				return null;
			}
			recipe.Name = Path.GetFileNameWithoutExtension(WarlordPath);
			recipe.Folder = Path.GetDirectoryName(WarlordPath).Replace('\\', '/');
			recipe.Archetype = archetype;
			recipe.IsAggressive = true;
			recipe.IsCharmable = false;
			recipe.LootTable = loot;
			if (bonuses != null)
			{
				recipe.AttributeBonuses = bonuses;
			}
			foreach (string path in new[] { StunningBlowPath, AreaKnockbackPath, WarCryPath })
			{
				AbilityTemplate ability = AssetDatabase.LoadAssetAtPath<AbilityTemplate>(path);
				if (ability != null && !recipe.Abilities.Contains(ability))
				{
					recipe.Abilities.Add(ability);
				}
			}
			recipe.RegisterAddressable = true;
			var problems = new List<string>();
			if (!NPCPrefabFactory.Validate(recipe, problems))
			{
				notes.Add($"FAILED: {WarlordPath}: {string.Join("; ", problems)}");
				return null;
			}
			GameObject created = NPCPrefabFactory.Create(recipe);
			notes.Add(created != null ? $"Made {WarlordPath}." : $"FAILED: could not make {WarlordPath}.");
			return created;
		}

		private static void Set(SerializedObject serialized, string path, System.Action<SerializedProperty> write)
		{
			SerializedProperty property = serialized.FindProperty(path);
			if (property != null)
			{
				write(property);
			}
		}

		private static void EnsureFolder(string folder)
		{
			folder = folder.Replace('\\', '/');
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}
	}
}
#endif
