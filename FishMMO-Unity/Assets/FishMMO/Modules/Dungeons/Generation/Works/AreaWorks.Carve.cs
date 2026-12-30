using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What a mason needs: mouldings, bands, knotwork, medallions and figures that stand out of a wall by a hand's breadth.
	// Everything is real shape, so that whatever light there is draws it; nothing of it is painted on.
	public sealed partial class AreaWorks
	{
		/// <summary>
		/// Carries a profile along a line. The profile's points are metres to one side of the line and out of the wall, from one
		/// edge to the other, and each step of it is one flat face.
		/// </summary>
		public void Sweep(int list, IReadOnlyList<Vector3> line, IReadOnlyList<Vector3> side, Vector3 out_, IReadOnlyList<Vector2> profile, float shade = 1f)
		{
			for (int p = 0; p + 1 < profile.Count; p++)
			{
				Vector2 a = profile[p], b = profile[p + 1];
				var across = new Vector2(a.y - b.y, b.x - a.x);
				if (across.sqrMagnitude < 1e-8f)
				{
					continue;
				}
				across.Normalize();
				for (int i = 0; i + 1 < line.Count; i++)
				{
					Vector3 a0 = line[i] + side[i] * a.x + out_ * a.y, b0 = line[i] + side[i] * b.x + out_ * b.y;
					Vector3 a1 = line[i + 1] + side[i + 1] * a.x + out_ * a.y, b1 = line[i + 1] + side[i + 1] * b.x + out_ * b.y;
					Vector3 inside = (a0 + b0 + a1 + b1) * 0.25f - ((side[i] + side[i + 1]) * (0.5f * across.x) + out_ * across.y) * 0.2f;
					stone.Four(list, a0, a1, b1, b0, inside, shade, shade);
				}
			}
		}

		/// <summary>A moulding along a cliff: its profile is height and how far it stands out.</summary>
		public void Moulding(int list, PieceSpot spot, float from, float to, float up, float front, params Vector2[] profile)
		{
			var face = new Face(spot.Wall);
			Sweep(list, new[] { face.At(from, up, front), face.At(to, up, front) }, new[] { Vector3.up, Vector3.up }, face.In, profile);
			// Its ends, where it is seen from the side.
			var low = new Vector2(profile[0].x, 0f);
			for (int end = 0; end < 2 && !stone.Far; end++)
			{
				float along = end == 0 ? from : to;
				Vector3 inside = face.At((from + to) * 0.5f, up, front);
				for (int p = 0; p + 1 < profile.Length; p++)
				{
					stone.Three(Trim, face.At(along, up + low.x, front), face.At(along, up + profile[p].x, front + profile[p].y), face.At(along, up + profile[p + 1].x, front + profile[p + 1].y), inside);
				}
			}
		}

		/// <summary>An upright on a cliff: its profile is metres to the right and how far it stands out.</summary>
		public void Upright(int list, PieceSpot spot, float along, float from, float to, float front, params Vector2[] profile)
		{
			var face = new Face(spot.Wall);
			Sweep(list, new[] { face.At(along, from, front), face.At(along, to, front) }, new[] { face.Right, face.Right }, face.In, profile);
		}

		/// <summary>A plain block on a cliff, from here to there along it, up it and out of it.</summary>
		public void Block(int list, PieceSpot spot, float a0, float a1, float h0, float h1, float d0, float d1, float cut = 0.03f) => Slab(list, new Face(spot.Wall), a0, a1, h0, h1, d0, d1, cut);

		/// <summary>Half a ring round a place on a cliff: the band of an arch. Pointed where it is wanted so.</summary>
		public void Arch(int list, PieceSpot spot, float along, float up, float wide, float front, float pointed, int parts, params Vector2[] profile)
		{
			var face = new Face(spot.Wall);
			var line = new Vector3[parts + 1];
			var side = new Vector3[parts + 1];
			for (int i = 0; i <= parts; i++)
			{
				Bow((float)i / parts, wide, pointed, out Vector2 at, out Vector2 way);
				line[i] = face.At(along + at.x, up + at.y, front);
				side[i] = face.Right * way.x + Vector3.up * way.y;
			}
			Sweep(list, line, side, face.In, profile);
		}

		/// <summary>The dark behind an arch, or the field of it: from its foot to its bow, flat.</summary>
		public void Field(int list, PieceSpot spot, float along, float foot, float up, float wide, float front, float pointed, int parts, float shade)
		{
			var face = new Face(spot.Wall);
			Vector3 inside = face.At(along, up, front - 0.5f);
			if (up > foot)
			{
				stone.Four(list, face.At(along - wide, foot, front), face.At(along + wide, foot, front), face.At(along + wide, up, front), face.At(along - wide, up, front), inside, shade, shade);
			}
			for (int i = 0; i < parts; i++)
			{
				Bow((float)i / parts, wide, pointed, out Vector2 a, out _);
				Bow((float)(i + 1) / parts, wide, pointed, out Vector2 b, out _);
				stone.Three(list, face.At(along, up, front), face.At(along + a.x, up + a.y, front), face.At(along + b.x, up + b.y, front), inside, shade);
			}
		}

		/// <summary>A wall round an arch: fills the oblong over its springing up to a height.</summary>
		public void Spandrel(int list, PieceSpot spot, float along, float half, float up, float top, float wide, float front, float pointed, int parts, bool behind = false)
		{
			var face = new Face(spot.Wall);
			Vector3 inside = face.At(along, up, front + (behind ? 0.5f : -0.5f));
			for (int i = 0; i < parts; i++)
			{
				Bow((float)i / parts, wide, pointed, out Vector2 a, out _);
				Bow((float)(i + 1) / parts, wide, pointed, out Vector2 b, out _);
				stone.Four(list, face.At(along + a.x, up + a.y, front), face.At(along + a.x, top, front), face.At(along + b.x, top, front), face.At(along + b.x, up + b.y, front), inside);
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				if (half - wide > 0.02f)
				{
					stone.Four(list, face.At(along + hand * wide, up, front), face.At(along + hand * half, up, front), face.At(along + hand * half, top, front), face.At(along + hand * wide, top, front), inside);
				}
			}
		}

		/// <summary>A place on the bow of an arch, 0 its left foot and 1 its right, and the way out of it there.</summary>
		private static void Bow(float t, float wide, float pointed, out Vector2 at, out Vector2 way)
		{
			// Two arcs whose middles lie past the middle: the farther, the sharper.
			float off = wide * pointed, radius = wide + off, most = Mathf.Acos(off / radius);
			bool left = t < 0.5f;
			float a = most * (left ? t * 2f : 2f - t * 2f);
			way = new Vector2((left ? -1f : 1f) * Mathf.Cos(a), Mathf.Sin(a));
			at = new Vector2((left ? off : -off) + way.x * radius, way.y * radius);
		}

		/// <summary>Two or three strands woven through one another along a cliff, as carved knotwork is.</summary>
		public void Braid(int list, PieceSpot spot, float from, float to, float up, float high, float front, int strands = 2, float raise = 0.05f, bool plain = false)
		{
			if (stone.Far)
			{
				return;
			}
			var face = new Face(spot.Wall);
			int waves = Mathf.Max(1, Mathf.RoundToInt((to - from) / (high * 2.4f))), parts = waves * (plain ? 6 : 8);
			float thick = high * 0.13f, tall = high * 0.5f - thick;
			var line = new Vector3[parts + 1];
			var side = new Vector3[parts + 1];
			for (int s = 0; s < strands; s++)
			{
				float shift = s * Mathf.PI * 2f / strands;
				Vector2 At(float t) => new Vector2(Mathf.Lerp(from, to, t), up + Mathf.Sin(t * waves * Mathf.PI * 2f + shift) * tall);
				for (int i = 0; i <= parts; i++)
				{
					float t = (float)i / parts;
					Vector2 at = At(t), on = At(t + 0.002f) - At(t - 0.002f);
					on.Normalize();
					// Over the one and under the next: that is what makes it a braid.
					float over = Mathf.Sin(t * waves * Mathf.PI * 4f + shift + Mathf.PI * 0.5f * s) * raise * 0.35f;
					line[i] = face.At(at.x, at.y, front + over);
					side[i] = Vector3.up * on.x - face.Right * on.y;
				}
				// Overhead a ridge does for what is a flat band with two sides at eye's height.
				Sweep(list, line, side, face.In, plain ? new[] { new Vector2(-thick, -0.02f), new Vector2(0f, raise * 1.2f), new Vector2(thick, -0.02f) } : new[] { new Vector2(-thick, -0.02f), new Vector2(-thick * 0.55f, raise), new Vector2(thick * 0.55f, raise), new Vector2(thick, -0.02f) });
			}
		}

		/// <summary>A round frame on a cliff with something in it: a rose, a star, a knot or a boss.</summary>
		public void Medallion(PieceSpot spot, float along, float up, float wide, float front, int kind, bool plain = false)
		{
			var face = new Face(spot.Wall);
			int parts = stone.Far ? 8 : plain || wide < 0.45f ? 12 : 18;
			var line = new Vector3[parts + 1];
			var side = new Vector3[parts + 1];
			Vector3 Out(float turns) => face.Right * Mathf.Cos(turns * Mathf.PI * 2f) + Vector3.up * Mathf.Sin(turns * Mathf.PI * 2f);
			Vector3 middle = face.At(along, up, front);
			for (int i = 0; i <= parts; i++)
			{
				side[i] = Out((float)i / parts);
				line[i] = middle + side[i] * (wide * 0.86f);
			}
			float w = wide * 0.14f;
			Sweep(Trim, line, side, face.In, plain || wide < 0.45f ? new[] { new Vector2(-w, 0f), new Vector2(-w * 0.2f, 0.09f), new Vector2(w * 0.6f, 0.08f), new Vector2(w, 0f) } : new[] { new Vector2(-w, 0f), new Vector2(-w * 0.7f, 0.07f), new Vector2(-w * 0.1f, 0.05f), new Vector2(w * 0.2f, 0.1f), new Vector2(w * 0.8f, 0.09f), new Vector2(w, 0f) });
			if (stone.Far)
			{
				return;
			}
			float inner = wide * 0.7f;
			switch (kind & 3)
			{
				case 0:
					// A rose: petals round a boss.
					for (int k = 0; k < 8; k++)
					{
						Petal(Trim, middle, Out(k / 8f), Out(k / 8f + 0.25f), face.In, inner * 0.24f, inner * 0.95f, inner * 0.22f, 0.07f);
					}
					break;
				case 1:
					// A star whose points are cut to a ridge.
					for (int k = 0; k < 6; k++)
					{
						Petal(Trim, middle, Out(k / 6f + 0.08f), Out(k / 6f + 0.33f), face.In, 0f, inner * 0.98f, inner * 0.3f, 0.1f);
					}
					break;
				case 2:
					// Three rings through one another.
					for (int k = 0; k < 3; k++)
					{
						Vector3 at = middle + Out(k / 3f + 0.25f) * (inner * 0.4f);
						var ring = new Vector3[13];
						var ways = new Vector3[13];
						for (int i = 0; i <= 12; i++)
						{
							ways[i] = Out(i / 12f);
							ring[i] = at + ways[i] * (inner * 0.45f) + face.In * (0.02f * Mathf.Sin(i / 12f * Mathf.PI * 6f + k));
						}
						Sweep(Trim, ring, ways, face.In, new[] { new Vector2(-inner * 0.1f, 0f), new Vector2(0f, 0.06f), new Vector2(inner * 0.1f, 0f) });
					}
					return;
				default:
					for (int k = 0; k < 4; k++)
					{
						Petal(Trim, middle, Out(k / 4f + 0.125f), Out(k / 4f + 0.375f), face.In, inner * 0.2f, inner * 0.98f, inner * 0.38f, 0.08f);
						Petal(Trim, middle, Out(k / 4f), Out(k / 4f + 0.25f), face.In, inner * 0.2f, inner * 0.8f, inner * 0.14f, 0.05f);
					}
					break;
			}
			for (int k = 0; k < 8 && !plain; k++)
			{
				Vector3 a = Out(k / 8f) * (inner * 0.26f), b = Out((k + 1) / 8f) * (inner * 0.26f);
				stone.Four(Trim, middle + a, middle + b, middle + b * 0.5f + face.In * 0.12f, middle + a * 0.5f + face.In * 0.12f, middle - face.In * 0.1f);
				stone.Three(Trim, middle + a * 0.5f + face.In * 0.12f, middle + b * 0.5f + face.In * 0.12f, middle + face.In * 0.14f, middle - face.In * 0.1f);
			}
		}

		/// <summary>One leaf of stone with a ridge along it.</summary>
		private void Petal(int list, Vector3 middle, Vector3 way, Vector3 right, Vector3 out_, float from, float to, float wide, float raise)
		{
			Vector3 root = middle + way * from, tip = middle + way * to, broad = middle + way * Mathf.Lerp(from, to, 0.6f), inside = broad - out_ * 0.3f;
			for (int hand = -1; hand <= 1; hand += 2)
			{
				Vector3 edge = broad + right * (hand * wide);
				stone.Three(list, root, edge, broad + out_ * raise, inside);
				stone.Three(list, edge, tip, broad + out_ * raise, inside);
			}
		}

		/// <summary>A figure in a niche or on a foot, robed, that is seen from in front: what it holds depends on its seed.</summary>
		public void Saint(Vector3 foot, Quaternion turn, float high, int seed, bool plain = false)
		{
			Vector3 P(float x, float y, float z) => foot + turn * new Vector3(x * high, y * high, z * high);
			float yaw = turn.eulerAngles.y;
			int folds = 7 + seed % 4, sides = stone.Far ? 8 : plain ? 9 : 16;
			stone.Lathe(Rock, foot, sides, new[]
			{
				new Vector2(0f, 0.150f), new Vector2(0.05f, 0.142f), new Vector2(0.25f, 0.112f), new Vector2(0.45f, 0.098f), new Vector2(0.58f, 0.108f), new Vector2(0.70f, 0.128f), new Vector2(0.77f, 0.112f), new Vector2(0.81f, 0.05f), new Vector2(0.84f, 0.042f),
			}.Scaled(high), (t, a) => 1f + 0.11f * Mathf.Clamp01(1f - t * 1.5f) * Mathf.Sin(a * Mathf.PI * 2f * folds), 0.8f, 0.75f, yaw);
			// The head under its hood or crown.
			stone.Blob(Rock, P(0f, 0.905f, 0.012f), turn, stone.Far || plain ? 6 : 10, v => new Vector3(v.x * 0.052f, v.y * 0.072f, v.z * 0.058f + (v.z > 0.8f ? 0.012f : 0f)) * high);
			if (stone.Far)
			{
				return;
			}
			if ((seed & 1) == 0)
			{
				stone.Lathe(Trim, P(0f, 0.84f, -0.012f), plain ? 7 : 12, new[] { new Vector2(0f, 0.09f), new Vector2(0.06f, 0.078f), new Vector2(0.12f, 0.058f), new Vector2(0.155f, 0.004f) }.Scaled(high), (t, a) => Mathf.Cos((a - 0.25f) * Mathf.PI * 2f) > 0.6f ? 0.55f : 1f, 0.8f, 1f, yaw);
			}
			else
			{
				for (int k = 0; k < 7; k++)
				{
					float a = Mathf.PI * 2f * k / 7f;
					stone.Block(Trim, P(Mathf.Sin(a) * 0.05f, 0.975f, 0.01f + Mathf.Cos(a) * 0.055f), new Vector3(0.011f, 0.03f, 0.006f) * high, turn * Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), 0f);
				}
			}
			bool folded = seed % 3 == 0;
			for (int hand = -1; hand <= 1; hand += 2)
			{
				Vector3 shoulder = P(hand * 0.112f, 0.745f, 0f), elbow = P(hand * 0.155f, 0.575f, 0.045f), wrist = P(hand * (folded ? 0.012f : 0.05f), folded ? 0.655f : 0.60f, 0.15f);
				stone.Turned(Rock, new[] { shoulder, Vector3.Lerp(shoulder, elbow, 0.5f), elbow, wrist }, new[] { 0.042f * high, 0.040f * high, 0.043f * high, 0.052f * high }, plain ? 4 : 7, null, 0.9f);
				if (plain)
				{
					continue;
				}
				stone.Block(Rock, wrist + turn * new Vector3(0f, 0.01f, 0.02f) * high, new Vector3(0.018f, 0.024f, 0.014f) * high, turn, 0f);
			}
			switch (folded ? 3 : seed / 3 % 3)
			{
				case 0:
					// A sword, point down.
					stone.Block(Iron, P(0f, 0.34f, 0.165f), new Vector3(0.020f, 0.27f, 0.006f) * high, turn, 0f);
					stone.Block(Trim, P(0f, 0.62f, 0.165f), new Vector3(0.075f, 0.011f, 0.013f) * high, turn, 0f);
					stone.Post(Trim, P(0f, 0.62f, 0.165f), 0.09f * high, 0.012f * high, 6, 0f);
					break;
				case 1:
					// A bowl held before the breast.
					stone.Lathe(Trim, P(0f, 0.60f, 0.175f), 10, new[] { new Vector2(0f, 0.03f), new Vector2(0.02f, 0.04f), new Vector2(0.06f, 0.085f), new Vector2(0.065f, 0.07f), new Vector2(0.04f, 0.01f) }.Scaled(high));
					break;
				case 2:
					// A tablet.
					stone.Block(Trim, P(0f, 0.63f, 0.17f), new Vector3(0.075f, 0.10f, 0.012f) * high, turn * Quaternion.Euler(-10f, 0f, 0f), 0.006f * high);
					break;
			}
		}
	}
}
