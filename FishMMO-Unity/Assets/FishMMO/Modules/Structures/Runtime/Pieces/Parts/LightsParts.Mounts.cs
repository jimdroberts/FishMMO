using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What lamps stand on and hang from.</summary>
	internal static partial class LightsParts
	{
		internal const float PostTop = 2.4f, PillarTop = 1.1f;

		private static void AddMounts(List<BuiltinPiece> list)
		{
			list.Add(LightsPart.Post, Facing.Timber, "Lamp Post Squared", b =>
			{
				PostSolid(b);
				b.Use(Surface.Timber);
				b.Box(-0.075f, -0.04f, -0.075f, 0.075f, PostTop - 0.06f, 0.075f, 0.02f, 1, Faces.Bottom, true);
				b.Box(-0.13f, PostTop - 0.06f, -0.13f, 0.13f, PostTop, 0.13f, 0.016f, 0, Faces.None, true);
				if (!b.Middling) return;
				// Four braces on crossed sills keep it upright.
				b.Box(-0.42f, -0.04f, -0.055f, 0.42f, 0.1f, 0.055f, 0.016f, 0, Faces.Bottom, true);
				b.Box(-0.055f, -0.04f, -0.42f, 0.055f, 0.1f, 0.42f, 0.016f, 2, Faces.Bottom, true);
				for (int i = 0; i < 4; i++) b.Beam(Round(i * 90f, 0.36f, 0.08f), Round(i * 90f, 0.06f, 0.56f), 0.06f, 0.07f, Round(i * 90f, 1f), 0.012f);
				if (!b.Fine) return;
				b.Use(Swatch.Iron);
				b.Box(-0.083f, 1.98f, -0.083f, 0.083f, 2.02f, 0.083f, 0.004f);
			});
			list.Add(LightsPart.Post, Facing.Timber, "Lamp Post Chamfered", b =>
			{
				PostSolid(b);
				b.Use(Surface.Carved);
				b.Worn(-0.2f, -0.06f, -0.2f, 0.2f, 0.24f, 0.2f, 0.02f, 0.03f, -1, Faces.Bottom);
				b.Use(Surface.Timber);
				b.Lathe(V(0f, 0.22f, 0f), new[] { P(0.115f, 0f), P(0.115f, 0.34f), P(0.078f, 0.42f), P(0.070f, 1.62f), P(0.105f, 1.70f), P(0.105f, 1.94f), P(0.07f, 1.99f), P(0.07f, 2.06f), P(0.14f, 2.12f), P(0.14f, 2.18f), P(0f, 2.18f) }, 8);
			});
			list.Add(LightsPart.Post, Facing.Log, "Lamp Post Rough", b =>
			{
				PostSolid(b);
				b.Use(Surface.Log);
				var way = new[] { V(0f, 0f, 0f), V(0.03f, 0.7f, -0.02f), V(-0.025f, 1.5f, 0.02f), V(0f, PostTop, 0f) };
				b.Tube(b.Middling ? Smooth(way, b.Fine ? 3 : 1) : new List<Vector3>(way), 0.085f, 8, b.Middling ? b.Fine ? new[] { 1.25f, 1.12f, 1.05f, 1f, 1f, 0.98f, 0.95f, 0.92f, 0.95f, 0.95f } : new[] { 1.25f, 1f, 0.95f, 0.95f } : null);
				if (!b.Middling) return;
				b.Tube(new[] { V(0.02f, 1.35f, 0f), V(0.14f, 1.5f, 0.05f), V(0.17f, 1.6f, 0.06f) }, 0.022f, 5, new[] { 1.4f, 1f, 0.7f });
				b.Use(Surface.Rock);
				for (int i = 0; i < 5; i++) b.Boulder(Round(i * 72f + b.Random.Between(-15f, 15f), 0.17f, 0.05f), V(0.12f, 0.1f, 0.1f) * b.Random.Between(0.8f, 1.2f), 0.3f, 3);
			});
			list.Add(LightsPart.Post, Facing.Stone, "Lamp Post Stone", b =>
			{
				PostSolid(b, 0.17f);
				b.Use(Surface.Carved);
				b.Worn(-0.27f, -0.1f, -0.27f, 0.27f, 0.16f, 0.27f, 0.02f, 0.03f, -1, Faces.Bottom);
				b.Hexa(new[] { V(-0.17f, 0.15f, -0.17f), V(0.17f, 0.15f, -0.17f), V(-0.12f, 2.2f, -0.12f), V(0.12f, 2.2f, -0.12f), V(-0.17f, 0.15f, 0.17f), V(0.17f, 0.15f, 0.17f), V(-0.12f, 2.2f, 0.12f), V(0.12f, 2.2f, 0.12f) }, 0.035f, 1);
				b.Hexa(new[] { V(-0.12f, 2.19f, -0.12f), V(0.12f, 2.19f, -0.12f), V(-0.19f, 2.31f, -0.19f), V(0.19f, 2.31f, -0.19f), V(-0.12f, 2.19f, 0.12f), V(0.12f, 2.19f, 0.12f), V(-0.19f, 2.31f, 0.19f), V(0.19f, 2.31f, 0.19f) }, 0.01f);
				b.Box(-0.19f, 2.31f, -0.19f, 0.19f, PostTop, 0.19f, 0.018f);
			});
			list.Add(LightsPart.Post, Facing.Metal, "Lamp Post Iron", b =>
			{
				PostSolid(b);
				b.Use(Surface.Metal);
				b.Lathe(Vector3.zero, new[] { P(0.21f, 0f), P(0.21f, 0.09f), P(0.15f, 0.13f), P(0.115f, 0.5f), P(0.135f, 0.55f), P(0.115f, 0.6f), P(0.055f, 0.68f), P(0.042f, 1.9f), P(0.075f, 1.95f), P(0.075f, 2.0f), P(0.04f, 2.06f), P(0.045f, 2.28f), P(0.12f, 2.36f), P(0.12f, PostTop), P(0f, PostTop) }, 10);
				if (!b.Fine) return;
				for (int i = 0; i < 8; i++) b.Beam(Round(i * 45f, 0.155f, 0.13f), Round(i * 45f, 0.12f, 0.5f), 0.022f, 0.022f, Round(i * 45f, 1f), 0.006f);
			});
			list.Add(LightsPart.Post, Facing.Bamboo, "Lamp Post Bamboo", b =>
			{
				PostSolid(b);
				// Three canes of different age, bound together.
				for (int k = 0; k < (b.Middling ? 3 : 1); k++)
				{
					float r = b.Middling ? 0.05f - 0.006f * k : 0.08f, top = k == 0 ? PostTop : k == 1 ? 2.05f : 1.55f;
					Cane(b, b.Middling ? Round(k * 120f, 0.05f) : Vector3.zero, (b.Middling ? Round(k * 120f, 0.035f) : Vector3.zero) + V(0f, top, 0f), r);
				}
				Lashing(b, V(0f, 0.5f, 0f), 0.098f, 0.1f);
				Lashing(b, V(0f, 1.4f, 0f), 0.09f, 0.1f);
				Lashing(b, V(0f, 1.98f, 0f), 0.08f, 0.08f);
				b.Use(Surface.Planks);
				b.Lathe(V(0f, PostTop - 0.03f, 0f), new[] { P(0f, 0f), P(0.13f, 0f), P(0.13f, 0.03f), P(0f, 0.03f) }, 10);
			});
			list.Add(LightsPart.Post, Facing.Bone, "Lamp Post Rib", b =>
			{
				PostSolid(b);
				b.Use(Surface.Bone);
				var way = new List<Vector3> { V(0f, 0f, 0.05f), V(0f, 0.6f, 0.11f), V(0f, 1.3f, 0.1f), V(0f, 1.95f, 0.03f), V(0f, PostTop - 0.05f, 0f) };
				b.Sweep(b.Fine ? Smooth(way, 2) : way, new[] { P(-0.05f, -0.07f), P(0.05f, -0.07f), P(0.075f, 0f), P(0.05f, 0.07f), P(-0.05f, 0.07f), P(-0.075f, 0f) }, V(0f, 0f, 1f), b.Fine ? new[] { 1.5f, 1.3f, 1.15f, 1.05f, 1f, 0.95f, 0.9f, 0.9f, 1f } : new[] { 1.5f, 1.15f, 1f, 0.9f, 1f });
				b.Ball(V(0f, PostTop - 0.08f, 0f), V(0.14f, 0.08f, 0.13f), 10);
				if (!b.Middling) return;
				b.Use(Surface.Rock);
				for (int i = 0; i < 6; i++) b.Boulder(Round(i * 60f, 0.2f, 0.06f) + V(0f, 0f, 0.05f), V(0.13f, 0.12f, 0.11f) * b.Random.Between(0.8f, 1.25f), 0.3f, 3);
				Lashing(b, V(0f, 1.95f, 0.02f), 0.1f, 0.12f);
			});
			list.Add(LightsPart.Post, Facing.Adobe, "Lamp Post Clay", b =>
			{
				PostSolid(b, 0.2f);
				b.Use(Surface.Adobe);
				b.Lathe(Vector3.zero, new[] { P(0.31f, 0f), P(0.27f, 0.12f), P(0.2f, 0.3f), P(0.17f, 1.2f), P(0.15f, 2.1f), P(0.21f, 2.22f), P(0.22f, 2.34f), P(0.19f, PostTop), P(0f, PostTop) }, 12, 0f, 360f, 70f);
				if (!b.Fine) return;
				b.Use(Surface.Paint);
				foreach (float y in new[] { 1.72f, 1.86f }) b.Lathe(V(0f, y, 0f), new[] { P(0.158f, -0.022f), P(0.168f, -0.018f), P(0.167f, 0.018f), P(0.157f, 0.022f) }, 12);
				for (int i = 0; i < 8; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 45f, 0f));
					b.Extrude(new[] { P(-0.035f, 1.745f), P(0.035f, 1.745f), P(0f, 1.835f) }, 0.15f, 0.166f, 0f, -1, false);
					b.Pop();
				}
			});
			list.Add(LightsPart.Post, Facing.Marble, "Lamp Post Fluted", b =>
			{
				PostSolid(b, 0.14f);
				b.Use(Surface.Marble);
				b.Lathe(Vector3.zero, new[] { P(0.24f, 0f), P(0.24f, 0.08f), P(0.19f, 0.11f), P(0.20f, 0.17f), P(0.14f, 0.22f) }, 12);
				int flutes = b.Fine ? 10 : 0;
				if (flutes > 0)
				{
					var rings = new List<Vector3[]>();
					foreach (float y in new[] { 0.2f, 1.2f, 2.12f })
					{
						float r = 0.125f - 0.035f * (y / 2.12f);
						var ring = new Vector3[flutes * 2];
						for (int i = 0; i < ring.Length; i++) ring[i] = Round(360f * i / ring.Length + y * 14f, (i & 1) == 0 ? r : r * 0.83f, y);
						rings.Add(ring);
					}
					Skin(b, rings);
				}
				else b.Round(V(0f, 0.2f, 0f), V(0f, 2.12f, 0f), 0.12f, 0.085f, 10, false, false);
				b.Lathe(V(0f, 2.1f, 0f), new[] { P(0.085f, 0f), P(0.11f, 0.03f), P(0.09f, 0.07f), P(0.17f, 0.22f), P(0.17f, 0.3f), P(0f, 0.3f) }, 12);
				if (!b.Fine) return;
				b.Use(Surface.Gilded);
				Hoop(b, V(0f, 2.13f, 0f), 0.112f, 0.012f);
				Hoop(b, V(0f, 0.215f, 0f), 0.15f, 0.012f);
			});
			list.Add(LightsPart.Post, Facing.Thatch, "Lamp Post Palm", b =>
			{
				PostSolid(b, 0.12f);
				b.Use(Surface.Log);
				// A palm's trunk: collar over collar where the leaves were.
				int rings = b.Fine ? 13 : b.Middling ? 7 : 1;
				var profile = new List<Vector2> { P(0.2f, 0f), P(0.15f, 0.12f) };
				for (int i = 0; i < rings; i++)
				{
					float y0 = 0.12f + 2.16f * i / rings, y1 = 0.12f + 2.16f * (i + 1) / rings, r = 0.125f - 0.035f * i / rings;
					profile.Add(P(r, y0 + 0.01f));
					profile.Add(P(r + 0.028f, y1));
				}
				profile.Add(P(0.13f, 2.34f));
				profile.Add(P(0.13f, PostTop));
				profile.Add(P(0f, PostTop));
				b.Lathe(Vector3.zero, profile.ToArray(), 9, 0f, 360f, 30f);
			});
			list.Add(LightsPart.Post, Facing.Reed, "Lamp Post Reeds", b =>
			{
				PostSolid(b, 0.15f);
				b.Use(Surface.Reed);
				b.Lathe(Vector3.zero, new[] { P(0.2f, 0f), P(0.16f, 0.3f), P(0.145f, 0.42f), P(0.16f, 0.55f), P(0.15f, 1.1f), P(0.13f, 1.2f), P(0.145f, 1.3f), P(0.14f, 1.9f), P(0.12f, 2.0f), P(0.17f, 2.3f), P(0.185f, PostTop), P(0f, PostTop) }, 12, 0f, 360f, 70f);
				Lashing(b, V(0f, 0.42f, 0f), 0.15f, 0.08f);
				Lashing(b, V(0f, 1.2f, 0f), 0.135f, 0.08f);
				Lashing(b, V(0f, 2.0f, 0f), 0.125f, 0.08f);
				if (!b.Middling) return;
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, PostTop - 0.07f, 0f), new[] { P(0.178f, 0f), P(0.2f, 0.02f), P(0.2f, 0.07f), P(0f, 0.075f) }, 12);
			});
			list.Add(LightsPart.Post, Facing.Ice, "Lamp Post Ice", b =>
			{
				PostSolid(b, 0.17f);
				b.Use(Surface.ClearIce);
				var rings = new List<Vector3[]>();
				float[] ys = { 0f, 0.3f, 1.1f, 2.0f, 2.25f, PostTop }, rs = { 0.32f, 0.2f, 0.15f, 0.12f, 0.18f, 0.2f };
				for (int k = 0; k < ys.Length; k++)
				{
					var ring = new Vector3[6];
					for (int i = 0; i < 6; i++) ring[i] = Round(60f * i + ys[k] * 9f, rs[k] * (k > 0 && k < 4 ? b.Random.Between(0.86f, 1.14f) : 1f), ys[k]);
					rings.Add(ring);
				}
				Skin(b, rings, 20f);
				if (!b.Middling) return;
				b.Use(Surface.Snow);
				b.Drift(-0.46f, -0.44f, 0.46f, 0.44f, -0.02f, 0.15f, 5);
			});

			list.Add(LightsPart.Pillar, Facing.Stone, "Lamp Pillar Slabs", b =>
			{
				PillarSolid(b, 0.24f);
				Slabs(b, 0.31f, 0.21f, 0f, PillarTop - 0.09f, 7);
				b.Box(-0.27f, PillarTop - 0.09f, -0.27f, 0.27f, PillarTop, 0.27f, 0.02f);
			});
			list.Add(LightsPart.Pillar, Facing.Any, "Lamp Pillar Cairn", b =>
			{
				PillarSolid(b, 0.3f);
				Cairn(b, 0.42f, 0.23f, 0f, PillarTop - 0.07f);
				b.Use(Surface.Rock);
				b.Worn(-0.25f, PillarTop - 0.09f, -0.23f, 0.25f, PillarTop, 0.23f, 0.02f, 0.02f);
			});
			list.Add(LightsPart.Pillar, Facing.Adobe, "Lamp Pillar Clay", b =>
			{
				PillarSolid(b, 0.24f);
				b.Use(Surface.Adobe);
				b.Lathe(Vector3.zero, new[] { P(0.33f, 0f), P(0.27f, 0.14f), P(0.22f, 0.4f), P(0.21f, 0.85f), P(0.27f, 0.98f), P(0.27f, PillarTop - 0.02f), P(0.25f, PillarTop), P(0f, PillarTop) }, 12, 0f, 360f, 70f);
				if (!b.Fine) return;
				b.Use(Surface.Paint);
				b.Lathe(V(0f, 0.9f, 0f), new[] { P(0.225f, -0.02f), P(0.238f, -0.012f), P(0.25f, 0.012f), P(0.24f, 0.022f) }, 12);
			});
			list.Add(LightsPart.Pillar, Facing.Marble, "Lamp Pillar Baluster", b =>
			{
				PillarSolid(b, 0.2f);
				b.Use(Surface.Marble);
				b.Box(-0.25f, 0f, -0.25f, 0.25f, 0.1f, 0.25f, 0.02f, -1, Faces.Bottom);
				b.Lathe(V(0f, 0.1f, 0f), new[] { P(0.2f, 0f), P(0.2f, 0.04f), P(0.13f, 0.1f), P(0.2f, 0.3f), P(0.19f, 0.42f), P(0.09f, 0.68f), P(0.085f, 0.74f), P(0.13f, 0.77f), P(0.1f, 0.81f), P(0.2f, 0.92f) }, 14);
				b.Box(-0.23f, 1.01f, -0.23f, 0.23f, PillarTop, 0.23f, 0.02f);
			});
			list.Add(LightsPart.Pillar, Facing.Timber, "Lamp Pillar Block", b =>
			{
				PillarSolid(b, 0.17f);
				b.Use(Surface.Timber);
				b.Box(-0.26f, 0f, -0.26f, 0.26f, 0.08f, 0.26f, 0.02f, 0, Faces.Bottom, true);
				b.Box(-0.13f, 0.04f, -0.13f, 0.13f, PillarTop - 0.03f, 0.13f, 0.03f, 1, Faces.Ends, true);
				b.Box(-0.23f, PillarTop - 0.07f, -0.23f, 0.23f, PillarTop, 0.23f, 0.018f, 0, Faces.None, true);
				if (!b.Fine) return;
				for (int i = 0; i < 4; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 90f, 0f));
					b.Extrude(new[] { P(-0.05f, PillarTop - 0.2f), P(0.05f, PillarTop - 0.2f), P(0.05f, PillarTop - 0.07f), P(-0.05f, PillarTop - 0.07f) }, 0.13f, 0.2f, 0.01f);
					b.Extrude(new[] { P(0f, 0.36f), P(0.07f, 0.5f), P(0f, 0.64f), P(-0.07f, 0.5f) }, 0.125f, 0.145f, 0.008f, -1, false);
					b.Pop();
				}
			});
			list.Add(LightsPart.Pillar, Facing.Log, "Lamp Pillar Stump", b =>
			{
				PillarSolid(b, 0.24f);
				b.Use(Surface.Log);
				b.Lathe(Vector3.zero, new[] { P(0.4f, 0f), P(0.29f, 0.14f), P(0.24f, 0.4f), P(0.235f, PillarTop - 0.02f), P(0.22f, PillarTop), P(0f, PillarTop) }, 10, 0f, 360f, 50f);
				if (!b.Middling) return;
				for (int i = 0; i < 4; i++)
				{
					float a = i * 90f + b.Random.Between(-25f, 25f);
					b.Tube(new[] { Round(a, 0.22f, 0.24f), Round(a, 0.38f, 0.07f), Round(a + 8f, 0.55f, 0f) }, 0.07f, 6, new[] { 1.1f, 0.9f, 0.4f });
				}
			});
			list.Add(LightsPart.Pillar, Facing.Brick, "Lamp Pillar Brick", b =>
			{
				PillarSolid(b, 0.24f);
				b.Use(Surface.Brick);
				b.Box(-0.22f, 0f, -0.22f, 0.22f, PillarTop - 0.12f, 0.22f, 0.01f, -1, Faces.Ends);
				b.Use(Surface.Carved);
				b.Box(-0.28f, 0f, -0.28f, 0.28f, 0.13f, 0.28f, 0.02f, -1, Faces.Bottom);
				b.Box(-0.28f, PillarTop - 0.12f, -0.28f, 0.28f, PillarTop, 0.28f, 0.025f);
			});
			list.Add(LightsPart.Pillar, Facing.Ice, "Lamp Pillar Ice", b =>
			{
				PillarSolid(b, 0.26f);
				b.Use(Surface.ClearIce);
				b.Worn(-0.3f, 0f, -0.3f, 0.3f, 0.52f, 0.3f, 0.03f, 0.03f, -1, Faces.Bottom);
				b.Push(Vector3.zero, new Vector3(0f, 11f, 0f));
				b.Worn(-0.26f, 0.52f, -0.26f, 0.26f, PillarTop, 0.26f, 0.02f, 0.03f);
				b.Pop();
				if (!b.Middling) return;
				b.Use(Surface.Snow);
				b.Drift(-0.44f, -0.42f, 0.44f, 0.44f, -0.02f, 0.13f, 5);
			});
			list.Add(LightsPart.Pillar, Facing.Bone, "Lamp Pillar Vertebrae", b =>
			{
				PillarSolid(b, 0.22f);
				b.Use(Surface.Bone);
				int bones = b.Middling ? 5 : 1;
				for (int i = 0; i < bones; i++)
				{
					float y0 = PillarTop * i / bones, y1 = PillarTop * (i + 1) / bones, r = 0.23f - 0.018f * i, mid = (y0 + y1) * 0.5f;
					b.Lathe(Vector3.zero, new[] { P(0f, y0), P(r, y0), P(r * 1.05f, y0 + 0.03f), P(r * 0.74f, mid), P(r * 1.0f, y1 - 0.04f), P(r * 0.95f, y1), P(0f, y1) }, 10, 0f, 360f, 60f);
					if (!b.Fine || i == bones - 1) continue;
					for (int k = 0; k < 3; k++)
					{
						float a = k * 120f + i * 17f;
						b.Tube(new[] { Round(a, r * 0.6f, mid), Round(a, r * 1.35f, mid + 0.02f), Round(a, r * 1.75f, mid - 0.05f) }, 0.034f, 5, new[] { 1.3f, 1f, 0.45f });
					}
				}
			});
			list.Add(LightsPart.Pillar, Facing.Coral, "Lamp Pillar Coral", b =>
			{
				PillarSolid(b, 0.22f);
				b.Use(Surface.Coral);
				for (int i = 0; i < (b.Middling ? 6 : 2); i++)
				{
					float a = i * 60f;
					b.Tube(new[] { Round(a, 0.26f, 0f), Round(a + 25f, 0.11f, 0.4f), Round(a + 60f, 0.12f, 0.78f), Round(a + 80f, 0.2f, PillarTop - 0.03f) }, 0.085f, 6, new[] { 1.3f, 1f, 0.85f, 0.95f });
				}
				b.Lathe(V(0f, PillarTop - 0.09f, 0f), new[] { P(0f, 0f), P(0.2f, 0f), P(0.27f, 0.06f), P(0.25f, 0.09f), P(0f, 0.09f) }, 10);
			});

			foreach (bool wall in new[] { false, true })
			{
				LightsPart part = wall ? LightsPart.WallArm : LightsPart.Arm;
				string on = wall ? "Wall Arm" : "Post Arm";
				float hook = wall ? 0.42f : 0.52f, from = wall ? 0f : -0.13f;
				list.Add(part, Facing.Timber, on + " Timber", b =>
				{
					b.Use(Surface.Timber);
					b.Beam(V(0f, 0.1f, from), V(0f, 0.1f, hook + 0.09f), 0.075f, 0.09f, up, 0.014f);
					if (!b.Middling) return;
					b.Beam(V(0f, -0.34f, wall ? 0.02f : 0.05f), V(0f, 0.07f, hook * 0.72f), 0.05f, 0.06f, V(0f, 1f, -1f), 0.01f);
					if (wall) b.Box(-0.055f, -0.46f, 0f, 0.055f, 0.24f, 0.045f, 0.012f, 1, Faces.Back, true);
					Hook(b, V(0f, 0.06f, hook), V(0f, 0f, hook));
				});
				list.Add(part, Facing.Metal, on + " Scrolled", b =>
				{
					b.Use(Surface.Metal);
					if (wall)
					{
						b.Box(-0.03f, -0.3f, 0f, 0.03f, 0.2f, 0.014f, 0.005f, 1, Faces.Back);
						if (b.Fine) foreach (float y in new[] { -0.26f, 0.16f }) b.Ball(V(0f, y, 0.016f), V(0.012f, 0.012f, 0.008f), 6);
					}
					else if (b.Middling) b.Box(-0.09f, 0.04f, -0.09f, 0.09f, 0.1f, 0.09f, 0.006f);
					float z = wall ? 0.01f : 0.06f;
					b.Tube(new[] { V(0f, 0.07f, z), V(0f, 0.08f, hook * 0.6f), V(0f, 0.075f, hook + 0.03f) }, 0.013f, 5);
					if (!b.Middling) return;
					b.Tube(b.Fine ? Smooth(new[] { V(0f, -0.26f, z), V(0f, -0.13f, z + 0.03f), V(0f, -0.02f, hook * 0.42f), V(0f, 0.06f, hook * 0.72f) }, 3) : new List<Vector3> { V(0f, -0.26f, z), V(0f, 0.06f, hook * 0.72f) }, 0.011f, 5);
					Scroll(b, V(0f, 0.105f, hook + 0.03f), 0.036f, 180f, -1.3f, 0.01f);
					if (b.Fine)
					{
						Scroll(b, V(0f, 0.0f, hook * 0.27f), 0.058f, 40f, 1.4f, 0.0085f);
						Scroll(b, V(0f, -0.2f, z + 0.065f), 0.045f, 200f, 1.2f, 0.0085f);
					}
					Hook(b, V(0f, 0.065f, hook), V(0f, 0f, hook));
				});
				list.Add(part, Facing.Bamboo, on + " Cane", b =>
				{
					Cane(b, V(0f, wall ? -0.02f : 0.04f, from), V(0f, 0.16f, hook + 0.1f), 0.028f);
					if (!b.Middling) return;
					if (wall)
					{
						Cane(b, V(0f, -0.3f, 0.03f), V(0f, 0.28f, 0.03f), 0.026f);
						Lashing(b, V(0f, -0.01f, 0.03f), 0.04f, 0.09f);
					}
					else Lashing(b, V(0f, 0.05f, 0f), 0.09f, 0.09f);
					b.Use(Surface.Rope);
					b.Tube(new[] { V(0f, 0.16f, hook), V(0f, 0f, hook) }, 0.007f, 4);
				});
				list.Add(part, Facing.Log, on + " Branch", b =>
				{
					b.Use(Surface.Log);
					var way = new[] { V(0f, -0.06f, from), V(0.02f, 0.03f, hook * 0.35f), V(-0.02f, 0.14f, hook * 0.7f), V(0f, 0.09f, hook + 0.02f), V(0.02f, 0.13f, hook + 0.13f) };
					b.Tube(way, 0.032f, 6, new[] { 1.35f, 1.1f, 0.9f, 0.7f, 0.35f });
					if (!b.Middling) return;
					b.Tube(new[] { V(-0.02f, 0.13f, hook * 0.68f), V(-0.1f, 0.21f, hook * 0.75f), V(-0.12f, 0.29f, hook * 0.72f) }, 0.014f, 5, new[] { 1.2f, 0.9f, 0.4f });
					if (wall) b.Tube(new[] { V(0f, -0.28f, 0.035f), V(0f, 0.2f, 0.035f) }, 0.036f, 6);
					Lashing(b, V(0f, -0.05f, wall ? 0.035f : 0f), wall ? 0.05f : 0.09f, 0.08f);
					b.Use(Surface.Rope);
					b.Tube(new[] { V(0f, 0.1f, hook), V(0f, 0f, hook) }, 0.007f, 4);
				});
				list.Add(part, Facing.Bone, on + " Tusk", b =>
				{
					b.Use(Surface.Bone);
					var way = new[] { V(0f, -0.12f, from), V(0f, -0.06f, hook * 0.45f), V(0f, 0.07f, hook * 0.9f), V(0f, 0.25f, hook * 1.12f) };
					b.Tube(b.Fine ? Smooth(way, 3) : new List<Vector3>(way), 0.045f, 7, b.Fine ? new[] { 1f, 1f, 1f, 0.95f, 0.9f, 0.8f, 0.68f, 0.52f, 0.33f, 0.1f } : new[] { 1f, 0.95f, 0.68f, 0.1f });
					if (!b.Middling) return;
					Lashing(b, V(0f, -0.1f, wall ? 0.03f : 0f), wall ? 0.06f : 0.1f, 0.1f);
					b.Use(Surface.Rope);
					b.Tube(new[] { V(0f, 0.08f, hook), V(0f, 0f, hook) }, 0.007f, 4);
				});
				list.Add(part, Facing.Marble, on + " Leaf", b =>
				{
					// A gilded stem that ends in a curled bud, with a leaf where it leaves the wall.
					b.Use(Surface.Gilded);
					var way = new[] { V(0f, -0.2f, wall ? 0f : 0.05f), V(0f, -0.08f, hook * 0.25f), V(0f, 0.17f, hook * 0.55f), V(0f, 0.18f, hook * 0.95f), V(0f, -0.012f, hook) };
					b.Tube(b.Fine ? Smooth(way, 4) : new List<Vector3>(way), 0.012f, 5);
					if (!b.Middling) return;
					Leaf(b, V(0f, -0.1f, hook * 0.22f), V(0f, 0.16f, hook * 0.2f), 0.045f);
					Leaf(b, V(0f, 0.16f, hook * 0.55f), V(0f, 0.27f, hook * 0.85f), 0.035f);
					if (wall) b.Lathe(V(0f, -0.2f, 0f), new[] { P(0.05f, -0.09f), P(0.06f, 0f), P(0.03f, 0.09f) }, 8, -90f, 90f);
					else Hoop(b, V(0f, -0.2f, 0f), 0.1f, 0.012f);
				});
			}

			list.Add(LightsPart.Crook, Facing.Timber, "Lamp Crook Oak", b =>
			{
				b.SolidBetween(-0.09f, 0f, -0.09f, 0.09f, 2f, 0.09f);
				b.Use(Surface.Timber);
				var way = new[] { V(0f, 0f, 0f), V(0f, 1.2f, -0.03f), V(0f, 1.95f, 0f), V(0f, 2.32f, 0.17f), V(0f, 2.4f, 0.36f), V(0f, 2.3f, 0.5f) };
				b.Tube(b.Middling ? Smooth(way, b.Fine ? 4 : 2) : new List<Vector3>(way), 0.06f, 8);
				if (!b.Middling) return;
				b.Use(Surface.Metal);
				Hoop(b, V(0f, 0.12f, 0f), 0.064f, 0.012f);
				b.Round(V(0f, 2.33f, 0.46f), V(0f, 2.24f, 0.55f), 0.062f, 0.058f, 8);
				Hook(b, V(0f, 2.3f, 0.45f), V(0f, 2.1f, 0.45f));
				b.Use(Surface.Rock);
				for (int i = 0; i < 4; i++) b.Boulder(Round(i * 90f + 20f, 0.13f, 0.04f), V(0.1f, 0.08f, 0.09f), 0.3f, 3);
			});
			list.Add(LightsPart.Crook, Facing.Metal, "Lamp Crook Iron", b =>
			{
				b.SolidBetween(-0.08f, 0f, -0.08f, 0.08f, 2f, 0.08f);
				b.Use(Surface.Metal);
				var way = new[] { V(0f, 0f, 0f), V(0f, 1.95f, 0f), V(0f, 2.28f, 0.1f), V(0f, 2.36f, 0.28f), V(0f, 2.22f, 0.43f), V(0f, 2.115f, 0.46f), V(0f, 2.1f, 0.49f), V(0f, 2.15f, 0.51f) };
				b.Tube(b.Middling ? Smooth(way, b.Fine ? 3 : 1) : new List<Vector3> { way[0], way[1], way[3], way[5] }, 0.018f, 6);
				if (!b.Fine) return;
				Scroll(b, V(0f, 1.78f, 0.075f), 0.07f, 270f, 1.3f, 0.01f);
				b.Lathe(Vector3.zero, new[] { P(0.09f, 0f), P(0.05f, 0.03f), P(0.02f, 0.06f) }, 8);
			});
			list.Add(LightsPart.Crook, Facing.Log, "Lamp Crook Stake", b =>
			{
				b.SolidBetween(-0.09f, 0f, -0.09f, 0.09f, 1.9f, 0.09f);
				b.Use(Surface.Log);
				var way = new[] { V(0f, 0f, 0f), V(0.06f, 0.7f, -0.05f), V(-0.05f, 1.35f, -0.08f), V(0.02f, 1.9f, 0.02f), V(-0.02f, 2.2f, 0.24f), V(0f, 2.24f, 0.44f), V(0.04f, 2.34f, 0.58f) };
				b.Tube(b.Fine ? Smooth(way, 3) : new List<Vector3>(way), 0.05f, 7, Taper(b.Fine ? 19 : 7, 1.3f, 0.35f));
				if (!b.Middling) return;
				b.Tube(new[] { V(-0.02f, 1.5f, -0.07f), V(-0.14f, 1.7f, -0.1f), V(-0.17f, 1.9f, -0.06f) }, 0.02f, 5, new[] { 1.3f, 0.9f, 0.4f });
				b.Tube(new[] { V(0f, 1.95f, 0.05f), V(0.12f, 2.1f, 0f), V(0.15f, 2.28f, 0.04f) }, 0.017f, 5, new[] { 1.3f, 0.9f, 0.4f });
				b.Use(Surface.Rope);
				b.Tube(new[] { V(0f, 2.25f, 0.45f), V(0f, 2.1f, 0.45f) }, 0.007f, 4);
				Lashing(b, V(0f, 2.24f, 0.45f), 0.03f, 0.04f);
			});
			list.Add(LightsPart.Crook, Facing.Bamboo, "Lamp Crook Cane", b =>
			{
				b.SolidBetween(-0.08f, 0f, -0.08f, 0.08f, 1.9f, 0.08f);
				b.Use(Surface.Bamboo);
				var way = new[] { V(0f, 0f, 0f), V(0f, 1.1f, 0f), V(0f, 1.9f, 0.05f), V(0f, 2.3f, 0.22f), V(0f, 2.38f, 0.45f) };
				List<Vector3> path = b.Middling ? Smooth(way, b.Fine ? 4 : 2) : new List<Vector3>(way);
				b.Tube(path, 0.03f, 7, Taper(path.Count, 1.25f, 0.45f));
				if (!b.Middling) return;
				for (int i = 2; i < path.Count - 1; i += 2) if (b.Fine) b.Ball(path[i], V(0.036f, 0.012f, 0.036f), 8);
				b.Use(Surface.Rope);
				b.Tube(new[] { V(0f, 2.38f, 0.45f), V(0f, 2.1f, 0.45f) }, 0.007f, 4);
			});

			list.Add(LightsPart.Tripod, Facing.Timber, "Lamp Tripod Poles", b =>
			{
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 1.6f, 0.3f);
				b.Use(Surface.Log);
				for (int i = 0; i < 3; i++)
				{
					float a = i * 120f + 60f;
					b.Round(Round(a, 0.52f), Round(a + 180f, 0.09f, 1.98f + 0.05f * i), 0.03f, 0.022f, 6);
				}
				if (!b.Middling) return;
				Lashing(b, V(0f, 1.72f, 0f), 0.06f, 0.1f);
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0f, 1.7f, 0f), V(0f, 1.55f, 0f) }, 0.008f, 4);
			});
			list.Add(LightsPart.Tripod, Facing.Metal, "Lamp Tripod Iron", b =>
			{
				b.SolidBetween(-0.26f, 0f, -0.26f, 0.26f, 1.6f, 0.26f);
				b.Use(Surface.Metal);
				for (int i = 0; i < 3; i++)
				{
					float a = i * 120f + 60f;
					var way = new[] { Round(a, 0.5f, 0.02f), Round(a, 0.4f, 0.1f), Round(a, 0.2f, 1f), Round(a, 0.02f, 1.7f) };
					b.Tube(b.Fine ? Smooth(way, 3) : new List<Vector3>(way), 0.015f, 5);
				}
				if (!b.Middling) return;
				Hoop(b, V(0f, 0.95f, 0f), 0.21f, 0.009f);
				b.Lathe(V(0f, 1.66f, 0f), new[] { P(0.03f, 0f), P(0.045f, 0.04f), P(0.02f, 0.08f), P(0.03f, 0.12f), P(0f, 0.18f) }, 8);
				b.Tube(new[] { V(0f, 1.68f, 0f), V(0f, 1.55f, 0f) }, 0.008f, 4);
			});

			list.Add(LightsPart.Chain, Facing.Metal, "Lamp Chain", b =>
			{
				if (b.Middling) b.Chain(Vector3.zero, V(0f, -0.4f, 0f), 0f, 0.075f);
				else
				{
					b.Use(Surface.Metal);
					b.Beam(Vector3.zero, V(0f, -0.4f, 0f), 0.02f, 0.02f, V(0f, 0f, 1f));
				}
			});
			list.Add(LightsPart.Chain, Facing.Cloth, "Lamp Cord", b =>
			{
				b.Use(Surface.Rope);
				b.Tube(new[] { Vector3.zero, V(0f, -0.4f, 0f) }, 0.011f, 5);
				if (b.Fine) b.Ball(V(0f, -0.2f, 0f), V(0.02f, 0.022f, 0.02f), 6);
			});

			list.Add(LightsPart.Niche, Facing.Stone, "Lamp Niche Flags", b =>
			{
				// Flagstones on edge under a gable of two more.
				b.Use(Surface.Carved);
				b.Worn(-0.27f, -0.09f, 0f, 0.27f, 0f, 0.38f, 0.012f, 0.014f, -1, Faces.Back);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Worn(k < 0 ? -0.24f : 0.16f, 0f, 0f, k < 0 ? -0.16f : 0.24f, 0.4f, 0.34f, 0.01f, 0.012f, -1, Faces.Back);
					b.Hexa(new[] { V(k < 0 ? -0.3f : 0f, k < 0 ? 0.37f : 0.6f, 0f), V(k < 0 ? 0f : 0.3f, k < 0 ? 0.6f : 0.37f, 0f), V(k < 0 ? -0.3f : 0f, k < 0 ? 0.44f : 0.68f, 0f), V(k < 0 ? 0f : 0.3f, k < 0 ? 0.68f : 0.44f, 0f), V(k < 0 ? -0.3f : 0f, k < 0 ? 0.37f : 0.6f, 0.39f), V(k < 0 ? 0f : 0.3f, k < 0 ? 0.6f : 0.37f, 0.39f), V(k < 0 ? -0.3f : 0f, k < 0 ? 0.44f : 0.68f, 0.39f), V(k < 0 ? 0f : 0.3f, k < 0 ? 0.68f : 0.44f, 0.39f) }, 0.01f, 0, Faces.Back);
				}
				b.Use(Swatch.Soot);
				b.Quad(V(0.17f, 0f, 0.012f), V(0.17f, 0.42f, 0.012f), V(-0.17f, 0.42f, 0.012f), V(-0.17f, 0f, 0.012f));
				b.Triangle(V(0.17f, 0.42f, 0.012f), V(0f, 0.6f, 0.012f), V(-0.17f, 0.42f, 0.012f));
			});
			list.Add(LightsPart.Niche, Facing.Adobe, "Lamp Niche Clay", b =>
			{
				b.Use(Surface.Adobe);
				b.Push(V(0f, 0f, 0.17f));
				b.ArchedWall(-0.27f, 0.27f, 0.58f, 0.16f, 0.2f, 0.17f, -0.17f, 0.17f, false, 10);
				b.Pop();
				b.Box(-0.27f, -0.1f, 0f, 0.27f, 0f, 0.38f, 0.03f, -1, Faces.Back);
				b.Box(-0.285f, 0.57f, 0f, 0.285f, 0.605f, 0.36f, 0.012f, 0, Faces.Back);
				b.Lathe(V(0f, 0.6f, 0f), new[] { P(0.27f, -0.01f), P(0.25f, 0.05f), P(0.17f, 0.12f), P(0f, 0.16f) }, 10, -90f, 90f, 70f);
				b.Box(-0.27f, 0f, 0f, -0.25f, 0.6f, 0.34f, 0f, -1, Faces.Back | Faces.Right | Faces.Ends);
				b.Box(0.25f, 0f, 0f, 0.27f, 0.6f, 0.34f, 0f, -1, Faces.Back | Faces.Left | Faces.Ends);
				b.Lathe(V(0f, -0.1f, 0f), new[] { P(0f, -0.22f), P(0.1f, -0.15f), P(0.25f, 0f) }, 10, -90f, 90f, 70f);
				b.Use(Swatch.Soot);
				b.Quad(V(0.17f, 0f, 0.01f), V(0.17f, 0.38f, 0.01f), V(-0.17f, 0.38f, 0.01f), V(-0.17f, 0f, 0.01f));
			});
			list.Add(LightsPart.Niche, Facing.Timber, "Lamp Niche Box", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.22f, -0.05f, 0f, 0.22f, 0f, 0.36f, 0.012f, 0, Faces.Back, true);
				b.Extrude(new[] { P(-0.2f, 0f), P(0.2f, 0f), P(0.2f, 0.42f), P(0f, 0.56f), P(-0.2f, 0.42f) }, 0f, 0.02f, 0f, 1);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k < 0 ? -0.2f : 0.165f, 0f, 0f, k < 0 ? -0.165f : 0.2f, 0.42f, 0.3f, 0.01f, 1, Faces.Back, true);
					b.Beam(V(k * 0.27f, 0.36f, 0.19f), V(k * -0.01f, 0.57f, 0.19f), 0.4f, 0.035f, V(-k * 0.6f, 1f, 0f), 0.008f);
				}
				if (!b.Middling) return;
				b.Beam(V(0f, -0.3f, 0.02f), V(0f, -0.04f, 0.28f), 0.05f, 0.05f, V(0f, 1f, -1f), 0.01f);
				b.Extrude(new[] { P(-0.17f, 0.38f), P(0.17f, 0.38f), P(0f, 0.53f) }, 0.24f, 0.26f, 0f, 0);
			});
			list.Add(LightsPart.Niche, Facing.Marble, "Lamp Niche Shell", b =>
			{
				b.Use(Surface.Marble);
				b.Push(V(0f, 0f, 0.15f));
				b.ArchedWall(-0.25f, 0.25f, 0.52f, 0.16f, 0.22f, 0.2f, -0.15f, 0.13f, true, 10, true);
				b.ArchStones(0.16f, 0.22f, 0.2f, 0.05f, 0.1f, 0.16f, 7, true, 0.008f);
				b.Pop();
				b.Box(-0.29f, -0.07f, 0f, 0.29f, 0f, 0.36f, 0.02f, -1, Faces.Back);
				b.Lathe(V(0f, -0.07f, 0f), new[] { P(0f, -0.26f), P(0.05f, -0.22f), P(0.06f, -0.16f), P(0.22f, 0f) }, 10, -90f, 90f);
				b.Hexa(new[] { V(-0.29f, 0.52f, 0f), V(0.29f, 0.52f, 0f), V(-0.03f, 0.68f, 0f), V(0.03f, 0.68f, 0f), V(-0.29f, 0.52f, 0.33f), V(0.29f, 0.52f, 0.33f), V(-0.03f, 0.68f, 0.3f), V(0.03f, 0.68f, 0.3f) }, 0.015f, 0, Faces.Back);
				b.Quad(V(0.17f, 0f, 0.01f), V(0.17f, 0.45f, 0.01f), V(-0.17f, 0.45f, 0.01f), V(-0.17f, 0f, 0.01f));
			});

			list.Add(LightsPart.LogSeat, Facing.Any, "Log Seat", b =>
			{
				b.SolidBetween(-0.65f, 0f, -0.17f, 0.65f, 0.44f, 0.17f);
				b.Use(Surface.Log);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.42f, 0.1f, -0.2f), V(k * 0.42f, 0.1f, 0.2f), 0.11f, 0.105f, 8);
				b.Round(V(-0.66f, 0.3f, 0f), V(0.67f, 0.31f, 0.01f), 0.155f, 0.14f, 10);
				b.Use(Surface.Timber);
				b.Box(-0.655f, 0.4f, -0.115f, 0.665f, 0.452f, 0.125f, 0.015f, 0, Faces.Bottom);
			});
			list.Add(LightsPart.Lintel, Facing.Any, "Lantern Beam", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-1f, 0f, -0.08f, 1f, 0.17f, 0.08f, 0.015f, 0);
				b.Box(-1.02f, 0.17f, -0.17f, 1.02f, 0.205f, 0.17f, 0.01f, 0);
			});
			list.Add(LightsPart.LampSteps, Facing.Any, "Lamp Steps", b =>
			{
				b.SolidBetween(-1f, 0f, -0.4f, 1f, 0.22f, 0.72f);
				b.SolidBetween(-0.75f, 0.22f, -0.4f, 0.75f, 0.44f, 0.4f);
				b.SolidBetween(-0.5f, 0.44f, -0.4f, 0.5f, 0.66f, 0.08f);
				b.Use(Surface.Carved);
				for (int i = 0; i < 3; i++) b.Box(-1f + 0.25f * i, 0.22f * i, -0.4f, 1f - 0.25f * i, 0.22f * (i + 1), 0.72f - 0.32f * i, 0.02f, 0, Faces.Bottom);
				if (!b.Fine) return;
				b.Use(Swatch.Wax);
				for (int i = 0; i < 6; i++) b.Lathe(V(b.Random.Between(-0.45f, 0.45f), 0.22f * (i % 3 + 1), 0.6f - 0.32f * (i % 3)), new[] { P(0.07f, 0f), P(0.05f, 0.008f), P(0f, 0.012f) }, 7);
			});
			list.Add(LightsPart.Shelf, Facing.Timber, "Lamp Shelf Board", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.17f, -0.035f, 0f, 0.17f, 0f, 0.34f, 0.012f, 0, Faces.Back, true);
				b.Box(-0.045f, -0.3f, 0f, 0.045f, -0.03f, 0.04f, 0.01f, 1, Faces.Back, true);
				if (b.Middling) b.Beam(V(0f, -0.26f, 0.03f), V(0f, -0.04f, 0.27f), 0.045f, 0.05f, V(0f, 1f, -1f), 0.01f);
			});
			list.Add(LightsPart.Shelf, Facing.Stone, "Lamp Shelf Corbel", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.18f, -0.08f, 0f, 0.18f, 0f, 0.36f, 0.018f, -1, Faces.Back);
				b.Hexa(new[] { V(-0.09f, -0.34f, 0f), V(0.09f, -0.34f, 0f), V(-0.12f, -0.08f, 0f), V(0.12f, -0.08f, 0f), V(-0.07f, -0.3f, 0.08f), V(0.07f, -0.3f, 0.08f), V(-0.12f, -0.08f, 0.28f), V(0.12f, -0.08f, 0.28f) }, 0.018f, 1, Faces.Back);
			});
			list.Add(LightsPart.Shelf, Facing.Metal, "Lamp Shelf Iron", b =>
			{
				b.Use(Surface.Metal);
				b.Lathe(V(0f, -0.02f, 0.2f), new[] { P(0f, 0f), P(0.12f, 0f), P(0.14f, 0.035f), P(0.125f, 0.035f), P(0.11f, 0.02f), P(0f, 0.02f) }, 12);
				b.Box(-0.03f, -0.26f, 0f, 0.03f, 0.08f, 0.014f, 0.004f, 1, Faces.Back);
				b.Tube(new[] { V(0f, -0.22f, 0.01f), V(0f, -0.15f, 0.12f), V(0f, -0.02f, 0.2f) }, 0.011f, 5);
				if (b.Fine) Scroll(b, V(0f, -0.08f, 0.055f), 0.042f, 270f, 1.2f, 0.008f);
			});
		}

		private static void PostSolid(PieceBuilder b, float half = 0.1f) => b.SolidBetween(-half, 0f, -half, half, PostTop, half);
		private static void PillarSolid(PieceBuilder b, float half) => b.SolidBetween(-half, 0f, -half, half, PillarTop, half);

		private static float[] Taper(int count, float from, float to)
		{
			var sizes = new float[count];
			for (int i = 0; i < count; i++) sizes[i] = from + (to - from) * i / (count - 1f);
			return sizes;
		}

		/// <summary>A cane of bamboo with its knots.</summary>
		private static void Cane(PieceBuilder b, Vector3 from, Vector3 to, float radius)
		{
			b.Use(Surface.Bamboo);
			b.Round(from, to, radius, radius * 0.88f, 8);
			if (!b.Fine) return;
			Vector3 along = to - from;
			float length = StructureMath.Length(along);
			along *= 1f / length;
			for (float t = 0.2f; t < length - 0.06f; t += 0.31f)
			{
				float r = radius * (1f - 0.12f * t / length);
				b.Round(from + along * (t - 0.008f), from + along * (t + 0.008f), r * 1.13f, r * 1.13f, 8);
			}
		}

		/// <summary>A pointed leaf bent between its stalk and its tip, seen from both sides.</summary>
		private static void Leaf(PieceBuilder b, Vector3 from, Vector3 to, float half)
		{
			Vector3 along = StructureMath.Unit(to - from), side = Math.Abs(along.x) > 0.8f ? new Vector3(0f, 0f, 1f) : new Vector3(1f, 0f, 0f), lift = Vector3.Cross(along, side) * (half * 0.6f);
			var path = new List<Vector3>();
			var sizes = new List<float>();
			for (int i = 0; i <= 4; i++)
			{
				float t = i / 4f;
				path.Add(from + (to - from) * t + lift * (float)Math.Sin(Math.PI * t));
				sizes.Add(i == 4 ? 0.04f : 0.3f + (float)Math.Sin(Math.PI * Math.Min(1f, 0.1f + t * 0.9f)) * 0.8f);
			}
			b.Sweep(path, new[] { P(0f, half * 0.12f), P(half, 0f), P(0f, -half * 0.12f), P(-half, 0f) }, lift, sizes, true, 20f);
		}

		/// <summary>Outlines given clockwise from above, from the bottom up, as a closed solid.</summary>
		private static void Skin(PieceBuilder b, List<Vector3[]> rings, float crease = 40f)
		{
			b.Loft(rings, true, true, crease);
		}
	}
}
