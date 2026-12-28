using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Storeys, crowns and feet of spires in seven makes, all 3 m out to the outside of the wall.</summary>
	internal static partial class FantasyParts
	{
		private const float SpireIn = 2.41f, SpireHigh = 3.2f;

		/// <summary>How much narrower a storey is at its top: the next one starts with what this one ends with.</summary>
		internal const float SpireTaper = 0.975f;

		private static void AddSpires(List<BuiltinPiece> list)
		{
			Spire(list, Facing.Marble, "White Spire", Surface.Marble, Surface.Plaster, 24, 40f, b =>
			{
				// Ribs run up all round and a gilded band closes each storey.
				b.Use(Surface.Marble);
				for (int i = 0; i < 12; i++)
				{
					float a = 15f + 30f * i;
					b.Tube(new[] { Round(a, 2.98f, 0.1f), Round(a, 3.05f, 1.6f), Round(a, 2.98f, 3.1f) }, 0.1f, 6, null, false);
				}
				b.Use(Surface.Gilded);
				if (b.Middling) b.Lathe(Vector3.zero, new[] { P(2.98f, 3.0f), P(3.12f, 3.05f), P(3.12f, 3.13f), P(2.98f, 3.18f) }, b.Sides(24));
			}, (b, at) => SpirePane(b, at, 0.32f, 1f, 2.1f, 2.75f, Surface.Carved));
			Spire(list, Facing.Metal, "Dark Spire", Surface.Basalt, Surface.Basalt, 8, 20f, b =>
			{
				b.Use(Surface.Obsidian);
				// Sharp ridges at the eight corners, a thorn on each.
				for (int i = 0; i < 8; i++)
				{
					float a = 45f * i + 22.5f;
					b.Beam(Round(a, 2.96f, -0.1f), Round(a, 2.96f, 3.25f), 0.34f, 0.3f, Round(a, 1f), 0.04f);
					if (b.Middling) Horn(b, new[] { Round(a, 2.95f, 2.6f), Round(a, 3.4f, 2.75f), Round(a, 3.55f, 3.3f) }, 0.1f, 5);
				}
				b.Use(Surface.Basalt);
				b.Lathe(Vector3.zero, new[] { P(2.95f, 2.98f), P(3.2f, 3.08f), P(3.2f, 3.2f), P(2.9f, 3.26f) }, 8, 22.5f, 382.5f, 20f);
			}, (b, at) => SpirePane(b, at, 0.2f, 0.8f, 2.2f, 2.85f, Surface.Obsidian), 22.5f);
			Spire(list, Facing.Ice, "Ice Spire", Surface.Ice, Surface.Ice, 10, 20f, b =>
			{
				for (int i = 0; i < 10; i++)
				{
					float a = 36f * i + 18f + b.Random.Between(-5f, 5f), tall = b.Random.Between(1.4f, 3.1f);
					b.Use(Surface.ClearIce);
					Spike(b, Round(a, 2.85f, b.Random.Between(-0.1f, 0.5f)), Round(a, 3.05f + 0.1f * tall, tall + 0.5f), b.Random.Between(0.22f, 0.4f));
				}
				b.Use(Surface.Snow);
				if (b.Middling) b.Lathe(Vector3.zero, new[] { P(2.9f, 3.0f), P(3.14f, 3.08f), P(3.1f, 3.2f), P(2.85f, 3.25f) }, 20, 0f, 360f, 60f);
			}, (b, at) => SpirePane(b, at, 0.24f, 1f, 2f, 2.7f, Surface.Snow, Surface.Glow));
			Spire(list, Facing.Crystal, "Crystal Spire", Surface.Crystal, Surface.Marble, 6, 15f, b =>
			{
				b.Use(Surface.Crystal);
				for (int i = 0; i < 12; i++)
				{
					float a = 30f * i + 15f, tall = i % 2 == 0 ? 3.3f : b.Random.Between(1.3f, 2.5f);
					Spike(b, Round(a, i % 2 == 0 ? 2.88f : 2.7f, -0.2f), Round(a, 3.02f, tall), i % 2 == 0 ? 0.2f : 0.34f);
				}
				b.Use(Surface.Glow);
				if (b.Middling) for (int i = 0; i < 6; i++) Beamlet(b, Round(60f * i + 30f, 3.03f, 0.2f), Round(60f * i + 30f, 3.03f, 3.1f), 0.05f);
			}, (b, at) => SpirePane(b, at, 0.3f, 0.9f, 2f, 2.8f, Surface.Marble, Surface.Glow), 30f);
			Spire(list, Facing.Log, "Tree", Surface.Log, Surface.Planks, 18, 60f, b =>
			{
				b.Use(Surface.Log);
				// Bark in thick ropes that wind a little.
				for (int i = 0; i < 14; i++)
				{
					float a = 360f / 14f * (i + 0.5f), w = b.Random.Between(0.16f, 0.32f);
					if (a < 24f || a > 336f) continue;
					b.Tube(new[] { Round(a, 2.92f, -0.25f), Round(a + 4f, 2.98f, 1.0f), Round(a + 2f, 2.95f, 2.2f), Round(a + 7f, 2.92f, 3.4f) }, w, 6);
				}
				b.Use(Surface.Moss);
				if (b.Middling) for (int i = 0; i < 4; i++) { float a = b.Random.Between(40f, 320f); b.Boulder(Round(a, 3.02f, b.Random.Between(0.3f, 2.7f)), V(0.35f, 0.5f, 0.35f), 0.3f, 4); }
			}, (b, at) => SpirePane(b, at, 0.34f, 1.05f, 1.6f, 2.3f, Surface.Furniture));
			Spire(list, Facing.Coral, "Coral Tower", Surface.Coral, Surface.Plaster, 20, 60f, b =>
			{
				b.Use(Surface.Coral);
				for (int i = 0; i < 3; i++) b.Lathe(Vector3.zero, new[] { P(2.9f, 0.1f + 1.05f * i), P(3.16f, 0.3f + 1.05f * i), P(3.16f, 0.5f + 1.05f * i), P(2.9f, 0.75f + 1.05f * i) }, b.Sides(20), 26f, 334f, 60f);
				b.Use(Surface.Marble);
				if (b.Middling) for (int i = 0; i < 7; i++)
				{
					float a = b.Random.Between(30f, 330f), y = b.Random.Between(0.3f, 2.8f);
					b.Ball(Round(a, 3.1f, y), V(0.13f, 0.09f, 0.13f), 7);
				}
			}, (b, at) =>
			{
				// Portholes.
				b.Push(Round(at, 3.04f, 1.6f), new Vector3(0f, at, 0f));
				b.Use(Surface.Glow);
				b.Extrude(Disc(0f, 0f, 0.36f, b.Sides(16)), -0.05f, 0.1f, 0f, -1, false);
				b.Use(Surface.Marble);
				var ring = new List<Vector3>();
				for (int i = 0; i <= 14; i++) { StructureMath.SinCos(360f * i / 14f, out float s, out float c); ring.Add(V(s * 0.42f, c * 0.42f, 0.09f)); }
				b.Tube(ring, 0.09f, 6);
				b.Pop();
				b.Mark(MarkKind.Window, Round(at, 3.3f, 1.6f), 0.6f);
			});

			AddCrowns(list);
			AddFeet(list);
		}

		private static void Beamlet(PieceBuilder b, Vector3 from, Vector3 to, float wide) => b.Beam(from, to, wide, wide, V(from.x, 0f, from.z), 0f);

		/// <summary>A pane outside a spire and its fellow inside: nobody looks through a wall as thick as this.</summary>
		private static void SpirePane(PieceBuilder b, float at, float half, float y0, float spring, float top, Surface frame, Surface glass = Surface.StainedGlass)
		{
			for (int side = 0; side < 2; side++)
			{
				b.Push(Round(at, side == 0 ? 2.95f : SpireIn + 0.04f), new Vector3(0f, side == 0 ? at : at + 180f, 0f));
				Vector2[] outline = Pointed(half, spring, top);
				outline[0] = P(outline[0].x, y0);
				outline[outline.Length - 1] = P(outline[outline.Length - 1].x, y0);
				var pane = new List<Vector2>(outline);
				pane.Reverse();
				b.Use(glass);
				b.Extrude(pane, -0.05f, 0.05f, 0f, 1, false);
				b.Use(frame);
				if (b.Middling)
				{
					DoorFrame(b, outline, 0.1f, -0.06f, 0.15f);
					b.Box(-half - 0.15f, y0 - 0.1f, -0.06f, half + 0.15f, y0, 0.2f, 0.012f);
				}
				b.Pop();
			}
			b.Mark(MarkKind.Window, Round(at, 3.2f, spring), 0.6f);
		}

		private static void Spire(List<BuiltinPiece> list, Facing make, string name, Surface outside, Surface inside, int sides, float crease, Action<PieceBuilder> wear, Action<PieceBuilder, float> window, float turned = 0f)
		{
			void Shaft(PieceBuilder b, bool door)
			{
				var outer = new[] { P(3f, door ? -0.5f : -0.02f), P(3f * (1f + SpireTaper) * 0.5f, 1.6f), P(3f * SpireTaper, SpireHigh + 0.02f) };
				var inner = new[] { P(SpireIn, door ? 0f : -0.08f), P(SpireIn * (1f + SpireTaper) * 0.5f, 1.6f), P(SpireIn * SpireTaper, SpireHigh) };
				// Few sides show their corners, so a way in needs a side of its own: only smooth rings are cut open.
				if (door) Drum(b, outer, inner, 0.75f, 2.45f, outside, inside, b.Sides(24), 40f, SpireHigh);
				else
				{
					b.Use(outside);
					b.Lathe(Vector3.zero, outer, sides > 12 ? b.Sides(sides) : sides, turned, turned + 360f, crease);
					b.Use(inside);
					b.Lathe(Vector3.zero, Backwards(inner), b.Sides(24), 0f, 360f, 40f);
					for (int i = 0; i < 12; i++) b.Solid(Round(30f * i, (3f + SpireIn) * 0.5f, SpireHigh * 0.5f), V(1.46f, SpireHigh, 3f - SpireIn), 0f, 30f * i);
				}
			}
			list.Add(FantasyPart.SpireDoor, make, name + " Door", b =>
			{
				Shaft(b, true);
				// A doorstep, so that nobody's foot finds the gap between the wall and the stairs.
				b.Use(make == Facing.Log ? Surface.Timber : outside);
				b.Box(-0.95f, -0.5f, 2.8f, 0.95f, -0.004f, 3.14f, 0.01f);
				b.SolidBetween(-0.95f, -0.5f, 2.8f, 0.95f, 0f, 3.14f);
				b.Push(Round(0f, 2.86f), Vector3.zero);
				Vector2[] arch = Pointed(0.78f, 1.7f, 2.5f);
				b.Use(make == Facing.Marble ? Surface.Carved : make == Facing.Log ? Surface.Furniture : make == Facing.Metal ? Surface.Obsidian : outside);
				DoorFrame(b, arch, 0.26f, -0.1f, 0.42f);
				if (make == Facing.Metal) Skull(b, V(0f, 2.95f, 0.35f), 0f, 3f);
				else if (make != Facing.Log)
				{
					b.Use(make == Facing.Ice || make == Facing.Crystal ? Surface.Glow : Surface.Gilded);
					for (int i = -2; i <= 2; i++) Rune(b, V(0.42f * i, 2.95f - 0.06f * i * i, 0.22f), 0.26f, i + 2);
				}
				b.Pop();
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 0.77f : -1.05f, 0f, 2.7f, k > 0 ? 1.05f : -0.77f, 2.4f, 3.3f);
				window(b, 90f);
				window(b, 270f);
			}).Ruin = b => RingRuin(b, 3f, SpireIn, 18.2f, -0.5f, 3.1f, outside);
			list.Add(FantasyPart.SpireWall, make, name + " Storey", b =>
			{
				Shaft(b, false);
				wear(b);
				foreach (float a in new[] { 0f, 120f, 240f }) window(b, turned == 22.5f ? (float)Math.Round(a / 45f) * 45f : a);
			}).Ruin = b => RingRuin(b, 3f, SpireIn, 0f, -0.02f, 3f, outside);
		}

		/// <summary>A low wall round the edge of a top floor.</summary>
		private static void Rim(PieceBuilder b, Surface surface, float high = 1.05f)
		{
			b.Use(surface);
			b.RingSlab(3.12f, 2.55f, 0f, 360f, -0.3f, high, b.Fine ? 20 : 10, 0.03f);
			for (int i = 0; i < 12; i++) b.Solid(Round(30f * i, 2.8f, high * 0.5f - 0.1f), V(1.52f, high + 0.2f, 0.5f), 0f, 30f * i);
		}

		private static void AddCrowns(List<BuiltinPiece> list)
		{
			list.Add(FantasyPart.SpireCrown, Facing.Marble, "White Crown", b =>
			{
				Rim(b, Surface.Marble);
				for (int i = 0; i < 8; i++)
				{
					float a = 45f * i + 22.5f;
					b.Use(Surface.Marble);
					b.Lathe(Round(a, 2.82f, 1f), new[] { P(0.17f, 0f), P(0.13f, 0.15f), P(0.11f, 1.6f), P(0.22f, 1.9f), P(0.22f, 2f) }, b.Sides(8));
					// Leaves of stone curl out under the roof.
					if (b.Middling) Horn(b, new[] { Round(a, 2.85f, 2.9f), Round(a, 3.4f, 3.15f), Round(a, 3.75f, 3.7f), Round(a, 3.6f, 4.05f) }, 0.12f, 6);
				}
				b.Use(Surface.Marble);
				b.Lathe(Vector3.zero, new[] { P(0f, 3.4f), P(2.5f, 3f), P(3.15f, 2.95f), P(3.25f, 3.1f), P(3.1f, 3.25f) }, b.Sides(24), 0f, 360f, 30f);
				b.Use(Surface.Copper);
				b.Lathe(Vector3.zero, new[] { P(3.1f, 3.2f), P(2.6f, 3.9f), P(1.7f, 4.8f), P(1f, 6.2f), P(0.55f, 8f), P(0.22f, 10f), P(0f, 11.6f) }, b.Sides(24), 0f, 360f, 30f);
				b.Use(Surface.Gilded);
				for (int i = 0; i < 8 && b.Middling; i++) b.Tube(new[] { Round(45f * i, 3.08f, 3.25f), Round(45f * i, 2.65f, 3.92f), Round(45f * i, 1.74f, 4.82f), Round(45f * i, 1.03f, 6.22f), Round(45f * i, 0.57f, 8f), Round(45f * i, 0.24f, 10f) }, 0.05f, 5);
				b.Lathe(V(0f, 11.2f, 0f), new[] { P(0.05f, 0f), P(0.22f, 0.25f), P(0.05f, 0.55f), P(0f, 1.7f) }, 8);
				b.Use(Surface.Glow);
				b.Lathe(V(0f, 2.5f, 0f), new[] { P(0f, 0f), P(0.22f, 0.3f), P(0f, 0.9f) }, 8);
				b.Mark(MarkKind.Magic, V(0f, 2.6f, 0f), 1.2f);
			}).Ruin = b => CrownRuin(b, Surface.Marble);
			list.Add(FantasyPart.SpireCrown, Facing.Bamboo, "Leaf Crown", b =>
			{
				Rim(b, Surface.Marble);
				b.Use(Surface.Marble);
				for (int i = 0; i < 6; i++) Horn(b, new[] { Round(60f * i, 2.8f, 0.9f), Round(60f * i, 3.05f, 2.2f), Round(60f * i, 2.6f, 3.7f), Round(60f * i, 1.2f, 4.8f), Round(60f * i, 0.1f, 5.1f) }, 0.16f);
				for (int i = 0; i < 6; i++)
				{
					// Six leaves of copper overlap into a bud.
					b.Use(Surface.Copper);
					float a = 60f * i + 30f, half = 38f;
					b.Cloth((u, v) =>
					{
						float wide = (float)Math.Sin(Math.PI * Math.Min(1f, 0.18f + v * 0.82f)) * half, r = v < 0.45f ? 2.9f + 0.75f * (float)Math.Sin(v / 0.45f * Math.PI * 0.5) : 3.65f * (float)Math.Cos((v - 0.45f) / 0.55f * Math.PI * 0.5);
						return Round(a + (u - 0.5f) * 2f * wide, r + 0.12f * Math.Abs(u - 0.5f), 6.6f - 4.1f * (1f - v));
					}, b.Fine ? 8 : 4, b.Fine ? 10 : 5);
				}
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, 6.3f, 0f), new[] { P(0.12f, 0f), P(0.3f, 0.3f), P(0.08f, 0.7f), P(0f, 2.6f) }, 8);
				b.Mark(MarkKind.Magic, V(0f, 3f, 0f), 1f);
			}).Ruin = b => CrownRuin(b, Surface.Marble);
			list.Add(FantasyPart.SpireCrown, Facing.Metal, "Dark Crown", b =>
			{
				Rim(b, Surface.Basalt);
				b.Use(Surface.Obsidian);
				for (int i = 0; i < 8; i++)
				{
					float a = 45f * i + 22.5f, tall = i % 2 == 0 ? 1f : 0.62f;
					Horn(b, new[] { Round(a, 2.85f, -0.6f), Round(a, 3.5f, 1.4f * tall), Round(a, 3.6f, 3.4f * tall), Round(a, 2.7f, 5.4f * tall), Round(a, i % 2 == 0 ? 0.95f : 1.9f, 7.2f * tall) }, i % 2 == 0 ? 0.42f : 0.3f);
				}
				// Four claws of iron hold the orb from below.
				b.Use(Surface.Metal);
				b.Lathe(Vector3.zero, new[] { P(0.75f, 0f), P(0.75f, 0.25f), P(0.32f, 0.5f), P(0.24f, 1.8f), P(0.5f, 2.1f), P(0.3f, 2.3f) }, 8, 0f, 360f, 25f);
				b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, 2.2f, 0.55f);
				for (int i = 0; i < 4; i++) Horn(b, new[] { Round(90f * i, 0.3f, 2.05f), Round(90f * i, 1.15f, 2.6f), Round(90f * i, 1.2f, 3.6f), Round(90f * i, 0.75f, 4.2f) }, 0.12f, 6);
				b.Use(Surface.Glow);
				b.Ball(V(0f, 3.2f, 0f), V(0.98f, 0.98f, 0.98f), b.Sides(20));
				b.Mark(MarkKind.Magic, V(0f, 3.2f, 0f), 2.4f);
			}).Ruin = b => CrownRuin(b, Surface.Basalt);
			list.Add(FantasyPart.SpireCrown, Facing.Stone, "Iron Crown", b =>
			{
				Rim(b, Surface.Basalt, 1.4f);
				b.Use(Surface.Basalt);
				for (int i = 0; i < 8; i++)
				{
					float a = 45f * i + 22.5f;
					b.Lathe(Round(a, 2.85f, 1.3f), new[] { P(0.34f, 0f), P(0.3f, 0.5f), P(0.12f, 1.6f) }, 4, 45f + a, 405f + a, 20f);
				}
				b.Use(Surface.Metal);
				for (int i = 0; i < 8; i++) { float a = 45f * i + 22.5f; b.Round(Round(a, 2.85f, 2.6f), Round(a, 3f, 4.9f), 0.12f, 0.01f, 6); if (b.Middling) b.Beam(Round(a, 2.88f, 3.2f) + Round(a + 90f, 0.3f), Round(a, 2.88f, 3.2f) - Round(a + 90f, 0.3f), 0.06f, 0.06f, up, 0f); }
				b.Use(Surface.Slate);
				b.Lathe(Vector3.zero, new[] { P(0f, 3.1f), P(2.5f, 2.7f), P(2.95f, 2.6f), P(2.6f, 3.1f), P(1.6f, 4.6f), P(0.8f, 7f), P(0f, 10.4f) }, 8, 22.5f, 382.5f, 20f);
				b.Use(Surface.Metal);
				b.Lathe(V(0f, 9.8f, 0f), new[] { P(0.1f, 0f), P(0.25f, 0.3f), P(0.06f, 0.6f), P(0f, 2.4f) }, 4, 0f, 360f, 20f);
				b.Mark(MarkKind.Magic, V(0f, 2.2f, 0f), 1.4f);
			}).Ruin = b => CrownRuin(b, Surface.Basalt);
			list.Add(FantasyPart.SpireCrown, Facing.Ice, "Ice Crown", b =>
			{
				Rim(b, Surface.Ice);
				for (int i = 0; i < 14; i += b.Middling ? 1 : 2)
				{
					b.Use(Surface.ClearIce);
					float a = 360f / 14f * i, tall = i % 2 == 0 ? b.Random.Between(3.6f, 5.2f) : b.Random.Between(1.8f, 3f);
					Spike(b, Round(a, 2.85f, -0.4f), Round(a, 2.85f + 0.12f * tall, tall), b.Random.Between(0.3f, 0.46f));
				}
				Spike(b, Vector3.zero, V(0.15f, 8.6f, 0f), 0.75f, 7);
				for (int i = 0; i < 5; i++) Spike(b, Round(72f * i, 0.35f), Round(72f * i + 20f, 1.15f, b.Random.Between(2f, 4.4f)), 0.34f);
				b.SolidBetween(-0.75f, 0f, -0.75f, 0.75f, 3f, 0.75f);
				b.Use(Surface.Glow);
				Spike(b, V(0.75f, 0f, 0.55f), V(1f, 1.5f, 0.75f), 0.16f);
				b.Mark(MarkKind.Magic, V(0f, 2.4f, 0f), 1.8f, new Color32(150, 210, 255, 255));
			}).Ruin = b => CrownRuin(b, Surface.Ice);
			list.Add(FantasyPart.SpireCrown, Facing.Crystal, "Crystal Crown", b =>
			{
				Rim(b, Surface.Marble);
				b.Use(Surface.Crystal);
				for (int i = 0; i < 6; i++) Spike(b, Round(60f * i + 30f, 2.85f, -0.6f), Round(60f * i + 30f, 3.35f, 4.4f + (i % 2) * 1.5f), 0.45f);
				Spike(b, V(0f, 0f, 0f), V(0f, 9.5f, 0f), 0.9f);
				b.Use(Surface.Glow);
				for (int i = 0; i < 3; i++) Spike(b, Round(120f * i, 0.55f), Round(120f * i, 1.3f, 2.7f), 0.24f);
				b.SolidBetween(-0.85f, 0f, -0.85f, 0.85f, 3f, 0.85f);
				b.Mark(MarkKind.Magic, V(0f, 3f, 0f), 2f);
			}).Ruin = b => CrownRuin(b, Surface.Marble);
			list.Add(FantasyPart.SpireCrown, Facing.Log, "Tree Crown", b =>
			{
				Rim(b, Surface.Log, 1.1f);
				b.Use(Surface.Log);
				var tips = new List<Vector3>();
				for (int i = 0; i < 7; i++)
				{
					float a = 360f / 7f * i + b.Random.Between(-8f, 8f), far = b.Random.Between(5f, 6.6f), high = b.Random.Between(4f, 6f);
					Vector3 tip = Round(a, far, high);
					Horn(b, new[] { Round(a, 2.8f, -0.8f), Round(a, 3.1f, 1.4f), Round(a, 3.9f, high * 0.62f), tip }, 0.42f);
					tips.Add(tip);
				}
				for (int i = 0; i < 4; i++) Horn(b, new[] { Round(90f * i + 20f, 2.8f, 0.6f), Round(90f * i + 20f, 2.5f, 2.6f), Round(90f * i + 20f, 1.2f, 4.4f), V(0f, 5.6f, 0f) }, 0.28f);
				b.Use(Surface.Leaves);
				int fine = b.Fine ? 7 : b.Middling ? 5 : 3;
				foreach (Vector3 tip in tips) b.Boulder(tip + V(0f, 0.4f, 0f), V(b.Random.Between(2.2f, 2.9f), b.Random.Between(1.3f, 1.8f), b.Random.Between(2.2f, 2.9f)), 0.4f, fine);
				b.Boulder(V(0f, 6.9f, 0f), V(4.4f, 2.2f, 4.4f), 0.35f, fine + 1);
				b.Boulder(V(0.8f, 8.7f, -0.4f), V(2.8f, 1.7f, 2.8f), 0.4f, fine);
				b.Mark(MarkKind.Lantern, V(0f, 3.4f, 0f), 1f);
			}).Ruin = b => CrownRuin(b, Surface.Log);
			list.Add(FantasyPart.SpireCrown, Facing.Coral, "Coral Crown", b =>
			{
				Rim(b, Surface.Coral);
				b.Use(Surface.Marble);
				for (int i = 0; i < 7; i++) b.Lathe(Round(360f / 7f * i, 2.8f, 0.9f), new[] { P(0.18f, 0f), P(0.12f, 0.3f), P(0.12f, 1.5f), P(0.24f, 1.9f) }, 7);
				b.Use(Surface.Coral);
				// A dome like a sea urchin's shell.
				b.Lathe(Vector3.zero, new[] { P(0f, 4.2f), P(1.8f, 3.6f), P(2.9f, 2.65f), P(3.3f, 2.75f), P(3.35f, 3.3f), P(2.9f, 4.4f), P(1.9f, 5.3f), P(0.7f, 5.75f), P(0f, 5.8f) }, b.Sides(24), 0f, 360f, 50f);
				b.Use(Surface.Marble);
				for (int i = 0; i < 10 && b.Middling; i++) b.Tube(new[] { Round(36f * i, 3.38f, 3.2f), Round(36f * i, 2.95f, 4.42f), Round(36f * i, 1.93f, 5.34f), Round(36f * i, 0.6f, 5.8f) }, 0.09f, 5, new[] { 1f, 1f, 0.7f, 0.4f });
				b.Lathe(V(0f, 5.7f, 0f), new[] { P(0.35f, 0f), P(0.2f, 0.3f), P(0.28f, 0.6f), P(0.1f, 1f), P(0.14f, 1.3f), P(0f, 2.4f) }, 9);
				b.Use(Surface.Glow);
				b.Ball(V(0f, 3.75f, 0f), V(0.45f, 0.45f, 0.45f), 10);
				b.Mark(MarkKind.Magic, V(0f, 3.4f, 0f), 1.3f);
			}).Ruin = b => CrownRuin(b, Surface.Coral);
		}

		private static void AddFeet(List<BuiltinPiece> list)
		{
			void AHorn(Facing make, string name, Surface body, Surface tip)
			{
				void Whole(PieceBuilder b)
				{
				b.Use(body);
				// A fin that climbs with the shaft and turns away from it at its end.
				Vector2[] outline = { P(-0.4f, -0.5f), P(2.5f, -0.5f), P(2.3f, 1.2f), P(1.35f, 4.2f), P(0.9f, 7f), P(-0.4f, 7f) };
				b.Push(Vector3.zero, new Vector3(0f, -90f, 0f));
				b.Extrude(outline, -0.38f, 0.38f, 0.05f);
				b.Pop();
				b.Use(tip);
				Horn(b, new[] { V(0f, 6.4f, 0.35f), V(0f, 7.7f, 0.7f), V(0f, 9f, 1.35f), V(0f, 10.3f, 1.3f) }, 0.44f);
				if (b.Middling) for (int i = 0; i < 3; i++) Horn(b, new[] { V(0f, 1.5f + 1.7f * i, 1.95f - 0.42f * i), V(0f, 1.7f + 1.7f * i, 2.6f - 0.42f * i), V(0f, 2.3f + 1.7f * i, 2.75f - 0.42f * i) }, 0.15f, 5);
				b.SolidBetween(-0.38f, -0.5f, -0.3f, 0.38f, 2.6f, 2.2f);
				}
				list.Add(FantasyPart.SpireHorn, make, name, Whole).Ruin = b => { Whole(b); Snapped.Above(b, Snapped.Dice(name).Between(2.4f, 4.6f), 0.35f, 60f, 0.08f); };
			}
			AHorn(Facing.Metal, "Dark Horn", Surface.Basalt, Surface.Obsidian);
			AHorn(Facing.Ice, "Ice Horn", Surface.Ice, Surface.ClearIce);
			AHorn(Facing.Marble, "White Horn", Surface.Marble, Surface.Gilded);
			AHorn(Facing.Bone, "Bone Horn", Surface.Basalt, Surface.Bone);

			list.Add(FantasyPart.TreeFoot, Facing.Any, "Tree Roots", b =>
			{
				b.Use(Surface.Log);
				for (int i = 0; i < 9; i++)
				{
					float a = 34f + 292f * i / 8f, far = b.Random.Between(5.2f, 7f), w = b.Random.Between(0.5f, 0.8f), bend = b.Random.Between(-12f, 12f);
					b.Tube(b.Fine ? Smooth(new[] { Round(a, 2.75f, 3.4f), Round(a, 3.3f, 1.5f), Round(a + bend * 0.5f, 4.3f, 0.35f), Round(a + bend, far, -0.6f) }, 3) : new List<Vector3> { Round(a, 2.75f, 3.4f), Round(a, 3.3f, 1.5f), Round(a + bend * 0.5f, 4.3f, 0.35f), Round(a + bend, far, -0.6f) }, w, b.Sides(8));
					b.Solid(Round(a, 3.5f, 0.6f), V(w * 2f, 1.6f, 1.8f), 0f, a);
					b.Solid(Round(a + bend * 0.35f, 4.1f, 0.3f), V(w * 2f, 1.1f, 1.2f), 0f, a + bend);
					b.Solid(Round(a + bend * 0.75f, 5.1f, 0.15f), V(w * 2f, 0.9f, 1.8f), 0f, a + bend);
				}
				b.Use(Surface.Moss);
				for (int i = 0; i < 5 && b.Middling; i++) b.Boulder(Round(60f + 60f * i, 4f, 0.45f), V(0.6f, 0.4f, 0.6f), 0.3f, 4);
			});

			void Cluster(Facing make, string name, Surface body, Surface other, bool glow) => list.Add(FantasyPart.Shards, make, name, b =>
			{
				b.Use(body);
				for (int i = 0; i < 9; i++)
				{
					if (i % 4 == 3) b.Use(other);
					else b.Use(body);
					float a = 40f * i + b.Random.Between(-14f, 14f), lean = b.Random.Between(0.25f, 0.75f), tall = b.Random.Between(0.8f, 2.6f) * (i % 3 == 0 ? 1.2f : 0.8f);
					// None leans so far that it comes through the wall it grows beside.
					Spike(b, Round(a, 0.35f, -0.4f), Round(a, 0.35f + Math.Min(tall * lean, 1.05f), tall), b.Random.Between(0.14f, 0.3f));
				}
				b.Use(body);
				Spike(b, V(0f, -0.4f, 0f), V(0.1f, 3.1f, 0.05f), 0.36f);
				b.SolidBetween(-0.75f, 0f, -0.75f, 0.75f, 1.9f, 0.75f);
				b.Solid(V(0f, 0.6f, 0f), V(2.3f, 1.2f, 2.3f), 0f, 45f);
				b.Solid(V(0f, 0.6f, 0f), V(2.3f, 1.2f, 2.3f));
				if (glow) b.Mark(MarkKind.Magic, V(0f, 1.2f, 0f), 0.9f);
			});
			// What grew by itself shows no joints: Ice and Basalt are laid in courses.
			Cluster(Facing.Ice, "Ice Shards", Surface.ClearIce, Surface.ClearIce, false);
			Cluster(Facing.Crystal, "Crystal Shards", Surface.Crystal, Surface.Glow, true);
			Cluster(Facing.Stone, "Obsidian Shards", Surface.Obsidian, Surface.Obsidian, false);

			void ANeedle(Facing make, string name, Surface body, Surface other) => list.Add(FantasyPart.Needle, make, name, b =>
			{
				b.Use(body);
				// Eleven metres tall, two of its faces split off.
				b.Loft(new[] { Star(2f, -0.5f, 0f), Star(1.75f, 2.5f, 0.1f), Star(1.2f, 6f, 0.3f), Star(0.55f, 9f, 0.4f), Star(0.02f, 11f, 0.5f) }, false, true, 15f);
				for (int i = 0; i < 6; i++)
				{
					b.Use(i % 3 == 1 ? other : body);
					float a = 60f * i + b.Random.Between(-15f, 15f), tall = b.Random.Between(2.4f, 6.2f);
					Spike(b, Round(a, 1.35f, -0.5f), Round(a, 1.6f + tall * 0.22f, tall), b.Random.Between(0.4f, 0.7f));
				}
				if (make == Facing.Ice) { b.Use(Surface.Snow); b.Boulder(V(0f, -0.1f, 0f), V(2.9f, 0.5f, 2.9f), 0.2f, 6); }
				b.SolidBetween(-1.7f, -0.5f, -1.7f, 1.7f, 4f, 1.7f);
				for (int i = 0; i < 2; i++) b.Solid(V(0f, 0.8f, 0f), V(4.3f, 2.6f, 4.3f), 0f, 45f * i);
				b.Mark(MarkKind.Magic, V(0f, 3f, 0f), 1.8f);
			});
			ANeedle(Facing.Ice, "Ice Needle", Surface.ClearIce, Surface.ClearIce);
			ANeedle(Facing.Crystal, "Crystal Needle", Surface.Crystal, Surface.Glow);

			list.Add(FantasyPart.SkullSpike, Facing.Any, "Skull Spike", b =>
			{
				b.Use(Surface.Metal);
				b.Round(V(0f, -0.3f, 0f), V(0.04f, 2.3f, 0f), 0.045f, 0.03f, 6);
				b.Round(V(0.04f, 2.3f, 0f), V(0.045f, 2.75f, 0f), 0.03f, 0.002f, 6);
				b.Lathe(V(0f, 0f, 0f), new[] { P(0.2f, -0.2f), P(0.16f, 0.08f), P(0f, 0.14f) }, 7);
				Skull(b, V(0.04f, 2.42f, 0f), b.Random.Between(-25f, 25f), 1.9f);
				if (b.Random.Chance(0.6f)) Skull(b, V(0.03f, 2.05f, 0.02f), b.Random.Between(-60f, 60f), 1.7f);
				b.SolidBetween(-0.1f, 0f, -0.1f, 0.1f, 2.3f, 0.1f);
			});
			list.Add(FantasyPart.IceTusks, Facing.Any, "Tusk Arch", b =>
			{
				b.Use(Surface.Bone);
				for (int k = -1; k <= 1; k += 2)
				{
					Horn(b, new[] { V(k * 1.7f, -0.5f, 0f), V(k * 2.5f, 1.4f, 0f), V(k * 2.2f, 3.2f, 0f), V(k * 0.9f, 4.5f, 0f), V(k * -0.5f, 4.9f, 0.1f * k) }, 0.27f);
					b.Use(Surface.Snow);
					b.Boulder(V(k * 1.8f, -0.1f, 0f), V(0.7f, 0.5f, 0.7f), 0.3f, 4);
					b.Use(Surface.Metal);
					if (b.Middling) b.Lathe(V(k * 2.05f, 0.55f, 0f), new[] { P(0.16f, 0f), P(0.33f, 0.04f), P(0.33f, 0.2f), P(0.16f, 0.24f) }, 10);
					b.Use(Surface.Bone);
					b.SolidBetween(k > 0 ? 1.6f : -2.6f, 0f, -0.25f, k > 0 ? 2.6f : -1.6f, 2.6f, 0.25f);
				}
				b.Opening(-1.5f, 0f, 1.5f, 3f);
			});
		}

		private static Vector3[] Star(float r, float y, float shift)
		{
			var ring = new Vector3[7];
			for (int i = 0; i < 7; i++) ring[i] = Round(360f * i / 7f, r * (i % 2 == 0 ? 1.08f : 0.92f), y) + V(shift, 0f, shift * 0.4f);
			return ring;
		}
	}
}
