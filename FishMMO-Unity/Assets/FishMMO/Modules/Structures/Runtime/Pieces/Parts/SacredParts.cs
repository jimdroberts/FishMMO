using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Sacred family, 680 to 739. Numbers are stored in designs: append, never renumber.</summary>
	public enum SacredPart
	{
		AltarStone = 680, AltarFire = 681, AltarBlood = 682, AltarSun = 683, Menhir = 684, Trilithon = 685, RuneStone = 686, Dolmen = 687, WaysidePillar = 688, PostShrine = 689,
		SunPost = 690, GablePost = 691, MarketLantern = 692, LychPost = 693, SpiritGate = 694, PrayerWheel = 695, WheelRail = 696, BellFrame = 697, GreatBell = 698, EaveTier = 699,
		TierHall = 700, StupaDome = 701, StupaSpire = 702, Mirror = 703, Lectern = 704, Confessional = 705, HolyFont = 706, Rail = 707, PavilionPost = 708, PavilionScreen = 709,
		RagTree = 710, IdolWood = 711, SeaShrine = 712, PrayerFlags = 713, IncenseBowl = 714, GroveStone = 715, HornedAltar = 716, Kneeler = 717, SunDisc = 718, PierSquare = 719,
		TalanTrunk = 720, TalanCrown = 721, CliffTimbers = 722, CloisterArch = 723, CloisterPost = 724,
		MinsterBay = 725, MinsterBlind = 726, MinsterDoor = 727, MinsterCorner = 728, MinsterArcade = 729, MinsterButtress = 730, MinsterGable = 731, MinsterBelfry = 732, MinsterVault = 733,
		FlyingButtress = 734, Spire = 735, Pinnacle = 736, StaveBay = 737, StaveDoor = 738, DragonFinial = 739,
	}

	/// <summary>
	/// The gods of this world are shown by the sun, the moon, a tree, a flame or a star; nothing here borrows the sign of a
	/// religion people hold.
	/// </summary>
	internal static partial class SacredParts
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		/// <summary>Marks a piece whose ends lie open against the next of its kind.</summary>
		internal static BuiltinPiece Joining(this BuiltinPiece piece)
		{
			piece.Joins = true;
			return piece;
		}

		internal static void Add(List<BuiltinPiece> list)
		{
			int first = list.Count;
			Altars(list);
			OldStones(list);
			Wayside(list);
			Temples(list);
			Inside(list);
			Minster(list);
			Snapped.Twins(list, first,
				new Enum[] { SacredPart.AltarStone, SacredPart.GroveStone, SacredPart.Dolmen, SacredPart.RagTree, SacredPart.TalanTrunk, SacredPart.TalanCrown, SacredPart.CliffTimbers },
				new Enum[] { SacredPart.CloisterArch, SacredPart.MinsterDoor, SacredPart.MinsterCorner, SacredPart.MinsterArcade, SacredPart.MinsterGable, SacredPart.MinsterBelfry, SacredPart.StaveBay, SacredPart.StaveDoor, SacredPart.PavilionScreen },
				new Enum[] { SacredPart.PrayerFlags, SacredPart.SunDisc, SacredPart.GreatBell, SacredPart.PrayerWheel, SacredPart.DragonFinial });
		}

		/// <summary>The four signs, on a face at z = 0 looking to +z: 0 sun, 1 moon, 2 tree, 3 flame, 4 star.</summary>
		internal static void Sign(PieceBuilder b, Vector3 at, int which, float size, float deep = 0.03f)
		{
			b.Push(at);
			switch (which % 5)
			{
				case 0:
					b.Ball(Vector3.zero, V(size * 0.42f, size * 0.42f, deep), b.Fine ? 12 : 7);
					for (int i = 0; i < 12 && b.Middling; i++)
					{
						StructureMath.SinCos(i * 30f, out float s, out float c);
						MonumentsParts.Stroke(b, V(s, c, 0f) * (size * 0.52f), V(s, c, 0f) * (size * (i % 2 == 0 ? 1f : 0.78f)), size * 0.11f, deep * 0.7f);
					}
					break;
				case 1:
					var moon = new List<Vector2>();
					int steps = b.Fine ? 14 : 7;
					for (int i = 0; i <= steps; i++)
					{
						StructureMath.SinCos(-150f + 300f * i / steps, out float s, out float c);
						moon.Add(new Vector2(c * size * 0.85f - size * 0.1f, -s * size * 0.85f));
					}
					for (int i = steps - 1; i > 0; i--)
					{
						StructureMath.SinCos(-150f + 300f * i / steps, out float s, out float c);
						moon.Add(new Vector2(c * size * 0.62f - size * 0.32f, -s * size * 0.66f));
					}
					b.Push(Vector3.zero, V(0f, 0f, 35f));
					b.Extrude(moon, -0.004f, deep, deep * 0.2f, -1, false);
					b.Pop();
					break;
				case 2:
					MonumentsParts.Stroke(b, V(0f, -size, 0f), V(0f, size * 0.55f, 0f), size * 0.16f, deep);
					for (int i = 0; i < 4 && b.Middling; i++)
					{
						for (int k = -1; k <= 1; k += 2)
						{
							float y = -size * 0.35f + size * 0.30f * i, reach = size * (0.78f - 0.14f * i);
							MonumentsParts.Stroke(b, V(0f, y, 0f), V(k * reach, y + reach * 0.62f, 0f), size * 0.10f, deep * 0.9f);
							b.Ball(V(k * reach, y + reach * 0.66f, 0f), V(size * 0.11f, size * 0.13f, deep), 6);
						}
					}
					for (int k = -1; k <= 1; k += 2) MonumentsParts.Stroke(b, V(0f, -size * 0.82f, 0f), V(k * size * 0.5f, -size * 1.02f, 0f), size * 0.10f, deep * 0.9f);
					break;
				case 3:
					var flame = new List<Vector2> { new Vector2(0f, -0.9f), new Vector2(0.45f, -0.72f), new Vector2(0.62f, -0.30f), new Vector2(0.50f, 0.12f), new Vector2(0.36f, 0.34f), new Vector2(0.30f, 0.02f), new Vector2(0.10f, 0.42f), new Vector2(0.06f, 1.0f), new Vector2(-0.24f, 0.55f), new Vector2(-0.34f, 0.10f), new Vector2(-0.52f, 0.30f), new Vector2(-0.62f, -0.25f), new Vector2(-0.45f, -0.72f) };
					for (int i = 0; i < flame.Count; i++) flame[i] *= size;
					b.Extrude(flame, -0.004f, deep, deep * 0.25f, -1, false);
					break;
				default:
					b.Extrude(MonumentsParts.Star(8, size, size * 0.42f), -0.004f, deep, deep * 0.3f, -1, false);
					break;
			}
			b.Pop();
		}

		// ── Altars: their front towards +z, the slab about 1 m up ──

		private static void Altars(List<BuiltinPiece> list)
		{
			list.Add(SacredPart.AltarStone, Facing.Any, "Altar Slab On Legs", b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.95f, 0f, -0.42f, 0.95f, 0.12f, 0.42f, 0.012f, 0.02f, 0, Faces.Bottom);
				for (int k = -1; k <= 1; k += 2) b.Lathe(V(k * 0.68f, 0.12f, 0f), new[] { new Vector2(0.21f, 0f), new Vector2(0.21f, 0.07f), new Vector2(0.14f, 0.12f), new Vector2(0.125f, 0.66f), new Vector2(0.17f, 0.72f), new Vector2(0.22f, 0.78f), new Vector2(0f, 0.78f) }, 14, 0f, 360f, 35f);
				b.Box(-0.42f, 0.12f, -0.24f, 0.42f, 0.88f, 0.20f, 0.02f, 0, Faces.Bottom, true);
				b.Worn(-1.05f, 0.88f, -0.48f, 1.05f, 1.04f, 0.48f, 0.01f, 0.03f, 0, Faces.None);
				Sign(b, V(0f, 0.50f, 0.20f), 0, 0.26f);
				AltarCloth(b, 1.045f, 0.49f);
				TombsParts.Candle(b, V(-0.72f, 1.05f, 0f), 0.24f);
				TombsParts.Candle(b, V(0.72f, 1.05f, 0f), 0.24f);
				b.SolidBetween(-1.0f, 0f, -0.45f, 1.0f, 1.04f, 0.45f);
			});
			list.Add(SacredPart.AltarStone, Facing.Any, "Altar Block", b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.98f, 0f, -0.46f, 0.98f, 0.14f, 0.46f, 0.012f, 0.025f, 0, Faces.Bottom);
				b.Box(-0.86f, 0.14f, -0.36f, 0.86f, 0.90f, 0.36f, 0.02f, 0, Faces.Bottom, true);
				b.Worn(-1.0f, 0.89f, -0.48f, 1.0f, 1.03f, 0.48f, 0.01f, 0.03f, 0, Faces.None);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					float x = -0.645f + 0.43f * i;
					b.Box(x - 0.18f, 0.20f, 0.35f, x + 0.18f, 0.24f, 0.39f, 0.008f, 0, Faces.Back);
					for (int k = -1; k <= 1; k += 2) b.Round(V(x + k * 0.17f, 0.24f, 0.365f), V(x + k * 0.17f, 0.66f, 0.365f), 0.022f, 0.020f, 6, false, false);
					if (b.Fine)
					{
						var arch = new List<Vector3>();
						for (int s = 0; s <= 8; s++)
						{
							StructureMath.SinCos(-90f + 22.5f * s, out float si, out float co);
							arch.Add(V(x + si * 0.17f, 0.66f + co * 0.15f, 0.37f));
						}
						b.Tube(arch, 0.024f, 5, null, false);
						Sign(b, V(x, 0.50f, 0.36f), i, 0.115f, 0.02f);
					}
				}
				TombsParts.Candle(b, V(-0.78f, 1.03f, -0.12f), 0.26f);
				TombsParts.Candle(b, V(-0.62f, 1.03f, 0.05f), 0.15f, false);
				TombsParts.Candle(b, V(0.76f, 1.03f, -0.08f), 0.20f);
				b.Use(Swatch.Gold);
				b.Lathe(V(0f, 1.03f, -0.05f), new[] { new Vector2(0.09f, 0f), new Vector2(0.025f, 0.03f), new Vector2(0.025f, 0.12f), new Vector2(0.09f, 0.17f), new Vector2(0.11f, 0.26f), new Vector2(0.10f, 0.26f), new Vector2(0f, 0.19f) }, 12);
				b.SolidBetween(-0.98f, 0f, -0.46f, 0.98f, 1.03f, 0.46f);
			});
			list.Add(SacredPart.AltarFire, Facing.Any, "Fire Altar Bowl", b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.95f, 0f, -0.95f, 0.95f, 0.30f, 0.95f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.Worn(-0.66f, 0.30f, -0.66f, 0.66f, 0.58f, 0.66f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.Lathe(V(0f, 0.58f, 0f), new[] { new Vector2(0.34f, 0f), new Vector2(0.22f, 0.10f), new Vector2(0.20f, 0.22f), new Vector2(0.40f, 0.34f), new Vector2(0.62f, 0.52f), new Vector2(0.68f, 0.64f), new Vector2(0.60f, 0.66f), new Vector2(0.50f, 0.54f), new Vector2(0f, 0.48f) }, 20, 0f, 360f, 35f);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 90f, 0f));
					Sign(b, V(0f, 0.445f, 0.66f), 3, 0.10f, 0.02f);
					b.Pop();
				}
				BuiltinPieces.Coals(b, V(0f, 1.14f, 0f), 0.46f, 0.85f);
				b.Mark(MarkKind.Fire, V(0f, 1.25f, 0f), 1.3f);
				b.SolidBetween(-0.95f, 0f, -0.95f, 0.95f, 0.3f, 0.95f);
				b.SolidBetween(-0.6f, 0.3f, -0.6f, 0.6f, 1.2f, 0.6f);
			});
			list.Add(SacredPart.HornedAltar, Facing.Any, "Horned Altar", b =>
			{
				// A cube of masonry with a horn of stone at every corner, fire in the hollow between them.
				b.Use(Surface.Stone);
				b.Box(-0.80f, 0f, -0.80f, 0.80f, 1.08f, 0.80f, 0.03f, 0, Faces.Bottom);
				b.Use(Surface.Carved);
				b.Worn(-0.92f, 0f, -0.92f, 0.92f, 0.18f, 0.92f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.Box(-0.90f, 1.06f, -0.90f, 0.90f, 1.24f, 0.90f, 0.035f, 0, Faces.None, true);
				for (int i = 0; i < 4; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 90f, 0f));
					b.Tube(new[] { V(0.70f, 1.20f, 0.70f), V(0.74f, 1.38f, 0.74f), V(0.86f, 1.54f, 0.86f), V(0.98f, 1.58f, 0.98f) }, 0.15f, 8, new[] { 1.1f, 0.9f, 0.55f, 0.12f });
					b.Pop();
				}
				BuiltinPieces.Coals(b, V(0f, 1.26f, 0f), 0.48f, 0.80f);
				b.Mark(MarkKind.Fire, V(0f, 1.36f, 0f), 1.2f);
				b.SolidBetween(-0.88f, 0f, -0.88f, 0.88f, 1.3f, 0.88f);
			});
			list.Add(SacredPart.AltarBlood, Facing.Any, "Blood Altar", b =>
			{
				// A slab hollowed for what lies on it, a runnel to a bowl at its foot.
				var s = new Sculptor { Blend = 0.04f, Floor = -0.1f, Wear = 0.018f, WearScale = 3f, Seed = 131 };
				s.Block(V(0f, 0.36f, 0f), V(0.55f, 0.46f, 0.34f), 0.08f);
				s.Block(V(0f, 0.90f, 0f), V(1.12f, 0.13f, 0.52f), 0.06f, V(0f, 0f, 1f), 0.03f);
				s.Egg(V(-0.05f, 1.08f, 0f), V(0.78f, 0.13f, 0.27f), default, 0.05f, true);
				s.Curve(new[] { V(0.3f, 1.03f, 0.1f), V(0.45f, 1.02f, 0.35f), V(0.5f, 1.00f, 0.56f), V(0.5f, 0.75f, 0.58f) }, new[] { 0.035f, 0.035f, 0.045f, 0.04f }, 3, 0.02f, true);
				s.Make(b, Surface.Rock, 0.055f, 1700, 520, 90);
				b.Use(Swatch.BookRed);
				if (b.Middling)
				{
					b.Lathe(V(-0.05f, 0.965f, 0f), new[] { new Vector2(0.24f, 0f), new Vector2(0f, 0.004f) }, 14);
					b.Tube(new[] { V(0.18f, 0.985f, 0.05f), V(0.42f, 0.995f, 0.30f), V(0.50f, 0.965f, 0.525f), V(0.50f, 0.78f, 0.545f), V(0.51f, 0.40f, 0.50f), V(0.52f, 0.10f, 0.62f) }, 0.022f, 5);
				}
				b.Use(Swatch.Iron);
				b.Lathe(V(0.52f, 0f, 0.72f), new[] { new Vector2(0.10f, 0f), new Vector2(0.20f, 0.05f), new Vector2(0.24f, 0.13f), new Vector2(0.215f, 0.13f), new Vector2(0.17f, 0.07f) }, 14);
				b.Use(Swatch.BookRed);
				b.Lathe(V(0.52f, 0.085f, 0.72f), new[] { new Vector2(0.18f, 0f), new Vector2(0f, 0f) }, 12);
				b.Use(Surface.Metal);
				Gear.Sword(b, V(-0.75f, 1.055f, 0.20f), V(0.95f, 0f, 0.3f), V(0f, 1f, 0f), 0.32f, 0.8f);
				for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 2; i++) TombsParts.Candle(b, V(k * (0.98f - 0.07f * i), 1.02f, -0.34f + 0.12f * i), 0.12f + 0.08f * i, i == 0);
				TombsParts.Skull(b, V(0.92f, 1.10f, 0.10f), V(0f, -14f, 0f), 1.1f);
				b.SolidBetween(-1.05f, 0f, -0.5f, 1.05f, 1.03f, 0.5f);
			});
			list.Add(SacredPart.AltarSun, Facing.Any, "Sun Altar", b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.98f, 0f, -0.46f, 0.98f, 0.16f, 0.46f, 0.012f, 0.025f, 0, Faces.Bottom);
				b.Hexa(new[] { V(-0.62f, 0.16f, -0.32f), V(0.62f, 0.16f, -0.32f), V(-0.86f, 0.90f, -0.38f), V(0.86f, 0.90f, -0.38f), V(-0.62f, 0.16f, 0.28f), V(0.62f, 0.16f, 0.28f), V(-0.86f, 0.90f, 0.38f), V(0.86f, 0.90f, 0.38f) }, 0.02f, 0, Faces.Bottom);
				b.Worn(-0.98f, 0.89f, -0.46f, 0.98f, 1.02f, 0.46f, 0.01f, 0.03f, 0, Faces.None);
				b.Use(Surface.Gilded);
				Sun(b, V(0f, 1.98f, -0.24f), 0.86f);
				b.Round(V(0f, 1.0f, -0.24f), V(0f, 1.32f, -0.24f), 0.05f, 0.05f, 8);
				b.Lathe(V(0f, 1.02f, -0.24f), new[] { new Vector2(0.20f, 0f), new Vector2(0.18f, 0.05f), new Vector2(0.06f, 0.10f) }, 14);
				for (int k = -1; k <= 1; k += 2) TombsParts.Candle(b, V(k * 0.70f, 1.02f, 0.05f), 0.22f);
				b.SolidBetween(-0.96f, 0f, -0.44f, 0.96f, 1.02f, 0.44f);
			});
			list.Add(SacredPart.IncenseBowl, Facing.Any, "Incense Kettle", b =>
			{
				b.Use(Surface.Copper);
				b.Lathe(V(0f, 0.42f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.26f, 0.04f), new Vector2(0.44f, 0.20f), new Vector2(0.48f, 0.42f), new Vector2(0.43f, 0.56f), new Vector2(0.52f, 0.63f), new Vector2(0.52f, 0.68f), new Vector2(0.42f, 0.66f), new Vector2(0.38f, 0.56f) }, 20, 0f, 360f, 35f);
				for (int i = 0; i < 3; i++)
				{
					StructureMath.SinCos(i * 120f, out float s, out float c);
					b.Tube(new[] { V(s * 0.30f, 0.52f, c * 0.30f), V(s * 0.46f, 0.32f, c * 0.46f), V(s * 0.36f, 0.05f, c * 0.36f), V(s * 0.46f, 0f, c * 0.46f) }, 0.075f, 7, new[] { 1.1f, 1f, 0.7f, 0.9f });
				}
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.46f, 0.98f, -0.13f), V(k * 0.62f, 1.18f, -0.13f), V(k * 0.62f, 1.18f, 0.13f), V(k * 0.46f, 0.98f, 0.13f) }, 0.035f, 6);
				b.Use(Surface.Earth);
				b.Lathe(V(0f, 0.98f, 0f), new[] { new Vector2(0.40f, 0f), new Vector2(0f, 0.05f) }, 16);
				b.Use(Swatch.Red);
				StructureRandom random = b.Random;
				for (int i = 0; i < 9 && b.Middling; i++) b.Round(V(random.Between(-0.2f, 0.2f), 1.0f, random.Between(-0.2f, 0.2f)), V(random.Between(-0.24f, 0.24f), 1.34f, random.Between(-0.24f, 0.24f)), 0.008f, 0.006f, 4);
				b.Mark(MarkKind.Smoke, V(0f, 1.35f, 0f), 0.35f);
				b.SolidBetween(-0.45f, 0f, -0.45f, 0.45f, 1.08f, 0.45f);
			});
			list.Add(SacredPart.SunDisc, Facing.Any, "Sun Disc", b =>
			{
				// 2 m across, its middle at the pivot, flat on a wall behind it.
				b.Use(Surface.Gilded);
				Sun(b, V(0f, 0f, 0.05f), 1.0f);
			});
		}

		/// <summary>A disc of gold with a quiet face and two kinds of rays, looking to +z.</summary>
		internal static void Sun(PieceBuilder b, Vector3 at, float radius)
		{
			b.Push(at);
			b.Extrude(MonumentsParts.Star(16, radius, radius * 0.66f), -0.02f, 0.02f, 0.008f, 1);
			b.Push(Vector3.zero, V(0f, 0f, 11.25f));
			if (b.Middling) b.Extrude(MonumentsParts.Star(16, radius * 0.80f, radius * 0.60f), 0f, 0.035f, 0.008f, 1);
			b.Pop();
			b.Push(Vector3.zero, V(90f, 0f, 0f));
			b.Lathe(Vector3.zero, new[] { new Vector2(radius * 0.60f, -0.03f), new Vector2(radius * 0.62f, 0.04f), new Vector2(radius * 0.56f, 0.055f), new Vector2(radius * 0.54f, 0.035f), new Vector2(radius * 0.36f, 0.075f), new Vector2(0f, 0.095f) }, 24, 0f, 360f, 40f);
			b.Pop();
			if (b.Fine)
			{
				float s = radius;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Tube(new[] { V(k * s * 0.30f, s * 0.11f, 0.075f), V(k * s * 0.18f, s * 0.15f, 0.098f), V(k * s * 0.07f, s * 0.10f, 0.105f) }, s * 0.022f, 5);
					b.Ball(V(k * s * 0.18f, s * 0.055f, 0.082f), V(s * 0.065f, s * 0.032f, 0.022f), 7);
				}
				b.Tube(new[] { V(0f, s * 0.10f, 0.095f), V(0f, -s * 0.06f, 0.12f) }, s * 0.030f, 5);
				b.Tube(new[] { V(-s * 0.14f, -s * 0.18f, 0.082f), V(0f, -s * 0.215f, 0.092f), V(s * 0.14f, -s * 0.18f, 0.082f) }, s * 0.024f, 5);
			}
			b.Pop();
		}

		private static void AltarCloth(PieceBuilder b, float top, float half)
		{
			if (!b.Middling) return;
			b.Use(Surface.Cloth);
			// Over the slab and down before it.
			b.Cloth((u, v) => v < 0.45f ? V((u - 0.5f) * 0.72f, top + 0.004f, -half + (v / 0.45f) * (half * 2f + 0.012f)) : V((u - 0.5f) * 0.72f, top + 0.004f - (v - 0.45f) / 0.55f * 0.50f, half + 0.014f + 0.012f * (float)Math.Sin(u * 16f) * (v - 0.45f)), 8, 9);
			b.Use(Surface.Gilded);
			b.Push(V(0f, top - 0.26f, half + 0.02f));
			if (b.Fine) b.Extrude(MonumentsParts.Star(8, 0.11f, 0.05f), 0f, 0.012f, 0f, -1, false);
			b.Pop();
		}

		// ── Stones older than any temple ──

		private static void OldStones(List<BuiltinPiece> list)
		{
			void Standing(string name, int seed, float tall, float wide, float thick, float lean, bool pointed)
			{
				list.Add(SacredPart.Menhir, Facing.Any, name, b =>
				{
					var s = new Sculptor { Blend = 0.10f, Floor = -0.35f, Wear = 0.055f, WearScale = 1.9f, Seed = seed };
					s.Block(V(0f, tall * 0.36f, 0f), V(wide, tall * 0.55f, thick), 0.12f, V(lean * 0.4f, 0f, lean));
					s.Block(V(-lean * 0.012f * tall, tall * 0.74f, 0f), V(wide * (pointed ? 0.62f : 0.88f), tall * 0.26f, thick * 0.86f), 0.10f, V(lean * 0.4f, 4f, lean + (pointed ? 7f : 3f)));
					// A flake has come off one shoulder.
					s.Block(V(wide * 1.1f, tall * 0.98f, 0.05f), V(wide * 0.55f, tall * 0.18f, 1f), 0.02f, V(0f, 0f, 32f), 0.03f, true);
					s.Make(b, Surface.Rock, 0.085f, 900, 320, 70);
					b.SolidBetween(-wide, 0f, -thick, wide, tall * 0.95f, thick);
				}).Ruin = b =>
				{
					var s = new Sculptor { Blend = 0.08f, Floor = -0.2f, Wear = 0.055f, WearScale = 1.9f, Seed = seed + 3 };
					s.Block(V(0f, tall * 0.15f, 0f), V(wide, tall * 0.26f, thick), 0.10f, V(0f, 0f, lean));
					s.Block(V(0.2f, tall * 0.42f, 0f), V(wide * 2f, tall * 0.16f, 1f), 0.02f, V(0f, 0f, 24f), 0.03f, true);
					s.Make(b, Surface.Rock, 0.085f, 500, 200, 50);
					b.SolidBetween(-wide, 0f, -thick, wide, tall * 0.4f, thick);
				};
			}
			Standing("Standing Stone Broad", 141, 2.8f, 0.62f, 0.32f, 3f, false);
			Standing("Standing Stone Pointed", 142, 3.2f, 0.50f, 0.34f, -4f, true);
			Standing("Standing Stone Stout", 143, 2.3f, 0.68f, 0.42f, 2f, false);
			list.Add(SacredPart.Trilithon, Facing.Any, "Trilithon", b =>
			{
				var s = new Sculptor { Blend = 0.03f, Floor = -0.35f, Wear = 0.06f, WearScale = 1.6f, Seed = 145 };
				for (int k = -1; k <= 1; k += 2) s.Block(V(k * 1.35f, 1.75f, 0f), V(0.56f, 2.1f, 0.42f), 0.12f, V(0f, k * 3f, -k * 1.2f));
				s.Block(V(0f, 4.15f, 0f), V(2.15f, 0.42f, 0.52f), 0.12f, V(0f, 0f, -0.8f));
				s.Make(b, Surface.Rock, 0.13f, 1500, 520, 110);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 1.35f - 0.58f, 0f, -0.45f, k * 1.35f + 0.58f, 3.75f, 0.45f);
				b.SolidBetween(-2.1f, 3.75f, -0.5f, 2.1f, 4.55f, 0.5f);
			});
			list.Add(SacredPart.Dolmen, Facing.Any, "Dolmen", b =>
			{
				var s = new Sculptor { Blend = 0.03f, Floor = -0.35f, Wear = 0.07f, WearScale = 1.5f, Seed = 146 };
				s.Block(V(-1.05f, 0.85f, 0.75f), V(0.26f, 1.25f, 0.55f), 0.10f, V(0f, 12f, -4f));
				s.Block(V(1.05f, 0.85f, 0.70f), V(0.28f, 1.25f, 0.50f), 0.10f, V(0f, -9f, 4f));
				s.Block(V(-1.10f, 0.85f, -0.75f), V(0.24f, 1.25f, 0.60f), 0.10f, V(0f, -6f, -3f));
				s.Block(V(1.12f, 0.85f, -0.80f), V(0.25f, 1.25f, 0.58f), 0.10f, V(0f, 8f, 3f));
				s.Block(V(0f, 0.85f, -1.45f), V(0.75f, 1.22f, 0.24f), 0.10f, V(4f, 0f, 0f));
				s.Block(V(0.05f, 2.35f, -0.15f), V(1.85f, 0.36f, 1.95f), 0.20f, V(-3f, 6f, 2f));
				s.Make(b, Surface.Rock, 0.13f, 2000, 700, 150);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 1.10f - 0.30f, 0f, -1.45f, k * 1.10f + 0.30f, 2.05f, 1.35f);
				b.SolidBetween(-0.85f, 0f, -1.75f, 0.85f, 2.05f, -1.20f);
				b.SolidBetween(-1.8f, 2.02f, -2.0f, 1.8f, 2.7f, 1.7f);
			});
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(SacredPart.RuneStone, Facing.Any, new[] { "Rune Stone Ribbon", "Rune Stone Columns", "Rune Stone Ring" }[i], b => Runed(b, kind));
			}
			list.Add(SacredPart.GroveStone, Facing.Any, "Grove Stone", b =>
			{
				// Low, flat on top, half taken by moss: a seat or a small altar in a grove.
				var s = new Sculptor { Blend = 0.10f, Floor = -0.2f, Wear = 0.05f, WearScale = 2.2f, Seed = 149 };
				s.Block(V(0f, 0.18f, 0f), V(0.52f, 0.30f, 0.38f), 0.10f, V(2f, 8f, -2f));
				s.Make(b, Surface.Rock, 0.085f, 320, 120, 30);
				b.Use(Surface.Moss);
				b.Push(V(0.05f, 0.43f, 0f));
				if (b.Middling) b.Drift(-0.40f, -0.26f, 0.36f, 0.28f, 0f, 0.09f, b.Fine ? 5 : 3);
				b.Pop();
				b.SolidBetween(-0.5f, 0f, -0.36f, 0.5f, 0.46f, 0.36f);
			});
		}

		private static void Runed(PieceBuilder b, int kind)
		{
			var s = new Sculptor { Blend = 0.10f, Floor = -0.3f, Wear = 0.03f, WearScale = 2f, Seed = 150 + kind };
			float tall = kind == 1 ? 2.3f : 1.9f, wide = kind == 2 ? 0.72f : 0.52f;
			s.Block(V(0f, tall * 0.36f, -0.06f), V(wide, tall * 0.56f, 0.20f), 0.07f, V(-3f, 0f, kind == 0 ? 3f : -2f));
			s.Block(V(0.03f, tall * 0.80f, -0.07f), V(wide * 0.78f, tall * 0.22f, 0.17f), 0.07f, V(-3f, 0f, 8f));
			// The face the runes are cut into is dressed flat.
			s.Block(V(0f, tall * 0.5f, 0.62f), V(2f, tall, 0.54f), 0.01f, V(-3f, 0f, 0f), 0.02f, true);
			s.Make(b, Surface.Rock, 0.07f, 900, 320, 70);
			b.Use(Surface.Glow);
			b.Push(V(0f, 0f, 0.105f), V(-3f, 0f, 0f));
			if (b.Middling)
			{
				if (kind == 1)
				{
					MonumentsParts.Runes(b, -0.20f, 0.40f, 1.95f, 0.25f, 3);
					MonumentsParts.Runes(b, 0.18f, 0.40f, 1.85f, 0.25f, 8);
				}
				else
				{
					// A band with runes in it, or a ring round a sun.
					bool ring = kind == 2;
					int count = b.Fine ? 18 : 9;
					var inner = new List<Vector3>();
					var outer = new List<Vector3>();
					for (int i = 0; i <= count; i++)
					{
						float t = i / (float)count;
						Vector3 mid, out_;
						if (ring)
						{
							StructureMath.SinCos(t * 360f, out float si, out float co);
							mid = V(si * 0.42f, 0.98f + co * 0.42f, 0f);
							out_ = V(si, co, 0f);
						}
						else
						{
							float a = -210f + 420f * t;
							StructureMath.SinCos(a, out float si, out float co);
							mid = V(si * 0.33f, 0.95f + co * 0.52f * (1f - 0.2f * Math.Abs(t - 0.5f)), 0f);
							out_ = V(si, co, 0f);
						}
						inner.Add(mid - out_ * 0.075f);
						outer.Add(mid + out_ * 0.075f);
					}
					for (int i = 0; i < count; i++)
					{
						MonumentsParts.Stroke(b, inner[i], inner[i + 1], 0.022f, 0.012f);
						MonumentsParts.Stroke(b, outer[i], outer[i + 1], 0.022f, 0.012f);
						if (!b.Fine) continue;
						Vector3 a = (inner[i] + inner[i + 1]) * 0.5f, c = (outer[i] + outer[i + 1]) * 0.5f, side = StructureMath.Unit(inner[i + 1] - inner[i]) * 0.03f;
						MonumentsParts.Stroke(b, a, c, 0.014f, 0.012f);
						if (i % 3 != 0) MonumentsParts.Stroke(b, (a + c) * 0.5f, (i % 2 == 0 ? c : a) + side, 0.013f, 0.012f);
						if (i % 4 == 1) MonumentsParts.Stroke(b, a, (a + c) * 0.5f - side, 0.013f, 0.012f);
					}
					if (ring) Sign(b, V(0f, 0.98f, 0f), 0, 0.24f, 0.02f);
					else MonumentsParts.Runes(b, 0f, 0.62f, 1.22f, 0.17f, 5, false, 0.02f);
				}
			}
			b.Pop();
			b.Mark(MarkKind.Magic, V(0f, tall * 0.55f, 0.4f), 0.9f);
			b.SolidBetween(-wide, 0f, -0.35f, wide, tall * 0.95f, 0.1f);
		}
	}
}
