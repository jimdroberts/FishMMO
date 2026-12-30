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
			/// <summary>The model all of them are shown as, in its own materials.</summary>
			public DungeonCarver Carver;
			public bool Read;
			/// <summary>Only for a saved one.</summary>
			public ModularPrefab.Faces Near, Far, Distant, Solid;
		}

		private readonly DungeonPlan plan;
		private readonly DungeonSectors sectors;
		/// <summary>
		/// The rock of the spaces it was last at work in, the last at the end: tens of megabytes for the greatest, so no more than a few,
		/// and shared by all twins. Whoever works with one has a twin of that as well.
		/// </summary>
		private readonly List<(int Space, int Kit, SculptField Field)> common;
		private readonly List<(int Space, int Kit, SculptField Field)> fields = new List<(int, int, SculptField)>();
		private readonly List<(int Space, AreaRock Rock)> rocks = new List<(int, AreaRock)>();
		private const int Fields = 4, Rocks = 2;
		private readonly DungeonKit[] kits;
		private readonly SculptLook[] looks;
		private readonly List<Skin> skins;
		/// <summary>For each kit the models that stand in place of carved things, by those things' names; null for none.</summary>
		private readonly Dictionary<string, DungeonCarver>[] shown;
		/// <summary>Those of them there is a use for.</summary>
		private readonly HashSet<DungeonCarver> carvers;
		/// <summary>The skins that were saved, or null when none are there or they are of another plan.</summary>
		private readonly List<Skin> saved;

		/// <summary>What a layout has to sculpt, not worked out yet; null without a plan. Main thread only: it reads the assets, and nothing else.</summary>
		public static DungeonGrowth Of(DungeonLayout layout)
		{
			if (layout.PlanBytes == null || layout.PlanBytes.Length == 0)
			{
				return null;
			}
			return new DungeonGrowth(layout);
		}

		private DungeonGrowth(DungeonLayout layout)
		{
			common = new List<(int, int, SculptField)>();
			skins = new List<Skin>();
			kits = layout.DungeonKits.ToArray();
			looks = new List<SculptLook>(layout.Sculpts).ToArray();
			plan = layout.Plan;
			sectors = layout.Sectors;
			carvers = new HashSet<DungeonCarver>();
			var read = new Dictionary<DungeonCarving, DungeonCarver>();
			shown = System.Array.ConvertAll(kits, kit =>
			{
				Dictionary<string, DungeonCarver> models = null;
				if (kit != null)
				{
					foreach (KeyValuePair<string, DungeonCarving> one in kit.CarvingsShown())
					{
						if (!read.TryGetValue(one.Value, out DungeonCarver carver))
						{
							read.Add(one.Value, carver = new DungeonCarver(one.Value));
						}
						(models ??= new Dictionary<string, DungeonCarver>()).Add(one.Key, carver);
					}
				}
				return models;
			});
			DungeonSculptBake bake = layout.Baked;
			if (bake != null && bake.Stamp == DungeonSculptBake.StampOf(layout))
			{
				saved = new List<Skin>();
				foreach (DungeonSculptBake.Skin skin in bake.Skins)
				{
					saved.Add(new Skin { Space = skin.Space, Kit = skin.Kit, Part = skin.Space, Read = true, Near = Read(skin.Near, true), Far = Read(skin.Far, true), Distant = Read(skin.Distant, true), Solid = Read(skin.Solid, false) });
				}
			}
		}

		public override void Ripen()
		{
			if (skins.Count > 0)
			{
				return;
			}
			foreach (AreaSurface surface in AreaSurface.Furnished(plan))
			{
				AreaWorks works = AreaWorks.Of(surface);
				// By the block they are of and, within it, the land's own first.
				var own = new List<DungeonCarver>();
				var where = new SortedDictionary<(int, int), List<int>>();
				for (int i = 0; i < works.Count; i++)
				{
					if (works.Stops(i) || works.Stands(i))
					{
						DungeonCarver carver = CarverOf(surface.Space.Kit, works.CarvingAt(i));
						if (carver != null)
						{
							carvers.Add(carver);
						}
						int model = carver == null || carver.Carving.Plain ? -1 : own.IndexOf(carver);
						if (model < 0 && carver != null && !carver.Carving.Plain)
						{
							model = own.Count;
							own.Add(carver);
						}
						(int, int) part = (sectors.Of(surface.Space.Id, works.PlaceOf(i)) * 2 + (works.Hewn(i) ? 1 : 0), model);
						if (!where.TryGetValue(part, out List<int> things))
						{
							where.Add(part, things = new List<int>());
						}
						things.Add(i);
					}
				}
				foreach (KeyValuePair<(int Part, int Model), List<int>> some in where)
				{
					skins.Add(new Skin { Space = surface.Space.Id, Kit = surface.Space.Kit, Part = some.Key.Part / 2, Hewn = (some.Key.Part & 1) != 0, Works = works, Things = some.Value, Carver = some.Key.Model >= 0 ? own[some.Key.Model] : null });
				}
			}
			if (saved != null)
			{
				skins.AddRange(saved);
			}
			bool[] on = System.Array.ConvertAll(looks, look => look.On);
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (saved != null && !sectors.Cut(space.Id))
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

		private DungeonGrowth(DungeonGrowth of)
		{
			plan = of.plan;
			sectors = of.sectors;
			common = of.common;
			kits = of.kits;
			looks = of.looks;
			skins = new List<Skin>(of.skins);
			shown = of.shown;
			carvers = of.carvers;
			var works = new Dictionary<AreaWorks, AreaWorks>();
			for (int i = 0; i < skins.Count; i++)
			{
				Skin skin = skins[i];
				if (skin.Works == null)
				{
					continue;
				}
				if (!works.TryGetValue(skin.Works, out AreaWorks twin))
				{
					works.Add(skin.Works, twin = skin.Works.Twin());
				}
				skin.Works = twin;
				skins[i] = skin;
			}
		}

		public override ModularGrowth Twin() => new DungeonGrowth(this);

		private DungeonCarver CarverOf(int kit, string name)
		{
			return name != null && kit < shown.Length && shown[kit] != null && shown[kit].TryGetValue(name, out DungeonCarver carver) ? carver : null;
		}

		public override void Prepare()
		{
			foreach (DungeonCarver carver in carvers)
			{
				carver.Read();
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
		public override int LevelCount => 3;
		public override int Group(int index) => skins[index].Space;
		public override int PartAt(int index) => skins[index].Part;

		/// <summary>The rock of a space for one to read, worked out when any of them first asks for it.</summary>
		private SculptField Ground(int space, int kit)
		{
			lock (common)
			{
				int at = common.FindIndex(one => one.Space == space && one.Kit == kit);
				SculptField field = at >= 0 ? common[at].Field : DungeonSculpt.Field(plan, space, kit, looks[kit]);
				Last(common, at, (space, kit, field), Fields);
				return field?.Twin();
			}
		}

		private SculptField FieldOf(in Skin skin)
		{
			(int space, int kit) = (skin.Space, skin.Kit);
			int at = fields.FindIndex(one => one.Space == space && one.Kit == kit);
			SculptField field = at >= 0 ? fields[at].Field : Ground(space, kit);
			Last(fields, at, (space, kit, field), Fields);
			return field;
		}

		private AreaRock RockOf(int space)
		{
			int at = rocks.FindIndex(one => one.Space == space);
			AreaRock rock = at >= 0 ? rocks[at].Rock : new AreaRock(plan, space, looks, kit => Ground(space, kit));
			Last(rocks, at, (space, rock), Rocks);
			return rock;
		}

		/// <summary>Puts one at the end, from where it was or new, and lets go of the first when there are too many.</summary>
		private static void Last<T>(List<T> of, int at, T one, int most)
		{
			if (at >= 0)
			{
				of.RemoveAt(at);
			}
			else if (of.Count >= most)
			{
				of.RemoveAt(0);
			}
			of.Add(one);
		}

		public override ModularKit Kit(int index) => skins[index].Kit < kits.Length ? kits[skins[index].Kit] : null;

		public override Material Wears(int index, int list)
		{
			ModularKit kit = Kit(index);
			if (skins[index].Carver != null)
			{
				return skins[index].Carver.Materials[list];
			}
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
				WorkMesh Stone() => new WorkMesh(level > 0) { From = level == 0 ? 0f : level == 1 ? WorkMesh.Off : WorkMesh.FarOff };
				WorkMesh stone = Stone();
				var models = skin.Carver != null ? new DungeonCarver.Joined(skin.Carver.Materials.Length) : null;
				foreach (int i in skin.Things)
				{
					if (!skin.Works.Stands(i))
					{
						continue;
					}
					DungeonCarver carver = skin.Carver ?? (carvers.Count > 0 ? CarverOf(skin.Kit, skin.Works.CarvingAt(i)) : null);
					if (carver == null)
					{
						skin.Works.Make(i, rock, stone, null);
						yield return 0;
						continue;
					}
					if (level > 0)
					{
						// Where nothing of the carved one is left to be seen, nothing is of the model either.
						WorkMesh seen = Stone();
						skin.Works.Make(i, rock, seen, null);
						if (seen.Positions.Count == 0)
						{
							continue;
						}
					}
					var old = new WorkMesh(false);
					skin.Works.Make(i, rock, old, null);
					carver.Lay(old, skin.Works.FrameOf(i), level, stone, models);
					yield return 0;
				}
				if (models != null && models.Count > 0)
				{
					Add(into, level, models.Faces());
				}
				if (stone.Positions.Count > 0)
				{
					Add(into, level, Faces(stone.Mesh()));
				}
				yield break;
			}
			if (skin.Read)
			{
				Add(into, level, level == 0 ? skin.Near : level == 1 ? skin.Far : skin.Distant ?? skin.Far);
				yield break;
			}
			SculptSkin made = null;
			SculptField field = FieldOf(skin);
			yield return 0;
			IEnumerator<int> work = DungeonSculpt.Steps(field, sectors[skin.Part], level == 0 ? SkinParts.Near : level == 1 ? SkinParts.Far : SkinParts.Distant, done => made = done);
			while (work.MoveNext())
			{
				yield return 0;
			}
			SculptMesh mesh = level == 0 ? made.Near : level == 1 ? made.Far : made.Distant;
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
