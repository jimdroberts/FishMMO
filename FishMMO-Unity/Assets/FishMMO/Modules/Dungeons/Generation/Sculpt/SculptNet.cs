using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Draws a skin over a <see cref="SculptField"/>: one point in every cube of a net the skin runs through, joined to the
	/// points beside it, and at every way out of the space sewn onto the exact line of what is there.
	/// </summary>
	/// <remarks>
	/// The net's cubes lie with their middles on the sides of cells and on storeys' floors, not between: so a floor has its
	/// points exactly at a doorway, at the first step of a flight and at the brink of a ledge.
	/// </remarks>
	internal sealed partial class SculptNet
	{
		/// <summary>Cubes to a cell: near by, and from afar and underfoot.</summary>
		private const int Fine = 8, Coarse = 4;
		private const float Size = DungeonPlan.CellSize, Half = Size * 0.5f, Storey = DungeonPlan.StoreyHeight, W = DungeonMesher.HalfWall;

		/// <summary>How many cells more than its own a block is worked out with where another comes after it, near by and from afar, so that both have the same skin where they meet.</summary>
		private const int FineMargin = 0, CoarseMargin = 1;
		/// <summary>Where blocks meet: in the middle of a cell, and so high over a storey's floor, where few floors and roofs end.</summary>
		private const float CutAt = 3.1f;
		/// <summary>How far, in metres, what is walked on may lie off the finest it could be: a body notices no more than a skin's thickness.</summary>
		private const float SolidOff = 0.04f;
		/// <summary>The same for walls and roofs.</summary>
		private const float SideOff = 0.13f;
		/// <summary>The same where nobody gets to but by falling past.</summary>
		private const float FarOff = 1.4f;
		/// <summary>What is seen from the other end of a great chamber may lie so far off, in metres.</summary>
		private const float DistantOff = 0.8f;

		/// <summary>What a net is thinned for: to be seen, to be seen from very far away, to be walked on.</summary>
		private enum Thin : byte
		{
			Seen,
			Distant,
			Solid,
		}

		private readonly SculptField field;
		/// <summary>The lowest cell of the net, and how many it spans each way.</summary>
		private readonly Cell origin, span;
		/// <summary>What of it is its own to give.</summary>
		private readonly Vector3 cutLow, cutHigh;
		private readonly bool cut;
		private readonly int n, countX, countY, countZ;
		private readonly float step;
		private readonly Vector3 low;
		private readonly float[] number;
		/// <summary>The lines of the net that are left out, a bit for each way: they lie in the plane of an end.</summary>
		private readonly byte[] left;
		private readonly bool[] mine;
		/// <summary>In the same bits: the line of the net that goes up from there comes out of the ground one stands on.</summary>
		private const byte Ground_ = 8;
		private readonly int[] point;
		/// <summary>Where the ground is on an upright line of the net, once it has been looked for; 0 before.</summary>
		private readonly float[] ground;
		private readonly List<Vector3> points = new List<Vector3>();
		private readonly List<int> corners = new List<int>();
		/// <summary>The points round the ways out: whatever is done to a skin's looks, they stay where they are.</summary>
		private bool[] sewn = new bool[0];
		private readonly List<string> faults;

		/// <summary>
		/// The work of one skin in steps of a few milliseconds, for a browser, which has no other thread. The last thing done is
		/// the skin itself, handed to <paramref name="done"/>.
		/// </summary>
		/// <param name="from">The block of cells it is to give, up to before <paramref name="to"/>.</param>
		public static IEnumerator<int> Steps(SculptField field, Cell from, Cell to, SkinParts parts, Action<SculptSkin> done)
		{
			var skin = new SculptSkin { Space = field.Space, Kit = field.Kit };
			Cell end = field.Low.Offset(field.CountX, field.CountY, field.CountZ);
			if (to.X <= field.Low.X || to.Y <= field.Low.Y || to.Z <= field.Low.Z || from.X >= end.X || from.Y >= end.Y || from.Z >= end.Z)
			{
				// A block of the same space that has no cells of this kit. Where one ends right beside it, that one gives all of the edge.
				skin.SolidPositions = Array.Empty<Vector3>();
				skin.SolidTriangles = Array.Empty<int>();
				done(skin);
				yield break;
			}
			if ((parts & (SkinParts.Solid | SkinParts.Far | SkinParts.Distant)) != 0)
			{
				var coarse = new SculptNet(field, Coarse, skin.Faults, from, to);
				for (int k = 0; k < coarse.countZ; k++)
				{
					coarse.Measure(k, 0.78f);
					yield return 0;
				}
				coarse.Close();
				coarse.Draw();
				// Each is thinned from the same net, not from what the one before leaves of it.
				Vector3[] full = parts != SkinParts.Solid && parts != SkinParts.Far && parts != SkinParts.Distant ? coarse.points.ToArray() : null;
				int[] order = full != null ? coarse.corners.ToArray() : null;
				void Whole()
				{
					if (full != null)
					{
						coarse.points.Clear();
						coarse.points.AddRange(full);
						coarse.corners.Clear();
						coarse.corners.AddRange(order);
					}
				}
				if ((parts & SkinParts.Solid) != 0)
				{
					coarse.Lighten(SolidOff, Thin.Solid);
					coarse.Solid(skin);
				}
				if ((parts & SkinParts.Far) != 0)
				{
					yield return 0;
					Whole();
					coarse.Lighten(0.07f);
					skin.Far = coarse.Trim(coarse.Dress(), DistantOff);
				}
				if ((parts & SkinParts.Distant) != 0)
				{
					yield return 0;
					Whole();
					coarse.Lighten(DistantOff, Thin.Distant);
					skin.Distant = coarse.Trim(coarse.Dress(), DistantOff);
				}
				yield return 0;
			}
			if ((parts & SkinParts.Near) != 0)
			{
				var fine = new SculptNet(field, Fine, skin.Faults, from, to);
				for (int k = 0; k < fine.countZ; k++)
				{
					fine.Measure(k, 0.52f);
					yield return 0;
				}
				fine.Close();
				fine.Draw();
				yield return 0;
				fine.Lighten(0.03f);
				skin.Near = fine.Trim(fine.Dress());
				yield return 0;
			}
			done(skin);
		}

		public static SculptSkin Skin(SculptField field, Cell from, Cell to, SkinParts parts)
		{
			SculptSkin made = null;
			IEnumerator<int> work = Steps(field, from, to, parts, skin => made = skin);
			while (work.MoveNext())
			{
			}
			return made;
		}

		private SculptNet(SculptField field, int n, List<string> faults, Cell from, Cell to)
		{
			int margin = n == Fine ? FineMargin : CoarseMargin;
			Cell end = field.Low.Offset(field.CountX, field.CountY, field.CountZ);
			// Where the space ends it ends as well; elsewhere half a cell over its own.
			cutLow = new Vector3(from.X <= field.Low.X ? float.MinValue : from.X * Size + Half, from.Y <= field.Low.Y ? float.MinValue : from.Y * Storey + CutAt, from.Z <= field.Low.Z ? float.MinValue : from.Z * Size + Half);
			cutHigh = new Vector3(to.X >= end.X ? float.MaxValue : to.X * Size + Half, to.Y >= end.Y ? float.MaxValue : to.Y * Storey + CutAt, to.Z >= end.Z ? float.MaxValue : to.Z * Size + Half);
			cut = cutLow != new Vector3(float.MinValue, float.MinValue, float.MinValue) || cutHigh != new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
			Cell least = from.Offset(-margin, -margin, -margin), most = to.Offset(1 + margin, 1 + margin, 1 + margin);
			field.Hold(ref least, ref most);
			origin = new Cell(Math.Max(field.Low.X, least.X), Math.Max(field.Low.Y, least.Y), Math.Max(field.Low.Z, least.Z));
			span = new Cell(Math.Min(end.X, most.X) - origin.X, Math.Min(end.Y, most.Y) - origin.Y, Math.Min(end.Z, most.Z) - origin.Z);
			this.field = field;
			this.n = n;
			this.faults = faults;
			step = Size / n;
			low = new Vector3(origin.X * Size, origin.Y * Storey, origin.Z * Size);
			countX = span.X * n + 2;
			countY = span.Y * n + 2;
			countZ = span.Z * n + 2;
			number = new float[countX * countY * countZ];
			left = new byte[number.Length];
			mine = new bool[number.Length];
			point = new int[number.Length];
			ground = new float[number.Length];
		}

		// Sample 1 lies half a step past the lowest corner of the block, sample 0 half a step before it. Cube i has its middle i
		// steps from that corner, and the samples i and i + 1 at its ends.
		private int At(int i, int j, int k) => (k * countX + i) * countY + j;
		private float X(int i) => low.x + (i - 0.5f) * step;
		private float Y(int j) => low.y + (j - 0.5f) * step;
		private float Z(int k) => low.z + (k - 0.5f) * step;

		private void Draw()
		{
			List<Rim> rims = Ends();
			Place();
			Join();
			foreach (Rim rim in rims)
			{
				Sew(rim);
			}
		}

		// ── The numbers ───────────────────────────────────────────────

		private static int Floor(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

		/// <summary>One upright slice of samples.</summary>
		private void Measure(int k, float collar)
		{
			field.Collar = collar;
			var posts = new SculptField.Post[3];
			// The side of each of them that this column lies on, or -1 for its own.
			var sides = new[] { -1, -1, -1 };
			int cz = origin.Z + Floor(k - 1, n), inZ = (k - 1 + n) % n;
			for (int i = 0; i < countX; i++)
			{
				int cx = origin.X + Floor(i - 1, n), inX = (i - 1 + n) % n, count = 0;
				bool home = field.Has(cx, cz);
				if (home)
				{
					sides[count] = -1;
					field.Prepare(X(i), Z(k), cx, cz, out posts[count++]);
				}
				// Beyond a cell's side it is still that cell which says how deep in the rock a place is.
				int bx = inX == 0 ? cx - 1 : inX == n - 1 ? cx + 1 : cx, bz = inZ == 0 ? cz - 1 : inZ == n - 1 ? cz + 1 : cz;
				if (bx != cx && field.Has(bx, cz))
				{
					sides[count] = bx < cx ? 1 : 3;
					field.Prepare(X(i), Z(k), bx, cz, out posts[count++]);
				}
				if (bz != cz && field.Has(cx, bz))
				{
					sides[count] = bz < cz ? 0 : 2;
					field.Prepare(X(i), Z(k), cx, bz, out posts[count++]);
				}
				int column = At(i, 0, k), last = -1;
				bool own = false;
				int by = 0;
				for (int j = 0; j < countY;)
				{
					// The same all through a storey: which cell says how deep a place is.
					int storey = origin.Y + Floor(j - 1, n), end = Math.Min(countY, (storey - origin.Y + 1) * n + 1);
					own = home && (field.Owns(new Cell(cx, storey, cz)) || field.Sky && field.Under(new Cell(cx, storey, cz)));
					by = own ? 1 : 0;
					for (int p = home ? 1 : 0; p < count && !own; p++)
					{
						by |= field.Owns(new Cell(posts[p].Cx, storey, posts[p].Cz)) ? 1 << p : 0;
					}
					int foot = j;
					for (int s = j; s < end; s++)
					{
						mine[column + s] = own;
					}
					last = -1;
					while (j < end)
					{
						number[column + j] = Value(posts, count, by, Y(j));
						if (last >= 0 && j - last > 1)
						{
							float a = number[column + last], b = number[column + j];
							// Between two places far from any rock's face there is none; where one comes nearer than was thought, all of it is looked at.
							bool sure = a > 0f == b > 0f && Mathf.Abs(b) > 0.45f;
							for (int s = last + 1; s < j; s++)
							{
								number[column + s] = sure ? a + (b - a) * (s - last) / (j - last) : Value(posts, count, by, Y(s));
							}
						}
						last = j;
						int far = (int)((Mathf.Abs(number[column + j]) - 0.6f) / (step * 1.4f));
						j = j + 1 >= end ? end : Math.Min(end - 1, j + Math.Max(1, far));
					}
					// However far a wall is worn back, it never goes through into the rock beside it, nor into another space behind it: nobody draws what is hollow there.
					bool shut = !own && by != 0;
					if (shut && field.Plan[new Cell(cx, storey, cz)].Use != CellUse.Empty)
					{
						for (int p = 0; p < count && shut; p++)
						{
							shut = (by & 1 << p) == 0 || sides[p] >= 0 && field.Plan[new Cell(posts[p].Cx, storey, posts[p].Cz)][sides[p]] == EdgeKind.Wall;
						}
					}
					if (shut)
					{
						for (int s = foot; s < end; s++)
						{
							number[column + s] = Math.Min(number[column + s], -0.1f);
						}
					}
				}
				for (int j = 1; j < countY; j++)
				{
					int at = column + j;
					if (mine[at] && number[at] > 0f && number[at - 1] <= 0f && Mathf.Abs(field.Lies(posts[0], Y(j)) - Y(j) + step * 0.5f) < step * 0.5f + 0.35f)
					{
						left[at - 1] |= Ground_;
					}
				}
			}
		}

		/// <summary>The number at a height, of the places round it that count there, a bit for each; of the first when none does.</summary>
		private float Value(SculptField.Post[] posts, int count, int by, float y)
		{
			float best = -1f;
			if (by == 0)
			{
				best = count > 0 ? field.At(posts[0], y) : -1f;
			}
			else
			{
				bool any = false;
				for (int p = 0; p < count; p++)
				{
					if ((by & 1 << p) != 0)
					{
						float there = field.At(posts[p], y);
						best = !any || there > best ? there : best;
						any = true;
					}
				}
			}
			// Never quite nothing: then no line of the net is cut at its very end.
			return best > 0f ? Mathf.Clamp(best, 0.004f, 4f) : Mathf.Clamp(best, -4f, -0.004f);
		}

		/// <summary>Whether a way out lies inside what is worked out here, and not in a cell at the edge of that, where only a part of it would be found.</summary>
		private bool Holds(in SculptField.Mouth mouth)
		{
			Cell c = mouth.Cell;
			return Held(c.X, origin.X, span.X, cutLow.x, cutHigh.x) && Held(c.Y, origin.Y, span.Y, cutLow.y, cutHigh.y) && Held(c.Z, origin.Z, span.Z, cutLow.z, cutHigh.z);

			static bool Held(int at, int from, int count, float low, float high) => (low == float.MinValue ? at >= from : at > from) && (high == float.MaxValue ? at < from + count : at < from + count - 1);
		}

		/// <summary>Beyond a way out it is as it is in its plane: what is there is not this skin's to say.</summary>
		private void Close()
		{
			foreach (SculptField.Mouth mouth in field.Mouths)
			{
				if (!mouth.Ends || !Holds(mouth) || mouth.Side < 0 || field.Owns(mouth.Cell.Step(mouth.Side)))
				{
					continue;
				}
				bool alongX = (mouth.Side & 1) == 0, ahead = mouth.Side < 2;
				int x = (mouth.Cell.X - origin.X) * n, y = (mouth.Cell.Y - origin.Y) * n, z = (mouth.Cell.Z - origin.Z) * n;
				// The highest plane is the broken roof's, where there is one.
				int high = field.Mouths.Exists(m => m.Kind == SculptField.MouthKind.Shaft_ && m.Cell == mouth.Cell) ? n - 1 : n;
				for (int u = 1; u <= n; u++)
				{
					int i = alongX ? x + u : x + (ahead ? n : 1), k = alongX ? z + (ahead ? n : 1) : z + u, way = ahead ? 1 : -1;
					int from = At(i, y + 1, k), to = alongX ? At(i, y + 1, k + way) : At(i + way, y + 1, k);
					Array.Copy(number, from, number, to, high);
				}
			}
		}

		// ── The points ────────────────────────────────────────────────

		private void Place()
		{
			for (int i = 0; i < point.Length; i++)
			{
				point[i] = -1;
			}
			for (int k = 0; k < countZ - 1; k++)
			{
				for (int i = 0; i < countX - 1; i++)
				{
					int a = At(i, 0, k), b = At(i + 1, 0, k), c = At(i, 0, k + 1), d = At(i + 1, 0, k + 1);
					for (int j = 0; j < countY - 1; j++, a++, b++, c++, d++)
					{
						bool open = number[a] > 0f;
						if (number[b] > 0f == open && number[c] > 0f == open && number[d] > 0f == open && number[a + 1] > 0f == open && number[b + 1] > 0f == open && number[c + 1] > 0f == open && number[d + 1] > 0f == open)
						{
							continue;
						}
						point[a] = points.Count;
						points.Add(Middle(X(i), Y(j), Z(k), a, b, c, d));
					}
				}
			}
		}

		/// <summary>
		/// Where in a cube its point lies: as high as the ground or roof in it, as far along as the wall. So a wall's foot is an
		/// edge, and not a slope one could climb.
		/// </summary>
		private Vector3 Middle(float x, float y, float z, int a, int b, int c, int d)
		{
			Vector3 up = Vector3.zero, on = Vector3.zero;
			int ups = 0, ons = 0, floors = 0, grounds = 0;
			// What lies wholly in cells of others is not drawn, and must not draw a point over to them.
			bool all = false;
			void Up(int at, float px, float pz)
			{
				float p = number[at], q = number[at + 1];
				if (p > 0f != q > 0f && (all || mine[p > 0f ? at : at + 1]))
				{
					ups++;
					floors += q > 0f ? 1 : -1;
					grounds += (left[at] & Ground_) != 0 ? 1 : 0;
					up += new Vector3(px, q > 0f ? Rise(at, px, y, pz) : y + step * (p / (p - q)), pz);
				}
			}
			void On(int from, int to, float px, float py, float pz, float dx, float dz)
			{
				float p = number[from], q = number[to];
				if (p > 0f != q > 0f && (all || mine[p > 0f ? from : to]))
				{
					float t = p / (p - q);
					if (mine[from] != mine[to])
					{
						// Half way is the cell's side, and no rock is thinner than this.
						t = mine[from] ? Mathf.Min(t, 0.5f - 0.06f / step) : Mathf.Max(t, 0.5f + 0.06f / step);
					}
					if (n == Coarse && mine[from] && mine[to] && Mathf.Abs(Mathf.Abs(p - q) - step) > 0.1f)
					{
						t = Along(new Vector3(px, py, pz), new Vector3(dx, 0f, dz), p);
					}
					ons++;
					on += new Vector3(px + dx * t, py, pz + dz * t);
				}
			}
			for (int round = 0; round < 2 && ups + ons == 0; round++)
			{
				all = round == 1;
				Up(a, x, z);
				Up(b, x + step, z);
				Up(c, x, z + step);
				Up(d, x + step, z + step);
				for (int h = 0; h < 2; h++)
				{
					float py = y + step * h;
					On(a + h, b + h, x, py, z, step, 0f);
					On(c + h, d + h, x, py, z + step, step, 0f);
					On(a + h, c + h, x, py, z, 0f, step);
					On(b + h, d + h, x + step, py, z, 0f, step);
				}
			}
			if (ups == 0)
			{
				return Kept(on / ons);
			}
			// On the side of the cells that are the skin's own: a cube on their edge has its middle just there.
			Vector3 Kept(Vector3 at)
			{
				bool Own(bool east, bool north)
				{
					int s = east ? north ? d : b : north ? c : a;
					return mine[s] || mine[s + 1];
				}
				float mx = x + step * 0.5f, mz = z + step * 0.5f;
				bool inX = at.x > mx, inZ = at.z > mz;
				if (Own(inX, inZ))
				{
					return at;
				}
				float backX = inX ? mx - 0.06f : mx + 0.06f, backZ = inZ ? mz - 0.06f : mz + 0.06f;
				bool byX = Own(!inX, inZ), byZ = Own(inX, !inZ);
				if (byX && (!byZ || Mathf.Abs(at.x - mx) <= Mathf.Abs(at.z - mz)))
				{
					return new Vector3(backX, at.y, at.z);
				}
				return byZ ? new Vector3(at.x, at.y, backZ) : Own(!inX, !inZ) ? new Vector3(backX, at.y, backZ) : at;
			}
			var middle = new Vector3(x + step * 0.5f, up.y / ups, z + step * 0.5f);
			if (n == Fine && grounds == 0 && ons > 0)
			{
				// Rock, whichever way it faces: the middle of all there is.
				return Kept((up + on) / (ups + ons));
			}
			if (floors > 0)
			{
				if (Clear(middle, out float ground))
				{
					middle.y = ground;
					return middle;
				}
				if (ons == 0)
				{
					middle.y = SculptField.Cut(Lie(middle));
					return middle;
				}
			}
			if (n == Fine)
			{
				// Seen, a wall's foot is round.
				return Kept((up + on) / (ups + ons));
			}
			// Walked on, it is an edge.
			Vector3 made = ons > 0 ? Kept(new Vector3(on.x / ons, up.y / ups, on.z / ons)) : up / ups;
			return made;
		}

		/// <summary>
		/// The height of the ground on an upright line of the net. Where the rock is thin or its edge near the numbers at the
		/// line's ends say too little, and it is looked for between them.
		/// </summary>
		private float Rise(int at, float x, float y, float z)
		{
			if (ground[at] != 0f)
			{
				return ground[at] - 1000f;
			}
			float p = number[at], q = number[at + 1], t = p / (p - q);
			if ((mine[at] || mine[at + 1]) && Mathf.Abs(q - p - step) > 0.05f)
			{
				t = Along(new Vector3(x, y, z), new Vector3(0f, step, 0f), p);
			}
			ground[at] = y + step * t + 1000f;
			return y + step * t;
		}

		/// <summary>How far along a line of the net, 0 to 1, rock and air meet, halving it until it is near enough.</summary>
		private float Along(Vector3 from, Vector3 way, float first)
		{
			float a = 0f, b = 1f;
			for (int i = 0; i < 6; i++)
			{
				float t = (a + b) * 0.5f;
				Vector3 at = from + way * t;
				int cx = Mathf.FloorToInt(at.x / Size), cz = Mathf.FloorToInt(at.z / Size);
				if (!field.Has(cx, cz))
				{
					return first / (first - (first > 0f ? -1f : 1f));
				}
				field.Prepare(at.x, at.z, cx, cz, out SculptField.Post post);
				if (field.At(post, at.y) > 0f == first > 0f)
				{
					a = t;
				}
				else
				{
					b = t;
				}
			}
			return (a + b) * 0.5f;
		}

		/// <summary>Whether there is only air over the ground at a point: it lies on open ground or a slope, and not at a wall's foot. And how high it is.</summary>
		private bool Clear(Vector3 at, out float ground)
		{
			ground = 0f;
			int cx = Mathf.FloorToInt(at.x / Size + 0.0001f), cz = Mathf.FloorToInt(at.z / Size + 0.0001f);
			if (!field.Has(cx, cz))
			{
				return false;
			}
			field.Prepare(at.x, at.z, cx, cz, out SculptField.Post post);
			ground = field.Lies(post, at.y + step * 0.4f);
			if (Mathf.Abs(ground - at.y) > step * 0.6f || field.At(post, ground - 0.2f) > -0.1f || field.At(post, ground + 0.6f) < 0.3f || field.At(post, ground + 1.5f) < 0.3f)
			{
				return false;
			}
			ground = SculptField.Cut(Lie(new Vector3(at.x, ground, at.z)));
			return true;
		}

		/// <summary>The very height of the ground at a point that is near it.</summary>
		private float Lie(Vector3 at)
		{
			int cx = Mathf.FloorToInt(at.x / Size + 0.0001f), cz = Mathf.FloorToInt(at.z / Size + 0.0001f), storey = Mathf.FloorToInt((at.y + step * 0.6f) / Storey);
			bool Stands(int x, int z) => field.Owns(new Cell(x, storey, z));
			if (!Stands(cx, cz))
			{
				// On the line between two cells: whichever of them is one.
				bool west = at.x - cx * Size < 0.01f, south = at.z - cz * Size < 0.01f;
				if (west && Stands(cx - 1, cz))
				{
					cx--;
				}
				else if (south && Stands(cx, cz - 1))
				{
					cz--;
				}
				else
				{
					return at.y;
				}
			}
			field.Prepare(at.x, at.z, cx, cz, out SculptField.Post post);
			float y0 = at.y - 0.12f, y1 = at.y + 0.12f, f0 = field.At(post, y0), f1 = field.At(post, y1);
			for (int i = 0; i < 4 && Mathf.Abs(f1) > 0.0005f && Mathf.Abs(f1 - f0) > 1e-5f; i++)
			{
				float y = Mathf.Clamp(y1 - f1 * (y1 - y0) / (f1 - f0), at.y - step * 0.5f, at.y + step * 0.5f);
				y0 = y1;
				f0 = f1;
				y1 = y;
				f1 = field.At(post, y1);
			}
			return Mathf.Abs(f1) < 0.05f ? y1 : at.y;
		}

		// ── The squares ───────────────────────────────────────────────

		/// <summary>Whether a face is this block's to give, and not one's beside it.</summary>
		private bool Here(Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 middle = (a + b + c) / 3f;
			return middle.x >= cutLow.x && middle.y >= cutLow.y && middle.z >= cutLow.z && middle.x < cutHigh.x && middle.y < cutHigh.y && middle.z < cutHigh.z;
		}

		/// <summary>
		/// A mesh without what other blocks give, cut off exactly where those begin: the block beside it may be drawn in its other
		/// version, whose triangles are of another size, and both have to end on the same line. There it is turned back into the
		/// rock for a little as well, for the other's edge runs a little higher or lower, and one would see through between.
		/// </summary>
		/// <param name="off">How far the skin may lie from the finest it could be: what is thinned more is turned back further.</param>
		private SculptMesh Trim(SculptMesh from, float off = 0f)
		{
			if (!cut)
			{
				return from;
			}
			// Each of the two may lie that far off, the one up and the other down.
			float under = step * 0.75f + off * 2f;
			var heap = new Heap(from.Positions.Length);
			heap.Take(from);
			var points = heap.Positions;
			var between = new Dictionary<(int, int, int), int>();
			var turned = new Dictionary<(int, int), int>();
			List<int> corners = new List<int>(9), next = new List<int>(9);
			// The six planes: how far inside each of them a place is.
			float Inside(int plane, Vector3 p)
			{
				int way = plane >> 1;
				return (plane & 1) == 0 ? p[way] - cutLow[way] : cutHigh[way] - p[way];
			}
			// Where a line goes through a plane: reckoned from the same end whichever block asks, so that both get the same place.
			int Between(int a, int b, int plane)
			{
				if (between.TryGetValue((Math.Min(a, b), Math.Max(a, b), plane), out int known))
				{
					return known;
				}
				var key = (Math.Min(a, b), Math.Max(a, b), plane);
				int way = plane >> 1;
				if (points[a][way] > points[b][way])
				{
					(a, b) = (b, a);
				}
				float at = (plane & 1) == 0 ? cutLow[way] : cutHigh[way];
				int made = heap.Between(a, b, (at - points[a][way]) / (points[b][way] - points[a][way]));
				Vector3 place = points[made];
				place[way] = at;
				points[made] = place;
				between.Add(key, made);
				return made;
			}
			int Turned(int point, int plane)
			{
				int way = off > 0f ? plane >> 1 : -1;
				if (!turned.TryGetValue((point, way), out int number))
				{
					turned[(point, way)] = number = heap.Between(point, point, 0f);
					Vector3 back = heap.Normals[number];
					if (way >= 0)
					{
						// Along the cut, and the further the flatter the rock runs through it: there a little up or down is far aside.
						back[way] = 0f;
						float steep = back.magnitude;
						back = steep > 0.05f ? back / (steep * Mathf.Max(0.35f, steep)) : heap.Normals[number];
					}
					points[number] -= back * under;
				}
				return number;
			}
			for (int list = 0; list < from.Triangles.Length; list++)
			{
				int[] three = from.Triangles[list];
				List<int> order = heap.Lists[list];
				for (int t = 0; t < three.Length; t += 3)
				{
					corners.Clear();
					corners.Add(three[t]);
					corners.Add(three[t + 1]);
					corners.Add(three[t + 2]);
					int edges = 0;
					for (int plane = 0; plane < 6 && corners.Count > 0; plane++)
					{
						float least = float.MaxValue, most = float.MinValue;
						foreach (int corner in corners)
						{
							float inside = Inside(plane, points[corner]);
							least = Math.Min(least, inside);
							most = Math.Max(most, inside);
						}
						if (most <= 0f && (most < 0f || least < 0f || (plane & 1) == 1))
						{
							// Beyond it; what lies in the plane itself is the upper block's.
							corners.Clear();
							break;
						}
						edges |= least <= 0f ? 1 << plane : 0;
						if (least >= 0f)
						{
							continue;
						}
						next.Clear();
						for (int e = 0; e < corners.Count; e++)
						{
							int a = corners[e], b = corners[(e + 1) % corners.Count];
							float inA = Inside(plane, points[a]), inB = Inside(plane, points[b]);
							if (inA >= 0f)
							{
								next.Add(a);
							}
							if (inA > 0f && inB < 0f || inA < 0f && inB > 0f)
							{
								next.Add(Between(a, b, plane));
							}
						}
						(corners, next) = (next, corners);
					}
					for (int e = 1; e + 1 < corners.Count; e++)
					{
						order.Add(corners[0]);
						order.Add(corners[e]);
						order.Add(corners[e + 1]);
					}
					for (int plane = 0; plane < 6 && corners.Count > 2; plane++)
					{
						for (int e = 0; (edges & 1 << plane) != 0 && e < corners.Count; e++)
						{
							int a = corners[e], b = corners[(e + 1) % corners.Count];
							if (Inside(plane, points[a]) == 0f && Inside(plane, points[b]) == 0f)
							{
								int underA = Turned(a, plane), underB = Turned(b, plane);
								order.AddRange(new[] { b, a, underA, b, underA, underB });
							}
						}
					}
				}
			}
			return heap.Kept();
		}

		/// <summary>What is walked on: the points that faces use, and no others.</summary>
		private void Solid(SculptSkin skin)
		{
			var place = new int[points.Count];
			var used = new List<Vector3>(points.Count);
			var order = new List<int>(corners.Count);
			for (int t = 0; t < corners.Count; t += 3)
			{
				if (Line(points, corners[t], corners[t + 1], corners[t + 2]) || !Here(points[corners[t]], points[corners[t + 1]], points[corners[t + 2]]))
				{
					continue;
				}
				for (int e = 0; e < 3; e++)
				{
					int from = corners[t + e];
					if (place[from] == 0)
					{
						used.Add(points[from]);
						place[from] = used.Count;
					}
					order.Add(place[from] - 1);
				}
			}
			for (int q = 0; q < jambs.Count; q += 4)
			{
				if (!Here(jambs[q], jambs[q + 1], jambs[q + 2]))
				{
					continue;
				}
				int first = used.Count;
				for (int i = 0; i < 4; i++)
				{
					used.Add(jambs[q + i]);
				}
				order.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
			}
			skin.SolidPositions = used.ToArray();
			skin.SolidTriangles = order.ToArray();
		}

		/// <summary>
		/// Whether a triangle is only a line. Such ones are left out last of all: where two points lie in one place and only one of
		/// them is moved, it is such a triangle that closes the slit.
		/// </summary>
		private static bool Line(List<Vector3> at, int a, int b, int c) => Vector3.Cross(at[b] - at[a], at[c] - at[a]).sqrMagnitude < 1e-12f;

		/// <summary>A square across every line of the net that goes from the open into the rock.</summary>
		private void Join()
		{
			for (int k = 0; k < countZ; k++)
			{
				for (int i = 0; i < countX; i++)
				{
					int a = At(i, 0, k);
					for (int j = 0; j < countY; j++, a++)
					{
						bool open = number[a] > 0f, inX = i > 0 && i < countX - 1, inY = j > 0 && j < countY - 1, inZ = k > 0 && k < countZ - 1;
						if (inY && inZ && i + 1 < countX)
						{
							int b = At(i + 1, j, k);
							if (number[b] > 0f != open && (left[a] & 1) == 0 && mine[open ? a : b])
							{
								Square(point[At(i, j - 1, k - 1)], point[At(i, j, k - 1)], point[a], point[At(i, j - 1, k)], open);
							}
						}
						if (inX && inZ && j + 1 < countY)
						{
							if (number[a + 1] > 0f != open && (left[a] & 2) == 0 && mine[open ? a : a + 1])
							{
								Square(point[At(i - 1, j, k - 1)], point[At(i - 1, j, k)], point[a], point[At(i, j, k - 1)], open);
							}
						}
						if (inX && inY && k + 1 < countZ)
						{
							int b = At(i, j, k + 1);
							if (number[b] > 0f != open && (left[a] & 4) == 0 && mine[open ? a : b])
							{
								Square(point[At(i - 1, j - 1, k)], point[At(i, j - 1, k)], point[a], point[At(i - 1, j, k)], open);
							}
						}
					}
				}
			}
		}

		/// <summary>The four points come round so that, by the engine's rule, the square is seen from the far end of its line; turned when it is the near end that is open.</summary>
		private void Square(int a, int b, int c, int d, bool turned)
		{
			if (a < 0 || b < 0 || c < 0 || d < 0)
			{
				return;
			}
			if (turned)
			{
				(b, d) = (d, b);
			}
			// Along the shorter way across, so a hollow's edge is not cut open.
			if ((points[a] - points[c]).sqrMagnitude <= (points[b] - points[d]).sqrMagnitude)
			{
				Three(a, b, c);
				Three(a, c, d);
			}
			else
			{
				Three(a, b, d);
				Three(b, c, d);
			}
		}

		/// <summary>
		/// One point for several where the skin is all but flat: blocks of four cubes each way first, then of two. The squares
		/// between them shrink to nothing or grow into one, so no gap can open. What a way out is sewn to stays as it is.
		/// </summary>
		/// <param name="thin">What is walked on is much coarser where nobody gets to.</param>
		private void Lighten(float off, Thin thin = Thin.Seen)
		{
			const float Level = 0.65f, Upright = 0.2f;
			var fast = new bool[points.Count];
			sewn = new bool[points.Count];
			void Hold(int i, int j, int k)
			{
				if (i >= 0 && j >= 0 && k >= 0 && point[At(i, j, k)] >= 0)
				{
					fast[point[At(i, j, k)]] = true;
					sewn[point[At(i, j, k)]] = true;
				}
			}
			var lean = new Vector3[points.Count];
			for (int k = 0; k < countZ; k++)
			{
				for (int i = 0; i < countX; i++)
				{
					for (int j = 0; j < countY; j++)
					{
						int at = At(i, j, k), cube = point[at];
						if ((left[at] & 1) != 0)
						{
							Hold(i, j - 1, k - 1);
							Hold(i, j, k - 1);
							Hold(i, j, k);
							Hold(i, j - 1, k);
						}
						if ((left[at] & 2) != 0)
						{
							Hold(i - 1, j, k - 1);
							Hold(i - 1, j, k);
							Hold(i, j, k);
							Hold(i, j, k - 1);
						}
						if ((left[at] & 4) != 0)
						{
							Hold(i - 1, j - 1, k);
							Hold(i, j - 1, k);
							Hold(i, j, k);
							Hold(i - 1, j, k);
						}
						if (cube < 0)
						{
							continue;
						}
						Vector3 way = Vector3.zero;
						for (int e = 0; e < 8; e++)
						{
							int s = At(i + (e & 1), j + (e >> 1 & 1), k + (e >> 2));
							float here = Mathf.Clamp(number[s], -step, step);
							way += new Vector3((e & 1) == 0 ? -here : here, (e & 2) == 0 ? -here : here, (e & 4) == 0 ? -here : here);
							// At the edge of what is this skin's own.
							fast[cube] |= here > 0f && !mine[s];
						}
						lean[cube] = way.normalized;
					}
				}
			}
			// Along a wall's foot and a roof's edge the points stay close together, for the line between two surfaces to be drawn with,
			// and for whoever walks there: a point for both would lift the ground beside it or let it down.
			void Beside(int one, int two)
			{
				if (one >= 0 && two >= 0 && (lean[one].y > Level != lean[two].y > Level || lean[one].y < -Level != lean[two].y < -Level))
				{
					fast[one] = true;
					fast[two] = true;
				}
			}
			for (int at = 0; at < point.Length && thin != Thin.Distant; at++)
			{
				if (point[at] >= 0)
				{
					Beside(point[at], point[at + 1]);
					Beside(point[at], point[at + countY]);
					Beside(point[at], point[at + countY * countX]);
				}
			}
			var into = new int[points.Count];
			for (int i = 0; i < into.Length; i++)
			{
				into[i] = i;
			}
			var block = new List<int>();
			bool solid = thin == Thin.Solid;
			// Ground that a steep face comes up to or falls away from: moved along with the ground beside it, it would pull that face
			// out across the way.
			var brink = new bool[solid ? points.Count : 0];
			for (int t = 0; t < corners.Count && solid; t += 3)
			{
				Vector3 a = points[corners[t]], n = Vector3.Cross(points[corners[t + 1]] - a, points[corners[t + 2]] - a);
				for (int e = 0; e < 3 && n.y < Level * n.magnitude; e++)
				{
					brink[corners[t + e]] |= lean[corners[t + e]].y > Level;
				}
			}
			for (int size = thin == Thin.Distant ? 8 : 4; size > 1; size /= 2)
			{
				for (int k = 0; k < countZ; k += size)
				{
					for (int i = 0; i < countX; i += size)
					{
						for (int j = 0; j < countY; j += size)
						{
							block.Clear();
							Vector3 middle = Vector3.zero, way = Vector3.zero;
							bool free = true;
							for (int z = k; z < k + size && z < countZ && free; z++)
							{
								for (int x = i; x < i + size && x < countX && free; x++)
								{
									int from = At(x, j, z);
									for (int y = 0; y < size && j + y < countY; y++)
									{
										int p = point[from + y];
										if (p < 0)
										{
											continue;
										}
										free &= !fast[p];
										block.Add(p);
										middle += points[p];
										way += lean[p];
									}
								}
							}
							if (!free || block.Count < 2)
							{
								continue;
							}
							middle /= block.Count;
							way = way.normalized;
							bool loose = solid && !field.Reached(origin.Offset(i / n, j / n, k / n), origin.Offset((i + size) / n, (j + size) / n, (k + size) / n));
							bool side = solid && way.y < Level;
							foreach (int p in block)
							{
								// Where a wall comes down to a floor one point for both would lie up the wall, and the rock between them
								// over the foot of whatever stands there.
								side &= lean[p].y < Upright;
							}
							float turned = loose ? 0.4f : side ? 0.86f : thin == Thin.Distant ? 0.6f : 0.95f, most = loose ? FarOff : side ? SideOff : off;
							foreach (int p in block)
							{
								free &= !solid || loose || !brink[p];
								free &= Vector3.Dot(way, lean[p]) > turned && Mathf.Abs(Vector3.Dot(points[p] - middle, way)) < most;
							}
							if (!free)
							{
								continue;
							}
							foreach (int p in block)
							{
								into[p] = block[0];
								// Done with: the smaller blocks leave it alone.
								fast[p] = true;
							}
							points[block[0]] = middle;
						}
					}
				}
			}
			int kept = 0;
			for (int t = 0; t < corners.Count; t += 3)
			{
				int a = into[corners[t]], b = into[corners[t + 1]], c = into[corners[t + 2]];
				if (a != b && b != c && a != c)
				{
					corners[kept++] = a;
					corners[kept++] = b;
					corners[kept++] = c;
				}
			}
			corners.RemoveRange(kept, corners.Count - kept);
		}

		private void Three(int a, int b, int c)
		{
			if (a == b || b == c || a == c)
			{
				return;
			}
			corners.Add(a);
			corners.Add(b);
			corners.Add(c);
		}
	}
}
