using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The bottom of a great area nobody comes back from by themselves: molten rock, rot, raw magic or nothing at all
	/// (<see cref="AreaDesign.Deadly"/>). It lies where the plan says, so the server knows it without a collider.
	/// </summary>
	public sealed class DungeonPit
	{
		/// <summary>How far feet may be under the surface before their owner has fallen in, metres of the plan: the shore dips into it.</summary>
		public const float Shallow = 0.35f;

		/// <summary>How far over a shelf nobody comes back from feet count as on it, metres of the plan: its rock is uneven.</summary>
		public const float OnShelf = 1.6f;

		private static readonly List<DungeonPit> open = new List<DungeonPit>();

		/// <summary>Whether there is any on this machine: nobody is looked at while there is none.</summary>
		public static bool Any => open.Count > 0;

		public readonly AreaSurface Area;
		private readonly Matrix4x4 toGrid, toWorld;
		private Scene scene;

		private DungeonPit(AreaSurface area, Matrix4x4 toWorld)
		{
			Area = area;
			this.toWorld = toWorld;
			toGrid = toWorld.inverse;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => open.Clear();

		/// <summary>The pits of a plan; none for most.</summary>
		/// <param name="toWorld">From the plan's metres to the world's.</param>
		public static List<DungeonPit> Of(DungeonPlan plan, Matrix4x4 toWorld)
		{
			var pits = new List<DungeonPit>();
			foreach (AreaSurface area in AreaSurface.Of(plan))
			{
				if (area.Design.Deadly)
				{
					pits.Add(new DungeonPit(area, toWorld));
				}
			}
			return pits;
		}

		public void Open(Scene within)
		{
			scene = within;
			if (!open.Contains(this))
			{
				open.Add(this);
			}
		}

		public void Close() => open.Remove(this);

		/// <summary>Whether a scene has any.</summary>
		public static bool In(Scene scene)
		{
			foreach (DungeonPit pit in open)
			{
				if (pit.scene == scene)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The pit of a scene that feet at a place have fallen into.</summary>
		public static bool TryGet(Scene scene, Vector3 feet, out DungeonPit fallen)
		{
			foreach (DungeonPit pit in open)
			{
				if (pit.scene == scene && pit.Holds(feet))
				{
					fallen = pit;
					return true;
				}
			}
			fallen = null;
			return false;
		}

		/// <summary>Whether feet at a place in the world are in it. However far under it: nothing stops a fall into nothing.</summary>
		public bool Holds(Vector3 feet)
		{
			Vector3 p = toGrid.MultiplyPoint3x4(feet);
			int x = Mathf.FloorToInt(p.x / DungeonPlan.CellSize), z = Mathf.FloorToInt(p.z / DungeonPlan.CellSize);
			if (p.y < Area.Height - Shallow && Area.Open(x, z))
			{
				return true;
			}
			// On a shelf of its wall with no way back: as good as fallen in, and nobody is left standing there for ever.
			int y = Mathf.FloorToInt((p.y + Shallow) / DungeonPlan.StoreyHeight);
			return p.y - y * DungeonPlan.StoreyHeight < OnShelf && Area.IsLost(new Cell(x, y, z));
		}

		/// <summary>The nearest place of its area to stand in, for one who was never seen standing anywhere. In the world, a little over the floor.</summary>
		public Vector3 Shore(Vector3 feet)
		{
			Vector3 p = toGrid.MultiplyPoint3x4(feet), best = p;
			p.y = Mathf.Max(p.y, Area.Height);
			float least = float.MaxValue;
			foreach (Cell c in Area.Plan.AllCells())
			{
				CellState state = Area.Plan[c];
				if (state.Space != Area.Space.Id || state.Use != CellUse.Floor)
				{
					continue;
				}
				Vector3 at = Area.Plan.Stand(c);
				float off = (at - p).sqrMagnitude;
				if (at.y > Area.Height && off < least)
				{
					least = off;
					best = at;
				}
			}
			return toWorld.MultiplyPoint3x4(best + Vector3.up * 1.2f);
		}
	}
}
