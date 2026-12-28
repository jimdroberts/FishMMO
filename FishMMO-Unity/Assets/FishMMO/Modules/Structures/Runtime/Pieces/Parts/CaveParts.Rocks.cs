using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Cliffs and hills of raw rock, some with rooms cut into them. Their front looks to +z.</summary>
	internal static partial class CaveParts
	{
		/// <summary>Where the cut face of a cliff with a hall lies, and what is cut behind it.</summary>
		internal const float HallFace = -0.6f, HallWide = 6f, HallHigh = 4f, HallDeep = 6f, HallDoorWide = 1.7f, HallDoorHigh = 2.9f, HallWall = 1.3f;

		private static void Rocks(List<BuiltinPiece> list)
		{
			list.Add(CavePart.Adit, Facing.Any, "Adit Hill", b =>
			{
				// A hillside with a drift cut 6 m into it; three timber sets fit inside, the first at z = 2.6.
				var s = new Sculptor { Floor = -0.2f, Seed = 274 };
				Crag(s, 5.4f, 6.2f, -5.2f, 2.6f, 2.2f, 274, 0.55f);
				s.Block(V(0f, 0.9f, 1.2f), V(1.62f, 2.05f, 5.4f), 0.35f, default, 0.12f, true);
				s.Make(b, Surface.Rock, 0.34f, 4600, 1500, 260);
				s.Fill(b, V(-6.4f, -0.2f, -6.3f), V(6.4f, 2.0f, 4.0f));
				s.Fill(b, V(-6.4f, 3.0f, -6.3f), V(6.4f, 4.6f, 4.0f));
				// Trodden earth in the drift, whatever grows outside.
				b.Use(Surface.Earth);
				b.Box(-1.68f, -0.2f, -4.3f, 1.68f, 0.03f, 3.2f, 0f, 2, Faces.Bottom);
			});
			for (int i = 0; i < 3; i++)
			{
				int seed = 275 + i;
				list.Add(CavePart.Boulder, Facing.Any, "Cliff Boulder " + "ABC"[i], b =>
				{
					var s = new Sculptor { Floor = -0.3f, Seed = seed };
					StructureRandom random = new StructureRandom(seed, 3u);
					// A rounded lump with a few faces knocked flat by the fall.
					Vector3 size = V(random.Between(0.95f, 1.2f), random.Between(0.95f, 1.4f), random.Between(0.8f, 1.0f));
					s.Egg(V(0f, size.y * 0.42f, 0f), size, V(0f, 0f, random.Between(-14f, 14f)));
					s.Egg(V(random.Between(0.3f, 0.6f), 0.1f, random.Between(-0.4f, 0.4f)), size * 0.7f, default, 0.12f);
					for (int k = 0; k < 6; k++)
					{
						StructureMath.SinCos(k * 73f + seed * 31f, out float si, out float co);
						float out_ = random.Between(0.74f, 0.90f);
						s.Block(V(si * (size.x * out_ + 1f), size.y * random.Between(0.5f, 1.1f), co * (size.z * out_ + 1f)), V(2f, 3f, 1f), 0.03f, V(random.Between(-25f, 5f), k * 73f + seed * 31f, 0f), 0.05f, true);
					}
					s.Wear = 0.09f;
					s.WearScale = 1.6f;
					s.Make(b, Surface.Rock, 0.13f, 620, 240, 50);
					// Two bands: small ones are met at the hip by their upper half.
					s.Fill(b, V(-1.65f, -0.1f, -1.5f), V(1.65f, 0.9f, 1.5f), 0.3f, 3);
					s.Fill(b, V(-1.65f, 0.9f, -1.5f), V(1.65f, 1.6f, 1.5f), 0.3f, 3);
				});
			}
			list.Add(CavePart.CliffNiche, Facing.Any, "Cliff With Niche", b =>
			{
				// 11 m wide, 15 m high; the niche is 5.2 wide, 11.6 high and 2.6 deep for a figure of a king.
				var s = new Sculptor { Floor = -0.3f, Seed = 276 };
				Crag(s, 5.5f, 15f, -5.5f, 1.6f, 1.4f, 276, 0.7f);
				s.Block(V(0f, 5.0f, 1.4f), V(2.6f, 5.4f, 3.0f), 0.2f, default, 0.10f, true);
				s.Bone(V(0f, 9.3f, -0.1f), V(0f, 9.3f, 5f), 2.55f, 2.55f, 0.08f, true);
				s.Make(b, Surface.Rock, 0.42f, 5200, 1700, 300);
				s.Fill(b, V(-6.8f, -0.2f, -6.0f), V(6.8f, 2.2f, 3.0f));
				s.Fill(b, V(-6.8f, 2.2f, -6.0f), V(6.8f, 12f, 3.0f));
			});
			list.Add(CavePart.CliffHall, Facing.Any, "Cliff With Hall", b =>
			{
				// 16 m wide, 13 m high. The face is dressed flat, 11 m wide and 9 m high at z = -0.6; a door 1.7 × 2.9 leads through a wall 1.3 m thick into a hall 6 × 6 × 4 m.
				var s = new Sculptor { Floor = -0.3f, Seed = 277 };
				Crag(s, 8f, 13f, -11f, 1.2f, 1.6f, 277, 0.65f);
				s.Block(V(0f, 4.2f, HallFace + 4f), V(5.5f, 4.9f, 4f), 0.10f, default, 0.08f, true);
				float hall = HallFace - HallWall - HallDeep * 0.5f;
				s.Block(V(0f, HallHigh * 0.5f - 0.25f, hall), V(HallWide * 0.5f, HallHigh * 0.5f + 0.25f, HallDeep * 0.5f), 0.12f, default, 0.06f, true);
				s.Block(V(0f, HallDoorHigh * 0.5f - 0.25f, HallFace - 0.7f), V(HallDoorWide * 0.5f, HallDoorHigh * 0.5f + 0.25f, 1.6f), 0.05f, default, 0.04f, true);
				s.Make(b, Surface.Rock, 0.36f, 7600, 2400, 420);
				s.Fill(b, V(-9f, -0.2f, -12f), V(9f, 2.2f, 2.3f), 0.6f, 3);
				s.Fill(b, V(-9f, 2.2f, -12f), V(9f, 4.0f, 2.3f));
				s.Fill(b, V(-9f, 4.0f, -12f), V(9f, 9.0f, 2.3f));
				// The hall's floor is swept rock.
				b.Use(Surface.Flagstone);
				b.Box(-HallWide * 0.5f - 0.08f, -0.2f, HallFace - HallWall - HallDeep - 0.08f, HallWide * 0.5f + 0.08f, 0.03f, HallFace - HallWall + 0.05f, 0f, 0, Faces.Bottom);
				b.Box(-HallDoorWide * 0.5f - 0.05f, -0.2f, HallFace - HallWall, HallDoorWide * 0.5f + 0.05f, 0.03f, HallFace + 0.35f, 0f, 0, Faces.Bottom);
			});
			list.Add(CavePart.CliffWall, Facing.Any, "Bare Cliff", b =>
			{
				// 15 m wide, 17 m high, its face about z = 0.
				var s = new Sculptor { Floor = -0.3f, Seed = 278 };
				Crag(s, 7.5f, 17f, -5.5f, 0.2f, 1.2f, 278, 0.75f);
				s.Make(b, Surface.Rock, 0.46f, 5200, 1700, 300);
				s.Fill(b, V(-8.6f, -0.2f, -6.6f), V(8.6f, 2.2f, 1.4f));
				s.Fill(b, V(-8.6f, 2.2f, -6.6f), V(8.6f, 6.3f, 1.4f));
				// Halls hang here: the boxes follow the rock closely where people walk along it.
				s.Fill(b, V(-8.6f, 6.3f, -6.6f), V(8.6f, 8.2f, 1.4f), 0.35f);
				s.Fill(b, V(-8.6f, 8.2f, -6.6f), V(8.6f, 14f, 1.4f));
			});
			list.Add(CavePart.RockArch, Facing.Any, "Rock Arch", b =>
			{
				// A natural arch, 5 m clear and 5 m high under its middle.
				var s = new Sculptor { Floor = -0.4f, Wear = 0.22f, WearScale = 0.9f, Seed = 279, Blend = 0.8f };
				s.Curve(new[] { V(-4.4f, -0.5f, 0.2f), V(-3.9f, 2.6f, 0f), V(-2.2f, 5.9f, -0.2f), V(0.8f, 6.6f, 0f), V(3.2f, 4.9f, 0.2f), V(4.2f, 2.2f, 0f), V(4.5f, -0.5f, 0.1f) }, new[] { 2.0f, 1.35f, 1.10f, 0.95f, 1.15f, 1.35f, 2.1f }, 4);
				s.Block(V(-4.2f, 0.9f, 0.3f), V(1.5f, 1.3f, 1.4f), 0.4f, V(6f, 20f, 8f));
				s.Block(V(4.4f, 0.7f, -0.2f), V(1.4f, 1.1f, 1.5f), 0.4f, V(-5f, -15f, -6f));
				s.Make(b, Surface.Rock, 0.26f, 2900, 1000, 190);
				s.Fill(b, V(-6.7f, -0.2f, -3.0f), V(6.9f, 2.2f, 3.1f), 0.6f, 3);
				s.Fill(b, V(-6.7f, 2.2f, -2.4f), V(6.9f, 5.0f, 2.5f));
				s.Fill(b, V(-6.7f, 5.0f, -2.4f), V(6.9f, 7.2f, 2.5f));
			});
			list.Add(CavePart.Hollow, Facing.Any, "Hollow Hill", b =>
			{
				// A knoll with a cave in it: a crooked mouth 2.6 m wide, a round room 6.4 m across and 3.2 high about z = -2.6.
				var s = new Sculptor { Floor = -0.25f, Seed = 294 };
				Crag(s, 6.0f, 5.8f, -8.0f, 3.0f, 2.6f, 294, 0.6f);
				s.Egg(V(0f, 0.2f, -2.6f), V(3.3f, 3.2f, 3.3f), default, 0.3f, true);
				s.Bone(V(0f, 1.05f, -1f), V(-0.1f, 1.0f, 5f), 1.75f, 1.95f, 0.3f, true);
				s.Block(V(0f, 0.4f, 1.6f), V(1.45f, 1.3f, 3.2f), 0.3f, default, 0.3f, true);
				s.Egg(V(-2.6f, 0.2f, -3.6f), V(1.5f, 1.9f, 1.5f), default, 0.3f, true);
				s.Make(b, Surface.Rock, 0.34f, 6400, 2100, 340);
				// The foot of the back slope, nearer to what is seen than the rest needs to be.
				s.Fill(b, V(-7.4f, -0.2f, -9.8f), V(7.4f, 1.4f, -7.4f), 0.35f, 2);
				s.Fill(b, V(-7.4f, -0.2f, -9.2f), V(7.4f, 2.0f, 3.8f));
				s.Fill(b, V(-7.4f, 2.0f, -9.2f), V(7.4f, 3.4f, 3.8f));
				s.Fill(b, V(-7.4f, 3.4f, -9.2f), V(7.4f, 5.0f, 3.8f));
				// Bare earth inside: grass needs the sun.
				b.Use(Surface.Earth);
				b.Lathe(V(0f, 0f, -2.6f), new[] { new Vector2(3.9f, -0.15f), new Vector2(3.7f, 0.025f), new Vector2(0f, 0.045f) }, b.Sides(20));
				b.Lathe(V(-2.6f, 0f, -3.6f), new[] { new Vector2(1.9f, -0.15f), new Vector2(1.8f, 0.02f), new Vector2(0f, 0.03f) }, b.Sides(14));
				b.Hexa(new[] { V(-1.7f, -0.2f, 0f), V(1.7f, -0.2f, 0f), V(-1.7f, 0.025f, 0f), V(1.7f, 0.025f, 0f), V(-2.0f, -0.2f, 3.6f), V(2.0f, -0.2f, 3.6f), V(-1.6f, -0.02f, 3.2f), V(1.6f, -0.02f, 3.2f) }, 0f, 2, Faces.Bottom);
			});
			list.Add(CavePart.FacadeKing, Facing.Any, "Rock Tomb Relief", b =>
			{
				// A panel 3.4 m wide and 2.2 high for over a rock door: a winged sun between two lions.
				b.Use(Surface.Carved);
				b.Box(-1.75f, 0f, -0.1f, 1.75f, 2.2f, 0.06f, 0.02f, 0);
				b.Push(V(0f, 1.55f, 0.06f));
				SacredParts.Sign(b, Vector3.zero, 0, 0.34f, 0.07f);
				for (int k = -1; k <= 1 && b.Middling; k += 2) for (int i = 0; i < (b.Fine ? 9 : 4); i++) MonumentsParts.Stroke(b, V(k * 0.38f, 0.10f - 0.02f * i, 0f), V(k * (1.55f - 0.07f * i), 0.30f - 0.075f * i, 0f), 0.055f, 0.04f);
				b.Pop();
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 0.80f, 0.12f, 0.06f), default, V(k, 1f, 1f));
					var beast = new List<Vector2> { new Vector2(-0.70f, 0f), new Vector2(-0.56f, 0f), new Vector2(-0.50f, 0.34f), new Vector2(-0.30f, 0.42f), new Vector2(0.10f, 0.40f), new Vector2(0.16f, 0f), new Vector2(0.30f, 0f), new Vector2(0.32f, 0.5f), new Vector2(0.44f, 0.62f), new Vector2(0.60f, 0.62f), new Vector2(0.62f, 0.78f), new Vector2(0.50f, 0.98f), new Vector2(0.28f, 1.0f), new Vector2(0.12f, 0.80f), new Vector2(-0.10f, 0.70f), new Vector2(-0.55f, 0.72f), new Vector2(-0.72f, 0.55f) };
					b.Extrude(beast, 0f, 0.06f, 0.02f, -1, false);
					if (b.Middling) b.Tube(new[] { V(-0.70f, 0.62f, 0.03f), V(-0.92f, 0.50f, 0.03f), V(-0.88f, 0.85f, 0.03f) }, 0.03f, 5);
					b.Pop();
				}
			});
		}

		/// <summary>
		/// A mass of layered rock: half as wide as asked, from one depth to another, its edges leaning in towards the top and its
		/// layers pushed out and in by turns.
		/// </summary>
		private static void Crag(Sculptor s, float half, float high, float back, float front, float lean, int seed, float rough)
		{
			float middle = (back + front) * 0.5f, deep = (front - back) * 0.5f;
			float reach = (float)Math.Sqrt(half * half + high * high * 0.25f + deep * deep) + rough * 2f;
			s.Field(V(0f, high * 0.5f, middle), reach, p =>
			{
				float up = Math.Max(0f, Math.Min(1f, p.y / high));
				// Broad lumps, then ledges: the second noise is stretched flat.
				float push = rough * (1.5f * (Noise(p * 0.32f + V(seed, 0f, 0f), seed) - 0.5f) + 0.9f * (Noise(V(p.x * 0.30f, p.y * 1.15f, p.z * 0.30f), seed + 5) - 0.5f) + 0.35f * (Noise(p * 1.6f, seed + 9) - 0.5f)) * 2f;
				float shrink = lean * up * up + 0.10f * lean * up;
				float x = Math.Abs(p.x) - (half - shrink), z = Math.Abs(p.z - middle + shrink * 0.4f) - (deep - shrink * 0.6f), y = p.y - high * (0.82f + 0.36f * (Noise(V(p.x * 0.25f, 0f, p.z * 0.25f), seed + 2) - 0.5f));
				float outX = Math.Max(x, 0f), outY = Math.Max(y, 0f), outZ = Math.Max(z, 0f);
				float far = (float)Math.Sqrt(outX * outX + outY * outY + outZ * outZ) + Math.Min(0f, Math.Max(x, Math.Max(y, z)));
				return (far - push) * 0.75f;
			}, 0.01f);
		}
	}
}
