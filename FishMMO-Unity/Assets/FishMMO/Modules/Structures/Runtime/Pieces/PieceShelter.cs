using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The solid skin of a piece that is a roof. Rain and snow stop at what is solid, not at what is seen, and a roof is no
	/// box: without this every hall had snow on its floor, and whoever jumped on a house fell into it.
	/// </summary>
	/// <remarks>
	/// Taken from the plainest mesh of the piece, so nobody has to say it by hand. All of them are joined to one mesh for each
	/// part of a building when it stands.
	/// </remarks>
	public static class PieceShelter
	{
		/// <summary>Below this, what is seen is a wall's or a tent's business, and the piece's own boxes say what is solid.</summary>
		private const float Overhead = 1.9f;
		private const float Step = 0.25f, Least = 0.2f, Panel = 0.1f, Laid = 10f;

		/// <summary>The skin's corners and faces, or false for a piece that is no roof or whose boxes shelter all of it.</summary>
		public static bool Of(PieceModel model, List<Vector3> corners, List<int> triangles)
		{
			corners.Clear();
			triangles.Clear();
			float up = 0f, down = 0f;
			var numbers = new Dictionary<Vector3, int>();
			var soup = new TriangleSoup();
			var shape = new List<Vector3>(4);
			var low = new Vector3(1e9f, 1e9f, 1e9f);
			var high = new Vector3(-1e9f, -1e9f, -1e9f);
			model.Extent(out _, out Vector3 top);
			// One without a box that ends below a head is laid on top of others: eaves, a sheet of canvas on its poles.
			bool laid = top.y <= Overhead && model.Solids.Count == 0, soft = false;
			foreach (KeyValuePair<Surface, MeshPart> pair in model.Parts)
			{
				if (!Keeps(pair.Key)) continue;
				// A body may stand in a doorway or against canvas where the boxes let it: nothing there becomes solid.
				bool clipped = !laid && (model.Solids.Count > 0 || Soft(pair.Key));
				soft |= laid && Soft(pair.Key);
				MeshPart part = pair.Value;
				for (int i = 0; i < part.Triangles.Count; i += 3)
				{
					Vector3 a = part.Positions[part.Triangles[i]], b = part.Positions[part.Triangles[i + 1]], c = part.Positions[part.Triangles[i + 2]];
					Vector3 across = Vector3.Cross(b - a, c - a);
					float size = StructureMath.Length(across);
					if (size < 1e-5f || Math.Abs(across.y) < size * 0.2f) continue;
					// The painted things and the beams are ornaments and poles, but also the petals and boards some roofs are made of.
					if ((pair.Key == Surface.Props || pair.Key == Surface.Timber) && size * 0.5f < Panel) continue;
					Above(a, b, c, clipped ? Overhead : -1e9f, shape);
					for (int k = 2; k < shape.Count; k++)
					{
						float flat = Vector3.Cross(shape[k - 1] - shape[0], shape[k] - shape[0]).y * 0.5f;
						if (flat > 0f) up += flat;
						else down -= flat;
						soup.Add(shape[0], shape[k - 1], shape[k], 0);
						triangles.Add(Number(shape[0]));
						triangles.Add(Number(shape[k - 1]));
						triangles.Add(Number(shape[k]));
					}
				}
			}
			// What nobody sees from below is a floor, a heap or a rug; and a blanket is smaller than a roof of cloth.
			if (up < (soft ? Laid : Least) || down < up * 0.25f || !Leaks())
			{
				corners.Clear();
				triangles.Clear();
			}
			return triangles.Count > 0;

			int Number(Vector3 at)
			{
				if (numbers.TryGetValue(at, out int known)) return known;
				numbers.Add(at, known = corners.Count);
				corners.Add(at);
				low = Vector3.Min(low, at);
				high = Vector3.Max(high, at);
				return known;
			}

			bool Leaks()
			{
				var alone = new StructureProbe(new List<StructurePiece> { new StructurePiece(PieceRole.None, Facing.Any, Vector3.zero, 0f, 0) }, _ => model, (x, z) => float.NegativeInfinity);
				int seen = 0, open = 0, deep = Math.Max(1, (int)Math.Ceiling((high.z - low.z) / Step));
				bool broad = false;
				bool[] before = new bool[deep], here = new bool[deep];
				for (float x = low.x + Step * 0.5f; x < high.x; x += Step)
				{
					for (int k = 0; k < deep; k++)
					{
						float z = low.z + Step * (k + 0.5f);
						here[k] = false;
						if (soup.Cast(new Vector3(x, high.y + 1f, z), new Vector3(0f, -1f, 0f), high.y - low.y + 2f, false, out float far) < 0) continue;
						seen++;
						if (alone.Ground(x, z, 1e6f) >= high.y - far) continue;
						open++;
						here[k] = true;
						// An oar or a rail is seen from above as well, but nobody finds shelter under it.
						broad |= k > 0 && here[k - 1] && before[k] && before[k - 1];
					}
					(before, here) = (here, before);
				}
				// What sticks out a little beyond its boxes is an edge.
				return broad && open > seen * 0.15f;
			}
		}

		/// <summary>What of a triangle is higher than a height, in the same turn.</summary>
		private static void Above(Vector3 a, Vector3 b, Vector3 c, float height, List<Vector3> shape)
		{
			shape.Clear();
			Side(a, b);
			Side(b, c);
			Side(c, a);
			void Side(Vector3 from, Vector3 to)
			{
				if (from.y >= height) shape.Add(from);
				if (from.y >= height != to.y >= height) shape.Add(from + (to - from) * ((height - from.y) / (to.y - from.y)));
			}
		}

		/// <summary>Rain comes through leaves, and off a rope.</summary>
		private static bool Keeps(Surface surface) => surface != Surface.Leaves && surface != Surface.Rope && surface != Surface.Glow;

		private static bool Soft(Surface surface)
		{
			return surface == Surface.Cloth || surface == Surface.ClothTrim || surface == Surface.Canvas || surface == Surface.Hide || surface == Surface.Hay || surface == Surface.Earth;
		}
	}
}
