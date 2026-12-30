using System;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>How each entrance is put together.</summary>
	internal static partial class EntrancesTypes
	{
		// ── Made by hands ──

		private static void Built()
		{
			List("entrance.porch", "A gate wall under a gabled stone porch on two pillars, the way in behind it under a roof of slabs.", at =>
			{
				at.Bank(false);
				at.Mouth(EntrancesPart.GateWall);
				at.Mouth(EntrancesPart.Cella);
				at.Mouth(EntrancesPart.PorchFront);
				if (at.Against != EntranceGround.Cliff) at.Mouth(EntrancesPart.GableRoof, 0f, 5.45f);
				at.Floor(EntrancesPart.PavedYard, 6f, 4.8f);
				at.Lights(3.4f, 1.6f);
				at.Weather(2.4f, 1.05f);
			}).In("any");

			List("entrance.temple", "Four columns under a pediment, on a platform with steps all across its front.", at =>
			{
				at.Bank(true);
				at.Mouth(EntrancesPart.GateWall);
				at.Mouth(EntrancesPart.CellaWide);
				at.Mouth(EntrancesPart.TempleFront);
				at.Mouth(EntrancesPart.TempleRoof, 0f, 5.45f);
				at.Mouth(EntrancesPart.Platform, 0f, -0.01f, -1.2f, 0f, new Vector3(11.4f, 1f, 9.8f));
				at.Floor(EntrancesPart.PavedYard, 11.2f, 3.7f);
				at.Steps(7.4f, 0.3f);
				at.Pair(EntrancesPart.Platform, 4.7f, 0.75f, 0f, 0.45f);
				if (at.B.Tick("Statues"))
				{
					foreach (int hand in new[] { -1, 1 }) at.B.Add(EntrancesPart.Urn, new Vector3(hand * 4.7f, 0.45f, 0.75f) * at.S, 0f, Facing.Any, new Vector3(1f, 1f, 1f) * (0.8f * at.S));
				}
				at.Lights(2.9f, 3f);
				at.Weather(3.6f, 3.75f);
			}).In("any").Tick("Statues", true, "Urns stand on the cheeks of the steps.");

			List("entrance.keep", "A gatehouse: two round turrets, battlements between them on corbels.", at =>
			{
				at.Bank(false);
				at.Mouth(EntrancesPart.GateWall);
				at.Mouth(EntrancesPart.Cella);
				at.Mouth(EntrancesPart.Battlements, 0f, 5.45f);
				if (at.B.Tick("Turrets"))
				{
					at.Mouth(EntrancesPart.Turret, -4.35f, 0f, 0.35f);
					at.Mouth(EntrancesPart.Turret, 4.35f, 0f, 0.35f);
				}
				using (at.Mouth())
				{
					at.B.Swaying(EntrancesPart.Banner, new Vector3(-2.55f, 5.0f, 1.0f), 0f, 3f);
					at.B.Swaying(EntrancesPart.Banner, new Vector3(2.55f, 5.0f, 1.0f), 0f, 3f);
				}
				at.Floor(EntrancesPart.PavedYard, 6f, 4.6f);
				at.Lights(2.5f, 0.9f);
				at.Weather(2.5f, 1.05f);
			}).In("any").InPlaceOf("DungeonGate").Tick("Turrets", true, "A round turret on each side of the gate.");

			List("entrance.crypt", "A low burial house under a stepped lid of stone, its iron gates open.", at =>
			{
				at.Bank(false);
				at.Mouth(EntrancesPart.GateWall);
				at.Mouth(EntrancesPart.Cella);
				if (at.Against != EntranceGround.Cliff) at.Mouth(EntrancesPart.CryptRoof, 0f, 5.45f);
				at.Mouth(EntrancesPart.GateLeaf, -1.56f, 0f, 1.0f, -14f);
				at.Mouth(EntrancesPart.GateLeaf, 1.56f, 0f, 1.0f, 14f);
				at.Mouth(EntrancesPart.Urn, -2.75f, 0f, 1.7f);
				at.Mouth(EntrancesPart.Urn, 2.75f, 0f, 1.7f);
				at.Floor(EntrancesPart.PavedYard, 4.4f, 4.4f);
				at.Lights(2.9f, 2.2f);
				at.Weather(3.6f, 1.05f);
			}).In("any").InPlaceOf("CryptEntrance");

			List("entrance.barrow", "A turfed mound with a kerb of stones, great slabs and a capstone at its door.", at =>
			{
				at.Mouth(at.Mound);
				at.Mouth(EntrancesPart.DolmenFront);
				using (at.Mouth())
				{
					int stones = at.B.Whole("Kerb");
					for (int i = 0; i < stones; i++)
					{
						// Round the back of the mound, from one end of the front to the other.
						double a = Math.PI * (0.62 + 1.76 * i / Math.Max(1, stones - 1));
						at.B.Add(EntrancesPart.KerbStones, new Vector3((float)Math.Sin(a) * 6.9f, 0f, -2.4f + (float)Math.Cos(a) * 5.4f), (float)(a * 180.0 / Math.PI));
					}
				}
				at.Floor(EntrancesPart.BeatenYard, 4.6f, 4.6f);
				at.Lights(3.3f, 1.4f);
				at.Weather(3.6f, 1.3f);
			}).In("any").InPlaceOf("DungeonBarrow").Whole("Kerb", 9, 15, 0, "Stones round the foot of the mound. Below 9 the seed chooses.");

			List("entrance.mine", "A frame of heavy logs in a bank held back with poles, a track running out of it.", at =>
			{
				at.Bank(false);
				at.Mouth(EntrancesPart.GateTimber);
				if (at.Against == EntranceGround.None) at.Mouth(at.Hill(false));
				if (at.B.Tick("Yard")) at.Mouth(EntrancesPart.MineYard, 0f, 0.03f);
				at.Floor(EntrancesPart.BeatenYard, 3.6f, 5.4f);
				at.Lights(2.7f, 0.9f);
				at.Weather(2.9f, 0.85f);
			}).In("mountain", "temperate", "cold").InPlaceOf("MinePortal").Tick("Yard", true, "Track, spoil heap and props before the door.");

			List("entrance.canopy", "A stair down into the ground under a shingled roof on six posts.", at =>
			{
				at.Pit(false);
				at.Rail();
				at.Mouth(EntrancesPart.CanopyRoof, 0f, -at.Frame.Floor / at.S + 0.08f, (at.Frame.Into - StructureBuild.StairRun(-at.Frame.Floor) * 0.5f) / at.S);
				at.Lights(3.6f, 1.2f);
				PitYard(at, EntrancesPart.PavedYard);
			}).In("any");

			List("entrance.court", "A deep court with a rail round it and urns at the head of its stair.", at =>
			{
				at.Pit(false);
				at.Rail();
				at.Pair(EntrancesPart.Urn, 2.95f, 0.4f, 0f, 0f, 1.1f);
				at.Yard(EntrancesPart.Urn, -2.9f, 0.05f, -at.Frame.PitTo / at.S - 0.3f);
				at.Yard(EntrancesPart.Urn, 2.9f, 0.05f, -at.Frame.PitTo / at.S - 0.3f);
				at.Lights(4.1f, 1.3f);
				PitYard(at, EntrancesPart.PavedYard);
			}).In("any");

			List("entrance.chapel", "The walls of a chapel that lost its roof, a stair going down through its floor.", at =>
			{
				at.Pit(false);
				at.Rail();
				float deep = at.Frame.PitTo / at.S + 1.4f, wall = 4.12f, front = 0.95f;
				int bays = Math.Max(2, (int)Math.Round((deep + front) / EntrancesParts.BayLong));
				float each = (deep + front) / bays, grow = each / EntrancesParts.BayLong;
				var broken = new bool[bays + 1];
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < bays; i++)
					{
						// What faces whoever comes has fallen first.
						bool fell = i == 0 || i < bays - 1 && at.B.Chance(0.3f);
						// The end of a bay that has the shaft: the one nearer the front on the left, the farther one on the right.
						int shaft = side < 0 ? i : i + 1;
						broken[shaft] |= fell;
						at.Yard(fell ? EntrancesPart.ChapelBroken : EntrancesPart.ChapelBay, side * wall, 0f, front - (i + 0.5f) * each, side < 0 ? 90f : 270f, new Vector3(grow, 1f, 1f));
					}
				}
				int ribs = at.B.Whole("Ribs");
				for (int i = bays - 1; i > 0 && ribs > 0; i--)
				{
					if (broken[i]) continue;
					at.Yard(EntrancesPart.ChapelRib, 0f, 0f, front - i * each);
					ribs--;
				}
				at.Yard(EntrancesPart.ChapelGable, 0f, 0f, -deep);
				at.Lights(3.4f, 2.1f);
				PitYard(at, EntrancesPart.PavedYard);
			}).In("any").Whole("Ribs", 1, 4, 3, "How many arches of its vault may still stand.");

			List("entrance.well", "A stepped well: a long stair down to where the water was, a domed pavilion at each corner.", at =>
			{
				at.Pit(false);
				at.Pair(EntrancesPart.Pavilion, 3.55f, -0.85f, 0f, 0.05f);
				at.Yard(EntrancesPart.Pavilion, -3.55f, 0.05f, -at.Frame.PitTo / at.S - 0.9f);
				at.Yard(EntrancesPart.Pavilion, 3.55f, 0.05f, -at.Frame.PitTo / at.S - 0.9f);
				at.Lights(3.9f, 1.0f);
				PitYard(at, EntrancesPart.PavedYard);
			}).In("desert", "steppe", "jungle", "mediterranean");

			List("entrance.tower", "The stump of a round tower, its upper floors fallen in over the way down.", at =>
			{
				if (at.Against == EntranceGround.Hill) at.Mouth(at.Hill(true), 0f, 0f, -1.4f, 0f, new Vector3(1f, 0.72f, 1f));
				at.Mouth(EntrancesPart.GateWall);
				at.Mouth(EntrancesPart.TowerRing);
				at.Mouth(EntrancesPart.FallenBlocks, 3.6f, 0f, 2.6f, 20f);
				at.Mouth(EntrancesPart.FallenBlocks, 5.4f, 0f, 1.2f, 110f);
				at.Mouth(EntrancesPart.FallenBlocks, -4.3f, 0f, 2.4f, 200f);
				at.Floor(EntrancesPart.PavedYard, 4.6f, 3.4f);
				at.Lights(2.6f, 1.2f);
				at.Weather(2.5f, 1.05f);
			}).In("any");

			List("entrance.dwarven", "A gate cut square into the rock, frame within frame, a stone guard on each side.", at =>
			{
				if (at.Against == EntranceGround.Cliff) at.Mouth(EntrancesPart.BankRockWide, 0f, 0f, 0f, 0f, new Vector3(1.05f, 1.05f, 1f));
				else at.Mouth(at.Hill(true), 0f, 0f, 0f, 0f, new Vector3(1.05f, 1.12f, 1f));
				at.Mouth(EntrancesPart.GateWall);
				at.Mouth(EntrancesPart.DwarfFront);
				at.Mouth(EntrancesPart.Platform, 0f, -0.01f, 0.9f, 0f, new Vector3(9.6f, 1f, 5.2f));
				at.Floor(EntrancesPart.PavedYard, 9.4f, 3.5f);
				at.Steps(5.6f, 0.5f);
				if (at.B.Tick("Guards"))
				{
					at.Mouth(EntrancesPart.DwarfGuard, -3.75f, 0.3f, 2.55f, 12f);
					at.Mouth(EntrancesPart.DwarfGuard, 3.75f, 0.3f, 2.55f, -12f);
				}
				at.Lights(3.6f, 2.6f);
				at.Weather(3.6f, 3.55f);
			}).In("mountain", "volcanic", "cold").InPlaceOf("DungeonPortal").Tick("Guards", true, "Statues of two dwarves with their swords before them.");

			List("entrance.face", "A bearded face ten metres high cut into the rock, its open mouth the way in.", at =>
			{
				if (at.Against == EntranceGround.Cliff) at.Mouth(EntrancesPart.BankRockWide, 0f, 0f, -0.4f, 0f, new Vector3(1.05f, 1.12f, 1f));
				else at.Mouth(at.Hill(true), 0f, 0f, -0.2f, 0f, new Vector3(1.05f, 1.12f, 1f));
				at.Mouth(EntrancesPart.FaceShell);
				at.Mouth(EntrancesPart.FallenBlocks, -4.7f, 0f, 3.1f, 40f);
				at.Floor(EntrancesPart.PavedYard, 4.6f, 4.8f);
				at.Lights(3.1f, 1.7f);
				at.Weather(4.2f, 2.1f);
			}).In("mountain", "volcanic", "cold", "jungle", "desert");

			List("entrance.bulkhead", "Riveted rings of iron before a ribbed iron barrel.", at =>
			{
				at.Bank(false);
				at.Mouth(EntrancesPart.GateIron);
				at.Mouth(EntrancesPart.CellaIron);
				if (at.Against != EntranceGround.None) at.Mouth(EntrancesPart.IronBlock);
				at.Floor(EntrancesPart.PavedYard, 5.2f, 4.2f);
				at.Lights(2.6f, 0.7f);
				at.Weather(2.7f, 1.0f);
			}).In("any");

			List("entrance.icegate", "Columns, spires and a pointed arch carved out of clear ice.", at =>
			{
				at.Bank(false);
				at.Mouth(EntrancesPart.GateIce);
				at.Mouth(EntrancesPart.CellaIce);
				if (at.Against == EntranceGround.None) at.Mouth(EntrancesPart.CryptRoof, 0f, 5.45f, 0f, 0f, new Vector3(0.95f, 0.6f, 0.95f));
				at.Mouth(EntrancesPart.IceBlades, -4.6f, 0f, 1.6f, 30f, new Vector3(0.8f, 0.8f, 0.8f));
				at.Mouth(EntrancesPart.IceBlades, 4.7f, 0f, 1.2f, 140f);
				at.Floor(EntrancesPart.PavedYard, 4.6f, 4.8f);
				at.Lights(2.7f, 1.6f);
				at.Weather(3.9f, 1.1f);
			}).In("ice").Wears("ice");
		}

		private static void PitYard(Entrance at, EntrancesPart part)
		{
			using (at.Yard())
			{
				for (int i = 0; i < 3; i++) at.B.Add(part, new Vector3(0f, 0f, i + 0.5f), i % 2 == 0 ? 0f : 180f, Facing.Any, new Vector3(1.35f, 1f, 1f));
			}
		}

		// ── Made by water, frost, fire and roots ──

		private static void Natural()
		{
			List("entrance.rock", "A crack in broken rock, fallen blocks to both sides of it.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.RockShell);
				Strew(at, EntrancesPart.Boulders);
				at.Floor(EntrancesPart.BeatenYard, 4.4f, 5f);
				at.Lights(2.7f, 1.5f);
				at.Weather(3.3f, 1.7f);
			}).In("any");

			List("entrance.falls", "A cave under an overhang; a rock parts the stream above it, and a fall comes down on each side.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.FallShell);
				at.Floor(EntrancesPart.BeatenYard, 3.8f, 5f);
				at.Pair(EntrancesPart.Boulders, 5.7f, 2.3f, 70f, 0f, 0.7f);
				at.Lights(2.6f, 4.6f);
				at.Weather(5.2f, 1.9f);
			}).In("temperate", "jungle", "mountain", "cold", "elven");

			List("entrance.sinkhole", "A hole where the ground fell in, a rough stair down one side of it to a mouth at the bottom.", at =>
			{
				at.Pit(true);
				at.Pair(EntrancesPart.Boulders, 4.6f, 0.6f, 40f);
				at.Yard(EntrancesPart.Boulders, -3.4f, 0.1f, -at.Frame.PitTo / at.S - 1.2f, 160f);
				at.Yard(EntrancesPart.Boulders, 2.6f, 0.1f, -at.Frame.PitTo / at.S - 1.5f, 20f, new Vector3(1.3f, 1.3f, 1.3f));
				// Along both sides more of it lies about than a rim made metre by metre could show.
				for (int i = 0; i < 4; i++)
				{
					float side = i % 2 == 0 ? 1f : -1f, along = at.Frame.PitTo / at.S * (0.2f + 0.2f * i + at.B.Random.Between(-0.06f, 0.06f)), grow = at.B.Random.Between(0.55f, 0.95f);
					at.Yard(EntrancesPart.Boulders, side * at.B.Random.Between(4.3f, 4.9f), 0f, -along, at.B.Random.Between(0f, 360f), new Vector3(grow, grow, grow));
				}
				at.Lights(3.4f, 1.4f);
				PitYard(at, EntrancesPart.BeatenYard);
			}).In("any");

			List("entrance.root", "A hollow under the stump of a great tree, its roots down both sides.", at =>
			{
				at.Mouth(EntrancesPart.RootShell);
				at.Mouth(EntrancesPart.RootLimbs);
				at.Mouth(EntrancesPart.MossDrift, -3.0f, 0f, 1.3f, 0f, new Vector3(1.4f, 2.2f, 1.2f));
				at.Mouth(EntrancesPart.MossDrift, 3.3f, 0f, 1.2f, 0f, new Vector3(1.2f, 1.8f, 1.1f));
				at.Floor(EntrancesPart.BeatenYard, 3.8f, 4.6f);
				at.Lights(3.3f, 2.2f);
			}).In("temperate", "swamp", "jungle", "cold");

			List("entrance.ice", "A cleft in blue ice, icicles along its lip.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.IceShell);
				at.Mouth(EntrancesPart.IceBlades, -3.6f, 0f, 1.9f, 20f);
				at.Mouth(EntrancesPart.IceBlades, 4.0f, 0f, 1.5f, 120f, new Vector3(1.2f, 1.2f, 1.2f));
				at.Mouth(EntrancesPart.SnowDrift, -2.9f, 0f, 1.6f, 0f, new Vector3(1.6f, 1.3f, 1.4f));
				at.Mouth(EntrancesPart.SnowDrift, 3.0f, 0f, 1.6f, 0f, new Vector3(1.5f, 1.0f, 1.4f));
				at.Floor(EntrancesPart.BeatenYard, 3.6f, 5f);
				at.Lights(2.8f, 1.9f);
			}).In("ice", "cold").Wears("ice");

			List("entrance.lava", "The mouth of a tube a lava stream left, skins of black rock round it.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.LavaShell);
				Strew(at, EntrancesPart.Boulders);
				at.Floor(EntrancesPart.BeatenYard, 3.8f, 5f);
				at.Lights(2.6f, 2.1f);
				at.Weather(3.6f, 1.9f);
			}).In("volcanic").Wears("volcanic");

			List("entrance.sea", "A cave the waves cut under beds of rock, shelves and stranded wood before it.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.SeaShell);
				at.Mouth(EntrancesPart.TideWrack, -3.9f, 0f, 3.9f, 25f);
				at.Mouth(EntrancesPart.TideWrack, 4.2f, 0f, 3.6f, 160f);
				at.Floor(EntrancesPart.BeatenYard, 4.2f, 5.2f);
				at.Lights(2.6f, 0.6f);
			}).In("coast").Wears("coastal");

			List("entrance.crystal", "A split in the rock lined with crystals that lean away from it.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.CrystalShell);
				at.Mouth(EntrancesPart.CrystalCluster, -3.5f, 0f, 2.7f, 10f);
				at.Mouth(EntrancesPart.CrystalCluster, 3.6f, 0f, 2.4f, 200f, new Vector3(1.4f, 1.4f, 1.4f));
				at.Floor(EntrancesPart.BeatenYard, 3.8f, 5f);
				at.Lights(2.7f, 2.4f);
				at.Weather(4.3f, 1.4f);
			}).In("any");
		}

		/// <summary>The same thing left and right before a mouth, never the same way twice.</summary>
		private static void Strew(Entrance at, EntrancesPart part)
		{
			foreach (int hand in new[] { -1, 1 })
			{
				float grow = at.B.Random.Between(0.7f, 1.15f);
				at.Mouth(part, hand * at.B.Random.Between(4.6f, 5.2f), 0f, at.B.Random.Between(1.9f, 3.1f), at.B.Random.Between(0f, 360f), new Vector3(grow, grow, grow));
			}
		}

		// ── Under the sky ──

		private static void UnderTheSky()
		{
			List("entrance.gorge", "A slot between two walls of rock, blocks jammed in it overhead.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.GorgeShell);
				Strew(at, EntrancesPart.Boulders);
				at.Floor(EntrancesPart.BeatenYard, 4.2f, 5f);
				at.Lights(2.6f, 2.2f);
				at.Weather(2.9f, 2.1f);
			}).In("any");

			List("entrance.stones", "Three great stones with a passage of slabs behind them, others in a half ring before.", at =>
			{
				if (at.Against == EntranceGround.Hill) at.Mouth(at.Hill(false), 0f, 0f, -0.6f, 0f, new Vector3(1.1f, 0.9f, 1f));
				at.Mouth(EntrancesPart.StoneGallery);
				using (at.Mouth())
				{
					int stones = at.B.Whole("Stones");
					for (int i = 0; i < stones; i++)
					{
						// Two arms that reach out to both sides of the way, open towards whoever comes.
						float step = (i / 2 + 0.6f) / ((stones + 1) / 2);
						double a = Math.PI * (0.5 - 0.36 * step);
						float hand = i % 2 == 0 ? -1f : 1f;
						at.B.Add(EntrancesPart.Menhir, new Vector3(hand * ((float)Math.Sin(a) * 5.6f + 0.6f), 0f, (float)Math.Cos(a) * 6.0f + 1.2f), hand * (float)(a * 180.0 / Math.PI));
					}
				}
				at.Floor(EntrancesPart.BeatenYard, 3.8f, 5f);
				at.Lights(2.5f, 0.8f);
				at.Weather(3.3f, 1.4f);
			}).In("any").Whole("Stones", 4, 8, 0, "Standing stones before it. Below 4 the seed chooses.");

			List("entrance.wall", "The arch of a wall that has fallen to both sides, rubble heaped behind it.", at =>
			{
				at.Crag();
				at.Mouth(EntrancesPart.RubbleShell);
				at.Mouth(EntrancesPart.GateRuined);
				at.Mouth(EntrancesPart.BrokenWing, 3.2f, 0f, 0f);
				at.Mouth(EntrancesPart.BrokenWing, -3.2f, 0f, 0.9f, 180f);
				at.Mouth(EntrancesPart.FallenBlocks, 3.7f, 0f, 2.0f, 15f);
				at.Mouth(EntrancesPart.FallenBlocks, -4.3f, 0f, 2.2f, 95f);
				at.Mouth(EntrancesPart.FallenBlocks, -2.9f, 0f, 3.6f, 190f, new Vector3(0.7f, 0.7f, 0.7f));
				at.Floor(EntrancesPart.PavedYard, 4.4f, 5f);
				at.Lights(2.5f, 0.8f);
				at.Weather(2.6f, 1.0f);
			}).In("any");

			List("entrance.thorn", "Thorn stems as thick as an arm, grown together over a way through a thicket.", at =>
			{
				at.Mouth(EntrancesPart.ThornShell);
				at.Mouth(EntrancesPart.ThornArch);
				at.Mouth(EntrancesPart.Boulders, -4.5f, 0f, 2.6f, 60f, new Vector3(0.7f, 0.7f, 0.7f));
				at.Floor(EntrancesPart.BeatenYard, 3.6f, 5f);
				at.Lights(2.8f, 1.8f);
				at.Weather(3.9f, 1.5f);
			}).In("temperate", "jungle", "swamp", "steppe", "elven");
		}
	}
}
