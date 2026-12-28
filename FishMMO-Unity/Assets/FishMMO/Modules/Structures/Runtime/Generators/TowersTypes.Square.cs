using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Square and eight-sided towers of stone, and those that stand in a wall.</summary>
	internal static partial class TowersTypes
	{
		private const float Plinth = StructureMeasures.Plinth, High = StructureBuild.High, Out = TowersMasonry.Out;

		/// <summary>The height a castle's wall walk lies at, by how many storeys of wall it stands on: towers have doors there.</summary>
		internal static float WalkHeight(int storeys) => Plinth + storeys * High;

		private static void Square(List<StructureType> list)
		{
			list.Add(new StructureType("tower.square", "Square tower", "A square stone tower with rooms one above another and a fighting top.", SquareTower)
				.Size(12f, 15f, 32f).Budget(80000, 14).Walked()
				.Whole("Floors", 2, 5, 0, "Floors under the top. 0 lets the seed choose.")
				.Choice("Breadth", new[] { "Narrow", "Broad" }, -1, "4 or 6 m inside.")
				.Choice("Top", new[] { "Battlements", "Corner turrets", "Spire" }, -1, "What stands on it.")
				.Tick("Battered foot", true, "A sloping skirt of masonry against rams and miners."));
			list.Add(new StructureType("tower.octagon", "Eight-sided tower", "An eight-sided tower with dressed corners, its stair winding up along the walls.", OctagonTower)
				.Size(13f, 15f, 32f).Budget(80000, 14).Walked()
				.Whole("Floors", 1, 5, 0, "Floors under the top. 0 lets the seed choose.")
				.Number("Breadth", 3.2f, 3.7f, 0f, "From the middle to the inside of a wall.")
				.Choice("Top", new[] { "Battlements", "Spire" }, -1, "What stands on it."));
			list.Add(new StructureType("tower.wall", "Wall tower", "A square tower that stands out before a castle wall, with a door on each side to the wall walk. Its middle lies on the wall's line.", WallTower)
				.InPlaceOf("WallTower").Size(26f, 13f, 26f).Budget(80000, 14)
				.Whole("Walk", 1, 2, 1, "Storeys of wall under the walk, as the wall beside it has.")
				.Choice("Top", new[] { "Battlements", "Hipped roof" }, -1, "What stands on it.")
				.Tick("Wall stubs", false, "A few metres of wall on both sides, for a tower that stands alone."));
			list.Add(new StructureType("tower.corner", "Corner tower", "A stout round tower for the corner of two castle walls, which run from it to the left and to the back, with doors to both wall walks.", CornerTower)
				.InPlaceOf("CornerTower").Size(18f, 18f, 24f).Budget(90000, 14)
				.Whole("Walk", 1, 2, 1, "Storeys of wall under the walk, as the walls beside it have.")
				.Choice("Top", new[] { "Battlements", "Pointed roof" }, -1, "What stands on it.")
				.Tick("Wall stubs", false, "A few metres of both walls, for a tower that stands alone."));
			list.Add(new StructureType("tower.house", "Tower house", "A family's strong house: tall and plain below, with turrets growing out of its corners and stepped gables above.", TowerHouse)
				.In("mountain", "temperate", "coast", "cold").Size(15f, 14f, 30f).Budget(100000, 15).Walked()
				.Whole("Floors", 2, 4, 0, "Floors under the one below the roof. 0 lets the seed choose.")
				.Tick("Furnished", true, "Beds, tables, chests."));
			list.Add(new StructureType("tower.bell", "Bell tower", "A slender tower with an open belfry, its great bell swinging in a timber frame.", BellTower)
				.Size(11f, 14f, 38f).Budget(80000, 14).Walked()
				.Whole("Floors", 2, 5, 0, "Floors under the bell. 0 lets the seed choose.")
				.Choice("Crown", new[] { "Spire", "Low roof", "Dome" }, -1, "What covers the belfry."));
			list.Add(new StructureType("tower.clock", "Clock tower", "A town's clock tower: four gilded faces with hands that move, under a spire or an open lantern.", ClockTower)
				.In("temperate", "mountain", "coast", "mediterranean").Size(11f, 14f, 38f).Budget(80000, 14).Walked()
				.Whole("Floors", 2, 4, 0, "Floors under the clock. 0 lets the seed choose.")
				.Choice("Crown", new[] { "Spire", "Open lantern" }, -1, "What stands over the clock."));
		}

		private static void SquareTower(StructureBuild b)
		{
			int floors = b.Whole("Floors"), cells = b.Choice("Breadth") == "Narrow" ? 2 : 3;
			Vector3 top = b.SquareShaft(cells, floors, true);
			float line = cells * TowersMasonry.Cell * 0.5f;
			if (b.Tick("Battered foot"))
			{
				b.Storey = 0;
				b.Course(TowersPart.KeepBatter, TowersPart.KeepBatterCorner, new Vector3(0f, Plinth, 0f), cells, cells, (side, i) => side == 0);
			}
			b.Storey = floors;
			string crown = b.Choice("Top");
			bool corbels = crown != "Corner turrets" && b.Chance(0.75f);
			b.Battlements(top, cells, cells, corbels);
			float edge = line + TowersMasonry.Reach(corbels);
			if (crown == "Spire")
			{
				RoofOnPosts(b, top, edge);
				return;
			}
			if (crown == "Corner turrets") Turrets(b, top, line);
			// The corner the stair leaves free holds the fire and the flag.
			float free = floors % 2 == 1 ? 1f : -1f;
			b.Add(PieceRole.Brazier, top + new Vector3(free * 0.42f, 0f, free * 0.42f));
			b.FlagAt(top + new Vector3(free * (edge - 0.62f), 0f, free * (edge - 0.62f)));
		}

		/// <summary>A small roofed turret on every corner.</summary>
		private static void Turrets(StructureBuild b, Vector3 at, float line, Func<int, bool> skip = null)
		{
			Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			for (int k = 0; k < 4; k++)
			{
				if (skip != null && skip(k)) continue;
				Vector3 corner = at + StructureMath.Turn(new Vector3(line + Out - 0.1f, 0f, line + Out - 0.1f), k * 90f);
				b.Add(TowersPart.Bartizan, corner, k * 90f + 45f);
				b.Add(TowersPart.BartizanRoof, corner + new Vector3(0f, 2.08f, 0f), k * 90f, cover);
			}
		}

		/// <summary>A spire over an open platform, on posts that stand behind the battlements.</summary>
		private static void RoofOnPosts(StructureBuild b, Vector3 top, float edge)
		{
			const float eaves = 2.75f;
			float post = edge - 0.32f;
			var tall = new Vector3(1f, eaves / 2.6f, 1f);
			for (int k = 0; k < 4; k++)
			{
				b.Add(PieceRole.DeckPost, top + StructureMath.Turn(new Vector3(post, 0f, post), k * 90f), k * 90f, Facing.Any, tall);
				b.Add(PieceRole.DeckPost, top + StructureMath.Turn(new Vector3(0f, 0f, post), k * 90f), k * 90f, Facing.Any, tall);
			}
			b.Storey++;
			float reach = edge + 0.55f;
			b.Spire(top + new Vector3(0f, eaves, 0f), reach, reach * (1.15f + 0.75f * b.Pitch), 4);
		}

		private static void OctagonTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			float inside = b.Number("Breadth"), radius = inside * 1.21f;
			var foot = new Vector3(0f, Plinth, 0f);
			b.OctCourse(TowersPart.KeepFoot, TowersPart.KeepOctFoot, foot, inside);
			b.Steps(new Vector3(0f, 0f, inside + TowersMasonry.Foot + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, k * 1.12f, Plinth + 1.75f, inside + Out + 0.02f);
			int turn = b.Random.Range(8);
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, _ => radius, (i, floor, _) =>
			{
				if (i > 0) b.OctCourse(TowersPart.KeepBand, null, floor, inside);
				b.OctRoom(floor, inside, k => i == 0 ? k == 0 ? 'D' : '#' : (k + turn + i) % 2 == 0 ? '#' : i == floors - 1 && (k + turn) % 4 == 1 ? 'w' : 's');
			});
			b.RoundFloor(climbed.Top, radius, Facing.Stone, climbed.Open);
			b.Goal("the top", climbed.Top + StructureMath.Turn(new Vector3(0f, 0f, 0.27f * radius), climbed.Lands));
			b.OctTop(climbed.Top, inside);
			if (b.Choice("Top") == "Spire")
			{
				const float eaves = 2.75f;
				float edge = inside + TowersMasonry.Reach(false);
				for (int k = 0; k < 8; k++) b.Add(PieceRole.DeckPost, climbed.Top + StructureMath.Turn(new Vector3(0f, 0f, edge * 1.08f - 0.45f), k * 45f + 22.5f), k * 45f + 22.5f, Facing.Any, new Vector3(1f, eaves / 2.6f, 1f));
				b.Storey++;
				b.Spire(climbed.Top + new Vector3(0f, eaves, 0f), edge + 0.5f, (edge + 0.5f) * (1.2f + 0.8f * b.Pitch), 8);
				return;
			}
			float away = climbed.Last * 30f + 150f;
			b.Add(PieceRole.Brazier, climbed.Top + StructureMath.Turn(new Vector3(0f, 0f, 0.7f), away));
			b.FlagAt(climbed.Top + StructureMath.Turn(new Vector3(0f, 0f, inside - 0.05f), away));
		}

		/// <summary>Six metres of castle wall from the point towards the yaw's right, for towers shown alone.</summary>
		private static void Stub(StructureBuild b, Vector3 from, float yaw, int walk, string goal)
		{
			using (b.At(from, yaw))
			{
				b.Nest("wall.curtain", new Vector3(3f, 0f, 0f), 0f, 1f, s => s.With("Length", 6f).With("Walk", walk).With("Stairs", 0f).With("Ends", 0f), false);
				b.Goal(goal, new Vector3(3f, WalkHeight(walk), -0.3f));
			}
		}

		private static void WallTower(StructureBuild b)
		{
			int walk = b.Whole("Walk");
			const int cells = 3;
			const float line = 3f, middle = 2f;
			b.Street(new Vector3(0f, 0f, -5f));
			using (b.At(0f, 0f, middle))
			{
				var foot = new Vector3(0f, Plinth, 0f);
				b.FootOf(foot, cells, cells);
				b.Course(TowersPart.KeepBatter, TowersPart.KeepBatterCorner, foot, cells, cells, (side, i) => side == 2 || side == 1 && i == 2 || side == 3 && i == 0);
				b.Steps(new Vector3(0f, 0f, -line - TowersMasonry.Foot - StructureBuild.StairRun(Plinth)), 180f, Plinth, 1.8f);
				for (int i = 0; i <= walk; i++)
				{
					b.Storey = i;
					var floor = foot + new Vector3(0f, i * High, 0f);
					bool way = i == walk;
					b.StairFloor(floor, cells, i == 0 ? 0 : 2, i == 0 ? Facing.Stone : Facing.Board, true);
					if (i > 0) b.BandOf(floor, cells, cells);
					// On the walk's height a door each side, in the wall's line; below, slits to shoot along the foot of the wall.
					string right = way ? "s#D" : i == 0 ? "###" : "#s#", left = way ? "D#s" : i == 0 ? "###" : "#s#";
					b.ThickRoom(floor, cells, cells, i == 0 ? "###" : "s#s", right, i == 0 ? "#D#" : "###", left);
					b.Goal(way ? "the guard room" : $"floor {i + 1}", floor + new Vector3(-0.3f, 0f, -0.3f), 0.8f);
					if (!way) b.Closed(floor + new Vector3(-0.2f, 1.65f, 0.1f));
					// The stairs climb along the outer walls, all in one well, and leave the doors free.
					b.DogLeg(floor, cells, true, i > 0);
				}
				b.Storey = 0;
				b.Add(PieceRole.Barrel, -line + 0.62f, Plinth, 1.5f, 200f);
				b.Add(PieceRole.Crate, -line + 0.18f, Plinth, -0.2f, 90f);
				b.Add(PieceRole.Sacks, -line + 0.18f, Plinth, 0.75f, 90f);
				b.Storey = walk;
				b.Add(PieceRole.Bench, 0f, foot.y + walk * High, -line + 0.16f);

				b.Storey = walk + 1;
				Vector3 top = foot + new Vector3(0f, (walk + 1) * High, 0f);
				b.StairFloor(top, cells, 2, Facing.Stone);
				b.Goal("the top", TowersMasonry.Lands(top - new Vector3(0f, High, 0f), cells, true));
				b.Battlements(top, cells, cells, true);
				float edge = line + TowersMasonry.Reach(true);
				if (b.Choice("Top") == "Hipped roof") RoofOnPosts(b, top, edge);
				else
				{
					b.FlagAt(top + new Vector3(-edge + 0.62f, 0f, -edge + 0.62f));
					b.Add(PieceRole.Brazier, top + new Vector3(-0.42f, 0f, -0.42f));
				}
			}
			b.Storey = 0;
			if (!b.Tick("Wall stubs")) return;
			Stub(b, new Vector3(line + Out - 0.05f, 0f, 0f), 0f, walk, "the walk to the right");
			Stub(b, new Vector3(-line - Out + 0.05f - 6f, 0f, 0f), 0f, walk, "the walk to the left");
		}

		private static void CornerTower(StructureBuild b)
		{
			int walk = b.Whole("Walk");
			const float r = 4.5f;
			var foot = new Vector3(0f, Plinth, 0f);
			b.Street(new Vector3(-5.5f, 0f, -5.5f));
			b.RoundRing(foot, r, PieceRole.RoundFoot);
			// The door looks into the corner of the yard, between the two walls.
			using (b.At(Vector3.zero, 210f)) b.Steps(new Vector3(0f, 0f, r * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			Func<int, bool> open = null;
			int turned = b.Random.Range(2);
			// Each stair lands well before the next one's foot, and none comes up before a door to the walks.
			int[] lasts = walk == 1 ? new[] { 5, 1 } : new[] { 0, 5, 1 };
			for (int i = 0; i <= walk; i++)
			{
				b.Storey = i;
				Vector3 floor = foot + new Vector3(0f, i * High, 0f);
				b.RoundFloor(floor, r, i == 0 ? Facing.Stone : Facing.Board, open);
				bool way = i == walk;
				int storey = i;
				b.RoundRing(floor, r, k =>
				{
					if (storey == 0) return k == 7 ? PieceRole.RoundDoor : PieceRole.RoundWall;
					if (way && (k == 6 || k == 9)) return PieceRole.RoundDoor;
					return k <= 4 && (k + turned) % 2 == 0 || k == 11 ? PieceRole.RoundSlit : PieceRole.RoundWall;
				});
				if (i == 0) Leaf(b, floor, r, 7);
				if (way)
				{
					Leaf(b, floor, r, 6);
					Leaf(b, floor, r, 9);
				}
				if (i > 0) b.RoundRing(floor, r, PieceRole.RoundBand);
				b.Goal(way ? "the guard room" : $"floor {i + 1}", floor + StructureMath.Turn(new Vector3(0f, 0f, 1.2f), 225f));
				// The last one looks up its stair into the sky.
				if (i < walk) b.Closed(floor + new Vector3(-0.4f, 1.65f, -0.3f));
				open = b.RoundStair(floor, r, lasts[i]);
			}
			b.Storey = 0;
			float store = walk == 1 ? 300f : 118f;
			b.Add(PieceRole.Barrel, StructureMath.Turn(new Vector3(0f, Plinth, 3.6f), store), store + 180f);
			b.Add(PieceRole.Barrel, StructureMath.Turn(new Vector3(0f, Plinth, 3.6f), store + 12f), store + 192f);
			b.Add(PieceRole.WeaponRack, StructureMath.Turn(new Vector3(0f, Plinth, 3.6f), store + 40f), store + 220f);
			b.Storey = walk + 1;
			Vector3 top = foot + new Vector3(0f, (walk + 1) * High, 0f);
			b.RoundFloor(top, r, Facing.Stone, open);
			b.Goal("the top", top + StructureMath.Turn(new Vector3(0f, 0f, 1.2f), lasts[walk] * 30f + 60f));
			b.RoundRing(top, r, PieceRole.RoundMachicolation);
			b.RoundRing(top, r, PieceRole.RoundParapet);
			if (b.Choice("Top") == "Pointed roof") RoundRoof(b, top, r);
			else
			{
				b.Add(PieceRole.Brazier, top + StructureMath.Turn(new Vector3(0f, 0f, 0.9f), 150f));
				b.FlagAt(top + StructureMath.Turn(new Vector3(0f, 0f, r * 0.84f), 150f));
			}
			b.Storey = 0;
			if (!b.Tick("Wall stubs")) return;
			Stub(b, new Vector3(-4.25f - 6f, 0f, 0f), 0f, walk, "the walk to the left");
			Stub(b, new Vector3(0f, 0f, -4.25f), 90f, walk, "the walk to the back");
		}

		/// <summary>The leaf of a door in a round wall's twelfth.</summary>
		private static void Leaf(StructureBuild b, Vector3 floor, float r, int twelfth)
		{
			float s = r / BuiltinPieces.RoundOuter;
			using (b.At(floor, twelfth * 30f)) b.Door(PieceRole.DoorLeaf, new Vector3(-StructureMeasures.DoorWidth * 0.5f * s, 0f, r - 0.25f), 0f, 100f, new Vector3(s, 1f, 1f));
		}

		/// <summary>A pointed roof on posts over a round platform.</summary>
		private static void RoundRoof(StructureBuild b, Vector3 platform, float r)
		{
			for (int k = 0; k < 6; k++) b.Add(PieceRole.DeckPost, platform + StructureMath.Turn(new Vector3(0f, 0f, r * 0.94f), 15f + k * 60f), 15f + k * 60f);
			b.Storey++;
			b.ConeRoof(platform + new Vector3(0f, 2.4f, 0f), r * 1.2f, r * (0.9f + 0.6f * b.Pitch));
		}

		private static void TowerHouse(StructureBuild b)
		{
			int floors = b.Whole("Floors") + 1;
			const int wide = 4, deep = 3;
			var foot = new Vector3(0f, Plinth, 0f);
			int garderobe = 1 + b.Random.Range(floors - 1);
			Vector3 eaves = b.Stack(foot, wide, deep, floors, (i, side) =>
			{
				if (i == 0) return side == 0 ? "##D#" : side == 1 ? "#s#" : side == 2 ? "####" : "###";
				bool great = i > 1 || floors < 3;
				switch (side)
				{
					case 0: return great ? i % 2 == 0 ? "#w#w" : "sw#w" : "#s#s";
					case 1: return great ? i % 2 == 0 ? "#w#" : "w#w" : "#s#";
					case 2: return i % 2 == 0 ? "w#s#" : "#s##";
					default: return i % 2 == 0 ? "##s" : "s#w";
				}
			}, false);
			b.Steps(new Vector3(1f, 0f, deep + TowersMasonry.Foot + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, 1f + k * 1.15f, Plinth + 1.75f, deep + Out + 0.02f);
			for (int i = 0; i < floors; i++)
			{
				b.Storey = i;
				Vector3 floor = foot + new Vector3(0f, i * High, 0f);
				b.Goal(i == 0 ? "the storeroom" : i == 1 ? "the hall" : i == floors - 1 ? "the bedroom" : $"floor {i + 1}", floor + new Vector3(0.6f, 0f, 0.1f));
				b.Closed(floor + new Vector3(0.6f, 1.65f, 0.1f));
				if (b.Tick("Furnished")) StrongRoom(b, floor, i == 0 ? 0 : i == 1 ? 1 : i == floors - 1 ? 3 : 2);
			}
			b.Storey = garderobe;
			using (b.At(foot + new Vector3(-2f, garderobe * High, -deep), 180f)) b.Add(TowersPart.HangingBay, 0f, 0f, Out - 0.02f);

			b.Storey = floors - 1;
			int bare = b.Random.Range(6);
			Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			for (int k = 0; k < 4; k++)
			{
				if (k == bare) continue;
				var corner = new Vector3(k < 2 ? wide + Out - 0.1f : -wide - Out + 0.1f, eaves.y - 1.95f, k == 0 || k == 3 ? deep + Out - 0.1f : -deep - Out + 0.1f);
				b.Add(TowersPart.Bartizan, corner, k * 90f + 45f);
				b.Add(TowersPart.BartizanRoof, corner + new Vector3(0f, 2.08f, 0f), k * 90f, cover);
			}
			// The gables climb past the roof in steps, so somebody can get at the chimneys.
			b.Storey = floors;
			b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, eaves + new Vector3(0f, 0.02f, 0f), wide, deep);
			float pitch = Math.Max(1f, b.Pitch);
			b.Roof(eaves, wide + 1, deep + 1, RoofForm.Gable, pitch, cover, true, Facing.Stone);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < 8; i++)
				{
					float z = 3.75f - i * 0.5f;
					for (int k = -1; k <= 1; k += 2) b.Add(TowersPart.CrowStep, eaves + new Vector3(side * 5.12f, (4f - z) * pitch + 0.05f, k * z), 90f);
				}
				Vector3 stack = eaves + new Vector3(side * 4.75f, 4f * pitch - 0.4f, 0f);
				b.Add(PieceRole.ChimneyShaft, stack, side * 90f, Facing.Any, new Vector3(1.1f, 1.8f, 1f));
				b.Add(PieceRole.ChimneyTop, stack + new Vector3(0f, 1.8f, 0f), side * 90f, Facing.Any, new Vector3(1.1f, 1f, 1f));
			}
			b.Smoke(eaves + new Vector3(4.75f, 4f * pitch + 2.2f, 0f));
		}

		/// <summary>What stands in a room of a <see cref="TowersMasonry.Stack"/> 4 cells wide and 3 deep.</summary>
		/// <param name="use">0 stores, 1 a hall, 2 a study, 3 a bedroom.</param>
		private static void StrongRoom(StructureBuild b, Vector3 floor, int use)
		{
			const float right = 4f - 0.16f, front = 3f - 0.16f;
			using (b.At(floor))
			{
				switch (use)
				{
					case 0:
						b.Add(PieceRole.Barrel, right - 0.4f, 0f, 2.3f, 270f);
						b.Add(PieceRole.Barrel, right - 0.4f, 0f, 1.5f, 250f);
						b.Add(PieceRole.Barrel, right - 0.4f, 0f, 0.7f, 290f);
						b.Add(PieceRole.Crate, right, 0f, -1.1f, 270f);
						b.Add(PieceRole.Sacks, right, 0f, -2.2f, 270f);
						b.Add(PieceRole.WeaponRack, -0.9f, 0f, front, 180f);
						break;
					case 1:
						b.Add(PieceRole.Hearth, right, 0f, 0f, 270f);
						b.Add(PieceRole.Table, 1.2f, 0f, 1.75f, 180f);
						b.Add(PieceRole.Bench, 1.2f, 0f, 2.62f, 180f);
						b.Add(PieceRole.Candle, -0.55f, 0f, 2.6f);
						b.Add(PieceRole.Chest, right, 0f, -2.1f, 270f);
						break;
					case 2:
						b.Add(PieceRole.Bookcase, right, 0f, 0f, 270f);
						b.Add(PieceRole.Desk, 1f, 0f, front, 180f);
						b.Add(PieceRole.Chest, right, 0f, -2.1f, 270f);
						break;
					default:
						b.Add(PieceRole.DoubleBed, right, 0f, 0f, 270f);
						b.Add(PieceRole.Chest, right, 0f, -2.2f, 270f);
						b.Add(PieceRole.Wardrobe, 0f, 0f, front, 180f);
						break;
				}
			}
		}

		private static void BellTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			const int cells = 3;
			const float line = 3f, edge = line + Out + 0.5f;
			Vector3 top = b.SquareShaft(cells, floors, true);
			b.Storey = floors;
			b.BandOf(top, cells, cells);
			b.ThickRoom(top, cells, cells, "bbb", "bbb", "bbb", "bbb");
			b.Add(TowersPart.BellFrame, top, 0f, Facing.Any, new Vector3(1.05f, 1.15f, 0.9f));
			b.Swaying(TowersPart.GreatBell, top + new Vector3(0f, 2.3f, 0f), 0f, 14f, new Vector3(1f, 0f, 0f), 0.45f);
			b.Storey = floors + 1;
			Vector3 eaves = top + new Vector3(0f, High, 0f);
			b.Course(TowersPart.KeepCorbels, TowersPart.KeepCorbelsCorner, eaves, cells, cells);
			b.Cells(PieceRole.Ceiling, -line, -line, cells, cells, eaves.y - 0.02f);
			switch (b.Choice("Crown"))
			{
				case "Spire":
					b.Spire(eaves, edge + 0.25f, 9f + 2.5f * b.Pitch, 4);
					break;
				case "Low roof":
					b.Spire(eaves, edge + 0.35f, edge * 0.62f, 4, false);
					b.Add(PieceRole.ConeTip, eaves + new Vector3(0f, edge * 0.62f, 0f));
					break;
				default:
					// A drum with a dome stands back from the edge; pinnacles hold the corners down.
					b.RoundRing(eaves, 3.6f, k => k % 3 == 0 ? PieceRole.RoundSlit : PieceRole.RoundWall, Facing.Any, 0.55f);
					b.RoundRing(eaves + new Vector3(0f, 1.76f, 0f), 3.6f, PieceRole.RoundBand);
					for (int k = 0; k < 12; k++) b.Add(TowersPart.Dome, eaves + new Vector3(0f, 1.8f, 0f), k * 30f, Facing.Any, new Vector3(1.2f, 1.15f, 1.2f));
					b.Add(PieceRole.ConeTip, eaves + new Vector3(0f, 5.3f, 0f));
					for (int k = 0; k < 4; k++)
					{
						Vector3 corner = eaves + StructureMath.Turn(new Vector3(edge - 0.34f, 0f, edge - 0.34f), k * 90f);
						b.Add(PieceRole.ParapetPost, corner, 0f, Facing.Any, new Vector3(1.4f, 1.3f, 1.4f));
						b.Add(TowersPart.BartizanRoof, corner + new Vector3(0f, 1.42f, 0f), k * 90f, Facing.Shingle, new Vector3(0.34f, 0.62f, 0.34f));
					}
					break;
			}
		}

		private static void ClockTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			const int cells = 2;
			const float line = 2f, edge = line + Out + 0.5f;
			Vector3 top = b.SquareShaft(cells, floors, true);
			b.Storey = floors;
			b.BandOf(top, cells, cells);
			b.ThickRoom(top, cells, cells);
			b.Closed(top + new Vector3(0.2f, 1.65f, 0.1f));
			for (int k = 0; k < 4; k++)
			{
				using (b.At(top + new Vector3(0f, 1.62f, 0f), k * 90f))
				{
					b.Add(TowersPart.ClockFace, 0f, 0f, line + Out - 0.02f);
					// Both go as real hands do: once round in an hour, once in twelve.
					b.Turning(TowersPart.ClockHand, new Vector3(0f, 0f, line + Out + 0.12f), 0f, new Vector3(0f, 0f, 1f), 0.1f);
					b.Turning(TowersPart.ClockHand, new Vector3(0f, 0f, line + Out + 0.145f), 0f, new Vector3(0f, 0f, 1f), 0.1f / 12f, Facing.Any, new Vector3(1.35f, 0.64f, 1f));
				}
			}
			b.Storey = floors + 1;
			Vector3 eaves = top + new Vector3(0f, High, 0f);
			b.Course(TowersPart.KeepCorbels, TowersPart.KeepCorbelsCorner, eaves, cells, cells);
			b.Cells(PieceRole.Ceiling, -line, -line, cells, cells, eaves.y - 0.02f);
			if (b.Choice("Crown") == "Spire")
			{
				b.Spire(eaves, edge + 0.25f, 7.5f + 2.5f * b.Pitch, 4);
				Turrets(b, eaves, line - 0.05f);
				return;
			}
			// An open lantern of posts with a bell for the hours, under a small steep roof.
			b.Spire(eaves, edge + 0.25f, 5.6f, 4, false);
			Vector3 lantern = eaves + new Vector3(0f, 3.1f, 0f);
			b.Add(PieceRole.LandingSolid, lantern, 0f, Facing.Any, new Vector3(1.5f, 0.5f, 1.5f));
			for (int k = 0; k < 4; k++) b.Add(PieceRole.DeckPost, lantern + StructureMath.Turn(new Vector3(1.3f, 0f, 1.3f), k * 90f), k * 90f, Facing.Any, new Vector3(1.2f, 0.95f, 1.2f));
			b.Swaying(TowersPart.GreatBell, lantern + new Vector3(0f, 2.3f, 0f), 0f, 5f, new Vector3(1f, 0f, 0f), 0.4f, Facing.Any, new Vector3(1.6f, 1f, 1f));
			b.Spire(lantern + new Vector3(0f, 2.48f, 0f), 1.8f, 4.2f, 4);
		}
	}
}
