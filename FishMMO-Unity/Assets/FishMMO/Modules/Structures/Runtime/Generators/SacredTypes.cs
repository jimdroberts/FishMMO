using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Shrines, altars, old stones, temples and churches of this world's own gods.</summary>
	internal static partial class SacredTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Small(list);
			Stones(list);
			Halls(list);
			Minsters(list);
			Hanging(list);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		private static readonly string[] Altars = { "Slab", "Sun", "Fire", "Blood" };

		/// <summary>An altar facing +z, picked by the name of its kind.</summary>
		internal static void Altar(StructureBuild b, Vector3 at, string kind, float yaw = 0f)
		{
			SacredPart part = kind == "Sun" ? SacredPart.AltarSun : kind == "Fire" ? SacredPart.AltarFire : kind == "Blood" ? SacredPart.AltarBlood : SacredPart.AltarStone;
			b.Add(part, at, yaw);
		}

		/// <summary>One of the persons people pray to.</summary>
		internal static MonumentsPart Holy(StructureBuild b) => b.Random.Pick(MonumentsPart.StatueGod, MonumentsPart.StatueGoddess, MonumentsPart.StatueSaint, MonumentsPart.StatueAngel);

		/// <summary>Leaves, bowls and lights people bring.</summary>
		internal static void Gifts(StructureBuild b, Vector3 at, float reach, int count)
		{
			for (int i = 0; i < count; i++)
			{
				Vector3 p = at + V(b.Random.Between(-reach, reach), 0f, b.Random.Between(-0.3f, 0.3f));
				b.Add(b.Random.Chance(0.5f) ? TombsPart.Offerings : TombsPart.Candles, p, b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1.05f)));
			}
		}

		// ── By the road ──

		private static void Small(List<StructureType> list)
		{
			list.Add(new StructureType("sacred.altar", "Altar", "A lone altar on its steps under the sky, for an offering or worse.", AltarType)
				.InPlaceOf("Altar").Size(7f, 7f, 4f).Budget(16000, 9)
				.Choice("Kind", Altars, -1, "What is done on it.")
				.Whole("Steps", 1, 4, 0, "Steps up to it. 0 lets the seed choose.")
				.Tick("Fires", true, "Bowls of fire at its corners."));
			list.Add(new StructureType("sacred.fire-altar", "Fire altar", "A great bowl of fire on steps, or a block of masonry with horns at its corners and coals between them.", FireAltar)
				.InPlaceOf("FireAltar").Size(8f, 8f, 5f).Budget(24000, 7)
				.Choice("Kind", new[] { "Bowl", "Horns" }, -1, "What holds the fire.")
				.Whole("Steps", 2, 5, 0, "Steps round it. 0 lets the seed choose."));
			list.Add(new StructureType("sacred.wayside-pillar", "Wayside pillar", "A slim stone pillar with a painted board and a candle in a niche, where a road parts.", b =>
				{
					float y = b.Chance(0.5f) ? MonumentsTypes.Stage(b, V(0f, 0f, 0f), 0.62f, 1 + b.Random.Range(2), 0.3f) : 0f;
					b.Add(SacredPart.WaysidePillar, V(0f, y, 0f));
					if (y > 0f) Gifts(b, V(0f, y, 0.42f), 0.3f, 1);
				})
				.InPlaceOf("Alminha").Size(3f, 3f, 3f).Budget(5000, 6));
			list.Add(new StructureType("sacred.wayside-sign", "Wayside sign", "A sun of stone on a carved shaft, or a figure under a small gable: a blessing for whoever passes.", b =>
				{
					if (b.Choice("Kind") == "Sun of stone") b.Add(SacredPart.SunPost, V(0f, MonumentsTypes.Stage(b, Vector3.zero, 0.7f, b.Random.Range(3), 0.3f), 0f));
					else b.Add(SacredPart.GablePost, Vector3.zero);
				})
				.InPlaceOf("WaysideCross").Size(3f, 3f, 4f).Budget(6000, 6)
				.Choice("Kind", new[] { "Sun of stone", "Figure under a gable" }, -1, "What stands there."));
			list.Add(new StructureType("sacred.shrine", "Roadside shrine", "A chapel no bigger than a room, open to the road: somebody holy inside, an altar, lights.", Shrine)
				.InPlaceOf("Shrine").Size(7f, 8f, 8f).Budget(60000, 15).Walked()
				.Choice("Inside", new[] { "Statue", "Altar", "Wooden idols" }, -1, "Who or what it is for.")
				.Tick("Rag tree", false, "A dead tree beside it, hung with strips of cloth."));
			list.Add(new StructureType("sacred.post-shrines", "Post shrines", "Little houses on posts, each with a light in it, more of them than anybody remembers putting up.", b =>
				{
					int count = b.Whole("Posts");
					for (int i = 0; i < count; i++) b.Add(SacredPart.PostShrine, V((i - (count - 1) * 0.5f) * 1.25f, 0f, b.Random.Between(-0.35f, 0.35f)), b.Random.Between(-14f, 14f), Facing.Any, V(1f, b.Random.Between(0.85f, 1.08f), 1f));
					Gifts(b, V(0f, 0f, 0.9f), count * 0.5f, 1 + count / 2);
				})
				.Size(8f, 3f, 3f).Budget(16000, 8).Whole("Posts", 1, 5, 0, "How many. 0 lets the seed choose."));
			list.Add(new StructureType("sacred.sea-shrine", "Sea shrine", "The bow of a lost boat set upright, with a lamp and shells in it for those still at sea.", b =>
				{
					b.Add(SacredPart.SeaShrine, Vector3.zero, 0f, Facing.Any, V(1.15f));
					for (int i = 0; i < 7; i++) b.Add(SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, 1.5f), -110f + i * 36f) + V(0f, 0f, 0.1f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.35f, 0.6f)));
					Gifts(b, V(0f, 0f, 0.75f), 0.6f, 2);
				}).Size(4f, 4f, 4f).Budget(12000, 10));
			list.Add(new StructureType("sacred.mountain-shrine", "Mountain shrine", "A heap of stones every traveller adds to, flags strung from a mast above it, a small shrine out of the wind.", MountainShrine)
				.Size(16f, 14f, 6f).Budget(45000, 12)
				.Whole("Lines", 3, 6, 0, "Strings of flags. 0 lets the seed choose."));
			list.Add(new StructureType("sacred.rag-tree", "Rag tree", "A dead tree hung with strips of cloth, one for every wish.", b =>
				{
					b.Add(SacredPart.RagTree, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.95f, 1.2f)));
					int count = 9;
					for (int i = 0; i < count; i++) if (i != 0) b.Add(SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, 1.7f), i * 360f / count), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.5f, 0.75f)));
					Gifts(b, V(0f, 0f, 1.1f), 0.8f, 2);
				}).Size(6f, 6f, 5f).Budget(16000, 8));
			list.Add(new StructureType("sacred.idols", "Wooden idols", "Gods cut from tree trunks, standing in a ring of stones with blackened ground before them.", Idols)
				.Size(9f, 8f, 5f).Budget(30000, 9)
				.Whole("Idols", 1, 6, 0, "How many. 0 lets the seed choose."));
			list.Add(new StructureType("sacred.mirror", "Seer's mirror", "A tilted disc of polished metal on a carved post. Look long enough and something looks back.", b =>
				{
					b.Add(SacredPart.Mirror, Vector3.zero);
					for (int i = 0; i < 9; i++) b.Add(SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, 1.6f), 40f + i * 35f), b.Random.Between(0f, 360f), Facing.Any, V(0.45f));
					if (b.Chance(0.6f)) b.Add(TombsPart.SkullPole, V(-1.2f, 0f, -0.9f), 20f);
					Gifts(b, V(0f, 0f, 0.7f), 0.4f, 1);
				}).InPlaceOf("VolvaMirror").Size(5f, 5f, 3f).Budget(12000, 8));
			list.Add(new StructureType("sacred.market-cross", "Market cross", "The stone shaft on its eight-sided steps where bargains are sworn and news is read out.", MarketCross)
				.InPlaceOf("MarketCross").Size(8f, 8f, 8f).Budget(16000, 9)
				.Whole("Steps", 3, 6, 0, "0 lets the seed choose.")
				.Choice("Kind", new[] { "Lantern head", "Sun", "Roofed" }, -1, "What stands on the steps."));
			list.Add(new StructureType("sacred.lychgate", "Lychgate", "The roofed gate before a holy place, where the dead rest on their last way.", Lychgate)
				.InPlaceOf("Lychgate").Size(9f, 6f, 7f).Budget(30000, 9).Walked()
				.Tick("Wall", true, "A piece of low wall to either side.")
				.Tick("Bench", true, "Long stone seats along both sides."));
			list.Add(new StructureType("sacred.spirit-gate", "Spirit gate", "Red posts and a lifted beam: beyond them the ground belongs to somebody else.", SpiritGate)
				.Size(9f, 26f, 7f).Budget(60000, 9).Walked()
				.Whole("Gates", 1, 9, 0, "One behind the other. 0 lets the seed choose.")
				.Tick("Lanterns", true, "Stone lanterns beside the way."));
			list.Add(new StructureType("sacred.prayer-wheels", "Prayer wheels", "A roofed row of drums that turn, each turn a prayer for somebody.", PrayerWheels)
				.Size(16f, 5f, 4f).Budget(60000, 10)
				.Whole("Lengths", 2, 7, 0, "Lengths of 2 m, three wheels each. 0 lets the seed choose."));
			list.Add(new StructureType("sacred.bell", "Bell frame", "A great bell under a roof of its own, with a beam to strike it.", b =>
				{
					float y = 0f;
					if (b.Chance(0.6f)) { MonumentsTypes.Platform(b, Vector3.zero, 4, 4); y = 0.4f; b.Steps(V(0f, 0f, 2.6f), 0f, 0.4f, 1.6f); }
					b.Add(SacredPart.BellFrame, V(0f, y, 0f));
					b.Swaying(SacredPart.GreatBell, V(0f, y + 2.55f, 0f), 0f, 2f, V(1f, 0f, 0f), 0.15f);
				}).Size(6f, 7f, 5f).Budget(16000, 8));
			list.Add(new StructureType("sacred.fire-bowl", "Incense kettle", "A big bronze kettle of sand where people leave burning sticks.", b =>
				{
					float y = MonumentsTypes.Stage(b, Vector3.zero, 0.8f, 1 + b.Random.Range(2), 0.35f, b.Chance(0.5f));
					b.Add(SacredPart.IncenseBowl, V(0f, y, 0f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(1f, 1.35f)));
				}).Size(4f, 4f, 4f).Budget(5000, 6));
			Furnishing(list, "sacred.lectern", "Lectern", "A stand with an open book and a candle; two steps up to it for a small reader, or a big sermon.", b =>
				{
					float y = b.Chance(0.5f) ? MonumentsTypes.Stage(b, Vector3.zero, 0.7f, 1, 0.3f) : 0f;
					b.Add(SacredPart.Lectern, V(0f, y, 0f));
				}, "Lectern", 4000);
			Furnishing(list, "sacred.pew", "Pews", "Rows of plain benches with backs, all facing one way.", b =>
				{
					int rows = b.Whole("Rows");
					for (int i = 0; i < rows; i++) b.Add(PieceRole.Pew, V(0f, 0f, (rows - 1) * 0.55f - i * 1.1f), 180f);
					// Benches are burnt or carried off first of all; some boards are always left.
					if (b.Spec.Decay > 0.3f) b.Add(PieceRole.Timbers, V(0.2f, 0f, 0f), 15f, Facing.Any, V(0.45f));
				}, "Pew", 6000, 1, 6);
			Furnishing(list, "sacred.font", "Font", "An eight-sided basin of still water, where names are given.", b => b.Add(SacredPart.HolyFont, V(0f, MonumentsTypes.Stage(b, Vector3.zero, 0.75f, 1 + b.Random.Range(2), 0.3f, true), 0f), 0f), null, 4000);
			Furnishing(list, "sacred.confessional", "Confessional", "A cupboard with two curtained seats and somebody patient between them.", b => b.Add(SacredPart.Confessional, Vector3.zero), null, 5000);
			Furnishing(list, "sacred.prayer-desk", "Prayer desk", "A cushion to kneel on, a shelf for a book, a light.", b =>
				{
					b.Add(SacredPart.Kneeler, Vector3.zero);
					b.Add(TombsPart.Candles, V(0.62f, 0f, 0.1f));
				}, null, 4000);
		}

		private static void Furnishing(List<StructureType> list, string id, string name, string description, Action<StructureBuild> build, string replaces, int budget, int least = 0, int most = 0)
		{
			var type = new StructureType(id, name, description, build).Size(4f, most > 0 ? 7f : 4f, 3.5f).Budget(budget, 6);
			if (replaces != null) type.InPlaceOf(replaces);
			if (most > 0) type.Whole("Rows", least, most, 0, "0 lets the seed choose.");
			list.Add(type);
		}

		private static void AltarType(StructureBuild b)
		{
			string kind = b.Choice("Kind");
			float y = MonumentsTypes.Stage(b, Vector3.zero, 1.55f, b.Whole("Steps"), 0.35f, kind == "Blood" && b.Chance(0.6f));
			Altar(b, V(0f, y, 0f), kind);
			if (b.Tick("Fires")) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Brazier, V(k * 1.55f, kind == "Blood" ? 0f : y, -1.2f), 0f, Facing.Any, V(0.9f));
			if (kind == "Blood")
			{
				b.Add(TombsPart.SkullPole, V(-2.4f, 0f, 0.9f), 25f);
				b.Add(TombsPart.SkullPole, V(2.5f, 0f, 0.7f), -30f);
				b.Add(TombsPart.BoneHeap, V(-1.9f, 0f, -1.9f), 40f, Facing.Any, V(0.6f));
			}
			else Gifts(b, V(0f, y, 0.95f), 0.9f, 3);
		}

		private static void FireAltar(StructureBuild b)
		{
			bool horns = b.Choice("Kind") == "Horns";
			float y = MonumentsTypes.Stage(b, Vector3.zero, horns ? 1.5f : 1.35f, b.Whole("Steps"), 0.42f, !horns && b.Chance(0.4f));
			b.Add(horns ? SacredPart.HornedAltar : SacredPart.AltarFire, V(0f, y, 0f), 0f, Facing.Any, V(horns ? 1.05f : 1.12f));
			if (b.Chance(0.6f)) for (int i = 0; i < 4; i++) b.Add(MonumentsPart.PlinthSquare, StructureMath.Turn(V(2.9f, 0f, 2.9f), i * 90f), 0f, Facing.Any, V(0.45f, 0.6f, 0.45f));
		}

		private static void Shrine(StructureBuild b)
		{
			const float up = 0.4f;
			string inside = b.Choice("Inside");
			b.Steps(V(0f, 0f, 2.3f + StructureBuild.StairRun(up)), 0f, up, 2.4f);
			b.Room(V(0f, up, 0f), 2, 2, "..", b.Chance(0.5f) ? "o#" : "##", "##", b.Chance(0.5f) ? "#o" : "##", b.Ground, true);
			b.Add(MonumentsPart.PlatformEdge, V(0f, 0f, 2.3f), 0f, Facing.Any, V(2f, 1f, 1f));
			// The open front: a beam on two posts of its own.
			for (int k = -1; k <= 1; k += 2) b.Add(b.Style.RoofForm == RoofForm.Flat ? SacredPart.CloisterPost : (Enum)PieceRole.DeckPost, V(k * 1.05f, up, 2f), 0f);
			if (b.Style.RoofForm == RoofForm.Flat) b.FlatRoof(V(0f, up + StructureBuild.High, 0f), 2, 2);
			else b.Roof(V(0f, up + StructureBuild.High, 0f), 2, 2, RoofForm.Gable, 0f, Facing.Any, false);
			switch (inside)
			{
				case "Statue":
					b.Add(MonumentsPart.PlinthSquare, V(0f, up, -1.05f), 0f, Facing.Any, V(0.8f, 0.4f, 0.8f));
					b.Add(Holy(b), V(0f, up + MonumentsParts.PlinthHigh * 0.4f, -1.05f), 0f, Facing.Any, V(0.82f));
					Gifts(b, V(0f, up, -0.1f), 0.8f, 3);
					break;
				case "Altar":
					Altar(b, V(0f, up, -1.15f), b.Random.Pick("Slab", "Sun"));
					Gifts(b, V(0f, up, -0.35f), 0.8f, 2);
					break;
				default:
					for (int i = -1; i <= 1; i++) b.Add(SacredPart.IdolWood, V(i * 1.05f, up, -1.25f + 0.15f * Math.Abs(i)), -i * 14f, Facing.Any, V(1f, i == 0 ? 1.08f : 0.86f, 1f));
					Gifts(b, V(0f, up, -0.2f), 0.9f, 3);
					break;
			}
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.WallLantern, V(k * 1.86f, up + 2.1f, -0.6f), -k * 90f);
			if (b.Tick("Rag tree")) b.Add(SacredPart.RagTree, V(-4.0f, 0f, 1.6f), b.Random.Between(0f, 360f));
			b.Street(V(0f, 0f, 5f));
			b.Goal("Before the altar", V(0f, up, 0.6f));
		}

		private static void MountainShrine(StructureBuild b)
		{
			b.Add(TombsPart.CairnHeap, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(1.5f, 1.35f, 1.5f));
			b.Add(MonumentsPart.BannerPole, V(0f, -0.4f, 0f), 0f, Facing.Any, V(1f, 0.9f, 1f));
			int lines = b.Whole("Lines");
			for (int i = 0; i < lines; i++)
			{
				float yaw = i * 360f / lines + b.Random.Between(-12f, 12f);
				// The line starts at the mast, 4.2 m up, and ends in a peg.
				b.Swaying(SacredPart.PrayerFlags, StructureMath.Turn(V(3.1f, 0f, 0f), yaw) + V(0f, 3.9f, 0f), yaw, 1.5f, V(1f, 0f, 0f), 0.35f, Facing.Any, V(1f, 1.5f, 1f));
				b.Add(SacredPart.GroveStone, StructureMath.Turn(V(6.1f, 0f, 0f), yaw), yaw, Facing.Any, V(0.55f));
			}
			b.Add(SacredPart.PostShrine, V(1.3f, 0f, 2.0f), 10f);
			for (int i = 0; i < 5; i++) b.Add(i % 2 == 0 ? TombsPart.CairnHeap : SacredPart.GroveStone, StructureMath.Turn(V(0f, 0f, b.Random.Between(3f, 5f)), 40f + i * 66f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.35f, 0.6f)));
			Gifts(b, V(-0.5f, 0f, 2.3f), 0.8f, 2);
		}

		private static void Idols(StructureBuild b)
		{
			int count = b.Whole("Idols");
			for (int i = 0; i < count; i++)
			{
				float yaw = count == 1 ? 0f : 52f - 104f * i / (count - 1);
				Vector3 at = StructureMath.Turn(V(0f, 0f, -2.6f), yaw);
				float tall = b.Random.Between(0.75f, 1.0f) + (i == count / 2 ? 0.35f : 0f);
				b.Add(SacredPart.IdolWood, at + V(0f, 0f, 0.6f), yaw * 0.8f, Facing.Any, V(0.95f, tall, 0.95f));
			}
			b.Add(PieceRole.FirePit, V(0f, 0f, 0.5f));
			b.Add(SacredPart.GroveStone, V(-1.7f, 0f, 0.9f), 20f);
			b.Add(SacredPart.GroveStone, V(1.8f, 0f, 1.1f), -30f);
			if (b.Chance(0.6f)) b.Add(TombsPart.SkullPole, V(-3.2f, 0f, 0.4f), 30f);
			if (b.Chance(0.6f)) b.Add(TombsPart.SkullPole, V(3.2f, 0f, 0.3f), -30f);
			Gifts(b, V(0f, 0f, -0.9f), 1.2f, 3);
		}

		private static void MarketCross(StructureBuild b)
		{
			string kind = b.Choice("Kind");
			int steps = b.Whole("Steps");
			if (kind == "Roofed")
			{
				// People stand dry under it: six arches would be a rotunda, so four posts and a pointed roof.
				float y = MonumentsTypes.Stage(b, Vector3.zero, 2.5f, 2, 0.4f);
				for (int i = 0; i < 4; i++)
				{
					b.Add(SacredPart.CloisterPost, StructureMath.Turn(V(1.7f, y, 1.7f), i * 90f));
					b.Add(PieceRole.InnerArch, StructureMath.Turn(V(0f, y, 1.7f), i * 90f), i * 90f, Facing.Any, V(1.55f, 1f, 1f));
				}
				b.Roof(V(0f, y + StructureBuild.High, 0f), 2, 2, RoofForm.Hip, 1.1f, Facing.Shingle);
				b.Add(SacredPart.Pinnacle, V(0f, y + StructureBuild.High + 2.0f, 0f), 0f, Facing.Any, V(0.7f));
				b.Add(MonumentsPart.PlinthRound, V(0f, y, 0f), 0f, Facing.Any, V(0.7f, 0.6f, 0.7f));
				return;
			}
			float top = MonumentsTypes.Stage(b, Vector3.zero, 0.85f, steps, 0.4f, true);
			b.Add(MonumentsPart.PlinthSquare, V(0f, top, 0f), 0f, Facing.Any, V(0.72f, 0.55f, 0.72f));
			top += MonumentsParts.PlinthHigh * 0.55f;
			if (kind == "Lantern head") b.Add(SacredPart.MarketLantern, V(0f, top, 0f), 0f, Facing.Any, V(1.05f));
			else b.Add(SacredPart.SunPost, V(0f, top, 0f), 0f, Facing.Any, V(1.15f));
		}

		private static void Lychgate(StructureBuild b)
		{
			for (int k = -1; k <= 1; k++) b.Add(SacredPart.LychPost, V(0f, 0f, k * 1.35f));
			b.Roof(V(0f, 2.68f, 0f), 2, 2, RoofForm.Gable, 1.05f, Facing.Any, false);
			for (int x = -1; x <= 0; x++) for (int z = -2; z <= 1; z++) b.Add(PieceRole.PathStone, V(x + 0.5f, 0f, z + 0.5f), 90f * b.Random.Range(4));
			if (b.Tick("Bench")) for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.PlinthLong, V(k * 1.52f, 0f, 0f), 90f, Facing.Any, V(1.0f, 0.38f, 0.35f));
			if (b.Tick("Wall"))
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(PieceRole.Parapet, V(k * 2.75f, 0f, 0f), 0f, Facing.Stone);
					b.Add(PieceRole.ParapetPost, V(k * 3.75f, 0f, 0f), 0f, Facing.Stone);
					b.Add(PieceRole.ParapetPost, V(k * 1.75f, 0f, 0f), 0f, Facing.Stone);
				}
			}
			b.Add(PieceRole.WallLantern, V(-1.34f, 2.0f, 1.35f), 90f, Facing.Any, V(0.8f));
			b.Street(V(0f, 0f, 4f));
			b.Goal("Under the roof", V(0f, 0f, 0f));
			b.Goal("Behind the gate", V(0f, 0f, -3f));
		}

		private static void SpiritGate(StructureBuild b)
		{
			int gates = b.Whole("Gates");
			bool lanterns = b.Tick("Lanterns");
			float each = gates > 4 ? 1.9f : 3.2f, first = (gates - 1) * each * 0.5f;
			for (int i = 0; i < gates; i++) b.Add(SacredPart.SpiritGate, V(0f, 0f, first - i * each), 0f, Facing.Any, V(1f - 0.02f * i));
			for (float z = first + 2f; z > -first - 2f; z -= 1f) for (int x = 0; x < 2; x++) if (b.Random.Chance(0.92f)) b.Add(PieceRole.PathStone, V(x - 0.5f, 0f, z), 90f * b.Random.Range(4));
			if (lanterns) for (int k = -1; k <= 1; k += 2) b.Add(LightsStone, V(k * 2.9f, 0f, first + 0.9f), -k * 90f);
			b.Street(V(0f, 0f, first + 4f));
			b.Goal("Through the gates", V(0f, 0f, -first - 1.6f));
		}

		/// <summary>The stone lantern of a holy way.</summary>
		private const TombsPart LightsStone = TombsPart.DeadLantern;

		private static void PrayerWheels(StructureBuild b)
		{
			int lengths = b.Whole("Lengths");
			for (int i = 0; i < lengths; i++)
			{
				float x = (i - (lengths - 1) * 0.5f) * 2f;
				b.Add(SacredPart.WheelRail, V(x, 0f, 0f));
				for (int w = -1; w <= 1; w++) b.Turning(SacredPart.PrayerWheel, V(x + w * 0.60f, 0.70f, 0f), b.Random.Between(0f, 360f), V(0f, 1f, 0f), b.Random.Chance(0.35f) ? b.Random.Between(10f, 45f) : 0.5f);
			}
			float end = lengths + 0.55f;
			for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.PlinthSquare, V(k * end, 0f, 0f), 0f, Facing.Any, V(0.6f, 1.2f, 0.6f));
		}
	}
}
