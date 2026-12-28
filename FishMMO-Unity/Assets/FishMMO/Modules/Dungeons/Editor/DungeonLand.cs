#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The land seen through a dungeon's broken walls: cut by the project's own scene generator where the dungeon is on its
	/// planet, so it has that place's biomes, plants, water, sky and horizon, on ground shaped by
	/// <see cref="DungeonLandShape"/>.
	/// </summary>
	/// <remarks>
	/// The land is scenery. Nobody walks on it: it has no colliders and no NavMesh, and all of it is
	/// <see cref="ClientOnlyObject"/>, so a server never loads it. What a person lays round a dungeon by hand goes under the
	/// scene's <see cref="YoursName"/> object, which every bake keeps.
	/// </remarks>
	public static class DungeonLand
	{
		/// <summary>The scene root whatever a person lays by hand goes under: kept, as it stands, by every bake.</summary>
		public const string YoursName = "Exterior (yours)";
		/// <summary>The scene root <see cref="DungeonDesign.ExteriorPrefabs"/> are laid under: laid again by every bake.</summary>
		public const string PrefabsName = "Exterior (prefabs)";
		/// <summary>The side of the land's terrain round a dungeon of the usual size, km: past it the horizon's meshes go on.</summary>
		public const float SizeKm = 1f;
		/// <summary>How far the terrain goes on past a dungeon at least, metres.</summary>
		private const float RoundMetres = 300f;

		/// <summary>How far in front of a view nothing stands up into it, metres. Farther off a tree only frames it.</summary>
		private const float ClearAhead = 140f;

		/// <summary>Whether the generator lays this kind of land.</summary>
		public static bool IsCut(DungeonExterior exterior) => exterior == DungeonExterior.Planet || exterior == DungeonExterior.Canyon
			|| exterior == DungeonExterior.Peaks || exterior == DungeonExterior.Valley;

		/// <summary>
		/// The generator's request for the ground at a design's place, unshaped. <paramref name="design"/> needs its body and its
		/// coordinates.
		/// </summary>
		public static SceneGenerationRequest Ground(DungeonDesign design)
		{
			WorldAtlasScene host = string.IsNullOrEmpty(design.HostScene) ? null : WorldAtlasScene.Find(design.HostScene);
			WorldAtlas atlas = WorldEditorAssets.FindFirst<WorldAtlas>();
			return new SceneGenerationRequest
			{
				SceneName = design.SceneName,
				Body = design.Body,
				// The surface's: a view looks at open country under the sky, whatever layer the dungeon is filed in.
				Layer = atlas != null ? atlas.SurfaceLayerOf(design.Body) : null,
				Latitude = design.Latitude,
				Longitude = design.Longitude,
				HeadingDegrees = design.HeadingDegrees,
				SizeKm = new Vector2(SizeKm, SizeKm),
				// The radius the host was cut at, so its hills are these hills.
				RadiusKm = host != null ? host.CutRadiusKm : 0f,
			};
		}

		/// <summary>The side of the terrain round a placed dungeon, km: quarters, so that small changes to a design keep it.</summary>
		public static float SideKm(DungeonOutlook outlook)
		{
			Vector3 size = outlook.Bounds.size;
			return Mathf.Max(SizeKm, Mathf.Ceil((Mathf.Max(size.x, size.z) + 2f * RoundMetres) / 250f) * 0.25f);
		}

		/// <summary>
		/// Where the dungeon stands in its scene: its middle at (0, 0), its start floor where the land wants it, and as large
		/// as those who walk it need it (<see cref="DungeonScale.Of"/>).
		/// </summary>
		public static DungeonOutlook Place(DungeonDesign design, DungeonPlan plan)
		{
			float scale = DungeonScale.Of(plan.Settings);
			DungeonGateShape shape = DungeonWayIn.ShapeOf(design);
			if (!IsCut(design.Exterior) || design.Body == null)
			{
				return new DungeonOutlook(plan, DungeonOutlook.CentredOrigin(plan, 0f, scale), scale, shape);
			}
			var ground = new SceneAltitude(Ground(design));
			return new DungeonOutlook(plan, DungeonOutlook.CentredOrigin(plan, DungeonLandShape.StartHeight(plan, design.Exterior, ground.At, scale), scale), scale, shape);
		}

		/// <summary>The same land for the same design, another for another.</summary>
		public static uint SeedOf(DungeonDesign design) => unchecked((uint)(design.Seed * 2654435761L) ^ (uint)(design.Seed >> 32) ^ 0x5EA51DEu);

		/// <summary>The request that cuts a design's land, shaped round the dungeon. <paramref name="furnish"/> builds the rest of the scene before it is saved.</summary>
		public static SceneGenerationRequest Request(DungeonDesign design, DungeonOutlook outlook, DungeonLandShape shape, bool replace,
			Action<Scene, SceneGenerationResult> furnish)
		{
			SceneGenerationRequest request = Ground(design);
			request.SizeKm = Vector2.one * SideKm(outlook);
			request.SceneryOnly = true;
			request.ReplaceExisting = replace;
			request.Reshape = shape.GroundAt;
			request.Ceiling = shape.LimitAt;
			// The planet's rivers run on the planet's ground; a canyon that is not on the globe has its own.
			request.Rivers = design.Exterior == DungeonExterior.Planet;
			request.KeepClear.AddRange(KeepClear(outlook));
			request.Furnish = furnish;
			return request;
		}

		/// <summary>
		/// The ground of a scene's terrains round the dungeon, world metres, as a grid read once: any thread may ask it. Between
		/// two samples it is the lower one, so nothing counts as buried that is not. Null when the scene has none.
		/// </summary>
		public static Func<float, float, float> GroundIn(Scene scene, DungeonOutlook outlook)
		{
			var terrains = new List<Terrain>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				terrains.AddRange(root.GetComponentsInChildren<Terrain>(true));
			}
			terrains.RemoveAll(t => t.terrainData == null);
			if (terrains.Count == 0)
			{
				return null;
			}
			const float step = 2.5f;
			float margin = 30f * outlook.Scale;
			Bounds area = outlook.Bounds;
			float left = area.min.x - margin, back = area.min.z - margin;
			int wide = Mathf.CeilToInt((area.size.x + 2f * margin) / step) + 1, deep = Mathf.CeilToInt((area.size.z + 2f * margin) / step) + 1;
			var heights = new float[wide * deep];
			for (int z = 0; z < deep; z++)
			{
				for (int x = 0; x < wide; x++)
				{
					var at = new Vector3(left + x * step, 0f, back + z * step);
					float height = float.NegativeInfinity;
					foreach (Terrain terrain in terrains)
					{
						Vector3 from = terrain.transform.position, size = terrain.terrainData.size;
						if (at.x >= from.x && at.z >= from.z && at.x <= from.x + size.x && at.z <= from.z + size.z)
						{
							height = Mathf.Max(height, from.y + terrain.SampleHeight(at));
						}
					}
					heights[z * wide + x] = height;
				}
			}
			return (x, z) =>
			{
				int gx = Mathf.FloorToInt((x - left) / step), gz = Mathf.FloorToInt((z - back) / step);
				if (gx < 0 || gz < 0 || gx >= wide - 1 || gz >= deep - 1)
				{
					return float.NegativeInfinity;
				}
				int i = gz * wide + gx;
				return Mathf.Min(Mathf.Min(heights[i], heights[i + 1]), Mathf.Min(heights[i + wide], heights[i + wide + 1]));
			};
		}

		/// <summary>Where nothing is planted: under and against the dungeon's rock, and right in front of each view.</summary>
		public static List<PointOfInterestKeepOut> KeepClear(DungeonOutlook outlook)
		{
			var discs = new List<PointOfInterestKeepOut>();
			DungeonPlan plan = outlook.Plan;
			for (int z = 0; z < plan.SizeZ; z++)
			{
				for (int x = 0; x < plan.SizeX; x++)
				{
					for (int y = 0; y < plan.SizeY; y++)
					{
						var c = new Cell(x, y, z);
						if (plan[c].Use != CellUse.Empty)
						{
							Vector3 at = outlook.World(c);
							discs.Add(new PointOfInterestKeepOut { Id = -1, X = at.x, Z = at.z, Radius = outlook.CellMetres + DungeonOutlook.ShellMetres * outlook.Scale });
							break;
						}
					}
				}
			}
			foreach (DungeonVista vista in plan.Vistas)
			{
				ViewOf(outlook, vista, out Vector3 at, out Vector3 outward, out float half);
				foreach (float ahead in new[] { 8f, 18f, 32f })
				{
					Vector3 middle = at + outward * ahead;
					discs.Add(new PointOfInterestKeepOut { Id = -1, X = middle.x, Z = middle.z, Radius = half + 3f + ahead * 0.35f });
				}
			}
			if (outlook.Gate != null)
			{
				// Its front and its forecourt; past them trees belong in the picture.
				float half = outlook.GateShape.Half, front = outlook.GateShape.Threshold + outlook.GateShape.Front;
				for (float ahead = 0f; ahead <= front; ahead += half)
				{
					Vector3 middle = outlook.World(outlook.Gate.Value.Sill + Sides.Out(outlook.Gate.Value.Side) * ahead);
					discs.Add(new PointOfInterestKeepOut { Id = -1, X = middle.x, Z = middle.z, Radius = (half + 2f) * outlook.Scale });
				}
			}
			return discs;
		}

		/// <summary>A view as a place on its wall: the middle of its sill, which way it looks and half its width.</summary>
		public static void ViewOf(DungeonOutlook outlook, DungeonVista vista, out Vector3 at, out Vector3 outward, out float half)
		{
			outward = Sides.Out(vista.Side);
			at = (outlook.World(vista.Cells[0]) + outlook.World(vista.Cells[vista.Cells.Count - 1])) * 0.5f + outward * (outlook.CellMetres * 0.5f);
			half = vista.Cells.Count * outlook.CellMetres * 0.5f;
		}

		/// <summary>
		/// Makes a cut land scenery: everything in the scene so far is marked client-only and loses its colliders, and what
		/// stands in the dungeon's rock or in a view is taken out.
		/// </summary>
		/// <param name="keep">Scene roots that are not land.</param>
		public static void Settle(Scene scene, DungeonOutlook outlook, DungeonLandShape shape, ICollection<GameObject> keep, List<string> notes)
		{
			int cleared = 0, props = 0;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (keep.Contains(root))
				{
					continue;
				}
				if (root.TryGetComponent(out ScenePropColliders _) || root.GetComponentInChildren<ScenePointOfInterestSettings>(true) != null)
				{
					// Props' collision, and the empty list of sites.
					UnityEngine.Object.DestroyImmediate(root);
					continue;
				}
				foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
				{
					UnityEngine.Object.DestroyImmediate(collider);
				}
				if (root.GetComponent<ClientOnlyObject>() == null)
				{
					root.AddComponent<ClientOnlyObject>();
				}
				foreach (SceneProps set in root.GetComponentsInChildren<SceneProps>(true))
				{
					foreach (ScenePropSet drawn in set.Sets)
					{
						if (drawn != null)
						{
							props += drawn.Props.Length;
							cleared += Clear(drawn, outlook, shape);
						}
					}
				}
			}
			notes?.Add($"Land: {props:N0} tree(s) and rock(s), {cleared:N0} taken out of the dungeon's rock and its views.");
		}

		/// <summary>Takes out of a set whatever stands in the rock or up into a view. Returns how many.</summary>
		private static int Clear(ScenePropSet set, DungeonOutlook outlook, DungeonLandShape shape)
		{
			var sizes = new Bounds[set.Prototypes.Length];
			for (int i = 0; i < sizes.Length; i++)
			{
				sizes[i] = SizeOf(set.Prototypes[i].Prefab);
			}
			var kept = new List<ScenePropSet.Prop>(set.Props.Length);
			foreach (ScenePropSet.Prop prop in set.Props)
			{
				Bounds size = prop.Prototype >= 0 && prop.Prototype < sizes.Length ? sizes[prop.Prototype] : default;
				float reach = Mathf.Max(size.extents.x, size.extents.z) * Mathf.Max(prop.Scale.x, prop.Scale.z);
				float tall = Mathf.Max(size.max.y, Mathf.Max(size.extents.x, size.extents.z)) * prop.Scale.y;
				if (!InTheWay(outlook, shape, prop.Position, reach, prop.Position.y + tall))
				{
					kept.Add(prop);
				}
			}
			int removed = set.Props.Length - kept.Count;
			if (removed > 0)
			{
				set.Props = kept.ToArray();
				EditorUtility.SetDirty(set);
			}
			return removed;
		}

		/// <summary>Whether something <paramref name="reach"/> metres wide each way, its top at <paramref name="top"/>, stands in the dungeon's rock or blocks a view.</summary>
		public static bool InTheWay(DungeonOutlook outlook, DungeonLandShape shape, Vector3 at, float reach, float top)
		{
			if (shape.DistanceAt(at.x, at.z) < DungeonOutlook.ShellMetres * outlook.Scale + reach * 0.7f)
			{
				return true;
			}
			foreach (DungeonVista vista in outlook.Plan.Vistas)
			{
				ViewOf(outlook, vista, out Vector3 sill, out Vector3 outward, out float half);
				Vector3 to = at - sill;
				float ahead = Vector3.Dot(to, outward);
				if (ahead < 0f || ahead > ClearAhead)
				{
					continue;
				}
				float across = Mathf.Abs(to.x * outward.z - to.z * outward.x);
				if (across - reach < half + ahead * 0.8f && top > sill.y - 2f + ahead * 0.04f)
				{
					return true;
				}
			}
			if (outlook.Gate != null)
			{
				// On the ground of the way in, or right in front of it.
				Vector3 grid = outlook.Grid(at);
				Vector2 local = outlook.Gate.Value.Local(grid.x, grid.z);
				float front = outlook.GateShape.Threshold + outlook.GateShape.Front, wide = reach / outlook.Scale;
				return local.x > 0f && (local.x - wide < front && Mathf.Abs(local.y) - wide < outlook.GateShape.Half || local.x < front + 12f && Mathf.Abs(local.y) - wide < DungeonGate.WayHalf + 1f);
			}
			return false;
		}

		/// <summary>A prefab's drawn box in its own space.</summary>
		private static Bounds SizeOf(GameObject prefab)
		{
			var box = new Bounds();
			bool any = false;
			if (prefab == null)
			{
				return box;
			}
			foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
			{
				if (filter.sharedMesh == null)
				{
					continue;
				}
				Matrix4x4 to = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
				Bounds mesh = filter.sharedMesh.bounds;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 p = to.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents,
						new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
					if (any)
					{
						box.Encapsulate(p);
					}
					else
					{
						box = new Bounds(p, Vector3.zero);
						any = true;
					}
				}
			}
			return box;
		}

		// ── A person's own land ──────────────────────────────────────

		/// <summary>The middle of the start room's floor, world space: what a design's own prefabs are measured from.</summary>
		public static Vector3 StartFloor(DungeonOutlook outlook)
		{
			Vector3 cells = outlook.Plan.Spaces[outlook.Plan.StartSpace].CentreCells;
			return outlook.World(new Vector3(cells.x * DungeonPlan.CellSize, cells.y * DungeonPlan.StoreyHeight, cells.z * DungeonPlan.CellSize));
		}

		/// <summary>
		/// Lays a design's own terrains and meshes round the dungeon, each where its prefab's position puts it from the start
		/// room's floor. Null when it has none.
		/// </summary>
		public static GameObject LayPrefabs(Scene scene, DungeonDesign design, DungeonOutlook outlook, List<string> notes)
		{
			if (design.ExteriorPrefabs == null || !design.ExteriorPrefabs.Exists(p => p != null))
			{
				return null;
			}
			var root = new GameObject(PrefabsName);
			SceneManager.MoveGameObjectToScene(root, scene);
			root.AddComponent<ClientOnlyObject>();
			root.transform.position = StartFloor(outlook);
			int laid = 0;
			foreach (GameObject prefab in design.ExteriorPrefabs)
			{
				if (prefab == null)
				{
					continue;
				}
				var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
				if (placed == null)
				{
					placed = UnityEngine.Object.Instantiate(prefab, root.transform);
				}
				placed.transform.localPosition = prefab.transform.localPosition;
				placed.transform.localRotation = prefab.transform.localRotation;
				laid++;
			}
			notes?.Add($"Land: {laid} of the design's own piece(s) laid round the dungeon.");
			return root;
		}

		/// <summary>The scene's <see cref="YoursName"/> object, or null.</summary>
		public static GameObject FindYours(Scene scene)
		{
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == YoursName)
				{
					return root;
				}
			}
			return null;
		}

		/// <summary>The scene's <see cref="YoursName"/> object, made empty when it has none.</summary>
		public static GameObject EnsureYours(Scene scene)
		{
			GameObject yours = FindYours(scene);
			if (yours == null)
			{
				yours = new GameObject(YoursName);
				SceneManager.MoveGameObjectToScene(yours, scene);
			}
			if (yours.GetComponent<ClientOnlyObject>() == null)
			{
				yours.AddComponent<ClientOnlyObject>();
			}
			return yours;
		}
	}
}
#endif
