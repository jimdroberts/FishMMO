using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What grows, drips, shines or spins where no sun comes.</summary>
	internal static partial class CaveParts
	{
		private static void Dark(List<BuiltinPiece> list)
		{
			list.Add(CavePart.WebCurtain, Facing.Any, "Web Between Trunks", b =>
			{
				// A wheel web 6 m wide between two dead trunks 5.6 m high.
				for (int k = -1; k <= 1; k += 2) Snag(b, V(k * 3.0f, 0f, 0f), 5.9f, 0.26f, k > 0 ? 31 : 32);
				Vector3 hub = V(0.2f, 3.0f, 0f);
				var rim = new[] { V(-2.85f, 0.7f, 0f), V(-2.9f, 2.2f, 0f), V(-2.95f, 3.9f, 0f), V(-2.8f, 5.3f, 0f), V(-1.0f, 4.95f, 0f), V(1.1f, 4.95f, 0f), V(2.85f, 5.35f, 0f), V(2.95f, 3.7f, 0f), V(2.9f, 2.1f, 0f), V(2.8f, 0.6f, 0f), V(1.2f, 0.9f, 0f), V(-1.1f, 0.95f, 0f) };
				Web(b, hub, rim, b.Fine ? 11 : b.Middling ? 6 : 3, V(0f, 0f, 0.10f));
				for (int i = 0; i < 2 && b.Middling; i++) CocoonAt(b, V(-1.1f + 2.3f * i, 2.15f + 0.9f * i, 0.12f), 0.42f, 0.14f, 41 + i);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 3.0f - 0.3f, 0f, -0.3f, k * 3.0f + 0.3f, 5.5f, 0.3f);
			});
			list.Add(CavePart.WebSheet, Facing.Any, "Funnel Web", b =>
			{
				// A sheet 7 m across, hung low over the ground, that sinks into a tube where somebody sits.
				int spokes = b.Fine ? 22 : 11, rings = b.Fine ? 12 : b.Middling ? 7 : 3;
				float High(float r, float a) => 0.10f + 0.34f * r * r + 0.06f * (float)Math.Sin(a * 0.05236f) * r - (r < 0.22f ? 0.5f * (0.22f - r) / 0.22f : 0f) * 0.15f;
				Vector3 Out(float a, float r)
				{
					StructureMath.SinCos(a, out float s, out float c);
					float reach = 3.45f * (0.86f + 0.14f * (float)Math.Sin(a * 0.1222f + 1f));
					return V(s * reach * r, High(r, a), c * reach * r - 0.4f * (1f - r));
				}
				Vector3 At(int spoke, float r) => Out(spoke * 360f / spokes, r);
				b.Use(Swatch.Linen);
				for (int i = 0; i < spokes; i++)
				{
					b.Tube(new[] { At(i, 0.10f), At(i, 0.45f), At(i, 1.0f) }, 0.010f, 3, null, false);
					Vector3 end = At(i, 1f);
					b.Tube(new[] { end, V(end.x * 1.10f, i % 3 == 0 ? 0.55f : 0f, end.z * 1.10f) }, 0.012f, 3, null, false);
				}
				for (int k = 1; k <= rings; k++)
				{
					float r = 0.10f + 0.90f * k / rings;
					var line = new List<Vector3>();
					for (int i = 0; i <= spokes; i++) line.Add(At(i % spokes, r - 0.012f * (i % 2)));
					b.Tube(line, 0.007f, 3, null, false);
				}
				// The tube: spun so thick it is almost cloth.
				b.Lathe(V(0f, 0.02f, -0.4f), new[] { new Vector2(0.95f, 0.14f), new Vector2(0.62f, 0.13f), new Vector2(0.45f, 0.22f), new Vector2(0.42f, 0.30f), new Vector2(0.36f, 0.22f), new Vector2(0.30f, 0f) }, b.Sides(16), 0f, 360f, 70f);
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, 0.04f, -0.4f), new[] { new Vector2(0.36f, 0.08f), new Vector2(0f, 0f) }, b.Sides(12));
				b.Use(Surface.Timber);
				for (int i = 0; i < 7; i++)
				{
					// The same places on every level, or a player bumps into a stake that is drawn elsewhere.
					Vector3 at = Out(i * 3 * 360f / 22f, 1f);
					b.Tube(new[] { V(at.x * 1.10f, -0.1f, at.z * 1.10f), V(at.x * 1.08f, 0.8f, at.z * 1.12f), V(at.x * 1.16f, 1.5f, at.z * 1.06f) }, 0.05f, 5, new[] { 1f, 0.7f, 0.15f });
					b.SolidBetween(at.x * 1.09f - 0.09f, 0f, at.z * 1.11f - 0.09f, at.x * 1.09f + 0.09f, 1.3f, at.z * 1.11f + 0.09f);
				}
				// The threads hold whoever walks into them: a low body with six sides.
				for (int i = 0; i < 3; i++) b.Solid(V(0f, 0.22f, 0f), V(5.6f, 0.44f, 3.2f), 0f, i * 60f);
				for (int i = 0; i < 3 && b.Middling; i++) CocoonAt(b, Out((i * 7 + 3) * 360f / 22f, 0.6f) + V(0f, 0.10f, 0f), 0.30f, 0.12f, 51 + i);
			});
			list.Add(CavePart.Cocoon, Facing.Any, "Cocoon Hanging", b =>
			{
				// Hangs from a thread, its pivot at the hook: as long as a person.
				b.Use(Swatch.Linen);
				b.Round(V(0f, 0f, 0f), V(0f, -0.62f, 0f), 0.015f, 0.03f, 5, false, false);
				CocoonAt(b, V(0f, -1.55f, 0f), 1.0f, 0.34f, 61);
			});
			list.Add(CavePart.EggSac, Facing.Any, "Spider Eggs", b =>
			{
				StructureRandom random = b.Random;
				for (int i = 0; i < 9; i++)
				{
					float r = random.Between(0.13f, 0.26f), a = i * 137.5f, d = 0.13f * (float)Math.Sqrt(i) * 1.5f;
					StructureMath.SinCos(a, out float s, out float c);
					b.Use(i % 4 == 0 ? Swatch.Cream : Swatch.Linen);
					b.Ball(V(s * d, r * 0.85f + (i < 3 ? 0.20f : 0f), c * d), V(r, r * 1.12f, r), b.Sides(10));
				}
				b.Use(Swatch.Linen);
				for (int i = 0; i < (b.Fine ? 12 : 5); i++)
				{
					StructureMath.SinCos(i * 31f, out float s, out float c);
					b.Tube(new[] { V(s * 0.35f, 0.32f, c * 0.35f), V(s * 0.75f, 0.10f, c * 0.75f), V(s * 1.05f, 0.0f, c * 1.05f) }, 0.010f, 3, null, false);
				}
				b.SolidBetween(-0.5f, 0f, -0.5f, 0.5f, 0.5f, 0.5f);
			});
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(CavePart.Crystals, Facing.Any, "Crystal Cluster " + "ABC"[i], b =>
				{
					var random = new StructureRandom(284 + kind, 5u);
					int count = b.Fine ? 13 + kind * 3 : b.Middling ? 9 : 5;
					b.Use(Surface.Crystal);
					for (int k = 0; k < count; k++)
					{
						float a = k * 137.5f + kind * 50f, out_ = 0.12f * (float)Math.Sqrt(k), tilt = 0.10f + 0.16f * out_ * 6f;
						StructureMath.SinCos(a, out float s, out float c);
						float tall = (kind == 0 ? 1.35f : kind == 1 ? 0.95f : 1.7f) * (1f - 0.052f * k) * random.Between(0.75f, 1.1f);
						b.Use(Surface.Crystal);
						CrystalAt(b, V(s * out_, -0.12f, c * out_), V(s * tilt, 1f, c * tilt), Math.Max(0.22f, tall), 0.075f + 0.055f * tall);
					}
					b.Use(Surface.Rock);
					for (int k = 0; k < (b.Middling ? 7 : 3); k++)
					{
						StructureMath.SinCos(k * (b.Middling ? 51f : 120f), out float s, out float c);
						b.Boulder(V(s * 0.52f, 0.04f, c * 0.52f), V(random.Between(0.2f, 0.32f), 0.16f, 0.22f), 0.4f, b.Fine ? 5 : 3);
					}
					b.Mark(MarkKind.Magic, V(0f, 0.7f, 0f), 1.1f);
					b.SolidBetween(-0.62f, 0f, -0.42f, 0.62f, 0.9f, 0.42f);
					b.SolidBetween(-0.42f, 0f, -0.62f, 0.42f, 0.9f, 0.62f);
				});
			}
			list.Add(CavePart.GreatCrystal, Facing.Any, "Great Crystal", b =>
			{
				b.Use(Surface.Crystal);
				CrystalAt(b, V(0f, -0.3f, 0f), V(0.10f, 1f, 0.06f), 4.6f, 0.62f);
				CrystalAt(b, V(0.5f, -0.3f, 0.2f), V(0.55f, 1f, 0.25f), 2.7f, 0.36f);
				CrystalAt(b, V(-0.55f, -0.3f, 0.1f), V(-0.50f, 1f, 0.15f), 3.0f, 0.40f);
				CrystalAt(b, V(0.1f, -0.3f, 0.6f), V(0.05f, 1f, 0.62f), 2.0f, 0.30f);
				CrystalAt(b, V(0f, -0.3f, -0.6f), V(-0.12f, 1f, -0.55f), 2.4f, 0.33f);
				CrystalAt(b, V(-0.6f, -0.3f, 0.75f), V(-0.7f, 1f, 0.7f), 1.2f, 0.2f);
				CrystalAt(b, V(0.8f, -0.3f, -0.55f), V(0.8f, 1f, -0.6f), 1.4f, 0.22f);
				var s = new Sculptor { Floor = -0.25f, Wear = 0.09f, WearScale = 1.7f, Seed = 285, Blend = 0.4f };
				s.Egg(V(0f, -0.25f, 0f), V(1.75f, 0.75f, 1.55f));
				s.Egg(V(1.0f, -0.25f, 0.6f), V(0.9f, 0.6f, 0.8f));
				s.Make(b, Surface.Rock, 0.17f, 700, 260, 60);
				b.Mark(MarkKind.Magic, V(0f, 2f, 0f), 2.4f);
				b.SolidBetween(-1.0f, 0f, -0.9f, 1.1f, 2.6f, 0.95f);
				s.Fill(b, V(-2f, -0.1f, -1.8f), V(2f, 0.5f, 1.8f), 0.5f);
			});
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(CavePart.Stalagmite, Facing.Any, "Stalagmites " + "ABC"[i], b =>
				{
					var random = new StructureRandom(296 + kind, 5u);
					var s = new Sculptor { Floor = -0.2f, Wear = 0.05f, WearScale = 3f, Seed = 296 + kind, Blend = 0.16f };
					int count = 3 + kind;
					for (int k = 0; k < count; k++)
					{
						StructureMath.SinCos(k * 137.5f + kind * 40f, out float si, out float co);
						float d = 0.36f * (float)Math.Sqrt(k), tall = (kind == 0 ? 2.4f : kind == 1 ? 1.7f : 3.0f) * (1f - 0.17f * k), r = 0.13f + 0.085f * tall;
						Vector3 foot = V(si * d, -0.2f, co * d);
						// Drop by drop: a stack of rings, each a little smaller and never quite on the last.
						int rings = 5;
						for (int n = 0; n < rings; n++)
						{
							float t0 = n / (float)rings, t1 = (n + 1f) / rings;
							Vector3 a = foot + V(random.Between(-0.02f, 0.02f), t0 * tall, random.Between(-0.02f, 0.02f)), c = foot + V(random.Between(-0.02f, 0.02f), t1 * tall, random.Between(-0.02f, 0.02f));
							s.Bone(a, c, r * (1f - t0 * 0.80f) * 1.10f, r * (1f - t1 * 0.84f) * 0.90f, 0.03f);
						}
					}
					s.Egg(V(0f, -0.22f, 0f), V(0.85f, 0.34f, 0.8f));
					s.Make(b, Surface.Rock, 0.085f, 1500, 480, 90);
					b.SolidBetween(-0.42f, 0f, -0.42f, 0.42f, 1.5f, 0.42f);
				});
			}
			list.Add(CavePart.Carving, Facing.Any, "Cave Carving", b =>
			{
				// A slab of rock whose face carries a hunt and a sun, cut by people who had no iron. 3.2 × 2.6 m.
				PictureStone(b, 287);
				b.Push(V(0f, 0f, 0.115f), V(-4f, 0f, 0f));
				b.Use(Surface.Carved);
				Hunt(b, 0.035f, 0.05f);
				b.Pop();
			});
			list.Add(CavePart.Painting, Facing.Any, "Cave Painting", b =>
			{
				// The same people with ochre, and the hands of whoever painted it.
				PictureStone(b, 290);
				b.Push(V(0f, 0f, 0.085f), V(-4f, 0f, 0f));
				b.Use(Swatch.Clay);
				Hunt(b, 0.016f, 0.05f);
				b.Use(Swatch.Red);
				for (int i = 0; i < 4 && b.Middling; i++) Hand(b, V(-1.2f + 0.34f * i, 0.42f + 0.10f * (i % 2), 0f), 0.12f, i * 13f - 20f);
				b.Pop();
			});
			for (int i = 0; i < 2; i++)
			{
				int kind = i;
				list.Add(CavePart.GlowCaps, Facing.Any, kind == 0 ? "Glow Caps" : "Glow Caps Tall", b =>
				{
					var random = new StructureRandom(288 + kind, 5u);
					for (int k = 0; k < (b.Fine ? 9 : 5); k++)
					{
						StructureMath.SinCos(k * 137.5f, out float s, out float c);
						float d = 0.12f * (float)Math.Sqrt(k), tall = (kind == 0 ? 0.30f : 0.62f) * random.Between(0.5f, 1.1f), r = (kind == 0 ? 0.13f : 0.10f) * random.Between(0.7f, 1.2f);
						Cap(b, V(s * d, 0f, c * d), V(s * d * 0.5f, 0f, c * d * 0.5f), tall, r, kind == 0 ? 0.62f : 1.1f, true);
					}
					b.Mark(MarkKind.Magic, V(0f, 0.35f, 0f), 0.55f);
				});
			}
			list.Add(CavePart.GreatCap, Facing.Any, "Great Mushroom", b =>
			{
				Cap(b, Vector3.zero, V(0.18f, 0f, 0.05f), 2.6f, 1.25f, 0.55f, false);
				Cap(b, V(0.95f, 0f, 0.35f), V(0.15f, 0f, 0.1f), 1.35f, 0.62f, 0.6f, false);
				Cap(b, V(-0.55f, 0f, 0.65f), V(-0.1f, 0f, 0.1f), 0.75f, 0.36f, 0.7f, false);
				b.Mark(MarkKind.Magic, V(0.1f, 2.2f, 0f), 1.2f);
				b.SolidBetween(-0.25f, 0f, -0.25f, 0.35f, 2.2f, 0.25f);
				b.SolidBetween(0.8f, 0f, 0.2f, 1.15f, 1.2f, 0.5f);
			});
			list.Add(CavePart.Fossil, Facing.Any, "Bones In The Rock", b =>
			{
				// The skull and neck of something huge, half out of a slab of rock 5 m wide.
				var s = new Sculptor { Floor = -0.3f, Wear = 0.10f, WearScale = 1.3f, Seed = 293, Blend = 0.2f };
				s.Block(V(0f, 0.95f, -0.75f), V(2.6f, 1.55f, 0.75f), 0.3f, V(-7f, 4f, 2f));
				s.Block(V(-1.2f, 0.4f, -0.4f), V(1.5f, 0.8f, 0.7f), 0.25f, V(0f, -8f, 4f));
				s.Make(b, Surface.Rock, 0.15f, 1700, 560, 110);
				b.Use(Surface.Bone);
				b.Push(V(-1.15f, 1.35f, 0.02f), V(0f, 10f, 6f));
				var skull = new Sculptor { Blend = 0.10f, Seed = 12, Wear = 0.01f };
				skull.Egg(V(0f, 0f, 0f), V(0.52f, 0.36f, 0.30f));
				skull.Limb(new[] { V(-0.25f, -0.02f, 0.05f), V(-0.85f, -0.10f, 0.06f), V(-1.12f, -0.16f, 0.05f) }, new[] { 0.27f, 0.20f, 0.12f });
				skull.Limb(new[] { V(0.05f, -0.28f, 0.05f), V(-0.55f, -0.44f, 0.08f), V(-1.02f, -0.42f, 0.05f) }, new[] { 0.10f, 0.09f, 0.06f }, 0.04f);
				skull.Curve(new[] { V(0.35f, 0.22f, 0.05f), V(0.75f, 0.45f, 0.10f), V(1.15f, 0.42f, 0.10f) }, new[] { 0.11f, 0.08f, 0.02f }, 3, 0.05f);
				skull.Egg(V(-0.08f, 0.06f, 0.27f), V(0.15f, 0.12f, 0.16f), default, 0.03f, true);
				skull.Egg(V(-1.0f, -0.06f, 0.20f), V(0.07f, 0.04f, 0.10f), default, 0.02f, true);
				skull.Make(b, Surface.Bone, 0.055f, 1500, 480, 90);
				for (int i = 0; i < 8 && b.Middling; i++) b.Lathe(V(-0.42f - 0.085f * i, -0.24f - 0.008f * i, 0.16f - 0.012f * i), new[] { new Vector2(0f, -0.10f), new Vector2(0.026f, 0.02f) }, 5);
				b.Pop();
				// The neck and the first ribs, disappearing into the stone.
				for (int i = 0; i < 9; i++)
				{
					float t = i / 8f;
					Vector3 at = V(-0.55f + 2.6f * t, 1.32f - 0.35f * (float)Math.Sin(t * 3.1f), 0.12f - 0.10f * t);
					b.Ball(at, V(0.14f, 0.17f, 0.14f) * (1f - 0.1f * t), b.Sides(9));
					if (b.Middling) b.Beam(at, at + V(0.03f, 0.34f, 0.02f), 0.05f, 0.09f, V(0f, 0f, 1f), 0.012f);
					if (i > 4) b.Tube(new[] { at, at + V(0.05f, -0.35f, 0.18f), at + V(0.02f, -0.80f, 0.05f) }, 0.05f, b.Sides(6), new[] { 1f, 0.9f, 0.4f });
				}
				b.SolidBetween(-2.5f, 0f, -1.4f, 2.5f, 2.3f, 0.15f);
			});
			list.Add(CavePart.Geode, Facing.Any, "Geode", b =>
			{
				// A hollow ball of rock split open, crystals inside. 1.6 m.
				var s = new Sculptor { Floor = -0.15f, Wear = 0.05f, WearScale = 2.4f, Seed = 295, Blend = 0.05f };
				s.Egg(V(0f, 0.62f, 0f), V(0.95f, 0.86f, 0.80f), V(-20f, 0f, 0f));
				s.Block(V(0f, 0.95f, 0.98f), V(1.6f, 1.4f, 0.75f), 0.02f, V(-20f, 0f, 0f), 0.02f, true);
				s.Egg(V(0f, 0.68f, 0.28f), V(0.68f, 0.60f, 0.58f), V(-20f, 0f, 0f), 0.04f, true);
				s.Make(b, Surface.Rock, 0.085f, 900, 320, 70);
				b.Use(Surface.Crystal);
				var random = new StructureRandom(77, 5u);
				for (int i = 0; i < (b.Fine ? 34 : b.Middling ? 16 : 6); i++)
				{
					Vector3 d = StructureMath.Unit(V(random.Between(-1f, 1f), random.Between(-0.9f, 0.9f), random.Between(-1f, 0.15f)));
					CrystalAt(b, V(0f, 0.68f, 0.26f) + V(d.x * 0.66f, d.y * 0.58f, d.z * 0.56f), d * -1f, random.Between(0.16f, 0.34f), random.Between(0.04f, 0.07f));
				}
				b.Mark(MarkKind.Magic, V(0f, 0.75f, 0.5f), 0.8f);
				b.SolidBetween(-0.85f, 0f, -0.75f, 0.85f, 1.35f, 0.35f);
			});
			list.Add(CavePart.DeadTrunk, Facing.Any, "Dead Trunk", b => { Snag(b, Vector3.zero, 5.2f, 0.27f, 77); b.SolidBetween(-0.28f, 0f, -0.28f, 0.28f, 4.5f, 0.28f); });
			list.Add(CavePart.HotPool, Facing.Any, "Hot Pool", b =>
			{
				// Steps of lime with warm water in them; the largest 3.4 m across.
				var s = new Sculptor { Floor = -0.2f, Wear = 0.045f, WearScale = 2f, Seed = 297, Blend = 0.18f };
				var pools = new[] { (V(0f, 0.72f, -1.2f), 1.7f), (V(1.7f, 0.42f, 0.5f), 1.15f), (V(-1.5f, 0.38f, 0.7f), 1.25f), (V(0.3f, 0.18f, 1.9f), 1.0f) };
				foreach ((Vector3 at, float r) in pools) s.Egg(V(at.x, -0.2f, at.z), V(r * 1.18f, at.y + 0.36f, r * 1.12f));
				foreach ((Vector3 at, float r) in pools) s.Egg(V(at.x, at.y + 0.28f, at.z), V(r * 0.98f, 0.42f, r * 0.93f), default, 0.06f, true);
				s.Make(b, Surface.Carved, 0.17f, 2600, 850, 150);
				b.Use(Swatch.Water);
				foreach ((Vector3 at, float r) in pools) b.Lathe(at + V(0f, 0.04f, 0f), new[] { new Vector2(r * 0.96f, 0f), new Vector2(0f, 0f) }, b.Sides(20));
				b.Mark(MarkKind.Smoke, V(0f, 0.85f, -1.2f), 0.5f);
				b.SolidBetween(-1.7f, 0f, -2.6f, 1.7f, 0.7f, 0.2f);
			});
			list.Add(CavePart.Leaves, Facing.Any, "Bed Of Leaves", b =>
			{
				b.Use(Surface.Hay);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.25f, 0f), new Vector2(1.15f, 0.12f), new Vector2(0.85f, 0.20f), new Vector2(0.45f, 0.13f), new Vector2(0f, 0.10f) }, b.Sides(16), 0f, 360f, 70f);
				StructureRandom random = b.Random;
				for (int i = 0; i < (b.Fine ? 40 : b.Middling ? 14 : 0); i++)
				{
					StructureMath.SinCos(random.Between(0f, 360f), out float s, out float c);
					float r = random.Between(0.6f, 1.3f), turn = random.Between(-0.3f, 0.3f);
					b.Beam(V(s * r, 0.10f, c * r), V(s * (r + 0.1f) + c * turn, random.Between(0.05f, 0.24f), c * (r + 0.1f) - s * turn), 0.03f, 0.012f, V(0f, 1f, 0f), 0f);
				}
			});
		}

		/// <summary>A six-sided crystal with a point; the material is the one in use.</summary>
		internal static void CrystalAt(PieceBuilder b, Vector3 foot, Vector3 along, float length, float radius)
		{
			Vector3 up = StructureMath.Unit(along), side = StructureMath.Unit(Vector3.Cross(up, Math.Abs(up.z) < 0.9f ? V(0f, 0f, 1f) : V(1f, 0f, 0f))), front = Vector3.Cross(side, up);
			var low = new Vector3[6];
			var high = new Vector3[6];
			for (int i = 0; i < 6; i++)
			{
				StructureMath.SinCos(i * 60f + 13f, out float s, out float c);
				Vector3 o = (side * s + front * c) * (radius * (i % 2 == 0 ? 1.06f : 0.92f));
				low[i] = foot + o * 0.88f;
				high[i] = foot + o + up * (length * (0.74f + 0.05f * (i % 3)));
			}
			Vector3 tip = foot + up * length + side * (radius * 0.18f);
			for (int i = 0; i < 6; i++)
			{
				int n = (i + 1) % 6;
				b.Quad(low[i], low[n], high[n], high[i]);
				b.Triangle(high[i], high[n], tip);
			}
		}

		internal static void Cap(PieceBuilder b, Vector3 foot, Vector3 lean, float tall, float radius, float dome, bool glow)
		{
			b.Use(Swatch.Cream);
			int sides = b.Sides(glow ? 8 : 16);
			b.Tube(new[] { foot, foot + lean * 0.6f + V(0f, tall * 0.55f, 0f), foot + lean + V(0f, tall, 0f) }, radius * 0.24f, sides, new[] { 1.25f, 0.85f, 0.9f });
			Vector3 top = foot + lean + V(0f, tall, 0f);
			if (!glow) b.Lathe(top - V(0f, tall * 0.18f, 0f), new[] { new Vector2(radius * 0.24f, 0.05f), new Vector2(radius * 0.40f, 0f), new Vector2(radius * 0.23f, 0.08f) }, sides);
			b.Use(glow ? Surface.Glow : Surface.Coral);
			b.Lathe(top, new[] { new Vector2(radius * 0.96f, -radius * 0.10f), new Vector2(radius, 0f), new Vector2(radius * 0.86f, radius * dome * 0.42f), new Vector2(radius * 0.55f, radius * dome * 0.80f), new Vector2(radius * 0.22f, radius * dome * 0.97f), new Vector2(0f, radius * dome) }, sides, 0f, 360f, 70f);
			b.Use(Swatch.Cream);
			b.Lathe(top, new[] { new Vector2(0f, radius * 0.06f), new Vector2(radius * 0.5f, radius * 0.02f), new Vector2(radius * 0.96f, -radius * 0.10f) }, sides, 0f, 360f, 70f);
			if (glow || !b.Fine) return;
			// Gills under it, spots on it.
			for (int i = 0; i < 26; i++)
			{
				StructureMath.SinCos(i * 360f / 26f, out float s, out float c);
				b.Beam(top + V(s * radius * 0.26f, radius * 0.02f, c * radius * 0.26f), top + V(s * radius * 0.93f, -radius * 0.10f, c * radius * 0.93f), 0.012f, radius * 0.07f, V(0f, 1f, 0f), 0f);
			}
			b.Use(Surface.Glow);
			for (int i = 0; i < 12; i++)
			{
				StructureMath.SinCos(i * 137.5f, out float s, out float c);
				float r = 0.28f + 0.055f * i;
				float y = dome * (float)Math.Sqrt(Math.Max(0f, 1f - r * r * 0.96f));
				b.Ball(top + V(s * r, y * 0.98f, c * r) * radius, V(radius * 0.085f, radius * 0.03f, radius * 0.085f), 7);
			}
		}

		private static void CocoonAt(PieceBuilder b, Vector3 middle, float half, float thick, int seed)
		{
			var random = new StructureRandom(seed, 3u);
			b.Use(Swatch.Linen);
			// Shoulders, waist, knees: somebody is in there.
			b.Lathe(middle, new[] { new Vector2(0f, -half), new Vector2(thick * 0.55f, -half * 0.96f), new Vector2(thick * 0.66f, -half * 0.84f), new Vector2(thick * 0.58f, -half * 0.70f), new Vector2(thick * 0.80f, -half * 0.38f), new Vector2(thick * 0.86f, -half * 0.08f), new Vector2(thick, half * 0.36f), new Vector2(thick * 0.92f, half * 0.55f), new Vector2(thick * 0.55f, half * 0.68f), new Vector2(thick * 0.58f, half * 0.82f), new Vector2(thick * 0.32f, half * 0.96f), new Vector2(0f, half) }, b.Sides(12), 0f, 360f, 70f);
			if (!b.Middling) return;
			b.Use(Swatch.Cream);
			for (int i = 0; i < (b.Fine ? 9 : 4); i++)
			{
				float y = random.Between(-0.8f, 0.75f), tilt = random.Between(-0.25f, 0.25f), r = thick * Sculptor.Read(y, (-1f, 0.3f), (-0.84f, 0.67f), (-0.7f, 0.60f), (-0.38f, 0.82f), (0f, 0.90f), (0.38f, 1.04f), (0.7f, 0.62f), (1f, 0.2f)) + 0.006f;
				var loop = new List<Vector3>();
				for (int k = 0; k <= 12; k++)
				{
					StructureMath.SinCos(k * 30f, out float s, out float c);
					loop.Add(middle + V(s * r, y * half + s * tilt * thick, c * r));
				}
				b.Tube(loop, 0.012f, 3, null, false);
			}
		}

		/// <summary>A wheel of threads: spokes from a hub to points on a rim, sagging rings between them.</summary>
		private static void Web(PieceBuilder b, Vector3 hub, Vector3[] rim, int rings, Vector3 belly)
		{
			b.Use(Swatch.Linen);
			Vector3 At(int spoke, float t) => hub + (rim[spoke % rim.Length] - hub) * t + belly * (4f * t * (1f - t));
			int sides = 3;
			for (int i = 0; i < rim.Length; i++) b.Tube(b.Fine ? new[] { hub, At(i, 0.35f), At(i, 0.7f), At(i, 1f) } : new[] { hub, At(i, 1f) }, 0.012f, sides, null, false);
			for (int k = 1; k <= rings; k++)
			{
				float t = 0.08f + 0.80f * k / rings;
				var line = new List<Vector3>();
				for (int i = 0; i <= rim.Length; i++)
				{
					line.Add(At(i, t));
					if (i == rim.Length || !b.Fine) continue;
					// Each thread hangs towards the hub between two spokes.
					Vector3 half = (At(i, t) + At(i + 1, t)) * 0.5f;
					line.Add(half + (hub - half) * 0.07f);
				}
				b.Tube(line, 0.008f, sides, null, false);
			}
		}

		/// <summary>A dead tree: a leaning trunk, broken boughs.</summary>
		private static void Snag(PieceBuilder b, Vector3 foot, float tall, float radius, int seed)
		{
			var random = new StructureRandom(seed, 3u);
			b.Use(Surface.Log);
			float lean = random.Between(-0.12f, 0.12f), bow = random.Between(-0.25f, 0.25f);
			Vector3 At(float t) => foot + V(lean * tall * t + bow * (float)Math.Sin(t * 3.1f), tall * t - 0.15f, 0.14f * (float)Math.Sin(t * 5f + seed));
			int steps = b.Fine ? 9 : b.Middling ? 5 : 2;
			var path = new List<Vector3>();
			var sizes = new List<float>();
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps;
				path.Add(At(t));
				sizes.Add((1f - 0.62f * t) * (1f + 0.7f * (float)Math.Exp(-t * 14f)));
			}
			b.Tube(path, radius, b.Sides(11), sizes);
			for (int i = 0; i < (b.Middling ? 6 : 2); i++)
			{
				float t = 0.42f + 0.10f * i, reach = random.Between(0.5f, 1.3f);
				StructureMath.SinCos(random.Between(0f, 360f), out float s, out float c);
				Vector3 at = At(t);
				b.Tube(new[] { at, at + V(s * reach * 0.55f, reach * 0.35f, c * reach * 0.55f), at + V(s * reach, reach * 0.45f, c * reach) }, radius * 0.34f, b.Sides(7), new[] { 1f, 0.6f, 0.2f });
			}
			for (int i = 0; i < 4; i++)
			{
				StructureMath.SinCos(i * 90f + seed * 17f, out float s, out float c);
				b.Tube(new[] { foot + V(0f, 0.35f, 0f), foot + V(s * radius * 1.7f, 0.10f, c * radius * 1.7f), foot + V(s * radius * 3f, -0.10f, c * radius * 3f) }, radius * 0.5f, b.Sides(6), new[] { 1f, 0.8f, 0.3f });
			}
		}

		/// <summary>A sun, running beasts and small people with spears, on a face about 2.4 m wide and 1.9 high above y = 0.3.</summary>
		private static void Hunt(PieceBuilder b, float deep, float line)
		{
			void S(float x0, float y0, float x1, float y1, float w = 1f) => MonumentsParts.Stroke(b, V(x0, y0, 0f), V(x1, y1, 0f), line * w, deep);
			void Beast(float x, float y, float size, int horns)
			{
				S(x - 0.34f * size, y, x + 0.30f * size, y + 0.05f * size, 4.6f * size);
				S(x + 0.26f * size, y + 0.05f * size, x + 0.50f * size, y + 0.24f * size, 2.4f * size);
				S(x + 0.46f * size, y + 0.23f * size, x + 0.66f * size, y + 0.15f * size, 1.7f * size);
				S(x - 0.28f * size, y - 0.05f, x - 0.42f * size, y - 0.36f * size);
				S(x - 0.20f * size, y - 0.05f, x - 0.14f * size, y - 0.38f * size);
				S(x + 0.18f * size, y - 0.02f, x + 0.12f * size, y - 0.36f * size);
				S(x + 0.26f * size, y - 0.02f, x + 0.44f * size, y - 0.30f * size);
				if (!b.Middling) return;
				for (int i = 0; i < horns; i++)
				{
					float d = i * 0.07f * size;
					S(x + (0.46f + d) * size, y + 0.28f * size, x + (0.32f + d) * size, y + 0.52f * size, 0.7f);
					S(x + (0.32f + d) * size, y + 0.52f * size, x + (0.42f + d) * size, y + 0.66f * size, 0.6f);
				}
				S(x - 0.36f * size, y + 0.02f, x - 0.50f * size, y + 0.14f * size, 0.7f);
			}
			void Hunter(float x, float y)
			{
				S(x, y + 0.12f, x + 0.02f, y + 0.34f, 1.1f);
				S(x, y + 0.13f, x - 0.09f, y - 0.05f);
				S(x, y + 0.13f, x + 0.10f, y - 0.04f);
				S(x - 0.10f, y + 0.27f, x + 0.13f, y + 0.31f, 0.8f);
				b.Ball(V(x + 0.03f, y + 0.41f, 0f), V(0.055f, 0.06f, deep), 7);
				if (b.Middling) S(x + 0.02f, y + 0.22f, x + 0.34f, y + 0.42f, 0.5f);
			}
			Beast(0.35f, 1.55f, 0.95f, 2);
			Beast(-0.15f, 0.92f, 0.70f, 1);
			Beast(0.75f, 0.80f, 0.55f, 0);
			Hunter(-0.95f, 1.30f);
			Hunter(-0.72f, 0.58f);
			Hunter(-1.08f, 0.70f);
			b.Push(V(-0.75f, 2.0f, 0f));
			SacredParts.Sign(b, Vector3.zero, 0, 0.20f, deep);
			b.Pop();
		}

		private static void PictureStone(PieceBuilder b, int seed)
		{
			var s = new Sculptor { Floor = -0.3f, Wear = 0.07f, WearScale = 1.5f, Seed = seed, Blend = 0.1f };
			s.Block(V(0f, 1.05f, -0.42f), V(1.6f, 1.55f, 0.42f), 0.2f, V(-4f, 0f, 2f));
			s.Block(V(0.7f, 0.5f, -0.6f), V(1.2f, 0.9f, 0.5f), 0.2f, V(0f, 14f, -5f));
			// The face people worked on is rubbed flat.
			s.Block(V(0f, 1.3f, 0.66f), V(1.32f, 1.05f, 0.62f), 0.05f, V(-4f, 0f, 0f), 0.05f, true);
			s.Make(b, Surface.Rock, 0.105f, 1900, 640, 110);
			s.Fill(b, V(-1.8f, -0.1f, -1.5f), V(2.2f, 2.3f, 0.3f), 0.4f);
		}

		private static void Hand(PieceBuilder b, Vector3 at, float size, float turn)
		{
			b.Push(at, V(0f, 0f, turn));
			b.Ball(Vector3.zero, V(size * 0.5f, size * 0.55f, 0.012f), 9);
			for (int i = 0; i < 4; i++) MonumentsParts.Stroke(b, V((i - 1.5f) * size * 0.26f, size * 0.35f, 0f), V((i - 1.5f) * size * 0.38f, size * (1.15f - 0.09f * Math.Abs(i - 1.3f)), 0f), size * 0.20f, 0.012f);
			MonumentsParts.Stroke(b, V(size * 0.38f, -size * 0.1f, 0f), V(size * 0.85f, size * 0.32f, 0f), size * 0.20f, 0.012f);
			b.Pop();
		}
	}
}
