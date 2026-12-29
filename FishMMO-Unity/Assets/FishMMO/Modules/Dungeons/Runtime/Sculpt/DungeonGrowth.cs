using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The sculpted skins of a dungeon and what stands in its great areas, as its building takes them: worked out from the plan
	/// the layout carries, or, the skins, read from what was saved. Each is joined with the pieces of its space, so sight, light and shadows treat it as they do those.
	/// </summary>
	internal sealed class DungeonGrowth : ModularGrowth
	{
		private struct Skin
		{
			public int Space, Kit;
			/// <summary>The block of its space it is of.</summary>
			public int Part;
			/// <summary>What stands in a great area, in place of its rock.</summary>
			public AreaWorks Works;
			/// <summary>They are of a building's own stone, whatever the land around it is of.</summary>
			public bool Hewn;
			/// <summary>Which of them.</summary>
			public List<int> Things;
			public bool Read;
			/// <summary>Only for a saved one.</summary>
			public ModularPrefab.Faces Near, Far, Solid;
		}

		private readonly DungeonPlan plan;
		private readonly DungeonSectors sectors;
		private readonly Dictionary<(int Space, int Kit), SculptField> fields = new Dictionary<(int, int), SculptField>();
		private readonly Dictionary<int, AreaRock> rocks = new Dictionary<int, AreaRock>();
		private readonly DungeonKit[] kits;
		private readonly SculptLook[] looks;
		private readonly List<Skin> skins = new List<Skin>();

		/// <summary>What a layout has to sculpt, or null when that is nothing. Main thread only.</summary>
		public static DungeonGrowth Of(DungeonLayout layout)
		{
			if (layout.PlanBytes == null || layout.PlanBytes.Length == 0)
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
			plan = DungeonPlanCodec.Read(layout.PlanBytes);
			sectors = layout.Sectors;
			foreach (AreaSurface surface in AreaSurface.Furnished(plan))
			{
				AreaWorks works = AreaWorks.Of(surface);
				// By the block they are of and, within it, the land's own first.
				var where = new SortedDictionary<int, List<int>>();
				for (int i = 0; i < works.Count; i++)
				{
					if (works.Stops(i) || works.Stands(i))
					{
						int part = sectors.Of(surface.Space.Id, works.PlaceOf(i)) * 2 + (works.Hewn(i) ? 1 : 0);
						if (!where.TryGetValue(part, out List<int> things))
						{
							where.Add(part, things = new List<int>());
						}
						things.Add(i);
					}
				}
				foreach (KeyValuePair<int, List<int>> some in where)
				{
					skins.Add(new Skin { Space = surface.Space.Id, Kit = surface.Space.Kit, Part = some.Key / 2, Hewn = (some.Key & 1) != 0, Works = works, Things = some.Value });
				}
			}
			DungeonSculptBake saved = layout.Baked;
			bool known = saved != null && saved.Stamp == DungeonSculptBake.StampOf(layout);
			if (known)
			{
				foreach (DungeonSculptBake.Skin skin in saved.Skins)
				{
					skins.Add(new Skin { Space = skin.Space, Kit = skin.Kit, Part = skin.Space, Read = true, Near = Read(skin.Near, true), Far = Read(skin.Far, true), Solid = Read(skin.Solid, false) });
				}
			}
			bool[] on = System.Array.ConvertAll(looks, look => look.On);
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (known && !sectors.Cut(space.Id))
				{
					continue;
				}
				(int first, int count) = sectors.Of(space.Id);
				foreach (int kit in DungeonSculpt.Kits(plan, space.Id, on))
				{
					for (int part = first; part < first + count; part++)
					{
						skins.Add(new Skin { Space = space.Id, Kit = kit, Part = part });
					}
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
		public override int PartAt(int index) => skins[index].Part;

		/// <summary>The rock of a space, worked out when it is first asked for: a few megabytes for the largest there are.</summary>
		private SculptField FieldOf(in Skin skin)
		{
			if (!fields.TryGetValue((skin.Space, skin.Kit), out SculptField field))
			{
				fields.Add((skin.Space, skin.Kit), field = DungeonSculpt.Field(plan, skin.Space, skin.Kit, looks[skin.Kit]));
			}
			return field;
		}

		private AreaRock RockOf(int space)
		{
			if (!rocks.TryGetValue(space, out AreaRock rock))
			{
				rocks.Add(space, rock = new AreaRock(plan, space, looks));
			}
			return rock;
		}
		public override ModularKit Kit(int index) => skins[index].Kit < kits.Length ? kits[skins[index].Kit] : null;

		public override Material Wears(int index, int list)
		{
			ModularKit kit = Kit(index);
			if (kit != null && skins[index].Hewn)
			{
				int own = Masonry(skins[index].Works.Design.Masonry, list);
				Material stone = own >= 0 ? kit.MaterialOf(own) : null;
				if (stone != null)
				{
					return stone;
				}
			}
			return kit != null ? kit.MaterialOf((int)(skins[index].Works != null ? WorkMesh.Surfaces : SculptSkin.Surfaces)[list]) : null;
		}

		/// <summary>The surface a building's stone is, for one of the lists of a <see cref="WorkMesh"/>; below zero for the kit's own.</summary>
		private static int Masonry(MonumentStone stone, int list)
		{
			if (stone == MonumentStone.Bark)
			{
				return list == WorkMesh.Rock ? DungeonKit.Bark : list == WorkMesh.Roof ? DungeonKit.Thatch : list == WorkMesh.Trim || list == WorkMesh.Wood ? DungeonKit.Timber : -1;
			}
			if (stone == MonumentStone.Flesh)
			{
				return list == WorkMesh.Roof ? DungeonKit.Cap : list == WorkMesh.Wood ? DungeonKit.Timber : list < WorkMesh.Roof ? DungeonKit.Flesh : -1;
			}
			if (list > WorkMesh.Roof)
			{
				return -1;
			}
			switch (stone)
			{
				case MonumentStone.Yellow: return DungeonKit.Sandstone;
				case MonumentStone.White: return DungeonKit.Marble;
				case MonumentStone.Dark: return list == WorkMesh.Trim ? DungeonKit.Smooth : DungeonKit.Slate;
				// The mouldings and the blocks of the walls are cut one by one: they need no joints of their own.
				default: return list == WorkMesh.Trim ? DungeonKit.Smooth : list == WorkMesh.Roof ? DungeonKit.Slate : DungeonKit.Blocks;
			}
		}

		public override void Solid(int index, List<Vector3> positions, List<int> triangles)
		{
			Skin skin = skins[index];
			Vector3[] corners;
			int[] faces;
			if (skin.Works != null)
			{
				var stone = new WorkMesh(true);
				foreach (int i in skin.Things)
				{
					if (skin.Works.Stops(i))
					{
						skin.Works.Solid(i, RockOf(skin.Space), stone);
					}
				}
				corners = stone.SolidPositions.ToArray();
				faces = stone.SolidTriangles.ToArray();
			}
			else if (skin.Read)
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
				SculptSkin made = DungeonSculpt.Make(FieldOf(skin), sectors[skin.Part], SkinParts.Solid);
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

		public override IEnumerator<int> Look(int index, int level, List<Part> into)
		{
			Skin skin = skins[index];
			if (skin.Works != null)
			{
				AreaRock rock = RockOf(skin.Space);
				yield return 0;
				var stone = new WorkMesh(level > 0) { Afar = level > 0 };
				foreach (int i in skin.Things)
				{
					if (skin.Works.Stands(i))
					{
						skin.Works.Make(i, rock, stone, null);
						yield return 0;
					}
				}
				if (stone.Positions.Count > 0)
				{
					Add(into, level, Faces(stone.Mesh()));
				}
				yield break;
			}
			if (skin.Read)
			{
				Add(into, level, level == 0 ? skin.Near : skin.Far);
				yield break;
			}
			SculptSkin made = null;
			SculptField field = FieldOf(skin);
			yield return 0;
			IEnumerator<int> work = DungeonSculpt.Steps(field, sectors[skin.Part], level == 0 ? SkinParts.Near : SkinParts.Far, done => made = done);
			while (work.MoveNext())
			{
				yield return 0;
			}
			SculptMesh mesh = level == 0 ? made.Near : made.Far;
			if (mesh != null && mesh.Positions.Length > 0)
			{
				Add(into, level, Faces(mesh));
			}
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
