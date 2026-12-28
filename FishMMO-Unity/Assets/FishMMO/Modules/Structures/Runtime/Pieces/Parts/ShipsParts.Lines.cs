using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The lines of a hull: where its skin is at any station and height. The bow points to +x, the water lies at y = 0 and
	/// everything is worked out for the +z side; the other one is its mirror image.
	/// </summary>
	/// <remarks>
	/// A station t runs from −1 at the stern to 1 at the bow, a girth s from 0 at the keel to 1 at the sheer. Planks, frames,
	/// decks and rails all ask here, so they fit one another at every level of detail.
	/// </remarks>
	internal sealed class ShipLines
	{
		/// <summary>Over the stems at the sheer, across the widest frame, and from the keel to the sheer amidships.</summary>
		public float Length = 12f, Beam = 3f, Depth = 1.4f;

		/// <summary>How deep the keel lies under the water.</summary>
		public float Draft = 0.5f;

		/// <summary>How much higher the sheer is at the ends, and how late it starts to climb.</summary>
		public float BowRise = 0.4f, SternRise = 0.4f, SheerPower = 2.6f;

		/// <summary>How much the keel lifts towards the ends.</summary>
		public float BowRocker, SternRocker;

		/// <summary>How far the ends lean out from the foot to the sheer; the curve rounds the forefoot (1 is straight).</summary>
		public float BowRake = 0.8f, SternRake = 0.8f, BowCurve = 2f, SternCurve = 2f;

		/// <summary>How long the hull keeps its full width: 2 is fine, 5 is bluff.</summary>
		public float BowFull = 2.4f, SternFull = 2.4f;

		/// <summary>Hollow ends below 1 stay wide, above 1 draw in like a leaf.</summary>
		public float BowHollow = 1f, SternHollow = 1f;

		/// <summary>How much of the width is left at the stern: 0 ends in a stem, more in a flat transom.</summary>
		public float Transom;

		/// <summary>The same for a flat bow: punts, barges, junks.</summary>
		public float Blunt;

		/// <summary>The roundness of a frame: 1 is a V, 2 a half circle, 4 nearly a box; amidships and at the ends.</summary>
		public float Round = 2.4f, EndRound = 1.3f;

		/// <summary>How much the sides draw in again above the widest place.</summary>
		public float Tumble;

		/// <summary>Half the width of the keel and the stems.</summary>
		public float Stem = 0.04f;

		/// <summary>A frame of straight pieces instead of a round one: how far out (0 to 1) and how high (0 to 1), from keel to sheer.</summary>
		public Vector2[] Frame;

		private static float Mix(float a, float b, float t) => a + (b - a) * t;
		private static float Pow(float a, float b) => (float)Math.Pow(Math.Max(0.0, a), b);

		public float Keel(float t) => -Draft + (t > 0f ? BowRocker : SternRocker) * Pow(Math.Abs(t), 3f);

		public float Sheer(float t) => Depth - Draft + (t > 0f ? BowRise : SternRise) * Pow(Math.Abs(t), SheerPower);

		/// <summary>Half the width at the sheer.</summary>
		public float Half(float t)
		{
			float a = Math.Abs(t);
			float w = t > 0f ? Mix(Blunt, 1f, Pow(1f - Pow(a, BowFull), BowHollow)) : Mix(Transom, 1f, Pow(1f - Pow(a, SternFull), SternHollow));
			return Math.Max(Stem, w * Beam * 0.5f);
		}

		/// <summary>The skin on the +z side.</summary>
		public Vector3 At(float t, float s)
		{
			t = Math.Max(-1f, Math.Min(1f, t));
			s = Math.Max(0f, Math.Min(1f, s));
			float end = Math.Abs(t), w, v;
			if (Frame != null)
			{
				float at = s * (Frame.Length - 1);
				int k = Math.Min(Frame.Length - 2, (int)at);
				w = Mix(Frame[k].x, Frame[k + 1].x, at - k);
				v = Mix(Frame[k].y, Frame[k + 1].y, at - k);
			}
			else
			{
				float power = 2f / Mix(Round, EndRound, (t < 0f ? Transom : Blunt) > 0f ? end * end * 0.45f : end * end);
				double angle = s * Math.PI * 0.5;
				w = Pow((float)Math.Sin(angle), power);
				v = 1f - Pow((float)Math.Cos(angle), power);
			}
			if (Tumble > 0f && v > 0.5f) w *= 1f - Tumble * (v - 0.5f) * (v - 0.5f) * 4f;
			float rake = t > 0f ? BowRake * (1f - Pow(1f - v, BowCurve)) : SternRake * (1f - Pow(1f - v, SternCurve));
			float reach = Length * 0.5f - (t > 0f ? BowRake : SternRake) + rake;
			return new Vector3(t * reach, Mix(Keel(t), Sheer(t), v), Math.Max(Stem, w * Half(t)));
		}

		/// <summary>The way out of the hull at a place of the skin.</summary>
		public Vector3 Out(float t, float s)
		{
			const float e = 0.02f;
			Vector3 along = At(t + e, s) - At(t - e, s), up = At(t, s + e) - At(t, s - e);
			Vector3 n = StructureMath.Unit(Vector3.Cross(along, up));
			return n == Vector3.zero ? new Vector3(0f, 0f, 1f) : n;
		}

		/// <summary>The girth at which the skin of a station reaches a height.</summary>
		public float Girth(float t, float y)
		{
			float low = 0f, high = 1f;
			for (int i = 0; i < 18; i++)
			{
				float mid = (low + high) * 0.5f;
				if (At(t, mid).y < y) low = mid;
				else high = mid;
			}
			return (low + high) * 0.5f;
		}

		/// <summary>The station where the skin at a height is at x.</summary>
		public float Station(float x, float y)
		{
			float low = -1f, high = 1f;
			for (int i = 0; i < 18; i++)
			{
				float mid = (low + high) * 0.5f;
				if (At(mid, Girth(mid, y)).x < x) low = mid;
				else high = mid;
			}
			return (low + high) * 0.5f;
		}

		/// <summary>Half the width at an x and a height.</summary>
		public float HalfAt(float x, float y)
		{
			float t = Station(x, y);
			return At(t, Girth(t, y)).z;
		}

		/// <summary>The sheer's point at an x.</summary>
		public Vector3 SheerAt(float x)
		{
			float low = -1f, high = 1f;
			for (int i = 0; i < 18; i++)
			{
				float mid = (low + high) * 0.5f;
				if (At(mid, 1f).x < x) low = mid;
				else high = mid;
			}
			return At((low + high) * 0.5f, 1f);
		}

		/// <summary>Stations from one end to the other, closer together towards the ends where the planks bend.</summary>
		public static float[] Stations(int count, float from = -1f, float to = 1f)
		{
			var stations = new float[count + 1];
			for (int i = 0; i <= count; i++) stations[i] = Mix(from, to, i / (float)count);
			if (from > -0.99f || to < 0.99f) return stations;
			for (int i = 0; i <= count; i++) stations[i] = Mix(stations[i], (float)Math.Sin(stations[i] * Math.PI * 0.5), 0.55f);
			return stations;
		}
	}

	/// <summary>The work of a shipwright: planks, frames, stems, rails and decks laid to a hull's lines.</summary>
	internal static class Shipwright
	{
		private static int Along(PieceBuilder b, int near) => b.Fine ? near : b.Middling ? Math.Max(6, near * 3 / 5) : Math.Max(5, near / 3);

		/// <summary>
		/// The planking of both sides. Clinker planks lap over the one below by <paramref name="lap"/>; without a lap they lie
		/// flush. <paramref name="wears"/> gives each strake its surface, from the keel up.
		/// </summary>
		public static void Skin(PieceBuilder b, ShipLines lines, int strakes, float lap, float thick, Func<int, Surface> wears, Surface? inside, int stations = 22, float s0 = 0f, float s1 = 1f)
		{
			float[] at = ShipLines.Stations(Along(b, stations));
			int step = b.Fine ? 1 : b.Middling ? 2 : 3;
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, default, new Vector3(1f, 1f, side == 0 ? 1f : -1f));
				int from = 0;
				while (from < strakes)
				{
					// One net to every run of strakes that wear the same.
					Surface worn = wears(from);
					int to = from + 1;
					while (to < strakes && wears(to) == worn) to++;
					var rows = new List<(float S, float Out)>();
					if (lap > 0f && b.Fine)
					{
						for (int k = from; k < to; k++)
						{
							rows.Add((k / (float)strakes, lap));
							rows.Add(((k + 1f) / strakes, 0f));
						}
					}
					else
					{
						for (int k = from; k < to; k += step) rows.Add((k / (float)strakes, 0f));
						rows.Add((to / (float)strakes, 0f));
					}
					var net = new Vector3[at.Length, rows.Count];
					for (int i = 0; i < at.Length; i++)
					{
						for (int j = 0; j < rows.Count; j++)
						{
							float s = s0 + (s1 - s0) * rows[j].S;
							net[i, j] = lines.At(at[i], s);
							if (rows[j].Out > 0f) net[i, j] += lines.Out(at[i], s) * rows[j].Out;
						}
					}
					b.Use(worn);
					b.Net(net, 34f);
					from = to;
				}
				if (inside != null)
				{
					int girth = b.Fine ? Math.Min(9, strakes) : b.Middling ? 5 : 3;
					var net = new Vector3[at.Length, girth + 1];
					for (int i = 0; i < at.Length; i++)
					{
						for (int j = 0; j <= girth; j++)
						{
							float s = s0 + (s1 - s0) * j / girth;
							Vector3 p = lines.At(at[i], s) - lines.Out(at[i], s) * thick;
							p.z = Math.Max(0.005f, p.z);
							net[at.Length - 1 - i, j] = p;
						}
					}
					b.Use(inside.Value);
					b.Net(net, 50f);
				}
				b.Pop();
			}
		}

		/// <summary>The flat stern of a hull with a transom (or its flat bow): planks across, seen from outside and from inside.</summary>
		public static void Transom(PieceBuilder b, ShipLines lines, Surface surface, float thick = 0.06f, int girth = 8, bool bow = false)
		{
			girth = b.Fine ? girth : 4;
			b.Use(surface);
			for (int face = 0; face < 2; face++)
			{
				var net = new Vector3[2, girth + 1];
				for (int j = 0; j <= girth; j++)
				{
					Vector3 p = lines.At(bow ? 1f : -1f, j / (float)girth) + new Vector3(face == 0 ? 0f : bow ? -thick : thick, 0f, 0f);
					int port = bow ? 1 - face : face;
					net[port, j] = new Vector3(p.x, p.y, -p.z);
					net[1 - port, j] = p;
				}
				b.Net(net, 40f);
			}
		}

		/// <summary>A bent timber through rings of corners, its grain running along it. Rings go round as in <see cref="PieceBuilder.Loft"/>.</summary>
		public static void Timber(PieceBuilder b, List<Vector3[]> rings, float crease = 35f)
		{
			int around = rings[0].Length, count = rings.Count;
			var net = new Vector3[count, around + 1];
			for (int k = 0; k < count; k++)
			{
				for (int i = 0; i <= around; i++) net[k, i] = rings[k][(around - i) % around];
			}
			b.Net(net, crease);
			Vector3[] a = rings[0], c = rings[count - 1];
			for (int i = 1; i < around - 1; i++)
			{
				b.Triangle(a[0], a[i + 1], a[i]);
				b.Triangle(c[0], c[i], c[i + 1]);
			}
		}

		/// <summary>The keel and both stems in one curved timber, and how far the stems stand up over the sheer.</summary>
		public static List<Vector3> Backbone(PieceBuilder b, ShipLines lines, float width, float deep, float bowUp = 0.15f, float sternUp = 0.15f, bool stern = true, Surface surface = Surface.Timber)
		{
			var path = new List<Vector3>();
			int bends = b.Fine ? 7 : b.Middling ? 5 : 3;
			Vector3 Middle(float t, float s)
			{
				Vector3 p = lines.At(t, s);
				return new Vector3(p.x, p.y, 0f);
			}
			if (stern)
			{
				if (sternUp > 0f) path.Add(Middle(-1f, 1f) + StructureMath.Unit(Middle(-1f, 1f) - Middle(-1f, 0.94f)) * sternUp);
				for (int i = 0; i < bends; i++) path.Add(Middle(-1f, 1f - i / (float)bends));
			}
			for (int i = 0; i <= bends; i++) path.Add(Middle(-1f + 2f * i / bends, 0f));
			for (int i = 1; i <= bends; i++) path.Add(Middle(1f, i / (float)bends));
			if (bowUp > 0f) path.Add(Middle(1f, 1f) + StructureMath.Unit(Middle(1f, 1f) - Middle(1f, 0.94f)) * bowUp);
			b.Use(surface);
			// Upright in the ship's own plane, so it never twists.
			var rings = new List<Vector3[]>();
			for (int k = 0; k < path.Count; k++)
			{
				Vector3 along = StructureMath.Unit(path[Math.Min(k + 1, path.Count - 1)] - path[Math.Max(k - 1, 0)]);
				var outward = new Vector3(along.y, -along.x, 0f);
				Vector3 o = path[k] + outward * deep, i = path[k] - outward * (deep * 0.6f);
				var half = new Vector3(0f, 0f, width * 0.5f);
				rings.Add(new[] { o - half, i - half, i + half, o + half });
			}
			Timber(b, rings);
			return path;
		}

		/// <summary>Bent frames inside the planking from one sheer to the other.</summary>
		public static void Ribs(PieceBuilder b, ShipLines lines, float from, float to, float spacing, float width, float deep, float inset, float s1 = 1f, Surface surface = Surface.Timber)
		{
			if (b.Level > 1) return;
			if (!b.Fine) spacing *= 2f;
			int count = Math.Max(1, (int)Math.Round((to - from) / spacing)), bends = b.Fine ? 6 : 3;
			b.Use(surface);
			for (int k = 0; k <= count; k++)
			{
				float x = from + (to - from) * k / count;
				float t = lines.Station(x, lines.SheerAt(x).y - 0.02f);
				Rib(b, lines, t, width, deep, inset, s1, s1, bends);
			}
		}

		/// <summary>One frame, up to a girth on each side.</summary>
		public static void Rib(PieceBuilder b, ShipLines lines, float t, float width, float deep, float inset, float left, float right, int bends = 6)
		{
			var rings = new List<Vector3[]>();
			for (int i = -bends; i <= bends; i++)
			{
				float side = i < 0 ? -1f : 1f, s = Math.Abs(i) / (float)bends * (i < 0 ? left : right);
				Vector3 p = lines.At(t, s), n = lines.Out(t, s);
				if (i == 0) n = new Vector3(0f, -1f, 0f);
				n.x = 0f;
				n = StructureMath.Unit(n);
				Vector3 o = p - n * inset, q = p - n * (inset + deep);
				if (i == 0) o.z = q.z = 0f;
				o.z = Math.Max(0f, o.z) * side;
				q.z = Math.Max(0f, q.z) * side;
				var half = new Vector3(width * 0.5f, 0f, 0f);
				rings.Add(new[] { o + half, q + half, q - half, o - half });
			}
			Timber(b, rings);
		}

		/// <summary>A rail or wale along both sides at a girth, pushed out from the skin.</summary>
		public static void Rail(PieceBuilder b, ShipLines lines, float s, float wide, float high, float push, float lift = 0f, float from = -1f, float to = 1f, int stations = 20, Surface surface = Surface.Timber)
		{
			float[] at = ShipLines.Stations(Along(b, stations), from, to);
			b.Use(surface);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, default, new Vector3(1f, 1f, side == 0 ? 1f : -1f));
				var rings = new List<Vector3[]>();
				foreach (float t in at)
				{
					Vector3 p = lines.At(t, s), n = lines.Out(t, s);
					n.y = 0f;
					n = StructureMath.Unit(n);
					Vector3 mid = p + n * push + new Vector3(0f, lift, 0f), up = new Vector3(0f, high * 0.5f, 0f);
					Vector3 inner = mid - n * (wide * 0.5f), outer = mid + n * (wide * 0.5f);
					inner.z = Math.Max(0f, inner.z);
					rings.Add(new[] { inner - up, inner + up, outer + up, outer - up });
				}
				Timber(b, rings);
				b.Pop();
			}
		}

		/// <summary>
		/// A deck from side to side at a height, planks running fore and aft. Its underside is drawn when somebody can see it.
		/// </summary>
		/// <param name="hole">A hatch: x from, x to, half width; nothing when both x are alike.</param>
		public static void Deck(PieceBuilder b, ShipLines lines, float x0, float x1, float y, float thick, Surface top = Surface.Planks, bool under = false, Vector3 hole = default, float inset = 0.04f, float each = 1.2f, Func<float, float> half = null)
		{
			if (half == null) half = x => lines.HalfAt(x, y);
			var cuts = new List<float>();
			int count = Math.Max(1, (int)Math.Round((x1 - x0) / (b.Fine ? each : each * 2.2f)));
			for (int i = 0; i <= count; i++) cuts.Add(x0 + (x1 - x0) * i / count);
			bool holed = hole.y > hole.x;
			if (holed)
			{
				cuts.RemoveAll(x => Math.Abs(x - hole.x) < 0.3f && x != x0 || Math.Abs(x - hole.y) < 0.3f && x != x1);
				cuts.Add(hole.x);
				cuts.Add(hole.y);
				cuts.Sort();
			}
			for (int i = 0; i < cuts.Count - 1; i++)
			{
				float a = cuts[i], c = cuts[i + 1], wa = Math.Max(0.02f, half(a) - inset), wc = Math.Max(0.02f, half(c) - inset);
				bool open = holed && a >= hole.x - 1e-3f && c <= hole.y + 1e-3f;
				for (int part = 0; part < (open ? 2 : 1); part++)
				{
					float la = open && part == 1 ? hole.z : -wa, lc = open && part == 1 ? hole.z : -wc, ra = open && part == 0 ? -hole.z : wa, rc = open && part == 0 ? -hole.z : wc;
					if (ra <= la || rc <= lc) continue;
					b.Use(top);
					b.Quad(new Vector3(a, y, la), new Vector3(a, y, ra), new Vector3(c, y, rc), new Vector3(c, y, lc), 0);
					if (under) b.Quad(new Vector3(a, y - thick, ra), new Vector3(a, y - thick, la), new Vector3(c, y - thick, lc), new Vector3(c, y - thick, rc), 0);
				}
			}
			if (holed)
			{
				b.Use(Surface.Timber);
				float h = hole.z, lip = 0.03f;
				b.Box(hole.x - 0.08f, y - thick - 0.04f, -h - 0.08f, hole.x, y + lip, h + 0.08f, 0.01f, 2);
				b.Box(hole.y, y - thick - 0.04f, -h - 0.08f, hole.y + 0.08f, y + lip, h + 0.08f, 0.01f, 2);
				b.Box(hole.x, y - thick - 0.04f, -h - 0.08f, hole.y, y + lip, -h, 0.01f, 0);
				b.Box(hole.x, y - thick - 0.04f, h, hole.y, y + lip, h + 0.08f, 0.01f, 0);
			}
		}

		/// <summary>A bench or beam from side to side.</summary>
		public static void Thwart(PieceBuilder b, ShipLines lines, float x, float y, float wide, float thick, float inset = 0.03f)
		{
			float half = Math.Min(lines.HalfAt(x - wide * 0.5f, y - thick), lines.HalfAt(x + wide * 0.5f, y - thick)) - inset;
			b.Box(x - wide * 0.5f, y - thick, -half, x + wide * 0.5f, y, half, 0.01f, 2);
		}

		/// <summary>
		/// Upper works that stand on the sheer and follow it: the sides of a castle or a high stern, leaning in as they rise.
		/// </summary>
		/// <param name="top">The height of their upper edge at an x.</param>
		/// <param name="from">The height they start at when lower ones already stand there.</param>
		public static void Works(PieceBuilder b, ShipLines lines, float t0, float t1, Func<float, float> top, float inward, float thick, Surface outside, Surface inside, int stations = 10, float from = float.NegativeInfinity)
		{
			float[] at = ShipLines.Stations(Along(b, stations), t0, t1);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, default, new Vector3(1f, 1f, side == 0 ? 1f : -1f));
				var outer = new Vector3[at.Length, 2];
				var inner = new Vector3[at.Length, 2];
				var cap = new Vector3[at.Length, 2];
				for (int i = 0; i < at.Length; i++)
				{
					Vector3 p = lines.At(at[i], 1f), n = lines.Out(at[i], 0.98f);
					n.y = 0f;
					n = StructureMath.Unit(n);
					float high = top(p.x);
					Vector3 h = new Vector3(p.x, high, Math.Max(0.05f, p.z - inward * (high - p.y)));
					if (from > p.y) p = new Vector3(p.x, from, Math.Max(0.05f, p.z - inward * (from - p.y)));
					outer[i, 0] = p;
					outer[i, 1] = h;
					Vector3 pi = p - n * thick, hi = h - n * thick;
					pi.z = Math.Max(0.01f, pi.z);
					hi.z = Math.Max(0.01f, hi.z);
					inner[at.Length - 1 - i, 0] = pi;
					inner[at.Length - 1 - i, 1] = hi;
					cap[i, 0] = h;
					cap[i, 1] = hi;
				}
				b.Use(outside);
				b.Net(outer);
				b.Net(cap);
				b.Use(inside);
				b.Net(inner);
				b.Pop();
			}
		}

		/// <summary>
		/// A wall of planks across the ship with an open doorway 0.9 m wide in it, or none when the door's height is 0.
		/// </summary>
		public static void Bulkhead(PieceBuilder b, float x, float y0, float y1, float half0, float half1, float door, float doorAt = 0f, float thick = 0.08f, Surface surface = Surface.Planks, bool solid = true)
		{
			float l = doorAt - 0.45f, r = doorAt + 0.45f, head = y0 + door;
			b.Use(surface);
			void Part(float z0, float z1, float low0, float low1, float ya, float yb)
			{
				var corners = new[]
				{
					new Vector3(x - thick * 0.5f, ya, z0), new Vector3(x + thick * 0.5f, ya, z0), new Vector3(x - thick * 0.5f, yb, low0), new Vector3(x + thick * 0.5f, yb, low0),
					new Vector3(x - thick * 0.5f, ya, z1), new Vector3(x + thick * 0.5f, ya, z1), new Vector3(x - thick * 0.5f, yb, low1), new Vector3(x + thick * 0.5f, yb, low1),
				};
				b.Hexa(corners, 0f, 2, PieceBuilder.Faces.None, false);
			}
			if (door <= 0f)
			{
				Part(-half0, half0, -half1, half1, y0, y1);
				if (solid) b.SolidBetween(x - 0.08f, y0, -half0, x + 0.08f, y1, half0);
				return;
			}
			Part(-half0, l, -half1, l, y0, y1);
			Part(r, half0, r, half1, y0, y1);
			Part(l, r, l, r, head, y1);
			b.Use(Surface.Timber);
			for (int k = 0; k < 2; k++) b.Box(x - thick, y0, (k == 0 ? l : r) - 0.05f, x + thick, head, (k == 0 ? l : r) + 0.05f, 0.012f, 1);
			b.Box(x - thick, head - 0.03f, l - 0.09f, x + thick, head + 0.09f, r + 0.09f, 0.012f, 2);
			if (!solid) return;
			b.SolidBetween(x - 0.08f, y0, -half0, x + 0.08f, y1, l);
			b.SolidBetween(x - 0.08f, y0, r, x + 0.08f, y1, half0);
			b.SolidBetween(x - 0.08f, head, l, x + 0.08f, y1, r);
		}

		/// <summary>A railing between points: posts, a hand rail and a rail below it. Its top is <paramref name="high"/> over the points.</summary>
		public static void Railing(PieceBuilder b, IList<Vector3> path, float high = 0.95f, float spacing = 0.8f, bool turned = true, bool solid = true)
		{
			b.Use(Surface.Timber);
			var up = new Vector3(0f, 1f, 0f);
			for (int i = 0; i < path.Count - 1; i++)
			{
				Vector3 a = path[i], c = path[i + 1];
				float length = StructureMath.Length(c - a);
				if (length < 0.05f) continue;
				b.Beam(a + up * (high - 0.04f), c + up * (high - 0.04f), 0.11f, 0.08f, up, 0.02f);
				if (b.Middling) b.Beam(a + up * 0.12f, c + up * 0.12f, 0.07f, 0.06f, up, 0.012f);
				int posts = Math.Max(1, (int)Math.Round(length / (b.Fine ? spacing * 0.34f : spacing)));
				for (int k = i == 0 ? 0 : 1; k <= posts; k++)
				{
					Vector3 p = a + (c - a) * (k / (float)posts);
					bool strong = k == 0 || k == posts;
					if (strong || !b.Fine || !turned) b.Box(p.x - 0.045f, p.y, p.z - 0.045f, p.x + 0.045f, p.y + high, p.z + 0.045f, 0.01f, 1);
					else b.Lathe(p, new[] { new Vector2(0.022f, 0.14f), new Vector2(0.042f, 0.30f), new Vector2(0.018f, 0.52f), new Vector2(0.026f, high - 0.07f) }, 6);
				}
				if (!solid) continue;
				Vector3 mid = (a + c) * 0.5f + up * (high * 0.5f);
				b.Solid(mid, new Vector3(StructureMath.Length(new Vector3(c.x - a.x, 0f, c.z - a.z)), high, 0.1f), 0f, StructureMath.YawAlong(c - a));
			}
		}

		/// <summary>The solid of a deck: a few boxes that keep inside the skin.</summary>
		public static void DeckSolid(PieceBuilder b, ShipLines lines, float x0, float x1, float y, float thick = 0.2f, Vector3 hole = default, float each = 1.6f, Func<float, float> width = null)
		{
			if (width == null) width = x => lines.HalfAt(x, y);
			void Part(float a, float c, bool open)
			{
				if (c - a < 0.05f) return;
				int count = Math.Max(1, (int)Math.Round((c - a) / each));
				for (int i = 0; i < count; i++)
				{
					float l = a + (c - a) * i / count, r = a + (c - a) * (i + 1) / count, half = Math.Max(width(l), width(r));
					if (half < 0.1f) continue;
					if (!open) b.SolidBetween(l, y - thick, -half, r, y, half);
					else
					{
						b.SolidBetween(l, y - thick, -half, r, y, -hole.z);
						b.SolidBetween(l, y - thick, hole.z, r, y, half);
					}
				}
			}
			if (hole.y <= hole.x)
			{
				Part(x0, x1, false);
				return;
			}
			Part(x0, hole.x, false);
			Part(hole.x, hole.y, true);
			Part(hole.y, x1, false);
		}

		/// <summary>Upright boxes along both sides between two heights: what keeps a body in, or out. The lines at a height are followed by chords.</summary>
		public static void SideSolid(PieceBuilder b, ShipLines lines, float y0, float y1, float at, int chords = 8, float thick = 0.16f, float from = -1f, float to = 1f, Func<float, float> top = null)
		{
			float[] stations = ShipLines.Stations(chords, from, to);
			for (int i = 0; i < chords; i++)
			{
				Vector3 a = lines.At(stations[i], lines.Girth(stations[i], at)), c = lines.At(stations[i + 1], lines.Girth(stations[i + 1], at));
				float dx = c.x - a.x, dz = c.z - a.z, length = (float)Math.Sqrt(dx * dx + dz * dz);
				if (length < 0.05f) continue;
				float yaw = StructureMath.YawAlong(new Vector3(dx, 0f, dz)), high = top != null ? Math.Max(top(stations[i]), top(stations[i + 1])) : y1;
				var mid = new Vector3((a.x + c.x) * 0.5f, (y0 + high) * 0.5f, (a.z + c.z) * 0.5f);
				b.Solid(mid, new Vector3(length + 0.04f, high - y0, thick), 0f, yaw);
				b.Solid(new Vector3(mid.x, mid.y, -mid.z), new Vector3(length + 0.04f, high - y0, thick), 0f, -yaw);
			}
		}

		/// <summary>
		/// What the sea leaves of a planking: every strake in runs with gaps, more of them the higher up, and broken ends.
		/// </summary>
		/// <param name="whole">How much is left at a station and girth, 0 to 1: a plank stays where it is above a throw of the dice.</param>
		public static void Torn(PieceBuilder b, ShipLines lines, int strakes, float thick, Func<float, float, int, float> whole, Surface surface, int stations = 22, int seed = 0)
		{
			float[] at = ShipLines.Stations(Along(b, stations));
			int step = b.Fine ? 1 : 2;
			b.Use(surface);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, default, new Vector3(1f, 1f, side == 0 ? 1f : -1f));
				for (int k = 0; k < strakes; k += step)
				{
					float sa = k / (float)strakes, sc = Math.Min(1f, (k + step) / (float)strakes);
					int start = -1;
					for (int i = 0; i < at.Length; i++)
					{
						// The dice lie by place, not by level, so the holes stay where they are from afar.
						float dice = PieceBuilder.Noise(new Vector3(at[i] * lines.Length * 0.42f, (k - k % 2) * 0.61f + side * 17.3f, 3.1f), seed);
						bool there = whole(at[i], (sa + sc) * 0.5f, side) > dice;
						if (there && start < 0) start = i;
						if ((!there || i == at.Length - 1) && start >= 0)
						{
							int end = there ? i : i - 1;
							if (end - start >= 1)
							{
								var low = new List<Vector3>();
								var high = new List<Vector3>();
								for (int j = start; j <= end; j++)
								{
									float ta = at[j], tc = at[j];
									// Ends broken off askew.
									if (j == start && start > 0) ta += (at[j + 1] - at[j]) * 0.45f;
									if (j == end && end < at.Length - 1) tc -= (at[j] - at[j - 1]) * 0.45f;
									low.Add(lines.At(ta, sa) + lines.Out(ta, sa) * (thick * 0.4f));
									high.Add(lines.At(tc, sc));
								}
								b.Plank(low, high, thick);
							}
							start = -1;
						}
					}
				}
				b.Pop();
			}
		}
	}
}
