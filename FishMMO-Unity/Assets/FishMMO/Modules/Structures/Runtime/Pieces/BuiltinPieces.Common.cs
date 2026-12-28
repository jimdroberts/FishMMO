using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts many families share: round towers, stone stairs, flat roofs, battlements, flags, fires, rubble.</summary>
	public static partial class BuiltinPieces
	{
		/// <summary>The round tower's measures: twelve pieces to a ring.</summary>
		public const float RoundOuter = 3f, RoundInner = 2.5f;

		private static void Common(List<BuiltinPiece> list)
		{
			Add(list, PieceRole.RoundWall, Facing.Any, "Round Wall", 1f, b => RoundPiece(b, null, 0));
			Add(list, PieceRole.RoundWall, Facing.Any, "Round Wall Rough", 0.7f, b => RoundPiece(b, null, 5));
			Add(list, PieceRole.RoundSlit, Facing.Any, "Round Wall Slit", 1f, b =>
			{
				var hole = new ArcHole { Left = -0.09f, Right = 0.09f, Bottom = 1f, Top = 2.15f };
				RoundPiece(b, hole, 0);
				b.Push(new Vector3(0f, 0f, RoundOuter));
				b.Opening(hole.Left, hole.Bottom, hole.Right, hole.Top);
				b.Pop();
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				b.Box(-0.30f, 0.82f, RoundOuter - 0.05f, 0.30f, 0.98f, RoundOuter + 0.07f, 0.02f, 0, Faces.Back, true);
				b.Box(-0.30f, 2.16f, RoundOuter - 0.05f, 0.30f, 2.36f, RoundOuter + 0.05f, 0.02f, 0, Faces.Back, true);
			});
			Add(list, PieceRole.RoundWindow, Facing.Any, "Round Wall Window", 1f, b =>
			{
				var hole = new ArcHole { Left = -0.36f, Right = 0.36f, Bottom = 1f, Top = 2.35f, Arch = 0.36f };
				RoundPiece(b, hole, 0);
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				b.ArchStones(0.36f, 1.99f, 0.36f, 0.16f, RoundOuter - 0.10f, RoundOuter + 0.05f, 7);
				b.Box(-0.52f, 0.86f, RoundOuter - 0.08f, 0.52f, 1f, RoundOuter + 0.09f, 0.02f, 0, Faces.Back, true);
				b.Use(Surface.Glass);
				float z = RoundInner + 0.22f;
				b.Quad(new Vector3(0.36f, 1f, z), new Vector3(0.36f, 2.35f, z), new Vector3(-0.36f, 2.35f, z), new Vector3(-0.36f, 1f, z));
				b.Quad(new Vector3(-0.36f, 1f, z - 0.01f), new Vector3(-0.36f, 2.35f, z - 0.01f), new Vector3(0.36f, 2.35f, z - 0.01f), new Vector3(0.36f, 1f, z - 0.01f));
				b.Use(Surface.Timber);
				b.Box(-0.025f, 1f, z - 0.03f, 0.025f, 2.34f, z + 0.03f, 0.01f, 1);
				b.Mark(MarkKind.Window, new Vector3(0f, 1.6f, z), 0.8f);
			});
			Add(list, PieceRole.RoundDoor, Facing.Any, "Round Wall Door", 1f, b =>
			{
				float half = StructureMeasures.DoorWidth * 0.5f;
				var hole = new ArcHole { Left = -half, Right = half, Bottom = 0f, Top = StructureMeasures.DoorHeight };
				RoundPiece(b, hole, 0, true);
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				for (int k = -1; k <= 1; k += 2)
				{
					int rows = b.Fine ? 6 : 1;
					for (int i = 0; i < rows; i++)
					{
						float y0 = 2.45f * i / rows, y1 = 2.45f * (i + 1) / rows, reach = i % 2 == 0 ? 0.26f : 0.16f;
						float x0 = k > 0 ? half : -half - reach, x1 = k > 0 ? half + reach : -half;
						b.Box(x0, y0 + 0.006f, RoundOuter - 0.16f, x1, y1 - 0.006f, RoundOuter + 0.03f, 0.02f, 0, Faces.Back, true);
					}
				}
				b.Box(-half - 0.24f, 2.45f, RoundOuter - 0.16f, half + 0.24f, 2.76f, RoundOuter + 0.05f, 0.03f, 0, Faces.Back, true);
			});
			Add(list, PieceRole.RoundFloor, Facing.Board, "Round Floor Boards", 1f, b => RoundFloorPiece(b, Surface.Planks));
			Add(list, PieceRole.RoundFloor, Facing.Stone, "Round Floor Flags", 1f, b => RoundFloorPiece(b, Surface.Flagstone));
			Add(list, PieceRole.RoundFloorCore, Facing.Board, "Round Floor Core Boards", 1f, b => RoundFloorCore(b, Surface.Planks));
			Add(list, PieceRole.RoundFloorCore, Facing.Stone, "Round Floor Core Flags", 1f, b => RoundFloorCore(b, Surface.Flagstone));
			Add(list, PieceRole.RoundRail, Facing.Any, "Round Rail", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.RingSlab(1.44f, 1.36f, -15f, 15f, 0.92f, 1f, 3, 0.015f);
				if (b.Middling) b.RingSlab(1.42f, 1.38f, -15f, 15f, 0.12f, 0.17f, 3, 0f);
				for (int i = 0; i < (b.Middling ? 3 : 1); i++)
				{
					StructureMath.SinCos(b.Middling ? -10f + i * 10f : 0f, out float s, out float c);
					b.Round(new Vector3(s * 1.40f, 0f, c * 1.40f), new Vector3(s * 1.40f, 0.93f, c * 1.40f), 0.024f, 0.024f, 6, false, false);
				}
				b.SolidBetween(-0.37f, 0f, 1.32f, 0.37f, 1f, 1.42f);
			});
			Add(list, PieceRole.RoundStairRail, Facing.Any, "Round Stair Rail", 1f, b =>
			{
				// The inner end of a step is 0.24 m long whatever the tower's size, so one slope fits all.
				const float half = 0.125f, slope = StructureMeasures.Riser / 0.24f;
				b.Use(Surface.Timber);
				b.Round(new Vector3(-half, 0.92f - half * slope, 0f), new Vector3(half, 0.92f + half * slope, 0f), 0.036f, 0.036f, b.Fine ? 8 : b.Middling ? 6 : 4, false, false);
				if (b.Middling) b.Box(-0.022f, -0.01f, -0.022f, 0.022f, 0.91f, 0.022f, 0.005f, 1, Faces.Ends, true);
				b.SolidBetween(-half, 0f, -0.03f, half, 1f, 0.03f);
			});
			Add(list, PieceRole.RoundFoot, Facing.Any, "Round Foot", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[] { new Vector2(3.42f, -1f), new Vector2(3.30f, -0.12f), new Vector2(3.2f, 0f), new Vector2(2.5f, 0f) }, 4, -15f, 15f);
				b.Lathe(Vector3.zero, new[] { new Vector2(2.5f, 0f), new Vector2(2.5f, -0.3f) }, 2, -15f, 15f);
				b.Solid(new Vector3(0f, -0.5f, 2.84f), new Vector3(1.7f, 1f, 0.8f));
			});
			Add(list, PieceRole.RoundBand, Facing.Any, "Round Band", 1f, b =>
			{
				b.Use(Surface.StoneTrim);
				b.RingSlab(3.11f, 2.96f, -15f, 15f, -0.11f, 0.11f, 4, 0.04f);
			});
			Add(list, PieceRole.RoundParapet, Facing.Any, "Round Battlement", 1f, b =>
			{
				b.RoundWall(3.32f, 2.94f, -15f, 15f, 0f, 0.95f, Surface.Stone, Surface.Stone);
				b.RoundWall(3.32f, 2.94f, -8.5f, 8.5f, 0.95f, 1.75f, Surface.Stone, Surface.Stone, null, false, 2);
				b.Use(Surface.Stone);
				RoundCheek(b, 3.32f, 2.94f, -8.5f, 0.95f, 1.75f, true);
				RoundCheek(b, 3.32f, 2.94f, 8.5f, 0.95f, 1.75f, false);
				b.Use(Surface.StoneTrim);
				b.RingSlab(3.37f, 2.89f, -9.4f, 9.4f, 1.75f, 1.87f, 2, 0.03f);
				b.RingSlab(3.35f, 2.91f, -15f, -8.5f, 0.95f, 1.03f, 2, 0.02f);
				b.RingSlab(3.35f, 2.91f, 8.5f, 15f, 0.95f, 1.03f, 2, 0.02f);
				RoundCheek(b, 3.37f, 2.89f, -9.4f, 1.75f, 1.87f, true);
				RoundCheek(b, 3.37f, 2.89f, 9.4f, 1.75f, 1.87f, false);
			});
			Add(list, PieceRole.RoundMachicolation, Facing.Any, "Round Corbels", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.RingSlab(3.34f, 2.4f, -15f, 15f, -0.22f, 0f, 4, 0.02f);
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				for (int i = 0; i < 3; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, -10f + i * 10f, 0f));
					// Two stones, the upper one reaching further.
					b.Hexa(new[]
					{
						new Vector3(-0.10f, -0.80f, 2.95f), new Vector3(0.10f, -0.80f, 2.95f), new Vector3(-0.11f, -0.50f, 2.95f), new Vector3(0.11f, -0.50f, 2.95f),
						new Vector3(-0.10f, -0.66f, 3.05f), new Vector3(0.10f, -0.66f, 3.05f), new Vector3(-0.11f, -0.50f, 3.16f), new Vector3(0.11f, -0.50f, 3.16f),
					}, 0.02f, 0);
					b.Hexa(new[]
					{
						new Vector3(-0.12f, -0.50f, 2.95f), new Vector3(0.12f, -0.50f, 2.95f), new Vector3(-0.13f, -0.20f, 2.95f), new Vector3(0.13f, -0.20f, 2.95f),
						new Vector3(-0.12f, -0.38f, 3.17f), new Vector3(0.12f, -0.38f, 3.17f), new Vector3(-0.13f, -0.20f, 3.31f), new Vector3(0.13f, -0.20f, 3.31f),
					}, 0.02f, 0);
					b.Pop();
				}
			});
			foreach (Facing cover in new[] { Facing.Shingle, Facing.Thatch })
			{
				Surface surface = cover == Facing.Thatch ? Surface.Thatch : Surface.Shingle;
				Add(list, PieceRole.ConeRoof, cover, "Cone Roof " + cover, 1f, b => ConePiece(b, surface));
			}
			Add(list, PieceRole.ConeTip, Facing.Any, "Cone Tip", 1f, b =>
			{
				b.Use(Surface.Metal);
				b.Lathe(new Vector3(0f, -0.35f, 0f), new[] { new Vector2(0.34f, 0f), new Vector2(0.17f, 0.24f), new Vector2(0.06f, 0.5f), new Vector2(0.05f, 0.62f), new Vector2(0.13f, 0.72f), new Vector2(0.13f, 0.80f), new Vector2(0.04f, 0.92f), new Vector2(0.025f, 1.3f), new Vector2(0f, 1.62f) }, 10);
			});

			Add(list, PieceRole.StoneFlight, Facing.Any, "Stone Flight", 1f, b => StoneSteps(b, 4));
			Add(list, PieceRole.StoneStep, Facing.Any, "Stone Step", 1f, b => StoneSteps(b, 1));
			Add(list, PieceRole.StairFill, Facing.Any, "Stair Fill", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-1f, -0.8f, -1.2f, 1f, 0f, 0f, 0f, -1, Faces.Top | Faces.Bottom);
				b.SolidBetween(-1f, -0.8f, -1.2f, 1f, 0f, 0f);
			});
			Add(list, PieceRole.SpiralStep, Facing.Any, "Spiral Step", 1f, b =>
			{
				const float outer = 1.4f, inner = 0.17f;
				b.Use(Surface.StoneTrim);
				b.RingSlab(outer, 0f, -11.6f, 11.6f, -0.2f, 0f, 2, 0.015f);
				// The riser and the back of the wedge.
				StructureMath.SinCos(11.6f, out float s, out float c);
				b.Quad(new Vector3(-s * outer, -0.2f, c * outer), new Vector3(-s * outer, 0f, c * outer), new Vector3(0f, 0f, 0f), new Vector3(0f, -0.2f, 0f));
				b.Quad(new Vector3(0f, -0.2f, 0f), new Vector3(0f, 0f, 0f), new Vector3(s * outer, 0f, c * outer), new Vector3(s * outer, -0.2f, c * outer));
				b.Lathe(Vector3.zero, new[] { new Vector2(inner, -0.2f), new Vector2(inner, 0f) }, 10);
				b.SolidBetween(-0.12f, -0.2f, -0.12f, 0.12f, 0f, 0.12f);
				b.Solid(new Vector3(0f, -0.1f, 0.48f), new Vector3(0.30f, 0.2f, 0.72f));
				b.Solid(new Vector3(0f, -0.1f, 1.12f), new Vector3(0.52f, 0.2f, 0.56f));
			});
			Add(list, PieceRole.StepBlock, Facing.Any, "Step Block", 1f, b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.5f, -0.2f, -0.2f, 0.5f, 0f, 0.2f, 0.02f, 0, Faces.None, true);
				b.SolidBetween(-0.5f, -0.2f, -0.2f, 0.5f, 0f, 0.2f);
			});

			Add(list, PieceRole.FlatRoof, Facing.Any, "Flat Roof Clay", 1f, b => FlatRoofPiece(b, Surface.Adobe));
			Add(list, PieceRole.FlatRoof, Facing.Stone, "Flat Roof Flags", 1f, b => FlatRoofPiece(b, Surface.Flagstone));
			Add(list, PieceRole.FlatRoof, Facing.Board, "Flat Roof Boards", 1f, b => FlatRoofPiece(b, Surface.Planks));
			Add(list, PieceRole.Parapet, Facing.Any, "Parapet Stone", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-1f, 0f, -0.14f, 1f, 0.84f, 0.14f, 0f, -1, Faces.Sides | Faces.Bottom | Faces.Top);
				b.Use(Surface.StoneTrim);
				b.Box(-1f, 0.84f, -0.2f, 1f, 0.95f, 0.2f, 0.03f, 0, Faces.Sides, true);
				b.SolidBetween(-1f, 0f, -0.16f, 1f, 0.95f, 0.16f);
			});
			Add(list, PieceRole.Parapet, Facing.Adobe, "Parapet Adobe", 1f, b =>
			{
				b.Use(Surface.Adobe);
				var top = new[] { new Vector2(-0.17f, 0f), new Vector2(-0.16f, 0.72f), new Vector2(-0.10f, 0.86f), new Vector2(0f, 0.90f), new Vector2(0.10f, 0.86f), new Vector2(0.16f, 0.72f), new Vector2(0.17f, 0f) };
				b.Sweep(new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f) }, top, new Vector3(0f, 1f, 0f), null, false, 60f);
				b.SolidBetween(-1f, 0f, -0.16f, 1f, 0.9f, 0.16f);
			});
			Add(list, PieceRole.ParapetPost, Facing.Any, "Parapet Post", 1f, b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.2f, 0f, -0.2f, 0.2f, 1.02f, 0.2f, 0.03f, 1, Faces.Bottom, true);
				b.Hexa(new[]
				{
					new Vector3(-0.24f, 1.02f, -0.24f), new Vector3(0.24f, 1.02f, -0.24f), new Vector3(-0.12f, 1.2f, -0.12f), new Vector3(0.12f, 1.2f, -0.12f),
					new Vector3(-0.24f, 1.02f, 0.24f), new Vector3(0.24f, 1.02f, 0.24f), new Vector3(-0.12f, 1.2f, 0.12f), new Vector3(0.12f, 1.2f, 0.12f),
				}, 0.02f);
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 1.15f, 0.2f);
			});
			Add(list, PieceRole.Battlement, Facing.Any, "Battlement", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-1f, 0f, -0.2f, 1f, 0.95f, 0.2f, 0f, -1, Faces.Sides | Faces.Bottom);
				b.Box(-0.55f, 0.95f, -0.2f, 0.55f, 1.75f, 0.2f, 0.02f, -1, Faces.Bottom | Faces.Top);
				b.Use(Surface.StoneTrim);
				b.Box(-0.62f, 1.75f, -0.26f, 0.62f, 1.88f, 0.26f, 0.035f, 0, Faces.None, true);
				b.Box(-1f, 0.95f, -0.23f, -0.55f, 1.03f, 0.23f, 0.02f, 0, Faces.Sides | Faces.Bottom, true);
				b.Box(0.55f, 0.95f, -0.23f, 1f, 1.03f, 0.23f, 0.02f, 0, Faces.Sides | Faces.Bottom, true);
				b.SolidBetween(-1f, 0f, -0.2f, 1f, 1.03f, 0.2f);
				b.SolidBetween(-0.58f, 1.03f, -0.2f, 0.58f, 1.88f, 0.2f);
			});
			Add(list, PieceRole.BattlementCorner, Facing.Any, "Battlement Corner", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.42f, 0f, -0.42f, 0.42f, 1.75f, 0.42f, 0.02f, -1, Faces.Bottom | Faces.Top);
				b.Use(Surface.StoneTrim);
				b.Box(-0.48f, 1.75f, -0.48f, 0.48f, 1.9f, 0.48f, 0.035f, 0, Faces.None, true);
				b.SolidBetween(-0.42f, 0f, -0.42f, 0.42f, 1.9f, 0.42f);
			});
			Add(list, PieceRole.Coping, Facing.Any, "Coping", 1f, b =>
			{
				b.Use(Surface.StoneTrim);
				for (int i = 0; i < (b.Fine ? 3 : 1); i++)
				{
					float w = b.Fine ? 2f / 3f : 2f;
					b.Box(-1f + i * w + 0.004f, 0f, -0.27f, -1f + (i + 1) * w - 0.004f, 0.12f, 0.27f, 0.025f, 0, Faces.None, true);
				}
				b.SolidBetween(-1f, 0f, -0.27f, 1f, 0.12f, 0.27f);
			});

			Add(list, PieceRole.Flagpole, Facing.Any, "Flagpole", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Round(Vector3.zero, new Vector3(0f, 4.1f, 0f), 0.055f, 0.038f, 8, false);
				b.SolidBetween(-0.08f, 0f, -0.08f, 0.08f, 2.2f, 0.08f);
				b.Use(Surface.Gilded);
				b.Ball(new Vector3(0f, 4.17f, 0f), new Vector3(0.08f, 0.09f, 0.08f), 10);
			});
			Add(list, PieceRole.Flag, Facing.Any, "Flag", 1f, b =>
			{
				// Hangs from its hoist at the pivot and flies towards +x.
				b.Use(Surface.Cloth);
				Vector3 At(float u, float v) => new Vector3(0.04f + u * 1.7f, -v * (1.05f - 0.12f * u) - 0.16f * u * u, (float)Math.Sin(u * 7.5f - v * 0.8f) * 0.13f * u);
				b.Cloth((u, v) => At(u, v * 0.42f), 12, 3);
				b.Cloth((u, v) => At(u, 0.58f + v * 0.42f), 12, 3);
				b.Use(Surface.ClothTrim);
				b.Cloth((u, v) => At(u, 0.42f + v * 0.16f), 12, 2);
			});
			Add(list, PieceRole.Banner, Facing.Any, "Banner", 1f, b =>
			{
				// Hangs down from a rod at the pivot, its face towards +z.
				b.Use(Surface.Timber);
				b.Round(new Vector3(-0.56f, 0f, 0.1f), new Vector3(0.56f, 0f, 0.1f), 0.025f, 0.025f, 6);
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2) b.Beam(new Vector3(k * 0.42f, 0.02f, 0f), new Vector3(k * 0.42f, 0f, 0.12f), 0.03f, 0.03f, new Vector3(0f, 1f, 0f));
				Vector3 At(float u, float v) => new Vector3((u - 0.5f) * 0.96f, -v * (2.25f + 0.32f * (1f - 2f * Math.Abs(u - 0.5f))), 0.1f + 0.05f * v * (float)Math.Sin(u * 9f + v * 2f));
				b.Use(Surface.Cloth);
				b.Cloth((u, v) => At(0.12f + u * 0.76f, v), 8, 6);
				b.Use(Surface.ClothTrim);
				b.Cloth((u, v) => At(u * 0.12f, v), 1, 6);
				b.Cloth((u, v) => At(0.88f + u * 0.12f, v), 1, 6);
				if (!b.Fine) return;
				// A sun for whoever has no arms of their own.
				var star = new List<Vector2>();
				for (int i = 0; i < 16; i++)
				{
					double a = Math.PI * i / 8;
					float r = i % 2 == 0 ? 0.25f : 0.13f;
					star.Add(new Vector2((float)Math.Sin(a) * r, -0.95f + (float)Math.Cos(a) * r));
				}
				b.Extrude(star, 0.135f, 0.165f, 0f, -1, false);
			});
			Add(list, PieceRole.Brazier, Facing.Any, "Brazier", 1f, b =>
			{
				b.Use(Surface.Metal);
				b.Lathe(new Vector3(0f, 0.72f, 0f), new[] { new Vector2(0.05f, 0f), new Vector2(0.24f, 0.05f), new Vector2(0.36f, 0.20f), new Vector2(0.40f, 0.31f), new Vector2(0.37f, 0.31f), new Vector2(0.32f, 0.20f), new Vector2(0.02f, 0.17f) }, 14);
				for (int i = 0; i < 3; i++)
				{
					StructureMath.SinCos(i * 120f + 30f, out float s, out float c);
					b.Tube(b.Fine ? PieceBuilder.Smooth(new[] { new Vector3(s * 0.40f, 0f, c * 0.40f), new Vector3(s * 0.22f, 0.40f, c * 0.22f), new Vector3(s * 0.33f, 0.88f, c * 0.33f) }, 3) : new List<Vector3> { new Vector3(s * 0.40f, 0f, c * 0.40f), new Vector3(s * 0.33f, 0.88f, c * 0.33f) }, 0.026f, 5);
				}
				Coals(b, new Vector3(0f, 0.92f, 0f), 0.30f, 0.42f);
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 1.05f, 0.3f);
				b.Mark(MarkKind.Brazier, new Vector3(0f, 1.15f, 0f));
			});
			Add(list, PieceRole.Torch, Facing.Any, "Torch", 1f, b =>
			{
				// On a wall at the pivot, leaning out towards +z.
				b.Use(Surface.Metal);
				b.Box(-0.05f, -0.16f, 0f, 0.05f, 0.10f, 0.025f, 0.008f, 1, Faces.Back);
				b.Tube(new[] { new Vector3(0f, -0.10f, 0.02f), new Vector3(0f, -0.08f, 0.13f), new Vector3(0f, 0.04f, 0.17f) }, 0.014f, 5);
				b.Lathe(new Vector3(0f, 0.03f, 0.17f), new[] { new Vector2(0.03f, 0f), new Vector2(0.055f, 0.08f), new Vector2(0.045f, 0.08f) }, 8);
				b.Use(Surface.Timber);
				b.Round(new Vector3(0f, -0.16f, 0.14f), new Vector3(0f, 0.24f, 0.20f), 0.022f, 0.030f, 6);
				b.Use(Swatch.Soot);
				b.Round(new Vector3(0f, 0.22f, 0.197f), new Vector3(0f, 0.36f, 0.218f), 0.042f, 0.046f, 7);
				Flame(b, new Vector3(0f, 0.34f, 0.215f), 0.055f, 0.24f);
				b.Mark(MarkKind.Torch, new Vector3(0f, 0.48f, 0.23f));
			});
			Add(list, PieceRole.Rubble, Facing.Any, "Rubble", 1f, b =>
			{
				b.Use(Surface.Stone);
				StructureRandom random = b.Random;
				int stones = b.Fine ? 9 : b.Middling ? 5 : 2;
				for (int i = 0; i < stones; i++)
				{
					float size = random.Between(0.09f, 0.24f);
					b.Push(new Vector3(random.Between(-0.8f, 0.8f), size * 0.35f, random.Between(-0.55f, 0.55f)), new Vector3(random.Between(-25f, 25f), random.Between(0f, 360f), random.Between(-25f, 25f)));
					b.Worn(-size, -size * 0.6f, -size * 0.75f, size, size * 0.6f, size * 0.75f, 0.06f, 0.03f);
					b.Pop();
				}
			});
			Add(list, PieceRole.RubbleHeap, Facing.Any, "Rubble Heap", 1f, b =>
			{
				b.Use(Surface.Rock);
				b.Drift(-1.35f, -1.1f, 1.35f, 1.1f, -0.06f, 0.42f, 7);
				b.Use(Surface.Stone);
				StructureRandom random = b.Random;
				int stones = b.Fine ? 26 : b.Middling ? 12 : 4;
				for (int i = 0; i < stones; i++)
				{
					float size = random.Between(0.12f, 0.32f);
					double a = random.Between(0f, 6.28f);
					float r = (float)Math.Sqrt(random.Value());
					float y = 0.40f * (1f - r) + 0.04f;
					b.Push(new Vector3((float)Math.Sin(a) * r * 1.2f, y, (float)Math.Cos(a) * r * 0.95f), new Vector3(random.Between(-35f, 35f), random.Between(0f, 360f), random.Between(-35f, 35f)));
					b.Worn(-size, -size * 0.6f, -size * 0.75f, size, size * 0.6f, size * 0.75f, 0.08f, 0.035f);
					b.Pop();
				}
				b.SolidBetween(-0.8f, 0f, -0.65f, 0.8f, 0.42f, 0.65f);
			});
			Add(list, PieceRole.Timbers, Facing.Any, "Fallen Timbers", 1f, b =>
			{
				b.Use(Surface.Timber);
				StructureRandom random = b.Random;
				for (int i = 0; i < (b.Middling ? 5 : 2); i++)
				{
					float x = random.Between(-0.5f, 0.5f), tip = random.Between(0.1f, 0.55f), turn = random.Between(-0.7f, 0.7f);
					b.Beam(new Vector3(x - turn, 0.06f, -1.3f), new Vector3(x + turn, 0.06f + tip, 1.2f), 0.15f, 0.15f, new Vector3(0f, 1f, 0f));
				}
				b.SolidBetween(-0.5f, 0f, -0.9f, 0.5f, 0.3f, 0.9f);
			});
			Add(list, PieceRole.Ladder, Facing.Any, "Ladder", 1f, b =>
			{
				// Leans on something behind it at z = 0 at the top.
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(new Vector3(k * 0.24f, 0f, 0.7f), new Vector3(k * 0.21f, 3.5f, 0f), 0.06f, 0.08f, new Vector3(0f, 0f, 1f));
				b.Solid(new Vector3(0f, 1.75f, 0.35f), new Vector3(0.52f, 0.08f, 3.57f), 78.69f);
				for (int i = 1; i < 11 && b.Middling; i++)
				{
					float t = i / 11f;
					b.Round(new Vector3(-0.25f, 3.5f * t, 0.7f * (1f - t)), new Vector3(0.25f, 3.5f * t, 0.7f * (1f - t)), 0.022f, 0.022f, 5);
				}
			});
			Add(list, PieceRole.Grate, Facing.Any, "Iron Grate", 1f, b =>
			{
				b.Use(Surface.Metal);
				int bars = b.Fine ? 6 : 3;
				for (int i = 0; i < bars; i++)
				{
					float x = -0.42f + 0.84f * i / (bars - 1f);
					b.Round(new Vector3(x, 0f, 0f), new Vector3(x, 1.2f, 0f), 0.02f, 0.02f, 5);
				}
				for (int i = 0; i < 3 && b.Middling; i++) b.Box(-0.5f, 0.16f + 0.42f * i, -0.015f, 0.5f, 0.20f + 0.42f * i, 0.015f, 0.004f, 0);
			});
		}

		/// <summary>A pointed tongue of fire for close by; the game's own flames burn on the mark.</summary>
		internal static void Flame(PieceBuilder b, Vector3 at, float radius, float height)
		{
			b.Use(Swatch.Flame);
			b.Lathe(at, new[] { new Vector2(radius * 0.5f, 0f), new Vector2(radius, height * 0.25f), new Vector2(radius * 0.7f, height * 0.55f), new Vector2(0f, height) }, 7);
			if (!b.Fine) return;
			b.Use(Swatch.Ember);
			b.Lathe(at + new Vector3(radius * 0.5f, 0f, radius * 0.35f), new[] { new Vector2(radius * 0.3f, 0f), new Vector2(radius * 0.6f, height * 0.2f), new Vector2(0f, height * 0.65f) }, 5);
		}

		/// <summary>A bed of glowing coals with a few flames.</summary>
		internal static void Coals(PieceBuilder b, Vector3 at, float radius, float height)
		{
			StructureRandom random = b.Random;
			int count = b.Fine ? 10 : 4;
			for (int i = 0; i < count; i++)
			{
				double a = Math.PI * 2.0 * i / count + random.Value();
				float r = radius * random.Between(0.25f, 0.85f), size = radius * random.Between(0.2f, 0.32f);
				b.Use(i % 3 == 0 ? Swatch.Soot : Swatch.Ember);
				b.Push(at + new Vector3((float)Math.Sin(a) * r, 0f, (float)Math.Cos(a) * r), new Vector3(random.Between(0f, 90f), random.Between(0f, 90f), 0f));
				b.Box(-size, -size, -size, size, size, size, size * 0.3f);
				b.Pop();
			}
			Flame(b, at, radius * 0.45f, height);
			if (!b.Fine) return;
			Flame(b, at + new Vector3(radius * 0.4f, 0f, -radius * 0.2f), radius * 0.28f, height * 0.7f);
			Flame(b, at + new Vector3(-radius * 0.35f, 0f, radius * 0.3f), radius * 0.26f, height * 0.6f);
		}

		private static void RoundPiece(PieceBuilder b, ArcHole? hole, int proud, bool passage = false)
		{
			b.RoundWall(RoundOuter, RoundInner, -15f, 15f, 0f, High, Surface.Stone, Surface.Stone, hole, passage);
			if (!b.Fine) return;
			b.Use(Surface.Stone);
			StructureRandom random = b.Random;
			for (int i = 0; i < 3 + proud; i++)
			{
				float turn = random.Between(-11f, 11f), y = random.Between(0.25f, High - 0.3f), sx = random.Between(0.13f, 0.21f), sy = random.Between(0.08f, 0.12f);
				if (hole != null && y > hole.Value.Bottom - 0.4f && y < hole.Value.Top + 0.5f && Math.Abs(turn) < 11f) continue;
				b.Push(Vector3.zero, new Vector3(0f, turn, 0f));
				b.Box(-sx, y - sy, RoundOuter - 0.05f, sx, y + sy, RoundOuter + 0.03f, 0.03f, -1, Faces.Back, true);
				b.Pop();
			}
		}

		/// <summary>The cut end of a round wall: an upright face from the inside to the outside.</summary>
		private static void RoundCheek(PieceBuilder b, float outer, float inner, float degrees, float y0, float y1, bool from)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			var o = new Vector3(s * outer, 0f, c * outer);
			var i = new Vector3(s * inner, 0f, c * inner);
			Vector3 low = new Vector3(0f, y0, 0f), high = new Vector3(0f, y1, 0f);
			if (from) b.Quad(o + low, o + high, i + high, i + low);
			else b.Quad(i + low, i + high, o + high, o + low);
		}

		private static void RoundFloorPiece(PieceBuilder b, Surface top)
		{
			b.Use(top);
			b.RingSlab(RoundInner + 0.06f, 0f, -15f, 15f, -0.2f, 0f, 4, 0.005f);
			if (b.Middling && top == Surface.Planks)
			{
				b.Use(Surface.Timber);
				b.Box(-0.09f, -0.40f, 0.12f, 0.09f, -0.2f, RoundInner + 0.02f, 0.02f, 2, Faces.Top | Faces.Ends & Faces.Top, true);
			}
			// In steps along the wedge: one box as wide as its rim would stand out into the stair well beside it.
			float[] cuts = { 0f, 1.25f, 1.9f, RoundInner };
			for (int i = 0; i < 3; i++)
			{
				float half = cuts[i + 1] * (float)Math.Tan(Math.PI / 12.0);
				b.SolidBetween(-half, -0.2f, cuts[i], half, 0f, cuts[i + 1]);
			}
		}

		private static void RoundFloorCore(PieceBuilder b, Surface top)
		{
			b.Use(top);
			b.RingSlab(1.45f, 0f, -15f, 15f, -0.2f, 0f, 3, 0.005f);
			b.Solid(new Vector3(0f, -0.1f, 0.71f), new Vector3(0.76f, 0.2f, 1.42f));
		}

		private static void ConePiece(PieceBuilder b, Surface cover)
		{
			const float outer = 3.4f, high = 4f;
			bool thatch = cover == Surface.Thatch;
			int courses = b.Fine ? thatch ? 5 : 11 : b.Middling ? 4 : 1;
			var profile = new List<Vector2>();
			float lip = b.Level > 1 ? 0f : thatch ? 0.10f : 0.045f;
			for (int i = 0; i < courses; i++)
			{
				float t0 = i / (float)courses, t1 = (i + 1f) / courses;
				profile.Add(new Vector2(outer * (1f - t0) + lip * (1f - t0) + 0.02f, high * t0));
				profile.Add(new Vector2(Math.Max(0.02f, outer * (1f - t1)), high * t1 + (i < courses - 1 ? lip * 0.4f : 0f)));
			}
			b.Use(cover);
			b.Lathe(new Vector3(0f, 0f, 0f), profile.ToArray(), 4, -15f, 15f, 30f);
			b.Use(Surface.Planks);
			b.Lathe(new Vector3(0f, -0.16f, 0f), new[] { new Vector2(0.02f, high), new Vector2(outer - 0.02f, 0f), new Vector2(outer + 0.04f, 0f), new Vector2(outer + 0.05f, 0.17f) }, 4, -15f, 15f, 30f);
			if (!b.Middling) return;
			b.Use(Surface.Timber);
			b.Push(Vector3.zero, new Vector3(0f, -7.5f, 0f));
			for (int i = 0; i < 2; i++)
			{
				b.Push(Vector3.zero, new Vector3(0f, i * 15f, 0f));
				b.Beam(new Vector3(0f, -0.10f, outer - 0.06f), new Vector3(0f, high * 0.9f - 0.24f, 0.34f), 0.09f, 0.14f, new Vector3(0f, 1f, 0f));
				b.Pop();
			}
			b.Pop();
		}

		/// <summary>Stone steps climbing towards −z, with a smooth ramp to walk on; flights set end to end make one ramp.</summary>
		private static void StoneSteps(PieceBuilder b, int steps)
		{
			const float tread = 0.3f;
			float run = steps * tread, rise = steps * Riser;
			b.Ramp(1f, tread, 0f, -(run - tread), rise, 0.16f);
			b.SolidBetween(-1f, rise - 0.16f, -run, 1f, rise, -(run - tread));
			if (b.Level > 1)
			{
				b.Use(Surface.StoneTrim);
				b.Hexa(new[]
				{
					new Vector3(-1f, 0f, -run), new Vector3(1f, 0f, -run), new Vector3(-1f, rise, -run), new Vector3(1f, rise, -run),
					new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(-1f, Riser * 0.5f, 0f), new Vector3(1f, Riser * 0.5f, 0f),
				}, 0f);
				return;
			}
			b.Use(Surface.StoneTrim);
			for (int i = 0; i < steps; i++)
			{
				float z = -i * tread, y = i * Riser;
				// Two stones to a step, the joint now here, now there.
				float joint = b.Fine ? b.Random.Between(-0.4f, 0.4f) : 1f;
				b.Box(-1f, y, z - tread - 0.04f, joint - (b.Fine ? 0.004f : 0f), y + Riser, z + 0.03f, 0.018f, 0, Faces.Bottom | Faces.Back, true);
				if (b.Fine) b.Box(joint + 0.004f, y, z - tread - 0.04f, 1f, y + Riser, z + 0.03f, 0.018f, 0, Faces.Bottom | Faces.Back, true);
			}
			b.Use(Surface.Stone);
			for (int i = 1; i < steps; i++) b.Box(-1f, i * Riser - Riser, -run, 1f, i * Riser, -i * tread, 0f, -1, Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
			b.Quad(new Vector3(-1f, 0f, -run), new Vector3(-1f, rise, -run), new Vector3(1f, rise, -run), new Vector3(1f, 0f, -run));
		}

		private static void FlatRoofPiece(PieceBuilder b, Surface top)
		{
			b.Use(top);
			b.Box(-1f, -0.24f, -1f, 1f, 0f, 1f, 0f, -1, Faces.Sides | Faces.Front | Faces.Back | Faces.Bottom);
			b.Use(top == Surface.Adobe ? Surface.Planks : top);
			b.Box(-1f, -0.24f, -1f, 1f, 0f, 1f, 0f, -1, Faces.Sides | Faces.Front | Faces.Back | Faces.Top);
			if (b.Middling)
			{
				b.Use(Surface.Timber);
				for (int i = 0; i < 2; i++) b.Round(new Vector3(-0.5f + i, -0.32f, -1f), new Vector3(-0.5f + i, -0.32f, 1f), 0.09f, 0.09f, 7, false, false);
			}
			b.SolidBetween(-1f, -0.24f, -1f, 1f, 0f, 1f);
		}
	}
}
