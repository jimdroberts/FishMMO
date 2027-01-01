#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.Dungeons;
using FishMMO.Shared.Core;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Makes what every random dungeon shares: the prefabs of its doors, seals, levers and traps, what its boss sets off, and
	/// the scene server's system that runs them. Made again, each keeps its asset, so nothing that names one breaks.
	/// </summary>
	/// <remarks>
	/// The prefabs have no look: a client hangs its kit's own piece on each (<see cref="RandomDungeonPart"/>). They work as an
	/// authored dungeon's do, and their boxes and ranges are the same.
	/// </remarks>
	public static class RandomDungeonParts
	{
		public const string PrefabsFolder = "Assets/FishMMO/Modules/Dungeons/Prefabs/Random";
		public const string FixturesPath = "Assets/FishMMO/Modules/Dungeons/Templates/Random/Random Dungeon Fixtures.asset";
		public const string SystemPath = "Assets/FishMMO/Modules/Dungeons/Server/RandomDungeonSystem.asset";
		private const string TriggersFolder = "Assets/FishMMO/Modules/Dungeons/Templates/Triggers";
		/// <summary>The chest an authored dungeon has, which is also how far away these are seen from.</summary>
		private const string ChestPath = GatheringContentGenerator.BasePrefabPath;

		/// <summary>The opening a leaf fills, as the placer lays it.</summary>
		private const float LeafWidth = 2.34f, LeafHeight = 3f, LeafThick = 0.16f, SecretThick = 0.5f;
		private const float SwingDegrees = 86f;
		private const int Locks = 4;
		/// <summary>The setting of a networked object by which its spawn carries where it stands.</summary>
		internal const string SendsItsPlace = "_spawnPayloadAutomaticTransformEnabled";

		public static GameObject Chest => AssetDatabase.LoadAssetAtPath<GameObject>(ChestPath);

		/// <summary>The fixtures, made whole when anything is missing.</summary>
		public static RandomDungeonFixtures Ensure()
		{
			var fixtures = AssetDatabase.LoadAssetAtPath<RandomDungeonFixtures>(FixturesPath);
			return fixtures != null && Problems(fixtures).Count == 0 ? fixtures : Make();
		}

		/// <summary>Makes every prefab again and lists them.</summary>
		public static RandomDungeonFixtures Make()
		{
			WorldEditorAssets.EnsureFolder(PrefabsFolder);
			var fixtures = AssetDatabase.LoadAssetAtPath<RandomDungeonFixtures>(FixturesPath);
			if (fixtures == null)
			{
				WorldEditorAssets.EnsureFolder(System.IO.Path.GetDirectoryName(FixturesPath).Replace('\\', '/'));
				fixtures = ScriptableObject.CreateInstance<RandomDungeonFixtures>();
				AssetDatabase.CreateAsset(fixtures, FixturesPath);
			}
			fixtures.LockedDoors = new GameObject[Locks];
			fixtures.Seals = new GameObject[Locks];
			for (int i = 0; i < Locks; i++)
			{
				string colour = DungeonThemes.Seal(i).Name;
				fixtures.LockedDoors[i] = Door($"{colour} Door", $"{colour} door (sealed)", DungeonRole.LeafLocked, i, false);
				fixtures.Seals[i] = Lock($"{colour} Seal", $"{colour} seal (opens the {colour.ToLowerInvariant()} door)", DungeonRole.Seal, i,
					Vector3.zero, new Vector3(0.7f, 0.9f, 0.7f), true, Vector3.zero);
			}
			fixtures.BarredDoor = Door("Barred Door", "Barred from the other side", DungeonRole.LeafBarred, 0, false);
			fixtures.SecretDoor = Door("Loose Wall", "Loose stones", DungeonRole.LeafSecret, 0, true);
			// Half a turn about the wall's normal: its handle hangs down once it has been thrown.
			fixtures.Lever = Lock("Lever", "Lever (opens the barred door)", DungeonRole.Lever, 0, new Vector3(0f, 0f, 0.15f), new Vector3(0.45f, 0.8f, 0.4f), false, new Vector3(0f, 0f, 180f));
			var kinds = (TrapKind[])Enum.GetValues(typeof(TrapKind));
			fixtures.Traps = new GameObject[kinds.Length];
			foreach (TrapKind kind in kinds)
			{
				fixtures.Traps[(int)kind] = Trap(kind);
			}
			EditorUtility.SetDirty(fixtures);
			AssetDatabase.SaveAssets();
			return fixtures;
		}

		/// <summary>What is missing or broken, in plain words; empty when a random dungeon can be furnished.</summary>
		public static List<string> Problems(RandomDungeonFixtures fixtures)
		{
			var problems = new List<string>();
			if (fixtures == null)
			{
				problems.Add("There are no fixtures.");
				return problems;
			}
			for (int i = 0; i < Locks; i++)
			{
				Door(fixtures.Door(EdgeKind.Locked, i), $"The door of lock {i}");
				Lock(fixtures.Seal(i), $"The seal of lock {i}");
			}
			Door(fixtures.Door(EdgeKind.OneWay, -1), "The barred door");
			Door(fixtures.Door(EdgeKind.Secret, -1), "The secret door");
			Lock(fixtures.Lever, "The lever");
			foreach (TrapKind kind in Enum.GetValues(typeof(TrapKind)))
			{
				GameObject trap = fixtures.Trap(kind);
				if (trap == null || trap.GetComponent<Region>() == null || trap.GetComponent<BoxCollider>() == null || !trap.GetComponent<Region>().OnRegionStay.Exists(t => t != null))
				{
					problems.Add($"The {TrapName(kind)} trap is missing or hurts nobody.");
				}
			}
			return problems;

			void Door(GameObject prefab, string what)
			{
				RandomDungeonDoor door = Networked(prefab, what) ? prefab.GetComponent<RandomDungeonDoor>() : null;
				if (prefab != null && (door == null || door.Leaf == null))
				{
					problems.Add($"{what} has no leaf to move.");
				}
				if (prefab != null && prefab.GetComponent<DungeonDoorLight>() == null)
				{
					problems.Add($"{what} lets no light through when it opens.");
				}
			}
			void Lock(GameObject prefab, string what)
			{
				if (Networked(prefab, what) && prefab.GetComponent<RandomDungeonLock>() == null)
				{
					problems.Add($"{what} opens nothing.");
				}
			}
			bool Networked(GameObject prefab, string what)
			{
				if (prefab == null)
				{
					problems.Add($"{what} is missing.");
					return false;
				}
				Switch thrown = prefab.GetComponent<Switch>();
				NetworkSystemObject networked = prefab.GetComponent<NetworkSystemObject>();
				if (networked == null || thrown == null || thrown.SwitchTarget == null || prefab.GetComponent<SwitchState>() == null || prefab.GetComponent<RandomDungeonPart>() == null)
				{
					problems.Add($"{what} lacks a part it needs.");
				}
				if (networked != null && !new SerializedObject(networked).FindProperty(SendsItsPlace).boolValue)
				{
					problems.Add($"{what} does not tell a client where it stands: it would be put in the scene's corner, and nobody would see it.");
				}
				return true;
			}
		}

		// ── The prefabs ──────────────────────────────────────────────

		private static GameObject Door(string name, string title, DungeonRole role, int variant, bool secret)
		{
			GameObject root = Networked(name);
			var leaf = new GameObject("Leaf");
			leaf.transform.SetParent(root.transform, false);
			float thick = secret ? SecretThick : LeafThick;
			var panel = new GameObject("Panel") { layer = Mathf.Max(0, LayerMask.NameToLayer("Ground")) };
			panel.transform.SetParent(leaf.transform, false);
			panel.transform.localPosition = new Vector3(LeafWidth * 0.5f, LeafHeight * 0.5f, 0f);
			BoxCollider solid = panel.AddComponent<BoxCollider>();
			solid.size = new Vector3(LeafWidth, LeafHeight, thick);
			SwitchTargetMover mover = leaf.AddComponent<SwitchTargetMover>();
			var moves = new SerializedObject(mover);
			moves.FindProperty("movedTransform").objectReferenceValue = leaf.transform;
			moves.FindProperty("openPositionOffset").vector3Value = Vector3.zero;
			// Opened away from whoever comes from the side it is entered by.
			moves.FindProperty("openRotationOffset").vector3Value = new Vector3(0f, -SwingDegrees, 0f);
			moves.FindProperty("travelSeconds").floatValue = secret ? 2.2f : 1.4f;
			SerializedProperty closed = moves.FindProperty("solidWhenClosed");
			closed.arraySize = 1;
			closed.GetArrayElementAtIndex(0).objectReferenceValue = solid;
			moves.ApplyModifiedPropertiesWithoutUndo();

			BoxCollider reach = root.AddComponent<BoxCollider>();
			reach.isTrigger = true;
			reach.center = new Vector3(LeafWidth * 0.5f, LeafHeight * 0.5f, 0f);
			reach.size = new Vector3(LeafWidth, LeafHeight, thick + 0.1f);
			RandomDungeonDoor door = root.AddComponent<RandomDungeonDoor>();
			var own = new SerializedObject(door);
			own.FindProperty("leaf").objectReferenceValue = mover;
			own.FindProperty("reach").objectReferenceValue = reach;
			own.ApplyModifiedPropertiesWithoutUndo();
			Part(root, leaf.transform, new Vector3(LeafWidth * 0.5f, 0f, 0f), role, variant);
			// Lets the light of the next room in as it opens.
			root.AddComponent<DungeonDoorLight>();
			Throw(root, title, secret, secret ? 2.6f : 3f);
			return Save(root);
		}

		private static GameObject Lock(string name, string title, DungeonRole role, int variant, Vector3 centre, Vector3 size, bool spent, Vector3 usedTurn)
		{
			GameObject root = Networked(name);
			BoxCollider reach = root.AddComponent<BoxCollider>();
			reach.isTrigger = true;
			reach.center = centre;
			reach.size = size;
			Transform look = Part(root, root.transform, Vector3.zero, role, variant);
			RandomDungeonLock opens = root.AddComponent<RandomDungeonLock>();
			var own = new SerializedObject(opens);
			own.FindProperty("look").objectReferenceValue = look;
			own.FindProperty("spent").boolValue = spent;
			own.FindProperty("usedTurn").vector3Value = usedTurn;
			own.ApplyModifiedPropertiesWithoutUndo();
			Throw(root, title, true, 3f);
			return Save(root);
		}

		/// <summary>An object of its own on the network, seen from as far as the dungeon's chests are.</summary>
		private static GameObject Networked(string name)
		{
			var root = new GameObject(name);
			// It moves by itself, not with a networked transform, so its place goes out with its spawn or not at all.
			var place = new SerializedObject(PointOfInterestFeatureKit.AddNetworkObject(root));
			place.FindProperty(SendsItsPlace).boolValue = true;
			place.ApplyModifiedPropertiesWithoutUndo();
			NetworkInterestObject rules = Chest != null ? Chest.GetComponent<NetworkInterestObject>() : null;
			if (rules != null && UnityEditorInternal.ComponentUtility.CopyComponent(rules))
			{
				UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root);
			}
			return root;
		}

		private static Transform Part(GameObject root, Transform under, Vector3 at, DungeonRole role, int variant)
		{
			var look = new GameObject("Look");
			look.transform.SetParent(under, false);
			look.transform.localPosition = at;
			RandomDungeonPart part = root.AddComponent<RandomDungeonPart>();
			part.Role = role;
			part.Variant = variant;
			part.Look = look.transform;
			return look.transform;
		}

		private static void Throw(GameObject root, string title, bool works, float range)
		{
			Switch made = root.AddComponent<Switch>();
			PointOfInterestFeatureKit.EnsureComponent<SwitchState>(root);
			made.IsToggle = false;
			made.InteractionRange = range;
			var serialized = new SerializedObject(made);
			serialized.FindProperty("target").objectReferenceValue = root;
			serialized.FindProperty("title").stringValue = title;
			serialized.ApplyModifiedPropertiesWithoutUndo();
			SceneObjectNamer namer = root.GetComponent<SceneObjectNamer>();
			SerializedObject naming = namer != null ? new SerializedObject(namer) : null;
			SerializedProperty mode = naming?.FindProperty("settings.Mode");
			if (mode != null)
			{
				mode.enumValueIndex = Array.IndexOf(Enum.GetValues(typeof(SceneObjectNamingMode)), SceneObjectNamingMode.Authored);
				naming.ApplyModifiedPropertiesWithoutUndo();
			}
			if (works)
			{
				PointOfInterestFeatureKit.SetInteractTriggers(made, PointOfInterestDoors.EnsureTrigger());
			}
		}

		private static GameObject Trap(TrapKind kind)
		{
			var root = new GameObject($"{TrapName(kind)} Trap");
			BoxCollider box = root.AddComponent<BoxCollider>();
			box.isTrigger = true;
			Region region = root.AddComponent<Region>();
			region.Collider = box;
			RegionFeature.ConfigureSensor(region);
			region.OnRegionStay.Add(TrapTrigger(kind));
			return Save(root);
		}

		private static GameObject Save(GameObject root)
		{
			try
			{
				return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/{root.name}.prefab");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(root);
			}
		}

		// ── What things set off ──────────────────────────────────────

		private static string TrapName(TrapKind kind) => kind switch { TrapKind.Spikes => "Spikes", TrapKind.Darts => "Dart Trap", TrapKind.Fire => "Fire Grate", _ => "Falling Stones" };

		/// <summary>The same assets an authored dungeon's traps use: made here only when none has been baked yet.</summary>
		private static Trigger TrapTrigger(TrapKind kind)
		{
			return Shared($"Dungeon {TrapName(kind)}", trigger =>
			{
				(int damage, float seconds) = kind switch { TrapKind.Spikes => (12, 1f), TrapKind.Darts => (8, 0.6f), TrapKind.Fire => (10, 0.5f), _ => (15, 1.5f) };
				trigger.Conditions.Add(new TickIntervalCondition { IntervalSeconds = seconds });
				trigger.OnConditionsMetActions.Add(new ApplyRegionDamageAction { Amount = damage });
			});
		}

		/// <summary>What the boss sets off as it dies: the run is done.</summary>
		public static Trigger Completed() => Shared("Dungeon Completed", trigger => trigger.OnConditionsMetActions.Add(new CompleteDungeonAction()));

		private static Trigger Shared(string name, Action<Trigger> fill)
		{
			string path = $"{TriggersFolder}/{name}.asset";
			var trigger = AssetDatabase.LoadAssetAtPath<Trigger>(path);
			if (trigger == null)
			{
				WorldEditorAssets.EnsureFolder(TriggersFolder);
				trigger = ScriptableObject.CreateInstance<Trigger>();
				fill(trigger);
				AssetDatabase.CreateAsset(trigger, path);
			}
			WorldEditorAssets.RegisterAddressable(trigger);
			return trigger;
		}

		// ── The server's system ──────────────────────────────────────

		private const string ServerGroup = "Server_Static_Permanent", SystemsLabel = "SceneServer_Systems";

		/// <summary>
		/// The system's asset, listed where the scene server finds its systems. Without it a random dungeon's scene opens empty,
		/// so this runs with every random dungeon that is made.
		/// </summary>
		public static RandomDungeonSystem EnsureSystem()
		{
			var system = AssetDatabase.LoadAssetAtPath<RandomDungeonSystem>(SystemPath);
			if (system == null)
			{
				system = ScriptableObject.CreateInstance<RandomDungeonSystem>();
				AssetDatabase.CreateAsset(system, SystemPath);
			}
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			AddressableAssetGroup group = settings != null ? settings.FindGroup(ServerGroup) : null;
			if (group == null)
			{
				throw new InvalidOperationException($"There is no Addressables group {ServerGroup}: the server would never load the random dungeons' system.");
			}
			AddressableAssetEntry entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(SystemPath), group);
			entry.address = system.name;
			foreach (string label in new[] { SystemsLabel, ServerGroup })
			{
				entry.SetLabel(label, true, true);
			}
			EditorUtility.SetDirty(group);
			return system;
		}
	}
}
#endif
