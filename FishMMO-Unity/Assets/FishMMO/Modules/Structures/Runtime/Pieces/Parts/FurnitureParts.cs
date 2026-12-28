using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Furniture family, 1060 to 1159. Numbers are stored in designs: append, never renumber.</summary>
	/// <remarks>
	/// What stands against a wall has its back at z = 0 and its front towards +z. What stands free (tables, stools, barrels,
	/// instruments) has its pivot under its middle. A part's facings are different makes of one thing.
	/// </remarks>
	public enum FurniturePart
	{
		Chair = 1060,
		Stool = 1061,
		Bench = 1062,
		Throne = 1063,
		Divan = 1064,
		Cushions = 1065,
		Bed = 1066,
		DoubleBed = 1067,
		Bunk = 1068,
		Cot = 1069,
		Crib = 1070,
		Hammock = 1071,
		/// <summary>1.8 by 0.8 m, its top 0.76 m up, pivot under the middle.</summary>
		Table = 1072,
		/// <summary>What lies on a table: pivot on the top, inside 0.8 by 0.6 m.</summary>
		TopSet = 1073,
		GamesTable = 1074,
		NightStand = 1075,
		MapTable = 1076,
		StarDesk = 1077,
		Chest = 1078,
		Strongbox = 1079,
		Wardrobe = 1080,
		Dresser = 1081,
		Drawers = 1082,
		WallShelf = 1083,
		Shelving = 1084,
		Bookcase = 1085,
		ScrollRack = 1086,
		HerbShelf = 1087,
		WineRack = 1088,
		/// <summary>Standing (Timber) 0.9 m high; lying in a cradle with a tap (Log).</summary>
		Barrel = 1089,
		/// <summary>A cube of 0.7 m: nailed shut (Timber), braced (Board), open and full (Log).</summary>
		Crate = 1090,
		Sack = 1091,
		Basket = 1092,
		Pot = 1093,
		Bucket = 1094,
		/// <summary>2 m of counter along x, the drinkers at +z.</summary>
		BarCounter = 1095,
		CountingTable = 1096,
		DisplayCase = 1097,
		Rug = 1098,
		Curtain = 1099,
		Tapestry = 1100,
		Screen = 1101,
		Mirror = 1102,
		Painting = 1103,
		Trophy = 1104,
		Planter = 1105,
		WeaponRack = 1106,
		ArmourStand = 1107,
		BowRack = 1108,
		ToolRack = 1109,
		CoatPegs = 1110,
		Workbench = 1111,
		ShavingHorse = 1112,
		CuttingTable = 1113,
		DressForm = 1114,
		StitchingBench = 1115,
		FletchingBench = 1116,
		CobblerBench = 1117,
		JewellerBench = 1118,
		PotterWheel = 1119,
		Grindstone = 1120,
		Anvil = 1121,
		ButcherBlock = 1122,
		Loom = 1123,
		SpinningWheel = 1124,
		AlchemyBench = 1125,
		Cauldron = 1126,
		EnchantingTable = 1127,
		ChartPress = 1128,
		Globe = 1129,
		Desk = 1130,
		Fireplace = 1131,
		Oven = 1132,
		PotRack = 1133,
		Bathtub = 1134,
		Washstand = 1135,
		KitchenBench = 1136,
		/// <summary>3.2 m high, leaning against a wall at z = 0.</summary>
		Ladder = 1137,
		/// <summary>3 m from the hook at the pivot down.</summary>
		RopeLadder = 1138,
		/// <summary>3 m from the hook at the pivot down.</summary>
		ClimbRope = 1139,
		/// <summary>1 by 2 m, the hinge at the pivot, the leaf towards +x.</summary>
		DoorLeaf = 1140,
		Cage = 1141,
		Pillory = 1142,
		Gallows = 1143,
		Shackles = 1144,
		CacheCoffer = 1145,
		Harp = 1146,
		Lute = 1147,
		Drum = 1148,
		Organ = 1149,
		Gong = 1150,
		Telescope = 1151,
		/// <summary>The foot (Any) and the arms with their planets (Metal), which turn about the pivot.</summary>
		Orrery = 1152,
		Hourglass = 1153,
		BookPile = 1154,
		/// <summary>Two low steps, 3 by 2.6 m, the top 0.36 m up; the back at z = 0.</summary>
		Dais = 1155,
		/// <summary>1 m high.</summary>
		Pedestal = 1156,
		/// <summary>A head and shoulders in stone, for a pedestal.</summary>
		Bust = 1157,
		LogBasket = 1158,
		/// <summary>A heap of coin some 1.4 m across.</summary>
		Hoard = 1159,
	}

	internal static partial class FurnitureParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			AddSeats(list);
			AddBeds(list);
			AddTables(list);
			AddStorage(list);
			AddGoods(list);
			AddCloth(list);
			AddWalls(list);
			AddTrades(list);
			AddLore(list);
			AddMusic(list);
			AddRooms(list);
			AddStands(list);
			for (int i = first; i < list.Count; i++) Forsake(list[i]);
		}

		/// <summary>
		/// What time leaves of something as tall as a person's hip or more: it stands askew, one foot in the ground. Lower things
		/// stay as they are, and what hangs falls with what it hung from.
		/// </summary>
		internal static void Forsake(BuiltinPiece piece)
		{
			if (piece.Breaks || piece.Ruin != null) return;
			var plain = new PieceBuilder(1, 1);
			piece.Build(plain);
			plain.Model.Extent(out Vector3 low, out Vector3 high);
			if (high.y < 0.6f || low.y > 0.1f) return;
			Action<PieceBuilder> whole = piece.Build;
			// The wider, the less it leans: a hand's width up on one side, as much down on the other.
			float lean = Math.Min(13f, 5f / Math.Max(0.2f, Math.Max(high.x, -low.x)));
			piece.Ruin = b =>
			{
				b.Push(V(0f, -0.04f, 0f), new Vector3(b.Random.Between(-1f, 3f), b.Random.Between(-7f, 7f), (b.Random.Range(2) * 2 - 1) * lean * b.Random.Between(0.6f, 1f)));
				whole(b);
				b.Pop();
			};
		}

		// ── What they are all made with ──

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
		private static Vector2 P(float x, float y) => new Vector2(x, y);
		private static readonly Vector3 up = new Vector3(0f, 1f, 0f);
		private static readonly Vector3 front = new Vector3(0f, 0f, 1f);

		/// <summary>A thing of the house: one solid box round it, and nothing at all of it from across the valley.</summary>
		private static void Indoor(List<BuiltinPiece> list, FurniturePart part, Facing make, string name, float wide, float high, float z0, float z1, Action<PieceBuilder> build) =>
			list.Add(part, make, name, b =>
			{
				if (high > 0f) b.SolidBetween(-wide * 0.5f, 0f, z0, wide * 0.5f, high, z1);
				if (b.Middling) build(b);
			});

		/// <summary>A place on a level circle: 0 degrees is +z, 90 is +x.</summary>
		private static Vector3 Round(float degrees, float radius, float y = 0f)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * radius, y, c * radius);
		}

		/// <summary>A planed and polished piece.</summary>
		private static void Wood(PieceBuilder b, float x0, float y0, float z0, float x1, float y1, float z1, int grain = -1, float bevel = 0.012f)
		{
			b.Use(Surface.Furniture);
			b.Box(x0, y0, z0, x1, y1, z1, bevel, grain, Faces.None, true);
		}

		/// <summary>Four straight legs at the corners of a rectangle.</summary>
		private static void Legs(PieceBuilder b, float x0, float z0, float x1, float z1, float high, float thick)
		{
			foreach (float x in new[] { x0, x1 - thick }) foreach (float z in new[] { z0, z1 - thick }) Wood(b, x, 0f, z, x + thick, high, z + thick, 1);
		}

		/// <summary>A leg or a post off the lathe.</summary>
		private static void Turned(PieceBuilder b, Vector3 foot, float high, float r)
		{
			b.Use(Surface.Furniture);
			if (!b.Fine)
			{
				b.Lathe(foot, new[] { P(r * 0.8f, 0f), P(r * 0.7f, high) }, 6);
				return;
			}
			b.Lathe(foot, new[] { P(0f, 0f), P(r * 0.7f, 0f), P(r, high * 0.05f), P(r * 0.55f, high * 0.11f), P(r * 0.95f, high * 0.2f), P(r * 0.6f, high * 0.34f), P(r * 0.72f, high * 0.55f), P(r * 1.05f, high * 0.72f), P(r * 0.6f, high * 0.78f), P(r, high * 0.82f), P(r, high) }, 8);
		}

		/// <summary>A frame round a sunk panel, its face at z.</summary>
		private static void Panel(PieceBuilder b, float x0, float y0, float x1, float y1, float z, float frame = 0.05f)
		{
			b.Use(Surface.Furniture);
			b.Box(x0 + frame * 0.8f, y0 + frame * 0.8f, z - 0.03f, x1 - frame * 0.8f, y1 - frame * 0.8f, z - 0.014f, 0f, 1, Faces.Back, true);
			b.Box(x0, y0, z - 0.03f, x0 + frame, y1, z, 0.006f, 1, Faces.Back, true);
			b.Box(x1 - frame, y0, z - 0.03f, x1, y1, z, 0.006f, 1, Faces.Back, true);
			b.Box(x0 + frame, y0, z - 0.03f, x1 - frame, y0 + frame, z, 0.006f, 0, Faces.Back, true);
			b.Box(x0 + frame, y1 - frame, z - 0.03f, x1 - frame, y1, z, 0.006f, 0, Faces.Back, true);
			if (!b.Fine) return;
			// The field stands up again inside its frame.
			float w = (x1 - x0) * 0.5f - frame * 1.8f, h = (y1 - y0) * 0.5f - frame * 1.8f, cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
			if (w > 0.03f && h > 0.03f) b.Box(cx - w, cy - h, z - 0.016f, cx + w, cy + h, z - 0.004f, 0.01f, 1, Faces.Back, true);
		}

		/// <summary>Something stuffed.</summary>
		private static void Soft(PieceBuilder b, float x0, float y0, float z0, float x1, float y1, float z1, Surface cloth = Surface.Cloth)
		{
			b.Use(cloth);
			b.Box(x0, y0, z0, x1, y1, z1, Math.Min(0.05f, (y1 - y0) * 0.45f));
		}

		private static void Ring(PieceBuilder b, Vector3 centre, float radius, float thick, int steps = 12)
		{
			var path = new List<Vector3>();
			steps = Math.Max(6, b.Sides(steps));
			for (int i = 0; i <= steps; i++) path.Add(centre + Round(360f * i / steps, radius));
			b.Tube(path, thick, 4);
		}

		/// <summary>A ring that faces +z.</summary>
		private static void Hoop(PieceBuilder b, Vector3 centre, float radius, float thick, int steps = 10)
		{
			var path = new List<Vector3>();
			steps = Math.Max(6, b.Sides(steps));
			for (int i = 0; i <= steps; i++)
			{
				StructureMath.SinCos(360f * i / steps, out float s, out float c);
				path.Add(centre + V(s * radius, c * radius, 0f));
			}
			b.Tube(path, thick, 4);
		}

		private static List<Vector2> Disc(float x, float y, float radius, int count)
		{
			var points = new List<Vector2>();
			for (int i = 0; i < count; i++)
			{
				StructureMath.SinCos(-360f * i / count, out float s, out float c);
				points.Add(P(x + s * radius, y + c * radius));
			}
			return points;
		}

		// ── Small things that lie about ──

		private static readonly Swatch[] bindings = { Swatch.BookRed, Swatch.BookBlue, Swatch.BookGreen, Swatch.Leather, Swatch.Purple };

		/// <summary>A book on its back.</summary>
		private static void Book(PieceBuilder b, Vector3 at, float yaw, float wide = 0.15f, float deep = 0.21f, float thick = 0.04f)
		{
			b.Push(at, new Vector3(0f, yaw, 0f));
			b.Use(Swatch.Paper);
			b.Box(-wide * 0.46f, 0.004f, -deep * 0.47f, wide * 0.47f, thick - 0.004f, deep * 0.47f);
			b.Use(b.Random.Pick(bindings));
			b.Box(-wide * 0.5f, thick - 0.006f, -deep * 0.5f, wide * 0.5f, thick, deep * 0.5f);
			b.Box(-wide * 0.5f, 0f, -deep * 0.5f, wide * 0.5f, 0.006f, deep * 0.5f);
			b.Box(-wide * 0.54f, 0f, -deep * 0.5f, -wide * 0.45f, thick, deep * 0.5f, 0.006f);
			b.Pop();
		}

		/// <summary>An open book, its lines ruled in.</summary>
		private static void OpenBook(PieceBuilder b, Vector3 at, float yaw, float tilt = 0f, float size = 1f)
		{
			b.Push(at, new Vector3(tilt, yaw, 0f), V(size, size, size));
			b.Use(Swatch.Leather);
			b.Box(-0.17f, 0f, -0.12f, 0.17f, 0.007f, 0.12f);
			b.Use(Swatch.Paper);
			for (int k = -1; k <= 1; k += 2)
			{
				var corners = k < 0 ? Corners(-0.16f, 0.006f, -0.112f, -0.002f, 0.03f, 0.112f) : Corners(0.002f, 0.006f, -0.112f, 0.16f, 0.03f, 0.112f);
				for (int i = 0; i < corners.Length; i++) if (corners[i].y > 0.02f && Math.Abs(corners[i].x) > 0.1f) corners[i].y = 0.016f;
				b.Hexa(corners, 0f);
			}
			if (b.Fine)
			{
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 5; i++)
				{
					float y0 = 0.0305f - 0.014f * 0.18f, y1 = 0.0305f - 0.014f * 0.8f, z = -0.075f + i * 0.035f;
					float a = k * 0.03f, c = k * 0.128f;
					if (k > 0) b.Quad(V(a, y0 + 0.001f, z), V(a, y0 + 0.001f, z + 0.007f), V(c, y1 + 0.001f, z + 0.007f), V(c, y1 + 0.001f, z));
					else b.Quad(V(c, y1 + 0.001f, z), V(c, y1 + 0.001f, z + 0.007f), V(a, y0 + 0.001f, z + 0.007f), V(a, y0 + 0.001f, z));
				}
			}
			b.Pop();
		}

		/// <summary>Books on a shelf from x0 to x1, backs out, some leaning, with a gap now and then.</summary>
		private static void Books(PieceBuilder b, float x0, float x1, float y, float z0, float z1, float most, float fill = 0.92f)
		{
			float x = x0;
			while (x < x1 - 0.03f)
			{
				float thick = Math.Min(x1 - x, b.Fine ? b.Random.Between(0.025f, 0.06f) : b.Random.Between(0.09f, 0.2f)), tall = most * b.Random.Between(0.68f, 0.96f);
				if (!b.Random.Chance(fill))
				{
					if (b.Fine && b.Random.Chance(0.4f) && x + 0.24f < x1) for (int i = 0; i < 3; i++) Book(b, V(x + 0.12f, y + 0.04f * i, (z0 + z1) * 0.5f), 90f + b.Random.Between(-8f, 8f), 0.16f, 0.2f);
					x += 0.25f;
					continue;
				}
				b.Use(b.Random.Pick(bindings));
				b.Box(x + 0.001f, y, z0, x + thick - 0.001f, y + tall, z1 - b.Random.Between(0f, 0.025f), b.Fine ? 0.006f : 0f);
				x += thick;
			}
		}

		private static void Mug(PieceBuilder b, Vector3 at, float yaw = 0f)
		{
			b.Push(at, new Vector3(0f, yaw, 0f));
			b.Use(Swatch.Leather);
			b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.042f, 0f), P(0.046f, 0.05f), P(0.041f, 0.11f), P(0.035f, 0.11f), P(0.036f, 0.095f) }, 8);
			b.Use(Swatch.FlowerWhite);
			b.Lathe(V(0f, 0.095f, 0f), new[] { P(0.037f, 0f), P(0.02f, 0.014f), P(0f, 0.018f) }, 7);
			if (b.Fine)
			{
				b.Use(Swatch.Iron);
				b.Tube(new[] { V(0.04f, 0.09f, 0f), V(0.075f, 0.085f, 0f), V(0.075f, 0.035f, 0f), V(0.043f, 0.025f, 0f) }, 0.007f, 4);
			}
			b.Pop();
		}

		private static void Plate(PieceBuilder b, Vector3 at, float r = 0.11f, Swatch of = Swatch.Clay)
		{
			b.Use(of);
			b.Lathe(at, new[] { P(0f, 0f), P(r * 0.6f, 0f), P(r, 0.018f), P(r * 0.96f, 0.022f), P(r * 0.6f, 0.007f), P(0f, 0.006f) }, 11);
		}

		private static void Bowl(PieceBuilder b, Vector3 at, float r, Swatch of, Swatch full)
		{
			b.Use(of);
			b.Lathe(at, new[] { P(0f, 0f), P(r * 0.45f, 0f), P(r * 0.85f, r * 0.4f), P(r, r * 0.8f), P(r * 0.92f, r * 0.8f), P(r * 0.8f, r * 0.6f) }, 10);
			b.Use(full);
			b.Lathe(at + V(0f, r * 0.6f, 0f), new[] { P(r * 0.86f, 0f), P(r * 0.4f, r * 0.12f), P(0f, r * 0.16f) }, 9);
		}

		private static void Bottle(PieceBuilder b, Vector3 at, float tall, Swatch of)
		{
			b.Use(of);
			b.Lathe(at, new[] { P(0f, 0f), P(tall * 0.16f, 0f), P(tall * 0.17f, tall * 0.5f), P(tall * 0.06f, tall * 0.68f), P(tall * 0.055f, tall * 0.92f), P(tall * 0.07f, tall * 0.93f), P(0f, tall * 0.95f) }, 7);
			b.Use(Swatch.Bread);
			if (b.Fine) b.Round(at + V(0f, tall * 0.94f, 0f), at + V(0f, tall, 0f), tall * 0.045f, tall * 0.05f, 5, false);
		}

		/// <summary>A pot-bellied jar with a cloth tied over it.</summary>
		private static void Jar(PieceBuilder b, Vector3 at, float r, Swatch of)
		{
			b.Use(of);
			b.Lathe(at, new[] { P(0f, 0f), P(r * 0.7f, 0f), P(r, r * 0.7f), P(r * 0.95f, r * 1.4f), P(r * 0.6f, r * 1.9f), P(r * 0.7f, r * 2.05f) }, 9);
			b.Use(Swatch.Linen);
			b.Lathe(at + V(0f, r * 1.95f, 0f), new[] { P(r * 0.82f, 0f), P(r * 0.75f, r * 0.12f), P(0f, r * 0.2f) }, 9);
		}

		private static void Loaf(PieceBuilder b, Vector3 at, float yaw, float size = 1f)
		{
			b.Use(Swatch.Bread);
			b.Push(at, new Vector3(0f, yaw, 0f), V(size, size, size));
			b.Lathe(V(0f, 0.005f, 0f), new[] { P(0f, 0f), P(0.09f, 0f), P(0.1f, 0.03f), P(0.07f, 0.075f), P(0f, 0.09f) }, 10);
			b.Pop();
		}

		private static void Scroll(PieceBuilder b, Vector3 at, float yaw, float length = 0.24f)
		{
			b.Push(at, new Vector3(0f, yaw, 0f));
			b.Use(Swatch.Paper);
			b.Round(V(-length * 0.5f, 0.018f, 0f), V(length * 0.5f, 0.018f, 0f), 0.018f, 0.018f, 7);
			if (b.Fine)
			{
				b.Use(Swatch.Red);
				b.Round(V(-0.008f, 0.018f, 0f), V(0.008f, 0.018f, 0f), 0.0195f, 0.0195f, 7);
			}
			b.Pop();
		}

		/// <summary>A lit candle in a dish.</summary>
		private static void Candle(PieceBuilder b, Vector3 at, float tall = 0.11f, bool dish = true)
		{
			if (dish)
			{
				b.Use(Swatch.Brass);
				b.Lathe(at, new[] { P(0f, 0f), P(0.045f, 0f), P(0.058f, 0.016f), P(0.05f, 0.016f), P(0f, 0.008f) }, 9);
			}
			b.Use(Swatch.Wax);
			b.Round(at + V(0f, 0.006f, 0f), at + V(0f, tall, 0f), 0.019f, 0.017f, 7, false);
			BuiltinPieces.Flame(b, at + V(0f, tall, 0f), 0.012f, 0.055f);
			b.Mark(MarkKind.Candle, at + V(0f, tall + 0.06f, 0f), 0.8f);
		}

		/// <summary>An ink pot with a quill in it.</summary>
		private static void Ink(PieceBuilder b, Vector3 at)
		{
			b.Use(Swatch.Soot);
			b.Lathe(at, new[] { P(0f, 0f), P(0.03f, 0f), P(0.032f, 0.025f), P(0.016f, 0.042f), P(0f, 0.042f) }, 8);
			if (!b.Fine) return;
			b.Use(Swatch.FlowerWhite);
			b.Tube(new[] { at + V(0f, 0.03f, 0f), at + V(0.03f, 0.1f, 0.01f), at + V(0.075f, 0.19f, 0f) }, 0.01f, 3, new[] { 0.2f, 1f, 0.2f });
		}

		private static void Paper(PieceBuilder b, Vector3 at, float yaw, float wide, float deep)
		{
			b.Push(at, new Vector3(0f, yaw, 0f));
			b.Use(Swatch.Paper);
			b.Box(-wide * 0.5f, 0f, -deep * 0.5f, wide * 0.5f, 0.003f, deep * 0.5f);
			if (b.Fine)
			{
				b.Use(Swatch.Leather);
				for (int i = 0; i < 5; i++)
				{
					float z = deep * (-0.36f + 0.17f * i), end = wide * b.Random.Between(0.1f, 0.42f);
					b.Quad(V(-wide * 0.42f, 0.0038f, z), V(-wide * 0.42f, 0.0038f, z + 0.008f), V(end, 0.0038f, z + 0.008f), V(end, 0.0038f, z));
				}
			}
			b.Pop();
		}

		private static void Coins(PieceBuilder b, Vector3 at, int high)
		{
			b.Use(Swatch.Gold);
			b.Round(at, at + V(b.Random.Between(-0.004f, 0.004f), 0.006f * high, 0f), 0.016f, 0.016f, 8, false);
		}

		/// <summary>A hammer, chisel, knife or the like, lying flat along x.</summary>
		private static void Tool(PieceBuilder b, Vector3 at, float yaw, int kind)
		{
			b.Push(at, new Vector3(0f, yaw, 0f));
			b.Use(Surface.Furniture);
			b.Round(V(-0.13f, 0.013f, 0f), V(0.03f, 0.013f, 0f), 0.013f, 0.011f, 6);
			b.Use(Swatch.Steel);
			switch (kind % 3)
			{
				case 0: b.Box(0.02f, 0f, -0.05f, 0.055f, 0.032f, 0.05f, 0.005f); break;
				case 1: b.Box(0.03f, 0.007f, -0.012f, 0.15f, 0.018f, 0.012f, 0.003f); break;
				default: b.Hexa(new[] { V(0.03f, 0.009f, -0.004f), V(0.17f, 0.009f, 0.02f), V(0.03f, 0.015f, -0.004f), V(0.17f, 0.015f, 0.02f), V(0.03f, 0.009f, 0.026f), V(0.17f, 0.009f, 0.026f), V(0.03f, 0.015f, 0.026f), V(0.17f, 0.015f, 0.026f) }, 0f); break;
			}
			b.Pop();
		}
	}
}
