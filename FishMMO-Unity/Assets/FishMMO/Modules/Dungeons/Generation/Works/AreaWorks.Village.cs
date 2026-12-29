using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The life between the huts of a village: lines of lanterns from roof to roof, stalls, tables and stores.
	public sealed partial class AreaWorks
	{
		private const int MostGarlands = 44, MostWares = 46;

		private void Village(HashSet<Cell> decks, List<Cell> free, List<Vector3> huts, List<Vector3> busy, DungeonRandom random)
		{
			int hung = 0;
			for (int i = 0; i < huts.Count; i++)
			{
				int own = 0;
				for (int k = i + 1; k < huts.Count && own < 3 && hung < MostGarlands; k++)
				{
					Vector3 to = huts[k] - huts[i];
					if (Mathf.Abs(to.y) > 0.5f || to.sqrMagnitude > 34f * 34f || !Spans(decks, huts[i], to))
					{
						continue;
					}
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Garland, At = huts[i] + Vector3.up * 5.1f, To = to, Way = Vector3.forward, High = 2f, Wide = 1f, Seed = random.Range(0, 99999) });
					own++;
					hung++;
				}
			}
			int count = 0;
			foreach (Cell deck in free)
			{
				if (count >= MostWares)
				{
					return;
				}
				Vector3 at = plan.Stand(deck);
				bool near = false;
				foreach (Vector3 other in busy)
				{
					near |= Mathf.Abs(other.y - at.y) < 3f && (other - at).sqrMagnitude < 68f;
				}
				foreach (DungeonRoomMark mark in plan.RoomMarks)
				{
					near |= (plan.Stand(mark.Cell) - at).sqrMagnitude < 49f;
				}
				if (near)
				{
					continue;
				}
				busy.Add(at);
				count++;
				int kind = random.Range(0, 9);
				things.Add(new Thing
				{
					Kind = WorkKind.Piece,
					Piece = kind < 4 ? AreaPieces.Stall : kind < 7 ? AreaPieces.LongTable : AreaPieces.Stores,
					At = at,
					Way = Sides.Out(random.Range(0, 3)),
					High = 3f,
					Wide = kind < 4 ? random.Range(0.9f, 1.15f) : kind < 7 ? 0.8f : 1.3f,
					Seed = random.Range(0, 99999)
				});
			}
		}

		/// <summary>Whether there is one floor all along a line, with nothing over it.</summary>
		private bool Spans(HashSet<Cell> decks, Vector3 from, Vector3 to)
		{
			int parts = Mathf.CeilToInt(to.magnitude / 2f);
			for (int k = 0; k <= parts; k++)
			{
				Vector3 at = from + to * ((float)k / parts);
				var c = new Cell(Mathf.FloorToInt(at.x / Size), Mathf.FloorToInt(from.y / Storey + 0.05f), Mathf.FloorToInt(at.z / Size));
				if (!decks.Contains(c) || Over(c) < 2)
				{
					return false;
				}
			}
			return true;
		}
	}
}
