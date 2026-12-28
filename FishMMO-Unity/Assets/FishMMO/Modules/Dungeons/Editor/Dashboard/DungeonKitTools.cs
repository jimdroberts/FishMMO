#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What the Dungeons page asks of the kit builder, the fit check and the hand-editing of a built dungeon, in one place: one
	/// line here joins each of them to the page. A tool that is null is not there yet; the page says so and leaves its button
	/// off.
	/// </summary>
	public sealed class DungeonKitTools
	{
		/// <summary>
		/// Makes the kits' assets from their recipes, or brings them up to date, and returns how many it wrote. A prefab somebody
		/// put in a slot (<see cref="IsMade"/> is false for it) stays where it is. It tells which kit it is at and how far it is
		/// (0 to 1), and stops when the answer is false; what a person should know goes in the list.
		/// </summary>
		public Func<IReadOnlyList<KitRecipe>, Func<string, float, bool>, List<string>, int> MakeKits;

		/// <summary>What does not fit about a prefab in a kit's slot, a plain sentence each; empty when it fits.</summary>
		public Func<DungeonKit, DungeonRole, GameObject, List<string>> Fit;

		/// <summary>Whether a prefab is one the kit builder made, and not somebody's own.</summary>
		public Func<GameObject, bool> IsMade;

		/// <summary>
		/// Turns a design's built dungeon into separate prefabs in its scene, to be moved and exchanged by hand. Returns why it
		/// could not, or null; what a person should know goes in the list.
		/// </summary>
		public Func<DungeonDesign, List<string>, string> Unpack;

		/// <summary>Reads the prefabs back into the small list the game loads, checks it, and takes them out of the scene.</summary>
		public Func<DungeonDesign, List<string>, string> Pack;

		/// <summary>Whether a design's dungeon stands unpacked in its scene.</summary>
		public Func<DungeonDesign, bool> IsUnpacked;

		/// <summary>Whether a design's dungeon was changed by hand since it was built, or stands unpacked to be: building it again loses that.</summary>
		public Func<DungeonDesign, bool> IsByHand;

		/// <summary>The kits whose pieces were never made on this machine, by name; empty when all are there.</summary>
		public Func<List<string>> Missing;

		/// <summary>The kinds of entrance that suit a dungeon that starts in a kit (its address): each one's id and what people call it.</summary>
		public Func<string, IReadOnlyList<(string type, string name)>> Faces;

		/// <summary>The kind of entrance a number turns into for the kit a dungeon starts in; null when none suits.</summary>
		public Func<string, ulong, string> Face;

		/// <summary>Stands a design's entrance up to be looked at, unsaved, its opening at the origin and facing +z; null when it cannot.</summary>
		public Func<DungeonDesign, GameObject> StandEntrance;

		/// <summary>Whether a prefab is somebody's own. Until the builder can say, whatever is not of this module is.</summary>
		public bool IsMine(GameObject prefab)
		{
			if (prefab == null)
			{
				return false;
			}
			return IsMade != null ? !IsMade(prefab) : !AssetDatabase.GetAssetPath(prefab).StartsWith("Assets/FishMMO/Modules/Dungeons/", StringComparison.Ordinal);
		}

		private static bool ChangedByHand(DungeonDesign design)
		{
			if (design == null || design.Body == null || string.IsNullOrEmpty(design.SceneName))
			{
				return false;
			}
			var layout = AssetDatabase.LoadAssetAtPath<DungeonLayout>($"{SceneGenerator.TerrainFolder(design.Body, design.SceneName)}/{DungeonAssembler.LayoutName}.asset");
			return layout != null && (layout.ByHand || layout.Unpacked);
		}

		/// <summary>The tools of this project.</summary>
		public static DungeonKitTools Project() => new DungeonKitTools
		{
			MakeKits = DungeonKitBuilder.Build,
			Fit = DungeonKitBuilder.Fit,
			IsMade = DungeonKitBuilder.IsMade,
			Missing = DungeonKitBuilder.Missing,
			Unpack = DungeonHandwork.Unpack,
			Pack = DungeonHandwork.Pack,
			IsUnpacked = DungeonHandwork.IsUnpacked,
			IsByHand = ChangedByHand,
			Faces = DungeonEntrancePick.Faces,
			Face = (kit, seed) => DungeonEntrancePick.FaceFor(kit, seed),
			StandEntrance = DungeonEntranceBuilder.Stand,
		};
	}
}
#endif
