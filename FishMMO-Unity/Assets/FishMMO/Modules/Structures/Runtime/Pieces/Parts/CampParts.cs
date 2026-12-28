using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Camp family, 920 to 959. Numbers are stored in designs: append, never renumber.</summary>
	public enum CampPart
	{
		// ── Tents. All open towards +z. ──
		/// <summary>A sleeper's tent, 1.3 m high. Bone: of skins.</summary>
		TentSmall = 920,
		/// <summary>A ridge tent one can stand in, 3.2 m wide, 4 m deep.</summary>
		TentRidge = 921,
		/// <summary>A round tent on one pole, 2.9 m out, 4.2 m high.</summary>
		TentBell = 922,
		/// <summary>A round pavilion, 3.3 m out, with a scalloped edge under its roof. Striped or plain.</summary>
		Pavilion = 923,
		/// <summary>A round house of felt on a lattice, 3.1 m out, a crown open to the sky.</summary>
		Yurt = 924,
		/// <summary>A cone of painted hides on long poles, 2.3 m out.</summary>
		Tipi = 925,
		/// <summary>A low wide tent of black goat hair, 6.4 m along x, open at the front.</summary>
		BlackTent = 926,
		/// <summary>A war leader's tent: hides on bent tusks and poles, 3 m out.</summary>
		WarTent = 927,
		/// <summary>A slanting roof against wind, 2.4 m along x, open to +z. Boughs by itself; Bone: hides, Cloth: canvas, Thatch.</summary>
		LeanTo = 928,
		/// <summary>A vault of bark on bent saplings, 3.4 m deep.</summary>
		BarkShelter = 929,
		/// <summary>A cone of poles packed with turf, 1.9 m out.</summary>
		PoleHut = 930,
		/// <summary>A dome of cut snow with its crawling way, 2.2 m out.</summary>
		Igloo = 931,

		// ── Fires ──
		/// <summary>A ring of stones with a fire in it.</summary>
		FireRing = 932,
		/// <summary>Flat stones set on edge round a hearth, a kettle beside the flames.</summary>
		HearthRing = 933,
		/// <summary>A fire under a spit on two forked sticks, 2 m along x.</summary>
		SpitFire = 934,
		/// <summary>Three poles over a fire, a kettle on a chain.</summary>
		Tripod = 935,
		/// <summary>A broad iron bowl of fire on three hoofed legs.</summary>
		KazanFire = 936,
		/// <summary>An iron stand that holds burning splinters over a trough of water.</summary>
		Svetets = 937,

		// ── Gear ──
		/// <summary>A hide laced into a frame of poles, leaning back a little.</summary>
		HideFrame = 938,
		/// <summary>Poles with strips of meat drying, 2.4 m along x. Stone: split fish.</summary>
		DryingRack = 939,
		/// <summary>A bed on the ground, its head towards -z.</summary>
		Bedroll = 940,
		/// <summary>A cage of poles, 2 m square and 2.1 m high, its door towards +z.</summary>
		Cage = 941,
		/// <summary>Crates and sacks under a canvas held down with ropes.</summary>
		SupplyPile = 942,
		/// <summary>2 m of sharpened logs along x, 2.8 m high.</summary>
		Palisade = 943,
		/// <summary>A way through sharpened logs, 4 m along x, 2.4 m clear, its leaves standing open to -z.</summary>
		PalisadeGate = 944,
		/// <summary>A pole with a skull and rags on it.</summary>
		SkullPole = 945,
		/// <summary>Crossed stakes on a log against riders, 2.4 m along x.</summary>
		SpikeBarrier = 946,
		/// <summary>A square of ground dug in layers, 2.6 × 2.6 m, half a metre deep, cords and pegs round it; a mosaic comes to light. Bone: the bones of some great beast.</summary>
		DigTrench = 947,
		/// <summary>A sieve hung from three poles over a heap of fine earth.</summary>
		Sieve = 948,
		/// <summary>A trestle table with finds laid out on a cloth, each with its tag.</summary>
		FindsTable = 949,
		/// <summary>A field table with maps, a compass and a candle.</summary>
		MapTable = 950,
		/// <summary>A trunk hacked into faces with horns and tusks.</summary>
		Totem = 951,
		/// <summary>A drum as high as a chest, skins laced over a hollow trunk, two mallets on it.</summary>
		WarDrum = 952,
		/// <summary>A straw target on an easel, arrows in it.</summary>
		ArrowTarget = 953,
		/// <summary>A log to sit on, 1.8 m along x.</summary>
		LogSeat = 954,
		/// <summary>Spears leaned together, shields at their feet.</summary>
		SpearStack = 955,
		/// <summary>A crooked hovel of mud, sticks and stolen boards, 1.7 m out.</summary>
		GoblinHut = 956,
		/// <summary>A deck of logs on four legs, 2.4 m square, its floor 3.2 m up, a rail round three sides; open at -z.</summary>
		LookoutDeck = 957,
		/// <summary>A ragged banner hanging from the pivot, 0.8 m wide, 1.7 m long. Sways.</summary>
		Rag = 958,
		/// <summary>Gnawed bones and a rib cage in a heap.</summary>
		BonePile = 959,
	}

	/// <summary>Tents and shelters.</summary>
	internal static partial class CampParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			Tents(list);
			Shelters(list);
			Hearths(list);
			Gear(list);
			Wild(list);
			WorksRuins.Give(list);
		}

		// ── What tents are made of ──

		/// <summary>Cloth round a middle from its top down, by the shape of its side, from one bearing to another.</summary>
		private static void Skin(PieceBuilder b, Vector2[] side, int around, float from = 0f, float to = 360f, Func<float, float, float> push = null)
		{
			around = b.Fine ? around : b.Middling ? Math.Max(Math.Min(around, 6), around / 2) : around < 6 ? 1 : Math.Max(5, around / 3);
			var net = new Vector3[around + 1, side.Length];
			for (int i = 0; i <= around; i++) for (int j = 0; j < side.Length; j++)
			{
				float a = from + (to - from) * i / around;
				net[i, j] = On(a, side[j].x * (push == null ? 1f : push(a, j / (side.Length - 1f))), side[j].y);
			}
			b.TwoSided(net, 50f, 0.004f);
		}

		/// <summary>A rope from a tent to its peg.</summary>
		private static void Guy(PieceBuilder b, Vector3 from, Vector3 to)
		{
			if (!b.Middling) return;
			b.Use(Swatch.Rope);
			b.Round(from, to + V(0f, 0.12f, 0f), 0.011f, 0.011f, 4, false, false);
			Vector3 away = StructureMath.Unit(V(to.x - from.x, 0f, to.z - from.z)) * 0.07f;
			b.Use(Surface.Furniture);
			b.Round(to - away + V(0f, -0.1f, 0f), to + away + V(0f, 0.2f, 0f), 0.02f, 0.028f, 5);
		}

		/// <summary>A round wall that stops a body, open round +z.</summary>
		private static void RoundSolid(PieceBuilder b, float radius, float high, float open, int parts = 12, float thick = 0.12f)
		{
			float sweep = 360f - open, each = sweep / parts, wide = 2f * radius * (float)Math.Tan(each * Math.PI / 360.0) + thick;
			for (int i = 0; i < parts; i++)
			{
				float a = open * 0.5f + (i + 0.5f) * each;
				b.Solid(On(a, radius, high * 0.5f), V(wide * 0.97f, high, thick), 0f, a);
			}
		}

		private static void Tents(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(CampPart.TentSmall, look == 2 ? Facing.Bone : Facing.Any, look == 2 ? "Skin Tent" : $"Small Tent {look + 1}", b =>
				{
					const float half = 0.95f, high = 1.35f, z0 = -1.15f, z1 = 1.15f;
					Action skin = look == 2 ? (Action)(() => b.Use(Surface.Hide)) : look == 1 ? () => b.Use(Surface.Cloth) : () => b.Use(Surface.Canvas);
					foreach (float z in new[] { z0, z1 })
					{
						// Crossed sticks hold the ridge.
						for (int k = -1; k <= 1; k += 2) b.Pole(V(k * half * 0.92f, 0f, z), V(-k * 0.13f, high + 0.2f, z), 0.028f, 0.02f, 0.4f, Surface.Timber, 6);
					}
					b.Pole(V(0f, high, z0 - 0.12f), V(0f, high, z1 + 0.12f), 0.028f, 0.024f, 0.4f, Surface.Timber, 6);
					for (int k = -1; k <= 1; k += 2)
					{
						int s = k;
						skin();
						b.Sheet((u, v) => V(s * (0.02f + (half - 0.02f) * v), high + 0.03f - (high + 0.02f) * v - 0.05f * (float)Math.Sin(Math.PI * v) * (0.5f + (float)Math.Abs(Math.Sin(u * Math.PI))) , z0 + (z1 - z0) * u + (u - 0.5f) * 0.14f * v), 8, 5);
						if (look == 1) { b.Use(Surface.ClothTrim); b.Sheet((u, v) => V(s * (half * 0.86f + 0.115f * v), 0.215f - 0.2f * v, z0 + (z1 - z0) * u + (u - 0.5f) * 0.14f), 5, 1); }
					}
					// Shut at the back; at the front one flap hangs and one is thrown open.
					skin();
					b.Sheet((u, v) => V((u - 0.5f) * 2f * half * v, high * (1f - v) + 0.01f, z0 + 0.02f - 0.05f * (float)Math.Sin(v * 3.1f)), 4, 4);
					b.Sheet((u, v) => V(-half * v * (1f - u * 0.92f), high * (1f - v) + 0.02f, z1 - 0.02f + 0.06f * (float)Math.Sin(u * 7f) * v), 4, 4);
					b.Sheet((u, v) => V(half * v * (1f - u * 0.35f), high * (1f - v) + 0.02f, z1 + 0.02f + 0.3f * u * v), 3, 4);
					for (int k = -1; k <= 1; k += 2) for (int e = -1; e <= 1; e++) Guy(b, V(k * half * 0.75f, 0.32f, e * 0.8f), V(k * (half + 0.42f), 0f, e * 1f));
					Guy(b, V(0f, high, z1 + 0.1f), V(0f, 0f, z1 + 0.95f));
					b.Use(Surface.Hide);
					if (b.Middling) b.Box(-0.5f, 0.01f, z0 + 0.2f, 0.45f, 0.07f, z1 - 0.2f, 0.02f);
					b.SolidBetween(-0.62f, 0f, z0, 0.62f, 0.95f, z1);
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.TentRidge, Facing.Any, $"Ridge Tent {i + 1}", b =>
				{
					const float foot = 1.68f, eave = 1.5f, wall = 1.15f, high = 2.75f, z0 = -2f, z1 = 2f;
					void Cover() { if (look == 0) b.Use(Surface.Canvas); else b.Use(Surface.Cloth); }
					foreach (float z in new[] { z0 + 0.12f, z1 - 0.1f }) b.Pole(V(0f, -0.1f, z), V(0f, high + 0.16f, z), 0.045f, 0.035f, 0.2f, Surface.Furniture, 7);
					b.Use(Surface.Furniture);
					b.Round(V(0f, high - 0.03f, z0), V(0f, high - 0.03f, z1), 0.035f, 0.035f, 6);
					for (int k = -1; k <= 1; k += 2)
					{
						int s = k;
						Cover();
						b.Sheet((u, v) =>
						{
							float sag = 0.10f * (float)Math.Sin(Math.PI * v) * (0.6f + 0.4f * (float)Math.Sin(u * Math.PI));
							return V(s * (eave + 0.22f) * v, high + 0.01f - (high - wall + 0.16f) * v - sag, z0 - 0.06f + (z1 - z0 + 0.12f) * u);
						}, 8, 5);
						b.Sheet((u, v) => V(s * (eave + (foot - eave) * v + 0.02f * (float)Math.Sin(u * 24f) * v), wall + 0.04f - (wall + 0.04f) * v, z0 + (z1 - z0) * u), 10, 2);
						// The gables: whole at the back, drawn aside at the front.
						float Half(float y) => y > wall ? eave * (high - y) / (high - wall) : eave + (foot - eave) * (1f - y / wall);
						b.Sheet((u, v) => { float y = high * (1f - v); return V(s * Half(y) * u, y, z0 + 0.03f - 0.03f * (float)Math.Sin(v * 9f)); }, 3, 6);
						b.Sheet((u, v) =>
						{
							float y = high * (1f - v), h = Half(y), gap = 0.92f * (float)Math.Pow(Math.Sin(Math.Min(1.0, v * 1.15) * Math.PI * 0.5), 0.8);
							gap = Math.Min(gap, h * 0.97f);
							return V(s * (h - (h - gap) * u), y, z1 - 0.03f + 0.06f * (float)Math.Sin(u * 12f) * v);
						}, 6, 7);
						b.Use(Surface.ClothTrim);
						b.Sheet((u, v) => V(s * ((eave + 0.225f) - 0.015f * v), wall - 0.15f - 0.15f * v * (0.55f + 0.45f * (float)Math.Abs(Math.Sin(u * 8f * Math.PI))), z0 - 0.06f + (z1 - z0 + 0.12f) * u), 24, 1);
						for (int e = -1; e <= 1; e++) Guy(b, V(s * (eave + 0.18f), wall - 0.1f, e * 1.9f), V(s * (foot + 0.85f), 0f, e * 2.2f));
						b.SolidBetween(s > 0 ? eave : -foot, 0f, z0, s > 0 ? foot : -eave, 1.5f, z1);
						b.SolidBetween(s > 0 ? 0.95f : -eave, 0f, z1 - 0.1f, s > 0 ? eave : -0.95f, 1.7f, z1);
					}
					Guy(b, V(0f, high + 0.1f, z0 + 0.1f), V(0f, 0f, z0 - 1.5f));
					b.Solid(V(0f, 1.3f, z1 - 0.1f), V(0.1f, 2.6f, 0.1f));
					b.SolidBetween(-eave, 0f, z0, eave, 1.9f, z0 + 0.12f);
				});
			}
			list.Add(CampPart.TentBell, Facing.Any, "Bell Tent", b =>
			{
				const float r = 2.9f, wall = 1.35f, high = 4.3f, open = 38f;
				b.Pole(V(0f, -0.1f, 0f), V(0f, high + 0.25f, 0f), 0.06f, 0.045f, 0.15f, Surface.Furniture);
				b.Use(Swatch.Red);
				b.Ball(V(0f, high + 0.27f, 0f), V(0.07f, 0.09f, 0.07f), 8);
				float Flute(float a, float t) => 1f - 0.03f * t * (0.5f + 0.5f * (float)Math.Cos(a * Math.PI / 180.0 * 12.0));
				b.Use(Surface.Canvas);
				Skin(b, new[] { new Vector2(0.05f, high), new Vector2(0.75f, 3.3f), new Vector2(1.5f, 2.62f), new Vector2(1.98f, 2.2f) }, 24, 0f, 360f, Flute);
				Skin(b, new[] { new Vector2(1.98f, 2.2f), new Vector2(r + 0.1f, wall) }, 24, open * 0.5f, 360f - open * 0.5f, Flute);
				Skin(b, new[] { new Vector2(r - 0.06f, wall + 0.02f), new Vector2(r, 0.7f), new Vector2(r + 0.06f, 0f) }, 24, open * 0.5f, 360f - open * 0.5f, (a, t) => 1f + 0.012f * t * (float)Math.Sin(a * 0.9f));
				b.Use(Surface.ClothTrim);
				Skin(b, new[] { new Vector2(r + 0.105f, wall + 0.01f), new Vector2(r + 0.11f, wall - 0.17f) }, 24, open * 0.5f, 360f - open * 0.5f);
				b.Use(Surface.Canvas);
				for (int k = -1; k <= 1; k += 2)
				{
					// The flaps are rolled to the sides and tied.
					float a = k * open * 0.5f;
					b.Tube(new[] { On(a, r + 0.08f, 0.02f), On(a, r + 0.05f, 0.8f), On(a, r + 0.02f, wall), On(a * 1.15f, 2.02f, 2.2f) }, 1f, 7, new[] { 0.12f, 0.08f, 0.1f, 0.05f });
				}
				for (int k = 0; k < 11; k++) { float a = 30f + k * 30f; Guy(b, On(a, r + 0.05f, wall), On(a, r + 1.05f)); }
				RoundSolid(b, r, 1.6f, open + 2f);
				b.Solid(V(0f, 1.5f, 0f), V(0.14f, 3f, 0.14f));
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.Pavilion, Facing.Any, look == 0 ? "Striped Pavilion" : "Pavilion", b =>
				{
					const float r = 3.3f, eave = 2.35f, high = 5.2f;
					if (b.Middling) b.Pole(V(0f, -0.1f, 0f), V(0f, high + 0.2f, 0f), 0.07f, 0.05f, 0.1f, Surface.Furniture);
					b.Use(Surface.Gilded);
					if (b.Middling) b.Lathe(V(0f, high + 0.12f, 0f), new[] { new Vector2(0.06f, 0f), new Vector2(0.13f, 0.09f), new Vector2(0.05f, 0.18f), new Vector2(0.07f, 0.25f), new Vector2(0f, 0.42f) }, 8);
					var roof = new[] { new Vector2(0.06f, high), new Vector2(0.9f, 3.72f), new Vector2(2.1f, 2.86f), new Vector2(r + 0.12f, eave) };
					var side = new[] { new Vector2(r, eave - 0.02f), new Vector2(r + 0.07f, 0f) };
					void Tone(int k) { if ((k & 1) == 0) b.Use(look == 0 ? Surface.ClothTrim : Surface.Cloth); else if (look == 0) b.Use(Surface.Canvas); else b.Use(Surface.Cloth); }
					for (int k = 0; k < 12; k++)
					{
						float a = k * 30f - 15f;
						Tone(k);
						// Every panel sags a little between two seams.
						Skin(b, roof, 2, a, a + 30f, (at, t) => at > a + 10f && at < a + 20f ? 0.985f - 0.02f * (float)Math.Sin(t * Math.PI) : 1f);
						b.Use(look == 0 ? (k & 1) == 0 ? Surface.Canvas : Surface.ClothTrim : Surface.ClothTrim);
						Skin(b, new[] { new Vector2(r + 0.13f, eave + 0.01f), new Vector2(r + 0.14f, eave - 0.2f) }, 1, a, a + 30f);
						if (b.Middling) for (int e = 0; e < 3; e++)
						{
							// Its edge is cut in scallops.
							Vector3 p = On(a + e * 10f, r + 0.135f, eave - 0.2f), q = On(a + e * 10f + 10f, r + 0.135f, eave - 0.2f), low = On(a + e * 10f + 5f, r + 0.14f, eave - 0.36f);
							b.Triangle(p, low, q);
							b.Triangle(q, low, p);
						}
						if (k == 0) continue;
						Tone(k);
						Skin(b, side, 3, a, a + 30f, (at, t) => 1f + (at > a + 5f && at < a + 25f ? (at < a + 15f ? 0.018f : -0.012f) : 0f) * t);
						if (k % 2 == 0 && b.Middling) Guy(b, On(a, r + 0.12f, eave), On(a, r + 1.35f));
					}
					// The way in: curtains drawn to both posts.
					for (int k = -1; k <= 1; k += 2)
					{
						b.Pole(On(k * 15f, r + 0.03f, -0.1f), On(k * 15f, r, eave), 0.045f, 0.04f, 0f, Surface.Furniture, 6);
						b.Use(look == 0 ? Surface.ClothTrim : Surface.Cloth);
						b.Tube(new[] { On(k * 14f, r, eave - 0.05f), On(k * 13.4f, r + 0.02f, 1.35f), On(k * 14.4f, r + 0.02f, 1.12f), On(k * 13.2f, r + 0.05f, 0.03f) }, 1f, 7, new[] { 0.13f, 0.09f, 0.045f, 0.12f });
					}
					RoundSolid(b, r, 2.3f, 30f, 11);
					b.Solid(V(0f, 1.6f, 0f), V(0.16f, 3.2f, 0.16f));
				});
			}
			list.Add(CampPart.Yurt, Facing.Any, "Yurt", b =>
			{
				const float r = 3.1f, wall = 2.0f, open = 26f;
				b.Use(Swatch.Cream);
				Skin(b, new[] { new Vector2(0.62f, 3.36f), new Vector2(1.5f, 3.08f), new Vector2(2.5f, 2.55f), new Vector2(r + 0.03f, wall) }, 28, 0f, 360f, (a, t) => 1f + 0.006f * (float)Math.Sin(a * 0.7f));
				Skin(b, new[] { new Vector2(r, wall + 0.03f), new Vector2(r + 0.03f, 1f), new Vector2(r, 0f) }, 24, open * 0.5f, 360f - open * 0.5f, (a, t) => 1f + 0.008f * (float)Math.Sin(a * 0.5f + t * 4f));
				// A border of cut felt under the eave, ropes round the wall.
				b.Use(Surface.ClothTrim);
				Skin(b, new[] { new Vector2(r + 0.045f, wall + 0.02f), new Vector2(r + 0.06f, wall - 0.26f) }, 24, open * 0.5f, 360f - open * 0.5f);
				b.Use(Swatch.Rope);
				foreach (float y in new[] { 0.6f, 1.25f })
				{
					var rope = new List<Vector3>();
					int steps = b.Fine ? 20 : 8;
					for (int k = 0; k <= steps; k++) rope.Add(On(open * 0.5f + (360f - open) * k / steps, r + 0.055f, y));
					if (b.Middling) b.Tube(rope, 0.018f, 4, null, false);
				}
				for (int k = 0; k < (b.Fine ? 8 : 0); k++) b.Round(On(k * 45f + 22f, 0.62f, 3.37f), On(k * 45f + 22f, r + 0.05f, wall - 0.02f), 0.014f, 0.014f, 4, false, false);
				// The crown.
				b.Use(Surface.Paint);
				b.Lathe(V(0f, 3.3f, 0f), new[] { new Vector2(0.56f, 0f), new Vector2(0.68f, 0f), new Vector2(0.66f, 0.12f), new Vector2(0.56f, 0.12f), new Vector2(0.56f, 0f) }, 16);
				if (b.Middling) for (int k = 0; k < 2; k++) for (int s = -1; s <= 1; s += 2) b.Tube(new[] { On(k * 90f + s * 8f, 0.62f, 3.38f), On(k * 90f + s * 20f, 0.22f, 3.55f), On(k * 90f + 180f - s * 20f, 0.22f, 3.55f), On(k * 90f + 180f - s * 8f, 0.62f, 3.38f) }, 0.02f, 4);
				// The lattice, seen from inside, and the poles of the roof.
				b.Use(Surface.Furniture);
				if (b.Fine) for (int k = 0; k < 20; k++)
				{
					float a = open * 0.5f + 6f + k * (360f - open - 24f) / 20f;
					b.Round(On(a, r - 0.05f, 0.02f), On(a + 18f, r - 0.05f, wall), 0.013f, 0.013f, 3, false, false);
					b.Round(On(a + 18f, r - 0.07f, 0.02f), On(a, r - 0.07f, wall), 0.013f, 0.013f, 3, false, false);
					b.Round(On(a, r - 0.06f, wall - 0.05f), On(a, 0.6f, 3.28f), 0.016f, 0.014f, 3, false, false);
				}
				// A painted door frame, the felt rolled up over it.
				b.Use(Surface.Paint);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 0.62f : -0.78f, 0f, r - 0.22f, k > 0 ? 0.78f : -0.62f, 2.3f, r + 0.1f, 0.015f, 1);
				b.Box(-0.86f, 2.26f, r - 0.24f, 0.86f, 2.44f, r + 0.14f, 0.015f, 0);
				b.Use(Swatch.Cream);
				b.Quad(V(0.86f, 2.43f, r + 0.05f), V(0.6f, 2.72f, 2.2f), V(-0.6f, 2.72f, 2.2f), V(-0.86f, 2.43f, r + 0.05f));
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 p = V(k * 0.86f, 2.43f, r + 0.05f), q = V(k * 0.6f, 2.72f, 2.2f), low = V(k * 0.95f, 1.95f, r - 0.12f);
					b.Triangle(p, q, low);
					b.Triangle(low, q, p);
				}
				b.Use(Surface.ClothTrim);
				b.Round(V(-0.6f, 2.5f, r + 0.12f), V(0.6f, 2.5f, r + 0.12f), 0.09f, 0.09f, 8);
				b.Mark(MarkKind.Smoke, V(0f, 3.6f, 0f), 0.7f);
				RoundSolid(b, r, 2f, 28f, 13);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 0.62f : -0.8f, 0f, r - 0.24f, k > 0 ? 0.8f : -0.62f, 2.3f, r + 0.1f);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.Tipi, Facing.Any, $"Tipi {i + 1}", b =>
				{
					const float r = 2.3f, high = 4.5f;
					int poles = b.Fine ? 13 : 7;
					for (int k = 0; k < poles; k++)
					{
						float a = 360f * k / poles + 9f;
						b.Pole(On(a, r * 0.97f, 0f), On(a + 180f, 0.42f, 5.35f + b.Random.Between(-0.2f, 0.25f)), 0.042f, 0.02f, 0.4f, Surface.Timber, 5);
					}
					float R(float y) => r * (1f - y / high) + 0.13f;
					// Hides sewn together, painted in bands: earth below, sky above.
					float[] at = { high, 3.6f, 2.5f, 1.2f, 0.75f, 0.03f };
					for (int k = 0; k < at.Length - 1; k++)
					{
						if (k == 0) b.Use(look == 0 ? Swatch.Soot : Swatch.BookBlue); else if (k == 4) b.Use(look == 0 ? Swatch.BookRed : Swatch.Clay); else if (k == 3) b.Use(look == 0 ? Swatch.Cream : Swatch.Linen); else b.Use(Surface.Hide);
						Skin(b, new[] { new Vector2(R(at[k]), at[k]), new Vector2(R(at[k + 1]), at[k + 1]) }, 22, 0f, 360f, (a, t) => 1f + 0.012f * (float)Math.Sin(a * 0.31f));
					}
					if (b.Fine) for (int k = 0; k < 11; k++)
					{
						// Hills, or stars, along the band.
						float a = 20f + k * 32f;
						b.Use(look == 0 ? Swatch.BookRed : Swatch.BookBlue);
						b.Triangle(On(a + 7f, R(0.76f) + 0.035f, 0.76f), On(a, R(1.12f) + 0.035f, 1.12f), On(a - 7f, R(0.76f) + 0.035f, 0.76f));
					}
					// The seam with its pins, the door hide laced over the way in, the smoke flaps.
					b.Use(Surface.Furniture);
					for (int k = 0; k < (b.Middling ? 7 : 0); k++) { float y = 1.75f + k * 0.26f; b.Round(V(-0.13f, y, R(y) + 0.03f), V(0.13f, y, R(y) + 0.03f), 0.012f, 0.009f, 4); }
					b.Use(look == 0 ? Swatch.Leather : Swatch.Bread);
					b.Push(V(0f, 0.86f, R(0.86f) + 0.05f), V(-27f, 0f, 0f));
					var door = new List<Vector2>();
					for (int k = 0; k < 12; k++) door.Add(new Vector2(0.44f * (float)Math.Sin(k * Math.PI / 6.0), 0.72f * (float)Math.Cos(k * Math.PI / 6.0)));
					b.Extrude(door, -0.02f, 0.02f, 0.01f);
					b.Use(look == 0 ? Swatch.FlowerYellow : Swatch.Red);
					b.Push(V(0f, 0.25f, 0.024f), V(90f, 0f, 0f));
					b.Lathe(Vector3.zero, new[] { new Vector2(0.17f, 0f), new Vector2(0f, 0.004f) }, 12);
					b.Pop();
					b.Pop();
					b.Use(Surface.Hide);
					for (int k = -1; k <= 1; k += 2)
					{
						int s = k;
						b.Sheet((u, v) => V(s * (0.06f + u * 0.5f), 4.35f - v * 0.95f + u * 0.22f, R(4.35f - v * 0.95f) + 0.03f + u * 0.22f), 2, 3);
						b.Pole(On(s * 48f, 2.75f, 0f), V(s * 0.55f, 4.5f, R(4.35f) + 0.26f), 0.026f, 0.018f, 0.4f, Surface.Timber, 5);
					}
					b.Mark(MarkKind.Smoke, V(0f, 4.7f, 0f), 0.6f);
					RoundSolid(b, r - 0.45f, 1.7f, 0f, 10, 0.3f);
				});
			}
			list.Add(CampPart.BlackTent, Facing.Any, "Black Tent", b =>
			{
				const float x = 3.2f, front = 2.1f, back = -2.1f;
				float Top(float px, float z)
				{
					// High over the poles, sagging between them.
					float t = (z - back) / (front - back), line = t < 0.52f ? 1.35f + (2.95f - 1.35f) * t / 0.52f : 2.95f - 0.5f * (t - 0.52f) / 0.48f;
					float pole = (float)Math.Abs(Math.Sin(px / 2.1f * Math.PI)) * 0.17f, side = Math.Max(0f, Math.Abs(px) - 2.1f) * 0.62f;
					return line - pole - side - 0.12f * (float)Math.Sin(t * Math.PI * 2.0 < Math.PI ? t * Math.PI * 2.0 : 0.0);
				}
				float[] strips = { 0f, 0.13f, 0.16f, 0.36f, 0.39f, 0.6f, 0.63f, 0.82f, 0.85f, 1f };
				for (int k = 0; k < strips.Length - 1; k++)
				{
					float v0 = strips[k], v1 = strips[k + 1];
					b.Use(k % 2 == 0 ? Swatch.Soot : k == 3 ? Swatch.BookRed : Swatch.Linen);
					b.Sheet((u, v) => { float px = -x + 2f * x * u, z = back + (front - back) * (v0 + (v1 - v0) * v); return V(px, Top(px, z), z); }, k % 2 == 0 ? 12 : 12, k % 2 == 0 ? 2 : 1);
				}
				b.Use(Swatch.Soot);
				b.Sheet((u, v) => { float px = -x + 2f * x * u; return V(px, Top(px, back) * (1f - v), back - 0.28f * v + 0.03f * (float)Math.Sin(u * 40f) * v); }, 12, 2);
				for (int k = -1; k <= 1; k += 2)
				{
					int s = k;
					b.Use(Swatch.Soot);
					b.Sheet((u, v) => { float z = back + (front - 0.5f - back) * u; return V(s * (x + 0.12f * v), Top(x, z) * (1f - v), z + 0.02f * (float)Math.Sin(u * 30f)); }, 7, 2);
					b.SolidBetween(s > 0 ? x : -x - 0.12f, 0f, back, s > 0 ? x + 0.12f : -x, 1.5f, front - 0.5f);
					for (int e = -1; e <= 1; e++) Guy(b, V(s * x, Top(x, e * 1.8f), e * 1.8f), V(s * (x + 1.5f), 0f, e * 2.3f));
				}
				foreach (float px in new[] { -2.1f, 0f, 2.1f })
				{
					foreach (float z in new[] { 0.08f, front - 0.06f })
					{
						b.Pole(V(px, -0.1f, z), V(px, Top(px, z) - 0.01f, z), 0.045f, 0.035f, 0.4f, Surface.Timber, 6);
						b.Solid(V(px, 1.3f, z), V(0.09f, 2.6f, 0.09f));
					}
					Guy(b, V(px, Top(px, front), front), V(px, 0f, front + 1.7f));
					Guy(b, V(px, Top(px, back), back), V(px, 0f, back - 1.3f));
				}
				// A dividing curtain, carpets and cushions.
				b.Use(Surface.Cloth);
				b.Sheet((u, v) => V(0.05f + 0.03f * (float)Math.Sin(u * 14f), Top(0f, back + 0.1f + u * 2f) * (1f - v) - 0.03f + 0.05f * v, back + 0.1f + u * 2f), 6, 3);
				b.Use(Surface.ClothTrim);
				b.Box(0.3f, 0f, back + 0.4f, 3f, 0.025f, 1.3f, 0f);
				b.Use(Swatch.BookRed);
				b.Box(-2.9f, 0f, back + 0.4f, -0.3f, 0.022f, 1.1f, 0f);
				foreach (float px in new[] { -2.4f, -1.5f, 0.9f, 1.9f, 2.7f })
				{
					b.Use(px < 0f ? Swatch.BookBlue : Swatch.FlowerYellow);
					b.Ball(V(px, 0.15f, back + 0.55f), V(0.34f, 0.13f, 0.17f), 8);
				}
				b.SolidBetween(-x, 0f, back - 0.2f, x, 1.4f, back + 0.02f);
				b.SolidBetween(0f, 0f, back, 0.1f, 1.8f, 0f);
			});
			list.Add(CampPart.WarTent, Facing.Any, "War Tent", b =>
			{
				const float r = 3f, wall = 2.1f, open = 40f;
				const int sides = 9;
				float each = (360f - open) / (sides - 1);
				// Bent poles come out at the top like a hand; tusks guard the way in.
				for (int k = 0; k < sides; k++)
				{
					float a = open * 0.5f + k * each;
					b.Use(Surface.Timber);
					b.Bent(Smooth(new[] { On(a, r + 0.02f, -0.1f), On(a, r - 0.02f, 1.3f), On(a, r - 0.28f, wall + 0.05f), On(a, 1.5f, 3.2f), On(a, 0.42f, 4.1f), On(a + 180f, 0.35f, 4.95f + (k % 3) * 0.25f) }, b.Fine ? 2 : 1), 0.06f, 5);
				}
				for (int k = 0; k < sides; k++)
				{
					bool door = k == sides - 1;
					float a = open * 0.5f + k * each, to = door ? 360f + open * 0.5f : a + each, lap = b.Random.Between(0.98f, 1.03f);
					if (k % 3 == 1) b.Use(Swatch.Leather); else b.Use(Surface.Hide);
					Skin(b, new[] { new Vector2(0.5f, 4.06f), new Vector2(1.52f, 3.24f), new Vector2(2.35f, 2.62f), new Vector2(r + (door ? -0.4f : 0.05f), door ? 2.42f : wall) }, 3, a, to, (at, t) => at > a + 2f && at < to - 2f ? lap * (1f - 0.035f * (float)Math.Sin(t * Math.PI)) : lap);
					if (door) continue;
					if (k % 3 == 0) b.Use(Swatch.Leather); else b.Use(Surface.Hide);
					float ragged = b.Random.Between(0f, 0.2f);
					Skin(b, new[] { new Vector2(r + 0.01f, wall + 0.06f), new Vector2(r + 0.08f, 1f), new Vector2(r + 0.05f, 0.05f + ragged) }, 3, a, to, (at, t) => at > a + 2f && at < to - 2f ? 0.975f : 1f);
				}
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Bone);
					b.Tube(Smooth(new[] { On(k * open * 0.46f, r + 0.25f, -0.2f), On(k * open * 0.5f, r + 0.6f, 1.2f), On(k * open * 0.36f, r + 0.55f, 2.3f), On(k * open * 0.14f, r + 0.3f, 2.95f) }, 2), 1f, 7, Taper(b, 7, 0.16f, 0.02f));
					if (b.Middling) b.Skull(On(k * open * 0.5f, r + 0.05f, wall + 0.12f), k * 14f, 1.1f, true);
					b.Solid(On(k * open * 0.48f, r + 0.4f, 1f), V(0.3f, 2f, 0.4f), 0f, k * 20f);
				}
				b.Skull(V(0f, 2.62f, r - 0.32f), 0f, 1.7f, true);
				b.Use(Swatch.BookRed);
				for (int k = 0; k < (b.Middling ? 5 : 0); k++)
				{
					// The clan's marks, daubed on.
					float a = open * 0.5f + (k * 2 - 1f + 0.5f) * each;
					if (k == 0) continue;
					b.Push(On(a, r + 0.12f, 1.35f), V(0f, a, 0f));
					for (int m = -1; m <= 1; m++) b.Hexa(new[] { V(m * 0.2f - 0.05f, -0.35f, -0.03f), V(m * 0.2f + 0.04f, -0.38f, -0.03f), V(m * 0.26f - 0.03f, 0.35f, -0.03f), V(m * 0.26f + 0.05f, 0.3f, -0.03f), V(m * 0.2f - 0.05f, -0.35f, 0.0f), V(m * 0.2f + 0.04f, -0.38f, 0.0f), V(m * 0.26f - 0.03f, 0.35f, 0.0f), V(m * 0.26f + 0.05f, 0.3f, 0.0f) }, 0f);
					b.Pop();
				}
				b.Mark(MarkKind.Smoke, V(0f, 4.3f, 0f), 0.8f);
				RoundSolid(b, r, 2f, open, 10, 0.16f);
			});
		}

		private static float[] Taper(PieceBuilder b, int count, float from, float to)
		{
			var sizes = new float[count];
			for (int i = 0; i < count; i++) sizes[i] = from + (to - from) * i / (count - 1f);
			return sizes;
		}

		private static List<Vector3> Smooth(IList<Vector3> through, int steps) => PieceBuilder.Smooth(through, steps);

		private static void Shelters(List<BuiltinPiece> list)
		{
			foreach (Facing cover in new[] { Facing.Any, Facing.Bone, Facing.Cloth, Facing.Thatch })
			{
				Facing over = cover;
				list.Add(CampPart.LeanTo, cover, cover == Facing.Any ? "Bough Lean-to" : cover == Facing.Bone ? "Hide Lean-to" : cover == Facing.Cloth ? "Canvas Lean-to" : "Thatched Lean-to", b =>
				{
					const float x = 1.25f, high = 1.95f, deep = -2f;
					for (int k = -1; k <= 1; k += 2)
					{
						// A forked post, its ridge pole lying in the fork.
						b.Pole(V(k * x, -0.1f, 0f), V(k * x, high + 0.02f, 0f), 0.055f, 0.045f);
						b.Pole(V(k * x, high - 0.18f, 0f), V(k * (x + 0.02f), high + 0.2f, 0.13f), 0.03f, 0.022f, 0.3f, Surface.Timber, 5);
						b.Pole(V(k * x, high - 0.18f, 0f), V(k * (x - 0.02f), high + 0.18f, -0.12f), 0.03f, 0.022f, 0.3f, Surface.Timber, 5);
						b.Solid(V(k * x, 1f, 0f), V(0.13f, 2f, 0.13f));
					}
					b.Pole(V(-x - 0.25f, high + 0.06f, 0f), V(x + 0.25f, high + 0.05f, 0f), 0.045f, 0.04f);
					for (int k = 0; k < (b.Middling ? 6 : 3); k++)
					{
						float at = -x + 2f * x * k / (b.Middling ? 5f : 2f);
						b.Pole(V(at, high + 0.2f, 0.12f), V(at + b.Random.Between(-0.06f, 0.06f), -0.05f, deep), 0.03f, 0.035f, 0.5f, Surface.Timber, 5);
					}
					Vector3 On1(float u, float v, float out1) => V(-x - 0.12f + (2f * x + 0.24f) * u, high + 0.2f - (high + 0.18f) * v + out1, 0.12f + (deep - 0.2f) * v - out1 * 0.6f);
					switch (over)
					{
						case Facing.Bone:
							b.Use(Surface.Hide);
							b.Sheet((u, v) => On1(u, v, 0.05f + 0.03f * (float)Math.Sin(u * 11f + v * 5f)), 9, 6);
							b.Use(Swatch.Leather);
							b.Sheet((u, v) => On1(0.1f + u * 0.4f, 0.15f + v * 0.5f, 0.085f + 0.02f * (float)Math.Sin(u * 9f)), 4, 4);
							break;
						case Facing.Cloth:
							b.Use(Surface.Canvas);
							b.Sheet((u, v) => On1(u, v, 0.05f - 0.10f * (float)Math.Sin(v * Math.PI) * (float)Math.Abs(Math.Sin(u * 2.5 * Math.PI))), 11, 5);
							for (int k = -1; k <= 1; k += 2) Guy(b, V(k * (x + 0.1f), high + 0.18f, 0.12f), V(k * (x + 0.5f), 0f, 1.5f));
							break;
						case Facing.Thatch:
							b.Slope(-x - 0.12f, x + 0.12f, high + 0.2f, 0.18f, 0f, deep - 0.1f, Surface.Thatch, 0.12f);
							break;
						default:
							// Boughs laid from the ground up, tips down.
							b.Use(Surface.Leaves);
							b.Sheet((u, v) => On1(u, v, 0.06f + 0.05f * (float)Math.Sin(u * 23f + v * 9f)), 9, 6);
							for (int row = 0; row < (b.Fine ? 5 : b.Middling ? 3 : 0); row++) for (int k = 0; k < 5; k++)
							{
								Vector3 from = On1((k + 0.5f + (row % 2) * 0.3f) / 5.5f, 0.02f + row * 0.17f, 0.12f), tip = On1((k + 0.4f + (row % 2) * 0.3f) / 5.5f + b.Random.Between(-0.04f, 0.04f), 0.3f + row * 0.17f, 0.1f);
								b.Use(Surface.Leaves);
								b.Tube(new[] { from, (from + tip) * 0.5f + V(0f, 0.05f, 0f), tip }, 1f, 5, new[] { 0.1f, 0.17f, 0.03f });
							}
							break;
					}
					b.Use(Surface.Leaves);
					if (b.Middling) b.Boulder(V(0.1f, 0.02f, -0.85f), V(1f, 0.1f, 0.6f), 0.35f, 4, 0f);
					b.SolidBetween(-x - 0.1f, 0f, deep - 0.1f, x + 0.1f, 1.1f, deep + 1f);
				});
			}
			list.Add(CampPart.BarkShelter, Facing.Any, "Bark Shelter", b =>
			{
				const float half = 1.5f, z0 = -1.7f, z1 = 1.7f, high = 2.35f;
				Vector3 Rib(float t, float z, float out1)
				{
					double a = Math.PI * t;
					return V(-(float)Math.Cos(a) * (half + out1) , (float)Math.Pow(Math.Sin(a), 0.75) * (high + out1), z);
				}
				int ribs = b.Middling ? 5 : 2;
				for (int k = 0; k < ribs; k++)
				{
					float z = z0 + (z1 - z0) * k / (ribs - 1f);
					var path = new List<Vector3>();
					for (int i = 0; i <= 10; i++) path.Add(Rib(i / 10f, z, 0f));
					b.Use(Surface.Timber);
					b.Bent(path, 0.032f, 5);
				}
				// Sheets of bark overlap like scales, poles tied over them.
				int rows = b.Fine ? 7 : 5, along = b.Fine ? 4 : 2;
				for (int side = 0; side < 2; side++) for (int row = 0; row < rows; row++) for (int k = 0; k < along; k++)
				{
					float t0 = 0.5f * row / rows, t1 = 0.5f * (row + 1.25f) / rows, out0 = 0.05f, out1 = 0.03f + 0.03f * b.Random.Value();
					float a0 = z0 - 0.08f + (z1 - z0 + 0.16f) * k / along, a1 = z0 - 0.08f + (z1 - z0 + 0.16f) * (k + 1.04f) / along;
					if (side == 1) { t0 = 1f - t0; t1 = 1f - t1; }
					if ((row + k) % 3 == 0) b.Use(Swatch.Clay); else if ((row + k) % 3 == 1) b.Use(Surface.Log); else b.Use(Swatch.Leather);
					b.Sheet((u, v) => Rib(t1 + (t0 - t1) * v, a0 + (a1 - a0) * u, out1 + (out0 - out1) * v + 0.03f * v), 2, 1);
				}
				for (int k = 0; k < (b.Middling ? 5 : 0); k++) { float t = 0.12f + k * 0.19f; b.Pole(Rib(t, z0 - 0.15f, 0.12f), Rib(t, z1 + 0.15f, 0.12f), 0.026f, 0.022f, 0.5f, Surface.Timber, 5); }
				b.Use(Swatch.Leather);
				b.Sheet((u, v) => { Vector3 p = Rib(u, z0 + 0.02f, -0.02f); return V(p.x, p.y * (1f - v), p.z); }, 10, 1);
				b.Use(Surface.Hide);
				if (b.Middling) b.Box(-1.2f, 0.01f, -1.5f, -0.3f, 0.09f, 0.9f, 0.03f);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? half - 0.12f : -half - 0.05f, 0f, z0, k > 0 ? half + 0.05f : -half + 0.12f, 1.5f, z1);
				b.SolidBetween(-half, 0f, z0 - 0.05f, half, 1.8f, z0 + 0.1f);
			});
			list.Add(CampPart.PoleHut, Facing.Any, "Pole Hut", b =>
			{
				const float r = 1.95f, high = 3.1f;
				int poles = b.Fine ? 26 : b.Middling ? 14 : 8;
				b.Use(Surface.Earth);
				b.Turned(Vector3.zero, new[] { new Vector2(r - 0.02f, -0.05f), new Vector2(r * 0.62f, high * 0.36f), new Vector2(r * 0.25f, high * 0.74f), new Vector2(0.1f, high * 0.92f) }, 16, 0.05f, 24f, 336f);
				for (int k = 0; k < poles; k++)
				{
					float a = 24f + 312f * k / (poles - 1f);
					b.Pole(On(a, r + 0.06f, -0.05f), On(a + 180f, 0.12f, high + b.Random.Between(0f, 0.4f)), 0.06f, 0.035f, k % 3 == 0 ? 0.35f : 0f, Surface.Timber, 5);
				}
				b.Use(Surface.Moss);
				for (int k = 0; k < (b.Middling ? 9 : 0); k++) { float a = 40f + k * 32f, y = b.Random.Between(0.05f, 1.2f); b.Boulder(On(a, r * (1f - y / high) + 0.06f, y), V(0.3f, 0.35f, 0.16f), 0.4f, 3); }
				// The way in between two stouter poles, a sack hung over half of it.
				for (int k = -1; k <= 1; k += 2) b.Pole(On(k * 23f, r + 0.1f, -0.05f), V(k * 0.12f, 2.2f, 0.66f), 0.075f, 0.055f);
				b.Use(Swatch.Soot);
				b.Quad(V(0.85f, 0f, 1.25f), V(0.16f, 2.8f, 0.28f), V(-0.16f, 2.8f, 0.28f), V(-0.85f, 0f, 1.25f));
				b.Use(Swatch.Sack);
				b.Sheet((u, v) => V(-0.12f - 0.55f * v + u * (0.14f + 0.55f * v), 1.95f - 1.7f * v, 0.86f + 0.94f * v - 0.12f + 0.03f * (float)Math.Sin(u * 9f) * v), 4, 4);
				b.Mark(MarkKind.Smoke, V(0f, high, 0f), 0.35f);
				RoundSolid(b, r - 0.45f, 1.5f, 0f, 8, 0.5f);
			});
			list.Add(CampPart.Igloo, Facing.Any, "Snow House", b =>
			{
				const float r = 2.2f, wall = 0.16f;
				b.Use(Surface.Snow);
				int rows = b.Fine ? 6 : b.Middling ? 5 : 3;
				for (int row = 0; row < rows; row++)
				{
					// Blocks in a slow spiral, each course leaning further in.
					double a0 = Math.PI * 0.5 * row / rows, a1 = Math.PI * 0.5 * (row + 1) / rows;
					float r0 = r * (float)Math.Cos(a0), r1 = r * (float)Math.Cos(a1), y0 = r * 1.02f * (float)Math.Sin(a0), y1 = r * 1.02f * (float)Math.Sin(a1);
					int blocks = b.Fine ? Math.Max(4, (int)(11 * Math.Cos(a0) + 0.5)) : 6;
					for (int k = 0; k < blocks; k++)
					{
						float from = 360f * (k + row * 0.4f) / blocks, to = from + 360f / blocks - 0.8f, bump = b.Random.Between(0f, 0.03f);
						var c = new Vector3[8];
						for (int e = 0; e < 2; e++)
						{
							float at = e == 0 ? from : to;
							c[e] = On(at, Math.Max(0.02f, r0 - wall), y0);
							c[e + 2] = On(at, Math.Max(0.01f, r1 - wall), y1 - 0.02f);
							c[e + 4] = On(at, r0 + bump, y0);
							c[e + 6] = On(at, r1 + bump + 0.01f, y1 + 0.005f);
						}
						b.Hexa(c, b.Fine ? 0.02f : 0f);
					}
				}
				// The way in, lower than the floor of the house so that the warmth stays.
				b.Push(V(0f, 0f, r - 0.35f));
				b.Vault(0.42f, 0.5f, 0.42f, -0.2f, 1.25f, 0, false, 8);
				for (int k = 0; k < 3; k++)
				{
					float z = k * 0.45f - 0.1f;
					for (int s = 0; s < 6; s++)
					{
						double a0 = Math.PI * s / 6.0, a1 = Math.PI * (s + 0.95) / 6.0;
						float o = 0.68f, i0 = 0.42f;
						b.Hexa(new[]
						{
							V(-(float)Math.Cos(a0) * i0, (float)Math.Sin(a0) * 0.92f, z), V(-(float)Math.Cos(a1) * i0, (float)Math.Sin(a1) * 0.92f, z), V(-(float)Math.Cos(a0) * o, (float)Math.Sin(a0) * 1.16f, z), V(-(float)Math.Cos(a1) * o, (float)Math.Sin(a1) * 1.16f, z),
							V(-(float)Math.Cos(a0) * i0, (float)Math.Sin(a0) * 0.92f, z + 0.44f), V(-(float)Math.Cos(a1) * i0, (float)Math.Sin(a1) * 0.92f, z + 0.44f), V(-(float)Math.Cos(a0) * o, (float)Math.Sin(a0) * 1.16f, z + 0.44f), V(-(float)Math.Cos(a1) * o, (float)Math.Sin(a1) * 1.16f, z + 0.44f),
						}, 0.015f);
					}
				}
				b.Use(Swatch.Soot);
				b.Quad(V(0.42f, 0f, 0.1f), V(0.42f, 0.95f, 0.1f), V(-0.42f, 0.95f, 0.1f), V(-0.42f, 0f, 0.1f));
				b.Pop();
				b.Use(Surface.ClearIce);
				b.Push(On(48f, r * 0.8f + 0.02f, r * 0.62f), V(-38f, 48f, 0f));
				b.Box(-0.26f, -0.22f, -0.05f, 0.26f, 0.22f, 0.07f, 0.02f);
				b.Pop();
				b.Mark(MarkKind.Smoke, V(0f, r + 0.1f, 0f), 0.25f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.8f, 0f), V(1.7f, 1.6f, r * 1.9f), 0f, k * 45f);
				b.SolidBetween(-0.68f, 0f, 1.8f, 0.68f, 1.1f, 3.1f);
			});
		}
	}
}
