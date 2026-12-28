using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The sculpted skins of a dungeon as its building takes them: worked out from the plan the layout carries, or read from
	/// what was saved. Each is joined with the pieces of its space, so sight, light and shadows treat it as they do those.
	/// </summary>
	internal sealed class DungeonGrowth : ModularGrowth
	{
		private struct Skin
		{
			public int Space, Kit;
			/// <summary>Only for a saved one.</summary>
			public ModularPrefab.Faces Near, Far, Solid;
		}

		/// <summary>None when the skins were saved.</summary>
		private readonly DungeonPlan plan;
		private readonly DungeonKit[] kits;
		private readonly SculptLook[] looks;
		private readonly List<Skin> skins = new List<Skin>();

		/// <summary>What a layout has to sculpt, or null when that is nothing. Main thread only.</summary>
		public static DungeonGrowth Of(DungeonLayout layout)
		{
			bool any = false;
			foreach (SculptLook look in layout.Sculpts)
			{
				any |= look.On;
			}
			if (!any || layout.PlanBytes == null || layout.PlanBytes.Length == 0)
			{
				return null;
			}
			var growth = new DungeonGrowth(layout);
			return growth.skins.Count > 0 ? growth : null;
		}

		private DungeonGrowth(DungeonLayout layout)
		{
			kits = layout.DungeonKits.ToArray();
			looks = new List<SculptLook>(layout.Sculpts).ToArray();
			DungeonSculptBake saved = layout.Baked;
			if (saved != null && saved.Stamp == DungeonSculptBake.StampOf(layout))
			{
				foreach (DungeonSculptBake.Skin skin in saved.Skins)
				{
					skins.Add(new Skin { Space = skin.Space, Kit = skin.Kit, Near = Read(skin.Near, true), Far = Read(skin.Far, true), Solid = Read(skin.Solid, false) });
				}
				return;
			}
			plan = DungeonPlanCodec.Read(layout.PlanBytes);
			bool[] on = System.Array.ConvertAll(looks, look => look.On);
			foreach (DungeonSpace space in plan.Spaces)
			{
				foreach (int kit in DungeonSculpt.Kits(plan, space.Id, on))
				{
					skins.Add(new Skin { Space = space.Id, Kit = kit });
				}
			}
		}

		private static ModularPrefab.Faces Read(Mesh mesh, bool seen)
		{
			ModularPrefab.Faces faces = mesh != null ? ModularPrefab.Of(mesh) : null;
			if (faces != null && seen && faces.Shade == null)
			{
				faces.Shade = System.Array.ConvertAll(mesh.colors32, colour => colour.r);
			}
			return faces;
		}

		public override int Count => skins.Count;
		public override int LevelCount => 2;
		public override int Group(int index) => skins[index].Space;
		public override ModularKit Kit(int index) => skins[index].Kit < kits.Length ? kits[skins[index].Kit] : null;

		public override Material Wears(int index, int list)
		{
			ModularKit kit = Kit(index);
			return kit != null ? kit.MaterialOf((int)SculptSkin.Surfaces[list]) : null;
		}

		public override void Solid(int index, List<Vector3> positions, List<int> triangles)
		{
			Skin skin = skins[index];
			Vector3[] corners;
			int[] faces;
			if (plan == null)
			{
				if (skin.Solid == null)
				{
					return;
				}
				corners = skin.Solid.Positions;
				faces = skin.Solid.Triangles[0];
			}
			else
			{
				SculptSkin made = DungeonSculpt.Make(plan, skin.Space, skin.Kit, looks[skin.Kit], false);
				corners = made.SolidPositions;
				faces = made.SolidTriangles;
			}
			int first = positions.Count;
			positions.AddRange(corners);
			foreach (int corner in faces)
			{
				triangles.Add(first + corner);
			}
		}

		public override IEnumerator<int> Look(int index, List<Part> into)
		{
			Skin skin = skins[index];
			if (plan == null)
			{
				Add(into, 0, skin.Near);
				Add(into, 1, skin.Far);
				yield break;
			}
			SculptSkin made = null;
			IEnumerator<int> work = DungeonSculpt.Steps(plan, skin.Space, skin.Kit, looks[skin.Kit], done => made = done);
			while (work.MoveNext())
			{
				yield return 0;
			}
			Add(into, 0, Faces(made.Near));
			Add(into, 1, Faces(made.Far));
		}

		private static void Add(List<Part> into, int level, ModularPrefab.Faces faces)
		{
			if (faces != null)
			{
				into.Add(new Part { Level = level, Faces = faces });
			}
		}

		private static ModularPrefab.Faces Faces(SculptMesh mesh) => new ModularPrefab.Faces { Positions = mesh.Positions, Normals = mesh.Normals, Tangents = mesh.Tangents, Uv = mesh.Uv, Shade = mesh.Shade, Triangles = mesh.Triangles };
	}
}
