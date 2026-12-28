using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Portals family, 1320 to 1359. Numbers are stored in designs: append, never renumber.</summary>
	public enum PortalsPart
	{
		RuneArch = 1320, RuneArchPointed = 1321, PylonGate = 1322, StoneRing = 1323, RingCradle = 1324, HornGate = 1325, LivingArch = 1326, IceGate = 1327, FireGate = 1328, VoidGate = 1329,
		BoneGate = 1330, SeaGate = 1331, MirrorFrame = 1332, GearRing = 1333, Gear = 1334, CrystalGate = 1335, MushroomRing = 1336, FloorCircle = 1337, ClawPost = 1338, WellMouth = 1339,
		MoonGate = 1340, DialStone = 1341, SunkenRing = 1342, StormSpire = 1343, TwigHoop = 1344, RuneSlab = 1345,
	}

	/// <summary>
	/// Frames for the game's portal effect. The effect is about 3 m wide, 4 high and 1.5 deep: every frame leaves that much
	/// open, from the ground (or the platform it stands on) up, and people can walk through it from both sides.
	/// </summary>
	internal static partial class PortalsParts
	{
		/// <summary>How high the platform under a standing ring is, and how high the ring's middle lies over the ground.</summary>
		internal const float RingFloor = 1.2f, RingMiddle = 3.18f;

		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Arches(list);
			Rings(list);
			Wild(list);
			Snapped.Twins(list, first,
				new Enum[] { PortalsPart.RingCradle, PortalsPart.Gear, PortalsPart.MushroomRing, PortalsPart.FloorCircle, PortalsPart.WellMouth, PortalsPart.DialStone, PortalsPart.SunkenRing },
				Array.Empty<Enum>(),
				Array.Empty<Enum>());
		}

		/// <summary>How far a direction is turned from straight up towards +x.</summary>
		private static float Degrees(float x, float y) => (float)(Math.Atan2(x, y) * 180.0 / Math.PI);

		/// <summary>One sign of the old travellers' writing on the face z = 0 of the present space.</summary>
		internal static void Glyph(PieceBuilder b, Vector3 at, float tall, int which, float width = 0.03f)
		{
			var random = new StructureRandom(which * 7 + 3, 21u);
			b.Push(at);
			void Line(float ax, float ay, float bx, float by) => MonumentsParts.Stroke(b, V(ax * tall * 0.5f, (ay - 0.5f) * tall, 0f), V(bx * tall * 0.5f, (by - 0.5f) * tall, 0f), width, 0.016f);
			switch (which % 4)
			{
				case 0:
					// A stem with twigs.
					Line(0f, 0f, 0f, 1f);
					for (int i = 0; i < 2 + random.Range(2); i++)
					{
						float y = random.Between(0.3f, 0.95f);
						Line(0f, y, random.Chance(0.5f) ? 0.8f : -0.8f, Math.Max(0f, Math.Min(1f, y + random.Pick(-0.35f, 0.3f))));
					}
					break;
				case 1:
					// Two stems and a bar.
					Line(-0.6f, 0f, -0.6f, 1f);
					Line(0.6f, 0f, 0.6f, 1f);
					Line(-0.6f, random.Between(0.3f, 0.9f), 0.6f, random.Between(0.1f, 0.7f));
					break;
				case 2:
					// A diamond over a stroke.
					Line(0f, 1f, 0.7f, 0.65f);
					Line(0.7f, 0.65f, 0f, 0.3f);
					Line(0f, 0.3f, -0.7f, 0.65f);
					Line(-0.7f, 0.65f, 0f, 1f);
					Line(0f, 0.3f, 0f, 0f);
					break;
				default:
					// A hook and a dot.
					Line(-0.6f, 0f, 0f, 1f);
					Line(0f, 1f, 0.7f, 0.45f);
					Line(0.7f, 0.45f, 0.1f, 0.1f);
					if (b.Fine) b.Ball(V(-0.05f * tall, -0.06f * tall, 0f), V(tall * 0.09f, tall * 0.09f, 0.018f), 6);
					break;
			}
			b.Pop();
		}

		// ── Built arches: opening 2.8 m wide, 4.4 high ──

		private static void Arches(List<BuiltinPiece> list)
		{
			list.Add(PortalsPart.RuneArch, Facing.Any, "Rune Arch", b => RuneArch(b, false)).Ruin = b => { RuneArch(b, false); Snapped.Above(b, 3.5f, 0.55f, 75f, 0.12f); };
			list.Add(PortalsPart.RuneArchPointed, Facing.Any, "Rune Arch Pointed", b => RuneArch(b, true)).Ruin = b => { RuneArch(b, true); Snapped.Above(b, 3.6f, 0.6f, -80f, 0.12f); };
			list.Add(PortalsPart.PylonGate, Facing.Any, "Pylon Gate", PylonGate).Ruin = b => { PylonGate(b); Snapped.Above(b, 4.4f, 0.35f, 90f, 0.15f); };
			list.Add(PortalsPart.MoonGate, Facing.Any, "Moon Gate", MoonGate).Ruin = b => { MoonGate(b); Snapped.Above(b, 3.4f, 0.4f, 70f, 0.12f); };
			list.Add(PortalsPart.MirrorFrame, Facing.Any, "Mirror Frame", MirrorFrame);
		}

		private static void RuneArch(PieceBuilder b, bool pointed)
		{
			const float half = 1.4f, z = 0.42f;
			float spring = pointed ? 2.6f : 2.9f, rise = pointed ? 2.35f : 1.5f;
			// Piers of courses that shrink upward; the stones of the arch stand on them.
			b.Use(Surface.Carved);
			for (int k = -1; k <= 1; k += 2)
			{
				float a = k > 0 ? half - 0.10f : -half - 0.92f, c = k > 0 ? half + 0.92f : -half + 0.10f;
				b.Worn(a - 0.06f, -0.1f, -z - 0.22f, c + 0.06f, 0.34f, z + 0.22f, 0.02f, 0.03f, 0, Faces.Bottom);
				float y = 0.34f;
				float[] courses = { 0.62f, 0.44f, 0.66f, 0.40f, 0.30f };
				for (int i = 0; i < courses.Length; i++)
				{
					float top = i == courses.Length - 1 ? spring - 0.12f : y + courses[i], in_ = i % 2 == 0 ? 0f : 0.035f;
					float x0 = k > 0 ? half : -half - 0.80f + in_, x1 = k > 0 ? half + 0.80f - in_ : -half;
					b.Worn(x0, y, -z + in_, x1, top, z - in_, 0.012f, 0.025f, 0);
					y = top;
				}
				b.Box(k > 0 ? half - 0.08f : -half - 0.90f, spring - 0.13f, -z - 0.09f, k > 0 ? half + 0.90f : -half + 0.08f, spring + 0.02f, z + 0.09f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(a + 0.08f, 0f, -z - 0.05f, c - 0.08f, spring + 0.9f, z + 0.05f);
			}
			int stones = pointed ? 12 : 13;
			b.ArchStones(half, spring, rise, 0.62f, -z, z, stones, pointed, 0.025f);
			// A second, thinner ring over the first, and the keystone with the gate's own sign.
			b.Use(Surface.StoneTrim);
			b.ArchStones(half + 0.60f, spring, rise + 0.60f, 0.20f, -z - 0.07f, z + 0.07f, b.Fine ? 21 : 13, pointed, 0.015f);
			b.Use(Surface.Carved);
			float crown = spring + rise;
			b.Hexa(new[] { V(-0.22f, crown - 0.10f, -z - 0.14f), V(0.22f, crown - 0.10f, -z - 0.14f), V(-0.34f, crown + 1.02f, -z - 0.14f), V(0.34f, crown + 1.02f, -z - 0.14f), V(-0.22f, crown - 0.10f, z + 0.14f), V(0.22f, crown - 0.10f, z + 0.14f), V(-0.34f, crown + 1.02f, z + 0.14f), V(0.34f, crown + 1.02f, z + 0.14f) }, 0.03f, 1);
			for (int face = 0; face < 2 && b.Middling; face++)
			{
				b.Push(Vector3.zero, V(0f, face * 180f, 0f));
				b.Use(Surface.Glow);
				b.Push(V(0f, 0f, z + 0.145f));
				SacredParts.Sign(b, V(0f, crown + 0.52f, 0f), 4, 0.24f, 0.03f);
				b.Pop();
				// A sign on every stone of the arch, and one on the big stones of the piers.
				b.Push(V(0f, 0f, z + 0.002f));
				for (int i = 0; i < stones; i++)
				{
					if (i == stones / 2 && !pointed) continue;
					Vector2 at = OnArch((i + 0.5f) / stones, half, spring, rise, pointed, out Vector2 out_);
					b.Push(V(at.x + out_.x * 0.31f, at.y + out_.y * 0.31f, 0f), V(0f, 0f, -Degrees(out_.x, out_.y)));
					Glyph(b, Vector3.zero, 0.27f, i * 5 + 1 + face * 3, 0.032f);
					b.Pop();
				}
				for (int k = -1; k <= 1; k += 2)
				{
					Glyph(b, V(k * (half + 0.40f), 0.66f, 0f), 0.34f, 11 + k + face, 0.036f);
					Glyph(b, V(k * (half + 0.40f), 1.72f, 0f), 0.36f, 18 + k + face, 0.036f);
				}
				b.Pop();
				b.Pop();
			}
			b.SolidBetween(-half - 0.4f, spring + rise + 0.1f, -z, half + 0.4f, spring + rise + 0.8f, z);
			b.Mark(MarkKind.Magic, V(0f, 2.4f, 0f), 2.2f);
		}

		private static void PylonGate(PieceBuilder b)
		{
			// Two towers with leaning sides, a lintel between them under a hollow cornice, the winged sun over the way.
			const float half = 1.45f, tall = 5.6f, wide = 1.75f, deep = 1.0f;
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3[] Ring(float y, float grow)
				{
					float t = y / tall, x0 = half + 0.02f, x1 = half + wide - 0.42f * t + grow, z = deep - 0.30f * t + grow;
					if (grow > 0f) x0 -= grow * 0.4f;
					return k > 0 ? new[] { V(x0, y, z), V(x1, y, z), V(x1, y, -z), V(x0, y, -z) } : new[] { V(-x1, y, z), V(-x0, y, z), V(-x0, y, -z), V(-x1, y, -z) };
				}
				b.Use(Surface.Stone);
				b.Loft(new List<Vector3[]> { Ring(-0.1f, 0f), Ring(1.4f, 0f), Ring(2.8f, 0f), Ring(4.2f, 0f), Ring(tall, 0f) }, false, false, 20f);
				b.Use(Surface.Carved);
				// A round moulding, then the hollow that throws the shadow.
				b.Loft(new List<Vector3[]> { Ring(tall - 0.02f, 0.03f), Ring(tall + 0.06f, 0.09f), Ring(tall + 0.14f, 0.03f) }, true, true, 60f);
				b.Loft(new List<Vector3[]> { Ring(tall + 0.13f, 0.02f), Ring(tall + 0.32f, 0.05f), Ring(tall + 0.50f, 0.16f), Ring(tall + 0.60f, 0.30f), Ring(tall + 0.74f, 0.30f) }, false, true, 40f);
				b.Worn(k > 0 ? half - 0.06f : -half - wide - 0.10f, -0.1f, -deep - 0.10f, k > 0 ? half + wide + 0.10f : -half + 0.06f, 0.30f, deep + 0.10f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.SolidBetween(k > 0 ? half : -half - wide + 0.1f, 0f, -deep + 0.12f, k > 0 ? half + wide - 0.1f : -half, tall + 0.6f, deep - 0.12f);
				for (int face = 0; face < 2 && b.Middling; face++)
				{
					// Pictures stand on the leaning face.
					b.Push(V(0f, 0f, 0f), V(0f, face * 180f, 0f));
					float side = face == 0 ? k : -k;
					b.Push(V(side * (half + 0.74f), 0.4f, deep - 0.30f * 0.4f / tall + 0.004f), V(-(float)(Math.Atan(0.30f / tall) * 180.0 / Math.PI), 0f, 0f));
					b.Use(Surface.Glow);
					for (int i = 0; i < 6; i++) Glyph(b, V(-0.24f, 0.55f + i * 0.72f, 0f), 0.42f, i * 3 + (k > 0 ? 1 : 8), 0.045f);
					b.Use(Surface.Carved);
					for (int i = 0; i < 6; i++) Glyph(b, V(0.32f, 0.55f + i * 0.72f, 0f), 0.42f, i * 5 + (k > 0 ? 2 : 9), 0.05f);
					b.Pop();
					b.Pop();
				}
			}
			b.Use(Surface.Carved);
			b.Box(-half - 0.35f, 4.35f, -0.62f, half + 0.35f, 5.05f, 0.62f, 0.02f, 0, Faces.Ends, true);
			b.Round(V(-half - 0.2f, 5.10f, 0.62f), V(half + 0.2f, 5.10f, 0.62f), 0.07f, 0.07f, 8);
			b.Round(V(half + 0.2f, 5.10f, -0.62f), V(-half - 0.2f, 5.10f, -0.62f), 0.07f, 0.07f, 8);
			b.Box(-half - 0.05f, 5.04f, -0.60f, half + 0.05f, 5.55f, 0.60f, 0.03f, 0, Faces.Bottom);
			for (int face = 0; face < 2; face++)
			{
				b.Push(Vector3.zero, V(0f, face * 180f, 0f));
				b.Use(Surface.Gilded);
				b.Ball(V(0f, 4.72f, 0.62f), V(0.27f, 0.27f, 0.13f), b.Fine ? 16 : 8);
				for (int k = -1; k <= 1; k += 2)
				{
					// Three rows of feathers to each side.
					int feathers = b.Fine ? 7 : b.Middling ? 4 : 1;
					for (int i = 0; i < feathers; i++)
					{
						float t = i / (float)feathers, x0 = 0.24f + t * 1.12f, step = 1.0f / feathers;
						// Long beside the sun, short at the tip, each a little apart from the last.
						float low = 4.46f + 0.34f * t * t, high = 5.00f - 0.10f * t, span = step * 0.98f, front = 0.74f - 0.05f * t;
						Vector3 A(float x, float y, float z) => V(k * x, y, z);
						Vector3[] c = { A(x0, low, 0.60f), A(x0 + span, low + 0.05f, 0.60f), A(x0, high, 0.60f), A(x0 + span * 1.1f, high, 0.60f), A(x0, low, front - 0.04f), A(x0 + span, low + 0.05f, front - 0.06f), A(x0, high, front), A(x0 + span * 1.1f, high, front - 0.03f) };
						if (k < 0) for (int n = 0; n < 8; n += 2) (c[n], c[n + 1]) = (c[n + 1], c[n]);
						b.Hexa(c, 0.018f, 1, Faces.Back);
					}
				}
				b.Pop();
			}
			b.SolidBetween(-half - 0.2f, 4.35f, -0.62f, half + 0.2f, 5.5f, 0.62f);
			b.Mark(MarkKind.Magic, V(0f, 2.4f, 0f), 2.2f);
		}

		private static void MoonGate(PieceBuilder b)
		{
			// A garden wall 5.8 m long with a round way through: 3.5 m across, cut off where it meets the ground.
			const float half = 2.9f, top = 4.35f, radius = 1.95f, middle = 1.86f, z = 0.30f;
			int steps = b.Fine ? 40 : b.Middling ? 24 : 12;
			float foot = -(float)(Math.Acos(-middle / radius) * 180.0 / Math.PI);
			b.Use(Surface.Plaster);
			// From the circle straight out to the wall's edge, both faces.
			Vector2 Edge(float s, float c)
			{
				float reach = Math.Min(Math.Abs(s) < 1e-4f ? 1e3f : half / Math.Abs(s), c > 1e-4f ? (top - middle) / c : c < -1e-4f ? (middle + 0.1f) / -c : 1e3f);
				return new Vector2(s * reach, middle + c * reach);
			}
			var angles = new List<float>();
			for (int i = 0; i <= steps; i++) angles.Add(foot - 2f * foot * i / steps);
			float corner = (float)(Math.Atan2(half, top - middle) * 180.0 / Math.PI), low = (float)(Math.Atan2(half, -middle - 0.1f) * 180.0 / Math.PI);
			foreach (float a in new[] { corner, -corner, low, -low }) if (Math.Abs(a) < -foot) angles.Add(a);
			angles.Sort();
			for (int i = 0; i + 1 < angles.Count; i++)
			{
				if (angles[i + 1] - angles[i] < 0.01f) continue;
				StructureMath.SinCos(angles[i], out float s0, out float c0);
				StructureMath.SinCos(angles[i + 1], out float s1, out float c1);
				Vector2 e0 = Edge(s0, c0), e1 = Edge(s1, c1);
				Vector3 i0 = V(s0 * radius, middle + c0 * radius, 0f), i1 = V(s1 * radius, middle + c1 * radius, 0f), o0 = V(e0.x, e0.y, 0f), o1 = V(e1.x, e1.y, 0f), f = V(0f, 0f, z);
				b.Quad(i0 + f, i1 + f, o1 + f, o0 + f);
				b.Quad(i1 - f, i0 - f, o0 - f, o1 - f);
				b.Quad(i1 + f, i0 + f, i0 - f, i1 - f);
			}
			// The strips under the circle's cut-off ends.
			StructureMath.SinCos(-foot, out float fs, out float fc);
			for (int k = -1; k <= 1; k += 2)
			{
				Vector2 e = Edge(fs, fc);
				b.Box(k > 0 ? fs * radius - 0.02f : -half, -0.1f, -z, k > 0 ? half : -fs * radius + 0.02f, Math.Max(0.02f, e.y), z, 0f, 0, Faces.Bottom);
				b.Quad(V(k * half, -0.1f, k * z), V(k * half, -0.1f, -k * z), V(k * half, top, -k * z), V(k * half, top, k * z));
				b.SolidBetween(k > 0 ? 1.93f : -half, 0f, -z, k > 0 ? half : -1.93f, top, z);
				b.SolidBetween(k > 0 ? 1.62f : -1.95f, 2.75f, -z, k > 0 ? 1.95f : -1.62f, top, z);
				b.SolidBetween(k > 0 ? 1.62f : -1.95f, 0f, -z, k > 0 ? 1.95f : -1.62f, 0.75f, z);
			}
			b.SolidBetween(-half, 3.75f, -z, half, top, z);
			// A ring of dressed stone round the way, proud of the wall on both sides.
			b.Use(Surface.Carved);
			int blocks = b.Fine ? 22 : b.Middling ? 14 : 10;
			for (int i = 0; i < blocks; i++)
			{
				float a0 = foot - 2f * foot * i / blocks, a1 = foot - 2f * foot * (i + 1) / blocks - (b.Fine ? 0.35f : 0f);
				StructureMath.SinCos(a0, out float s0, out float c0);
				StructureMath.SinCos(a1, out float s1, out float c1);
				Vector3 P(float s, float c, float r, float d) => V(s * r, middle + c * r, d);
				const float r0 = radius - 0.05f, r1 = radius + 0.23f, d1 = z + 0.07f;
				b.Hexa(new[] { P(s0, c0, r0, -d1), P(s1, c1, r0, -d1), P(s0, c0, r1, -d1), P(s1, c1, r1, -d1), P(s0, c0, r0, d1), P(s1, c1, r0, d1), P(s0, c0, r1, d1), P(s1, c1, r1, d1) }, b.Fine ? 0.018f : 0f, 0);
			}
			for (int face = 0; face < 2 && b.Middling; face++)
			{
				b.Push(Vector3.zero, V(0f, face * 180f, 0f));
				b.Push(V(0f, 0f, z + 0.072f));
				b.Use(Surface.Glow);
				for (int i = 1; i < 10; i += 1)
				{
					float a = foot - 2f * foot * i / 10f;
					StructureMath.SinCos(a, out float s, out float c);
					b.Push(V(s * (radius + 0.09f), middle + c * (radius + 0.09f), 0f), V(0f, 0f, -a));
					Glyph(b, Vector3.zero, 0.17f, i * 3 + face, 0.022f);
					b.Pop();
				}
				b.Pop();
				b.Pop();
			}
			// A little roof keeps the rain off the plaster.
			b.Use(Surface.Shingle);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 e0 = V(-side * (half + 0.18f), top + 0.02f, side * (z + 0.32f)), e1 = V(side * (half + 0.18f), top + 0.02f, side * (z + 0.32f)), r = V(0f, 0.40f, -side * (z + 0.32f));
				b.Plank(new[] { e0, e1 }, new[] { e0 + r, e1 + r }, 0.07f);
			}
			b.Use(Surface.StoneTrim);
			b.Round(V(-half - 0.24f, top + 0.44f, 0f), V(half + 0.24f, top + 0.44f, 0f), 0.09f, 0.09f, 8);
			for (int k = -1; k <= 1; k += 2) b.Ball(V(k * (half + 0.24f), top + 0.50f, 0f), V(0.13f, 0.17f, 0.13f), 8);
			b.Worn(-half - 0.06f, -0.1f, -z - 0.08f, -1.86f, 0.34f, z + 0.08f, 0.02f, 0.03f, 0, Faces.Bottom);
			b.Worn(1.86f, -0.1f, -z - 0.08f, half + 0.06f, 0.34f, z + 0.08f, 0.02f, 0.03f, 0, Faces.Bottom);
			b.Use(Surface.Timber);
			for (float x = -half; x <= half + 0.01f; x += half / 5f)
			{
				b.Box(x - 0.05f, top - 0.02f, z - 0.02f, x + 0.05f, top + 0.09f, z + 0.27f, 0.012f, 2);
				b.Box(x - 0.05f, top - 0.02f, -z - 0.27f, x + 0.05f, top + 0.09f, -z + 0.02f, 0.012f, 2);
			}
			b.Mark(MarkKind.Magic, V(0f, 2.2f, 0f), 2.0f);
		}

		private static void MirrorFrame(PieceBuilder b)
		{
			// A mirror for giants: 2.7 m of clear width, a pointed head, clawed feet, everything carved and gilded.
			const float half = 1.36f, spring = 3.1f, apex = 4.55f;
			var line = new List<Vector2>();
			int steps = b.Fine ? 10 : b.Middling ? 6 : 3;
			line.Add(new Vector2(half, 0.06f));
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps;
				StructureMath.SinCos(90f * t, out float s, out float c);
				// Leaves the upright softly and ends in a point.
				line.Add(new Vector2(half * (c * 0.72f + (1f - t) * 0.28f), spring + (apex - spring) * (s * 0.72f + t * 0.28f)));
			}
			for (int k = -1; k <= 1; k += 2)
			{
				var path = new List<Vector3>();
				foreach (Vector2 p in line) path.Add(V(k * p.x, p.y, 0f));
				path[path.Count - 1] = V(0f, apex, 0f);
				b.Use(Surface.Timber);
				Frame(b, path, k, 0.02f, 0.30f, 0.15f);
				b.Use(Surface.Gilded);
				Frame(b, path, k, 0f, 0.075f, 0.19f);
				Frame(b, path, k, 0.27f, 0.36f, 0.17f);
				// Leaves climb the frame.
				for (int face = -1; face <= 1 && b.Middling; face += 2)
				{
					for (int i = 0; i < (b.Fine ? 13 : 6); i++)
					{
						float t = (i + 0.5f) / (b.Fine ? 13f : 6f);
						Vector3 at = Along(path, t, out Vector3 way);
						Vector3 out_ = V(way.y, -way.x, 0f) * k;
						if (out_.x * k < 0f) out_ *= -1f;
						at += out_ * 0.17f + V(0f, 0f, face * 0.15f);
						b.Ball(at, V(0.075f, 0.075f, 0.035f), 7);
						for (int leaf = -1; leaf <= 1 && b.Fine; leaf += 2) b.Limb(new[] { at, at + way * 0.09f + out_ * (leaf * 0.05f), at + way * 0.17f + out_ * (leaf * 0.02f) }, new[] { 0.018f, 0.030f, 0.004f }, 5);
					}
				}
				// Feet like a great bird's.
				b.Use(Surface.Gilded);
				b.Ball(V(k * 1.55f, 0.36f, 0f), V(0.20f, 0.24f, 0.20f), 10);
				for (int toe = -1; toe <= 1; toe++) b.Limb(new[] { V(k * 1.55f, 0.32f, 0f), V(k * (1.62f + 0.10f * Math.Abs(toe)), 0.22f, toe * 0.34f), V(k * (1.68f + (toe == 0 ? 0.42f : 0.12f)), 0.04f, toe * 0.62f) }, new[] { 0.12f, 0.085f, 0.03f }, 7);
				b.SolidBetween(k > 0 ? 1.36f : -1.78f, 0f, -0.45f, k > 0 ? 1.78f : -1.36f, 0.5f, 0.45f);
				b.SolidBetween(k > 0 ? 1.36f : -1.72f, 0.5f, -0.18f, k > 0 ? 1.72f : -1.36f, 3.6f, 0.18f);
			}
			// The crown: a star between two horns of leaf.
			b.Use(Surface.Gilded);
			b.Push(V(0f, apex + 0.62f, 0f));
			b.Extrude(MonumentsParts.Star(8, 0.40f, 0.17f), -0.08f, 0.08f, 0.02f);
			b.Pop();
			for (int k = -1; k <= 1; k += 2) b.Limb(new[] { V(0f, apex + 0.12f, 0f), V(k * 0.36f, apex + 0.22f, 0f), V(k * 0.60f, apex + 0.55f, 0f), V(k * 0.46f, apex + 0.80f, 0f) }, new[] { 0.13f, 0.09f, 0.055f, 0.02f }, 7);
			b.Use(Surface.Crystal);
			b.Ball(V(0f, apex + 0.62f, 0f), V(0.13f, 0.13f, 0.12f), 8);
			b.SolidBetween(-0.9f, 4.4f, -0.18f, 0.9f, 5.2f, 0.18f);
			b.Mark(MarkKind.Magic, V(0f, 2.3f, 0f), 1.8f);
		}

		private static void Frame(PieceBuilder b, List<Vector3> path, int side, float near, float far, float z)
		{
			// A moulding along the path, from near to far out from it, 2 z thick; both ends stay open, they are never seen.
			int count = path.Count;
			var rings = new List<Vector3[]>();
			for (int i = 0; i < count; i++)
			{
				Vector3 way = StructureMath.Unit(path[Math.Min(count - 1, i + 1)] - path[Math.Max(0, i - 1)]), out_ = V(way.y, -way.x, 0f);
				if (out_.x * side < 0f) out_ *= -1f;
				if (i == count - 1) out_ = V(0f, 1f, 0f);
				Vector3 a = path[i] + out_ * near, c = path[i] + out_ * far;
				if (i == count - 1)
				{
					a.x = c.x = 0f;
				}
				rings.Add(side > 0
					? new[] { a + V(0f, 0f, z), c + V(0f, 0f, z), c - V(0f, 0f, z), a - V(0f, 0f, z) }
					: new[] { a - V(0f, 0f, z), c - V(0f, 0f, z), c + V(0f, 0f, z), a + V(0f, 0f, z) });
			}
			b.Loft(rings, true, false, 30f);
		}

		private static Vector3 Along(List<Vector3> path, float t, out Vector3 way)
		{
			float all = 0f;
			for (int i = 1; i < path.Count; i++) all += StructureMath.Length(path[i] - path[i - 1]);
			float left = all * t;
			for (int i = 1; i < path.Count; i++)
			{
				float one = StructureMath.Length(path[i] - path[i - 1]);
				if (left <= one || i == path.Count - 1)
				{
					way = StructureMath.Unit(path[i] - path[i - 1]);
					return path[i - 1] + way * Math.Min(left, one);
				}
				left -= one;
			}
			way = V(0f, 1f, 0f);
			return path[0];
		}
	}
}
