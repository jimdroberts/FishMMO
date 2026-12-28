using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Masts, yards, sails and ropes.</summary>
	internal static partial class ShipsParts
	{
		private const double Tau = Math.PI * 2.0;
		private static readonly Vector3 Up = new Vector3(0f, 1f, 0f);

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);
		private static Vector2 V2(float x, float y) => new Vector2(x, y);

		private static List<float> Taper(int count, float from, float to)
		{
			var sizes = new List<float>();
			for (int i = 0; i <= count; i++) sizes.Add(from + (to - from) * i / count);
			return sizes;
		}

		private static void AddRigging(List<BuiltinPiece> list)
		{
			list.Add(ShipsPart.Mast, Facing.Any, "Ship Mast", Mast).Ruin = Stump;
			list.Add(ShipsPart.Yard, Facing.Any, "Ship Yard", Yard);
			list.Add(ShipsPart.SquareSail, Facing.Any, "Square Sail", b => SquareSail(b, false)).Ruin = Rags;
			list.Add(ShipsPart.StripedSail, Facing.Any, "Striped Sail", b => SquareSail(b, true)).Ruin = Rags;
			list.Add(ShipsPart.FurledSail, Facing.Any, "Furled Sail", FurledSail);
			list.Add(ShipsPart.LateenSail, Facing.Any, "Lateen Sail", b => Lateen(b, true)).Ruin = b => Lateen(b, false);
			list.Add(ShipsPart.LateenFurled, Facing.Any, "Lateen Furled", b => Lateen(b, false));
			list.Add(ShipsPart.JunkSail, Facing.Any, "Junk Sail", b => JunkSail(b, true));
			list.Add(ShipsPart.JunkSailDown, Facing.Any, "Junk Sail Down", b => JunkSail(b, false));
			list.Add(ShipsPart.JibSail, Facing.Any, "Jib Sail", JibSail);
			list.Add(ShipsPart.Shrouds, Facing.Any, "Shrouds", Shrouds);
			list.Add(ShipsPart.Stay, Facing.Any, "Ship Stay", b => b.RopeLine(V(0f, 0f), V(8f, 8f), 0.12f, 0.028f, 6));
			list.Add(ShipsPart.CrowsNest, Facing.Any, "Crows Nest", CrowsNest);
			list.Add(ShipsPart.Pennant, Facing.Any, "Pennant", Pennant);
		}

		/// <summary>10 m tall, stretched to need: a pole of one tree, bound with rope and banded with iron.</summary>
		private static void Mast(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(V(0f, -0.1f), V(0f, 6.2f), 0.165f, 0.14f, 12, false, false);
			b.Round(V(0f, 6.2f), V(0f, 10f), 0.14f, 0.075f, 10, false);
			b.Lathe(V(0f, 10f), new[] { V2(0.075f, 0f), V2(0.12f, 0.03f), V2(0.12f, 0.09f), V2(0f, 0.13f) }, 10);
			// The collar where it goes through the deck.
			b.Lathe(Vector3.zero, new[] { V2(0.30f, 0f), V2(0.30f, 0.09f), V2(0.24f, 0.14f), V2(0.16f, 0.15f) }, 12);
			if (b.Middling)
			{
				b.Use(Surface.Rope);
				for (int i = 0; i < 4; i++) b.Lathe(V(0f, 1.6f + i * 1.45f), new[] { V2(0.155f, 0f), V2(0.178f - i * 0.004f, 0.03f), V2(0.178f - i * 0.004f, 0.17f), V2(0.15f, 0.2f) }, 10);
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.75f), new[] { V2(0.165f, 0f), V2(0.182f, 0.01f), V2(0.182f, 0.07f), V2(0.165f, 0.08f) }, 12);
			}
			if (b.Fine)
			{
				// Cleats, and the falls belayed on them.
				for (int i = 0; i < 4; i++)
				{
					b.Push(V(0f, 1.05f), V(0f, i * 90f + 45f));
					b.Use(Surface.Timber);
					b.Box(-0.10f, -0.025f, 0.19f, 0.10f, 0.02f, 0.23f, 0.012f, 0);
					b.Box(-0.03f, -0.02f, 0.14f, 0.03f, 0.015f, 0.2f, 0f, 0);
					b.Use(Surface.Rope);
					b.Ball(V(0f, -0.12f, 0.2f), V(0.06f, 0.15f, 0.04f), 6);
					b.Pop();
				}
			}
			b.SolidBetween(-0.17f, 0f, -0.17f, 0.17f, 7f, 0.17f);
		}

		/// <summary>A mast that went over the side: a splintered stump.</summary>
		private static void Stump(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(V(0f, -0.1f), V(0.03f, 1.9f), 0.165f, 0.155f, 12, false, false);
			for (int i = 0; i < 7; i++)
			{
				double a = Tau * i / 7;
				float s = (float)Math.Sin(a), c = (float)Math.Cos(a), tall = b.Random.Between(0.2f, 0.85f);
				b.Beam(V(s * 0.1f, 1.7f, c * 0.1f), V(s * 0.14f + 0.04f, 1.9f + tall, c * 0.14f), 0.07f, 0.09f, V(s, 0f, c), 0.02f);
			}
			b.Lathe(Vector3.zero, new[] { V2(0.30f, 0f), V2(0.30f, 0.09f), V2(0.24f, 0.14f), V2(0.16f, 0.15f) }, 12);
			b.SolidBetween(-0.17f, 0f, -0.17f, 0.17f, 2.1f, 0.17f);
		}

		/// <summary>6 m long along x, its middle at the pivot, hung on a parrel round the mast behind it.</summary>
		private static void Yard(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Round(Vector3.zero, V(k * 1.6f, 0f), 0.088f, 0.082f, 9, false, false);
				b.Round(V(k * 1.6f, 0f), V(k * 3.2f, 0f), 0.082f, 0.042f, 9, false);
			}
			if (!b.Middling) return;
			b.Use(Surface.Rope);
			b.Round(V(-0.2f, 0f), V(0.2f, 0f), 0.105f, 0.105f, 8);
			if (!b.Fine) return;
			b.Tube(new[] { V(-0.12f, 0f, -0.08f), V(-0.24f, 0f, -0.24f), V(-0.14f, 0f, -0.42f), V(0.14f, 0f, -0.42f), V(0.24f, 0f, -0.24f), V(0.12f, 0f, -0.08f) }, 0.028f, 5);
			for (int k = -1; k <= 1; k += 2)
			{
				// Blocks for the braces.
				b.RopeLine(V(k * 3.0f, -0.03f), V(k * 3.0f, -0.22f), 0f, 0.012f);
				b.Use(Surface.Timber);
				b.Ball(V(k * 3.0f, -0.28f), V(0.045f, 0.075f, 0.03f), 6);
			}
		}

		private static Vector3 Billow(float u, float v)
		{
			float across = 4f * u * (1f - u);
			float belly = 0.98f * (float)Math.Pow(Math.Max(0f, across), 0.75) * (float)Math.Sin(Math.PI * (0.05 + 0.70 * v));
			float wrinkle = 0.035f * (float)Math.Sin(u * 41f + v * 5f) * (1f - v) * (1f - v);
			return new Vector3((u - 0.5f) * (6f - 0.5f * v * (1f - v)), -5f * v + 0.42f * across * v * v * v, belly + wrinkle);
		}

		/// <summary>6 m wide and 5 m deep, bent to a yard at the pivot and full of a wind that blows towards +z.</summary>
		private static void SquareSail(PieceBuilder b, bool striped)
		{
			const int stripes = 9;
			if (!striped)
			{
				b.Use(Surface.Canvas);
				b.Cloth(Billow, 14, 9);
			}
			else
			{
				for (int i = 0; i < stripes; i++)
				{
					int at = i;
					b.Use(i % 2 == 0 ? Surface.Cloth : Surface.ClothTrim);
					b.Cloth((u, v) => Billow((at + u) / stripes, v), b.Fine ? 2 : 1, b.Middling ? 9 : 6);
				}
			}
			if (!b.Middling) return;
			b.Use(Surface.Rope);
			int steps = b.Fine ? 10 : 5;
			for (int edge = 0; edge < 4; edge++)
			{
				var path = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps;
					path.Add(edge == 0 ? Billow(0f, t) : edge == 1 ? Billow(1f, t) : edge == 2 ? Billow(t, 1f) : Billow(t, 0f));
				}
				b.Tube(path, 0.022f, 4);
			}
			if (!b.Fine) return;
			for (int band = 0; band < 2; band++)
			{
				// Reef points hang in rows.
				float v = 0.2f + band * 0.16f;
				for (int i = 1; i < 12; i++)
				{
					Vector3 p = Billow(i / 12f, v);
					b.Tube(new[] { p + V(0f, 0.01f, 0.012f), p + V(0.015f, -0.13f, 0.035f), p + V(0f, -0.26f, 0.03f) }, 0.009f, 3);
				}
			}
			for (int i = 0; i <= 14; i++)
			{
				// Lashings to the yard.
				float x = -2.9f + 5.8f * i / 14f;
				b.Round(V(x - 0.02f, 0f), V(x + 0.02f, 0f), 0.096f, 0.096f, 7);
			}
		}

		/// <summary>What a storm leaves on a yard.</summary>
		private static void Rags(PieceBuilder b)
		{
			b.Use(Surface.Canvas);
			for (int i = 0; i < 6; i++)
			{
				float from = i / 6f + 0.01f, to = from + b.Random.Between(0.06f, 0.16f), deep = b.Random.Between(0.18f, 0.85f), skew = b.Random.Between(-0.05f, 0.05f);
				int at = i;
				b.Cloth((u, v) =>
				{
					Vector3 p = Billow(from + (to - from) * u * (1f - 0.6f * v) + skew * v, v * deep * (0.85f + 0.15f * (float)Math.Sin(u * 9f + at)));
					return new Vector3(p.x, p.y, p.z * 0.3f + 0.08f * (float)Math.Sin(v * 6f + at));
				}, 3, 5);
			}
		}

		/// <summary>Rolled up under a 6 m yard at the pivot and tied with gaskets.</summary>
		private static void FurledSail(PieceBuilder b)
		{
			var path = new List<Vector3>();
			var sizes = new List<float>();
			int steps = b.Fine ? 28 : b.Middling ? 14 : 6;
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps, end = 4f * t * (1f - t);
				float tie = b.Fine && i % 4 == 0 ? 0.78f : 1f;
				path.Add(V(-2.95f + 5.9f * t, -0.12f - 0.10f * (float)Math.Pow(end, 0.5) * tie, 0.07f));
				sizes.Add((0.07f + 0.13f * (float)Math.Pow(end, 0.45)) * tie * (b.Fine ? b.Random.Between(0.92f, 1.08f) : 1f));
			}
			b.Use(Surface.Canvas);
			b.Tube(path, 1f, 9, sizes);
			if (!b.Fine) return;
			b.Use(Surface.Rope);
			for (int i = 0; i <= steps; i += 4) b.Round(path[i] + V(-0.03f, 0.04f, -0.03f), path[i] + V(0.03f, 0.04f, -0.03f), sizes[i] + 0.04f, sizes[i] + 0.04f, 8);
		}

		/// <summary>
		/// A long yard slung aslant on a mast at the pivot, its foot forward (+x) and low, with a three-cornered sail under it
		/// (or rolled up along it) that bellies towards +z.
		/// </summary>
		private static void Lateen(PieceBuilder b, bool set)
		{
			Vector3 foot = V(3.1f, -2.6f, 0.16f), peak = V(-3.6f, 3.6f, 0.16f), along = StructureMath.Unit(peak - foot);
			b.Use(Surface.Timber);
			b.Round(foot, V(0f, 0.27f, 0.16f), 0.055f, 0.08f, 8, true, false);
			b.Round(V(0f, 0.27f, 0.16f), peak, 0.08f, 0.032f, 8, false);
			b.Use(Surface.Rope);
			if (b.Middling) b.Ball(V(0f, 0.27f, 0.14f), V(0.14f, 0.14f, 0.12f), 8);
			if (!set)
			{
				var path = new List<Vector3>();
				var sizes = new List<float>();
				int steps = b.Fine ? 24 : 10;
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps;
					path.Add(foot + (peak - foot) * (0.03f + 0.93f * t) + V(-0.04f, -0.12f, 0.05f));
					sizes.Add((0.05f + 0.10f * (float)Math.Pow(4f * t * (1f - t), 0.5)) * (b.Fine && i % 4 == 0 ? 0.75f : 1f));
				}
				b.Use(Surface.Canvas);
				b.Tube(path, 1f, 8, sizes);
				if (!b.Fine) return;
				b.Use(Surface.Rope);
				for (int i = 0; i <= steps; i += 4) b.Round(path[i] - along * 0.03f, path[i] + along * 0.03f, sizes[i] + 0.03f, sizes[i] + 0.03f, 7);
				return;
			}
			Vector3 clew = V(-3.9f, -3.1f, 0.1f);
			Vector3 Sail(float u, float v)
			{
				// v runs from the yard to the clew, u along the yard from its foot to its peak.
				Vector3 top = foot + (peak - foot) * (0.03f + 0.94f * u) + V(-0.02f, -0.09f, 0.02f);
				Vector3 p = top + (clew - top) * v;
				float swell = 4f * u * (1f - u) * (1f - v) * v * 4f;
				float hollow = 0.35f * v * (1f - v) * (u > 0.5f ? (u - 0.5f) * 2f : 0f);
				return p + V(hollow, 0f, 0.95f * swell + 0.03f * (float)Math.Sin(u * 30f) * (1f - v));
			}
			b.Use(Surface.Canvas);
			b.Cloth((u, v) => Sail(u, v * 0.985f), 12, 9);
			if (!b.Middling) return;
			b.Use(Surface.Rope);
			for (int edge = 0; edge < 2; edge++)
			{
				var path = new List<Vector3>();
				for (int i = 0; i <= 8; i++) path.Add(Sail(edge, i / 8f * 0.985f));
				b.Tube(path, 0.02f, 4);
			}
			b.RopeLine(clew, clew + V(-0.5f, -1.3f, -0.1f), 0.03f, 0.018f, 4);
			if (!b.Fine) return;
			for (int i = 1; i < 16; i++)
			{
				Vector3 p = foot + (peak - foot) * (i / 16f);
				b.Round(p - along * 0.02f, p + along * 0.02f, 0.1f, 0.1f, 6);
			}
		}

		/// <summary>
		/// A sail stiffened by battens, 4.4 m wide, 6.4 m high from its foot at the pivot, on a mast that stands a third of the
		/// way in; forward is +x. Down, it lies folded between its battens like a fan.
		/// </summary>
		private static void JunkSail(PieceBuilder b, bool set)
		{
			const int panels = 6;
			// The fore edge stands, the after edge fans out towards the top.
			Vector3 Fore(float t) => set ? V(1.35f - 0.10f * t - 0.7f * Math.Max(0f, t - 0.8f), 6.0f * t, 0.2f) : V(1.35f, 0.1f + t * 0.78f, 0.2f + 0.03f * ((int)(t * 6.1f) % 2));
			Vector3 Aft(float t) => set ? V(-3.0f - 0.35f * (float)Math.Sin(t * Math.PI * 0.8) + 1.2f * Math.Max(0f, t - 0.7f), 5.1f * t + 1.35f * t * t, 0.2f) : V(-3.1f, 0.02f + t * 0.96f, 0.2f + 0.03f * ((int)(t * 6.1f) % 2));
			for (int i = 0; i <= panels; i++)
			{
				Vector3 f = Fore(i / (float)panels), a = Aft(i / (float)panels);
				bool end = i == 0 || i == panels;
				b.Use(end ? Surface.Timber : Surface.Bamboo);
				b.Round(f + V(0.12f, 0f), a - V(0.12f, 0f), end ? 0.055f : 0.035f, end ? 0.05f : 0.03f, 6);
				if (i == panels) break;
				Vector3 f1 = Fore((i + 1f) / panels), a1 = Aft((i + 1f) / panels);
				b.Use(Surface.Cloth);
				float bulge = set ? 0.20f : 0.34f, drop = set ? 0f : 0.10f;
				b.Cloth((u, v) =>
				{
					Vector3 low = f + (a - f) * u, high = f1 + (a1 - f1) * u;
					float bow = (float)Math.Sin(v * Math.PI);
					return high + (low - high) * v + V(0f, -drop * bow, bulge * bow * (0.4f + 0.6f * (float)Math.Sin(u * Math.PI)));
				}, 8, 3);
			}
			if (!b.Middling || !set) return;
			// Sheets gather from the ends of the battens into one.
			Vector3 gather = V(-4.1f, 0.6f, 0.15f);
			for (int i = 0; i < panels; i++) b.RopeLine(Aft(i / (float)panels) - V(0.12f, 0f), gather, 0.04f, 0.013f, 4);
			b.RopeLine(gather, V(-3.7f, -0.9f, 0.1f), 0.02f, 0.018f, 3);
		}

		/// <summary>A three-cornered headsail on a stay: tack at the pivot, head 6 m up and 4 m aft (−x), belly to +z.</summary>
		private static void JibSail(PieceBuilder b)
		{
			Vector3 head = V(-4f, 6f), clew = V(-3.7f, 0.7f, 0.25f);
			b.Use(Surface.Canvas);
			b.Cloth((u, v) =>
			{
				Vector3 luff = head * (1f - v), leech = head + (clew - head) * v;
				float across = 4f * u * (1f - u);
				return luff + (leech - luff) * u + V(0f, -0.12f * v * v * across, 0.62f * across * (float)Math.Sin(Math.PI * Math.Min(1f, 0.1f + 0.8f * v)));
			}, 8, 9);
			b.RopeLine(Vector3.zero, head, 0f, 0.022f, 2);
			b.RopeLine(clew, clew + V(-1.2f, -0.6f, 0.4f), 0.04f, 0.016f, 3);
		}

		/// <summary>
		/// Four ropes from a mast's top, 8 m over the pivot, down to the ship's side 2 m out on +z, with ratlines to climb.
		/// Stretch it to the mast's height and the ship's width.
		/// </summary>
		private static void Shrouds(PieceBuilder b)
		{
			if (b.Level > 1) return;
			b.Use(Surface.Rope);
			Vector3 Foot(int i) => V(-0.96f + 0.64f * i, 0.32f, 1.93f);
			Vector3 top = V(0f, 8f, 0.12f);
			for (int i = 0; i < 4; i++) b.Round(Foot(i), top + V((i - 1.5f) * 0.03f, 0f), 0.024f, 0.02f, 5, false, false);
			if (!b.Fine) return;
			for (int k = 1; k < 18; k++)
			{
				float t = k * 0.4f / 7.68f;
				Vector3 l = Foot(0) + (top - Foot(0)) * t, r = Foot(3) + (top - Foot(3)) * t;
				b.Round(l - V(0.03f, 0f), r + V(0.03f, 0f), 0.012f, 0.012f, 3, false, false);
			}
			for (int i = 0; i < 4; i++)
			{
				// Deadeyes and lanyards down to the chain plate.
				b.Use(Surface.Timber);
				b.Push(Foot(i), V(12f, 0f, 0f));
				b.Round(V(0f, 0f, -0.03f), V(0f, 0f, 0.03f), 0.065f, 0.065f, 9);
				b.Round(V(0f, -0.26f, -0.03f), V(0f, -0.26f, 0.03f), 0.065f, 0.065f, 9);
				b.Use(Surface.Rope);
				for (int s = -1; s <= 1; s++) b.Round(V(s * 0.035f, 0f), V(s * 0.035f, -0.26f), 0.01f, 0.01f, 3, false, false);
				b.Use(Swatch.Iron);
				b.Box(-0.02f, -0.62f, -0.012f, 0.02f, -0.3f, 0.012f, 0f, 1);
				b.Pop();
			}
		}

		/// <summary>A basket of staves round a mast at the pivot, to look out from.</summary>
		private static void CrowsNest(PieceBuilder b)
		{
			b.Use(Surface.Planks);
			b.Lathe(Vector3.zero, new[] { V2(0f, 0f), V2(0.62f, 0f), V2(0.64f, 0.02f), V2(0.64f, 0.06f), V2(0f, 0.06f) }, 14);
			int staves = b.Fine ? 14 : 8;
			b.Use(Surface.Timber);
			for (int i = 0; i < staves; i++)
			{
				b.Push(Vector3.zero, V(0f, 360f * i / staves));
				b.Beam(V(0f, 0.02f, 0.62f), V(0f, 0.95f, 0.78f), 0.09f, 0.03f, V(0f, 0f, 1f), 0.008f);
				b.Pop();
			}
			for (int k = 0; k < 2; k++)
			{
				float y = 0.45f + k * 0.47f, r = 0.70f + k * 0.075f;
				b.Lathe(V(0f, y), new[] { V2(r - 0.02f, 0f), V2(r + 0.035f, 0f), V2(r + 0.035f, 0.06f), V2(r - 0.02f, 0.06f), V2(r - 0.02f, 0f) }, 14);
			}
			for (int i = 0; i < 4 && b.Middling; i++)
			{
				b.Push(Vector3.zero, V(0f, i * 90f + 45f));
				b.Beam(V(0f, -0.5f, 0.08f), V(0f, 0f, 0.55f), 0.06f, 0.07f, Up, 0.01f);
				b.Pop();
			}
		}

		/// <summary>A long streamer that flies towards +x from the pivot.</summary>
		private static void Pennant(PieceBuilder b)
		{
			for (int k = 0; k < 2; k++)
			{
				int at = k;
				b.Use(k == 0 ? Surface.Cloth : Surface.ClothTrim);
				b.Cloth((u, v) =>
				{
					float half = 0.30f * (1f - 0.72f * u), y = (0.5f - (at + v) * 0.5f) * 2f * half;
					return V(u * 3.1f, y - 0.25f * u * u + 0.10f * (float)Math.Sin(u * 7f), 0.22f * u * (float)Math.Sin(u * 9f));
				}, 14, 1);
			}
		}
	}
}
