using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Columns in three pieces that fit one another whatever their look: a foot 0.36 high, a shaft 3 m high and 0.34 to 0.29
	/// in radius, a head 0.52 high under a slab 0.9 wide. What lies on them is 0.72 high and comes in lengths of 2 m.
	/// </summary>
	internal static partial class MonumentsParts
	{
		public const float FootHigh = 0.36f, ShaftHigh = 3f, HeadHigh = 0.52f, BeamHigh = 0.72f;

		private static void Columns(List<BuiltinPiece> list)
		{
			list.Add(MonumentsPart.ColumnFoot, Facing.Any, "Column Foot Moulded", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.48f, 0f, -0.48f, 0.48f, 0.13f, 0.48f, 0.018f, 0, Faces.Bottom, true);
				b.Lathe(new Vector3(0f, 0.13f, 0f), new[] { new Vector2(0.44f, 0f), new Vector2(0.462f, 0.035f), new Vector2(0.462f, 0.065f), new Vector2(0.435f, 0.095f), new Vector2(0.385f, 0.105f), new Vector2(0.372f, 0.135f), new Vector2(0.390f, 0.160f), new Vector2(0.398f, 0.180f), new Vector2(0.385f, 0.205f), new Vector2(0.345f, 0.215f), new Vector2(0.335f, 0.235f), new Vector2(0f, 0.235f) }, 24, 0f, 360f, 50f);
				b.SolidBetween(-0.44f, 0f, -0.44f, 0.44f, 0.36f, 0.44f);
			});
			list.Add(MonumentsPart.ColumnFoot, Facing.Any, "Column Foot Block", b =>
			{
				// Cut plain, its corners taken off where it meets the round of the shaft.
				b.Use(Surface.Carved);
				b.Worn(-0.47f, 0f, -0.47f, 0.47f, 0.2f, 0.47f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.Loft(new List<Vector3[]> { Octagon(0.47f, 0.34f, 0.2f), Octagon(0.36f, 0.20f, 0.36f) }, false, true, 20f);
				b.SolidBetween(-0.45f, 0f, -0.45f, 0.45f, 0.34f, 0.45f);
			}, 0.7f);

			Shaft(list, MonumentsPart.ShaftPlain, "Shaft Plain", b => Drums(b, 1, 0f));
			Shaft(list, MonumentsPart.ShaftPlain, "Shaft Drums", b => Drums(b, 4, 0.012f), 0.8f);
			Shaft(list, MonumentsPart.ShaftFluted, "Shaft Fluted", b => Fluted(b, 16, 0f));
			Shaft(list, MonumentsPart.ShaftTwisted, "Shaft Twisted", b => Fluted(b, 8, 300f));
			Shaft(list, MonumentsPart.ShaftTwisted, "Shaft Roped", Roped, 0.8f);
			Shaft(list, MonumentsPart.ShaftEight, "Shaft Eight Sided", EightSided);
			Shaft(list, MonumentsPart.ShaftCarved, "Shaft Carved", CarvedShaft);
			Shaft(list, MonumentsPart.ShaftSerpent, "Shaft Serpent", SerpentShaft);
			Shaft(list, MonumentsPart.ShaftSpiral, "Shaft Spiral Relief", SpiralShaft);

			list.Add(MonumentsPart.HeadPlain, Facing.Any, "Column Head Plain", b =>
			{
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.290f, 0f), new Vector2(0.305f, 0.02f), new Vector2(0.305f, 0.05f), new Vector2(0.285f, 0.07f), new Vector2(0.285f, 0.16f), new Vector2(0.305f, 0.18f), new Vector2(0.350f, 0.25f), new Vector2(0.410f, 0.32f), new Vector2(0.425f, 0.36f), new Vector2(0f, 0.36f) }, 20, 0f, 360f, 45f);
				Abacus(b);
			});
			list.Add(MonumentsPart.HeadPlain, Facing.Any, "Column Head Cushion", b =>
			{
				// A block whose four faces curve down into the round.
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.290f, 0f), new Vector2(0.325f, 0.02f), new Vector2(0.325f, 0.06f), new Vector2(0.29f, 0.08f) }, 20);
				int sides = b.Sides(20) / 4 * 4;
				var rings = new List<Vector3[]>();
				for (int k = 0; k <= 5; k++)
				{
					float t = k / 5f, y = 0.07f + 0.29f * t, square = Math.Min(1f, t * 1.5f), size = 0.28f + 0.14f * (float)Math.Sin(t * Math.PI * 0.5);
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++)
					{
						StructureMath.SinCos(360f * i / sides + 45f, out float s, out float c);
						float box = 1f / Math.Max(Math.Abs(s), Math.Abs(c)), r = size * (1f + (box - 1f) * square);
						ring[i] = new Vector3(s * r, y, c * r);
					}
					rings.Add(ring);
				}
				b.Loft(rings, false, false, 35f);
				Abacus(b);
			}, 0.7f);
			list.Add(MonumentsPart.HeadScroll, Facing.Any, "Column Head Scrolls", ScrollHead);
			list.Add(MonumentsPart.HeadLeaf, Facing.Any, "Column Head Leaves", LeafHead);
			list.Add(MonumentsPart.HeadLotus, Facing.Any, "Column Head Lotus", LotusHead);

			BuiltinPiece beam = list.Add(MonumentsPart.Entablature, Facing.Any, "Entablature", Entablature);
			beam.Joins = true;
			beam.Breaks = true;
			beam = list.Add(MonumentsPart.Architrave, Facing.Any, "Architrave Plain", b =>
			{
				b.Use(Surface.Carved);
				float joint = b.Fine ? 0.004f : 0f;
				b.Box(-1f, 0f, -0.36f, 1f - joint, 0.46f, 0.36f, 0.02f, 0, Faces.Sides, true);
				b.Box(-1f, 0.46f, -0.44f, 1f, 0.58f, 0.44f, 0.02f, 0, Faces.Sides, true);
				b.Box(-1f, 0.58f, -0.40f, 1f, 0.72f, 0.40f, 0.03f, 0, Faces.Sides, true);
				// The bevels draw the ends in; a plain core runs through, so two lengths really meet.
				b.Box(-1f, 0.02f, -0.34f, 1f, 0.70f, 0.34f, 0f, 0, Faces.Bottom);
				b.SolidBetween(-1f, 0f, -0.38f, 1f, 0.72f, 0.38f);
			});
			beam.Joins = true;
			beam.Breaks = true;
			list.Add(MonumentsPart.EntablatureEnd, Facing.Any, "Entablature End", b =>
			{
				// Stands on a corner or an end, a finger prouder than the lengths that run into it.
				b.Use(Surface.Carved);
				b.Box(-0.42f, 0f, -0.42f, 0.42f, 0.24f, 0.42f, 0.02f, 0, Faces.None, true);
				b.Box(-0.38f, 0.24f, -0.38f, 0.38f, 0.50f, 0.38f, 0.015f, 0, Faces.Bottom, true);
				b.Box(-0.50f, 0.50f, -0.50f, 0.50f, 0.56f, 0.50f, 0.015f, 0, Faces.None, true);
				b.Box(-0.60f, 0.56f, -0.60f, 0.60f, 0.735f, 0.60f, 0.03f, 0, Faces.None, true);
				for (int side = 0; side < 4 && b.Fine; side++)
				{
					b.Push(Vector3.zero, new Vector3(0f, side * 90f, 0f));
					for (int i = -1; i <= 1; i++) b.Box(i * 0.09f - 0.035f, 0.25f, 0.37f, i * 0.09f + 0.035f, 0.49f, 0.405f, 0.012f, 1, Faces.Back);
					b.Pop();
				}
				b.SolidBetween(-0.42f, 0f, -0.42f, 0.42f, 0.72f, 0.42f);
			});
			beam = list.Add(MonumentsPart.PlatformEdge, Facing.Any, "Platform Edge", b =>
			{
				// The edge of a platform: its face at z = 0, 0.4 high, big blocks of uneven length under a lip.
				StructureRandom random = b.Random;
				float at = -1f;
				b.Use(Surface.StoneTrim);
				float middle = random.Between(-0.25f, 0.25f);
				foreach (float to in b.Fine ? new[] { middle - 0.62f, middle, middle + 0.58f, 1f } : new[] { 1f })
				{
					b.Box(at, 0f, -0.7f, to - (b.Fine && to < 1f ? 0.006f : 0f), 0.30f, -0.03f - random.Between(0f, 0.012f), 0.02f, 0, Faces.Bottom | Faces.Back, true);
					at = to;
				}
				at = -1f;
				foreach (float to in b.Fine ? new[] { -0.1f + middle, 1f } : new[] { 1f })
				{
					b.Box(at, 0.30f, -0.7f, to - (b.Fine && to < 1f ? 0.006f : 0f), 0.40f, 0.02f, 0.022f, 0, Faces.Back, true);
					at = to;
				}
				b.SolidBetween(-1f, 0f, -0.7f, 1f, 0.40f, 0f);
			});
			beam.Joins = true;
			list.Add(MonumentsPart.PlatformCorner, Facing.Any, "Platform Corner", b =>
			{
				// Its own corner points towards (+x, +z).
				b.Use(Surface.StoneTrim);
				b.Box(-0.7f, 0f, -0.7f, 0.005f, 0.30f, 0.005f, 0.03f, 0, Faces.Bottom, true);
				b.Box(-0.72f, 0.30f, -0.72f, 0.035f, 0.415f, 0.035f, 0.03f, 0, Faces.None, true);
				b.SolidBetween(-0.7f, 0f, -0.7f, 0f, 0.40f, 0f);
			});
			list.Add(MonumentsPart.Pediment, Facing.Any, "Pediment", Pediment);
			list.Add(MonumentsPart.FallenShaft, Facing.Any, "Fallen Shaft", b => FallenShaft(b, 0));
			list.Add(MonumentsPart.FallenShaft, Facing.Any, "Fallen Drums", b => FallenShaft(b, 1));
			list.Add(MonumentsPart.FallenHead, Facing.Any, "Fallen Column Head", b =>
			{
				b.Push(new Vector3(0f, 0.36f, 0f), new Vector3(118f, 20f, 8f));
				LeafHead(b);
				b.Pop();
				b.Model.Solids.Clear();
				b.SolidBetween(-0.35f, 0f, -0.35f, 0.35f, 0.7f, 0.35f);
			});
		}

		private static void Shaft(List<BuiltinPiece> list, MonumentsPart part, string name, Action<PieceBuilder> build, float weight = 1f)
		{
			list.Add(part, Facing.Any, name, b =>
			{
				b.Use(Surface.Carved);
				build(b);
				b.SolidBetween(-0.28f, 0f, -0.28f, 0.28f, ShaftHigh, 0.28f);
			}, weight).Ruin = b =>
			{
				b.Use(Surface.Carved);
				build(b);
				b.SolidBetween(-0.28f, 0f, -0.28f, 0.28f, ShaftHigh, 0.28f);
				StructureRandom dice = Snapped.Dice(name);
				Snapped.Above(b, dice.Between(0.6f, 2.3f), dice.Between(0.25f, 0.9f), dice.Between(0f, 360f), 0.09f);
			};
		}

		/// <summary>An octagon at a height: how far its square sides stand out, and where its corners are cut off.</summary>
		private static Vector3[] Octagon(float out_, float cut, float y)
		{
			return new[]
			{
				new Vector3(-cut, y, out_), new Vector3(cut, y, out_), new Vector3(out_, y, cut), new Vector3(out_, y, -cut),
				new Vector3(cut, y, -out_), new Vector3(-cut, y, -out_), new Vector3(-out_, y, -cut), new Vector3(-out_, y, cut),
			};
		}

		/// <summary>How thick a shaft is at a height: it swells a little before it narrows, or it would look hollow-waisted.</summary>
		private static float Swell(float t) => 0.34f - 0.05f * t * t + 0.008f * (float)Math.Sin(t * Math.PI);

		private static void Drums(PieceBuilder b, int drums, float joint)
		{
			var profile = new List<Vector2> { new Vector2(0.362f, 0f), new Vector2(0.362f, 0.035f), new Vector2(0.342f, 0.06f) };
			for (int k = 0; k < drums; k++)
			{
				float y0 = k / (float)drums, y1 = (k + 1f) / drums;
				if (k > 0 && b.Fine)
				{
					profile.Add(new Vector2(Swell(y0) - joint, y0 * ShaftHigh));
					profile.Add(new Vector2(Swell(y0) - joint, y0 * ShaftHigh + 0.008f));
					profile.Add(new Vector2(Swell(y0), y0 * ShaftHigh + 0.02f));
				}
				for (int i = 1; i <= (drums > 1 ? 1 : 4); i++)
				{
					float y = y0 + (y1 - y0) * i / (drums > 1 ? 1 : 4);
					profile.Add(new Vector2(Swell(y), y * ShaftHigh - (k < drums - 1 && b.Fine ? 0.012f : 0f)));
				}
			}
			profile.RemoveAt(profile.Count - 1);
			profile.Add(new Vector2(0.292f, 2.93f));
			profile.Add(new Vector2(0.308f, 2.95f));
			profile.Add(new Vector2(0.308f, 2.985f));
			profile.Add(new Vector2(0.290f, 3f));
			b.Lathe(Vector3.zero, profile.ToArray(), 20, 0f, 360f, 35f);
		}

		/// <summary>Flutes with sharp arrises, straight or winding.</summary>
		private static void Fluted(PieceBuilder b, int flutes, float twist)
		{
			int around = b.Fine ? flutes * 4 : b.Middling ? flutes * 2 : 8, up = twist > 0f ? (b.Fine ? 18 : b.Middling ? 9 : 1) : b.Fine ? 5 : b.Middling ? 3 : 1;
			var rings = new List<Vector3[]>();
			for (int k = 0; k <= up; k++)
			{
				float t = k / (float)up, y = 0.06f + (ShaftHigh - 0.13f) * t, r0 = Swell(t);
				var ring = new Vector3[around];
				for (int i = 0; i < around; i++)
				{
					float a = 360f * i / around, wave = b.Level > 1 ? 0.35f : Math.Abs((float)Math.Sin(a * flutes * 0.5 * Math.PI / 180.0));
					float r = twist > 0f ? r0 * (0.82f + 0.24f * wave) : r0 * (1.02f - 0.13f * wave);
					StructureMath.SinCos(a + twist * t, out float s, out float c);
					ring[i] = new Vector3(s * r, y, c * r);
				}
				rings.Add(ring);
			}
			b.Loft(rings, false, false, twist > 0f ? 50f : 38f);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.362f, 0f), new Vector2(0.362f, 0.035f), new Vector2(0.342f, 0.062f), new Vector2(0.28f, 0.066f) }, 20);
			b.Lathe(new Vector3(0f, 2.92f, 0f), new[] { new Vector2(0.25f, 0f), new Vector2(0.305f, 0.01f), new Vector2(0.312f, 0.03f), new Vector2(0.305f, 0.055f), new Vector2(0.290f, 0.08f) }, 20);
		}

		private static void Roped(PieceBuilder b)
		{
			// Two thick strands wound round each other.
			int steps = b.Fine ? 30 : b.Middling ? 16 : 6;
			for (int strand = 0; strand < 2; strand++)
			{
				var path = new List<Vector3>();
				var sizes = new List<float>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps;
					StructureMath.SinCos(strand * 180f + 900f * t, out float s, out float c);
					path.Add(new Vector3(s * 0.145f, 0.05f + 2.88f * t, c * 0.145f));
					sizes.Add(1f - 0.12f * t);
				}
				b.Tube(path, 0.185f, 10, sizes, false);
			}
			b.Lathe(Vector3.zero, new[] { new Vector2(0.362f, 0f), new Vector2(0.362f, 0.05f), new Vector2(0.342f, 0.08f), new Vector2(0f, 0.085f) }, 20);
			b.Lathe(new Vector3(0f, 2.88f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.300f, 0.01f), new Vector2(0.312f, 0.04f), new Vector2(0.305f, 0.09f), new Vector2(0.290f, 0.12f) }, 20);
		}

		private static void EightSided(PieceBuilder b)
		{
			Vector3[] Ring(float r, float y)
			{
				var ring = new Vector3[8];
				for (int i = 0; i < 8; i++)
				{
					StructureMath.SinCos(i * 45f + 22.5f, out float s, out float c);
					ring[i] = new Vector3(s * r, y, c * r);
				}
				return ring;
			}
			b.Loft(new List<Vector3[]> { Ring(0.375f, 0f), Ring(0.375f, 0.12f), Ring(0.345f, 0.17f), Ring(0.330f, 1.46f), Ring(0.325f, 1.47f) }, false, false, 12f);
			b.Loft(new List<Vector3[]> { Ring(0.325f, 1.47f), Ring(0.365f, 1.50f), Ring(0.365f, 1.60f), Ring(0.325f, 1.63f) }, false, false, 12f);
			b.Loft(new List<Vector3[]> { Ring(0.325f, 1.63f), Ring(0.300f, 2.86f), Ring(0.325f, 2.92f), Ring(0.325f, 2.97f), Ring(0.300f, 3f) }, false, false, 12f);
			if (!b.Fine) return;
			// A small sunk panel's frame on every face of the lower half.
			for (int i = 0; i < 8; i++)
			{
				b.Push(Vector3.zero, new Vector3(0f, i * 45f, 0f));
				b.Box(-0.075f, 0.30f, 0.300f, 0.075f, 0.33f, 0.322f, 0.006f, 0, Faces.Back);
				b.Box(-0.075f, 1.32f, 0.292f, 0.075f, 1.35f, 0.314f, 0.006f, 0, Faces.Back);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.066f - 0.009f, 0.30f, 0.292f, k * 0.066f + 0.009f, 1.35f, 0.317f, 0.005f, 1, Faces.Back);
				b.Pop();
			}
		}

		private static void CarvedShaft(PieceBuilder b)
		{
			Drums(b, 1, 0f);
			if (!b.Middling) return;
			// Three belts of carving: a plait, a row of small suns, a plait.
			foreach (float y in new[] { 0.55f, 2.40f })
			{
				for (int strand = 0; strand < 2; strand++)
				{
					var path = new List<Vector3>();
					int steps = b.Fine ? 40 : 20;
					for (int i = 0; i <= steps; i++)
					{
						float a = 360f * i / steps, r = Swell(y / 3f) + 0.008f + 0.012f * (float)Math.Cos(a * 5 * Math.PI / 180.0 + strand * Math.PI);
						StructureMath.SinCos(a, out float s, out float c);
						path.Add(new Vector3(s * r, y + 0.055f * (float)Math.Sin(a * 5 * Math.PI / 180.0 + strand * Math.PI), c * r));
					}
					b.Tube(path, 0.022f, 5, null, false);
				}
				for (int k = -1; k <= 1; k += 2) b.Lathe(new Vector3(0f, y + k * 0.105f, 0f), new[] { new Vector2(0.32f, -0.018f), new Vector2(0.352f, -0.012f), new Vector2(0.352f, 0.012f), new Vector2(0.32f, 0.018f) }, 20);
			}
			for (int i = 0; i < 6; i++)
			{
				b.Push(new Vector3(0f, 1.48f, 0f), new Vector3(0f, i * 60f, 0f));
				b.Push(new Vector3(0f, 0f, Swell(0.5f) - 0.012f));
				if (b.Fine) b.Extrude(Star(8, 0.125f, 0.062f), 0f, 0.030f, 0.006f, -1, false);
				b.Ball(new Vector3(0f, 0f, 0.026f), new Vector3(0.045f, 0.045f, 0.018f), 8);
				b.Pop();
				b.Pop();
			}
		}

		/// <summary>A star or a sun as an outline.</summary>
		internal static List<Vector2> Star(int points, float outer, float inner, float turn = 0f)
		{
			var star = new List<Vector2>();
			for (int i = 0; i < points * 2; i++)
			{
				StructureMath.SinCos(turn + 180f * i / points, out float s, out float c);
				float r = i % 2 == 0 ? outer : inner;
				star.Add(new Vector2(s * r, c * r));
			}
			return star;
		}

		private static void SerpentShaft(PieceBuilder b)
		{
			Drums(b, 1, 0f);
			// It climbs in four turns, its head raised off the stone.
			var snake = new Sculptor { Blend = 0.03f, Seed = 5 };
			var path = new List<Vector3>();
			var sizes = new List<float>();
			const int steps = 60;
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps, a = -1170f + 1170f * t, y = 0.10f + 2.35f * t, r = Swell(y / 3f) + 0.055f;
				StructureMath.SinCos(a, out float s, out float c);
				path.Add(new Vector3(s * r, y, c * r));
				sizes.Add(0.030f + 0.058f * (float)Math.Sin(Math.PI * Math.Min(1f, 0.08f + t * 0.80f)));
			}
			for (int i = 1; i < path.Count; i++) snake.Bone(path[i - 1], path[i], sizes[i - 1], sizes[i], 0.01f);
			Vector3 neck = path[steps];
			snake.Curve(new[] { neck, neck + new Vector3(0.09f, 0.05f, 0.05f), neck + new Vector3(0.10f, 0.16f, 0.14f), neck + new Vector3(0.05f, 0.21f, 0.24f) }, new[] { 0.058f, 0.060f, 0.052f, 0.050f }, 4, 0.02f);
			Vector3 head = neck + new Vector3(0.045f, 0.205f, 0.285f);
			snake.Egg(head, new Vector3(0.072f, 0.046f, 0.095f), new Vector3(12f, 0f, 0f), 0.02f);
			snake.Egg(head + new Vector3(0f, -0.012f, 0.070f), new Vector3(0.050f, 0.030f, 0.055f), new Vector3(8f, 0f, 0f), 0.02f);
			snake.Bone(head + new Vector3(-0.05f, -0.022f, 0.110f), head + new Vector3(0.05f, -0.022f, 0.110f), 0.007f, 0.007f, 0.006f, true);
			for (int k = -1; k <= 1; k += 2)
			{
				snake.Ball(head + new Vector3(k * 0.045f, 0.030f, 0.035f), 0.016f, 0.004f);
				snake.Curve(new[] { head + new Vector3(k * 0.030f, 0.036f, 0.0f), head + new Vector3(k * 0.046f, 0.060f, -0.045f), head + new Vector3(k * 0.044f, 0.075f, -0.095f) }, new[] { 0.014f, 0.012f, 0.004f }, 3, 0.008f);
			}
			snake.Make(b, Surface.Carved, 0.021f, 4200, 1300, 260);
		}

		private static void SpiralShaft(PieceBuilder b)
		{
			Drums(b, 1, 0f);
			if (b.Level > 1) return;
			// A ribbon of pictures climbs the shaft: small figures marching between two raised edges.
			const float turns = 4.5f, rise = 2.75f;
			Vector3 At(float t, float up, float out_)
			{
				float y = 0.13f + rise * t * 0.985f + up, r = Swell(y / 3f) + out_;
				StructureMath.SinCos(turns * 360f * t, out float s, out float c);
				return new Vector3(s * r, y, c * r);
			}
			int steps = b.Fine ? 96 : 48;
			for (int edge = 0; edge < 2; edge++)
			{
				var path = new List<Vector3>();
				for (int i = 0; i <= steps; i++) path.Add(At(i / (float)steps * 0.86f, edge * 0.30f, 0.004f));
				b.Tube(path, 0.020f, 5);
			}
			if (!b.Fine) return;
			StructureRandom random = b.Random;
			const int people = 58;
			for (int i = 0; i < people; i++)
			{
				float t = (i + 0.6f) / people * 0.86f, a = turns * 360f * t;
				Vector3 foot = At(t, 0.035f, -0.006f);
				b.Push(foot, new Vector3(0f, a, 0f));
				// Three strokes and a head read as a person from below; every few carries a standard, a horse breaks the row.
				float tall = random.Between(0.185f, 0.215f), step = random.Between(0.014f, 0.034f);
				if (i % 9 == 4)
				{
					b.Ball(new Vector3(0f, 0.105f, 0.014f), new Vector3(0.066f, 0.034f, 0.022f), 7);
					for (int k = 0; k < 4; k++) b.Round(new Vector3(-0.052f + k * 0.035f, 0f, 0.012f), new Vector3(-0.045f + k * 0.030f, 0.10f, 0.012f), 0.007f, 0.011f, 4, false, false);
					b.Round(new Vector3(0.045f, 0.12f, 0.014f), new Vector3(0.086f, 0.185f, 0.014f), 0.020f, 0.014f, 5);
				}
				else
				{
					b.Round(new Vector3(-step, 0f, 0.012f), new Vector3(0f, tall * 0.48f, 0.012f), 0.010f, 0.015f, 4, false, false);
					b.Round(new Vector3(step, 0f, 0.012f), new Vector3(0f, tall * 0.48f, 0.012f), 0.010f, 0.015f, 4, false, false);
					b.Round(new Vector3(0f, tall * 0.42f, 0.013f), new Vector3(0f, tall * 0.82f, 0.013f), 0.019f, 0.022f, 5, false);
					b.Ball(new Vector3(0f, tall * 0.96f, 0.014f), new Vector3(0.016f, 0.020f, 0.014f), 6);
					if (i % 4 == 1) b.Round(new Vector3(0.026f, 0.02f, 0.016f), new Vector3(0.032f, 0.275f, 0.016f), 0.006f, 0.006f, 4);
					else if (i % 4 == 3) b.Ball(new Vector3(0.020f, tall * 0.62f, 0.026f), new Vector3(0.026f, 0.036f, 0.010f), 7);
				}
				b.Pop();
			}
		}

		// ── Heads ──

		private static void Abacus(PieceBuilder b)
		{
			b.Box(-0.44f, 0.36f, -0.44f, 0.44f, 0.485f, 0.44f, 0.018f, 0, Faces.None, true);
			b.Box(-0.46f, 0.485f, -0.46f, 0.46f, 0.52f, 0.46f, 0.012f, 0, Faces.None, true);
			b.SolidBetween(-0.42f, 0.2f, -0.42f, 0.42f, 0.52f, 0.42f);
		}

		private static void ScrollHead(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.290f, 0f), new Vector2(0.310f, 0.02f), new Vector2(0.310f, 0.05f), new Vector2(0.290f, 0.07f), new Vector2(0.300f, 0.14f), new Vector2(0.365f, 0.22f), new Vector2(0.365f, 0.36f) }, 20);
			// The cushion rolls up into two scrolls on either side.
			b.Box(-0.34f, 0.24f, -0.36f, 0.34f, 0.37f, 0.36f, 0.02f, 0, Faces.None, true);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Push(new Vector3(k * 0.37f, 0.215f, 0f));
				b.Round(new Vector3(0f, 0f, -0.35f), new Vector3(0f, 0f, 0.35f), 0.135f, 0.135f, 14);
				for (int face = -1; face <= 1 && b.Middling; face += 2)
				{
					var path = new List<Vector3>();
					var sizes = new List<float>();
					int steps = b.Fine ? 26 : 12;
					for (int i = 0; i <= steps; i++)
					{
						float t = i / (float)steps, r = 0.142f * (1f - 0.86f * t);
						StructureMath.SinCos(k * (-90f + 760f * t), out float s, out float c);
						path.Add(new Vector3(s * r, c * r, face * 0.352f));
						sizes.Add(1f - 0.55f * t);
					}
					b.Tube(path, 0.021f, 5, sizes);
					b.Ball(new Vector3(0f, 0f, face * 0.355f), new Vector3(0.026f, 0.026f, 0.020f), 7);
				}
				b.Pop();
			}
			if (b.Fine)
			{
				for (int face = -1; face <= 1; face += 2)
				{
					for (int i = -2; i <= 2; i++) b.Ball(new Vector3(i * 0.105f, 0.215f, face * 0.352f), new Vector3(0.040f, 0.052f, 0.030f), 7);
				}
			}
			Abacus(b);
		}

		/// <summary>A leaf that grows up the wall of a bell and curls over at the tip.</summary>
		private static void Leaf(PieceBuilder b, float degrees, float foot, float tall, float half, float r0, float r1, float curl)
		{
			b.Push(Vector3.zero, new Vector3(0f, degrees, 0f));
			int rows = b.Fine ? 7 : 3, across = b.Fine ? 4 : 2;
			var net = new Vector3[across + 1, rows + 1];
			for (int j = 0; j <= rows; j++)
			{
				float t = j / (float)rows, bend = Math.Max(0f, t - 0.62f) / 0.38f;
				float y = foot + tall * (t < 0.62f ? t / 0.62f * 0.86f : 0.86f + 0.14f * (float)Math.Sin(bend * 2.2f)), r = r0 + (r1 - r0) * t + curl * bend * bend;
				float w = half * (0.62f + 0.5f * (float)Math.Sin(Math.PI * Math.Min(1f, 0.18f + t * 0.78f))) * (1f - 0.55f * bend * bend) * (j % 2 == 1 && b.Fine ? 1.08f : 0.94f);
				for (int i = 0; i <= across; i++)
				{
					float u = i / (float)across * 2f - 1f;
					// Raised along its rib and at the edges.
					float lift = 0.018f * Math.Abs(u) + (u == 0f ? 0.012f : 0f);
					net[i, j] = new Vector3(u * w, y, r + lift - 0.35f * w * u * u);
				}
			}
			b.Net(net, 40f, false, true);
			b.Pop();
		}

		private static void LeafHead(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.290f, 0f), new Vector2(0.312f, 0.015f), new Vector2(0.312f, 0.04f), new Vector2(0.280f, 0.055f), new Vector2(0.275f, 0.22f), new Vector2(0.330f, 0.34f), new Vector2(0.385f, 0.37f) }, 20);
			for (int i = 0; i < 8 && b.Middling; i++) Leaf(b, i * 45f, 0.045f, 0.18f, 0.105f, 0.288f, 0.305f, 0.075f);
			for (int i = 0; i < 8 && b.Middling; i++) Leaf(b, i * 45f + 22.5f, 0.05f, 0.29f, 0.100f, 0.284f, 0.330f, 0.080f);
			// Stalks that carry the corners of the slab.
			for (int i = 0; i < 4 && b.Middling; i++)
			{
				b.Push(Vector3.zero, new Vector3(0f, 45f + i * 90f, 0f));
				b.Tube(b.Fine ? Smooth(new[] { new Vector3(0f, 0.16f, 0.31f), new Vector3(0f, 0.28f, 0.37f), new Vector3(0f, 0.345f, 0.47f), new Vector3(0f, 0.315f, 0.525f), new Vector3(0f, 0.285f, 0.485f) }, 3) : new List<Vector3> { new Vector3(0f, 0.16f, 0.31f), new Vector3(0f, 0.33f, 0.48f) }, 0.030f, 6);
				b.Pop();
			}
			// A flower in the middle of every side.
			for (int i = 0; i < 4 && b.Fine; i++)
			{
				b.Push(Vector3.zero, new Vector3(0f, i * 90f, 0f));
				b.Push(new Vector3(0f, 0.435f, 0.44f));
				b.Extrude(Star(5, 0.062f, 0.030f), 0f, 0.020f, 0f, -1, false);
				b.Ball(new Vector3(0f, 0f, 0.018f), new Vector3(0.022f, 0.022f, 0.014f), 6);
				b.Pop();
				b.Pop();
			}
			Abacus(b);
		}

		private static void LotusHead(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.290f, 0f), new Vector2(0.268f, 0.02f), new Vector2(0.268f, 0.05f), new Vector2(0.300f, 0.07f), new Vector2(0.325f, 0.16f), new Vector2(0.385f, 0.27f), new Vector2(0.470f, 0.34f), new Vector2(0.478f, 0.365f), new Vector2(0.44f, 0.38f), new Vector2(0f, 0.38f) }, 24);
			for (int row = 0; row < 2 && b.Middling; row++)
			{
				for (int i = 0; i < 10; i++) Leaf(b, i * 36f + row * 18f, 0.055f, 0.21f + row * 0.09f, 0.085f, 0.298f, 0.375f + row * 0.055f, 0.035f);
			}
			b.Box(-0.33f, 0.37f, -0.33f, 0.33f, 0.52f, 0.33f, 0.018f, 0, Faces.None, true);
			b.SolidBetween(-0.42f, 0.2f, -0.42f, 0.42f, 0.52f, 0.42f);
		}

		// ── What lies on them ──

		private static void Entablature(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			// Two stones wide: the face towards +z and the one towards -z are alike.
			b.Box(-1f, 0f, -0.36f, 1f, 0.20f, 0.36f, 0.015f, 0, Faces.Sides, true);
			b.Box(-1f, 0.20f, -0.39f, 1f, 0.24f, 0.39f, 0.01f, 0, Faces.Sides, true);
			b.Box(-1f, 0.24f, -0.34f, 1f, 0.50f, 0.34f, 0f, 0, Faces.Sides, true);
			b.Box(-1f, 0.50f, -0.48f, 1f, 0.56f, 0.48f, 0.012f, 0, Faces.Sides, true);
			b.Box(-1f, 0.56f, -0.58f, 1f, 0.72f, 0.58f, 0.03f, 0, Faces.Sides, true);
			b.SolidBetween(-1f, 0f, -0.42f, 1f, 0.72f, 0.42f);
			if (!b.Middling) return;
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, new Vector3(0f, side * 180f, 0f));
				for (int i = 0; i < 3; i++)
				{
					float x = -2f / 3f + i * 2f / 3f;
					if (b.Fine)
					{
						// Three upright bars, and a carved round between every two of them.
						for (int k = -1; k <= 1; k++) b.Box(x + k * 0.075f - 0.029f, 0.25f, 0.33f, x + k * 0.075f + 0.029f, 0.49f, 0.375f, 0.012f, 1, Faces.Back);
						b.Box(x - 0.115f, 0.165f, 0.355f, x + 0.115f, 0.195f, 0.385f, 0.006f, 0, Faces.Back);
						if (i < 2)
						{
							b.Push(new Vector3(x + 1f / 3f, 0.37f, 0.33f));
							b.Extrude(Star(8, 0.088f, 0.052f), 0f, 0.022f, 0f, -1, false);
							b.Ball(new Vector3(0f, 0f, 0.022f), new Vector3(0.032f, 0.032f, 0.014f), 7);
							b.Pop();
						}
					}
					else b.Box(x - 0.105f, 0.25f, 0.33f, x + 0.105f, 0.49f, 0.375f, 0f, 1, Faces.Back);
				}
				// Teeth under the cornice.
				for (int i = 0; i < 10 && b.Fine; i++) b.Box(-0.95f + i * 0.2f, 0.505f, 0.46f, -0.85f + i * 0.2f, 0.565f, 0.535f, 0f, 0, Faces.Back | Faces.Top);
				b.Pop();
			}
		}

		/// <summary>A low gable of 6 m by 1.3 m that lies on the beams, a sun and its rays carved in it; 0.8 m deep.</summary>
		private static void Pediment(PieceBuilder b)
		{
			b.Use(Surface.Carved);
			b.Extrude(new[] { new Vector2(-2.9f, 0f), new Vector2(2.9f, 0f), new Vector2(0f, 1.16f) }, -0.32f, 0.24f, 0f, 0);
			for (int k = -1; k <= 1; k += 2)
			{
				// Two raking cornices that meet at the top.
				var foot = new Vector3(k * 3.32f, 0.02f, -0.04f);
				var top = new Vector3(0f, 1.34f, -0.04f);
				Vector3 along = StructureMath.Unit(top - foot), up = Vector3.Cross(along, new Vector3(0f, 0f, k));
				if (up.y < 0f) up *= -1f;
				var corners = new Vector3[8];
				for (int i = 0; i < 8; i++)
				{
					Vector3 end = (i & 1) == 0 == k < 0 ? foot : top;
					bool high = (i & 2) != 0;
					Vector3 p = end + new Vector3(0f, high ? 0.10f : -0.08f, 0f);
					corners[i] = new Vector3(p.x, p.y, (i & 4) == 0 ? -0.52f : 0.52f);
				}
				b.Hexa(corners, 0.03f, 0);
			}
			if (b.Middling)
			{
				b.Push(new Vector3(0f, 0.44f, 0.235f));
				b.Extrude(Star(16, 0.36f, 0.24f), 0f, 0.05f, 0.012f, -1, false);
				b.Ball(new Vector3(0f, 0f, 0.05f), new Vector3(0.17f, 0.17f, 0.075f), 14);
				b.Pop();
				// Palm-like curls run out to the corners.
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < 4 && b.Fine; i++)
					{
						float x = k * (0.62f + i * 0.46f), size = 0.21f - i * 0.040f;
						b.Tube(Smooth(new[] { new Vector3(x - k * 0.18f, 0.06f, 0.25f), new Vector3(x, 0.05f + size * 0.6f, 0.25f), new Vector3(x + k * 0.10f, 0.05f + size * 1.5f, 0.25f), new Vector3(x + k * 0.20f, 0.05f + size, 0.25f), new Vector3(x + k * 0.12f, 0.05f + size * 0.7f, 0.25f) }, 3), 0.030f, 5);
					}
				}
			}
			b.SolidBetween(-2.4f, 0f, -0.4f, 2.4f, 0.5f, 0.4f);
			b.SolidBetween(-1.1f, 0.5f, -0.4f, 1.1f, 1.1f, 0.4f);
		}

		/// <summary>A shaft on the ground, in one length broken across or in drums that rolled apart.</summary>
		private static void FallenShaft(PieceBuilder b, int look)
		{
			b.Use(Surface.Carved);
			// The rough ends have dice of their own: how many corners they have depends on the level, where the drums lie must not.
			StructureRandom random = b.Random, rough = Snapped.Dice("drums");
			int count = look == 0 ? 2 : 4;
			float at = -1.55f;
			for (int k = 0; k < count; k++)
			{
				float length = look == 0 ? (k == 0 ? 1.75f : 1.05f) : random.Between(0.58f, 0.74f), r = 0.335f - k * 0.045f / count;
				float turn = look == 0 ? (k == 0 ? 3f : -14f) : random.Between(-24f, 24f), roll = random.Between(0f, 40f);
				b.Push(new Vector3(at, r * 0.86f, look == 0 ? k * 0.10f : random.Between(-0.18f, 0.18f)), new Vector3(0f, 90f + turn, 0f));
				int flutes = 16, around = b.Fine ? flutes * 2 : b.Middling ? 12 : 6;
				var rings = new List<Vector3[]>();
				for (int e = 0; e <= 2; e++)
				{
					float t = e / 2f, jag = e == 2 || k > 0 && e == 0 ? 0.055f : 0f;
					var ring = new Vector3[around];
					for (int i = 0; i < around; i++)
					{
						StructureMath.SinCos(-360f * i / around + roll, out float s, out float c);
						float rr = r * (b.Fine && i % 2 == 1 ? 0.92f : 1.01f);
						ring[i] = new Vector3(s * rr, c * rr, length * t + (jag > 0f ? rough.Between(-jag, jag) : 0f));
					}
					rings.Add(ring);
				}
				b.Loft(rings, true, true, 32f);
				b.Solid(new Vector3(0f, 0f, length * 0.5f), new Vector3(r * 1.6f, r * 1.7f, length));
				b.Pop();
				at += length + (look == 0 ? 0.10f : random.Between(0.10f, 0.24f));
			}
		}
	}
}
