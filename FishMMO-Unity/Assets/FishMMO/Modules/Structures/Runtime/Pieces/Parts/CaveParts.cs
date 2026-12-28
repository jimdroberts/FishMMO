using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Cave family, 1260 to 1319. Numbers are stored in designs: append, never renumber.</summary>
	public enum CavePart
	{
		TimberSet = 1260, TimberBroken = 1261, Track = 1262, TrackEnd = 1263, Cart = 1264, CartFull = 1265, Headframe = 1266, Sheave = 1267, OreBin = 1268, OreSacks = 1269,
		Tools = 1270, MineSign = 1271, Collar = 1272, Windlass = 1273, Adit = 1274, Boulder = 1275, CliffNiche = 1276, CliffHall = 1277, CliffWall = 1278, RockArch = 1279,
		WebCurtain = 1280, WebSheet = 1281, Cocoon = 1282, EggSac = 1283, Crystals = 1284, GreatCrystal = 1285, Stalagmite = 1286, Carving = 1287, GlowCaps = 1288, GreatCap = 1289,
		Painting = 1290, Spoil = 1291, Bucket = 1292, Fossil = 1293, Hollow = 1294, Geode = 1295, DeadTrunk = 1296, HotPool = 1297, FacadeKing = 1298, Leaves = 1299,
		HallFrame = 1300, RockWindow = 1301, PorchLean = 1302, CliffStair = 1303,
	}

	/// <summary>Mines, rock with rooms in it, and what grows or spins in the dark.</summary>
	internal static partial class CaveParts
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Mine(list);
			Rocks(list);
			Fronts(list);
			Dark(list);
			Snapped.Twins(list, first,
				new Enum[] { CavePart.TimberBroken, CavePart.Track, CavePart.TrackEnd, CavePart.Cart, CavePart.CartFull, CavePart.OreSacks, CavePart.Tools, CavePart.Adit, CavePart.Boulder, CavePart.CliffNiche, CavePart.CliffHall, CavePart.CliffWall, CavePart.RockArch, CavePart.WebCurtain, CavePart.WebSheet, CavePart.EggSac, CavePart.Crystals, CavePart.GreatCrystal, CavePart.Stalagmite, CavePart.Carving, CavePart.GlowCaps, CavePart.GreatCap, CavePart.Painting, CavePart.Spoil, CavePart.Bucket, CavePart.Fossil, CavePart.Hollow, CavePart.Geode, CavePart.DeadTrunk, CavePart.HotPool, CavePart.FacadeKing, CavePart.Leaves, CavePart.RockWindow, CavePart.CliffStair },
				Array.Empty<Enum>(),
				new Enum[] { CavePart.Sheave, CavePart.Cocoon });
		}

		// ── Mine ──

		/// <summary>Half the clear width and the clear height of a timbered drift.</summary>
		internal const float DriftHalf = 1.05f, DriftHigh = 2.35f;

		private static void Mine(List<BuiltinPiece> list)
		{
			list.Add(CavePart.TimberSet, Facing.Any, "Timber Set", b => Frame(b, false));
			list.Add(CavePart.TimberSet, Facing.Any, "Timber Set Braced", b => Frame(b, true), 0.6f);
			list.Add(CavePart.TimberBroken, Facing.Any, "Fallen Timbers", b =>
			{
				b.Use(Surface.Log);
				b.Round(V(-1.18f, -0.1f, 0f), V(-1.08f, 2.1f, 0.05f), 0.15f, 0.14f, b.Sides(10));
				b.Round(V(1.15f, -0.1f, 0.1f), V(1.05f, 1.05f, 0.2f), 0.15f, 0.14f, b.Sides(10));
				b.Round(V(-1.35f, 2.2f, 0.05f), V(0.35f, 1.15f, 0.15f), 0.15f, 0.14f, b.Sides(10));
				b.Round(V(0.2f, 0.25f, 0.55f), V(1.5f, 0.95f, -0.2f), 0.14f, 0.13f, b.Sides(10));
				b.Round(V(-0.6f, 0.14f, 0.9f), V(0.9f, 0.3f, 0.95f), 0.13f, 0.12f, b.Sides(10));
				b.Use(Surface.Planks);
				b.Beam(V(-1.0f, 0.2f, 0.6f), V(0.2f, 1.2f, -0.1f), 0.22f, 0.05f, V(0f, 0f, 1f), 0.008f);
				b.Beam(V(0.5f, 0.1f, 0.8f), V(1.2f, 0.75f, -0.3f), 0.22f, 0.05f, V(1f, 0f, 0f), 0.008f);
				b.Use(Surface.Rock);
				StructureRandom random = b.Random;
				int stones = b.Middling ? 14 : 5;
				for (int i = 0; i < stones; i++)
				{
					float x = random.Between(-1.4f, 1.4f), z = random.Between(-1.2f, 0.7f), top = Math.Max(0f, 1.5f - Math.Abs(x) * 0.5f - Math.Abs(z + 0.4f) * 1.3f);
					float r = random.Between(0.22f, 0.46f) * (b.Middling ? 1f : 1.6f);
					b.Boulder(V(x, random.Between(0f, top) + r * 0.25f, z), V(r * 1.2f, r * 0.85f, r), 0.4f, b.Fine ? 4 : 3);
				}
				b.SolidBetween(-1.4f, 0f, -1.2f, 1.4f, 1.1f, 0.4f);
			});
			list.Add(CavePart.Track, Facing.Any, "Mine Track", b =>
			{
				// 3 m along z, its rails 0.62 m apart: sleepers in gravel.
				b.Use(Surface.Earth);
				b.Hexa(new[] { V(-0.62f, -0.05f, -1.5f), V(0.62f, -0.05f, -1.5f), V(-0.46f, 0.05f, -1.5f), V(0.46f, 0.05f, -1.5f), V(-0.62f, -0.05f, 1.5f), V(0.62f, -0.05f, 1.5f), V(-0.46f, 0.05f, 1.5f), V(0.46f, 0.05f, 1.5f) }, 0f, 2, Faces.Bottom);
				b.Use(Surface.Timber);
				StructureRandom random = b.Random;
				for (int i = 0; i < (b.Middling ? 5 : 3); i++)
				{
					float z = b.Middling ? -1.2f + 0.6f * i : -1f + i, s = random.Between(-0.04f, 0.04f);
					b.Push(V(s, 0.055f, z), V(0f, random.Between(-4f, 4f), 0f));
					b.Worn(-0.52f, -0.05f, -0.09f, 0.52f, 0.05f, 0.09f, 0.012f, 0.012f, 0, Faces.Bottom);
					b.Pop();
				}
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.31f - 0.022f, 0.10f, -1.5f, k * 0.31f + 0.022f, 0.17f, 1.5f, 0.008f, 2, Faces.Bottom);
					if (b.Fine) for (int i = 0; i < 5; i++) b.Box(k * 0.31f - 0.05f, 0.10f, -1.23f + 0.6f * i, k * 0.31f + 0.05f, 0.125f, -1.17f + 0.6f * i, 0.004f, 0, Faces.Bottom);
				}
			});
			list.Add(CavePart.TrackEnd, Facing.Any, "Track Buffer", b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.36f - 0.09f, 0f, -0.1f, k * 0.36f + 0.09f, 0.95f, 0.1f, 0.02f, 1, Faces.Bottom);
					b.Beam(V(k * 0.36f, 0.02f, -0.75f), V(k * 0.36f, 0.75f, -0.05f), 0.14f, 0.14f, V(0f, 1f, 0f), 0.02f);
				}
				b.Box(-0.62f, 0.55f, 0.08f, 0.62f, 0.82f, 0.24f, 0.025f, 0);
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.36f - 0.05f, 0.52f, 0.06f, k * 0.36f + 0.05f, 0.85f, 0.255f, 0.006f, 1);
				b.SolidBetween(-0.6f, 0f, -0.6f, 0.6f, 0.9f, 0.2f);
			});
			list.Add(CavePart.Cart, Facing.Any, "Mine Cart", b => MineCart(b, false, 0));
			list.Add(CavePart.CartFull, Facing.Any, "Mine Cart Stone", b => MineCart(b, true, 0));
			list.Add(CavePart.CartFull, Facing.Any, "Mine Cart Crystal", b => MineCart(b, true, 1), 0.4f);
			list.Add(CavePart.CartFull, Facing.Any, "Mine Cart Gold", b => MineCart(b, true, 2), 0.4f);
			list.Add(CavePart.Headframe, Facing.Any, "Headframe", Headframe);
			list.Add(CavePart.Sheave, Facing.Any, "Sheave Wheel", b =>
			{
				// 1.6 m across, turning about x at its pivot.
				b.Push(Vector3.zero, V(0f, 90f, 0f));
				b.Use(Surface.Metal);
				SacredParts.Hoop(b, Vector3.zero, 0.78f, 0.045f, 0.07f, b.Fine ? 22 : 12);
				SacredParts.Hoop(b, Vector3.zero, 0.12f, 0.05f, 0.10f, 10);
				for (int i = 0; i < 8; i++)
				{
					StructureMath.SinCos(i * 45f, out float s, out float c);
					b.Beam(V(s, c, 0f) * 0.12f, V(s, c, 0f) * 0.76f, 0.05f, 0.035f, V(0f, 0f, 1f), 0.004f);
				}
				b.Pop();
			});
			list.Add(CavePart.OreBin, Facing.Any, "Ore Bin", OreBin);
			list.Add(CavePart.OreSacks, Facing.Any, "Ore Sacks", b =>
			{
				StructureRandom random = b.Random;
				b.Use(Swatch.Sack);
				var at = new[] { V(-0.42f, 0f, 0f), V(0.06f, 0f, 0.12f), V(0.50f, 0f, -0.05f), V(-0.12f, 0f, -0.40f), V(-0.17f, 0.42f, -0.12f) };
				for (int i = 0; i < at.Length; i++)
				{
					b.Push(at[i], V(random.Between(-4f, 4f), random.Between(0f, 360f), random.Between(-6f, 6f)));
					b.Lathe(Vector3.zero, new[] { new Vector2(0.20f, 0f), new Vector2(0.27f, 0.08f), new Vector2(0.27f, 0.28f), new Vector2(0.21f, 0.42f), new Vector2(0.09f, 0.49f), new Vector2(0.12f, 0.58f), new Vector2(0.10f, 0.58f), new Vector2(0f, 0.52f) }, b.Sides(11), 0f, 360f, 60f);
					b.Pop();
				}
				if (b.Middling)
				{
					b.Use(Surface.Rope);
					for (int i = 0; i < at.Length; i++) b.Lathe(at[i], new[] { new Vector2(0.09f, 0.47f), new Vector2(0.115f, 0.49f), new Vector2(0.09f, 0.51f) }, 8);
					b.Use(Surface.Rock);
					for (int i = 0; i < 9; i++) b.Boulder(V(random.Between(-0.6f, 0.7f), 0.04f, random.Between(0.3f, 0.6f)), V(random.Between(0.05f, 0.11f)), 0.4f, 3);
					b.Use(Swatch.Gold);
					for (int i = 0; i < 4; i++) b.Boulder(V(random.Between(-0.4f, 0.5f), 0.03f, random.Between(0.35f, 0.6f)), V(random.Between(0.03f, 0.06f)), 0.4f, 3);
				}
				b.SolidBetween(-0.65f, 0f, -0.62f, 0.75f, 0.55f, 0.35f);
			});
			list.Add(CavePart.Tools, Facing.Any, "Mining Tools", b =>
			{
				// Against a wall or a rack of its own: pick, shovel, hammer, wedges, a lamp.
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.75f, 0f, -0.18f), V(k * 0.75f, 1.05f, 0f), 0.07f, 0.07f, V(0f, 0f, 1f), 0.01f);
					b.Beam(V(k * 0.75f, 0f, 0.22f), V(k * 0.75f, 1.05f, 0f), 0.07f, 0.07f, V(0f, 0f, 1f), 0.01f);
				}
				b.Box(-0.85f, 0.98f, -0.04f, 0.85f, 1.06f, 0.04f, 0.012f, 0);
				foreach (float x in new[] { -0.55f, -0.15f, 0.28f }) b.Round(V(x, 0.02f, 0.40f), V(x + 0.03f, 1.22f, 0.05f), 0.021f, 0.019f, 7);
				b.Use(Surface.Metal);
				b.Tube(b.Fine ? Smooth(new[] { V(-0.88f, 1.02f, 0.10f), V(-0.62f, 1.16f, 0.07f), V(-0.38f, 1.15f, 0.07f), V(-0.14f, 1.00f, 0.10f) }, 3) : new List<Vector3> { V(-0.88f, 1.02f, 0.10f), V(-0.5f, 1.17f, 0.07f), V(-0.14f, 1.00f, 0.10f) }, 0.032f, 6, b.Fine ? new[] { 0.2f, 0.6f, 0.8f, 1f, 1.15f, 1.15f, 1f, 0.8f, 0.6f, 0.2f } : new[] { 0.2f, 1.1f, 0.2f });
				b.Push(V(-0.12f, 1.12f, 0.08f), V(-16f, 0f, 0f));
				b.Hexa(new[] { V(-0.11f, 0f, -0.012f), V(0.11f, 0f, -0.012f), V(-0.09f, 0.26f, -0.012f), V(0.09f, 0.26f, -0.012f), V(-0.11f, 0f, 0.012f), V(0.11f, 0f, 0.012f), V(-0.09f, 0.26f, 0.03f), V(0.09f, 0.26f, 0.03f) }, 0.004f);
				b.Pop();
				b.Box(0.19f, 1.13f, -0.03f, 0.43f, 1.25f, 0.09f, 0.012f, 0);
				for (int i = 0; i < 3 && b.Middling; i++) b.Hexa(new[] { V(0.5f + i * 0.1f, 0f, 0.3f), V(0.56f + i * 0.1f, 0f, 0.3f), V(0.52f + i * 0.1f, 0.2f, 0.33f), V(0.54f + i * 0.1f, 0.2f, 0.33f), V(0.5f + i * 0.1f, 0f, 0.36f), V(0.56f + i * 0.1f, 0f, 0.36f), V(0.52f + i * 0.1f, 0.2f, 0.35f), V(0.54f + i * 0.1f, 0.2f, 0.35f) }, 0f);
				LampOn(b, V(0.62f, 0.72f, 0.06f));
				b.SolidBetween(-0.85f, 0f, -0.2f, 0.85f, 1.1f, 0.35f);
			});
			list.Add(CavePart.MineSign, Facing.Any, "Mine Sign", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.07f, -0.1f, -0.07f, 0.07f, 2.15f, 0.07f, 0.015f, 1, Faces.Bottom);
				b.Use(Surface.Planks);
				b.Push(V(0f, 1.72f, 0.09f), V(0f, 0f, 4f));
				b.Extrude(new[] { new Vector2(-0.58f, -0.17f), new Vector2(0.48f, -0.17f), new Vector2(0.72f, 0f), new Vector2(0.48f, 0.17f), new Vector2(-0.58f, 0.17f), new Vector2(-0.52f, 0.02f) }, -0.02f, 0.02f, 0.006f, 0);
				b.Use(Swatch.Soot);
				// Crossed pick and hammer, burned in.
				if (b.Middling)
				{
					MonumentsParts.Stroke(b, V(-0.30f, -0.11f, 0.02f), V(-0.06f, 0.11f, 0.02f), 0.025f, 0.006f);
					MonumentsParts.Stroke(b, V(-0.06f, -0.11f, 0.02f), V(-0.30f, 0.11f, 0.02f), 0.025f, 0.006f);
					MonumentsParts.Stroke(b, V(-0.37f, 0.06f, 0.02f), V(-0.24f, 0.13f, 0.02f), 0.05f, 0.006f);
					MonumentsParts.Stroke(b, V(-0.12f, 0.13f, 0.02f), V(0.02f, 0.04f, 0.02f), 0.03f, 0.006f);
					for (int i = 0; i < 4; i++) MonumentsParts.Stroke(b, V(0.12f + i * 0.09f, -0.06f, 0.02f), V(0.15f + i * 0.09f, 0.07f, 0.02f), 0.022f, 0.006f);
				}
				b.Pop();
				LampOn(b, V(-0.34f, 1.42f, 0.02f));
				b.Use(Swatch.Iron);
				b.Tube(new[] { V(0f, 1.98f, 0f), V(-0.32f, 1.98f, 0.02f), V(-0.34f, 1.80f, 0.02f) }, 0.014f, 5);
				b.SolidBetween(-0.08f, 0f, -0.08f, 0.08f, 2.1f, 0.08f);
			});
			list.Add(CavePart.Collar, Facing.Any, "Shaft Collar", b =>
			{
				// A square shaft mouth 2.4 m clear, framed by logs, dark planks going down.
				b.Use(Surface.Log);
				for (int i = 0; i < 2; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 90f, 0f));
					for (int k = -1; k <= 1; k += 2) for (int row = 0; row < 3; row++) b.Round(V(-1.75f, 0.08f + row * 0.27f + i * 0.13f, k * 1.35f), V(1.75f, 0.08f + row * 0.27f + i * 0.13f, k * 1.35f), 0.15f, 0.14f, b.Sides(9));
					b.Pop();
				}
				b.Use(Surface.Planks);
				for (int i = 0; i < 4; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 90f, 0f));
					b.Quad(V(-1.2f, -2.2f, -1.2f), V(1.2f, -2.2f, -1.2f), V(1.2f, 0.75f, -1.2f), V(-1.2f, 0.75f, -1.2f), 1);
					b.Pop();
				}
				b.Use(Swatch.Soot);
				b.Quad(V(-1.2f, -2.2f, 1.2f), V(1.2f, -2.2f, 1.2f), V(1.2f, -2.2f, -1.2f), V(-1.2f, -2.2f, -1.2f));
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.22f - 0.04f, -2.2f, -1.18f, k * 0.22f + 0.04f, 1.35f, -1.10f, 0.01f, 1);
				for (int i = 0; i < 8; i++) b.Round(V(-0.22f, -1.6f + 0.36f * i, -1.14f), V(0.22f, -1.6f + 0.36f * i, -1.14f), 0.022f, 0.022f, 6, false, false);
				for (int k = -1; k <= 1; k += 2)
				{
					b.SolidBetween(-1.6f, 0f, k * 1.35f - 0.18f, 1.6f, 0.8f, k * 1.35f + 0.18f);
					b.SolidBetween(k * 1.35f - 0.18f, 0f, -1.6f, k * 1.35f + 0.18f, 0.8f, 1.6f);
				}
			});
			list.Add(CavePart.Windlass, Facing.Any, "Windlass", b =>
			{
				// Two forks and a drum over a shaft 2.4 m wide, crank at one end.
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					for (int z = -1; z <= 1; z += 2) b.Beam(V(k * 1.55f, 0f, z * 0.62f), V(k * 1.55f, 1.62f, z * -0.06f), 0.12f, 0.14f, V(0f, 0f, 1f), 0.015f);
					b.Box(k * 1.55f - 0.07f, 0.55f, -0.42f, k * 1.55f + 0.07f, 0.67f, 0.42f, 0.012f, 2);
				}
				b.Use(Surface.Log);
				b.Round(V(-1.75f, 1.42f, 0f), V(1.75f, 1.42f, 0f), 0.13f, 0.13f, b.Sides(12));
				b.Use(Surface.Rope);
				for (int i = 0; i < (b.Fine ? 9 : 1); i++) b.Round(V(-0.27f + 0.06f * i, 1.42f, 0f), V(-0.27f + 0.06f * i + (b.Fine ? 0.055f : 0.54f), 1.42f, 0f), 0.165f, 0.165f, b.Sides(12));
				b.Round(V(0f, 1.42f, 0.15f), V(0f, 0.62f, 0.15f), 0.018f, 0.018f, 5, false, false);
				b.Use(Swatch.Iron);
				b.Tube(new[] { V(1.75f, 1.42f, 0f), V(1.95f, 1.42f, 0f), V(1.95f, 1.08f, 0.16f), V(2.25f, 1.08f, 0.16f) }, 0.024f, 6);
				BucketAt(b, V(0f, 0.14f, 0.15f), 1f);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 1.55f - 0.1f, 0f, -0.6f, k * 1.55f + 0.1f, 1.6f, 0.6f);
			});
			list.Add(CavePart.Bucket, Facing.Any, "Ore Bucket", b => { BucketAt(b, Vector3.zero, 1.15f); b.SolidBetween(-0.24f, 0f, -0.24f, 0.24f, 0.5f, 0.24f); });
			list.Add(CavePart.Spoil, Facing.Any, "Spoil Heap", b =>
			{
				var s = new Sculptor { Blend = 0.5f, Floor = -0.15f, Wear = 0.12f, WearScale = 1.8f, Seed = 291 };
				s.Egg(V(0f, -0.3f, 0f), V(2.0f, 1.35f, 1.6f));
				s.Egg(V(1.1f, -0.35f, 0.5f), V(1.3f, 0.95f, 1.1f));
				s.Make(b, Surface.Earth, 0.20f, 900, 320, 80);
				b.Use(Surface.Rock);
				StructureRandom random = b.Random;
				for (int i = 0; i < (b.Middling ? 15 : 4); i++)
				{
					float a = random.Between(0f, 360f), d = random.Between(0.4f, 1.9f);
					StructureMath.SinCos(a, out float si, out float co);
					float y = Math.Max(0f, 1.0f * (1f - d * d / 3.6f));
					float r = random.Between(0.10f, 0.26f);
					b.Boulder(V(si * d, y, co * d * 0.8f), V(r * 1.2f, r * 0.8f, r), 0.4f, b.Fine ? 4 : 3);
				}
				b.SolidBetween(-1.3f, 0f, -1.0f, 1.6f, 0.8f, 1.1f);
			});
		}

		private static void LampOn(PieceBuilder b, Vector3 at)
		{
			b.Use(Swatch.Iron);
			b.Lathe(at, new[] { new Vector2(0f, 0f), new Vector2(0.075f, 0f), new Vector2(0.075f, 0.03f), new Vector2(0.06f, 0.04f) }, 8);
			b.Lathe(at, new[] { new Vector2(0.06f, 0.21f), new Vector2(0.08f, 0.22f), new Vector2(0.02f, 0.30f), new Vector2(0f, 0.36f) }, 8);
			for (int i = 0; i < 4 && b.Fine; i++) b.Round(at + StructureMath.Turn(V(0.06f, 0.03f, 0f), i * 90f), at + StructureMath.Turn(V(0.06f, 0.22f, 0f), i * 90f), 0.007f, 0.007f, 4, false, false);
			b.Use(Swatch.Flame);
			b.Lathe(at, new[] { new Vector2(0.045f, 0.04f), new Vector2(0.05f, 0.12f), new Vector2(0.035f, 0.21f) }, 8);
			b.Mark(MarkKind.Lantern, at + V(0f, 0.13f, 0f), 1f);
		}

		private static void BucketAt(PieceBuilder b, Vector3 at, float size)
		{
			b.Use(Surface.Planks);
			b.Lathe(at, new[] { new Vector2(0f, 0.02f), new Vector2(0.17f * size, 0.02f), new Vector2(0.17f * size, 0f), new Vector2(0.22f * size, 0.38f * size), new Vector2(0.195f * size, 0.38f * size), new Vector2(0.17f * size, 0.10f * size), new Vector2(0f, 0.10f * size) }, b.Sides(12), 0f, 360f, 30f);
			b.Use(Swatch.Iron);
			foreach (float y in new[] { 0.08f, 0.29f }) b.Lathe(at, new[] { new Vector2((0.177f + 0.12f * y) * size, y * size), new Vector2((0.185f + 0.12f * y) * size, (y + 0.02f) * size), new Vector2((0.177f + 0.13f * y) * size, (y + 0.045f) * size) }, b.Sides(12));
			b.Tube(new[] { at + V(-0.215f, 0.36f, 0f) * size, at + V(-0.13f, 0.56f, 0f) * size, at + V(0.13f, 0.56f, 0f) * size, at + V(0.215f, 0.36f, 0f) * size }, 0.010f, 5);
		}

		private static void Frame(PieceBuilder b, bool braced)
		{
			// Posts lean in a little, a cap lies on them, boards behind keep loose rock off heads. The drift runs along z.
			b.Use(Surface.Log);
			for (int k = -1; k <= 1; k += 2) b.Round(V(k * 1.24f, -0.1f, 0f), V(k * 1.14f, 2.42f, 0f), 0.15f, 0.135f, b.Sides(11));
			b.Round(V(-1.52f, 2.53f, 0f), V(1.52f, 2.53f, 0f), 0.155f, 0.145f, b.Sides(11));
			if (braced) for (int k = -1; k <= 1; k += 2) b.Round(V(k * 1.19f, 1.75f, 0f), V(k * 0.55f, 2.44f, 0f), 0.075f, 0.075f, b.Sides(7));
			b.Use(Surface.Planks);
			StructureRandom random = b.Random;
			int boards = b.Middling ? 7 : 1;
			for (int i = 0; i < boards; i++)
			{
				float w = 2.9f / boards, x = -1.45f + w * (i + 0.5f), y = 2.645f + random.Between(0f, 0.025f);
				b.Box(x - w * 0.47f, y, -0.75f + random.Between(-0.08f, 0.08f), x + w * 0.47f, y + 0.05f, 0.75f + random.Between(-0.08f, 0.08f), 0.008f, 2);
			}
			for (int k = -1; k <= 1; k += 2)
			{
				int sides = b.Middling ? 5 : 1;
				for (int i = 0; i < sides; i++)
				{
					float h = 2.4f / sides, y = 0.1f + h * i, x = k * (1.42f - 0.035f * y);
					b.Box(x - 0.025f, y, -0.75f + random.Between(-0.08f, 0.08f), x + 0.025f, y + h * 0.9f, 0.75f + random.Between(-0.08f, 0.08f), 0.008f, 2);
				}
				b.SolidBetween(k > 0 ? DriftHalf : -1.46f, 0f, -0.75f, k > 0 ? 1.46f : -DriftHalf, 2.7f, 0.75f);
			}
			b.SolidBetween(-1.46f, DriftHigh, -0.75f, 1.46f, 2.78f, 0.75f);
		}

		private static void MineCart(PieceBuilder b, bool full, int load)
		{
			// Runs along z on the rails' height 0.17.
			b.Use(Surface.Metal);
			for (int z = -1; z <= 1; z += 2)
			{
				b.Round(V(-0.40f, 0.36f, z * 0.36f), V(0.40f, 0.36f, z * 0.36f), 0.03f, 0.03f, 7);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 0.31f, 0.36f, z * 0.36f), V(0f, 0f, 90f));
					b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.035f), new Vector2(0.17f, -0.035f), new Vector2(0.19f, -0.02f), new Vector2(0.19f, 0.01f), new Vector2(0.225f, 0.012f), new Vector2(0.225f, 0.035f), new Vector2(0f, 0.035f) }, b.Sides(16), 0f, 360f, 30f);
					b.Pop();
				}
			}
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) b.Box(k * 0.20f - 0.05f, 0.40f, -0.72f, k * 0.20f + 0.05f, 0.52f, 0.72f, 0.012f, 2);
			b.Use(Surface.Planks);
			void Side(Vector3 a, Vector3 c, Vector3 up)
			{
				int rows = b.Middling ? 3 : 1;
				for (int i = 0; i < rows; i++)
				{
					Vector3 lift = up * (1f / rows), at = up * (i / (float)rows) + up * (0.5f / rows);
					b.Beam(a + at, c + at, StructureMath.Length(lift) * 0.96f, 0.045f, StructureMath.Unit(Vector3.Cross(c - a, up)), 0.008f);
				}
			}
			Side(V(-0.42f, 0.52f, -0.66f), V(-0.42f, 0.52f, 0.66f), V(-0.13f, 0.58f, 0f));
			Side(V(0.42f, 0.52f, -0.66f), V(0.42f, 0.52f, 0.66f), V(0.13f, 0.58f, 0f));
			Side(V(-0.46f, 0.52f, -0.66f), V(0.46f, 0.52f, -0.66f), V(0f, 0.58f, -0.10f));
			Side(V(-0.46f, 0.52f, 0.66f), V(0.46f, 0.52f, 0.66f), V(0f, 0.58f, 0.10f));
			b.Box(-0.44f, 0.50f, -0.68f, 0.44f, 0.55f, 0.68f, 0f, 2);
			b.Use(Surface.Metal);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int z = -1; z <= 1; z += 2) b.Beam(V(k * 0.445f, 0.50f, z * 0.68f), V(k * 0.575f, 1.13f, z * 0.775f), 0.07f, 0.06f, V(0f, 0f, z), 0.006f);
				b.Beam(V(k * 0.58f, 1.12f, -0.80f), V(k * 0.58f, 1.12f, 0.80f), 0.055f, 0.05f, V(0f, 1f, 0f), 0.006f);
				b.Beam(V(-0.58f, 1.12f, k * 0.78f), V(0.58f, 1.12f, k * 0.78f), 0.055f, 0.05f, V(0f, 1f, 0f), 0.006f);
				b.Tube(new[] { V(0f, 0.46f, k * 0.70f), V(0f, 0.46f, k * 0.86f), V(0f, 0.38f, k * 0.90f) }, 0.022f, 5);
			}
			if (full)
			{
				StructureRandom random = b.Random;
				b.Use(Surface.Rock);
				int count = b.Middling ? 13 : 4;
				for (int i = 0; i < count; i++)
				{
					float x = random.Between(-0.42f, 0.42f), z = random.Between(-0.62f, 0.62f), r = random.Between(0.14f, 0.23f) * (b.Middling ? 1f : 1.6f);
					b.Boulder(V(x, 1.02f + 0.20f * (1f - Math.Abs(x) * 1.6f - Math.Abs(z) * 0.8f) + 0.04f, z), V(r * 1.15f, r, r), 0.4f, b.Fine ? 4 : 3);
				}
				b.Box(-0.52f, 0.95f, -0.72f, 0.52f, 1.02f, 0.72f, 0f, 0, Faces.Bottom | Faces.Sides);
				if (load == 2) b.Use(Swatch.Gold);
				if (load > 0 && b.Middling)
				{
					for (int i = 0; i < 9; i++)
					{
						Vector3 at = V(random.Between(-0.35f, 0.35f), 1.27f, random.Between(-0.5f, 0.5f));
						if (load == 2) b.Boulder(at, V(random.Between(0.05f, 0.10f)), 0.35f, 3);
						else CrystalAt(b, at - V(0f, 0.08f, 0f), V(random.Between(-0.6f, 0.6f), 1f, random.Between(-0.6f, 0.6f)), random.Between(0.18f, 0.34f), 0.05f);
					}
				}
			}
			b.SolidBetween(-0.58f, 0f, -0.82f, 0.58f, full ? 1.25f : 1.14f, 0.82f);
		}

		private static void Headframe(PieceBuilder b)
		{
			// Four legs over a shaft and two long braces back towards the winding house, 8.6 m; the sheave's axle lies at (0, 7.9, 0).
			b.Use(Surface.Timber);
			Vector3 Leg(int x, int z, float t) => V(x * (2.05f - 1.15f * t), 7.6f * t, z * (1.95f - 1.25f * t));
			for (int x = -1; x <= 1; x += 2)
			{
				for (int z = -1; z <= 1; z += 2) b.Beam(Leg(x, z, -0.01f), Leg(x, z, 1f), 0.26f, 0.26f, V(0f, 0f, 1f), 0.025f);
				b.Beam(V(x * 1.05f, 0f, -5.4f), V(x * 0.72f, 7.7f, -0.5f), 0.26f, 0.28f, V(0f, 1f, 0f), 0.025f);
				b.Beam(V(x * 0.90f, 3.7f, -3.05f), Leg(x, -1, 0.49f), 0.16f, 0.18f, V(0f, 1f, 0f), 0.02f);
			}
			int decks = 3;
			for (int i = 1; i <= decks; i++)
			{
				float t = i / (float)(decks + 0.15f), low = (i - 1) / (float)(decks + 0.15f) + 0.01f;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(Leg(-1, k, t) - V(0.2f, 0f, 0f), Leg(1, k, t) + V(0.2f, 0f, 0f), 0.16f, 0.20f, V(0f, 1f, 0f), 0.02f);
					b.Beam(Leg(k, -1, t) - V(0f, 0f, 0.2f), Leg(k, 1, t) + V(0f, 0f, 0.2f), 0.16f, 0.20f, V(0f, 1f, 0f), 0.02f);
					if (i == 1) continue;
					b.Beam(Leg(-k, k, low), Leg(k, k, t), 0.10f, 0.13f, V(0f, 0f, 1f), 0.015f);
					if (b.Middling) b.Beam(Leg(k, -k, low), Leg(k, k, t), 0.10f, 0.13f, V(1f, 0f, 0f), 0.015f);
				}
			}
			for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.42f, 7.72f, -1.3f), V(k * 0.42f, 7.72f, 1.2f), 0.18f, 0.24f, V(0f, 1f, 0f), 0.02f);
			b.Beam(V(-1.3f, 7.52f, -0.75f), V(1.3f, 7.52f, -0.75f), 0.20f, 0.22f, V(0f, 1f, 0f), 0.02f);
			b.Beam(V(-1.3f, 7.52f, 0.72f), V(1.3f, 7.52f, 0.72f), 0.20f, 0.22f, V(0f, 1f, 0f), 0.02f);
			// A little roof over the wheel.
			b.Use(Surface.Shingle);
			for (int k = -1; k <= 1; k += 2) b.Beam(V(0f, 9.75f, 0f), V(k * 1.15f, 9.05f, 0f), 2.7f, 0.06f, V(k * 0.7f, 1.15f, 0f), 0.008f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) for (int z = -1; z <= 1; z += 2) b.Box(k * 0.85f - 0.06f, 7.6f, z * 0.95f - 0.06f, k * 0.85f + 0.06f, 9.2f, z * 0.95f + 0.06f, 0.012f, 1);
			b.Use(Surface.Metal);
			b.Round(V(-0.55f, 7.9f, 0f), V(0.55f, 7.9f, 0f), 0.05f, 0.05f, 8);
			b.Use(Surface.Rope);
			b.Round(V(0f, 7.95f, 0.78f), V(0f, 1.2f, 0.05f), 0.025f, 0.025f, 5, false, false);
			b.Round(V(0f, 8.45f, -0.5f), V(0f, 0.9f, -7.0f), 0.025f, 0.025f, 5, false, false);
			for (int x = -1; x <= 1; x += 2)
			{
				for (int z = -1; z <= 1; z += 2) b.SolidBetween(x * 1.95f - 0.22f, 0f, z * 1.85f - 0.22f, x * 1.95f + 0.22f, 2.6f, z * 1.85f + 0.22f);
				b.SolidBetween(x * 1.0f - 0.2f, 0f, -5.4f, x * 1.0f + 0.2f, 2.4f, -3.9f);
			}
		}

		private static void OreBin(PieceBuilder b)
		{
			// A hopper on legs, chute towards +z at a height a cart goes under; 4.4 m.
			b.Use(Surface.Timber);
			for (int x = -1; x <= 1; x += 2)
			{
				for (int z = -1; z <= 1; z += 2) b.Box(x * 1.35f - 0.12f, 0f, z * 1.15f - 0.12f, x * 1.35f + 0.12f, 4.35f, z * 1.15f + 0.12f, 0.02f, 1, Faces.Bottom);
				b.Beam(V(x * 1.35f, 0.25f, -1.1f), V(x * 1.35f, 1.75f, 1.1f), 0.10f, 0.14f, V(1f, 0f, 0f), 0.015f);
				foreach (float y in new[] { 1.85f, 4.1f }) b.Box(x * 1.35f - 0.14f, y, -1.35f, x * 1.35f + 0.14f, y + 0.22f, 1.35f, 0.02f, 2);
			}
			b.Use(Surface.Planks);
			int rows = b.Middling ? 7 : 1;
			for (int i = 0; i < rows; i++)
			{
				float h = 2.2f / rows, y = 2.05f + h * i;
				for (int x = -1; x <= 1; x += 2) b.Box(x * 1.20f - 0.035f, y, -1.18f, x * 1.20f + 0.035f, y + h * 0.95f, 1.18f, 0.008f, 2);
				b.Box(-1.22f, y, -1.12f, 1.22f, y + h * 0.95f, -1.05f, 0.008f, 0);
				b.Box(-1.22f, y, 1.05f, 1.22f, y + h * 0.95f, 1.12f, 0.008f, 0);
			}
			b.Hexa(new[] { V(-1.2f, 2.15f, -1.1f), V(1.2f, 2.15f, -1.1f), V(-1.2f, 2.25f, -1.1f), V(1.2f, 2.25f, -1.1f), V(-1.2f, 1.72f, 1.1f), V(1.2f, 1.72f, 1.1f), V(-1.2f, 1.82f, 1.1f), V(1.2f, 1.82f, 1.1f) }, 0.01f, 2);
			// The chute and its gate.
			b.Beam(V(0f, 1.95f, 1.05f), V(0f, 1.45f, 1.85f), 0.85f, 0.05f, V(0f, 0.8f, 0.5f), 0.01f);
			for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.44f, 2.10f, 1.05f), V(k * 0.44f, 1.60f, 1.85f), 0.05f, 0.32f, V(0f, 0.8f, 0.5f), 0.01f);
			b.Use(Surface.Metal);
			b.Box(-0.36f, 1.86f, 1.12f, 0.36f, 2.55f, 1.16f, 0.006f, 1);
			b.Round(V(0f, 2.5f, 1.18f), V(0f, 3.1f, 1.18f), 0.018f, 0.018f, 5);
			b.Use(Surface.Rock);
			StructureRandom random = b.Random;
			for (int i = 0; i < (b.Middling ? 14 : 5); i++)
			{
				float x = random.Between(-1.0f, 1.0f), z = random.Between(-0.9f, 0.9f), r = random.Between(0.22f, 0.38f) * (b.Middling ? 1f : 1.7f);
				b.Boulder(V(x, 4.0f + 0.5f * (1f - Math.Abs(x) * 0.6f - Math.Abs(z) * 0.6f), z), V(r * 1.15f, r * 0.9f, r), 0.4f, b.Fine ? 4 : 3);
			}
			b.Box(-1.18f, 3.85f, -1.05f, 1.18f, 3.95f, 1.05f, 0f, 0, Faces.Bottom | Faces.Sides);
			for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) b.SolidBetween(x * 1.35f - 0.14f, 0f, z * 1.15f - 0.14f, x * 1.35f + 0.14f, 1.9f, z * 1.15f + 0.14f);
			b.SolidBetween(-1.4f, 1.72f, -1.3f, 1.4f, 4.3f, 1.3f);
			b.SolidBetween(-0.5f, 1.4f, 1.3f, 0.5f, 2.1f, 1.9f);
		}
	}
}
