using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Gates nobody built with a plumb line: horns of rock, trees, ice, fire, bone, coral, crystal.</summary>
	internal static partial class PortalsParts
	{
		private static void Wild(List<BuiltinPiece> list)
		{
			list.Add(PortalsPart.HornGate, Facing.Any, "Horn Gate", HornGate).Ruin = b => { HornGate(b); Snapped.Above(b, 3.3f, 0.6f, 90f, 0.12f); };
			list.Add(PortalsPart.LivingArch, Facing.Any, "Living Arch", LivingArch);
			list.Add(PortalsPart.IceGate, Facing.Any, "Ice Gate", IceGate).Ruin = b => { IceGate(b); Snapped.Above(b, 3.0f, 0.7f, 90f, 0.10f); };
			list.Add(PortalsPart.FireGate, Facing.Any, "Fire Gate", FireGate).Ruin = b => { FireGate(b); Snapped.Above(b, 3.2f, 0.6f, -90f, 0.10f); };
			list.Add(PortalsPart.VoidGate, Facing.Any, "Void Gate", VoidGate);
			list.Add(PortalsPart.BoneGate, Facing.Any, "Bone Gate", BoneGate);
			list.Add(PortalsPart.SeaGate, Facing.Any, "Sea Gate", SeaGate);
			list.Add(PortalsPart.CrystalGate, Facing.Any, "Geode Gate", GeodeGate);
			list.Add(PortalsPart.MushroomRing, Facing.Any, "Fairy Ring", FairyRing);
			list.Add(PortalsPart.TwigHoop, Facing.Any, "Withy Hoop", WithyHoop);
		}

		/// <summary>A point of an arch that starts at the foot on the left (t = 0), stands straight, bends over and comes down on the right (t = 1).</summary>
		private static Vector3 Bow(float t, float half, float spring, float top)
		{
			// The straight parts take a third of the way each.
			if (t < 0.32f) return V(-half, spring * t / 0.32f, 0f);
			if (t > 0.68f) return V(half, spring * (1f - t) / 0.32f, 0f);
			StructureMath.SinCos(180f * (t - 0.32f) / 0.36f, out float s, out float c);
			return V(-half * c, spring + (top - spring) * s, 0f);
		}

		private static void SidePosts(PieceBuilder b, float in_, float out_, float high, float deep)
		{
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? in_ : -out_, 0f, -deep, k > 0 ? out_ : -in_, high, deep);
		}

		private static void HornGate(PieceBuilder b)
		{
			var s = new Sculptor { Floor = -0.3f, Wear = 0.10f, WearScale = 1.25f, Seed = 325, Blend = 0.15f };
			for (int k = -1; k <= 1; k += 2)
			{
				float d = k > 0 ? 0.05f : -0.04f, tall = k > 0 ? 1f : 0.97f;
				s.Curve(new[] { V(k * 2.02f, -0.4f, 0f), V(k * 2.18f, 1.3f * tall, d), V(k * 2.02f, 2.9f * tall, d * 1.5f), V(k * 1.28f, 4.15f * tall, d), V(k * 0.42f, 4.90f * tall, 0f) }, new[] { 0.62f, 0.52f, 0.43f, 0.31f, 0.15f }, 5, 0.06f);
				s.Egg(V(k * 2.25f, -0.1f, 0.1f), V(0.95f, 0.42f, 0.80f));
				s.Egg(V(k * 2.75f, -0.1f, -0.35f), V(0.60f, 0.34f, 0.55f));
				// The inner side is dressed flat for the signs.
				s.Block(V(k * 1.10f, 1.45f, 0f), V(0.52f, 1.35f, 0.24f), 0.03f, V(0f, 0f, 0f), 0.03f, true);
			}
			s.Make(b, Surface.Rock, 0.11f, 2600, 900, 170);
			// What hangs between the tips: a bronze hoop with a crystal in it.
			b.Use(Surface.Copper);
			for (int k = -1; k <= 1; k += 2) b.Limb(new[] { V(k * 0.60f, 4.66f, 0f), V(k * 0.34f, 4.86f, 0f), V(k * 0.20f, 4.80f, 0f) }, new[] { 0.10f, 0.075f, 0.05f }, 7);
			SacredParts.Hoop(b, V(0f, 4.72f, 0f), 0.24f, 0.035f, 0.045f, b.Sides(16));
			b.Use(Surface.Crystal);
			b.Ball(V(0f, 4.72f, 0f), V(0.17f, 0.20f, 0.12f), 8);
			b.Use(Surface.Glow);
			for (int k = -1; k <= 1 && b.Middling; k += 2)
			{
				b.Push(V(k * 1.635f, 0f, 0f), V(0f, -k * 90f, 0f));
				for (int i = 0; i < 4; i++) Glyph(b, V(0f, 0.55f + i * 0.58f, 0f), 0.36f, i * 3 + (k > 0 ? 2 : 7), 0.045f);
				b.Pop();
			}
			SidePosts(b, 1.62f, 2.6f, 2.9f, 0.48f);
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 0.75f : -2.2f, 3.6f, -0.35f, k > 0 ? 2.2f : -0.75f, 4.6f, 0.35f);
			b.Mark(MarkKind.Magic, V(0f, 3.2f, 0f), 2.0f);
		}

		private static void LivingArch(PieceBuilder b)
		{
			// Two trees planted long ago and led together. Three stems to each, wound round one another; roots; a roof of leaves.
			var s = new Sculptor { Floor = -0.3f, Wear = 0.018f, WearScale = 5f, Seed = 326, Blend = 0.07f };
			StructureRandom random = new StructureRandom(326, 3u);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int stem = 0; stem < 3; stem++)
				{
					const int steps = 13;
					var joints = new Vector3[steps + 1];
					var radii = new float[steps + 1];
					for (int i = 0; i <= steps; i++)
					{
						float t = i / (float)steps, at = 0.5f * t * 1.06f;
						Vector3 p = Bow(k < 0 ? at : 1f - at, 1.92f, 2.7f, 4.75f), q = Bow(k < 0 ? at + 0.01f : 0.99f - at, 1.92f, 2.7f, 4.75f), way = StructureMath.Unit(q - p), side = V(way.y, -way.x, 0f);
						float r = 0.25f * (1f - 0.55f * t) + (i == 0 ? 0.16f : 0f);
						StructureMath.SinCos(stem * 120f + t * 470f * k, out float sn, out float cs);
						joints[i] = p + side * (cs * r) + V(0f, i == 0 ? -0.3f : 0f, sn * r);
						radii[i] = (0.21f - 0.03f * stem) * (1f - 0.62f * t) + 0.02f;
					}
					s.Curve(joints, radii, 2);
				}
				for (int i = 0; i < 6; i++)
				{
					float a = i * 60f + random.Between(-14f, 14f), reach = random.Between(0.75f, 1.25f);
					// None across the way.
					Vector3 d = StructureMath.Turn(V(0f, 0f, 1f), a);
					if (d.x * k < -0.5f) reach = 0.45f;
					Vector3 foot = V(k * 1.92f, 0f, 0f);
					s.Curve(new[] { foot + V(0f, 0.55f, 0f) + d * 0.12f, foot + d * 0.45f + V(0f, 0.16f, 0f), foot + d * reach + V(0f, -0.12f, 0f) }, new[] { 0.16f, 0.12f, 0.05f }, 3);
				}
				// Boughs outward.
				for (int i = 0; i < 3; i++)
				{
					Vector3 p = Bow(k < 0 ? 0.30f + 0.06f * i : 0.70f - 0.06f * i, 1.92f, 2.7f, 4.75f);
					s.Curve(new[] { p, p + V(k * (0.55f - 0.1f * i), 0.45f + 0.15f * i, (i - 1) * 0.35f), p + V(k * (0.95f - 0.28f * i), 1.05f + 0.1f * i, (i - 1) * 0.62f) }, new[] { 0.12f, 0.075f, 0.03f }, 3);
				}
			}
			s.Make(b, Surface.Timber, 0.075f, 4200, 1400, 220);
			b.Use(Surface.Leaves);
			int clumps = b.Fine ? 40 : b.Middling ? 26 : 12;
			for (int i = 0; i < clumps; i++)
			{
				float t = (i + 0.5f) / clumps, a = 0.24f + 0.52f * t;
				Vector3 p = Bow(a, 2.25f, 2.9f, 5.35f);
				float r = random.Between(0.34f, 0.56f) * (b.Fine ? 1f : 1.25f);
				b.Boulder(p + V(random.Between(-0.3f, 0.3f), random.Between(-0.10f, 0.35f), random.Between(-0.55f, 0.55f)), V(r, r * 0.66f, r * 0.9f), 0.75f, b.Fine ? 6 : 4);
			}
			for (int i = 0; i < 14 && b.Middling; i++)
			{
				// Hanging shoots with fruits that glow.
				float a = 0.33f + 0.34f * (i + 0.5f) / 14f;
				Vector3 p = Bow(a, 1.95f, 2.8f, 4.85f) + V(0f, 0f, i % 2 == 0 ? 0.42f : -0.40f);
				float drop = random.Between(0.25f, 0.6f);
				b.Use(Surface.Leaves);
				b.Tube(new[] { p + V(0f, 0.25f, 0f), p + V(0.03f, -drop * 0.5f, 0.02f), p + V(0f, -drop, 0f) }, 0.018f, 4);
				b.Use(Surface.Glow);
				b.Ball(p + V(0f, -drop - 0.05f, 0f), V(0.05f, 0.065f, 0.05f), 6);
			}
			SidePosts(b, 1.55f, 2.35f, 3.4f, 0.42f);
			b.Mark(MarkKind.Magic, V(0f, 3.0f, 0f), 2.0f);
		}

		private static void IceGate(PieceBuilder b)
		{
			b.Use(Surface.ClearIce);
			StructureRandom random = new StructureRandom(327, 5u);
			for (int k = -1; k <= 1; k += 2)
			{
				// Two great blades stand, two lean over them and cross high above the way.
				CaveParts.CrystalAt(b, V(k * 2.35f, -0.4f, 0.05f * k), V(-k * 0.07f, 1f, 0.02f), k > 0 ? 4.7f : 4.4f, 0.50f);
				CaveParts.CrystalAt(b, V(k * 2.62f, 2.0f, -0.12f * k), V(-k * 0.93f, 1f, 0.05f * k), k > 0 ? 4.6f : 4.2f, 0.36f);
				CaveParts.CrystalAt(b, V(k * 2.75f, -0.4f, -0.45f), V(k * 0.16f, 1f, -0.10f), 3.6f, 0.38f);
				CaveParts.CrystalAt(b, V(k * 2.95f, -0.4f, 0.42f), V(k * 0.34f, 1f, 0.18f), 2.7f, 0.33f);
				if (!b.Middling) continue;
				for (int i = 0; i < 7; i++)
				{
					float a = 90f * k + random.Between(-75f, 75f), tilt = random.Between(0.35f, 0.9f);
					StructureMath.SinCos(a, out float sn, out float cs);
					CaveParts.CrystalAt(b, V(k * 2.7f + sn * 0.55f, -0.2f, cs * 0.75f), V(sn * tilt, 1f, cs * tilt), random.Between(0.7f, 1.7f), random.Between(0.12f, 0.24f));
				}
				// Splinters on the blades overhead.
				for (int i = 0; i < 5; i++)
				{
					float t = 0.30f + 0.14f * i;
					Vector3 p = V(k * 2.62f, 2.0f, 0f) + V(-k * 0.681f, 0.732f, 0f) * (4.2f * t);
					CaveParts.CrystalAt(b, p - V(0f, 0.12f, 0f), V(random.Between(-0.35f, 0.35f) + k * 0.25f, 1f, i % 2 == 0 ? 0.55f : -0.55f), random.Between(0.6f, 1.15f), random.Between(0.09f, 0.15f));
				}
			}
			// Icicles from the crossing.
			for (int i = 0; i < 9 && b.Middling; i++)
			{
				float x = -1.1f + 0.275f * i, y = 4.72f - 0.92f * Math.Abs(x);
				b.Round(V(x, y + 0.15f, random.Between(-0.12f, 0.12f)), V(x + 0.01f, y - random.Between(0.25f, 0.65f), 0f), 0.055f, 0.004f, 5, false, false);
			}
			b.Use(Surface.Snow);
			for (int k = -1; k <= 1; k += 2) b.Drift(k > 0 ? 1.55f : -4.0f, -1.5f, k > 0 ? 4.0f : -1.55f, 1.6f, -0.05f, 0.42f, b.Fine ? 9 : 4);
			b.Use(Surface.Glow);
			for (int k = -1; k <= 1 && b.Middling; k += 2)
			{
				b.Push(V(k * 1.80f, 0f, 0.02f), V(0f, -k * 90f, 0f));
				for (int i = 0; i < 4; i++) Glyph(b, V(0f, 0.8f + i * 0.62f, -0.02f - 0.045f * i), 0.34f, i * 3 + k + 1, 0.04f);
				b.Pop();
			}
			SidePosts(b, 1.80f, 3.0f, 3.6f, 0.62f);
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 2.1f : -3.7f, 0f, -0.95f, k > 0 ? 3.7f : -2.1f, 1.5f, 1.05f);
			b.SolidBetween(-1.3f, 3.9f, -0.3f, 1.3f, 5.0f, 0.3f);
			b.Mark(MarkKind.Magic, V(0f, 2.4f, 0f), 2.2f);
		}

		/// <summary>A six-sided column of basalt with a broken top.</summary>
		private static void Hexagon(PieceBuilder b, Vector3 foot, Vector3 along, float length, float radius, float slant, float spread = 0.97f)
		{
			Vector3 up = StructureMath.Unit(along), side = StructureMath.Unit(Vector3.Cross(up, V(0f, 0f, 1f))), front = Vector3.Cross(side, up);
			var low = new Vector3[6];
			var high = new Vector3[6];
			for (int i = 0; i < 6; i++)
			{
				StructureMath.SinCos(i * 60f + 30f, out float s, out float c);
				Vector3 o = (side * s + front * c) * radius;
				low[i] = foot + o;
				high[i] = foot + o * spread + up * (length + slant * c * radius);
			}
			b.Loft(new List<Vector3[]> { low, high }, true, true, 20f);
		}

		private static void FireGate(PieceBuilder b)
		{
			// Columns of basalt, upright at the sides, pointing outward like a burst round the bow; fire in the joints.
			StructureRandom random = new StructureRandom(328, 5u);
			const float half = 1.62f, spring = 2.75f;
			b.Use(Surface.Obsidian);
			int fan = b.Middling ? 13 : 9;
			for (int row = -1; row <= 1; row += b.Middling ? 2 : 4)
			{
				for (int i = 0; i <= fan; i++)
				{
					float a = -92f + 184f * i / fan;
					StructureMath.SinCos(a, out float s, out float c);
					float length = random.Between(0.75f, 1.05f) + 0.75f * (float)Math.Pow(Math.Max(0f, c), 2.0) * (i % 2 == 0 ? 1f : 0.6f);
					Hexagon(b, V(s * half, spring + c * half, row * 0.21f), V(s, c, 0f), length, 0.215f, 0.5f, 1f + 0.42f * length);
				}
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < 4; i++)
					{
						float x = half + 0.20f + i * 0.36f;
						Hexagon(b, V(k * x, -0.3f, row * 0.21f + (i % 2) * 0.10f), V(0f, 1f, 0f), new[] { spring + 0.25f, 2.55f, 1.75f, 0.95f }[i] + random.Between(-0.15f, 0.2f), 0.215f, 0.4f);
					}
				}
			}
			for (int k = -1; k <= 1 && b.Middling; k += 2)
			{
				for (int i = 0; i < 6; i++) Hexagon(b, V(k * (1.95f + 0.34f * (i % 3)), -0.3f, i < 3 ? 0.62f : -0.60f), V(0f, 1f, 0f), random.Between(0.55f, 1.25f), 0.2f, 0.4f);
			}
			// The fire inside: a band just behind the columns' inner ends, and veins on the faces.
			b.Use(Swatch.Ember);
			int steps = b.Fine ? 20 : 10;
			for (int i = 0; i < steps; i++)
			{
				Vector3 P(int n, float grow, float z)
				{
					float a = -90f + 180f * n / steps;
					StructureMath.SinCos(a, out float s, out float c);
					return V(s * (half + grow), spring + c * (half + grow), z);
				}
				b.Quad(P(i + 1, 0.10f, 0.32f), P(i, 0.10f, 0.32f), P(i, 0.10f, -0.32f), P(i + 1, 0.10f, -0.32f));
				b.Quad(P(i, 0.62f, 0.32f), P(i + 1, 0.62f, 0.32f), P(i + 1, 0.62f, -0.32f), P(i, 0.62f, -0.32f));
				b.Quad(P(i, 0.1f, 0.345f), P(i + 1, 0.1f, 0.345f), P(i + 1, 0.62f, 0.345f), P(i, 0.62f, 0.345f));
				b.Quad(P(i + 1, 0.1f, -0.345f), P(i, 0.1f, -0.345f), P(i, 0.62f, -0.345f), P(i + 1, 0.62f, -0.345f));
			}
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(k > 0 ? half + 0.10f : -half - 0.95f, 0f, -0.335f, k > 0 ? half + 0.95f : -half - 0.10f, 1.5f, 0.335f, 0f);
				b.Box(k > 0 ? half + 0.10f : -half - 0.45f, 1.5f, -0.335f, k > 0 ? half + 0.45f : -half - 0.10f, spring, 0.335f, 0f);
			}
			var g = new Sculptor { Floor = -0.2f, Wear = 0.06f, WearScale = 1.8f, Seed = 329, Blend = 0.2f };
			for (int k = -1; k <= 1; k += 2)
			{
				g.Egg(V(k * 2.6f, -0.15f, 0.1f), V(1.05f, 0.40f, 1.15f));
				g.Egg(V(k * 3.3f, -0.15f, 0.5f), V(0.6f, 0.32f, 0.5f));
			}
			g.Make(b, Surface.Rock, 0.15f, 700, 260, 60);
			SidePosts(b, half + 0.05f, 2.75f, 2.0f, 0.44f);
			SidePosts(b, half + 0.02f, 2.7f, 3.4f, 0.40f);
			b.SolidBetween(-1.3f, spring + half + 0.05f, -0.4f, 1.3f, spring + half + 1.2f, 0.4f);
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 2.7f : -3.2f, 0f, -0.45f, k > 0 ? 3.2f : -2.7f, 1.0f, 0.45f);
			b.Mark(MarkKind.Embers, V(0f, 3.4f, 0f), 1.8f);
			b.Mark(MarkKind.Brazier, V(0f, 2.2f, 0f), 2.2f);
		}

		private static void VoidGate(PieceBuilder b)
		{
			// Splinters of black glass set round an iron hoop; chains hold it to two bent posts, or it would be gone by now.
			const float middle = 1.93f, radius = 1.95f;
			StructureRandom random = new StructureRandom(329, 5u);
			b.Push(V(0f, middle, 0f));
			b.Use(Surface.Metal);
			SacredParts.Hoop(b, Vector3.zero, radius + 0.16f, 0.06f, 0.07f, b.Fine ? 36 : b.Middling ? 20 : 12);
			b.Use(Surface.Obsidian);
			int shards = b.Middling ? 22 : 12;
			for (int i = 0; i < shards; i++)
			{
				float a = i * 360f / shards + random.Between(-5f, 5f), tall = random.Between(0.55f, 1.35f), wide = random.Between(0.17f, 0.27f);
				StructureMath.SinCos(a, out float s, out float c);
				Vector3 out_ = V(s, c, 0f), side = V(c, -s, 0f), at = out_ * (radius + 0.12f);
				// The lowest part of the hoop lies in the ground: nothing to trip over on the way through.
				if (c < -0.80f) continue;
				float lean = random.Between(-0.18f, 0.18f), thick = random.Between(0.09f, 0.15f);
				// A splinter: four long faces, a point outward and a short one inward.
				Vector3 tip = at + out_ * tall + side * (tall * lean), root = at - out_ * random.Between(0.12f, 0.24f) + side * 0.05f;
				Vector3[] waist = { at + side * wide, at + V(0f, 0f, thick), at - side * wide, at - V(0f, 0f, thick) };
				for (int n = 0; n < 4; n++)
				{
					Vector3 p = waist[n], q = waist[(n + 1) % 4];
					b.Triangle(q, p, tip);
					b.Triangle(p, q, root);
				}
			}
			b.Use(Surface.Glow);
			SacredParts.Hoop(b, Vector3.zero, radius + 0.03f, 0.018f, 0.03f, b.Fine ? 36 : 16);
			b.Pop();
			for (int k = -1; k <= 1; k += 2)
			{
				b.Use(Surface.Metal);
				b.Limb(b.Fine ? Smooth(new[] { V(k * 3.15f, -0.3f, 0f), V(k * 3.55f, 1.6f, 0f), V(k * 3.35f, 3.6f, 0f), V(k * 2.75f, 4.75f, 0f) }, 3) : new List<Vector3> { V(k * 3.15f, -0.3f, 0f), V(k * 3.55f, 1.6f, 0f), V(k * 3.35f, 3.6f, 0f), V(k * 2.75f, 4.75f, 0f) }, b.Fine ? new[] { 0.21f, 0.205f, 0.20f, 0.195f, 0.18f, 0.17f, 0.155f, 0.12f, 0.08f, 0.02f } : new[] { 0.21f, 0.195f, 0.155f, 0.02f }, 7);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					float y = 0.9f + 0.8f * i, x = 3.36f + 0.16f * (float)Math.Sin(y * 0.95f);
					b.Limb(new[] { V(k * x, y, 0f), V(k * (x + 0.36f), y + 0.16f, 0f), V(k * (x + 0.46f), y + 0.42f, 0f) }, new[] { 0.10f, 0.06f, 0.008f }, 5);
				}
				b.Use(Surface.Metal);
				if (b.Middling)
				{
					b.Chain(V(k * 3.30f, 3.70f, 0f), V(k * 1.62f, 3.30f, 0f), 0.16f, b.Fine ? 0.13f : 0.24f);
					b.Chain(V(k * 3.48f, 1.7f, 0f), V(k * 2.08f, 1.65f, 0f), 0.12f, b.Fine ? 0.13f : 0.24f);
					b.Chain(V(k * 3.32f, 0.6f, 0f), V(k * 1.66f, 0.62f, 0f), 0.10f, b.Fine ? 0.13f : 0.24f);
				}
				b.Use(Surface.Stone);
				b.Worn(k > 0 ? 2.75f : -3.65f, -0.1f, -0.45f, k > 0 ? 3.65f : -2.75f, 0.30f, 0.45f, 0.03f, 0.04f, 0, Faces.Bottom);
				b.SolidBetween(k > 0 ? 2.8f : -3.6f, 0f, -0.42f, k > 0 ? 3.6f : -2.8f, 0.3f, 0.42f);
				b.SolidBetween(k > 0 ? 3.1f : -3.75f, 0.3f, -0.2f, k > 0 ? 3.75f : -3.1f, 3.0f, 0.2f);
				b.SolidBetween(k > 0 ? 1.38f : -2.9f, 0f, -0.14f, k > 0 ? 2.9f : -1.38f, 1.0f, 0.14f);
				b.SolidBetween(k > 0 ? 1.80f : -2.9f, 1.0f, -0.14f, k > 0 ? 2.9f : -1.80f, 3.1f, 0.14f);
			}
			b.SolidBetween(-1.4f, 3.75f, -0.15f, 1.4f, 4.8f, 0.15f);
			b.Mark(MarkKind.Magic, V(0f, middle, 0f), 2.4f);
		}

		private static void BoneGate(PieceBuilder b)
		{
			// Four pairs of ribs of something enormous, its backbone overhead, its skull over the way in.
			var s = new Sculptor { Floor = -0.3f, Wear = 0.012f, WearScale = 4f, Seed = 330, Blend = 0.05f };
			for (int i = 0; i < 4; i++)
			{
				float z = 0.95f - i * 0.72f, big = 1f - 0.05f * i;
				for (int k = -1; k <= 1; k += 2) s.Curve(new[] { V(k * 0.12f, 4.72f * big, z), V(k * 1.15f, 4.62f * big, z + 0.05f), V(k * 2.05f, 3.40f * big, z + 0.02f), V(k * 2.25f, 1.7f * big, z), V(k * 1.85f, -0.3f, z + 0.04f) }, new[] { 0.17f, 0.15f, 0.145f, 0.13f, 0.10f }, 4);
				// A joint of the backbone with its spine.
				s.Egg(V(0f, 4.74f * big, z), V(0.27f, 0.24f, 0.25f));
				s.Curve(new[] { V(0f, 4.85f * big, z), V(0f, 5.2f * big, z - 0.10f), V(0f, 5.5f * big, z - 0.32f) }, new[] { 0.13f, 0.09f, 0.03f }, 2);
			}
			// The skull, looking out: long snout, sockets, horns swept back.
			s.At(V(0f, 4.72f, 1.55f), V(16f, 0f, 0f));
			s.Egg(V(0f, 0.18f, -0.10f), V(0.52f, 0.42f, 0.50f), default, 0.12f);
			s.Block(V(0f, 0.02f, 0.62f), V(0.27f, 0.20f, 0.52f), 0.12f, V(6f, 0f, 0f), 0.14f);
			s.Egg(V(0f, 0.0f, 1.08f), V(0.25f, 0.17f, 0.16f), default, 0.08f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Bone(V(k * 0.28f, 0.36f, 0.42f), V(k * 0.50f, 0.26f, 0.05f), 0.08f, 0.09f, 0.08f);
				s.Bone(V(k * 0.46f, 0.04f, 0.10f), V(k * 0.27f, -0.12f, 0.55f), 0.07f, 0.06f, 0.08f);
				s.Curve(new[] { V(k * 0.40f, 0.40f, -0.15f), V(k * 0.85f, 0.78f, -0.35f), V(k * 1.25f, 0.95f, -0.10f), V(k * 1.40f, 0.92f, 0.45f) }, new[] { 0.17f, 0.14f, 0.09f, 0.02f }, 4, 0.05f);
				s.Egg(V(k * 0.36f, 0.12f, 0.30f), V(0.15f, 0.13f, 0.19f), V(0f, k * 38f, 0f), 0.03f, true);
				s.Egg(V(k * 0.10f, 0.10f, 1.18f), V(0.05f, 0.075f, 0.10f), default, 0.02f, true);
			}
			s.End();
			s.Make(b, Surface.Bone, 0.075f, 5200, 1700, 260);
			if (b.Middling)
			{
				b.Push(V(0f, 4.72f, 1.55f), V(16f, 0f, 0f));
				b.Use(Surface.Bone);
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < 6; i++) b.Round(V(k * (0.24f - 0.012f * i), -0.12f, 0.45f + 0.115f * i), V(k * (0.24f - 0.012f * i), -0.30f - (i == 4 ? 0.16f : 0f), 0.47f + 0.115f * i), 0.042f, 0.006f, 6, false, false);
				}
				b.Use(Surface.Glow);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.31f, 0.12f, 0.26f), V(0.07f, 0.07f, 0.07f), 7);
				b.Pop();
			}
			for (int i = 0; i < 4; i++)
			{
				float z = 0.95f - i * 0.72f;
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 1.82f : -2.38f, 0f, z - 0.16f, k > 0 ? 2.38f : -1.82f, 3.2f, z + 0.18f);
			}
			b.SolidBetween(-1.4f, 4.0f, -1.4f, 1.4f, 4.9f, 1.2f);
			b.SolidBetween(-0.5f, 4.2f, 1.2f, 0.5f, 5.2f, 2.7f);
			b.Mark(MarkKind.Magic, V(0f, 2.6f, 0f), 2.2f);
		}

		private static void SeaGate(PieceBuilder b)
		{
			// What the sea built on two rocks: a bow of coral, shells and starfish on it.
			StructureRandom random = new StructureRandom(331, 5u);
			var s = new Sculptor { Floor = -0.3f, Wear = 0.07f, WearScale = 2.6f, Seed = 331, Blend = 0.12f };
			const int joints = 17;
			var path = new Vector3[joints];
			var thick = new float[joints];
			for (int i = 0; i < joints; i++)
			{
				float t = i / (joints - 1f);
				path[i] = Bow(t, 1.98f, 2.5f, 4.55f) + V(0f, i == 0 || i == joints - 1 ? -0.3f : 0f, 0.12f * (float)Math.Sin(i * 1.9f));
				thick[i] = 0.34f - 0.10f * (float)Math.Sin(t * Math.PI) + 0.05f * (float)Math.Sin(i * 2.7f);
			}
			s.Limb(path, thick, 0.10f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Egg(V(k * 2.35f, -0.1f, 0f), V(0.95f, 0.62f, 0.95f), default, 0.2f);
				s.Egg(V(k * 2.95f, -0.1f, 0.45f), V(0.6f, 0.42f, 0.6f), default, 0.2f);
			}
			s.Make(b, Surface.Rock, 0.12f, 2200, 760, 140);
			// Branches of coral, forked twice.
			b.Use(Surface.Coral);
			int bushes = b.Fine ? 24 : b.Middling ? 16 : 8;
			for (int i = 0; i < bushes; i++)
			{
				float t = 0.03f + 0.94f * (i + 0.5f) / bushes;
				Vector3 at = Bow(t, 1.98f, 2.5f, 4.55f), out_ = StructureMath.Unit(V(at.x, Math.Max(0f, at.y - 2.2f) * 1.1f, 0f) + V(0f, 0.15f, 0f));
				out_ = StructureMath.Unit(out_ + V(random.Between(-0.35f, 0.35f), random.Between(0f, 0.5f), (i % 3 - 1) * 0.8f));
				float reach = random.Between(0.45f, 0.95f), r = random.Between(0.055f, 0.085f);
				Vector3 foot = at + out_ * 0.18f, fork = foot + out_ * reach * 0.5f;
				b.Limb(new[] { foot, fork }, new[] { r * 1.25f, r }, 6);
				for (int n = 0; n < (b.Middling ? 3 : 1); n++)
				{
					Vector3 way = StructureMath.Unit(out_ + V(random.Between(-0.7f, 0.7f), random.Between(-0.2f, 0.7f), random.Between(-0.6f, 0.6f))), tip = fork + way * (reach * 0.5f);
					b.Limb(new[] { fork, tip }, new[] { r * 0.9f, r * 0.6f }, 5);
					for (int m = 0; m < 2 && b.Fine && n < 2; m++)
					{
						Vector3 end = tip + StructureMath.Unit(way + V(random.Between(-0.7f, 0.7f), random.Between(-0.1f, 0.6f), random.Between(-0.6f, 0.6f))) * (reach * 0.26f);
						b.Limb(new[] { tip, end }, new[] { r * 0.58f, r * 0.42f }, 5);
					}
				}
			}
			b.Use(Surface.Bone);
			for (int i = 0; i < 10 && b.Middling; i++)
			{
				// Fans of shell on the face.
				float t = 0.06f + 0.88f * i / 9f;
				Vector3 at = Bow(t, 1.98f, 2.5f, 4.55f) + V(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 0.27f);
				b.Push(at, V(0f, i % 2 == 0 ? 0f : 180f, random.Between(-50f, 50f)));
				for (int rib = -2; rib <= 2; rib++)
				{
					StructureMath.SinCos(rib * 27f, out float sn, out float cs);
					b.Limb(new[] { V(0f, -0.10f, 0.04f), V(sn * 0.13f, -0.10f + cs * 0.15f, 0.09f), V(sn * 0.22f, -0.10f + cs * 0.27f, 0.05f) }, new[] { 0.022f, 0.040f, 0.030f }, 5);
				}
				b.Pop();
			}
			b.Use(Swatch.Red);
			for (int i = 0; i < 4 && b.Fine; i++)
			{
				float t = 0.13f + 0.24f * i;
				b.Push(Bow(t, 1.98f, 2.5f, 4.55f) + V(0f, 0.05f, 0.34f), V(0f, 0f, i * 31f));
				b.Extrude(MonumentsParts.Star(5, 0.17f, 0.06f), -0.03f, 0.035f, 0.015f, -1, false);
				b.Pop();
			}
			b.Use(Surface.Glow);
			for (int i = 0; i < 9 && b.Middling; i++) b.Ball(Bow(0.05f + 0.9f * i / 8f, 1.78f, 2.4f, 4.32f) + V(0f, 0f, i % 2 == 0 ? 0.14f : -0.14f), V(0.075f), 7);
			SidePosts(b, 1.62f, 3.3f, 1.7f, 0.7f);
			SidePosts(b, 1.62f, 2.42f, 3.1f, 0.36f);
			b.SolidBetween(-1.4f, 4.15f, -0.3f, 1.4f, 4.9f, 0.3f);
			b.Mark(MarkKind.Magic, V(0f, 2.4f, 0f), 2.0f);
		}

		private static void GeodeGate(PieceBuilder b)
		{
			// A shell of grey rock broken open; inside, all round the way, crystals point at whoever comes through.
			var s = new Sculptor { Floor = -0.3f, Wear = 0.20f, WearScale = 1.05f, Seed = 335, Blend = 0.25f };
			const float half = 2.35f, spring = 2.35f, top = 5.0f;
			for (int i = 0; i < 22; i++)
			{
				float t0 = i / 22f, t1 = (i + 1) / 22f;
				Vector3 a = Bow(t0, half, spring, top), c = Bow(t1, half, spring, top);
				if (i == 0) a.y = -0.4f;
				if (i == 21) c.y = -0.4f;
				for (int k = -1; k <= 1; k += 2) s.Bone(a + V(0f, 0f, k * 0.34f), c + V(0f, 0f, k * 0.34f), 0.47f, 0.47f, 0.2f);
			}
			for (int k = -1; k <= 1; k += 2) s.Egg(V(k * 2.8f, -0.1f, 0f), V(1.05f, 0.75f, 1.2f));
			s.Make(b, Surface.Rock, 0.17f, 2600, 900, 170);
			StructureRandom random = new StructureRandom(335, 5u);
			b.Use(Surface.Crystal);
			int around = b.Fine ? 34 : b.Middling ? 24 : 14, rows = b.Middling ? 3 : 1;
			for (int row = 0; row < rows; row++)
			{
				for (int i = 0; i < around; i++)
				{
					float t = 0.03f + 0.94f * (i + 0.5f * (row % 2)) / (around - 1f);
					Vector3 at = Bow(t, half - 0.28f, spring, top - 0.28f), in_ = at.y < spring ? V(-Math.Sign(at.x), 0.35f, 0f) : StructureMath.Unit(V(0f, spring * 0.9f, 0f) - at);
					float z = rows == 1 ? 0f : (row - 1) * 0.36f, length = random.Between(0.26f, 0.62f) * (at.y < spring ? 0.8f : 1f);
					in_ = StructureMath.Unit(in_ + V(random.Between(-0.35f, 0.35f), random.Between(-0.3f, 0.3f), (row - 1) * 0.45f + random.Between(-0.25f, 0.25f)));
					CaveParts.CrystalAt(b, at + V(0f, 0f, z), in_, length + 0.1f, random.Between(0.07f, 0.14f));
				}
			}
			SidePosts(b, 1.72f, 2.85f, 3.2f, 0.72f);
			SidePosts(b, 1.75f, 3.5f, 0.55f, 0.85f);
			b.SolidBetween(-1.6f, 4.35f, -0.7f, 1.6f, 5.4f, 0.7f);
			b.Mark(MarkKind.Magic, V(0f, 2.5f, 0f), 2.4f);
		}

		private static void FairyRing(PieceBuilder b)
		{
			// Mushrooms in a ring 4.6 m across, darker grass inside it, small flowers between them.
			StructureRandom random = b.Random;
			b.Use(Surface.Moss);
			b.Lathe(Vector3.zero, new[] { new Vector2(2.75f, -0.06f), new Vector2(2.35f, 0.07f), new Vector2(2.0f, 0.03f), new Vector2(0f, 0.02f) }, b.Sides(26), 0f, 360f, 60f);
			for (int i = 0; i < 21; i++)
			{
				float a = i * 360f / 21f + random.Between(-4f, 4f), r = 2.3f + random.Between(-0.10f, 0.12f), size = random.Between(0.09f, 0.20f) * (i % 5 == 0 ? 1.25f : 1f);
				StructureMath.SinCos(a, out float s, out float c);
				CaveParts.Cap(b, V(s * r, 0.02f, c * r), V(s * 0.04f, 0f, c * 0.04f), size * random.Between(1.3f, 2.1f), size, 0.75f, i % 3 == 1 || !b.Middling);
			}
			for (int i = 0; i < 46 && b.Fine; i++)
			{
				float a = random.Between(0f, 360f), r = random.Between(1.7f, 2.75f);
				StructureMath.SinCos(a, out float s, out float c);
				Vector3 at = V(s * r, 0.03f, c * r);
				b.Use(Swatch.Leaf);
				Vector3 lean = V(random.Between(-0.05f, 0.05f), random.Between(0.13f, 0.28f), random.Between(-0.05f, 0.05f));
				b.Beam(at, at + lean, 0.012f, 0.006f, V(0f, 0f, 1f), 0f);
				if (i % 2 == 1) continue;
				b.Use(random.Pick(Swatch.FlowerWhite, Swatch.FlowerPink, Swatch.FlowerYellow, Swatch.Blue));
				b.Ball(at + lean, V(0.035f, 0.022f, 0.035f), 5);
			}
			b.Mark(MarkKind.Magic, V(0f, 0.6f, 0f), 1.6f);
		}

		private static void WithyHoop(PieceBuilder b)
		{
			// Five withies stuck into the ground on both sides, bent over and wound together, with flowers and ribbons tied in.
			StructureRandom random = new StructureRandom(344, 5u);
			b.Use(Surface.Timber);
			int steps = b.Fine ? 40 : b.Middling ? 20 : 10;
			for (int strand = 0; strand < 5; strand++)
			{
				var path = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps, wide = 0.10f + 0.10f * (float)Math.Pow(Math.Abs(t * 2f - 1f), 6.0);
					StructureMath.SinCos(strand * 72f + t * 900f, out float s, out float c);
					Vector3 p = Bow(t, 1.62f, 2.45f, 4.25f), out_ = StructureMath.Unit(V(p.x, Math.Max(0f, p.y - 2.3f), 0f) + V(1e-3f, 0f, 0f));
					path.Add(p + out_ * (c * wide) + V(0f, i == 0 || i == steps ? -0.2f : 0f, s * wide));
				}
				b.Tube(path, 0.036f, b.Fine ? 6 : 4);
			}
			for (int i = 0; i < (b.Fine ? 46 : b.Middling ? 22 : 8); i++)
			{
				float t = random.Between(0.06f, 0.94f);
				Vector3 p = Bow(t, 1.62f, 2.45f, 4.25f) + V(random.Between(-0.12f, 0.12f), random.Between(-0.1f, 0.1f), random.Between(-0.16f, 0.16f));
				if (i % 3 != 0 || !b.Middling)
				{
					b.Use(Surface.Leaves);
					b.Boulder(p, V(0.17f, 0.13f, 0.15f), 0.7f, 4);
				}
				else
				{
					b.Use(random.Pick(Swatch.FlowerWhite, Swatch.FlowerPink, Swatch.FlowerYellow));
					for (int petal = 0; petal < 5; petal++)
					{
						StructureMath.SinCos(petal * 72f, out float s, out float c);
						b.Ball(p + V(s * 0.05f, c * 0.05f, p.z >= 0f ? 0.13f : -0.13f), V(0.035f, 0.035f, 0.014f), 5);
					}
				}
			}
			for (int i = 0; i < 6 && b.Middling; i++)
			{
				Vector3 p = Bow(0.22f + 0.112f * i, 1.72f, 2.45f, 4.25f) + V(0f, 0f, 0.13f);
				b.Use(random.Pick(Swatch.Red, Swatch.Purple, Swatch.Blue, Swatch.Cream));
				float long_ = random.Between(0.4f, 0.8f);
				b.Plank(new[] { p - V(0.035f, 0f, 0f), p + V(-0.02f, -long_ * 0.5f, 0.05f), p + V(-0.05f, -long_, 0f) }, new[] { p + V(0.035f, 0f, 0f), p + V(0.05f, -long_ * 0.5f, 0.05f), p + V(0.02f, -long_, 0f) }, 0.005f);
			}
			SidePosts(b, 1.44f, 1.80f, 3.0f, 0.18f);
			b.Mark(MarkKind.Magic, V(0f, 2.2f, 0f), 1.6f);
		}
	}
}
