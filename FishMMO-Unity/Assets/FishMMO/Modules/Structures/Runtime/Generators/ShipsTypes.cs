using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Boats and ships, afloat, beached and wrecked. A ship lies along x with its bow to +x; whoever comes aboard does so from
	/// the street, over the +z side. Afloat, y = 0 is the water; on land it is the ground.
	/// </summary>
	internal static partial class ShipsTypes
	{
		private const int Floating = 0, Beached = 1, Wrecked = 2, SailSet = 0, SailFurled = 1, NoSail = 2;

		private static readonly string[] States = { "Afloat", "Beached", "Wrecked" }, Waters = { "Afloat", "Wrecked" }, Sails = { "Set", "Furled", "None" };

		private const string StateTip = "Afloat on the water, drawn up on land, or a wreck with bare ribs.", SailTip = "Set and full of wind, rolled up under the yard, or none. Left to the seed they are set or rolled up.";

		internal static void Add(List<StructureType> list)
		{
			AddBoats(list);
			AddNorthern(list);
			AddGreat(list);
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);

		private static PieceRole Wreck(ShipsPart hull) => (PieceRole)((int)hull + BuiltinPiece.Broken);

		/// <summary>
		/// Puts a hull down as its state says and tells how high its waterline lies. A wreck is nothing but its hull, so the
		/// caller may stop there.
		/// </summary>
		private static float Lay(StructureBuild b, ShipsPart hull, ShipLines lines, int state, float blocks = 0f, int count = 5)
		{
			if (state == Floating)
			{
				b.Water(0f);
				b.Afloat();
				b.Add(hull, 0f, 0f, 0f);
				return 0f;
			}
			if (state == Wrecked)
			{
				// The sand reaches a little up its bilges.
				b.Add(Wreck(hull), 0f, lines.Draft - lines.Depth * 0.12f, 0f);
				b.Goal("the wreck", V(0f, 0f, lines.Beam * 0.5f + 1.4f), 0.9f);
				return 0f;
			}
			float up = lines.Draft + blocks;
			b.Add(hull, 0f, up, 0f);
			if (blocks <= 0f) return up;
			float reach = lines.Length * 0.5f - Math.Max(lines.BowRake, lines.SternRake) - 0.6f;
			for (int i = 0; i < count; i++)
			{
				float x = -reach + 2f * reach * i / (count - 1f);
				b.Add(ShipsPart.KeelBlock, x, 0f, 0f, b.Random.Between(-4f, 4f), scale: V(1f, (lines.Keel(lines.Station(x, 0f)) + up - 0.1f) / 0.3f, 1f));
			}
			// Shores under the turn of the bilge keep it upright.
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < 3; i++)
				{
					float x = (i - 1) * reach * 0.72f, y = Math.Min(-lines.Draft + lines.Depth * 0.62f, lines.Sheer(0f) - 0.25f), z = lines.HalfAt(x, y);
					b.Add(ShipsPart.Shore, x, 0f, side * (z - 0.02f), side > 0 ? 0f : 180f, scale: V(1f, (y + up) / 1.05f, Math.Max(0.8f, (y + up) * 0.75f)));
				}
			}
			return up;
		}

		/// <summary>A pole from a foot to a height.</summary>
		private static void Mast(StructureBuild b, float x, float foot, float top, float stout = 0f)
		{
			float thick = stout > 0f ? stout : 0.62f + (top - foot) * 0.034f;
			b.Add(ShipsPart.Mast, x, foot, 0f, scale: V(thick, (top - foot) / 10.1f, thick));
		}

		/// <summary>
		/// What the sails do. Left to the seed a ship always shows them, set or rolled up, and every kind of ship draws for itself:
		/// bare masts have to be asked for.
		/// </summary>
		private static int SailOf(StructureBuild b)
		{
			if (!b.Type.Setting("Sail").Seeded || b.Spec.TryGet("Sail", out float asked) && asked >= 0f) return b.Whole("Sail");
			uint salt = 0u;
			foreach (char letter in b.Type.Id) salt = salt * 31u + letter;
			return new StructureRandom(b.Spec.Seed, salt).Chance(0.6f) ? SailSet : SailFurled;
		}

		/// <summary>A yard before the mast and the square sail under it, with the ropes that turn it.</summary>
		private static void Square(StructureBuild b, float x, float y, float wide, float drop, int sail, bool striped, float brace, Vector3? sheet = null, float top = 0f)
		{
			float yaw = 90f + brace, before = 0.27f;
			Vector3 at = V(x + before, y), along = StructureMath.Turn(V(1f, 0f), yaw), ahead = StructureMath.Turn(V(0f, 0f, 1f), yaw);
			if (sail == NoSail) return;
			b.Add(ShipsPart.Yard, at, yaw, scale: V(wide / 6f, 1f, 1f));
			Vector3 under = at + ahead * 0.06f + V(0f, -0.05f);
			if (sail == SailSet) b.Swaying(striped ? ShipsPart.StripedSail : ShipsPart.SquareSail, under, yaw, 1.6f, V(0f, 1f, 0f), 0.14f, scale: V(wide / 6.25f, drop / 5f, wide / 6.25f));
			else b.Add(ShipsPart.FurledSail, under, yaw, scale: V(wide / 6.25f, 1.15f, 1.15f));
			// Lifts hold the arms level from the mast, as high as this mast lets them.
			float lift = top > 0f ? Math.Min(1.5f, top - y - 0.08f) : 1.5f;
			for (int side = -1; side <= 1; side += 2) Stay(b, at + along * (side * wide * 0.47f), V(x, y + lift));
			if (sheet == null) return;
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 belay = V(sheet.Value.x, sheet.Value.y, side * sheet.Value.z);
				Stay(b, belay, at + along * (-side * wide * 0.5f));
				if (sail == SailSet) Stay(b, belay + V(0.35f, 0f), under + along * (-side * wide * 0.48f) - V(0f, drop));
			}
		}

		/// <summary>One taut rope between two points.</summary>
		private static void Stay(StructureBuild b, Vector3 a, Vector3 c)
		{
			if (a.y > c.y) (a, c) = (c, a);
			Vector3 d = c - a;
			float level = (float)Math.Sqrt(d.x * d.x + d.z * d.z);
			b.Add(ShipsPart.Stay, a, StructureMath.YawAlong(d), scale: V(Math.Max(0.01f, level / 8f), Math.Max(0.01f, d.y / 8f), 1f));
		}

		/// <summary>Shrouds on both sides from the rails to the mast.</summary>
		private static void Shrouds(StructureBuild b, float x, float rail, float top, float half, float wide = 1f)
		{
			for (int side = 0; side < 2; side++) b.Add(ShipsPart.Shrouds, x - 0.25f, rail, 0f, side * 180f, scale: V(wide, (top - rail) / 8f, half / 1.95f));
		}

		/// <summary>A sail along the ship on its mast; it leans to the lee side.</summary>
		private static void Along(StructureBuild b, ShipsPart set, ShipsPart furled, float x, float y, float size, int sail, float yaw)
		{
			if (sail == NoSail) return;
			if (sail == SailSet) b.Swaying(set, V(x, y), yaw, 1.8f, V(0f, 1f, 0f), 0.16f, scale: V(size, size, size));
			else b.Add(furled, x, y, 0f, 0f, scale: V(size, size, size));
		}

		private static void Streamer(StructureBuild b, float x, float y, float yaw = 0f, float size = 1f) => b.Swaying(ShipsPart.Pennant, V(x, y), yaw, 9f, V(0f, 1f, 0f), 0.45f, scale: V(size, size, size));

		/// <summary>Ship stairs up to the edge of a deck, which their last tread laps over; yaw 0 climbs towards −z.</summary>
		internal static void StairTo(StructureBuild b, Vector3 top, float yaw, float rise)
		{
			int count = Math.Max(1, (int)Math.Ceiling(rise / 1.16f));
			float each = rise / count;
			using (b.At(top, yaw))
			{
				for (int k = 0; k < count; k++) b.Add(ShipsPart.ShipStair, 0f, k * each - rise, (1.1f * (count - 1 - k) + 1.12f) * each - 0.05f, scale: V(1f, each, each));
			}
		}

		/// <summary>A plank from the ground up to the rail on the +z side, and a stair from the rail down to the deck.</summary>
		private static void Board(StructureBuild b, float x, float side, float rail, float deck, float ground, bool quay = false)
		{
			float rise = rail - ground, stretch = Math.Max(0.8f, rise / 1.75f);
			b.Add(ShipsPart.Gangplank, x, ground, side + 3f * stretch, scale: V(1f, rise, stretch));
			if (rail - deck > 0.24f) StairTo(b, V(x, rail, side - 0.3f * stretch + 0.05f), 180f, rail - deck);
			// A quay is somebody else's: there the way aboard begins on the plank itself.
			b.Street(quay ? V(x, ground + rise * 0.1f, side + 2.7f * stretch) : V(x, ground, side + 3f * stretch + 0.5f));
		}

		/// <summary>Cargo along one side of a hold, as near the planks as they let it.</summary>
		private static void Stow(StructureBuild b, ShipLines l, float x, float y, int side, int count)
		{
			for (int i = 0; i < count; i++)
			{
				float at = x + i * 0.95f, half = Math.Min(l.HalfAt(at - 0.45f, y + 0.05f), l.HalfAt(at + 0.45f, y + 0.05f)) - 0.62f;
				if (half > 0.95f) Cargo(b, at, y, side * half, 1);
			}
		}

		/// <summary>Things carried as cargo, side by side along x.</summary>
		private static void Cargo(StructureBuild b, float x, float y, float z, int count, float step = 0.8f)
		{
			for (int i = 0; i < count; i++)
			{
				float at = x + i * step;
				switch (b.Random.Range(5))
				{
					case 0: b.Add(PieceRole.Crate, at, y, z, b.Random.Between(-12f, 12f)); break;
					case 1: b.Add(PieceRole.Sacks, at, y, z, b.Random.Between(-20f, 20f)); break;
					case 2: b.Add(PieceRole.Chest, at, y, z, z > 0f ? 180f : 0f); break;
					default: b.Add(PieceRole.Barrel, at, y, z, b.Random.Between(0f, 360f)); break;
				}
			}
		}
	}
}
