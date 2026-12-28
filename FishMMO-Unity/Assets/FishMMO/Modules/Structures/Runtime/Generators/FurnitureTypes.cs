using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands in a room.</summary>
	/// <remarks>
	/// Furniture for a wall has its back at z = 0 and its front towards +z; a table and what else is walked round has its
	/// middle at the pivot. What hangs on a wall or from a ceiling has its foot on the floor below, and a Height.
	/// </remarks>
	internal static partial class FurnitureTypes
	{
		internal static void Add(List<StructureType> list)
		{
			AddSeats(list);
			AddBeds(list);
			AddTables(list);
			AddStorage(list);
			AddGoods(list);
			AddWalls(list);
			AddTrades(list);
			AddLore(list);
			AddRooms(list);
			AddSets(list);
		}

		// ── How they are all listed ──

		private static StructureType Type(string id, string name, string description, float wide, float deep, float high, Action<StructureBuild> build) =>
			new StructureType("furniture." + id, name, description, build).Size(wide, deep, high).Budget(5000, 6);

		/// <summary>A choice of makes whose first entry leaves it to the land; read with <see cref="Make"/>.</summary>
		private static StructureType Makes(this StructureType type, params string[] names)
		{
			var all = new string[names.Length + 1];
			all[0] = "Suits the land";
			names.CopyTo(all, 1);
			return type.Choice("Make", all, 0, "How it's made.");
		}

		/// <summary>The make somebody chose, or what the land would build.</summary>
		private static Facing Make(StructureBuild b, Facing[] makes, Func<Facing> suits)
		{
			int chosen = b.Whole("Make");
			return chosen > 0 ? makes[chosen - 1] : suits();
		}

		private static Facing Any(StructureBuild b, params Facing[] of) => of[b.Random.Range(of.Length)];
		private static Vector3 All(float size) => new Vector3(size, size, size);
		private static bool Rich(StructureBuild b) => b.Is("elven", "mediterranean", "desert");
		private static bool Rough(StructureBuild b) => b.Is("northern", "swamp", "ice", "blight", "steppe", "mountain");

		private static Vector3 Round(float degrees, float radius, float y = 0f)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * radius, y, c * radius);
		}

		/// <summary>On a wall: the foot is on the floor, the thing where the Height says; what already knows its height is moved by the difference.</summary>
		private static void Hang(StructureBuild b, FurniturePart part, Facing make, float own = 0f, float x = 0f)
		{
			b.Afloat();
			b.Add(part, x, b.Number("Height") - own, 0f, 0f, make);
		}

		// ── Seats ──

		private static readonly Facing[] chairs = { Facing.Timber, Facing.Board, Facing.Cloth, Facing.Metal, Facing.Log };
		private static readonly Facing[] stools = { Facing.Timber, Facing.Board, Facing.Cloth, Facing.Log, Facing.Metal };
		private static readonly Facing[] benches = { Facing.Timber, Facing.Board, Facing.Stone };
		private static readonly Facing[] thrones = { Facing.Timber, Facing.Stone, Facing.Bone, Facing.Marble };

		private static Facing ChairOf(StructureBuild b) => b.Is("swamp", "ice") ? Any(b, Facing.Log, Facing.Timber) : b.Is("desert", "steppe") ? Any(b, Facing.Metal, Facing.Timber) : Any(b, Facing.Timber, Facing.Timber, Facing.Board);
		private static Facing StoolOf(StructureBuild b) => b.Is("swamp", "ice", "blight") ? Facing.Log : b.Is("desert", "elven") ? Facing.Cloth : Any(b, Facing.Timber, Facing.Board);
		private static Facing ThroneOf(StructureBuild b) => b.Is("blight", "ice", "steppe") ? Facing.Bone : b.Is("volcanic", "mountain", "desert", "jungle") ? Facing.Stone : b.Is("elven", "mediterranean", "coastal") ? Facing.Marble : Facing.Timber;

		private static void AddSeats(List<StructureType> list)
		{
			list.Add(Type("chair", "Chair", "A chair, from a stump with a back to a wing chair by the fire.", 1f, 1f, 1.5f, b => b.Add(FurniturePart.Chair, 0f, 0f, 0f, 0f, Make(b, chairs, () => ChairOf(b))))
				.Makes("Ladder-back", "Panelled armchair", "Wing chair", "Folding chair", "Stump"));
			list.Add(Type("stool", "Stool", "A stool, or a few of them.", 2f, 2f, 0.9f, b =>
			{
				Facing make = Make(b, stools, () => StoolOf(b));
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++) b.Add(FurniturePart.Stool, count == 1 ? Vector3.zero : Round(i * 360f / count + 20f, 0.42f + 0.08f * count), b.Random.Range(24) * 15f, make);
			}).InPlaceOf("Stool").Makes("Milking stool", "Joint stool", "Padded drum", "Stump", "High bar stool").Whole("Count", 1, 4, 1, "How many stand together."));
			list.Add(Type("bench", "Bench", "A bench for a wall, a table or a garden.", 5.8f, 1f, 1.6f, b =>
			{
				Facing make = Make(b, benches, () => b.Is("mountain", "volcanic", "desert") ? Facing.Stone : Any(b, Facing.Timber, Facing.Timber, Facing.Board));
				int length = b.Whole("Length");
				// The settle stands against a wall; the other two have their middle at the pivot, so they move to the wall as well.
				for (int i = 0; i < length; i++) b.Add(FurniturePart.Bench, (i - (length - 1) * 0.5f) * 1.84f, 0f, make == Facing.Board ? 0f : 0.25f, 0f, make);
			}).InPlaceOf("Bench").Makes("Plank bench", "High settle", "Stone bench").Whole("Length", 1, 3, 1, "How many in a line."));
			list.Add(Type("throne", "Throne", "The seat a hall is built round.", 6f, 3.2f, 3f, b =>
			{
				Facing make = Make(b, thrones, () => ThroneOf(b));
				bool dais = b.Tick("Dais");
				if (dais) b.Add(FurniturePart.Dais, 0f, 0f, 0f);
				b.Add(FurniturePart.Throne, 0f, dais ? 0.36f : 0f, 0.3f, 0f, make);
				if (!b.Tick("Attended")) return;
				for (int k = -1; k <= 1; k += 2)
				{
					if (b.Is("blight", "ice", "northern", "volcanic")) b.Add(FurniturePart.ArmourStand, k * 1.85f, 0f, 0.4f, k * -12f, k > 0 ? Facing.Cloth : Facing.Metal);
					else if (b.Is("jungle", "coastal", "elven", "desert")) b.Add(FurniturePart.Planter, k * 1.85f, 0f, 0.6f, k * 60f, b.Is("elven") ? Facing.Any : Facing.Thatch);
					else
					{
						b.Add(FurniturePart.Pedestal, k * 1.85f, 0f, 0.4f, 0f, Facing.Stone);
						b.Add(FurniturePart.Bust, k * 1.85f, 1f, 0.4f, k * -20f);
					}
				}
			}).InPlaceOf("Throne").Budget(9000, 9).Makes("Carved oak", "Stone with runes", "Bone", "Marble").Tick("Dais", true, "Raised on two steps with a carpet.").Tick("Attended", true, "Armour, busts or palms at both sides."));
			list.Add(Type("divan", "Divan", "A long padded seat with bolsters.", 3.2f, 1.6f, 1.1f, b =>
			{
				b.Add(FurniturePart.Divan, 0f, 0f, 0.05f);
				if (b.Tick("Side table")) { b.Add(FurniturePart.Stool, 1.3f, 0f, 0.4f, 0f, Facing.Board); b.Add(FurniturePart.Pot, 1.3f, 0.48f, 0.4f, 30f, Facing.Metal, All(0.7f)); }
			}).In("desert", "elven", "mediterranean", "steppe").Tick("Side table", true, "A stool with a jug beside it."));
			list.Add(Type("cushion-circle", "Cushion circle", "A low table with cushions round it, for tea and long talk.", 4.4f, 4.4f, 0.9f, b =>
			{
				if (b.Tick("Rug")) b.Add(FurniturePart.Rug, 0f, 0f, 0f, 0f, Facing.Cloth, new Vector3(1.5f, 1f, 2f));
				b.Add(FurniturePart.Table, 0f, 0.012f, 0f, 0f, Facing.Cloth);
				b.Add(FurniturePart.TopSet, 0f, 0.35f, 0f, 0f, b.Chance(0.5f) ? Facing.Cloth : Facing.Metal);
				int seats = b.Whole("Seats");
				for (int i = 0; i < seats; i++)
				{
					float turn = i * 360f / seats + 45f;
					b.Add(FurniturePart.Cushions, Round(turn, 1.25f, 0.012f), turn + 180f, Facing.Any, All(0.75f));
				}
			}).In("desert", "steppe", "jungle", "elven").Budget(9000, 6).Whole("Seats", 2, 4, 4, "Heaps of cushions.").Tick("Rug", true, "A rug under it all."));
		}

		// ── Beds ──

		private static readonly Facing[] cots = { Facing.Cloth, Facing.Thatch, Facing.Bone };
		private static readonly string[] ranks = { "Plain", "Carved", "Plain double", "Carved double", "Four-poster" };

		private static void AddBeds(List<StructureType> list)
		{
			list.Add(Type("bed", "Bed", "A bed with its head at the wall, from a servant's to a four-poster.", 4.6f, 3.6f, 2.4f, b =>
			{
				int rank = b.Whole("Rank");
				FurniturePart part = rank < 2 ? FurniturePart.Bed : FurniturePart.DoubleBed;
				Facing make = rank == 4 ? Facing.Cloth : rank % 2 == 1 ? Facing.Board : Facing.Timber;
				float half = rank < 2 ? 0.53f : rank == 4 ? 0.95f : 0.83f;
				b.Add(part, 0f, 0f, 0f, 0f, make);
				if (b.Tick("Night stands"))
				{
					b.Add(FurniturePart.NightStand, half + 0.35f, 0f, 0.03f);
					if (rank > 1) b.Add(FurniturePart.NightStand, -half - 0.35f, 0f, 0.03f);
				}
				if (b.Tick("Chest")) b.Add(FurniturePart.Chest, 0f, 0f, 2.25f, 0f, rank > 2 ? Facing.Cloth : rank > 0 ? Facing.Board : Facing.Timber);
				if (b.Tick("Rug")) b.Add(FurniturePart.Rug, half + 0.55f, 0f, 1.35f, 0f, Rough(b) ? Facing.Bone : Any(b, Facing.Board, Facing.Cloth), new Vector3(0.6f, 1f, 1f));
			}).InPlaceOf("Bed").Budget(11000, 7).Choice("Rank", ranks, -1, "Whose bed it is.").Tick("Night stands", true, "One at a single bed, two at a double.").Tick("Chest", true, "A chest at the foot.").Tick("Rug", true, "A rug to step out on."));
			list.Add(Type("bunk-bed", "Bunk beds", "Two sleep over one another; a row of them makes a barracks.", 9.2f, 3f, 2.2f, b =>
			{
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++)
				{
					float x = (i - (count - 1) * 0.5f) * 1.75f;
					b.Add(FurniturePart.Bunk, x, 0f, 0f);
					if (b.Tick("Lockers")) b.Add(FurniturePart.Chest, x, 0f, 2.15f, 0f, Facing.Timber, new Vector3(0.8f, 0.8f, 0.8f));
				}
			}).InPlaceOf("BunkBed").Budget(15000, 6).Whole("Count", 1, 5, 2, "Bunks beside one another.").Tick("Lockers", true, "A footlocker at each."));
			list.Add(Type("cot", "Cots and straw beds", "What travellers, soldiers and the sick sleep on.", 9f, 2.8f, 0.9f, b =>
			{
				Facing make = Make(b, cots, () => b.Is("ice", "northern", "steppe") ? Facing.Bone : Any(b, Facing.Thatch, Facing.Cloth));
				int count = b.Whole("Count");
				for (int i = 0; i < count; i++)
				{
					float x = (i - (count - 1) * 0.5f) * 1.55f;
					b.Add(FurniturePart.Cot, x, 0f, 0.15f, make == Facing.Cloth ? 0f : b.Random.Between(-5f, 5f), make);
					if (b.Chance(0.5f)) b.Add(FurniturePart.Basket, x + 0.76f, 0f, 0.35f, b.Random.Range(24) * 15f, Any(b, Facing.Thatch, Facing.Cloth), All(0.75f));
				}
			}).InPlaceOf("StrawBed").Budget(9000, 6).Makes("Folding cot", "Straw and blanket", "Furs").Whole("Count", 1, 5, 1, "How many in a row."));
			list.Add(Type("crib", "Crib", "A rocking crib, a chair and a toy chest beside it.", 2.6f, 1.6f, 1.4f, b =>
			{
				b.Swaying(FurniturePart.Crib, new Vector3(0f, 0f, 0.6f), 90f, b.Tick("Rocking") ? 3f : 0f, null, 0.35f);
				b.Add(FurniturePart.Stool, 0.9f, 0f, 0.65f, 40f, Facing.Timber);
				b.Add(FurniturePart.Basket, -0.9f, 0f, 0.4f, 0f, Facing.Cloth, All(0.8f));
			}).Tick("Rocking", false, "Somebody rocks it, though nobody is there."));
			list.Add(Type("hammock", "Hammock", "Slung between two posts, or from hooks in the walls.", 3.4f, 1.4f, 2.1f, b =>
			{
				if (b.Tick("Posts")) for (int k = -1; k <= 1; k += 2) b.Add(FurniturePart.Hammock, k * 1.32f, 0f, 0f, k > 0 ? 0f : 180f, Facing.Timber);
				else b.Afloat();
				b.Swaying(FurniturePart.Hammock, Vector3.zero, 0f, 3f, new Vector3(1f, 0f, 0f), 0.25f, Facing.Cloth);
			}).In("coastal", "jungle", "swamp").Tick("Posts", true, "Two posts to hold it. Without, the ropes end at the walls."));
		}

		// ── Tables ──

		private static readonly Facing[] tables = { Facing.Timber, Facing.Board, Facing.Marble, Facing.Stone, Facing.Log };
		private static readonly string[] laid = { "Nothing", "A plain meal", "A feast", "Papers", "Cards and drink", "Cooking" };
		private static readonly Facing[] settings = { Facing.Any, Facing.Timber, Facing.Cloth, Facing.Board, Facing.Metal, Facing.Stone };

		private static void AddTables(List<StructureType> list)
		{
			list.Add(Type("table", "Table", "A table with seats round it and something laid on it, for two or for a feast.", 8f, 2.9f, 1.4f, Table).InPlaceOf("Table").Budget(34000, 8)
				.Makes("Trestle", "Turned legs", "Round", "Stone", "Half logs").Whole("Length", 1, 4, 1, "Tables end to end.").Choice("Laid", laid, -1, "What's on it.")
				.Choice("Seats", new[] { "None", "Stools", "Benches", "Chairs" }, -1, "What people sit on."));
			list.Add(Type("games-table", "Games table", "Chess, half played, and two seats.", 2.6f, 1.6f, 1.5f, b =>
			{
				b.Add(FurniturePart.GamesTable, 0f, 0f, 0f, 90f);
				Facing seat = Make(b, chairs, () => ChairOf(b));
				b.Add(FurniturePart.Chair, -0.95f, 0f, 0f, 90f + b.Random.Between(-8f, 8f), seat);
				b.Add(FurniturePart.Chair, 0.95f, 0f, 0f, 270f + b.Random.Between(-8f, 8f), seat);
			}).Makes("Ladder-back", "Panelled armchair", "Wing chair", "Folding chair", "Stump"));
			list.Add(Type("map-table", "Map table", "A war table with marked forces, or a sea chart with its courses.", 2.6f, 2.6f, 1.6f, b =>
			{
				b.Add(FurniturePart.MapTable, 0f, 0f, 0f, 0f, b.Whole("Chart") == 0 ? Facing.Timber : Facing.Coral);
				if (!b.Tick("Stools")) return;
				for (int k = -1; k <= 1; k += 2) b.Add(FurniturePart.Stool, k * 0.55f, 0f, 0.82f * k, b.Random.Range(24) * 15f, StoolOf(b));
			}).InPlaceOf("MapTable").Choice("Chart", new[] { "Land and armies", "Sea" }, -1, "What's drawn on it.").Tick("Stools", true, "Two stools at it."));
			list.Add(Type("star-table", "Star chart table", "Charts of the sky and an astrolabe, flat or on a slope.", 2.4f, 2.2f, 1.6f, b =>
			{
				b.Add(FurniturePart.StarDesk, 0f, 0f, 0f, 0f, b.Whole("Form") == 0 ? Facing.Timber : Facing.Board);
				b.Add(FurniturePart.Stool, 0.1f, 0f, 0.85f, 15f, StoolOf(b));
			}).InPlaceOf("StarChartTable").Choice("Form", new[] { "Table", "Sloping desk" }, -1, "Flat or sloping."));
			list.Add(Type("night-stand", "Night stand", "Two drawers, a book and a candle.", 0.8f, 0.6f, 1f, b => b.Add(FurniturePart.NightStand, 0f, 0f, 0.02f)));
			list.Add(Type("desk", "Desk", "Where somebody writes: two stacks of drawers, or a clerk's high slope.", 2.2f, 2f, 1.7f, b =>
			{
				bool slope = b.Whole("Form") == 1;
				b.Add(FurniturePart.Desk, 0f, 0f, 0f, 0f, slope ? Facing.Board : Facing.Timber);
				if (b.Tick("Seat"))
				{
					if (slope) b.Add(FurniturePart.Stool, 0f, 0f, 0.95f, 0f, Facing.Metal);
					else b.Add(FurniturePart.Chair, 0.04f, 0f, 1.18f, 180f + b.Random.Between(-14f, 14f), b.Chance(0.6f) ? Facing.Board : Facing.Timber);
				}
				if (b.Tick("Books")) b.Add(FurniturePart.BookPile, slope ? 0.72f : -0.92f, 0f, 0.3f, b.Random.Range(24) * 15f);
			}).InPlaceOf("Desk").Choice("Form", new[] { "Writing desk", "Slant desk" }, -1, "What kind.").Tick("Seat", true, "A chair or a high stool.").Tick("Books", true, "A pile of books on the floor."));
		}

		private static void Table(StructureBuild b)
		{
			Facing make = Make(b, tables, () => b.Is("mountain", "volcanic") ? Any(b, Facing.Stone, Facing.Timber) : b.Is("swamp", "ice", "blight") ? Facing.Log : Rich(b) ? Any(b, Facing.Board, Facing.Marble) : Any(b, Facing.Timber, Facing.Board));
			int length = b.Whole("Length"), seats = b.Whole("Seats");
			Facing laying = settings[b.Whole("Laid")];
			bool round = make == Facing.Marble;
			Facing chair = ChairOf(b), stool = StoolOf(b);
			float top = make == Facing.Log ? 0.79f : 0.762f, pitch = round ? 2.1f : 1.82f;
			for (int i = 0; i < length; i++)
			{
				using (b.At((i - (length - 1) * 0.5f) * pitch, 0f, 0f))
				{
					b.Add(FurniturePart.Table, 0f, 0f, 0f, 0f, make);
					if (round)
					{
						if (laying != Facing.Any) b.Add(FurniturePart.TopSet, 0f, top, 0f, b.Random.Range(4) * 90f, laying);
						// Four round a table; at a line of them nobody sits between two.
						for (int k = 0; k < 4; k++)
						{
							float turn = 45f + 90f * k;
							if (length > 1) turn = k < 2 ? -25f + 50f * k : 155f + 50f * (k - 2);
							if (seats == 1 || seats == 2) b.Add(FurniturePart.Stool, Round(turn, 0.78f), b.Random.Range(24) * 15f, stool);
							else if (seats == 3) b.Add(FurniturePart.Chair, Round(turn, 1.1f), turn + 180f + b.Random.Between(-7f, 7f), chair);
						}
						continue;
					}
					if (laying != Facing.Any)
					{
						b.Add(FurniturePart.TopSet, -0.44f, top, 0f, 0f, laying);
						b.Add(FurniturePart.TopSet, 0.44f, top, 0f, 180f, laying);
					}
					for (int side = -1; side <= 1; side += 2)
					{
						if (seats == 2) b.Add(FurniturePart.Bench, 0f, 0f, side * 0.66f, side > 0 ? 0f : 180f, make == Facing.Stone ? Facing.Stone : Facing.Timber);
						else if (seats != 0) for (int k = -1; k <= 1; k += 2)
						{
							if (seats == 1) b.Add(FurniturePart.Stool, k * 0.45f, 0f, side * 0.68f, b.Random.Range(24) * 15f, stool);
							else b.Add(FurniturePart.Chair, k * 0.45f, 0f, side * (0.92f + b.Random.Between(0f, 0.12f)), (side > 0 ? 180f : 0f) + b.Random.Between(-6f, 6f), chair);
						}
					}
				}
			}
		}

		// ── What things are kept in ──

		private static void AddStorage(List<StructureType> list)
		{
			list.Add(Type("chest", "Chest", "A chest for clothes, tools or treasure.", 1.6f, 1f, 0.9f, b => b.Add(FurniturePart.Chest, 0f, 0f, 0.03f, 0f, Make(b, new[] { Facing.Timber, Facing.Board, Facing.Cloth }, () => Any(b, Facing.Timber, Facing.Board))))
				.InPlaceOf("Chest").Makes("Planks", "Domed and bound", "Painted dower chest"));
			list.Add(Type("strongbox", "Strongbox", "What a lord or a merchant locks away, bound in iron or all of it.", 2.6f, 1.6f, 0.9f, b =>
			{
				b.Add(FurniturePart.Strongbox, 0f, 0f, 0.03f, 0f, b.Whole("Form") == 0 ? Facing.Timber : Facing.Metal);
				if (!b.Tick("Hoard")) return;
				b.Add(FurniturePart.Hoard, 0.85f, 0f, 0.6f, b.Random.Range(24) * 15f, Facing.Any, All(0.8f));
			}).InPlaceOf("Strongbox").Choice("Form", new[] { "Bound oak", "Iron" }, -1, "What it's made of.").Tick("Hoard", false, "A heap of coin beside it."));
			list.Add(Type("hoard", "Hoard", "Gold in a heap, a cup or a crown in it.", 5f, 5f, 1.4f, b =>
			{
				float size = b.Number("Scale");
				b.Add(FurniturePart.Hoard, 0f, 0f, 0f, 0f, Facing.Any, All(size * 1.3f));
				int more = b.Whole("Heaps") - 1;
				for (int i = 0; i < more; i++) b.Add(FurniturePart.Hoard, Round(i * 125f + 30f, 0.95f * size), b.Random.Range(24) * 15f, Facing.Any, All(size * b.Random.Between(0.7f, 1f)));
				if (b.Tick("Chest")) b.Add(FurniturePart.Chest, -0.3f * size, 0f, -1.25f * size - 0.3f, b.Random.Between(-18f, 18f), Facing.Board);
			}).Budget(12500, 5).Number("Scale", 0.6f, 1.4f, 1f, "How large the heaps are.").Whole("Heaps", 1, 4, 3, "Heaps of it.").Tick("Chest", true, "A chest behind it."));
			list.Add(Type("hidden-coffer", "Hidden coffer", "A small coffer in a hole behind a loose stone.", 1.6f, 1f, 0.9f, b => b.Add(FurniturePart.CacheCoffer, 0f, 0f, 0f)).InPlaceOf("CacheCoffer"));
			list.Add(Type("wardrobe", "Wardrobe", "A wardrobe with panelled doors, or a rail of clothes.", 3.6f, 1.2f, 2.4f, b =>
			{
				bool rail = b.Whole("Form") == 1;
				b.Add(FurniturePart.Wardrobe, 0f, 0f, 0.03f, 0f, rail ? Facing.Cloth : Facing.Timber);
				if (b.Tick("Mirror")) b.Add(FurniturePart.Mirror, 1.2f, 0f, 0.1f, -18f, Facing.Timber);
			}).Choice("Form", new[] { "Wardrobe", "Clothes rail" }, -1, "Shut or open.").Tick("Mirror", false, "A standing mirror beside it."));
			list.Add(Type("dresser", "Dresser", "Plates and cups over cupboards.", 1.8f, 0.8f, 2.2f, b => b.Add(FurniturePart.Dresser, 0f, 0f, 0.02f)));
			list.Add(Type("drawers", "Chest of drawers", "Four deep drawers, a mirror over them if you like.", 1.4f, 0.8f, 2.8f, b =>
			{
				b.Add(FurniturePart.Drawers, 0f, 0f, 0.02f);
				if (b.Tick("Mirror")) b.Add(FurniturePart.Mirror, 0f, 0.22f, 0.02f, 0f, Facing.Marble);
			}).Tick("Mirror", true, "A gilded mirror over it."));
			list.Add(Type("shelf", "Wall shelf", "One board or several over one another, with things on them.", 1.4f, 0.4f, 3.4f, b =>
			{
				Facing make = Make(b, new[] { Facing.Timber, Facing.Board, Facing.Stone }, () => Any(b, Facing.Timber, Facing.Board, Facing.Stone));
				int rows = b.Whole("Rows");
				b.Afloat();
				for (int i = 0; i < rows; i++) b.Add(FurniturePart.WallShelf, 0f, b.Number("Height") + 0.52f * i, 0f, 0f, make);
			}).InPlaceOf("Shelf").Makes("Pots and jars", "Books", "Potions").Whole("Rows", 1, 3, 1, "Shelves over one another.").Number("Height", 0.9f, 2f, 1.35f, "How high the lowest is."));
			list.Add(Type("store-shelves", "Store shelves", "Open shelves full of goods, in one row or two back to back.", 6.2f, 1.4f, 2.1f, b =>
			{
				int length = b.Whole("Length");
				for (int i = 0; i < length; i++)
				{
					float x = (i - (length - 1) * 0.5f) * 1.46f;
					b.Add(FurniturePart.Shelving, x, 0f, 0.02f);
					if (b.Tick("Both sides")) b.Add(FurniturePart.Shelving, x, 0f, -0.02f, 180f);
				}
			}).Budget(24000, 7).Whole("Length", 1, 4, 2, "How many beside one another.").Tick("Both sides", false, "A second row back to back."));
			list.Add(Type("bookcase", "Bookcases", "Books from floor to ceiling, along a wall or free in a library.", 9.4f, 1.6f, 3.6f, b =>
			{
				int length = b.Whole("Length");
				bool low = b.Whole("Form") == 1, both = b.Tick("Both sides");
				float pitch = 1.3f, middle = (length - 1) * 0.5f;
				for (int i = 0; i < length; i++)
				{
					b.Add(FurniturePart.Bookcase, (i - middle) * pitch, 0f, 0.02f, 0f, low ? Facing.Board : Facing.Timber);
					if (both) b.Add(FurniturePart.Bookcase, (i - middle) * pitch, 0f, -0.02f, 180f, low ? Facing.Board : Facing.Timber);
				}
				if (b.Tick("Ladder") && !low) b.Add(FurniturePart.Ladder, (b.Random.Range(length) - middle) * pitch, 0f, 0.36f, 0f, Facing.Any, new Vector3(0.9f, 0.68f, 0.7f));
			}).InPlaceOf("Bookcase").Budget(66000, 6).Choice("Form", new[] { "High", "Low" }, -1, "Over your head or under your elbow.").Whole("Length", 1, 7, 1, "How many beside one another.").Tick("Both sides", false, "A second row back to back.").Tick("Ladder", true, "A ladder for the upper shelves."));
			list.Add(Type("scroll-rack", "Scroll rack", "Scrolls in pigeonholes laid cornerwise.", 4.2f, 0.8f, 2f, b =>
			{
				int length = b.Whole("Length");
				for (int i = 0; i < length; i++) b.Add(FurniturePart.ScrollRack, (i - (length - 1) * 0.5f) * 1.34f, 0f, 0.02f);
			}).Budget(6000, 5).Whole("Length", 1, 3, 1, "How many beside one another."));
			list.Add(Type("herb-shelf", "Herb shelf", "Jars, drying bunches and a mortar: a healer's or a witch's.", 3.2f, 1.4f, 2.2f, b =>
			{
				b.Add(FurniturePart.HerbShelf, 0f, 0f, 0.02f);
				if (b.Tick("Baskets")) for (int k = 0; k < 2; k++) b.Add(FurniturePart.Basket, 1f, 0f, 0.35f + 0.5f * k, b.Random.Range(24) * 15f, k == 0 ? Facing.Thatch : Facing.Cloth, All(0.85f));
			}).InPlaceOf("HerbShelf").Tick("Baskets", true, "Baskets of what's still to be hung."));
			list.Add(Type("wine-rack", "Wine rack", "Bottles on their sides, and a cask of the same.", 5f, 1.4f, 1.5f, b =>
			{
				int length = b.Whole("Length");
				for (int i = 0; i < length; i++) b.Add(FurniturePart.WineRack, (i - (length - 1) * 0.5f) * 1.3f, 0f, 0.02f);
				if (b.Tick("Cask")) b.Add(FurniturePart.Barrel, length * 0.65f + 0.45f, 0f, 0.5f, 0f, Facing.Log);
			}).In("mediterranean", "elven", "temperate").Budget(14000, 5).Whole("Length", 1, 3, 1, "How many beside one another.").Tick("Cask", true, "A cask with a tap beside it."));
		}
	}
}
