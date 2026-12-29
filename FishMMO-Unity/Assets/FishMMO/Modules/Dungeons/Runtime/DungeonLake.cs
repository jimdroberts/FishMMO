using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Weather;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The lake at the bottom of a great area (<see cref="AreaBelow.Water"/>): waded or swum in like any other water, on the
	/// server and the client alike, because both know where it lies from the plan alone.
	/// </summary>
	public sealed class DungeonLake : StillWater
	{
		/// <summary>How far the shore may lie outside its cells, metres of the plan.</summary>
		private const float Bulge = 1.2f;

		private readonly AreaSurface area;
		private readonly Matrix4x4 toGrid, toWorld;
		private readonly Shader shader;
		private Material look;

		private DungeonLake(AreaSurface area, Matrix4x4 toWorld, float bottom, float surface, WaterFill fill, Shader shader) : base(bottom, surface, fill)
		{
			this.area = area;
			this.toWorld = toWorld;
			this.shader = shader;
			toGrid = toWorld.inverse;
		}

		/// <summary>The lakes of a plan; none for most.</summary>
		/// <param name="toWorld">From the plan's metres to the world's.</param>
		/// <param name="shader">What a surface is drawn with, or null where nothing is drawn.</param>
		public static List<DungeonLake> Of(DungeonPlan plan, Matrix4x4 toWorld, Shader shader = null)
		{
			var lakes = new List<DungeonLake>();
			float Height(float y) => toWorld.MultiplyPoint3x4(new Vector3(0f, y, 0f)).y;
			foreach (AreaSurface area in AreaSurface.Of(plan))
			{
				if (area.Design.Below != AreaBelow.Water)
				{
					continue;
				}
				WaterFill fill = WaterFill.Plain;
				Color under = area.Design.Air.Under;
				fill.Colour = new Color(under.r * 0.35f, under.g * 0.45f, under.b * 0.55f);
				// So much of the lake's bed is seen by whoever stands in it, and none from a bridge high over it.
				fill.SeeMetres = 3f;
				lakes.Add(new DungeonLake(area, toWorld, Height(area.Bottom * DungeonPlan.StoreyHeight - 1f), Height(area.Height), fill, shader));
			}
			return lakes;
		}

		protected override bool Covers(float x, float y, float z) => Covers(x, z);

		protected override bool Covers(float x, float z)
		{
			Vector3 p = toGrid.MultiplyPoint3x4(new Vector3(x, Surface, z));
			for (int i = 0; i < 9; i++)
			{
				if (area.Open(Mathf.FloorToInt((p.x + (i % 3 - 1) * Bulge) / DungeonPlan.CellSize), Mathf.FloorToInt((p.z + (i / 3 - 1) * Bulge) / DungeonPlan.CellSize)))
				{
					return true;
				}
			}
			return false;
		}

		public override Material Look
		{
			get
			{
				if (look == null && shader != null)
				{
					look = new Material(shader) { name = "Dungeon Lake", hideFlags = HideFlags.HideAndDontSave };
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

		/// <summary>A square for every open column, and for those beside them, whose rock hides the rest.</summary>
		public override void Sheet(List<Vector3> corners, List<int> triangles)
		{
			for (int z = area.FromZ - 1; z <= area.FromZ + area.CountZ; z++)
			{
				for (int x = area.FromX - 1; x <= area.FromX + area.CountX; x++)
				{
					bool near = false;
					for (int i = 0; i < 9 && !near; i++)
					{
						near = area.Open(x + i % 3 - 1, z + i / 3 - 1);
					}
					if (!near)
					{
						continue;
					}
					int first = corners.Count;
					for (int i = 0; i < 4; i++)
					{
						corners.Add(toWorld.MultiplyPoint3x4(new Vector3((x + (i & 1)) * DungeonPlan.CellSize, area.Height, (z + (i >> 1)) * DungeonPlan.CellSize)));
					}
					triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
				}
			}
		}
	}
}
