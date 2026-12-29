using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What a skin looks like: which surface every bit of it is of, its light, its texture and its hollows' shade.
	internal sealed partial class SculptNet
	{
		private const int Ground = 0, Rock = 1, Roof = 2;
		/// <summary>A tangent without a side tells the shader to lay the pattern on from three sides, by the place, and to blend them: a skin has no seams.</summary>
		private static readonly Vector4 Threefold = new Vector4(1f, 0f, 0f, 0f);

		/// <summary>Points of a mesh as they are gathered.</summary>
		private sealed class Heap
		{
			public readonly List<Vector3> Positions, Normals;
			public readonly List<Vector4> Tangents;
			public readonly List<Vector2> Uv;
			public readonly List<byte> Shade;
			public readonly List<int>[] Lists = new List<int>[SculptSkin.Lists];

			public Heap(int room)
			{
				Positions = new List<Vector3>(room);
				Normals = new List<Vector3>(room);
				Tangents = new List<Vector4>(room);
				Uv = new List<Vector2>(room);
				Shade = new List<byte>(room);
				for (int i = 0; i < Lists.Length; i++)
				{
					Lists[i] = new List<int>();
				}
			}

			public int Add(Vector3 at, Vector3 normal, Vector2 uv, byte shade)
			{
				Positions.Add(at);
				Normals.Add(normal);
				Tangents.Add(Threefold);
				Uv.Add(uv);
				Shade.Add(shade);
				return Positions.Count - 1;
			}

			/// <summary>All the points of a mesh, and none of its triangles.</summary>
			public void Take(SculptMesh mesh)
			{
				Positions.AddRange(mesh.Positions);
				Normals.AddRange(mesh.Normals);
				Tangents.AddRange(mesh.Tangents);
				Uv.AddRange(mesh.Uv);
				Shade.AddRange(mesh.Shade);
			}

			/// <summary>A new point so far along from one to another.</summary>
			public int Between(int a, int b, float along)
			{
				Positions.Add(Positions[a] + (Positions[b] - Positions[a]) * along);
				Normals.Add((Normals[a] + (Normals[b] - Normals[a]) * along).normalized);
				Tangents.Add(Tangents[a]);
				Uv.Add(Uv[a] + (Uv[b] - Uv[a]) * along);
				Shade.Add((byte)(Shade[a] + (Shade[b] - Shade[a]) * along + 0.5f));
				return Positions.Count - 1;
			}

			/// <summary>The mesh with only the points its triangles use, in the order they use them.</summary>
			public SculptMesh Kept()
			{
				var place = new int[Positions.Count];
				var kept = new List<int>(place.Length);
				foreach (List<int> three in Lists)
				{
					for (int i = 0; i < three.Count; i++)
					{
						if (place[three[i]] == 0)
						{
							kept.Add(three[i]);
							place[three[i]] = kept.Count;
						}
						three[i] = place[three[i]] - 1;
					}
				}
				T[] Of<T>(List<T> all)
				{
					var some = new T[kept.Count];
					for (int i = 0; i < some.Length; i++)
					{
						some[i] = all[kept[i]];
					}
					return some;
				}
				SculptMesh made = new SculptMesh { Positions = Of(Positions), Normals = Of(Normals), Tangents = Of(Tangents), Uv = Of(Uv), Shade = Of(Shade), Triangles = new int[Lists.Length][] };
				for (int i = 0; i < Lists.Length; i++)
				{
					made.Triangles[i] = Lists[i].ToArray();
				}
				return made;
			}

			public SculptMesh Mesh()
			{
				var made = new SculptMesh { Positions = Positions.ToArray(), Normals = Normals.ToArray(), Tangents = Tangents.ToArray(), Uv = Uv.ToArray(), Shade = Shade.ToArray(), Triangles = new int[Lists.Length][] };
				for (int i = 0; i < Lists.Length; i++)
				{
					made.Triangles[i] = Lists[i].ToArray();
				}
				return made;
			}
		}

		/// <summary>
		/// What is ground, rock and roof goes by how steep the skin lies, point by point, and the triangles are cut where one ends
		/// and the next begins: their border is a line that wanders along the wall's foot, and not the triangles' teeth. The cut
		/// lies in the triangles it cuts, so nobody walks any higher or lower for it.
		/// </summary>
		private SculptMesh Dress()
		{
			var place = new List<Vector3>(points);
			var three = new List<int>(corners);
			var whole = new List<Vector3>(new Vector3[points.Count]);
			for (int t = 0; t < three.Count; t += 3)
			{
				Vector3 normal = Vector3.Cross(place[three[t + 1]] - place[three[t]], place[three[t + 2]] - place[three[t]]);
				whole[three[t]] += normal;
				whole[three[t + 1]] += normal;
				whole[three[t + 2]] += normal;
			}
			float[] steep = Steep(three, whole);
			var kind = new List<byte>(new byte[three.Count / 3]);
			for (int t = 0; t < kind.Count; t++)
			{
				kind[t] = Rock;
			}
			Part(place, three, whole, kind, steep, 1f, 0.7f, Ground);
			Part(place, three, whole, kind, steep, -1f, 0.6f, Roof);
			int threes = kind.Count, count = place.Count;
			var each = new Vector3[count * 3];
			for (int t = 0; t < threes; t++)
			{
				int a = three[t * 3], b = three[t * 3 + 1], c = three[t * 3 + 2];
				Vector3 normal = Vector3.Cross(place[b] - place[a], place[c] - place[a]);
				each[a * 3 + kind[t]] += normal;
				each[b * 3 + kind[t]] += normal;
				each[c * 3 + kind[t]] += normal;
			}
			var known = new int[count * 3];
			var heap = new Heap(count + count / 8);
			for (int i = 0; i < three.Count; i++)
			{
				if (i % 3 == 0 && Line(place, three[i], three[i + 1], three[i + 2]))
				{
					i += 2;
					continue;
				}
				int v = three[i], k = kind[i / 3];
				if (known[v * 3 + k] == 0)
				{
					Vector3 p = place[v], soft = whole[v].normalized, own = each[v * 3 + k].normalized;
					// Rounded into one another where the rock is round; an edge where a wall stands on its floor.
					Vector3 light = Vector3.Dot(soft, own) > 0.8f ? soft : own;
					known[v * 3 + k] = heap.Add(p, light, new Vector2(p.x, k == Rock ? p.y : p.z), Shade(p, light)) + 1;
				}
				heap.Lists[k].Add(known[v * 3 + k] - 1);
			}
			if (field.Sky)
			{
				Backs(heap);
			}
			Pour(heap);
			return heap.Mesh();
		}

		/// <summary>
		/// Rock under the open sky is seen from behind too, over its neighbours' heads from country farther off: it gets a back, so
		/// that one does not look through it.
		/// </summary>
		private void Backs(Heap heap)
		{
			float seen = field.Seen();
			var known = new Dictionary<int, int>();
			List<int> rock = heap.Lists[Rock];
			int count = rock.Count;
			for (int t = 0; t < count; t += 3)
			{
				Vector3 a = heap.Positions[rock[t]], b = heap.Positions[rock[t + 1]], c = heap.Positions[rock[t + 2]], middle = (a + b + c) / 3f;
				if (middle.y < seen)
				{
					continue;
				}
				for (int e = 2; e >= 0; e--)
				{
					int from = rock[t + e];
					if (!known.TryGetValue(from, out int at))
					{
						at = heap.Add(heap.Positions[from], -heap.Normals[from], heap.Uv[from], heap.Shade[from]);
						known.Add(from, at);
					}
					rock.Add(at);
				}
			}
		}

		/// <summary>How level the skin lies at each point, 1 a floor and -1 a roof, evened out with the points round it.</summary>
		private static float[] Steep(List<int> three, List<Vector3> whole)
		{
			var steep = new float[whole.Count];
			for (int i = 0; i < steep.Length; i++)
			{
				steep[i] = whole[i].y / (whole[i].magnitude + 1e-9f);
			}
			var sum = new float[steep.Length];
			var many = new int[steep.Length];
			for (int round = 0; round < 2; round++)
			{
				System.Array.Clear(sum, 0, sum.Length);
				System.Array.Clear(many, 0, many.Length);
				for (int t = 0; t < three.Count; t += 3)
				{
					float all = steep[three[t]] + steep[three[t + 1]] + steep[three[t + 2]];
					for (int e = 0; e < 3; e++)
					{
						int v = three[t + e];
						sum[v] += all - steep[v];
						many[v] += 2;
					}
				}
				for (int i = 0; i < steep.Length; i++)
				{
					steep[i] = many[i] == 0 ? steep[i] : steep[i] * 0.5f + sum[i] / many[i] * 0.5f;
				}
			}
			return steep;
		}

		/// <summary>Cuts the rock where it gets as level as a floor, or a roof, and calls what lies beyond the cut so.</summary>
		private void Part(List<Vector3> place, List<int> three, List<Vector3> whole, List<byte> kind, float[] steep, float way, float from, byte called)
		{
			int threes = kind.Count, points = steep.Length;
			var over = new List<float>(place.Count);
			for (int i = 0; i < place.Count; i++)
			{
				over.Add(i < points ? steep[i] * way - from : 0f);
			}
			// A cut that goes by close to a point goes through it: no splinters.
			for (int t = 0; t < threes * 3; t += 3)
			{
				for (int e = 0; e < 3; e++)
				{
					int a = three[t + e], b = three[t + (e + 1) % 3];
					float one = over[a], two = over[b];
					if (one * two < 0f)
					{
						float at = one / (one - two);
						if (at < 0.15f)
						{
							over[a] = 0f;
						}
						else if (at > 0.85f)
						{
							over[b] = 0f;
						}
					}
				}
			}
			var known = new Dictionary<(int, int), int>();
			int Between(int a, int b)
			{
				(int, int) key = a < b ? (a, b) : (b, a);
				if (!known.TryGetValue(key, out int at))
				{
					float t = over[key.Item1] / (over[key.Item1] - over[key.Item2]);
					at = place.Count;
					place.Add(place[key.Item1] + (place[key.Item2] - place[key.Item1]) * t);
					whole.Add(whole[key.Item1].normalized * (1f - t) + whole[key.Item2].normalized * t);
					over.Add(0f);
					known.Add(key, at);
				}
				return at;
			}
			void Add(int a, int b, int c, bool beyond)
			{
				three.Add(a);
				three.Add(b);
				three.Add(c);
				kind.Add(beyond ? called : (byte)Rock);
			}
			for (int t = 0; t < threes; t++)
			{
				if (kind[t] != Rock)
				{
					continue;
				}
				int a = three[t * 3], b = three[t * 3 + 1], c = three[t * 3 + 2], ups = 0, downs = 0;
				for (int e = 0; e < 3; e++)
				{
					float at = over[three[t * 3 + e]];
					ups += at > 0f ? 1 : 0;
					downs += at < 0f ? 1 : 0;
				}
				if (ups == 0 || downs == 0)
				{
					kind[t] = ups > 0 ? called : (byte)Rock;
					continue;
				}
				// Turned so that the first point is alone on its side, or, with a point on the cut, that one comes second.
				while (ups + downs == 3 ? over[b] > 0f != over[c] > 0f : over[b] != 0f)
				{
					(a, b, c) = (b, c, a);
				}
				bool beyond = over[a] > 0f;
				int last = Between(a, c), first = ups + downs == 3 ? Between(a, b) : b;
				three[t * 3] = a;
				three[t * 3 + 1] = first;
				three[t * 3 + 2] = last;
				kind[t] = beyond ? called : (byte)Rock;
				Add(first, c, last, !beyond);
				if (first != b)
				{
					Add(first, b, c, !beyond);
				}
			}
			// The line itself is evened out, along the skin. Less so where the net is coarse: there it would fold.
			var sum = new Vector3[place.Count];
			var many = new int[place.Count];
			for (int round = 0; round < (n == Fine ? 3 : 1); round++)
			{
				System.Array.Clear(sum, 0, sum.Length);
				System.Array.Clear(many, 0, many.Length);
				for (int i = 0; i < three.Count; i++)
				{
					if (kind[i / 3] != called)
					{
						continue;
					}
					int a = three[i], b = three[i % 3 == 2 ? i - 2 : i + 1];
					if (over[a] == 0f && over[b] == 0f)
					{
						sum[a] += place[b];
						sum[b] += place[a];
						many[a]++;
						many[b]++;
					}
				}
				for (int i = 0; i < sum.Length; i++)
				{
					if (many[i] == 2 && (i >= sewn.Length || !sewn[i]))
					{
						Vector3 was = place[i], now = was * 0.4f + sum[i] * 0.3f;
						// Not over into a cell beside it, which may be another's.
						if (Mathf.FloorToInt(was.x / Size) == Mathf.FloorToInt(now.x / Size) && Mathf.FloorToInt(was.z / Size) == Mathf.FloorToInt(now.z / Size))
						{
							place[i] = now;
						}
					}
				}
			}
		}

		/// <summary>Dirt gathers where the rock is close on all sides. Only that: how dark it is there is for the light to say.</summary>
		private byte Shade(Vector3 at, Vector3 normal)
		{
			float near = Number(at + normal * 0.7f) / 0.6f, wide = Number(at + normal * 1.7f) / 1.4f;
			return (byte)(214f + 41f * (Mathf.Clamp01(near) * 0.55f + Mathf.Clamp01(wide) * 0.45f));
		}

		/// <summary>The field's number between the samples.</summary>
		private float Number(Vector3 at)
		{
			float x = (at.x - low.x) / step + 0.5f, y = (at.y - low.y) / step + 0.5f, z = (at.z - low.z) / step + 0.5f;
			int i = Mathf.Clamp((int)x, 0, countX - 2), j = Mathf.Clamp((int)y, 0, countY - 2), k = Mathf.Clamp((int)z, 0, countZ - 2);
			float fx = Mathf.Clamp01(x - i), fy = Mathf.Clamp01(y - j), fz = Mathf.Clamp01(z - k);
			float Up(int s) => number[s] + (number[s + 1] - number[s]) * fy;
			float a = Up(At(i, j, k)), b = Up(At(i + 1, j, k)), c = Up(At(i, j, k + 1)), d = Up(At(i + 1, j, k + 1));
			float one = a + (b - a) * fx, two = c + (d - c) * fx;
			return one + (two - one) * fz;
		}

		/// <summary>Water over the cells that hold it, level: where the ground comes up out of it is its shore.</summary>
		private void Pour(Heap heap)
		{
			for (int y = origin.Y; y < origin.Y + span.Y; y++)
			{
				for (int z = origin.Z; z < origin.Z + span.Z; z++)
				{
					for (int x = origin.X; x < origin.X + span.X; x++)
					{
						var c = new Cell(x, y, z);
						if (!field.Owns(c) || !field.Plan[c].Wet || field.Plan[c].Use != CellUse.Floor)
						{
							continue;
						}
						Vector3 at = DungeonPlan.World(c) + Vector3.up * (field.Plan[c].Rise * DungeonPlan.Quarter - 0.07f);
						int first = heap.Positions.Count;
						for (int i = 0; i < 4; i++)
						{
							var p = new Vector3(i == 0 || i == 3 ? -Half : Half, 0f, i < 2 ? -Half : Half);
							heap.Add(at + p, Vector3.up, new Vector2(p.x, p.z), 255);
						}
						heap.Lists[SculptSkin.Water].AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
					}
				}
			}
		}
	}
}
