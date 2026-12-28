using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Towers to look out from, of timber and of rough stone, and those that hold fire or water.</summary>
	internal static partial class TowersTypes
	{
		private static void Lookouts(List<StructureType> list)
		{
			list.Add(new StructureType("tower.watch-timber", "Timber watchtower", "A tower of braced timber, wide at its foot, with stairs from floor to floor and a roofed lookout.", WatchTimber)
				.InPlaceOf("Watchtower").Size(11f, 11f, 28f).Budget(70000).Walked()
				.Whole("Storeys", 2, 5, 0, "Storeys under the lookout. 0 lets the seed choose.")
				.Choice("Lookout", new[] { "Boarded", "Open" }, -1, "Board walls with openings, or railings under a roof.")
				.Tick("Bell", true, "An alarm bell under the roof."));
			list.Add(new StructureType("tower.watch-stone", "Stone watchtower", "A narrow stone tower with a timber fighting gallery that stands out all round its head.", WatchStone)
				.Size(11f, 13f, 30f).Budget(80000, 14).Walked()
				.Whole("Floors", 2, 5, 0, "Floors under the gallery. 0 lets the seed choose."));
			list.Add(new StructureType("tower.stilt", "Stilt lookout", "A hut on tall legs above wet ground, with stairs up its side and a porch to keep watch from.", Stilt)
				.In("swamp", "jungle", "coast", "temperate").Size(18f, 17f, 18f).Budget(70000).Walked()
				.Whole("Storeys", 1, 2, 0, "How high it stands: 3.2 or 6.4 m. 0 lets the seed choose.")
				.Choice("Hut", new[] { "Closed", "Open" }, -1, "Walls with lookouts, or a roof on posts."));
			list.Add(new StructureType("tower.tree", "Tree lookout", "Steps of split logs wind up a great tree to a platform under its crown.", TreeLookout)
				.In("forest", "jungle", "elven", "swamp", "temperate").Size(22f, 22f, 34f).Budget(90000).Walked()
				.Whole("Storeys", 2, 4, 0, "How high the platform lies, in storeys of 3.2 m. 0 lets the seed choose.")
				.Tick("Roof", true, "A roof round the trunk."));
			list.Add(new StructureType("tower.signal-pyre", "Signal pyre", "A round platform with a stack of logs that is lit when the enemy comes, and seen from the next one.", SignalPyre)
				.InPlaceOf("SignalPyre").Size(15f, 18f, 12f).Budget(40000).Walked()
				.Whole("Height", 1, 2, 0, "How high the platform stands: 1.6 or 3.2 m. 0 lets the seed choose.")
				.Choice("Fire", new[] { "Stacked logs", "Fire bowl", "Three bowls" }, -1, "What burns.")
				.Tick("Burning", false, "The stack is alight."));
			list.Add(new StructureType("tower.water", "Water tower", "A tank of staves on a braced timber frame, with a spout and a trough below.", WaterTower)
				.Size(9f, 10f, 16f).Budget(40000)
				.Whole("Storeys", 1, 2, 0, "How high the tank stands. 0 lets the seed choose."));
			list.Add(new StructureType("tower.broch", "Broch", "A great round tower of stones without mortar, narrowing as it rises. Inside, a ring of steps climbs the wall to its head, round a court with a hearth.", Broch)
				.In("cold", "mountain", "coast", "temperate").Size(17f, 17f, 20f).Budget(90000).Walked()
				.Whole("Storeys", 2, 4, 0, "How high it is. 0 lets the seed choose.")
				.Tick("Lived in", true, "Hearth, beds and stores round the court."));
		}

		private static void WatchTimber(StructureBuild b)
		{
			int storeys = b.Whole("Storeys");
			const float line = 2f;
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				float s = 1.17f / (float)Math.Pow(0.9, storeys - 1 - i), y = i * High;
				for (int k = 0; k < 4; k++) b.Add(TowersPart.TimberFrame, new Vector3(0f, y, 0f), k * 90f, i == 0 && k == 0 ? Facing.Board : Facing.Any, new Vector3(s, 1f, s));
				if (i == 0) for (int k = 0; k < 4; k++) b.Add(PieceRole.FoundationPost, StructureMath.Turn(new Vector3(2f * s, 0.12f, 2f * s), k * 90f), k * 90f, Facing.Any, new Vector3(1.4f, 1f, 1.4f));
				bool turned = i % 2 == 1;
				b.DogLeg(new Vector3(0f, y, 0f), 2, turned, true);
				if (i == 0) continue;
				var floor = new Vector3(0f, y, 0f);
				b.StairFloor(floor, 2, turned ? 1 : 2, Facing.Board);
				b.Goal($"floor {i}", floor + new Vector3(turned ? 0.3f : -0.3f, 0f, turned ? -0.3f : 0.3f), 0.7f);
				for (int k = 0; k < 4; k++)
				{
					for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.DeckRail, floor + StructureMath.Turn(new Vector3(side, -0.02f, line - 0.06f), k * 90f), k * 90f);
				}
			}
			b.Storey = storeys;
			var top = new Vector3(0f, storeys * High, 0f);
			bool from = storeys % 2 == 0;
			b.StairFloor(top, 2, from ? 2 : 1, Facing.Board);
			b.Goal("the lookout", TowersMasonry.Lands(top - new Vector3(0f, High, 0f), 2, from));
			for (int k = 0; k < 4; k++)
			{
				using (b.At(top, k * 90f))
				{
					for (int i = 0; i < 5; i++) b.Add(TowersPart.FloorPatch, i - 2f + 0.5f - 1f, 0f, 2.5f, 0f, Facing.Board);
					for (int side = -1; side <= 1; side++) b.Add(TowersPart.Strut, side * 1.7f, -0.12f, 2f, 0f);
				}
			}
			bool boarded = b.Choice("Lookout") == "Boarded";
			const float edge = 3f;
			Vector3 eaves = top;
			if (boarded)
			{
				b.Room(top, 3, 3, "LLL", "LLL", "LLL", "LLL", Facing.Board, false, false);
				eaves.y += High;
			}
			else
			{
				for (int k = 0; k < 4; k++)
				{
					using (b.At(top, k * 90f))
					{
						for (int i = -1; i <= 1; i++) b.Add(PieceRole.DeckRail, i * 2f, -0.02f, edge - 0.12f);
						b.Add(PieceRole.DeckPost, edge - 0.14f, 0f, edge - 0.14f);
					}
				}
				eaves.y += 2.6f;
			}
			b.Storey = storeys + 1;
			b.Roof(eaves, 3, 3, RoofForm.Hip, Math.Max(0.8f, b.Pitch));
			if (b.Tick("Bell"))
			{
				b.Storey = storeys;
				b.Add(TowersPart.BellFrame, top, 45f, Facing.Any, new Vector3(0.5f, 0.9f, 0.5f));
				b.Swaying(TowersPart.GreatBell, top + new Vector3(0f, 1.8f, 0f), 45f, 6f, new Vector3(1f, 0f, 0f), 0.4f, Facing.Any, new Vector3(0.5f, 0.5f, 0.5f));
				b.Add(PieceRole.Timbers, new Vector3(3.9f, 0f, -3.4f), 20f);
			}
			b.Storey = 0;
			b.Add(PieceRole.Barrel, 0.5f, 0f, 1.0f, 40f);
			if (b.Chance(0.6f)) b.Add(PieceRole.WeaponRack, 0.9f, 0f, -0.9f, 0f);
			else b.Add(PieceRole.Crate, 0.9f, 0f, -0.9f, 12f);
		}

		private static void WatchStone(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			Vector3 top = b.SquareShaft(2, floors, false);
			b.Storey = floors;
			b.Course(TowersPart.KeepCorbels, TowersPart.KeepCorbelsCorner, top, 2, 2);
			b.Room(top, 3, 3, "LLL", "LLL", "LLL", "LLL", b.Is("desert", "mediterranean") ? Facing.Board : b.Random.Pick(Facing.Board, Facing.Timber, Facing.Log), false, false);
			for (int k = 0; k < 4; k++)
			{
				for (int i = -1; i <= 1; i += 2) b.Add(TowersPart.Strut, top + StructureMath.Turn(new Vector3(i * 1.45f, -0.75f, 2f + Out), k * 90f), k * 90f, Facing.Any, new Vector3(1f, 0.7f, 0.42f));
			}
			b.Storey = floors + 1;
			b.Roof(top + new Vector3(0f, High, 0f), 3, 3, RoofForm.Hip, Math.Max(1f, b.Pitch) * b.Random.Between(1f, 1.35f));
			b.Storey = floors;
			float free = floors % 2 == 1 ? 1f : -1f;
			b.Add(PieceRole.WeaponRack, top + new Vector3(free * 2.8f, 0f, free * 1.4f), free > 0f ? 270f : 90f);
		}

		private static void Stilt(StructureBuild b)
		{
			int storeys = b.Whole("Storeys");
			float high = storeys * High;
			// The deck: the hut stands on its three back rows, the front one is the porch.
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				float s = 1.5f / (float)Math.Pow(0.9, storeys - 1 - i) * 0.98f;
				for (int k = 0; k < 4; k++) b.Add(TowersPart.TimberFrame, new Vector3(0f, i * High - 0.3f, 0f), k * 90f, Facing.Any, new Vector3(s, 1f, s));
			}
			b.Storey = 0;
			Post(-2.8f, 4.8f);
			Post(0f, 4.8f);
			Post(2.8f, 4.8f);
			b.Storey = storeys;
			var deck = new Vector3(0f, high, 0f);
			b.Cells(PieceRole.Floor, -3f, -3f, 3, 4, high, Facing.Board);
			b.Goal("the porch", deck + new Vector3(0f, 0f, 4f));
			b.Goal("the hut", deck + new Vector3(0f, 0f, 0.5f));

			// The stair along its side comes out beside the porch.
			b.Storey = 0;
			b.Add(PieceRole.Floor, 4f, high, 4f, 0f, Facing.Board);
			Post(4.8f, 4.8f);
			Post(4.8f, 3.2f);
			b.Street(new Vector3(5f, 0f, storeys == 1 ? -3.5f : 5.5f));
			float x = 4f;
			if (storeys == 2)
			{
				b.Add(PieceRole.StairOpen, 6f, 0f, 3f, 0f);
				for (int i = 0; i < 2; i++) b.Add(PieceRole.Floor, 4f + 2f * i, High, -2f, 0f, Facing.Board);
				Post(6.8f, -2.8f, High);
				Post(6.8f, -1.2f, High);
				Post(4f, -2.8f, High);
				b.Add(PieceRole.StairOpen, x, High, -1f, 180f);
				b.Add(PieceRole.DeckRail, 4f, High, -2.9f, 180f);
				b.Add(PieceRole.DeckRail, 6f, High, -2.9f, 180f);
				b.Add(PieceRole.DeckRail, 6.9f, High, -2f, 90f);
				b.Add(PieceRole.StairRail, 6.95f, 0f, 3f, 0f);
			}
			else b.Add(PieceRole.StairOpen, x, 0f, -1f, 180f);
			b.Add(PieceRole.StairRail, x + 0.95f, high - High, -1f, 180f);
			b.Storey = storeys;
			b.Add(PieceRole.DeckRail, 4.9f, high, 4f, 90f);
			b.Add(PieceRole.DeckRail, 4f, high, 4.9f, 0f);
			for (int i = -1; i <= 1; i++) b.Add(PieceRole.DeckRail, i * 2f, high, 4.9f, 0f);
			b.Add(PieceRole.DeckRail, -2.9f, high, 4f, 270f);

			bool closed = b.Choice("Hut") == "Closed";
			Facing walls = b.Is("jungle", "coast", "swamp") ? Facing.Board : b.Random.Pick(Facing.Timber, Facing.Board);
			Vector3 eaves = deck;
			if (closed)
			{
				b.Room(deck, 3, 3, "oDo", "LoL", "#o#", "LoL", walls, false, false);
				b.Add(PieceRole.Bed, deck + new Vector3(-2.82f, 0f, -1.7f), 90f);
				b.Add(PieceRole.Table, deck + new Vector3(1.6f, 0f, -1.9f), 0f);
				b.Add(PieceRole.Stool, deck + new Vector3(1.5f, 0f, -0.9f), 0f);
				b.Add(PieceRole.Crate, deck + new Vector3(-2.82f, 0f, 1.9f), 90f);
				eaves.y += High;
			}
			else
			{
				for (int k = 0; k < 4; k++) b.Add(PieceRole.DeckPost, deck + StructureMath.Turn(new Vector3(2.85f, 0f, 2.85f), k * 90f), k * 90f);
				for (int side = 1; side < 4; side++)
				{
					for (int i = -1; i <= 1; i++) b.Add(PieceRole.DeckRail, deck + StructureMath.Turn(new Vector3(i * 2f, 0f, 2.9f), side * 90f), side * 90f);
				}
				b.Add(PieceRole.Brazier, deck + new Vector3(-1.6f, 0f, -1.6f));
				b.Add(PieceRole.Barrel, deck + new Vector3(2.4f, 0f, -2.3f), 200f);
				b.Add(PieceRole.Bench, deck + new Vector3(0.6f, 0f, -2.6f));
				eaves.y += 2.6f;
			}
			b.Storey = storeys + 1;
			b.Roof(eaves, 3, 3, RoofForm.Hip, Math.Max(0.9f, b.Pitch), b.Is("jungle", "coast", "swamp") ? Facing.Thatch : Facing.Any);

			void Post(float px, float pz, float top = -1f)
			{
				float to = top < 0f ? high : top;
				b.Add(PieceRole.DeckPost, px, 0f, pz, 0f, Facing.Any, new Vector3(1.1f, (to - 0.02f) / 2.62f, 0.9f));
			}
		}

		private static void TreeLookout(StructureBuild b)
		{
			int storeys = b.Whole("Storeys");
			float high = storeys * High, turn = b.Random.Range(4) * 90f;
			// Degrees to a step. The first starts between two roots.
			const float each = 10f;
			float roots = turn + 208f - high / StructureMeasures.Riser * each - 32f;
			for (int i = 0; i <= storeys; i++)
			{
				b.Storey = i;
				b.Add(i == 0 ? TowersPart.GreatTrunkFoot : TowersPart.GreatTrunk, new Vector3(0f, i * High, 0f), roots);
			}
			b.Storey = storeys + 1;
			b.Add(TowersPart.GreatTrunk, new Vector3(0f, high + High, 0f), 0f, Facing.Any, new Vector3(0.98f, 0.6f, 0.98f));
			b.Add(TowersPart.GreatCrown, new Vector3(0f, high + High * 1.55f, 0f), b.Random.Range(6) * 60f, Facing.Any, new Vector3(1.35f, 1.15f, 1.35f));

			// The steps end beside the first cell of the platform; the three before it stay open above them.
			int steps = (int)Math.Round(high / StructureMeasures.Riser);
			const float end = 208f;
			using (b.At(Vector3.zero, turn))
			{
				for (int i = 0; i < steps; i++)
				{
					float y = (i + 1) * StructureMeasures.Riser, angle = end - (steps - i - 0.5f) * each, low = Math.Max(0f, 1f - y / High);
					b.Storey = (int)((y - 0.1f) / High);
					// Wider at the foot, where the roots spread.
					float r = 1.72f + 0.9f * low * low * low;
					b.Add(TowersPart.PlankStep, StructureMath.Turn(new Vector3(0f, y, r), angle), angle - 90f, Facing.Any, new Vector3(1.1f, 1f, 1.12f));
				}
				float first = end - steps * each;
				b.Street(StructureMath.Turn(new Vector3(0f, 0f, 3.4f), first));
				b.Storey = storeys;
				var deck = new Vector3(0f, high, 0f);
				for (int i = -1; i <= 1; i++)
				{
					for (int k = -1; k <= 1; k++)
					{
						bool open = i == 0 && k == -1 || i == 1 && k < 1;
						if (i == 0 && k == 0 || open) continue;
						b.Add(PieceRole.Floor, i * 2f, high, k * 2f, 0f, Facing.Board);
					}
				}
				// Struts carry it where nobody climbs below, short ones over the stair's first steps.
				for (int k = 4; k < 9; k++) b.Add(TowersPart.Strut, StructureMath.Turn(new Vector3(0f, high - 0.3f, 1.1f), k * 45f + 22.5f), k * 45f + 22.5f, Facing.Any, new Vector3(1.3f, k > 6 ? 0.5f : 1.5f, 1.75f));
				b.Goal("the platform", deck + new Vector3(-2f, 0f, -1.6f));
				b.Goal("the far side", deck + new Vector3(0.4f, 0f, 2.2f));
				for (int i = 0; i < 3; i++)
				{
					b.Add(PieceRole.DeckRail, -2.9f, high, (i - 1) * 2f, 270f);
					b.Add(PieceRole.DeckRail, (i - 1) * 2f, high, 2.9f, 0f);
				}
				b.Add(PieceRole.DeckRail, 2.9f, high, 2f, 90f);
				b.Add(PieceRole.DeckRail, -2f, high, -2.9f, 180f);
				b.Add(PieceRole.DeckRail, 2f, high, 1.08f, 180f, Facing.Any, new Vector3(0.95f, 1f, 1f));
				if (b.Tick("Roof"))
				{
					b.Add(PieceRole.DeckPost, -2.85f, high, 2.85f, 270f);
					b.Add(PieceRole.DeckPost, 2.85f, high, 2.85f, 0f);
					b.Add(PieceRole.DeckPost, -2.85f, high, -2.85f, 180f);
					b.Storey = storeys + 1;
					b.ConeRoof(deck + new Vector3(0f, 2.55f, 0f), 4.1f, 3.1f, b.Is("elven") ? Facing.Shingle : Facing.Thatch, false);
				}
				b.Storey = storeys;
				b.Add(PieceRole.Crate, -2.7f, high, 0.2f, 90f);
				b.Add(PieceRole.WallLantern, 0f, high + 1.9f, 1.2f, 0f);
				b.Add(PieceRole.Bench, 1.6f, high, 2.6f, 180f);
			}
		}

		private static void SignalPyre(StructureBuild b)
		{
			float high = b.Whole("Height") * 1.6f;
			const float r = 4.4f;
			var top = new Vector3(0f, high, 0f);
			// The drum reaches into the ground: a storey of round wall that shows as much as it needs.
			b.RoundRing(top - new Vector3(0f, High, 0f), r, PieceRole.RoundWall);
			b.RoundRing(top - new Vector3(0f, 0.06f, 0f), r, PieceRole.RoundBand);
			b.RoundFloor(top, r, Facing.Stone);
			Vector3 edge = b.Steps(new Vector3(0f, 0f, r * 0.96f + StructureBuild.StairRun(high)), 0f, high, 2.2f);
			b.Add(PieceRole.Floor, new Vector3(0f, high, edge.z - 0.85f), 0f, Facing.Stone, new Vector3(1.1f, 1f, 0.8f));
			string fire = b.Choice("Fire");
			b.RoundRing(top, r * 0.97f, k => k == 0 ? null : b.Choice("Fire") != "Three bowls" || k % 4 != 0 ? PieceRole.RoundParapet : null);
			b.Goal("the platform", top + StructureMath.Turn(new Vector3(0f, 0f, 2.75f), 140f));
			if (fire == "Stacked logs")
			{
				b.Add(TowersPart.PyreStack, top, b.Random.Range(4) * 90f + 8f, Facing.Any, new Vector3(1.15f, 1.3f, 1.15f));
				if (b.Tick("Burning"))
				{
					b.Light(MarkKind.Fire, top + new Vector3(0f, 2.3f, 0f), 4f);
					b.Light(MarkKind.Fire, top + new Vector3(0.6f, 1.5f, 0.5f), 2.5f);
					b.Smoke(top + new Vector3(0f, 4f, 0f), 2.5f);
				}
			}
			else if (fire == "Fire bowl")
			{
				b.Pedestal(top + new Vector3(0f, 0.6f, 0f), 0f, 1.9f, 0.6f);
				b.Add(TowersPart.FireBowl, top + new Vector3(0f, 0.6f, 0f), 0f, Facing.Any, new Vector3(1.1f, 1.2f, 1.1f));
			}
			else
			{
				for (int k = 1; k <= 2; k++) b.Add(TowersPart.FireBowl, top + StructureMath.Turn(new Vector3(0f, 0f, 3.1f), k * 120f), k * 120f, Facing.Any, new Vector3(0.62f, 0.8f, 0.62f));
				b.Add(TowersPart.FireBowl, top, 0f, Facing.Any, new Vector3(0.9f, 1.4f, 0.9f));
			}
			// Dry wood waits beside the stair, and somebody's bench.
			using (b.At(new Vector3(0f, 0f, 0f), 62f))
			{
				b.Add(PieceRole.Timbers, 0f, 0f, r + 1.7f, 90f, Facing.Any, new Vector3(1.2f, 1.5f, 1f));
				b.Add(PieceRole.Barrel, 1.9f, 0f, r + 0.75f, 30f);
			}
			b.FlagAt(StructureMath.Turn(new Vector3(0f, 0f, r + 0.8f), 310f), 1.2f);
		}

		private static void WaterTower(StructureBuild b)
		{
			int storeys = b.Whole("Storeys");
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				float s = 1.28f / (float)Math.Pow(0.9, storeys - 1 - i);
				for (int k = 0; k < 4; k++)
				{
					b.Add(TowersPart.TimberFrame, new Vector3(0f, i * High, 0f), k * 90f, Facing.Any, new Vector3(s, 1f, s));
					if (i == 0) b.Add(PieceRole.FoundationPost, StructureMath.Turn(new Vector3(2f * s, 0.12f, 2f * s), k * 90f), k * 90f, Facing.Any, new Vector3(1.4f, 1f, 1.4f));
				}
			}
			b.Storey = storeys;
			float y = storeys * High;
			var deck = new Vector3(0f, y + 0.24f, 0f);
			b.Cells(PieceRole.Floor, -3f, -3f, 3, 3, deck.y, Facing.Board);
			b.Add(TowersPart.WaterTank, deck, 0f);
			for (int k = 0; k < 4; k++)
			{
				for (int i = -1; i <= 1; i++)
				{
					if (k == 0 && i == 0 || k == 3 && i == 1) continue;
					b.Add(PieceRole.DeckRail, deck + StructureMath.Turn(new Vector3(i * 2f, -0.04f, 2.93f), k * 90f), k * 90f);
				}
			}
			// A ladder leans at the open place in the railing: one line from the ground up, each length lashed to the next.
			for (int i = 0; i < storeys; i++) b.Add(PieceRole.Ladder, new Vector3(-3.1f - (storeys - 1 - i) * (High / 3.5f) * 0.7f * 0.35f, i * High, 2f), 270f, Facing.Any, new Vector3(1f, 1f, 0.35f));
			b.Storey = 0;
			for (int i = -1; i <= 1; i++) b.Add(PieceRole.Barrel, i * 0.95f, 0f, 3.7f + Math.Abs(i) * 0.25f, i * 50f);
			if (b.Chance(0.5f)) b.Add(PieceRole.Crate, 1.2f, 0f, -1f, 14f);
		}

		private static void Broch(StructureBuild b)
		{
			int storeys = b.Whole("Storeys");
			float Scale(float y) => (float)Math.Pow(0.955, y / High);
			b.Cells(PieceRole.Floor, -4f, -4f, 4, 4, 0.02f, Facing.Stone, (i, k) => (i == 0 || i == 3) && (k == 0 || k == 3));
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				float s = Scale(i * High);
				for (int k = 0; k < 24; k++) b.Add(i == 0 && k == 0 ? TowersPart.BrochDoor : TowersPart.BrochWall, new Vector3(0f, i * High, 0f), k * 15f, Facing.Any, new Vector3(s, 1f, s));
			}
			// The steps start beside the way in and climb to the head of the wall, once round for every three storeys or so.
			float high = storeys * High - 0.6f, angle = 40f;
			int steps = (int)Math.Round(high / StructureMeasures.Riser);
			for (int i = 0; i < steps; i++)
			{
				float y = (i + 1) * StructureMeasures.Riser, r = 4.75f * Scale(y) - 0.52f, each = StructureBuild.RoundStep(r);
				angle += each * 0.5f;
				b.Storey = (int)(y / High);
				b.Add(PieceRole.StepBlock, StructureMath.Turn(new Vector3(0f, y, r), angle), angle - 90f, Facing.Any, new Vector3(1.25f, 1f, 0.30f * (r + 0.6f) / r / 0.4f + 0.06f));
				angle += each * 0.5f;
			}
			b.Storey = storeys - 1;
			b.Goal("the wall head", StructureMath.Turn(new Vector3(0f, high, 4.75f * Scale(high) - 0.55f), angle - 4f));
			b.Storey = 0;
			b.Goal("the court", new Vector3(0.2f, 0.02f, 1.7f));
			if (!b.Tick("Lived in"))
			{
				b.Add(PieceRole.RubbleHeap, -1f, 0f, -1f, 30f);
				b.Add(PieceRole.Rubble, 1.6f, 0f, 0.6f, 200f);
				return;
			}
			b.Add(PieceRole.FirePit, 0f, 0.02f, 0f);
			b.Smoke(new Vector3(0f, storeys * High, 0f), 1.2f);
			foreach (float at in new[] { 200f, 235f })
			{
				b.Add(PieceRole.Bed, StructureMath.Turn(new Vector3(0f, 0.02f, 3.0f), at), at + 90f);
			}
			b.Add(PieceRole.Barrel, StructureMath.Turn(new Vector3(0f, 0.02f, 3.0f), 300f), 20f);
			b.Add(PieceRole.Barrel, StructureMath.Turn(new Vector3(0f, 0.02f, 3.0f), 315f), 70f);
			b.Add(PieceRole.Sacks, StructureMath.Turn(new Vector3(0f, 0.02f, 3.3f), 280f), 100f);
			b.Add(PieceRole.Stool, 1.4f, 0.02f, -0.4f, 100f);
			b.Add(PieceRole.Stool, -1.2f, 0.02f, 0.9f, 300f);
		}
	}
}
