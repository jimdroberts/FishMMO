using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Weather;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The water a flooded dungeon stands in (<see cref="DungeonSettings.Flood"/>): in its rooms and corridors and nowhere else, so
	/// that the land over it and beside it stays dry.
	/// </summary>
	public sealed class DungeonFlood : StillWater
	{
		/// <summary>How high the surface stands over the floor of the storey it lies in: over a head, under the ceiling, and level with no floor.</summary>
		public const float Over = 3.2f;

		/// <summary>How far a room's walls and rock may bulge out of its cells, metres of the plan.</summary>
		private const float Bulge = 1.2f;

		private readonly Matrix4x4 toGrid, toWorld;
		private readonly int sizeX, sizeY, sizeZ, storey;
		private readonly bool full;
		private readonly bool[] rooms, columns;
		private readonly Shader shader;
		private Material look;

		private DungeonFlood(DungeonPlan plan, Matrix4x4 toWorld, float bottom, float surface, int storey, bool full, WaterFill fill, Shader shader) : base(bottom, surface, fill)
		{
			this.toWorld = toWorld;
			this.storey = storey;
			this.full = full;
			this.shader = shader;
			toGrid = toWorld.inverse;
			sizeX = plan.SizeX;
			sizeY = plan.SizeY;
			sizeZ = plan.SizeZ;
			rooms = new bool[sizeX * sizeY * sizeZ];
			columns = new bool[sizeX * sizeZ];
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use != CellUse.Empty)
				{
					rooms[At(c.X, c.Y, c.Z)] = true;
					columns[c.Z * sizeX + c.X] |= c.Y <= storey;
				}
			}
		}

		/// <summary>The water of a dungeon, or null for a dry one.</summary>
		/// <param name="toWorld">From the plan's metres to the world's.</param>
		/// <param name="shader">What its surface is drawn with, or null where nothing is drawn.</param>
		public static DungeonFlood Of(DungeonPlan plan, Matrix4x4 toWorld, DungeonAir air, Shader shader = null)
		{
			DungeonSettings settings = plan.Settings;
			if (settings == null || !(settings.Flood > 0f))
			{
				return null;
			}
			int low = int.MaxValue, high = -1;
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use != CellUse.Empty)
				{
					low = Mathf.Min(low, c.Y);
					high = Mathf.Max(high, c.Y);
				}
			}
			if (high < 0)
			{
				return null;
			}
			bool full = settings.Flood >= 1f;
			int storey = full ? high : Storey(settings.Flood, low, high);
			float Height(float y) => toWorld.MultiplyPoint3x4(new Vector3(0f, y, 0f)).y;
			WaterFill fill = WaterFill.Plain;
			fill.Breathable = settings.FloodBreathable;
			// A kit that knows murk or a colour of its own lends some of it to the water.
			fill.Colour = air.HazeMetres > 0f ? Color.Lerp(fill.Colour, air.Haze, 0.4f) : fill.Colour;
			fill.SeeMetres = air.HazeMetres > 0f ? Mathf.Clamp(air.HazeMetres * 0.6f, 12f, 30f) : fill.SeeMetres;
			// A pool's bed and a hole's broken edge lie a little under the lowest floor.
			return new DungeonFlood(plan, toWorld, Height(low * DungeonPlan.StoreyHeight - 1f),
				Height(full ? (high + 1) * DungeonPlan.StoreyHeight + 1f : storey * DungeonPlan.StoreyHeight + Over), storey, full, fill, shader);
		}

		/// <summary>The storey the surface lies in when this much of a dungeon is flooded.</summary>
		public static int Storey(float flood, int low, int high) => Mathf.Clamp(low + Mathf.CeilToInt(flood * (high - low + 1) - 0.001f) - 1, low, high);

		private int At(int x, int y, int z) => (y * sizeZ + z) * sizeX + x;

		private bool Room(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < sizeX && y < sizeY && z < sizeZ && rooms[At(x, y, z)];

		/// <summary>True for a point of the plan, in its metres, that is under water.</summary>
		public bool HoldsGrid(Vector3 grid) => Holds(toWorld.MultiplyPoint3x4(grid));

		protected override bool Covers(float x, float y, float z)
		{
			Vector3 p = toGrid.MultiplyPoint3x4(new Vector3(x, y, z));
			// The bed of the lowest pool belongs to the room over it.
			int level = Mathf.Max(0, Mathf.FloorToInt((p.y + 0.35f) / DungeonPlan.StoreyHeight));
			for (int i = -1; i <= 1; i++)
			{
				for (int k = -1; k <= 1; k++)
				{
					if (Room(Mathf.FloorToInt((p.x + i * Bulge) / DungeonPlan.CellSize), level, Mathf.FloorToInt((p.z + k * Bulge) / DungeonPlan.CellSize)))
					{
						return true;
					}
				}
			}
			return false;
		}

		protected override bool Covers(float x, float z)
		{
			Vector3 p = toGrid.MultiplyPoint3x4(new Vector3(x, Surface, z));
			int cx = Mathf.FloorToInt(p.x / DungeonPlan.CellSize), cz = Mathf.FloorToInt(p.z / DungeonPlan.CellSize);
			return cx >= 0 && cz >= 0 && cx < sizeX && cz < sizeZ && columns[cz * sizeX + cx];
		}

		// ── Its look ──────────────────────────────────────────────────

		/// <summary>The dungeon's own air does it (<see cref="DungeonLamps"/>).</summary>
		public override bool Dims => false;

		public override Material Look
		{
			get
			{
				if (look == null && shader != null)
				{
					look = new Material(shader) { name = "Dungeon Flood", hideFlags = HideFlags.HideAndDontSave };
				}
				return look;
			}
		}

		public override void Drain()
		{
			base.Drain();
			if (look != null)
			{
				if (Application.isPlaying)
				{
					Object.Destroy(look);
				}
				else
				{
					Object.DestroyImmediate(look);
				}
				look = null;
			}
		}

		/// <summary>A square for every cell of the storey it lies in, and for those beside them, whose walls hide the rest.</summary>
		public override void Sheet(List<Vector3> corners, List<int> triangles)
		{
			if (full)
			{
				return;
			}
			float height = storey * DungeonPlan.StoreyHeight + Over;
			for (int z = -1; z <= sizeZ; z++)
			{
				for (int x = -1; x <= sizeX; x++)
				{
					bool near = false;
					for (int i = 0; i < 9 && !near; i++)
					{
						near = Room(x + i % 3 - 1, storey, z + i / 3 - 1);
					}
					if (!near)
					{
						continue;
					}
					int first = corners.Count;
					for (int i = 0; i < 4; i++)
					{
						corners.Add(toWorld.MultiplyPoint3x4(new Vector3((x + (i & 1)) * DungeonPlan.CellSize, height, (z + (i >> 1)) * DungeonPlan.CellSize)));
					}
					triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
				}
			}
		}

		/// <summary>The air of a room as an eye under water has it: the water's own colour and murk, bubbles and specks, and no mist.</summary>
		public DungeonAir Under(DungeonAir air)
		{
			air.Haze = Fill.Colour;
			air.HazeMetres = Fill.SeeMetres;
			air.MistAmount = 0f;
			air.Drips = 0f;
			air.Motes = under;
			return air;
		}

		private static readonly DungeonMotes[] under = { DungeonMotes.MarineSnow(), DungeonMotes.Bubbles() };
	}
}
