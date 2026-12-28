using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Where a ruler lives in peace: a palace of dressed stone, its garden, its maze, and a kasbah of rammed earth.</summary>
	internal static partial class FortressTypes
	{
		private static void Palaces(List<StructureType> list)
		{
			list.Add(new StructureType("fort.palace", "Palace", "Two storeys of dressed stone: a hall with a great stair, rooms of state in both wings, arcades with terraces over them.", Palace)
				.InPlaceOf("PalaceWing")
				.Whole("Wings", 4, 7, 0, "Cells of 2 m in each wing. 0 lets the seed choose.")
				.Choice("Crown", new[] { "Dome", "Pitched roof", "Flat" }, -1, "What rises over it.")
				.Tick("Furnished", true, "Beds, tables, books and a throne.")
				.Size(48f, 24f, 22f).Budget(300000, 24).Walked());
			list.Add(new StructureType("fort.palace-garden", "Palace garden", "A terrace of clipped hedges and flower beds round a fountain, with a balustrade, urns and a pavilion.", PalaceGarden)
				.InPlaceOf("PalaceGarden")
				.Whole("Beds", 1, 3, 0, "Beds on each side of the middle walk. 0 lets the seed choose.")
				.Choice("Heart", new[] { "Fountain", "Pavilion" }, -1, "What stands where the walks meet.")
				.Size(34f, 50f, 9f).Budget(150000, 12).Walked());
			list.Add(new StructureType("fort.maze", "Hedge maze", "Tall hedges with one way through them to the heart.", Maze)
				.Whole("Breadth", 5, 9, 0, "Lanes from side to side, an odd number. 0 lets the seed choose.")
				.Size(28f, 28f, 6f).Budget(110000, 10).Walked());
			list.Add(new StructureType("fort.kasbah", "Kasbah", "Walls of rammed earth round a court, rooms along three sides, terraces over them and a horned tower on every corner.", KasbahFort)
				.In("desert", "savanna", "mediterranean")
				.Whole("Breadth", 10, 13, 0, "Cells of 2 m from side to side. 0 lets the seed choose.")
				.Whole("Towers", 2, 4, 0, "Storeys of the corner towers. 0 lets the seed choose.")
				.Size(34f, 36f, 21f).Budget(240000, 22).Walked());
		}

		// ── The palace ──

		/// <summary>Dressed walls, a letter for every 2 m: wall, <c>w</c>indow, <c>D</c>oor, <c>A</c>rcade, <c>.</c> nothing.</summary>
		private static void Dressed(StructureBuild b, Vector3 from, Vector3 to, string pattern)
		{
			Vector3 step = (to - from) * (1f / pattern.Length);
			float yaw = StructureMath.YawAlong(to - from);
			for (int i = 0; i < pattern.Length; i++)
			{
				Vector3 at = from + step * (i + 0.5f);
				switch (pattern[i])
				{
					case '#': b.Add(FortressPart.PalaceWall, at, yaw); break;
					case 'w': b.Add(FortressPart.PalaceWindow, at, yaw); break;
					case 'A': b.Add(FortressPart.Arcade, at, yaw); break;
					case 'D':
						b.Add(FortressPart.PalaceDoor, at, yaw);
						b.Door(PieceRole.DoorLeaf, at + StructureMath.Turn(V(-StructureMeasures.DoorWidth * 0.5f, 0f, 0f), yaw), yaw, 100f);
						break;
				}
			}
		}

		/// <summary>How far the palace's middle stands out to the front.</summary>
		private const float Nose = 9f;

		private static void Palace(StructureBuild b)
		{
			int wing = b.Whole("Wings");
			const float hall = 6f, back = -5f, front = 5f, loggia = 7f;
			float e = hall + wing * 2f;
			int wide = wing * 2 + 6;
			string crown = b.Choice("Crown");

			string Row(int count, char hole, int blind, int door = -1)
			{
				var row = new char[count];
				for (int i = 0; i < count; i++) row[i] = i == door ? 'D' : Math.Min(i, count - 1 - i) % 3 == blind ? '#' : hole;
				return new string(row);
			}
			int middle = wing / 2;
			for (int i = 0; i < 2; i++)
			{
				b.Storey = i;
				float y = Plinth + i * High;
				int storey = i;
				b.Floor(-e, back, wide, 5, y, i == 0 ? Facing.Stone : Facing.Board, (x, z) => storey == 1 && Math.Abs(-e + 1f + x * 2f) < 2f && z > 0 && z < 4);
				b.Floor(-hall, front, 6, 2, y, i == 0 ? Facing.Stone : Facing.Board);
				b.Floor(-e, front, wing, 1, y, Facing.Stone);
				b.Floor(hall, front, wing, 1, y, Facing.Stone);
				Dressed(b, V(e, y, back), V(-e, y, back), Row(wide, 'w', 1));
				Dressed(b, V(e, y, front), V(e, y, back), "w#w#w");
				Dressed(b, V(-e, y, back), V(-e, y, front), "w#w#w");
				Dressed(b, V(-e, y, front), V(-hall, y, front), Row(wing, 'w', 5, middle));
				Dressed(b, V(hall, y, front), V(e, y, front), Row(wing, 'w', 5, wing - 1 - middle));
				Dressed(b, V(-hall, y, Nose), V(hall, y, Nose), i == 0 ? "wwDDww" : "wwwwww");
				Dressed(b, V(hall, y, Nose), V(hall, y, front), "wD");
				Dressed(b, V(-hall, y, front), V(-hall, y, Nose), "Dw");
				b.Walls(V(hall, y, front), V(hall, y, back), i == 0 ? "|a|||" : "|d||d");
				b.Walls(V(-hall, y, back), V(-hall, y, front), i == 0 ? "|||a|" : "d||d|");
				Corner(FortressPart.PalaceCorner, y);
			}
			// The hall's stair climbs to a landing at the back, galleries run on from it to both sides.
			b.Storey = 0;
			b.Steps(V(0f, Plinth, front - 3.2f), 0f, High, 4f);
			float up = Plinth + High;
			b.Storey = 1;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Run(FortressPart.Balustrade, V(k * 2f, up, 3f), V(k * 2f, up, -3f));
				b.Add(FortressPart.BalustradePier, k * 2f, up, 3f);
				b.Add(FortressPart.BalustradePier, k * 2f, up, -3f);
			}
			b.Run(FortressPart.Balustrade, V(-2f, up, 3f), V(2f, up, 3f));
			// The arcades and the terraces over them.
			for (int k = -1; k <= 1; k += 2)
			{
				float inner = k * hall, outer = k * e;
				b.Storey = 0;
				Dressed(b, V(Math.Min(inner, outer), Plinth, loggia), V(Math.Max(inner, outer), Plinth, loggia), new string('A', wing));
				Dressed(b, V(outer, Plinth, k > 0 ? loggia : front), V(outer, Plinth, k > 0 ? front : loggia), "A");
				b.Add(FortressPart.ArcadeCorner, outer, Plinth, loggia);
				b.Storey = 1;
				b.Run(FortressPart.PalaceCornice, V(Math.Min(inner, outer), up, loggia), V(Math.Max(inner, outer), up, loggia));
				b.Add(FortressPart.PalaceCornice, outer, up, front + 1f, k * 90f);
				b.Add(FortressPart.PalaceCorniceCorner, V(outer, up, loggia), k > 0 ? 0f : 270f);
				b.Add(FortressPart.Urn, k * (hall + 0.7f), up, loggia - 0.7f);
				b.Storey = 0;
				float way = k * (e - 1f - (k > 0 ? wing - 1 - (wing - 1 - middle) : middle) * 2f);
				b.Steps(V(way, 0f, loggia + 0.26f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 2f);
				b.Goal(k > 0 ? "the right terrace" : "the left terrace", V(k * (hall + wing), up, loggia - 1.1f), 0.8f);
			}
			// Stone under it all, the steps to the doors.
			b.Storey = 0;
			var outline = new[] { V(-e, Plinth, loggia), V(-hall, Plinth, loggia), V(-hall, Plinth, Nose), V(hall, Plinth, Nose), V(hall, Plinth, loggia), V(e, Plinth, loggia), V(e, Plinth, back), V(-e, Plinth, back) };
			for (int i = 0; i < outline.Length; i++) b.Run(PieceRole.Foundation, outline[i], outline[(i + 1) % outline.Length], 2f, Facing.Stone);
			b.Steps(V(0f, 0f, Nose + 0.36f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 6f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FortressPart.Urn, k * 3.6f, 0f, Nose + 1f);
				b.Add(FortressPart.Topiary, k * 5.2f, 0f, Nose + 1.3f);
				b.Add(PieceRole.WallLantern, k * 2.0f, Plinth + 2.3f, Nose + 0.26f);
				b.Storey = 1;
				b.Add(PieceRole.Banner, k * 4f, Plinth + High + 3f, Nose + 0.34f);
				b.Storey = 0;
			}

			// ── Over it ──
			float top = Plinth + High * 2f;
			b.Storey = 2;
			b.Floor(-e, back, wide, 5, top, Facing.Stone);
			b.Floor(-hall, front, 6, 2, top, Facing.Stone);
			b.Run(FortressPart.PalaceCornice, V(e, top, back), V(-e, top, back));
			b.Run(FortressPart.PalaceCornice, V(e, top, front), V(e, top, back));
			b.Run(FortressPart.PalaceCornice, V(-e, top, back), V(-e, top, front));
			b.Run(FortressPart.PalaceCornice, V(-e, top, front), V(-hall, top, front));
			b.Run(FortressPart.PalaceCornice, V(hall, top, front), V(e, top, front));
			b.Run(FortressPart.PalaceCornice, V(-hall, top, Nose), V(hall, top, Nose));
			b.Run(FortressPart.PalaceCornice, V(hall, top, Nose), V(hall, top, front));
			b.Run(FortressPart.PalaceCornice, V(-hall, top, front), V(-hall, top, Nose));
			Corner(FortressPart.PalaceCorniceCorner, top);
			if (crown == "Dome") b.Add(FortressPart.PalaceDome, V(0f, top - 0.02f, 2f), 0f, Facing.Any, V(2.1f, 2.1f, 2.1f));
			else if (crown == "Pitched roof")
			{
				b.Roof(V(-(e + hall) * 0.5f + 0.1f, top + 0.25f, 0f), wing - 1, 4, RoofForm.Hip, 0.95f, Facing.Shingle);
				b.Roof(V((e + hall) * 0.5f - 0.1f, top + 0.25f, 0f), wing - 1, 4, RoofForm.Hip, 0.95f, Facing.Shingle);
				b.Roof(V(0f, top + 0.25f, 2f), 5, 6, RoofForm.Hip, 1.35f, Facing.Shingle);
			}
			for (int k = -1; k <= 1; k += 2) b.FlagAt(V(k * (crown == "Dome" ? e - 1.2f : e - 0.7f), top, back + 0.8f), 1.2f);
			b.Storey = 0;
			b.Goal("the hall", V(3.6f, Plinth, 6f));
			b.Goal("the gallery", V(4f, up, 0f));
			b.Goal("the left wing", V(-hall - wing, Plinth, 1.4f));
			b.Goal("the right wing", V(hall + wing + 0.8f, Plinth, 2.9f));
			b.Goal("the bedchamber", V(-hall - wing, up, 1.4f));
			b.Goal("the library", V(hall + wing, up, 1.4f));
			for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 2; i++) b.Closed(V(k * (hall + 2.3f), Plinth + i * High + 1.65f, 0.7f));
			if (b.Tick("Furnished")) PalaceRooms(b, e, hall, up);

			void Corner(FortressPart part, float y)
			{
				b.Add(part, e, y, front, 0f);
				b.Add(part, e, y, back, 90f);
				b.Add(part, -e, y, back, 180f);
				b.Add(part, -e, y, front, 270f);
				b.Add(part, hall, y, Nose, 0f);
				b.Add(part, -hall, y, Nose, 270f);
			}
		}

		private static void PalaceRooms(StructureBuild b, float e, float hall, float up)
		{
			const float line = 0.17f, back = -5f;
			float mid = (e + hall) * 0.5f, g = Plinth;
			// The hall.
			b.Add(FurniturePart.Rug, V(0f, g + 0.005f, 4.6f), 90f, Facing.Any, V(1.8f, 1f, 1.2f));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FurniturePart.Pedestal, k * 2.7f, g, 2.2f);
				b.Add(FurniturePart.Bust, k * 2.7f, g + 1.0f, 2.2f);
				b.Add(FurniturePart.Tapestry, V(k * (hall - 0.1f), g + 0.4f, 0f), -k * 90f);
				b.Add(FurniturePart.Bench, V(k * (hall - 0.5f), g, -1.8f), -k * 90f, Facing.Board);
				b.Add(PieceRole.Candle, k * 5.3f, g, Nose - 0.7f);
			}
			// The throne at the end of the left wing.
			b.Add(FurniturePart.Dais, V(-e + line, g, 0f), 90f, Facing.Any, V(1.4f, 1f, 1f));
			b.Add(FurniturePart.Throne, V(-e + 0.35f, g + 0.36f, 0f), 90f);
			b.Add(FurniturePart.Rug, V(-mid + 0.4f, g + 0.005f, 0f), 0f, Facing.Any, V(1.6f, 1f, 1f));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(FortressPart.Standard, -e + 0.7f, g, k * 2.6f);
				b.Add(FurniturePart.ArmourStand, V(-e + 1f, g, k * 4f), 90f, Facing.Metal);
				b.Add(PieceRole.Candle, -mid + 2.4f, g, k * 4.3f);
			}
			// A table for guests in the right one.
			for (int i = 0; i < (e - hall > 10f ? 3 : 2); i++) Board(b, V(hall + 3f + i * 2.62f, g, -0.6f), 0f, true, 1.28f);
			b.Add(FurniturePart.Fireplace, V(e - 3f, g, back + line), 0f, Facing.Stone);
			b.Add(FurniturePart.Dresser, V(e - line, g, 1.8f), 270f);
			b.Add(FurniturePart.Harp, V(hall + 1f, g, -4f), 40f);
			b.Add(PieceRole.Candle, e - 0.7f, g, 4.2f);
			// Bedchamber.
			b.Storey = 1;
			b.Add(FurniturePart.DoubleBed, V(-e + line, up, 0f), 90f);
			for (int k = -1; k <= 1; k += 2) b.Add(FurniturePart.NightStand, V(-e + line, up, k * 1.5f), 90f);
			b.Add(FurniturePart.Rug, V(-e + 3.2f, up + 0.005f, 0f), 90f);
			b.Add(FurniturePart.Fireplace, V(-e + 3f, up, back + line), 0f, Facing.Stone);
			b.Add(PieceRole.Wardrobe, V(-hall - 0.12f, up, 0f), 270f);
			b.Add(FurniturePart.Bathtub, V(-hall - 3.2f, up, -4f), 0f);
			b.Add(FurniturePart.Screen, V(-hall - 3.4f, up, -2.7f), 8f);
			b.Add(FurniturePart.Divan, V(-mid + 0.6f, up, -1.2f), 0f);
			// Library.
			for (int i = 0; i < 3; i++) b.Add(FurniturePart.Bookcase, V(hall + 0.1f, up, -1.7f + i * 1.3f), 90f, i == 1 ? Facing.Timber : Facing.Board);
			b.Add(FurniturePart.Bookcase, V(e - line, up, 2f), 270f, Facing.Board);
			b.Add(FurniturePart.Bookcase, V(e - line, up, -2f), 270f, Facing.Timber);
			b.Add(FurniturePart.MapTable, V(mid, up, -0.6f), 0f, Facing.Timber);
			b.Add(FurniturePart.Globe, V(mid + 1.9f, up, -1.4f));
			b.Add(FurniturePart.Desk, V(e - 3f, up, back + line));
			b.Add(FurniturePart.Chair, V(e - 3f, up, back + 1.5f), 180f, Facing.Board);
			b.Add(FurniturePart.Rug, V(mid, up + 0.004f, -0.6f));
			b.Storey = 0;
		}

		// ── The garden ──

		private static void PalaceGarden(StructureBuild b)
		{
			int beds = b.Whole("Beds");
			bool fountain = b.Choice("Heart") == "Fountain";
			const float bed = 4f, path = 2.2f, walk = 2f;
			// Two beds beside each other to both sides of the long walk, as many deep as it is told, before and behind the heart.
			const float court = 4f, x = walk + bed * 2f + path * 0.6f + 1.4f;
			float z = court + beds * (bed + path) + 0.6f;
			for (int s = -1; s <= 1; s += 2)
			{
				for (int i = 0; i < beds; i++)
				{
					float at = s * (court + bed * 0.5f + i * (bed + path));
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(FortressPart.Parterre, V(k * (walk + bed * 0.5f), 0.03f, at), b.Random.Range(4) * 90f);
						b.Add(FortressPart.Parterre, V(k * (walk + bed * 1.5f + path * 0.6f), 0.03f, at), b.Random.Range(4) * 90f);
						// Clipped trees where the beds end.
						float gap = at + s * (bed + path) * 0.5f;
						if (i < beds - 1) b.Add(FortressPart.Topiary, V(k * (walk + 0.45f), 0.03f, gap));
					}
				}
			}
			// The walks: down the middle, across, and round the heart.
			Paved(-2f, -z, 2, (int)Math.Round(z));
			for (int k = -1; k <= 1; k += 2)
			{
				int count = (int)Math.Round((x - 2f) / 2f);
				float each = (x - 2f) / count;
				for (int i = 0; i < count; i++) for (int n = 0; n < 2; n++) b.Add(PieceRole.Floor, V(k * (2f + each * (i + 0.5f)), 0.03f, n * 2f - 1f), 0f, Facing.Stone, V(each * 0.5f, 1f, 1f));
			}
			// The balustrade, open where the walks go out.
			for (int k = 0; k < 4; k++)
			{
				float along = k % 2 == 0 ? x : z, off = k % 2 == 0 ? z : x, open = 1.7f;
				using (b.At(Vector3.zero, k * 90f))
				{
					bool way = k != 2;
					if (way)
					{
						b.Run(FortressPart.Balustrade, V(-along, 0.03f, off), V(-open, 0.03f, off), 2f, Facing.Any, FortressPart.BalustradePier);
						b.Run(FortressPart.Balustrade, V(open, 0.03f, off), V(along, 0.03f, off), 2f, Facing.Any, FortressPart.BalustradePier);
						for (int n = -1; n <= 1; n += 2) b.Add(FortressPart.Urn, V(n * open, 0.03f, off));
					}
					else
					{
						// Blind at the back: a hedge behind a bench.
						b.Run(WallsPart.Hedge, V(-along + 0.5f, 0f, off - 0.1f), V(along - 0.5f, 0f, off - 0.1f));
						b.Add(FurniturePart.Bench, V(0f, 0.03f, off - 0.85f), 180f, Facing.Stone);
						for (int n = -1; n <= 1; n += 2) b.Add(FortressPart.Urn, V(n * 1.6f, 0.03f, off - 0.9f));
					}
					b.Add(FortressPart.BalustradePier, V(along, 0.03f, off));
				}
			}
			if (fountain)
			{
				b.RoundFloor(V(0f, 0.05f, 0f), 3.9f, Facing.Stone);
				b.Add(FortressPart.Fountain, V(0f, 0.05f, 0f));
				b.Add(FortressPart.FountainJet, V(0f, 0.05f, 0f));
				for (int k = 0; k < 4; k++) b.Add(FortressPart.Topiary, StructureMath.Turn(V(0f, 0.05f, 3.5f), k * 90f + 45f), k * 90f);
			}
			else
			{
				// Eight arches under a dome.
				const float inside = 2.4142f;
				b.RoundFloor(V(0f, 0.05f, 0f), 3.7f, Facing.Stone);
				b.Ring(FortressPart.Arcade, V(0f, 0.05f, 0f), inside, 8);
				b.Ring(FortressPart.ArcadeCorner, V(0f, 0.05f, 0f), inside * 1.0824f, 8, 22.5f);
				b.Storey = 1;
				b.Add(FortressPart.PalaceDome, V(0f, 0.05f + High, 0f), 0f, Facing.Any, V(1.36f, 1.2f, 1.36f));
				b.Storey = 0;
				b.Add(FurniturePart.Pedestal, 0f, 0.05f, 0f);
				b.Add(FurniturePart.Bust, 0f, 1.05f, 0f);
			}
			b.Goal("the heart", V(0f, 0.05f, fountain ? 3f : 1.4f));
			b.Goal("the back", V(0f, 0.03f, -z + 2.2f));
			b.Street(V(0f, 0f, z + 3f));

			void Paved(float x0, float z0, int wide, int deep)
			{
				for (int i = 0; i < wide; i++) for (int k = 0; k < deep; k++) b.Add(PieceRole.Floor, V(x0 + 1f + i * 2f, 0.03f, z0 + (k + 0.5f) * (-z0 * 2f / deep)), 0f, Facing.Stone, V(1f, 1f, -z0 / deep));
			}
		}

		// ── The maze ──

		private static void Maze(StructureBuild b)
		{
			int n = b.Whole("Breadth") | 1;
			const float lane = 2.5f, tall = 1.5f;
			float half = n * lane * 0.5f;
			// Walls to the right of and behind every cell; a walk that never crosses itself takes some away until every cell is reached.
			var right = new bool[n + 1, n];
			var behind = new bool[n, n + 1];
			for (int i = 0; i <= n; i++) for (int k = 0; k < n; k++) right[i, k] = behind[k, i] = true;
			var seen = new bool[n, n];
			int c = n / 2;
			var way = new Stack<(int, int)>();
			// The heart is a cell of its own with a single way in.
			seen[c, c] = true;
			way.Push((c, n - 1));
			seen[c, n - 1] = true;
			behind[c, n] = false;
			var free = new List<int>();
			while (way.Count > 0)
			{
				(int x, int z) = way.Peek();
				free.Clear();
				for (int d = 0; d < 4; d++)
				{
					int nx = x + (d == 1 ? 1 : d == 3 ? -1 : 0), nz = z + (d == 0 ? 1 : d == 2 ? -1 : 0);
					if (nx >= 0 && nz >= 0 && nx < n && nz < n && !seen[nx, nz]) free.Add(d);
				}
				if (free.Count == 0)
				{
					way.Pop();
					continue;
				}
				Open(x, z, free[b.Random.Range(free.Count)], true);
			}
			// Not from behind: the bench stands there.
			Open(c, c, b.Random.Pick(0, 1, 3), false);

			for (int i = 0; i <= n; i++)
			{
				// Lines of hedge as long as they go, so that they join.
				Lines(k => right[i, k], k => V(-half + i * lane, 0f, -half + k * lane));
				Lines(k => behind[k, i], k => V(-half + k * lane, 0f, -half + i * lane));
			}
			for (int i = 0; i <= n; i++)
			{
				for (int k = 0; k <= n; k++)
				{
					bool alongZ = k > 0 && right[i, k - 1] || k < n && right[i, k], alongX = i > 0 && behind[i - 1, k] || i < n && behind[i, k];
					bool ends = (k > 0 && right[i, k - 1]) != (k < n && right[i, k]) || (i > 0 && behind[i - 1, k]) != (i < n && behind[i, k]);
					if (alongX && alongZ || ends) b.Add(WallsPart.HedgePost, V(-half + i * lane, 0f, -half + k * lane), 0f, Facing.Any, V(1f, tall * 0.98f, 1f));
				}
			}
			for (int k = -1; k <= 1; k += 2) b.Add(FortressPart.Urn, k * (lane * 0.5f + 0.75f), 0f, half + 0.5f);
			b.Add(FortressPart.Topiary, 0.72f, 0f, -0.72f);
			b.Add(FurniturePart.Bench, V(-0.35f, 0f, -0.72f), 0f, Facing.Stone, V(0.7f, 1f, 1f));
			b.Goal("the heart", V(0f, 0f, 0.3f), 0.9f);
			b.Goal("the first lane", V(0f, 0f, half - lane * 0.5f), 0.6f);
			b.Street(V(0f, 0f, half + 2.5f));

			void Open(int x, int z, int d, bool go)
			{
				if (d == 0) behind[x, z + 1] = false;
				else if (d == 1) right[x + 1, z] = false;
				else if (d == 2) behind[x, z] = false;
				else right[x, z] = false;
				if (!go) return;
				int nx = x + (d == 1 ? 1 : d == 3 ? -1 : 0), nz = z + (d == 0 ? 1 : d == 2 ? -1 : 0);
				seen[nx, nz] = true;
				way.Push((nx, nz));
			}

			void Lines(Func<int, bool> wall, Func<int, Vector3> at)
			{
				for (int k = 0; k < n; k++)
				{
					if (!wall(k)) continue;
					int from = k;
					while (k < n && wall(k)) k++;
					Vector3 a = at(from), z = at(k);
					int count = Math.Max(1, (int)Math.Round(StructureMath.Length(z - a) / 2f));
					for (int i = 0; i < count; i++) b.Add(WallsPart.Hedge, a + (z - a) * ((i + 0.5f) / count), StructureMath.YawAlong(z - a), Facing.Any, V(StructureMath.Length(z - a) / count * 0.5f, tall, 0.8f));
				}
			}
		}

		// ── The kasbah ──

		/// <summary>Walls of rammed earth, a letter for every 2 m: wall, <c>w</c>indow, <c>D</c>oor, <c>.</c> nothing.</summary>
		private static void Rammed(StructureBuild b, Vector3 from, Vector3 to, string pattern)
		{
			Vector3 step = (to - from) * (1f / pattern.Length);
			float yaw = StructureMath.YawAlong(to - from);
			for (int i = 0; i < pattern.Length; i++)
			{
				Vector3 at = from + step * (i + 0.5f);
				switch (pattern[i])
				{
					case '#': b.Add(FortressPart.KasbahWall, at, yaw); break;
					case 'w': b.Add(FortressPart.KasbahWindow, at, yaw); break;
					case 'D':
						b.Add(FortressPart.KasbahDoor, at, yaw);
						b.Door(PieceRole.DoorLeaf, at + StructureMath.Turn(V(-StructureMeasures.DoorWidth * 0.5f, 0f, 0.1f), yaw), yaw, 100f);
						break;
				}
			}
		}

		private static void KasbahFort(StructureBuild b)
		{
			int n = b.Whole("Breadth"), tall = b.Whole("Towers"), highest = b.Random.Range(4);
			float x = n, z = n + 1f;
			int deepCells = n + 1;
			const float y0 = 0.02f;
			float top = y0 + High;
			// Towers of 2 by 2 cells stand on the corners, rooms 2 cells deep between them, the front is a wall with the gate.
			float cx = x - 2f, cz = z - 2f;
			b.Storey = 0;
			int gate = (n - 4) / 2;
			string face = new string('#', n - 4);
			char[] front = face.ToCharArray();
			front[gate] = 'D';
			Rammed(b, V(-x + 4f, y0, z), V(x - 4f, y0, z), new string(front));
			string side = Spread(deepCells - 4, 'w'), rear = Spread(n - 4, 'w');
			Rammed(b, V(x, y0, z - 4f), V(x, y0, -z + 4f), side);
			Rammed(b, V(-x, y0, -z + 4f), V(-x, y0, z - 4f), side);
			Rammed(b, V(x - 4f, y0, -z), V(-x + 4f, y0, -z), rear);
			// Towards the court: doors and windows by turns.
			int longSide = deepCells - 4, broad = n - 4;
			Rammed(b, V(-x + 4f, y0, z - 4f), V(-x + 4f, y0, -z + 4f), Doors(longSide));
			Rammed(b, V(x - 4f, y0, -z + 4f), V(x - 4f, y0, z - 4f), Doors(longSide));
			Rammed(b, V(-x + 4f, y0, -z + 4f), V(x - 4f, y0, -z + 4f), Doors(broad));
			// Floors of the rooms, the terraces over them.
			for (int i = 0; i < 2; i++)
			{
				b.Storey = i;
				float y = y0 + i * High;
				Facing laid = i == 0 ? Facing.Stone : Facing.Any;
				PieceRole role = i == 0 ? PieceRole.Floor : PieceRole.FlatRoof;
				b.Cells(role, -x, -z + 4f, 2, longSide, y, laid);
				b.Cells(role, x - 4f, -z + 4f, 2, longSide, y, laid);
				b.Cells(role, -x + 4f, -z, broad, 2, y, laid);
			}
			b.Storey = 1;
			Crowned(V(-x + 4f, top, z), V(x - 4f, top, z));
			Crowned(V(x, top, z - 4f), V(x, top, -z + 4f));
			Crowned(V(-x, top, -z + 4f), V(-x, top, z - 4f));
			// The terraces' edges over the court, open where the stair comes up.
			b.Run(PieceRole.Parapet, V(-x + 4f, top, z - 4f), V(-x + 4f, top, -z + 6f), 2f, Facing.Adobe);
			b.Run(PieceRole.Parapet, V(x - 4f, top, -z + 4f), V(x - 4f, top, z - 4f), 2f, Facing.Adobe);
			b.Storey = 0;
			float run = StructureBuild.StairRun(High);
			b.Steps(V(-x + 5.3f, y0, -z + 5f + run), 0f, High, 1.8f);
			// The landing at its head.
			b.Landing(V(-x + 5.3f, top, -z + 5.02f), 0f, 1.8f, 1.02f, top);
			b.Storey = 1;
			// The upper rooms at the back.
			Rammed(b, V(x - 4f, top, -z), V(-x + 4f, top, -z), Spread(broad, 'w'));
			var court = Spread(broad, 'w').ToCharArray();
			court[broad / 2] = 'D';
			Rammed(b, V(-x + 4f, top, -z + 4f), V(x - 4f, top, -z + 4f), new string(court));
			b.Run(PieceRole.Deck, V(-x + 6.2f, top, -z + 5f), V(x - 4f, top, -z + 5f));

			for (int k = 0; k < 4; k++)
			{
				float sx = k == 0 || k == 1 ? 1f : -1f, sz = k == 0 || k == 3 ? 1f : -1f;
				bool behind = sz < 0f;
				int storeys = tall + (k == highest ? 1 : 0);
				for (int i = 0; i < storeys; i++)
				{
					b.Storey = i;
					float y = y0 + i * High;
					b.Cells(i == 0 ? PieceRole.Floor : PieceRole.Floor, sx * cx - 2f, sz * cz - 2f, 2, 2, y, i == 0 ? Facing.Stone : Facing.Board);
					var walls = new string[4];
					for (int s = 0; s < 4; s++) walls[s] = i == 0 ? "##" : (s + i + k) % 2 == 0 ? "w#" : "#w";
					// Into the rooms beside it below, out on to the terraces above.
					int toSide = behind ? 0 : 2, toBack = sx > 0f ? 3 : 1;
					if (i < 2)
					{
						walls[toSide] = "#D";
						if (behind) walls[toBack] = "D#";
						else walls[toBack] = "##";
					}
					Vector3 m = V(sx * cx, y, sz * cz);
					Rammed(b, m + V(-2f, 0f, 2f), m + V(2f, 0f, 2f), walls[0]);
					Rammed(b, m + V(2f, 0f, 2f), m + V(2f, 0f, -2f), walls[1]);
					Rammed(b, m + V(2f, 0f, -2f), m + V(-2f, 0f, -2f), walls[2]);
					Rammed(b, m + V(-2f, 0f, -2f), m + V(-2f, 0f, 2f), walls[3]);
					Around(FortressPart.KasbahCorner, m);
				}
				b.Storey = storeys;
				Vector3 head = V(sx * cx, y0 + storeys * High, sz * cz);
				b.Cells(PieceRole.FlatRoof, head.x - 2f, head.z - 2f, 2, 2, head.y);
				for (int s = 0; s < 4; s++) using (b.At(head, s * 90f)) b.Run(FortressPart.KasbahCrown, V(-2f, 0f, 2f), V(2f, 0f, 2f));
				Around(FortressPart.KasbahHorn, head);
			}
			// The roof over the back.
			b.Storey = 2;
			float roof = y0 + High * 2f;
			b.Cells(PieceRole.FlatRoof, -x + 4f, -z, broad, 2, roof);
			Crowned(V(x - 4f, roof, -z), V(-x + 4f, roof, -z));
			Crowned(V(-x + 4f, roof, -z + 4f), V(x - 4f, roof, -z + 4f));

			// ── In the court and the rooms ──
			b.Storey = 0;
			b.Goal("the court", V(0f, 0f, 1.5f));
			b.Goal("the left rooms", V(-x + 2f, y0, 0f));
			b.Goal("the right rooms", V(x - 2f, y0, 0f));
			b.Goal("the back rooms", V(0f, y0, -z + 2.4f));
			b.Goal("the terrace", V(-x + 2f, top, 0f));
			b.Goal("the upper rooms", V(0.6f, top, -z + 2.4f));
			b.Goal("a tower", V(-cx, y0, -cz), 0.9f);
			Well(b, V(1.8f, 0f, 3f), 0f);
			b.Add(FurniturePart.Rug, V(-x + 2f, y0 + 0.005f, 1f), 90f);
			b.Add(FurniturePart.Cushions, -x + 1.9f, y0, 1f);
			b.Add(FurniturePart.Divan, V(-x + 0.3f, y0, -2.4f), 90f);
			for (int i = 0; i < 3; i++) b.Add(FurniturePart.Pot, V(x - 0.65f, y0, -2.8f + i * 0.85f), i * 80f);
			b.Add(FurniturePart.Shelving, V(x - 0.2f, y0, 1.6f), 270f);
			b.Add(FurniturePart.Loom, V(1.5f, y0, -z + 0.9f));
			b.Add(FurniturePart.Pot, 3.4f, 0f, z - 1f);
			b.Add(FurniturePart.Pot, 4.2f, 0f, z - 0.8f, 50f);
			b.Add(PieceRole.Brazier, -2f, 0f, z - 1.6f);
			// Shade over a seat, goods that came in with the last caravan.
			float shade = x - 4f - 1.6f;
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Awning, V(x - 4.22f, y0, -1f + k * 1f), 270f);
			b.Add(FurniturePart.Rug, V(shade, 0.01f, -1f), 90f);
			b.Add(FurniturePart.Cushions, shade, 0.02f, -1f);
			b.Add(PieceRole.Crate, x - 5f, 0f, z - 2f, 10f);
			b.Add(PieceRole.Sacks, x - 6.2f, 0f, z - 1.2f, 200f);
			b.Add(FurniturePart.Basket, x - 5.2f, 0f, z - 3.2f);
			b.Add(PieceRole.Bench, -x + 4.5f, 0f, 3f, 90f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, V(-x + 4f + (gate + 0.5f) * 2f + k * 1.15f, 1.9f, z + 0.38f));
			b.Storey = 1;
			b.Add(FurniturePart.Bed, V(x - 5.4f, top, -z + 0.2f));
			b.Add(FurniturePart.Divan, V(-x + 5.6f, top, -z + 0.4f));
			b.Add(FurniturePart.Rug, V(0f, top + 0.005f, -z + 2f));
			b.Storey = 0;

			void Crowned(Vector3 from, Vector3 to) => b.Run(FortressPart.KasbahCrown, from, to);

			void Around(FortressPart part, Vector3 m)
			{
				b.Add(part, m + V(2f, 0f, 2f), 0f);
				b.Add(part, m + V(2f, 0f, -2f), 90f);
				b.Add(part, m + V(-2f, 0f, -2f), 180f);
				b.Add(part, m + V(-2f, 0f, 2f), 270f);
			}

			string Spread(int count, char hole)
			{
				var row = new char[count];
				for (int i = 0; i < count; i++) row[i] = i % 2 == 1 ? hole : '#';
				return new string(row);
			}

			string Doors(int count)
			{
				var row = new char[count];
				for (int i = 0; i < count; i++) row[i] = i == count / 2 ? 'D' : i % 2 == (count / 2 + 1) % 2 ? '#' : 'w';
				return new string(row);
			}
		}
	}
}
