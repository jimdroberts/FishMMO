#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Changing a built dungeon by hand. <see cref="Unpack(DungeonBuilding)"/> stands every piece in the scene as the prefab it
	/// is, to be moved, exchanged or taken out; <see cref="Pack(DungeonBuilding, List{string})"/> reads them back into the short
	/// list the game loads, if everything on them can be said by it and the dungeon can still be walked.
	/// </summary>
	/// <remarks>
	/// Doors, seals, levers, traps and spawners are in the scene as it is and are not touched. Building the dungeon anew takes
	/// changes made by hand away.
	/// </remarks>
	public static class DungeonHandwork
	{
		/// <summary>Degrees a piece may lean before it is refused.</summary>
		private const float MostLean = 0.5f;
		private const int MostSaid = 8;

		// ── A design's scene ─────────────────────────────────────────

		private static string LayoutPath(DungeonDesign design) => $"{SceneGenerator.TerrainFolder(design.Body, design.SceneName)}/{DungeonAssembler.LayoutName}.asset";

		/// <summary>Whether a design's dungeon stands in its scene as separate prefabs. Asked without opening the scene.</summary>
		public static bool IsUnpacked(DungeonDesign design)
		{
			if (design == null || design.Body == null || string.IsNullOrEmpty(design.SceneName))
			{
				return false;
			}
			var layout = AssetDatabase.LoadAssetAtPath<DungeonLayout>(LayoutPath(design));
			return layout != null && layout.Unpacked;
		}

		/// <summary>Opens a design's scene and unpacks its dungeon there. Returns why it could not, or null.</summary>
		public static string Unpack(DungeonDesign design, List<string> notes)
		{
			string problem = Open(design, out DungeonBuilding building) ?? Unpack(building);
			if (problem == null)
			{
				EditorSceneManager.SaveScene(building.gameObject.scene);
				notes?.Add($"Every piece stands under '{building.name}/{DungeonBuilding.HandName}' in {design.SceneName}.");
			}
			return problem;
		}

		/// <summary>Opens a design's scene, packs its dungeon and lays its walkable ground again. Returns why it could not, or null.</summary>
		public static string Pack(DungeonDesign design, List<string> notes)
		{
			string problem = Open(design, out DungeonBuilding building) ?? Pack(building, notes);
			if (problem != null)
			{
				return problem;
			}
			Scene scene = building.gameObject.scene;
			var outlook = new DungeonOutlook(DungeonPlanCodec.Read(building.Layout.PlanBytes), building.transform.position, building.transform.localScale.x);
			LayWalkable(scene, outlook, notes);
			EditorSceneManager.MarkSceneDirty(scene);
			EditorSceneManager.SaveScene(scene);
			return null;
		}

		/// <summary>Bakes the NavMesh again as the scene's own bake does: without the fences on its cliffs, which came after it.</summary>
		private static void LayWalkable(Scene scene, DungeonOutlook outlook, List<string> notes)
		{
			GameObject fences = Array.Find(scene.GetRootGameObjects(), root => root.name == DungeonOutside.FencesName);
			if (fences != null)
			{
				fences.SetActive(false);
			}
			Bounds area = outlook.Bounds;
			area.Expand(new Vector3(2f, 4f, 2f));
			Physics.SyncTransforms();
			(float radius, float height, float voxel) = DungeonSceneBaker.Walker(outlook.Plan.Settings);
			SceneNavMeshBaker.Bake(scene, notes, voxelMetres: voxel, area: area, throughDoors: true, walker: (radius, height));
			if (fences != null)
			{
				fences.SetActive(true);
			}
		}

		private static string Open(DungeonDesign design, out DungeonBuilding building)
		{
			building = null;
			if (design == null || string.IsNullOrEmpty(design.ScenePath) || !System.IO.File.Exists(design.ScenePath))
			{
				return "Build the dungeon's scene first.";
			}
			Scene scene = SceneManager.GetSceneByPath(design.ScenePath);
			if (!scene.isLoaded)
			{
				if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
				{
					return "Cancelled: the open scenes were not saved.";
				}
				scene = EditorSceneManager.OpenScene(design.ScenePath, OpenSceneMode.Single);
			}
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == DungeonAssembler.RootName && root.TryGetComponent(out building))
				{
					return null;
				}
			}
			return "Its scene holds a dungeon of the old kind, or none: build it again first.";
		}

		// ── Taking apart ─────────────────────────────────────────────

		/// <summary>Stands every piece of a building as a prefab of its own. Returns why it could not, or null.</summary>
		public static string Unpack(DungeonBuilding building)
		{
			DungeonLayout layout = building != null ? building.Layout : null;
			if (layout == null)
			{
				return "There is no dungeon here to take apart.";
			}
			if (building.Unpacked)
			{
				return "It is unpacked already.";
			}
			DungeonPlan plan = DungeonPlanCodec.Read(layout.PlanBytes);
			building.Lower();
			var hand = new GameObject(DungeonBuilding.HandName) { tag = "EditorOnly" };
			hand.transform.SetParent(building.transform, false);
			var holders = new Dictionary<int, Transform>();
			foreach (ModularPiece piece in layout.Unpack())
			{
				GameObject prefab = layout.PrefabOf(piece);
				if (prefab == null)
				{
					continue;
				}
				if (!holders.TryGetValue(piece.Group, out Transform holder))
				{
					var made = new GameObject(piece.Group >= 0 && piece.Group < plan.Spaces.Count ? DungeonAssembler.NameOf(plan, piece.Group) : "Rest");
					made.transform.SetParent(hand.transform, false);
					made.AddComponent<DungeonHandPiece>().Space = piece.Group;
					holders.Add(piece.Group, holder = made.transform);
				}
				var stood = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
				stood.transform.localPosition = piece.Position;
				stood.transform.localRotation = Quaternion.Euler(0f, piece.Yaw, 0f);
				stood.transform.localScale = piece.Scale;
				ModularKit kit = layout.KitOf(piece);
				foreach (Renderer renderer in stood.GetComponentsInChildren<Renderer>(true))
				{
					renderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, material => material != null ? layout.Dress(kit, material) : null);
				}
				DungeonHandPiece mark = stood.AddComponent<DungeonHandPiece>();
				mark.Kit = piece.Kit;
				mark.Slot = piece.Slot;
				mark.Space = piece.Group;
			}
			Flag(layout, true);
			EditorSceneManager.MarkSceneDirty(building.gameObject.scene);
			return null;
		}

		// ── Putting together ─────────────────────────────────────────

		/// <summary>
		/// Reads the pieces back and takes them out of the scene. Returns why it could not, or null; then nothing was changed and
		/// everything still stands there to be put right.
		/// </summary>
		public static string Pack(DungeonBuilding building, List<string> notes)
		{
			DungeonLayout layout = building != null ? building.Layout : null;
			Transform hand = building != null ? building.transform.Find(DungeonBuilding.HandName) : null;
			if (layout == null || hand == null)
			{
				return "It is not unpacked.";
			}
			DungeonPlan plan = DungeonPlanCodec.Read(layout.PlanBytes);
			Dictionary<GameObject, List<ModularPiece>> places = Places(layout.DungeonKits);
			var problems = new List<string>();
			var pieces = new List<ModularPiece>();
			var used = new Dictionary<(GameObject prefab, int slot, int kit), string>();
			foreach (Transform child in hand)
			{
				DungeonHandPiece holder = child.GetComponent<DungeonHandPiece>();
				if (holder == null || holder.Slot != 0 || PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
				{
					Read(child, null);
					continue;
				}
				foreach (Transform piece in child)
				{
					Read(piece, holder);
				}
			}
			foreach (KeyValuePair<(GameObject prefab, int slot, int kit), string> pair in used)
			{
				if (!DungeonKitBuilder.IsMade(pair.Key.prefab))
				{
					foreach (string fault in DungeonKitBuilder.Fit(layout.DungeonKits[pair.Key.kit], (DungeonRole)pair.Key.slot, pair.Key.prefab))
					{
						problems.Add($"{pair.Value}: {fault}");
					}
				}
			}
			if (problems.Count == 0)
			{
				string stuck = Walk(plan, pieces, layout);
				if (stuck != null)
				{
					problems.Add("Nobody could get through it any more: " + stuck);
				}
			}
			if (problems.Count > 0)
			{
				string more = problems.Count > MostSaid ? $"\nand {problems.Count - MostSaid} more." : string.Empty;
				return "Nothing was packed.\n" + string.Join("\n", problems.GetRange(0, Mathf.Min(MostSaid, problems.Count))) + more;
			}
			int before = layout.Unpack().Count;
			layout.Pack(pieces);
			layout.ByHand = true;
			Flag(layout, false);
			Object.DestroyImmediate(hand.gameObject);
			building.Refresh();
			EditorSceneManager.MarkSceneDirty(building.gameObject.scene);
			notes?.Add($"{pieces.Count} pieces (there were {before}) in {layout.PackedSize / 1024f:0.0} kB.");
			return null;

			void Read(Transform stood, DungeonHandPiece holder)
			{
				string name = holder != null ? $"'{stood.name}' in '{holder.name}'" : $"'{stood.name}'";
				GameObject prefab = PrefabUtility.IsAnyPrefabInstanceRoot(stood.gameObject) ? PrefabUtility.GetCorrespondingObjectFromSource(stood.gameObject) : null;
				if (prefab == null)
				{
					problems.Add($"{name} is no prefab. Make it one and put it in a slot of the kit, or move it under '{DungeonLand.YoursName}', where things of your own stay.");
					return;
				}
				if (!places.TryGetValue(prefab, out List<ModularPiece> slots))
				{
					problems.Add($"{name}: its prefab is in no slot of this dungeon's kits. Put it in one on the Dungeons page, or move it under '{DungeonLand.YoursName}'.");
					return;
				}
				if (!stood.gameObject.activeSelf)
				{
					problems.Add($"{name} is switched off. Delete it if it is not wanted.");
					return;
				}
				Matrix4x4 at = building.transform.worldToLocalMatrix * stood.localToWorldMatrix;
				Vector3 up = at.MultiplyVector(Vector3.up), ahead = at.MultiplyVector(Vector3.forward), right = at.MultiplyVector(Vector3.right);
				if (Vector3.Angle(up, Vector3.up) > MostLean)
				{
					problems.Add($"{name} leans. Pieces can only be turned about their upright axis.");
					return;
				}
				if (at.determinant <= 0f || Mathf.Min(up.magnitude, Mathf.Min(ahead.magnitude, right.magnitude)) < 0.01f)
				{
					problems.Add($"{name} is turned inside out or has no size: its scale has to be above zero.");
					return;
				}
				Vector3 place = at.GetColumn(3);
				var cell = new Cell(Mathf.FloorToInt(place.x / DungeonPlan.CellSize), Mathf.FloorToInt((place.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(place.z / DungeonPlan.CellSize));
				DungeonHandPiece mark = stood.GetComponent<DungeonHandPiece>();
				int space = holder != null ? holder.Space : mark != null ? mark.Space : plan[cell].Space;
				if (space < 0)
				{
					problems.Add($"{name} stands in no room. Move it into the holder of the room it belongs to.");
					return;
				}
				ModularPiece found = Best(slots, mark, plan[cell].Space >= 0 ? plan.KitAt(cell) : plan.Spaces[space].Kit);
				float yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
				pieces.Add(new ModularPiece(found.Slot, found.Variant, place, yaw < 0f ? yaw + 360f : yaw, space, found.Kit) { Scale = new Vector3(right.magnitude, up.magnitude, ahead.magnitude) });
				if (!used.ContainsKey((prefab, found.Slot, found.Kit)))
				{
					used.Add((prefab, found.Slot, found.Kit), name);
				}
			}
		}

		/// <summary>Every place in the kits' slots a prefab can be named by.</summary>
		private static Dictionary<GameObject, List<ModularPiece>> Places(List<DungeonKit> kits)
		{
			var places = new Dictionary<GameObject, List<ModularPiece>>();
			for (int k = 0; k < kits.Count; k++)
			{
				for (int slot = 1; slot < (int)DungeonRole.Count; slot++)
				{
					if (kits[k].IsLoose(slot))
					{
						continue;
					}
					int count = kits[k].Variants(slot);
					for (int v = 0; v < count; v++)
					{
						GameObject prefab = kits[k].Prefab(slot, v);
						if (prefab == null)
						{
							continue;
						}
						if (!places.TryGetValue(prefab, out List<ModularPiece> list))
						{
							places.Add(prefab, list = new List<ModularPiece>());
						}
						list.Add(new ModularPiece(slot, v, Vector3.zero, 0f, 0, k));
					}
				}
			}
			return places;
		}

		/// <summary>The place a piece came from, or one of the kit its cell is built from: the kit says what it is made of.</summary>
		private static ModularPiece Best(List<ModularPiece> slots, DungeonHandPiece mark, int kit)
		{
			int wanted = mark != null && mark.Slot != 0 ? mark.Kit : kit;
			int at = mark != null && mark.Slot != 0 ? slots.FindIndex(s => s.Kit == mark.Kit && s.Slot == mark.Slot) : -1;
			at = at >= 0 ? at : slots.FindIndex(s => s.Kit == wanted);
			return slots[Mathf.Max(0, at)];
		}

		/// <summary>Walks a body everywhere a player has to go, among the pieces as they stand now. Null when it gets there.</summary>
		private static string Walk(DungeonPlan plan, List<ModularPiece> pieces, DungeonLayout layout)
		{
			var build = new DungeonBuild { Plan = plan };
			build.Pieces.AddRange(pieces);
			List<Cell> way = new DungeonWalk(plan).Visit(false, out _);
			return way == null ? "its plan has no way to the boss and back." : new DungeonFooting(DungeonAssembler.Plain(build, layout.DungeonKits)).Walk(plan, DungeonFooting.WithFlights(plan, way));
		}

		private static void Flag(DungeonLayout layout, bool unpacked)
		{
			layout.Unpacked = unpacked;
			EditorUtility.SetDirty(layout);
			AssetDatabase.SaveAssetIfDirty(layout);
		}
	}
}
#endif
