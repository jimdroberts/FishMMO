using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Palisades and what soldiers throw up in a hurry.</summary>
	internal static partial class WallsParts
	{
		private static void Timber(List<BuiltinPiece> list)
		{
			for (int n = 1; n <= 3; n++) Panel(list, WallsPart.Palisade, "Palisade " + n, b => Logs(b, 3.42f));
			list.Add(WallsPart.PalisadePost, Facing.Any, "Palisade Post", b =>
			{
				b.Use(Surface.Log);
				Pointed(b, new Vector3(0f, 0f, 0f), 3.95f, 0.23f, 12);
				b.Use(Surface.Rope);
				for (int i = 0; i < 2 && b.Fine; i++) b.Lathe(new Vector3(0f, 0.95f + i * 1.5f, 0f), new[] { new Vector2(0.23f, -0.12f), new Vector2(0.26f, -0.08f), new Vector2(0.26f, 0.08f), new Vector2(0.23f, 0.12f) }, 12);
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 3.8f, 0.22f);
			}).Breaks = true;
			list.Add(WallsPart.PalisadeWalk, Facing.Any, "Palisade Walk", b =>
			{
				b.Use(Surface.Planks);
				for (int i = 0; i < (b.Fine ? 5 : 1); i++)
				{
					float n = b.Fine ? 5f : 1f, z0 = -1.7f + 1.5f * i / n, z1 = -1.7f + 1.5f * (i + 1f) / n;
					b.Box(-1f, -0.07f - (b.Fine ? b.Random.Between(0f, 0.008f) : 0f), z0 + 0.006f, 1f, 0f, z1 - 0.006f, b.Fine ? 0.01f : 0f, 0, Faces.None, true);
				}
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.62f - 0.08f, -0.24f, -1.74f, k * 0.62f + 0.08f, -0.07f, -0.1f, b.Fine ? 0.02f : 0f, 2, Faces.None, true);
					if (b.Middling) b.Beam(new Vector3(k * 0.62f, -1.15f, -0.16f), new Vector3(k * 0.62f, -0.2f, -1.3f), 0.12f, 0.13f, new Vector3(0f, 1f, 0f));
				}
				b.SolidBetween(-1.002f, -0.2f, -1.7f, 1.002f, 0f, -0.15f);
			}).Joins = true;
			list.Add(WallsPart.PalisadeGate, Facing.Any, "Palisade Gateway", b =>
			{
				b.Use(Surface.Log);
				for (int k = -1; k <= 1; k += 2)
				{
					Pointed(b, new Vector3(k * 1.62f, 0f, 0f), 4.5f, 0.22f, 12);
					b.SolidBetween(k * 1.62f - 0.22f, 0f, -0.22f, k * 1.62f + 0.22f, 4.4f, 0.22f);
					Pointed(b, new Vector3(k * 1.9f, 0f, 0.02f), 3.5f, 0.1f, 8);
					// Braces hold the posts from behind.
					b.Round(new Vector3(k * 1.95f, 0f, -1.35f), new Vector3(k * 1.7f, 2.7f, -0.12f), 0.11f, 0.1f, b.Sides(8));
					b.SolidBetween(k * 1.85f - 0.14f, 0f, -1.42f, k * 1.85f + 0.14f, 2.2f, -0.1f);
				}
				b.Round(new Vector3(-1.98f, 3.24f, 0.26f), new Vector3(1.98f, 3.24f, 0.26f), 0.17f, 0.15f, b.Sides(10));
				b.Round(new Vector3(-1.98f, 3.24f, -0.26f), new Vector3(1.98f, 3.24f, -0.26f), 0.15f, 0.17f, b.Sides(10));
				b.Use(Surface.Planks);
				if (b.Middling) for (int i = 0; i < 9; i++) Pike(b, -1.2f + i * 0.3f, 3.1f, 3.92f + b.Random.Between(-0.05f, 0.05f));
				b.Use(Surface.Rope);
				for (int k = -1; k <= 1 && b.Fine; k += 2) b.Box(k * 1.62f - 0.26f, 3.08f, -0.45f, k * 1.62f + 0.26f, 3.4f, 0.46f, 0.03f, 1);
				b.SolidBetween(-1.4f, 3.05f, -0.4f, 1.4f, 3.5f, 0.4f);
			});
			list.Add(WallsPart.PalisadeGateLeaf, Facing.Any, "Palisade Gate", b =>
			{
				const float wide = 1.38f, high = 2.86f;
				b.Use(Surface.Log);
				for (int i = 0; i < 6; i++)
				{
					float x = 0.12f + i * (wide - 0.24f) / 5f;
					b.Round(new Vector3(x, 0.08f, 0f), new Vector3(x, high - 0.08f * (i % 2), 0f), 0.115f, 0.108f, b.Sides(8));
				}
				b.Use(Surface.Timber);
				foreach (float y in new[] { 0.42f, 2.2f }) b.Box(0.02f, y, -0.2f, wide, y + 0.2f, -0.09f, 0.015f, 0, Faces.None, true);
				b.Beam(new Vector3(0.15f, 0.62f, -0.145f), new Vector3(wide - 0.15f, 2.2f, -0.145f), 0.08f, 0.17f, new Vector3(0f, 1f, 0f));
				b.Use(Swatch.Iron);
				foreach (float y in new[] { 0.47f, 2.25f }) b.Box(-0.03f, y, 0.1f, 0.9f, y + 0.1f, 0.13f, 0.005f, 0);
			});
			list.Add(WallsPart.TimberStile, Facing.Any, "Timber Stile", b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					// Two leaning strings each side meet over the fence.
					for (int side = -1; side <= 1; side += 2) b.Beam(new Vector3(k * 0.46f, -0.05f, side * 1.7f), new Vector3(k * 0.46f, 1.18f, side * 0.18f), 0.07f, 0.2f, new Vector3(0f, 1f, 0f));
					b.Box(k * 0.56f - 0.05f, -0.3f, -0.05f, k * 0.56f + 0.05f, 2.15f, 0.05f, 0.015f, 1, Faces.Bottom, true);
				}
				b.Use(Surface.Planks);
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 5; i++)
					{
						float y = 0.2f * (i + 1f), z = side * (1.62f - i * 0.29f);
						b.Box(-0.52f, y - 0.05f, z - 0.17f, 0.52f, y, z + 0.17f, 0.012f, 0, Faces.None, true);
						b.SolidBetween(-0.5f, y - 0.2f, Math.Min(z - 0.17f, z + 0.17f), 0.5f, y, Math.Max(z - 0.17f, z + 0.17f));
					}
				}
				b.Box(-0.52f, 1.15f, -0.26f, 0.52f, 1.2f, 0.26f, 0.012f, 0, Faces.None, true);
				b.SolidBetween(-0.5f, 0.9f, -0.26f, 0.5f, 1.2f, 0.26f);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 0.56f - 0.05f, 0f, -0.05f, k * 0.56f + 0.05f, 2.1f, 0.05f);
			});

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.StakeHedge, "Stake Hedge " + n, b =>
			{
				b.Use(Surface.Log);
				b.Round(new Vector3(-1f, 0.72f, 0f), new Vector3(1f, 0.72f, 0f), 0.1f, 0.1f, b.Sides(9));
				int stakes = b.Middling ? 8 : 4;
				for (int i = 0; i < stakes; i++)
				{
					float x = -1f + 2f * (i + 0.5f) / stakes, side = i % 2 == 0 ? 1f : -1f, r = b.Random.Between(0.05f, 0.065f), reach = b.Random.Between(0.95f, 1.15f), over = b.Random.Between(-0.05f, 0.05f);
					var way = new Vector3(over, 0.98f, side * reach);
					var foot = new Vector3(x - over * 0.7f, -0.12f, -side * 0.98f);
					Vector3 tip = new Vector3(x, 0.72f, 0f) + way;
					Vector3 neck = Vector3.Lerp(foot, tip, 0.86f);
					b.Round(foot, neck, r, r * 0.95f, b.Sides(8), true, false);
					b.Use(Surface.Timber);
					b.Round(neck, tip, r * 0.95f, 0.004f, b.Sides(8), false, false);
					b.Use(Surface.Log);
				}
				b.Use(Surface.Rope);
				for (int i = 0; i < stakes && b.Fine; i++) b.Box(-1f + 2f * (i + 0.5f) / stakes - 0.07f, 0.6f, -0.12f, -1f + 2f * (i + 0.5f) / stakes + 0.07f, 0.84f, 0.12f, 0.03f, 0);
				b.SolidBetween(-1f, 0f, -0.5f, 1f, 1.3f, 0.5f);
			});

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.Barricade, "Barricade " + n, b =>
			{
				b.Use(Surface.Planks);
				int boards = b.Fine ? 9 : 5;
				for (int i = 0; i < boards; i++)
				{
					float x = b.Random.Between(-0.45f, 0.45f), y = 0.25f + i * 1.05f / boards, turn = b.Random.Between(-16f, 16f), half = Math.Min(1f - Math.Abs(x), b.Random.Between(0.6f, 0.95f));
					b.Push(new Vector3(x, y, 0.14f + b.Random.Between(0f, 0.12f)), new Vector3(-12f, 0f, turn));
					b.Box(-half, -0.1f, -0.025f, half, 0.1f, 0.025f, b.Fine ? 0.01f : 0f, 0, Faces.None, true);
					b.Pop();
				}
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(new Vector3(k * 0.78f, 0f, -0.95f), new Vector3(k * 0.7f, 1.45f, 0.14f), 0.12f, 0.13f, new Vector3(0f, 1f, 0f));
					b.Beam(new Vector3(k * 0.8f, -0.1f, 0.38f), new Vector3(k * 0.72f, 1.6f, 0.02f), 0.12f, 0.12f, new Vector3(0f, 0f, 1f));
				}
				b.Beam(new Vector3(-1f, 0.2f, 0.05f), new Vector3(1f, 0.2f, 0.05f), 0.13f, 0.14f, new Vector3(0f, 1f, 0f));
				// A sack wall fills it up behind, and a table lies on its side.
				b.Use(Swatch.Sack);
				for (int i = 0; i < (b.Middling ? 8 : 4); i++) b.Boulder(new Vector3(-0.75f + (i % 4) * 0.5f, 0.17f + i / 4 * 0.27f, -0.24f), new Vector3(0.28f, 0.17f, 0.2f), 0.12f, b.Fine ? 4 : 3, 0f);
				b.SolidBetween(-1f, 0f, -0.45f, 1f, 1.35f, 0.4f);
			});

			list.Add(WallsPart.Mantlet, Facing.Any, "Mantlet", b =>
			{
				b.Use(Surface.Planks);
				b.Push(new Vector3(0f, 0.12f, 0f), new Vector3(-14f, 0f, 0f));
				int boards = b.Middling ? 7 : 1;
				for (int i = 0; i < boards; i++)
				{
					float x0 = -0.95f + 1.9f * i / boards, x1 = -0.95f + 1.9f * (i + 1f) / boards;
					b.Box(x0 + 0.005f, 0f, -0.03f, x1 - 0.005f, 1.95f + (b.Fine ? b.Random.Between(-0.05f, 0.05f) : 0f), 0.03f, b.Fine ? 0.01f : 0f, 1, Faces.None, true);
				}
				b.Use(Surface.Timber);
				foreach (float y in new[] { 0.3f, 1.55f }) b.Box(-1f, y, -0.12f, 1f, y + 0.14f, -0.03f, 0.015f, 0, Faces.None, true);
				b.Use(Surface.Hide);
				b.Box(-0.97f, 0.9f, 0.03f, 0.97f, 1.98f, 0.055f, 0.01f, 1);
				b.Pop();
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(new Vector3(k * 0.7f, 0f, -1.25f), new Vector3(k * 0.7f, 1.55f, -0.48f), 0.09f, 0.1f, new Vector3(0f, 1f, 0f));
				b.Use(Swatch.Iron);
				for (int k = -1; k <= 1 && b.Fine; k += 2) b.Ball(new Vector3(k * 0.5f, 0.75f, -0.09f), new Vector3(0.05f, 0.05f, 0.05f), 7);
				b.SolidBetween(-1f, 0f, -0.55f, 1f, 1.95f, 0.1f);
			});
		}

		/// <summary>A log in the ground with its head cut to a point.</summary>
		private static void Pointed(PieceBuilder b, Vector3 foot, float high, float r, int sides)
		{
			b.Use(Surface.Log);
			float neck = high - r * 2.4f;
			b.Round(foot - new Vector3(0f, 0.4f, 0f), foot + new Vector3(0f, neck, 0f), r, r * 0.95f, b.Sides(sides), false, false);
			b.Use(Surface.Timber);
			b.Round(foot + new Vector3(0f, neck, 0f), foot + new Vector3(0f, high, 0f), r * 0.95f, 0.012f, b.Sides(sides), false, false);
			b.Use(Surface.Log);
		}

		private static void Pike(PieceBuilder b, float x, float y0, float y1)
		{
			b.Extrude(new[] { new Vector2(x - 0.12f, y0), new Vector2(x + 0.12f, y0), new Vector2(x + 0.12f, y1 - 0.18f), new Vector2(x, y1), new Vector2(x - 0.12f, y1 - 0.18f) }, -0.03f, 0.03f, b.Fine ? 0.01f : 0f, 1);
		}

		private static void Logs(PieceBuilder b, float high)
		{
			// Nine to a length, split hairs apart, every one its own height.
			int logs = b.Middling ? 8 : 5;
			for (int i = 0; i < logs; i++)
			{
				float r = 1f / logs, x = -1f + 2f * (i + 0.5f) / logs, tall = high + (i == 0 || i == logs - 1 ? 0f : b.Random.Between(-0.16f, 0.14f));
				Pointed(b, new Vector3(x, 0f, b.Fine ? b.Random.Between(-0.02f, 0.02f) : 0f), tall, r * 0.99f, 9);
			}
			b.Use(Surface.Timber);
			foreach (float y in new[] { 0.85f, 2.35f }) b.Box(-1f, y, -0.27f, 1f, y + 0.17f, -0.1f, 0f, 0, Faces.None, true);
			b.Use(Surface.Rope);
			for (int i = 0; i < 4 && b.Fine; i++) b.Box(-0.94f + i * 0.5f + 0.12f, 0.8f + 1.5f * (i % 2), -0.29f, -0.94f + i * 0.5f + 0.24f, 1.06f + 1.5f * (i % 2), 0.0f, 0.02f, 1, Faces.Front);
			b.SolidBetween(-1f, 0f, -0.14f, 1f, high, 0.14f);
		}
	}
}
