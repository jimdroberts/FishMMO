#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The rock a dungeon is cut into, as plain data in metres from the grid's corner: a few metres thick round every room,
	/// opened where an outer wall is broken, and drawn back from every space under the open sky, whose cliffs it meets with a
	/// lip of ground. What lies flat enough wears the land's ground, the rest its rock.
	/// </summary>
	/// <remarks>
	/// Built once, when a dungeon is baked: nothing here runs in the game. Three levels of detail are taken from the same
	/// field. Their parts hang a skirt from every edge they share with a neighbour, since two neighbours may show different
	/// levels.
	/// </remarks>
	public static class DungeonCrag
	{
		/// <summary>The spacing of the finest level, metres: four to a cell, so the rock lines up with the cliffs of open ground.</summary>
		public const float Voxel = 1.25f;
		public const int Levels = 3;
		/// <summary>The side of a part, metres.</summary>
		public const float PartMetres = 40f;
		/// <summary>How far the rock goes on under the lowest floor, metres.</summary>
		public const float Foot = 42f;
		/// <summary>How far the lip reaches in over a cliff's top, metres: past the cliff's own thickness, so nothing shows between them.</summary>
		public const float LipOver = 0.36f;
		/// <summary>How far the lip hangs down in front of the cliff's top, metres.</summary>
		public const float LipDrop = 0.45f;

		private const float Size = DungeonPlan.CellSize, Storey = DungeonPlan.StoreyHeight;
		private const int Margin = 16, Threads = 6;
		/// <summary>The least rock over any wall's outside, metres: more than a voxel's half diagonal, so none shows through.</summary>
		private const float Skin = 2.2f;
		/// <summary>How far outside the edge of open ground the rock begins, behind the cliff.</summary>
		private const float Behind = 0.6f;
		/// <summary>Past here from open ground the rooms beside it keep their skin of rock; nearer, the lip covers them.</summary>
		private const float LipReach = 2.4f;
		/// <summary>How fast the rock may rise away from a rim, metres a metre.</summary>
		private const float RimSlope = 1.1f;
		/// <summary>How far from open ground the outside takes the ground of that space's kit, metres.</summary>
		private const float KitReach = 13f;

		/// <summary>What the triangles of a <see cref="Part"/> are made of: the land's own rock and ground, or a kit's, near its open ground.</summary>
		public const int LandRock = 0, LandGround = 1, KitRock = 100, KitGround = 200;

		/// <summary>One piece of the outside at one level of detail.</summary>
		public sealed class Part
		{
			/// <summary>Which piece: the same at every level.</summary>
			public int Key;
			public int Level;
			public readonly List<Vector3> Points = new List<Vector3>();
			public readonly List<Vector3> Normals = new List<Vector3>();
			public readonly List<Vector4> Tangents = new List<Vector4>();
			/// <summary>Metres along the surface, seen from the side it faces most.</summary>
			public readonly List<Vector2> Uv = new List<Vector2>();
			/// <summary>Triangles by what they are made of: <see cref="LandRock"/>, <see cref="LandGround"/>, or <see cref="KitRock"/> or <see cref="KitGround"/> and a kit's number.</summary>
			public readonly SortedDictionary<int, List<int>> Triangles = new SortedDictionary<int, List<int>>();
		}

		/// <summary>One space under the open sky, as the outside sees it: how far every column is from it, and how high its cliffs are.</summary>
		private sealed class Well
		{
			public DungeonSpace Space;
			public float Top, Bottom;
			public bool[] Over;
			public float[] Away;
		}

		/// <summary>The height of an open space's cliff tops over the grid's corner, metres.</summary>
		public static float RimOf(DungeonSpace space) => (space.Level + space.Height) * Storey;

		/// <summary>
		/// Builds the outside of a plan. <paramref name="land"/> gives the ground outside at a point, in the grid's own metres,
		/// so that rock buried under it is left out; null when there is none. Empty for a dungeon nobody can see out of.
		/// </summary>
		/// <param name="shape">The room the way in takes, for a plan that shows it.</param>
		public static List<Part> Build(DungeonPlan plan, Func<float, float, float> land = null, DungeonGateShape? shape = null)
		{
			var parts = new List<Part>();
			List<Well> wells = Wells(plan);
			DungeonGate? gate = DungeonGate.Of(plan);
			if (plan.Vistas.Count == 0 && wells.Count == 0 && gate == null)
			{
				return parts;
			}
			var field = new Field(plan, wells, gate, shape ?? DungeonGateShape.Usual);
			// With no view out, only what stands up over the rim of open ground is ever seen, and what is in front of the way in.
			float seenFrom = float.NegativeInfinity;
			if (plan.Vistas.Count == 0)
			{
				seenFrom = float.PositiveInfinity;
				foreach (Well well in wells)
				{
					seenFrom = Mathf.Min(seenFrom, well.Top - 2f);
				}
			}
			var levels = new List<Part>[Levels];
			Parallel.For(0, Levels, level => levels[level] = new Surface(field, level, land, seenFrom).Build());
			foreach (List<Part> level in levels)
			{
				parts.AddRange(level);
			}
			return parts;
		}

		/// <summary>
		/// What keeps a body with wings, or one that found a way up the cliffs, over the open ground it came from: upright boxes
		/// on the rims, from the cliffs' tops up to <paramref name="top"/>, in the grid's own metres. Nothing lies across: rain
		/// and snow have to come down.
		/// </summary>
		public static List<Bounds> Fences(DungeonPlan plan, float top)
		{
			const float thick = 0.3f;
			var fences = new List<Bounds>();
			foreach (Well well in Wells(plan))
			{
				int rim = well.Space.Level + well.Space.Height;
				bool Over(int x, int z) => x >= 0 && z >= 0 && x < plan.SizeX && z < plan.SizeZ && well.Over[z * plan.SizeX + x];
				for (int side = 0; side < 4; side++)
				{
					int ax = Sides.X[(side + 1) & 3], az = Sides.Z[(side + 1) & 3];
					bool Edge(int x, int z) => Over(x, z) && !Over(x + Sides.X[side], z + Sides.Z[side]);
					for (int i = 0; i < well.Over.Length; i++)
					{
						int x = i % plan.SizeX, z = i / plan.SizeX;
						if (!Edge(x, z) || Edge(x - ax, z - az))
						{
							continue;
						}
						// A whole straight stretch of rim at once.
						int last = 0;
						while (Edge(x + ax * (last + 1), z + az * (last + 1)))
						{
							last++;
						}
						Vector3 from = new Vector3((x + 0.5f) * Size, rim * Storey, (z + 0.5f) * Size) + Sides.Out(side) * (Size * 0.5f) - Sides.Right(side) * (Size * 0.5f + thick);
						var box = new Bounds(from, Vector3.zero);
						box.Encapsulate(from + Sides.Right(side) * ((last + 1) * Size + 2f * thick) + Sides.Out(side) * thick + Vector3.up * Mathf.Max(0f, top - rim * Storey));
						fences.Add(box);
					}
				}
			}
			return fences;
		}

		/// <summary>
		/// How high over the grid's corner something keeps the rain off below a cell's column, metres; NaN where the sky is open.
		/// Open ground over a room is that room's roof.
		/// </summary>
		public static float RoofOver(DungeonPlan plan, int x, int z)
		{
			bool under = false;
			float ground = 0f;
			for (int y = plan.SizeY - 1; y >= 0; y--)
			{
				var c = new Cell(x, y, z);
				if (plan[c].Use == CellUse.Empty)
				{
					continue;
				}
				if (plan.FormAt(c) != SpaceForm.Open)
				{
					return under ? ground : (y + 1) * Storey;
				}
				under = true;
				// Its own floor here, not the lowest of its space: a ledge of open ground can have a room under it.
				ground = y * Storey;
			}
			return float.NaN;
		}

		private static List<Well> Wells(DungeonPlan plan)
		{
			var wells = new List<Well>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.Form != SpaceForm.Open)
				{
					continue;
				}
				var well = new Well { Space = space, Top = RimOf(space), Bottom = space.Level * Storey, Over = new bool[plan.SizeX * plan.SizeZ] };
				// Its stairs too, which are no floors.
				for (int z = 0; z < plan.SizeZ; z++)
				{
					for (int x = 0; x < plan.SizeX; x++)
					{
						for (int y = space.Level; y < space.Level + space.Height; y++)
						{
							well.Over[z * plan.SizeX + x] |= plan[new Cell(x, y, z)].Space == space.Id;
						}
					}
				}
				wells.Add(well);
			}
			return wells;
		}

		// ── Where there is rock ──────────────────────────────────────

		private sealed class Field
		{
			public readonly DungeonPlan Plan;
			public readonly List<Well> Wells;
			public readonly Vector3 From;
			public readonly int Nx, Ny, Nz;
			/// <summary>How far each point is outside the rock, metres: below zero inside it.</summary>
			public readonly float[] Values;
			public readonly uint Seed;
			public readonly DungeonGate? Gate;

			private readonly DungeonGateShape shape;
			private readonly float lowest;
			private readonly List<Bounds> mouths = new List<Bounds>(), cuttings = new List<Bounds>();

			public Field(DungeonPlan plan, List<Well> wells, DungeonGate? gate, DungeonGateShape shape)
			{
				Plan = plan;
				Gate = gate;
				this.shape = shape;
				Wells = wells;
				Seed = (uint)DungeonRandom.Mix(plan.Seed, 0x726F636B);
				lowest = float.PositiveInfinity;
				var stands = new bool[plan.SizeX * plan.SizeZ];
				foreach (Cell c in plan.AllCells())
				{
					if (plan[c].Use != CellUse.Empty)
					{
						lowest = Mathf.Min(lowest, c.Y * Storey);
						stands[c.Z * plan.SizeX + c.X] = true;
					}
				}
				// On the cells' own lines, and a whole number of the coarsest level's steps.
				From = new Vector3(-Margin * Voxel, lowest - Mathf.Ceil(Foot / Size) * Size, -Margin * Voxel);
				const int coarsest = 1 << (Levels - 1);
				int Count(float metres) => (Mathf.CeilToInt(metres / Voxel) + coarsest - 1) / coarsest * coarsest + 1;
				Nx = Count(plan.SizeX * Size + 2f * Margin * Voxel);
				Ny = Count(plan.SizeY * Storey + 15f - From.y);
				Nz = Count(plan.SizeZ * Size + 2f * Margin * Voxel);
				Tunnels();
				float[] flat = Away(stands);
				foreach (Well well in wells)
				{
					well.Away = Away(well.Over);
				}
				Values = new float[Nx * Ny * Nz];
				Parallel.For(0, Nz, new ParallelOptions { MaxDegreeOfParallelism = Threads }, z =>
				{
					for (int y = 0; y < Ny; y++)
					{
						for (int x = 0; x < Nx; x++)
						{
							Values[(z * Ny + y) * Nx + x] = At(From + new Vector3(x, y, z) * Voxel, z * Nx + x, flat[z * Nx + x]);
						}
					}
				});
			}

			private float At(Vector3 p, int column, float flat)
			{
				float d, any = float.PositiveInfinity, roofed = float.PositiveInfinity;
				if (p.y < lowest - 1f)
				{
					// The foot: every column of the dungeon goes down, wider with depth.
					d = Mathf.Max(flat - DungeonOutlook.ShellMetres - (lowest - 1f - p.y) * 0.3f, -20f);
				}
				else
				{
					Distance(p, flat, out any, out roofed);
					d = any - DungeonOutlook.ShellMetres;
				}
				float near = float.PositiveInfinity;
				foreach (Well well in Wells)
				{
					near = Mathf.Min(near, well.Away[column]);
				}
				// A broader shoulder round open ground, for the ground on top of it to lie on.
				d -= 1.4f * Mathf.Clamp01((9f - near) / 6f);
				if (d < 7f && d > -7f)
				{
					// Broken faces: beds of harder rock standing out, and lumps of every size.
					float bed = Mathf.Sin(p.y * 0.9f + Noise(p * 0.03f, Seed) * 5f);
					d -= Noise(p * 0.11f, Seed + 7) * 1.6f + Noise(p * 0.27f, Seed + 13) * 0.7f + Mathf.Max(0f, bed) * 0.55f;
				}
				// What a view opens may run past another room: that room keeps a skin of rock, and so does every wall round the view.
				d = Mathf.Min(Cut(d, p, cuttings), any - Skin);
				foreach (Well well in Wells)
				{
					if (p.y >= well.Bottom - 1.5f)
					{
						// The sky over open ground: from behind its cliffs straight up to their tops, and wider from there.
						float away = well.Away[column] - Behind - Mathf.Max(0f, p.y - (well.Top - 0.6f)) / RimSlope;
						d = Mathf.Max(d, -away * 0.74f);
					}
				}
				if (near > LipReach)
				{
					d = Mathf.Min(d, roofed - Skin);
				}
				return Cut(d, p, mouths);
			}

			/// <summary>For every column of the field, how far it is from the nearest cell of the grid's floor that is picked.</summary>
			private float[] Away(bool[] picked)
			{
				var cells = new List<Vector2>();
				for (int i = 0; i < picked.Length; i++)
				{
					if (picked[i])
					{
						cells.Add(new Vector2(i % Plan.SizeX, i / Plan.SizeX) * Size);
					}
				}
				var away = new float[Nx * Nz];
				Parallel.For(0, Nz, new ParallelOptions { MaxDegreeOfParallelism = Threads }, z =>
				{
					for (int x = 0; x < Nx; x++)
					{
						float px = From.x + x * Voxel, pz = From.z + z * Voxel, best = 1e6f;
						foreach (Vector2 low in cells)
						{
							float dx = Mathf.Max(0f, Mathf.Max(low.x - px, px - low.x - Size)), dz = Mathf.Max(0f, Mathf.Max(low.y - pz, pz - low.y - Size));
							best = Mathf.Min(best, dx * dx + dz * dz);
						}
						away[z * Nx + x] = Mathf.Sqrt(best);
					}
				});
				return away;
			}

			/// <summary>
			/// How far a point is from the nearest space, and from the nearest with a roof, up to a couple of cells; the rock under
			/// a space counts as it, down to the lowest floor.
			/// </summary>
			private void Distance(Vector3 p, float flat, out float any, out float roofed)
			{
				any = roofed = flat;
				if (flat > Size * 2f)
				{
					return;
				}
				int cx = Mathf.FloorToInt(p.x / Size), cy = Mathf.FloorToInt(p.y / Storey), cz = Mathf.FloorToInt(p.z / Size);
				float nearest = Size * 2f * Size * 2f, nearestRoofed = nearest;
				for (int z = -2; z <= 2; z++)
				{
					for (int x = -2; x <= 2; x++)
					{
						float dx = Mathf.Max(0f, Mathf.Max((cx + x) * Size - p.x, p.x - (cx + x + 1) * Size));
						float dz = Mathf.Max(0f, Mathf.Max((cz + z) * Size - p.z, p.z - (cz + z + 1) * Size));
						float side = dx * dx + dz * dz;
						if (side >= nearestRoofed)
						{
							continue;
						}
						// Down from two storeys over the point: the first space's top is the nearest from above, and all under it is rock.
						bool found = false;
						for (int y = Mathf.Min(cy + 2, Plan.SizeY - 1); y >= 0; y--)
						{
							var c = new Cell(cx + x, y, cz + z);
							if (Plan[c].Use == CellUse.Empty)
							{
								continue;
							}
							float dy = Mathf.Max(0f, p.y - (y + 1) * Storey), d = side + dy * dy;
							if (!found)
							{
								nearest = Mathf.Min(nearest, d);
								found = true;
							}
							if (Plan.FormAt(c) != SpaceForm.Open)
							{
								nearestRoofed = Mathf.Min(nearestRoofed, d);
								break;
							}
						}
					}
				}
				any = Mathf.Sqrt(nearest);
				roofed = Mathf.Sqrt(nearestRoofed);
			}

			private static float Cut(float rock, Vector3 p, List<Bounds> boxes)
			{
				foreach (Bounds box in boxes)
				{
					Vector3 q = p - box.center, e = box.extents;
					rock = Mathf.Max(rock, -Mathf.Max(Mathf.Abs(q.x) - e.x, Mathf.Max(Mathf.Abs(q.y) - e.y, Mathf.Abs(q.z) - e.z)));
				}
				return rock;
			}

			/// <summary>
			/// What is cut away in front of every broken wall: the mouth, its whole width out through the rock, and the wider
			/// cutting beyond that opens the view.
			/// </summary>
			private void Tunnels()
			{
				foreach (DungeonVista vista in Plan.Vistas)
				{
					Vector3 a = DungeonPlan.World(vista.Cells[0]), b = DungeonPlan.World(vista.Cells[vista.Cells.Count - 1]);
					Vector3 outward = Sides.Out(vista.Side), right = Sides.Right(vista.Side);
					Vector3 middle = (a + b) * 0.5f + outward * (Size * 0.5f);
					float width = vista.Cells.Count * Size - 0.4f;
					int storeys = 1;
					while (Plan[vista.Cells[0].Up(storeys)].Space == vista.Space && Plan[vista.Cells[0].Up(storeys)][vista.Side] == EdgeKind.Vista)
					{
						storeys++;
					}
					float high = storeys * Storey;
					// From inside the room, so its inner end is among what is dropped.
					Add(mouths, middle, outward, right, -1.6f, Size - 0.5f, width, -0.7f, high - 0.1f);
					Add(cuttings, middle, outward, right, 2.6f, 14f, width + 4f, -3f, high + 1.5f);
					Add(cuttings, middle, outward, right, 5f, 24f, width + 14f, -7f, high + 5f);
				}
				if (Gate != null)
				{
					Vector3 sill = Gate.Value.Sill, outward = Sides.Out(Gate.Value.Side), right = Sides.Right(Gate.Value.Side);
					// Room for the way in and for the front it comes out at, with nothing hanging over the forecourt.
					float front = shape.Threshold + shape.Front + DungeonGate.Apron;
					Add(mouths, sill, outward, right, -1.6f, shape.Threshold, 2f * DungeonGate.WayHalf + 0.2f, -0.7f, Plan.FormAt(Gate.Value.Cell) == SpaceForm.Open ? 60f : DungeonGate.WayHigh + 0.1f);
					Add(cuttings, sill, outward, right, 3f, front, 2f * shape.Half, shape.Ground - 0.7f, shape.Ground + 16f);
					if (shape.Sunk)
					{
						Add(mouths, sill, outward, right, shape.Threshold - shape.PitTo, shape.Threshold - shape.PitFrom, 2f * shape.PitHalf + 0.6f, -0.7f, shape.Ground + 1f);
					}
				}

				void Add(List<Bounds> list, Vector3 at, Vector3 outward, Vector3 right, float near, float far, float width, float low, float high)
				{
					var box = new Bounds(at + outward * near - right * (width * 0.5f) + Vector3.up * low, Vector3.zero);
					box.Encapsulate(at + outward * far + right * (width * 0.5f) + Vector3.up * high);
					list.Add(box);
				}
			}

			/// <summary>How far a point is from a space, over the ground, to the nearest sample.</summary>
			public float AwayFrom(Well well, Vector3 p)
			{
				int x = Mathf.Clamp(Mathf.RoundToInt((p.x - From.x) / Voxel), 0, Nx - 1), z = Mathf.Clamp(Mathf.RoundToInt((p.z - From.z) / Voxel), 0, Nz - 1);
				return well.Away[z * Nx + x];
			}

			/// <summary>The open ground nearest a point and how far off it is, over the ground; null when there is none.</summary>
			public Well NearestWell(Vector3 p, out float away)
			{
				away = float.PositiveInfinity;
				Well nearest = null;
				foreach (Well well in Wells)
				{
					float d = AwayFrom(well, p);
					if (d < away)
					{
						away = d;
						nearest = well;
					}
				}
				return nearest;
			}
		}

		// ── Its surface ──────────────────────────────────────────────

		/// <summary>One level of detail: surface nets over the field, a vertex in every step the surface crosses and a quad over every edge it crosses.</summary>
		private sealed class Surface
		{
			private readonly Field field;
			private readonly DungeonPlan plan;
			private readonly int level, step;
			private readonly Func<float, float, float> land;
			private readonly float seenFrom;
			private readonly List<Vector3> points = new List<Vector3>();
			private readonly List<Vector3> normals = new List<Vector3>();
			/// <summary>How much of the ground lies on each point: over zero where it is flat enough to hold it.</summary>
			private readonly List<float> covered = new List<float>();
			private readonly SortedDictionary<int, Part> parts = new SortedDictionary<int, Part>();
			private readonly Dictionary<(int part, int point, int axis), int> shared = new Dictionary<(int, int, int), int>();
			private readonly Dictionary<(int, int), int> between = new Dictionary<(int, int), int>();

			public Surface(Field field, int level, Func<float, float, float> land, float seenFrom)
			{
				this.field = field;
				this.level = level;
				this.land = land;
				this.seenFrom = seenFrom;
				plan = field.Plan;
				step = 1 << level;
			}

			public List<Part> Build()
			{
				var faces = new List<(int a, int b, int c, int part)>();
				Nets(faces);
				for (int i = 0; i < points.Count; i++)
				{
					Vector3 p = points[i];
					covered.Add(normals[i].y - 0.70f + 0.16f * Noise(p * 0.19f, field.Seed + 31) + 0.07f * Noise(p * 0.55f, field.Seed + 37));
				}
				Skirts(faces);
				foreach ((int a, int b, int c, int part) in faces)
				{
					Split(a, b, c, part);
				}
				foreach (Well well in field.Wells)
				{
					Lip(well);
				}
				return new List<Part>(parts.Values);
			}

			private int KeyAt(Vector3 p) => Mathf.FloorToInt((p.x - field.From.x) / PartMetres) + Mathf.FloorToInt((p.z - field.From.z) / PartMetres) * 64;

			private void Nets(List<(int, int, int, int)> faces)
			{
				int nx = (field.Nx - 1) / step + 1, ny = (field.Ny - 1) / step + 1, nz = (field.Nz - 1) / step + 1;
				float voxel = Voxel * step;
				// A wider step cuts the corners off the rock, so the coarser levels are a little stouter: no room looks out through one.
				float stouter = level == 0 ? 0f : 0.2f * level;
				float Value(int x, int y, int z) => field.Values[(z * step * field.Ny + y * step) * field.Nx + x * step] - stouter;
				int At(int x, int y, int z) => (z * ny + y) * nx + x;
				var index = new int[nx * ny * nz];
				var corner = new float[8];
				for (int z = 0; z < nz - 1; z++)
				{
					for (int y = 0; y < ny - 1; y++)
					{
						for (int x = 0; x < nx - 1; x++)
						{
							index[At(x, y, z)] = -1;
							int inside = 0;
							for (int k = 0; k < 8; k++)
							{
								corner[k] = Value(x + (k & 1), y + (k >> 1 & 1), z + (k >> 2));
								inside += corner[k] < 0f ? 1 : 0;
							}
							if (inside == 0 || inside == 8)
							{
								continue;
							}
							Vector3 sum = Vector3.zero, slope = Vector3.zero;
							int crossings = 0;
							for (int k = 0; k < 8; k++)
							{
								for (int axis = 0; axis < 3; axis++)
								{
									int other = k | 1 << axis;
									if (other == k || corner[k] < 0f == corner[other] < 0f)
									{
										continue;
									}
									var at = new Vector3(k & 1, k >> 1 & 1, k >> 2);
									at[axis] = corner[k] / (corner[k] - corner[other]);
									sum += at;
									crossings++;
								}
								slope += new Vector3((k & 1) == 0 ? -corner[k] : corner[k], (k >> 1 & 1) == 0 ? -corner[k] : corner[k], k >> 2 == 0 ? -corner[k] : corner[k]);
							}
							index[At(x, y, z)] = points.Count;
							points.Add(field.From + (new Vector3(x, y, z) + sum / crossings) * voxel);
							normals.Add(slope.sqrMagnitude > 1e-8f ? slope.normalized : Vector3.up);
						}
					}
				}
				for (int z = 1; z < nz - 1; z++)
				{
					for (int y = 1; y < ny - 1; y++)
					{
						for (int x = 1; x < nx - 1; x++)
						{
							bool rock = Value(x, y, z) < 0f;
							for (int axis = 0; axis < 3; axis++)
							{
								if (rock == Value(x + (axis == 0 ? 1 : 0), y + (axis == 1 ? 1 : 0), z + (axis == 2 ? 1 : 0)) < 0f)
								{
									continue;
								}
								int i0 = index[At(x, y, z)];
								int i1 = axis == 0 ? index[At(x, y - 1, z)] : axis == 1 ? index[At(x, y, z - 1)] : index[At(x - 1, y, z)];
								int i2 = axis == 0 ? index[At(x, y - 1, z - 1)] : axis == 1 ? index[At(x - 1, y, z - 1)] : index[At(x - 1, y - 1, z)];
								int i3 = axis == 0 ? index[At(x, y, z - 1)] : axis == 1 ? index[At(x - 1, y, z)] : index[At(x, y - 1, z)];
								Vector3 middle = (points[i0] + points[i1] + points[i2] + points[i3]) * 0.25f;
								if (Hidden(middle, Mathf.Max(Mathf.Max(points[i0].y, points[i1].y), Mathf.Max(points[i2].y, points[i3].y))))
								{
									continue;
								}
								int part = KeyAt(middle);
								// Wound by which side the rock is on, never by the triangle's own slope: a fold turned the other way would be a hole.
								if (rock)
								{
									faces.Add((i0, i1, i2, part));
									faces.Add((i0, i2, i3, part));
								}
								else
								{
									faces.Add((i0, i2, i1, part));
									faces.Add((i0, i3, i2, part));
								}
							}
						}
					}
				}
			}

			/// <summary>Whether nobody can ever see a face: in a room, behind the cliffs of open ground, under the land, or with nothing to see it from.</summary>
			private bool Hidden(Vector3 middle, float top)
			{
				if (top < seenFrom && (field.Gate == null || field.Gate.Value.Local(middle.x, middle.z).x < -1f) || InRoom(middle))
				{
					return true;
				}
				foreach (Well well in field.Wells)
				{
					if (middle.y > well.Bottom - 2.5f - step && middle.y < well.Top - 0.7f && field.AwayFrom(well, middle) < Voxel * step * 0.75f + 0.3f)
					{
						return true;
					}
				}
				return land != null && top < land(middle.x, middle.z) - 4f;
			}

			private bool InRoom(Vector3 p)
			{
				for (int k = 0; k < 8; k++)
				{
					Vector3 q = p + new Vector3((k & 1) == 0 ? -0.35f : 0.35f, (k >> 1 & 1) == 0 ? -0.5f : 0.02f, k >> 2 == 0 ? -0.35f : 0.35f);
					if (plan[new Cell(Mathf.FloorToInt(q.x / Size), Mathf.FloorToInt(q.y / Storey), Mathf.FloorToInt(q.z / Size))].Use == CellUse.Empty)
					{
						return false;
					}
				}
				return true;
			}

			/// <summary>A strip hung inward from every edge two parts share, so that no gap shows between two levels of detail.</summary>
			private void Skirts(List<(int a, int b, int c, int part)> faces)
			{
				var edges = new Dictionary<(int, int), int>();
				foreach ((int a, int b, int c, int part) in faces)
				{
					edges[(a, b)] = edges[(b, c)] = edges[(c, a)] = part;
				}
				var hung = new Dictionary<int, int>();
				int count = faces.Count;
				for (int f = 0; f < count; f++)
				{
					(int a, int b, int c, int part) = faces[f];
					Edge(a, b, part);
					Edge(b, c, part);
					Edge(c, a, part);
				}

				int Hang(int i)
				{
					if (!hung.TryGetValue(i, out int under))
					{
						hung.Add(i, under = points.Count);
						points.Add(points[i] - normals[i] * (Voxel * step * 0.9f));
						normals.Add(normals[i]);
						covered.Add(covered[i]);
					}
					return under;
				}

				void Edge(int a, int b, int part)
				{
					if (edges.TryGetValue((b, a), out int other) && other != part)
					{
						int under = Hang(a), beyond = Hang(b);
						faces.Add((b, a, under, part));
						faces.Add((b, under, beyond, part));
					}
				}
			}

			/// <summary>Cuts a triangle along the edge of the ground on it, and files both halves.</summary>
			private void Split(int a, int b, int c, int part)
			{
				bool ga = covered[a] > 0f, gb = covered[b] > 0f, gc = covered[c] > 0f;
				if (ga == gb && gb == gc)
				{
					Face(a, b, c, part, ga);
					return;
				}
				// Turned so that the odd one out comes first.
				if (gb != ga && gb != gc)
				{
					(a, b, c) = (b, c, a);
				}
				else if (gc != ga && gc != gb)
				{
					(a, b, c) = (c, a, b);
				}
				bool odd = covered[a] > 0f;
				int ab = Between(a, b), ac = Between(a, c);
				Face(a, ab, ac, part, odd);
				Face(ab, b, c, part, !odd);
				Face(ab, c, ac, part, !odd);
			}

			private int Between(int a, int b)
			{
				(int low, int high) = a < b ? (a, b) : (b, a);
				if (!between.TryGetValue((low, high), out int made))
				{
					// The same whichever triangle asks first; never on a corner, which would leave a sliver.
					float t = Mathf.Clamp(covered[low] / (covered[low] - covered[high]), 0.06f, 0.94f);
					between.Add((low, high), made = points.Count);
					points.Add(Vector3.Lerp(points[low], points[high], t));
					normals.Add(Vector3.Lerp(normals[low], normals[high], t).normalized);
					covered.Add(0f);
				}
				return made;
			}

			private void Face(int a, int b, int c, int part, bool ground)
			{
				Vector3 n = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
				if (n.sqrMagnitude < 1e-8f)
				{
					return;
				}
				float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
				// Mapped from the side it faces most.
				int axis = ground || ay > ax * 1.1f && ay > az * 1.1f ? 1 : ax > az ? 0 : 2;
				Vector3 middle = (points[a] + points[b] + points[c]) / 3f;
				int made = ground ? LandGround : LandRock;
				Well near = field.NearestWell(middle, out float away);
				if (near != null && away < KitReach + 3f * Noise(middle * 0.08f, field.Seed + 41) && middle.y > near.Top - 4f)
				{
					made = (ground ? KitGround : KitRock) + near.Space.Kit;
				}
				Part of = PartOf(part);
				List<int> list = ListOf(of, made);
				list.Add(Vertex(of, a, axis));
				list.Add(Vertex(of, b, axis));
				list.Add(Vertex(of, c, axis));
			}

			private Part PartOf(int key)
			{
				if (!parts.TryGetValue(key, out Part part))
				{
					parts.Add(key, part = new Part { Key = key, Level = level });
				}
				return part;
			}

			private static List<int> ListOf(Part part, int made)
			{
				if (!part.Triangles.TryGetValue(made, out List<int> list))
				{
					part.Triangles.Add(made, list = new List<int>());
				}
				return list;
			}

			private int Vertex(Part part, int point, int axis)
			{
				if (!shared.TryGetValue((part.Key, point, axis), out int v))
				{
					shared.Add((part.Key, point, axis), v = Add(part, points[point], normals[point], axis));
				}
				return v;
			}

			private static int Add(Part part, Vector3 p, Vector3 normal, int axis)
			{
				Vector3 along = axis == 0 ? Vector3.forward : Vector3.right, up = axis == 1 ? Vector3.forward : Vector3.up;
				along -= normal * Vector3.Dot(along, normal);
				// Seen along the texture's own way there is no telling which way it runs: any way across will do.
				along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.Cross(up, normal).normalized;
				part.Points.Add(p);
				part.Normals.Add(normal);
				part.Tangents.Add(new Vector4(along.x, along.y, along.z, Vector3.Dot(Vector3.Cross(normal, along), up) < 0f ? -1f : 1f));
				part.Uv.Add(axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
				return part.Points.Count - 1;
			}

			// ── The lip over open ground ─────────────────────────────

			/// <summary>The lip's rows from the edge of the cliff outward, metres, and how high each lies over the cliff's top; the last is under the rock.</summary>
			private static readonly float[] Rows = { -LipOver, 0.35f, 1.1f, 1.9f, 2.6f }, Rises = { 0.10f, 0.26f, 0.52f, 0.78f, -0.9f };

			/// <summary>
			/// The ground's edge along the top of a space's cliffs: a strip that starts over the cliff, hangs a little down in
			/// front of it, and runs back into the rock behind.
			/// </summary>
			private void Lip(Well well)
			{
				bool Over(Well of, int x, int z) => x >= 0 && z >= 0 && x < plan.SizeX && z < plan.SizeZ && of.Over[z * plan.SizeX + x];
				for (int i = 0; i < well.Over.Length; i++)
				{
					int x = i % plan.SizeX, z = i / plan.SizeX;
					for (int side = 0; side < 4 && well.Over[i]; side++)
					{
						int ox = x + Sides.X[side], oz = z + Sides.Z[side];
						if (Over(well, ox, oz))
						{
							continue;
						}
						// How the outline goes on at each end: straight, round a corner of rock that stands into the space, or into one of its own.
						float Turn(int end)
						{
							int rx = Sides.X[(side + 1) & 3] * end, rz = Sides.Z[(side + 1) & 3] * end;
							return Over(well, ox + rx, oz + rz) ? -1f : Over(well, x + rx, z + rz) ? 0f : 1f;
						}
						Vector3 middle = new Vector3((x + 0.5f) * Size, well.Top, (z + 0.5f) * Size) + Sides.Out(side) * (Size * 0.5f);
						// Between two hollows there is only the wall that parts them.
						bool thin = field.Wells.Exists(other => other != well && Over(other, ox, oz));
						Strip(middle, side, Turn(-1), Turn(1), thin, KitGround + well.Space.Kit);
					}
				}
			}

			private void Strip(Vector3 middle, int side, float leftTurn, float rightTurn, bool thin, int made)
			{
				Vector3 outward = Sides.Out(side), right = Sides.Right(side);
				Part part = PartOf(KeyAt(middle));
				List<int> list = ListOf(part, made);
				int pieces = 4 >> level, rows = thin ? 2 : Rows.Length;
				var at = new int[rows + 1, pieces + 1];
				for (int i = 0; i <= pieces; i++)
				{
					Vector3 At(float row, float rise)
					{
						// Mitred at the corners: the strips of two sides meet on the line between them.
						float half = Size * 0.5f, along = Mathf.Lerp(-half - leftTurn * row, half + rightTurn * row, i / (float)pieces);
						Vector3 p = middle + outward * row + right * along;
						p.y += rise + 0.10f * Noise(p * 0.45f, field.Seed + 53) * Mathf.Clamp01(rise * 4f);
						return p;
					}
					Vector3 edge = At(-LipOver, Rises[0]);
					Vector3 hang = edge + Vector3.down * (LipDrop + 0.18f * Noise(edge * 1.3f, field.Seed + 59)) + outward * 0.03f;
					at[0, i] = Add(part, hang, (-outward + Vector3.up * 0.15f).normalized, (side & 1) == 1 ? 0 : 2);
					for (int r = 0; r < rows; r++)
					{
						Vector3 p = thin && r == 1 ? At(0f, Rises[0]) : At(Rows[r], Rises[r]);
						at[r + 1, i] = Add(part, p, (Vector3.up - outward * (r == 0 ? 0.75f : 0.32f)).normalized, 1);
					}
				}
				for (int r = 0; r < rows; r++)
				{
					for (int i = 0; i < pieces; i++)
					{
						list.Add(at[r, i]);
						list.Add(at[r + 1, i]);
						list.Add(at[r + 1, i + 1]);
						list.Add(at[r, i]);
						list.Add(at[r + 1, i + 1]);
						list.Add(at[r, i + 1]);
					}
				}
			}
		}

		private static float Noise(Vector3 p, uint seed)
		{
			int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
			float fx = p.x - x, fy = p.y - y, fz = p.z - z;
			float S(float t) => t * t * (3f - 2f * t);
			float H(int i, int j, int k)
			{
				unchecked
				{
					uint h = (uint)(i * 374761393 + j * 668265263 + k * 1274126177) + seed * 2246822519u;
					h = (h ^ h >> 13) * 1274126177u;
					return ((h ^ h >> 16) & 0xFFFF) / 32767.5f - 1f;
				}
			}
			float u = S(fx), v = S(fy), w = S(fz);
			float L(float a, float b, float t) => a + (b - a) * t;
			return L(L(L(H(x, y, z), H(x + 1, y, z), u), L(H(x, y + 1, z), H(x + 1, y + 1, z), u), v),
				L(L(H(x, y, z + 1), H(x + 1, y, z + 1), u), L(H(x, y + 1, z + 1), H(x + 1, y + 1, z + 1), u), v), w);
		}
	}
}
#endif
