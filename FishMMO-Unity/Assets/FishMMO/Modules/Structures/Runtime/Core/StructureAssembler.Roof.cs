using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The roof over the wings that end at one height, as a height over the eaves for every point of the plan: the highest of
	/// the wings' own roofs. Where two meet, the valley between them follows by itself.
	/// </summary>
	/// <remarks>
	/// Measured in plan metres from the corner of cell (0, 0), and with slopes of one in one; the pitch stretches it. Every
	/// ridge then falls on a whole metre and every hip and valley runs through the corners of one-metre tiles, which is what
	/// lets a handful of tile pieces close any roof.
	/// </remarks>
	internal sealed class RoofShape
	{
		private const float Over = StructureMeasures.Overhang;

		private struct Part
		{
			public float X0, X1, Z0, Z1;
			public bool AlongX;
			public bool Hip;
		}

		private readonly StructurePlan plan;
		private readonly List<Part> parts = new List<Part>();

		public readonly int Storeys;
		public readonly float Pitch = float.PositiveInfinity;

		/// <summary>True for a roof to stand on: it has no slopes at all.</summary>
		public readonly bool Flat;

		public RoofShape(StructurePlan plan, int storeys)
		{
			this.plan = plan;
			Storeys = storeys;
			foreach (WingPlan wing in plan.Wings)
			{
				if (wing.Storeys != storeys) continue;
				Pitch = Math.Min(Pitch, wing.Pitch);
				Flat |= wing.Roof == RoofForm.Flat;
				var part = new Part
				{
					X0 = wing.X * 2, X1 = (wing.X + wing.Width) * 2, Z0 = wing.Z * 2, Z1 = (wing.Z + wing.Depth) * 2,
					AlongX = wing.RidgeAlongX, Hip = wing.Roof == RoofForm.Hip,
				};
				if (!wing.RidgeAlongX)
				{
					// The ridge of a wing runs on under its neighbour's roof until the higher slope swallows it.
					foreach (WingPlan other in plan.Wings)
					{
						if (other == wing || other.Storeys < storeys || other.X >= wing.X + wing.Width || wing.X >= other.X + other.Width) continue;
						float reach = other.Depth + (part.Hip ? wing.Width : 0f);
						if (other.Z + other.Depth == wing.Z) part.Z0 -= reach;
						else if (wing.Z + wing.Depth == other.Z) part.Z1 += reach;
					}
				}
				parts.Add(part);
			}
		}

		/// <summary>True where this roof, or its overhang, lies: not past the overhang and not inside a taller part.</summary>
		public bool Covers(float x, float z)
		{
			WingPlan at = Wing(x, z);
			if (at != null) return at.Storeys == Storeys;
			for (int i = -1; i <= 1; i++)
			{
				for (int k = -1; k <= 1; k++)
				{
					WingPlan near = Wing(x + i * Over, z + k * Over);
					if (near != null && near.Storeys == Storeys) return true;
				}
			}
			return false;
		}

		public bool IsOwn(float x, float z) => Wing(x, z)?.Storeys == Storeys;

		public bool IsTaller(float x, float z) => (Wing(x, z)?.Storeys ?? 0) > Storeys;

		private WingPlan Wing(float x, float z)
		{
			return x < 0f || z < 0f ? null : plan.WingAt((int)(x * 0.5f), (int)(z * 0.5f));
		}

		/// <summary>The height over the eaves at a point, before the pitch.</summary>
		public float Height(float x, float z)
		{
			float height = float.NegativeInfinity;
			foreach (Part part in parts)
			{
				if (x < part.X0 - Over - 1e-4f || x > part.X1 + Over + 1e-4f || z < part.Z0 - Over - 1e-4f || z > part.Z1 + Over + 1e-4f) continue;
				float alongX = Math.Min(x - part.X0, part.X1 - x);
				float alongZ = Math.Min(z - part.Z0, part.Z1 - z);
				float h = part.Hip ? Math.Min(alongX, alongZ) : part.AlongX ? alongZ : alongX;
				height = Math.Max(height, h);
			}
			return height;
		}
	}

	public sealed partial class StructureAssembler
	{
		private readonly List<RoofShape> roofs = new List<RoofShape>();

		private void Roofs()
		{
			var levels = new SortedSet<int>();
			foreach (WingPlan wing in plan.Wings)
			{
				levels.Add(wing.Storeys);
			}
			foreach (int storeys in levels)
			{
				var roof = new RoofShape(plan, storeys);
				roofs.Add(roof);
				if (roof.Flat)
				{
					FlatRoof(roof);
					continue;
				}
				RoofTiles(roof);
				RidgeCaps(roof);
				Gables(roof);
				Dormers(roof);
			}
		}

		/// <summary>Slabs level with the wall tops and a parapet round them, open where a stair comes up.</summary>
		private void FlatRoof(RoofShape roof)
		{
			int storey = plan.Ground + roof.Storeys;
			float height = plan.FloorHeight(storey);
			Facing walls = spec.UpperWalls;
			Facing slab = walls == Facing.Adobe || walls == Facing.Any ? Facing.Any : walls == Facing.Stone || walls == Facing.Brick ? Facing.Stone : Facing.Board;
			bool Ours(int x, int z) => plan.WingAt(x, z)?.Storeys == roof.Storeys;
			// A wall runs along this side of the cell, for the corners.
			bool Edged(int x, int z, Side side)
			{
				if (!Ours(x, z)) return false;
				PlanCell beyond = new PlanCell(x, z).Next(side);
				return (plan.WingAt(beyond.X, beyond.Z)?.Storeys ?? 0) < roof.Storeys && !Gap(new PlanCell(x, z), side);
			}
			bool Gap(PlanCell cell, Side side) => plan.RoofStair != null && roof.Storeys == 1 && plan.RoofStair.Side == side && plan.RoofStair.Top.Equals(cell);
			for (int x = 0; x < plan.Width; x++)
			{
				for (int z = 0; z < plan.Depth; z++)
				{
					if (!Ours(x, z)) continue;
					var cell = new PlanCell(x, z);
					Add(PieceRole.FlatRoof, slab, At(plan.CellCentre(cell), height), 0f, storey);
					for (int i = 0; i < 4; i++)
					{
						if (Edged(x, z, (Side)i)) Add(PieceRole.Parapet, walls, At(plan.EdgeCentre(cell, (Side)i), height), StructureMath.Yaw((Side)i), storey);
					}
				}
			}
			for (int x = 0; x <= plan.Width; x++)
			{
				for (int z = 0; z <= plan.Depth; z++)
				{
					bool front = Edged(x, z, Side.Left) || Edged(x - 1, z, Side.Right), back = Edged(x, z - 1, Side.Left) || Edged(x - 1, z - 1, Side.Right);
					bool right = Edged(x, z, Side.Back) || Edged(x, z - 1, Side.Front), left = Edged(x - 1, z, Side.Back) || Edged(x - 1, z - 1, Side.Front);
					int runs = (front ? 1 : 0) + (back ? 1 : 0) + (right ? 1 : 0) + (left ? 1 : 0);
					if (runs == 0 || runs == 2 && (front && back || right && left)) continue;
					if (runs == 1 && !EndsFree(x, z, roof.Storeys)) continue;
					Add(PieceRole.ParapetPost, walls, new Vector3(x * Cell - plan.Width, height, z * Cell - plan.Depth), 0f, storey);
				}
			}
			RoofLife(roof, storey, height);
		}

		/// <summary>False where a parapet runs into the wall of a taller part.</summary>
		private bool EndsFree(int x, int z, int storeys)
		{
			for (int i = 0; i < 4; i++)
			{
				if ((plan.WingAt(x - (i & 1), z - (i >> 1))?.Storeys ?? 0) > storeys) return false;
			}
			return true;
		}

		/// <summary>What people keep on a roof they use: a rug to sit on, jars, crates. It stands off the way in.</summary>
		private void RoofLife(RoofShape roof, int storey, float height)
		{
			PlanCell? arrival = plan.RoofStair != null && roof.Storeys == 1 ? plan.RoofStair.Top : plan.RoofDoor != null && plan.RoofDoor.Value.Storey == storey ? plan.RoofDoor.Value.Cell.Next(plan.RoofDoor.Value.Side) : (PlanCell?)null;
			if (arrival == null || !spec.Furnished) return;
			var free = new List<PlanCell>();
			for (int x = 0; x < plan.Width; x++)
			{
				for (int z = 0; z < plan.Depth; z++)
				{
					if (plan.WingAt(x, z)?.Storeys == roof.Storeys && Math.Abs(x - arrival.Value.X) + Math.Abs(z - arrival.Value.Z) > 1) free.Add(new PlanCell(x, z));
				}
			}
			if (free.Count == 0) return;
			PlanCell seat = random.Pick(free.ToArray());
			free.Remove(seat);
			Vector3 middle = At(plan.CellCentre(seat), height);
			Add(PieceRole.Rug, Facing.Any, middle, random.Chance(0.5f) ? 90f : 0f, storey);
			foreach (PlanCell cell in free)
			{
				if (!random.Chance(0.45f)) continue;
				// Into the corner between two parapets where there is one, against a parapet otherwise.
				for (int i = 0; i < 4; i++)
				{
					Side side = (Side)i, next = StructureMath.Clockwise(side);
					PlanCell a = cell.Next(side), b = cell.Next(next);
					if (plan.WingAt(a.X, a.Z) != null || plan.WingAt(b.X, b.Z) != null) continue;
					PieceRole role = random.Pick(PieceRole.Barrel, PieceRole.Crate, PieceRole.Sacks);
					Add(role, Facing.Any, At(plan.CellCentre(cell), height) + (StructureMath.Direction(side) + StructureMath.Direction(next)) * 0.42f, StructureMath.Yaw(StructureMath.Opposite(side)), storey);
					break;
				}
			}
		}

		/// <summary>The stair outside up to the roof: masonry against the wall, a landing at the gap in the parapet.</summary>
		private void RoofStair()
		{
			RoofStairPlan stair = plan.RoofStair;
			if (stair == null) return;
			const float half = RoofStairPlan.Wide * 0.5f;
			float rise = plan.FloorHeight(plan.Ground + 1), yaw = StructureMath.Yaw(StructureMath.Opposite(stair.Up));
			Vector3 up = StructureMath.Direction(stair.Up);
			Vector3 end = plan.EdgeCentre(stair.Top, stair.Side) + StructureMath.Direction(stair.Side) * (RoofStairPlan.Reach - half) + up;
			Vector3 foot = end - up * (RoofStairPlan.Landing + rise / StructureMeasures.Riser * 0.3f);
			int g = plan.Ground;
			StructureBuild.Flights(rise, true, (role, y, z, height, depth) => Add(role, Facing.Any, foot + StructureMath.Turn(new Vector3(0f, y, z), yaw), yaw, g, new Vector3(half, height, depth)));
			// The landing reaches in to the roof's edge: nobody steps over a gap.
			const float landing = RoofStairPlan.Reach;
			end += StructureMath.Direction(stair.Side) * (landing * 0.5f - RoofStairPlan.Reach + half);
			Add(PieceRole.StepBlock, Facing.Any, end - up * (RoofStairPlan.Landing * 0.5f) + new Vector3(0f, rise, 0f), yaw, g, new Vector3(landing, 1f, RoofStairPlan.Landing / 0.4f));
			for (float top = rise - StructureMeasures.Riser; top > 0.01f; top -= StructureBuild.FillHigh)
			{
				Add(PieceRole.StairFill, Facing.Any, end - up * RoofStairPlan.Landing + new Vector3(0f, top, 0f), yaw, g, new Vector3(landing * 0.5f, Math.Min(1f, top / StructureBuild.FillHigh), RoofStairPlan.Landing / 1.2f));
			}
		}

		private float Eave(RoofShape roof) => plan.FloorHeight(plan.Ground + roof.Storeys);

		private Vector3 RoofPoint(float x, float height, float z) => new Vector3(x - plan.Width, height, z - plan.Depth);

		private void RoofTiles(RoofShape roof)
		{
			int w = plan.Width * 2, d = plan.Depth * 2;
			for (int x = -1; x <= w; x++)
			{
				for (int z = -1; z <= d; z++)
				{
					if (roof.IsOwn(x + 0.5f, z + 0.5f))
					{
						Tile(roof, x, z, 1f, 1f);
						continue;
					}
					// Outside the walls the tiles are half a metre deep.
					bool a = roof.Covers(x + 0.25f, z + 0.25f), b = roof.Covers(x + 0.75f, z + 0.25f);
					bool c = roof.Covers(x + 0.25f, z + 0.75f), e = roof.Covers(x + 0.75f, z + 0.75f);
					if (roof.IsTaller(x + 0.5f, z + 0.5f)) continue;
					if (a && c && !b && !e) { Tile(roof, x, z, 0.5f, 1f); continue; }
					if (b && e && !a && !c) { Tile(roof, x + 0.5f, z, 0.5f, 1f); continue; }
					if (a && b && !c && !e) { Tile(roof, x, z, 1f, 0.5f); continue; }
					if (c && e && !a && !b) { Tile(roof, x, z + 0.5f, 1f, 0.5f); continue; }
					if (a) Tile(roof, x, z, 0.5f, 0.5f);
					if (b) Tile(roof, x + 0.5f, z, 0.5f, 0.5f);
					if (c) Tile(roof, x, z + 0.5f, 0.5f, 0.5f);
					if (e) Tile(roof, x + 0.5f, z + 0.5f, 0.5f, 0.5f);
				}
			}
		}

		private void Tile(RoofShape roof, float x, float z, float width, float depth)
		{
			const float inset = 1e-3f;
			// Corner heights in the order a quarter turn moves them: (+x,+z), (+x,−z), (−x,−z), (−x,+z).
			float h0 = roof.Height(x + width - inset, z + depth - inset);
			float h1 = roof.Height(x + width - inset, z + inset);
			float h2 = roof.Height(x + inset, z + inset);
			float h3 = roof.Height(x + inset, z + depth - inset);
			float low = Math.Min(Math.Min(h0, h1), Math.Min(h2, h3));
			float high = Math.Max(Math.Max(h0, h1), Math.Max(h2, h3));
			float cut = (low + high) * 0.5f;
			int up = (h0 > cut ? 1 : 0) | (h1 > cut ? 2 : 0) | (h2 > cut ? 4 : 0) | (h3 > cut ? 8 : 0);
			low = (float)Math.Round(low * 2f) * 0.5f;

			float pitch = roof.Pitch;
			float y = Eave(roof) + (low + StructureMeasures.RoofThickness) * pitch;
			Vector3 at = RoofPoint(x + width * 0.5f, y, z + depth * 0.5f);
			var stretch = new Vector3(1f, pitch, 1f);
			int storey = plan.Ground + roof.Storeys;
			Facing cover = spec.RoofCover;
			bool small = width < 0.9f && depth < 0.9f;

			int slope = up == (4 | 2) ? 0 : up == (8 | 4) ? 1 : up == (1 | 8) ? 2 : up == (1 | 2) ? 3 : -1;
			if (slope >= 0)
			{
				bool acrossX = slope == 1 || slope == 3;
				float run = acrossX ? width : depth;
				float along = acrossX ? depth : width;
				float yaw = 90f * slope;
				if (run > 0.9f && along > 0.9f)
				{
					Add(PieceRole.RoofSlope, cover, at, yaw, storey, stretch);
					return;
				}
				// Which end of the tile is the open air: that decides the board that finishes it.
				Vector3 right = StructureMath.Turn(new Vector3(1f, 0f, 0f), yaw);
				float cx = x + width * 0.5f, cz = z + depth * 0.5f;
				bool openRight = !roof.Covers(cx + right.x * 0.6f, cz + right.z * 0.6f) && !roof.IsTaller(cx + right.x * 0.6f, cz + right.z * 0.6f);
				bool openLeft = !roof.Covers(cx - right.x * 0.6f, cz - right.z * 0.6f) && !roof.IsTaller(cx - right.x * 0.6f, cz - right.z * 0.6f);
				if (run > 0.9f)
				{
					Add(openRight ? PieceRole.RoofVergeRight : PieceRole.RoofVergeLeft, cover, at, yaw, storey, stretch);
				}
				else if (along > 0.9f)
				{
					Add(PieceRole.RoofEave, cover, at, yaw, storey, stretch);
				}
				else if (openRight || openLeft)
				{
					Add(openRight ? PieceRole.RoofVergeEaveRight : PieceRole.RoofVergeEaveLeft, cover, at, yaw, storey, stretch);
				}
				else
				{
					Add(PieceRole.RoofEave, cover, at, yaw, storey, new Vector3(0.5f, pitch, 1f));
				}
				return;
			}
			// One corner up: a hip, its low corner opposite. Three up: a valley, its low corner the odd one.
			int single = up == 4 ? 0 : up == 8 ? 1 : up == 1 ? 2 : up == 2 ? 3 : -1;
			if (single >= 0)
			{
				Add(small ? PieceRole.RoofHipEave : PieceRole.RoofHip, cover, at, 90f * single, storey, stretch);
				return;
			}
			int odd = up == 14 ? 0 : up == 13 ? 1 : up == 11 ? 2 : up == 7 ? 3 : -1;
			if (odd >= 0)
			{
				Add(small ? PieceRole.RoofValleyEave : PieceRole.RoofValley, cover, at, 90f * odd, storey, stretch);
				return;
			}
			throw new InvalidOperationException($"No roof tile closes ({x}, {z}) {width} × {depth}: corners {h0:0.0} {h1:0.0} {h2:0.0} {h3:0.0}.");
		}

		private void RidgeCaps(RoofShape roof)
		{
			int w = plan.Width * 2, d = plan.Depth * 2;
			for (int x = -1; x <= w; x++)
			{
				for (int z = 0; z <= d; z++)
				{
					Cap(roof, x, z, true);
				}
			}
			for (int x = 0; x <= w; x++)
			{
				for (int z = -1; z <= d; z++)
				{
					Cap(roof, x, z, false);
				}
			}
			// A finial where four slopes meet in a point.
			for (int x = 1; x < w; x++)
			{
				for (int z = 1; z < d; z++)
				{
					if (!roof.IsOwn(x - 0.5f, z - 0.5f) || !roof.IsOwn(x + 0.5f, z + 0.5f)) continue;
					float h = roof.Height(x, z);
					if (h > roof.Height(x + 0.25f, z) + 0.1f && h > roof.Height(x - 0.25f, z) + 0.1f && h > roof.Height(x, z + 0.25f) + 0.1f && h > roof.Height(x, z - 0.25f) + 0.1f)
					{
						float peak = Eave(roof) + (h + StructureMeasures.RoofThickness) * roof.Pitch;
						if (peak + 1.1f + (spec.Platform ? StructurePlan.PlatformHeight : 0f) <= StructureMeasures.MaxHeight) Add(PieceRole.RoofFinial, Facing.Any, RoofPoint(x, peak, z), 0f, plan.Ground + roof.Storeys);
					}
				}
			}
		}

		private void Cap(RoofShape roof, int x, int z, bool alongX)
		{
			for (int half = 0; half < 2; half++)
			{
				float a = half * 0.5f + 0.25f;
				float px = alongX ? x + a : x;
				float pz = alongX ? z : z + a;
				float sx = alongX ? 0f : 0.25f, sz = alongX ? 0.25f : 0f;
				if (!roof.Covers(px + sx, pz + sz) || !roof.Covers(px - sx, pz - sz)) continue;
				float h = roof.Height(px, pz);
				float along = roof.Height(alongX ? px + 0.2f : px, alongX ? pz : pz + 0.2f);
				if (Math.Abs(along - h) > 0.01f || roof.Height(px + sx, pz + sz) > h - 0.1f || roof.Height(px - sx, pz - sz) > h - 0.1f) continue;
				Vector3 at = RoofPoint(px, Eave(roof) + (h + StructureMeasures.RoofThickness) * roof.Pitch, pz);
				Add(PieceRole.RoofRidge, spec.RoofCover, at, alongX ? 0f : 90f, plan.Ground + roof.Storeys, new Vector3(1f, roof.Pitch, 1f));
			}
		}

		/// <summary>The walls in a triangle under the roof's open ends, a metre-wide column at a time.</summary>
		private void Gables(RoofShape roof)
		{
			float eave = Eave(roof);
			float pitch = roof.Pitch;
			int storey = plan.Ground + roof.Storeys;
			var stretch = new Vector3(1f, pitch, 1f);
			for (int cx = 0; cx < plan.Width; cx++)
			{
				for (int cz = 0; cz < plan.Depth; cz++)
				{
					if (!roof.IsOwn(cx * 2 + 1f, cz * 2 + 1f)) continue;
					var cell = new PlanCell(cx, cz);
					for (int i = 0; i < 4; i++)
					{
						var side = (Side)i;
						PlanCell beyond = cell.Next(side);
						WingPlan other = plan.WingAt(beyond.X, beyond.Z);
						if (other != null && other.Storeys >= roof.Storeys) continue;
						float yaw = StructureMath.Yaw(side);
						Vector3 right = StructureMath.Turn(new Vector3(1f, 0f, 0f), yaw);
						Vector3 line = new Vector3(cx * 2 + 1f, 0f, cz * 2 + 1f) + StructureMath.Direction(side);
						Facing facing = WallFacing(storey - 1, cell);
						if (facing == Facing.Stone && spec.UpperWalls != Facing.Stone) facing = spec.UpperWalls;
						bool window = GableWindowAt(roof, line, right, cell, side, out float peak);
						for (int half = -1; half <= 1; half += 2)
						{
							Vector3 middle = line + right * (half * 0.5f);
							float left = roof.Height(middle.x - right.x * 0.499f, middle.z - right.z * 0.499f);
							float far = roof.Height(middle.x + right.x * 0.499f, middle.z + right.z * 0.499f);
							int fills = (int)Math.Round(Math.Min(left, far));
							if (Math.Max(left, far) < 0.5f) continue;
							bool windowColumn = window && Math.Abs(half * 0.5f - peak) < 0.9f;
							for (int f = windowColumn ? 2 : 0; f < fills; f++)
							{
								Add(PieceRole.GableFill, facing, RoofPoint(middle.x, eave + f * pitch, middle.z), yaw, storey, stretch);
							}
							if (Math.Abs(left - far) > 0.5f)
							{
								Add(far > left ? PieceRole.GableSlopeRight : PieceRole.GableSlopeLeft, facing, RoofPoint(middle.x, eave + fills * pitch, middle.z), yaw, storey, stretch);
							}
							if (windowColumn && half * 0.5f > peak)
							{
								Vector3 at = line + right * peak;
								Add(PieceRole.GableWindow, facing, RoofPoint(at.x, eave, at.z), yaw, storey, stretch);
							}
						}
					}
				}
			}
		}

		/// <summary>True when this stretch of wall holds one of the two columns under the ridge and a window fits there.</summary>
		private bool GableWindowAt(RoofShape roof, Vector3 line, Vector3 right, PlanCell cell, Side side, out float peak)
		{
			peak = 0f;
			// The ridge lies over the middle of this stretch or over one of its ends.
			for (int k = -1; k <= 1; k++)
			{
				float px = line.x + right.x * k * 0.999f, pz = line.z + right.z * k * 0.999f;
				float h = roof.Height(px, pz);
				if (h < 2.9f) continue;
				float inner = 0.3f;
				float a = roof.Height(line.x + right.x * (k * 0.999f - inner), line.z + right.z * (k * 0.999f - inner));
				float b = roof.Height(line.x + right.x * (k * 0.999f + inner), line.z + right.z * (k * 0.999f + inner));
				if (a > h - 0.2f || b > h - 0.2f) continue;
				foreach (PlanEdge chimney in plan.Chimneys)
				{
					if (chimney.Side != side) continue;
					Vector3 stack = plan.EdgeCentre(chimney.Cell, chimney.Side) + new Vector3(plan.Width, 0f, plan.Depth);
					Vector3 gap = stack - new Vector3(line.x + right.x * k, 0f, line.z + right.z * k);
					if (Math.Abs(gap.x) + Math.Abs(gap.z) < 1.7f) return false;
				}
				peak = k;
				return true;
			}
			return false;
		}

		private void Dormers(RoofShape roof)
		{
			WingPlan main = plan.Wings[0];
			if (!spec.Dormers || main.Storeys != roof.Storeys || !main.RidgeAlongX || main.OpenRafters || roof.Pitch < 0.62f || main.Depth < 4) return;
			if (spec.Purpose == StructurePurpose.Tower || !random.Chance(0.65f)) return;
			float eave = Eave(roof);
			float front = (main.Z + main.Depth) * 2f;
			int count = main.Width >= 6 ? 3 : 2;
			for (int i = 0; i < count; i++)
			{
				// Over the middle of a cell, mirrored about the middle of the house.
				int column = count == 3 && i == 1 ? main.Width / 2 : i == 0 ? 1 : main.Width - 2;
				if (count == 3 && i == 1 && main.Width % 2 == 0) continue;
				float x = (main.X + column) * 2f + 1f;
				bool clear = true;
				for (float run = 0.5f; run < 3.2f; run += 0.5f)
				{
					clear &= Math.Abs(roof.Height(x - 1.2f, front - run) - run) < 0.01f && Math.Abs(roof.Height(x + 1.2f, front - run) - run) < 0.01f;
				}
				if (!clear) continue;
				Add(PieceRole.Dormer, spec.RoofCover, RoofPoint(x, eave + (1f + StructureMeasures.RoofThickness) * roof.Pitch, front - 1f), 0f, plan.Ground + roof.Storeys, new Vector3(1f, roof.Pitch, 1f));
			}
		}

		private void Chimneys()
		{
			foreach (PlanEdge edge in plan.Chimneys)
			{
				WingPlan wing = plan.WingAt(edge.Cell.X, edge.Cell.Z);
				RoofShape roof = roofs.Find(r => r.Storeys == wing.Storeys);
				float yaw = StructureMath.Yaw(edge.Side);
				Vector3 line = plan.EdgeCentre(edge.Cell, edge.Side);
				int top = plan.Ground + wing.Storeys;
				Add(PieceRole.ChimneyFoot, Facing.Stone, At(line, plan.FloorHeight(edge.Storey)), yaw, edge.Storey);
				for (int s = edge.Storey; s < top; s++)
				{
					Add(PieceRole.ChimneyBase, Facing.Stone, At(line, plan.FloorHeight(s)), yaw, s);
				}
				float eave = Eave(roof);
				float here = Math.Max(0f, roof.Height(line.x + plan.Width, line.z + plan.Depth));
				bool gable = here > 0.4f;
				float ridge = (wing.RidgeAlongX ? wing.Depth : wing.Width) * roof.Pitch;
				float target = roof.Flat ? 1.9f : gable ? Math.Max(here * roof.Pitch + 1.2f, ridge + 0.7f) : Math.Min(ridge + 0.5f, 2.8f);
				target = Math.Min(target, StructureMeasures.MaxHeight - 0.6f - eave);
				int shafts = Math.Max(1, (int)Math.Ceiling(target));
				float each = target / shafts;
				for (int i = 0; i < shafts; i++)
				{
					Add(PieceRole.ChimneyShaft, Facing.Stone, At(line, eave + i * each), yaw, top, new Vector3(1f, each, 1f));
				}
				Add(PieceRole.ChimneyTop, Facing.Stone, At(line, eave + target), yaw, top);
			}
		}
	}
}
