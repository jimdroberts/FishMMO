using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What a carved figure does with its arms.</summary>
	public enum FigureArms : byte
	{
		/// <summary>At the sides.</summary>
		Down = 0,
		/// <summary>Hands together before the chest.</summary>
		Praying = 1,
		/// <summary>The right arm up, holding something high.</summary>
		Raised = 2,
		/// <summary>Both hands on the pommel of a sword that stands on the ground.</summary>
		SwordDown = 3,
		/// <summary>The right hand on a staff or spear.</summary>
		Staff = 4,
		/// <summary>An open book in both hands.</summary>
		Book = 5,
		/// <summary>Both arms held out, palms forward.</summary>
		Open = 6,
		/// <summary>Crossed on the breast: the dead on their tombs.</summary>
		Crossed = 7,
	}

	/// <summary>What a carved figure looks like.</summary>
	public sealed class FigureLook
	{
		public FigureArms Arms = FigureArms.Down;
		/// <summary>A long robe; without it the figure stands on two legs in a short tunic.</summary>
		public bool Robe = true;
		public bool Cloak;
		public bool Hood;
		public bool Helmet;
		public bool Crown;
		public bool Beard;
		public bool LongHair;
		public bool Wings;
		/// <summary>1 is a grown person's build; more is broader.</summary>
		public float Build = 1f;
		/// <summary>Broken off above this part of the height; 1 is whole.</summary>
		public float Until = 1f;
	}

	public sealed partial class PieceBuilder
	{
		/// <summary>A limb: a tube through a few joints with a radius at each, rounded at the ends.</summary>
		public void Limb(IList<Vector3> joints, IList<float> radii, int sides = 8)
		{
			int steps = Level == 0 ? 3 : Level == 1 ? 2 : 1;
			List<Vector3> path = Smooth(joints, steps);
			var sizes = new List<float>();
			for (int i = 0; i < path.Count; i++)
			{
				float t = i / (float)steps;
				int k = Math.Min(joints.Count - 2, (int)t);
				sizes.Add(radii[k] + (radii[k + 1] - radii[k]) * (t - k));
			}
			// Round both ends off.
			Vector3 first = StructureMath.Unit(path[0] - path[1]), last = StructureMath.Unit(path[path.Count - 1] - path[path.Count - 2]);
			path.Insert(0, path[0] + first * (sizes[0] * 0.6f));
			sizes.Insert(0, sizes[0] * 0.55f);
			path.Add(path[path.Count - 1] + last * (sizes[sizes.Count - 1] * 0.6f));
			sizes.Add(sizes[sizes.Count - 1] * 0.55f);
			Tube(path, 1f, sides, sizes);
		}

		/// <summary>
		/// A solid built up of level ovals from the bottom to the top: middle, half width, half depth. <paramref name="folds"/>
		/// presses that many hanging folds into it, deepest at the bottom by <paramref name="deep"/>.
		/// </summary>
		public void Body(Vector3[] middles, Vector2[] halves, int sides, int folds = 0, float deep = 0f, int seed = 0)
		{
			sides = folds > 0 && Fine ? Math.Max(Sides(sides), folds * 3) : Sides(sides);
			var rings = new List<Vector3[]>();
			for (int k = 0; k < middles.Length; k++)
			{
				float low = 1f - k / (float)(middles.Length - 1);
				var ring = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					double a = Tau * i / sides;
					float press = 1f;
					if (folds > 0)
					{
						float bend = Noise(new Vector3((float)Math.Sin(a) * 1.7f, k * 0.35f, (float)Math.Cos(a) * 1.7f), seed) * 1.6f;
						press += deep * low * ((float)Math.Sin(a * folds + bend * 3.0) * 0.7f + (bend - 0.8f) * 0.5f);
					}
					ring[i] = middles[k] + new Vector3((float)Math.Sin(a) * halves[k].x * press, 0f, (float)Math.Cos(a) * halves[k].y * press);
				}
				rings.Add(ring);
			}
			Loft(rings, true, true, folds > 0 ? 62f : 75f);
		}

		/// <summary>
		/// A carved person facing +z, standing on <paramref name="feet"/>. Set the surface first; what they hold is of the same
		/// stone.
		/// </summary>
		public void Figure(Vector3 feet, float height, FigureLook look)
		{
			float s = height / 1.8f, w = look.Build;
			int seed = random.Range(100000);
			Push(feet, Vector3.zero, new Vector3(s, s, s));
			// The weight is on one leg: hips and shoulders lean against each other.
			float lean = 0.02f;
			Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
			Vector2 H(float x, float z) => new Vector2(x * w, z * w);
			float until = look.Until * 1.8f;
			bool Has(float y) => y <= until;

			if (look.Robe)
			{
				Body(new[] { V(0f, 0f, 0f), V(0f, 0.05f, 0f), V(lean, 0.35f, 0.01f), V(lean, 0.70f, 0.01f), V(lean, 0.95f, 0f), V(0f, Math.Min(1.10f, until), 0f) },
					new[] { H(0.33f, 0.29f), H(0.325f, 0.285f), H(0.27f, 0.235f), H(0.225f, 0.19f), H(0.195f, 0.155f), H(0.165f, 0.125f) }, 14, 11, 0.13f, seed);
				if (Middling)
				{
					// Toes under the hem.
					Ball(V(0.11f, 0.03f, 0.29f), V(0.06f, 0.045f, 0.10f), 6);
					Ball(V(-0.10f, 0.03f, 0.27f), V(0.06f, 0.045f, 0.10f), 6);
				}
			}
			else
			{
				for (int k = -1; k <= 1; k += 2)
				{
					float forward = k > 0 ? 0.07f : -0.03f;
					Limb(new[] { V(k * 0.13f * w, 0.08f, forward), V(k * 0.125f * w, 0.28f, forward - 0.02f), V(k * 0.115f * w, 0.50f, forward * 0.8f + 0.02f), V(k * 0.10f * w, 0.88f, 0f) }, new[] { 0.055f, 0.075f, 0.068f, 0.105f }, 8);
					Body(new[] { V(k * 0.14f * w, 0f, forward + 0.06f), V(k * 0.14f * w, 0.05f, forward + 0.06f), V(k * 0.135f * w, 0.11f, forward + 0.01f) }, new[] { new Vector2(0.06f, 0.15f), new Vector2(0.058f, 0.145f), new Vector2(0.045f, 0.07f) }, 8);
				}
				Body(new[] { V(0f, 0.62f, 0.01f), V(lean, 0.80f, 0.01f), V(lean, 0.98f, 0f), V(0f, Math.Min(1.12f, until), 0f) }, new[] { H(0.25f, 0.20f), H(0.215f, 0.17f), H(0.185f, 0.14f), H(0.165f, 0.12f) }, 12, 9, 0.12f, seed);
			}
			if (Has(1.0f) && Middling)
			{
				// A belt.
				Body(new[] { V(lean * 0.5f, 1.0f, 0f), V(lean * 0.5f, 1.055f, 0f) }, new[] { H(0.195f, 0.152f), H(0.19f, 0.147f) }, 12);
			}
			if (Has(1.3f))
			{
				Body(new[] { V(0f, 1.05f, 0f), V(-0.005f, 1.18f, 0.012f), V(-0.01f, 1.30f, 0.015f), V(-0.01f, 1.40f, 0f), V(-0.005f, 1.47f, -0.01f), V(0f, 1.50f, -0.01f) },
					new[] { H(0.165f, 0.125f), H(0.185f, 0.14f), H(0.205f, 0.145f), H(0.20f, 0.12f), H(0.12f, 0.085f), H(0.065f, 0.06f) }, 12, 0, 0f, seed);
			}
			if (Has(1.62f)) Head(V(0f, 1.50f, 0f), look, w, seed);

			Vector3 left = V(-0.215f * w, 1.40f, -0.005f), right = V(0.205f * w, 1.40f, -0.005f);
			void Arm(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 hand)
			{
				float thick = look.Robe ? 1.25f : 1f;
				Limb(new[] { shoulder, elbow, wrist }, new[] { 0.075f * thick, 0.058f * thick, look.Robe ? 0.066f : 0.040f }, 8);
				Vector3 reach = hand - wrist;
				Limb(new[] { wrist, wrist + reach * 0.6f, hand }, new[] { 0.036f, 0.043f, 0.026f }, 6);
			}
			if (!Has(1.35f))
			{
				Pop();
				return;
			}
			switch (look.Arms)
			{
				case FigureArms.Praying:
					Arm(left, V(-0.25f * w, 1.12f, 0.10f), V(-0.05f, 1.20f, 0.25f), V(-0.018f, 1.34f, 0.29f));
					Arm(right, V(0.25f * w, 1.12f, 0.10f), V(0.05f, 1.20f, 0.25f), V(0.018f, 1.34f, 0.29f));
					break;
				case FigureArms.Raised:
					Arm(left, V(-0.29f * w, 1.13f, 0.02f), V(-0.27f * w, 0.90f, 0.12f), V(-0.26f * w, 0.80f, 0.15f));
					Arm(right, V(0.40f * w, 1.52f, 0.06f), V(0.42f * w, 1.80f, 0.12f), V(0.42f * w, 1.90f, 0.13f));
					break;
				case FigureArms.SwordDown:
					Arm(left, V(-0.29f * w, 1.13f, 0.06f), V(-0.09f, 1.06f, 0.29f), V(0.02f, 1.07f, 0.33f));
					Arm(right, V(0.28f * w, 1.13f, 0.06f), V(0.09f, 1.03f, 0.29f), V(-0.01f, 1.03f, 0.35f));
					Sword(V(0f, 0.02f, 0.335f));
					break;
				case FigureArms.Staff:
					Arm(left, V(-0.29f * w, 1.13f, 0f), V(-0.26f * w, 0.90f, 0.10f), V(-0.25f * w, 0.80f, 0.13f));
					Arm(right, V(0.36f * w, 1.18f, 0.06f), V(0.38f * w, 1.30f, 0.28f), V(0.38f * w, 1.36f, 0.34f));
					Tube(new[] { V(0.385f * w, 0f, 0.35f), V(0.385f * w, 2.05f, 0.35f) }, 0.022f, 6);
					Ball(V(0.385f * w, 2.09f, 0.35f), V(0.05f, 0.06f, 0.05f), 8);
					break;
				case FigureArms.Book:
					Arm(left, V(-0.27f * w, 1.13f, 0.06f), V(-0.12f, 1.12f, 0.28f), V(-0.06f, 1.13f, 0.34f));
					Arm(right, V(0.27f * w, 1.13f, 0.06f), V(0.12f, 1.12f, 0.28f), V(0.06f, 1.13f, 0.34f));
					Beam(V(-0.16f, 1.20f, 0.34f), V(-0.002f, 1.17f, 0.35f), 0.24f, 0.03f, V(0f, 1f, -0.35f), 0.008f);
					Beam(V(0.002f, 1.17f, 0.35f), V(0.16f, 1.20f, 0.34f), 0.24f, 0.03f, V(0f, 1f, -0.35f), 0.008f);
					break;
				case FigureArms.Open:
					Arm(left, V(-0.42f * w, 1.22f, 0.05f), V(-0.58f * w, 1.30f, 0.20f), V(-0.64f * w, 1.38f, 0.24f));
					Arm(right, V(0.42f * w, 1.22f, 0.05f), V(0.58f * w, 1.30f, 0.20f), V(0.64f * w, 1.38f, 0.24f));
					break;
				case FigureArms.Crossed:
					Arm(left, V(-0.26f * w, 1.12f, 0.08f), V(0.02f, 1.20f, 0.18f), V(0.11f, 1.27f, 0.165f));
					Arm(right, V(0.26f * w, 1.12f, 0.08f), V(-0.02f, 1.23f, 0.21f), V(-0.11f, 1.30f, 0.18f));
					break;
				default:
					Arm(left, V(-0.29f * w, 1.13f, -0.01f), V(-0.28f * w, 0.90f, 0.07f), V(-0.27f * w, 0.79f, 0.09f));
					Arm(right, V(0.28f * w, 1.13f, 0f), V(0.265f * w, 0.90f, 0.08f), V(0.255f * w, 0.79f, 0.10f));
					break;
			}
			if (look.Cloak) Cloak(w, seed);
			if (look.Wings) FeatheredWings();
			Pop();
		}

		private void Sword(Vector3 tip)
		{
			Hexa(new[]
			{
				tip + new Vector3(-0.008f, 0f, -0.006f), tip + new Vector3(0.008f, 0f, -0.006f), tip + new Vector3(-0.035f, 0.90f, -0.012f), tip + new Vector3(0.035f, 0.90f, -0.012f),
				tip + new Vector3(-0.008f, 0f, 0.006f), tip + new Vector3(0.008f, 0f, 0.006f), tip + new Vector3(-0.035f, 0.90f, 0.012f), tip + new Vector3(0.035f, 0.90f, 0.012f),
			}, 0.008f, 1);
			Box(tip.x - 0.14f, tip.y + 0.89f, tip.z - 0.02f, tip.x + 0.14f, tip.y + 0.93f, tip.z + 0.02f, 0.01f, 0);
			Round(tip + new Vector3(0f, 0.92f, 0f), tip + new Vector3(0f, 1.09f, 0f), 0.017f, 0.015f, 6);
			Ball(tip + new Vector3(0f, 1.115f, 0f), new Vector3(0.032f, 0.032f, 0.032f), 8);
		}

		/// <summary>A head on a neck that starts at <paramref name="neck"/>, looking along +z and a little down.</summary>
		private void Head(Vector3 neck, FigureLook look, float w, int seed)
		{
			Vector3 V(float x, float y, float z) => neck + new Vector3(x, y, z);
			Limb(new[] { V(0f, -0.04f, -0.01f), V(0f, 0.04f, 0f), V(0f, 0.10f, 0.012f) }, new[] { 0.062f, 0.052f, 0.052f }, 8);
			// Chin to crown.
			Body(new[] { V(0f, 0.045f, 0.045f), V(0f, 0.07f, 0.035f), V(0f, 0.12f, 0.022f), V(0f, 0.18f, 0.012f), V(0f, 0.235f, 0f), V(0f, 0.275f, -0.005f), V(0f, 0.295f, -0.008f) },
				new[] { new Vector2(0.026f, 0.030f), new Vector2(0.052f, 0.062f), new Vector2(0.070f, 0.088f), new Vector2(0.077f, 0.100f), new Vector2(0.076f, 0.100f), new Vector2(0.056f, 0.075f), new Vector2(0.022f, 0.032f) }, 12);
			if (Fine && !look.Hood)
			{
				// Brow, nose, mouth: enough for the light to find a face.
				Hexa(new[]
				{
					V(-0.019f, 0.105f, 0.095f), V(0.019f, 0.105f, 0.095f), V(-0.009f, 0.172f, 0.098f), V(0.009f, 0.172f, 0.098f),
					V(-0.015f, 0.108f, 0.133f), V(0.015f, 0.108f, 0.133f), V(-0.006f, 0.172f, 0.114f), V(0.006f, 0.172f, 0.114f),
				}, 0.005f);
				Limb(new[] { V(-0.056f, 0.166f, 0.080f), V(-0.022f, 0.176f, 0.108f), V(0.022f, 0.176f, 0.108f), V(0.056f, 0.166f, 0.080f) }, new[] { 0.010f, 0.012f, 0.012f, 0.010f }, 5);
				Limb(new[] { V(-0.024f, 0.082f, 0.101f), V(0f, 0.085f, 0.110f), V(0.024f, 0.082f, 0.101f) }, new[] { 0.006f, 0.010f, 0.006f }, 5);
				for (int k = -1; k <= 1; k += 2) Ball(V(k * 0.030f, 0.150f, 0.092f), new Vector3(0.014f, 0.009f, 0.010f), 6);
			}
			if (look.Beard)
			{
				Body(new[] { V(0f, -0.10f, 0.115f), V(0f, -0.02f, 0.11f), V(0f, 0.05f, 0.09f), V(0f, 0.10f, 0.055f) }, new[] { new Vector2(0.012f, 0.012f), new Vector2(0.045f, 0.030f), new Vector2(0.066f, 0.042f), new Vector2(0.070f, 0.055f) }, 10, 7, 0.16f, seed + 3);
			}
			if (look.Hood)
			{
				// Drawn forward over the brow: the face lies in shadow.
				var rings = new List<Vector3[]>();
				int sides = Sides(14);
				for (int k = 0; k < 5; k++)
				{
					float t = k / 4f, z = 0.135f - 0.27f * t, size = 1f + 0.10f * (float)Math.Sin(t * Math.PI) - 0.62f * t * t;
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++)
					{
						double a = -Tau * i / sides;
						float drop = Math.Cos(a) < 0 ? 0.17f : 0.155f;
						ring[i] = V((float)Math.Sin(a) * 0.115f * size, 0.155f + (float)Math.Cos(a) * drop * size, z);
					}
					rings.Add(ring);
				}
				Loft(rings, false, true, 70f);
				var lining = new List<Vector3[]>();
				for (int k = 0; k < 2; k++)
				{
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++) ring[i] = k == 0 ? rings[0][sides - 1 - i] : V(0f, 0.15f, 0.05f) + (rings[0][sides - 1 - i] - V(0f, 0.155f, 0.135f)) * 0.8f;
					lining.Add(ring);
				}
				lining.Reverse();
				Loft(lining, false, false, 70f);
				Body(new[] { V(0f, -0.10f, -0.01f), V(0f, -0.03f, -0.005f), V(0f, 0.04f, 0f) }, new[] { new Vector2(0.205f * w, 0.14f), new Vector2(0.15f, 0.12f), new Vector2(0.10f, 0.09f) }, 12, 6, 0.06f, seed + 5);
			}
			else if (look.Helmet)
			{
				Lathe(V(0f, 0.16f, 0.002f), new[] { new Vector2(0.108f, 0f), new Vector2(0.112f, 0.03f), new Vector2(0.100f, 0.09f), new Vector2(0.066f, 0.145f), new Vector2(0.018f, 0.180f), new Vector2(0.0f, 0.215f) }, 12);
				Lathe(V(0f, 0.155f, 0.002f), new[] { new Vector2(0.100f, 0f), new Vector2(0.122f, 0f), new Vector2(0.122f, 0.028f), new Vector2(0.108f, 0.034f) }, 12);
				Box(neck.x - 0.012f, neck.y + 0.095f, neck.z + 0.105f, neck.x + 0.012f, neck.y + 0.18f, neck.z + 0.125f, 0.004f);
			}
			else
			{
				// Hair.
				float down = look.LongHair ? -0.14f : 0.05f;
				Body(new[] { V(0f, down, -0.075f), V(0f, 0.08f, -0.045f), V(0f, 0.17f, -0.030f), V(0f, 0.25f, -0.018f), V(0f, 0.312f, -0.010f) },
					new[] { new Vector2(look.LongHair ? 0.105f : 0.060f, 0.035f), new Vector2(0.090f, 0.068f), new Vector2(0.094f, 0.092f), new Vector2(0.086f, 0.098f), new Vector2(0.030f, 0.040f) }, 12, 9, 0.10f, seed + 4);
			}
			if (look.Crown)
			{
				Lathe(V(0f, 0.215f, -0.004f), new[] { new Vector2(0.098f, 0.04f), new Vector2(0.098f, 0f), new Vector2(0.108f, 0f), new Vector2(0.110f, 0.045f), new Vector2(0.098f, 0.045f) }, 12);
				for (int i = 0; i < 8 && Middling; i++)
				{
					StructureMath.SinCos(i * 45f, out float sin, out float cos);
					Vector3 at = V(sin * 0.104f, 0.255f, cos * 0.104f - 0.004f);
					Round(at, at + new Vector3(sin * 0.012f, i % 2 == 0 ? 0.075f : 0.045f, cos * 0.012f), 0.016f, 0.004f, 4);
				}
			}
		}

		private void Cloak(float w, int seed)
		{
			int across = Fine ? 22 : 8, down = Fine ? 6 : 3;
			Cloth((u, v) =>
			{
				double a = (105.0 + 150.0 * u) * Math.PI / 180.0;
				float flare = 0.20f + 0.20f * v;
				float fold = 1f + 0.10f * v * (float)Math.Sin(u * 7 * Tau + Noise(new Vector3(u * 5f, v * 2f, 0f), seed) * 3f);
				float drop = 1.46f - 1.42f * v;
				return new Vector3((float)Math.Sin(a) * (flare + 0.035f) * w * fold, drop, (float)Math.Cos(a) * flare * w * fold - 0.02f);
			}, across, down);
		}

		private void FeatheredWings()
		{
			for (int k = -1; k <= 1; k += 2)
			{
				// Three rows of feathers fanned out from the shoulder, folded half open.
				for (int row = 0; row < (Fine ? 3 : 1); row++)
				{
					int feathers = Fine ? 9 - row : 5;
					for (int i = 0; i < feathers; i++)
					{
						float t = i / (float)(feathers - 1);
						double angle = (28.0 - 100.0 * t * 0.86 - 14.0) * Math.PI / 180.0;
						float length = (1.02f - 0.24f * row) * (0.62f + 0.38f * (float)Math.Sin(Math.PI * (0.25 + 0.75 * (1f - t))));
						var root = new Vector3(k * (0.10f + 0.20f * (1f - t)), 1.36f + 0.20f * (1f - t) - 0.18f * t, -0.17f - 0.03f * (1f - t) + row * 0.022f);
						var way = new Vector3(k * (float)Math.Cos(angle) * 0.62f, -0.55f - 0.45f * t + (float)Math.Sin(angle) * 0.6f + 0.35f * (1f - t), -0.12f);
						way = StructureMath.Unit(way);
						Vector3 side = StructureMath.Unit(Vector3.Cross(way, new Vector3(0f, 0f, 1f)));
						float half = Fine ? 0.055f : 0.12f;
						var lower = new List<Vector3> { root - side * half * 0.6f, root + way * length * 0.55f - side * half, root + way * length * 0.9f - side * half * 0.6f, root + way * length };
						var upper = new List<Vector3> { root + side * half * 0.6f, root + way * length * 0.55f + side * half, root + way * length * 0.9f + side * half * 0.6f, root + way * (length + 0.004f) };
						Plank(lower, upper, 0.014f);
					}
				}
				Limb(new[] { new Vector3(k * 0.09f, 1.30f, -0.12f), new Vector3(k * 0.24f, 1.56f, -0.19f), new Vector3(k * 0.42f, 1.52f, -0.20f) }, new[] { 0.045f, 0.045f, 0.028f }, 6);
			}
		}
	}
}
