using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>Everything that stands at the Black Quarry: its rocks, what the slavers and the smugglers built, and the boxes nobody sees.</summary>
	internal static partial class BlackQuarrySite
	{
		public static readonly List<QuarryRock> Rocks = new List<QuarryRock>();
		public static readonly List<VillageBuilding> Buildings = new List<VillageBuilding>();
		public static readonly List<VillageBox> Boxes = new List<VillageBox>();

		/// <summary>The level tops of the pillars from west to east: where each begins and ends along the way, and their heights.</summary>
		public static readonly Vector2[] Decks =
		{
			new Vector2(-121f, -103f), new Vector2(-100.5f, -89.5f), new Vector2(-87f, -78f), new Vector2(-75.5f, -64.5f), new Vector2(-60f, -49f), new Vector2(-44.5f, -35.5f),
		};
		public static readonly float[] DeckHigh = { 14.7f, 14.3f, 13.9f, 13.5f, 13.0f, 12.5f };
		public const float DeckWide = 1.9f;

		/// <summary>The two stumps that lead down from the last pillar: their middles, half their lengths and heights.</summary>
		public const float FirstStep = -31.2f, FirstHalf = 2f, FirstHigh = 9.6f, SecondStep = -26.3f, SecondHalf = 1.2f, SecondHigh = 7.2f;

		/// <summary>The ancestors' ring, the fighting pit, the cave and the jetty along the way.</summary>
		public const float RingFrom = -18f, RingTo = 13f, PitFrom = 19f, PitTo = 45f, PitHalf = 9f, CaveFrom = 51f, CaveTo = 72f, PierFrom = 86f, PierTo = 100f, PierHigh = 1.3f;

		/// <summary>The middle of the ancestors' half circle, how far they stand from it, how many degrees lie between two, and how far it is turned towards whoever comes in from the west.</summary>
		public const float ElderX = 2.5f, ElderZ = -0.6f, ElderAway = 9.4f, ElderEach = 15.75f, ElderTurn = 7f;

		/// <summary>How far the bodies' fence reaches up over the ground.</summary>
		private const float GuardHigh = 5f;

		/// <summary>What stands round the lava, and gives off its light.</summary>
		public const string LavaLit = "Quarry Works";

		public static float Ground(float x, float z) => BlackQuarryLand.Height(x, z);

		static BlackQuarrySite()
		{
			Pillars();
			Lake();
			Terrace();
			Shore();
			Elders();
			Pit();
			Cave();
			Harbour();
			FarLamps();
			Ends();
		}

		/// <summary>Of the deck at <paramref name="x"/>, or NaN between them.</summary>
		public static float DeckAt(float x)
		{
			for (int i = 0; i < Decks.Length; i++) if (x >= Decks[i].x - 0.01f && x <= Decks[i].y + 0.01f) return DeckHigh[i];
			return float.NaN;
		}

		// ── Styles ──

		private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

		private static StructureStyleData Look(Color timber, Color cloth, Color trim, float soot)
		{
			StructureStyleData from = StructureStyles.Find("volcanic");
			StructurePalette palette = from.Palette.Clone();
			palette.Timber = timber;
			palette.Board = timber;
			palette.Cloth = cloth;
			palette.ClothTrim = trim;
			palette.Rock = Rgb(0.34f, 0.32f, 0.32f);
			palette.Stone = Rgb(0.42f, 0.38f, 0.37f);
			palette.Trim = Rgb(0.36f, 0.33f, 0.33f);
			palette.Earth = Rgb(0.32f, 0.28f, 0.26f);
			palette.Roof = Rgb(0.45f, 0.38f, 0.32f);
			palette.Leaf = Rgb(0.4f, 0.34f, 0.24f);
			palette.Glow = Rgb(1f, 0.45f, 0.12f);
			return new StructureStyleData
			{
				Id = from.Id, Name = from.Name, Lands = from.Lands, Walls = from.Walls, Ground = Facing.Timber, Upper = Facing.Timber, Roof = Facing.Thatch,
				RoofForm = RoofForm.Gable, Pitch = 0.9f, Palette = palette, Moss = 0f, Soot = soot,
			};
		}

		/// <summary>The slavers' black wood and dull red; the smugglers' weathered wood and sailcloth; the longship's red and black.</summary>
		private static readonly StructureStyleData Slavers = Look(Rgb(0.48f, 0.40f, 0.36f), Rgb(0.36f, 0.05f, 0.04f), Rgb(0.10f, 0.09f, 0.09f), 0.45f);
		private static readonly StructureStyleData Raiders = Look(Rgb(0.52f, 0.42f, 0.36f), Rgb(0.42f, 0.05f, 0.04f), Rgb(0.13f, 0.11f, 0.11f), 0.15f);
		private static readonly StructureStyleData Smugglers = Look(Rgb(0.72f, 0.60f, 0.48f), Rgb(0.46f, 0.12f, 0.08f), Rgb(0.80f, 0.68f, 0.46f), 0.1f);

		// ── Putting things down ──

		private static VillageBuilding Put(string name, Action<StructureBuild> build, StructureStyleData style, Vector3 at, float yaw = 0f, string file = null, int seed = 1, bool hollow = false)
		{
			var building = new VillageBuilding
			{
				Name = name, File = file ?? name, Style = style, At = at, Yaw = yaw, Hollow = hollow,
				Type = new StructureType("quarry." + (file ?? name).ToLowerInvariant().Replace(' ', '-'), file ?? name, "", build).Size(60f, 60f, 40f),
				Spec = new StructureSpec { Seed = seed, Type = "" },
			};
			Buildings.Add(building);
			return building;
		}

		private static QuarryRock Rock(string name, string file, int seed, Action<PieceBuilder> make, Vector3 at, float yaw = 0f, float scale = 1f)
		{
			var rock = new QuarryRock { Name = name, File = file, Seed = seed, Make = make, At = at, Yaw = yaw, Scale = new Vector3(scale, scale, scale) };
			Rocks.Add(rock);
			return rock;
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		/// <summary>Stands on the ground there.</summary>
		private static Vector3 On(float x, float z, float up = 0f) => new Vector3(x, Ground(x, z) + up, z);

		private static float Chance(int i, int k) => BlackQuarryLand.Noise(i * 7.31f + 0.5f, k * 11.7f + 0.5f);

		private static void Box(string name, float x0, float y0, float z0, float x1, float y1, float z1)
		{
			Boxes.Add(new VillageBox { Name = name, Centre = V((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), Size = V(x1 - x0, y1 - y0, z1 - z0) });
		}

		private static void Guards(string name, float low, float high, params float[] corners)
		{
			for (int i = 0; i + 3 < corners.Length; i += 2)
			{
				float x0 = corners[i], z0 = corners[i + 1], x1 = corners[i + 2], z1 = corners[i + 3], dx = x1 - x0, dz = z1 - z0, length = (float)Math.Sqrt(dx * dx + dz * dz);
				Boxes.Add(new VillageBox
				{
					Name = name, Guard = true, Centre = V((x0 + x1) * 0.5f, (low + high) * 0.5f, (z0 + z1) * 0.5f), Size = V(length + 0.3f, high - low, 0.3f), Yaw = (float)(-Math.Atan2(dz, dx) * 180.0 / Math.PI),
				});
			}
		}

		/// <summary>Pieces of the kit in a row along the ground from corner to corner.</summary>
		private static void Line(StructureBuild b, Enum part, float module, params float[] corners)
		{
			for (int i = 0; i + 3 < corners.Length; i += 2)
			{
				float x0 = corners[i], z0 = corners[i + 1], x1 = corners[i + 2], z1 = corners[i + 3], length = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
				int count = Math.Max(1, (int)Math.Round(length / module));
				float yaw = StructureMath.YawAlong(V(x1 - x0, 0f, z1 - z0));
				for (int k = 0; k < count; k++)
				{
					float t = (k + 0.5f) / count;
					b.Add(part, On(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t), yaw, Facing.Any, V(length / (count * module) * 1.01f, 1f, 1f));
				}
			}
		}

		// ── The lava and what stands in it ──

		private static void Pillars()
		{
			for (int i = 0; i < Decks.Length; i++)
			{
				float length = Decks[i].y - Decks[i].x, bottom = BlackQuarryLand.Bed - 1f - DeckHigh[i];
				int seed = 21 + i * 13;
				Rock("Pillar " + (i + 1), "Pillar " + (i + 1), seed, b => BlackQuarryRocks.Pillar(b, -length * 0.5f, length * 0.5f, DeckWide, bottom, 2.6f, seed), V((Decks[i].x + Decks[i].y) * 0.5f, DeckHigh[i], 0f));
				Box("Solid Pillar " + (i + 1), Decks[i].x, BlackQuarryLand.Bed - 1f, -DeckWide * 0.5f, Decks[i].y, DeckHigh[i], DeckWide * 0.5f);
			}
			foreach ((string name, float x, float half, float wide, float high) in new[] { ("First Step", FirstStep, FirstHalf, 2f, FirstHigh), ("Second Step", SecondStep, SecondHalf, 1.5f, SecondHigh) })
			{
				float bottom = Ground(x, 0f) - 1f - high;
				Rock(name, name, 7, b => BlackQuarryRocks.Stump(b, half, wide, bottom, name == "First Step" ? 1.7f : 0.9f, 7), V(x, high, 0f));
				Box("Solid " + name, x - half, high + bottom, -wide, x + half, high, wide);
			}
		}

		private static void Lake()
		{
			// Pillars nobody can reach, broken off at every height.
			(float X, float Z, float Radius, float High)[] needles =
			{
				(-110f, 12f, 2.2f, 13f), (-101f, -13f, 1.9f, 9f), (-94f, 14.5f, 2.6f, 17f), (-83f, -11f, 1.7f, 7f), (-82f, 17f, 1.8f, 8.5f), (-70f, -15f, 2.8f, 18f), (-62f, 10.5f, 1.7f, 6.5f),
				(-54f, -11.5f, 2.1f, 11f), (-49f, 14f, 2.5f, 14.5f), (-41f, -13f, 1.7f, 6f), (-113f, -14f, 2.6f, 16f),
			};
			for (int i = 0; i < needles.Length; i++)
			{
				int kind = i % 4;
				float radius = 1.9f + 0.3f * kind, high = 10f + 2f * kind;
				QuarryRock rock = Rock("Needle " + (i + 1), "Needle " + (char)('A' + kind), 50 + kind, b => BlackQuarryRocks.Needle(b, radius, high, 0.46f, 50 + kind), V(needles[i].X, BlackQuarryLand.Bed - 0.6f, needles[i].Z), 47f * i);
				float wide = needles[i].Radius / radius;
				rock.Scale = V(wide, needles[i].High / high, wide);
			}
			// The quarry's faces round the lava, ledge over ledge.
			int number = 0;
			for (int row = 0; row < 2; row++)
			{
				float outside = row == 0 ? 0.4f : 8.1f, each = 9.5f;
				Vector2 at = new Vector2(-44f, 24f);
				foreach ((float x, float z) in Outline(outside, each))
				{
					if (Math.Abs(z) < 14f && x < -118f || x > -36f || BlackQuarryLand.FromStream(0, x, z, 9f, out _) < 7f) continue;
					float gx = BlackQuarryLand.OutsideLake(x + 0.7f, z) - BlackQuarryLand.OutsideLake(x - 0.7f, z), gz = BlackQuarryLand.OutsideLake(x, z + 0.7f) - BlackQuarryLand.OutsideLake(x, z - 0.7f);
					float yaw = (float)(Math.Atan2(-gx, -gz) * 180.0 / Math.PI);
					FaceOf(ref number, x, z, yaw, row == 0 ? BlackQuarryLand.Bed : BlackQuarryLand.Bed + 7.6f, 0.95f + 0.25f * Chance(number, 3));
				}
			}
		}

		/// <summary>One of four faces of great columns, 11 m long and 8 high, looking towards <paramref name="yaw"/>.</summary>
		private static void FaceOf(ref int number, float x, float z, float yaw, float foot, float high)
		{
			int kind = number % 4;
			QuarryRock rock = Rock("Face " + (number + 1), "Face " + (char)('A' + kind), 70 + kind, b => BlackQuarryRocks.Cliff(b, 11.5f, 8f, 1.9f, 0.68f, 70 + kind), V(x, foot, z), yaw);
			rock.Scale = V(number % 3 == 0 ? -1f : 1f, high, 1f);
			number++;
		}

		/// <summary>Points round the lava, a distance outside its edge.</summary>
		private static List<(float X, float Z)> Outline(float outside, float each)
		{
			var points = new List<(float, float)>();
			(float X, float Z) last = (float.NaN, 0f);
			for (float turn = 0f; turn < 360f; turn += 0.5f)
			{
				double a = turn * Math.PI / 180.0;
				float s = (float)Math.Sin(a), c = (float)Math.Cos(a), low = 5f, high = 70f;
				for (int i = 0; i < 18; i++)
				{
					float half = (low + high) * 0.5f;
					if (BlackQuarryLand.OutsideLake(-78.5f + s * half, c * half) < outside) low = half;
					else high = half;
				}
				float x = -78.5f + s * low, z = c * low;
				if (!float.IsNaN(last.X) && Math.Sqrt((x - last.X) * (x - last.X) + (z - last.Z) * (z - last.Z)) < each) continue;
				points.Add((x, z));
				last = (x, z);
			}
			return points;
		}

		/// <summary>The terrace the prisoners were kept on, shut off behind the start.</summary>
		private static void Terrace()
		{
			Rock("Broken Chain", "Broken Chain", 3, BlackQuarryRocks.BrokenChain, V(-118.9f, DeckHigh[0], 0f));
			int number = 60;
			foreach (int side in new[] { -1, 1 })
			{
				// The terrace's own face over the lava.
				FaceOf(ref number, BlackQuarryLand.TerraceTo + 0.4f, side * 6.9f, 90f, BlackQuarryLand.Bed, 1.36f);
				FaceOf(ref number, BlackQuarryLand.TerraceTo - 0.8f, side * 17.6f, 90f, BlackQuarryLand.Bed, 1.5f);
			}
			Put("Slaves' Terrace", b =>
			{
				const float edge = BlackQuarryLand.TerraceTo - 0.55f;
				Line(b, WallsPart.Palisade, 2f, edge, -13f, edge, -1.4f);
				Line(b, WallsPart.Palisade, 2f, edge, 1.4f, edge, 13f);
				// The gate the overseers shut behind them, and nailed up.
				b.Add(WallsPart.Palisade, On(edge - 0.1f, 0f), 90f, Facing.Any, V(1.45f, 0.86f, 1f));
				foreach (int side in new[] { -1, 1 })
				{
					b.Add(LightsPart.FireBasket, On(edge + 0.05f, side * 1.75f, 3.1f), 0f, Facing.Any, V(1.2f, 1.1f, 1.2f));
					b.Add(FantasyPart.SkullSpike, On(edge + 0.1f, side * 4.4f, 1.9f), 90f);
					b.Add(FantasyPart.SkullSpike, On(edge + 0.1f, side * 8.4f, 1.9f), 90f);
				}
				b.Add(CavePart.Headframe, On(-133f, 7.6f), 250f);
				b.Add(WorksPart.Crane, On(-124.6f, -9.4f), 60f, Facing.Any, V(1.3f, 1.3f, 1.3f));
				b.Add(CampPart.LookoutDeck, On(-125.6f, 6.2f), 90f);
				b.Add(CampPart.LookoutDeck, On(-125.4f, -4.6f), 90f);
				foreach ((float x, float z, float yaw) in new[] { (-129.4f, -3.6f, 10f), (-129.6f, -0.6f, 350f), (-129.2f, 2.5f, 95f) }) b.Add(CampPart.Cage, On(x, z), yaw);
				b.Add(CavePart.OreBin, On(-137f, -6f), 90f);
				b.Add(CampPart.WarTent, On(-139f, 2f), 90f);
				b.Add(LightsPart.FirePit, On(-134f, -1.4f), 0f);
			}, Slavers, Vector3.zero, 0f, null, 3);
			Put(LavaLit, b =>
			{
				// Cranes that swung the stone out, on the ledges over the lava; a cage still hangs from one.
				foreach ((float x, float z, float yaw) in new[] { (-98f, 34f, 170f), (-58f, 33.5f, 190f), (-88f, -34f, 10f), (-52f, -33f, 350f) })
				{
					Vector3 at = On(x, z);
					b.Add(WorksPart.Crane, at, yaw, Facing.Any, V(1.6f, 1.6f, 1.6f));
					b.Add(LightsPart.FireBasket, On(x + 3.2f, z), 0f);
				}
				b.Add(WorksPart.OreTub, On(-92f, 34f), 80f);
				b.Add(CavePart.CartFull, On(-64f, 33.6f), 95f);
				b.Add(WorksPart.SpoilHeap, On(-80f, -33.6f), 0f);
				b.Add(CampPart.Cage, On(-60f, -33.4f), 20f);
			}, Slavers, Vector3.zero, 0f, null, 4);
		}

		private static void Shore()
		{
			int number = 40;
			// The faces beside the way, from the lava to the ring and past it.
			foreach (int side in new[] { -1, 1 })
			{
				foreach (float x in new[] { -34f, -24.5f, -14.6f, -4.8f, 5f, 13.4f })
				{
					float z = side * (BlackQuarryLand.Half(x) + (x > 10f ? 0.6f : x < -30f ? 1.4f : 0.5f));
					if (x > 10f) z = side * 11.6f;
					FaceOf(ref number, x, z, side > 0 ? 180f : 0f, BlackQuarryLand.Along(x) - 0.6f, 0.8f + 0.2f * Chance(number, 5));
				}
				// Where the ring closes towards the pit.
				FaceOf(ref number, 15.2f, side * 8.2f, -90f, BlackQuarryLand.Along(15f) - 0.4f, 0.72f);
				Rocks[Rocks.Count - 1].Scale = V(0.72f, 0.72f, 0.8f);
			}
			Rock("Tusk Gate", "Tusk Gate", 5, BlackQuarryRocks.TuskGate, V(RingFrom, Ground(RingFrom, 0f), 0f));
			foreach (int side in new[] { -1, 1 }) Box("Solid Tusk Foot", RingFrom - 0.9f, Ground(RingFrom, 0f) - 1f, side > 0 ? 2.9f : -4.8f, RingFrom + 0.9f, Ground(RingFrom, 0f) + 3f, side > 0 ? 4.8f : -2.9f);
			Put("Shore Things", b =>
			{
				b.Add(LightsPart.FireBasket, On(-20.6f, 5.6f), 0f);
				b.Add(LightsPart.FireBasket, On(-20.6f, -5.6f), 0f);
				b.Add(CampPart.SkullPole, On(-19.4f, 6.9f), 250f);
				b.Add(CampPart.SkullPole, On(-19.4f, -6.9f), 290f);
				b.Add(CavePart.Cart, On(-24.6f, 8.2f), 70f);
				b.Add(WorksPart.SpoilHeap, On(-28.6f, -8.6f), 40f);
				b.Add(CavePart.Tools, On(-23.4f, -9.4f), 0f);
			}, Slavers, Vector3.zero, 0f, null, 5);
			Shards("Shore Glass", new[] { (-30.6f, 9.4f, 2.6f), (-36f, -13f, 3.4f), (-37f, 13f, 2.8f), (-27f, 10.4f, 1.5f) });
		}

		private static void Shards(string name, (float X, float Z, float High)[] spots)
		{
			for (int i = 0; i < spots.Length; i++)
			{
				int kind = i % 3;
				Rock(name + " " + (i + 1), "Glass " + (char)('A' + kind), 90 + kind, b => BlackQuarryRocks.Shards(b, 2.4f, 5 + 2 * kind, 90 + kind), On(spots[i].X, spots[i].Z), 73f * i + spots[i].X * 11f, spots[i].High / 2.4f);
			}
		}

		// ── The ancestors ──

		/// <summary>Where the ancestor of a number stands, and the way they look.</summary>
		public static Vector3 Elder(int number, out float yaw)
		{
			float turn = (number - 4) * ElderEach + ElderTurn;
			double a = turn * Math.PI / 180.0;
			yaw = turn + 180f;
			return On(ElderX + ElderAway * (float)Math.Sin(a), ElderZ + ElderAway * (float)Math.Cos(a));
		}

		private static void Elders()
		{
			for (int i = 0; i < BlackQuarryRocks.Ancestors.Length; i++)
			{
				int kind = i;
				Vector3 at = Elder(i, out float yaw);
				QuarryRock stone = Rock("Ancestor of " + BlackQuarryRocks.Ancestors[i].Name, "Ancestor " + (i + 1), 110 + i, b => BlackQuarryRocks.Ancestor(b, kind, 110 + kind), at, yaw, 1.12f);
				stone.Glow = BlackQuarryRocks.Ancestors[i].Glow;
				Boxes.Add(new VillageBox { Name = "Solid Ancestor", Centre = at + StructureMath.Turn(V(0f, 1.7f, -0.3f), yaw), Size = V(2.2f, 4.4f, 2f), Yaw = yaw });
			}
			Put("Chain Smithy", b =>
			{
				// Where the chains were made: tonight nobody hammers.
				b.Add(WorksPart.Anvil, On(1.9f, -5.3f), 315f, Facing.Any, V(1.25f, 1.1f, 1.25f));
				b.Add(WorksPart.Forge, On(0.2f, -9.6f), 0f);
				b.Add(WorksPart.GreatBellows, On(-3.2f, -9f), 80f, Facing.Any, V(0.8f, 0.8f, 0.8f));
				b.Add(WorksPart.OreTub, On(4.1f, -9.3f), 20f);
				b.Add(FurniturePart.Shackles, On(6.6f, -10.5f), 0f);
				b.Add(FurniturePart.WeaponRack, On(9.4f, -10.1f), 0f);
				b.Add(CavePart.Tools, On(5.6f, -9.9f), 0f);
				b.Add(LightsPart.FireBasket, On(-2.6f, -5.9f), 0f);
				b.Add(LightsPart.FireBasket, On(11.4f, -7.6f), 0f);
				b.Add(LightsPart.FireBowl, On(-6.9f, 2.6f), 0f);
				b.Add(LightsPart.FireBowl, On(11.7f, -2.9f), 0f);
				b.Add(CampPart.BonePile, On(-8.6f, 8.2f), 30f);
				b.Add(CampPart.WarDrum, On(-9.6f, 5.8f), 0f);
				b.Add(CampPart.BonePile, On(-9.8f, -8.4f), 110f);
			}, Slavers, Vector3.zero, 0f, null, 6);
			Rock("Broken Chain by the Anvil", "Broken Chain", 3, BlackQuarryRocks.BrokenChain, On(3.4f, -6.2f), 150f, 0.85f);
			Shards("Ring Glass", new[] { (-10.6f, 9.2f, 1.8f), (-12.4f, -9.4f, 2.4f) });
		}

		// ── The fighting pit ──

		private static void Pit()
		{
			int number = 70;
			foreach (int side in new[] { -1, 1 })
			{
				foreach (float x in new[] { 24f, 32f, 40f })
				{
					FaceOf(ref number, x, side * 11.1f, side > 0 ? 180f : 0f, BlackQuarryLand.Along(x) - 0.6f, 0.76f);
					int kind = number % 2;
					Rock("Spikes " + number, "Spikes " + (char)('A' + kind), 130 + kind, b => BlackQuarryRocks.Spikes(b, 8.2f, 2.7f, 130 + kind), On(x, side * 9.95f), side > 0 ? 180f : 0f);
				}
				foreach (float x in new[] { PitFrom, PitTo })
				{
					bool west = x == PitFrom;
					FaceOf(ref number, x + (west ? -0.9f : 0.9f), side * 6.2f, west ? 90f : 270f, BlackQuarryLand.Along(x) - 0.6f, 0.6f);
					Rocks[Rocks.Count - 1].Scale = V(0.66f, 0.74f, 0.8f);
					Rock("Spikes " + x + side, "Spikes C", 132, b => BlackQuarryRocks.Spikes(b, 5f, 2.7f, 132), On(x + (west ? 0.2f : -0.2f), side * 6f), west ? 90f : 270f);
				}
			}
			Put("Fighting Pit", b =>
			{
				foreach (float x in new[] { PitFrom + 0.7f, PitTo - 0.7f }) foreach (int side in new[] { -1, 1 }) b.Add(CampPart.SkullPole, On(x, side * 2.7f), x < 30f ? 90f : 270f);
				foreach ((float x, float z) in new[] { (21.2f, 7.8f), (21.2f, -7.8f), (32.6f, 8.4f), (32f, -8.4f), (43f, 7.8f), (43f, -7.8f) }) b.Add(LightsPart.FireBasket, On(x, z), 0f, Facing.Any, V(1.2f, 1.25f, 1.2f));
				b.Add(CampPart.SpikeBarrier, On(29.4f, 5.4f), 20f);
				b.Add(CampPart.SpikeBarrier, On(35.8f, -5.2f), 200f);
				b.Add(CampPart.BonePile, On(26.8f, 7.6f), 40f);
				b.Add(CampPart.BonePile, On(38.4f, 6.4f), 160f);
				b.Add(FurniturePart.WeaponRack, On(27.4f, -9.2f), 0f);
				b.Add(CampPart.SpearStack, On(23.6f, -8f), 0f);
				b.Add(FurniturePart.Pillory, On(37.4f, 8.3f), 180f);
				b.Add(CampPart.Cage, On(40.2f, -8.2f), 5f);
				// Whoever came to watch stood up there.
				b.Add(CampPart.WarDrum, On(28.4f, 13.6f), 0f, Facing.Any, V(1.4f, 1.4f, 1.4f));
				b.Add(CampPart.Totem, On(33f, 14.2f), 180f);
				b.Add(CampPart.Totem, On(33f, -14.2f), 0f);
				b.Add(LightsPart.FireBasket, On(30.6f, 13.8f), 0f);
				b.Add(LightsPart.FireBasket, On(36.6f, -13.8f), 0f);
			}, Slavers, Vector3.zero, 0f, null, 12);
		}

		// ── The smugglers' cave ──

		private static void Cave()
		{
			Rock("Cave", "Cave", 1, BlackQuarryRocks.Cave, Vector3.zero).Solid = true;
			Rock("Cave Teeth", "Cave Teeth", 2, BlackQuarryRocks.Teeth, Vector3.zero);
			Put("Smugglers' Cave", b =>
			{
				b.Add(CavePart.TimberSet, On(47.4f, 0f), 90f, Facing.Any, V(1.35f, 1.1f, 1f));
				b.Add(CavePart.TimberSet, On(50.4f, 0f), 90f, Facing.Any, V(1.45f, 1.12f, 1f));
				// The smuggler's wares: whatever a slaver's ship can lose on the way.
				b.Add(WorksPart.CrateStack, On(65.4f, 8f), 210f);
				b.Add(WorksPart.CrateStack, On(63.6f, 9.4f), 185f);
				b.Add(CampPart.SupplyPile, On(66.6f, 5.6f), 260f);
				b.Add(PieceRole.Barrel, On(61.1f, 9.2f), 0f);
				b.Add(PieceRole.Barrel, On(60.3f, 9.6f), 0f);
				b.Add(PieceRole.Crate, On(64.5f, 5.4f), 25f);
				b.Add(PieceRole.Sacks, On(64.7f, 6.5f), 100f);
				b.Add(FurniturePart.WeaponRack, On(58.4f, 10.2f), 180f);
				Lamp(b, 61f, 7.9f, 180f);
				Lamp(b, 67.2f, 7.4f, 200f);
				// The shaman's fire, and what hangs over it.
				b.Add(FurniturePart.Cauldron, On(64.2f, -6.3f), 0f, Facing.Any, V(1.3f, 1.3f, 1.3f));
				b.Add(CampPart.Totem, On(66.4f, -7.8f), 320f, Facing.Any, V(0.85f, 0.85f, 0.85f));
				b.Add(FurniturePart.AlchemyBench, On(61.6f, -9.7f), 0f);
				b.Add(CampPart.SkullPole, On(59.4f, -8.6f), 30f, Facing.Any, V(0.8f, 0.8f, 0.8f));
				b.Add(CampPart.HideFrame, On(57.4f, -9.6f), 0f);
				// Where the freed sit.
				Vector3 fire = On(58.6f, 3.6f);
				b.Add(CampPart.SpitFire, fire, 60f);
				b.Add(CampPart.LogSeat, On(57f, 5.6f), 320f);
				b.Add(CampPart.LogSeat, On(60.8f, 4.9f), 50f);
				b.Add(CampPart.Bedroll, On(55.4f, 8.2f), 140f);
				b.Add(CampPart.Bedroll, On(57f, 9.1f), 170f);
				b.Add(CampPart.Bedroll, On(54.6f, -7.6f), 40f);
				// A stone older than the clans. The real ones wake when they are touched; this one sleeps.
				b.Add(MonumentsPart.Stele, On(54.4f, 5.9f), 135f);
				b.Add(LightsPart.FireBasket, On(53.4f, 3.4f), 0f);
				b.Add(LightsPart.FireBasket, On(69.4f, -6.6f), 0f);
				b.Add(ShipsPart.RowboatHull, On(69.6f, 5.6f, 0.15f), 20f);
			}, Smugglers, Vector3.zero, 0f, null, 21);
		}

		/// <summary>A post with a lantern on it.</summary>
		private static void Lamp(StructureBuild b, float x, float z, float yaw) => b.Add(HarbourPart.PierLamp, On(x, z), yaw);

		// ── The jetty, the longship and the far shore ──

		private static void Harbour()
		{
			Put("Cove", b =>
			{
				foreach (int side in new[] { -1, 1 })
				{
					Line(b, WallsPart.StakeHedge, 2f, 78f, side * 10.6f, 84.6f, side * 8f, 86.6f, side * 3f);
					b.Add(LightsPart.FireBasket, On(77f, side * 3.4f), 0f);
				}
				b.Add(ShipsPart.RowboatHull, On(82.6f, 5.2f, 0.12f), 72f);
				b.Add(PieceRole.Crate, On(80.2f, -4.9f), 15f);
				b.Add(PieceRole.Barrel, On(81.2f, -5.4f), 0f);
				b.Add(WorksPart.CrateStack, On(79f, -7.2f), 60f);
				b.Add(CampPart.SupplyPile, On(75.2f, 7.6f), 200f);
			}, Smugglers, Vector3.zero, 0f, null, 31);
			Put("Jetty", b =>
			{
				const int spans = 4;
				float each = (PierTo - PierFrom) / spans;
				for (int i = 0; i < spans; i++) b.Add(HarbourPart.PierSpan, each * (i + 0.5f), 0f, 0f, 90f, Facing.Any, V(1.12f, 1f, each / 4f));
				for (int i = 1; i <= spans; i++) b.Add(HarbourPart.PierBent, each * i - 0.35f, 0f, 0f, 90f, Facing.Any, V(1.12f, 1.5f, 1f));
				foreach (int side in new[] { -1, 1 })
				{
					b.Add(HarbourPart.PierLamp, V(3.6f, 0f, side * 1.72f), side > 0 ? 180f : 0f);
					b.Add(HarbourPart.PierLamp, V(13.6f, 0f, side * 1.72f), side > 0 ? 180f : 0f);
					b.Add(HarbourPart.MooringPile, V(side > 0 ? 8f : 11f, 0f, side * 1.78f), side * 90f, Facing.Any, V(1f, 1.4f, 1f));
				}
			}, Smugglers, V(PierFrom, PierHigh, 0f), 0f, null, 32);
			// It sails with whoever stands on it on their own screen: nothing of it is solid.
			Longship = Put("Longship", b =>
			{
				b.Nest("ship.longship", Vector3.zero, 0f, 1f, spec => spec.With("Oars", 0f));
				// Flames and light stay where they were lit, and it sails.
				b.Built.Marks.Clear();
			}, Raiders, V(103f, BlackQuarryLand.Water, 4.05f), 0f, null, 33, true);
			for (int i = 0; i < BlackQuarryLand.Huts; i++)
			{
				int kind = i % 2;
				Vector3 at = BlackQuarryLand.Hut(i, out float yaw);
				Put("Hut " + (i + 1), b => Hut(b, 3 + kind), Smugglers, at, yaw, "Hut " + (char)('A' + kind), 41 + kind, true);
			}
		}

		/// <summary>A small house whose windows are lit, its door towards +z.</summary>
		private static void Hut(StructureBuild b, int cells)
		{
			var front = new char[cells];
			for (int i = 0; i < cells; i++) front[i] = i == cells / 2 ? 'D' : 'o';
			b.Room(Vector3.zero, cells, 2, new string(front), "#o", new string('#', cells), "o#", Facing.Any, true, false);
			b.Storey = 1;
			b.Roof(V(0f, StructureMeasures.Storey, 0f), cells, 2, RoofForm.Gable, 1.1f, Facing.Thatch, true, Facing.Timber);
			b.Storey = 0;
		}

		public static VillageBuilding Longship { get; private set; }

		private static void FarLamps()
		{
			int number = 0;
			foreach (Vector3 at in FarLights())
			{
				QuarryRock lamp = Rock("Far Lamp " + ++number, "Far Lamp", 9, BlackQuarryRocks.Lamp, at, 40f * number);
				lamp.Glow = new Color(1f, 0.55f, 0.18f, 1f);
			}
		}

		/// <summary>Where lamps burn on the far shore: at the huts' doors and along the water.</summary>
		public static IEnumerable<Vector3> FarLights()
		{
			foreach (VillageBuilding hut in Buildings)
			{
				if (!hut.Name.StartsWith("Hut ")) continue;
				yield return hut.At + StructureMath.Turn(V(-1.8f, 1.6f, 2.5f), hut.Yaw);
				yield return hut.At + StructureMath.Turn(V(1.9f, 1.5f, 2.5f), hut.Yaw);
			}
			foreach (float z in new[] { -44f, -14f, 2f, 18f, 37f }) yield return On(BlackQuarryLand.Hut(0, out _).x - 5.5f + 2f * (float)Math.Sin(z), z, 2f);
		}

		// ── Where the way ends ──

		private static void Ends()
		{
			float lava = BlackQuarryLand.Bed - 1f;
			foreach (int side in new[] { -1, 1 })
			{
				// In the lava nobody gets beyond its walls, on the terrace nobody goes back.
				Guards("Lava End", lava, 24f, -121.2f, 0f, -121.2f, side * 14f, -112f, side * 23f, -46f, side * 23f, -33.6f, side * 12.6f);
				Guards("Shore End", 4f, 14f, -33.6f, side * 12.6f, -24f, side * 10f, RingTo + 0.2f, side * 10f);
				Guards("Ring End", 4f, 11f, RingTo + 0.2f, side * 10f, RingTo + 0.4f, side * 3.2f, PitFrom, side * 2.2f);
				Guards("Pit End", 3f, 10.5f, PitFrom, side * 2.2f, PitFrom, side * PitHalf, PitTo, side * PitHalf, PitTo, side * 2.1f, 51f, side * 2.2f);
				var around = new List<float> { 51f, side * 2.2f };
				foreach (float x in new[] { 53.6f, 55.4f, 60f, 65f, 69f, 72.4f }) { around.Add(x); around.Add(side * (BlackQuarryRocks.Vault(x).x - 0.9f)); }
				Guards("Cave End", 2.6f, 9f, around.ToArray());
				Guards("Cove End", 0f, 8.5f, 72.4f, side * (BlackQuarryRocks.Vault(72.4f).x - 0.9f), 77.6f, side * 9.8f, 84f, side * 7.4f, PierFrom + 0.2f, side * 2.4f, PierFrom + 0.6f, side * 1.75f, PierTo, side * 1.75f);
			}
			Guards("Jetty End", 0f, 6.5f, PierTo + 0.1f, -1.8f, PierTo + 0.1f, 1.8f);
			// The walls themselves, for the view and for spells.
			foreach (int side in new[] { -1, 1 })
			{
				float s = side;
				Box("Solid Ring Wall", -24f, 3f, side > 0 ? 11.6f : -13.6f, RingTo + 1f, 12.5f, side > 0 ? 13.6f : -11.6f);
				Box("Solid Ring Wall", RingTo + 1.4f, 3f, side > 0 ? 3.9f : -13f, PitFrom - 1.2f, 10.4f, side > 0 ? 13f : -3.9f);
				Box("Solid Pit Wall", PitFrom - 1.4f, 3f, side > 0 ? 10.3f : -13f, PitTo + 1.4f, 8.6f, side > 0 ? 13f : -10.3f);
				Box("Solid Pit Wall", PitTo + 0.8f, 3f, side > 0 ? 3.5f : -13f, PitTo + 3f, 8.6f, side > 0 ? 13f : -3.5f);
			}
		}
	}
}
