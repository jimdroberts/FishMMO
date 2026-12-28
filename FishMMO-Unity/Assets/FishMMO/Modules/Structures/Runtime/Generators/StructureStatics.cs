using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// What of a building would stay up: a piece stands when what carries it from below lies round its middle, a small one also
	/// when it is fixed to the side of something that stands, and several that hold on to one another stand together when the
	/// whole of them is carried like that. A beam with one end in the air, a slice of a roof on a single post, or a floor along
	/// one wall does not.
	/// </summary>
	internal sealed class StructureStatics
	{
		/// <summary>How far pieces may be apart and still touch.</summary>
		private const float Reach = 0.06f;

		/// <summary>How far outside its carriers the middle of something may lie: joints hold a little.</summary>
		private const float Slack = 0.2f;

		/// <summary>How far a broken edge reaches out over what carries the rest.</summary>
		private const float Overhang = 2.2f;

		private struct Contact
		{
			public int Other;
			public float X0, X1, Z0, Z1;

			/// <summary>True when the other one bears it from below, and when it holds it from the side or above.</summary>
			public bool Below, Side;
		}

		private readonly int count;
		private readonly Vector3[] low, high;
		private readonly List<Contact>[] contacts;
		private readonly bool[] solid, stands, gone;
		private readonly Queue<int> open = new Queue<int>();

		/// <summary>For every piece whether it stays up.</summary>
		/// <param name="anchor">What reaches down to this height stands by itself.</param>
		public static bool[] Stands(IList<StructurePiece> pieces, Func<StructurePiece, PieceModel> models, Func<Vector3, float> anchor)
		{
			var statics = new StructureStatics(pieces, models);
			statics.Settle(anchor);
			return statics.stands;
		}

		private StructureStatics(IList<StructurePiece> pieces, Func<StructurePiece, PieceModel> models)
		{
			count = pieces.Count;
			low = new Vector3[count];
			high = new Vector3[count];
			contacts = new List<Contact>[count];
			solid = new bool[count];
			stands = new bool[count];
			gone = new bool[count];
			var placed = new StructureProbe.Placed[count];
			var bins = new Dictionary<(int, int), List<int>>();
			var met = new HashSet<long>();
			for (int i = 0; i < count; i++)
			{
				contacts[i] = new List<Contact>();
				PieceModel model = models(pieces[i]);
				if (model == null || model.Empty) continue;
				solid[i] = true;
				placed[i] = StructureProbe.Place(model, pieces[i]);
				low[i] = placed[i].Low;
				high[i] = placed[i].High;
				met.Clear();
				for (int x = Bin(low[i].x - Reach); x <= Bin(high[i].x + Reach); x++)
				{
					for (int z = Bin(low[i].z - Reach); z <= Bin(high[i].z + Reach); z++)
					{
						if (!bins.TryGetValue((x, z), out List<int> list)) bins[(x, z)] = list = new List<int>();
						foreach (int k in list)
						{
							if (!met.Add(k) || !StructureProbe.Touch(placed[i], placed[k], Reach)) continue;
							contacts[i].Add(Meet(i, k));
							contacts[k].Add(Meet(k, i));
						}
						list.Add(i);
					}
				}
			}
		}

		private static int Bin(float v) => (int)Math.Floor(v * 0.5f);

		private Contact Meet(int i, int k)
		{
			float y0 = Math.Max(low[i].y, low[k].y), y1 = Math.Min(high[i].y, high[k].y), tall = high[i].y - low[i].y;
			return new Contact
			{
				Other = k,
				X0 = Math.Max(low[i].x, low[k].x), X1 = Math.Min(high[i].x, high[k].x), Z0 = Math.Max(low[i].z, low[k].z), Z1 = Math.Min(high[i].z, high[k].z),
				Below = (y0 + y1) * 0.5f <= low[i].y + 0.3f + tall * 0.2f && low[k].y < low[i].y + 0.1f,
				Side = y1 - y0 >= tall * 0.3f || high[k].y > high[i].y,
			};
		}

		private Vector3 Middle(int i) => (low[i] + high[i]) * 0.5f;

		private void Settle(Func<Vector3, float> anchor)
		{
			for (int i = 0; i < count; i++)
			{
				if (!solid[i]) stands[i] = true;
				else if (low[i].y <= anchor(Middle(i)) + 0.05f) Hold(i);
			}
			do Spread();
			while (Together());
		}

		private void Hold(int i)
		{
			stands[i] = true;
			open.Enqueue(i);
		}

		/// <summary>Goes up from what stands to what it carries by itself.</summary>
		private void Spread()
		{
			while (open.Count > 0)
			{
				foreach (Contact contact in contacts[open.Dequeue()])
				{
					int i = contact.Other;
					if (!stands[i] && !gone[i] && Carried(i)) Hold(i);
				}
			}
		}

		private readonly List<Vector2> feet = new List<Vector2>();

		private bool Carried(int i)
		{
			Vector3 middle = Middle(i), size = high[i] - low[i];
			bool small = size.y <= 1.7f && Math.Max(size.x, size.z) <= 2.7f;
			feet.Clear();
			foreach (Contact contact in contacts[i])
			{
				if (!stands[contact.Other]) continue;
				if (contact.Below) Corners(contact);
				else if (small && contact.Side)
				{
					float dx = Math.Max(0f, Math.Max(contact.X0 - middle.x, middle.x - contact.X1)), dz = Math.Max(0f, Math.Max(contact.Z0 - middle.z, middle.z - contact.Z1));
					if (dx * dx + dz * dz < 0.8f * 0.8f) return true;
				}
			}
			return feet.Count > 0 && Outside(Hull(feet), new Vector2(middle.x, middle.z)) <= Slack;
		}

		private void Corners(in Contact contact)
		{
			feet.Add(new Vector2(contact.X0, contact.Z0));
			feet.Add(new Vector2(contact.X1, contact.Z0));
			feet.Add(new Vector2(contact.X0, contact.Z1));
			feet.Add(new Vector2(contact.X1, contact.Z1));
		}

		/// <summary>Tries what is left in groups that hold on to one another; true when any group stands.</summary>
		private bool Together()
		{
			bool any = false;
			var seen = new bool[count];
			var group = new List<int>();
			for (int first = 0; first < count; first++)
			{
				if (seen[first] || stands[first] || gone[first]) continue;
				group.Clear();
				group.Add(first);
				seen[first] = true;
				for (int at = 0; at < group.Count; at++)
				{
					foreach (Contact contact in contacts[group[at]])
					{
						int k = contact.Other;
						if (seen[k] || stands[k] || gone[k]) continue;
						seen[k] = true;
						group.Add(k);
					}
				}
				any |= Group(group);
			}
			return any;
		}

		private bool Group(List<int> group)
		{
			feet.Clear();
			float x = 0f, z = 0f, weight = 0f;
			foreach (int i in group)
			{
				foreach (Contact contact in contacts[i])
				{
					if (stands[contact.Other] && contact.Below) Corners(contact);
				}
				Vector3 middle = Middle(i), size = high[i] - low[i];
				float own = 0.05f + size.x * size.y * size.z;
				x += middle.x * own;
				z += middle.z * own;
				weight += own;
			}
			if (feet.Count == 0)
			{
				foreach (int i in group) gone[i] = true;
				return false;
			}
			List<Vector2> hull = Hull(feet);
			// What reaches out too far breaks off first; the rest is weighed again next time round.
			bool broke = false;
			foreach (int i in group)
			{
				Vector3 middle = Middle(i);
				if (Outside(hull, new Vector2(middle.x, middle.z)) <= Overhang) continue;
				gone[i] = true;
				broke = true;
			}
			if (broke) return true;
			if (Outside(hull, new Vector2(x / weight, z / weight)) > Slack)
			{
				foreach (int i in group) gone[i] = true;
				return false;
			}
			foreach (int i in group) Hold(i);
			return true;
		}

		// ── Shapes on the ground ──

		private static List<Vector2> Hull(List<Vector2> points)
		{
			var sorted = new List<Vector2>(points);
			sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
			var hull = new List<Vector2>();
			for (int pass = 0; pass < 2; pass++)
			{
				int from = hull.Count;
				foreach (Vector2 p in sorted)
				{
					while (hull.Count >= from + 2 && Turn(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 1e-6f) hull.RemoveAt(hull.Count - 1);
					hull.Add(p);
				}
				hull.RemoveAt(hull.Count - 1);
				sorted.Reverse();
			}
			if (hull.Count == 0) hull.Add(sorted[0]);
			return hull;
		}

		private static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

		/// <summary>How far a point lies outside a hull; 0 inside.</summary>
		private static float Outside(List<Vector2> hull, Vector2 p)
		{
			bool inside = hull.Count > 2;
			float best = float.MaxValue;
			for (int i = 0; i < hull.Count; i++)
			{
				Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
				if (Turn(a, b, p) < 0f) inside = false;
				float ex = b.x - a.x, ey = b.y - a.y, length = ex * ex + ey * ey;
				float t = length < 1e-9f ? 0f : Math.Min(1f, Math.Max(0f, ((p.x - a.x) * ex + (p.y - a.y) * ey) / length));
				float dx = p.x - a.x - ex * t, dy = p.y - a.y - ey * t;
				best = Math.Min(best, dx * dx + dy * dy);
			}
			return inside ? 0f : (float)Math.Sqrt(best);
		}
	}
}
