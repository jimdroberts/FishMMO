using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The great things: colossi, heads as tall as a house, sphinxes, obelisks, reliefs in a cliff.</summary>
	internal static partial class MonumentsParts
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static void Great(List<BuiltinPiece> list)
		{
			list.Add(MonumentsPart.Bust, Facing.Any, "Bust King", b => Bust(b, new StatueLook { Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 0.7f, Mantle = true, From = 1.20f, Seed = 31 }));
			list.Add(MonumentsPart.Bust, Facing.Any, "Bust Woman", b => Bust(b, new StatueLook { Hat = StatueHat.Diadem, Hair = StatueHair.Bun, Woman = true, Mantle = true, From = 1.20f, Head = V(4f, -16f, 0f), Seed = 32 }));
			list.Add(MonumentsPart.Bust, Facing.Any, "Bust Philosopher", b => Bust(b, new StatueLook { Hair = StatueHair.Short, Beard = 1f, Mantle = true, From = 1.20f, Head = V(8f, 14f, 0f), Seed = 33 }));

			Action<PieceBuilder> colossus = b =>
			{
				var look = new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Helm, Robe = false, Armour = true, Cloak = true, Build = 1.12f, Head = V(12f, 0f, 0f), Seed = 34, Detail = 1.35f };
				const float size = 5f;
				Statues.Person(b, Surface.Carved, look, Vector3.zero, 0f, size);
				Vector3 hands = (Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * size);
				b.Use(Surface.Carved);
				Gear.Sword(b, V(0f, hands.y, hands.z), V(0f, -1f, 0f), V(0f, 0f, 1f), hands.y - 0.1f, size * 1.2f);
				b.Model.Solids.Clear();
				b.SolidBetween(-1.4f, 0f, -1f, 1.4f, 8.8f, 1.4f);
			};
			list.Add(MonumentsPart.Colossus, Facing.Any, "Colossus Knight", colossus).Ruin = b => { colossus(b); Snapped.Above(b, 5.2f, 0.45f, 60f, 0.35f); };
			Action<PieceBuilder> colossusKing = b =>
			{
				var look = new StatueLook { Pose = StatuePose.Staff, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 1f, Cloak = true, Mantle = true, WideSleeves = true, Seed = 35, Detail = 1.35f };
				const float size = 5f;
				Statues.Person(b, Surface.Carved, look, Vector3.zero, 0f, size);
				Vector3 hand = Statues.Held(look, 1) * size;
				b.Use(Surface.Carved);
				Gear.Staff(b, V(hand.x, 0f, hand.z), 10.6f, 1, size * 1.3f);
				b.Model.Solids.Clear();
				b.SolidBetween(-1.5f, 0f, -1.2f, 1.5f, 8.8f, 1.4f);
			};
			list.Add(MonumentsPart.Colossus, Facing.Any, "Colossus King", colossusKing).Ruin = b => { colossusKing(b); Snapped.Above(b, 4.6f, 0.4f, 200f, 0.35f); };

			list.Add(MonumentsPart.ColossusFeet, Facing.Any, "Colossus Feet", b =>
			{
				// Two vast legs of stone without a trunk: one broke at the knee, the other under it.
				var look = new StatueLook { Robe = false, Bare = true, Armour = true, Until = 0.62f, Seed = 36 };
				Statues.Person(b, Surface.Carved, look, Vector3.zero, 0f, 7f);
				b.Model.Solids.Clear();
				b.SolidBetween(0.25f, 0f, -0.6f, 1.25f, 3.6f, 1.5f);
				b.SolidBetween(-1.7f, 0f, -0.4f, -0.5f, 3.0f, 1.8f);
				Snapped.Above(b, 3.0f, 0.75f, 80f, 0.30f);
			});

			list.Add(MonumentsPart.GiantHead, Facing.Any, "Giant Head King", b => GiantHead(b, new StatueLook { Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 0.32f, Seed = 37 }));
			list.Add(MonumentsPart.GiantHead, Facing.Any, "Giant Head Warrior", b => GiantHead(b, new StatueLook { Hat = StatueHat.CrestedHelm, Hair = StatueHair.Short, Seed = 38 }));
			list.Add(MonumentsPart.GiantHead, Facing.Any, "Giant Head Goddess", b => GiantHead(b, new StatueLook { Hat = StatueHat.Diadem, Hair = StatueHair.Long, Woman = true, Seed = 39 }));
			list.Add(MonumentsPart.GiantHeadTall, Facing.Any, "Watcher Long Faced", b => Watcher(b, false));
			list.Add(MonumentsPart.GiantHeadTall, Facing.Any, "Watcher Hatted", b => Watcher(b, true));

			list.Add(MonumentsPart.SphinxKing, Facing.Any, "Sphinx King", b => Sphinx(b, false)).Ruin = b => { Sphinx(b, false); Snapped.Above(b, 4.6f, 0.12f, 200f, 0.5f); };
			list.Add(MonumentsPart.SphinxHawk, Facing.Any, "Sphinx Hawk", b => Sphinx(b, true)).Ruin = b => { Sphinx(b, true); Snapped.Above(b, 4.5f, 0.12f, 160f, 0.5f); };

			foreach (int kind in new[] { 0, 1, 2 })
			{
				int look = kind;
				list.Add(MonumentsPart.Obelisk, Facing.Any, new[] { "Obelisk Picture Writing", "Obelisk Runes", "Obelisk Plain" }[kind], b => Obelisk(b, look)).Ruin = b => { Obelisk(b, look); Snapped.Above(b, Snapped.Dice("obelisk " + look).Between(2.2f, 5.6f), 0.6f, 40f + 100f * look, 0.16f); };
				if (kind == 2) continue;
				list.Add(MonumentsPart.Stele, Facing.Any, kind == 0 ? "Stele Round Topped" : "Stele Pointed", b => Stele(b, look == 0)).Ruin = b => { Stele(b, look == 0); Snapped.Above(b, 1.3f, 0.8f, 90f, 0.06f); };
			}

			list.Add(MonumentsPart.ReliefKing, Facing.Any, "Cliff King", b => ReliefFigure(b, new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Crown, Hair = StatueHair.Long, Beard = 1f, Mantle = true, Seed = 41, Detail = 1.2f }, true));
			list.Add(MonumentsPart.ReliefKing, Facing.Any, "Cliff Queen", b => ReliefFigure(b, new StatueLook { Pose = StatuePose.Crossed, Hat = StatueHat.Crown, Hair = StatueHair.Long, Woman = true, WideSleeves = true, Seed = 42, Detail = 1.2f }, false));
			list.Add(MonumentsPart.ReliefKing, Facing.Any, "Cliff Warden", b => ReliefFigure(b, new StatueLook { Pose = StatuePose.SwordDown, Hat = StatueHat.Hood, Beard = 0.6f, WideSleeves = true, Seed = 43, Detail = 1.2f }, true));

			list.Add(MonumentsPart.FrozenSoldier, Facing.Any, "Frozen Soldier Spear", b => Frozen(b, true));
			list.Add(MonumentsPart.FrozenSoldier, Facing.Any, "Frozen Soldier Sword", b => Frozen(b, false));
			list.Add(MonumentsPart.IceDragon, Facing.Any, "Dragon In The Ice", IceDragon);
		}

		private static void Bust(PieceBuilder b, StatueLook look)
		{
			b.Use(Surface.Carved);
			b.Lathe(Vector3.zero, new[] { new Vector2(0.17f, 0f), new Vector2(0.17f, 0.05f), new Vector2(0.13f, 0.07f), new Vector2(0.085f, 0.11f), new Vector2(0.080f, 0.15f), new Vector2(0.12f, 0.19f), new Vector2(0.12f, 0.215f), new Vector2(0f, 0.215f) }, 18, 0f, 360f, 35f);
			const float size = 1.15f;
			Statues.Person(b, Surface.Carved, look, V(0f, 0.20f - look.From * size, 0.02f), 0f, size);
			b.Model.Solids.Clear();
			b.SolidBetween(-0.22f, 0f, -0.16f, 0.22f, 0.9f, 0.18f);
		}

		private static void GiantHead(PieceBuilder b, StatueLook look)
		{
			// It lies on its cheek where it fell, sunk to the ear.
			look.From = 1.50f;
			look.Detail = 1.7f;
			look.Head = Vector3.zero;
			const float size = 13f;
			var turn = new Vector3(-24f, 0f, 34f);
			Vector3 middle = Rotation.Euler(turn.x, turn.y, turn.z).Apply(V(0f, 1.66f, 0f)) * size;
			var fallen = new PieceBuilder(b.Level, 7);
			Statues.Person(fallen, Surface.Carved, look, V(0f, 0.95f, 0f) - middle, turn, size);
			foreach (KeyValuePair<Surface, MeshPart> pair in fallen.Model.Parts) b.Model.Parts[pair.Key] = pair.Value;
			b.Solid(V(0f, 0.95f, 0f), V(2.3f, 3.0f, 2.6f), -24f, 0f);
		}

		/// <summary>One of the long-faced heads that stand on a hillside looking out to sea.</summary>
		private static void Watcher(PieceBuilder b, bool hat)
		{
			var s = new Sculptor { Blend = 0.10f, Floor = -0.4f, Wear = 0.035f, WearScale = 1.8f, Seed = hat ? 52 : 51 };
			s.Block(V(0f, 0.75f, -0.05f), V(0.80f, 1.15f, 0.42f), 0.25f);
			s.Block(V(0f, 2.55f, 0.02f), V(0.58f, 1.35f, 0.50f), 0.20f, V(-5f, 0f, 0f));
			s.Bone(V(-0.42f, 3.32f, 0.52f), V(0.42f, 3.32f, 0.52f), 0.155f, 0.155f, 0.08f);
			s.Limb(new[] { V(0f, 3.26f, 0.58f), V(0f, 2.75f, 0.66f), V(0f, 2.36f, 0.80f) }, new[] { 0.12f, 0.135f, 0.17f }, 0.07f);
			s.Egg(V(0f, 1.50f, 0.52f), V(0.36f, 0.22f, 0.26f), default, 0.12f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Ball(V(k * 0.12f, 2.33f, 0.76f), 0.10f, 0.06f);
				s.Egg(V(k * 0.29f, 3.02f, 0.66f), V(0.20f, 0.17f, 0.24f), default, 0.06f, true);
				s.Egg(V(k * 0.28f, 2.60f, 0.42f), V(0.26f, 0.40f, 0.16f), default, 0.12f);
				s.Block(V(k * 0.60f, 2.62f, -0.02f), V(0.055f, 0.66f, 0.15f), 0.04f, V(-5f, 0f, 0f), 0.03f);
				s.Bone(V(k * 0.655f, 2.95f, 0f), V(k * 0.655f, 2.35f, 0.04f), 0.045f, 0.05f, 0.03f, true);
				// Arms held close, the hands meeting low on the belly.
				s.Limb(new[] { V(k * 0.80f, 1.55f, -0.02f), V(k * 0.82f, 0.65f, 0.10f), V(k * 0.24f, 0.22f, 0.42f) }, new[] { 0.16f, 0.12f, 0.08f }, 0.05f);
			}
			s.Curve(new[] { V(-0.27f, 2.02f, 0.60f), V(0f, 2.07f, 0.72f), V(0.27f, 2.02f, 0.60f) }, new[] { 0.045f, 0.070f, 0.045f }, 3, 0.03f);
			s.Curve(new[] { V(-0.27f, 1.90f, 0.60f), V(0f, 1.89f, 0.72f), V(0.27f, 1.90f, 0.60f) }, new[] { 0.045f, 0.065f, 0.045f }, 3, 0.03f);
			s.Make(b, Surface.Rock, 0.085f, 3200, 900, 170);
			if (hat)
			{
				// A drum of another stone, as a topknot.
				b.Use(Surface.Stone);
				b.Lathe(V(0f, 3.78f, -0.06f), new[] { new Vector2(0.60f, 0f), new Vector2(0.72f, 0.08f), new Vector2(0.72f, 0.62f), new Vector2(0.64f, 0.70f), new Vector2(0.36f, 0.72f), new Vector2(0.33f, 0.90f), new Vector2(0f, 0.94f) }, 16, 0f, 360f, 35f);
			}
			b.SolidBetween(-0.8f, 0f, -0.5f, 0.8f, 3.9f, 0.6f);
		}

		/// <summary>16 m from the tail to the paws, its chin 5 m up.</summary>
		private static void Sphinx(PieceBuilder b, bool hawk)
		{
			var s = new Sculptor { Blend = 0.03f, Floor = -0.2f, Wear = 0.05f, WearScale = 0.55f, Seed = hawk ? 62 : 61 };
			const float size = 7.4f;
			s.At(V(0f, -0.35f, -0.4f), default, size);
			Beasts.Lion(s, false, 0f, false);
			s.Egg(V(0f, 0.62f, 0.46f), V(0.21f, 0.24f, 0.17f), default, 0.06f);
			s.End();
			s.At(V(0f, 7.3f, 4.1f), default, 13.5f);
			if (hawk)
			{
				s.At(V(0f, 0.01f, 0.01f), default, 0.78f);
				Beasts.HawkHead(s, false);
				s.End();
			}
			else
			{
				Statues.Head(s, new StatueLook { Hair = StatueHair.None, Seed = 5 });
				s.Curve(new[] { V(0f, -0.11f, 0.075f), V(0f, -0.17f, 0.082f), V(0f, -0.215f, 0.095f) }, new[] { 0.013f, 0.014f, 0.017f }, 3, 0.006f);
			}
			// The striped head cloth: over the brow, out behind the ears, two ends down on the breast.
			s.Field(V(0f, -0.04f, -0.05f), 0.30f, p =>
			{
				float stripe = 0.0035f * (float)Math.Cos(p.y * 260f + 14f * Math.Abs(p.x) * 3f);
				float cap = (V(p.x / 0.100f, (p.y - 0.045f) / 0.090f, (p.z + 0.020f) / 0.108f).magnitude - 1f) * 0.092f;
				cap = Math.Max(cap, 0.050f + 0.10f * Math.Max(0f, -p.z * 0.6f) - p.y);
				float half = 0.096f + 0.072f * Sculptor.Ease(0.05f, -0.10f, p.y) - 0.03f * Sculptor.Ease(-0.10f, -0.20f, p.y);
				float sheet = Math.Max(Math.Max(Math.Abs(p.x) - half, Math.Abs(p.z + 0.045f) - 0.050f), Math.Max(p.y - 0.075f, -0.215f - p.y));
				return Math.Min(cap, sheet) + stripe;
			}, 0.006f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Field(V(k * 0.100f, -0.17f, 0.045f), 0.14f, p =>
				{
					float mid = 0.108f - 0.10f * (-0.06f - p.y) * 0.8f, front = 0.012f + 0.55f * (-0.08f - p.y);
					return Math.Max(Math.Max(Math.Abs(Math.Abs(p.x) - mid) - 0.030f, Math.Abs(p.z - front) - 0.016f), Math.Max(p.y + 0.055f, -0.285f - p.y)) + 0.003f * (float)Math.Cos(p.y * 300f);
				}, 0.006f);
			}
			s.Curve(new[] { V(-0.090f, 0.050f, 0.040f), V(-0.060f, 0.066f, 0.088f), V(0f, 0.072f, 0.104f), V(0.060f, 0.066f, 0.088f), V(0.090f, 0.050f, 0.040f) }, new[] { 0.009f, 0.010f, 0.010f, 0.010f, 0.009f }, 3, 0.004f);
			s.Curve(new[] { V(0f, 0.070f, 0.106f), V(0f, 0.090f, 0.128f), V(0f, 0.118f, 0.116f), V(0f, 0.132f, 0.132f) }, new[] { 0.010f, 0.013f, 0.015f, 0.008f }, 3, 0.004f);
			s.End();
			s.Make(b, Surface.Carved, 0.150f, 9000, 2600, 420);
			b.SolidBetween(-2.4f, 0f, -6.6f, 2.4f, 4.4f, 4.6f);
			b.SolidBetween(-2.2f, 0f, 4.6f, -0.8f, 1.1f, 7.6f);
			b.SolidBetween(0.8f, 0f, 4.6f, 2.2f, 1.1f, 7.6f);
			b.SolidBetween(-1.8f, 4.4f, 2.2f, 1.8f, 8.6f, 5.4f);
		}

		/// <summary>8.4 m, on its own low foot.</summary>
		private static void Obelisk(PieceBuilder b, int kind)
		{
			b.Use(Surface.Carved);
			b.Worn(-0.86f, 0f, -0.86f, 0.86f, 0.34f, 0.86f, 0.02f, 0.035f, 0, Faces.Bottom);
			b.Box(-0.72f, 0.34f, -0.72f, 0.72f, 0.52f, 0.72f, 0.05f, 0, Faces.Bottom, true);
			const float low = 0.52f, high = 7.55f, h0 = 0.56f, h1 = 0.385f;
			Vector3[] Ring(float half, float y)
			{
				float c = half - 0.022f;
				return new[] { V(-c, y, half), V(c, y, half), V(half, y, c), V(half, y, -c), V(c, y, -half), V(-c, y, -half), V(-half, y, -c), V(-half, y, c) };
			}
			b.Loft(new List<Vector3[]> { Ring(h0, low), Ring((h0 + h1) * 0.5f, (low + high) * 0.5f), Ring(h1, high) }, false, false, 20f);
			b.Use(kind == 0 ? Surface.Gilded : Surface.Carved);
			b.Loft(new List<Vector3[]> { Ring(h1 + (kind == 0 ? 0.012f : 0f), high - (kind == 0 ? 0.06f : 0f)), Ring(h1 + (kind == 0 ? 0.012f : 0f), high), Ring(0.024f, 8.4f) }, false, true, 20f);
			if (kind < 2 && b.Middling)
			{
				float lean = (float)(Math.Atan2(h0 - h1, high - low) * 180.0 / Math.PI);
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					b.Push(V(0f, low, h0), V(-lean, 0f, 0f));
					b.Use(Surface.Carved);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.30f - 0.012f, 0.35f, -0.012f, k * 0.30f + 0.012f, 6.65f, 0.012f, 0f, 1, Faces.Back);
					if (b.Fine)
					{
						if (kind == 0) Pictures(b, 0.235f, 0.42f, 6.6f);
						else Runes(b, 0f, 0.5f, 6.5f, 0.34f, side);
					}
					b.Pop();
					b.Pop();
				}
			}
			b.SolidBetween(-0.86f, 0f, -0.86f, 0.86f, 0.5f, 0.86f);
			b.SolidBetween(-0.52f, 0.5f, -0.52f, 0.52f, 8.2f, 0.52f);
		}

		/// <summary>A raised stroke on a face that looks towards +z: no back, so writing stays cheap.</summary>
		internal static void Stroke(PieceBuilder b, Vector3 from, Vector3 to, float width, float deep)
		{
			from.z = to.z = 0f;
			Vector3 way = StructureMath.Unit(to - from), side = V(-way.y, way.x, 0f) * (width * 0.5f), up = V(0f, 0f, deep), foot = V(0f, 0f, -0.004f);
			Vector3 a = from - side, c = to - side, d = to + side, e = from + side;
			b.Quad(a + up, c + up, d + up, e + up);
			b.Quad(a + foot, c + foot, c + up, a + up);
			b.Quad(d + foot, e + foot, e + up, d + up);
			b.Quad(c + foot, d + foot, d + up, c + up);
			b.Quad(e + foot, a + foot, a + up, e + up);
		}

		/// <summary>A column of small pictures in low relief on the face z = 0, from y0 up to y1.</summary>
		internal static void Pictures(PieceBuilder b, float half, float y0, float y1)
		{
			StructureRandom random = b.Random;
			float y = y1;
			int last = -1;
			while (y > y0 + half * 1.6f)
			{
				int kind = random.Range(7);
				if (kind == last) kind = (kind + 3) % 7;
				last = kind;
				float tall = half * (kind == 2 || kind == 5 ? 0.9f : 1.7f), m = y - tall * 0.5f, h = half;
				const float d = 0.016f;
				switch (kind)
				{
					case 0: // a sun with wings
						b.Push(V(0f, m, -0.004f));
						b.Extrude(Star(10, h * 0.42f, h * 0.36f), 0f, d, 0f, -1, false);
						for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 3; i++) Stroke(b, V(k * h * 0.4f, h * (0.12f - 0.14f * i), 0.004f), V(k * h * (1.0f - 0.16f * i), h * (0.34f - 0.22f * i), 0.004f), h * 0.11f, d);
						b.Pop();
						break;
					case 1: // a bird that stands
						b.Ball(V(-h * 0.05f, m, 0f), V(h * 0.34f, h * 0.24f, d), 5);
						b.Ball(V(h * 0.34f, m + h * 0.44f, 0f), V(h * 0.17f, h * 0.16f, d), 5);
						Stroke(b, V(h * 0.12f, m + h * 0.12f, 0.004f), V(h * 0.32f, m + h * 0.40f, 0.004f), h * 0.18f, d);
						Stroke(b, V(h * 0.46f, m + h * 0.42f, 0.004f), V(h * 0.68f, m + h * 0.34f, 0.004f), h * 0.07f, d);
						Stroke(b, V(-h * 0.25f, m - h * 0.05f, 0.004f), V(-h * 0.80f, m - h * 0.38f, 0.004f), h * 0.16f, d);
						for (int k = 0; k < 2; k++) Stroke(b, V(h * (0.02f + 0.14f * k), m - h * 0.2f, 0.004f), V(h * (0.04f + 0.14f * k), m - h * 0.75f, 0.004f), h * 0.07f, d);
						break;
					case 2: // water
						for (int row = 0; row < 3; row++)
						{
							for (int i = 0; i < 6; i++) Stroke(b, V(h * (-0.9f + 0.3f * i), m + h * (0.26f - 0.26f * row + (i % 2 == 0 ? 0f : 0.12f)), 0.003f), V(h * (-0.6f + 0.3f * i), m + h * (0.26f - 0.26f * row + (i % 2 == 0 ? 0.12f : 0f)), 0.003f), h * 0.07f, d);
						}
						break;
					case 3: // an eye
						b.Tube(new[] { V(-h * 0.85f, m, 0f), V(-h * 0.3f, m + h * 0.34f, 0.002f), V(h * 0.4f, m + h * 0.30f, 0.002f), V(h * 0.85f, m - h * 0.05f, 0f) }, h * 0.06f, 3);
						b.Tube(new[] { V(-h * 0.85f, m, 0f), V(-h * 0.1f, m - h * 0.28f, 0.002f), V(h * 0.6f, m - h * 0.10f, 0f) }, h * 0.055f, 3);
						b.Ball(V(0f, m + h * 0.03f, 0f), V(h * 0.20f, h * 0.20f, d), 5);
						b.Tube(new[] { V(0f, m - h * 0.28f, 0f), V(-h * 0.06f, m - h * 0.62f, 0f), V(h * 0.25f, m - h * 0.66f, 0f) }, h * 0.05f, 3);
						break;
					case 4: // somebody who kneels
						b.Ball(V(0f, m + h * 0.62f, 0f), V(h * 0.17f, h * 0.19f, d), 5);
						Stroke(b, V(-h * 0.06f, m + h * 0.45f, 0.004f), V(-h * 0.18f, m - h * 0.2f, 0.004f), h * 0.34f, d);
						Stroke(b, V(-h * 0.2f, m - h * 0.25f, 0.004f), V(h * 0.42f, m - h * 0.12f, 0.004f), h * 0.2f, d);
						Stroke(b, V(h * 0.42f, m - h * 0.12f, 0.004f), V(h * 0.36f, m - h * 0.72f, 0.004f), h * 0.14f, d);
						Stroke(b, V(0f, m + h * 0.30f, 0.004f), V(h * 0.62f, m + h * 0.42f, 0.004f), h * 0.10f, d);
						break;
					case 5: // a boat
						b.Tube(new[] { V(-h * 0.9f, m + h * 0.32f, 0f), V(-h * 0.5f, m - h * 0.14f, 0.002f), V(h * 0.5f, m - h * 0.14f, 0.002f), V(h * 0.9f, m + h * 0.32f, 0f) }, h * 0.09f, 3);
						b.Box(-h * 0.26f, m, -0.004f, h * 0.26f, m + h * 0.32f, d * 0.8f, 0.002f, -1, Faces.Back);
						break;
					default: // reeds
						for (int k = -1; k <= 1; k++)
						{
							Stroke(b, V(k * h * 0.45f, m - h * 0.75f, 0.003f), V(k * h * 0.45f, m + h * 0.3f, 0.003f), h * 0.08f, d);
							b.Ball(V(k * h * 0.45f + h * 0.06f, m + h * 0.5f, 0f), V(h * 0.12f, h * 0.28f, d), 5);
						}
						break;
				}
				y -= tall + half * 0.32f;
			}
		}

		/// <summary>A column of angular runes; every one a stave with twigs.</summary>
		internal static void Runes(PieceBuilder b, float x, float y0, float y1, float tall, int seed, bool glow = false, float width = 0.030f)
		{
			var random = new StructureRandom(seed + 71, 9u);
			if (glow) b.Use(Surface.Glow);
			for (float y = y1 - tall; y >= y0; y -= tall * 1.28f)
			{
				float w = tall * 0.42f, d = 0.016f;
				void Line(float ax, float ay, float bx, float by) => Stroke(b, V(x + ax * w, y + ay * tall, 0f), V(x + bx * w, y + by * tall, 0f), width, d);
				bool two = random.Chance(0.35f);
				Line(two ? -0.5f : 0f, 0f, two ? -0.5f : 0f, 1f);
				if (two) Line(0.5f, 0f, 0.5f, 1f);
				float from = two ? -0.5f : 0f;
				int twigs = 1 + random.Range(3);
				for (int i = 0; i < twigs; i++)
				{
					float at = random.Between(0.25f, 0.95f), slant = random.Pick(-0.3f, 0.3f, -0.45f);
					Line(from, at, 0.5f, Math.Max(0f, Math.Min(1f, at + slant)));
					if (!two && random.Chance(0.4f)) Line(from, at, -0.5f, Math.Max(0f, Math.Min(1f, at + slant)));
				}
			}
		}

		private static void Stele(PieceBuilder b, bool round)
		{
			b.Use(Surface.Carved);
			b.Worn(-0.72f, 0f, -0.30f, 0.72f, 0.22f, 0.30f, 0.02f, 0.03f, 0, Faces.Bottom);
			var outline = new List<Vector2> { new Vector2(0.52f, 0.2f) };
			if (round)
			{
				int steps = b.Fine ? 14 : b.Middling ? 8 : 4;
				for (int i = 0; i <= steps; i++)
				{
					StructureMath.SinCos(90f - 180f * i / steps, out float s, out float c);
					outline.Add(new Vector2(s * 0.50f, 1.95f + c * 0.50f));
				}
			}
			else
			{
				outline.Add(new Vector2(0.50f, 2.05f));
				outline.Add(new Vector2(0.30f, 2.12f));
				outline.Add(new Vector2(0f, 2.55f));
				outline.Add(new Vector2(-0.30f, 2.12f));
				outline.Add(new Vector2(-0.50f, 2.05f));
			}
			outline.Add(new Vector2(-0.52f, 0.2f));
			// Counter-clockwise, as the extrusion wants it.
			b.Extrude(outline, -0.13f, 0.13f, 0.02f, 1);
			if (b.Middling)
			{
				b.Push(V(0f, 0f, 0.13f));
				b.Push(V(0f, 2.02f, -0.004f));
				b.Extrude(Star(12, 0.24f, 0.15f), 0f, 0.022f, 0.004f, -1, false);
				b.Pop();
				b.Ball(V(0f, 2.02f, 0.014f), V(0.10f, 0.10f, 0.03f), 10);
				b.Box(-0.44f, 1.66f, -0.01f, 0.44f, 1.70f, 0.018f, 0.005f, 0, Faces.Back);
				b.Box(-0.44f, 0.98f, -0.01f, 0.44f, 1.02f, 0.018f, 0.005f, 0, Faces.Back);
				if (b.Fine)
				{
					// Two people bring something to a third who sits.
					for (int i = 0; i < 2; i++)
					{
						float x = -0.30f + 0.24f * i;
						b.Ball(V(x, 1.53f, 0f), V(0.045f, 0.055f, 0.022f), 8);
						b.Beam(V(x, 1.47f, 0f), V(x - 0.01f, 1.05f, 0f), 0.030f, 0.10f, V(1f, 0f, 0f), 0.008f);
						b.Beam(V(x, 1.40f, 0.004f), V(x + 0.13f, 1.42f, 0.004f), 0.024f, 0.030f, V(0f, 1f, 0f), 0.006f);
						b.Ball(V(x + 0.145f, 1.45f, 0f), V(0.034f, 0.028f, 0.020f), 6);
					}
					b.Ball(V(0.27f, 1.56f, 0f), V(0.050f, 0.060f, 0.024f), 8);
					b.Beam(V(0.27f, 1.50f, 0f), V(0.28f, 1.24f, 0f), 0.032f, 0.12f, V(1f, 0f, 0f), 0.008f);
					b.Beam(V(0.32f, 1.24f, 0f), V(0.14f, 1.24f, 0f), 0.030f, 0.08f, V(0f, 1f, 0f), 0.008f);
					b.Beam(V(0.16f, 1.26f, 0f), V(0.15f, 1.05f, 0f), 0.030f, 0.07f, V(1f, 0f, 0f), 0.008f);
					b.Box(0.24f, 1.04f, -0.01f, 0.38f, 1.20f, 0.014f, 0.004f, 1, Faces.Back);
					Letters(b, 0.40f, 0.34f, 0.94f, 0f, 0.060f);
				}
				b.Pop();
			}
			b.SolidBetween(-0.6f, 0f, -0.22f, 0.6f, 2.45f, 0.22f);
		}

		/// <summary>A figure 9 m tall that stands half out of the rock of a niche 6 m wide and 12.5 m high; the back of the niche at z = 0.</summary>
		private static void ReliefFigure(PieceBuilder b, StatueLook look, bool sword)
		{
			const float size = 5.1f;
			Statues.Person(b, Surface.Carved, look, V(0f, 0.9f, 0.45f), 0f, size);
			b.Use(Surface.Carved);
			if (sword)
			{
				Vector3 hands = (Statues.Held(look, 1) + Statues.Held(look, -1)) * (0.5f * size);
				Gear.Sword(b, V(0f, hands.y + 0.9f, hands.z + 0.45f), V(0f, -1f, 0f), V(0f, 0f, 1f), hands.y - 0.1f, size * 1.2f);
			}
			b.Worn(-2.1f, 0f, -0.6f, 2.1f, 0.95f, 2.1f, 0.05f, 0.08f, 0, Faces.Bottom | Faces.Back);
			if (b.Fine) Letters(b, 1.7f, 0.25f, 0.72f, 2.1f, 0.20f);
			b.Model.Solids.Clear();
			b.SolidBetween(-2.1f, 0f, -0.6f, 2.1f, 9f, 2.1f);
		}

		private static void Frozen(PieceBuilder b, bool spear)
		{
			var look = new StatueLook { Pose = spear ? StatuePose.Staff : StatuePose.SwordHigh, Hat = spear ? StatueHat.Helm : StatueHat.Horned, Robe = false, Armour = true, Cloak = true, Beard = spear ? 0f : 0.7f, Hair = StatueHair.Long, Head = V(spear ? 12f : -6f, 10f, 0f), Build = 1.05f, From = 0.35f, Seed = spear ? 71 : 72 };
			var feet = V(0f, -0.35f, 0f);
			Statues.Person(b, Surface.Marble, look, feet, V(6f, 0f, -5f), 1.05f);
			b.Use(Surface.Metal);
			Vector3 Turned(Vector3 p) => Rotation.Euler(6f, 0f, -5f).Apply(p * 1.05f) + feet;
			Vector3 hand = Turned(Statues.Held(look, 1));
			if (spear) Gear.Spear(b, hand + V(0.10f, -1.2f, -0.1f), hand + V(-0.10f, 1.15f, 0.1f), 1.05f);
			else Gear.Sword(b, hand, V(-0.42f, 0.9f, 0f), V(0f, 0f, 1f), 0.85f, 1.05f);
			// The ice has crept up over the hips and one arm; it runs out in tongues over the ground.
			var ice = new Sculptor { Blend = 0.10f, Floor = -0.12f, Wear = 0.03f, WearScale = 3.2f, Seed = 73 };
			ice.Egg(V(0f, 0.12f, -0.05f), V(0.80f, 0.42f, 0.70f));
			ice.Egg(V(-0.05f, 0.42f, -0.10f), V(0.38f, 0.42f, 0.30f), V(0f, 0f, 8f));
			ice.Egg(V(-0.28f, 0.80f, -0.12f), V(0.17f, 0.46f, 0.18f), V(0f, 0f, 14f));
			ice.Egg(V(0.55f, 0.08f, 0.35f), V(0.45f, 0.22f, 0.40f));
			for (int i = 0; i < 7; i++)
			{
				StructureMath.SinCos(i * 53f + 20f, out float sin, out float cos);
				ice.Block(V(sin * 0.52f, 0.12f, cos * 0.46f), V(0.16f, 0.26f + 0.05f * (i % 3), 0.13f), 0.02f, V(cos * 24f, i * 40f, -sin * 24f), 0.03f);
			}
			ice.Make(b, Surface.ClearIce, 0.055f, 1300, 420, 110);
			b.Model.Solids.Clear();
			b.SolidBetween(-0.55f, 0f, -0.5f, 0.55f, 1.4f, 0.45f);
		}

		private static void IceDragon(PieceBuilder b)
		{
			// The same beast as on the pedestals, five times life, caught as it climbed out: only what is free of the ice is modelled finely.
			const float size = 3.4f;
			var s = new Sculptor { Blend = 0.03f, Floor = 0.2f, Seed = 75 };
			s.At(V(0f, -1.4f, -1.2f), V(-4f, 0f, 0f), size);
			Beasts.Dragon(s, true);
			s.End();
			s.Make(b, Surface.Obsidian, 0.115f, 7500, 2200, 380);
			b.Use(Surface.Obsidian);
			Beasts.DragonWing(b, V(-0.6f, 3.5f, -1.5f), -1, 3.6f, 0.9f, 0.10f);
			Beasts.DragonWing(b, V(0.6f, 3.5f, -1.5f), 1, 3.4f, 0.35f, 0.10f);
			var ice = new Sculptor { Blend = 0.55f, Floor = -0.3f, Wear = 0.16f, WearScale = 0.7f, Seed = 76 };
			ice.Egg(V(0f, 0.3f, -1.6f), V(4.6f, 2.3f, 4.6f));
			ice.Egg(V(-3.6f, 0.6f, -2.8f), V(2.8f, 3.0f, 2.6f), V(0f, 0f, 14f));
			ice.Egg(V(2.6f, 0.2f, 1.0f), V(2.4f, 1.5f, 2.6f));
			ice.Egg(V(0.4f, 1.8f, -3.0f), V(1.9f, 1.9f, 1.8f));
			for (int i = 0; i < 12; i++)
			{
				// Slabs the frost has pushed up round the edge.
				StructureMath.SinCos(i * 31f + 12f, out float sin, out float cos);
				ice.Block(V(sin * 3.9f, 0.5f, cos * 3.6f - 1.2f), V(0.75f, 1.1f + 0.5f * ((i * 5) % 4), 0.42f), 0.08f, V(cos * 26f, i * 31f + 25f, -sin * 26f), 0.14f);
			}
			ice.Make(b, Surface.ClearIce, 0.24f, 3600, 1100, 220);
			b.Use(Surface.Snow);
			b.Drift(-4.6f, -5.2f, 4.4f, 3.2f, -0.05f, 0.55f, 7);
			b.SolidBetween(-3.4f, 0f, -4.6f, 3.4f, 2.0f, 1.6f);
			b.SolidBetween(-1.2f, 2.0f, -2.4f, 1.2f, 5.4f, 0.8f);
		}
	}
}
