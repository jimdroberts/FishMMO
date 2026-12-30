using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The parts of the Entrances family, 1400 to 1479. Numbers are stored in designs: append, never renumber.
	/// </summary>
	/// <remarks>
	/// All are made at the usual size and grow with the whole entrance. Shells, gate walls, cellas and roofs have their pivot
	/// where the way in begins, on its floor: what lies behind z = 0 is the first stretch of the way in, five metres each way,
	/// and has to stay clear.
	/// </remarks>
	public enum EntrancesPart
	{
		// A whole mouth of one kind of ground: the opening, the mass over the first stretch, its back.
		RockShell = 1400,
		IceShell = 1401,
		LavaShell = 1402,
		SeaShell = 1403,
		CrystalShell = 1404,
		RootShell = 1405,
		ThornShell = 1406,
		GorgeShell = 1407,
		BarrowShell = 1408,
		RubbleShell = 1409,

		/// <summary>The hill or the cliff a built entrance is let into: round its sides, its top and its back.</summary>
		BankEarth = 1410,
		BankRock = 1411,
		/// <summary>The same for one eleven metres wide.</summary>
		BankEarthWide = 1412,
		BankRockWide = 1413,

		/// <summary>The wall with the opening, 6.5 m wide, 5.45 m high, 0.9 m thick; its back at the pivot.</summary>
		GateWall = 1415,
		GateTimber = 1416,
		GateIron = 1417,
		GateIce = 1418,
		GateRuined = 1419,
		/// <summary>The wall at the foot of a stair down: 5.2 m wide, 5.6 m high, 0.8 m thick.</summary>
		PitGate = 1420,
		PitGateRock = 1421,

		/// <summary>The walls behind a gate wall that hide the first stretch of the way in.</summary>
		Cella = 1422,
		CellaWide = 1423,
		CellaIron = 1424,
		CellaIce = 1425,
		GableRoof = 1426,
		TempleRoof = 1427,
		Battlements = 1428,
		CryptRoof = 1429,
		TowerRing = 1430,

		PorchFront = 1431,
		TempleFront = 1432,
		Turret = 1433,
		DwarfFront = 1434,
		DwarfGuard = 1435,
		DolmenFront = 1436,
		KerbStones = 1437,
		MineYard = 1438,
		Menhir = 1439,
		StoneGallery = 1440,
		IceBlades = 1442,
		CrystalCluster = 1443,
		RootLimbs = 1444,
		ThornArch = 1445,
		BrokenWing = 1446,
		FallenBlocks = 1447,
		Boulders = 1448,

		/// <summary>The ground before the door, four metres wide and one deep, a hand's breadth proud of what is round it.</summary>
		PavedYard = 1449,
		BeatenYard = 1450,

		/// <summary>One metre of the side of a pit 5.6 m deep: its face at x = 0 looks towards +x, its rim at the pivot's height.</summary>
		PitSide = 1451,
		PitSideRock = 1452,
		/// <summary>One metre of what lies round a pit and hides the edge of the ground, 2.4 m wide, away from +x.</summary>
		PitRim = 1453,
		PitRimRock = 1454,
		CanopyRoof = 1455,
		Pavilion = 1456,
		SnowDrift = 1457,
		SandDrift = 1458,
		MossDrift = 1459,
		GateLeaf = 1460,
		Urn = 1461,
		TideWrack = 1462,
		/// <summary>One metre of a stone rail beside a pit.</summary>
		PitRail = 1463,
		Banner = 1464,
		/// <summary>A square metre of solid masonry, its top at the pivot, one metre high: what a raised floor stands on.</summary>
		Platform = 1465,

		/// <summary>The banks and the mound where no grass grows, and where snow lies.</summary>
		BankBare = 1466,
		BankBareWide = 1467,
		BankSnow = 1468,
		BankSnowWide = 1469,
		BarrowBare = 1470,
		BarrowSnow = 1471,

		/// <summary>The cliff behind a natural mouth, closed as far down as that mouth's own rock covers.</summary>
		Crag = 1472,
		/// <summary>What fills the corners between a rounded iron barrel and the square cut in a bank.</summary>
		IronBlock = 1473,

		/// <summary>A cave under an overhang with a fall on each side of it.</summary>
		FallShell = 1474,
		/// <summary>One bay of a ruined chapel's wall, 2.6 m along x, its inside towards +z.</summary>
		ChapelBay = 1475,
		ChapelBroken = 1476,
		ChapelRib = 1477,
		ChapelGable = 1478,
		/// <summary>A bearded face in the rock, its mouth the opening.</summary>
		FaceShell = 1479,
	}

	internal static partial class EntrancesParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Shells(list);
			Masonry(list);
			Fronts(list);
			Yards(list);
			Wonders(list);
			for (int i = first; i < list.Count; i++)
			{
				switch ((EntrancesPart)(int)list[i].Role)
				{
					// Walked on, or out of reach.
					case EntrancesPart.PavedYard:
					case EntrancesPart.BeatenYard:
					case EntrancesPart.Platform:
					case EntrancesPart.PitRim:
					case EntrancesPart.PitRimRock:
					case EntrancesPart.PitSide:
					case EntrancesPart.GableRoof:
					case EntrancesPart.TempleRoof:
					case EntrancesPart.CryptRoof:
					case EntrancesPart.Battlements: continue;
				}
				Action<PieceBuilder> make = list[i].Build;
				list[i].Build = b =>
				{
					make(b);
					Hug(b);
				};
			}
		}

		private const float Half = EntranceFaces.OpenHalf, Spring = EntranceFaces.Spring, Rise = EntranceFaces.Rise;

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		// ── The opening ──

		/// <summary>
		/// The opening's edge from its left foot over the arch to the right one. However finely it is cut, every point lies on
		/// the eight straight pieces the arches inside have, so the two meet without a gap.
		/// </summary>
		private static List<Vector2> Mouth(int fine, float grow = 0f)
		{
			var points = new List<Vector2> { new Vector2(-Half - grow, -0.5f) };
			for (int i = 0; i < 2 * fine; i++) points.Add(new Vector2(-Half - grow, Spring * i / (2f * fine)));
			Vector2 Bend(int i)
			{
				Vector2 at = OnArch(i / (float)EntranceFaces.ArchSides, Half, Spring, Rise, false, out Vector2 n);
				return at + n * grow;
			}
			for (int i = 0; i < EntranceFaces.ArchSides; i++)
			{
				for (int k = 0; k < fine; k++) points.Add(Vector2.Lerp(Bend(i), Bend(i + 1), k / (float)fine));
			}
			for (int i = 0; i <= 2 * fine; i++) points.Add(new Vector2(Half + grow, Spring * (1f - i / (2f * fine))));
			points.Add(new Vector2(Half + grow, -0.5f));
			return points;
		}

		/// <summary>How finely <see cref="ArchedWall"/> has to be asked for the arch to keep its eight pieces on every level.</summary>
		private static int ArchSteps(PieceBuilder b) => b.Level == 0 ? 8 : b.Level == 1 ? 12 : 24;

		// ── A mass with a way through its front ──

		private sealed class ShellForm
		{
			public Surface Skin = Surface.Rock;
			/// <summary>Where the opening's edge lies on the outside, before the pivot.</summary>
			public float Lip = 1.2f;
			/// <summary>Half its width, its height, and how far it reaches back.</summary>
			public float Wide = 4.4f, High = 6.8f, Long = 6.4f;
			/// <summary>How boxy its section is: 1 is round.</summary>
			public float Box = 0.55f;
			/// <summary>How much further out its foot is, and how far its front leans back at the top.</summary>
			public float Skirt = 0.3f, Lean = 0.8f;
			public float Crease = 34f;
			/// <summary>How far out or in the skin is at a point, metres; nothing at the opening itself.</summary>
			public Func<Vector3, float> Rough;
			/// <summary>How much wider than the way in the opening is on the outside.</summary>
			public float Flare = 0.25f;
			public int Fine = 4;
			/// <summary>Another hole than the arch: half its width and its height. For what goes round a building.</summary>
			public float HoleHalf, HoleHigh;
		}

		private static float Layers(Vector3 p, int seed, float coarse, float depth)
		{
			return (Noise(p * (1f / coarse), seed) - 0.5f) * depth + (Noise(p * (2.7f / coarse), seed + 1) - 0.5f) * depth * 0.45f + (Noise(p * (6.5f / coarse), seed + 2) - 0.5f) * depth * 0.18f;
		}

		/// <summary>Ledges: the skin steps out and in with the height, as beds of rock do.</summary>
		private static float Beds(float y, float each, float depth)
		{
			float at = y / each - (float)Math.Floor(y / each);
			return (at < 0.75f ? at * 0.35f : 0.26f - (at - 0.75f) * 2.4f) * depth;
		}

		private static void Shell(PieceBuilder b, ShellForm form)
		{
			b.Use(form.Skin);
			int fine = Math.Max(1, b.Level == 0 ? form.Fine : b.Level == 1 ? form.Fine / 2 : 1);
			bool round = form.HoleHalf <= 0f;
			List<Vector2> inner = Mouth(fine), lip = Mouth(fine, form.Flare);
			int count = inner.Count;
			if (!round)
			{
				// The same number of points along the edge of a square hole.
				float up = form.HoleHigh + 0.5f, whole = up * 2f + form.HoleHalf * 2f;
				for (int i = 0; i < count; i++)
				{
					float along = whole * i / (count - 1);
					lip[i] = inner[i] = along < up ? new Vector2(-form.HoleHalf, along - 0.5f)
						: along < up + form.HoleHalf * 2f ? new Vector2(along - up - form.HoleHalf, form.HoleHigh)
						: new Vector2(form.HoleHalf, form.HoleHigh - (along - up - form.HoleHalf * 2f));
				}
			}
			Vector2 Outside(int i)
			{
				double angle = Math.PI * (1.0 - i / (double)(count - 1));
				float c = (float)Math.Cos(angle), s = Math.Max(0f, (float)Math.Sin(angle));
				float x = form.Wide * Math.Sign(c) * (float)Math.Pow(Math.Abs(c), form.Box), y = form.High * (float)Math.Pow(s, form.Box);
				float low = 1f - y / form.High;
				x *= 1f + form.Skirt * low * low;
				return new Vector2(x, i == 0 || i == count - 1 ? -0.6f : y);
			}
			int front = b.Level == 0 ? 6 : b.Level == 1 ? 4 : 2, body = b.Level == 0 ? 10 : b.Level == 1 ? 6 : 3, back = b.Level == 0 ? 3 : 2;
			var rows = new List<Vector3[]>();
			Vector3[] Row(Func<int, Vector3> at)
			{
				var row = new Vector3[count];
				for (int i = 0; i < count; i++) row[i] = at(i);
				return row;
			}
			Vector3 Push(Vector3 p, Vector3 way, float much)
			{
				return form.Rough == null || much <= 0f ? p : p + way * (form.Rough(p) * much);
			}
			if (round)
			{
				// The sides of the opening: exact where the way in begins, rougher and wider towards the light.
				rows.Add(Row(i => V(inner[i].x, inner[i].y, 0f)));
				if (b.Middling) rows.Add(Row(i => V((inner[i].x * 2f + lip[i].x) / 3f, (inner[i].y * 2f + lip[i].y) / 3f, form.Lip * 0.45f)));
			}
			for (int r = 0; r <= front; r++)
			{
				float w = r / (float)front, ease = w * w * (3f - 2f * w);
				rows.Add(Row(i =>
				{
					Vector2 to = Outside(i), at = Vector2.Lerp(lip[i], to, w);
					if (i == 0 || i == count - 1) at.y = -0.6f;
					float z = form.Lip * (1f - 0.35f * ease) - form.Lean * Math.Max(0f, at.y) / form.High;
					Vector2 way = StructureMath.Length(V(at.x, at.y - 1.5f, 0f)) > 0.01f ? Direction(at) : Vector2.up;
					return Push(V(at.x, at.y, z), StructureMath.Unit(V(way.x * w, way.y * w, 1.1f - 0.7f * w)), Math.Min(1f, w * 2.2f));
				}));
			}
			float start = form.Lip * 0.65f;
			for (int r = 1; r <= body; r++)
			{
				float v = r / (float)body;
				rows.Add(Row(i =>
				{
					Vector2 to = Outside(i);
					float z = start - form.Lean * Math.Max(0f, to.y) / form.High * (1f - v) - (start + form.Long) * v;
					Vector2 way = Direction(to);
					return Push(V(to.x, to.y, z), V(way.x, way.y, 0f), 1f);
				}));
			}
			for (int r = 1; r <= back; r++)
			{
				float v = r / (float)back;
				rows.Add(Row(i =>
				{
					Vector2 to = Outside(i);
					float shrink = 1f - v;
					var p = V(to.x * shrink, i == 0 || i == count - 1 ? -0.6f : to.y * shrink, -form.Long - 0.9f * (float)Math.Sin(v * Math.PI * 0.5));
					return Push(p, V(0f, 0f, -1f), 0.7f * shrink);
				}));
			}
			var net = new Vector3[count, rows.Count];
			for (int r = 0; r < rows.Count; r++)
			{
				for (int i = 0; i < count; i++) net[i, r] = rows[r][i];
			}
			b.Net(net, form.Crease);
			float hole = round ? EntranceFaces.WayHalf : form.HoleHalf, over = round ? EntranceFaces.WayHigh : form.HoleHigh;
			if (round)
			{
				Lining(b, form.Long - 0.5f);
				MouthSolids(b, form.Wide + form.Skirt, form.High - 0.4f, form.Lip * 0.5f);
			}
			float sides = form.Wide + form.Skirt * 0.6f;
			float deep = form.Long - 0.2f;
			b.SolidBetween(-sides, -0.5f, -deep, -hole - 0.05f, form.High - 0.8f, 0f);
			b.SolidBetween(hole + 0.05f, -0.5f, -deep, sides, form.High - 0.8f, 0f);
			b.SolidBetween(-form.Wide * 0.8f, over + 0.1f, -deep, form.Wide * 0.8f, form.High - 0.1f, 0f);
			b.SolidBetween(-form.Wide, -0.5f, -form.Long - 0.6f, form.Wide, form.High - 1f, -deep);
		}

		private static Vector2 Direction(Vector2 at)
		{
			Vector3 way = StructureMath.Unit(V(at.x, Math.Max(0.05f, at.y - 0.6f), 0f));
			return new Vector2(way.x, way.y);
		}

		/// <summary>Dark walls and a ceiling just outside the first stretch of the way in: where that has none of its own, this is what is seen.</summary>
		private static void Lining(PieceBuilder b, float deep)
		{
			float x = EntranceFaces.WayHalf + 0.05f, y = EntranceFaces.WayHigh + 0.06f, z = -deep;
			b.Quad(V(-x, -0.1f, 0f), V(-x, -0.1f, z), V(-x, y, z), V(-x, y, 0f), -1);
			b.Quad(V(-x, y, 0f), V(-x, y, z), V(-x, -0.1f, z), V(-x, -0.1f, 0f), -1);
			b.Quad(V(x, -0.1f, 0f), V(x, y, 0f), V(x, y, z), V(x, -0.1f, z), -1);
			b.Quad(V(x, y, 0f), V(x, -0.1f, 0f), V(x, -0.1f, z), V(x, y, z), -1);
			b.Quad(V(-x, y, 0f), V(x, y, 0f), V(x, y, z), V(-x, y, z), -1);
			b.Quad(V(-x, y, z), V(x, y, z), V(x, y, 0f), V(-x, y, 0f), -1);
		}

		/// <summary>Closes the room between a front and the bank that leans away behind it: a block on each side and one across the top.</summary>
		private static void Cheeks(PieceBuilder b, float outer, float inner, float top, float under, float deep)
		{
			b.Box(-outer, -0.5f, -deep, -inner, top, 0f, 0f, 1);
			b.Box(inner, -0.5f, -deep, outer, top, 0f, 0f, 1);
			b.Box(-inner, under, -deep, inner, top, 0f, 0f, 1);
		}

		/// <summary>What stops a player at a wall with the opening in it, stepped along the arch well above their head.</summary>
		private static void MouthSolids(PieceBuilder b, float side, float top, float z1, float z0 = 0f)
		{
			b.SolidBetween(-side, -0.5f, z0, -Half, top, z1);
			b.SolidBetween(Half, -0.5f, z0, side, top, z1);
			b.SolidBetween(-Half, Spring + Rise, z0, Half, top, z1);
			b.SolidBetween(-Half, Spring + 0.3f, z0, -Half * 0.8f, Spring + Rise, z1);
			b.SolidBetween(Half * 0.8f, Spring + 0.3f, z0, Half, Spring + Rise, z1);
			b.Opening(-Half, 0f, Half, Spring + Rise);
		}

		// ── Kinds of ground ──

		private static void Shells(List<BuiltinPiece> list)
		{
			list.Add(EntrancesPart.RockShell, Facing.Any, "Entrance Rock", b => RockShell(b, 5));
			list.Add(EntrancesPart.RockShell, Facing.Any, "Entrance Rock Tall", b => RockShell(b, 23));
			list.Add(EntrancesPart.IceShell, Facing.Any, "Entrance Ice", IceShell);
			list.Add(EntrancesPart.LavaShell, Facing.Any, "Entrance Lava", LavaShell);
			list.Add(EntrancesPart.SeaShell, Facing.Any, "Entrance Sea Cave", SeaShell);
			list.Add(EntrancesPart.CrystalShell, Facing.Any, "Entrance Crystal", CrystalShell);
			list.Add(EntrancesPart.RootShell, Facing.Any, "Entrance Roots", b => EarthShell(b, 41, 4.6f, 6.9f, 0.4f, 1.2f, Surface.Earth));
			list.Add(EntrancesPart.ThornShell, Facing.Any, "Entrance Thorns", ThornShell);
			list.Add(EntrancesPart.GorgeShell, Facing.Any, "Entrance Gorge", GorgeShell);
			list.Add(EntrancesPart.BarrowShell, Facing.Any, "Entrance Barrow", b => EarthShell(b, 61, 5.6f, 6.6f, 0.45f, 0.2f, Surface.Moss));
			list.Add(EntrancesPart.RubbleShell, Facing.Any, "Entrance Rubble", RubbleShell);
			list.Add(EntrancesPart.BankEarth, Facing.Any, "Entrance Bank", b => Bank(b, Surface.Moss, 3.4f, 71));
			list.Add(EntrancesPart.BankRock, Facing.Any, "Entrance Crag", b => Bank(b, Surface.Rock, 3.4f, 73));
			list.Add(EntrancesPart.BankEarthWide, Facing.Any, "Entrance Bank Wide", b => Bank(b, Surface.Moss, 5.05f, 75));
			list.Add(EntrancesPart.BankRockWide, Facing.Any, "Entrance Crag Wide", b => Bank(b, Surface.Rock, 5.05f, 77));
			// The corners of an opening cut for a gate wall would stand open round a mouth that is narrower at the top.
			list.Add(EntrancesPart.Crag, Facing.Any, "Entrance Crag Behind", b => Bank(b, Surface.Rock, 2.8f, 77, 4.7f, 6.75f));
			list.Add(EntrancesPart.BankBare, Facing.Any, "Entrance Bank Bare", b => Bank(b, Surface.Earth, 3.4f, 71));
			list.Add(EntrancesPart.BankBareWide, Facing.Any, "Entrance Bank Bare Wide", b => Bank(b, Surface.Earth, 5.05f, 75));
			list.Add(EntrancesPart.BankSnow, Facing.Any, "Entrance Bank Snow", b => Bank(b, Surface.Snow, 3.4f, 71));
			list.Add(EntrancesPart.BankSnowWide, Facing.Any, "Entrance Bank Snow Wide", b => Bank(b, Surface.Snow, 5.05f, 75));
			list.Add(EntrancesPart.BarrowBare, Facing.Any, "Entrance Barrow Bare", b => EarthShell(b, 61, 5.6f, 6.6f, 0.45f, 0.2f, Surface.Earth));
			list.Add(EntrancesPart.BarrowSnow, Facing.Any, "Entrance Barrow Snow", b => EarthShell(b, 61, 5.6f, 6.6f, 0.45f, 0.2f, Surface.Snow));
		}

		private static void RockShell(PieceBuilder b, int seed)
		{
			Shell(b, new ShellForm
			{
				Wide = 4.7f, High = seed > 10 ? 7.6f : 6.9f, Lean = 1.1f, Fine = 5,
				Rough = p => Layers(p + V(0f, p.x * 0.25f, 0f), seed, 1.7f, 1.5f) + Beds(p.y + p.x * 0.18f + Noise(p * 0.4f, seed) * 0.8f, 1.15f, 0.55f) + 0.15f,
			});
			// Blocks that came away from the face and lie where they fell, and one still jammed over the way.
			b.Boulder(V(-3.1f, 0.3f, 1.5f), V(1.0f, 0.9f, 0.8f), 0.4f, 6, -0.3f);
			b.Boulder(V(3.4f, 0.2f, 1.2f), V(1.2f, 0.7f, 0.9f), 0.4f, 6, -0.3f);
			b.Boulder(V(0.5f, 4.55f, 1.15f), V(1.7f, 0.62f, 0.75f), 0.35f, 6);
			b.SolidBetween(-3.9f, -0.3f, 0.8f, -2.2f, 1.0f, 2.1f);
			b.SolidBetween(2.4f, -0.3f, 0.6f, 4.4f, 0.8f, 1.9f);
			if (!b.Fine) return;
			for (int i = 0; i < 9; i++)
			{
				float side = i % 2 == 0 ? -1f : 1f, r = b.Random.Between(0.12f, 0.32f);
				b.Boulder(V(side * b.Random.Between(1.9f, 4.4f), r * 0.4f, b.Random.Between(1.7f, 3.2f)), V(r * 1.3f, r, r * 1.1f), 0.4f, 3, -0.1f);
			}
		}

		private static void IceShell(PieceBuilder b)
		{
			// Broad planes with sharp edges between them, as a glacier's snout breaks.
			Shell(b, new ShellForm
			{
				Skin = Surface.ClearIce, Wide = 4.5f, High = 7.2f, Lean = 0.9f, Crease = 16f, Fine = 3, Skirt = 0.35f, Flare = 0.2f,
				Rough = p => (Noise(V(p.x * 0.9f, p.y * 0.28f, p.z * 0.6f), 9) - 0.45f) * 2.0f + (Noise(V(p.x * 2.1f, p.y * 0.5f, p.z * 1.4f), 12) - 0.5f) * 0.8f,
			});
			if (!b.Middling) return;
			// Icicles at the lip, short enough that nobody's head reaches them.
			for (int i = 0; i < 13; i++)
			{
				Vector2 at = OnArch(0.08f + i * 0.07f, Half + 0.25f, Spring + 0.05f, Rise + 0.3f, false, out _);
				float r = b.Random.Between(0.05f, 0.11f), drop = Math.Min(b.Random.Between(0.3f, 0.9f), at.y - 2.75f);
				if (drop < 0.15f) continue;
				float z = 1.25f + b.Random.Between(0f, 0.25f);
				b.Round(V(at.x, at.y + 0.25f, z), V(at.x, at.y - drop, z), r, 0.01f, 6, false, false);
			}
		}

		private static void LavaShell(PieceBuilder b)
		{
			// Skins of lava one over the other: ribs that run round the tube, slumped and smooth.
			Shell(b, new ShellForm
			{
				Wide = 4.9f, High = 6.4f, Lean = 0.7f, Box = 0.62f, Crease = 55f, Fine = 4, Skirt = 0.45f, Flare = 0.45f,
				Rough = p =>
				{
					float r = (float)Math.Sqrt(p.x * p.x * 0.55f + (p.y - 1.2f) * (p.y - 1.2f)) + Noise(p * 0.7f, 31) * 0.5f;
					return Layers(p, 33, 2.4f, 0.9f) + 0.16f * (float)Math.Sin(r * 9f) + 0.12f;
				},
			});
			if (!b.Middling) return;
			// Tongues of the last flow, set as they ran out of the mouth's sides.
			for (int side = -1; side <= 1; side += 2)
			{
				for (int k = 0; k < 4; k++)
				{
					float x = side * (2.1f + k * 0.55f), far = 1.9f + b.Random.Between(0f, 1.3f);
					b.Tube(Smooth(new[] { V(x, 0.7f - k * 0.1f, 0.7f), V(x + side * 0.15f, 0.35f, 1.4f), V(x + side * 0.3f, 0.06f, far) }, 4), 0.34f, 8, new[] { 1f, 1f, 0.95f, 0.9f, 0.9f, 0.85f, 0.75f, 0.6f, 0.35f });
				}
			}
		}

		private static void SeaShell(PieceBuilder b)
		{
			// Cut under at the waterline: flat beds above, a scoured hollow below.
			Shell(b, new ShellForm
			{
				Wide = 4.8f, High = 7.2f, Lean = -0.35f, Box = 0.5f, Skirt = 0.02f, Crease = 30f, Fine = 5, Flare = 0.4f,
				Rough = p => Beds(p.y + Noise(p * 0.3f, 51) * 0.5f, 0.62f, 0.75f) + Layers(p, 53, 1.5f, 0.75f) - 0.5f * Math.Max(0f, 1f - Math.Abs(p.y - 0.9f) / 1.1f) * (Math.Abs(p.x) > 2.9f ? 1f : 0.4f),
			});
			// Shelves the waves left, wet and low.
			b.Boulder(V(-3.3f, -0.1f, 1.6f), V(1.7f, 0.42f, 1.1f), 0.3f, 6, -0.3f);
			b.Boulder(V(3.5f, -0.1f, 1.7f), V(1.5f, 0.36f, 1.2f), 0.3f, 6, -0.3f);
		}

		private static void CrystalShell(PieceBuilder b)
		{
			Shell(b, new ShellForm
			{
				Wide = 4.3f, High = 6.6f, Lean = 0.9f, Crease = 18f, Fine = 3,
				Rough = p => (Noise(p * 0.75f, 91) - 0.45f) * 1.7f + (Noise(p * 1.9f, 92) - 0.5f) * 0.7f,
			});
			b.Use(Surface.Crystal);
			// They lean away from the opening on every side, as they grew out of the crack.
			var spots = new[]
			{
				(X: -2.05f, Y: 0.1f, Turn: 24f, Long: 3.6f, R: 0.42f), (X: 2.1f, Y: 0f, Turn: -30f, Long: 3.1f, R: 0.46f), (X: -2.6f, Y: 1.8f, Turn: 48f, Long: 2.4f, R: 0.34f), (X: 2.5f, Y: 2.2f, Turn: -44f, Long: 2.7f, R: 0.36f),
				(X: -1.4f, Y: 4.0f, Turn: 22f, Long: 2.6f, R: 0.33f), (X: 1.2f, Y: 4.1f, Turn: -16f, Long: 3.0f, R: 0.38f), (X: 0.1f, Y: 4.3f, Turn: 4f, Long: 2.0f, R: 0.28f), (X: -3.3f, Y: 0f, Turn: 36f, Long: 2.0f, R: 0.3f), (X: 3.4f, Y: 0f, Turn: -20f, Long: 2.2f, R: 0.32f),
			};
			foreach (var at in spots) Blade(b, V(at.X, at.Y - 0.4f, 1.0f), V(b.Random.Between(8f, 26f), 0f, at.Turn), at.Long, at.R);
			b.SolidBetween(-4.2f, -0.4f, 0.6f, -1.75f, 2.4f, 1.6f);
			b.SolidBetween(1.75f, -0.4f, 0.6f, 4.2f, 2.4f, 1.6f);
		}

		/// <summary>A six-sided crystal with a slanted point, standing on a place and leaning by some angles.</summary>
		private static void Blade(PieceBuilder b, Vector3 foot, Vector3 lean, float tall, float radius)
		{
			b.Push(foot, lean);
			float turn = b.Random.Between(0f, 1f);
			Vector3[] Ring(float y, float r, float slant)
			{
				var ring = new Vector3[6];
				for (int i = 0; i < 6; i++)
				{
					double a = Math.PI / 3.0 * (i + turn);
					float x = (float)Math.Sin(a) * r, z = (float)Math.Cos(a) * r * 0.85f;
					ring[i] = V(x, y + x * slant, z);
				}
				return ring;
			}
			b.Loft(new List<Vector3[]> { Ring(-0.3f, radius * 0.8f, 0f), Ring(tall * 0.78f, radius, 0.35f), Ring(tall, radius * 0.12f, 0f) }, false, true, 12f);
			b.Pop();
		}

		private static void EarthShell(PieceBuilder b, int seed, float wide, float high, float skirt, float lip, Surface skin)
		{
			Shell(b, new ShellForm
			{
				Skin = skin, Wide = wide, High = high, Lip = lip, Lean = 1.4f, Box = 0.68f, Skirt = skirt, Crease = 70f, Fine = 3, Flare = 0.12f,
				Rough = p => Layers(p, seed, 2.6f, 0.7f) + 0.1f,
			});
		}

		private static void ThornShell(PieceBuilder b)
		{
			Shell(b, new ShellForm
			{
				Skin = Surface.Leaves, Wide = 4.3f, High = 6.3f, Lean = 0.5f, Box = 0.66f, Skirt = 0.25f, Crease = 60f, Fine = 5, Flare = 0.3f,
				Rough = p => (Noise(p * 0.8f, 15) - 0.4f) * 1.0f + (Noise(p * 2.3f, 16) - 0.5f) * 0.8f + (Noise(p * 5f, 17) - 0.5f) * 0.3f,
			});
		}

		private static void GorgeShell(PieceBuilder b)
		{
			// Two walls of rock with a slot between them; what fell into the slot roofs the way in.
			Shell(b, new ShellForm
			{
				Wide = 5.0f, High = 8.6f, Lean = 0.6f, Fine = 5, Box = 0.42f, Skirt = 0.18f, Flare = 0.35f,
				Rough = p =>
				{
					float slot = Math.Max(0f, 1f - Math.Abs(p.x + 0.35f * (float)Math.Sin(p.z * 0.9f)) / 1.35f);
					float cut = p.y > 5.4f ? slot * Math.Min(2.6f, (p.y - 5.6f) * 1.5f) : 0f;
					return Layers(p, 27, 1.8f, 1.2f) + Beds(p.y - p.x * 0.12f, 1.4f, 0.5f) + 0.1f - Math.Max(0f, cut);
				},
			});
			b.Boulder(V(0.15f, 4.75f, 1.0f), V(1.75f, 0.85f, 1.0f), 0.35f, 7);
			b.Boulder(V(-0.5f, 6.0f, 0.1f), V(1.2f, 0.75f, 1.0f), 0.4f, 6);
			b.Boulder(V(0.6f, 6.3f, -1.4f), V(1.3f, 0.8f, 1.1f), 0.4f, 6);
			b.Boulder(V(-3.4f, 0.4f, 1.7f), V(1.1f, 1.1f, 0.9f), 0.4f, 6, -0.3f);
			b.Boulder(V(3.7f, 0.2f, 1.6f), V(1.0f, 0.7f, 0.9f), 0.4f, 6, -0.3f);
			b.SolidBetween(-4.3f, -0.3f, 0.8f, -2.4f, 1.3f, 2.3f);
			b.SolidBetween(2.8f, -0.3f, 0.8f, 4.6f, 0.8f, 2.2f);
		}

		private static void RubbleShell(PieceBuilder b)
		{
			Shell(b, new ShellForm
			{
				Skin = Surface.Rock, Wide = 4.3f, High = 6.6f, Lip = 0.3f, Lean = 0.9f, Box = 0.68f, Skirt = 0.45f, Crease = 24f, Fine = 4, Flare = 0.1f,
				Rough = p => (Noise(p * 1.5f, 43) - 0.4f) * 0.9f + (Noise(p * 3.4f, 44) - 0.5f) * 0.4f,
			});
		}

		private static void Bank(PieceBuilder b, Surface skin, float half, int seed, float high = 5.6f, float wide = 0f)
		{
			bool rock = skin == Surface.Rock;
			Shell(b, new ShellForm
			{
				Skin = skin, HoleHalf = half, HoleHigh = high, Lip = -0.2f, Long = 6.5f, Wide = wide > 0f ? wide : half + (rock ? 1.7f : 1.5f), High = rock ? 9.2f : 7.0f, Lean = rock ? 1.2f : 2.4f,
				Box = rock ? 0.5f : 0.7f, Skirt = wide > 0f ? 0.42f : rock ? 0.15f : 0.3f, Crease = rock ? 34f : 70f, Fine = rock ? 5 : 3,
				Rough = p => rock ? Layers(p, seed, 1.9f, 1.3f) + Beds(p.y + p.x * 0.15f, 1.3f, 0.5f) + 0.1f : Layers(p, seed, 2.8f, 0.6f) + 0.1f,
			});
		}
	}
}
