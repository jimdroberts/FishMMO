using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A sculpted mesh at one level of detail, as plain arrays. Metres from the grid's corner.</summary>
	public sealed class SculptMesh
	{
		public Vector3[] Positions;
		public Vector3[] Normals;
		/// <summary>Along the texture's U; w gives its V, as in every mesh of a kit.</summary>
		public Vector4[] Tangents;
		/// <summary>Metres along the surface, small numbers only: they are stored as halves.</summary>
		public Vector2[] Uv;
		/// <summary>How dark it is in its hollows, 0 to 255: multiplied into the surface's colour.</summary>
		public byte[] Shade;
		/// <summary>One list of corners for each surface, in the order of <see cref="SculptSkin.Surfaces"/>; empty where there is none.</summary>
		public int[][] Triangles;

		public int TriangleCount
		{
			get
			{
				int n = 0;
				foreach (int[] part in Triangles)
				{
					n += part.Length / 3;
				}
				return n;
			}
		}
	}

	/// <summary>The ground, walls and roof of one space in one kit, sculpted as one skin.</summary>
	public sealed class SculptSkin
	{
		/// <summary>What the lists of <see cref="SculptMesh.Triangles"/> are made of.</summary>
		public static readonly DungeonSurface[] Surfaces = { DungeonSurface.Floor, DungeonSurface.Wall, DungeonSurface.Ceiling, DungeonSurface.Water };
		/// <summary>The list of the water standing in hollows, and how many lists there are.</summary>
		public const int Water = 3, Lists = 4;

		public int Space, Kit;
		/// <summary>From near by, and from afar. None on a server.</summary>
		public SculptMesh Near, Far;
		/// <summary>What is walked on and stops a body: closed towards every room, open towards the rock.</summary>
		public Vector3[] SolidPositions;
		public int[] SolidTriangles;
		/// <summary>What went wrong, in plain words; empty when all is well.</summary>
		public readonly List<string> Faults = new List<string>();
	}
}
