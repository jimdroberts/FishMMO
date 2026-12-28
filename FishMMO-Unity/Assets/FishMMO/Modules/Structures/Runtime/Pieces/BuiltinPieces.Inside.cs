using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	public static partial class BuiltinPieces
	{
		private const float InnerHalf = StructureMeasures.InnerWallHalf;
		private const float Riser = StructureMeasures.Riser;
		private const float Tread = 0.25f;
		private const float StairHalf = 0.92f;

		private static void Inside(List<BuiltinPiece> list)
		{
			Add(list, PieceRole.InnerWall, Facing.Any, "Inner Wall", 1f, b => Partition(b, null, 0));
			Add(list, PieceRole.InnerWall, Facing.Any, "Inner Wall Framed", 0.7f, b => Partition(b, null, 1));
			Hole door = Hole.Centred(StructureMeasures.InnerDoorWidth, 0f, StructureMeasures.InnerDoorHeight);
			Add(list, PieceRole.InnerDoor, Facing.Any, "Inner Door", 1f, b => Partition(b, door, 0));
			Hole arch = Hole.Centred(1.56f, 0f, 2.6f);
			Add(list, PieceRole.InnerArch, Facing.Any, "Inner Arch", 1f, b =>
			{
				Partition(b, arch, 0);
				if (b.Level > 1) return;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(new Vector3(k * 0.76f, 2.12f, 0f), new Vector3(k * 0.4f, 2.6f, 0f), 0.12f, 0.12f, new Vector3(0f, 0f, 1f));
				}
			});
			Add(list, PieceRole.InnerPost, Facing.Any, "Inner Post", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.12f, 0f, -0.12f, 0.12f, 3f, 0.12f, 0.02f, 1, Faces.Ends, true);
			});

			Add(list, PieceRole.StairSolid, Facing.Any, "Stairs", 1f, b => Flight(b, 16, true, 0f));
			Add(list, PieceRole.StairOpen, Facing.Any, "Stairs Open", 1f, b => Flight(b, 16, false, 0f));
			Add(list, PieceRole.HalfStairSolid, Facing.Any, "Half Stairs", 1f, b => Flight(b, 8, true, 0f));
			Add(list, PieceRole.HalfStairOpen, Facing.Any, "Half Stairs Open", 1f, b => Flight(b, 8, false, 0f));
			Add(list, PieceRole.UpperHalfStairSolid, Facing.Any, "Upper Half Stairs", 1f, b => Flight(b, 8, true, -StructureMeasures.Storey * 0.5f));
			Add(list, PieceRole.Landing, Facing.Any, "Landing", 1f, b => LandingPiece(b, false));
			Add(list, PieceRole.LandingSolid, Facing.Any, "Landing Solid", 1f, b => LandingPiece(b, true));
			Add(list, PieceRole.StairRail, Facing.Any, "Stair Rail", 1f, b => FlightRail(b, 16));
			Add(list, PieceRole.HalfStairRail, Facing.Any, "Half Stair Rail", 1f, b => FlightRail(b, 8));
			Add(list, PieceRole.Rail, Facing.Any, "Rail", 1f, b =>
			{
				Balustrade(b, -1f, 1f, 0f, 1.02f, true);
				b.SolidBetween(-1f, 0f, -0.06f, 1f, 1.05f, 0.06f);
			});

			Add(list, PieceRole.DoorLeaf, Facing.Any, "Door", 1f, b => Leaf(b, StructureMeasures.DoorWidth, StructureMeasures.DoorHeight, 0));
			Add(list, PieceRole.DoorLeaf, Facing.Any, "Door Glazed", 0.6f, b => Leaf(b, StructureMeasures.DoorWidth, StructureMeasures.DoorHeight, 1));
			Add(list, PieceRole.InnerDoorLeaf, Facing.Any, "Inner Door Leaf", 1f, b => Leaf(b, StructureMeasures.InnerDoorWidth, StructureMeasures.InnerDoorHeight, 2));
			Add(list, PieceRole.WideDoorLeaf, Facing.Any, "Wide Door Leaf", 1f, b => Leaf(b, 1.4f, 2.75f, 3));
		}

		/// <summary>A wall between two rooms, plastered on both faces.</summary>
		private static void Partition(PieceBuilder b, Hole? hole, int look)
		{
			const float top = 3f;
			b.Use(Surface.Plaster);
			Skin(b, InnerHalf, 0f, -1f, 1f, 0f, top, hole);
			Skin(b, -InnerHalf, 0f, -1f, 1f, 0f, top, hole);
			WallSolid(b, hole, 1f, top, InnerHalf);
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				float z0 = k > 0 ? InnerHalf : -InnerHalf - 0.03f, z1 = k > 0 ? InnerHalf + 0.03f : -InnerHalf;
				Faces hidden = (k > 0 ? Faces.Back : Faces.Front) | Faces.Bottom | Faces.Sides;
				if (hole != null)
				{
					Hole h = hole.Value;
					b.Box(-1f, 0f, z0, h.Left - 0.1f, 0.16f, z1, 0.01f, 0, hidden);
					b.Box(h.Right + 0.1f, 0f, z0, 1f, 0.16f, z1, 0.01f, 0, hidden);
				}
				else
				{
					b.Box(-1f, 0f, z0, 1f, 0.16f, z1, 0.01f, 0, hidden);
				}
				b.Box(-1f, top - 0.14f, z0, 1f, top, z1, 0.01f, 0, hidden | Faces.Top);
				if (look == 1)
				{
					b.Box(-0.08f, 0.16f, z0, 0.08f, top - 0.14f, z1, 0.01f, 1, (k > 0 ? Faces.Back : Faces.Front) | Faces.Ends, true);
				}
			}
			if (hole == null) return;
			Hole d = hole.Value;
			const float z = InnerHalf + 0.045f;
			b.Box(d.Left - 0.13f, 0f, -z, d.Left, d.Top + 0.13f, z, 0.015f, 1, Faces.Bottom, true);
			b.Box(d.Right, 0f, -z, d.Right + 0.13f, d.Top + 0.13f, z, 0.015f, 1, Faces.Bottom, true);
			b.Box(d.Left, d.Top, -z, d.Right, d.Top + 0.13f, z, 0.015f, 0, Faces.Sides, true);
		}

		/// <summary>
		/// Steps climbing towards −z from the middle of their first edge. The ramp a player walks on runs along the steps'
		/// noses, so the climb is smooth however the steps look.
		/// </summary>
		private static void Flight(PieceBuilder b, int steps, bool solid, float floor)
		{
			float run = steps * Tread, rise = steps * Riser;
			// Its top is a hair under the floor it reaches, so the two never share a face.
			b.Ramp(1f, Tread, 0f, -(run - Tread), rise, 0.16f);
			b.SolidBetween(-1f, rise - 0.16f, -run, 1f, rise, -(run - Tread));
			if (solid)
			{
				// What stops somebody walking in under the steps from the side.
				int blocks = steps / 4;
				for (int i = 0; i < blocks; i++)
				{
					float height = (i * 4) * Riser + 0.08f;
					if (height - floor > 0.12f) b.SolidBetween(-1f, floor, -(i + 1) * 4 * Tread, 1f, height, -i * 4 * Tread);
				}
			}

			if (b.Level > 1)
			{
				b.Use(Surface.Planks);
				b.Quad(new Vector3(-StairHalf, 0f, 0f), new Vector3(-StairHalf, rise, -run), new Vector3(StairHalf, rise, -run), new Vector3(StairHalf, 0f, 0f));
				return;
			}
			int merge = b.Fine ? 1 : 2;
			for (int i = 0; i < steps; i += merge)
			{
				float y0 = i * Riser, y1 = (i + merge) * Riser;
				float z0 = -i * Tread, z1 = -(i + merge) * Tread;
				b.Use(Surface.Furniture);
				b.Box(-StairHalf, y1 - 0.05f, z1, StairHalf, y1, z0 + 0.03f, 0.012f, 0, Faces.Back | (solid ? Faces.Bottom : Faces.None), true);
				b.Use(Surface.Planks);
				b.Quad(new Vector3(StairHalf - 0.03f, y0, z0), new Vector3(StairHalf - 0.03f, y1 - 0.05f, z0), new Vector3(-StairHalf + 0.03f, y1 - 0.05f, z0), new Vector3(-StairHalf + 0.03f, y0, z0));
				if (solid)
				{
					// The closed side, down to the floor.
					const float s = StairHalf - 0.03f;
					b.Quad(new Vector3(s, floor, z1), new Vector3(s, y1 - 0.05f, z1), new Vector3(s, y1 - 0.05f, z0), new Vector3(s, floor, z0));
					b.Quad(new Vector3(-s, floor, z0), new Vector3(-s, y1 - 0.05f, z0), new Vector3(-s, y1 - 0.05f, z1), new Vector3(-s, floor, z1));
				}
			}
			b.Use(Surface.Planks);
			if (solid)
			{
				b.Quad(new Vector3(-StairHalf, floor, -run + 0.01f), new Vector3(-StairHalf, rise, -run + 0.01f), new Vector3(StairHalf, rise, -run + 0.01f), new Vector3(StairHalf, floor, -run + 0.01f));
			}
			else
			{
				// The boarded underside of a flight over a flight.
				b.Quad(new Vector3(StairHalf - 0.05f, -0.12f, 0f), new Vector3(StairHalf - 0.05f, rise - 0.12f, -run), new Vector3(-StairHalf + 0.05f, rise - 0.12f, -run), new Vector3(-StairHalf + 0.05f, -0.12f, 0f));
			}
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Beam(new Vector3(k * StairHalf, 0.02f, 0.02f), new Vector3(k * StairHalf, rise - 0.02f, -run + 0.03f), 0.06f, 0.3f, new Vector3(0f, 1f, 0f), 0.012f);
			}
		}

		private static void FlightRail(PieceBuilder b, int steps)
		{
			float run = steps * Tread, rise = steps * Riser;
			// It stops whoever keeps to the edge: without it a body slips off beside the steps and ends up under them.
			b.Ramp(0.05f, Tread, 1f, -run + Tread + 0.3f, rise + 1f - 0.3f * Riser / Tread, 0.78f);
			b.SolidBetween(-0.06f, 0f, -0.1f, 0.06f, 1.2f, 0.02f);
			b.SolidBetween(-0.06f, rise - 0.1f, -run - 0.02f, 0.06f, rise + 1.1f, -run + 0.1f);
			if (b.Level > 1) return;
			b.Use(Surface.Timber);
			b.Beam(new Vector3(0f, 1.02f, -0.05f), new Vector3(0f, rise + 0.96f, -run + 0.05f), 0.08f, 0.07f, new Vector3(0f, 1f, 0f), 0.015f);
			b.Box(-0.06f, 0f, -0.1f, 0.06f, 1.2f, 0.02f, 0.02f, 1, Faces.Bottom, true);
			b.Box(-0.06f, rise - 0.1f, -run - 0.02f, 0.06f, rise + 1.1f, -run + 0.1f, 0.02f, 1, Faces.None, true);
			if (!b.Fine) return;
			for (int i = 1; i < steps; i++)
			{
				float z = -(i + 0.5f) * Tread, y = (i + 1) * Riser;
				b.Box(-0.022f, y, z - 0.022f, 0.022f, y + 0.92f, z + 0.022f, 0f, 1, Faces.Ends, true);
			}
		}

		private static void LandingPiece(PieceBuilder b, bool solid)
		{
			float bottom = solid ? -StructureMeasures.Storey * 0.5f : -StructureMeasures.Slab;
			b.Use(Surface.Planks);
			b.Box(-1f, bottom, -1f, 1f, -0.002f, 1f, 0f, -1, solid ? Faces.Bottom : Faces.None);
			b.SolidBetween(-1f, bottom, -1f, 1f, 0f, 1f);
		}

		/// <summary>Posts, a handrail and turned bars from <paramref name="x0"/> to <paramref name="x1"/>.</summary>
		private static void Balustrade(PieceBuilder b, float x0, float x1, float z, float height, bool ends)
		{
			b.Use(Surface.Timber);
			b.Box(x0, height - 0.07f, z - 0.05f, x1, height, z + 0.05f, 0.018f, 0, Faces.Sides, true);
			if (b.Level > 1) return;
			b.Box(x0, 0.08f, z - 0.03f, x1, 0.14f, z + 0.03f, 0.01f, 0, Faces.Sides, true);
			if (ends)
			{
				b.Box(x0 - 0.06f, 0f, z - 0.06f, x0 + 0.06f, height + 0.1f, z + 0.06f, 0.02f, 1, Faces.Bottom, true);
				b.Box(x1 - 0.06f, 0f, z - 0.06f, x1 + 0.06f, height + 0.1f, z + 0.06f, 0.02f, 1, Faces.Bottom, true);
			}
			int bars = (int)Math.Round((x1 - x0) / (b.Fine ? 0.2f : 0.4f));
			for (int i = 1; i < bars; i++)
			{
				float x = x0 + (x1 - x0) * i / bars;
				b.Box(x - 0.025f, 0.13f, z - 0.025f, x + 0.025f, height - 0.06f, z + 0.025f, 0f, 1, Faces.Ends, true);
			}
		}

		/// <summary>A door leaf hinged on its −x edge, closed along x.</summary>
		private static void Leaf(PieceBuilder b, float width, float height, int look)
		{
			const float half = 0.04f;
			float x0 = 0.015f, x1 = width - 0.015f, y0 = 0.02f, y1 = height - 0.02f;
			b.Use(look == 2 || look == 3 ? Surface.Furniture : Surface.Paint);
			int planks = look == 3 ? 5 : 4;
			if (!b.Fine)
			{
				b.Box(x0, y0, -half, x1, y1, half, 0f, 1);
				return;
			}
			float windowBottom = look == 1 ? height - 0.75f : height;
			for (int i = 0; i < planks; i++)
			{
				float a = x0 + (x1 - x0) * i / planks, c = x0 + (x1 - x0) * (i + 1) / planks;
				b.Box(a + 0.003f, y0, -half, c - 0.003f, look == 1 && i > 0 && i < planks - 1 ? windowBottom : y1, half, 0.012f, 1, Faces.None, true);
			}
			if (look == 1)
			{
				float l = x0 + (x1 - x0) / planks, r = x1 - (x1 - x0) / planks;
				b.Box(l, y1 - 0.14f, -half, r, y1, half, 0.01f, 0, Faces.Sides, true);
				b.Box(l, windowBottom, -half - 0.01f, r, windowBottom + 0.06f, half + 0.01f, 0.01f, 0, Faces.Sides, true);
				b.Use(Surface.Glass);
				b.Quad(new Vector3(r, windowBottom, 0f), new Vector3(r, y1 - 0.14f, 0f), new Vector3(l, y1 - 0.14f, 0f), new Vector3(l, windowBottom, 0f));
				b.Quad(new Vector3(l, windowBottom, 0f), new Vector3(l, y1 - 0.14f, 0f), new Vector3(r, y1 - 0.14f, 0f), new Vector3(r, windowBottom, 0f));
			}
			for (int side = -1; side <= 1; side += 2)
			{
				Faces hidden = side > 0 ? Faces.Back : Faces.Front;
				float z0 = side > 0 ? half - 0.005f : -half - 0.03f, z1 = side > 0 ? half + 0.03f : -half + 0.005f;
				b.Use(look == 2 || look == 3 ? Surface.Furniture : Surface.Paint);
				b.Box(x0 + 0.03f, 0.3f, z0, x1 - 0.03f, 0.44f, z1, 0.01f, 0, hidden, true);
				float upper = look == 1 ? windowBottom - 0.24f : height - 0.5f;
				b.Box(x0 + 0.03f, upper, z0, x1 - 0.03f, upper + 0.14f, z1, 0.01f, 0, hidden, true);
				if (look == 3)
				{
					b.Beam(new Vector3(x0 + 0.1f, 0.44f, (z0 + z1) * 0.5f), new Vector3(x1 - 0.1f, upper, (z0 + z1) * 0.5f), 0.12f, 0.035f, new Vector3(0f, 0f, 1f), 0.008f);
				}
				b.Use(Swatch.Iron);
				float s0 = side > 0 ? z1 - 0.004f : z0 - 0.012f, s1 = side > 0 ? z1 + 0.012f : z0 + 0.004f;
				b.Box(x0, 0.345f, s0, x0 + (x1 - x0) * 0.72f, 0.395f, s1, 0.004f, -1, hidden);
				b.Box(x0, upper + 0.045f, s0, x0 + (x1 - x0) * 0.72f, upper + 0.095f, s1, 0.004f, -1, hidden);
				if (look != 3)
				{
					b.Use(Swatch.Brass);
					b.Round(new Vector3(x1 - 0.12f, 1.08f, side * half), new Vector3(x1 - 0.12f, 1.08f, side * (half + 0.07f)), 0.02f, 0.045f, 7, false);
				}
			}
		}
	}
}
