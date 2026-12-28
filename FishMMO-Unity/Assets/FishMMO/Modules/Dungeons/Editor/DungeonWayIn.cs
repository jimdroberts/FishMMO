#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Modular;
using FishMMO.Shared.Structures;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The entrance as it is seen from inside: a dungeon with an entrance in the world and land outside has an arch in its
	/// start room that shows that land, and the design keeps which entrance it is.
	/// </summary>
	public static class DungeonWayIn
	{
		/// <summary>The scene's object with the entrance's outer face, for whoever looks out or in at a view.</summary>
		public const string FaceRootName = "Dungeon Way In";

		/// <summary>Whether a design's start room looks out through its entrance: it has one, and there is land to see.</summary>
		public static bool IsSeen(DungeonDesign design) => design != null && !string.IsNullOrEmpty(design.HostScene) && DungeonLand.IsCut(design.Exterior);

		/// <summary>
		/// Settles which entrance a design has, and opens its start room towards it. What a person chose stays; the rest is what
		/// its site turns into (<see cref="DungeonEntrancePick"/>), so the world outside, cut before or after, has the same one.
		/// </summary>
		/// <returns>Whether the plan shows it.</returns>
		public static bool Open(DungeonDesign design, DungeonPlan plan, List<string> notes)
		{
			if (string.IsNullOrEmpty(design.HostScene))
			{
				return false;
			}
			Settle(design, plan);
			if (!IsSeen(design))
			{
				return false;
			}
			if (DungeonGate.Open(plan, ShapeOf(design)))
			{
				return true;
			}
			notes?.Add("The start room has no outer wall with free ground in front of it, so its way out does not show the land outside. Another seed may.");
			return false;
		}

		/// <summary>Fills in which entrance a design with a host has, where nobody did.</summary>
		private static void Settle(DungeonDesign design, DungeonPlan plan)
		{
			if (design.EntranceSeed == 0UL)
			{
				design.EntranceSeed = DungeonEntrancePick.SeedOf(design.HostScene, design.HostSite);
				EditorUtility.SetDirty(design);
			}
			if (string.IsNullOrEmpty(design.EntranceFace) || EntranceFaces.Find(design.EntranceFace) == null)
			{
				design.EntranceFace = FaceOf(design, plan);
				EditorUtility.SetDirty(design);
			}
		}

		private const ulong SeedSalt = 0x57617920496EUL;
		private const int SeedsTried = 16;

		/// <summary>
		/// For a design just made for an entrance, whose number nobody chose: when its start room has no place to look out of,
		/// the first of a few other numbers that has one and starts in the same kit. The entrance itself stays the same, and the
		/// same entrance always leads to the same number.
		/// </summary>
		/// <returns>False when none of them has a place; the design then keeps the number it had.</returns>
		public static bool FindSeed(DungeonDesign design)
		{
			if (!IsSeen(design))
			{
				return true;
			}
			long first = design.Seed;
			DungeonPlan plan = DungeonPlaces.Plan(design);
			Settle(design, plan);
			DungeonGateShape shape = ShapeOf(design);
			string start = DungeonEntrancePick.StartKit(plan);
			for (int i = 1; i <= SeedsTried; i++)
			{
				if (DungeonEntrancePick.StartKit(plan) == start && DungeonGate.Find(plan, shape) != null)
				{
					EditorUtility.SetDirty(design);
					return true;
				}
				// Short enough to be read and typed.
				design.Seed = (long)(DungeonRandom.Mix(DungeonRandom.Mix(unchecked((ulong)first), SeedSalt), (ulong)i) >> 24);
				plan = DungeonPlaces.Plan(design);
			}
			design.Seed = first;
			return false;
		}

		/// <summary>
		/// The entrance nobody chose. That of its site where the dungeon starts in the kit the site's own would: that one is known
		/// to fit the ground there. Any other is the one its first kit and its number turn into.
		/// </summary>
		private static string FaceOf(DungeonDesign design, DungeonPlan plan)
		{
			string start = DungeonEntrancePick.StartKit(plan);
			BiomeTemplate biome = DungeonPlaces.BiomeOf(design);
			DungeonEntrancePick.Choice site = DungeonEntrancePick.For(biome != null ? biome.name : string.Empty, design.HostScene, design.HostSite);
			return site != null && !string.IsNullOrEmpty(site.Face) && site.StartKit == start && site.Seed == design.EntranceSeed
				? site.Face
				: DungeonEntrancePick.FaceFor(start, design.EntranceSeed);
		}

		/// <summary>
		/// Stands the entrance's outer face in front of the arch, where it is in the world outside. It is only to be looked at:
		/// nothing of it is solid, and a server leaves it out. Null when the plan has no such arch or the face cannot be made.
		/// </summary>
		public static GameObject StandFace(Scene scene, DungeonDesign design, DungeonOutlook outlook, string folder, List<string> wrote, List<string> notes)
		{
			if (outlook.Gate == null)
			{
				return null;
			}
			DungeonGate gate = outlook.Gate.Value;
			DungeonGateShape shape = outlook.GateShape;
			var root = new GameObject(FaceRootName);
			SceneManager.MoveGameObjectToScene(root, scene);
			root.transform.SetPositionAndRotation(outlook.World(gate.Sill + Sides.Out(gate.Side) * shape.Threshold + Vector3.up * shape.Ground), Quaternion.LookRotation(Sides.Out(gate.Side)));
			root.AddComponent<ClientOnlyObject>();
			string path = $"{folder}/{FaceRootName}.asset";
			bool there = AssetDatabase.LoadMainAssetAtPath(path) != null;
			if (!DungeonEntranceBuilder.StandFace(design, root.transform, path, notes))
			{
				Object.DestroyImmediate(root);
				return null;
			}
			if (!there)
			{
				wrote?.Add(path);
			}
			// Made anew wherever the scene is opened, as the rooms are.
			foreach (ModularBuilding face in root.GetComponentsInChildren<ModularBuilding>(true))
			{
				face.Lower();
			}
			return root;
		}

		/// <summary>The room a design's entrance takes, in the metres of the dungeon's grid.</summary>
		public static DungeonGateShape ShapeOf(DungeonDesign design)
		{
			EntranceFace face = string.IsNullOrEmpty(design.EntranceFace) ? null : EntranceFaces.Find(design.EntranceFace);
			return face == null ? DungeonGateShape.Usual : ShapeOf(face);
		}

		/// <summary>The same for a kind of entrance: its frame at the usual size, turned to be measured from the wall inside.</summary>
		public static DungeonGateShape ShapeOf(EntranceFace face)
		{
			EntranceFrame frame = face.Frame(1f);
			return new DungeonGateShape
			{
				Half = frame.Half,
				// The first stretch of the way in lies between it and the wall.
				Threshold = frame.Into + EntranceFaces.WayLong,
				Front = frame.Front,
				Ground = -frame.Floor,
				PitHalf = frame.PitHalf,
				PitFrom = frame.PitFrom,
				PitTo = frame.PitTo,
			};
		}
	}
}
#endif
