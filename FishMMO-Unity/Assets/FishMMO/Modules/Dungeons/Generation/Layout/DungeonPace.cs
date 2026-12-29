using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// How long the way through a dungeon is, on foot and without a fight: from the entrance to every key and on to the boss.
	/// A dungeon built for giants is a long walk for everybody else.
	/// </summary>
	public readonly struct DungeonPace
	{
		/// <summary>How fast a player runs, metres a second.</summary>
		public const float Speed = 4f;
		/// <summary>How far off a wished time is near enough.</summary>
		private const float Near = 0.1f;
		private const float Cell = DungeonPlan.CellSize, Storey = DungeonPlan.StoreyHeight;

		/// <summary>From the entrance to the boss, and from the boss back out, metres as they are walked.</summary>
		public readonly float Metres, MetresBack;
		public float Minutes => Metres / Speed / 60f;
		public float MinutesBack => MetresBack / Speed / 60f;

		public DungeonPace(float metres, float metresBack)
		{
			Metres = metres;
			MetresBack = metresBack;
		}

		/// <summary>The walk through a plan, at the scale its settings ask for.</summary>
		public static DungeonPace Of(DungeonPlan plan)
		{
			int bossAt = 0;
			List<Cell> way = plan.StartSpace < 0 || plan.BossSpace < 0 ? null : new DungeonWalk(plan).Visit(false, out bossAt);
			if (way == null)
			{
				return default;
			}
			// A flight: level to its first step, along its slope for two cells, level again.
			float flight = Cell + (float)Math.Sqrt(4f * Cell * Cell + Storey * Storey), scale = DungeonScale.Of(plan.Settings), there = 0f, back = 0f;
			for (int i = 1; i < way.Count; i++)
			{
				bool far = Math.Abs(way[i].X - way[i - 1].X) + Math.Abs(way[i].Z - way[i - 1].Z) > 1;
				float step = far ? flight : Cell;
				if (i <= bossAt)
				{
					there += step;
				}
				else
				{
					back += step;
				}
			}
			return new DungeonPace(there * scale, back * scale);
		}

		/// <summary>
		/// The usual walk with some settings: the average over a few dungeons, which are laid for it. A few milliseconds each, so
		/// not for every frame.
		/// </summary>
		public static DungeonPace Estimate(DungeonSettings settings, ulong seed = 1, int samples = 6)
		{
			float there = 0f, back = 0f;
			samples = Math.Max(1, samples);
			for (int i = 0; i < samples; i++)
			{
				DungeonPace one = Of(DungeonGenerator.Generate(settings, seed + (ulong)i));
				there += one.Metres;
				back += one.MetresBack;
			}
			return new DungeonPace(there / samples, back / samples);
		}

		/// <summary>
		/// The settings changed so that the walk to the boss takes about so many minutes. For a shorter walk the corridors get
		/// shorter first, then the rooms fewer (side rooms with them), then the floors; for a longer one the corridors get their
		/// usual length back and then there are more rooms.
		/// </summary>
		/// <param name="pace">What the walk came to: further off than a tenth when no settings do better.</param>
		public static DungeonSettings Adjust(DungeonSettings settings, float minutes, ulong seed, out DungeonPace pace)
		{
			float wanted = (minutes > 0f ? minutes : 0f) * 60f * Speed;
			DungeonSettings best = settings.Clone();
			DungeonPace bestPace = Estimate(best, seed);
			// How much too long a try is; below 0 too short.
			float Try(DungeonSettings next)
			{
				DungeonPace got = Estimate(next, seed);
				if (Math.Abs(got.Metres - wanted) < Math.Abs(bestPace.Metres - wanted))
				{
					best = next;
					bestPace = got;
				}
				return got.Metres - wanted;
			}
			bool Done() => Math.Abs(bestPace.Metres - wanted) <= wanted * Near;

			bool longer = bestPace.Metres < wanted;
			float close = settings.ShortWays, end = longer ? 0f : 1f;
			for (int i = 1; i <= 2 && !Done() && close != end; i++)
			{
				DungeonSettings next = settings.Clone();
				next.ShortWays = close + (end - close) * i * 0.5f;
				Try(next);
			}
			// The number of rooms, by halves: more of them is a longer walk.
			int rooms = Math.Max(4, Math.Min(24, settings.MainRooms)), low = longer ? rooms : 4, high = longer ? 24 : rooms;
			while (low <= high && !Done())
			{
				int middle = (low + high) / 2;
				DungeonSettings next = settings.Clone();
				next.ShortWays = end;
				next.MainRooms = middle;
				next.SideRooms = longer ? settings.SideRooms : (settings.SideRooms * middle + rooms / 2) / rooms;
				if (Try(next) < 0f)
				{
					low = middle + 1;
				}
				else
				{
					high = middle - 1;
				}
			}
			for (int floors = Math.Min(DungeonSettings.MostFloors, settings.Floors) - 1; floors >= 1 && !longer && !Done() && bestPace.Metres > wanted; floors--)
			{
				DungeonSettings next = best.Clone();
				next.Floors = floors;
				Try(next);
			}
			pace = bestPace;
			return best;
		}
	}
}
