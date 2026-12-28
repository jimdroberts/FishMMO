using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Animals and monsters for the sculptor, life size, facing +z, standing on y = 0.</summary>
	internal static class Beasts
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		private static void Paw(Sculptor s, Vector3 at, float size, float claws = 0f)
		{
			s.Egg(at + V(0f, 0.004f, 0f), V(0.075f, 0.052f, 0.110f) * size, default, 0.02f);
			for (int i = 0; i < 4; i++)
			{
				float x = (i - 1.5f) * 0.038f * size;
				Vector3 toe = at + V(x, -0.012f * size, (0.098f - 0.010f * Math.Abs(i - 1.5f)) * size);
				s.Egg(toe, V(0.021f, 0.032f, 0.032f) * size, default, 0.004f);
				if (claws > 0f) s.Curve(new[] { toe + V(0f, 0.018f, 0.018f) * size, toe + V(0f, 0.016f, 0.048f) * size, toe + V(0f, -0.022f, 0.070f) * size }, new[] { 0.012f * claws, 0.010f * claws, 0.003f }, 3, 0.004f);
			}
		}

		/// <summary>A lion, lying with its head up or sitting. 2 m from its paws to its rump when it lies.</summary>
		/// <param name="look">Which way the head turns, degrees.</param>
		/// <param name="head">Leave it off for a body that gets another head.</param>
		public static void Lion(Sculptor s, bool sits, float look = 0f, bool head = true, bool mane = true, float claws = 0f)
		{
			Vector3 top;
			if (sits)
			{
				s.Egg(V(0f, 0.72f, 0.18f), V(0.235f, 0.33f, 0.25f), V(-14f, 0f, 0f), 0.05f);
				s.Egg(V(0f, 0.52f, -0.08f), V(0.215f, 0.42f, 0.26f), V(-34f, 0f, 0f), 0.07f);
				s.Egg(V(0f, 0.27f, -0.30f), V(0.240f, 0.26f, 0.28f), default, 0.06f);
				for (int k = -1; k <= 1; k += 2)
				{
					s.Egg(V(k * 0.215f, 0.27f, -0.18f), V(0.115f, 0.235f, 0.265f), V(-28f, 0f, 0f), 0.025f);
					s.Bone(V(k * 0.255f, 0.10f, -0.36f), V(k * 0.260f, 0.065f, 0.02f), 0.062f, 0.055f, 0.03f);
					Paw(s, V(k * 0.260f, 0.055f, 0.08f), 1f, claws);
					s.Egg(V(k * 0.185f, 0.70f, 0.20f), V(0.095f, 0.22f, 0.15f), V(8f, 0f, 0f), 0.03f);
					s.Limb(new[] { V(k * 0.180f, 0.56f, 0.24f), V(k * 0.165f, 0.33f, 0.23f), V(k * 0.158f, 0.09f, 0.28f) }, new[] { 0.092f, 0.070f, 0.056f }, 0.03f);
					s.Egg(V(k * 0.160f, 0.32f, 0.275f), V(0.045f, 0.055f, 0.035f), default, 0.02f);
					Paw(s, V(k * 0.158f, 0.055f, 0.33f), 1.08f, claws);
				}
				s.Curve(new[] { V(0f, 0.10f, -0.54f), V(0.22f, 0.055f, -0.62f), V(0.37f, 0.050f, -0.42f), V(0.385f, 0.050f, -0.10f), V(0.36f, 0.055f, 0.06f) }, new[] { 0.045f, 0.036f, 0.030f, 0.030f, 0.028f }, 4, 0.02f);
				s.Egg(V(0.355f, 0.065f, 0.13f), V(0.050f, 0.050f, 0.090f), default, 0.02f);
				s.Bone(V(0f, 0.92f, 0.20f), V(0f, 1.16f, 0.27f), 0.20f, 0.17f, 0.07f);
				top = V(0f, 1.28f, 0.34f);
			}
			else
			{
				s.Egg(V(0f, 0.44f, 0.38f), V(0.235f, 0.30f, 0.32f), V(-10f, 0f, 0f), 0.05f);
				s.Egg(V(0f, 0.38f, -0.10f), V(0.230f, 0.260f, 0.56f), default, 0.07f);
				s.Egg(V(0f, 0.34f, -0.60f), V(0.200f, 0.245f, 0.25f), default, 0.06f);
				for (int i = 0; i < 4; i++) s.Curve(new[] { V(0.20f, 0.44f, 0.10f - 0.11f * i), V(0.235f, 0.33f, 0.06f - 0.11f * i), V(0.20f, 0.20f, 0.05f - 0.11f * i) }, new[] { 0.008f, 0.012f, 0.006f }, 2, 0.02f);
				for (int k = -1; k <= 1; k += 2)
				{
					s.Egg(V(k * 0.185f, 0.29f, -0.52f), V(0.125f, 0.265f, 0.275f), V(20f, 0f, 0f), 0.025f);
					s.Bone(V(k * 0.265f, 0.095f, -0.62f), V(k * 0.285f, 0.070f, -0.20f), 0.066f, 0.056f, 0.03f);
					Paw(s, V(k * 0.290f, 0.055f, -0.13f), 1f, claws);
					s.Egg(V(k * 0.195f, 0.44f, 0.40f), V(0.095f, 0.235f, 0.17f), V(16f, 0f, 0f), 0.03f);
					s.Limb(new[] { V(k * 0.200f, 0.30f, 0.36f), V(k * 0.205f, 0.115f, 0.33f), V(k * 0.195f, 0.080f, 0.86f) }, new[] { 0.095f, 0.080f, 0.060f }, 0.03f);
					Paw(s, V(k * 0.195f, 0.058f, 0.94f), 1.12f, claws);
				}
				s.Curve(new[] { V(0f, 0.22f, -0.82f), V(0.20f, 0.06f, -0.93f), V(0.38f, 0.050f, -0.72f), V(0.415f, 0.050f, -0.38f) }, new[] { 0.045f, 0.038f, 0.030f, 0.028f }, 5, 0.02f);
				s.Egg(V(0.415f, 0.062f, -0.27f), V(0.048f, 0.048f, 0.095f), default, 0.02f);
				s.Bone(V(0f, 0.60f, 0.42f), V(0f, 0.86f, 0.52f), 0.20f, 0.17f, 0.07f);
				top = V(0f, 0.98f, 0.60f);
			}
			if (!head) return;
			s.At(top, V(0f, look, 0f));
			LionHead(s, mane);
			s.End();
		}

		/// <summary>Its middle at the origin, the nose 0.27 before it.</summary>
		public static void LionHead(Sculptor s, bool mane)
		{
			if (mane)
			{
				s.Egg(V(0f, -0.075f, -0.125f), V(0.235f, 0.300f, 0.180f), V(-14f, 0f, 0f), 0.05f);
				// Locks in three rows, the outer ones longer, all falling from the parting on the brow.
				for (int row = 0; row < 3; row++)
				{
					int locks = 15 + row * 2;
					for (int i = 0; i < locks; i++)
					{
						float a = -168f + 336f * (i + (row % 2) * 0.5f) / (locks - 1f + (row % 2));
						StructureMath.SinCos(a, out float x, out float y);
						// They stand off the head a little and then hang: longest at the cheeks, short on the brow.
						float r0 = 0.135f + row * 0.045f, side_ = 1f - Math.Abs(y), z = 0.060f - row * 0.090f, fall = 0.10f + 0.12f * side_ + 0.05f * row, sway = 0.014f * ((i * 7 + row * 3) % 5 - 2);
						Vector3 from = V(x * r0, y * r0 + 0.010f, z), bend = V(x * (r0 + 0.060f) + sway * 0.5f, y * (r0 + 0.040f) - fall * 0.35f, z - 0.010f), to = V(x * (r0 + 0.050f) + sway, y * (r0 + 0.030f) - fall, z - 0.045f);
						s.Curve(new[] { from, bend, to }, new[] { 0.040f, 0.046f, 0.014f }, 3, 0.016f);
					}
				}
				for (int i = -2; i <= 2; i++) s.Curve(new[] { V(i * 0.035f, -0.17f, 0.10f), V(i * 0.050f, -0.29f, 0.10f - 0.012f * Math.Abs(i)), V(i * 0.045f, -0.42f + 0.03f * Math.Abs(i), 0.055f) }, new[] { 0.040f, 0.044f, 0.012f }, 3, 0.014f);
			}
			s.Egg(V(0f, 0.015f, 0.005f), V(0.140f, 0.132f, 0.150f), default, 0.03f);
			s.Limb(new[] { V(0f, 0.075f, 0.090f), V(0f, 0.045f, 0.165f), V(0f, 0.015f, 0.232f) }, new[] { 0.052f, 0.045f, 0.040f }, 0.025f);
			s.Egg(V(0f, -0.055f, 0.140f), V(0.082f, 0.052f, 0.100f), default, 0.03f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Egg(V(k * 0.040f, -0.028f, 0.205f), V(0.045f, 0.038f, 0.048f), default, 0.014f);
				s.Egg(V(k * 0.088f, -0.015f, 0.080f), V(0.048f, 0.050f, 0.055f), default, 0.03f);
				s.Egg(V(k * 0.066f, 0.052f, 0.145f), V(0.032f, 0.018f, 0.026f), V(0f, 0f, k * -16f), 0.010f, true);
				s.Ball(V(k * 0.063f, 0.049f, 0.118f), 0.021f, 0.002f);
				s.Curve(new[] { V(k * 0.030f, 0.066f, 0.150f), V(k * 0.066f, 0.088f, 0.140f), V(k * 0.108f, 0.074f, 0.096f) }, new[] { 0.014f, 0.017f, 0.010f }, 3, 0.014f);
				s.Egg(V(k * 0.118f, 0.140f, -0.005f), V(0.046f, 0.052f, 0.026f), V(0f, k * 24f, k * -24f), 0.012f);
				s.Egg(V(k * 0.121f, 0.142f, 0.018f), V(0.028f, 0.034f, 0.020f), V(0f, k * 24f, k * -24f), 0.006f, true);
				s.Curve(new[] { V(0f, -0.048f, 0.262f), V(k * 0.030f, -0.066f, 0.246f), V(k * 0.072f, -0.060f, 0.185f) }, new[] { 0.005f, 0.006f, 0.004f }, 3, 0.004f, true);
			}
			s.Egg(V(0f, 0.012f, 0.262f), V(0.038f, 0.023f, 0.018f), default, 0.008f);
			s.Egg(V(0f, -0.096f, 0.185f), V(0.045f, 0.030f, 0.045f), default, 0.016f);
		}

		/// <summary>A hawk's head, for a griffin or a guardian: its middle at the origin, the beak 0.26 before it.</summary>
		public static void HawkHead(Sculptor s, bool feathers = true)
		{
			s.Egg(V(0f, 0.01f, 0f), V(0.110f, 0.118f, 0.145f), default, 0.03f);
			s.Bone(V(0f, -0.05f, -0.03f), V(0f, -0.24f, -0.06f), 0.110f, 0.155f, 0.05f);
			s.Curve(new[] { V(0f, 0.020f, 0.115f), V(0f, 0.022f, 0.185f), V(0f, -0.015f, 0.235f), V(0f, -0.075f, 0.238f) }, new[] { 0.052f, 0.044f, 0.028f, 0.006f }, 4, 0.02f);
			s.Curve(new[] { V(0f, -0.035f, 0.110f), V(0f, -0.045f, 0.200f) }, new[] { 0.034f, 0.014f }, 3, 0.01f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Egg(V(k * 0.088f, 0.036f, 0.080f), V(0.022f, 0.024f, 0.028f), default, 0.008f, true);
				s.Ball(V(k * 0.078f, 0.036f, 0.080f), 0.022f, 0.002f);
				s.Curve(new[] { V(k * 0.040f, 0.066f, 0.128f), V(k * 0.088f, 0.076f, 0.092f), V(k * 0.112f, 0.060f, 0.010f) }, new[] { 0.013f, 0.018f, 0.008f }, 3, 0.010f);
				s.Curve(new[] { V(k * 0.012f, -0.030f, 0.210f), V(k * 0.045f, -0.026f, 0.160f), V(k * 0.070f, -0.018f, 0.100f) }, new[] { 0.004f, 0.005f, 0.003f }, 3, 0.004f, true);
			}
			if (!feathers) return;
			for (int row = 0; row < 4; row++)
			{
				int count = 9 + row;
				for (int i = 0; i < count; i++)
				{
					float a = -165f + 330f * (i + row % 2 * 0.5f) / count + 180f;
					StructureMath.SinCos(a, out float x, out float z);
					float r = 0.095f + 0.022f * row, y = -0.03f - 0.065f * row;
					s.Bone(V(x * r, y, z * r - 0.03f), V(x * (r + 0.022f), y - 0.085f, z * (r + 0.022f) - 0.03f), 0.034f, 0.010f, 0.008f);
				}
			}
		}

		/// <summary>A horse, 1.6 m at the withers. The near foreleg may be raised.</summary>
		/// <param name="stag">A stag's lighter head and neck, without the mane; antlers are the caller's.</param>
		public static void Horse(Sculptor s, bool lifted = true, bool stag = false)
		{
			s.Egg(V(0f, 1.22f, 0.02f), V(0.270f, 0.295f, 0.60f), default, 0.06f);
			s.Egg(V(0f, 1.24f, 0.46f), V(0.235f, 0.300f, 0.28f), V(18f, 0f, 0f), 0.06f);
			s.Egg(V(0f, 1.31f, -0.48f), V(0.255f, 0.265f, 0.32f), default, 0.06f);
			s.Bone(V(0f, 1.42f, 0.32f), V(0f, 1.40f, -0.20f), 0.13f, 0.12f, 0.06f);
			if (stag)
			{
				s.Curve(new[] { V(0f, 1.34f, 0.52f), V(0f, 1.62f, 0.72f), V(0f, 1.92f, 0.80f) }, new[] { 0.205f, 0.140f, 0.090f }, 4, 0.06f);
				for (int i = 0; i < 9; i++) s.Curve(new[] { V((i % 3 - 1) * 0.06f, 1.66f - 0.07f * i, 0.84f - 0.018f * i), V((i % 3 - 1) * 0.08f, 1.54f - 0.07f * i, 0.86f - 0.020f * i) }, new[] { 0.036f, 0.010f }, 2, 0.015f);
			}
			else
			{
				s.Curve(new[] { V(0f, 1.34f, 0.52f), V(0f, 1.62f, 0.76f), V(0f, 1.90f, 0.90f), V(0f, 1.99f, 0.97f) }, new[] { 0.225f, 0.165f, 0.120f, 0.105f }, 4, 0.06f);
				// The mane falls to one side, a lock over the brow.
				for (int i = 0; i < 15; i++)
				{
					float t = i / 14f;
					Vector3 crest = V(0.02f, 2.10f - 0.60f * t, 0.86f - 0.42f * t * (0.6f + 0.4f * t));
					s.Curve(new[] { crest, crest + V(0.105f, -0.06f, 0.012f), crest + V(0.150f + 0.03f * t, -0.20f - 0.03f * (i % 3), 0.030f + 0.012f * (i % 2)) }, new[] { 0.032f, 0.034f, 0.009f }, 3, 0.012f);
				}
				for (int i = 0; i < 3; i++) s.Curve(new[] { V((i - 1) * 0.018f, 2.115f, 1.00f), V((i - 1) * 0.026f, 2.08f, 1.10f), V((i - 1) * 0.030f, 1.99f, 1.145f) }, new[] { 0.022f, 0.020f, 0.006f }, 3, 0.010f);
			}
			s.At(stag ? V(0f, 2.00f, 0.88f) : V(0f, 2.00f, 1.02f), V(stag ? 20f : 34f, 0f, 0f), stag ? 0.80f : 1f);
			s.Egg(V(0f, 0f, 0.02f), V(0.098f, 0.115f, 0.150f), default, 0.03f);
			s.Limb(new[] { V(0f, 0.012f, 0.08f), V(0f, -0.010f, 0.28f), V(0f, -0.018f, 0.43f) }, new[] { 0.082f, 0.062f, 0.058f }, 0.03f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Egg(V(k * 0.048f, -0.070f, 0.06f), V(0.044f, 0.085f, 0.115f), default, 0.025f);
				s.Egg(V(k * 0.036f, -0.012f, 0.455f), V(0.034f, 0.040f, 0.042f), default, 0.014f);
				s.Egg(V(k * 0.052f, 0.004f, 0.478f), V(0.012f, 0.016f, 0.018f), default, 0.006f, true);
				s.Ball(V(k * 0.082f, 0.030f, 0.130f), 0.021f, 0.004f);
				s.Curve(new[] { V(k * 0.066f, 0.050f, 0.165f), V(k * 0.088f, 0.060f, 0.130f), V(k * 0.090f, 0.046f, 0.090f) }, new[] { 0.009f, 0.012f, 0.008f }, 3, 0.010f);
				s.Bone(V(k * 0.066f, -0.004f, 0.18f), V(k * 0.052f, -0.024f, 0.36f), 0.014f, 0.009f, 0.02f);
				float ear = stag ? 62f : 20f;
				s.At(V(k * 0.058f, 0.085f, -0.055f), V(-34f, 0f, -k * ear), 1f);
				s.Egg(V(0f, 0.075f, 0f), V(0.030f, 0.082f, 0.020f), default, 0.010f);
				s.Egg(V(0f, 0.080f, 0.016f), V(0.016f, 0.058f, 0.014f), default, 0.004f, true);
				s.End();
			}
			s.Curve(new[] { V(-0.055f, -0.058f, 0.43f), V(0f, -0.056f, 0.505f), V(0.055f, -0.058f, 0.43f) }, new[] { 0.004f, 0.005f, 0.004f }, 3, 0.004f, true);
			s.End();

			void Hoof(Vector3 fetlock, Vector3 way)
			{
				Vector3 toe = fetlock + way * 0.115f;
				s.Ball(fetlock, 0.050f, 0.015f);
				s.Bone(fetlock, toe, 0.040f, 0.043f, 0.012f);
				s.Bone(toe, toe + way * 0.045f, 0.052f, 0.068f, 0.006f);
			}
			for (int k = -1; k <= 1; k += 2)
			{
				float x = k * 0.155f;
				s.Egg(V(k * 0.175f, 1.16f, 0.44f), V(0.095f, 0.275f, 0.175f), V(18f, 0f, 0f), 0.04f);
				bool up = lifted && k > 0;
				Vector3 elbow = V(x, 0.98f, 0.46f), knee = up ? V(x, 0.90f, 0.86f) : V(x, 0.58f, 0.50f), fetlock = up ? V(x, 0.58f, 0.70f) : V(x, 0.20f, 0.49f);
				s.Bone(elbow, knee, 0.098f, 0.060f, 0.04f);
				s.Ball(knee, 0.063f, 0.02f);
				s.Bone(knee, fetlock, 0.047f, 0.040f, 0.015f);
				Hoof(fetlock, StructureMath.Unit(up ? V(0f, -0.9f, -0.25f) : V(0f, -1f, 0.42f)));

				s.Egg(V(k * 0.165f, 1.12f, -0.50f), V(0.115f, 0.290f, 0.225f), V(-12f, 0f, 0f), 0.04f);
				Vector3 stifle = V(k * 0.170f, 0.92f, -0.40f), hock = V(x, 0.58f, -0.74f), low = V(x, 0.20f, -0.66f);
				s.Bone(V(k * 0.165f, 1.08f, -0.48f), stifle, 0.150f, 0.110f, 0.04f);
				s.Bone(stifle, hock, 0.105f, 0.054f, 0.035f);
				s.Ball(hock + V(0f, 0.012f, -0.012f), 0.060f, 0.02f);
				s.Bone(hock, low, 0.050f, 0.041f, 0.015f);
				Hoof(low, StructureMath.Unit(V(0f, -1f, 0.42f)));
			}
			if (stag)
			{
				s.Curve(new[] { V(0f, 1.44f, -0.76f), V(0f, 1.36f, -0.86f), V(0f, 1.24f, -0.86f) }, new[] { 0.045f, 0.055f, 0.012f }, 3, 0.03f);
				return;
			}
			for (int i = 0; i < 7; i++)
			{
				float x = (i - 3) * 0.022f;
				s.Curve(new[] { V(x * 0.4f, 1.44f, -0.74f), V(x, 1.36f, -0.95f), V(x * 1.6f, 0.92f, -1.03f - 0.015f * (i % 2)), V(x * 1.9f, 0.44f - 0.03f * (i % 3), -0.96f) }, new[] { 0.045f, 0.050f, 0.048f, 0.010f }, 4, 0.012f);
			}
		}

		/// <summary>One antler at a stag's brow: a beam that sweeps back and up, five points on it.</summary>
		public static void Antler(PieceBuilder b, int side, float size)
		{
			b.Push(V(side * 0.045f, 2.09f, 0.83f), default, V(side * size, size, size));
			Vector3[] beam = { V(0f, 0f, 0f), V(0.14f, 0.20f, -0.12f), V(0.30f, 0.46f, -0.10f), V(0.30f, 0.76f, 0.06f), V(0.22f, 0.94f, 0.18f) };
			List<Vector3> path = b.Fine ? PieceBuilder.Smooth(beam, 4) : new List<Vector3>(beam);
			var sizes = new List<float>();
			for (int i = 0; i < path.Count; i++) sizes.Add(1f - 0.72f * i / (path.Count - 1f));
			b.Tube(path, 0.028f, 7, sizes);
			void Point(Vector3 from, Vector3 bend, Vector3 to) => b.Tube(b.Fine ? PieceBuilder.Smooth(new[] { from, bend, to }, 3) : new List<Vector3> { from, bend, to }, 0.019f, 6, b.Fine ? new[] { 1f, 0.95f, 0.85f, 0.7f, 0.5f, 0.3f, 0.12f } : new[] { 1f, 0.7f, 0.12f });
			Point(V(0.01f, 0.03f, 0.005f), V(0.06f, 0.05f, 0.14f), V(0.08f, 0.16f, 0.23f));
			Point(V(0.13f, 0.19f, -0.11f), V(0.20f, 0.21f, 0.04f), V(0.21f, 0.32f, 0.12f));
			Point(V(0.29f, 0.44f, -0.10f), V(0.40f, 0.50f, 0.00f), V(0.43f, 0.62f, 0.05f));
			Point(V(0.31f, 0.68f, 0.00f), V(0.40f, 0.76f, -0.02f), V(0.45f, 0.90f, 0.00f));
			b.Pop();
		}

		/// <summary>A dragon that sits on its haunches with its neck arched, 2.6 m to the brow. Wings are made with <see cref="DragonWing"/>.</summary>
		public static void Dragon(Sculptor s, bool roars)
		{
			s.Egg(V(0f, 0.55f, -0.42f), V(0.300f, 0.36f, 0.36f), default, 0.08f);
			s.Egg(V(0f, 0.92f, -0.10f), V(0.300f, 0.45f, 0.31f), V(-26f, 0f, 0f), 0.08f);
			s.Egg(V(0f, 1.28f, 0.14f), V(0.320f, 0.34f, 0.31f), V(-14f, 0f, 0f), 0.08f);
			Vector3[] neck = { V(0f, 1.45f, 0.18f), V(0f, 1.80f, 0.34f), V(0f, 2.12f, 0.22f), V(0f, 2.40f, 0.16f), V(0f, 2.55f, 0.36f) };
			s.Curve(neck, new[] { 0.250f, 0.185f, 0.145f, 0.125f, 0.115f }, 4, 0.06f);
			// Broad scales down the throat and the belly.
			List<Vector3> throat = PieceBuilder.Smooth(neck, 4);
			for (int i = 1; i < throat.Count - 2; i++)
			{
				float r = 0.23f - 0.115f * i / throat.Count;
				Vector3 way = StructureMath.Unit(throat[i + 1] - throat[i - 1]), front = StructureMath.Unit(Vector3.Cross(V(1f, 0f, 0f), way));
				Vector3 at = throat[i] + front * (r * 0.96f);
				s.Curve(new[] { at + V(-r * 0.55f, 0f, 0f) - front * (r * 0.18f), at + front * 0.012f, at + V(r * 0.55f, 0f, 0f) - front * (r * 0.18f) }, new[] { 0.014f, 0.030f, 0.014f }, 3, 0.008f);
			}
			for (int i = 0; i < 8; i++)
			{
				float t = i / 7f, y = 1.36f - 0.82f * t, z = 0.435f - 0.24f * t * t - 0.08f * t;
				s.Curve(new[] { V(-0.17f, y, z - 0.055f), V(0f, y - 0.02f, z + 0.012f), V(0.17f, y, z - 0.055f) }, new[] { 0.020f, 0.042f, 0.020f }, 3, 0.010f);
			}
			for (int k = -1; k <= 1; k += 2)
			{
				s.Egg(V(k * 0.325f, 0.50f, -0.22f), V(0.150f, 0.310f, 0.330f), V(-30f, 0f, 0f), 0.03f);
				s.Bone(V(k * 0.375f, 0.42f, 0.06f), V(k * 0.385f, 0.17f, -0.22f), 0.105f, 0.078f, 0.03f);
				s.Bone(V(k * 0.385f, 0.15f, -0.22f), V(k * 0.395f, 0.085f, 0.08f), 0.075f, 0.066f, 0.03f);
				Paw(s, V(k * 0.395f, 0.075f, 0.18f), 1.45f, 1.3f);
				s.Egg(V(k * 0.285f, 1.18f, 0.22f), V(0.125f, 0.220f, 0.175f), V(20f, 0f, 0f), 0.04f);
				s.Limb(new[] { V(k * 0.300f, 1.10f, 0.24f), V(k * 0.335f, 0.72f, 0.24f), V(k * 0.285f, 0.18f, 0.46f) }, new[] { 0.115f, 0.082f, 0.062f }, 0.03f);
				s.Curve(new[] { V(k * 0.340f, 0.74f, 0.17f), V(k * 0.352f, 0.75f, 0.06f), V(k * 0.352f, 0.80f, -0.03f) }, new[] { 0.040f, 0.026f, 0.006f }, 3, 0.02f);
				Paw(s, V(k * 0.285f, 0.075f, 0.54f), 1.35f, 1.3f);
			}
			Vector3[] tail = { V(0f, 0.42f, -0.66f), V(0.20f, 0.20f, -0.98f), V(0.62f, 0.12f, -0.92f), V(0.80f, 0.10f, -0.42f), V(0.74f, 0.095f, 0.10f), V(0.62f, 0.10f, 0.44f) };
			s.Curve(tail, new[] { 0.240f, 0.150f, 0.115f, 0.090f, 0.062f, 0.030f }, 5, 0.05f);
			s.Egg(V(0.565f, 0.10f, 0.56f), V(0.110f, 0.035f, 0.150f), V(0f, -24f, 0f), 0.02f);
			// A row of spines from the brow to the tail.
			var back = new List<Vector3>(PieceBuilder.Smooth(neck, 3));
			back.Reverse();
			back.AddRange(new[] { V(0f, 1.30f, -0.12f), V(0f, 1.10f, -0.32f), V(0f, 0.86f, -0.56f), V(0f, 0.62f, -0.74f) });
			for (int i = 1; i < back.Count - 1; i++)
			{
				Vector3 way = StructureMath.Unit(back[i + 1] - back[i - 1]), out_ = StructureMath.Unit(Vector3.Cross(V(1f, 0f, 0f), way));
				float t = i / (float)back.Count, r = i < 13 ? 0.115f + 0.115f * t * 1.4f : 0.02f, tall = 0.10f + 0.10f * (float)Math.Sin(Math.PI * Math.Min(1f, t * 1.15f));
				Vector3 foot = back[i] + out_ * (r * 0.85f);
				s.Bone(foot, foot + out_ * tall + way * (tall * 0.55f), 0.036f, 0.006f, 0.014f);
			}
			s.At(V(0f, 2.62f, 0.44f), V(roars ? -8f : 16f, 0f, 0f), 1.12f);
			DragonHead(s, roars);
			s.End();
		}

		/// <summary>Its middle at the origin, the nose 0.40 before it.</summary>
		public static void DragonHead(Sculptor s, bool roars)
		{
			s.Egg(V(0f, 0.01f, -0.02f), V(0.125f, 0.110f, 0.165f), default, 0.03f);
			s.Limb(new[] { V(0f, 0.020f, 0.06f), V(0f, 0.000f, 0.24f), V(0f, -0.012f, 0.36f) }, new[] { 0.090f, 0.062f, 0.050f }, 0.03f);
			float gape = roars ? 26f : 3f;
			s.At(V(0f, -0.055f, 0.00f), V(gape, 0f, 0f));
			s.Limb(new[] { V(0f, -0.010f, 0.02f), V(0f, -0.022f, 0.20f), V(0f, -0.018f, 0.33f) }, new[] { 0.070f, 0.044f, 0.034f }, 0.02f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Bone(V(k * 0.070f, -0.01f, -0.01f), V(k * 0.030f, -0.012f, 0.33f), 0.036f, 0.022f, 0.02f);
				if (!roars) continue;
				for (int i = 0; i < 5; i++) s.Bone(V(k * (0.060f - 0.008f * i), 0.012f, 0.12f + 0.050f * i), V(k * (0.060f - 0.008f * i), 0.050f, 0.12f + 0.050f * i), 0.011f, 0.002f, 0.004f);
			}
			if (roars)
			{
				s.Curve(new[] { V(0f, 0.012f, 0.06f), V(0f, 0.034f, 0.22f), V(0f, 0.075f, 0.33f) }, new[] { 0.030f, 0.024f, 0.008f }, 3, 0.01f);
			}
			// A beard of three spines under the chin.
			for (int i = 0; i < 3; i++) s.Curve(new[] { V(0f, -0.050f, 0.10f + 0.09f * i), V(0f, -0.105f, 0.08f + 0.09f * i), V(0f, -0.150f, 0.02f + 0.09f * i) }, new[] { 0.020f, 0.015f, 0.003f }, 2, 0.010f);
			s.End();
			for (int k = -1; k <= 1; k += 2)
			{
				s.Curve(new[] { V(k * 0.020f, 0.058f, 0.30f), V(k * 0.050f, 0.078f, 0.16f), V(k * 0.092f, 0.082f, 0.06f), V(k * 0.110f, 0.070f, -0.02f) }, new[] { 0.014f, 0.022f, 0.026f, 0.022f }, 3, 0.014f);
				s.Egg(V(k * 0.086f, 0.040f, 0.110f), V(0.022f, 0.020f, 0.034f), V(0f, k * 20f, 0f), 0.008f, true);
				s.Egg(V(k * 0.074f, 0.040f, 0.105f), V(0.020f, 0.017f, 0.024f), default, 0.002f);
				s.Egg(V(k * 0.030f, 0.030f, 0.375f), V(0.026f, 0.022f, 0.030f), default, 0.012f);
				s.Ball(V(k * 0.040f, 0.034f, 0.404f), 0.010f, 0.004f, true);
				s.Curve(new[] { V(k * 0.076f, 0.085f, -0.10f), V(k * 0.135f, 0.155f, -0.24f), V(k * 0.170f, 0.175f, -0.42f), V(k * 0.150f, 0.250f, -0.58f) }, new[] { 0.046f, 0.038f, 0.026f, 0.005f }, 4, 0.014f);
				for (int i = 0; i < 3; i++) s.Curve(new[] { V(k * 0.105f, 0.015f - 0.045f * i, -0.08f), V(k * 0.165f, 0.020f - 0.055f * i, -0.18f), V(k * 0.200f, 0.045f - 0.065f * i, -0.28f + 0.03f * i) }, new[] { 0.026f, 0.018f, 0.004f }, 3, 0.012f);
				if (!roars) s.Curve(new[] { V(k * 0.012f, -0.045f, 0.405f), V(k * 0.052f, -0.048f, 0.30f), V(k * 0.090f, -0.052f, 0.10f) }, new[] { 0.005f, 0.006f, 0.005f }, 3, 0.004f, true);
				for (int i = 0; i < 5; i++) s.Bone(V(k * (0.066f - 0.009f * i), -0.040f, 0.14f + 0.055f * i), V(k * (0.066f - 0.009f * i), -0.078f, 0.14f + 0.055f * i), 0.012f, 0.002f, 0.004f);
			}
		}

		/// <summary>A bat's wing of a dragon in the present surface: bones, and skin between them that hangs in bows. The shoulder is at the origin.</summary>
		/// <param name="spread">0 folded along the body, 1 wide open.</param>
		public static void DragonWing(PieceBuilder b, Vector3 shoulder, int side, float size, float spread, float thick = 0.035f)
		{
			b.Push(shoulder, new Vector3(0f, side * (1f - spread) * 38f, 0f), new Vector3(side * size, size, size));
			float w = 0.55f + 0.45f * spread;
			Vector3 elbow = V(0.42f * w, 0.52f, -0.20f), wrist = V(0.78f * w, 1.22f, -0.12f);
			Vector3[] tips = { V(1.95f * w, 1.12f, -0.42f), V(1.86f * w, 0.36f, -0.46f), V(1.42f * w, -0.22f, -0.42f), V(0.86f * w, -0.52f, -0.34f) };
			Vector3 foot = V(0.02f, -0.62f, -0.12f);
			int steps = b.Fine ? 7 : b.Middling ? 4 : 2;
			List<Vector3> Finger(Vector3 tip)
			{
				var path = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps;
					Vector3 p = wrist + (tip - wrist) * t;
					// It arches up before it falls to the tip.
					p += V(0.10f * w, 0.15f, 0.03f) * (4f * t * (1f - t));
					path.Add(p);
				}
				return path;
			}
			b.Tube(new[] { V(0f, 0f, 0f), elbow, wrist }, 0.062f, 8, new[] { 1.25f, 0.95f, 0.75f });
			b.Ball(wrist, V(0.062f, 0.062f, 0.055f), 8);
			b.Round(wrist, wrist + V(-0.06f, 0.24f, 0.06f), 0.032f, 0.004f, 6);
			var bones = new List<List<Vector3>>();
			foreach (Vector3 tip in tips) bones.Add(Finger(tip));
			foreach (List<Vector3> bone in bones)
			{
				var sizes = new List<float>();
				for (int i = 0; i < bone.Count; i++) sizes.Add(1f - 0.75f * i / (bone.Count - 1f));
				b.Tube(bone, 0.034f, 6, sizes);
			}
			// The last field runs from the lowest finger to the flank.
			var flank = new List<Vector3>();
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps;
				flank.Add(t < 0.5f ? wrist + (elbow - wrist) * (t * 2f) : elbow + (foot - elbow) * (t * 2f - 1f));
			}
			bones.Add(flank);
			for (int f = 0; f < bones.Count - 1; f++)
			{
				List<Vector3> a = bones[f], c = bones[f + 1];
				int across = b.Fine ? 5 : b.Middling ? 3 : 1;
				for (int front = 0; front < 2; front++)
				{
					var net = new Vector3[across + 1, steps + 1];
					for (int i = 0; i <= across; i++)
					{
						float u = i / (float)across, bow = 4f * u * (1f - u);
						for (int j = 0; j <= steps; j++)
						{
							float t = j / (float)steps;
							// The free edge is drawn in between two fingers, and the skin is filled by the wind.
							float reach = t * (1f - 0.20f * bow * t);
							float at = reach * steps;
							int j0 = Math.Min(steps - 1, (int)at);
							Vector3 pa = a[j0] + (a[j0 + 1] - a[j0]) * (at - j0), pc = c[j0] + (c[j0 + 1] - c[j0]) * (at - j0);
							Vector3 p = pa + (pc - pa) * u + V(0f, 0f, -0.10f * bow * t);
							p.z += (front == 0 ? 0.5f : -0.5f) * thick;
							net[front == 0 ? across - i : i, steps - j] = p;
						}
					}
					b.Net(net, 70f);
				}
			}
			b.Pop();
		}
	}
}
