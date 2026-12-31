using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>One building of the scene: what it is made of and where it stands.</summary>
	internal sealed class VillageBuilding
	{
		public string Name;

		/// <summary>The file its layout is kept in: buildings of one file are alike.</summary>
		public string File;

		public StructureType Type;
		public StructureSpec Spec = new StructureSpec();
		public StructureStyleData Style;
		public Vector3 At;
		public float Yaw;

		/// <summary>Only to be looked at: nobody comes near enough to walk against it.</summary>
		public bool Hollow;
	}

	/// <summary>A box nobody sees: a roof to stand on, or the end of the way over a wall that could be jumped.</summary>
	internal struct VillageBox
	{
		public string Name;
		public Vector3 Centre, Size;

		/// <summary>Turns about y, then about the box's own x and z, degrees.</summary>
		public float Yaw, Tilt, Roll;

		/// <summary>Stops only bodies; the view, spells and weather pass.</summary>
		public bool Guard;
	}

	/// <summary>Everything that is built at Harrow's End, put together from the structure kit.</summary>
	internal static partial class HarrowsEndVillage
	{
		/// <summary>How far the boards on a ridge lie over the ground of their house, how wide they are, and how much thicker the thatch is than the roof's line.</summary>
		public const float DeckHigh = 6.7f, DeckWide = 1.9f;

		/// <summary>Half the depth of the houses under the way, and how steep their roofs are.</summary>
		private const float HouseHalf = 3f, Thatch = 0.9f, Plinth = 0.4f;

		/// <summary>How far the bodies' fence reaches up over the ground.</summary>
		private const float GuardHigh = 5f;

		public static readonly List<VillageBuilding> Buildings = new List<VillageBuilding>();
		public static readonly List<VillageBox> Boxes = new List<VillageBox>();
		public static readonly List<HarrowsEndLand.Pad> Pads = new List<HarrowsEndLand.Pad>();

		/// <summary>The boards on the ridges from west to east: where each begins and ends along the way.</summary>
		public static readonly Vector2[] Decks =
		{
			new Vector2(-121f, -103f), new Vector2(-100.5f, -89.5f), new Vector2(-87f, -78f), new Vector2(-75.5f, -64.5f),
			new Vector2(-60f, -49f), new Vector2(-44.5f, -35.5f),
		};

		/// <summary>The cart shed's roof and the hay cart that lead down from the last house.</summary>
		public const float ShedFrom = -33.2f, ShedTo = -29.2f, ShedHigh = 4f, CartAt = -26.3f, CartHigh = 1.6f;

		/// <summary>The militia's chapel, its yard, the fold, the ring of wagons and the pier.</summary>
		public const float ChapelFrom = -18f, ChapelTo = -4f, YardTo = 13f, YardHalf = 9.4f, FoldFrom = 19f, FoldTo = 45f, FoldHalf = 9f, RingAt = 60f, RingWide = 9f, PierFrom = 86f, PierTo = 100f, PierHigh = 1.3f;

		public static float Ground(float x, float z) => HarrowsEndLand.Height(x, z, Pads);

		static HarrowsEndVillage()
		{
			LevelSpots();
			Roofs();
			Lanes();
			Chapel();
			Yard();
			Fold();
			Ring();
			Pier();
			Around();
		}

		// ── Styles ──

		private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

		/// <summary>The village's own look: timber frames and stone under thatch.</summary>
		private static StructureStyleData Look(Color paint, Color plaster, Facing ground = Facing.Timber, float soot = 0f, Color? cloth = null, Color? trim = null)
		{
			StructureStyleData from = StructureStyles.Find("temperate");
			StructurePalette palette = from.Palette.Clone();
			palette.Paint = paint;
			palette.Plaster = plaster;
			palette.Roof = Rgb(1f, 0.93f, 0.78f);
			palette.Timber = Rgb(0.74f, 0.66f, 0.58f);
			palette.Cloth = cloth ?? Rgb(0.60f, 0.21f, 0.15f);
			palette.ClothTrim = trim ?? Rgb(0.88f, 0.78f, 0.55f);
			return new StructureStyleData
			{
				Id = from.Id, Name = from.Name, Lands = from.Lands, Walls = from.Walls, Ground = ground, Upper = Facing.Timber, Roof = Facing.Thatch,
				RoofForm = RoofForm.Gable, Pitch = Thatch, Palette = palette, Moss = 0.12f, Soot = soot,
			};
		}

		private static readonly StructureStyleData Green = Look(Rgb(0.33f, 0.47f, 0.34f), Rgb(1f, 0.95f, 0.84f));
		private static readonly StructureStyleData Blue = Look(Rgb(0.30f, 0.42f, 0.50f), Rgb(1f, 0.90f, 0.74f), Facing.Stone);
		private static readonly StructureStyleData Red = Look(Rgb(0.52f, 0.25f, 0.18f), Rgb(0.98f, 0.92f, 0.82f));
		private static readonly StructureStyleData Burnt = Look(Rgb(0.20f, 0.16f, 0.14f), Rgb(0.62f, 0.55f, 0.48f), Facing.Timber, 0.7f);

		private static VillageBuilding Put(string name, Action<StructureBuild> build, StructureStyleData style, Vector3 at, float yaw = 0f, string file = null, int seed = 1, bool hollow = false)
		{
			var building = new VillageBuilding
			{
				Name = name, File = file ?? name, Style = style, At = at, Yaw = yaw, Hollow = hollow,
				Type = new StructureType("harrow." + (file ?? name).ToLowerInvariant().Replace(' ', '-'), file ?? name, "", build).Size(60f, 60f, 40f),
				Spec = new StructureSpec { Seed = seed, Type = "" },
			};
			Buildings.Add(building);
			return building;
		}

		/// <summary>Stands on the ground there.</summary>
		private static Vector3 On(float x, float z, float up = 0f) => new Vector3(x, Ground(x, z) + up, z);

		private static void Guard(string name, float x0, float z0, float x1, float z1, float high = GuardHigh)
		{
			float dx = x1 - x0, dz = z1 - z0, length = (float)Math.Sqrt(dx * dx + dz * dz), low = Math.Min(Ground(x0, z0), Ground(x1, z1)) - 1f;
			// The pier runs level while the bank falls away under it.
			float top = Math.Max(Math.Max(Ground(x0, z0), Ground(x1, z1)), Math.Max(x0, x1) > PierFrom ? PierHigh : float.MinValue) + high;
			Boxes.Add(new VillageBox
			{
				Name = name, Guard = true, Centre = new Vector3((x0 + x1) * 0.5f, (low + top) * 0.5f, (z0 + z1) * 0.5f),
				Size = new Vector3(length + 0.3f, top - low, 0.3f), Yaw = (float)(-Math.Atan2(dz, dx) * 180.0 / Math.PI),
			});
		}

		// ── Houses ──

		/// <summary>A one-storey house under thatch, its ridge along x. Shut up: what is inside is nobody's business.</summary>
		/// <param name="cells">Its length, in cells of 2 m.</param>
		private static void House(StructureBuild b, int cells, bool boards, bool chimney)
		{
			using (b.At(0f, Plinth, 0f))
			{
				string Side(bool door)
				{
					var line = new char[cells];
					for (int i = 0; i < cells; i++) line[i] = i % 2 == 1 || b.Chance(0.3f) ? 'o' : '#';
					if (door) line[b.Random.Range(cells)] = 'D';
					return new string(line);
				}
				b.Room(Vector3.zero, cells, 3, Side(true), "#o#", Side(b.Chance(0.6f)), "#o#", Facing.Any, true, false);
				b.Storey = 1;
				b.Roof(new Vector3(0f, StructureMeasures.Storey, 0f), cells, 3, RoofForm.Gable, Thatch, Facing.Thatch, true, Facing.Timber);
				if (chimney)
				{
					float x = cells - 1.6f, eaves = StructureMeasures.Storey + 0.9f;
					for (int i = 0; i < 3; i++) b.Add(PieceRole.ChimneyShaft, x, eaves + i, 1.5f, 180f, Facing.Stone);
					b.Add(PieceRole.ChimneyTop, x, eaves + 3f, 1.5f, 180f, Facing.Stone);
				}
				b.Storey = 0;
				Steps(b);
			}
			if (!boards) return;
			b.Storey = 1;
			Boards(b, cells * 2f + 1f);
			b.Storey = 0;
		}

		/// <summary>A step in front of every door, which are shut for good: nothing behind them is furnished.</summary>
		private static void Steps(StructureBuild b)
		{
			for (int i = b.Built.Moving.Count - 1; i >= 0; i--)
			{
				MovingPiece moving = b.Built.Moving[i];
				if (moving.Kind != MotionKind.Door) continue;
				b.Built.Moving.RemoveAt(i);
				b.Built.Pieces.Add(moving.Piece);
				Vector3 middle = moving.Piece.Position + StructureMath.Turn(new Vector3(StructureMeasures.DoorWidth * 0.5f, 0f, 0.62f), moving.Piece.Yaw);
				b.Built.Pieces.Add(new StructurePiece(PieceRole.StoneStep, Facing.Any, new Vector3(middle.x, 0f, middle.z), moving.Piece.Yaw, 0) { Scale = new Vector3(0.8f, 1f, 1f), Variant = -1 });
			}
		}

		/// <summary>The boards the thatchers walk on, laid along the ridge and a little out over both ends.</summary>
		private static void Boards(StructureBuild b, float length)
		{
			int count = Math.Max(1, (int)Math.Round(length / 2f));
			float each = length / count;
			for (int i = 0; i < count; i++) b.Add(PieceRole.Deck, new Vector3(-length * 0.5f + each * (i + 0.5f), DeckHigh, 0f), 0f, Facing.Any, new Vector3(each / 2f, 0.55f, DeckWide / 2f));
		}

		/// <summary>The solid slopes of a roof whose ridge runs along x: the kit's roofs are only drawn.</summary>
		/// <param name="eaves">The height of the wall tops.</param>
		private static void Slopes(string name, float x, float eaves, float length, float half, float pitch)
		{
			double a = Math.Atan(pitch);
			float slope = half / (float)Math.Cos(a) + 0.6f, run = slope * 0.5f - 0.6f;
			for (int side = -1; side <= 1; side += 2)
			{
				var middle = new Vector3(x, eaves + run * (float)Math.Sin(a), side * (half - run * (float)Math.Cos(a)));
				var outward = new Vector3(0f, (float)Math.Cos(a), side * (float)Math.Sin(a));
				// The top lies a little under what is drawn: feet sink into thatch.
				Boxes.Add(new VillageBox { Name = name, Centre = middle - outward * 0.1f, Size = new Vector3(length, 0.3f, slope), Tilt = side * (float)(a * 180.0 / Math.PI) });
			}
		}

		private static void LevelSpots()
		{
			foreach ((float x, float z, float hx, float hz) in new[]
			{
				(-112f, 14.2f, 7f, 4f), (-96f, 14.4f, 6f, 4f), (-79f, 14f, 5f, 4f), (-64f, 14.6f, 6f, 4f), (-46f, 14.2f, 5f, 4f), (-30f, 15.5f, 5f, 4f),
				(-110f, -14.2f, 6f, 4f), (-93f, -14.4f, 5f, 4f), (-76f, -14f, 6f, 4f), (-59f, -14.4f, 6f, 4f), (-43f, -14.2f, 5f, 4f), (-27f, -15.5f, 5f, 4f),
				(-148f, -26f, 7f, 7f), (-131f, 24f, 9f, 7f), (24f, 27f, 9f, 7f), (66f, -27f, 6f, 6f), (-2f, -25f, 6f, 5f), (70f, 24f, 6f, 5f),
			})
			{
				Pads.Add(new HarrowsEndLand.Pad { X = x, Z = z, HalfX = hx, HalfZ = hz, Y = HarrowsEndLand.Natural(x, z) + (x < -140f ? 2.5f : 0f) });
			}
		}

		// ── Over the roofs ──

		private static void Roofs()
		{
			StructureStyleData[] styles = { Green, Blue, Red, Green, Blue, Red };
			for (int i = 0; i < Decks.Length; i++)
			{
				int cells = i == 0 ? 8 : (int)Math.Round((Decks[i].y - Decks[i].x - 1f) / 2f);
				float x = i == 0 ? -111.5f : (Decks[i].x + Decks[i].y) * 0.5f;
				int number = i;
				Vector3 at = On(x, 0f);
				Put("Roof House " + (i + 1), b => House(b, cells, number != 0, number == 1 || number == 3), styles[i], at, 0f, null, 11 + i * 7);
				Slopes("Thatch " + (i + 1), x, at.y + Plinth + StructureMeasures.Storey, cells * 2f + 1f, HouseHalf, Thatch);
			}
			// The first boards run on to the wall of the tall house, under the attic window.
			Vector3 first = On(-112f, 0f);
			Put("First Boards", b => Boards(b, 18f), Green, first);

			Vector3 tall = On(-124.2f, 0f);
			Put("Tall House", b =>
			{
				b.Room(new Vector3(0f, Plinth, 0f), 3, 4, "oDo", "#oo#", "ooo", "#oo#", Facing.Stone, true, false);
				b.Storey = 1;
				b.Room(new Vector3(0f, Plinth + StructureMeasures.Storey, 0f), 3, 4, "ooo", "o##o", "ooo", "#oo#", Facing.Timber, false, false);
				b.Storey = 2;
				b.Room(new Vector3(0f, Plinth + 2f * StructureMeasures.Storey, 0f), 3, 4, "#o#", "#TT#", "#o#", "#oo#", Facing.Timber, false, false);
				b.Roof(new Vector3(0f, Plinth + 3f * StructureMeasures.Storey, 0f), 3, 4, RoofForm.Gable, 1f, Facing.Thatch, false, Facing.Timber);
				b.Storey = 0;
				Steps(b);
				b.Add(PieceRole.WallLantern, 3.12f, DeckHigh + 1.9f, 2.3f, 90f);
				b.Add(PieceRole.WallLantern, 3.12f, DeckHigh + 1.9f, -2.3f, 90f);
			}, Blue, tall, 0f, null, 5);

			// Down again: the cart shed at the last house's end, and the hay cart under it.
			float y = Ground(-31f, 0f);
			Put("Cart Shed", b =>
			{
				float middle = (ShedFrom + ShedTo) * 0.5f;
				b.Storey = 1;
				for (int i = 0; i < 2; i++) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Deck, new Vector3(ShedFrom + 1f + i * 2f - middle, ShedHigh, k), 0f, Facing.Any, new Vector3(1f, 0.4f, 1f));
				b.Add(PieceRole.HayBale, 1.1f, ShedHigh, 1.05f, 0f);
				b.Add(PieceRole.HayBale, -0.6f, ShedHigh, -1.95f, 0f);
				b.Storey = 0;
				foreach (float px in new[] { -1.8f, 0f, 1.8f }) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.DeckPost, new Vector3(px, 0f, k * 1.8f), k > 0 ? 180f : 0f, Facing.Any, new Vector3(1.2f, (ShedHigh - 0.3f) / 2.62f, 1.2f));
				b.Add(MarketPart.HandCart, -0.2f, 0f, 0.5f, 30f);
				b.Add(PieceRole.Barrel, -1.2f, 0f, -1.5f);
				b.Add(PieceRole.Crate, 0.1f, 0f, -1.6f, 12f);
			}, Green, new Vector3((ShedFrom + ShedTo) * 0.5f, y, 0f));
			Put("Hay Cart", b =>
			{
				b.Add(MarketPart.Wagon, 0f, 0f, 0f, 90f, Facing.Any);
				b.Add(FarmPart.HayMow, 2.05f, 0f, 0f, 90f, Facing.Any, new Vector3(1.2f, 0.72f, 0.95f));
				b.Add(FarmPart.FallenSheaf, 2.2f, 0f, 2.1f, 40f);
			}, Red, On(CartAt, 0f));
		}
	}
}
