using System;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// What is left of the hollow parts. The general breaker lays steps of masonry over everything it cuts, which would close a
	/// tower or a hall like a lid; these keep their walls as stumps, open to the sky.
	/// </summary>
	internal static partial class FantasyParts
	{
		/// <summary>A round wall fallen in on one side.</summary>
		/// <param name="gap">Half the way in towards +z, degrees; 0 for none.</param>
		private static void RingRuin(PieceBuilder b, float outer, float inner, float gap, float foot, float most, Surface stone, float least = 0.3f)
		{
			float worst = b.Random.Between(0f, 360f);
			b.Use(stone);
			for (int i = 0; i < 12; i++)
			{
				float from = 30f * i - 15f, to = from + 30f, middle = 30f * i;
				if (gap > 0f && i == 0) continue;
				if (gap > 15f && i == 1) from = gap;
				if (gap > 15f && i == 11) to = 360f - gap;
				StructureMath.SinCos(middle - worst, out _, out float near);
				float high = least + (most - least) * (0.5f - 0.5f * near) * b.Random.Between(0.7f, 1f);
				b.RingSlab(outer, inner, from, to, foot, high, 3, 0.05f);
				float half = (to - from) * 0.5f, r = (outer + inner) * 0.5f, at = (from + to) * 0.5f;
				b.Solid(Round(at, r, (foot + high) * 0.5f), V(2f * r * (float)Math.Tan(half * Math.PI / 180.0), high - foot, outer - inner), 0f, at);
				if (!b.Middling || !b.Random.Chance(0.6f)) continue;
				float size = b.Random.Between(0.18f, 0.4f);
				b.Boulder(Round(middle + b.Random.Between(-9f, 9f), outer + size * 0.8f, foot + size * 0.4f), V(size, size * 0.8f, size), 0.4f, 4);
			}
		}

		/// <summary>One stretch of a broken wall between two points of x, as blocks or as stakes.</summary>
		private static void Stump(PieceBuilder b, float x0, float x1, float z0, float z1, float high, bool stakes)
		{
			if (!stakes)
			{
				b.Worn(x0, -0.5f, z0, x1, high, z1, 0.05f, 0.05f);
				b.SolidBetween(x0, -0.5f, z0, x1, high, z1);
				return;
			}
			bool along = x1 - x0 < z1 - z0;
			float length = along ? z1 - z0 : x1 - x0;
			int count = Math.Max(1, (int)Math.Round(length / 0.42f));
			for (int i = 0; i < count; i++)
			{
				float t = (i + 0.5f) / count, tall = high * b.Random.Between(0.55f, 1.1f);
				Vector3 foot = along ? V((x0 + x1) * 0.5f, -0.5f, z0 + length * t) : V(x0 + length * t, -0.5f, (z0 + z1) * 0.5f);
				Vector3 top = foot + V(b.Random.Between(-0.12f, 0.12f), tall + 0.5f, b.Random.Between(-0.12f, 0.12f));
				b.Round(foot, top, 0.19f, 0.14f, 7);
				b.Round(top, top + V(0.02f, 0.22f, 0f), 0.14f, 0.02f, 5, false, false);
			}
			b.SolidBetween(x0, -0.5f, z0, x1, high * 0.8f, z1);
		}

		private static bool Staked(Facing make) => make == Facing.Timber || make == Facing.Board || make == Facing.Bone;

		private static void BayRuin(PieceBuilder b, Hall hall)
		{
			float inside = hall.Inner[0].x, near = At(hall.Inner, 1f), far = At(hall.Outer, 0.9f);
			b.Use(hall.Floor);
			b.Box(-inside - 0.05f, -0.5f, -1f, inside + 0.05f, 0f, 1f, 0f, -1, Faces.Bottom | Faces.Left | Faces.Right);
			b.SolidBetween(-inside - 0.1f, -0.5f, -1f, inside + 0.1f, 0f, 1f);
			b.Use(hall.Make == Facing.Bone ? Surface.Bone : hall.Outside);
			float left = b.Random.Between(0.6f, 2.7f), right = b.Random.Between(0.6f, 2.7f);
			for (int i = 0; i < 2; i++)
			{
				Stump(b, -far, -near, i - 1f, i, left * b.Random.Between(0.6f, 1.1f), Staked(hall.Make));
				Stump(b, near, far, i - 1f, i, right * b.Random.Between(0.6f, 1.1f), Staked(hall.Make));
			}
		}

		private static void EndRuin(PieceBuilder b, Hall hall, bool door)
		{
			float wide = At(hall.Gable, 0.9f), from = door ? hall.DoorHalf : 0f, z0 = door ? 0f : -hall.Thick, z1 = z0 + hall.Thick;
			if (door)
			{
				b.Use(hall.Floor);
				b.Box(-from - 0.3f, -0.5f, 0f, from + 0.3f, 0f, z1 + 0.02f, 0f, -1, Faces.Bottom);
				b.SolidBetween(-from, -0.5f, 0f, from, 0f, z1);
			}
			b.Use(hall.Make == Facing.Bone ? Surface.Bone : hall.Outside);
			for (int k = -1; k <= 1; k += 2)
			{
				float high = b.Random.Between(1.6f, 3.6f);
				const int parts = 3;
				for (int i = 0; i < parts; i++)
				{
					float a = from + (wide - from) * i / parts, c = from + (wide - from) * (i + 1) / parts;
					Stump(b, k > 0 ? a : -c, k > 0 ? c : -a, z0, z1, high, Staked(hall.Make));
					high *= b.Random.Between(0.5f, 0.95f);
				}
			}
		}

		/// <summary>The parapet of a crown whose roof is gone.</summary>
		private static void CrownRuin(PieceBuilder b, Surface stone)
		{
			b.Use(stone);
			for (int i = 0; i < 12; i++)
			{
				float high = b.Random.Between(0.25f, 1.05f);
				b.RingSlab(3.12f, 2.55f, 30f * i - 15f, 30f * i + 15f, -0.3f, high, 3, 0.04f);
				b.Solid(Round(30f * i, 2.8f, high * 0.5f - 0.1f), V(1.52f, high + 0.2f, 0.5f), 0f, 30f * i);
			}
		}
	}
}
