#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Shapes that pieces of several forms have to agree on, wherever they are from.</summary>
	internal static class KitShapes
	{
		/// <summary>Straight pieces an arch is made of, in every kit: a wall's face and the reveal behind it run along the same ones.</summary>
		public const int ArchSides = 8;

		/// <summary>A corner of an opening's arch, from its left springing (0) to its right one.</summary>
		public static Vector2 Arch(int i, float half, float spring, float rise)
		{
			float a = Mathf.PI * i / ArchSides;
			return new Vector2(i == 0 ? -half : i == ArchSides ? half : -half * Mathf.Cos(a), i == 0 || i == ArchSides ? spring : spring + rise * Mathf.Sin(a));
		}

		/// <summary>Points round a hole in a floor, the first at +X, every 15 degrees: the corners of the cell are among them.</summary>
		public const int HoleSides = 24;

		private static readonly float[] HoleRadii =
		{
			1.68f, 1.74f, 1.9f, 1.96f, 1.82f, 1.7f, 1.66f, 1.78f, 1.98f, 2.06f, 1.88f, 1.72f,
			1.64f, 1.69f, 1.86f, 2.02f, 1.94f, 1.76f, 1.67f, 1.73f, 1.8f, 1.99f, 1.84f, 1.65f,
		};

		/// <summary>A corner of the hole every kit breaks in a floor: the floor over it and the ceiling under it meet on it.</summary>
		public static Vector2 Hole(int i)
		{
			i = (i % HoleSides + HoleSides) % HoleSides;
			float a = i * Mathf.PI * 2f / HoleSides, r = HoleRadii[i];
			return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
		}

		/// <summary>The point of the cell's edge in the same direction.</summary>
		public static Vector2 Rim(int i)
		{
			i = (i % HoleSides + HoleSides) % HoleSides;
			float a = i * Mathf.PI * 2f / HoleSides, c = Mathf.Cos(a), s = Mathf.Sin(a);
			float r = DungeonPlan.CellSize * 0.5f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s));
			return new Vector2(Snap(c * r), Snap(s * r));
		}

		private static float Snap(float v) => Mathf.Abs(Mathf.Abs(v) - DungeonPlan.CellSize * 0.5f) < 1e-3f ? Mathf.Sign(v) * DungeonPlan.CellSize * 0.5f : v;

		/// <summary>The solid ring of a broken floor: its top, and the sides of the hole.</summary>
		public static void HoleSolid(Mason m, float top, float bottom, bool ceiling)
		{
			for (int i = 0; i < HoleSides; i++)
			{
				Vector2 a = Hole(i), b = Hole(i + 1), c = Rim(i + 1), d = Rim(i);
				float y = ceiling ? bottom : top;
				m.SolidFace(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(c.x, y, c.y), new Vector3(d.x, y, d.y), ceiling ? Vector3.down : Vector3.up);
				if (!ceiling)
				{
					m.SolidFace(new Vector3(a.x, top, a.y), new Vector3(b.x, top, b.y), new Vector3(b.x, bottom, b.y), new Vector3(a.x, bottom, a.y), new Vector3(-a.x - b.x, 0f, -a.y - b.y));
				}
			}
		}
	}
}
#endif
