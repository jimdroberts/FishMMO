using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Towers of people who study stars, books and worse, and towers from far away.</summary>
	internal static partial class TowersTypes
	{
		private static void Marvels(List<StructureType> list)
		{
			list.Add(new StructureType("tower.wizard", "Wizard's tower", "A crooked round tower: no storey stands quite over the one below, a bay hangs out here, a turret there, and the hat on top leans.", WizardTower)
				.InPlaceOf("WizardTower").Size(17f, 16f, 42f).Budget(120000, 16).Walked()
				.Whole("Floors", 3, 6, 0, "Floors under the study. 0 lets the seed choose.")
				.Number("Crookedness", 0f, 1f, -1f, "How far the storeys stray from the plumb line.")
				.Tick("Floating ring", false, "A ring of stones with runes turns about its head.")
				.Tick("Furnished", true, "Books, desks, a bed."));
			list.Add(new StructureType("tower.spire", "Mage spire", "An eight-sided spire of a mages' order. Rings of rune stones turn about it and a crystal hovers over its top.", MageSpire)
				.In("elven", "enchanted", "ice", "volcanic", "blight").Size(13f, 14f, 40f).Budget(110000, 15).Walked()
				.Whole("Floors", 3, 5, 0, "Floors under the crystal. 0 lets the seed choose.")
				.Whole("Rings", 1, 3, 0, "How many rings turn about it. 0 lets the seed choose."));
			list.Add(new StructureType("tower.library", "Library tower", "A stout round tower lined with bookcases from its door to its dome.", LibraryTower)
				.Size(15f, 16f, 32f).Budget(130000, 16).Walked()
				.Whole("Floors", 2, 5, 0, "Floors of books under the reading room. 0 lets the seed choose."));
			list.Add(new StructureType("tower.observatory", "Observatory", "A round tower whose dome turns with the sky, a great telescope looking out through its slot.", Observatory)
				.InPlaceOf("Observatory").Size(15f, 16f, 24f).Budget(110000, 16).Walked()
				.Whole("Floors", 1, 3, 0, "Floors under the dome. 0 lets the seed choose."));
			list.Add(new StructureType("tower.pagoda", "Pagoda", "A tower of timber storeys, a sweeping roof over each and a tall finial on the last.", Pagoda)
				.In("jungle", "temperate", "coast", "forest", "mountain").Size(14f, 15f, 36f).Budget(130000, 14).Walked()
				.Whole("Storeys", 3, 6, 0, "How many roofs it has. 0 lets the seed choose."));
		}

		/// <summary>The twelfth beside which the stair of a storey of <see cref="TowersMasonry.Climb"/> ends.</summary>
		private static int StairEnd(int storey) => (6 + 7 * storey) % 12;

		/// <summary>
		/// Something against a round wall, its back to it. On every storey the twelfths 6 to 8 after the stair's end lie clear of
		/// this stair and of the one below.
		/// </summary>
		private static void Against(StructureBuild b, Enum part, Vector3 floor, float r, int storey, float twelfths, float gap = 0.05f)
		{
			float at = (StairEnd(storey) + twelfths) * 30f;
			b.Add(part, floor + StructureMath.Turn(new Vector3(0f, 0f, r * 0.803f * 0.985f - gap), at), at + 180f);
		}

		private static void WizardTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			float crooked = b.Number("Crookedness"), phase = b.Random.Between(0f, 6f);
			var foot = new Vector3(0f, Plinth, 0f);
			// Every storey stands out over the one below by as much as it strays from it: no wall overhangs the stair inside.
			float jut = 0.17f * crooked;
			float Radius(int i)
			{
				float r = 3.6f;
				for (int k = floors - 1; k > i; k--) r = (r - jut) / TowersParts.Taper;
				return i < floors ? r : r * TowersParts.Taper + jut;
			}
			Vector3 Shift(int i) => i == 0 ? Vector3.zero : new Vector3((float)Math.Sin(i * 1.5 + phase), 0f, (float)Math.Cos(i * 1.9 + phase)) * (0.08f * crooked);
			float low = Radius(0), high = Radius(floors);
			b.RoundRing(foot, low, PieceRole.RoundFoot);
			b.Steps(new Vector3(0f, 0f, low * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			Leaf(b, foot, low, 0);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.WallLantern, foot + StructureMath.Turn(new Vector3(0f, 2f, low * 0.96f), k * 22f), k * 22f);
			int turn = b.Random.Range(5), bay = 1 + b.Random.Range(floors - 1), turret = floors - 1 - b.Random.Range(Math.Min(2, floors - 1));
			bool books = b.Tick("Furnished");
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, Radius, (i, floor, r) =>
			{
				if (i > 0)
				{
					// Mouldings inside and out close the joint between two storeys that do not lie quite over one another.
					b.RoundRing(floor - new Vector3(0f, 0.03f, 0f), r * 0.825f, PieceRole.RoundBand);
					b.RoundRing(floor, r * 1.02f, PieceRole.RoundBand);
				}
				b.RoundRing(floor, r, k => i == 0 && k == 0 ? TowersPart.TaperDoor : i > 0 && (k * 2 + turn + i * 3) % 5 == 0 ? TowersPart.TaperWindow : (Enum)TowersPart.TaperWall, Facing.Stone);
				if (i == bay)
				{
					float at = turn * 60f + 90f;
					b.Add(TowersPart.HangingBay, floor + StructureMath.Turn(new Vector3(0f, 0.55f, r * 0.935f), at), at, Facing.Any, new Vector3(1.15f, 1.1f, 1.1f));
				}
				if (i == turret)
				{
					float at = turn * 60f + 235f;
					Vector3 side = floor + StructureMath.Turn(new Vector3(0f, 0.7f, r * 0.97f + 0.75f), at);
					b.Add(TowersPart.Bartizan, side, at, Facing.Any, new Vector3(1.15f, 1.15f, 1.15f));
					b.Add(TowersPart.BartizanRoof, side + new Vector3(0f, 2.08f * 1.15f, 0f), at, Facing.Shingle, new Vector3(1.05f, 1.5f, 1.05f));
				}
				if (!books) return;
				if (i == 0)
				{
					Against(b, PieceRole.Barrel, floor, r, i, 6.6f, 0.35f);
					Against(b, PieceRole.Sacks, floor, r, i, 7.7f);
				}
				else if (i % 2 == 1) Against(b, PieceRole.Bookcase, floor, r, i, 7f);
				else Against(b, i % 4 == 0 ? PieceRole.Washstand : PieceRole.Chest, floor, r, i, 7f);
			}, Facing.Board, Shift);

			// The study stands out over the shaft on corbels.
			float wide = high * 1.06f;
			Vector3 study = climbed.Top;
			b.RoundFloor(study, high, Facing.Board, climbed.Open);
			b.RoundRing(study, wide * 0.995f, PieceRole.RoundMachicolation);
			b.RoundRing(study, wide, k => (k + turn) % 3 == 0 ? PieceRole.RoundWindow : PieceRole.RoundWall);
			b.RoundRing(study, wide * 1.02f, PieceRole.RoundBand);
			b.Goal("the study", study + StructureMath.Turn(new Vector3(0f, 0f, 0.27f * high), climbed.Lands));
			b.Closed(study + new Vector3(0.3f, 1.65f, 0.2f));
			if (books)
			{
				Against(b, PieceRole.Desk, study, wide, floors, 7.2f);
				Against(b, PieceRole.Bookcase, study, wide, floors, 9.6f);
				b.Add(PieceRole.Candle, study + StructureMath.Turn(new Vector3(0f, 0f, 0.3f), climbed.Lands + 180f));
			}
			b.Storey = floors + 1;
			Vector3 eaves = study + new Vector3(0f, High, 0f);
			float hat = wide * 1.2f / 3.4f;
			b.Add(TowersPart.WitchHat, eaves - new Vector3(0f, 0.1f, 0f), b.Random.Range(12) * 30f, b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle, new Vector3(hat, b.Random.Between(1.05f, 1.35f), hat));
			if (b.Tick("Floating ring"))
			{
				b.Turning(TowersPart.RuneRing, study + new Vector3(0f, 1.2f, 0f), 0f, new Vector3(0f, 1f, 0f), 9f, Facing.Any, new Vector3(wide * 1.55f / 3f, 1.1f, wide * 1.55f / 3f));
			}
		}

		private static void MageSpire(StructureBuild b)
		{
			int floors = b.Whole("Floors"), rings = b.Whole("Rings");
			const float inside = 3.15f, radius = inside * 1.22f;
			var foot = new Vector3(0f, Plinth, 0f);
			b.OctCourse(TowersPart.KeepFoot, TowersPart.KeepOctFoot, foot, inside);
			b.Steps(new Vector3(0f, 0f, inside + TowersMasonry.Foot + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			// Fins at four corners rise a storey and a half and end in lights.
			for (int k = 0; k < 4; k++)
			{
				float at = k * 90f + 45f;
				b.Add(TowersPart.Buttress, foot + StructureMath.Turn(new Vector3(0f, 0f, inside + Out - 0.03f), at), at, Facing.Any, new Vector3(0.7f, 1.55f, 1.15f));
			}
			int turn = b.Random.Range(8);
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, _ => radius, (i, floor, _) =>
			{
				if (i > 0) b.OctCourse(TowersPart.KeepBand, null, floor, inside);
				b.OctRoom(floor, inside, k => i == 0 ? k == 0 ? 'D' : '#' : (k + turn + i) % 2 == 0 ? '#' : i % 2 == 1 ? 'w' : 's');
				if (i > 0) Against(b, i % 2 == 1 ? PieceRole.Bookcase : PieceRole.Altar, floor, inside * 1.2f, i, 7f);
			}, Facing.Stone);
			Vector3 top = climbed.Top;
			b.RoundFloor(top, radius, Facing.Stone, climbed.Open);
			b.OctCourse(TowersPart.KeepCap, null, top, inside);
			b.OctCourse(TowersPart.KeepBand, null, top - new Vector3(0f, 0.2f, 0f), inside);
			b.Goal("the walk", top + StructureMath.Turn(new Vector3(0f, 0f, 2.4f), climbed.Lands + 20f), 0.7f);
			float line = inside + Out - 0.24f;
			for (int k = 0; k < 8; k++)
			{
				float at = k * 45f + 22.5f;
				b.Add(TowersPart.KeepOctFoot, top + StructureMath.Turn(new Vector3(0f, 0f, inside * 1.08239f), at), at, Facing.Any, new Vector3(1f, 0.2f, 1f));
				b.Add(PieceRole.Parapet, top + StructureMath.Turn(new Vector3(0f, 0f, line), k * 45f), k * 45f, Facing.Stone, new Vector3(line * 0.41421f, 1f, 1f));
				// Eight slender horns lean in over the top.
				Vector3 corner = top + StructureMath.Turn(new Vector3(0f, 0f, line * 1.08239f), at);
				b.Add(PieceRole.ParapetPost, corner, at, Facing.Any, new Vector3(1.5f, 1.35f, 1.5f));
				b.Add(TowersPart.BartizanRoof, corner + new Vector3(0f, 1.55f, 0f), at, Facing.Shingle, new Vector3(0.36f, 1.25f, 0.36f));
			}
			// A needle stands in the middle of the walk; the crystal hangs over its point and the rings turn about it.
			const float needle = 9.5f;
			b.Pedestal(top + new Vector3(0f, 0.7f, 0f), 22.5f, 2.1f, 0.7f);
			b.Spire(top + new Vector3(0f, 0.7f, 0f), 1.12f, needle, 8, false);
			b.Turning(TowersPart.SpireCrystal, top + new Vector3(0f, 0.7f + needle - 0.12f, 0f), 0f, new Vector3(0f, 1f, 0f), 14f, Facing.Any, new Vector3(1.4f, 1.5f, 1.4f));
			for (int i = 0; i < rings; i++)
			{
				float wide = 0.95f - i * 0.2f, y = top.y + 3.6f + i * 2.4f;
				b.Turning(TowersPart.RuneRing, new Vector3(0f, y, 0f), i * 25f, new Vector3(0f, 1f, 0f), i % 2 == 0 ? 14f : -20f, Facing.Any, new Vector3(wide, 0.8f, wide));
			}
		}

		private static void LibraryTower(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			const float r = 4.8f;
			var foot = new Vector3(0f, Plinth, 0f);
			b.RoundRing(foot, r, PieceRole.RoundFoot);
			b.Steps(new Vector3(0f, 0f, r * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 2f);
			Leaf(b, foot, r, 0);
			b.Ring(PieceRole.WallLantern, foot + new Vector3(0f, 2f, 0f), r * 0.99f, 2, -19f, 38f);
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, _ => r, (i, floor, _) =>
			{
				if (i > 0) b.RoundRing(floor, r, PieceRole.RoundBand);
				b.RoundRing(floor, r, k => i == 0 && k == 0 ? PieceRole.RoundDoor : (k + i) % 3 == 1 ? PieceRole.RoundWindow : PieceRole.RoundWall);
				Books(floor, i);
			});
			b.RoundFloor(climbed.Top, r, Facing.Board, climbed.Open);
			b.RoundRing(climbed.Top, r, PieceRole.RoundBand);
			b.RoundRing(climbed.Top, r, k => k % 2 == 0 ? PieceRole.RoundWindow : PieceRole.RoundWall);
			b.Goal("the reading room", climbed.Top + StructureMath.Turn(new Vector3(0f, 0f, 1.3f), climbed.Lands));
			b.Closed(climbed.Top + new Vector3(0.3f, 1.65f, 0.2f));
			Books(climbed.Top, floors);
			b.Storey = floors + 1;
			Vector3 eaves = climbed.Top + new Vector3(0f, High, 0f);
			b.RoundRing(eaves + new Vector3(0f, 0.18f, 0f), r * 1.01f, PieceRole.RoundFoot, Facing.Any, 0.22f);
			for (int k = 0; k < 12; k++) b.Add(TowersPart.Dome, eaves + new Vector3(0f, 0.16f, 0f), k * 30f, Facing.Any, new Vector3(r / 3f, 1.25f, r / 3f));
			b.Add(PieceRole.ConeTip, eaves + new Vector3(0f, 0.16f + 3.72f, 0f), 0f, Facing.Any, new Vector3(1.3f, 1.3f, 1.3f));

			void Books(Vector3 floor, int storey)
			{
				// Bookcases stand between the windows wherever no stair runs.
				bool last = storey == floors, below = storey > 0;
				for (int k = 1; k < 12; k++)
				{
					int twelfth = (StairEnd(storey) + k) % 12;
					bool stair = !last && k > 8, well = below && k >= 2 && k <= 5, window = last ? twelfth % 2 == 0 : (twelfth + storey) % 3 == 1, door = storey == 0 && (twelfth == 0 || twelfth == 11 || twelfth == 1);
					// Where people step off the stair from below, and where the next one starts.
					bool path = below && k == 6 || !last && k == 8;
					if (stair || well || window || door || path) continue;
					Against(b, PieceRole.Bookcase, floor, r, storey, k, 0.12f);
				}
				if (storey % 2 == 1 || last)
				{
					b.Add(PieceRole.Table, floor + new Vector3(0f, 0f, 0f), StairEnd(storey) * 30f);
				}
				else b.Add(PieceRole.Rug, floor + new Vector3(0f, 0.002f, -0.75f), 0f);
			}
		}

		private static void Observatory(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			const float r = 4.5f;
			var foot = new Vector3(0f, Plinth, 0f);
			b.RoundRing(foot, r, PieceRole.RoundFoot);
			b.Steps(new Vector3(0f, 0f, r * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 2f);
			Leaf(b, foot, r, 0);
			b.Ring(PieceRole.WallLantern, foot + new Vector3(0f, 2f, 0f), r * 0.99f, 2, -20f, 40f);
			TowersMasonry.Climbed climbed = b.Climb(foot, floors, _ => r, (i, floor, _) =>
			{
				if (i > 0) b.RoundRing(floor, r, PieceRole.RoundBand);
				b.RoundRing(floor, r, k => i == 0 && k == 0 ? PieceRole.RoundDoor : (k + i) % 3 == 1 ? PieceRole.RoundWindow : PieceRole.RoundWall);
				Against(b, i == 0 ? PieceRole.Desk : PieceRole.Bookcase, floor, r, i, 7f);
			});
			Vector3 top = climbed.Top;
			b.RoundFloor(top, r, Facing.Stone, climbed.Open);
			b.RoundRing(top, r, PieceRole.RoundMachicolation);
			b.RoundRing(top, r * 1.05f, PieceRole.RoundWall, Facing.Any, 0.44f);
			b.RoundRing(top + new Vector3(0f, 1.42f, 0f), r * 1.06f, PieceRole.RoundBand);
			b.Goal("the telescope", top + StructureMath.Turn(new Vector3(0f, 0f, 2.9f), climbed.Lands + 15f), 0.9f);
			Against(b, PieceRole.Desk, top, r, floors, 8f, 0.1f);
			b.Storey = floors + 1;
			float faces = b.Random.Range(12) * 30f;
			const float slow = 1.2f;
			for (int k = 0; k < 12; k++) b.Turning(k == 0 ? TowersPart.DomeSlit : TowersPart.Dome, top + new Vector3(0f, 1.44f, 0f), faces + k * 30f, new Vector3(0f, 1f, 0f), slow, Facing.Any, new Vector3(r * 1.03f / 3f, 1.3f, r * 1.03f / 3f));
			b.Storey = floors;
			b.Turning(TowersPart.Telescope, top, faces, new Vector3(0f, 1f, 0f), slow);
		}

		private static void Pagoda(StructureBuild b)
		{
			int storeys = b.Whole("Storeys");
			const int cells = 3;
			const float line = 3f, face = line + 0.19f;
			var foot = new Vector3(0f, Plinth, 0f);
			using (b.At(foot)) b.Foundation(cells, cells);
			b.Steps(new Vector3(0f, 0f, line + 0.24f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.8f);
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				Vector3 floor = foot + new Vector3(0f, i * High, 0f);
				bool turned = i % 2 == 1, last = i == storeys - 1;
				b.StairFloor(floor, cells, i == 0 ? 0 : turned ? 1 : 2, i == 0 ? Facing.Stone : Facing.Board);
				b.Goal(i == 0 ? "the ground floor" : $"floor {i + 1}", floor + new Vector3(turned ? 0.3f : -0.3f, 0f, turned ? -0.3f : 0.3f), 0.7f);
				string side = i % 2 == 0 ? "oTo" : "o#o";
				b.Room(floor, cells, cells, i == 0 ? "oDo" : side, turned ? "o#o" : side, side, side, Facing.Timber, false, false);
				b.Closed(floor + new Vector3(turned ? 0.3f : -0.3f, 1.65f, turned ? -0.3f : 0.3f));
				if (!last) b.DogLeg(floor, cells, turned, i > 0);

				// The roof of the storey: the last one closes over it, the others run round and carry a walk with a railing.
				float reach = 1.045f + 0.035f * (storeys - 1 - i);
				Vector3 eaves = floor + new Vector3(0f, High - 0.55f, 0f);
				for (int k = 0; k < 4; k++)
				{
					using (b.At(eaves, k * 90f))
					{
						for (int n = 0; n < 4; n++) b.Add(TowersPart.PagodaBracket, n * 2f - 3f, 0f, face);
						if (last) b.Add(TowersPart.PagodaRoof, 0f, 0.1f, 0f, 0f, Facing.Any, new Vector3(1.62f, 2f, 1.62f));
						else b.Add(TowersPart.PagodaSkirt, 0f, 0f, 0f, 0f, Facing.Any, new Vector3(reach, 0.95f, reach));
					}
				}
				if (last)
				{
					b.Storey = storeys;
					b.Cells(PieceRole.Ceiling, -line, -line, cells, cells, floor.y + High);
					b.Add(PieceRole.ConeTip, eaves + new Vector3(0f, 3.75f, 0f), 0f, Facing.Any, new Vector3(1.6f, 2.4f, 1.6f));
					break;
				}
				b.Storey = i + 1;
				for (int k = 0; k < 4; k++)
				{
					using (b.At(floor + new Vector3(0f, High + 0.02f, 0f), k * 90f))
					{
						for (int n = 0; n < 7; n++) b.Add(TowersPart.FloorPatch, n - 3f, 0f, face + 0.42f, 0f, Facing.Board, new Vector3(n == 6 ? 1.6f : 1f, 0.4f, 0.8f));
						for (int n = -1; n <= 1; n++) b.Add(PieceRole.DeckRail, n * 2.45f, 0f, face + 0.72f, 0f, Facing.Any, new Vector3(1.24f, 0.85f, 0.8f));
					}
				}
			}
			b.Storey = 0;
			b.Add(PieceRole.Altar, new Vector3(line - 0.5f, Plinth, -0.5f), 270f);
		}
	}
}
