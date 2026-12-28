using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Rings that stand, rings on the floor, and what belongs to them.</summary>
	internal static partial class PortalsParts
	{
		private const float Inner = 1.95f, Outer = 2.62f;

		private static void Rings(List<BuiltinPiece> list)
		{
			list.Add(PortalsPart.StoneRing, Facing.Any, "Portal Ring Stone", b => { StandingRing(b, 0); RingSolids(b); }).Ruin = b => { StandingRing(b, 0); RingSolids(b); Snapped.Above(b, 3.3f, 0.5f, 90f, 0.15f); };
			list.Add(PortalsPart.StoneRing, Facing.Any, "Portal Ring Banded", b => { StandingRing(b, 1); RingSolids(b); }, 0.8f).Ruin = b => { StandingRing(b, 1); RingSolids(b); Snapped.Above(b, 3.1f, 0.6f, -90f, 0.15f); };
			list.Add(PortalsPart.RingCradle, Facing.Any, "Portal Ring Cradle", Cradle);
			list.Add(PortalsPart.GearRing, Facing.Any, "Portal Ring Clockwork", GearRing).Ruin = b => { GearRing(b); Snapped.Above(b, 3.4f, 0.5f, 90f, 0.12f); };
			list.Add(PortalsPart.Gear, Facing.Any, "Great Gear", GreatGear);
			list.Add(PortalsPart.SunkenRing, Facing.Any, "Portal Ring Sunken", SunkenRing);
			list.Add(PortalsPart.FloorCircle, Facing.Any, "Summoning Circle", FloorCircle);
			list.Add(PortalsPart.WellMouth, Facing.Any, "World Well", WellMouth);
			list.Add(PortalsPart.DialStone, Facing.Any, "Dial Stone", DialStone);
			list.Add(PortalsPart.StormSpire, Facing.Any, "Storm Spire", StormSpire).Ruin = b => { StormSpire(b); Snapped.Above(b, 2.2f, 0.5f, 40f, 0.06f); };
			list.Add(PortalsPart.ClawPost, Facing.Any, "Claw Post", ClawPost).Ruin = b => { ClawPost(b); Snapped.Above(b, 2.4f, 0.6f, 40f, 0.05f); };
			list.Add(PortalsPart.RuneSlab, Facing.Any, "Threshold Of Signs", b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-1.38f, -0.1f, -0.34f, 1.38f, 0.07f, 0.34f, 0.01f, 0.02f, 0, Faces.Bottom);
				b.Use(Surface.Glow);
				b.Push(V(0f, 0.071f, 0f), V(-90f, 0f, 0f));
				for (int i = 0; i < 7 && b.Middling; i++) Glyph(b, V(-1.08f + i * 0.36f, 0f, 0f), 0.32f, i * 3 + 2, 0.035f);
				b.Pop();
			});
		}

		/// <summary>A point of a ring that stands: degrees from the top towards +x.</summary>
		private static Vector3 OnRing(float degrees, float radius, float z)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return V(s * radius, c * radius, z);
		}

		/// <summary>One stone of a standing ring round the present middle.</summary>
		private static void Block(PieceBuilder b, float from, float to, float r0, float r1, float z, float bevel)
		{
			b.Hexa(new[] { OnRing(from, r0, -z), OnRing(to, r0, -z), OnRing(from, r1, -z), OnRing(to, r1, -z), OnRing(from, r0, z), OnRing(to, r0, z), OnRing(from, r1, z), OnRing(to, r1, z) }, bevel, 0);
		}

		private static void StandingRing(PieceBuilder b, int kind, bool broken = false)
		{
			b.Push(V(0f, RingMiddle, 0f));
			RingStones(b, kind, broken);
			b.Pop();
			if (!broken) b.Mark(MarkKind.Magic, V(0f, RingMiddle, 0f), 2.4f);
		}

		/// <summary>The stones, bands and signs of a ring round the present middle.</summary>
		private static void RingStones(PieceBuilder b, int kind, bool broken)
		{
			int stones = kind == 0 ? 18 : 12, seen = b.Fine ? stones : b.Middling ? stones : stones;
			float each = 360f / stones;
			StructureRandom random = b.Random;
			for (int i = 0; i < seen; i++)
			{
				if (broken && (i == 2 || i == 3 || i == 4 || i == stones - 4)) continue;
				float gap = b.Fine ? 0.35f : 0f, a0 = i * each - each * 0.5f + gap, a1 = a0 + each - gap * 2f;
				bool raised = kind == 1 && i % 2 == 0;
				b.Use(Surface.Carved);
				Block(b, a0, a1, Inner + 0.10f, raised ? Outer + 0.08f : Outer + (broken ? random.Between(-0.05f, 0.02f) : 0f), raised ? 0.36f : 0.31f, b.Fine ? 0.025f : 0f);
				if (!b.Middling) continue;
				for (int face = 0; face < 2; face++)
				{
					b.Push(Vector3.zero, V(0f, face * 180f, 0f));
					b.Push(OnRing((face == 0 ? 1f : -1f) * (a0 + a1) * 0.5f, (Inner + Outer) * 0.5f + 0.07f, (raised ? 0.36f : 0.31f) + 0.001f), V(0f, 0f, -(face == 0 ? 1f : -1f) * (a0 + a1) * 0.5f));
					b.Use(Surface.Glow);
					if (kind == 1 && raised) SacredParts.Sign(b, Vector3.zero, i / 2, 0.17f, 0.025f);
					else Glyph(b, Vector3.zero, 0.33f, i * 3 + kind + face * 5, 0.038f);
					b.Pop();
					b.Pop();
				}
			}
			// The inner band, of metal: what the light runs along.
			int sides = b.Fine ? 40 : b.Middling ? 27 : 30;
			float from = broken ? 72f : 0f, to = broken ? 72f + 288f : 360f;
			b.Use(kind == 0 ? Surface.Copper : Surface.Gilded);
			b.Push(Vector3.zero, V(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(Inner + 0.12f, -0.36f), new Vector2(Inner, -0.36f), new Vector2(Inner, -0.10f), new Vector2(Inner + 0.05f, -0.08f), new Vector2(Inner + 0.05f, 0.08f), new Vector2(Inner, 0.10f), new Vector2(Inner, 0.36f), new Vector2(Inner + 0.12f, 0.36f) }.Reverse_(), sides, from, to, 30f);
			b.Use(Surface.Glow);
			b.Lathe(Vector3.zero, new[] { new Vector2(Inner + 0.045f, 0.07f), new Vector2(Inner + 0.045f, -0.07f) }, sides, from, to, 60f);
			b.Pop();
			if (kind != 1) return;
			// Clamps over every other joint.
			b.Use(Surface.Metal);
			for (int i = 0; i < 6 && b.Middling; i++) Block(b, i * 60f + 42f, i * 60f + 48f, Inner + 0.02f, Outer + 0.05f, 0.345f, 0.012f);
		}

		/// <summary>Boxes that follow a standing ring: slices, one to each side.</summary>
		private static void RingSolids(PieceBuilder b, float outer = Outer, float deep = 0.32f)
		{
			const float step = 0.55f;
			for (float y = -1.98f; y < outer - 0.05f; y += step)
			{
				float a = y, c = Math.Min(outer, y + step), near = Math.Max(Math.Abs(a), Math.Abs(c)), far = a * c < 0f ? 0f : Math.Min(Math.Abs(a), Math.Abs(c));
				float x0 = (float)Math.Sqrt(Math.Max(0f, Inner * Inner - near * near)), x1 = (float)Math.Sqrt(Math.Max(0f, outer * outer - far * far));
				// The opening counts more than the ring's edge: a box never stands into it at the height of a body.
				if (y < 0.8f) x0 = Math.Max(x0, (float)Math.Sqrt(Math.Max(0f, Inner * Inner - far * far)) - 0.22f);
				if (x0 < 0.3f)
				{
					b.SolidBetween(-x1, RingMiddle + a, -deep, x1, RingMiddle + c, deep);
					continue;
				}
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? x0 : -x1, RingMiddle + a, -deep, k > 0 ? x1 : -x0, RingMiddle + c, deep);
			}
		}

		private static void Cradle(PieceBuilder b)
		{
			// Two shoulders of stone that hold the ring at its sides. Stands on the platform, the platform's top at y = 0.
			float middle = RingMiddle - RingFloor;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Use(Surface.Carved);
				float X(float x) => k * x;
				b.Worn(Math.Min(X(1.72f), X(3.35f)), 0f, -0.86f, Math.Max(X(1.72f), X(3.35f)), 0.32f, 0.86f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.Worn(Math.Min(X(1.98f), X(3.22f)), 0.32f, -0.70f, Math.Max(X(1.98f), X(3.22f)), 0.86f, 0.70f, 0.015f, 0.03f, 0);
				b.Worn(Math.Min(X(2.30f), X(3.12f)), 0.86f, -0.60f, Math.Max(X(2.30f), X(3.12f)), 1.62f, 0.60f, 0.015f, 0.03f, 0);
				// The claws over the ring, in front and behind.
				for (int face = -1; face <= 1; face += 2)
				{
					b.Hexa(Order(k, face, new[] { V(2.52f, 1.60f, 0.38f), V(3.06f, 1.60f, 0.38f), V(2.42f, middle + 0.42f, 0.38f), V(2.86f, middle + 0.62f, 0.38f), V(2.52f, 1.60f, 0.62f), V(3.06f, 1.60f, 0.62f), V(2.42f, middle + 0.42f, 0.50f), V(2.86f, middle + 0.62f, 0.50f) }), 0.03f, 1);
				}
				b.Hexa(Order(k, 1, new[] { V(2.68f, 1.60f, -0.40f), V(3.06f, 1.60f, -0.40f), V(2.68f, middle + 0.30f, -0.40f), V(2.90f, middle + 0.62f, -0.40f), V(2.68f, 1.60f, 0.40f), V(3.06f, 1.60f, 0.40f), V(2.68f, middle + 0.30f, 0.40f), V(2.90f, middle + 0.62f, 0.40f) }), 0.03f, 1);
				b.Use(Surface.Metal);
				for (int face = -1; face <= 1 && b.Middling; face += 2) b.Ball(V(k * 2.70f, 1.98f, face * 0.58f), V(0.09f, 0.09f, 0.05f), 8);
				b.Use(Surface.Crystal);
				for (int face = -1; face <= 1; face += 2) b.Ball(V(k * 2.62f, 1.22f, face * 0.60f), V(0.15f, 0.20f, 0.07f), 10);
				b.SolidBetween(Math.Min(X(1.74f), X(3.33f)), 0f, -0.84f, Math.Max(X(1.74f), X(3.33f)), 0.5f, 0.84f);
				b.SolidBetween(Math.Min(X(2.0f), X(3.2f)), 0.5f, -0.68f, Math.Max(X(2.0f), X(3.2f)), 0.9f, 0.68f);
				b.SolidBetween(Math.Min(X(2.32f), X(3.1f)), 0.9f, -0.58f, Math.Max(X(2.32f), X(3.1f)), 2.4f, 0.58f);
			}
		}

		/// <summary>Eight corners given for the +x, +z side, mirrored to the side wanted and put back in their order.</summary>
		private static Vector3[] Order(int x, int z, Vector3[] c)
		{
			var to = new Vector3[8];
			for (int i = 0; i < 8; i++)
			{
				int from = i;
				if (x < 0) from ^= 1;
				if (z < 0) from ^= 4;
				Vector3 p = c[from];
				to[i] = V(p.x * x, p.y, p.z * z);
			}
			return to;
		}

		private static void Teeth(PieceBuilder b, int count, float r0, float r1, float z, float share)
		{
			for (int i = 0; i < count; i++)
			{
				float a = i * 360f / count, w = 180f / count * share;
				b.Hexa(new[] { OnRing(a - w, r0, -z), OnRing(a + w, r0, -z), OnRing(a - w * 0.62f, r1, -z), OnRing(a + w * 0.62f, r1, -z), OnRing(a - w, r0, z), OnRing(a + w, r0, z), OnRing(a - w * 0.62f, r1, z), OnRing(a + w * 0.62f, r1, z) }, b.Fine ? 0.012f : 0f, 0, Faces.Bottom);
			}
		}

		private static void GearRing(PieceBuilder b)
		{
			// The still part of the machine: a toothed ring of iron and brass, its rivets, pipes and two bearing blocks.
			b.Push(V(0f, RingMiddle, 0f));
			int sides = b.Fine ? 48 : b.Middling ? 30 : 33;
			b.Push(Vector3.zero, V(90f, 0f, 0f));
			b.Use(Surface.Metal);
			b.Lathe(Vector3.zero, new[] { new Vector2(Inner + 0.02f, -0.26f), new Vector2(2.42f, -0.26f), new Vector2(2.42f, 0.26f), new Vector2(Inner + 0.02f, 0.26f), new Vector2(Inner + 0.02f, -0.26f) }, sides, 0f, 360f, 30f);
			b.Use(Surface.Gilded);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Lathe(Vector3.zero, k > 0
					? new[] { new Vector2(Inner - 0.02f, 0.20f), new Vector2(Inner - 0.02f, 0.33f), new Vector2(Inner + 0.13f, 0.33f), new Vector2(Inner + 0.13f, 0.20f) }.Reverse_()
					: new[] { new Vector2(Inner - 0.02f, -0.33f), new Vector2(Inner - 0.02f, -0.20f), new Vector2(Inner + 0.13f, -0.20f), new Vector2(Inner + 0.13f, -0.33f), new Vector2(Inner - 0.02f, -0.33f) }.Reverse_(), sides, 0f, 360f, 30f);
			}
			b.Use(Surface.Glow);
			b.Lathe(Vector3.zero, new[] { new Vector2(Inner + 0.01f, 0.12f), new Vector2(Inner + 0.01f, -0.12f) }, sides, 0f, 360f, 60f);
			b.Pop();
			b.Use(Surface.Metal);
			Teeth(b, b.Fine ? 40 : b.Middling ? 40 : 20, 2.40f, 2.62f, 0.20f, 0.9f);
			for (int face = 0; face < 2 && b.Middling; face++)
			{
				b.Push(Vector3.zero, V(0f, face * 180f, 0f));
				b.Use(Surface.Gilded);
				for (int i = 0; i < 24 && b.Fine; i++) b.Ball(OnRing(i * 15f + 7.5f, 2.34f, 0.26f), V(0.035f, 0.035f, 0.022f), 6);
				// Plates that carry the signs.
				for (int i = 0; i < 12; i++)
				{
					Block(b, i * 30f - 7f, i * 30f + 7f, Inner + 0.13f, 2.29f, 0.285f, 0.01f);
				}
				b.Use(Surface.Glow);
				for (int i = 0; i < 12; i++)
				{
					b.Push(OnRing(i * 30f, 2.18f, 0.286f), V(0f, 0f, -i * 30f));
					Glyph(b, Vector3.zero, 0.17f, i * 5 + face, 0.024f);
					b.Pop();
				}
				b.Pop();
			}
			b.Pop();
			for (int k = -1; k <= 1; k += 2)
			{
				b.Use(Surface.Metal);
				b.Hexa(Order(k, 1, new[] { V(1.70f, RingFloor, -0.55f), V(3.30f, RingFloor, -0.55f), V(2.30f, RingMiddle - 0.35f, -0.34f), V(2.90f, RingMiddle - 0.35f, -0.34f), V(1.70f, RingFloor, 0.55f), V(3.30f, RingFloor, 0.55f), V(2.30f, RingMiddle - 0.35f, 0.34f), V(2.90f, RingMiddle - 0.35f, 0.34f) }), 0.03f, 1, Faces.Bottom);
				b.Use(Surface.Gilded);
				b.Box(k > 0 ? 2.24f : -2.96f, RingMiddle - 0.36f, -0.42f, k > 0 ? 2.96f : -2.24f, RingMiddle + 0.34f, 0.42f, 0.06f, 1);
				// The axle a great gear turns on.
				b.Use(Surface.Metal);
				b.Round(V(k * 3.30f, RingMiddle - 0.02f, -0.62f), V(k * 3.30f, RingMiddle - 0.02f, 0.62f), 0.09f, 0.09f, 10);
				b.Box(k > 0 ? 2.90f : -3.42f, RingMiddle - 0.14f, -0.28f, k > 0 ? 3.42f : -2.90f, RingMiddle + 0.10f, 0.28f, 0.03f, 0);
				b.Use(Surface.Copper);
				for (int i = 0; i < 2 && b.Middling; i++) b.Tube(Smooth(new[] { V(k * (3.05f + i * 0.17f), RingFloor, 0.62f), V(k * (3.0f + i * 0.17f), RingFloor + 0.8f, 0.60f), V(k * (2.72f + i * 0.10f), RingFloor + 1.35f, 0.52f), V(k * (2.66f + i * 0.08f), RingMiddle - 0.30f, 0.40f) }, b.Fine ? 4 : 2), 0.05f, 7);
				b.SolidBetween(k > 0 ? 1.95f : -3.1f, RingFloor, -0.48f, k > 0 ? 3.1f : -1.95f, RingFloor + 1.2f, 0.48f);
			}
			RingSolids(b, 2.62f, 0.26f);
			b.Mark(MarkKind.Magic, V(0f, RingMiddle, 0f), 2.4f);
		}

		private static Vector2[] Reverse_(this Vector2[] line)
		{
			Array.Reverse(line);
			return line;
		}

		private static void GreatGear(PieceBuilder b)
		{
			// Turns about z; 1.9 m across. Spokes, a hub, teeth.
			int sides = b.Fine ? 32 : b.Middling ? 24 : 27;
			b.Use(Surface.Gilded);
			b.Push(Vector3.zero, V(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(0.64f, -0.07f), new Vector2(0.84f, -0.07f), new Vector2(0.84f, 0.07f), new Vector2(0.64f, 0.07f), new Vector2(0.64f, -0.07f) }, sides, 0f, 360f, 30f);
			b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.12f), new Vector2(0.20f, -0.12f), new Vector2(0.22f, -0.07f), new Vector2(0.22f, 0.07f), new Vector2(0.20f, 0.12f), new Vector2(0f, 0.12f) }, b.Fine ? 14 : 8, 0f, 360f, 30f);
			b.Pop();
			for (int i = 0; i < 6; i++) b.Beam(OnRing(i * 60f, 0.18f, 0f), OnRing(i * 60f, 0.67f, 0f), 0.10f, 0.08f, V(0f, 0f, 1f), 0.012f);
			Teeth(b, b.Middling ? 20 : 10, 0.82f, 0.98f, 0.065f, 0.9f);
		}

		private static void SunkenRing(PieceBuilder b)
		{
			// It fell half into the ground long ago. Stones are missing; there is still room under what stands.
			b.Push(V(0f, 1.35f, 0f), V(-7f, 0f, -9f));
			RingStones(b, 0, true);
			b.Pop();
			StructureRandom random = b.Random;
			b.Use(Surface.Carved);
			b.Push(V(2.9f, 0.18f, 1.2f), V(24f, 40f, 62f));
			b.Worn(-0.42f, -0.31f, -0.31f, 0.42f, 0.31f, 0.31f, 0.03f, 0.04f);
			b.Pop();
			b.Push(V(1.9f, 0.10f, 2.2f), V(-12f, 110f, 14f));
			b.Worn(-0.42f, -0.31f, -0.31f, 0.42f, 0.31f, 0.31f, 0.03f, 0.04f);
			b.Pop();
			b.Use(Surface.Moss);
			b.Drift(1.2f, -1.2f, 3.6f, 1.3f, -0.05f, 0.55f, b.Fine ? 8 : 4);
			b.Drift(-3.5f, -1.1f, -1.3f, 1.2f, -0.05f, 0.45f, b.Fine ? 8 : 4);
			for (int i = 0; i < 12 && b.Middling; i++)
			{
				float a = random.Between(-150f, 20f);
				Vector3 at = V(0f, 1.35f, 0f) + OnRing(a, Outer - 0.05f, random.Between(-0.2f, 0.2f));
				if (at.y > 0.4f) b.Boulder(at, V(0.26f, 0.12f, 0.24f), 0.5f, b.Fine ? 5 : 3);
			}
			b.Use(Surface.Leaves);
			for (int i = 0; i < 9 && b.Fine; i++)
			{
				float a = -120f + i * 13f;
				Vector3 at = V(-0.05f, 1.35f, 0f) + OnRing(a, Outer - 0.10f, 0.33f + 0.03f * (i % 2));
				if (at.y > 0.3f) b.Boulder(at, V(0.17f, 0.26f, 0.07f), 0.6f, 4);
			}
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 1.95f : -2.55f, 0f, -0.42f, k > 0 ? 2.55f : -1.95f, k > 0 ? 1.7f : 2.4f, 0.42f);
			b.SolidBetween(-1.9f, 2.75f, -0.5f, 0.6f, 3.9f, 0.2f);
			b.SolidBetween(2.5f, 0f, 0.8f, 3.3f, 0.5f, 1.6f);
			b.SolidBetween(1.5f, 0f, 1.85f, 2.3f, 0.45f, 2.55f);
			b.Mark(MarkKind.Magic, V(0f, 1.6f, 0f), 1.4f);
		}

		private static void FloorCircle(PieceBuilder b)
		{
			// Rings of stone let into the ground, 5.8 m across, signs burning between them and a star over all.
			int sides = b.Fine ? 48 : b.Middling ? 30 : 33;
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(2.92f, -0.1f), new Vector2(2.92f, 0.035f), new Vector2(2.88f, 0.05f), new Vector2(2.20f, 0.05f), new Vector2(2.18f, 0.03f) }, sides, 0f, 360f, 30f);
			b.Lathe(Vector3.zero, new[] { new Vector2(1.10f, 0.03f), new Vector2(1.08f, 0.05f), new Vector2(0f, 0.05f) }, sides, 0f, 360f, 30f);
			b.Use(Surface.Obsidian);
			b.Lathe(Vector3.zero, new[] { new Vector2(2.19f, 0.032f), new Vector2(1.09f, 0.032f) }, sides, 0f, 360f, 30f);
			b.Use(Surface.Glow);
			foreach (float r in new[] { 2.80f, 2.26f, 1.02f }) b.Lathe(Vector3.zero, new[] { new Vector2(r + 0.022f, 0.048f), new Vector2(r + 0.014f, 0.058f), new Vector2(r - 0.014f, 0.058f), new Vector2(r - 0.022f, 0.048f) }, sides, 0f, 360f, 80f);
			b.Push(V(0f, 0f, 0f), V(-90f, 0f, 0f));
			// Two triangles between the inner and the outer ring.
			b.Push(V(0f, 0f, 0.036f));
			for (int i = 0; i < 6; i++) MonumentsParts.Stroke(b, OnRing(i * 60f, 2.17f, 0f), OnRing(i * 60f + 120f, 2.17f, 0f), 0.045f, 0.022f);
			b.Pop();
			b.Push(V(0f, 0f, 0.05f));
			for (int i = 0; i < 18 && b.Middling; i++)
			{
				b.Push(OnRing(i * 20f + 10f, 2.53f, 0f), V(0f, 0f, -i * 20f - 10f));
				Glyph(b, Vector3.zero, 0.34f, i * 3 + 1, 0.036f);
				b.Pop();
			}
			SacredParts.Sign(b, Vector3.zero, 4, 0.72f, 0.012f);
			b.Pop();
			b.Pop();
			b.Mark(MarkKind.Magic, V(0f, 0.6f, 0f), 1.8f);
		}

		private static void WellMouth(PieceBuilder b)
		{
			// A wide low rim round a floor that is not there: black glass with light turning in it.
			int stones = b.Fine ? 20 : b.Middling ? 14 : 8;
			b.Use(Surface.Carved);
			float each = 360f / stones;
			for (int i = 0; i < stones; i++)
			{
				float a0 = i * each, a1 = a0 + each - (b.Fine ? 0.5f : 0f);
				StructureMath.SinCos(a0, out float s0, out float c0);
				StructureMath.SinCos(a1, out float s1, out float c1);
				Vector3 P(float s, float c, float r, float y) => V(s * r, y, c * r);
				float up = 0.40f;
				b.Hexa(new[] { P(s1, c1, 1.72f, -0.1f), P(s0, c0, 1.72f, -0.1f), P(s1, c1, 1.70f, up), P(s0, c0, 1.70f, up), P(s1, c1, 2.34f, -0.1f), P(s0, c0, 2.34f, -0.1f), P(s1, c1, 2.28f, up), P(s0, c0, 2.28f, up) }, 0.025f, 0, Faces.Bottom);
			}
			b.Use(Surface.Obsidian);
			b.Lathe(Vector3.zero, new[] { new Vector2(1.75f, 0.30f), new Vector2(1.55f, 0.20f), new Vector2(0.9f, 0.13f), new Vector2(0f, 0.09f) }, b.Sides(28), 0f, 360f, 60f);
			b.Use(Surface.Glow);
			// Three arms of a spiral, thinning towards the middle.
			for (int arm = 0; arm < 3; arm++)
			{
				int steps = b.Fine ? 18 : b.Middling ? 10 : 5;
				var in_ = new Vector3[steps + 1];
				var out_ = new Vector3[steps + 1];
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps, r = 1.58f * (1f - t) + 0.06f, w = 0.15f * (1f - t) + 0.02f, y = 0.09f + 0.115f * r * r / 2.4f + 0.018f;
					StructureMath.SinCos(arm * 120f + t * 300f, out float s, out float c);
					in_[i] = V(s * (r - w), y - 0.004f, c * (r - w));
					out_[i] = V(s * r, y, c * r);
				}
				for (int i = 0; i < steps; i++) b.Quad(out_[i], out_[i + 1], in_[i + 1], in_[i]);
			}
			b.Push(V(0f, 0.401f, 0f), V(-90f, 0f, 0f));
			for (int i = 0; i < 14 && b.Middling; i++)
			{
				b.Push(OnRing(i * 360f / 14f, 1.99f, 0f), V(0f, 0f, -i * 360f / 14f));
				Glyph(b, Vector3.zero, 0.30f, i * 5 + 2, 0.034f);
				b.Pop();
			}
			b.Pop();
			for (int i = 0; i < 12; i++)
			{
				StructureMath.SinCos(i * 30f, out float s, out float c);
				b.Solid(V(s * 2.0f, 0.2f, c * 2.0f), V(1.10f, 0.40f, 0.60f), 0f, i * 30f);
			}
			b.SolidBetween(-1.3f, -0.05f, -1.3f, 1.3f, 0.18f, 1.3f);
			b.Mark(MarkKind.Magic, V(0f, 0.8f, 0f), 2.0f);
		}

		private static void DialStone(PieceBuilder b)
		{
			// Where the way is set: a sloping round table of rings with signs, on a fluted foot.
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.48f, -0.05f), new Vector2(0.48f, 0.10f), new Vector2(0.40f, 0.16f), new Vector2(0.26f, 0.22f), new Vector2(0.20f, 0.40f), new Vector2(0.20f, 0.62f), new Vector2(0.34f, 0.80f), new Vector2(0f, 0.80f) }, 14, 0f, 360f, 35f);
			b.Push(V(0f, 0.90f, 0f), V(-24f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(0.10f, -0.20f), new Vector2(0.56f, -0.06f), new Vector2(0.62f, 0f), new Vector2(0.62f, 0.06f), new Vector2(0.58f, 0.09f), new Vector2(0.40f, 0.09f), new Vector2(0.40f, 0.06f), new Vector2(0f, 0.06f) }, b.Sides(26), 0f, 360f, 30f);
			b.Use(Surface.Gilded);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.37f, 0.055f), new Vector2(0.36f, 0.10f), new Vector2(0.23f, 0.10f), new Vector2(0.22f, 0.055f) }, b.Sides(22), 0f, 360f, 30f);
			b.Use(Surface.Crystal);
			b.Ball(V(0f, 0.07f, 0f), V(0.14f, 0.10f, 0.14f), 10);
			b.Use(Surface.Glow);
			b.Push(V(0f, 0.09f, 0f), V(-90f, 0f, 0f));
			for (int i = 0; i < 12 && b.Middling; i++)
			{
				b.Push(OnRing(i * 30f, 0.49f, 0.001f), V(0f, 0f, -i * 30f));
				Glyph(b, Vector3.zero, 0.13f, i * 7 + 3, 0.018f);
				b.Pop();
			}
			b.Pop();
			b.Pop();
			b.Mark(MarkKind.Magic, V(0f, 1.15f, 0.05f), 0.5f);
			b.SolidBetween(-0.42f, 0f, -0.42f, 0.42f, 1.05f, 0.42f);
		}

		private static void StormSpire(PieceBuilder b)
		{
			// A stone needle wound with copper, a crystal held in three prongs on its tip: 4.6 m.
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.62f, -0.1f), new Vector2(0.62f, 0.22f), new Vector2(0.50f, 0.30f), new Vector2(0.50f, 0.46f), new Vector2(0.38f, 0.56f), new Vector2(0.33f, 1.3f), new Vector2(0.22f, 3.3f), new Vector2(0.30f, 3.42f), new Vector2(0.30f, 3.54f), new Vector2(0.12f, 3.62f) }, 8, 0f, 360f, 25f);
			b.Use(Surface.Copper);
			var coil = new List<Vector3>();
			int steps = b.Fine ? 72 : b.Middling ? 36 : 14;
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps, y = 0.75f + 2.45f * t, r = 0.375f - 0.135f * t;
				StructureMath.SinCos(t * (b.Middling ? 360f * 6f : 360f * 2f), out float s, out float c);
				coil.Add(V(s * r, y, c * r));
			}
			b.Tube(coil, 0.032f, b.Fine ? 6 : 4);
			for (int i = 0; i < 3; i++)
			{
				StructureMath.SinCos(i * 120f, out float s, out float c);
				b.Limb(new[] { V(s * 0.12f, 3.52f, c * 0.12f), V(s * 0.34f, 3.80f, c * 0.34f), V(s * 0.30f, 4.10f, c * 0.30f), V(s * 0.15f, 4.32f, c * 0.15f) }, new[] { 0.05f, 0.05f, 0.04f, 0.015f }, 6);
			}
			b.Use(Surface.Crystal);
			CaveParts.CrystalAt(b, V(0f, 3.56f, 0f), V(0.03f, 1f, 0f), 1.05f, 0.17f);
			b.Mark(MarkKind.Magic, V(0f, 4.1f, 0f), 1.0f);
			b.SolidBetween(-0.44f, 0f, -0.44f, 0.44f, 3.5f, 0.44f);
		}

		private static void ClawPost(PieceBuilder b)
		{
			// A black claw as high as a house door and half again, bent towards +z, a vein of light down its inner side.
			Vector3[] line = { V(0f, -0.3f, -0.10f), V(0f, 0.9f, -0.32f), V(0f, 2.1f, -0.26f), V(0f, 3.2f, 0.18f), V(0f, 4.0f, 0.95f) };
			List<Vector3> path = Smooth(line, b.Fine ? 5 : b.Middling ? 3 : 1);
			float[] thick = { 0.44f, 0.38f, 0.31f, 0.20f, 0.012f };
			var rings = new List<Vector3[]>();
			var vein = new List<Vector3>();
			for (int i = 0; i < path.Count; i++)
			{
				float t = i * (line.Length - 1f) / (path.Count - 1f);
				int j = Math.Min(line.Length - 2, (int)t);
				float r = thick[j] + (thick[j + 1] - thick[j]) * (t - j);
				Vector3 way = StructureMath.Unit(path[Math.Min(path.Count - 1, i + 1)] - path[Math.Max(0, i - 1)]), front = V(0f, -way.z, way.y);
				// Three-edged like a thorn: a ridge at the back, two at the sides.
				Vector3 P(float x, float z) => path[i] + V(x * r, 0f, 0f) + front * (z * r);
				rings.Add(new[] { P(-0.95f, 0.30f), P(-0.40f, 0.72f), P(0f, 0.62f), P(0.40f, 0.72f), P(0.95f, 0.30f), P(0.42f, -0.55f), P(0f, -1.12f), P(-0.42f, -0.55f) });
				vein.Add(P(0f, 0.63f));
			}
			b.Use(Surface.Obsidian);
			b.Loft(rings, false, true, 28f);
			b.Use(Surface.Glow);
			b.Tube(vein.GetRange(b.Fine ? 3 : 1, vein.Count - (b.Fine ? 5 : 2)), 0.035f, 5);
			b.Use(Surface.Rock);
			var s = new Sculptor { Floor = -0.2f, Wear = 0.05f, WearScale = 2f, Seed = 337, Blend = 0.2f };
			s.Egg(V(0f, -0.12f, -0.12f), V(0.85f, 0.45f, 0.8f));
			s.Egg(V(0.35f, -0.12f, 0.25f), V(0.5f, 0.35f, 0.45f));
			s.Make(b, Surface.Rock, 0.11f, 360, 150, 40);
			b.SolidBetween(-0.36f, 0f, -0.62f, 0.36f, 2.2f, 0.12f);
			b.SolidBetween(-0.28f, 2.2f, -0.45f, 0.28f, 3.2f, 0.35f);
		}
	}
}
