using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// Makes a cloak that was modelled round both arms hang down the back. What lies on the neck and the shoulders stays as it was
	/// drawn; below that each side is brought round to the back, close behind the arms, and what cloth is then too much hangs in a
	/// few soft folds. Done with the arms let down, against what the cloak is worn over, for each build of the body.
	/// </summary>
	internal static class ClothDrape
	{
		/// <summary>The outline of what is under a cloak: how far it reaches from the middle, by height and by the angle from the back.</summary>
		public sealed class Outline
		{
			public const int Heights = 34, Angles = 25;
			public const float Low = 0f, Step = 0.05f;
			public readonly float[] Far = new float[Heights * Angles];

			public float At(float angle, float height)
			{
				float y = Mathf.Clamp((height - Low) / Step, 0f, Heights - 1.001f), a = Mathf.Clamp(Mathf.Abs(angle) / Mathf.PI * (Angles - 1), 0f, Angles - 1.001f);
				int y0 = (int)y, a0 = (int)a;
				return Mathf.Lerp(Mathf.Lerp(Far[y0 * Angles + a0], Far[y0 * Angles + a0 + 1], a - a0), Mathf.Lerp(Far[(y0 + 1) * Angles + a0], Far[(y0 + 1) * Angles + a0 + 1], a - a0), y - y0);
			}
		}

		/// <summary>One shape's cut: heights from the shoulder joint's, metres.</summary>
		public struct Cut
		{
			/// <summary>The height of the shoulder joints; and half the breadth of the shoulders.</summary>
			public float Shoulder, Half;
			public Outline Under;
		}

		// Heights as shares of the shoulder joint's.
		private const float Sweep0 = 1.03f, Sweep1 = 0.85f;
		/// <summary>How far off what is under it the cloth is cut, metres.</summary>
		private const float Gap = 0.02f;

		private static float Smooth(float from, float to, float at)
		{
			float t = Mathf.Clamp01((at - from) / (to - from));
			return t * t * (3f - 2f * t);
		}

		/// <summary>The outline of meshes that stand with their arms down. <paramref name="arm"/> says what of them is an arm: the cloak lies on its top and hangs behind the rest of it.</summary>
		public static Outline Measure(IReadOnlyList<(Vector3[] At, int[] Triangles, Func<int, bool> Arm)> meshes, float shoulder, bool arms = false, bool hangs = true)
		{
			var made = new Outline();
			for (int h = 0; h < Outline.Heights; h++)
			{
				float height = Outline.Low + h * Outline.Step;
				var points = new List<Vector2>();
				foreach ((Vector3[] at, int[] triangles, Func<int, bool> arm) in meshes)
				{
					for (int t = 0; t < triangles.Length; t += 3)
					{
						if (!arms && height < shoulder * 0.87f && arm(triangles[t]))
						{
							continue;
						}
						for (int e = 0; e < 3; e++)
						{
							Vector3 a = at[triangles[t + e]], b = at[triangles[t + (e + 1) % 3]];
							if ((a.y - height) * (b.y - height) <= 0f && a.y != b.y)
							{
								Vector3 on = a + (b - a) * ((height - a.y) / (b.y - a.y));
								points.Add(new Vector2(Mathf.Abs(on.x), on.z));
								points.Add(new Vector2(-Mathf.Abs(on.x), on.z));
							}
						}
					}
				}
				for (int k = 0; k < Outline.Angles; k++)
				{
					// Where a taut cloth round it is that way: the nearest of all lines that have it on one side.
					float angle = Mathf.PI * k / (Outline.Angles - 1), far = points.Count > 0 ? float.MaxValue : 0f;
					Vector2 way = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
					for (int d = -35; d <= 35 && points.Count > 0; d++)
					{
						float turn = angle + d * 2.4f * Mathf.Deg2Rad;
						Vector2 face = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn));
						far = Mathf.Min(far, points.Max(p => p.x * face.x + p.y * face.y) / (way.x * face.x + way.y * face.y));
					}
					made.Far[h * Outline.Angles + k] = far;
				}
			}
			for (int k = 0; k < Outline.Angles && hangs; k++)
			{
				float Get(int h) => made.Far[h * Outline.Angles + k];
				// A skirt's flare is not followed: the cloak presses it in. And cloth hangs down from what is over it: it does not follow a hollow.
				int hip = Mathf.RoundToInt(shoulder * 0.64f / Outline.Step);
				for (int h = hip - 1; h >= 0; h--)
				{
					made.Far[h * Outline.Angles + k] = Mathf.Min(Get(h) > 0f ? Get(h) : Get(h + 1), Get(hip) + 0.006f * (hip - h));
				}
				for (int h = Outline.Heights - 2; h >= 0; h--)
				{
					if (h * Outline.Step < shoulder)
					{
						made.Far[h * Outline.Angles + k] = Mathf.Max(Get(h), Get(h + 1) - 0.006f);
					}
				}
			}
			for (int pass = 0; pass < 2; pass++)
			{
				float[] was = made.Far.ToArray();
				for (int h = 1; h < Outline.Heights - 1; h++)
				{
					for (int k = 0; k < Outline.Angles; k++)
					{
						int i = h * Outline.Angles + k;
						made.Far[i] = was[i + Outline.Angles] > 0f ? 0.25f * was[i - Outline.Angles] + 0.5f * was[i] + 0.25f * was[i + Outline.Angles] : was[i];
					}
				}
			}
			return made;
		}

		/// <summary>Half the width of the cloth on the back at a height (a share of the shoulder joint's), in half breadths of the shoulders.</summary>
		private static float HalfWidth(float share) => share > 0.62f ? Mathf.Lerp(0.88f, 0.86f, Smooth(0.62f, 0.82f, share)) : Mathf.Lerp(1.14f, 0.88f, Smooth(0.12f, 0.62f, share));

		/// <summary>Where a garment's points go that stand with their arms down; <paramref name="swept"/> how far each has gone from hanging where it was drawn to hanging on the back.</summary>
		public static Vector3[] Hang(Vector3[] stood, bool[] still, bool[] rim, IReadOnlyList<int[]> slits, Cut cut, out float[] swept)
		{
			// How far the cloth's inner face is out, by angle and height: what lies on it (a hood, a hem) keeps its place over it.
			const int across = 48, up = 40;
			var inner = new float[across * up];
			Array.Fill(inner, float.MaxValue);
			(int, int) Cell(Vector3 p) => (Mathf.Clamp((int)((Mathf.Atan2(p.x, -p.z) / Mathf.PI * 0.5f + 0.5f) * across), 0, across - 1), Mathf.Clamp((int)(p.y / 0.04f), 0, up - 1));
			for (int i = 0; i < stood.Length; i++)
			{
				if (!still[i])
				{
					(int a, int y) = Cell(stood[i]);
					inner[y * across + a] = Mathf.Min(inner[y * across + a], new Vector2(stood[i].x, stood[i].z).magnitude);
				}
			}
			float front = 160f * Mathf.Deg2Rad;
			float[] hem = Hems(stood, still, slits, cut, front);
			var made = new Vector3[stood.Length];
			swept = new float[stood.Length];
			for (int i = 0; i < stood.Length; i++)
			{
				Vector3 p = Closed(stood, slits, stood[i]);
				float share = p.y / cut.Shoulder, t = still[i] ? 0f : 1f - Smooth(Sweep1, Sweep0, share);
				swept[i] = t;
				if (t <= 0f && share > 1.12f || still[i])
				{
					made[i] = p;
					continue;
				}
				float angle = Mathf.Atan2(p.x, -p.z), far = new Vector2(p.x, p.z).magnitude, across1 = Mathf.Clamp(angle / front, -1f, 1f);
				(int ca, int cy) = Cell(p);
				float least = far;
				for (int dy = -1; dy <= 1; dy++)
				{
					for (int da = -1; da <= 1; da++)
					{
						int y = Mathf.Clamp(cy + dy, 0, up - 1), a = Mathf.Clamp(ca + da, 0, across - 1);
						least = Mathf.Min(least, inner[y * across + a]);
					}
				}
				// The edges are lifted a little: they have further to go, round the shoulder.
				float height = p.y + t * 0.04f * across1 * across1;
				// Its hem was cut to go over the hands: it is let down to one line.
				float place = (across1 * 0.5f + 0.5f) * (hem.Length - 1);
				float line = cut.Shoulder * 0.17f + t * 0.04f * across1 * across1, low = Mathf.Lerp(hem[(int)place], hem[Mathf.Min((int)place + 1, hem.Length - 1)], place - (int)place);
				height += (cut.Shoulder * 0.17f - low) * Smooth(0.62f, 0.2f, share);
				if (rim[i] && share < 0.5f && p.y < low + 0.06f)
				{
					height = line;
				}
				float edge = EdgeOf(cut, height);
				float to = angle * Mathf.Lerp(1f, edge / front, t);
				float down = 1f - Smooth(0.15f, 0.85f, share);
				// Folds, deeper the further down, none of them like the next.
				float fold = 0.5f + 0.32f * Mathf.Cos(across1 * 15.5f + 0.6f) + 0.18f * Mathf.Cos(across1 * 24f - 1.1f + share);
				// A hood lies on the back and the tops of the shoulders; what stands off the arms is only a lump.
				float lies = Mathf.Lerp(0.015f, 0.15f, Mathf.Max(Smooth(1.0f, 1.06f, share), Smooth(0.2f, 0.6f, Mathf.Cos(angle))));
				float over = Mathf.Lerp(Mathf.Min(lies, far - least), Mathf.Min(0.006f, far - least), t);
				float want = cut.Under.At(to, height) + Gap + over + t * down * 0.045f * fold + 0.06f * t * (1f - t) * Smooth(0.7f, 1.3f, Mathf.Abs(to));
				// On the shoulders it is only drawn in, and nothing there is let out.
				float close = Smooth(1.12f, 1.0f, share), hood = Smooth(0.3f, 0.7f, Mathf.Cos(angle)) * Smooth(0.88f, 0.96f, share);
				float at = Mathf.Lerp(far, t > 0f ? want : Mathf.Min(far, want), Mathf.Max(t, close) * (1f - hood));
				at = Mathf.Max(at, (cut.Under.At(to, height) + Gap) * Smooth(1.16f, 1.1f, share));
				made[i] = new Vector3(Mathf.Sin(to) * at, height, -Mathf.Cos(to) * at);
			}
			// The clasp lies on what is under the cloak, at its front.
			int[] clasp = Enumerable.Range(0, stood.Length).Where(i => still[i]).ToArray();
			if (clasp.Length > 0)
			{
				float back = clasp.Min(i => stood[i].z), high = clasp.Average(i => stood[i].y), lies = cut.Under.At(Mathf.PI, high) + 0.01f;
				// Its rings are sewn to the edges.
				float[] edge = Enumerable.Range(0, stood.Length).Where(i => !still[i] && Mathf.Abs(made[i].y - high) < 0.03f && made[i].z > 0f && Mathf.Abs(made[i].x) < cut.Half * 0.5f).Select(i => made[i].z).ToArray();
				lies = edge.Length > 0 ? edge.Average() : lies;
				foreach (int i in clasp)
				{
					made[i] = new Vector3(stood[i].x, stood[i].y, lies + (stood[i].z - back) * 0.4f);
				}
			}
			return made;
		}

		/// <summary>How far down the cloth goes, from the one edge round the back to the other.</summary>
		private static float[] Hems(Vector3[] stood, bool[] still, IReadOnlyList<int[]> slits, Cut cut, float front)
		{
			var hem = new float[81];
			Array.Fill(hem, float.MaxValue);
			for (int i = 0; i < stood.Length; i++)
			{
				if (!still[i] && stood[i].y < cut.Shoulder * 0.5f)
				{
					Vector3 p = Closed(stood, slits, stood[i]);
					float at = (Mathf.Clamp(Mathf.Atan2(p.x, -p.z) / front, -1f, 1f) * 0.5f + 0.5f) * (hem.Length - 1);
					for (int k = (int)at; k <= Mathf.Min(hem.Length - 1, (int)at + 1); k++)
					{
						hem[k] = Mathf.Min(hem[k], p.y);
					}
				}
			}
			for (int k = 1; k < hem.Length; k++)
			{
				hem[k] = hem[k] < float.MaxValue ? hem[k] : hem[k - 1];
			}
			for (int k = hem.Length - 2; k >= 0; k--)
			{
				hem[k] = hem[k] < float.MaxValue ? hem[k] : hem[k + 1];
			}
			return hem;
		}

		/// <summary>A point as if the slits for the hands were sewn up: what is past one is brought up to its other side.</summary>
		private static Vector3 Closed(Vector3[] stood, IReadOnlyList<int[]> slits, Vector3 p)
		{
			float angle = Mathf.Atan2(p.x, -p.z), far = new Vector2(p.x, p.z).magnitude;
			foreach (int[] slit in slits)
			{
				float from = float.MaxValue, to = float.MinValue;
				for (int k = 0; k + 1 < slit.Length; k += 2)
				{
					Vector3 a = stood[slit[k]], b = stood[slit[k + 1]];
					if ((a.y - p.y) * (b.y - p.y) <= 0f)
					{
						float t = a.y != b.y ? (p.y - a.y) / (b.y - a.y) : 0f, on = Mathf.Abs(Mathf.Atan2(Mathf.Lerp(a.x, b.x, t), -Mathf.Lerp(a.z, b.z, t)));
						from = Mathf.Min(from, on);
						to = Mathf.Max(to, on);
					}
				}
				if (from < to && stood[slit[0]].x * p.x > 0f && Mathf.Abs(angle) > from)
				{
					angle -= Mathf.Sign(angle) * (Mathf.Min(Mathf.Abs(angle), to) - from);
				}
			}
			return new Vector3(Mathf.Sin(angle) * far, p.y, -Mathf.Cos(angle) * far);
		}

		/// <summary>
		/// Draws the slits for the hands shut: both sides of each are brought together where its middle was, and the cloth beside it
		/// is let after them. The second is which vertices are then one point.
		/// </summary>
		internal static (Func<Vector3[], Vector3[]> Shut, int[] Points) Slits(Mesh mesh, Func<Vector3[]> placed)
		{
			const float ease = 0.6f;
			int[] triangles = mesh.triangles;
			(int[] pointOf, bool[] still, _, List<int[]> slits) = Read(mesh.vertices, triangles);
			Vector3[] Drawn(Vector3[] at) => at.Select((p, i) =>
			{
				float angle = Mathf.Atan2(p.x, -p.z), far = new Vector2(p.x, p.z).magnitude, turn = Mathf.Abs(angle);
				foreach (int[] slit in slits)
				{
					float from = float.MaxValue, to = float.MinValue;
					for (int k = 0; k + 1 < slit.Length; k += 2)
					{
						Vector3 a = at[slit[k]], b = at[slit[k + 1]];
						if ((a.y - p.y) * (b.y - p.y) <= 0f)
						{
							float t = a.y != b.y ? (p.y - a.y) / (b.y - a.y) : 0f, on = Mathf.Abs(Mathf.Atan2(Mathf.Lerp(a.x, b.x, t), -Mathf.Lerp(a.z, b.z, t)));
							from = Mathf.Min(from, on);
							to = Mathf.Max(to, on);
						}
					}
					if (!still[i] && from < to && at[slit[0]].x * p.x > 0f)
					{
						float middle = (from + to) * 0.5f;
						turn = turn >= to ? turn + (middle - to) * Smooth(ease, 0f, turn - to) : turn <= from ? turn + (middle - from) * Smooth(ease, 0f, from - turn) : middle;
					}
				}
				turn *= Mathf.Sign(angle);
				return new Vector3(Mathf.Sin(turn) * far, p.y, -Mathf.Cos(turn) * far);
			}).ToArray();
			var on = new HashSet<int>(slits.SelectMany(s => s));
			int[] sewn = Sew(Drawn(placed()), pointOf.Select(p => on.Contains(p) ? 1f : 0f).ToArray(), triangles, pointOf);
			return (at => Joined(Drawn(at), sewn), sewn);
		}

		/// <summary>The angle from the back at which the cloth's edge hangs at a height.</summary>
		private static float EdgeOf(Cut cut, float height)
		{
			float want = HalfWidth(height / cut.Shoulder) * cut.Half, angle = 0.2f;
			while (angle < 1.35f && (cut.Under.At(angle, height) + Gap) * Mathf.Sin(angle) < want)
			{
				angle += 0.02f;
			}
			return angle;
		}

		/// <summary>
		/// Makes a cloak's mesh hang down the back, in all its shapes. What has gone to the back is no longer skinned to the arms but
		/// to the trunk, and below the hips a little to both legs.
		/// </summary>
		/// <param name="cutOf">The cut for a shape of the mesh by its name; for none as it was made.</param>
		public static void Apply(Mesh mesh, string[] bones, float armsDown, Func<string, Cut> cutOf, IReadOnlyList<(Mesh Mesh, string[] Bones)> under, Func<string, (Mesh, string[])> who)
		{
			Vector3[] vertices = mesh.vertices, normals = mesh.normals;
			int[] triangles = mesh.triangles;
			BoneWeight[] weights = mesh.boneWeights;
			(int[] pointOf, bool[] still, bool[] rim, List<int[]> slits) = Read(vertices, triangles);
			float shoulder = ClothStand.Standing(mesh, bones, 0f)[Array.IndexOf(bones, "LeftUpperArm")].m13;
			Vector3[] hung = Hang(ClothStand.Stand(mesh, bones, armsDown, vertices, false), still, rim, slits, cutOf(null), out float[] swept);
			int[] sewn = Sew(hung, swept, triangles, pointOf);
			swept = Joined(swept.Select(t => new Vector3(t, 0f, 0f)).ToArray(), sewn).Select(t => t.x).ToArray();
			Vector3[] Off(string name, Vector3[] at) => Cleared(at, Stood(name, under, who(name)), triangles, sewn, shoulder);
			hung = Off(null, Eased(Joined(hung, sewn), swept, triangles, sewn, cutOf(null)));
			int Bone(string name) => Array.IndexOf(bones, name);
			(int Bone, float At)[] trunk = { (Bone("UpperChest"), 0.94f), (Bone("Chest"), 0.86f), (Bone("Spine"), 0.77f), (Bone("Hips"), 0.68f) };
			int left = Bone("LeftUpperLeg"), right = Bone("RightUpperLeg");
			var made = new BoneWeight[weights.Length];
			// Over the outer shoulder it goes on following the arm, which would come through it.
			float[] let = swept.Select((t, i) => t * (1f - Smooth(0.86f, 0.94f, hung[i].y / shoulder) * Smooth(0.6f, 1.1f, Mathf.Abs(Mathf.Atan2(hung[i].x, -hung[i].z))))).ToArray();
			for (int i = 0; i < weights.Length; i++)
			{
				var to = new Dictionary<int, float>();
				void Add(int bone, float share) => to[bone] = to.GetValueOrDefault(bone) + share;
				float share = hung[i].y / shoulder, leg = 0.5f * Smooth(0.6f, 0.3f, share), side = Mathf.Clamp(hung[i].x / 0.2f, -0.5f, 0.5f);
				foreach ((int bone, float weight) in ClothStand.Hold(weights[sewn[i]]))
				{
					Add(bone, weight * (1f - let[i]));
				}
				int k = 0;
				while (k < trunk.Length - 1 && share < trunk[k + 1].At)
				{
					k++;
				}
				float next = k < trunk.Length - 1 ? Mathf.Clamp01((trunk[k].At - share) / (trunk[k].At - trunk[k + 1].At)) : 0f;
				Add(trunk[k].Bone, let[i] * (1f - next) * (1f - leg));
				Add(trunk[Mathf.Min(k + 1, trunk.Length - 1)].Bone, let[i] * next * (1f - leg));
				Add(left, let[i] * leg * (0.5f - side));
				Add(right, let[i] * leg * (0.5f + side));
				made[i] = ClothCut.Packed(to);
			}
			// What lies on the shoulders and what hangs over the legs goes with them.
			made = ClothCut.Follow(mesh, bones, hung, sewn, under, made, ClothShape.Back, still);
			var shapes = Enumerable.Range(0, mesh.blendShapeCount).Select(mesh.GetBlendShapeName).Select(name =>
				(name, Off(name, Eased(Joined(Hang(ClothStand.Stand(mesh, bones, armsDown, Shaped(mesh, name), false, who(name)), still, rim, slits, cutOf(name), out _), sewn), swept, triangles, sewn, cutOf(name))))).ToArray();
			// Free from under the shoulder blades down, wholly so from the knees.
			mesh.colors = hung.Select((v, i) => new Color(swept[i] * Smooth(0.92f, 0.35f, v.y / shoulder), 0f, 0f, 1f)).ToArray();
			ClothCut.Set(mesh, bones, armsDown, hung, made, shapes, who, sewn, i => swept[i] > 0f || hung[i].y < shoulder * 1.12f);
		}

		/// <summary>
		/// Which vertices become one when what lies edge to edge is sewn together: the hand slits, and the cracks between the parts a
		/// model is made of, which would gape once the cloth moves. For each vertex the first of its group.
		/// </summary>
		private static int[] Sew(Vector3[] at, float[] swept, int[] triangles, int[] pointOf)
		{
			const float near = 0.04f;
			var edges = new Dictionary<(int, int), int>();
			for (int t = 0; t < triangles.Length; t += 3)
			{
				for (int e = 0; e < 3; e++)
				{
					int a = pointOf[triangles[t + e]], b = pointOf[triangles[t + (e + 1) % 3]];
					if (a != b)
					{
						(int, int) edge = (Mathf.Min(a, b), Mathf.Max(a, b));
						edges[edge] = edges.GetValueOrDefault(edge) + 1;
					}
				}
			}
			var along = new Dictionary<int, List<int>>();
			foreach (((int a, int b), int count) in edges)
			{
				if (count == 1 && swept[a] > 0f && swept[b] > 0f)
				{
					(along.TryGetValue(a, out List<int> of) ? of : along[a] = new List<int>()).Add(b);
					(along.TryGetValue(b, out of) ? of : along[b] = new List<int>()).Add(a);
				}
			}
			int[] group = pointOf.ToArray();
			int Find(int i)
			{
				while (group[i] != i)
				{
					i = group[i] = group[group[i]];
				}
				return i;
			}
			foreach (int from in along.Keys)
			{
				// How far each is along the edge: what is near that way is only the next piece of the same edge.
				var way = new Dictionary<int, float> { [from] = 0f };
				var next = new Queue<int>();
				next.Enqueue(from);
				while (next.Count > 0)
				{
					int i = next.Dequeue();
					foreach (int j in along[i])
					{
						float far = way[i] + (at[i] - at[j]).magnitude;
						if (far < 0.1f && (!way.TryGetValue(j, out float was) || far < was - 1e-5f))
						{
							way[j] = far;
							next.Enqueue(j);
						}
					}
				}
				int best = -1;
				float least = near;
				foreach (int to in along.Keys)
				{
					float far = (at[to] - at[from]).magnitude;
					if (to != from && far < least && !along[from].Contains(to) && (!way.TryGetValue(to, out float round) || round > far * 2.2f))
					{
						(best, least) = (to, far);
					}
				}
				if (best >= 0)
				{
					group[Find(from)] = Find(best);
				}
			}
			return pointOf.Select(Find).ToArray();
		}

		/// <summary>Where it turns from lying on the shoulder to hanging behind it, the cloth is evened out, an edge along itself, and laid over the shoulder again.</summary>
		private static Vector3[] Eased(Vector3[] at, float[] swept, int[] triangles, int[] group, Cut cut)
		{
			var edges = new Dictionary<(int, int), int>();
			for (int t = 0; t < triangles.Length; t += 3)
			{
				for (int e = 0; e < 3; e++)
				{
					int a = group[triangles[t + e]], b = group[triangles[t + (e + 1) % 3]];
					if (a != b)
					{
						(int, int) edge = (Mathf.Min(a, b), Mathf.Max(a, b));
						edges[edge] = edges.GetValueOrDefault(edge) + 1;
					}
				}
			}
			bool[] rim = new bool[at.Length];
			foreach (((int a, int b), int count) in edges)
			{
				rim[a] |= count == 1;
				rim[b] |= count == 1;
			}
			float[] ease = swept.Select((t, i) => Smooth(0f, 0.15f, t) * Smooth(0.8f, 0.9f, at[i].y / cut.Shoulder) * Smooth(0.5f, 0.9f, Mathf.Abs(Mathf.Atan2(at[i].x, -at[i].z))) * Smooth(2.5f, 1.9f, Mathf.Abs(Mathf.Atan2(at[i].x, -at[i].z)))).ToArray();
			var made = at.ToArray();
			for (int pass = 0; pass < 12; pass++)
			{
				var sum = new Vector3[at.Length];
				var by = new int[at.Length];
				foreach (((int a, int b), int count) in edges)
				{
					if (!rim[a] || count == 1)
					{
						sum[a] += made[b];
						by[a]++;
					}
					if (!rim[b] || count == 1)
					{
						sum[b] += made[a];
						by[b]++;
					}
				}
				for (int i = 0; i < made.Length; i++)
				{
					if (by[i] < 2 || ease[i] <= 0f)
					{
						continue;
					}
					Vector3 p = Vector3.Lerp(made[i], sum[i] / by[i], (rim[i] ? 0.3f : 0.6f) * ease[i]);
					float angle = Mathf.Atan2(p.x, -p.z), far = new Vector2(p.x, p.z).magnitude, least = cut.Under.At(angle, p.y) + Gap + 0.02f * ease[i];
					made[i] = far < least ? new Vector3(Mathf.Sin(angle) * least, p.y, -Mathf.Cos(angle) * least) : p;
				}
			}
			return group.Select(g => made[g]).ToArray();
		}

		/// <summary>The same with each group at the middle of what it is made of.</summary>
		private static Vector3[] Joined(Vector3[] at, int[] group)
		{
			var sum = new Vector3[at.Length];
			var count = new int[at.Length];
			for (int i = 0; i < at.Length; i++)
			{
				sum[group[i]] += at[i];
				count[group[i]]++;
			}
			return group.Select(g => sum[g] / count[g]).ToArray();
		}

		/// <summary>For each vertex the way back from standing with its arms down to the pose the mesh is kept in.</summary>
		internal static Matrix4x4[] Backs(Mesh mesh, string[] bones, float armsDown, BoneWeight[] weights, (Mesh, string[]) who = default)
		{
			Matrix4x4[] stood = ClothStand.Standing(mesh, bones, armsDown, who), binds = mesh.bindposes, move = stood.Select((s, b) => s * binds[b]).ToArray();
			return weights.Select(w =>
			{
				var sum = new Matrix4x4();
				foreach ((int bone, float share) in ClothStand.Hold(w))
				{
					for (int k = 0; k < 16 && share > 0f; k++)
					{
						sum[k] += move[bone][k] * share;
					}
				}
				return sum.inverse;
			}).ToArray();
		}

		/// <summary>
		/// Moves cloth that lies in, or all but in, what it is worn over out of it, about the shoulders, and what is next to it along with
		/// it. Only what lies close: a fold that goes round something else is let be.
		/// </summary>
		internal static Vector3[] Cleared(Vector3[] at, (Vector3[] At, int[] Triangles, Func<int, bool> Arm)[] under, int[] triangles, int[] points, float shoulder, float low = 0.8f, bool arms = false)
		{
			const float gap = 0.02f, near = 0.06f;
			Vector3[][] faces = under.Select(u => Normals(u.At, u.Triangles, Points(u.At))).ToArray();
			var made = (Vector3[])at.Clone();
			for (int turn = 0; turn < 3; turn++)
			{
				var push = new Vector3[at.Length];
				for (int i = 0; i < at.Length; i++)
				{
					if (points[i] != i || made[i].y < shoulder * low || made[i].y > shoulder * 1.08f)
					{
						continue;
					}
					// At the neck a collar's inside is as near as its outside.
					float beside = Smooth(0.05f, 0.1f, Mathf.Abs(made[i].x));
					// The robe hides the body beneath it: what is nearest counts.
					float best = near * near;
					for (int u = 0; u < under.Length; u++)
					{
						for (int k = 0; k < under[u].At.Length; k++)
						{
							if (arms && !under[u].Arm(k))
							{
								continue;
							}
							Vector3 to = made[i] - under[u].At[k];
							float far = to.sqrMagnitude;
							if (far < best)
							{
								best = far;
								push[i] = faces[u][k] * (Mathf.Max(0f, gap - Vector3.Dot(to, faces[u][k])) * beside);
							}
						}
					}
				}
				for (int pass = 0; pass < 3; pass++)
				{
					var sum = new Vector3[at.Length];
					var count = new int[at.Length];
					for (int t = 0; t < triangles.Length; t++)
					{
						int a = points[triangles[t]], b = points[triangles[t % 3 == 2 ? t - 2 : t + 1]];
						sum[a] += push[b];
						sum[b] += push[a];
						count[a]++;
						count[b]++;
					}
					for (int i = 0; i < at.Length; i++)
					{
						Vector3 around = count[i] > 0 ? sum[i] / count[i] : Vector3.zero;
						push[i] = around.sqrMagnitude > push[i].sqrMagnitude ? around : push[i];
					}
				}
				for (int i = 0; i < at.Length; i++)
				{
					made[i] += push[points[i]];
				}
			}
			return made;
		}

		internal static Vector3[] Normals(Vector3[] at, int[] triangles, int[] pointOf)
		{
			var sum = new Vector3[pointOf.Length];
			for (int t = 0; t < triangles.Length; t += 3)
			{
				Vector3 face = Vector3.Cross(at[triangles[t + 1]] - at[triangles[t]], at[triangles[t + 2]] - at[triangles[t]]);
				for (int e = 0; e < 3; e++)
				{
					sum[pointOf[triangles[t + e]]] += face;
				}
			}
			return pointOf.Select(p => sum[p].normalized).ToArray();
		}

		/// <summary>For each vertex the first that lies where it does.</summary>
		internal static int[] Points(Vector3[] vertices)
		{
			var known = new Dictionary<Vector3Int, int>();
			return vertices.Select((v, i) =>
			{
				Vector3Int key = Vector3Int.RoundToInt(v / 0.0001f);
				return known.TryGetValue(key, out int first) ? first : known[key] = i;
			}).ToArray();
		}

		/// <summary>Which vertices are one point, which belong to small parts no cloth holds (a clasp), and the slits: closed rows of open edges on either side.</summary>
		private static (int[], bool[], bool[], List<int[]>) Read(Vector3[] vertices, int[] triangles)
		{
			int[] pointOf = Points(vertices);
			int[] with = Enumerable.Range(0, vertices.Length).ToArray();
			int Find(int[] group, int i)
			{
				while (group[i] != i)
				{
					i = group[i] = group[group[i]];
				}
				return i;
			}
			var edges = new Dictionary<(int, int), int>();
			for (int t = 0; t < triangles.Length; t += 3)
			{
				for (int e = 0; e < 3; e++)
				{
					int a = pointOf[triangles[t + e]], b = pointOf[triangles[t + (e + 1) % 3]];
					with[Find(with, a)] = Find(with, b);
					if (a != b)
					{
						(int, int) edge = (Mathf.Min(a, b), Mathf.Max(a, b));
						edges[edge] = edges.GetValueOrDefault(edge) + 1;
					}
				}
			}
			Dictionary<int, int> size = pointOf.Distinct().GroupBy(p => Find(with, p)).ToDictionary(g => g.Key, g => g.Count());
			bool[] still = pointOf.Select(p => size[Find(with, p)] < 200).ToArray();
			(int A, int B)[] open = edges.Where(e => e.Value == 1).Select(e => e.Key).ToArray();
			int[] row = Enumerable.Range(0, vertices.Length).ToArray();
			foreach ((int a, int b) in open)
			{
				row[Find(row, a)] = Find(row, b);
			}
			List<int[]> slits = open.GroupBy(e => Find(row, e.A)).Where(g => g.Count() >= 8 && g.Count() < 60 && Mathf.Abs(g.Average(e => vertices[e.A].x)) > 0.15f).Select(g => g.SelectMany(e => new[] { e.A, e.B }).ToArray()).ToList();
			var on = new HashSet<int>(open.SelectMany(e => new[] { e.A, e.B }));
			return (pointOf, still, pointOf.Select(p => on.Contains(p)).ToArray(), slits);
		}

		/// <summary>The cut for one shape, from what is under the cloak in that shape; the body last.</summary>
		internal static Cut CutOf(string shape, IReadOnlyList<(Mesh Mesh, string[] Bones)> under, float shoulder, (Mesh, string[]) who)
		{
			var stood = Stood(shape, under, who);
			return new Cut { Shoulder = shoulder, Half = stood[0].At.Where(v => Mathf.Abs(v.y - shoulder) < 0.03f).Max(v => Mathf.Abs(v.x)), Under = Measure(stood, shoulder) };
		}

		/// <summary>What is worn under a garment in one shape, standing with its arms at its sides, and what of it is an arm.</summary>
		internal static (Vector3[] At, int[] Triangles, Func<int, bool> Arm)[] Stood(string shape, IReadOnlyList<(Mesh Mesh, string[] Bones)> under, (Mesh, string[]) who = default)
		{
			return under.Select(u =>
			{
				bool[] arm = u.Mesh.boneWeights.Select(w => u.Bones[w.boneIndex0].Contains("Arm") || u.Bones[w.boneIndex0].Contains("Hand")).ToArray();
				return (At: ClothStand.Stand(u.Mesh, u.Bones, ClothCut.AtSides, Shaped(u.Mesh, shape), false, who), Triangles: u.Mesh.triangles, Arm: (Func<int, bool>)(i => arm[i]));
			}).ToArray();
		}

		internal static Vector3[] Shaped(Mesh mesh, string shape)
		{
			Vector3[] at = mesh.vertices;
			int s = string.IsNullOrEmpty(shape) ? -1 : mesh.GetBlendShapeIndex(shape);
			if (s < 0)
			{
				return at;
			}
			Vector3[] add = new Vector3[at.Length], normals = new Vector3[at.Length];
			mesh.GetBlendShapeFrameVertices(s, mesh.GetBlendShapeFrameCount(s) - 1, add, normals, null);
			return at.Select((v, i) => v + add[i]).ToArray();
		}
	}
}
