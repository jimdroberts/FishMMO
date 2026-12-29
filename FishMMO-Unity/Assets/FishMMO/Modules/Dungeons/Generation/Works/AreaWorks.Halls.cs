using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What stands on the floors of a building in a great area: pillars in its halls with beams from one to the next, and on its
	// broad decks kiosks, tents and huts.
	public sealed partial class AreaWorks
	{
		/// <summary>Where a cap or a crown is, and how far it reaches: nothing hangs from the roof through it.</summary>
		private readonly List<Vector4> caps = new List<Vector4>();

		/// <summary>Where the pillars of a building are, for nothing else to be put there.</summary>
		private readonly List<Vector3> pillars = new List<Vector3>();

		private bool UnderCap(float x, float z)
		{
			foreach (Vector4 cap in caps)
			{
				float dx = cap.x - x, dz = cap.z - z;
				if (dx * dx + dz * dz < cap.w * cap.w)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>How many storeys are free over a floor.</summary>
		private int Over(Cell c)
		{
			int high = 1;
			while (sites.Mine(c.Up(high)) && plan[c.Up(high)].Use == CellUse.Air)
			{
				high++;
			}
			return high;
		}

		/// <summary>Where the ceiling over a floor is: under a slab when there is another floor right over it.</summary>
		private float CeilingOver(Cell c, int high) => (c.Y + high) * Storey - (sites.Mine(c.Up(high)) ? 0.8f : 0.1f);

		private void Halls(int style, bool grown, List<Vector3> busy, DungeonRandom random)
		{
			var decks = new HashSet<Cell>(sites.MadeDecks);
			if (!grown)
			{
				Pillars(style, decks, random);
				Furnish(decks, busy, random);
			}
			// Broad places under nothing: the middle of five by five floors, three by three for a hut.
			int reach = grown ? 1 : 2, most = grown ? 26 : 12;
			float apart = grown ? 17f : 27f;
			var free = new List<Cell>();
			foreach (Cell deck in sites.MadeDecks)
			{
				bool room = !plan[deck].Wet;
				for (int z = -reach; z <= reach && room; z++)
				{
					for (int x = -reach; x <= reach && room; x++)
					{
						var c = new Cell(deck.X + x, deck.Y, deck.Z + z);
						room = decks.Contains(c) && plan[c].Rise == plan[deck].Rise;
					}
				}
				if (room && Over(deck) >= (grown ? 2 : 3) && (grown || !Indoors(deck)))
				{
					free.Add(deck);
				}
			}
			random.Shuffle(free);
			var stand = new List<Vector3>();
			foreach (Cell deck in free)
			{
				Vector3 at = plan.Stand(deck);
				bool near = stand.Count >= most;
				foreach (Vector3 other in stand)
				{
					near |= Mathf.Abs(other.y - at.y) < Storey && (other - at).sqrMagnitude < apart * apart;
				}
				foreach (DungeonRoomMark mark in plan.RoomMarks)
				{
					near |= (plan.Stand(mark.Cell) - at).sqrMagnitude < 64f;
				}
				if (near)
				{
					continue;
				}
				stand.Add(at);
				busy.Add(at);
				var thing = new Thing { Kind = WorkKind.Piece, At = at, Way = Sides.Out(random.Range(0, 3)), High = 6f, Wide = 1f, Seed = random.Range(0, 99999) };
				if (grown)
				{
					thing.Piece = AreaPieces.Hut;
					thing.Way = Toward(at);
					thing.Wide = random.Range(0.86f, 1.08f);
				}
				else if (random.Chance(0.24f))
				{
					thing.Kind = WorkKind.Statues;
					// A figure looks against its way.
					thing.Way = -Toward(at);
					thing.Wide = 2.4f;
				}
				else
				{
					bool tents = Building == MonumentKind.Castle || Building == MonumentKind.Tower;
					thing.Piece = tents && random.Chance(0.6f) ? AreaPieces.Tent : AreaPieces.Kiosk;
					thing.Wide = random.Range(0.95f, 1.2f);
				}
				things.Add(thing);
			}
			if (grown)
			{
				Village(decks, free, stand, busy, random);
			}
		}

		/// <summary>Pillars where four floors meet, ten or fifteen metres apart, and a beam from each to the next and to the walls.</summary>
		private void Pillars(int style, HashSet<Cell> decks, DungeonRandom random)
		{
			// The corner of a cell towards north and east, by that cell.
			var stands = new Dictionary<Cell, int>();
			foreach (Cell deck in sites.MadeDecks)
			{
				int high = Over(deck), step = high >= 2 ? 3 : 2;
				if (Turns(deck.X, step) != 0 || Turns(deck.Z, step) != 0 || high > 9 || !Indoors(deck))
				{
					continue;
				}
				int floors = 0;
				bool stood = true;
				for (int k = 0; k < 16; k++)
				{
					var c = new Cell(deck.X + (k & 3) - 1, deck.Y, deck.Z + (k >> 2) - 1);
					bool inner = (k & 3) is 1 or 2 && k >> 2 is 1 or 2;
					bool same = decks.Contains(c) && plan[c].Rise == plan[deck].Rise && Over(c) == high;
					floors += same ? 1 : 0;
					stood &= same || !inner;
				}
				if (stood && floors >= 12)
				{
					stands[deck] = high;
				}
			}
			foreach (Cell deck in sites.MadeDecks)
			{
				if (!stands.TryGetValue(deck, out int high))
				{
					continue;
				}
				int step = high >= 2 ? 3 : 2;
				Vector3 at = plan.Stand(deck) + new Vector3(Half, 0f, Half);
				float ceiling = CeilingOver(deck, high);
				pillars.Add(at);
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.HallPillar, At = at, Way = Vector3.forward, High = ceiling - at.y, Wide = 1f, Seed = random.Range(0, 12000) * 8 + style });
				for (int side = 0; side < 4; side++)
				{
					int far = 0;
					bool next = false;
					while (far <= step && !next)
					{
						// The two cells the line runs between, from this corner on.
						Cell one = deck.Step(side, side is 0 or 1 ? far + 1 : far), other = one.Step(side is 0 or 2 ? 1 : 0);
						if (!sites.Mine(one) || !sites.Mine(other) || Over(one) != high || Over(other) != high)
						{
							break;
						}
						far++;
						next = stands.TryGetValue(deck.Step(side, far), out int same) && same == high;
					}
					if (far == 0 || next && side >= 2)
					{
						continue;
					}
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Beam, At = new Vector3(at.x, ceiling, at.z) + Sides.Out(side) * (far * Half), Way = Sides.Out(side), High = 1f, Wide = far * Size, Seed = style });
				}
			}
		}

		private static int Turns(int value, int of) => (value % of + of) % of;
	}
}
