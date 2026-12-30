using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What moves by itself in a great area.</summary>
	[Flags]
	public enum MoverKinds : byte
	{
		None = 0,
		/// <summary>A platform that goes to and fro between two walks at one height.</summary>
		Ferry = 1,
		/// <summary>One that goes up and down between a walk and one high over it.</summary>
		Riser = 2,
		/// <summary>A row of stones that sink and come up again, one after another.</summary>
		Stones = 4,
		/// <summary>A bridge in pieces that fall away and are drawn up again.</summary>
		Slabs = 8,
		/// <summary>A wind that carries one up, from a walk to one high over it.</summary>
		Draft = 16,
	}

	/// <summary>
	/// Something that moves by itself from one walk of a great area to another. A second way and never the only one: every floor
	/// can be come to without it.
	/// </summary>
	public struct DungeonMover
	{
		public int Space;
		/// <summary>One of <see cref="MoverKinds"/>.</summary>
		public MoverKinds Kind;
		/// <summary>The floor one steps off, and the side of it the way begins on.</summary>
		public Cell From;
		public int Side;
		/// <summary>How many cells of air lie between it and the other floor; 1 for one that rises.</summary>
		public int Length;
		/// <summary>For one that rises: how many quarters of a storey, and the side one steps off to at the top.</summary>
		public int High, Off;

		/// <summary>The cells of air it moves in, at the height of its lower end.</summary>
		public readonly Cell Over(int index) => From.Step(Side, index + 1);
	}

	/// <summary>One platform of a mover: where it stands at its near end, and how it goes from there.</summary>
	public struct MoverDeck
	{
		/// <summary>The middle of its top at the near end, in the plan's space, and the way to the far end.</summary>
		public Vector3 Rest, Way;
		/// <summary>Half its length along the way it was laid and half its breadth.</summary>
		public float Along, Across;
		public float Speed, Ramp, Wait, Phase;
		public int Seed;
	}

	/// <summary>
	/// What there is to know of <see cref="DungeonMover"/>s. They go by the server's clock, like the lifts
	/// (<see cref="DungeonLifts"/>): the same place on every peer, and nothing to send.
	/// </summary>
	public static class DungeonMovers
	{
		/// <summary>The most cells one of them spans, the most quarters one rises, and the least.</summary>
		public const int MostCells = 6, MostHigh = 60, LeastHigh = 10;
		/// <summary>Metres between a platform and the walk it comes to, and how far it stands out over that.</summary>
		private const float Gap = 0.06f, Proud = 0.03f;
		/// <summary>Metres: how thick a platform is where one stands on its rim.</summary>
		public const float Thick = 0.5f;
		/// <summary>Metres that a stone or a piece of a bridge sinks.</summary>
		public const float Sinks = 7f;
		private const float Size = DungeonPlan.CellSize;

		/// <summary>Whether a kind goes up from one walk to another, and not across.</summary>
		public static bool Rises(MoverKinds kind) => kind == MoverKinds.Riser || kind == MoverKinds.Draft;

		/// <summary>Metres: how far under the lower walk a wind begins, how high over the upper one it holds one's feet, and how far it reaches from its middle.</summary>
		public const float DraftUnder = 7f, DraftOver = 1.3f, DraftReach = 2.8f;

		/// <summary>The middle of a wind at its foot, in the plan's space, and how high it carries.</summary>
		public static Vector3 Wind(DungeonPlan plan, in DungeonMover mover, out float high)
		{
			high = DraftUnder + mover.High * DungeonPlan.Quarter + DraftOver;
			return plan.Stand(mover.From) + Sides.Out(mover.Side) * Size + Vector3.down * DraftUnder;
		}

		/// <summary>Which storeys of a column it passes through, from its lower end's: what else is put there would be in its way.</summary>
		public static (int low, int high) Reach(in DungeonMover mover) => mover.Kind switch
		{
			MoverKinds.Ferry => (-1, 1),
			MoverKinds.Riser => (-1, ((mover.High + 3) >> 2) + 1),
			MoverKinds.Draft => (-2, ((mover.High + 3) >> 2) + 1),
			_ => (-2, 1),
		};

		/// <summary>
		/// Metres of the plan's height that one's foot stands at, where what moves stands on the bottom of its area: it rises out
		/// of fire or water. The lowest number there is for one that hangs in the air.
		/// </summary>
		public static float Foot(DungeonPlan plan, in DungeonMover mover)
		{
			AreaDesign design = mover.Space >= 0 && mover.Space < plan.Spaces.Count ? AreaDesign.OfPreset(plan.Spaces[mover.Space].Preset) : null;
			if (design == null || design.Below == AreaBelow.Abyss || mover.Kind == MoverKinds.Draft || mover.Kind == MoverKinds.Ferry || mover.Kind == MoverKinds.Slabs)
			{
				return float.MinValue;
			}
			int lowest = int.MaxValue;
			for (int i = 0; i < mover.Length; i++)
			{
				Cell c = mover.Over(i);
				while (plan[c].Use == CellUse.Air && plan[c].Space == mover.Space)
				{
					c = c.Up(-1);
				}
				if (plan[c].Use != CellUse.Empty)
				{
					// Somebody walks there.
					return float.MinValue;
				}
				lowest = Math.Min(lowest, c.Y + 1);
			}
			// Down into the bottom a little, however uneven that is. Too tall a one is no pillar any more.
			return mover.From.Y - lowest > 12 ? float.MinValue : lowest * DungeonPlan.StoreyHeight - 1.5f;
		}

		/// <summary>The cells of air one of a plan passes through or stands in, for whatever else would like to be there.</summary>
		public static void Fill(DungeonPlan plan, in DungeonMover mover, HashSet<Cell> into)
		{
			(int low, int high) = Reach(mover);
			bool foot = Foot(plan, mover) > float.MinValue;
			for (int i = 0; i < mover.Length; i++)
			{
				Cell over = mover.Over(i);
				for (int k = low; k <= high; k++)
				{
					into.Add(over.Up(k));
				}
				for (Cell c = over.Up(low - 1); foot && c.Y >= 0 && plan[c].Use == CellUse.Air && plan[c].Space == mover.Space; c = c.Up(-1))
				{
					into.Add(c);
				}
			}
		}

		/// <summary>The platforms of one.</summary>
		public static List<MoverDeck> Decks(DungeonPlan plan, in DungeonMover mover)
		{
			var decks = new List<MoverDeck>();
			Vector3 out_ = Sides.Out(mover.Side), from = plan.Stand(mover.From) + Vector3.up * Proud;
			int seed = (mover.From.X * 73856093 ^ mover.From.Z * 19349663 ^ mover.From.Y * 83492791 ^ mover.Side) & 0xFFFFF;
			float phase = (seed & 15) / 16f;
			switch (mover.Kind)
			{
				case MoverKinds.Ferry:
				{
					const float half = 1.9f;
					decks.Add(new MoverDeck
					{
						Rest = from + out_ * (Size * 0.5f + Gap + half), Way = out_ * (mover.Length * Size - 2f * (Gap + half)), Along = half, Across = half,
						Speed = 2.6f, Ramp = 1f, Wait = 4f, Phase = phase, Seed = seed,
					});
					break;
				}
				case MoverKinds.Draft:
					break;
				case MoverKinds.Riser:
				{
					// As wide as the cell it is in: it comes to whichever side one steps off on.
					const float half = Size * 0.5f - Gap;
					decks.Add(new MoverDeck
					{
						Rest = from + out_ * Size, Way = Vector3.up * (mover.High * DungeonPlan.Quarter), Along = half, Across = half,
						Speed = 3f, Ramp = 1f, Wait = 4.5f, Phase = phase, Seed = seed,
					});
					break;
				}
				default:
				{
					bool slabs = mover.Kind == MoverKinds.Slabs;
					for (int i = 0; i < mover.Length; i++)
					{
						// Each a little after the last: two beside each other are up together for a while, whichever way one goes.
						decks.Add(new MoverDeck
						{
							Rest = from + out_ * (Size * (i + 1)), Way = Vector3.down * Sinks, Along = slabs ? Size * 0.5f - Gap : 1.75f, Across = slabs ? 1.6f : 1.75f,
							Speed = 3.4f, Ramp = 0.7f, Wait = 5.5f, Phase = phase + 1f - i / 9f, Seed = seed + i * 7,
						});
					}
					break;
				}
			}
			for (int i = 0; i < decks.Count; i++)
			{
				MoverDeck deck = decks[i];
				deck.Phase -= Mathf.Floor(deck.Phase);
				decks[i] = deck;
			}
			return decks;
		}

		/// <summary>The floor at its other end.</summary>
		public static Cell End(DungeonPlan plan, in DungeonMover mover)
		{
			Cell last = mover.Over(mover.Length - 1);
			return Rises(mover.Kind) ? last.Up(((mover.From.Y * 4 + plan[mover.From].Rise + mover.High) >> 2) - mover.From.Y).Step(mover.Off) : last.Step(mover.Side);
		}

		/// <summary>Whether a mover still has floors at both its ends to step on and off, open to it, and nothing in its way.</summary>
		public static bool Works(DungeonPlan plan, in DungeonMover mover, out string why)
		{
			why = null;
			int space = mover.Space;
			bool rises = Rises(mover.Kind);
			if (mover.Length < 1 || mover.Length > MostCells || rises && (mover.High < LeastHigh || mover.High > MostHigh))
			{
				why = "it is of no size that is built";
				return false;
			}
			CellState start = plan[mover.From];
			int high = mover.From.Y * 4 + start.Rise;
			int endHigh = high + (rises ? mover.High : 0), off = rises ? mover.Off : mover.Side;
			Cell to = End(plan, mover);
			CellState end = plan[to];
			if (start.Use != CellUse.Floor || start.Space != space || end.Use != CellUse.Floor || end.Space != space || end.Rise != (endHigh & 3) || start.Cut != CellCut.None || end.Cut != CellCut.None)
			{
				why = "there is no level floor at both its ends";
				return false;
			}
			if (!Steps(plan, mover.From, mover.Side) || !Steps(plan, to, Sides.Back(off)))
			{
				why = "there is something between it and the floor at one of its ends";
				return false;
			}
			int top = rises ? (endHigh >> 2) - mover.From.Y + 1 : 1;
			for (int i = 0; i < mover.Length; i++)
			{
				for (int up = 0; up <= top; up++)
				{
					CellState air = plan[mover.Over(i).Up(up)];
					if (air.Use != CellUse.Air || air.Space != space)
					{
						why = "there is something in its way";
						return false;
					}
				}
				CellState under = plan[mover.Over(i).Up(-1)];
				if (under.Space == space && under.Use != CellUse.Air && under.Use != CellUse.Empty)
				{
					why = "it would come down on whoever walks under it";
					return false;
				}
			}
			return true;
		}

		/// <summary>Whether one can step off a floor on a side.</summary>
		private static bool Steps(DungeonPlan plan, Cell floor, int side)
		{
			EdgeKind edge = plan[floor][side];
			return edge == EdgeKind.Ledge || edge == EdgeKind.Open;
		}
	}
}
