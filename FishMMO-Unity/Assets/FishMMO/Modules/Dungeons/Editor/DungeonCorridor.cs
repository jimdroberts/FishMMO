#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The first few steps of a dungeon without the dungeon: a short corridor of a kit's own pieces, for the entrance out in the
	/// land to open into.
	/// </summary>
	/// <remarks>
	/// Its opening is an arch that stands at the origin, the foot of its middle at (0, 0, 0) and facing +z; the corridor runs
	/// back along -z, five metres a cell, and ends in a wall. In the plan's metres: stand it at the dungeon's scale.
	/// </remarks>
	public static class DungeonCorridor
	{
		public const int MostCells = 8;

		/// <summary>The pieces of a corridor. <see cref="ModularPiece.Kit"/> is 0.</summary>
		public static List<ModularPiece> Pieces(DungeonKit kit, int cells, ulong seed) => Place(kit, cells, seed).Pieces;

		/// <summary>
		/// A corridor as an asset not saved yet: save it where it belongs and stand it with a <see cref="ModularBuilding"/>,
		/// which builds what is solid and what is seen. It carries no plan, so it has no fires and no light of its own.
		/// </summary>
		public static DungeonLayout Layout(DungeonKit kit, int cells, ulong seed, float scale = 1f)
		{
			var layout = ScriptableObject.CreateInstance<DungeonLayout>();
			layout.name = "Corridor";
			layout.SetKits(new[] { kit });
			layout.Repeats = Mathf.RoundToInt(scale);
			layout.Pack(Pieces(kit, cells, seed));
			return layout;
		}

		private static DungeonBuild Place(DungeonKit kit, int cells, ulong seed)
		{
			if (kit == null)
			{
				throw new ArgumentNullException(nameof(kit));
			}
			if (cells < 1 || cells > MostCells)
			{
				throw new ArgumentOutOfRangeException(nameof(cells), $"A corridor is 1 to {MostCells} cells long.");
			}
			DungeonBuild build = DungeonPlacer.Corridor(cells, seed, kit.Forms.Count > 0 ? kit.Forms[0] : SpaceForm.Built, DungeonKit.Snapshot(new[] { kit }));
			var mouth = new Vector3(DungeonPlan.CellSize * 0.5f, 0f, cells * DungeonPlan.CellSize);
			for (int i = 0; i < build.Pieces.Count; i++)
			{
				ModularPiece piece = build.Pieces[i];
				piece.Position -= mouth;
				build.Pieces[i] = piece;
			}
			return build;
		}
	}
}
#endif
