#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Bakes a generated scene's NavMesh: its terrain and colliders as Unity collects them, and its baked props'
	/// collision (<see cref="ScenePropCollisionSet"/>) fed to the builder directly, since props have no colliders
	/// until <see cref="PropColliderStreamer"/> places them at run time. Small props have no collision, so NPCs path
	/// through bushes as players walk through them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>A <see cref="NavMeshSurface"/> like the hand-made scenes'.</b> Physics colliders, a height mesh (without one
	/// an agent stands on the coarse polygons, centimetres to a metre off the ground: see the NavMesh audit), the
	/// default agent. The data is written beside the terrain and assigned to the surface for authoring; builds and
	/// play mode strip the surface, and the scene server loads the data from <c>SceneNavMeshCatalogue</c>, which the
	/// bake updates.
	/// </para>
	/// <para>
	/// <b>Voxels.</b> A generated scene is tens of square kilometres; at the default 1/6 m voxel its bake is enormous.
	/// <see cref="VoxelMetres"/> is a third of a metre: still finer than an agent's radius, a quarter of the work.
	/// </para>
	/// </remarks>
	public static class SceneNavMeshBaker
	{
		/// <summary>The name of the NavMesh surface's object, at the scene's root.</summary>
		public const string ObjectName = "NavMesh";

		/// <summary>Voxel size for a generated scene's bake, metres.</summary>
		public const float VoxelMetres = 1f / 3f;

		/// <summary>Water deeper than this is deep water: NPCs wade a ford; only swimmers cross the rest.</summary>
		public const float WadeMetres = 1f;

		/// <summary>The NavMesh area deep water is baked as (ProjectSettings' NavMesh areas): walkable, but only by swimmers' agents.</summary>
		public const string DeepWaterArea = "Deep Water";

		/// <summary>The NavMesh area molten lava is baked as: walkable only by agents that can swim in it (fire-immune).</summary>
		public const string LavaArea = "Lava";

		/// <summary>How far under the surface a deep-water box stops: anything standing out of the water (a floe, a berg, a pier, a bridge) stays plain walkable.</summary>
		public const float BoxTopUnderSurfaceMetres = 0.5f;

		/// <summary>The grid the water is read on, metres.</summary>
		public const float WaterCellMetres = 4f;

		/// <summary>
		/// Bakes <paramref name="scene"/>'s NavMesh with its terrain, colliders and baked props. Returns false when it has no
		/// ground. <paramref name="heightMesh"/> and <paramref name="voxelMetres"/> change the surface's own settings first.
		/// With <paramref name="surfaceAt"/> (the water's surface over a scene position, the sea's or a lake's or a river's,
		/// negative infinity on dry ground) and <paramref name="groundAt"/>, water deeper than <see cref="WadeMetres"/> is
		/// baked as <see cref="DeepWaterArea"/>: the sea floor and lake beds keep their NavMesh, for swimmers only.
		/// </summary>
		/// <param name="area">The box to bake, world space, instead of the ground under the scene's terrains; needed by a scene with none.</param>
		/// <param name="throughDoors">
		/// Leaves the leaves of doors out, so the ground runs on through a shut door. A shut door otherwise cuts the NavMesh for
		/// good: it is baked once and every running copy of the scene shares it, so it can't be opened with one copy's door.
		/// </param>
		/// <param name="walker">
		/// The largest body the ground has to be wide and high enough for, its radius and height in metres; the agent stays the
		/// default one, which every NPC asks for. It only ever makes the agent's own larger. Null for the agent's own.
		/// </param>
		public static bool Bake(Scene scene, List<string> notes, bool? heightMesh = null, float? voxelMetres = null,
			Func<float, float, float> surfaceAt = null, Func<float, float, float> groundAt = null, float lavaLevel = float.NegativeInfinity,
			Bounds? area = null, bool throughDoors = false, (float radius, float height)? walker = null)
		{
			var clock = System.Diagnostics.Stopwatch.StartNew();
			NavMeshSurface surface = EnsureSurface(scene);
			if (heightMesh.HasValue)
			{
				surface.buildHeightMesh = heightMesh.Value;
			}
			if (voxelMetres.HasValue)
			{
				surface.overrideVoxelSize = true;
				surface.voxelSize = voxelMetres.Value;
			}

			// The scene's own geometry: its terrain and every collider in it (not other open scenes').
			var bounds = new Bounds();
			bool any = false;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
				{
					if (terrain.terrainData == null)
					{
						continue;
					}
					var b = new Bounds(terrain.transform.position + terrain.terrainData.size * 0.5f, terrain.terrainData.size);
					if (any)
					{
						bounds.Encapsulate(b);
					}
					else
					{
						bounds = b;
						any = true;
					}
				}
			}
			if (area.HasValue)
			{
				bounds = area.Value;
			}
			else if (!any)
			{
				notes?.Add("NavMesh: not baked, the scene has no terrain.");
				return false;
			}
			else
			{
				bounds.Expand(new Vector3(0f, 200f, 0f));
			}
			var collected = new List<NavMeshBuildSource>();
			NavMeshBuilder.CollectSources(bounds, surface.layerMask, NavMeshCollectGeometry.PhysicsColliders, surface.defaultArea, new List<NavMeshBuildMarkup>(), collected);
			var sources = new List<NavMeshBuildSource>(collected.Count);
			foreach (NavMeshBuildSource source in collected)
			{
				if (source.component != null && source.component.gameObject.scene == scene && !UnderWay(source.component.transform) && source.component.GetComponentInParent<Lift>(true) == null
					&& (!throughDoors || !IsDoorLeaf(source.component as Collider)))
				{
					sources.Add(source);
				}
			}
			int fromScene = sources.Count, props = 0;

			// The baked props' collision, straight from the data.
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (!root.TryGetComponent(out ScenePropColliders colliders))
				{
					continue;
				}
				foreach (ScenePropCollisionSet set in colliders.Sets)
				{
					if (set == null)
					{
						continue;
					}
					foreach (ScenePropCollisionSet.Instance instance in set.Instances)
					{
						if (instance.Prototype < 0 || instance.Prototype >= set.Prototypes.Length)
						{
							continue;
						}
						ScenePropCollisionSet.Prototype kind = set.Prototypes[instance.Prototype];
						// As the surface collects scene colliders: only the layers it bakes.
						if (kind.Mesh == null || (kind.Layer >= 0 && (surface.layerMask.value & (1 << kind.Layer)) == 0))
						{
							continue;
						}
						Mesh mesh = kind.Mesh;
						sources.Add(new NavMeshBuildSource
						{
							shape = NavMeshBuildSourceShape.Mesh,
							sourceObject = mesh,
							transform = Matrix4x4.TRS(instance.Position, instance.Rotation, instance.Scale),
							area = surface.defaultArea,
						});
						props++;
					}
				}
			}

			int waterBoxes = surfaceAt != null && groundAt != null ? WaterModifiers(bounds, surfaceAt, groundAt, sources, lavaLevel) : 0;
			// The lava lakes and rivers of the scene's hydrology (a lava tube's: CaveLavaWater), under ground the terrain grid never sees.
			int lavaBoxes = 0;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (FishMMO.Shared.Biomes.SceneWaterBodies bodies in root.GetComponentsInChildren<FishMMO.Shared.Biomes.SceneWaterBodies>(true))
				{
					if (bodies.Hydrology != null)
					{
						lavaBoxes += LavaModifiers(bodies.Hydrology.Lakes, bodies.Hydrology.Rivers, LavaAreaOrNotWalkable(), sources);
						// A cave's pools too deep to wade (CaveStreamWater), likewise under the hillside.
						waterBoxes += CaveStreamWater.DeepModifiers(bodies.Hydrology.Lakes, sources);
					}
				}
			}

			// A lift is no ground, and what it comes down on is no place to stand.
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Lift lift in root.GetComponentsInChildren<Lift>(true))
				{
					Vector3 over = lift.Deck.size;
					over.y = 0f;
					sources.Add(new NavMeshBuildSource
					{
						shape = NavMeshBuildSourceShape.ModifierBox, area = NavMesh.GetAreaFromName("Not Walkable"),
						transform = lift.transform.localToWorldMatrix * Matrix4x4.Translate(new Vector3(lift.Deck.center.x, lift.Deck.max.y, lift.Deck.center.z)), size = over + Vector3.up * 2f,
					});
				}
			}

			NavMeshBuildSettings settings = surface.GetBuildSettings();
			if (walker.HasValue)
			{
				settings.agentRadius = Mathf.Max(settings.agentRadius, walker.Value.radius);
				settings.agentHeight = Mathf.Max(settings.agentHeight, walker.Value.height);
			}
			NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
			if (data == null)
			{
				notes?.Add("NavMesh: the builder returned nothing.");
				return false;
			}
			data.name = $"{scene.name} NavMesh";
			/* Out of the world before the asset is overwritten: the copy below rewrites the data the surface added, and
			 * rewriting live NavMesh data whose tile layout changed (another voxel size, another extent) hung the editor
			 * on the next bake. */
			surface.RemoveData();
			string path = ScenePropBaker.AssetPath(scene, "NavMesh");
			if (path != null)
			{
				/* A sub-asset of a binary container: as text the data is written as hex, twice its size. Into the existing
				 * data when there is one, so the scene's reference to it survives a rebake. */
				var container = AssetDatabase.LoadAssetAtPath<BakedSceneData>(path);
				if (container == null)
				{
					if (AssetDatabase.LoadMainAssetAtPath(path) != null)
					{
						AssetDatabase.DeleteAsset(path);   // an older bake written as text
					}
					container = ScriptableObject.CreateInstance<BakedSceneData>();
					container.name = $"{scene.name} NavMesh";
					container.What = "NavMesh";
					AssetDatabase.CreateAsset(container, path);
				}
				NavMeshData existing = null;
				foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
				{
					existing ??= sub as NavMeshData;
				}
				if (existing != null)
				{
					EditorUtility.CopySerialized(data, existing);
					Object.DestroyImmediate(data);
					data = existing;
				}
				else
				{
					AssetDatabase.AddObjectToAsset(data, container);
				}
				DropTerrainHeightmaps(data, notes);
				EditorUtility.SetDirty(container);
				AssetDatabase.SaveAssets();
			}
			surface.navMeshData = data;
			if (surface.isActiveAndEnabled)
			{
				surface.AddData();
			}
			EditorUtility.SetDirty(surface);
			EditorSceneManager.MarkSceneDirty(scene);
			// The scene server's copy: builds and play mode strip the surface, so the catalogue is the only route.
			if (path != null)
			{
				SceneNavMeshCatalogueEditor.Sync(scene);
			}
			notes?.Add($"NavMesh: baked from {fromScene:N0} scene source(s) and {props:N0} prop(s), water deeper than {WadeMetres:0.#} m marked {DeepWaterArea} in {waterBoxes:N0} box(es), inland lava marked {LavaArea} in {lavaBoxes:N0} box(es), height mesh {(settings.buildHeightMesh ? "on" : "off")}, {settings.voxelSize:0.###} m voxels, for bodies {settings.agentRadius * 2f:0.##} m wide and {settings.agentHeight:0.##} m high, in {clock.Elapsed.TotalSeconds:0.0} s.");
			return true;
		}

		/// <summary>
		/// True for a collider on a ship under way (<see cref="FloatingBoats.IsUnderWay"/>): it sails on, so baking its hull
		/// where the cut left it would leave a ship-shaped island of NavMesh (and a hole in the sea's) at the lane's start for
		/// ever ("Solid sailing ships needs to be done."). Swimming NPCs steer round the real hull by its
		/// NavMesh obstacle instead.
		/// </summary>
		private static bool UnderWay(Transform t)
		{
			FloatingBoats boats = t != null ? t.GetComponentInParent<FloatingBoats>(true) : null;
			return boats != null && boats.IsUnderWay(t);
		}

		/// <summary>True for a collider that blocks only while its door is shut (<see cref="SwitchTargetMover"/>): not a drawbridge, which is ground when it is down.</summary>
		public static bool IsDoorLeaf(Collider collider)
		{
			SwitchTargetMover mover = collider != null ? collider.GetComponentInParent<SwitchTargetMover>(true) : null;
			if (mover == null)
			{
				return false;
			}
			var serialized = new SerializedObject(mover);
			if (serialized.FindProperty("solidWhenOpenToo").boolValue)
			{
				return false;
			}
			SerializedProperty solid = serialized.FindProperty("solidWhenClosed");
			for (int i = 0; i < solid.arraySize; i++)
			{
				if (solid.GetArrayElementAtIndex(i).objectReferenceValue == collider)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Marks the water too deep to wade as <see cref="DeepWaterArea"/>: the water read on a <see cref="WaterCellMetres"/>
		/// grid, the deep cells merged into rectangles of one level, each a modifier box from below its bed to
		/// <see cref="BoxTopUnderSurfaceMetres"/> under its surface (so a berg's top, a floe, a pier or a bridge stays plain
		/// walkable). Returns how many boxes.
		/// </summary>
		/// <remarks>
		/// The sea floor, lake beds and deep river channels stay NavMesh, for swimmers: an NPC that cannot swim has the
		/// area masked out of its agent. A box rather than a carve: the builder only takes boxes as modifiers, and a
		/// run-merged grid keeps their number to thousands on a large scene.
		/// </remarks>
		/// <param name="lavaLevel">A lava sea's surface: ground under it is <see cref="LavaArea"/> at any depth (negative infinity for none).</param>
		internal static int WaterModifiers(Bounds bounds, Func<float, float, float> surfaceAt, Func<float, float, float> groundAt, List<NavMeshBuildSource> into,
			float lavaLevel = float.NegativeInfinity)
		{
			int deepArea = NavMesh.GetAreaFromName(DeepWaterArea);
			if (deepArea < 0)
			{
				Debug.LogWarning($"[NavMesh] The project has no '{DeepWaterArea}' NavMesh area; deep water is baked not walkable instead.");
				deepArea = NavMesh.GetAreaFromName("Not Walkable");
			}
			int lavaArea = NavMesh.GetAreaFromName(LavaArea);
			if (lavaArea < 0)
			{
				lavaArea = NavMesh.GetAreaFromName("Not Walkable");
			}
			float cell = WaterCellMetres;
			int width = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / cell)), depth = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / cell));
			float x0 = bounds.min.x, z0 = bounds.min.z;
			var surface = new float[width * depth];
			var bed = new float[width * depth];
			// Per cell: 0 dry or wadeable, 1 deep water, 2 lava.
			var kind = new byte[width * depth];
			for (int z = 0; z < depth; z++)
			{
				for (int x = 0; x < width; x++)
				{
					float east = x0 + (x + 0.5f) * cell, north = z0 + (z + 0.5f) * cell;
					float ground = groundAt(east, north);
					int i = z * width + x;
					bed[i] = ground;
					if (lavaLevel > ground)
					{
						surface[i] = lavaLevel;
						kind[i] = 2;
						continue;
					}
					float top = surfaceAt(east, north);
					if (float.IsNegativeInfinity(top) || float.IsNaN(top))
					{
						continue;
					}
					surface[i] = top;
					kind[i] = top - ground > WadeMetres ? (byte)1 : (byte)0;
				}
			}
			// Runs along each row, then each run grown down the rows while the next row has the same run.
			var used = new bool[width * depth];
			int boxes = 0;
			// A cell joins a box when it is deep, not yet boxed, and at the box's level: a box spans one water surface.
			bool Joins(int i, byte of, float level) => kind[i] == of && !used[i] && Mathf.Abs(surface[i] - level) <= BoxTopUnderSurfaceMetres;
			for (int z = 0; z < depth; z++)
			{
				for (int x = 0; x < width; x++)
				{
					byte of = kind[z * width + x];
					if (of == 0 || used[z * width + x])
					{
						continue;
					}
					int x1 = x;
					float level = surface[z * width + x];
					while (x1 + 1 < width && Joins(z * width + x1 + 1, of, level))
					{
						x1++;
					}
					int z1 = z;
					while (z1 + 1 < depth)
					{
						bool same = true;
						for (int k = x; k <= x1 && same; k++)
						{
							same = Joins((z1 + 1) * width + k, of, level);
						}
						if (!same)
						{
							break;
						}
						z1++;
					}
					float low = float.PositiveInfinity, lowest = float.PositiveInfinity;
					for (int r = z; r <= z1; r++)
					{
						for (int k = x; k <= x1; k++)
						{
							int i = r * width + k;
							used[i] = true;
							low = Mathf.Min(low, bed[i]);
							lowest = Mathf.Min(lowest, surface[i]);
						}
					}
					// From under the bed to under the surface: every bed in the box is deeper than WadeMetres, so it is inside.
					float bottom = low - 2f, top = lowest - BoxTopUnderSurfaceMetres;
					var centre = new Vector3(x0 + (x + x1 + 1) * 0.5f * cell, (bottom + top) * 0.5f, z0 + (z + z1 + 1) * 0.5f * cell);
					var size = new Vector3((x1 - x + 1) * cell, top - bottom, (z1 - z + 1) * cell);
					into.Add(new NavMeshBuildSource
					{
						shape = NavMeshBuildSourceShape.ModifierBox,
						transform = Matrix4x4.Translate(centre),
						size = size,
						area = of == 2 ? lavaArea : deepArea,
					});
					boxes++;
				}
			}
			return boxes;
		}

		/// <summary>The <see cref="LavaArea"/> NavMesh area, or Not Walkable when the project has none.</summary>
		private static int LavaAreaOrNotWalkable()
		{
			int area = NavMesh.GetAreaFromName(LavaArea);
			return area >= 0 ? area : NavMesh.GetAreaFromName("Not Walkable");
		}

		/// <summary>
		/// Marks the ground under a hydrology's lava lakes and rivers (<see cref="FishMMO.Shared.Biomes.SceneHydrology.Lake.Lava"/>)
		/// as <paramref name="area"/>: boxes from <see cref="CaveLavaWater.MaxBedDepth"/> and a metre under each surface up to
		/// <see cref="BoxTopUnderSurfaceMetres"/> under it, so the bed is inside and a bench or a bridge over the lava is not. A
		/// lake's are its mask's rows, run-merged; a river's one per segment, turned along it and tilted down its slope, so a
		/// falling run's bed stays inside. Returns how many boxes.
		/// </summary>
		/// <remarks>
		/// Not the terrain grid <see cref="WaterModifiers"/> reads: a lava tube's lava runs tens of metres under the hillside, and
		/// the grid knows only the ground over it. Non-fire-immune NPCs have the area masked out (AIController.Swimming).
		/// </remarks>
		public static int LavaModifiers(IReadOnlyList<FishMMO.Shared.Biomes.SceneHydrology.Lake> lakes, IReadOnlyList<FishMMO.Shared.Biomes.SceneHydrology.River> rivers,
			int area, List<NavMeshBuildSource> into)
		{
			if (lakes == null || rivers == null || area < 0)
			{
				return 0;
			}
			float under = CaveLavaWater.MaxBedDepth + 1f, top = BoxTopUnderSurfaceMetres;
			float height = under - top;
			int boxes = 0;
			foreach (FishMMO.Shared.Biomes.SceneHydrology.Lake lake in lakes)
			{
				if (lake == null || !lake.Lava || lake.Mask == null || lake.MaskCell <= 0f)
				{
					continue;
				}
				float cell = lake.MaskCell;
				for (int z = 0; z < lake.MaskHeight; z++)
				{
					int x = 0;
					while (x < lake.MaskWidth)
					{
						float cx = lake.MaskOrigin.x + (x + 0.5f) * cell, cz = lake.MaskOrigin.y + (z + 0.5f) * cell;
						if (!lake.Covers(cx, cz))
						{
							x++;
							continue;
						}
						int x1 = x;
						while (x1 + 1 < lake.MaskWidth && lake.Covers(lake.MaskOrigin.x + (x1 + 1.5f) * cell, cz))
						{
							x1++;
						}
						var centre = new Vector3(lake.MaskOrigin.x + (x + x1 + 1) * 0.5f * cell, lake.Level - top - 0.5f * height, lake.MaskOrigin.y + (z + 0.5f) * cell);
						into.Add(new NavMeshBuildSource
						{
							shape = NavMeshBuildSourceShape.ModifierBox,
							transform = Matrix4x4.Translate(centre),
							// Half a cell more round it: the mask's cells are its centres', and the lava's edge lies between.
							size = new Vector3((x1 - x + 1) * cell + cell, height, cell + cell),
							area = area,
						});
						boxes++;
						x = x1 + 1;
					}
				}
			}
			foreach (FishMMO.Shared.Biomes.SceneHydrology.River river in rivers)
			{
				if (river == null || !river.Lava || !river.Perennial || river.Points == null)
				{
					continue;
				}
				for (int i = 0; i + 1 < river.Points.Length; i++)
				{
					Vector3 a = river.Points[i], b = river.Points[i + 1];
					Vector3 along = b - a;
					float run = new Vector2(along.x, along.z).magnitude;
					float width = Mathf.Max(river.Width != null && i < river.Width.Length ? river.Width[i] : 4f,
						river.Width != null && i + 1 < river.Width.Length ? river.Width[i + 1] : 4f);
					if (run < 0.05f)
					{
						continue;
					}
					// Along the segment and down its slope: the box's top runs parallel to the falling surface.
					Quaternion turn = Quaternion.LookRotation(along / along.magnitude, Vector3.up);
					Vector3 up = turn * Vector3.up;
					Vector3 centre = (a + b) * 0.5f - up * (top + 0.5f * height);
					into.Add(new NavMeshBuildSource
					{
						shape = NavMeshBuildSourceShape.ModifierBox,
						transform = Matrix4x4.TRS(centre, turn, Vector3.one),
						// Past each end by half a width, so the boxes of a bending river overlap at its points.
						size = new Vector3(width + 1f, height, along.magnitude + width),
						area = area,
					});
					boxes++;
				}
			}
			return boxes;
		}

		/// <summary>The scene's NavMesh surface, made at its root (physics colliders, height mesh, the default agent) when it has none.</summary>
		/// <summary>
		/// Takes the terrain heightmap references out of a NavMesh that has a height mesh. Height and path queries answer
		/// from the height mesh (measured on Moron 2: identical heights at every sampled point and identical paths without
		/// them), and the references were the only thing that put each scene's original, unstripped terrain into the
		/// server build and memory. A NavMesh without a height mesh keeps them.
		/// </summary>
		/// <param name="data">The baked NavMesh.</param>
		/// <param name="notes">Where to say what happened; may be null.</param>
		/// <returns>True when references were removed.</returns>
		public static bool DropTerrainHeightmaps(NavMeshData data, List<string> notes = null)
		{
			if (data == null)
			{
				return false;
			}
			var serialized = new SerializedObject(data);
			SerializedProperty heightmaps = serialized.FindProperty("m_Heightmaps");
			SerializedProperty heightMeshes = serialized.FindProperty("m_HeightMeshes");
			if (heightmaps == null || heightmaps.arraySize == 0)
			{
				return false;
			}
			if (heightMeshes == null || heightMeshes.arraySize == 0)
			{
				notes?.Add($"NavMesh '{data.name}' has no height mesh, so it keeps its {heightmaps.arraySize} terrain heightmap reference(s).");
				return false;
			}
			int dropped = heightmaps.arraySize;
			heightmaps.arraySize = 0;
			serialized.ApplyModifiedPropertiesWithoutUndo();
			EditorUtility.SetDirty(data);
			notes?.Add($"NavMesh '{data.name}': dropped {dropped} terrain heightmap reference(s); its height mesh answers height queries.");
			return true;
		}

		/// <summary>
		/// Brings every NavMesh the server catalogue names up to date: each entry re-recorded through
		/// <see cref="FishMMO.Server.Implementation.World.SceneServer.Navigation.SceneNavMeshCatalogue.Entry.Data"/> (so a
		/// sub-asset is referenced by name), registered for on-demand loading, and its terrain heightmaps dropped.
		/// <c>-executeMethod FishMMO.Shared.WorldDesign.SceneNavMeshBaker.RefreshCatalogueNavMeshes</c>.
		/// </summary>
		public static void RefreshCatalogueNavMeshes()
		{
			var notes = new List<string>();
			int code = 1;
			try
			{
				const string catalogueFilter = "t:" + nameof(FishMMO.Server.Implementation.World.SceneServer.Navigation.SceneNavMeshCatalogue);
				foreach (string catalogueGuid in AssetDatabase.FindAssets(catalogueFilter))
				{
					string cataloguePath = AssetDatabase.GUIDToAssetPath(catalogueGuid);
					var catalogue = AssetDatabase.LoadAssetAtPath<FishMMO.Server.Implementation.World.SceneServer.Navigation.SceneNavMeshCatalogue>(cataloguePath);
					if (catalogue == null)
					{
						continue;
					}
					foreach (var entry in catalogue.Entries)
					{
						string guid = entry?.DataReference?.AssetGUID;
						string path = string.IsNullOrEmpty(guid) ? null : AssetDatabase.GUIDToAssetPath(guid);
						NavMeshData data = null;
						if (!string.IsNullOrEmpty(path))
						{
							foreach (Object candidate in AssetDatabase.LoadAllAssetsAtPath(path))
							{
								data ??= candidate as NavMeshData;
							}
						}
						if (data == null)
						{
							notes.Add($"'{entry?.SceneName}': no NavMesh at '{path}'.");
							continue;
						}
						entry.Data = data;
						DropTerrainHeightmaps(data, notes);
						FishMMO.Shared.ServerAddressables.Register(path, preload: false);
						notes.Add($"'{entry.SceneName}': {path} referenced as '{entry.DataReference.SubObjectName}'.");
					}
					catalogue.Invalidate();
					EditorUtility.SetDirty(catalogue);
				}
				AssetDatabase.SaveAssets();
				code = 0;
			}
			catch (Exception ex)
			{
				notes.Add("ERROR " + ex);
			}
			foreach (string note in notes)
			{
				Debug.Log("[SceneNavMeshBaker] " + note);
			}
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(code);
			}
		}

		public static NavMeshSurface EnsureSurface(Scene scene)
		{
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == ObjectName && root.TryGetComponent(out NavMeshSurface found))
				{
					return found;
				}
			}
			var go = new GameObject(ObjectName);
			SceneManager.MoveGameObjectToScene(go, scene);
			NavMeshSurface surface = go.AddComponent<NavMeshSurface>();
			surface.agentTypeID = 0;
			surface.collectObjects = CollectObjects.All;
			surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
			surface.buildHeightMesh = true;
			surface.overrideVoxelSize = true;
			surface.voxelSize = VoxelMetres;
			return surface;
		}
	}
}
#endif
