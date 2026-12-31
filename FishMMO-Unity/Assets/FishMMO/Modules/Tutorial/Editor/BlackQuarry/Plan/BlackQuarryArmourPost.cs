using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>An overseer's battered armour on a post, to be struck for practice: 1.9 m high, its feet at the origin, looking along +z.</summary>
	internal static class BlackQuarryArmourPost
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
		private static Vector2 P(float x, float y) => new Vector2(x, y);

		public static void Make(PieceBuilder b)
		{
			Post(b);
			Harness(b);
			Shoulders(b);
			Helmet(b);
		}

		private static void Post(PieceBuilder b)
		{
			b.Use(Surface.Log);
			b.Tube(new[] { V(0.01f, 0f, -0.02f), V(-0.01f, 0.8f, -0.01f), V(0f, 1.62f, 0f) }, 0.062f, b.Fine ? 9 : 5, new[] { 1.15f, 1f, 0.8f });
			// The arms of it, an old spear shaft lashed across.
			b.Tube(new[] { V(-0.52f, 1.31f, -0.02f), V(0f, 1.345f, -0.03f), V(0.5f, 1.36f, -0.02f) }, 0.034f, b.Fine ? 7 : 4);
			for (int k = 0; k < 3; k++)
			{
				double a = (k * 120.0 + 30.0) * Math.PI / 180.0;
				float x = (float)Math.Cos(a), z = (float)Math.Sin(a);
				b.Beam(V(x * 0.02f, 0.05f, z * 0.02f), V(x * 0.4f, 0.035f, z * 0.4f), 0.085f, 0.07f, V(0f, 1f, 0f), 0.012f);
				b.Beam(V(x * 0.33f, 0.07f, z * 0.33f), V(x * 0.04f, 0.42f, z * 0.04f), 0.05f, 0.045f, V(0f, 1f, 0f), 0.008f);
			}
			b.Use(Surface.Hide);
			for (int i = 0; i < 3; i++) b.Lathe(V(0f, 1.305f + 0.03f * i, -0.012f), new[] { P(0.062f, 0f), P(0.078f, 0.008f), P(0.078f, 0.022f), P(0.062f, 0.03f) }, 8);
		}

		private static void Harness(PieceBuilder b)
		{
			int round = b.Fine ? 16 : 8;
			// Mail to the thighs, a breastplate over it, a belt.
			b.Use(Surface.Metal);
			b.Body(new[] { V(0f, 0.6f, 0f), V(0f, 0.9f, 0f), V(0f, 1.0f, 0f) }, new[] { P(0.29f, 0.215f), P(0.225f, 0.17f), P(0.205f, 0.16f) }, round, 7, 0.028f, 3);
			b.Body(new[] { V(0f, 0.93f, 0f), V(0f, 1.02f, 0.005f), V(0f, 1.18f, 0.025f), V(0f, 1.33f, 0.02f), V(0f, 1.44f, 0f), V(0f, 1.5f, 0f) }, new[] { P(0.235f, 0.175f), P(0.22f, 0.165f), P(0.265f, 0.2f), P(0.275f, 0.195f), P(0.2f, 0.13f), P(0.12f, 0.1f) }, round);
			// The keel down its front, three dents deep, and rivets.
			b.Beam(V(0f, 0.97f, 0.165f), V(0f, 1.36f, 0.212f), 0.05f, 0.035f, V(0f, 0f, 1f), 0.01f);
			if (b.Fine)
			{
				for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 4; i++) b.Ball(V(k * (0.16f + 0.012f * i), 1.04f + 0.09f * i, 0.13f + 0.012f * i), V(0.016f, 0.016f, 0.016f), 6);
			}
			b.Use(Surface.Hide);
			b.Push(V(0f, 0.9f, 0f), default, V(1f, 1f, 0.76f));
			b.Lathe(Vector3.zero, new[] { P(0.22f, 0f), P(0.25f, 0.01f), P(0.25f, 0.065f), P(0.22f, 0.075f) }, round);
			b.Pop();
			// Straps of hide that hang from the belt, cut to different lengths by use.
			float[] lengths = { 0.3f, 0.42f, 0.36f, 0.45f, 0.26f };
			for (int i = 0; i < lengths.Length; i++)
			{
				float x = -0.17f + 0.085f * i, z = 0.215f - 1.1f * x * x;
				b.Beam(V(x, 0.91f, z), V(x * 1.18f, 0.91f - lengths[i], z + 0.045f), 0.07f, 0.014f, V(0f, 0f, 1f), 0.004f);
			}
			// The strap over the breast that carried the whip.
			b.Tube(PieceBuilder.Smooth(new[] { V(-0.23f, 1.39f, 0.1f), V(-0.1f, 1.27f, 0.222f), V(0.06f, 1.12f, 0.222f), V(0.215f, 0.97f, 0.1f) }, 4), 0.021f, 5);
			b.Use(Surface.Bone);
			b.Ball(V(0f, 0.945f, 0.2f), V(0.052f, 0.056f, 0.036f), b.Fine ? 9 : 5);
			b.Ball(V(0f, 0.9f, 0.205f), V(0.032f, 0.026f, 0.026f), b.Fine ? 7 : 4);
		}

		private static void Shoulders(PieceBuilder b)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				// The left one hangs, its strap half torn.
				b.Push(V(k * 0.31f, k < 0 ? 1.34f : 1.39f, 0f), V(0f, 0f, k < 0 ? 24f : -12f));
				b.Use(Surface.Metal);
				for (int plate = 0; plate < 3; plate++)
				{
					float wide = 0.165f - 0.012f * plate;
					b.Push(V(k * 0.045f * plate, -0.06f * plate, 0f), V(0f, 0f, -k * 14f * plate));
					b.Lathe(Vector3.zero, new[] { P(wide, -0.01f), P(wide + 0.012f, 0f), P(wide * 0.93f, 0.055f), P(wide * 0.62f, 0.105f), P(0f, 0.13f) }, b.Fine ? 12 : 6);
					b.Pop();
				}
				b.Use(Surface.Bone);
				Spike(b, V(k * 0.02f, 0.11f, 0f), V(k * 0.1f, 0.27f, -0.01f), 0.034f);
				Spike(b, V(k * 0.07f, 0.075f, 0.07f), V(k * 0.19f, 0.18f, 0.1f), 0.027f);
				Spike(b, V(k * 0.07f, 0.075f, -0.07f), V(k * 0.19f, 0.18f, -0.1f), 0.027f);
				b.Pop();
				// An empty sleeve of mail, and the bracer under it.
				b.Use(Surface.Metal);
				b.Limb(new[] { V(k * 0.33f, 1.34f, 0f), V(k * 0.4f, 1.17f, 0.01f), V(k * 0.42f, 1.02f, 0.035f) }, new[] { 0.082f, 0.076f, 0.068f }, b.Fine ? 9 : 5);
				b.Use(Surface.Hide);
				b.Limb(new[] { V(k * 0.42f, 1.04f, 0.03f), V(k * 0.425f, 0.86f, 0.06f) }, new[] { 0.06f, 0.05f }, b.Fine ? 9 : 5);
			}
		}

		private static void Helmet(PieceBuilder b)
		{
			int round = b.Fine ? 14 : 7;
			// Knocked a little aside on the post's head.
			b.Push(V(0f, 1.54f, 0.01f), V(3f, 9f, -5f));
			b.Use(Surface.Metal);
			b.Lathe(Vector3.zero, new[] { P(0.135f, 0.02f), P(0.15f, 0.03f), P(0.155f, 0.13f), P(0.14f, 0.21f), P(0.095f, 0.27f), P(0.03f, 0.305f), P(0f, 0.31f) }, round, 0f, 360f, 50f);
			b.Lathe(V(0f, 0.13f, 0f), new[] { P(0.15f, 0f), P(0.174f, 0.006f), P(0.174f, 0.034f), P(0.15f, 0.04f) }, round);
			// The face guard: a bar between the eyes, cheeks, and the jaw with its teeth.
			b.Beam(V(0f, 0.18f, 0.15f), V(0f, 0.005f, 0.186f), 0.036f, 0.022f, V(0f, 0f, 1f), 0.005f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Hexa(new[]
				{
					V(k * 0.105f - 0.045f, -0.07f, 0.09f), V(k * 0.105f + 0.045f, -0.07f, 0.09f), V(k * 0.12f - 0.04f, 0.075f, 0.085f), V(k * 0.12f + 0.04f, 0.075f, 0.085f),
					V(k * 0.085f - 0.05f, -0.055f, 0.158f), V(k * 0.085f + 0.05f, -0.055f, 0.14f), V(k * 0.1f - 0.05f, 0.075f, 0.158f), V(k * 0.1f + 0.045f, 0.075f, 0.128f),
				}, 0.008f);
			}
			b.Use(Surface.Obsidian);
			// Nobody looks out of it.
			b.Ball(V(0f, 0.09f, 0.02f), V(0.125f, 0.1f, 0.118f), b.Fine ? 10 : 6);
			b.Use(Surface.Bone);
			for (int k = -1; k <= 1; k += 2)
			{
				var horn = new List<Vector3> { V(k * 0.13f, 0.17f, 0f), V(k * 0.235f, 0.2f, 0.02f), V(k * 0.3f, 0.27f, 0.045f), V(k * 0.31f, k < 0 ? 0.33f : 0.355f, 0.075f) };
				List<Vector3> path = PieceBuilder.Smooth(horn, b.Fine ? 4 : 2);
				var sizes = new float[path.Count];
				// One of the horns is broken off.
				for (int i = 0; i < sizes.Length; i++) sizes[i] = 1f - (k < 0 ? 0.5f : 0.92f) * i / (sizes.Length - 1f);
				b.Tube(path, 0.042f, b.Fine ? 8 : 5, sizes);
				Spike(b, V(k * 0.055f, -0.045f, 0.15f), V(k * 0.066f, 0.05f, 0.2f), 0.014f);
			}
			b.Pop();
		}

		private static void Spike(PieceBuilder b, Vector3 from, Vector3 to, float thick) => b.Tube(new[] { from, from + (to - from) * 0.55f, to }, thick, b.Fine ? 7 : 4, new[] { 1f, 0.66f, 0.04f });
	}
}
