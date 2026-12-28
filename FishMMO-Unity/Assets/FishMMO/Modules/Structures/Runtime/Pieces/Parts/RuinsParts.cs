using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Ruins family, 1360 to 1399. Numbers are stored in designs: append, never renumber.</summary>
	public enum RuinsPart
	{
		Ivy = 1360, Drift = 1361, GreatDrift = 1362, Blocks = 1363, FallenWall = 1364, FallenStatue = 1365, StatueStump = 1366, YoungTree = 1367, Scrub = 1368, CharredBay = 1369,
		CharredHeap = 1370, Ash = 1371, DryWell = 1372, AqueductBay = 1373, SeatWedge = 1374, SeatStair = 1375, Mosaic = 1376, WallStub = 1377, BrokenArch = 1378, FallenHand = 1379,
		TimberHeap = 1380, BrickHeap = 1381, ChimneyStack = 1382,
	}

	/// <summary>What decay alone does not bring: things that fell whole, what grew over them, what a fire leaves, foundations.</summary>
	internal static class RuinsParts
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Growth(list);
			Fallen(list);
			Burnt(list);
			Works(list);
			Snapped.Twins(list, first,
				new Enum[] { RuinsPart.Drift, RuinsPart.GreatDrift, RuinsPart.Blocks, RuinsPart.FallenWall, RuinsPart.FallenStatue, RuinsPart.StatueStump, RuinsPart.YoungTree, RuinsPart.Scrub, RuinsPart.CharredBay, RuinsPart.CharredHeap, RuinsPart.Ash, RuinsPart.DryWell, RuinsPart.SeatWedge, RuinsPart.SeatStair, RuinsPart.Mosaic, RuinsPart.WallStub, RuinsPart.BrokenArch, RuinsPart.FallenHand, RuinsPart.TimberHeap, RuinsPart.BrickHeap, RuinsPart.ChimneyStack },
				Array.Empty<Enum>(),
				new Enum[] { RuinsPart.Ivy });
		}

		// ── What grew ──

		private static void Growth(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 2; i++)
			{
				int kind = i;
				list.Add(RuinsPart.Ivy, Facing.Any, "Ivy " + "AB"[i], b => Ivy(b, kind));
				list.Add(RuinsPart.Drift, Facing.Any, "Earth Drift " + "AB"[i], b => EarthDrift(b, kind));
				list.Add(RuinsPart.Scrub, Facing.Any, "Scrub " + "AB"[i], b => Scrub(b, kind));
				list.Add(RuinsPart.YoungTree, Facing.Any, "Young Tree " + "AB"[i], b => YoungTree(b, kind));
			}
			list.Add(RuinsPart.GreatDrift, Facing.Any, "Great Earth Drift", b =>
			{
				// 8 by 5 m and higher than a person: a hill that came in over a wall. Its steep side is at z = 0, the long one goes to +z.
				b.Use(Surface.Earth);
				int across = b.Fine ? 16 : b.Middling ? 9 : 5, along = b.Fine ? 12 : b.Middling ? 7 : 4;
				var net = new Vector3[across + 1, along + 1];
				for (int i = 0; i <= across; i++)
				{
					for (int k = 0; k <= along; k++)
					{
						float x = -4f + 8f * i / across, z = -0.6f + 5.6f * k / along;
						// Walked from the far end: the skin then looks up.
						net[i, along - k] = V(x + 0.3f * (Noise(V(x, 0f, z), 3) - 0.5f), GreatHigh(x, z), z);
					}
				}
				b.Net(net, 70f);
				for (int i = 0; i < 6; i++)
				{
					float x = -2.9f + 1.16f * i;
					b.SolidBetween(x - 0.58f, 0f, -0.3f, x + 0.58f, Math.Max(0.1f, GreatHigh(x, 0.9f) - 0.1f), 1.7f);
					b.SolidBetween(x - 0.58f, 0f, 1.7f, x + 0.58f, Math.Max(0.1f, GreatHigh(x, 2.6f) - 0.1f), 3.0f);
				}
			});
		}

		private static float GreatHigh(float x, float z)
		{
			float side = Math.Max(0f, 1f - x * x / 16.2f), rise = Sculptor.Ease(-0.6f, 0.6f, z), fall = 1f - Sculptor.Ease(0.5f, 5.0f, z);
			return -0.12f + (2.0f * side * rise * fall) * (0.82f + 0.36f * Noise(V(x * 0.45f, 0f, z * 0.45f), 8));
		}

		private static void Ivy(PieceBuilder b, int kind)
		{
			// Climbs a wall whose face is at z = 0: 2.4 m wide, some 3 high. Stems first, then leaves in overlapping plates.
			StructureRandom random = new StructureRandom(360 + kind, 5u);
			b.Use(Surface.Timber);
			int stems = 4;
			var at = new List<Vector3>();
			for (int i = 0; i < stems; i++)
			{
				float x = -0.55f + 0.36f * i, tall = random.Between(1.9f, 3.1f), lean = random.Between(-0.55f, 0.55f);
				var path = new List<Vector3>();
				for (int k = 0; k <= 5; k++)
				{
					float t = k / 5f;
					path.Add(V(x + lean * t + 0.10f * (float)Math.Sin(k * 2.1f + i), tall * t, 0.035f));
					if (k > 0) at.Add(path[k]);
				}
				if (b.Middling) b.Tube(path, 0.028f, 5, new[] { 1.4f, 1.1f, 0.9f, 0.7f, 0.5f, 0.2f });
			}
			b.Use(Surface.Leaves);
			int clumps = b.Fine ? 26 : b.Middling ? 16 : 8;
			for (int i = 0; i < clumps; i++)
			{
				Vector3 p = at[(i * 7 + kind) % at.Count] + V(random.Between(-0.36f, 0.36f), random.Between(-0.30f, 0.26f), 0f);
				float r = random.Between(0.16f, 0.34f) * (b.Fine ? 1f : 1.35f);
				b.Boulder(V(p.x, Math.Max(0.12f, p.y), 0.04f), V(r, r * 1.05f, 0.075f + 0.06f * random.Value()), 0.85f, b.Fine ? 4 : 3);
			}
		}

		private static void EarthDrift(PieceBuilder b, int kind)
		{
			// Low enough to walk over: 3.4 by 2.4 m, half a metre at its middle.
			b.Use(Surface.Earth);
			Heap(b, 0f, 0f, 1.75f, 1.25f, kind == 0 ? 0.42f : 0.34f, 361 + kind);
		}

		/// <summary>A low heap of earth with an uneven round outline that runs out flat into the ground.</summary>
		private static void Heap(PieceBuilder b, float x, float z, float rx, float rz, float high, int seed)
		{
			int around = b.Fine ? 20 : b.Middling ? 12 : 7, rings = b.Fine ? 6 : b.Middling ? 4 : 2;
			var net = new Vector3[around + 1, rings + 1];
			for (int i = 0; i <= around; i++)
			{
				StructureMath.SinCos(360f * (i % around) / around, out float s, out float c);
				float wide = 0.78f + 0.40f * Noise(V(s * 1.6f, 0.5f, c * 1.6f), seed);
				for (int k = 0; k <= rings; k++)
				{
					float r = 1f - k / (float)rings, px = x + s * r * rx * wide, pz = z + c * r * rz * wide, dome = (1f - r * r) * (1f - r * r);
					net[i, k] = V(px, -0.05f + high * dome * (k == rings ? 1f : 0.80f + 0.4f * Noise(V(px * 1.3f, 0f, pz * 1.3f), seed + 1)), pz);
				}
			}
			b.Net(net, 70f, true);
		}

		private static void Scrub(PieceBuilder b, int kind)
		{
			StructureRandom random = new StructureRandom(368 + kind, 5u);
			b.Use(Surface.Leaves);
			for (int i = 0; i < 6 + kind * 2; i++)
			{
				StructureMath.SinCos(i * 137f, out float s, out float c);
				float d = 0.20f * (float)Math.Sqrt(i), r = random.Between(0.20f, 0.36f);
				b.Boulder(V(s * d * 1.6f, r * 0.62f, c * d), V(r, r * 0.85f, r), 0.85f, b.Fine ? 5 : 3);
			}
			b.Use(Swatch.Leaf);
			for (int i = 0; i < 26 && b.Fine; i++)
			{
				StructureMath.SinCos(random.Between(0f, 360f), out float s, out float c);
				float d = random.Between(0.35f, 0.95f);
				Vector3 foot = V(s * d, -0.02f, c * d), tip = foot + V(s * 0.10f, random.Between(0.22f, 0.5f), c * 0.10f);
				b.Triangle(foot - V(0.016f, 0f, 0f), foot + V(0.016f, 0f, 0f), tip);
				b.Triangle(foot + V(0.016f, 0f, 0f), foot - V(0.016f, 0f, 0f), tip);
			}
		}

		private static void YoungTree(PieceBuilder b, int kind)
		{
			// Sown by a bird where a floor used to be: 4 to 5 m, its roots over the stones.
			StructureRandom random = new StructureRandom(367 + kind, 7u);
			b.Use(Surface.Timber);
			float tall = kind == 0 ? 3.0f : 2.3f;
			Vector3 fork = V(kind == 0 ? 0.18f : -0.22f, tall, 0.08f);
			b.Tube(b.Fine ? Smooth(new[] { V(0f, -0.2f, 0f), V(0.06f, tall * 0.35f, -0.05f), V(-0.04f, tall * 0.7f, 0.04f), fork }, 3) : new List<Vector3> { V(0f, -0.2f, 0f), V(0f, tall * 0.5f, 0f), fork }, 0.14f, b.Fine ? 9 : 6, b.Fine ? new[] { 1.8f, 1.25f, 1.1f, 1.02f, 0.97f, 0.92f, 0.88f, 0.82f, 0.76f, 0.7f } : new[] { 1.6f, 1f, 0.7f });
			for (int i = 0; i < 5 && b.Middling; i++)
			{
				StructureMath.SinCos(i * 72f + 20f, out float s, out float c);
				b.Limb(new[] { V(s * 0.06f, 0.42f, c * 0.06f), V(s * 0.38f, 0.12f, c * 0.38f), V(s * random.Between(0.7f, 1.1f), -0.08f, c * 0.9f) }, new[] { 0.10f, 0.075f, 0.03f }, 6);
			}
			var ends = new List<Vector3>();
			for (int i = 0; i < 6; i++)
			{
				StructureMath.SinCos(i * 137f, out float s, out float c);
				float reach = random.Between(0.7f, 1.25f);
				Vector3 from = V(fork.x * 0.9f, tall * (0.72f + 0.05f * i), fork.z), tip = from + V(s * reach, random.Between(0.5f, 1.1f), c * reach);
				b.Use(Surface.Timber);
				if (b.Middling) b.Limb(new[] { from, (from + tip) * 0.5f + V(0f, -0.08f, 0f), tip }, new[] { 0.07f, 0.045f, 0.015f }, 5);
				ends.Add(tip);
				ends.Add((from + tip) * 0.5f + V(0f, 0.25f, 0f));
			}
			ends.Add(fork + V(0f, 1.0f, 0f));
			b.Use(Surface.Leaves);
			foreach (Vector3 p in ends)
			{
				for (int n = 0; n < (b.Fine ? 2 : 1); n++)
				{
					float r = random.Between(0.40f, 0.64f) * (b.Fine ? 1f : 1.2f);
					b.Boulder(p + V(random.Between(-0.25f, 0.25f), random.Between(-0.12f, 0.25f), random.Between(-0.25f, 0.25f)), V(r, r * 0.68f, r), 0.8f, b.Fine ? 5 : 3);
				}
			}
			b.SolidBetween(-0.16f, 0f, -0.16f, 0.16f, tall, 0.16f);
		}

		// ── What fell ──

		/// <summary>A squared block lying as it fell.</summary>
		private static void Lying(PieceBuilder b, Vector3 at, Vector3 turn, Vector3 half, Surface surface)
		{
			b.Use(surface);
			b.Push(at, turn);
			b.Worn(-half.x, -half.y, -half.z, half.x, half.y, half.z, 0.035f, 0.035f, 0);
			b.Pop();
		}

		private static void Fallen(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(RuinsPart.Blocks, Facing.Any, "Fallen Blocks " + "ABC"[i], b =>
				{
					// Dressed blocks as they came down: the first flat, the others on and against it.
					StructureRandom random = new StructureRandom(363 + kind, 9u);
					int count = 5 + kind;
					for (int n = 0; n < count; n++)
					{
						StructureMath.SinCos(n * 137f + kind * 50f, out float s, out float c);
						float d = n == 0 ? 0f : 0.55f + 0.12f * n;
						var half = V(random.Between(0.26f, 0.46f), random.Between(0.16f, 0.24f), random.Between(0.20f, 0.30f));
						bool up = n == 1;
						Vector3 at = up ? V(0.14f, 0.55f, 0.06f) : V(s * d, half.y - 0.05f, c * d);
						Lying(b, at, up ? V(4f, 34f, 9f) : V(random.Between(-14f, 14f), random.Between(0f, 180f), random.Between(-16f, 16f)), half, n % 3 == 2 ? Surface.Carved : Surface.StoneTrim);
					}
					b.Use(Surface.Rock);
					for (int n = 0; n < 9 && b.Middling; n++)
					{
						StructureMath.SinCos(n * 97f, out float s, out float c);
						b.Boulder(V(s * 0.95f, 0.03f, c * 0.95f), V(random.Between(0.08f, 0.18f), 0.09f, 0.12f), 0.4f, b.Fine ? 4 : 3);
					}
					b.SolidBetween(-0.48f, 0f, -0.36f, 0.52f, 0.72f, 0.40f);
				});
			}
			list.Add(RuinsPart.FallenWall, Facing.Any, "Fallen Wall", b =>
			{
				// A piece of wall 3 m high that lay down in one: courses still in line, a window in it, cracked across the middle.
				for (int half = 0; half < 2; half++)
				{
					b.Push(V(half == 0 ? -0.86f : 0.92f, 0.30f, 0f), V(half == 0 ? 3f : -4f, half == 0 ? -4f : 5f, half == 0 ? 7f : -8f));
					b.Push(Vector3.zero, V(90f, 0f, 0f));
					b.Use(Surface.Stone);
					var line = half == 0
						? new List<Vector2> { new Vector2(-0.85f, -1.45f), new Vector2(0.80f, -1.45f), new Vector2(0.86f, -0.6f), new Vector2(0.45f, -0.6f), new Vector2(0.45f, 0.5f), new Vector2(0.80f, 0.5f), new Vector2(0.84f, 1.0f), new Vector2(0.3f, 1.25f), new Vector2(-0.2f, 1.10f), new Vector2(-0.55f, 1.50f), new Vector2(-0.95f, 1.2f), new Vector2(-0.8f, 0.3f) }
						: new List<Vector2> { new Vector2(-0.80f, -1.40f), new Vector2(0.55f, -1.45f), new Vector2(0.9f, -0.9f), new Vector2(0.7f, 0.1f), new Vector2(0.98f, 0.7f), new Vector2(0.4f, 1.05f), new Vector2(-0.3f, 0.9f), new Vector2(-0.84f, 1.1f), new Vector2(-0.80f, 0.5f), new Vector2(-0.40f, 0.5f), new Vector2(-0.40f, -0.6f), new Vector2(-0.84f, -0.6f) };
					b.Extrude(line, -0.24f, 0.24f, 0.03f, 0);
					b.Pop();
					b.Pop();
				}
				StructureRandom random = b.Random;
				for (int i = 0; i < (b.Middling ? 8 : 3); i++) Lying(b, V(random.Between(-1.8f, 1.8f), 0.08f, (i % 2 == 0 ? 1f : -1f) * random.Between(1.45f, 1.9f)), V(random.Between(-15f, 15f), random.Between(0f, 180f), 8f), V(0.22f, 0.13f, 0.15f), Surface.StoneTrim);
				b.SolidBetween(-1.65f, 0f, -1.35f, 1.65f, 0.52f, 1.05f);
			});
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				var look = kind == 0 ? new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 0.2f, Mantle = true, Seed = 365 } : kind == 1 ? new StatueLook { Pose = StatuePose.Praying, Hat = StatueHat.Diadem, Hair = StatueHair.Long, Woman = true, Seed = 366 } : new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Helm, Robe = false, Armour = true, Seed = 367 };
				list.Add(RuinsPart.FallenStatue, Facing.Any, new[] { "Fallen Statue King", "Fallen Statue Lady", "Fallen Statue Knight" }[i], b =>
				{
					// Twice life size, on its side, broken at the knees; the lower half has sunk into the ground.
					Statues.Person(b, Surface.Carved, look, V(-1.75f, -0.10f, 0.0f), kind == 1 ? V(0f, 28f, -80f) : V(0f, -36f, -80f), 1.9f);
					StructureRandom random = b.Random;
					for (int n = 0; n < 5; n++) Lying(b, V(-2.0f - 0.25f * (n % 3), 0.10f, -0.7f + 0.36f * n), V(random.Between(-20f, 20f), random.Between(0f, 90f), 12f), V(0.20f, 0.15f, 0.17f), Surface.Carved);
					b.Use(Surface.Earth);
					Heap(b, -1.5f, 0f, 1.5f, 1.2f, 0.34f, 365);
					b.SolidBetween(-1.4f, 0f, -0.55f, 1.9f, 0.62f, 0.55f);
				});
				list.Add(RuinsPart.StatueStump, Facing.Any, new[] { "Statue Stump King", "Statue Stump Lady", "Statue Stump Knight" }[i], b =>
				{
					Statues.Person(b, Surface.Carved, new StatueLook { Pose = look.Pose, Hat = look.Hat, Robe = look.Robe, Armour = look.Armour, Woman = look.Woman, Mantle = look.Mantle, Seed = look.Seed, Detail = 0.6f, Until = kind == 2 ? 0.52f : 0.66f }, Vector3.zero, 0f, 1.9f);
					b.SolidBetween(-0.42f, 0f, -0.36f, 0.42f, 1.2f, 0.36f);
				});
			}
			list.Add(RuinsPart.FallenHand, Facing.Any, "Colossal Hand", b =>
			{
				// The hand of a colossus, half in the ground, fingers up: 2.4 m from the wrist to the tips.
				var s = new Sculptor { Floor = -0.3f, Wear = 0.02f, WearScale = 2.4f, Seed = 379, Blend = 0.10f };
				s.At(V(0f, 0f, 0f), V(-24f, 0f, 9f));
				s.Bone(V(0f, -0.9f, 0f), V(0f, 0.15f, 0f), 0.42f, 0.40f);
				s.Block(V(0.02f, 0.72f, 0f), V(0.56f, 0.52f, 0.24f), 0.17f);
				for (int i = 0; i < 4; i++)
				{
					float x = -0.42f + 0.29f * i, reach = new[] { 0.86f, 1.04f, 0.98f, 0.70f }[i], bend = 0.10f + 0.10f * i;
					// The ring finger is broken off at its first joint.
					if (i == 2) s.Bone(V(x, 1.12f, 0f), V(x + 0.01f, 1.42f, 0.05f), 0.145f, 0.135f, 0.05f);
					else s.Limb(new[] { V(x, 1.12f, 0f), V(x * 1.05f, 1.12f + reach * 0.48f, bend), V(x * 1.06f, 1.12f + reach * 0.80f, bend * 2.6f), V(x * 1.06f, 1.12f + reach, bend * 4.2f) }, new[] { 0.15f, 0.14f, 0.13f, 0.10f }, 0.05f);
				}
				s.Limb(new[] { V(-0.46f, 0.42f, 0.10f), V(-0.82f, 0.82f, 0.28f), V(-0.90f, 1.22f, 0.40f) }, new[] { 0.21f, 0.17f, 0.12f });
				s.End();
				s.Make(b, Surface.Carved, 0.055f, 2200, 760, 130);
				b.Use(Surface.Earth);
				Heap(b, 0f, 0f, 1.75f, 1.5f, 0.36f, 379);
				b.SolidBetween(-0.75f, 0f, -0.75f, 0.70f, 2.0f, 0.42f);
			});
			list.Add(RuinsPart.BrokenArch, Facing.Any, "Broken Arch", b =>
			{
				// One pier with the beginning of its arch, stones hanging by the mortar's last goodwill; the other pier is a stump.
				const float half = 1.7f, spring = 2.7f;
				b.Use(Surface.Stone);
				b.Worn(half, -0.1f, -0.45f, half + 1.0f, spring, 0.45f, 0.02f, 0.04f, 0, Faces.Bottom);
				b.Extrude(new List<Vector2> { new Vector2(half + 0.1f, spring - 0.02f), new Vector2(half + 1.0f, spring - 0.02f), new Vector2(half + 1.0f, spring + 1.9f), new Vector2(half + 0.62f, spring + 2.15f), new Vector2(half + 0.40f, spring + 1.75f), new Vector2(half + 0.02f, spring + 1.85f), new Vector2(half - 0.10f, spring + 0.9f) }, -0.40f, 0.40f, 0.02f, 0);
				b.Worn(-half - 1.0f, -0.1f, -0.45f, -half, 1.15f, 0.45f, 0.05f, 0.04f, 0, Faces.Bottom);
				Lying(b, V(-half - 0.6f, 1.30f, 0.05f), V(3f, 12f, -4f), V(0.32f, 0.17f, 0.30f), Surface.Stone);
				b.Use(Surface.StoneTrim);
				for (int i = 0; i < 6; i++)
				{
					float a0 = 90f - i * 13f, a1 = a0 - 12.4f;
					StructureMath.SinCos(a0, out float s0, out float c0);
					StructureMath.SinCos(a1, out float s1, out float c1);
					float r1 = half + 0.42f;
					b.Hexa(new[] { V(s1 * half, spring + c1 * half, -0.47f), V(s0 * half, spring + c0 * half, -0.47f), V(s1 * r1, spring + c1 * r1, -0.47f), V(s0 * r1, spring + c0 * r1, -0.47f), V(s1 * half, spring + c1 * half, 0.47f), V(s0 * half, spring + c0 * half, 0.47f), V(s1 * r1, spring + c1 * r1, 0.47f), V(s0 * r1, spring + c0 * r1, 0.47f) }, 0.025f, 0);
				}
				b.Box(half - 0.07f, spring - 0.16f, -0.52f, half + 1.07f, spring, 0.52f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(half, 0f, -0.45f, half + 1.0f, spring + 1.6f, 0.45f);
				b.SolidBetween(-half - 1.0f, 0f, -0.45f, -half, 1.4f, 0.45f);
			});
			list.Add(RuinsPart.TimberHeap, Facing.Any, "Timber Heap", b =>
			{
				// Rafters, boards and a door in a heap: a house that fell in on itself.
				StructureRandom random = new StructureRandom(380, 5u);
				for (int i = 0; i < 11; i++)
				{
					float yaw = random.Between(0f, 180f), y = 0.10f + 0.075f * i, half = random.Between(0.8f, 1.6f);
					StructureMath.SinCos(yaw, out float s, out float c);
					Vector3 at = V(random.Between(-0.35f, 0.35f), y, random.Between(-0.35f, 0.35f)), way = V(s * half, random.Between(-0.18f, 0.18f) - (i > 6 ? 0.22f : 0f), c * half);
					b.Use(i % 3 == 0 ? Surface.Planks : Surface.Timber);
					b.Beam(at - way, at + way, i % 3 == 0 ? 0.26f : 0.16f, i % 3 == 0 ? 0.045f : 0.16f, V(0f, 1f, 0f), 0.012f);
				}
				b.Use(Surface.Thatch);
				b.Drift(-1.2f, -0.9f, 1.0f, 0.9f, -0.05f, 0.5f, b.Fine ? 6 : 3);
				b.SolidBetween(-0.85f, 0f, -0.75f, 0.85f, 0.85f, 0.75f);
			});
			list.Add(RuinsPart.BrickHeap, Facing.Any, "Brick Heap", b =>
			{
				StructureRandom random = new StructureRandom(381, 5u);
				// Mortar dust and earth inside, loose bricks all over it, each lying its own way.
				b.Use(Surface.Earth);
				Heap(b, 0f, 0f, 1.45f, 1.15f, 0.62f, 381);
				b.Use(Surface.Brick);
				for (int i = 0; i < (b.Fine ? 120 : b.Middling ? 50 : 16); i++)
				{
					StructureMath.SinCos(random.Between(0f, 360f), out float s, out float c);
					float d = (float)Math.Sqrt(random.Value());
					float y = 0.66f * (1f - d * d) * (1f - d * 0.25f) + 0.01f;
					b.Push(V(s * d * 1.25f, y, c * d * 0.98f), V(random.Between(-30f, 30f), random.Between(0f, 180f), random.Between(-30f, 30f)));
					float size = b.Fine ? 1.15f : b.Middling ? 1.6f : 2.4f;
					b.Box(-0.12f * size, -0.04f * size, -0.06f * size, 0.12f * size, 0.04f * size, 0.06f * size, 0f);
					b.Pop();
				}
				b.SolidBetween(-0.75f, 0f, -0.6f, 0.75f, 0.55f, 0.6f);
			});
		}

		// ── What a fire leaves ──

		private static void Burnt(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(RuinsPart.CharredBay, Facing.Any, "Charred Bay " + "ABC"[i], b =>
				{
					// 2 m of a timber wall after the fire: the stone sill, posts burnt to points, a rail, boards that stopped halfway.
					StructureRandom random = new StructureRandom(369 + kind, 5u);
					b.Use(Surface.Stone);
					b.Worn(-1f, -0.1f, -0.16f, 1f, 0.34f, 0.16f, 0.01f, 0.02f, 0, Faces.Bottom);
					b.Use(Surface.Tarred);
					b.Box(-1f, 0.33f, -0.10f, 1f, 0.48f, 0.10f, 0f, 0);
					for (int p = 0; p < 3; p++)
					{
						float x = -0.88f + 0.88f * p, tall = new[,] { { 2.7f, 1.3f, 2.1f }, { 1.1f, 2.9f, 0.9f }, { 0.8f, 1.6f, 1.15f } }[kind, p];
						Vector3 lean = V(random.Between(-0.06f, 0.06f), 0f, random.Between(-0.05f, 0.05f));
						float w = 0.085f;
						b.Hexa(new[] { V(x - w, 0.46f, -w), V(x + w, 0.46f, -w), V(x - w * 0.8f, tall, -w * 0.8f) + lean, V(x + w * 0.5f, tall - 0.14f, -w * 0.8f) + lean, V(x - w, 0.46f, w), V(x + w, 0.46f, w), V(x - w * 0.5f, tall - 0.08f, w * 0.7f) + lean, V(x + w * 0.4f, tall - 0.22f, w * 0.6f) + lean }, 0.012f, 1);
					}
					if (kind != 2)
					{
						float x0 = kind == 0 ? -0.86f : 0.02f;
						b.Beam(V(x0, 1.02f, 0f), V(x0 + (kind == 0 ? 0.86f : 0.70f), kind == 0 ? 1.04f : 0.92f, 0f), 0.12f, 0.12f, V(0f, 1f, 0f), 0.01f);
					}
					for (int n = 0; n < 7 && b.Middling; n++)
					{
						if (random.Chance(0.35f)) continue;
						float x = -0.80f + 0.25f * n, tall = random.Between(0.25f, 0.95f);
						b.Hexa(new[] { V(x, 0.46f, 0.02f), V(x + 0.22f, 0.46f, 0.02f), V(x + 0.03f, 0.46f + tall, 0.02f), V(x + 0.19f, 0.46f + tall * 0.7f, 0.02f), V(x, 0.46f, 0.06f), V(x + 0.22f, 0.46f, 0.06f), V(x + 0.03f, 0.46f + tall, 0.06f), V(x + 0.19f, 0.46f + tall * 0.7f, 0.06f) }, 0.006f, 1);
					}
					b.SolidBetween(-1f, 0f, -0.16f, 1f, 1.1f, 0.16f);
				}).Joins = true;
			}
			list.Add(RuinsPart.CharredHeap, Facing.Any, "Charred Heap", b =>
			{
				StructureRandom random = new StructureRandom(370, 5u);
				b.Use(Swatch.Soot);
				b.Drift(-1.5f, -1.2f, 1.5f, 1.2f, -0.05f, 0.34f, b.Fine ? 6 : 3);
				b.Use(Surface.Tarred);
				for (int i = 0; i < 9; i++)
				{
					float yaw = random.Between(0f, 180f), half = random.Between(0.7f, 1.5f);
					StructureMath.SinCos(yaw, out float s, out float c);
					Vector3 at = V(random.Between(-0.4f, 0.4f), 0.20f + 0.05f * i, random.Between(-0.4f, 0.4f)), way = V(s * half, random.Between(-0.15f, 0.15f), c * half);
					b.Round(at - way, at + way, 0.085f, 0.05f, 6);
				}
				b.SolidBetween(-0.75f, 0f, -0.65f, 0.75f, 0.6f, 0.65f);
			});
			list.Add(RuinsPart.Ash, Facing.Any, "Ash Floor", b =>
			{
				// Four metres square of ash and burnt boards, flat enough to walk on.
				b.Use(Swatch.Soot);
				b.Drift(-2f, -2f, 2f, 2f, -0.02f, 0.10f, b.Fine ? 8 : 4);
				StructureRandom random = new StructureRandom(371, 5u);
				b.Use(Surface.Tarred);
				for (int i = 0; i < 9 && b.Middling; i++)
				{
					float x = -1.5f + 0.38f * i, z0 = random.Between(-1.6f, -0.2f), z1 = z0 + random.Between(0.6f, 1.7f);
					b.Box(x, 0.02f, z0, x + 0.24f, 0.085f + 0.004f * i, z1, 0.01f, 2, Faces.Bottom);
				}
			});
			list.Add(RuinsPart.ChimneyStack, Facing.Any, "Lone Chimney", b =>
			{
				// The hearth's mouth below, the flue narrowing over it: fire does not burn stone. 5.6 m, open towards +z.
				b.Use(Surface.Stone);
				b.Worn(-0.95f, -0.1f, -0.75f, -0.58f, 1.30f, 0.45f, 0.02f, 0.03f, 0, Faces.Bottom);
				b.Worn(0.58f, -0.1f, -0.75f, 0.95f, 1.30f, 0.45f, 0.02f, 0.03f, 0, Faces.Bottom);
				b.Box(-0.60f, -0.1f, -0.75f, 0.60f, 1.30f, -0.45f, 0f, 0, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Worn(-1.02f, 1.26f, -0.78f, 1.02f, 1.56f, 0.54f, 0.02f, 0.03f, 0);
				b.Use(Surface.Stone);
				Vector3[] Ring(float y, float x, float z0, float z1) => new[] { V(-x, y, z1), V(x, y, z1), V(x, y, z0), V(-x, y, z0) };
				b.Loft(new List<Vector3[]> { Ring(1.54f, 0.95f, -0.75f, 0.42f), Ring(2.5f, 0.55f, -0.75f, 0.0f), Ring(4.9f, 0.50f, -0.74f, -0.04f) }, false, false, 20f);
				b.Extrude(new List<Vector2> { new Vector2(-0.50f, 4.88f), new Vector2(0.50f, 4.88f), new Vector2(0.50f, 5.2f), new Vector2(0.22f, 5.28f), new Vector2(0.1f, 5.62f), new Vector2(-0.28f, 5.70f), new Vector2(-0.50f, 5.55f) }, -0.74f, -0.04f, 0.02f, 0);
				b.Use(Swatch.Soot);
				b.Quad(V(-0.58f, 0f, -0.44f), V(0.58f, 0f, -0.44f), V(0.58f, 1.27f, -0.44f), V(-0.58f, 1.27f, -0.44f));
				b.Drift(-0.55f, -0.44f, 0.55f, 0.6f, 0f, 0.10f, 4);
				b.SolidBetween(-0.95f, 0f, -0.75f, 0.95f, 1.5f, 0.45f);
				b.SolidBetween(-0.6f, 1.5f, -0.75f, 0.6f, 5.4f, 0.1f);
			});
		}

		// ── Old works ──

		private static void Works(List<BuiltinPiece> list)
		{
			list.Add(RuinsPart.DryWell, Facing.Any, "Dry Well", b =>
			{
				StructureRandom random = new StructureRandom(372, 5u);
				int stones = 14;
				for (int i = 0; i < stones; i++)
				{
					// A gap where somebody took the stones for a wall.
					bool gone = i >= 2 && i <= 4;
					for (int row = 0; row < (gone ? 1 : 3); row++)
					{
						if (row == 2 && i % 4 == 1) continue;
						b.Push(V(0f, row * 0.27f, 0f), V(0f, (i + row * 0.5f) * 360f / stones, 0f));
						b.Use(row == 2 ? Surface.StoneTrim : Surface.Stone);
						b.Worn(-0.235f, row == 0 ? -0.08f : 0.005f, 0.80f, 0.235f, 0.265f, 1.12f + (row == 2 ? 0.05f : 0f), 0.02f, 0.03f, 0);
						b.Pop();
					}
				}
				b.Use(Swatch.Soot);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.84f, 0.03f), new Vector2(0f, 0.03f) }, 14);
				b.Use(Surface.Timber);
				b.Box(-1.42f, -0.1f, -0.09f, -1.24f, 1.95f, 0.09f, 0.015f, 1);
				b.Hexa(new[] { V(1.24f, -0.1f, -0.09f), V(1.42f, -0.1f, -0.09f), V(1.24f, 0.62f, -0.09f), V(1.42f, 0.85f, -0.09f), V(1.24f, -0.1f, 0.09f), V(1.42f, -0.1f, 0.09f), V(1.24f, 0.70f, 0.09f), V(1.42f, 0.95f, 0.09f) }, 0.01f, 1);
				b.Beam(V(-1.33f, 1.80f, 0f), V(1.10f, 0.72f, 0.42f), 0.13f, 0.13f, V(0f, 1f, 0f), 0.012f);
				b.Use(Surface.Rope);
				b.RopeLine(V(-0.5f, 1.42f, 0.13f), V(-0.42f, 0.85f, 0.62f), 0.05f, 0.022f, 5);
				for (int i = 0; i < 12; i++)
				{
					StructureMath.SinCos(i * 30f, out float s, out float c);
					b.Solid(V(s * 0.97f, 0.4f, c * 0.97f), V(0.54f, 0.8f, 0.32f), 0f, i * 30f);
				}
				b.SolidBetween(-0.8f, 0f, -0.8f, 0.8f, 0.5f, 0.8f);
				b.SolidBetween(-1.42f, 0f, -0.09f, -1.24f, 1.95f, 0.09f);
				b.SolidBetween(1.24f, 0f, -0.09f, 1.42f, 0.8f, 0.09f);
			});
			BuiltinPiece bay = list.Add(RuinsPart.AqueductBay, Facing.Any, "Aqueduct Bay", Aqueduct);
			bay.Joins = true;
			bay.Ruin = b => { Aqueduct(b); Snapped.Above(b, 4.6f, 1.15f, 90f, 0.25f); };
			for (int i = 0; i < 2; i++)
			{
				bool stair = i == 1;
				BuiltinPiece seat = list.Add(stair ? RuinsPart.SeatStair : RuinsPart.SeatWedge, Facing.Any, stair ? "Theatre Stair" : "Theatre Seats", b => Seats(b, stair));
				seat.Ruin = b => { Seats(b, stair); Snapped.Above(b, 1.15f, 0.12f, stair ? -40f : 35f, 0.3f); };
			}
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(RuinsPart.WallStub, Facing.Any, "Wall Stub " + "ABC"[i], b =>
				{
					// 2 m of a wall that was carried off stone by stone; both ends the same height, so lengths run on.
					var line = new List<Vector2> { new Vector2(-1f, -0.1f), new Vector2(1f, -0.1f), new Vector2(1f, 0.52f) };
					float[][] tops = { new[] { 0.56f, 0.84f, 0.84f, 0.60f }, new[] { 0.98f, 1.30f, 1.02f, 0.72f }, new[] { 0.52f, 0.34f, 0.32f, 0.50f } };
					for (int n = 0; n < 4; n++)
					{
						float x = 0.72f - 0.48f * n;
						line.Add(new Vector2(x + 0.12f, tops[kind][n]));
						line.Add(new Vector2(x - 0.12f, tops[kind][n] - 0.02f));
					}
					line.Add(new Vector2(-1f, 0.52f));
					b.Use(Surface.Stone);
					b.Extrude(line, -0.28f, 0.28f, 0f, 0);
					b.Use(Surface.StoneTrim);
					StructureRandom random = new StructureRandom(377 + kind, 5u);
					for (int n = 0; n < 4 && b.Middling; n++)
					{
						if (random.Chance(0.3f)) continue;
						float x = 0.72f - 0.48f * n;
						b.Push(V(x, tops[kind][n] + 0.05f, random.Between(-0.08f, 0.08f)), V(random.Between(-5f, 5f), random.Between(-12f, 12f), random.Between(-5f, 5f)));
						b.Worn(-0.18f, -0.09f, -0.20f, 0.18f, 0.09f, 0.20f, 0.02f, 0.03f, 0);
						b.Pop();
					}
					b.SolidBetween(-1f, 0f, -0.28f, 1f, kind == 0 ? 0.8f : kind == 1 ? 1.1f : 0.45f, 0.28f);
				}).Joins = true;
			}
			list.Add(RuinsPart.Mosaic, Facing.Any, "Mosaic Floor", b =>
			{
				// 4 by 4 m: a wave round the edge, a sun in the middle, patches gone down to the mortar.
				b.Use(Surface.Earth);
				b.Box(-2f, -0.1f, -2f, 2f, 0.035f, 2f, 0f, 0, Faces.Bottom);
				StructureRandom random = new StructureRandom(376, 5u);
				int n = b.Fine ? 26 : b.Middling ? 13 : 5;
				float size = 4f / n;
				for (int i = 0; i < n; i++)
				{
					for (int k = 0; k < n; k++)
					{
						float x = -2f + (i + 0.5f) * size, z = -2f + (k + 0.5f) * size, edge = Math.Max(Math.Abs(x), Math.Abs(z)), r = (float)Math.Sqrt(x * x + z * z);
						if (Noise(V(x * 0.7f, 0f, z * 0.7f), 12) > 0.62f || Noise(V(x * 2.2f, 0f, z * 2.2f), 14) > 0.80f) continue;
						float a = (float)(Math.Atan2(x, z) * 180.0 / Math.PI), ray = Math.Abs(((a + 360f) % 30f) - 15f) / 15f;
						Swatch colour = edge > 1.84f ? Swatch.Red : edge > 1.55f ? ((int)Math.Floor((x + z + 8f) / (size * 1.9f)) % 2 == 0 ? Swatch.Blue : Swatch.Cream) : edge > 1.45f ? Swatch.Red : r < 0.42f ? Swatch.FlowerYellow : r < 0.95f + 0.38f * ray && r > 0.5f ? (ray > 0.45f ? Swatch.FlowerYellow : Swatch.Red) : r < 1.42f && r > 1.32f ? Swatch.Blue : Swatch.Cream;
						b.Use(colour);
						float h = size * 0.47f, y = 0.05f + random.Between(-0.004f, 0.004f);
						b.Quad(V(x - h, y, z + h), V(x + h, y, z + h), V(x + h, y, z - h), V(x - h, y, z - h));
					}
				}
			});
		}

		private static void Aqueduct(PieceBuilder b)
		{
			// 5 m along x, half a pier at each end, 8 m to the channel's rim. Lower arch, a string course, three small arches, the channel.
			const float deep = 0.75f, spring = 2.9f, half = 1.75f;
			b.Use(Surface.Stone);
			b.ArchedWall(-2.5f, 2.5f, 5.25f, half, spring, half, -deep, deep, false, b.Fine ? 14 : b.Middling ? 9 : 5);
			b.Use(Surface.StoneTrim);
			b.ArchStones(half, spring, half, 0.42f, -deep - 0.05f, deep + 0.05f, b.Middling ? 15 : 7, false, 0.02f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(k > 0 ? half - 0.10f : -2.5f, spring - 0.24f, -deep - 0.12f, k > 0 ? 2.5f : -half + 0.10f, spring, deep + 0.12f, 0f, 0);
				b.Box(k > 0 ? half - 0.08f : -2.5f, -0.1f, -deep - 0.16f, k > 0 ? 2.5f : -half + 0.08f, 0.5f, deep + 0.16f, 0f, 0, Faces.Bottom);
			}
			b.Box(-2.5f, 5.22f, -deep - 0.10f, 2.5f, 5.46f, deep + 0.10f, 0f, 0);
			b.Use(Surface.Stone);
			for (int i = 0; i < 3; i++)
			{
				b.Push(V(-1.6667f + 1.6667f * i, 5.45f, 0f));
				b.ArchedWall(-0.83335f, 0.83335f, 1.75f, 0.52f, 0.78f, 0.52f, -deep + 0.15f, deep - 0.15f, false, b.Fine ? 9 : 5);
				b.Pop();
			}
			b.Use(Surface.StoneTrim);
			b.Box(-2.5f, 7.18f, -deep, 2.5f, 7.42f, deep, 0f, 0);
			b.Use(Surface.Stone);
			b.Box(-2.5f, 7.40f, -deep + 0.05f, 2.5f, 8.05f, -deep + 0.36f, 0f, 0);
			b.Box(-2.5f, 7.40f, deep - 0.36f, 2.5f, 8.05f, deep - 0.05f, 0f, 0);
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? half : -2.5f, 0f, -deep, k > 0 ? 2.5f : -half, 5.2f, deep);
			b.SolidBetween(-2.5f, 5.2f, -deep, 2.5f, 8f, deep);
		}

		private static void Seats(PieceBuilder b, bool stair)
		{
			// A twelfth of a ring, its middle towards +z: five rows of seats 0.4 high, 0.8 deep, from 6 m out. The stair has a step between.
			const float near = 6f, row = 0.8f;
			int cuts = b.Fine ? 4 : 2;
			void Skin(Vector3 p, Vector3 q, Vector3 r, Vector3 s) => b.Quad(p, s, r, q);
			for (int i = 0; i < 5; i++)
			{
				float r0 = near + i * row, y = 0.4f * (i + 1);
				for (int part = 0; part < (stair ? 2 : 1); part++)
				{
					float a = stair ? (part == 0 ? r0 : r0 + row * 0.5f) : r0, h = stair ? y - 0.2f + 0.2f * part : y, back = stair && part == 0 ? r0 + row * 0.5f : r0 + row;
					for (int c = 0; c < cuts; c++)
					{
						float t0 = -15f + 30f * c / cuts, t1 = -15f + 30f * (c + 1) / cuts;
						StructureMath.SinCos(t0, out float s0, out float c0);
						StructureMath.SinCos(t1, out float s1, out float c1);
						Vector3 P(float s, float co, float r, float yy) => V(s * r, yy, co * r);
						b.Use(stair ? Surface.Carved : Surface.StoneTrim);
						// The tread, a lip in front of it, the riser.
						Skin(P(s1, c1, back, h), P(s0, c0, back, h), P(s0, c0, a - 0.04f, h), P(s1, c1, a - 0.04f, h));
						Skin(P(s1, c1, a - 0.04f, h), P(s0, c0, a - 0.04f, h), P(s0, c0, a - 0.04f, h - 0.09f), P(s1, c1, a - 0.04f, h - 0.09f));
						b.Use(Surface.Stone);
						Skin(P(s1, c1, a, h - 0.09f), P(s0, c0, a, h - 0.09f), P(s0, c0, a, h - 0.45f), P(s1, c1, a, h - 0.45f));
						if (i == 4 && (part == 1 || !stair)) Skin(P(s0, c0, back, h), P(s1, c1, back, h), P(s1, c1, back, -0.1f), P(s0, c0, back, -0.1f));
					}
					StructureMath.SinCos(15f, out float se, out float ce);
					b.Use(Surface.Stone);
					for (int k = -1; k <= 1; k += 2)
					{
						Vector3 p0 = V(k * se * a, -0.1f, ce * a), p1 = V(k * se * back, -0.1f, ce * back), up = V(0f, h + 0.1f, 0f);
						if (k > 0) Skin(p0, p1, p1 + up, p0 + up);
						else Skin(p1, p0, p0 + up, p1 + up);
					}
					StructureMath.SinCos(15f, out float wide, out float _);
					b.SolidBetween(-wide * (a + back) * 0.5f, 0f, a * 0.985f, wide * (a + back) * 0.5f, h, back);
				}
			}
		}
	}
}
