using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Furnishes a built dungeon: each room by what it was for, against its walls and round its middle, and marks where
	/// everything the game runs goes: arrivals, the way out, keys, levers, chests, creatures and the boss.
	/// </summary>
	/// <remarks>
	/// Nothing ever stands on a way through: the lines between the middles of neighbouring cells are kept clear by
	/// <see cref="Lane"/> either side, so a player walks past whatever stands here, and cells one lands, climbs or squeezes past
	/// a slanting wall in are left alone (<see cref="DungeonShapes.Kept"/>). What a room's preset wants in a place
	/// (<see cref="DungeonPlan.RoomMarks"/>) goes there. Pure, given the pieces' sizes.
	/// </remarks>
	public sealed class DungeonDressing
	{
		/// <summary>A piece's drawn size: across, deep, high; and whether it stops anyone.</summary>
		public struct Measure
		{
			public float Width, Depth, Height;
			public bool Collides;
			public int Variants;
			/// <summary>Across, deep and high of each variant; null where they are all alike.</summary>
			public Vector3[] Each;

			/// <summary>One variant's own, so a shallow one stands as near its wall as a deep one.</summary>
			public readonly Measure Of(int variant)
			{
				Measure own = this;
				if (Each != null && variant >= 0 && variant < Each.Length && Each[variant].x > 0f)
				{
					own.Width = Each[variant].x;
					own.Depth = Each[variant].y;
					own.Height = Each[variant].z;
				}
				return own;
			}
		}

		/// <summary>Half the width kept clear along every way between cells, metres; more where larger bodies walk (<see cref="lane"/>).</summary>
		public const float Lane = 0.8f;
		private const float Size = DungeonPlan.CellSize, Half = DungeonPlan.CellSize * 0.5f;
		/// <summary>How far a piece stands off the wall it is against.</summary>
		private const float Off = 0.12f;
		/// <summary>Half the floor a fire bowl takes.</summary>
		internal const float BowlHalf = 0.5f;
		/// <summary>A boss wider than this has its room to itself, plan metres: no pillars, and only what is shallow along the walls.</summary>
		public const float Turning = 2.2f;
		private const float Shallow = 1.4f;

		/// <summary>What the ordinary rooms were for, and what is found in them. A piece named twice is likelier.</summary>
		private static readonly Dictionary<string, string[]> Rooms = new Dictionary<string, string[]>
		{
			["Tomb"] = new[] { "Sarcophagus", "Sarcophagus", "Sarcophagus", "BonePile", "CandleRack", "Statue", "Gravestone" },
			["Ossuary"] = new[] { "BonePile", "BonePile", "BonePile", "Sarcophagus", "Candelabrum", "LostRemains" },
			["Chapel"] = new[] { "Pew", "Pew", "Pew", "Lectern", "Candelabrum", "CandleRack", "Statue" },
			["Library"] = new[] { "Bookcase", "Bookcase", "Bookcase", "Desk", "Lectern", "Table", "Candelabrum" },
			["Store"] = new[] { "Barrel", "Barrel", "Crate", "Crate", "Sacks", "Shelf", "Chest" },
			["Armoury"] = new[] { "WeaponRack", "WeaponRack", "ArmourStand", "BowRack", "Crate", "Bench" },
			["Barracks"] = new[] { "BunkBed", "BunkBed", "Bed", "Table", "Stool", "WeaponRack", "Chest" },
			["Forge"] = new[] { "Workbench", "OreBin", "OreSacks", "WaterBucket", "ArmourStand", "MiningTools" },
			["Mine"] = new[] { "OreSacks", "OreBin", "MiningTools", "MineCart", "Crate", "PlankStack" },
			["Study"] = new[] { "AlchemyBench", "ArcaneFocus", "Bookcase", "StarChartTable", "Candelabrum", "Desk" },
			["Den"] = new[] { "BonePile", "BonePile", "WebSheet", "Cocoon", "LostRemains", "RubblePile" },
		};

		private static readonly string[] Hall = { "Statue", "Bench", "Column", "Candelabrum", "BannerPole" };
		private static readonly string[] Boss = { "Statue", "Column", "Candelabrum", "BonePile", "BannerPole", "Statue" };
		private static readonly string[] Hoard = { "CacheCoffer", "Strongbox", "Sacks", "Crate", "Barrel" };
		private static readonly string[] Hidden = { "CacheCoffer", "BonePile", "LostRemains", "Candelabrum" };
		private static readonly string[] Camp = { "Bedroll", "Bedroll", "WaterBucket", "Crate", "Bench" };
		private static readonly string[] Passage = { "BonePile", "Barrel", "Crate", "RubblePile", "Sacks", "LostRemains", "WebSheet" };

		private static readonly string[] People = { "LostRemains", "Bedroll", "WaterBucket", "Crate", "Sacks", "Barrel", "Stool", "MiningTools" };

		/// <summary>
		/// What a room may be known by, each with what stands in for it in a kit that has none. The last of the row is in every kit.
		/// </summary>
		private static readonly string[][] Grand =
		{
			new[] { "Altar", "StatuePlinth", "Sarcophagus" },
			new[] { "ArcaneFocus", "Altar", "StatuePlinth" },
			new[] { "Brazier" },
			new[] { "BrokenColumn", "Column" },
			new[] { "CampfireRing", "Brazier" },
			new[] { "Cauldron", "Brazier" },
			new[] { "Column", "BrokenColumn", "Statue" },
			new[] { "Fountain", "Well", "StatuePlinth" },
			new[] { "MineCart", "OreBin", "Crate" },
			new[] { "Obelisk", "StandingStone", "Statue" },
			new[] { "PortalArch", "Obelisk", "Statue" },
			new[] { "Sarcophagus", "Altar", "StatuePlinth" },
			new[] { "StandingStone", "Obelisk", "Statue" },
			new[] { "Statue", "StatuePlinth", "Column" },
			new[] { "StatuePlinth", "Statue" },
			new[] { "Throne", "Statue", "Altar" },
			new[] { "Totem", "Statue", "Obelisk" },
			new[] { "Well", "Fountain", "StatuePlinth" },
		};

		/// <summary>How high the fire of a landmark burns that is one, metres at its usual size; 0 for any other.</summary>
		internal static float Burns(string landmark) => landmark == "Brazier" ? 1.15f : landmark == "CampfireRing" ? 0.5f : 0f;

		/// <summary>The names a room preset can call its landmark by.</summary>
		public static IEnumerable<string> LandmarkNames
		{
			get
			{
				foreach (string[] row in Grand)
				{
					yield return row[0];
				}
				yield return DungeonLifts.Piece;
			}
		}

		private static readonly string[] Plain = { "Tomb", "Store", "Library", "Armoury" };

		/// <summary>Every piece a room may ask a kit for, by the structure kit's name for it.</summary>
		public static IReadOnlyList<string> Pieces
		{
			get
			{
				var all = new List<string> { "Brazier", "WallTorch", "Throne", "Altar", "CampfireRing", "Obelisk", "StatuePlinth", "PortalArch", "BrokenColumn", "FallenColumn" };
				void Add(string[] list)
				{
					foreach (string piece in list)
					{
						if (!all.Contains(piece))
						{
							all.Add(piece);
						}
					}
				}
				foreach (string[] room in Rooms.Values)
				{
					Add(room);
				}
				foreach (string[] list in new[] { Hall, Boss, Hoard, Hidden, Camp, Passage, People })
				{
					Add(list);
				}
				foreach (string[] row in Grand)
				{
					Add(row);
				}
				all.Sort(System.StringComparer.Ordinal);
				return all;
			}
		}

		/// <summary>The rooms a kit may ask for.</summary>
		public static IEnumerable<string> RoomNames => Rooms.Keys;

		private readonly DungeonPlan plan;
		private readonly DungeonBuild build;
		private readonly DungeonWalk walk;
		private readonly DungeonShapes shapes;
		private readonly IDungeonPieceSet set;
		private readonly DungeonRandom random;
		private readonly float ruin;
		/// <summary>How much larger than usual the place is built, and half the width kept clear in it.</summary>
		private readonly float scale, lane;
		/// <summary>How wide a boss larger than the doors is, plan metres; 0 for any other.</summary>
		private readonly float bossWide;
		/// <summary>What already stands in each cell: boxes on the floor.</summary>
		private readonly Dictionary<Cell, List<Rect>> taken = new Dictionary<Cell, List<Rect>>();
		/// <summary>The walls something hangs on or stands against.</summary>
		private readonly HashSet<(Cell, int)> used = new HashSet<(Cell, int)>();

		private DungeonDressing(DungeonBuild build, IDungeonPieceSet set, DungeonShapes shapes)
		{
			this.build = build;
			this.set = set;
			this.shapes = shapes;
			plan = build.Plan;
			walk = new DungeonWalk(plan);
			random = new DungeonRandom(DungeonRandom.Mix(plan.Seed, 0x44726573));
			DungeonSettings settings = plan.Settings;
			ruin = settings != null ? Mathf.Clamp01(settings.Ruin) : 0.4f;
			scale = DungeonScale.Of(settings);
			lane = settings != null && (settings.Fits > 0f || settings.FitsWide > 0f) ? Mathf.Clamp(DungeonScale.WidthOf(settings.Fits, settings.FitsWide) * 0.5f / scale + 0.06f, Lane, 1.16f) : Lane;
			bossWide = settings != null && settings.BossFits > 0f ? DungeonScale.WidthOf(settings.BossFits) / scale : 0f;
		}

		/// <summary>Furnishes the rooms, each from its own kit, into <see cref="DungeonBuild.Props"/> and <see cref="DungeonBuild.Marks"/>.</summary>
		/// <param name="shapes">Of the same plan and kits, when the caller has them.</param>
		public static DungeonDressing Dress(DungeonBuild build, IDungeonPieceSet set, DungeonShapes shapes = null)
		{
			var dressing = new DungeonDressing(build, set, shapes ?? new DungeonShapes(build.Plan, set));
			dressing.Run();
			return dressing;
		}

		/// <summary>Whether something hangs on a wall or stands against it.</summary>
		public bool Uses(Cell cell, int side) => used.Contains((cell, side));

		private void Run()
		{
			Obstacles();
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				Landmark(landmark);
			}
			foreach (DungeonFlame flame in build.Flames)
			{
				Cell c = CellOf(flame.Position);
				if (flame.Trap || flame.Glow || flame.Standing && shapes.LandmarkAt(c, out _))
				{
					continue;
				}
				if (flame.Standing)
				{
					Vector3 foot = flame.Position;
					foot.y = shapes.Ground(c).y;
					foot = Settled(c, foot, BowlHalf, BowlHalf);
					int kit = plan.KitAt(c);
					// A corner has a metre for it beside the ways through.
					Measure size = set.Furnishing(kit, "Brazier") ?? new Measure { Width = 1f, Depth = 1f };
					float scale = Mathf.Min(1f, 1f / Mathf.Max(size.Width, size.Depth));
					Take(foot, 0.5f, 0.5f);
					build.Props.Add(new DungeonProp { Piece = "Brazier", Variant = Pick(kit, "Brazier"), Space = flame.Space, Kit = kit, Position = foot, Facing = Vector3.back, Scale = scale });
				}
				else
				{
					Vector3 plate = flame.Position - flame.Facing * 0.34f - Vector3.up * 0.42f;
					int kit = plan.KitAt(c);
					used.Add((c, SideOf(-flame.Facing)));
					build.Props.Add(new DungeonProp { Piece = "WallTorch", Variant = Pick(kit, "WallTorch"), Space = flame.Space, Kit = kit, Position = plate, Facing = flame.Facing, Scale = 1f, Soft = true });
				}
			}
			for (int i = 0; i < plan.Doors.Count; i++)
			{
				DungeonDoor door = plan.Doors[i];
				if (door.Kind == EdgeKind.OneWay)
				{
					// On the wall beside it, on the side it opens from.
					Vector3 right = Sides.Right(door.Side), outward = Sides.Out(door.Side);
					Mark(DungeonMarkKind.Lever, plan[door.From].Space, shapes.Ground(door.From) + outward * (Half - Mount(door.From)) + right * 1.78f + Vector3.up * 1.25f, -outward, i);
				}
			}
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Rubble && plan[c].Use == CellUse.Floor)
				{
					Rubble(c);
				}
			}
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.IsRoom)
				{
					Room(space);
				}
				else
				{
					Corridor(space);
				}
			}
			if (scale > 1.4f)
			{
				foreach (DungeonSpace space in plan.Spaces)
				{
					Strays(space);
				}
			}
		}

		/// <summary>Keeps the floor clear round everything the plan itself puts into a room.</summary>
		private void Obstacles()
		{
			foreach (DungeonPier pier in plan.Piers)
			{
				for (int y = shapes.Storeys(pier) - 1; y >= 0; y--)
				{
					Take(DungeonShapes.Foot(pier.Corner.Up(y)), DungeonMesher.HalfPier, DungeonMesher.HalfPier);
				}
			}
			foreach (Cell c in plan.AllCells())
			{
				for (int side = 0; side < 2; side++)
				{
					if (plan[c][side] == EdgeKind.Low)
					{
						const float half = DungeonMesher.LowWall * 0.5f + 0.05f;
						Take(DungeonPlan.World(c) + Sides.Out(side) * Half, side == 0 ? Half - 0.01f : half, side == 0 ? half : Half - 0.01f);
					}
				}
			}
		}

		/// <summary>
		/// Stands a landmark in its cell, against the wall behind it where there is one: as large as it is asked to be, and no
		/// larger than leaves its neighbours' floor and the ceiling free. A kit without it has something like it.
		/// </summary>
		private void Landmark(DungeonLandmark landmark)
		{
			Cell c = landmark.Cell;
			int side = landmark.Side & 3, back = Sides.Back(side), kit = plan.KitAt(c);
			if (DungeonLifts.Is(landmark))
			{
				// It is no furniture: the building stands it up (DungeonPillars). Nothing hangs where it passes.
				for (int up = 0; up <= DungeonLifts.MostStoreys; up++)
				{
					for (int k = 0; k < 4; k++)
					{
						used.Add((c.Up(up), k));
					}
				}
				return;
			}
			if (DungeonAddOn.IsOwned(plan, landmark))
			{
				return;
			}
			string piece = null;
			Measure size = default;
			foreach (string name in Stands(landmark.Piece))
			{
				if (set.Furnishing(kit, name) is Measure any && any.Width > 0f && any.Depth > 0f)
				{
					piece = name;
					size = any;
					break;
				}
			}
			if (piece == null)
			{
				return;
			}
			int variant = Pick(kit, piece);
			size = size.Of(variant);
			bool piers = false;
			for (int k = 0; k < 4; k++)
			{
				piers |= shapes.PierBy(c, (k & 1) != 0, k >> 1 != 0, out _);
			}
			int storeys = 1;
			while (plan[c.Up(storeys)].Space == landmark.Space && plan[c.Up(storeys)].Use == CellUse.Air)
			{
				storeys++;
			}
			float room = piers ? Size - DungeonMesher.HalfPier * 2f : Size - 2f * (DungeonMesher.StandDepth(Walls(plan, set, c)) + 0.05f);
			float high = plan.FormAt(c) == SpaceForm.Open ? 12f : storeys * DungeonPlan.StoreyHeight - DungeonMesher.Slab - 0.3f - plan[c].Rise * DungeonPlan.Quarter;
			float large = Mathf.Min(landmark.Scale > 0f ? landmark.Scale : 1f, Mathf.Min(room / Mathf.Max(size.Width, size.Depth), high / Mathf.Max(size.Height, 0.1f)));
			Vector3 at = shapes.Ground(c);
			if (shapes.Walled(c, back) && Burns(landmark.Piece) <= 0f)
			{
				at += Sides.Out(back) * Mathf.Max(0f, Half - Behind(c, back, 0f, size.Width * large, size.Height * large) - size.Depth * large * 0.5f);
			}
			at = Settled(c, at, size.Width * large * 0.4f, size.Depth * large * 0.4f);
			build.Props.Add(new DungeonProp { Piece = piece, Variant = variant, Space = landmark.Space, Kit = kit, Position = at, Facing = Sides.Out(side), Scale = large, Soft = !size.Collides });
			tops[c] = at + Vector3.up * (size.Height * large);
			for (int k = 0; k < 4; k++)
			{
				used.Add((c, k));
			}
		}

		/// <summary>The top of the landmark in a cell.</summary>
		private readonly Dictionary<Cell, Vector3> tops = new Dictionary<Cell, Vector3>();

		/// <summary>A landmark's piece and what stands in for it.</summary>
		private static IEnumerable<string> Stands(string piece)
		{
			foreach (string[] row in Grand)
			{
				if (row[0] == piece)
				{
					return row;
				}
			}
			return new[] { piece, "Statue", "StatuePlinth", "Column" };
		}

		/// <summary>Fallen stone in one or two corners of a cell: something to stand behind, beside the ways through.</summary>
		private void Rubble(Cell c)
		{
			int kit = plan.KitAt(c);
			if (!(set.Furnishing(kit, "RubblePile") is Measure any))
			{
				return;
			}
			const float half = 0.72f;
			int first = random.Range(0, 3), left = 2;
			for (int k = 0; k < 4 && left > 0; k++)
			{
				int corner = k < 2 ? first ^ k * 3 : first ^ (k == 2 ? 1 : 2);
				Vector3 at = shapes.Ground(c) + new Vector3((corner & 1) == 0 ? -(lane + half + 0.02f) : lane + half + 0.02f, 0f, corner >> 1 == 0 ? -(lane + half + 0.02f) : lane + half + 0.02f);
				if (shapes.LandmarkAt(c, out _) || shapes.IsCut(c) || !Clear(at, half, half, c) || Sunk(c, at, half, half, 0.6f))
				{
					continue;
				}
				int variant = Pick(kit, "RubblePile");
				Measure size = any.Of(variant);
				Take(at, half, half);
				at = Settled(c, at, half, half);
				build.Props.Add(new DungeonProp { Piece = "RubblePile", Variant = variant, Space = plan[c].Space, Kit = kit, Position = at, Facing = Sides.Out(random.Range(0, 3)), Scale = Mathf.Min(1.3f, half * 2f / Mathf.Max(size.Width, size.Depth, 0.1f)), Soft = !size.Collides });
				left--;
			}
		}

		/// <summary>What people left behind in a place built for giants, as large as people make it: it shows how large the rest is.</summary>
		private void Strays(DungeonSpace space)
		{
			int count = space.IsRoom ? random.Range(0, 2) : random.Chance(0.25f) ? 1 : 0;
			for (int i = 0; i < count * 3 && count > 0; i++)
			{
				Cell c = space.Floors[random.Range(0, space.Floors.Count - 1)];
				int kit = plan.KitAt(c), k = random.Range(0, 3);
				string piece = random.Pick(People);
				float aside = random.Range(0f, 0.35f);
				if (plan[c].Use != CellUse.Floor || DungeonProof.Trodden(plan, c) || !(set.Furnishing(kit, piece) is Measure any))
				{
					continue;
				}
				int variant = Pick(kit, piece);
				Measure size = any.Of(variant);
				float hx = size.Width * 0.5f / scale, hz = size.Depth * 0.5f / scale;
				float x = Half - Stand(c) - 0.06f - hx - aside, z = Half - Stand(c) - 0.06f - hz - aside;
				Vector3 at = shapes.Ground(c) + new Vector3((k & 1) == 0 ? -x : x, 0f, k >> 1 == 0 ? -z : z);
				if (!Free(at, hx, hz, c) || Sunk(c, at, hx, hz, 0.2f))
				{
					continue;
				}
				Take(at, hx, hz);
				at = Settled(c, at, hx, hz);
				build.Props.Add(new DungeonProp { Piece = piece, Variant = variant, Space = space.Id, Kit = kit, Position = at, Facing = k < 2 ? Vector3.forward : Vector3.back, Scale = 1f / scale, Soft = !size.Collides });
				count--;
			}
		}

		// ── Rooms ─────────────────────────────────────────────────────

		private void Room(DungeonSpace space)
		{
			Cell stand = walk.StandIn(space);
			List<(Cell cell, int side)> walls = Walls(space);
			int floors = space.Floors.Count;
			if (space.Key >= 0)
			{
				// Whatever else the room is: a key's room can be a champion's too. First, while there is room for it.
				Key(space, stand, walls);
			}
			switch (space.Role)
			{
				case RoomRole.Start:
					for (int k = 0; k < 4; k++)
					{
						Mark(DungeonMarkKind.Arrive, space.Id, Upon(stand, plan.Stand(stand) + new Vector3((k & 1) * 1.6f - 0.8f, 0f, (k >> 1) * 1.6f - 0.8f)), Vector3.forward, k);
					}
					WayOut(space, stand, walls);
					Fill(space, walls, Hall, 0.45f);
					break;
				case RoomRole.Boss:
					if (Wanted(space, RoomMarkKind.Boss, out Cell seat) && (bossWide <= 0f || DungeonBodies.Stands(plan, seat, plan.Settings.BossFits, 0f, scale)))
					{
						stand = seat;
					}
					else if (bossWide > 0f && DungeonBodies.Fits(plan, space, plan.Settings.BossFits, 0f, scale, out Cell lair))
					{
						stand = lair;
					}
					Mark(DungeonMarkKind.Boss, space.Id, Upon(stand, plan.Stand(stand)), Toward(space, stand), 0);
					Posted(space, stand, 4);
					if (!HasLandmark(space))
					{
						AgainstWall(space, walls, "Throne", stand, out _);
					}
					Fill(space, walls, Boss, 0.6f);
					WayOut(space, stand, walls);
					if (bossWide > Turning)
					{
						// Out from under its feet.
						Chest(space, stand, walls);
						break;
					}
					if (!Chest(space))
					{
						Mark(DungeonMarkKind.Chest, space.Id, Beside(space, stand), Vector3.back, 0);
					}
					break;
				case RoomRole.Key:
					Enemies(space, stand, floors, DungeonMarkKind.Enemies, 0.7f);
					Fill(space, walls, Rooms["Chapel"], 0.45f);
					break;
				case RoomRole.Treasure:
					Chest(space, stand, walls);
					Enemies(space, stand, floors, DungeonMarkKind.Enemies, 0.8f);
					Fill(space, walls, Hoard, 0.65f);
					break;
				case RoomRole.Secret:
					Chest(space, stand, walls);
					Fill(space, walls, Hidden, 0.5f);
					break;
				case RoomRole.MiniBoss:
					if (Wanted(space, RoomMarkKind.Boss, out Cell post))
					{
						stand = post;
					}
					Mark(DungeonMarkKind.StrongEnemy, space.Id, Upon(stand, plan.Stand(stand)), Toward(space, stand), 0);
					Enemies(space, stand, floors, DungeonMarkKind.Enemies, 0.5f);
					Chest(space, stand, walls);
					Fill(space, walls, RoomFor(space), 0.55f);
					break;
				case RoomRole.Rest:
					Middle(space, "CampfireRing", out _);
					Fill(space, walls, Camp, 0.6f);
					break;
				case RoomRole.Hub:
					Middle(space, random.Chance(0.5f) ? "Obelisk" : "Statue", out _);
					Enemies(space, stand, floors, DungeonMarkKind.Enemies, 0.7f);
					Fill(space, walls, Hall, 0.5f);
					break;
				default:
					Enemies(space, stand, floors, DungeonMarkKind.Enemies, 1f);
					string[] pieces = RoomFor(space);
					if (random.Chance(0.6f))
					{
						Middle(space, pieces[0] == "Bookcase" ? "Table" : pieces[0] == "Pew" ? "Altar" : pieces[0], out _);
					}
					Fill(space, walls, pieces, 0.6f);
					break;
			}
			if (AreaDesign.OfPreset(space.Preset) != null)
			{
				Prizes(space);
			}
			Views(space);
			if (random.Chance(ruin))
			{
				Fill(space, walls, new[] { "RubblePile", "BrokenColumn", "FallenColumn", "RubblePile" }, 0.18f);
			}
		}

		private string[] RoomFor(DungeonSpace space)
		{
			// A dungeon may say itself what its halls were for; caves and open ground stay what their kits make of them.
			List<string> own = plan.Settings?.Uses;
			IReadOnlyList<string> uses = own != null && own.Count > 0 && space.Form == SpaceForm.Built ? own : set.Uses(space.Kit);
			string use = random.Pick(uses != null && uses.Count > 0 ? uses : Plain);
			return Rooms.TryGetValue(use, out string[] pieces) ? pieces : Rooms["Store"];
		}

		private void Corridor(DungeonSpace space)
		{
			List<(Cell cell, int side)> walls = Walls(space);
			Fill(space, walls, Passage, 0.1f + ruin * 0.12f);
		}

		/// <summary>The solid walls of a space with floor before them, in an order of its own.</summary>
		private List<(Cell, int)> Walls(DungeonSpace space)
		{
			var walls = new List<(Cell, int)>();
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Space != space.Id || s.Use != CellUse.Floor || s.Wet || shapes.Kept(c))
				{
					continue;
				}
				for (int side = 0; side < 4; side++)
				{
					if (shapes.Walled(c, side))
					{
						walls.Add((c, side));
					}
				}
			}
			random.Shuffle(walls);
			return walls;
		}

		private void Fill(DungeonSpace space, List<(Cell cell, int side)> walls, string[] pieces, float share)
		{
			int wanted = Mathf.RoundToInt(walls.Count * share);
			for (int i = 0; i < walls.Count && wanted > 0; i++)
			{
				string piece = random.Pick(pieces);
				if (Against(space, walls[i].cell, walls[i].side, piece, out _) || shapes.Rock(walls[i].cell) != null && Before(space, walls[i].cell, walls[i].side, piece))
				{
					wanted--;
				}
			}
		}

		/// <summary>Stands a piece free on the floor before rock that leaves it no place at the wall, beside the ways through.</summary>
		private bool Before(DungeonSpace space, Cell cell, int side, string piece)
		{
			int kit = plan.KitAt(cell);
			if (!(set.Furnishing(kit, piece) is Measure any) || space.Role == RoomRole.Boss && bossWide > Turning)
			{
				return false;
			}
			int variant = Pick(kit, piece);
			Measure size = any.Of(variant);
			bool turned = side == 1 || side == 3;
			float hx = turned ? size.Depth * 0.5f : size.Width * 0.5f, hz = turned ? size.Width * 0.5f : size.Depth * 0.5f;
			if (!shapes.Walled(cell, side, size.Height))
			{
				return false;
			}
			Vector3 outward = Sides.Out(side), right = Sides.Right(side);
			float out_ = lane + size.Depth * 0.5f + 0.03f, across = lane + size.Width * 0.5f + 0.03f;
			if (Mathf.Max(out_ + size.Depth * 0.5f, across + size.Width * 0.5f) > Half)
			{
				return false;
			}
			int first = random.Range(0, 1);
			for (int k = 0; k < 2; k++)
			{
				Vector3 at = shapes.Ground(cell) + outward * out_ + right * ((k ^ first) == 0 ? -across : across);
				if (Free(at, hx, hz, cell) && !Sunk(cell, at, hx, hz, 0.15f))
				{
					Stand(space, kit, piece, variant, size, at, -outward, hx, hz);
					return true;
				}
			}
			return false;
		}

		private void Enemies(DungeonSpace space, Cell stand, int floors, DungeonMarkKind kind, float share)
		{
			int count = Mathf.Clamp(Mathf.RoundToInt(floors / 4f * share), 1, 6);
			count -= Posted(space, stand, count);
			if (count <= 0)
			{
				return;
			}
			List<Cell> foes = Wanted(space, RoomMarkKind.Foe);
			random.Shuffle(foes);
			for (int i = 0; i < foes.Count && count > 0; i++)
			{
				// Shared out over the places the room has for them.
				int here = Mathf.Max(1, count / Mathf.Max(1, foes.Count - i));
				Pack(space, foes[i], kind, here);
				count -= here;
			}
			if (foes.Count == 0)
			{
				Pack(space, stand, kind, count);
			}
		}

		/// <summary>So many creatures on the level floor round a cell.</summary>
		private void Pack(DungeonSpace space, Cell stand, DungeonMarkKind kind, int count)
		{
			Vector3 at = plan.Stand(stand);
			Vector2 area = new Vector2(2f, 2f);
			if (count > 1)
			{
				Level(stand, out Vector3 middle, out area);
				at = middle;
			}
			build.Marks.Add(new DungeonMark { Kind = kind, Space = space.Id, Count = count, Index = space.Zone, Facing = Toward(space, stand), Position = at, Area = area });
		}

		/// <summary>
		/// The floor round a cell, up to three cells each way, with no edge, wall, water, pier or landmark on it: where several
		/// can stand about without one of them falling off.
		/// </summary>
		private void Level(Cell from, out Vector3 middle, out Vector2 area)
		{
			var low = new int[4];
			if (plan[from].Use != CellUse.Floor || shapes.IsCut(from))
			{
				middle = plan.Stand(from);
				area = new Vector2(1f, 1f);
				return;
			}
			for (bool grew = true; grew;)
			{
				grew = false;
				for (int side = 0; side < 4; side++)
				{
					// North and south make up one way, east and west the other.
					if (low[side] + low[side + 2 & 3] >= 2 || !Row(side))
					{
						continue;
					}
					low[side]++;
					grew = true;
				}
			}
			bool Row(int side)
			{
				int left = side + 3 & 3, right = side + 1 & 3;
				for (int i = -low[left]; i <= low[right]; i++)
				{
					Cell c = from.Step(side, low[side]).Step(right, i), n = c.Step(side);
					CellState s = plan[n];
					if (plan[c][side] != EdgeKind.Open || s.Use != CellUse.Floor || s.Space != plan[from].Space || s.Rise != plan[from].Rise || s.Wet || s.Cut != CellCut.None || shapes.LandmarkAt(n, out _))
					{
						return false;
					}
					if (i > -low[left] && (plan[n][left] != EdgeKind.Open || PierBetween(c, side, left)))
					{
						return false;
					}
				}
				return true;
			}
			bool PierBetween(Cell c, int side, int left) => shapes.PierBy(c, Sides.X[side] + Sides.X[left] > 0, Sides.Z[side] + Sides.Z[left] > 0, out _);
			middle = shapes.Ground(from) + new Vector3((low[1] - low[3]) * Half, 0f, (low[0] - low[2]) * Half);
			area = new Vector2(Mathf.Max(2f, (low[1] + low[3]) * Size), Mathf.Max(2f, (low[0] + low[2]) * Size));
		}

		/// <summary>The guards and the watchers a room's preset asks for, no more than so many; returns how many there are.</summary>
		private int Posted(DungeonSpace space, Cell stand, int most)
		{
			int count = 0;
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				if (mark.Space != space.Id || count >= most || mark.Cell == stand || mark.Kind != RoomMarkKind.Guard && mark.Kind != RoomMarkKind.Lookout)
				{
					continue;
				}
				bool watches = mark.Kind == RoomMarkKind.Lookout;
				Vector3 at = plan.Stand(mark.Cell), over = plan.Stand(stand) - at;
				over.y = 0f;
				build.Marks.Add(new DungeonMark
				{
					// A watcher looks over the middle of the room, a guard to the way in.
					Kind = watches ? DungeonMarkKind.Lookout : DungeonMarkKind.Enemies, Space = space.Id, Count = 1, Index = space.Zone, Position = at, Area = new Vector2(1f, 1f),
					Facing = watches && over.sqrMagnitude > 0.1f ? over.normalized : Toward(space, mark.Cell),
				});
				count++;
			}
			return count;
		}

		/// <summary>The places a room's preset has for something.</summary>
		private List<Cell> Wanted(DungeonSpace space, RoomMarkKind kind)
		{
			var cells = new List<Cell>();
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				if (mark.Space == space.Id && mark.Kind == kind)
				{
					cells.Add(mark.Cell);
				}
			}
			return cells;
		}

		private bool Wanted(DungeonSpace space, RoomMarkKind kind, out Cell cell)
		{
			List<Cell> cells = Wanted(space, kind);
			cell = cells.Count > 0 ? cells[0] : default;
			return cells.Count > 0;
		}

		private bool HasLandmark(DungeonSpace space) => plan.Landmarks.Exists(landmark => landmark.Space == space.Id && !DungeonLifts.Is(landmark));

		/// <summary>How many chests a great area has at the most, besides the one its role brings.</summary>
		private const int MostPrizes = 6;

		/// <summary>
		/// A chest wherever a great area has a place for one and none stands yet: on the stones one has to leap to, at the top of
		/// its towers, in its crypts.
		/// </summary>
		private void Prizes(DungeonSpace space)
		{
			List<Cell> cells = Wanted(space, RoomMarkKind.Chest);
			// The courses come last in the plan and are worth the most.
			cells.Reverse();
			int left = MostPrizes;
			foreach (Cell cell in cells)
			{
				if (build.Marks.Exists(mark => mark.Kind == DungeonMarkKind.Chest && mark.Space == space.Id && CellOf(mark.Position) == cell))
				{
					continue;
				}
				if (left-- <= 0)
				{
					// Somebody got here before, and no further.
					InCorner(space, cell, random.Pick(Hidden), Sides.Out(random.Range(0, 3)));
					continue;
				}
				bool stands = false;
				for (int side = 0; side < 4 && !stands; side++)
				{
					stands = shapes.Walled(cell, side, 1.5f) && ChestAt(space, cell, side);
				}
				if (!stands)
				{
					Mark(DungeonMarkKind.Chest, space.Id, Corner(cell, 0.6f, out Vector3 at) ? at : plan.Stand(cell), Toward(space, cell), 0);
				}
			}
		}

		/// <summary>A seat that looks out over the room, and a fire beside it, wherever one is to stop and look.</summary>
		private void Views(DungeonSpace space)
		{
			foreach (Cell cell in Wanted(space, RoomMarkKind.View))
			{
				Vector3 out_ = space.CentreCells * Size - DungeonPlan.World(cell);
				int side = Mathf.Abs(out_.x) > Mathf.Abs(out_.z) ? out_.x > 0f ? 1 : 3 : out_.z > 0f ? 0 : 2;
				InCorner(space, cell, "Bench", Sides.Out(side));
				if (InCorner(space, cell, "Brazier", Sides.Out(side)))
				{
					// Lit, as every bowl is.
					DungeonProp bowl = build.Props[build.Props.Count - 1];
					build.Flames.Add(new DungeonFlame { Space = space.Id, Standing = true, Colour = DungeonPlacer.Firelight * set.Fire(bowl.Kit), Reach = 11f, Position = bowl.Position + Vector3.up * Burns("Brazier") });
				}
			}
		}

		/// <summary>Stands a piece in a clear corner of a cell.</summary>
		private bool InCorner(DungeonSpace space, Cell cell, string piece, Vector3 facing)
		{
			int kit = plan.KitAt(cell);
			if (!(set.Furnishing(kit, piece) is Measure any))
			{
				return false;
			}
			int variant = Pick(kit, piece);
			Measure size = any.Of(variant);
			float room = Mathf.Max(size.Width, size.Depth) * 0.5f;
			if (Mathf.Max(1.35f, lane + room + 0.02f) + room <= Half && Corner(cell, room, out Vector3 at))
			{
				build.Props.Add(new DungeonProp { Piece = piece, Variant = variant, Space = space.Id, Kit = kit, Position = at, Facing = facing, Scale = 1f, Soft = !size.Collides });
				return true;
			}
			return false;
		}

		/// <summary>A chest where the room's preset has a place for one: against a wall of that cell, or in one of its corners.</summary>
		private bool Chest(DungeonSpace space)
		{
			foreach (Cell cell in Wanted(space, RoomMarkKind.Chest))
			{
				for (int side = 0; side < 4; side++)
				{
					if (shapes.Walled(cell, side, 1.5f) && ChestAt(space, cell, side))
					{
						return true;
					}
				}
				if (Corner(cell, 0.6f, out Vector3 at))
				{
					Mark(DungeonMarkKind.Chest, space.Id, at, Toward(space, cell), 0);
					return true;
				}
			}
			return false;
		}

		private bool ChestAt(DungeonSpace space, Cell cell, int side)
		{
			Vector3 at = shapes.Ground(cell) + Sides.Out(side) * (Half - Behind(cell, side, 0f, 1.3f, 1f) + Off - 0.65f);
			if (!Clear(at, 0.75f, 0.75f, cell) || shapes.LandmarkAt(cell, out _) || shapes.IsCut(cell))
			{
				return false;
			}
			Take(at, 0.75f, 0.75f);
			at = Settled(cell, at, 0.6f, 0.6f);
			used.Add((cell, side));
			Mark(DungeonMarkKind.Chest, space.Id, at, -Sides.Out(side), 0);
			return true;
		}

		private void Chest(DungeonSpace space, Cell stand, List<(Cell cell, int side)> walls)
		{
			if (Chest(space))
			{
				return;
			}
			foreach ((Cell cell, int side) in walls)
			{
				if (!shapes.Kept(cell) && ChestAt(space, cell, side))
				{
					return;
				}
			}
			Mark(DungeonMarkKind.Chest, space.Id, Beside(space, stand), Vector3.back, 0);
		}

		/// <summary>The lock's key: an altar in the middle, or at a wall, or on any clear floor, with the seal over it.</summary>
		private void Key(DungeonSpace space, Cell stand, List<(Cell cell, int side)> walls)
		{
			Vector3 facing = Vector3.back;
			if (Wanted(space, RoomMarkKind.Key, out Cell wanted))
			{
				if (tops.TryGetValue(wanted, out Vector3 over))
				{
					// On the landmark itself, where a hand still reaches it.
					over.y = Mathf.Min(over.y, shapes.Ground(wanted).y + 1.4f);
					Mark(DungeonMarkKind.Key, space.Id, over, Toward(space, wanted), space.Key);
					return;
				}
				if (set.Furnishing(space.Kit, "StatuePlinth") is Measure plinth && Corner(wanted, Mathf.Max(plinth.Width, plinth.Depth) * 0.5f, out Vector3 foot))
				{
					facing = Toward(space, wanted);
					Vector3 straight = Mathf.Abs(facing.x) > Mathf.Abs(facing.z) ? new Vector3(facing.x > 0f ? 1f : -1f, 0f, 0f) : new Vector3(0f, 0f, facing.z > 0f ? 1f : -1f);
					int variant = Pick(space.Kit, "StatuePlinth");
					build.Props.Add(new DungeonProp { Piece = "StatuePlinth", Variant = variant, Space = space.Id, Kit = space.Kit, Position = foot, Facing = straight, Scale = 1f, Soft = !plinth.Collides });
					Mark(DungeonMarkKind.Key, space.Id, foot + Vector3.up * plinth.Of(variant).Height, facing, space.Key);
					return;
				}
			}
			if (!Middle(space, "StatuePlinth", out Vector3 at) && !AgainstWall(space, walls, "StatuePlinth", stand, out at, out facing))
			{
				// The middle of the room last: a champion may stand there.
				at = Beside(space, stand, true);
			}
			float top = set.Furnishing(space.Kit, "StatuePlinth")?.Height ?? 1f;
			Mark(DungeonMarkKind.Key, space.Id, at + Vector3.up * top, facing, space.Key);
		}

		/// <summary>
		/// The way out: the arch the entrance's daylight comes in by where the plan has one, else an arch against a wall that has
		/// the room for it, else in the middle of the floor by one.
		/// </summary>
		private void WayOut(DungeonSpace space, Cell stand, List<(Cell cell, int side)> walls)
		{
			DungeonGate? gate = space.Role == RoomRole.Start ? DungeonGate.Of(plan) : null;
			if (gate != null)
			{
				Vector3 out_ = Sides.Out(gate.Value.Side);
				Mark(DungeonMarkKind.WayOut, space.Id, gate.Value.Sill - out_ * (DungeonMesher.HalfWall + 0.1f), -out_, 0);
				return;
			}
			Measure size = set.Furnishing(space.Kit, "PortalArch") ?? new Measure { Width = 4f, Depth = 1f, Height = 4f };
			float scale = Mathf.Min(1f, 3.9f / size.Width, 4f / size.Height);
			float depth = size.Depth * scale;
			// On the floor one arrives or fights on before a gallery over it: nobody should have to look for it.
			for (int pass = 0; pass < 4; pass++)
			{
				foreach ((Cell cell, int side) in walls)
				{
					if (cell == stand || pass % 2 == 0 && Doors(cell) > 0 || pass < 2 != (cell.Y == stand.Y))
					{
						continue;
					}
					Vector3 outward = Sides.Out(side), at = shapes.Ground(cell) + outward * (Half - Behind(cell, side, 0f, size.Width * scale, size.Height * scale) - depth * 0.5f);
					bool turned = Mathf.Abs(outward.x) > 0.5f;
					if (!shapes.Walled(cell, side, size.Height * scale) || !Free(at, turned ? depth * 0.5f : size.Width * scale * 0.5f, turned ? size.Width * scale * 0.5f : depth * 0.5f, cell))
					{
						continue;
					}
					Take(at, turned ? depth * 0.5f : size.Width * scale * 0.5f, turned ? size.Width * scale * 0.5f : depth * 0.5f);
					at = Settled(cell, at, turned ? depth * 0.5f : size.Width * scale * 0.5f, turned ? size.Width * scale * 0.5f : depth * 0.5f);
					build.Props.Add(new DungeonProp { Piece = "PortalArch", Variant = 0, Space = space.Id, Kit = space.Kit, Position = at, Facing = -outward, Scale = scale });
					used.Add((cell, side));
					Mark(DungeonMarkKind.WayOut, space.Id, at, -outward, space.Role == RoomRole.Boss ? 1 : 0);
					return;
				}
			}
			Mark(DungeonMarkKind.WayOut, space.Id, Beside(space, stand), Vector3.back, space.Role == RoomRole.Boss ? 1 : 0);
		}

		private int Doors(Cell c)
		{
			int n = 0;
			for (int side = 0; side < 4; side++)
			{
				EdgeKind kind = plan[c][side];
				n += kind == EdgeKind.Arch || kind == EdgeKind.Locked || kind == EdgeKind.OneWay || kind == EdgeKind.Secret ? 1 : 0;
			}
			return n;
		}

		// ── Placing ───────────────────────────────────────────────────

		private bool AgainstWall(DungeonSpace space, List<(Cell cell, int side)> walls, string piece, Cell farFrom, out Vector3 at) => AgainstWall(space, walls, piece, farFrom, out at, out _);

		/// <summary>Stands a piece against the wall farthest from a cell that has room for it.</summary>
		private bool AgainstWall(DungeonSpace space, List<(Cell cell, int side)> walls, string piece, Cell farFrom, out Vector3 at, out Vector3 facing)
		{
			// Farthest first, equals in the order they came: a sort that keeps no such order differs between runtimes.
			var order = new List<(Cell cell, int side)>(walls.Count);
			foreach ((Cell cell, int side) wall in walls)
			{
				int to = order.Count;
				while (to > 0 && Far(order[to - 1].cell) < Far(wall.cell))
				{
					to--;
				}
				order.Insert(to, wall);
			}
			int Far(Cell c) => Mathf.Abs(c.X - farFrom.X) + Mathf.Abs(c.Z - farFrom.Z) - Doors(c) * 10;
			foreach ((Cell cell, int side) in order)
			{
				if (Against(space, cell, side, piece, out at))
				{
					facing = -Sides.Out(side);
					return true;
				}
			}
			at = default;
			facing = Vector3.back;
			return false;
		}

		private bool Against(DungeonSpace space, Cell cell, int side, string piece, out Vector3 at)
		{
			at = default;
			int kit = plan.KitAt(cell);
			if (!(set.Furnishing(kit, piece) is Measure any))
			{
				return false;
			}
			int variant = Pick(kit, piece);
			Measure size = any.Of(variant);
			if (size.Height > DungeonPlan.StoreyHeight - DungeonMesher.Slab - 0.35f)
			{
				return false;
			}
			if (space.Role == RoomRole.Boss && bossWide > Turning && size.Depth > Shallow)
			{
				return false;
			}
			if (!shapes.Walled(cell, side, size.Height))
			{
				// Raised so far that it would stand before what is on the storey over it.
				return false;
			}
			Vector3 outward = Sides.Out(side), right = Sides.Right(side);
			float slack = Half - Mathf.Max(DungeonMesher.HalfPost, Stand(cell)) - 0.05f - size.Width * 0.5f;
			if (slack < 0f)
			{
				return false;
			}
			bool turned = side == 1 || side == 3;
			float hx = turned ? size.Depth * 0.5f : size.Width * 0.5f, hz = turned ? size.Width * 0.5f : size.Depth * 0.5f;
			// Rock leaves less room in one place than in the next.
			bool stands = false;
			for (int tries = shapes.Rock(cell) != null ? 4 : 1; tries > 0 && !stands; tries--)
			{
				float across = slack > 0.3f ? random.Range(-slack, slack) : 0f;
				at = shapes.Ground(cell) + outward * (Half - Behind(cell, side, across, size.Width, size.Height) - size.Depth * 0.5f) + right * across;
				stands = Free(at, hx, hz, cell);
			}
			if (!stands)
			{
				return false;
			}
			used.Add((cell, side));
			Stand(space, kit, piece, variant, size, at, -outward, hx, hz);
			return true;
		}

		/// <summary>Stands a piece where four floor cells of a room meet, as near its middle as there is a place.</summary>
		private bool Middle(DungeonSpace space, string piece, out Vector3 at)
		{
			at = default;
			if (HasLandmark(space) || !(set.Furnishing(space.Kit, piece) is Measure any))
			{
				return false;
			}
			int variant = Pick(space.Kit, piece);
			Measure size = any.Of(variant);
			if (size.Height > DungeonPlan.StoreyHeight - DungeonMesher.Slab - 0.2f)
			{
				return false;
			}
			float hx = size.Width * 0.5f, hz = size.Depth * 0.5f, best = float.MaxValue;
			if (Mathf.Max(hx, hz) > Half - lane)
			{
				return false;
			}
			for (int z = space.MinZ + 1; z < space.MinZ + space.SizeZ; z++)
			{
				for (int x = space.MinX + 1; x < space.MinX + space.SizeX; x++)
				{
					var here = new Vector3(x * Size, space.Level * DungeonPlan.StoreyHeight, z * Size);
					var corner = new Cell(x, space.Level, z);
					here.y += plan[corner].Rise * DungeonPlan.Quarter;
					bool open = !build.Pillars.Exists(p => (p - here).sqrMagnitude < 1f) && !shapes.PierBy(corner, false, false, out _);
					for (int k = 0; k < 4 && open; k++)
					{
						var c = new Cell(x - (k & 1), space.Level, z - (k >> 1));
						CellState s = plan[c];
						// The two sides of the cell that meet here are open floor too.
						open = s.Use == CellUse.Floor && s.Space == space.Id && s.Rise == plan[corner].Rise && !s.Wet && !shapes.Kept(c)
							&& s[(k & 1) == 1 ? 1 : 3] == EdgeKind.Open && s[k >> 1 == 1 ? 0 : 2] == EdgeKind.Open;
					}
					float d = Mathf.Abs(x - space.MinX - space.SizeX * 0.5f) + Mathf.Abs(z - space.MinZ - space.SizeZ * 0.5f);
					if (open && d < best)
					{
						best = d;
						at = here;
					}
				}
			}
			if (best == float.MaxValue)
			{
				return false;
			}
			Stand(space, space.Kit, piece, variant, size, at, Vector3.back, hx, hz);
			return true;
		}

		private void Stand(DungeonSpace space, int kit, string piece, int variant, in Measure size, Vector3 at, Vector3 facing, float hx, float hz)
		{
			Take(at, hx, hz);
			build.Props.Add(new DungeonProp { Piece = piece, Variant = variant, Space = space.Id, Kit = kit, Position = Settled(CellOf(at + new Vector3(0.01f, 0f, 0.01f)), at, hx, hz), Facing = facing, Scale = 1f, Soft = !size.Collides });
		}

		private int Pick(int kit, string piece)
		{
			int n = set.Furnishing(kit, piece)?.Variants ?? 1;
			return random.Range(0, Mathf.Max(0, n - 1));
		}

		/// <summary>How far in from a cell's side the back of something against its wall is.</summary>
		private float Behind(Cell cell, int side, float along, float width, float height)
		{
			return shapes.Rock(cell) is SculptGround rock ? rock.Face(cell, side, along, width, 0.25f, Mathf.Clamp(height * 0.85f, 0.25f, 3f)) : Stand(cell) + Off;
		}

		/// <summary>Whether a box on the floor of a cell would be more than so deep in rock.</summary>
		private bool Sunk(Cell cell, Vector3 at, float hx, float hz, float most) => shapes.Rock(cell) is SculptGround rock && rock.Buried(cell, at, hx, hz) > most;

		/// <summary>A place on a cell's floor, on the ground as it lies there.</summary>
		private Vector3 Settled(Cell cell, Vector3 at, float hx, float hz) => shapes.Rock(cell) is SculptGround rock ? at + Vector3.up * rock.Settle(cell, at, hx, hz) : at;

		/// <summary>Where a body is put down on a cell's floor: beside any rock that is in the way, over whatever ground lies there.</summary>
		private Vector3 Upon(Cell cell, Vector3 at)
		{
			if (!(shapes.Rock(cell) is SculptGround rock))
			{
				return at;
			}
			at = rock.Free(cell, at, 0.45f);
			return at + Vector3.up * rock.Over(cell, at, 0.45f);
		}

		private float Mount(Cell cell) => DungeonMesher.MountDepth(Walls(plan, set, cell));
		private float Stand(Cell cell) => DungeonMesher.StandDepth(Walls(plan, set, cell));

		/// <summary>What the walls round a cell are made as: under the sky the edges of open ground, else whatever the cell's kit builds.</summary>
		internal static SpaceForm Walls(DungeonPlan plan, IDungeonPieceSet set, Cell cell)
		{
			if (plan.FormAt(cell) == SpaceForm.Open)
			{
				return SpaceForm.Open;
			}
			// A kit for open ground has its roofed rooms from the built one.
			return set.Form(plan.KitAt(cell)) == SpaceForm.Cave ? SpaceForm.Cave : SpaceForm.Built;
		}

		private static int SideOf(Vector3 outward) => outward.z > 0.5f ? 0 : outward.x > 0.5f ? 1 : outward.z < -0.5f ? 2 : 3;

		/// <summary>Whether a box on the floor of a cell is clear of its ways through and of everything already there.</summary>
		/// <param name="soft">It stops nobody: large bodies may brush through it.</param>
		public bool Free(Vector3 at, float hx, float hz, Cell cell, bool soft = false)
		{
			return !shapes.Kept(cell) && Clear(at, hx, hz, cell, soft);
		}

		private bool Clear(Vector3 at, float hx, float hz, Cell cell, bool soft = false)
		{
			float lane = soft ? Lane : this.lane;
			Vector3 middle = DungeonPlan.World(cell);
			float x0 = at.x - hx - middle.x, x1 = at.x + hx - middle.x, z0 = at.z - hz - middle.z, z1 = at.z + hz - middle.z;
			if (x0 < lane && x1 > -lane && z0 < lane && z1 > -lane || shapes.Askew(cell, at, hx, hz))
			{
				return false;
			}
			for (int side = 0; side < 4; side++)
			{
				if (plan[cell][side] == EdgeKind.Wall || plan[cell][side] == EdgeKind.Window || plan[cell][side] == EdgeKind.Vista || plan[cell][side] == EdgeKind.Rail || plan[cell][side] == EdgeKind.Low)
				{
					continue;
				}
				// The lane from the middle out through this side.
				bool eastWest = side == 1 || side == 3;
				float from = Sides.X[side] + Sides.Z[side] > 0 ? 0f : -Half, to = from + Half;
				if (eastWest ? z0 < lane && z1 > -lane && x0 < to && x1 > from : x0 < lane && x1 > -lane && z0 < to && z1 > from)
				{
					return false;
				}
			}
			if (taken.TryGetValue(cell, out List<Rect> boxes))
			{
				var mine = new Rect(at.x - hx - 0.12f, at.z - hz - 0.12f, hx * 2f + 0.24f, hz * 2f + 0.24f);
				foreach (Rect box in boxes)
				{
					if (box.Overlaps(mine))
					{
						return false;
					}
				}
			}
			return true;
		}

		/// <summary>Keeps a box of floor for something.</summary>
		public void Take(Vector3 at, float hx, float hz)
		{
			// In every cell it touches.
			for (int k = 0; k < 4; k++)
			{
				Cell c = CellOf(at + new Vector3((k & 1) == 0 ? -hx : hx, 0.01f, k >> 1 == 0 ? -hz : hz));
				if (!taken.TryGetValue(c, out List<Rect> list))
				{
					taken.Add(c, list = new List<Rect>());
				}
				list.Add(new Rect(at.x - hx, at.z - hz, hx * 2f, hz * 2f));
			}
		}

		private void Mark(DungeonMarkKind kind, int space, Vector3 at, Vector3 facing, int index)
		{
			build.Marks.Add(new DungeonMark { Kind = kind, Space = space, Position = at, Facing = facing, Index = index, Count = 1, Area = new Vector2(1f, 1f) });
		}

		/// <summary>
		/// A clear spot of a room's floor off every way through it, in a cell or, where nothing is free there, in the room's
		/// others; kept from then on. With <paramref name="away"/> the cell itself comes last.
		/// </summary>
		private Vector3 Beside(DungeonSpace space, Cell cell, bool away = false)
		{
			const float room = 0.4f;
			var cells = new List<Cell>(space.Floors.Count + 1);
			foreach (Cell c in space.Floors)
			{
				if (c != cell && plan[c].Use == CellUse.Floor && !shapes.IsCut(c) && !shapes.LandmarkAt(c, out _))
				{
					cells.Add(c);
				}
			}
			cells.Insert(away ? cells.Count : 0, cell);
			// Second time round even where someone lands or climbs: the corners of a cell are off that too.
			for (int pass = 0; pass < 2; pass++)
			{
				foreach (Cell c in cells)
				{
					if ((pass == 1 || !shapes.Kept(c)) && Corner(c, room, out Vector3 at))
					{
						return at;
					}
				}
			}
			return plan.Stand(cell);
		}

		/// <summary>A clear corner of a cell for something of so many metres' half width, off every way through it; kept from then on.</summary>
		private bool Corner(Cell c, float room, out Vector3 at)
		{
			float off = Mathf.Max(1.35f, lane + room + 0.02f);
			for (int k = 0; k < 4 && !shapes.IsCut(c) && !shapes.LandmarkAt(c, out _); k++)
			{
				at = shapes.Ground(c) + new Vector3((k & 1) == 0 ? off : -off, 0f, k < 2 ? off : -off);
				if (Clear(at, room, room, c) && !Sunk(c, at, room, room, 0.2f))
				{
					Take(at, room, room);
					at = Settled(c, at, room, room);
					return true;
				}
			}
			at = default;
			return false;
		}

		/// <summary>The way someone waiting in a room faces: to its nearest way in.</summary>
		private Vector3 Toward(DungeonSpace space, Cell from)
		{
			Vector3 best = Vector3.back;
			float nearest = float.MaxValue;
			foreach (Cell c in space.Floors)
			{
				for (int side = 0; side < 4; side++)
				{
					EdgeKind kind = plan[c][side];
					if (kind != EdgeKind.Arch && kind != EdgeKind.Locked)
					{
						continue;
					}
					Vector3 to = DungeonPlan.World(c) + Sides.Out(side) * Half - DungeonPlan.World(from);
					to.y = 0f;
					if (to.sqrMagnitude < nearest && to.sqrMagnitude > 0.1f)
					{
						nearest = to.sqrMagnitude;
						best = to.normalized;
					}
				}
			}
			return best;
		}

		private static Cell CellOf(Vector3 p) => new Cell(Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt((p.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(p.z / Size));
	}
}
