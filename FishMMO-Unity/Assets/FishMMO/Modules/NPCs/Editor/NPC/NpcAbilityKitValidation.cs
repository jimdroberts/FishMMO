#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// The authoring-time half of the NPC ability cap (<see cref="NpcStorageCaps.MaxAbilities"/>): no NPC prefab's kit
	/// may hold more usable abilities than an NPC can store. The NPC designer and <see cref="NPCPrefabFactory"/> report
	/// an over-cap kit as a problem, and an EditMode test runs <see cref="FindOverCapPrefabs"/> over every NPC prefab in
	/// the project. At run time <c>AbilityGrantsInstaller.Equip</c> keeps only the first ones of a kit that got through.
	/// </summary>
	public static class NpcAbilityKitValidation
	{
		/// <summary>
		/// The problem line for a kit of <paramref name="abilityCount"/> abilities, or null when it is within the cap.
		/// </summary>
		/// <param name="abilityCount">How many abilities the kit holds.</param>
		public static string DescribeOverCap(int abilityCount)
		{
			if (abilityCount <= NpcStorageCaps.MaxAbilities)
			{
				return null;
			}
			return $"{abilityCount} abilities: an NPC knows at most {NpcStorageCaps.MaxAbilities} (one cooldown each). Only the first {NpcStorageCaps.MaxAbilities} would be learned.";
		}

		/// <summary>The problem line for an NPC whose usable kit exceeds the cap, or null.</summary>
		/// <param name="npc">The NPC component of a prefab.</param>
		public static string DescribeOverCap(NPC npc)
		{
			return npc != null ? DescribeOverCap(AbilityGrantsInstaller.CountUsableAbilities(npc.Abilities)) : null;
		}

		/// <summary>
		/// Every prefab in the project whose root carries an <see cref="NPC"/> (pets and mercenaries included), by
		/// asset path.
		/// </summary>
		/// <remarks>
		/// The project holds thousands of prefabs that are scenery, so each prefab's text is read first and only one that
		/// names an NPC script, or instances or derives from another prefab (a variant inherits its base's
		/// components without naming their scripts), is loaded.
		/// </remarks>
		public static List<string> FindNpcPrefabPaths()
		{
			List<string> scriptGuids = NpcScriptGuids();
			List<string> paths = new List<string>();
			string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
			for (int i = 0; i < guids.Length; i++)
			{
				string path = AssetDatabase.GUIDToAssetPath(guids[i]);
				if (string.IsNullOrEmpty(path) || !MayHoldNpc(path, scriptGuids))
				{
					continue;
				}
				GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
				if (prefab != null && prefab.GetComponent<NPC>() != null)
				{
					paths.Add(path);
				}
			}
			return paths;
		}

		/// <summary>
		/// One line per NPC prefab whose kit exceeds <see cref="NpcStorageCaps.MaxAbilities"/>; empty when none does.
		/// </summary>
		/// <param name="checkedCount">How many NPC prefabs were checked.</param>
		public static List<string> FindOverCapPrefabs(out int checkedCount)
		{
			List<string> problems = new List<string>();
			List<string> paths = FindNpcPrefabPaths();
			checkedCount = paths.Count;
			for (int i = 0; i < paths.Count; i++)
			{
				GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
				string overCap = prefab != null ? DescribeOverCap(prefab.GetComponent<NPC>()) : null;
				if (overCap != null)
				{
					problems.Add($"{paths[i]}: {overCap}");
				}
			}
			return problems;
		}

		/// <summary>The GUIDs of the scripts of <see cref="NPC"/> and every class derived from it.</summary>
		private static List<string> NpcScriptGuids()
		{
			List<Type> types = new List<Type> { typeof(NPC) };
			foreach (Type derived in TypeCache.GetTypesDerivedFrom<NPC>())
			{
				types.Add(derived);
			}

			List<string> scriptGuids = new List<string>();
			for (int i = 0; i < types.Count; i++)
			{
				foreach (string guid in AssetDatabase.FindAssets("t:MonoScript " + types[i].Name))
				{
					MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
					if (script != null && script.GetClass() == types[i])
					{
						scriptGuids.Add(guid);
					}
				}
			}
			return scriptGuids;
		}

		/// <summary>
		/// True when the prefab's text names an NPC script or instances another prefab. False positives are fine (the
		/// caller loads and checks); a false negative would hide an NPC, so anything unreadable counts as a maybe.
		/// </summary>
		private static bool MayHoldNpc(string path, List<string> scriptGuids)
		{
			string text;
			try
			{
				text = File.ReadAllText(path);
			}
			catch (Exception)
			{
				return true;
			}
			// Not text-serialized: nothing to read, so load it.
			if (!text.StartsWith("%YAML", StringComparison.Ordinal))
			{
				return true;
			}
			if (text.IndexOf("m_SourcePrefab: {fileID: 100100000", StringComparison.Ordinal) >= 0)
			{
				return true;
			}
			for (int i = 0; i < scriptGuids.Count; i++)
			{
				if (text.IndexOf(scriptGuids[i], StringComparison.Ordinal) >= 0)
				{
					return true;
				}
			}
			return false;
		}
	}
}
#endif
