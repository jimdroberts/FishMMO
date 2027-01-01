#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Modular;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Builds a planned dungeon into a scene: its rooms as a short list of its kits' pieces, and the doors, hazards, spawners,
	/// the way in and the way out. Everything goes under one root, so building again replaces only that.
	/// </summary>
	/// <remarks>
	/// The root carries a <see cref="DungeonBuilding"/>: what is seen, lit and walked on is made from the list
	/// (<see cref="DungeonLayout"/>) whenever the scene is opened and never saved in it. It stands at the dungeon's scale, and all
	/// under it is placed in the plan's own metres. The rock outside is <see cref="DungeonOutside"/>'s.
	/// </remarks>
	public static class DungeonAssembler
	{
		/// <summary>The root everything built is under.</summary>
		public const string RootName = "Dungeon";
		/// <summary>What the names of the ways out start with.</summary>
		public const string WayOutName = "Way Out";
		public const string LayoutName = "Dungeon Layout";

		/// <summary>
		/// Builds the dungeon with its grid at <paramref name="outlook"/>'s place and scale. Its layout is written to
		/// <paramref name="folder"/> and listed in <paramref name="wrote"/>; what a person should know goes in
		/// <paramref name="notes"/>. Kits that are not made yet are made first.
		/// </summary>
		public static GameObject Assemble(Scene scene, DungeonDesign design, DungeonOutlook outlook, string folder, List<string> wrote, List<string> notes)
		{
			DungeonPlan plan = outlook.Plan;
			List<DungeonKit> kits = Kits(design, plan, notes);
			DungeonBuild build = DungeonPlacer.Place(plan, DungeonKit.Snapshot(kits));
			string refusal = Refusal(build, () => Plain(build, kits));
			if (refusal != null)
			{
				throw new InvalidOperationException(refusal);
			}
			int byHand = design.Hand.Apply(plan, build.Pieces, kits, pieces => DungeonHandwork.Walk(plan, pieces, kits), notes);
			string path = $"{folder}/{LayoutName}.asset";
			DungeonLayout layout = Write(path, build, kits, outlook.Scale, byHand > 0);
			if (wrote != null && !wrote.Contains(path))
			{
				wrote.Add(path);
			}
			if (design.SaveSkins)
			{
				int skins = DungeonSculptBaker.Bake(layout, wrote);
				notes?.Add(skins > 0 ? $"Saved the shapes of {skins} caves and open places with it." : "It has no caves or open country, so there were no shapes to save.");
			}
			else
			{
				DungeonSculptBaker.Forget(layout);
			}

			var root = new GameObject(RootName);
			root.SetActive(false);
			SceneManager.MoveGameObjectToScene(root, scene);
			root.transform.position = outlook.Origin;
			root.transform.localScale = Vector3.one * outlook.Scale;
			DungeonBuilding building = root.AddComponent<DungeonBuilding>();
			building.Design = layout;
			building.SolidLayer = SolidLayer;
			Edges(build, root.transform);
			new DungeonFixtures(root.transform, design, outlook, build, layout, folder, notes).Build();
			root.SetActive(true);
			// Whole and now: what is baked next stands on it.
			building.Refresh();
			return root;
		}

		/// <summary>The child that holds the unseen boxes across the broken outer walls.</summary>
		internal const string EdgesName = "Edges";

		internal static int SolidLayer => Mathf.Max(0, LayerMask.NameToLayer("Ground"));

		// ── Kits ─────────────────────────────────────────────────────

		/// <summary>The addresses of a dungeon's kits as its plan counts them: its mix, or its theme's kit.</summary>
		public static List<string> Addresses(DungeonDesign design, DungeonPlan plan)
		{
			DungeonMix mix = plan.Settings?.Mix;
			return mix != null && mix.Any ? mix.Names() : new List<string> { KitRecipe.AddressOf(DungeonThemes.Of(design).Name) };
		}

		/// <summary>A dungeon's kits, those that are not there yet made from their recipes.</summary>
		public static List<DungeonKit> Kits(DungeonDesign design, DungeonPlan plan, List<string> notes)
		{
			List<string> addresses = Addresses(design, plan);
			var unmade = new List<KitRecipe>();
			foreach (string address in addresses)
			{
				DungeonKit kit = DungeonKitLibrary.Kit(address);
				KitRecipe recipe = KitRecipes.Find(address);
				if (recipe != null && !unmade.Contains(recipe) && (kit == null || !DungeonKitBuilder.Whole(kit)))
				{
					unmade.Add(recipe);
				}
			}
			if (unmade.Count > 0)
			{
				DungeonKitBuilder.Build(unmade, null, notes);
			}
			var kits = new List<DungeonKit>();
			foreach (string address in addresses)
			{
				DungeonKit kit = DungeonKitLibrary.Kit(address);
				if (kit == null)
				{
					throw new InvalidOperationException($"{NoKit(address)} {(notes != null ? string.Join(" ", notes) : string.Empty)}");
				}
				kits.Add(kit);
			}
			return kits;
		}

		private static string NoKit(string address) => $"There is no kit '{address.Substring(address.LastIndexOf('/') + 1)}' in the project: choose another one for this dungeon.";

		// ── Whether to build it ──────────────────────────────────────

		/// <summary>
		/// Why a planned dungeon must not be built, in plain words, or null: a lock without its seal, a boss nobody comes to.
		/// Ask before anything is written: a kit that is not made yet is judged by its recipe.
		/// </summary>
		public static string Refusal(DungeonDesign design, DungeonPlan plan)
		{
			var kits = new List<DungeonKit>();
			var pieces = new List<KitPieces>();
			foreach (string address in Addresses(design, plan))
			{
				DungeonKit kit = DungeonKitLibrary.Kit(address);
				KitRecipe recipe = KitRecipes.Find(address);
				if (kit == null && recipe == null)
				{
					return NoKit(address);
				}
				if (kit != null && DungeonKitBuilder.Whole(kit))
				{
					kits.Add(kit);
				}
				if (recipe == null)
				{
					recipe = new KitRecipe { Id = kit.name, Form = kit.Forms.Count > 0 ? kit.Forms[0] : SpaceForm.Built, Fire = kit.Fire };
					recipe.Uses.AddRange(kit.Uses);
				}
				pieces.Add(KitShelf.Choose(recipe));
			}
			IDungeonPieceSet set = kits.Count == pieces.Count ? DungeonKit.Snapshot(kits) : (IDungeonPieceSet)new KitPieceSet(pieces, new DungeonPieces().Measure);
			DungeonBuild build = DungeonPlacer.Place(plan, set);
			return Refusal(build, () => set is KitPieceSet plain ? DungeonJoin.Of(build, plain, false) : Plain(build, kits));
		}

		private static string Refusal(DungeonBuild build, Func<DungeonMesh> solid)
		{
			List<string> problems = DungeonProof.Check(build);
			if (build.Plan.Settings != null && build.Plan.Settings.BossFits > 0f && DungeonProof.Boss(build, solid()) is string stuck)
			{
				problems.Add(stuck);
			}
			return problems.Count == 0 ? null : "This dungeon could not be finished by a player, so it is not built. " + string.Join(" ", problems);
		}

		// ── What is saved ────────────────────────────────────────────

		/// <summary>Writes a dungeon as the game loads it, over the one that was there: the scene goes on naming the same asset.</summary>
		public static DungeonLayout Write(string path, DungeonBuild build, IReadOnlyList<DungeonKit> kits, float scale, bool byHand = false)
		{
			var layout = AssetDatabase.LoadAssetAtPath<DungeonLayout>(path);
			if (layout == null)
			{
				layout = ScriptableObject.CreateInstance<DungeonLayout>();
				AssetDatabase.CreateAsset(layout, path);
			}
			Fill(layout, build, kits, scale);
			layout.ByHand = byHand;
			layout.Unpacked = false;
			EditorUtility.SetDirty(layout);
			AssetDatabase.SaveAssetIfDirty(layout);
			return layout;
		}

		public static void Fill(DungeonLayout layout, DungeonBuild build, IReadOnlyList<DungeonKit> kits, float scale)
		{
			layout.SetKits(kits);
			layout.PlanBytes = DungeonPlanCodec.Write(build.Plan);
			layout.Repeats = Mathf.RoundToInt(scale);
			layout.Pack(build.Pieces);
		}

		/// <summary>The unseen boxes across the broken outer walls.</summary>
		private static void Edges(DungeonBuild build, Transform root)
		{
			if (build.Barriers.Count == 0)
			{
				return;
			}
			var solid = new GameObject(EdgesName) { layer = SolidLayer };
			solid.transform.SetParent(root, false);
			foreach (DungeonBarrier barrier in build.Barriers)
			{
				BoxCollider box = solid.AddComponent<BoxCollider>();
				box.center = barrier.Centre;
				box.size = barrier.Size;
			}
		}

		/// <summary>
		/// A dungeon's solid parts as plain data, read from its kits' prefabs, whoever made them: for the checks that walk it.
		/// </summary>
		public static DungeonMesh Plain(DungeonBuild build, IReadOnlyList<DungeonKit> kits)
		{
			var read = new Dictionary<(GameObject, int), KitPiece>();
			DungeonMesh mesh = DungeonJoin.Of(build, piece =>
			{
				DungeonKit kit = kits[piece.Kit];
				GameObject prefab = kit.Prefab(piece.Slot, piece.Variant);
				if (prefab == null)
				{
					return null;
				}
				if (!read.TryGetValue((prefab, piece.Slot), out KitPiece shape))
				{
					read.Add((prefab, piece.Slot), shape = KitPrefabs.Read(prefab, (DungeonRole)piece.Slot, kit.Forms.Count > 0 ? kit.Forms[0] : SpaceForm.Built, kit.SurfaceOf, new List<string>()));
				}
				return shape;
			}, false);
			var looks = new List<SculptLook>();
			foreach (DungeonKit kit in kits)
			{
				looks.Add(kit.Sculpt);
			}
			DungeonSculpt.AddSolid(mesh, looks);
			return mesh;
		}

		// ── Shared with what else is built round a dungeon ───────────

		/// <summary>What a space is called in the hierarchy: its number, which is unique, and what it is for.</summary>
		public static string NameOf(DungeonPlan plan, int space)
		{
			DungeonSpace s = plan.Spaces[space];
			return s.IsRoom ? $"Room {space} {(string.IsNullOrEmpty(s.Label) ? s.Role.ToString() : s.Label)}" : $"Passage {space}";
		}

		internal static GameObject Drawn(string name, Transform parent, Mesh mesh, Material[] materials)
		{
			var host = new GameObject(name);
			host.transform.SetParent(parent, false);
			host.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = host.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = materials;
			renderer.lightProbeUsage = LightProbeUsage.Off;
			renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
			return host;
		}

		/// <summary>Adds a mesh to the asset at a path, making the asset with the first.</summary>
		internal static void Save(Mesh mesh, ref Object holder, string path, List<string> wrote)
		{
			if (holder == null)
			{
				AssetDatabase.CreateAsset(mesh, path);
				holder = mesh;
				if (wrote != null && !wrote.Contains(path))
				{
					wrote.Add(path);
				}
				return;
			}
			AssetDatabase.AddObjectToAsset(mesh, holder);
		}
	}
}
#endif
