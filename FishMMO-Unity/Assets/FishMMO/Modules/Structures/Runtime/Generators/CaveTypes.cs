using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Cave dwellings, mine props, webs, formations.</summary>
	internal static partial class CaveTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Mine(list);
			Wild(list);
			Rooms(list);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		private static StructureType Prop(string id, string name, string description, Action<StructureBuild> build, float wide, float deep, float high, int triangles, int materials, params string[] old)
		{
			var type = new StructureType("cave." + id, name, description, build).Size(wide, deep, high).Budget(triangles, materials);
			return old.Length > 0 ? type.InPlaceOf(old) : type;
		}

		/// <summary>Track along z from one end to the other, in lengths of 3 m; the last ones shrink to fit.</summary>
		private static void Track(StructureBuild b, float x, float from, float to, float y = 0f)
		{
			int lengths = Math.Max(1, (int)Math.Round(Math.Abs(from - to) / 3f));
			float each = Math.Abs(from - to) / lengths, top = Math.Max(from, to);
			for (int i = 0; i < lengths; i++) b.Add(CavePart.Track, V(x, y, top - each * (i + 0.5f)), 0f, Facing.Any, V(1f, 1f, each / 3f));
		}

		/// <summary>Loose rock about a place, larger pieces first.</summary>
		private static void Scatter(StructureBuild b, Vector3 at, float reach, int count, float size, float from = 0f, float sweep = 360f)
		{
			for (int i = 0; i < count; i++)
			{
				float yaw = from + sweep * (i + b.Random.Between(0.2f, 0.8f)) / count;
				b.Add(CavePart.Boulder, at + StructureMath.Turn(V(0f, -0.05f, reach * b.Random.Between(0.85f, 1.15f)), yaw), b.Random.Between(0f, 360f), Facing.Any, V(size * b.Random.Between(0.45f, 1f)));
			}
		}

		// ── The mine ──

		private static void Mine(List<StructureType> list)
		{
			list.Add(new StructureType("cave.mine-portal", "Mine portal", "A drift driven into the hill, timbers holding the rock up, rails running in and waste tipped beside it.", Portal)
				.InPlaceOf("MinePortal").Size(18f, 24f, 8f).Budget(60000, 12).Walked()
				.Tick("Rails", true, "Rails and carts.")
				.Tick("Fallen in", false, "The back of the drift has come down.")
				.Tick("Waste", true, "Heaps of waste rock beside the way."));
			list.Add(new StructureType("cave.mine-yard", "Mine yard", "Everything about a working pit: the drift, the winding frame over the shaft, bins, sheds, rails between them.", Yard)
				.Size(44f, 42f, 14f).Budget(220000, 20).Walked()
				.Tick("Works", true, "Somebody still works here: lamps, tools, full carts."));
			list.Add(Prop("mine-set", "Mine timbering", "Posts, caps and boards that keep a drift open, as many sets one behind another as you like.", b =>
				{
					int sets = b.Whole("Sets");
					for (int i = 0; i < sets; i++) b.Add(CavePart.TimberSet, V(0f, 0f, (i - (sets - 1) * 0.5f) * -1.5f));
					if (b.Tick("Rails")) Track(b, 0f, sets * 0.75f, -sets * 0.75f);
					b.Street(V(0f, 0f, sets * 0.75f + 2f));
					b.Goal("the far end", V(0f, 0f, -sets * 0.75f - 1f));
				}, 4f, 12.5f, 3.2f, 12000, 6, "MineSet").Walked()
				.Whole("Sets", 1, 8, 1, "1.5 m each.").Tick("Rails", false, "Rails through it."));
			list.Add(Prop("fallen-timbers", "Fallen timbers", "Where the roof came down: broken posts, boards and rock.", b =>
				{
					b.Add(CavePart.TimberBroken, Vector3.zero, 0f, Facing.Any, V(1f, b.Random.Between(0.9f, 1.1f), 1f));
					Scatter(b, Vector3.zero, 1.2f, 4, 0.55f);
					if (b.Chance(0.4f)) b.Add(TombsPart.Skeleton, V(0.3f, 0f, 1.6f), b.Random.Between(0f, 360f));
				}, 5f, 5f, 3.2f, 10000, 7, "CaveInTimbers"));
			list.Add(Prop("mine-track", "Mine track", "Rails on sleepers in a bed of gravel. Lengths of 3 m that go end to end.", b =>
				{
					int lengths = b.Whole("Lengths");
					Track(b, 0f, lengths * 1.5f, -lengths * 1.5f);
					if (b.Tick("Buffer")) b.Add(CavePart.TrackEnd, V(0f, 0f, -lengths * 1.5f + 0.3f));
				}, 2f, 31f, 1.2f, 6000, 5, "MineTrack")
				.Whole("Lengths", 1, 10, 1, "3 m each.").Tick("Buffer", false, "A buffer at the far end."));
			list.Add(Prop("mine-cart", "Mine cart", "A cart of planks and iron on small wheels, empty, loaded, or on its side in the ditch.", b =>
				{
					string load = b.Choice("Load");
					if (load == "Train")
					{
						Track(b, 0f, 3f, -3f);
						for (int i = 0; i < 3; i++) b.Add(b.Random.Chance(0.7f) ? CavePart.CartFull : CavePart.Cart, V(0f, 0.17f - 0.14f, (i - 1) * -1.9f));
						return;
					}
					if (b.Tick("Rails")) Track(b, 0f, 1.5f, -1.5f);
					b.Add(load == "Empty" ? CavePart.Cart : CavePart.CartFull, V(0f, b.Tick("Rails") ? 0.03f : -0.13f, 0f), b.Tick("Rails") ? 0f : b.Random.Between(-25f, 25f));
				}, 3f, 7f, 2f, 18000, 9, "MineCart")
				.Choice("Load", new[] { "Empty", "Full", "Train" }, -1, "What is in it, or three of them.").Tick("Rails", true, "A length of track under it."));
			list.Add(new StructureType("cave.headframe", "Headframe", "The winding frame over a shaft: a great wheel under its own small roof, the rope going down into the dark.", b =>
				{
					Winding(b, b.Tick("Shed"));
				}).InPlaceOf("Headframe").Size(10f, 18f, 11f).Budget(70000, 14)
				.Tick("Shed", true, "The winding house behind it."));
			list.Add(Prop("shaft", "Shaft mouth", "A collar of logs round a hole nobody sees the bottom of, a ladder going down it.", b =>
				{
					b.Lower(-1.2f, -1.2f, 1.2f, 1.2f, 2.2f);
					b.Add(CavePart.Collar, Vector3.zero);
					if (b.Choice("Over it") == "Windlass") b.Add(CavePart.Windlass, Vector3.zero, 0f, Facing.Any, V(1.02f, 1.1f, 1f));
					if (b.Chance(0.6f)) b.Add(CavePart.Bucket, V(2.2f, 0f, 1.0f), b.Random.Between(0f, 360f));
					b.Add(CavePart.Spoil, V(-3.2f, 0f, -0.6f), b.Random.Between(0f, 360f), Facing.Any, V(0.75f));
				}, 10f, 10f, 6.5f, 12000, 9, "ShaftCollar")
				.Choice("Over it", new[] { "Windlass", "Nothing" }, -1, "What stands over the hole."));
			list.Add(Prop("ore-bin", "Ore bin", "A plank hopper on legs with an iron gate: a cart rolls under and fills itself.", b =>
				{
					b.Add(CavePart.OreBin, Vector3.zero);
					if (b.Tick("Rails"))
					{
						using (b.At(V(0f, 0f, 2.55f), 90f))
						{
							Track(b, 0f, 3f, -3f);
							b.Add(b.Chance(0.5f) ? CavePart.CartFull : CavePart.Cart, V(0f, 0.03f, 0f));
						}
					}
				}, 7f, 7f, 5.2f, 14000, 9, "OreBin").Tick("Rails", true, "A track with a cart before the chute."));
			list.Add(Prop("ore-sacks", "Ore sacks", "Sacks of ore tied up and piled for the packhorses.", b =>
				{
					int piles = b.Whole("Piles");
					for (int i = 0; i < piles; i++) b.Add(CavePart.OreSacks, V((i - (piles - 1) * 0.5f) * 1.45f, 0f, b.Random.Between(-0.12f, 0.12f)), b.Random.Range(2) * 180f + b.Random.Between(-15f, 15f));
				}, 6f, 3f, 1.5f, 10000, 5, "OreSacks").Whole("Piles", 1, 3, 0, "0 lets the seed choose."));
			list.Add(Prop("mining-tools", "Mining tools", "Pick, shovel and hammer on a rack, a lamp hung beside them.", b =>
				{
					b.Add(CavePart.Tools, Vector3.zero);
					if (b.Chance(0.5f)) b.Add(CavePart.Bucket, V(1.25f, 0f, 0.15f), b.Random.Between(0f, 360f));
				}, 4f, 2f, 2f, 4000, 7, "MiningTools"));
			list.Add(Prop("mine-sign", "Mine sign", "A pointed board with a pick burned into it, and a lamp so that the night shift finds it.", b => b.Add(CavePart.MineSign, Vector3.zero, b.Random.Between(-12f, 12f)), 2f, 2f, 3f, 1500, 6, "MineSign"));
		}

		/// <summary>The hill with its drift; the way in runs along z = 0 … −4.</summary>
		private static void Drift(StructureBuild b, bool rails, bool fallen, bool lamps)
		{
			b.Add(CavePart.Adit, Vector3.zero);
			int sets = fallen ? 3 : 4;
			for (int i = 0; i < sets; i++) b.Add(CavePart.TimberSet, V(0f, 0f, 2.7f - 1.55f * i));
			if (fallen)
			{
				b.Add(CavePart.TimberBroken, V(0f, 0f, -2.6f));
				b.Add(CavePart.Boulder, V(-0.6f, 0.2f, -3.4f), 40f);
				b.Add(CavePart.Boulder, V(0.7f, 0.5f, -3.3f), 140f);
			}
			// Loose rock hides where the hill's cut meets the grass.
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(CavePart.Boulder, V(k * 2.5f, -0.1f, 3.3f), b.Random.Between(0f, 360f), Facing.Any, V(0.85f));
				b.Add(CavePart.Boulder, V(k * 5.0f, -0.1f, 2.7f), b.Random.Between(0f, 360f), Facing.Any, V(1.1f));
				if (lamps) b.Add(PieceRole.WallLantern, V(k * 1.03f, 1.75f, 2.7f), -k * 90f, Facing.Any, V(0.7f));
			}
			if (rails) Track(b, 0f, 10f, fallen ? -1.4f : -3.4f);
		}

		private static void Portal(StructureBuild b)
		{
			bool rails = b.Tick("Rails"), fallen = b.Tick("Fallen in");
			using (b.At(0f, 0f, -3f))
			{
				Drift(b, rails, fallen, !fallen);
				if (rails)
				{
					b.Add(b.Chance(0.6f) ? CavePart.CartFull : CavePart.Cart, V(0f, 0.03f, 6.9f));
					if (!fallen) b.Add(CavePart.Cart, V(0f, 0.03f, -2.7f));
					b.Add(CavePart.TrackEnd, V(0f, 0f, 9.8f), 180f);
				}
				if (b.Tick("Waste"))
				{
					b.Add(CavePart.Spoil, V(-4.6f, 0f, 6.6f), b.Random.Between(0f, 360f), Facing.Any, V(1.25f));
					b.Add(CavePart.Spoil, V(-3.4f, 0f, 9.4f), b.Random.Between(0f, 360f), Facing.Any, V(0.85f));
				}
				b.Add(CavePart.MineSign, V(2.4f, 0f, 8.6f), 12f);
				b.Add(CavePart.Tools, V(3.6f, 0f, 4.9f), -20f);
				if (b.Chance(0.6f)) b.Add(CavePart.OreSacks, V(4.4f, 0f, 7.0f), b.Random.Between(-30f, 30f));
				if (b.Chance(0.5f)) b.Add(PieceRole.Timbers, V(5.2f, 0f, 9f), 90f);
				b.Goal("the drift", V(rails ? 0.72f : 0f, 0f, fallen ? 0.2f : -0.9f), 0.9f);
			}
			b.Street(V(1.4f, 0f, 9f));
		}

		/// <summary>Headframe, shaft, turning wheel; the winding house behind.</summary>
		private static void Winding(StructureBuild b, bool shed)
		{
			b.Lower(-1.2f, -1.2f, 1.2f, 1.2f, 2.2f);
			b.Add(CavePart.Collar, Vector3.zero);
			b.Add(CavePart.Headframe, Vector3.zero);
			b.Turning(CavePart.Sheave, V(0f, 7.9f, 0f), 0f, V(1f, 0f, 0f), 24f);
			if (!shed) return;
			using (b.At(0f, 0f, -8.6f))
			{
				b.Room(V(0f, 0f, 0f), 3, 2, "WW#", "o#", "#o#", "#o", Facing.Board, false);
				b.Roof(V(0f, StructureBuild.High, 0f), 3, 2, RoofForm.Gable, 0f, Facing.Shingle, true);
			}
		}

		private static void Yard(StructureBuild b)
		{
			bool works = b.Tick("Works");
			using (b.At(-9f, 0f, -11f))
			{
				Drift(b, true, false, works);
				if (works) b.Add(CavePart.CartFull, V(0f, 0.03f, 8.4f));
			}
			using (b.At(8f, 0f, -4f)) Winding(b, true);
			// The rails from the drift end under the bin's chute.
			Track(b, -9f, 7f, -1f);
			b.Add(CavePart.TrackEnd, V(-9f, 0f, 6.7f), 180f);
			b.Add(CavePart.OreBin, V(-12.0f, 0f, 3.4f), 90f);
			if (works) b.Add(CavePart.Cart, V(-9f, 0.03f, 3.4f));
			for (int i = 0; i < 4; i++) b.Add(CavePart.Spoil, V(-17f + i * 1.8f + b.Random.Between(-0.5f, 0.5f), 0f, -3.5f + (i % 2) * 2.4f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(1.1f, 1.6f)));
			// The foreman's hut and an open shed.
			using (b.At(0.5f, 0f, 11f))
			{
				b.Room(V(0f, 0.4f, 0f), 3, 2, "oDo", "#o", "###", "o#", b.Ground, true);
				b.Steps(V(0f, 0f, 2.2f + 0.6f), 0f, 0.4f, 1.8f);
				b.Roof(V(0f, 0.4f + StructureBuild.High, 0f), 3, 2, RoofForm.Gable, 0f, Facing.Any, true);
				b.Add(PieceRole.Desk, V(1.9f, 0.4f, -1.75f));
				b.Add(PieceRole.Bench, V(-1.9f, 0.4f, -1.75f));
				b.Add(CavePart.Bucket, V(2.4f, 0.4f, 1.2f));
				b.Goal("the foreman's hut", V(0f, 0.4f, 0f));
			}
			using (b.At(11f, 0f, 9f))
			{
				for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z += 2) b.Add(PieceRole.DeckPost, V(x * 2.4f, 0f, z * 1.8f));
				b.Roof(V(0f, 2.6f, 0f), 3, 2, RoofForm.Gable, 0f, Facing.Shingle, true);
				b.Add(CavePart.Tools, V(-1.4f, 0f, -1.2f));
				b.Add(CavePart.OreSacks, V(1.4f, 0f, -0.9f), 10f);
				b.Add(CavePart.OreSacks, V(1.5f, 0f, 0.8f), 190f);
				b.Add(PieceRole.Barrel, V(-0.2f, 0f, -1.2f));
			}
			b.Add(PieceRole.Timbers, V(4f, 0f, 5.2f), 80f);
			b.Add(PieceRole.Timbers, V(5.4f, 0f, 5.4f), 95f);
			b.Add(CavePart.MineSign, V(-4f, 0f, 16f), 20f);
			for (int k = -1; k <= 1 && works; k++) b.Add(PieceRole.Brazier, V(-5f + k * 5.5f, 0f, 1.5f));
			b.Street(V(-3f, 0f, 18f));
			b.Goal("the drift", V(-8.28f, 0f, -11.5f), 0.9f);
			b.Goal("the shaft", V(5.2f, 0f, 0f), 0.9f);
			b.Goal("the shed", V(11f, 0f, 9.4f), 0.9f);
		}

		// ── What was here before the miners ──

		private static void Wild(List<StructureType> list)
		{
			list.Add(Prop("carving", "Cave carving", "A hunt and a sun cut into a slab, or painted on it in ochre, older than any name.", b =>
				{
					b.Add(b.Choice("Kind") == "Cut" ? CavePart.Carving : CavePart.Painting, Vector3.zero);
					Scatter(b, V(0f, 0f, -0.5f), 1.9f, 4, 0.4f, 60f, 240f);
				}, 6f, 5f, 4f, 9000, 6, "CaveCarving").Choice("Kind", new[] { "Cut", "Painted" }, -1, "How it was made."));
			list.Add(Prop("crystals", "Crystal cluster", "Crystals as tall as a person that give off their own light.", b =>
				{
					string size = b.Choice("Size");
					if (size == "Great")
					{
						b.Add(CavePart.GreatCrystal, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.85f, 1.25f)));
						for (int i = 0; i < 4; i++) b.Add(CavePart.Crystals, StructureMath.Turn(V(0f, 0f, b.Random.Between(2.2f, 2.9f)), i * 90f + b.Random.Between(-25f, 25f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.6f, 1.05f)));
						return;
					}
					int count = size == "Small" ? 1 : 4;
					for (int i = 0; i < count; i++) b.Add(CavePart.Crystals, i == 0 ? Vector3.zero : StructureMath.Turn(V(0f, 0f, b.Random.Between(1.0f, 1.4f)), i * 120f + b.Random.Between(-20f, 20f)), b.Random.Between(0f, 360f), Facing.Any, V(i == 0 ? b.Random.Between(0.95f, 1.3f) : b.Random.Between(0.5f, 0.8f)));
				}, 9f, 9f, 6f, 14000, 4).Choice("Size", new[] { "Small", "Group", "Great" }, -1, "How much of it there is."));
			list.Add(Prop("geode", "Split geode", "A hollow boulder that broke open; the stars are inside.", b =>
				{
					b.Add(CavePart.Geode, Vector3.zero, b.Random.Between(-20f, 20f), Facing.Any, V(b.Random.Between(0.9f, 1.5f)));
					if (b.Chance(0.6f)) b.Add(CavePart.Geode, V(1.9f, 0f, 0.7f), b.Random.Between(-70f, -20f), Facing.Any, V(0.65f));
					Scatter(b, Vector3.zero, 1.8f, 3, 0.4f, 90f, 200f);
				}, 7f, 6f, 3f, 7000, 4));
			list.Add(Prop("stalagmites", "Stalagmites", "What a thousand years of dripping leave on a cave floor.", b =>
				{
					int groups = b.Whole("Groups");
					for (int i = 0; i < groups; i++) b.Add(CavePart.Stalagmite, i == 0 ? Vector3.zero : StructureMath.Turn(V(0f, 0f, 1.1f + 0.45f * i), i * 137f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.6f, i == 0 ? 1.5f : 1.1f)));
				}, 11f, 11f, 5f, 12500, 3).Whole("Groups", 1, 6, 0, "0 lets the seed choose."));
			list.Add(Prop("glow-ring", "Mushroom ring", "A ring of mushrooms with a cold light in them. Nothing walks through it twice.", b =>
				{
					float radius = b.Number("Radius");
					int count = (int)Math.Round(radius * 5f);
					for (int i = 0; i < count; i++)
					{
						if (b.Random.Chance(0.12f)) continue;
						b.Add(CavePart.GlowCaps, StructureMath.Turn(V(0f, 0f, radius + b.Random.Between(-0.18f, 0.18f)), i * 360f / count), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.7f, 1.35f)));
					}
					for (int i = 0; i < 3; i++) if (b.Random.Chance(0.7f)) b.Add(CavePart.GreatCap, StructureMath.Turn(V(0f, 0f, radius + 0.4f), 130f + i * 60f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.35f, 0.7f)));
				}, 10f, 10f, 4f, 34000, 6).Number("Radius", 1.4f, 3.4f, 0f, "Metres. 0 lets the seed choose."));
			list.Add(Prop("great-mushrooms", "Great mushrooms", "Mushrooms a person can stand under when it drips.", b =>
				{
					int count = b.Whole("Count");
					for (int i = 0; i < count; i++) b.Add(CavePart.GreatCap, i == 0 ? Vector3.zero : StructureMath.Turn(V(0f, 0f, 1.7f + 0.7f * i), i * 141f + 30f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.75f, i == 0 ? 1.6f : 1.1f)));
					for (int i = 0; i < 5; i++) b.Add(CavePart.GlowCaps, StructureMath.Turn(V(0f, 0f, b.Random.Between(1.2f, 2.6f)), i * 72f), b.Random.Between(0f, 360f));
				}, 14f, 14f, 6f, 25500, 6).Whole("Count", 1, 5, 0, "0 lets the seed choose."));
			list.Add(Prop("cocoon", "Cocoons", "Somebody, wrapped up and stuck to a dead tree for later. There may be more than one.", b =>
				{
					int count = b.Whole("Count");
					b.Add(CavePart.DeadTrunk, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(1.15f, 0.95f, 1.15f));
					for (int i = 0; i < count; i++)
					{
						float yaw = i * 107f + b.Random.Between(-15f, 15f);
						b.Add(CavePart.Cocoon, StructureMath.Turn(V(0f, 0f, 0.42f), yaw) + V(0f, 2.75f + 0.45f * (i % 3), 0f), yaw, Facing.Any, V(b.Random.Between(0.8f, 1f)));
					}
					if (b.Chance(0.6f)) b.Add(CavePart.EggSac, V(b.Random.Between(-0.9f, 0.9f), 0f, 1.2f), b.Random.Between(0f, 360f), Facing.Any, V(0.8f));
				}, 6f, 6f, 6f, 9000, 6, "Cocoon").Whole("Count", 1, 4, 0, "0 lets the seed choose."));
			list.Add(Prop("web-curtain", "Web curtain", "A wheel of web across the way, something still wrapped in it.", b =>
				{
					b.Add(CavePart.WebCurtain, Vector3.zero);
					if (b.Chance(0.5f)) b.Add(CavePart.EggSac, V(2.2f, 0f, 1.0f), 0f, Facing.Any, V(0.7f));
				}, 9f, 5f, 6.5f, 7000, 6, "WebCurtain"));
			list.Add(Prop("web-sheet", "Funnel web", "A sheet of web hung low over the ground that sinks into a tube. Whatever trips over the threads is expected.", b =>
				{
					b.Add(CavePart.WebSheet, Vector3.zero, b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.85f, 1.15f)));
					if (b.Chance(0.6f)) b.Add(TombsPart.Skeleton, V(2.2f, 0f, 3.4f), b.Random.Between(0f, 360f));
				}, 12f, 12f, 3f, 9000, 8, "WebSheet"));
			list.Add(Prop("fossil", "Bones in the rock", "The skull and neck of something huge, half out of the stone it died in.", b =>
				{
					b.Add(CavePart.Fossil, Vector3.zero, 0f, Facing.Any, V(b.Random.Between(0.9f, 1.4f)));
					Scatter(b, V(0f, 0f, -1.0f), 2.9f, 5, 0.6f, 70f, 220f);
					if (b.Chance(0.5f)) b.Add(CavePart.Tools, V(2.6f, 0f, 1.8f), -30f);
				}, 13f, 9f, 5f, 11000, 7));
			list.Add(new StructureType("cave.rock-arch", "Rock arch", "Wind and water ate a hole in the rock and left the lintel.", b =>
				{
					float size = b.Number("Size");
					b.Add(CavePart.RockArch, Vector3.zero, b.Random.Range(2) * 180f, Facing.Any, V(size));
					for (int k = -1; k <= 1; k += 2) Scatter(b, V(k * 4.6f * size, 0f, 0f), 2.0f * size, 3, 0.8f * size, k > 0 ? 20f : 200f, 140f);
					b.Street(V(0f, 0f, 4f * size));
					b.Goal("the other side", V(0f, 0f, -3f * size));
				}).Size(20f, 9f, 12f).Budget(9000, 2).Walked().Number("Size", 0.7f, 1.3f, 0f, "1 is 5 m clear. 0 lets the seed choose."));
			list.Add(Prop("hot-pool", "Hot pools", "Warm water in basins of its own making, one spilling into the next.", b =>
				{
					b.Add(CavePart.HotPool, Vector3.zero, b.Random.Between(-20f, 20f), Facing.Any, V(b.Random.Between(0.9f, 1.4f)));
					Scatter(b, V(0f, 0f, -0.4f), 4.2f, 5, 0.8f, 80f, 200f);
				}, 12f, 12f, 2.5f, 9500, 6));
		}
	}
}
