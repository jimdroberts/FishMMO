using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Stone bridges. The road runs along x; y = 0 is the level of the banks at both ends.</summary>
	internal static partial class BridgesParts
	{
		internal enum Bow
		{
			Round,
			Pointed,

			/// <summary>Straight sides that lean together under a flat lintel.</summary>
			Corbelled,
		}

		/// <summary>An opening of a bridge.</summary>
		internal struct Hole
		{
			public float X, Half, Spring, Rise;
			public Bow Bow;

			public Hole(float x, float half, float spring, float rise, Bow bow = Bow.Round)
			{
				X = x;
				Half = half;
				Spring = spring;
				Rise = rise;
				Bow = bow;
			}

			/// <summary>A point of its edge, t from 0 on the left foot to 1 on the right one, and the way out of the opening there.</summary>
			public Vector2 At(float t, out Vector2 outward)
			{
				if (Bow != Bow.Corbelled)
				{
					Vector2 p = PieceBuilder.OnArch(t, Half, Spring, Rise, Bow == Bow.Pointed, out outward);
					return new Vector2(p.x + X, p.y);
				}
				Vector2 a = new Vector2(-Half, Spring), c = new Vector2(-Half * 0.52f, Spring + Rise);
				if (t < 0.34f)
				{
					outward = new Vector2(-0.84f, 0.54f);
					return a + (c - a) * (t / 0.34f) + new Vector2(X, 0f);
				}
				if (t > 0.66f)
				{
					outward = new Vector2(0.84f, 0.54f);
					Vector2 q = a + (c - a) * ((1f - t) / 0.34f);
					return new Vector2(X - q.x, q.y);
				}
				outward = new Vector2(0f, 1f);
				return new Vector2(X + Half * 0.52f * ((t - 0.34f) / 0.16f - 1f), Spring + Rise);
			}

			public float Top(float x)
			{
				// The edge is one-valued in x: halve the way to it.
				float low = 0f, high = 1f;
				for (int i = 0; i < 16; i++)
				{
					float mid = (low + high) * 0.5f;
					if (At(mid, out _).x < x) low = mid;
					else high = mid;
				}
				return At((low + high) * 0.5f, out _).y;
			}
		}

		/// <summary>What a stone bridge looks like from the side, and what it wears.</summary>
		internal sealed class StoneShape
		{
			public float Half, Wide = 1.6f, Foot, Parapet = 0.95f, Thick = 0.34f, Ring = 0.36f;
			public Func<float, float> Road;
			public Hole[] Holes;
			public Surface Wall = Surface.Stone, Trim = Surface.StoneTrim, Paving = Surface.Flagstone;
			public bool String = true, Paved = true;
			public int Steps = 14, Stones = 15;
		}

		private static Func<float, float> Hump(float half, float rise) => x =>
		{
			float t = Math.Max(0f, 1f - x * x / (half * half));
			return rise * (0.75f * t + 0.25f * t * t);
		};

		internal static readonly StoneShape Hump8 = new StoneShape { Half = 4f, Foot = -1.7f, Road = Hump(4f, 0.95f), Holes = new[] { new Hole(0f, 2.75f, -1.25f, 1.55f) }, Ring = 0.32f };
		internal static readonly StoneShape Hump14 = new StoneShape { Half = 7f, Foot = -2.2f, Road = Hump(7f, 1.6f), Holes = new[] { new Hole(0f, 5.0f, -1.7f, 2.62f) }, Ring = 0.4f, Stones = 21, Steps = 18 };
		internal static readonly StoneShape Hump20 = new StoneShape
		{
			Half = 10f, Foot = -2.6f, Road = Hump(10f, 2.1f), Ring = 0.42f, Stones = 19, Steps = 24,
			Holes = new[] { new Hole(0f, 4.7f, -2.0f, 3.38f), new Hole(-7.35f, 1.35f, -1.5f, 1.35f), new Hole(7.35f, 1.35f, -1.5f, 1.35f) },
		};
		internal static readonly StoneShape Hump28 = new StoneShape
		{
			Half = 14f, Foot = -2.8f, Road = Hump(14f, 2.3f), Ring = 0.4f, Stones = 17, Steps = 30,
			Holes = new[] { new Hole(0f, 3.9f, -2.1f, 3.68f), new Hole(-8.9f, 3.1f, -2.1f, 2.6f), new Hole(8.9f, 3.1f, -2.1f, 2.6f) },
		};

		/// <summary>How far below the road's ends the feet of the level spans reach.</summary>
		internal const float SpanFoot = -3.2f;

		private static readonly StoneShape Span = new StoneShape { Half = 4f, Foot = SpanFoot, Road = x => 0f, Holes = new[] { new Hole(0f, 3.1f, SpanFoot + 0.25f, 2.3f) }, Ring = 0.38f, Steps = 1 };
		private static readonly StoneShape Rising = new StoneShape { Half = 4f, Foot = SpanFoot + 1f, Road = x => (x + 4f) * 0.125f, Holes = new[] { new Hole(0.75f, 2.35f, SpanFoot + 1.25f, 1.75f) }, Ring = 0.36f, Steps = 2 };

		private static readonly StoneShape Street = new StoneShape { Half = 4f, Wide = 6.65f, Foot = SpanFoot, Road = Span.Road, Holes = Span.Holes, Ring = 0.38f, Steps = 1, Parapet = 0f, Paving = Surface.Stone };

		/// <summary>
		/// An arch as wide as a street with houses: setts down the middle, hollowed by two wheel tracks, kerbs, and slabs beside
		/// them that run on under the houses. Every joint falls on the ends, so that arches run on into one another.
		/// </summary>
		private static void ArchStreet(PieceBuilder b)
		{
			Bridge(b, new StoneShape { Half = Street.Half, Wide = Street.Wide, Foot = Street.Foot, Road = Street.Road, Holes = Street.Holes, Ring = Street.Ring, Steps = 1, Parapet = 0f, Paved = false }, -4f, 4f, false, false);
			const float way = 1.92f, kerb = 2.14f;
			// Higher in the middle, so that rain runs off to the kerbs; lower where wheels go.
			float Crown(float z) => 0.05f - 0.03f * (z / way) * (z / way) - 0.022f * Math.Max(0f, 1f - Math.Abs(Math.Abs(z) - 0.78f) / 0.24f);
			b.Use(Surface.Stone);
			if (b.Fine)
			{
				const int rows = 20, across = 10;
				const float wide = 2f * way / across;
				for (int i = 0; i < rows; i++)
				{
					// Every other row lies half a stone over.
					float x = -4f + 8f * i / rows, off = i % 2 == 0 ? 0f : -wide * 0.5f;
					for (int k = 0; k <= across; k++)
					{
						float a = Math.Max(-way, -way + wide * k + off), c = Math.Min(way, -way + wide * (k + 1) + off) - 0.014f;
						if (c - a < 0.05f) continue;
						b.Box(x, -0.02f, a, x + 8f / rows - 0.014f, Crown((a + c) * 0.5f) + b.Random.Between(-0.005f, 0.005f), c, 0.012f, 0, PieceBuilder.Faces.Bottom);
					}
				}
			}
			else
			{
				int cuts = b.Middling ? 8 : 4;
				var net = new Vector3[2, cuts + 1];
				for (int j = 0; j <= cuts; j++)
				{
					float z = Mix(way, -way, j / (float)cuts);
					net[0, j] = V(-4f, Crown(z), z);
					net[1, j] = V(4f, Crown(z), z);
				}
				b.Net(net, 60f);
			}
			b.Use(Surface.StoneTrim);
			for (int side = -1; side <= 1; side += 2)
			{
				int kerbs = b.Fine ? 8 : 1;
				for (int i = 0; i < kerbs; i++) b.Box(-4f + 8f * i / kerbs, -0.02f, side > 0 ? way : -kerb, -4f + 8f * (i + 1) / kerbs - (b.Fine ? 0.012f : 0f), 0.06f, side > 0 ? kerb : -way, b.Fine ? 0.018f : 0f, 0, PieceBuilder.Faces.Bottom);
				int slabs = b.Fine ? 7 : 1, lanes = b.Fine ? 4 : 1;
				float lane = (Street.Wide - 0.1f - kerb) / lanes;
				for (int k = 0; k < lanes; k++)
				{
					for (int i = 0; i < slabs + (b.Fine ? k % 2 : 0); i++)
					{
						float each = 8f / slabs, x0 = Math.Max(-4f, -4f + each * (i - 0.5f * (k % 2))), x1 = Math.Min(4f, -4f + each * (i + 1f - 0.5f * (k % 2))), z0 = kerb + lane * k, z1 = z0 + lane - (b.Fine ? 0.012f : 0f);
						b.Box(x0, -0.02f, side > 0 ? z0 : -z1, x1 - (b.Fine ? 0.012f : 0f), 0.022f, side > 0 ? z1 : -z0, b.Fine ? 0.01f : 0f, 0, PieceBuilder.Faces.Bottom);
					}
				}
			}
		}

		private static void AddStone(List<BuiltinPiece> list)
		{
			list.Add(BridgesPart.Hump8, Facing.Any, "Humped Bridge 8", b => Masonry(b, Hump8)).Ruin = b => Broken(b, Hump8, 1.5f);
			list.Add(BridgesPart.Hump14, Facing.Any, "Humped Bridge 14", b => Masonry(b, Hump14)).Ruin = b => Broken(b, Hump14, 2.6f);
			list.Add(BridgesPart.Hump20, Facing.Any, "Humped Bridge 20", b => Masonry(b, Hump20)).Ruin = b => Broken(b, Hump20, 2.9f);
			list.Add(BridgesPart.Hump28, Facing.Any, "Humped Bridge 28", b => Masonry(b, Hump28)).Ruin = b => Broken(b, Hump28, 2.4f);
			list.Add(BridgesPart.ArchSpan, Facing.Any, "Bridge Arch", b => Masonry(b, Span)).Ruin = b => Broken(b, Span, 1.7f);
			list.Add(BridgesPart.ArchRamp, Facing.Any, "Bridge Ramp", b => Masonry(b, Rising)).Ruin = b => Broken(b, Rising, 1.0f);
			list.Add(BridgesPart.ArchBare, Facing.Any, "Bridge Arch Bare", b => Masonry(b, new StoneShape { Half = 4f, Foot = SpanFoot, Road = Span.Road, Holes = Span.Holes, Ring = 0.38f, Steps = 1, Parapet = 0f }));
			list.Add(BridgesPart.ArchStreet, Facing.Any, "Bridge Arch Street", ArchStreet).Ruin = b => Broken(b, Street, 1.7f);
			list.Add(BridgesPart.ArchPier, Facing.Any, "Bridge Pier", Pier).Breaks = true;
			list.Add(BridgesPart.ArchTier, Facing.Any, "Bridge Tier", Tier).Breaks = true;
			list.Add(BridgesPart.Packhorse, Facing.Any, "Packhorse Bridge", b => Masonry(b, PackhorseShape)).Ruin = b => Broken(b, PackhorseShape, 1.8f);
			for (int i = 0; i < 3; i++)
			{
				int kind = i;
				list.Add(BridgesPart.ClapperSlab, Facing.Any, "Clapper Slab " + (i + 1), b => ClapperSlab(b, kind));
				list.Add(BridgesPart.StepStone, Facing.Any, "Step Stone " + (i + 1), b => StepStone(b, kind));
			}
			list.Add(BridgesPart.ClapperPier, Facing.Any, "Clapper Pier", ClapperPier);
			list.Add(BridgesPart.AqueductSpan, Facing.Any, "Aqueduct Span", AqueductSpan).Breaks = true;
			list.Add(BridgesPart.Causeway, Facing.Any, "Causeway Section", Causeway);
			list.Add(BridgesPart.DwarfSpan, Facing.Any, "Dwarf Span", DwarfSpan).Breaks = true;
			list.Add(BridgesPart.DwarfPier, Facing.Any, "Dwarf Pier", DwarfPier).Breaks = true;
			list.Add(BridgesPart.DwarfGate, Facing.Any, "Dwarf Gate", DwarfGate).Breaks = true;
			list.Add(BridgesPart.Bollard, Facing.Any, "Bollard", Bollard);
			list.Add(BridgesPart.LampPost, Facing.Any, "Lamp Post", b => LampPost(b, true));
			list.Add(BridgesPart.Abutment, Facing.Any, "Abutment", Abutment);
		}

		internal static readonly StoneShape PackhorseShape = new StoneShape
		{
			Half = 5f, Wide = 0.98f, Foot = -1.9f, Parapet = 0.32f, Thick = 0.2f, Ring = 0.34f, Road = Hump(5f, 1.75f), Holes = new[] { new Hole(0f, 3.4f, -1.4f, 2.62f) }, Trim = Surface.Stone, String = false, Stones = 17, Steps = 18,
		};

		private static void Masonry(PieceBuilder b, StoneShape s) => Bridge(b, s, -s.Half, s.Half, false, false);

		/// <summary>Both ends still stand; the middle lies in the water.</summary>
		private static void Broken(PieceBuilder b, StoneShape s, float gap)
		{
			Bridge(b, s, -s.Half, -gap, false, true);
			Bridge(b, s, gap * 0.8f, s.Half, true, false);
			b.Use(s.Wall);
			for (int i = 0; i < 7; i++)
			{
				float x = b.Random.Between(-gap, gap), z = b.Random.Between(-s.Wide, s.Wide), r = b.Random.Between(0.2f, 0.42f);
				b.Push(V(x, s.Foot + r * 0.5f, z), V(b.Random.Between(-24f, 24f), b.Random.Between(0f, 90f), b.Random.Between(-20f, 20f)));
				b.Worn(-r, -r * 0.7f, -r * 0.75f, r, r * 0.7f, r * 0.75f, 0.06f, 0.03f);
				b.Pop();
			}
		}

		/// <summary>A stretch of a stone bridge between two x, its cut ends ragged.</summary>
		private static void Bridge(PieceBuilder b, StoneShape s, float x0, float x1, bool tornLeft, bool tornRight)
		{
			int steps = Math.Max(1, (int)Math.Ceiling((b.Fine ? s.Steps : (s.Steps + 1) / 2) * (x1 - x0) / (2f * s.Half))), bend = b.Fine ? 14 : b.Middling ? 8 : 5;
			List<Vector2> road = Line(s.Road, x0, x1, steps);
			var outline = new List<Vector2>(road);
			float Under(float x)
			{
				foreach (Hole hole in s.Holes) if (x > hole.X - hole.Half + 1e-3f && x < hole.X + hole.Half - 1e-3f) return hole.Top(x);
				return s.Foot;
			}
			void Ragged(float x, float from, float to, float out1)
			{
				int teeth = Math.Max(2, (int)(Math.Abs(from - to) / 0.35f));
				for (int i = 1; i < teeth; i++) outline.Add(V2(x + out1 * (0.12f + 0.34f * PieceBuilder.Noise(V(x, i * 1.7f), 3)) * (i % 2 == 0 ? 1f : 0.25f), Mix(from, to, i / (float)teeth)));
			}
			if (tornRight) Ragged(x1, s.Road(x1), Under(x1), 1f);
			outline.Add(V2(x1, Under(x1)));
			var holes = new List<Hole>(s.Holes);
			holes.Sort((p, q) => q.X.CompareTo(p.X));
			foreach (Hole hole in holes)
			{
				float l = hole.X - hole.Half, r = hole.X + hole.Half;
				if (l >= x1 || r <= x0) continue;
				if (r < x1)
				{
					outline.Add(V2(r, s.Foot));
					if (hole.Bow != Bow.Corbelled || hole.Spring > s.Foot) outline.Add(V2(r, hole.Spring));
				}
				for (int i = 1; i < bend; i++)
				{
					Vector2 p = hole.At(1f - i / (float)bend, out _);
					if (p.x > x0 + 0.02f && p.x < x1 - 0.02f) outline.Add(p);
				}
				if (l > x0)
				{
					outline.Add(V2(l, hole.Spring));
					outline.Add(V2(l, s.Foot));
				}
			}
			outline.Add(V2(x0, Under(x0)));
			if (tornLeft) Ragged(x0, Under(x0), s.Road(x0), -1f);
			b.Use(s.Wall);
			b.Extrude(outline, -s.Wide, s.Wide, 0f, 0);
			b.Use(s.Trim);
			foreach (Hole hole in s.Holes)
			{
				int stones = b.Fine ? s.Stones : Math.Max(5, s.Stones / 2 | 1);
				for (int i = 0; i < stones; i++)
				{
					Vector2 p = hole.At(i / (float)stones, out Vector2 np), q = hole.At((i + 1f) / stones, out Vector2 nq);
					if (Math.Min(p.x, q.x) < x0 - 0.05f || Math.Max(p.x, q.x) > x1 + 0.05f) continue;
					// Beside a straight edge the stones lie as the eye expects them round a bow.
					if (hole.Bow == Bow.Corbelled) np = nq = Unit2(hole.At((i + 0.5f) / stones, out _) - V2(hole.X, hole.Spring));
					float reach = i == stones / 2 ? s.Ring * 1.25f : s.Ring * (b.Fine && i % 2 == 1 ? 0.9f : 1f), proud = i == stones / 2 ? 0.08f : 0.045f;
					Vector2 po = p + np * reach, qo = q + nq * reach;
					// The ring must not come out of the road.
					po.y = Math.Min(po.y, s.Road(po.x) - 0.1f);
					qo.y = Math.Min(qo.y, s.Road(qo.x) - 0.1f);
					for (int side = 0; side < 2; side++)
					{
						float zi = side == 0 ? s.Wide - 0.3f : -s.Wide - proud, zo = side == 0 ? s.Wide + proud : -s.Wide + 0.3f;
						b.Hexa(new[] { V(p.x, p.y, zi), V(q.x, q.y, zi), V(po.x, po.y, zi), V(qo.x, qo.y, zi), V(p.x, p.y, zo), V(q.x, q.y, zo), V(po.x, po.y, zo), V(qo.x, qo.y, zo) }, 0.02f, 0);
					}
				}
			}
			// Paving, worn hollow down the middle.
			if (s.Paved)
			{
				b.Use(s.Paving);
				float inner = s.Wide - (s.Parapet > 0f ? s.Thick : 0f);
				int rows = b.Fine ? 4 : 2;
				var paving = new Vector3[road.Count, rows + 1];
				for (int k = 0; k < road.Count; k++)
				{
					for (int j = 0; j <= rows; j++)
					{
						float z = Mix(inner + 0.01f, -inner - 0.01f, j / (float)rows);
						paving[k, j] = V(road[k].x, road[k].y + 0.035f - 0.02f * (1f - Math.Abs(z) / inner), z);
					}
				}
				b.Net(paving, 60f);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				float zo = side * s.Wide, zi = side * (s.Wide - s.Thick), low = Math.Min(zo, zi), high = Math.Max(zo, zi);
				if (s.String)
				{
					b.Use(s.Trim);
					Strip(b, road, side > 0 ? s.Wide - 0.1f : -s.Wide - 0.09f, side > 0 ? s.Wide + 0.09f : -s.Wide + 0.1f, -0.08f, 0.1f);
				}
				if (s.Parapet <= 0f) continue;
				b.Use(s.Wall);
				Strip(b, road, low, high, -0.05f, s.Parapet - 0.12f);
				b.Use(s.Trim);
				Coping(b, s, x0, x1, low - 0.05f, high + 0.05f);
				Way(b, s.Road, x0, x1, s.Thick * 0.5f, s.Parapet + 0.4f, 2f, (zo + zi) * 0.5f, s.Parapet);
			}
			Way(b, s.Road, x0, x1, s.Wide, 0.5f, 1.4f, 0f, 0.02f);
			foreach (Vector2 pier in Piers(s))
			{
				if (pier.x < x0 || pier.y > x1) continue;
				b.SolidBetween(pier.x, s.Foot, -s.Wide, pier.y, Math.Min(s.Road(pier.x), s.Road(pier.y)) - 0.3f, s.Wide);
			}
		}

		private static Vector2 Unit2(Vector2 v)
		{
			float length = (float)Math.Sqrt(v.x * v.x + v.y * v.y);
			return length < 1e-6f ? new Vector2(0f, 1f) : v * (1f / length);
		}

		/// <summary>Where masonry reaches down between the openings: from x, to x.</summary>
		internal static List<Vector2> Piers(StoneShape s)
		{
			var holes = new List<Hole>(s.Holes);
			holes.Sort((p, q) => p.X.CompareTo(q.X));
			var piers = new List<Vector2>();
			float at = -s.Half;
			foreach (Hole hole in holes)
			{
				piers.Add(V2(at, hole.X - hole.Half));
				at = hole.X + hole.Half;
			}
			piers.Add(V2(at, s.Half));
			return piers;
		}

		/// <summary>The flat stones on a parapet, one by one near by.</summary>
		private static void Coping(PieceBuilder b, StoneShape s, float x0, float x1, float z0, float z1)
		{
			int count = Math.Max(1, (int)Math.Round((x1 - x0) / (b.Fine ? 0.62f : 2f)));
			for (int i = 0; i < count; i++)
			{
				float a = Mix(x0, x1, i / (float)count), c = Mix(x0, x1, (i + 1f) / count), ya = s.Road(a) + s.Parapet, yc = s.Road(c) + s.Parapet;
				// The outermost edges stay true, so that the next span fits on.
				float ga = i == 0 ? 0f : 0.006f, gc = i == count - 1 ? 0f : 0.006f, up = b.Fine && i > 0 && i < count - 1 ? b.Random.Between(-0.012f, 0.012f) : 0f;
				b.Hexa(new[] { V(a + ga, ya - 0.13f, z0), V(c - gc, yc - 0.13f, z0), V(a + ga, ya + up, z0 + 0.03f), V(c - gc, yc + up, z0 + 0.03f), V(a + ga, ya - 0.13f, z1), V(c - gc, yc - 0.13f, z1), V(a + ga, ya + up, z1 - 0.03f), V(c - gc, yc + up, z1 - 0.03f) }, 0.018f, 0);
			}
		}

		private static void Bollard(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.21f, -0.3f, -0.21f, 0.21f, 0.22f, 0.21f, 0.03f, 1);
			b.Hexa(new[] { V(-0.17f, 0.2f, -0.17f), V(0.17f, 0.2f, -0.17f), V(-0.13f, 0.88f, -0.13f), V(0.13f, 0.88f, -0.13f), V(-0.17f, 0.2f, 0.17f), V(0.17f, 0.2f, 0.17f), V(-0.13f, 0.88f, 0.13f), V(0.13f, 0.88f, 0.13f) }, 0.025f, 1);
			b.Box(-0.18f, 0.86f, -0.18f, 0.18f, 0.96f, 0.18f, 0.025f, 0);
			b.Hexa(new[] { V(-0.15f, 0.95f, -0.15f), V(0.15f, 0.95f, -0.15f), V(-0.02f, 1.12f, -0.02f), V(0.02f, 1.12f, -0.02f), V(-0.15f, 0.95f, 0.15f), V(0.15f, 0.95f, 0.15f), V(-0.02f, 1.12f, 0.02f), V(0.02f, 1.12f, 0.02f) }, 0.01f, 0);
			b.SolidBetween(-0.19f, -0.3f, -0.19f, 0.19f, 1.05f, 0.19f);
		}

		internal static void LampPost(PieceBuilder b, bool stone)
		{
			if (stone)
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.24f, -0.3f, -0.24f, 0.24f, 0.3f, 0.24f, 0.04f, 1);
			}
			else
			{
				b.Use(Surface.Timber);
				b.Box(-0.085f, -0.3f, -0.085f, 0.085f, 0.3f, 0.085f, 0f, 1);
				b.Box(-0.13f, 0f, -0.13f, 0.13f, 0.12f, 0.13f, 0.02f, 0);
			}
			b.Use(Surface.Timber);
			b.Box(-0.085f, 0.25f, -0.085f, 0.085f, 2.7f, 0.085f, 0.02f, 1);
			b.Box(-0.05f, 2.42f, -0.18f, 0.05f, 2.54f, 0.78f, 0.015f, 2);
			b.Beam(V(0f, 1.95f, 0.05f), V(0f, 2.44f, 0.5f), 0.07f, 0.08f, V(1f, 0f, 0f), 0.012f);
			b.Hexa(new[] { V(-0.12f, 2.68f, -0.12f), V(0.12f, 2.68f, -0.12f), V(-0.01f, 2.84f, -0.01f), V(0.01f, 2.84f, -0.01f), V(-0.12f, 2.68f, 0.12f), V(0.12f, 2.68f, 0.12f), V(-0.01f, 2.84f, 0.01f), V(0.01f, 2.84f, 0.01f) }, 0.01f, 0);
			b.Use(Swatch.Iron);
			b.Round(V(0f, 2.44f, 0.66f), V(0f, 2.28f, 0.66f), 0.012f, 0.012f, 4);
			b.Lathe(V(0f, 2.18f, 0.66f), new[] { V2(0.15f, 0f), V2(0.05f, 0.09f), V2(0f, 0.12f) }, 6);
			b.Lathe(V(0f, 1.84f, 0.66f), new[] { V2(0f, 0f), V2(0.11f, 0f), V2(0.12f, 0.04f), V2(0f, 0.04f) }, 6);
			for (int i = 0; i < 6 && b.Middling; i++)
			{
				float x = (float)Math.Sin(Tau * i / 6) * 0.105f, z = 0.66f + (float)Math.Cos(Tau * i / 6) * 0.105f;
				b.Round(V(x, 1.86f, z), V(x * 1.15f, 2.2f, 0.66f + (z - 0.66f) * 1.15f), 0.009f, 0.009f, 4, false, false);
			}
			b.Use(Swatch.Flame);
			b.Ball(V(0f, 1.98f, 0.66f), V(0.045f, 0.075f, 0.045f), 7);
			b.Mark(MarkKind.Lantern, V(0f, 2.0f, 0.66f));
			b.SolidBetween(stone ? -0.22f : -0.12f, -0.3f, stone ? -0.22f : -0.12f, stone ? 0.22f : 0.12f, 2.6f, stone ? 0.22f : 0.12f);
		}

		private static void Abutment(PieceBuilder b)
		{
			b.Use(Surface.Stone);
			int courses = b.Fine ? 4 : 1;
			for (int i = 0; i < courses; i++)
			{
				float y0 = -1.5f + 1.42f * i / courses, y1 = -1.5f + 1.42f * (i + 1) / courses;
				int stones = b.Fine ? 3 + i % 2 : 1;
				for (int k = 0; k < stones; k++) b.Worn(-0.12f - 0.05f * (courses - i) * 0.5f, y0, Mix(-1.05f, 1.05f, k / (float)stones), 0.75f, y1 - 0.008f, Mix(-1.05f, 1.05f, (k + 1f) / stones) - 0.01f, 0.04f, 0.03f);
			}
			b.Use(Surface.Flagstone);
			b.Box(0.02f, -0.1f, -0.8f, 1.1f, 0.0f, 0.8f, 0.02f, 0);
			b.SolidBetween(-0.12f, -1.5f, -1.05f, 0.75f, -0.08f, 1.05f);
			b.SolidBetween(0.02f, -0.1f, -0.8f, 1.1f, 0f, 0.8f);
		}

		/// <summary>2 m of a pier: courses of blocks with a pointed nose against the stream on both sides.</summary>
		private static void Pier(PieceBuilder b)
		{
			const float x = 0.92f, z = 1.62f, nose = 2.5f;
			int courses = b.Fine ? 5 : b.Middling ? 2 : 1;
			b.Use(Surface.StoneTrim);
			for (int i = 0; i < courses; i++)
			{
				float y0 = -2f + 2f * i / courses, y1 = -2f + 2f * (i + 1) / courses, grow = b.Fine && i % 2 == 0 ? 0.02f : 0f;
				b.Box(-x - grow, y0, -z, x + grow, y1, z, 0.02f, 0);
				for (int side = -1; side <= 1; side += 2)
				{
					b.Push(V(0f, y0, side * z), V(0f, side > 0 ? 0f : 180f, 0f));
					float h = y1 - y0;
					b.Hexa(new[] { V(-x - grow, 0f, -0.05f), V(x + grow, 0f, -0.05f), V(-x - grow, h, -0.05f), V(x + grow, h, -0.05f), V(-0.12f, 0f, nose - z), V(0.12f, 0f, nose - z), V(-0.12f, h, nose - z), V(0.12f, h, nose - z) }, 0.025f, 0);
					b.Pop();
				}
			}
			b.SolidBetween(-x, -2f, -z - 0.45f, x, 0f, z + 0.45f);
		}

		/// <summary>A lower storey of arches for tall bridges; its feet stand where the piers above stand.</summary>
		private static void Tier(PieceBuilder b)
		{
			var s = new StoneShape { Half = 4f, Wide = 1.75f, Foot = -6f, Road = x => 0f, Holes = new[] { new Hole(0f, 2.95f, -3.6f, 2.75f) }, Ring = 0.42f, Steps = 1, Parapet = 0f, Paving = Surface.StoneTrim };
			Bridge(b, s, -4f, 4f, false, false);
		}

		/// <summary>One long slab of moor stone, 2.6 m from end to end and 1.3 m wide.</summary>
		private static void ClapperSlab(PieceBuilder b, int kind)
		{
			b.Use(Surface.Rock);
			int along = b.Fine ? 8 : 4, across = b.Fine ? 4 : 2;
			float half = 1.36f, wide = 0.62f + 0.05f * kind;
			var top = new Vector3[along + 1, across + 1];
			var under = new Vector3[along + 1, across + 1];
			for (int i = 0; i <= along; i++)
			{
				for (int j = 0; j <= across; j++)
				{
					float u = i / (float)along, v = j / (float)across, x = Mix(-half, half, u), edge = Math.Abs(v - 0.5f) * 2f;
					float w = wide + 0.10f * (PieceBuilder.Noise(V(x * 1.3f, kind * 7f + (v > 0.5f ? 3f : 0f)), 5) - 0.5f), z = Mix(w, -w, v);
					bool rim = j == 0 || j == across || i == 0 || i == along;
					float worn = 0.03f * (PieceBuilder.Noise(V(x * 2.1f, z * 2.1f, kind * 3f), 9) - 0.5f);
					top[i, j] = V(x + (i == 0 || i == along ? 0.05f * (PieceBuilder.Noise(V(z * 3f, kind), 4) - 0.5f) : 0f), (rim ? -0.035f : 0f) + worn * (rim ? 0.4f : 1f), z * (rim ? 1f : 0.96f));
					under[i, across - j] = top[i, j] + V(0f, -0.24f - 0.04f * (1f - edge) - worn, 0f);
				}
			}
			b.Net(top, 50f);
			b.Net(under, 50f);
			for (int side = 0; side < 2; side++)
			{
				var rim = new Vector3[along + 1, 2];
				for (int i = 0; i <= along; i++)
				{
					int j = side == 0 ? 0 : across;
					Vector3 p = top[side == 0 ? i : along - i, j], q = p + V(0f, -0.2f);
					rim[i, 0] = under[side == 0 ? i : along - i, across - j];
					rim[i, 1] = p;
				}
				b.Net(rim, 50f);
				var end = new Vector3[across + 1, 2];
				int e = side == 0 ? 0 : along;
				for (int j = 0; j <= across; j++)
				{
					int k = side == 0 ? across - j : j;
					end[j, 0] = under[e, across - k];
					end[j, 1] = top[e, k];
				}
				b.Net(end, 50f);
			}
			b.SolidBetween(-half, -0.24f, -0.6f, half, 0f, 0.6f);
		}

		/// <summary>A dry pile of flat stones, 1 m high under the slabs.</summary>
		private static void ClapperPier(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			int courses = b.Fine ? 5 : b.Middling ? 3 : 1;
			for (int i = 0; i < courses; i++)
			{
				float y0 = -1f + i / (float)courses, y1 = y0 + 1f / courses, x = 0.36f + 0.08f * (1f - i / (float)courses) + b.Random.Between(-0.03f, 0.03f), z = 0.78f + 0.12f * (1f - i / (float)courses) + b.Random.Between(-0.04f, 0.04f);
				b.Push(V(0f, 0f), V(0f, b.Random.Between(-3f, 3f), 0f));
				if (i % 2 == 0 && b.Middling)
				{
					float split = b.Random.Between(-0.2f, 0.2f);
					b.Worn(-x, y0, -z, x, y1, split - 0.01f, 0.05f, 0.03f);
					b.Worn(-x, y0, split + 0.01f, x, y1, z, 0.05f, 0.03f);
				}
				else b.Worn(-x, y0, -z, x, y1, z, 0.05f, 0.03f);
				b.Pop();
			}
			b.SolidBetween(-0.38f, -1f, -0.8f, 0.38f, 0f, 0.8f);
		}

		/// <summary>One flat-topped boulder to cross a stream on, its top at the pivot.</summary>
		private static void StepStone(PieceBuilder b, int kind)
		{
			const int around = 14;
			int sides = b.Fine ? around : b.Middling ? 10 : 6;
			b.Use(Surface.Rock);
			Vector2 Ring(float angle, float grow)
			{
				float r = (0.35f + 0.08f * PieceBuilder.Noise(V((float)Math.Sin(angle) * 1.4f + kind * 5f, (float)Math.Cos(angle) * 1.4f), 11)) * grow;
				return V2((float)Math.Sin(angle) * r * (0.94f + 0.07f * kind), (float)Math.Cos(angle) * r);
			}
			var rows = new[] { (0f, 0f), (0.72f, 0f), (0.88f, -0.03f), (0.97f, -0.13f), (1.06f, -0.19f), (1.5f, -0.23f), (1.62f, -0.6f) };
			var net = new Vector3[sides + 1, rows.Length];
			for (int i = 0; i <= sides; i++)
			{
				float a = (float)(Tau * (i % sides) / sides);
				for (int j = 0; j < rows.Length; j++)
				{
					Vector2 p = Ring(a, rows[j].Item1);
					net[i, rows.Length - 1 - j] = V(p.x, rows[j].Item2 + (j == 1 ? 0.012f * (float)Math.Sin(a * 3f) : 0f), p.y);
				}
			}
			b.Net(net, 38f);
			// It stands on a broad foot under the water: whoever steps short finds it.
			b.SolidBetween(-0.36f, -0.6f, -0.36f, 0.36f, 0f, 0.36f);
			b.SolidBetween(-0.63f, -0.6f, -0.58f, 0.63f, -0.21f, 0.58f);
		}

		/// <summary>8 m of a water channel on arches, 4.4 m high, with a path to walk beside the water.</summary>
		private static void AqueductSpan(PieceBuilder b)
		{
			var s = new StoneShape { Half = 4f, Wide = 1.5f, Foot = -5f, Road = x => -0.55f, Holes = new[] { new Hole(0f, 3.0f, -3.9f, 2.6f) }, Ring = 0.42f, Steps = 1, Parapet = 0f, Paving = Surface.StoneTrim };
			Bridge(b, s, -4f, 4f, false, false);
			b.Use(Surface.Stone);
			// The channel: two walls and the path along it.
			b.Box(-4f, -0.55f, -1.5f, 4f, 0.32f, -1.2f, 0f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Box(-4f, -0.55f, -0.25f, 4f, 0f, 0.05f, 0f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Box(-4f, -0.55f, 0.05f, 4f, -0.06f, 1.5f, 0f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Use(Surface.StoneTrim);
			b.Box(-4f, 0.30f, -1.56f, 4f, 0.42f, -1.14f, 0.02f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Box(-4f, -0.02f, -0.30f, 4f, 0.05f, 0.10f, 0.02f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Box(-4f, -0.62f, 1.42f, 4f, -0.44f, 1.6f, 0.02f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Box(-4f, -0.62f, -1.6f, 4f, -0.44f, -1.42f, 0.02f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Use(Surface.Flagstone);
			b.Quad(V(-4f, 0f, 0.05f), V(-4f, 0f, 1.32f), V(4f, 0f, 1.32f), V(4f, 0f, 0.05f), 0);
			b.Use(Surface.Stone);
			b.Box(-4f, -0.1f, 1.3f, 4f, 0.30f, 1.5f, 0f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Use(Surface.StoneTrim);
			b.Box(-4f, 0.28f, 1.24f, 4f, 0.38f, 1.56f, 0.02f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
			b.Use(Swatch.Water);
			b.Quad(V(-4f, -0.12f, -1.2f), V(-4f, -0.12f, -0.25f), V(4f, -0.12f, -0.25f), V(4f, -0.12f, -1.2f), 0);
			b.SolidBetween(-4f, -0.6f, -0.25f, 4f, 0f, 1.5f);
			b.SolidBetween(-4f, -0.6f, 1.28f, 4f, 0.38f, 1.55f);
			b.SolidBetween(-4f, -0.6f, -1.5f, 4f, 0.42f, -1.2f);
			b.SolidBetween(-4f, -0.7f, -1.5f, 4f, -0.5f, 1.5f);
		}

		/// <summary>4 m of a paved bank: rough stones slope into the water on both sides; its top at the pivot, 1.2 m high.</summary>
		private static void Causeway(PieceBuilder b)
		{
			b.Use(Surface.Flagstone);
			int rows = b.Fine ? 4 : 2;
			var net = new Vector3[2, rows + 1];
			for (int j = 0; j <= rows; j++)
			{
				float z = Mix(1.55f, -1.55f, j / (float)rows);
				net[0, j] = V(-2f, -0.03f * Math.Abs(z) / 1.55f, z);
				net[1, j] = V(2f, -0.03f * Math.Abs(z) / 1.55f, z);
			}
			b.Net(net, 60f);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.StoneTrim);
				int kerbs = b.Fine ? 5 : b.Middling ? 3 : 1;
				for (int i = 0; i < kerbs; i++)
				{
					float a = -2f + 4f * i / kerbs, c = -2f + 4f * (i + 1) / kerbs;
					b.Box(a + (i == 0 ? 0f : 0.008f), -0.3f, side > 0 ? 1.5f : -1.82f, c - (i == kerbs - 1 ? 0f : 0.008f), 0.10f + (b.Fine ? b.Random.Between(-0.02f, 0.02f) : 0f), side > 0 ? 1.82f : -1.5f, 0.025f, 0);
				}
				b.Use(Surface.Stone);
				Vector3 a0 = V(-2f, -0.12f, side * 1.75f), a1 = V(2f, -0.12f, side * 1.75f), c0 = V(-2f, -1.25f, side * 2.65f), c1 = V(2f, -1.25f, side * 2.65f);
				if (side > 0) b.Quad(c1, a1, a0, c0, 0);
				else b.Quad(c0, a0, a1, c1, 0);
				b.Use(Surface.Rock);
				int rocks = b.Fine ? 9 : b.Middling ? 5 : 0;
				for (int i = 0; i < rocks; i++)
				{
					float t = b.Random.Value(), r = b.Random.Between(0.18f, 0.36f), x = Mix(-1.7f, 1.7f, (i + b.Random.Value()) / rocks);
					b.Boulder(V(x, Mix(-0.55f, -1.15f, t), side * Mix(2.05f, 2.6f, t)), V(r * 1.2f, r * 0.8f, r), 0.3f, 3);
				}
				b.SolidBetween(-2f, -0.3f, side > 0 ? 1.5f : -1.82f, 2f, 0.10f, side > 0 ? 1.82f : -1.5f);
			}
			b.SolidBetween(-2f, -1.25f, -1.8f, 2f, 0f, 1.8f);
		}

		/// <summary>8 m of square-cut road over a corbelled opening, bands of carving, posts with caps.</summary>
		private static void DwarfSpan(PieceBuilder b)
		{
			var s = new StoneShape
			{
				Half = 4f, Wide = 2.1f, Foot = SpanFoot, Road = x => 0f, Holes = new[] { new Hole(0f, 2.9f, SpanFoot, 2.35f, Bow.Corbelled) }, Ring = 0.5f, Steps = 1, Stones = 13, Parapet = 0f, Trim = Surface.StoneTrim, String = false,
			};
			Bridge(b, s, -4f, 4f, false, false);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Push(Vector3.zero, V(0f, side > 0 ? 0f : 180f, 0f));
				b.Use(Surface.StoneTrim);
				b.Box(-4f, -0.42f, 2.05f, 4f, -0.24f, 2.26f, 0.025f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
				b.Box(-4f, 0.02f, 2.05f, 4f, 0.16f, 2.24f, 0.025f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
				b.Box(-4f, 0f, 1.72f, 4f, 0.78f, 2.14f, 0.03f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
				b.Use(Surface.Carved);
				b.Box(-4f, 0.76f, 1.66f, 4f, 0.94f, 2.2f, 0.04f, 0, PieceBuilder.Faces.Left | PieceBuilder.Faces.Right);
				// A key pattern cut in the frieze and laid out in metal.
				b.Use(Surface.Gilded);
				for (int i = 0; i < 8 && b.Middling; i++)
				{
					float x = -3.5f + i;
					b.Box(x - 0.36f, -0.20f, 2.10f, x + 0.36f, -0.15f, 2.135f, 0f, 0);
					b.Box(x - 0.36f, -0.20f, 2.10f, x - 0.30f, -0.02f, 2.135f, 0f, 1);
					b.Box(x - 0.30f, -0.07f, 2.10f, x + 0.16f, -0.02f, 2.135f, 0f, 0);
					b.Box(x + 0.10f, -0.13f, 2.10f, x + 0.16f, -0.05f, 2.135f, 0f, 1);
				}
				b.Use(Surface.StoneTrim);
				for (int i = 0; i < 2; i++)
				{
					// Sunk panels between buttress strips.
					float x = -2f + i * 4f;
					b.Box(x - 0.24f, 0f, 1.6f, x + 0.24f, 1.12f, 2.26f, 0.04f, 1);
					b.Hexa(new[] { V(x - 0.3f, 1.1f, 1.54f), V(x + 0.3f, 1.1f, 1.54f), V(x - 0.14f, 1.42f, 1.79f), V(x + 0.14f, 1.42f, 1.79f), V(x - 0.3f, 1.1f, 2.32f), V(x + 0.3f, 1.1f, 2.32f), V(x - 0.14f, 1.42f, 2.07f), V(x + 0.14f, 1.42f, 2.07f) }, 0.03f, 0);
				}
				b.Pop();
				b.SolidBetween(-4f, 0f, side > 0 ? 1.7f : -2.2f, 4f, 0.94f, side > 0 ? 2.2f : -1.7f);
			}
		}

		/// <summary>2 m of a stepped pier under the square road.</summary>
		private static void DwarfPier(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			int courses = b.Fine ? 4 : b.Middling ? 2 : 1;
			for (int i = 0; i < courses; i++) b.Box(-1.1f, -2f + 2f * i / courses, -2.2f, 1.1f, -2f + 2f * (i + 1) / courses, 2.2f, 0.035f, 2);
			b.Use(Surface.Stone);
			for (int side = -1; side <= 1; side += 2) b.Box(-0.7f, -2f, side > 0 ? 2.15f : -2.55f, 0.7f, 0f, side > 0 ? 2.55f : -2.15f, 0.03f, 1);
			b.SolidBetween(-1.1f, -2f, -2.5f, 1.1f, 0f, 2.5f);
		}

		/// <summary>Two square pylons with guardians before them and a lintel over the road, which is 3.4 m wide between them.</summary>
		private static void DwarfGate(PieceBuilder b)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				b.Push(V(0f, 0f, side * 2.55f));
				b.Use(Surface.StoneTrim);
				b.Box(-0.95f, -0.3f, -0.85f, 0.95f, 0.5f, 0.85f, 0.05f, 1);
				b.Hexa(new[] { V(-0.8f, 0.5f, -0.72f), V(0.8f, 0.5f, -0.72f), V(-0.62f, 4.2f, -0.6f), V(0.62f, 4.2f, -0.6f), V(-0.8f, 0.5f, 0.72f), V(0.8f, 0.5f, 0.72f), V(-0.62f, 4.2f, 0.6f), V(0.62f, 4.2f, 0.6f) }, 0.05f, 1);
				b.Use(Surface.Carved);
				b.Box(-0.8f, 4.2f, -0.78f, 0.8f, 4.5f, 0.78f, 0.05f, 0);
				b.Use(Surface.Gilded);
				if (b.Middling) b.Box(-0.70f, 3.7f, -0.68f, 0.70f, 3.82f, 0.68f, 0.01f, 0);
				b.Use(Surface.Carved);
				// A guardian who leans on a hammer, cut out of the pylon's outer face.
				b.Push(V(-1.12f, -0.28f), V(0f, -90f, 0f));
				b.Box(-0.5f, 0f, -0.25f, 0.5f, 0.45f, 0.35f, 0.04f, 0);
				b.Figure(V(0f, 0.45f), 2.0f, new FigureLook { Arms = FigureArms.Down, Robe = false, Beard = true, Helmet = true, Build = 1.45f, Cloak = true });
				b.Pop();
				b.Pop();
				b.SolidBetween(-0.9f, -0.3f, side * 2.55f - 0.8f, 0.9f, 4.4f, side * 2.55f + 0.8f);
				b.SolidBetween(-1.6f, -0.3f, side * 2.55f - 0.5f, -0.9f, 2f, side * 2.55f + 0.5f);
			}
			b.Use(Surface.StoneTrim);
			b.Box(-0.6f, 3.25f, -1.95f, 0.6f, 4.05f, 1.95f, 0.05f, 2);
			b.Use(Surface.Carved);
			b.Hexa(new[] { V(-0.72f, 4.05f, -1.9f), V(0.72f, 4.05f, -1.9f), V(-0.4f, 4.95f, -0.5f), V(0.4f, 4.95f, -0.5f), V(-0.72f, 4.05f, 1.9f), V(0.72f, 4.05f, 1.9f), V(-0.4f, 4.95f, 0.5f), V(0.4f, 4.95f, 0.5f) }, 0.05f, 2);
			b.Use(Surface.Gilded);
			for (int k = -1; k <= 1; k += 2)
			{
				if (!b.Middling) break;
				b.Push(V(k * 0.61f, 3.65f), V(0f, k * 90f, 0f));
				b.Round(V(0f, 0f, -0.02f), V(0f, 0f, 0.05f), 0.27f, 0.24f, 8);
				for (int i = 0; i < 4; i++) b.Box(-1.5f + i * 0.85f - (i > 1 ? -0.0f : 0f), -0.05f, 0f, -1.1f + i * 0.85f, 0.05f, 0.03f, 0.005f, 0);
				b.Pop();
			}
			b.SolidBetween(-0.6f, 3.25f, -1.95f, 0.6f, 4.9f, 1.95f);
		}
	}
}
