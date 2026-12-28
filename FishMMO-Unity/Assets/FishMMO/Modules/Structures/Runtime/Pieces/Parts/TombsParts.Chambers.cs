using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands in tombs and what tombs are made of: coffins, niches, bones, barrows.</summary>
	internal static partial class TombsParts
	{
		private static void Chambers(List<BuiltinPiece> list)
		{
			list.Add(TombsPart.Sarcophagus, Facing.Any, "Sarcophagus Arcade", b => Chest(b, true));
			list.Add(TombsPart.Sarcophagus, Facing.Any, "Sarcophagus Plain", b => Chest(b, false), 0.6f);
			list.Add(TombsPart.LidPlain, Facing.Any, "Lid Coped", b =>
			{
				// Shaped like a small roof with horns at its corners.
				b.Use(Surface.Carved);
				b.Box(-0.52f, 0f, -1.12f, 0.52f, 0.10f, 1.12f, 0.02f, 2, Faces.None, true);
				b.Hexa(new[] { V(-0.48f, 0.10f, -1.08f), V(0.48f, 0.10f, -1.08f), V(-0.07f, 0.34f, -1.04f), V(0.07f, 0.34f, -1.04f), V(-0.48f, 0.10f, 1.08f), V(0.48f, 0.10f, 1.08f), V(-0.07f, 0.34f, 1.04f), V(0.07f, 0.34f, 1.04f) }, 0.015f, 2, Faces.Bottom);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					float x = i % 2 == 0 ? -0.44f : 0.44f, z = i < 2 ? -1.02f : 1.02f;
					b.Lathe(V(x, 0.09f, z), new[] { new Vector2(0.09f, 0f), new Vector2(0.09f, 0.05f), new Vector2(0.06f, 0.13f), new Vector2(0f, 0.19f) }, 8);
				}
				b.SolidBetween(-0.52f, 0f, -1.12f, 0.52f, 0.25f, 1.12f);
			});
			Lid(list, TombsPart.LidKnight, "Lid Knight", new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Helm, Robe = false, Armour = true, Head = Vector3.zero, Seed = 111 }, true);
			Lid(list, TombsPart.LidKnight, "Lid King", new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 0.6f, Mantle = true, Head = Vector3.zero, Seed = 112 }, true);
			Lid(list, TombsPart.LidLady, "Lid Lady", new StatueLook { Pose = StatuePose.Praying, Hat = StatueHat.Diadem, Hair = StatueHair.Long, Woman = true, Head = Vector3.zero, Seed = 113 }, false);
			list.Add(TombsPart.Coffin, Facing.Any, "Wooden Coffin", b =>
			{
				// Widest at the shoulders; the head lies at -z.
				b.Use(Surface.Planks);
				Vector3[] Ring(float grow, float y) => new[] { V(-0.20f - grow, y, 0.98f + grow), V(0.20f + grow, y, 0.98f + grow), V(0.34f + grow, y, -0.45f), V(0.22f + grow, y, -0.92f - grow), V(-0.22f - grow, y, -0.92f - grow), V(-0.34f - grow, y, -0.45f) };
				b.Loft(new List<Vector3[]> { Ring(-0.02f, 0.02f), Ring(0f, 0.36f) }, false, false, 15f);
				b.Use(Surface.Timber);
				b.Loft(new List<Vector3[]> { Ring(0.025f, 0.355f), Ring(0.025f, 0.395f), Ring(-0.05f, 0.45f) }, true, true, 15f);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 6 && b.Fine; i++) b.Ball(V(i % 2 == 0 ? -0.28f : 0.28f, 0.42f, -0.6f + 0.6f * (i / 2)), V(0.018f), 5);
				b.SolidBetween(-0.34f, 0f, -0.95f, 0.34f, 0.44f, 1f);
			});
			// A scaffold of poles for the dead: the bed is 2.6 up, the forked legs rise past it.
			list.Add(TombsPart.SkyBier, Facing.Any, "Sky Bier", b =>
			{
				StructureRandom random = b.Random;
				b.Use(Surface.Log);
				for (int c = 0; c < 4; c++)
				{
					float sx = c < 2 ? 1f : -1f, sz = c % 2 == 0 ? 1f : -1f;
					Vector3 foot = V(sx * 0.86f, -0.15f, sz * 1.12f), fork = V(sx * 0.66f, 2.62f, sz * 0.92f);
					b.Round(foot, fork, 0.075f, 0.055f, b.Sides(7), false, false);
					b.Round(fork, fork + V(sx * 0.14f, random.Between(0.32f, 0.5f), sz * 0.05f), 0.05f, 0.03f, b.Sides(6), false, true);
					b.Round(fork, fork + V(-sx * 0.05f, random.Between(0.22f, 0.36f), sz * 0.14f), 0.045f, 0.028f, b.Sides(6), false, true);
					b.SolidBetween(sx * 0.77f - 0.1f, 0f, sz * 1.03f - 0.1f, sx * 0.77f + 0.1f, 2.6f, sz * 1.03f + 0.1f);
				}
				// Two long bearers in the forks, crossed braces at both ends, and the bed of poles.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 0.66f, 2.49f, -1.25f), V(k * 0.66f, 2.49f, 1.25f), 0.05f, 0.045f, b.Sides(7), true, true);
					b.Round(V(-0.82f, 0.7f, k * 1.05f), V(0.7f, 2.1f, k * 0.98f), 0.035f, 0.03f, b.Sides(6), true, true);
					b.Round(V(0.82f, 0.7f, k * 1.1f), V(-0.7f, 2.1f, k * 1.03f), 0.035f, 0.03f, b.Sides(6), true, true);
				}
				int poles = b.Fine ? 19 : b.Middling ? 13 : 7;
				for (int i = 0; i < poles; i++)
				{
					float z = -1.12f + 2.24f * i / (poles - 1);
					b.Round(V(-0.84f - random.Between(0f, 0.16f), 2.56f, z + random.Between(-0.02f, 0.02f)), V(0.84f + random.Between(0f, 0.16f), 2.56f, z + random.Between(-0.02f, 0.02f)), 1.12f / poles, 1f / poles, b.Sides(6), true, true);
				}
				if (b.Fine)
				{
					b.Use(Surface.Rope);
					for (int c = 0; c < 4; c++)
					{
						float sx = c < 2 ? 0.665f : -0.665f, sz = c % 2 == 0 ? 0.93f : -0.93f;
						b.Round(V(sx, 2.38f, sz), V(sx, 2.56f, sz), 0.085f, 0.085f, 8, true, true);
					}
				}
				b.SolidBetween(-0.9f, 2.45f, -1.2f, 0.9f, 2.6f, 1.2f);
			});
			list.Add(TombsPart.BoneHeap, Facing.Any, "Bone Heap", b =>
			{
				StructureRandom random = b.Random;
				int bones = b.Fine ? 26 : b.Middling ? 14 : 6, skulls = b.Fine ? 7 : 3;
				b.Use(Surface.Bone);
				b.Drift(-0.6f, -0.45f, 0.6f, 0.45f, -0.05f, 0.24f, b.Fine ? 5 : 3);
				for (int i = 0; i < bones; i++)
				{
					float a = random.Between(0f, 360f), r = (float)Math.Sqrt(random.Value()) * 0.65f, turn = random.Between(0f, 360f), half = random.Between(0.14f, 0.24f);
					StructureMath.SinCos(a, out float s, out float c);
					StructureMath.SinCos(turn, out float ts, out float tc);
					Vector3 at = V(s * r, 0.24f * (1f - r * 1.2f) + 0.035f, c * r * 0.75f), way = V(ts * half, random.Between(-0.05f, 0.05f), tc * half);
					LongBone(b, at - way, at + way, random.Between(0.012f, 0.019f));
				}
				for (int i = 0; i < skulls; i++)
				{
					StructureMath.SinCos(i * 137f, out float s, out float c);
					float r = 0.12f + 0.07f * i;
					Skull(b, V(s * r, 0.30f - 0.030f * i, c * r * 0.8f + 0.05f), V(random.Between(-25f, 15f), random.Between(-60f, 60f), random.Between(-20f, 20f)));
				}
				b.SolidBetween(-0.45f, 0f, -0.35f, 0.45f, 0.28f, 0.35f);
			});
			list.Add(TombsPart.Skeleton, Facing.Any, "Skeleton Lying", b => Bones(b, false));
			list.Add(TombsPart.SkeletonSitting, Facing.Any, "Skeleton Sitting", b => Bones(b, true));
			list.Add(TombsPart.NicheWall, Facing.Any, "Niche Wall", b => Niches(b, 0)).Joins = true;
			list.Add(TombsPart.NicheWall, Facing.Any, "Niche Wall Sealed", b => Niches(b, 1)).Joins = true;
			list.Add(TombsPart.SkullWall, Facing.Any, "Skull Wall", SkullWall).Joins = true;
			list.Add(TombsPart.BonePillar, Facing.Any, "Bone Pillar", BonePillar);
			list.Add(TombsPart.EarthVault, Facing.Any, "Earth Over A Vault", b => EarthVault(b, 9)).Joins = true;
			list.Add(TombsPart.EarthVault, Facing.Any, "Earth Over A Vault Worn", b => EarthVault(b, 23)).Joins = true;
			list.Add(TombsPart.EarthEnd, Facing.Any, "Earth Over A Vault End", EarthEnd);
			list.Add(TombsPart.UrnWall, Facing.Any, "Urn Wall", UrnWall).Joins = true;
			list.Add(TombsPart.DeadLantern, Facing.Any, "Lantern Of The Dead", DeadLantern);
			list.Add(TombsPart.Pyre, Facing.Any, "Funeral Pyre", Pyre);
			list.Add(TombsPart.Shroud, Facing.Any, "Wrapped Body", b => Wrapped(b, Vector3.zero));
			list.Add(TombsPart.ShipOfTheDead, Facing.Any, "Burial Ship", BurialShip);
			list.Add(TombsPart.TombDoor, Facing.Any, "Tomb Door", b =>
			{
				// Two leaves of bronze that nobody opens, in a stone frame 1.8 wide and 2.9 high.
				b.Use(Surface.Carved);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.80f - 0.14f, 0f, -0.12f, k * 0.80f + 0.14f, 2.45f, 0.16f, 0.02f, 1, Faces.Bottom, true);
				b.Box(-1.02f, 2.43f, -0.12f, 1.02f, 2.72f, 0.20f, 0.03f, 0, Faces.None, true);
				b.Box(-1.10f, 2.70f, -0.12f, 1.10f, 2.82f, 0.28f, 0.03f, 0, Faces.None, true);
				b.Use(Surface.Copper);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k > 0 ? 0.004f : -0.67f, 0.02f, -0.05f, k > 0 ? 0.67f : -0.004f, 2.44f, 0.02f, 0.008f, 1, Faces.Back);
					for (int i = 0; i < 3 && b.Middling; i++)
					{
						float y = 0.14f + 0.77f * i, x0 = k > 0 ? 0.09f : -0.58f;
						b.Box(x0, y, 0.015f, x0 + 0.49f, y + 0.06f, 0.05f, 0.012f, 0, Faces.Back);
						b.Box(x0, y + 0.60f, 0.015f, x0 + 0.49f, y + 0.66f, 0.05f, 0.012f, 0, Faces.Back);
						b.Box(x0, y + 0.06f, 0.015f, x0 + 0.06f, y + 0.60f, 0.05f, 0.012f, 1, Faces.Back);
						b.Box(x0 + 0.43f, y + 0.06f, 0.015f, x0 + 0.49f, y + 0.60f, 0.05f, 0.012f, 1, Faces.Back);
						if (!b.Fine) continue;
						b.Push(V(x0 + 0.245f, y + 0.33f, 0.018f));
						b.Extrude(MonumentsParts.Star(6 + i * 2, 0.15f, 0.07f), 0f, 0.022f, 0.005f, -1, false);
						b.Pop();
					}
				}
				b.SolidBetween(-1.0f, 0f, -0.12f, 1.0f, 2.8f, 0.15f);
			});
			list.Add(TombsPart.Dome, Facing.Any, "Stone Dome", b =>
			{
				// 3 m to its edge, on a low drum: 2.9 m high to the finial.
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { new Vector2(3.12f, 0f), new Vector2(3.12f, 0.14f), new Vector2(3.0f, 0.20f), new Vector2(2.88f, 0.22f), new Vector2(2.88f, 0.62f), new Vector2(3.0f, 0.68f), new Vector2(3.02f, 0.78f), new Vector2(2.80f, 0.82f) }, 32, 0f, 360f, 30f);
				b.Use(Surface.Copper);
				var profile = new List<Vector2>();
				int steps = b.Fine ? 10 : b.Middling ? 6 : 4;
				for (int i = 0; i <= steps; i++)
				{
					StructureMath.SinCos(90f * i / steps, out float s, out float c);
					profile.Add(new Vector2(c * 2.80f, 0.80f + s * 2.05f));
				}
				b.Lathe(Vector3.zero, profile.ToArray(), 32, 0f, 360f, 60f);
				for (int i = 0; i < 12 && b.Middling; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 30f, 0f));
					var rib = new List<Vector3>();
					for (int k = 0; k <= steps; k++) rib.Add(V(0f, profile[k].y + 0.01f, profile[k].x + 0.01f));
					b.Tube(rib, 0.045f, 5, null, false);
					b.Pop();
				}
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, 2.80f, 0f), new[] { new Vector2(0.30f, 0f), new Vector2(0.22f, 0.10f), new Vector2(0.10f, 0.16f), new Vector2(0.17f, 0.32f), new Vector2(0.12f, 0.45f), new Vector2(0.03f, 0.52f), new Vector2(0f, 0.95f) }, 12);
				b.SolidBetween(-2.2f, 0f, -2.2f, 2.2f, 1.6f, 2.2f);
			});
			list.Add(TombsPart.Coffer, Facing.Any, "Bone Chest", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.34f, 0f, -0.20f, 0.34f, 0.34f, 0.20f, 0.015f, 0, Faces.Bottom, true);
				b.Hexa(new[] { V(-0.37f, 0.33f, -0.23f), V(0.37f, 0.33f, -0.23f), V(-0.30f, 0.50f, -0.02f), V(0.30f, 0.50f, -0.02f), V(-0.37f, 0.33f, 0.23f), V(0.37f, 0.33f, 0.23f), V(-0.30f, 0.50f, 0.02f), V(0.30f, 0.50f, 0.02f) }, 0.01f, 0);
				b.Push(V(0f, 0.17f, 0.197f));
				if (b.Fine) b.Extrude(MonumentsParts.Star(6, 0.10f, 0.05f), 0f, 0.018f, 0.004f, -1, false);
				b.Pop();
				b.SolidBetween(-0.34f, 0f, -0.2f, 0.34f, 0.45f, 0.2f);
			});
			list.Add(TombsPart.Barrow, Facing.Any, "Barrow Mound", b => Mound(b, false));
			list.Add(TombsPart.BarrowPassage, Facing.Any, "Barrow Mound Open", b => Mound(b, true));
			list.Add(TombsPart.BarrowFront, Facing.Any, "Barrow Front", BarrowFront);
		}

		private static void Chest(PieceBuilder b, bool arcade)
		{
			// 1 m wide, 2.2 long, 0.85 high: the head at -z.
			b.Use(Surface.Carved);
			b.Worn(-0.52f, 0f, -1.14f, 0.52f, 0.14f, 1.14f, 0.01f, 0.02f, 2, Faces.Bottom);
			b.Box(-0.42f, 0.14f, -1.04f, 0.42f, 0.78f, 1.04f, 0.015f, 2, Faces.Bottom, true);
			b.Box(-0.49f, 0.76f, -1.11f, 0.49f, 0.86f, 1.11f, 0.025f, 2, Faces.None, true);
			for (int side = 0; side < 4 && b.Middling; side++)
			{
				bool long_ = side % 2 == 1;
				int bays = long_ ? 5 : 2;
				float half = long_ ? 1.04f : 0.42f, out_ = long_ ? 0.42f : 1.04f, w = half * 2f / bays;
				b.Push(Vector3.zero, V(0f, side * 90f, 0f));
				for (int i = 0; i <= bays; i++) b.Box(-half + i * w - 0.025f, 0.14f, out_ - 0.01f, -half + i * w + 0.025f, 0.76f, out_ + 0.035f, 0.008f, 1, Faces.Back);
				for (int i = 0; i < bays && b.Fine; i++)
				{
					float x = -half + (i + 0.5f) * w;
					b.Push(V(x, 0f, out_ - 0.004f));
					if (arcade)
					{
						var arch = new List<Vector3>();
						for (int k = 0; k <= 8; k++)
						{
							StructureMath.SinCos(-90f + 22.5f * k, out float s, out float c);
							arch.Add(V(s * (w * 0.5f - 0.03f), 0.52f + c * 0.13f, 0.012f));
						}
						b.Tube(arch, 0.016f, 4, null, false);
						// A mourner in every arch.
						b.Ball(V(0f, 0.545f, 0f), V(0.036f, 0.044f, 0.024f), 7);
						b.Hexa(new[] { V(-0.075f, 0.16f, 0f), V(0.075f, 0.16f, 0f), V(-0.045f, 0.50f, 0f), V(0.045f, 0.50f, 0f), V(-0.06f, 0.16f, 0.04f), V(0.06f, 0.16f, 0.04f), V(-0.03f, 0.50f, 0.03f), V(0.03f, 0.50f, 0.03f) }, 0.006f, 1);
					}
					else
					{
						b.Push(V(0f, 0.45f, 0f));
						b.Extrude(MonumentsParts.Star(8, 0.12f, 0.06f), 0f, 0.02f, 0.004f, -1, false);
						b.Pop();
					}
					b.Pop();
				}
				b.Pop();
			}
			b.SolidBetween(-0.5f, 0f, -1.12f, 0.5f, 0.86f, 1.12f);
		}

		private static void Lid(List<BuiltinPiece> list, TombsPart part, string name, StatueLook look, bool sword)
		{
			list.Add(part, Facing.Any, name, b =>
			{
				// Whoever lies here lies on their back on the slab, the head on a cushion at -z.
				b.Use(Surface.Carved);
				b.Worn(-0.52f, 0f, -1.12f, 0.52f, 0.14f, 1.12f, 0.01f, 0.025f, 2, Faces.None);
				b.Box(-0.28f, 0.13f, -1.02f, 0.28f, 0.24f, -0.68f, 0.045f, 0, Faces.Bottom, true);
				const float size = 1.03f;
				var feet = V(0f, 0.255f, 0.92f);
				var turn = V(-90f, 0f, 0f);
				Statues.Person(b, Surface.Carved, look, feet, turn, size);
				if (sword)
				{
					Vector3 hands = (Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * size);
					Vector3 At(Vector3 p) => Rotation.Euler(-90f, 0f, 0f).Apply(p) + feet;
					Vector3 grip = At(V(0f, hands.y, hands.z));
					b.Use(Surface.Carved);
					Gear.Sword(b, grip, V(0f, -0.06f, 1f), V(0f, 1f, 0f), 1.0f, 1.0f);
				}
				// A small hound at the feet.
				var dog = new Sculptor { Blend = 0.02f, Seed = 3 };
				dog.At(V(0f, 0.14f, 1.02f), V(0f, -90f, 0f));
				dog.Egg(V(0f, 0.075f, -0.02f), V(0.065f, 0.075f, 0.15f));
				dog.Egg(V(0f, 0.13f, 0.14f), V(0.045f, 0.045f, 0.055f));
				dog.Egg(V(0f, 0.115f, 0.20f), V(0.026f, 0.024f, 0.045f));
				dog.End();
				if (b.Middling) dog.Make(b, Surface.Carved, 0.020f, 260, 90, 0);
				b.Model.Solids.Clear();
				b.SolidBetween(-0.52f, 0f, -1.12f, 0.52f, 0.45f, 1.12f);
			});
		}

		private static void Bones(PieceBuilder b, bool sits)
		{
			// Life size. Lying: the skull at -z. Sitting: the back leans on something at z = 0.
			b.Use(Surface.Bone);
			void Ribs(Vector3 low, Vector3 high, Vector3 front)
			{
				Vector3 up = StructureMath.Unit(high - low), side = StructureMath.Unit(Vector3.Cross(up, front));
				b.Tube(new[] { low, (low + high) * 0.5f - front * 0.02f, high }, 0.020f, 5);
				for (int i = 0; i < (b.Fine ? 7 : b.Middling ? 4 : 0); i++)
				{
					float t = 0.42f + 0.52f * i / (b.Fine ? 6f : 3f), r = 0.155f - 0.05f * Math.Abs(t - 0.62f) * 2f;
					Vector3 at = low + (high - low) * t;
					for (int k = -1; k <= 1; k += 2) b.Tube(new[] { at, at + side * (k * r) + front * 0.05f, at + side * (k * r * 0.85f) + front * 0.16f - up * 0.04f, at + side * (k * 0.03f) + front * 0.185f - up * 0.05f }, 0.010f, 4);
				}
			}
			if (sits)
			{
				Ribs(V(0f, 0.12f, 0.14f), V(0.03f, 0.66f, 0.10f), V(0f, 0.05f, 1f));
				b.Ball(V(0f, 0.11f, 0.15f), V(0.14f, 0.07f, 0.08f), 8);
				Skull(b, V(0.07f, 0.78f, 0.16f), V(28f, 12f, -22f));
				LongBone(b, V(0.10f, 0.12f, 0.18f), V(0.17f, 0.42f, 0.50f), 0.022f);
				LongBone(b, V(0.17f, 0.42f, 0.50f), V(0.15f, 0.05f, 0.78f), 0.018f);
				LongBone(b, V(-0.10f, 0.10f, 0.18f), V(-0.24f, 0.06f, 0.60f), 0.022f);
				LongBone(b, V(-0.24f, 0.06f, 0.60f), V(-0.20f, 0.04f, 1.00f), 0.018f);
				LongBone(b, V(0.18f, 0.60f, 0.10f), V(0.28f, 0.32f, 0.16f), 0.015f);
				LongBone(b, V(0.28f, 0.32f, 0.16f), V(0.20f, 0.38f, 0.38f), 0.013f);
				LongBone(b, V(-0.18f, 0.60f, 0.10f), V(-0.27f, 0.32f, 0.12f), 0.015f);
				LongBone(b, V(-0.27f, 0.32f, 0.12f), V(-0.38f, 0.05f, 0.24f), 0.013f);
				b.Use(Surface.Metal);
				Gear.Sword(b, V(-0.42f, 0.04f, 0.30f), V(-0.25f, 0f, 0.97f), V(0f, 1f, 0f), 0.75f, 0.9f);
				b.SolidBetween(-0.22f, 0f, 0.02f, 0.22f, 0.85f, 0.30f);
			}
			else
			{
				Ribs(V(0f, 0.06f, 0.10f), V(0.02f, 0.07f, -0.48f), V(0f, 1f, 0f));
				b.Ball(V(0f, 0.07f, 0.13f), V(0.14f, 0.06f, 0.08f), 8);
				Skull(b, V(0.03f, 0.085f, -0.66f), V(-72f, 24f, 0f));
				LongBone(b, V(0.10f, 0.05f, 0.16f), V(0.16f, 0.04f, 0.60f), 0.022f);
				LongBone(b, V(0.16f, 0.04f, 0.62f), V(0.13f, 0.035f, 1.00f), 0.018f);
				LongBone(b, V(-0.10f, 0.05f, 0.16f), V(-0.26f, 0.05f, 0.55f), 0.022f);
				LongBone(b, V(-0.26f, 0.05f, 0.57f), V(-0.10f, 0.035f, 0.90f), 0.018f);
				LongBone(b, V(0.18f, 0.05f, -0.42f), V(0.30f, 0.035f, -0.12f), 0.015f);
				LongBone(b, V(0.30f, 0.035f, -0.12f), V(0.12f, 0.05f, 0.08f), 0.013f);
				LongBone(b, V(-0.18f, 0.05f, -0.42f), V(-0.40f, 0.035f, -0.60f), 0.015f);
				LongBone(b, V(-0.40f, 0.035f, -0.60f), V(-0.48f, 0.03f, -0.86f), 0.013f);
				// What is left of a coat under them.
				b.Use(Surface.Cloth);
				b.Drift(-0.34f, -0.55f, 0.34f, 0.35f, -0.02f, 0.05f, b.Fine ? 5 : 3);
			}
		}

		// ── Walls of the dead: 2 m long, 3.2 high like every wall, their face towards +z, 0.75 deep ──

		private static void NicheFrame(PieceBuilder b, float[] shelves, float deep)
		{
			b.Use(Surface.Stone);
			float j = 0f;
			b.Box(-1f, 0f, -deep, 1f - j, shelves[0], 0f, 0f, 0, Faces.Sides | Faces.Bottom | Faces.Back);
			b.Box(-1f, shelves[shelves.Length - 1], -deep, 1f, 3.2f, 0f, 0f, 0, Faces.Sides | Faces.Top | Faces.Back);
			b.Quad(V(-0.86f, shelves[0], -deep), V(0.86f, shelves[0], -deep), V(0.86f, shelves[shelves.Length - 1], -deep), V(-0.86f, shelves[shelves.Length - 1], -deep));
			for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 0.86f : -1f, shelves[0], -deep, k > 0 ? 1f : -0.86f, shelves[shelves.Length - 1], 0f, 0f, 1, Faces.Ends | Faces.Back | (k > 0 ? Faces.Right : Faces.Left));
			b.Use(Surface.StoneTrim);
			for (int i = 1; i < shelves.Length - 1; i++) b.Box(-0.87f, shelves[i] - 0.09f, -deep, 0.87f, shelves[i] + 0.09f, 0.02f, 0.015f, 0, Faces.Sides | Faces.Back);
			b.Box(-1f, 0f, -0.05f, 1f, 0.22f, 0.05f, 0.02f, 0, Faces.Sides | Faces.Back | Faces.Bottom, true);
			b.Box(-1f, 3.02f, -0.05f, 1f, 3.2f, 0.06f, 0.03f, 0, Faces.Sides | Faces.Back, true);
			b.SolidBetween(-1f, 0f, -deep, 1f, 3.2f, 0f);
		}

		private static void Niches(PieceBuilder b, int kind)
		{
			NicheFrame(b, new[] { 0.34f, 1.18f, 2.02f, 2.86f }, 0.75f);
			StructureRandom random = b.Random;
			for (int row = 0; row < 3; row++)
			{
				float y = row == 0 ? 0.34f : 0.34f + 0.84f * row + 0.09f;
				int what = kind == 1 ? (row == 1 ? 2 : 3) : row;
				b.Push(V(0f, y, -0.36f));
				if (what == 0)
				{
					// Laid out along the shelf.
					Skull(b, V(-0.62f, 0.10f, 0.04f), V(-60f, 80f, 0f), 1.1f, true);
					if (b.Middling)
					{
						for (int i = 0; i < 5; i++) b.Tube(new[] { V(-0.38f + i * 0.055f, 0.03f, -0.12f), V(-0.38f + i * 0.055f, 0.15f, 0.02f), V(-0.38f + i * 0.055f, 0.03f, 0.15f) }, 0.011f, 4);
						LongBone(b, V(0.02f, 0.045f, -0.06f), V(0.42f, 0.04f, -0.08f), 0.02f);
						LongBone(b, V(0.02f, 0.045f, 0.08f), V(0.44f, 0.04f, 0.10f), 0.02f);
						LongBone(b, V(0.44f, 0.04f, -0.08f), V(0.78f, 0.035f, -0.05f), 0.016f);
						LongBone(b, V(0.46f, 0.04f, 0.10f), V(0.80f, 0.035f, 0.08f), 0.016f);
					}
				}
				else if (what == 1) Wrapped(b, V(0f, 0f, 0.02f), 90f);
				else if (what == 2)
				{
					for (int i = 0; i < 6; i++) Skull(b, V(-0.68f + i * 0.27f + random.Between(-0.03f, 0.03f), 0.09f, 0.12f + random.Between(-0.05f, 0.05f)), V(0f, random.Between(-25f, 25f), 0f), 1.05f, true);
					Candle(b, V(0.80f, 0f, 0.27f), 0.12f, false);
				}
				else
				{
					// Walled up, a name on the slab.
					b.Use(Surface.Carved);
					float tall = 0.84f - (row == 0 ? 0.09f : 0.18f);
					b.Box(-0.86f, 0f, 0.20f, 0.86f, tall, 0.28f, 0.012f, 0, Faces.Back | Faces.Bottom);
					if (b.Fine) MonumentsParts.Letters(b, 0.6f, 0.14f, tall - 0.12f, 0.28f, 0.085f);
				}
				b.Pop();
			}
		}

		private static void SkullWall(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			b.Box(-1f, 0f, -0.40f, 1f, 3.2f, -0.16f, 0f, 0, Faces.Sides | Faces.Ends | Faces.Back);
			b.Use(Surface.StoneTrim);
			b.Box(-1f, 0f, -0.3f, 1f, 0.24f, 0.04f, 0.02f, 0, Faces.Sides | Faces.Back | Faces.Bottom, true);
			b.Box(-1f, 2.96f, -0.3f, 1f, 3.2f, 0.06f, 0.03f, 0, Faces.Sides | Faces.Back, true);
			BoneCourses(b, 1f, 17, 10);
			b.SolidBetween(-1f, 0f, -0.4f, 1f, 3.2f, 0f);
		}

		/// <summary>Three courses of thigh bones, their ends outward, each under a row of skulls; the face at z = 0, 0.24 to 2.96 m up.</summary>
		private static void BoneCourses(PieceBuilder b, float half, int across, int skulls)
		{
			StructureRandom random = b.Random;
			float y = 0.24f;
			for (int band = 0; band < 3; band++)
			{
				b.Use(Surface.Bone);
				b.Box(-half, y, -0.16f, half, y + 0.62f, -0.06f, 0f, 0, Faces.Sides | Faces.Back | Faces.Ends);
				if (b.Middling)
				{
					int many = b.Fine ? across : across / 2 + 1, rows = b.Fine ? 5 : 3;
					for (int row = 0; row < rows; row++)
					{
						for (int i = 0; i < many; i++)
						{
							// The knob of a bone: a short stub with a blunt end.
							float x = -half + 2f * half * (i + 0.5f + (row % 2) * 0.35f - 0.17f) / many, h = y + 0.62f * (row + 0.5f) / rows, r = b.Fine ? 0.052f : 0.09f;
							b.Round(V(x, h, -0.07f), V(x, h, -0.03f + random.Between(-0.012f, 0.012f)), r, r * 0.62f, 5, false, true);
						}
					}
				}
				y += 0.62f;
				b.Use(Swatch.Soot);
				b.Quad(V(-half, y, -0.10f), V(half, y, -0.10f), V(half, y + 0.286f, -0.10f), V(-half, y + 0.286f, -0.10f));
				for (int i = 0; i < skulls && b.Middling; i++) Skull(b, V(half * (-1f + (2f * i + 1f) / skulls), y + 0.14f, -0.045f + random.Between(-0.01f, 0.01f)), V(random.Between(-5f, 5f), random.Between(-9f, 9f), random.Between(-5f, 5f)), 1.28f, true);
				y += 0.286f;
			}
		}

		/// <summary>A pillar 0.62 m square and 3.2 high whose four faces are bones and skulls between a stone foot and head.</summary>
		private static void BonePillar(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.36f, 0f, -0.36f, 0.36f, 0.25f, 0.36f, 0.025f, 1, Faces.Bottom, true);
			b.Box(-0.34f, 2.94f, -0.34f, 0.34f, 3.06f, 0.34f, 0.02f, 1, Faces.None, true);
			b.Box(-0.40f, 3.05f, -0.40f, 0.40f, 3.2f, 0.40f, 0.025f, 1, Faces.Top, true);
			for (int side = 0; side < 4; side++)
			{
				b.Push(StructureMath.Turn(V(0f, 0f, 0.32f), side * 90f), V(0f, side * 90f, 0f));
				BoneCourses(b, 0.262f, 4, 2);
				b.Pop();
			}
			b.SolidBetween(-0.33f, 0f, -0.33f, 0.33f, 3.2f, 0.33f);
		}

		// ── Earth over a vault: 2 m long along x, 11.6 m from foot to foot, room beneath it for a hall 6.4 m wide and 3.5 m high ──

		private static readonly Vector2[] EarthLine = { new Vector2(5.9f, -0.15f), new Vector2(5.5f, 0.55f), new Vector2(4.9f, 1.45f), new Vector2(4.15f, 2.45f), new Vector2(3.35f, 3.35f), new Vector2(2.4f, 3.82f), new Vector2(1.2f, 4.02f), new Vector2(0f, 4.08f) };

		private static void EarthVault(PieceBuilder b, int seed)
		{
			b.Use(Surface.Moss);
			int long_ = b.Fine ? 5 : b.Middling ? 3 : 1, count = EarthLine.Length;
			var net = new Vector3[long_ + 1, count * 2 - 1];
			for (int i = 0; i <= long_; i++)
			{
				float x = -1f + 2f * i / long_, swell = 0.30f * (1f - x * x);
				for (int k = 0; k < count * 2 - 1; k++)
				{
					Vector2 at = EarthLine[k < count ? k : count * 2 - 2 - k];
					float side = k < count ? 1f : -1f, bump = swell * (Noise(V(x * 1.3f, at.y, side * at.x * 0.7f), seed) - 0.45f);
					net[i, k] = V(x, at.y + bump * 0.8f, side * (at.x + bump * 0.5f));
				}
			}
			b.Net(net, 70f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.SolidBetween(-1f, 0f, k * 4.9f - 0.5f, 1f, 1.0f, k * 4.9f + 0.5f);
				b.SolidBetween(-1f, 0f, k * 3.8f - 0.55f, 1f, 2.5f, k * 3.8f + 0.55f);
			}
		}

		private static void EarthEnd(PieceBuilder b)
		{
			// The same slope carried round the back of the hall, which ends 0.3 m before the pivot; it goes towards -z.
			b.Use(Surface.Moss);
			int around = b.Fine ? 18 : b.Middling ? 12 : 6, count = EarthLine.Length;
			var net = new Vector3[around + 1, count];
			for (int i = 0; i <= around; i++)
			{
				float a = 90f + 180f * i / around, swell = 2f * i * (around - i) / (around * (float)around);
				for (int k = 0; k < count; k++)
				{
					Vector2 at = EarthLine[k];
					Vector3 p = StructureMath.Turn(V(0f, 0f, at.x), a);
					float bump = k == count - 1 ? 0f : swell * (Noise(p * 0.6f, 11) - 0.45f);
					net[i, k] = V(p.x * (1f + bump * 0.06f), at.y + bump * 0.7f, p.z * (1f + bump * 0.06f));
				}
			}
			b.Net(net, 70f);
			b.SolidBetween(-4.6f, 0f, -3.6f, 4.6f, 1.0f, 0f);
			b.SolidBetween(-2.8f, 0f, -5.2f, 2.8f, 1.0f, -3.5f);
			b.SolidBetween(-3.4f, 0f, -3.0f, 3.4f, 2.5f, 0f);
		}


		private static void UrnWall(PieceBuilder b)
		{
			NicheFrame(b, new[] { 0.34f, 0.97f, 1.60f, 2.23f, 2.86f }, 0.45f);
			b.Use(Surface.StoneTrim);
			for (int k = -1; k <= 1; k++) b.Box(k * 0.43f - 0.04f, 0.34f, -0.44f, k * 0.43f + 0.04f, 2.86f, 0.01f, 0.01f, 1, Faces.Ends | Faces.Back);
			StructureRandom random = b.Random;
			for (int row = 0; row < 4; row++)
			{
				for (int i = 0; i < 4; i++)
				{
					if (random.Chance(0.16f)) continue;
					b.Use(random.Pick(Swatch.Clay, Swatch.Cream, Swatch.Brass, Swatch.Clay));
					float s = random.Between(0.78f, 1f), y = row == 0 ? 0.34f : 0.34f + 0.63f * row + 0.09f;
					if (b.Middling) b.Lathe(V(-0.645f + i * 0.43f, y, -0.21f), new[] { new Vector2(0.06f * s, 0f), new Vector2(0.12f * s, 0.12f * s), new Vector2(0.125f * s, 0.20f * s), new Vector2(0.07f * s, 0.29f * s), new Vector2(0.09f * s, 0.32f * s), new Vector2(0.05f * s, 0.36f * s), new Vector2(0f, 0.40f * s) }, 10);
					else b.Box(-0.645f + i * 0.43f - 0.1f, y, -0.3f, -0.645f + i * 0.43f + 0.1f, y + 0.35f, -0.12f);
				}
			}
		}

		private static void Wrapped(PieceBuilder b, Vector3 at, float yaw = 0f)
		{
			// Linen wound round and round; bands across it.
			b.Push(at, V(0f, yaw, 0f));
			b.Use(Swatch.Linen);
			var path = new[] { V(0f, 0.12f, -0.90f), V(0f, 0.13f, -0.78f), V(0f, 0.12f, -0.62f), V(0f, 0.15f, -0.40f), V(0f, 0.15f, 0f), V(0f, 0.125f, 0.45f), V(0f, 0.12f, 0.74f), V(0f, 0.14f, 0.86f) };
			b.Tube(path, 0.10f, 9, new[] { 0.45f, 1.05f, 0.95f, 2.1f, 1.75f, 1.35f, 0.95f, 0.75f });
			if (b.Fine)
			{
				b.Use(Swatch.Cream);
				for (int i = 0; i < 5; i++)
				{
					float z = -0.42f + 0.26f * i, r = 0.222f - 0.022f * i;
					b.Push(V(0f, 0.15f - 0.006f * i, z), V(90f, 0f, i % 2 * 14f - 7f));
					b.Lathe(Vector3.zero, new[] { new Vector2(r - 0.02f, -0.024f), new Vector2(r, -0.014f), new Vector2(r, 0.014f), new Vector2(r - 0.02f, 0.024f) }, 10);
					b.Pop();
				}
			}
			b.Pop();
		}

		private static void DeadLantern(PieceBuilder b)
		{
			// A hollow column on steps, 4.6 m to the cap; a lamp was hoisted up inside, and the light falls out under the roof.
			b.Use(Surface.StoneTrim);
			b.Worn(-0.95f, -0.05f, -0.95f, 0.95f, 0.2f, 0.95f, 0.02f, 0.03f, 0, Faces.Bottom);
			b.Worn(-0.66f, 0.2f, -0.66f, 0.66f, 0.42f, 0.66f, 0.02f, 0.03f, 0, Faces.Bottom);
			b.Use(Surface.Carved);
			b.Lathe(V(0f, 0.42f, 0f), new[] { new Vector2(0.46f, 0f), new Vector2(0.46f, 0.12f), new Vector2(0.38f, 0.20f), new Vector2(0.345f, 0.24f), new Vector2(0.32f, 2.62f), new Vector2(0.36f, 2.68f), new Vector2(0.44f, 2.74f), new Vector2(0.44f, 2.84f), new Vector2(0f, 2.84f) }, 18, 0f, 360f, 35f);
			for (int i = 0; i < 6; i++)
			{
				StructureMath.SinCos(i * 60f, out float s, out float c);
				b.Round(V(s * 0.34f, 3.26f, c * 0.34f), V(s * 0.34f, 3.86f, c * 0.34f), 0.052f, 0.052f, 7, false, false);
			}
			b.Lathe(V(0f, 3.84f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.44f, 0f), new Vector2(0.48f, 0.06f), new Vector2(0.46f, 0.12f), new Vector2(0.30f, 0.45f), new Vector2(0.10f, 0.78f), new Vector2(0.12f, 0.86f), new Vector2(0.09f, 0.96f), new Vector2(0f, 1.02f) }, 14, 0f, 360f, 35f);
			// The little door for whoever tends the lamp.
			b.Use(Surface.Timber);
			b.Box(-0.16f, 0.86f, 0.28f, 0.16f, 1.48f, 0.352f, 0.01f, 1, Faces.Back);
			b.Use(Surface.Glow);
			b.Lathe(V(0f, 3.30f, 0f), new[] { new Vector2(0.05f, 0f), new Vector2(0.10f, 0.08f), new Vector2(0.09f, 0.20f), new Vector2(0f, 0.32f) }, 8);
			b.Mark(MarkKind.Lantern, V(0f, 3.5f, 0f), 1.6f);
			b.SolidBetween(-0.95f, 0f, -0.95f, 0.95f, 0.2f, 0.95f);
			b.SolidBetween(-0.6f, 0.2f, -0.6f, 0.6f, 0.42f, 0.6f);
			b.SolidBetween(-0.38f, 0.42f, -0.38f, 0.38f, 4.6f, 0.38f);
		}

		private static void Pyre(PieceBuilder b)
		{
			// Logs laid crosswise in five layers, brushwood between them, the dead on top under a cloth.
			StructureRandom random = b.Random;
			b.Use(Surface.Log);
			for (int layer = 0; layer < 5; layer++)
			{
				bool along = layer % 2 == 0;
				float y = 0.10f + 0.20f * layer, half = along ? 1.3f - 0.04f * layer : 0.80f - 0.03f * layer, wide = along ? 0.68f - 0.03f * layer : 1.18f - 0.04f * layer;
				int logs = along ? 5 : 8;
				if (!b.Fine) logs = along ? 3 : 4;
				for (int i = 0; i < logs; i++)
				{
					float at = -wide + 2f * wide * i / (logs - 1f), out_ = random.Between(-0.08f, 0.08f), r = random.Between(0.085f, 0.105f);
					Vector3 p = along ? V(at, y, -half + out_) : V(-half + out_, y, at), q = along ? V(at, y, half + out_) : V(half + out_, y, at);
					b.Round(p, q, r, r * 0.92f, 7);
				}
			}
			b.Use(Surface.Hay);
			b.Drift(-0.72f, -1.15f, 0.72f, 1.15f, 0.94f, 0.16f, b.Fine ? 6 : 3);
			Wrapped(b, V(0f, 1.08f, 0f));
			b.Use(Surface.Cloth);
			b.Cloth((u, v) =>
			{
				float x = (u - 0.5f) * 1.5f, z = -0.35f + 0.95f * v, y = 1.36f - 0.42f * Math.Abs(x) * Math.Abs(x) - 0.10f * Math.Max(0f, Math.Abs(x) - 0.4f);
				return V(x, y + 0.012f * (float)Math.Sin(z * 22f), z);
			}, 10, 8);
			for (int i = 0; i < 4; i++)
			{
				StructureMath.SinCos(45f + i * 90f, out float s, out float c);
				b.Use(Surface.Timber);
				b.Round(V(s * 1.5f, -0.1f, c * 1.75f), V(s * 1.5f, 1.5f, c * 1.75f), 0.045f, 0.04f, 7);
				b.Use(Swatch.Soot);
				b.Round(V(s * 1.5f, 1.45f, c * 1.75f), V(s * 1.5f, 1.68f, c * 1.75f), 0.055f, 0.065f, 7);
				b.Mark(MarkKind.Torch, V(s * 1.5f, 1.78f, c * 1.75f));
				BuiltinPieces.Flame(b, V(s * 1.5f, 1.66f, c * 1.75f), 0.055f, 0.24f);
			}
			b.SolidBetween(-0.85f, 0f, -1.3f, 0.85f, 1.3f, 1.3f);
		}

		private static void BurialShip(PieceBuilder b)
		{
			// The ribs and planks of a ship that lies in the ground to its gunwales; 9 m from stem to stern, along z.
			float Half(float t) => 1.45f * (float)Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(Math.Abs(t), 2.6)), 0.75);
			float Top(float t) => 0.42f + 1.25f * (float)Math.Pow(Math.Abs(t), 3.2);
			int steps = b.Fine ? 18 : b.Middling ? 10 : 5;
			b.Use(Surface.Tarred);
			for (int k = -1; k <= 1; k += 2)
			{
				int strakes = b.Middling ? 3 : 1;
				for (int row = 0; row < strakes; row++)
				{
					var low = new List<Vector3>();
					var high = new List<Vector3>();
					for (int i = 0; i <= steps; i++)
					{
						float t = (-1f + 2f * i / steps) * k, a = row / (float)strakes, c = (row + 1.12f) / strakes, top = Top(t), half = Half(t);
						float foot = -0.35f;
						low.Add(V(k * (half * (0.72f + 0.28f * a) + 0.018f * (strakes - row)), foot + (top - foot) * a, t * 4.5f));
						high.Add(V(k * (half * (0.72f + 0.28f * Math.Min(1f, c)) + 0.018f * (strakes - row) - 0.012f), foot + (top - foot) * Math.Min(1f, c), t * 4.5f));
					}
					b.Plank(low, high, 0.035f);
				}
				b.Use(Surface.Timber);
				var rail = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = -1f + 2f * i / steps;
					rail.Add(V(k * Half(t), Top(t) + 0.02f, t * 4.5f));
				}
				b.Tube(rail, 0.045f, 5);
				b.Use(Surface.Tarred);
			}
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				// Stem and stern post, curled.
				b.Tube(b.Fine ? Smooth(new[] { V(0f, -0.3f, k * 4.2f), V(0f, 0.7f, k * 4.5f), V(0f, 1.9f, k * 4.75f), V(0f, 2.45f, k * 4.50f), V(0f, 2.30f, k * 4.18f), V(0f, 2.05f, k * 4.32f) }, 4) : new List<Vector3> { V(0f, -0.3f, k * 4.2f), V(0f, 0.7f, k * 4.5f), V(0f, 1.9f, k * 4.75f), V(0f, 2.45f, k * 4.5f) }, 0.085f, 7);
			}
			for (int i = 0; i < 6 && b.Middling; i++)
			{
				float t = -0.72f + 0.288f * i, half = Half(t) * 0.93f;
				b.Tube(new[] { V(-half, Top(t) - 0.04f, t * 4.5f), V(-half * 0.75f, 0.06f, t * 4.5f), V(half * 0.75f, 0.06f, t * 4.5f), V(half, Top(t) - 0.04f, t * 4.5f) }, 0.045f, 5);
			}
			b.Use(Surface.Earth);
			b.Drift(-1.1f, -3.6f, 1.1f, 3.6f, 0.0f, 0.12f, b.Fine ? 6 : 3);
			for (int i = 0; i < 4; i++)
			{
				float z0 = -3.6f + 1.8f * i, z1 = z0 + 1.8f, half = Half((z0 + 0.9f) / 4.5f);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? half - 0.12f : -half - 0.02f, 0f, z0, k > 0 ? half + 0.02f : -half + 0.12f, 0.55f, z1);
			}
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(-0.5f, 0f, k > 0 ? 3.7f : -4.6f, 0.5f, 1.8f, k > 0 ? 4.6f : -3.7f);
		}

		// ── Barrows ──

		/// <summary>A round mound of turf, 7 m from the middle and 3.7 m high. Open, a trench runs in from +z to a chamber 3.4 m square.</summary>
		private static void Mound(PieceBuilder b, bool open)
		{
			const float radius = 7f, tall = 3.75f, way = 1.35f, room = 2.25f;
			b.Use(Surface.Moss);
			float High(float x, float z)
			{
				float r = (float)Math.Sqrt(x * x + z * z) / radius;
				if (r >= 1f) return -0.12f;
				float y = tall * (1f - r * r) * (1f - 0.10f * r) + 0.35f * (Noise(V(x * 0.5f, 0f, z * 0.5f), 5) - 0.5f) * (1f - r);
				return y;
			}
			int around = b.Fine ? 40 : b.Middling ? 24 : 12, out_ = b.Fine ? 11 : b.Middling ? 6 : 3;
			var rings = new Vector3[around + 1, out_ + 1];
			for (int i = 0; i <= around; i++)
			{
				float a = open ? 11.5f + (360f - 23f) * i / around : 360f * i / around;
				StructureMath.SinCos(a, out float s, out float c);
				for (int k = 0; k <= out_; k++)
				{
					float r = radius * 1.02f * (1f - k / (float)out_ * 0.999f), x = s * r, z = c * r;
					// The way in is cut straight: points that would hang into it stay beside it.
					if (open && z > 0f && Math.Abs(x) < way) x = way * (x < 0f || (x == 0f && i > around / 2) ? -1f : 1f);
					if (open && z > 0f) x = i <= around / 2 ? Math.Max(x, way) : Math.Min(x, -way);
					rings[i, k] = V(x, High(x, z), z);
				}
			}
			b.Net(rings, 70f, !open, false);
			if (open)
			{
				// Over the chamber and the inner half of the way the turf runs across.
				int steps = b.Fine ? 6 : 3;
				var cover = new Vector3[3, steps + 1];
				for (int i = 0; i < 3; i++) for (int k = 0; k <= steps; k++)
				{
					float x = -way + way * i, z = 3.4f - 3.42f * k / steps;
					cover[i, k] = V(x, High(x, z), z);
				}
				b.Net(cover, 70f);
			}
			StructureRandom random = b.Random;
			b.Use(Surface.Leaves);
			for (int i = 0; i < 5 && b.Fine; i++)
			{
				float a = 40f + i * 62f + random.Between(-10f, 10f), r = random.Between(3f, 5.6f);
				Vector3 at = StructureMath.Turn(V(0f, 0f, r), a);
				b.Boulder(V(at.x, High(at.x, at.z) + 0.05f, at.z), V(0.42f, 0.26f, 0.38f), 0.6f, 5);
			}
			// Boxes in rings: steep at the foot, so nobody strolls over the grave by accident, flat above.
			for (int row = 0; row < 3; row++)
			{
				float r = new[] { 6.1f, 4.9f, 3.3f }[row], y = new[] { 0.95f, 1.95f, 3.0f }[row];
				if (!open)
				{
					b.Solid(V(0f, y * 0.5f, 0f), V(r * 1.42f, y, r * 1.42f));
					b.Solid(V(0f, y * 0.5f, 0f), V(r * 1.42f, y, r * 1.42f), 0f, 45f);
					continue;
				}
				// Left, right and behind the way and the chamber.
				float x = r * 0.80f, wall = row < 2 ? room : room;
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? wall : -x, 0f, -x * 0.6f, k > 0 ? x : -wall, y, x * 0.85f);
				b.SolidBetween(-x, 0f, -x, x, y, -room - 0.05f);
			}
			if (open)
			{
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? way : -room, 0f, 1.9f, k > 0 ? room : -way, 2.6f, 4.6f);
				b.SolidBetween(-3f, 2.5f, -3f, 3f, 3.4f, 3.2f);
			}
		}

		private static void BarrowFront(PieceBuilder b)
		{
			// Two great uprights and a lintel, dry walling beside them; the opening is 1.5 wide and 2.2 high. Its line at z = 0.
			var s = new Sculptor { Blend = 0.02f, Floor = -0.2f, Wear = 0.05f, WearScale = 2.4f, Seed = 121 };
			for (int k = -1; k <= 1; k += 2) s.Block(V(k * 1.08f, 1.05f, 0f), V(0.33f, 1.30f, 0.36f), 0.08f, V(0f, k * 4f, k * 2f));
			s.Block(V(0f, 2.62f, 0.02f), V(1.75f, 0.36f, 0.48f), 0.10f, V(0f, 0f, 1.5f));
			s.Make(b, Surface.Rock, 0.10f, 900, 320, 90);
			b.Use(Surface.Stone);
			StructureRandom random = b.Random;
			int courses = b.Fine ? 8 : b.Middling ? 5 : 1;
			for (int k = -1; k <= 1; k += 2)
			{
				for (int row = 0; row < courses; row++)
				{
					float y0 = 2.35f * row / courses, y1 = 2.35f * (row + 1) / courses, reach = 3.5f - 1.35f * row / Math.Max(1, courses);
					float x = 1.36f;
					while (x < reach)
					{
						float to = Math.Min(reach, x + random.Between(0.4f, 0.85f));
						b.Box(k > 0 ? x : -to, y0, -0.28f, k > 0 ? to - 0.012f : -x - 0.012f, y1 - 0.012f, 0.20f + random.Between(-0.04f, 0.04f), b.Fine ? 0.03f : 0f, 0, Faces.Bottom);
						x = to;
					}
				}
				b.SolidBetween(k > 0 ? 0.76f : -3.3f, 0f, -0.36f, k > 0 ? 3.3f : -0.76f, 2.3f, 0.36f);
			}
			b.SolidBetween(-1.75f, 2.26f, -0.45f, 1.75f, 2.98f, 0.5f);
		}
	}
}
