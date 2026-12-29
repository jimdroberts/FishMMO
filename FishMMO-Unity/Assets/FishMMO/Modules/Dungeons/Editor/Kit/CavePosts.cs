#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The cave kit's corners and the rock left standing in the middle of its halls.</summary>
	internal static class CavePosts
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Rubble = DungeonSurface.Rubble;
		private const float Half = CaveRock.Half, Storey = CaveRock.Storey, Under = CaveRock.Under;
		/// <summary>The radius of a pillar where one storey of it stands on another.</summary>
		internal const float Neck = 0.5f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int h = 0; h < 4; h++)
			{
				var height = new BuiltWalls.Height(h);
				yield return Post(far, height, 0);
				yield return Post(far, height, 1);
				yield return Pillar(far, height, 0);
				yield return Pillar(far, height, 1);
			}
			yield return Stump(far, 0);
			yield return Stump(far, 1);
		}

		// ── Corners ───────────────────────────────────────────────────

		private static KitPiece Post(bool far, BuiltWalls.Height height, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Post + height.Index, $"Rock Corner {variant + 1} {height.Name}", variant == 0 ? 1f : 0.7f);
			int seed = 610 + variant * 13 + height.Index;
			Bend(m, height, (s, y) =>
			{
				float d = 0.8f * CaveWalls.Rock(s * 1.6f, y, seed) - 0.18f + 0.6f * CaveWalls.Lean(y, height);
				if (height.Foot)
				{
					// What fell off it leans against its foot.
					d = Mathf.Max(d, CaveRock.Boulder(s, y, new Vector3(0.38f + variant * 0.12f, 0.15f, -0.2f), 0.42f + variant * 0.12f, seed));
				}
				return d;
			}, 56, CaveWalls.Crease);
			return m.Piece;
		}

		/// <summary>
		/// A corner of rock from the plane x = 0 round to the plane z = 0. <paramref name="relief"/> is how far it stands out of
		/// an even round, by the metres along it and the height.
		/// </summary>
		internal static void Bend(Mason m, BuiltWalls.Height height, Func<float, float, float> relief, int triangles, float crease)
		{
			const int nu = 12;
			const float length = 0.88f;
			float[] ys = CaveRock.Steps(height.Foot ? CaveRock.Sunk : 0f, height.Top);
			int nv = ys.Length - 1, chord = m.Far ? 6 : 3;
			Vector3 Level(int i, float r)
			{
				// On the lines it shares it is a few straight pieces, as every other corner is.
				int low = i / chord * chord, high = Mathf.Min(nu, low + chord);
				Vector3 Point(int k)
				{
					float a = k * Mathf.PI * 0.5f / nu;
					return new Vector3(k == 0 ? 0f : -Mathf.Sin(a), 0f, k == nu ? 0f : -Mathf.Cos(a)) * r;
				}
				return Vector3.Lerp(Point(low), Point(high), (i - low) / (float)chord);
			}
			Vector3 P(int i, int j)
			{
				float y = ys[j], r = RockProfile.Wall(y, m.Far);
				bool rim = i == 0 || i == nu || j == 0 || j == nv;
				if (rim)
				{
					Vector3 level = Level(i, r);
					return new Vector3(level.x, y, level.z);
				}
				float s = i * length / nu, a = i * Mathf.PI * 0.5f / nu, loose = CaveRock.Smooth(0f, 0.3f, Mathf.Min(s, length - s));
				loose *= height.Foot ? 1f : CaveRock.Smooth(0f, 0.42f, y);
				loose *= height.Crown ? 1f : CaveRock.Smooth(0f, 0.42f, Storey - y);
				r = Mathf.Clamp(r + loose * relief(s, y), 0.3f, 1.2f);
				return new Vector3(-Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r);
			}
			Vector3 Light(int i, int j)
			{
				float y = ys[j], a = i * Mathf.PI * 0.5f / nu;
				bool joint = j == 0 && !height.Foot || j == nv && !height.Crown;
				return i == 0 ? new Vector3(0f, -RockProfile.WallSlope(y), -1f) : i == nu ? new Vector3(-1f, -RockProfile.WallSlope(y), 0f) : joint ? new Vector3(-Mathf.Sin(a), -RockProfile.WallSlope(0f), -Mathf.Cos(a)) : Vector3.zero;
			}
			// The paint runs on from the wall on its left and into the one on its right: somewhere between it has to jump, and it
			// does along the corner's nose.
			new CaveSheet(nu, nv, P, (i, j) => new Vector2(-Half - i * length / nu, ys[j]), (i, j) => i == 0 || i == nu ? CaveRock.Sample(ys[j]) : i % chord == 0, Light)
				.Thin(m.Far ? 16 : triangles, m.Far).Put(m, Wall, new Vector3(-1f, 0f, -1f), crease, true, at => at.x > nu * 0.5f, new Vector2(Half * 2f + length, 0f));
			float top = height.Top;
			// Seen from a floor above it, or from under it where it begins a storey up.
			for (int end = 0; end < 2; end++)
			{
				if (end == 0 ? height.Foot : height.Crown)
				{
					continue;
				}
				float y = end == 0 ? 0f : top;
				var lid = new List<Vector3> { new Vector3(0f, y, 0f) };
				for (int i = 0; i <= nu; i += chord)
				{
					Vector3 level = Level(i, RockProfile.Wall(0f));
					lid.Add(new Vector3(level.x, y, level.z));
				}
				m.Face(Wall, end == 0 ? Vector3.down : Vector3.up, Vector3.right, lid.ToArray());
			}
			const int faces = 3;
			const float Solid = 0.55f;
			for (int i = 0; i < faces; i++)
			{
				float a = i * Mathf.PI * 0.5f / faces, b = (i + 1) * Mathf.PI * 0.5f / faces, mid = (a + b) * 0.5f;
				Vector3 Q(float t, float y) => new Vector3(-Mathf.Sin(t) * Solid, y, -Mathf.Cos(t) * Solid);
				m.SolidFace(Q(a, 0f), Q(b, 0f), Q(b, top), Q(a, top), new Vector3(-Mathf.Sin(mid), 0f, -Mathf.Cos(mid)));
				if (!height.Crown)
				{
					m.SolidFace(Q(a, top), Q(b, top), new Vector3(0f, top, 0f), new Vector3(0f, top, 0f), Vector3.up);
				}
				// Closed from below too: there may be a hole in the floor beside it.
				m.SolidFace(Q(a, 0f), Q(b, 0f), Vector3.zero, Vector3.zero, Vector3.down);
			}
			if (!height.Crown)
			{
				// Its flat sides too, close under its top, where a flight beside it comes up to it.
				float under = top - 0.35f;
				m.SolidFace(new Vector3(0f, under, -Solid), new Vector3(0f, top, -Solid), new Vector3(0f, top, 0f), new Vector3(0f, under, 0f), Vector3.right);
				m.SolidFace(new Vector3(-Solid, under, 0f), new Vector3(-Solid, top, 0f), new Vector3(0f, top, 0f), new Vector3(0f, under, 0f), Vector3.forward);
			}
		}

		// ── Pillars ───────────────────────────────────────────────────

		private static KitPiece Pillar(bool far, BuiltWalls.Height height, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Pillar + height.Index, $"Rock Pillar {variant + 1} {height.Name}", variant == 0 ? 1f : 0.8f);
			int seed = 640 + variant * 9;
			Shaft(m, height, (u, y) =>
			{
				// Left standing where the rest was carried away: worn thin in the middle, spread at foot and head.
				float r = 0.3f + 0.6f * CaveWalls.Rock(u * 1.2f, y, seed);
				r += height.Foot ? 0.2f * CaveRock.Smooth(1.2f, 0f, y) : 0f;
				r += height.Crown ? 0.34f * CaveRock.Smooth(1.9f, 0.3f, Under - y) : 0f;
				return r;
			}, 120, CaveWalls.Crease);
			return m.Piece;
		}

		/// <summary>A relief that runs round something and meets itself again after <paramref name="length"/> metres.</summary>
		internal static float Round(Func<float, float> relief, float u, float length)
		{
			float over = CaveRock.Smooth(0.72f, 1f, u / length);
			return over <= 0f ? relief(u) : Mathf.Lerp(relief(u), relief(u - length), over);
		}

		/// <summary>A shaft of rock from floor to ceiling, <paramref name="radius"/> by the metres round it and the height.</summary>
		internal static void Shaft(Mason m, BuiltWalls.Height height, Func<float, float, float> radius, int triangles, float crease, DungeonSurface surface = Wall, float neck = Neck, int sides = 8)
		{
			const float length = 3.6f;
			float[] ys = CaveRock.Steps(height.Foot ? CaveRock.Sunk : 0f, height.Top);
			int nu = sides * 3, nv = ys.Length - 1, chord = m.Far && sides >= 8 ? 6 : 3;
			Vector3 Way(int i)
			{
				float a = i % nu * Mathf.PI * 2f / nu;
				return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			}
			float Loose(float y) => (height.Foot ? 1f : CaveRock.Smooth(0f, 0.7f, y)) * (height.Crown ? 1f : CaveRock.Smooth(0f, 0.7f, Storey - y));
			float R(int i, float y)
			{
				float u = i % nu * length / nu;
				return Mathf.Clamp(Mathf.Lerp(neck, Round(v => radius(v, y), u, length), Loose(y)), 0.12f, 0.93f);
			}
			bool Bent(float y) => Mathf.Abs(y / RockProfile.Step - Mathf.Round(y / RockProfile.Step)) < 0.01f;
			float Seam(float y)
			{
				// Where the sheet closes on itself its edge is straight between its samples.
				float low = Mathf.Floor(y / RockProfile.Step + 0.001f) * RockProfile.Step, high = Mathf.Min(ys[nv], low + RockProfile.Step);
				low = Mathf.Max(ys[0], low);
				return high <= low ? R(0, low) : Mathf.Lerp(R(0, low), R(0, high), (y - low) / (high - low));
			}
			new CaveSheet(nu, nv, (i, j) =>
			{
				if (j == 0 && !height.Foot || j == nv && !height.Crown || i > 0 && i < nu && (j == 0 || j == nv))
				{
					int low = i / chord * chord;
					Vector3 a = Way(low) * R(low, ys[j]), b = Way(low + chord) * R(low + chord, ys[j]);
					Vector3 on = Vector3.Lerp(a, b, (i - low) / (float)chord);
					return new Vector3(on.x, ys[j], on.z);
				}
				Vector3 p = Way(i) * (i == 0 || i == nu ? Seam(ys[j]) : R(i, ys[j]));
				return new Vector3(p.x, ys[j], p.z);
			}, (i, j) => new Vector2(i * 2.5f / nu, ys[j]), (i, j) => i == 0 || i == nu ? Bent(ys[j]) : i % chord == 0,
			(i, j) => i == 0 || i == nu ? Vector3.right : j == 0 && !height.Foot || j == nv && !height.Crown ? Way(i) : Vector3.zero).Thin(m.Far ? 32 : triangles, m.Far).Put(m, surface, Vector3.zero, crease, true, null, default, p => new Vector3(p.x, 0f, p.z));
			const int faces = 8;
			for (int i = 0; i < faces; i++)
			{
				float a = i * Mathf.PI * 2f / faces, b = (i + 1) * Mathf.PI * 2f / faces;
				Vector3 Q(float t, float y) => new Vector3(Mathf.Cos(t) * neck, y, Mathf.Sin(t) * neck);
				m.SolidFace(Q(a, 0f), Q(b, 0f), Q(b, height.Top), Q(a, height.Top), Q((a + b) * 0.5f, 0f));
			}
		}

		/// <summary>What is left of a pillar that broke: its foot, and the rest of it round about.</summary>
		private static KitPiece Stump(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.PillarBroken, $"Rock Stump {variant + 1}", variant == 0 ? 1f : 0.8f);
			const int nu = 24, up = 9, over = 4;
			const float length = 3.6f;
			int seed = 670 + variant * 5;
			float high = variant == 0 ? 1.25f : 0.8f;
			Vector3 P(int i, int j)
			{
				float a = i % nu * Mathf.PI * 2f / nu, u = i % nu * length / nu, t = Mathf.Min(1f, j / (float)up), inward = j <= up ? 1f : 1f - (j - up) / (float)over;
				// Broken aslant, higher on one side.
				float top = high + 0.35f * Mathf.Cos(a + 1f) + (far ? 0.12f : 0.3f) * (Round(v => RockProfile.Blocks(v * 1.6f, 2f, seed), u, length) - 0.5f);
				float y = Mathf.Lerp(-0.15f, top, t), r = 0.5f + 0.4f * Round(v => CaveWalls.Rock(v, y, seed), u, length) - 0.08f + 0.22f * CaveRock.Smooth(0.9f, 0f, y);
				y = j <= up ? y : Mathf.Lerp(high * 0.92f, y, inward) + (far ? 0f : 0.1f) * (CaveRock.Hash(i % nu / 3, j, seed) - 0.5f) * inward;
				r = Mathf.Min(r, 0.93f) * inward;
				return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
			}
			new CaveSheet(nu, up + over, (i, j) => i == 0 || i == nu ? Vector3.Lerp(P(0, j / 2 * 2), P(0, Mathf.Min(up + over, j / 2 * 2 + 2)), j % 2 * 0.5f) : P(i, j), (i, j) => new Vector2(i * 2.5f / nu, j * 0.14f), (i, j) => i == 0 || i == nu ? j % 2 == 0 : true)
				.Thin(far ? 50 : 110, far).Put(m, Wall, Vector3.zero, CaveWalls.Crease, true, null, default, p => new Vector3(p.x, 0.2f, p.z));
			for (int i = 0; i < 7; i++)
			{
				float a = m.Random.Range(0f, 6.28f), r = m.Random.Range(0.95f, 1.3f), size = m.Random.Range(0.2f, 0.55f);
				m.Lump(Rubble, new Vector3(Mathf.Cos(a) * r, size * 0.15f, Mathf.Sin(a) * r), size);
			}
			for (int i = 0; i < 8; i++)
			{
				float a = i * Mathf.PI * 0.25f, b = (i + 1) * Mathf.PI * 0.25f;
				Vector3 Q(float t, float y) => new Vector3(Mathf.Cos(t) * 0.55f, y, Mathf.Sin(t) * 0.55f);
				m.SolidFace(Q(a, 0f), Q(b, 0f), Q(b, high), Q(a, high), Q((a + b) * 0.5f, 0f));
				m.SolidFace(Q(a, high), Q(b, high), new Vector3(0f, high, 0f), new Vector3(0f, high, 0f), Vector3.up);
			}
			return m.Piece;
		}
	}
}
#endif
