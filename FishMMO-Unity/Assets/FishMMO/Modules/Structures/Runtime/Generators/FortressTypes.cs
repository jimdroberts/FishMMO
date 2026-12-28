using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Castles, keeps, gatehouses, barracks and what defends them.</summary>
	/// <remarks>Their outside faces +z. Curtain walls and towers of their own come from the Walls and Towers families.</remarks>
	internal static partial class FortressTypes
	{
		private const float High = StructureBuild.High, Plinth = StructureMeasures.Plinth, Out = TowersMasonry.Out;

		internal static void Add(List<StructureType> list)
		{
			Engines(list);
			Yards(list);
			Halls(list);
			Gates(list);
			Castles(list);
			Palaces(list);
			Strongholds(list);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		/// <summary>A roof on posts, open all round: its middle on the ground.</summary>
		/// <param name="wide">Cells of 2 m, as <paramref name="deep"/>.</param>
		/// <param name="eaves">The height of the posts.</param>
		private static void Shelter(StructureBuild b, Vector3 middle, int wide, int deep, float eaves = 2.7f, RoofForm form = RoofForm.Any, float pitch = 0f, float yaw = 0f)
		{
			using (b.At(middle, yaw))
			{
				var tall = V(1.15f, eaves / 2.62f, 1.15f);
				for (int x = 0; x <= wide; x++)
				{
					for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.DeckPost, x * 2f - wide, 0f, side * (deep - 0.15f), side > 0 ? 0f : 180f, Facing.Any, tall);
				}
				int storey = b.Storey;
				b.Storey = storey + 1;
				b.Roof(V(0f, eaves, 0f), wide, deep, form, pitch);
				b.Storey = storey;
			}
		}

		/// <summary>A fence of poles round a rectangle, with a gate or a gap in the middle of the front.</summary>
		private static void PoleRing(StructureBuild b, float x, float z, float gap)
		{
			b.Run(WallsPart.PoleFence, V(-x, 0f, z), V(-gap * 0.5f, 0f, z), 2f, Facing.Any, WallsPart.PolePost, WallsPart.PolePost);
			b.Run(WallsPart.PoleFence, V(gap * 0.5f, 0f, z), V(x, 0f, z), 2f, Facing.Any, WallsPart.PolePost, WallsPart.PolePost);
			b.Run(WallsPart.PoleFence, V(x, 0f, z), V(x, 0f, -z), 2f, Facing.Any, WallsPart.PolePost);
			b.Run(WallsPart.PoleFence, V(x, 0f, -z), V(-x, 0f, -z), 2f, Facing.Any, WallsPart.PolePost, WallsPart.PolePost);
			b.Run(WallsPart.PoleFence, V(-x, 0f, -z), V(-x, 0f, z), 2f, Facing.Any, WallsPart.PolePost);
		}
	}
}
