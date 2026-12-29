using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A pillar that rises out of a room's floor to one of its galleries, waits and sinks again.</summary>
	public struct DungeonLift
	{
		/// <summary>The floor cell it rises from.</summary>
		public Cell Foot;
		/// <summary>The side of that cell the gallery lies on.</summary>
		public int Side;
		/// <summary>How many storeys it rises.</summary>
		public int Storeys;

		/// <summary>The cell one steps off into at the top.</summary>
		public readonly Cell Head => Foot.Up(Storeys).Step(Side);

		/// <summary>Metres: the middle of its top while it is down, in the plan's space.</summary>
		public readonly Vector3 Rest => DungeonPlan.World(Foot) + Sides.Out(Side) * (DungeonPlan.CellSize * 0.5f - DungeonLifts.Gap - DungeonLifts.Width * 0.5f) + Vector3.up * DungeonLifts.Proud;

		/// <summary>How far into its round it is ahead of the others, 0 to 1: two in one room do not move as one.</summary>
		public readonly float Phase => ((Foot.X * 7 + Foot.Z * 13 + Foot.Y * 3) & 15) / 16f;
	}

	/// <summary>
	/// The lifts of a dungeon. One is a landmark named <see cref="Piece"/> in the plan, put there by the generator
	/// (<see cref="DungeonSettings.Lifts"/>) or by a room's own preset; how high it rises is read from the room round it.
	/// </summary>
	/// <remarks>
	/// It is a pillar and not a platform on a rope: nobody can stand under it as it comes down. It goes by itself, by the
	/// server's clock, so it has nothing to send. A lift is always a second way: its cell counts as taken, and every floor can
	/// be come to without it.
	/// </remarks>
	public static class DungeonLifts
	{
		/// <summary>What a lift is called as a landmark.</summary>
		public const string Piece = "Lift";
		/// <summary>Metres: how wide its top is, how far that keeps from the gallery's edge, and how far it stands out of the floor when it is down.</summary>
		public const float Width = 3.2f, Gap = 0.08f, Proud = 0.03f;
		/// <summary>Metres a second, seconds to gather speed and to stop, and seconds it waits at each end.</summary>
		public const float Speed = 2.5f, Ramp = 0.8f, Wait = 4f;
		/// <summary>Metres a second of the world, however large the dungeon is built: sinking faster, it would leave a rider in the air.</summary>
		public const float Fastest = 5f;
		/// <summary>The most storeys one rises.</summary>
		public const int MostStoreys = 4;

		public static bool Is(DungeonLandmark landmark) => landmark.Piece == Piece;

		/// <summary>Reads a lift out of the room round it; false, with why in plain words, where none can work.</summary>
		public static bool TryRead(DungeonPlan plan, Cell foot, int side, out DungeonLift lift, out string why)
		{
			lift = new DungeonLift { Foot = foot, Side = side & 3 };
			CellState floor = plan[foot];
			if (floor.Use != CellUse.Floor || floor.Rise != 0 || floor.Cut != CellCut.None)
			{
				why = "it must rise from a level floor that is not cut";
				return false;
			}
			if (plan.FormAt(foot) != SpaceForm.Built)
			{
				why = "it needs a built room: a cave's floor is not level enough";
				return false;
			}
			for (int up = 1; up <= MostStoreys; up++)
			{
				Cell at = foot.Up(up);
				if (plan[at].Use != CellUse.Air || plan[at].Space != floor.Space)
				{
					break;
				}
				CellState gallery = plan[at.Step(side)];
				if (gallery.Use != CellUse.Floor || gallery.Space != floor.Space || gallery.Rise != 0 || plan[at][side] != EdgeKind.Rail)
				{
					continue;
				}
				// It sinks as deep as it is high: into the rock, and not through the ceiling of a room below.
				for (int down = 1; down <= up; down++)
				{
					if (plan[foot.Up(-down)].Use != CellUse.Empty)
					{
						why = "there is a room under it that it would sink into";
						return false;
					}
				}
				lift.Storeys = up;
				why = null;
				return true;
			}
			why = "there is no gallery on that side for it to rise to";
			return false;
		}

		/// <summary>Every lift of a plan that works.</summary>
		public static List<DungeonLift> Of(DungeonPlan plan)
		{
			var lifts = new List<DungeonLift>();
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				if (Is(landmark) && TryRead(plan, landmark.Cell, landmark.Side, out DungeonLift lift, out _))
				{
					lifts.Add(lift);
				}
			}
			return lifts;
		}
	}
}
