using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>How a garment's mesh is made from the model it was drawn as.</summary>
	public enum ClothShape
	{
		/// <summary>As it was drawn.</summary>
		AsDrawn,
		/// <summary>A cloak that is worn round both arms, taken in to what is under it.</summary>
		Wrap,
		/// <summary>A cloak that hangs down the back, behind both arms; its hood and what lies on the shoulders stay as drawn.</summary>
		Back,
		/// <summary>A robe, its skirt taken in to hang straight down from the belt.</summary>
		Skirt,
	}

	/// <summary>
	/// Takes a garment in that was modelled wider than who wears it: at each height it is drawn together, across and from front
	/// to back, until it is no wider than what is under it and its <see cref="ClothGarment.Ease"/>. Done with the arms let down,
	/// as it hangs. Folds, seams and holes stay where they are in it, and nothing is ever let out.
	/// </summary>
	internal static class ClothCut
	{
		/// <summary>How far down the arms of who walks hang, degrees.</summary>
		internal const float AtSides = 84f;

		/// <summary>How far apart the heights are it is measured at, metres.</summary>
		private const float Step = 0.05f;

		/// <summary>At one height: how much of its width and of its depth stays, and how its middle moves from front to back.</summary>
		public struct Row
		{
			public float Height, Across, Through, Middle, To;
		}

		/// <summary>Cuts a mesh to a shape.</summary>
		public static void To(Mesh mesh, string[] bones, ClothShape shape, float armsDown, float ease, IReadOnlyList<(Mesh, string[])> under, (Mesh, string[]) male, (Mesh, string[]) female)
		{
			if (shape == ClothShape.AsDrawn)
			{
				return;
			}
			// A robe has sleeves of its own, and is cut as it stands on who walks.
			armsDown = shape == ClothShape.Skirt ? AtSides : armsDown;
			// A garment has one mesh for both bodies, and a shape for the female, whose bones are elsewhere.
			(Mesh, string[]) Who(string name) => name == "Female" ? female : default;
			Matrix4x4[] stood = ClothStand.Standing(mesh, bones, 0f);
			float shoulder = stood[Array.IndexOf(bones, "LeftUpperArm")].m13;
			if (shape == ClothShape.Back)
			{
				var cuts = new Dictionary<string, ClothDrape.Cut>();
				ClothDrape.Apply(mesh, bones, armsDown, name => cuts.TryGetValue(name ?? string.Empty, out ClothDrape.Cut cut) ? cut : cuts[name ?? string.Empty] = ClothDrape.CutOf(name, under.Append(name == "Female" ? female : male).ToArray(), shoulder, Who(name)), under.Append(male).ToArray(), Who);
				return;
			}
			// A skirt is let be over the hips: from there up it lies on the body as it was drawn.
			float from = shape == ClothShape.Skirt ? stood[Array.IndexOf(bones, "Hips")].m13 + 0.06f : shoulder;
			// And its sleeves are.
			bool[] arm = mesh.boneWeights.Select(w => shape == ClothShape.Skirt && ClothStand.Hold(w).Any(h => h.Item2 > 0f && (bones[h.Item1].Contains("Arm") || bones[h.Item1].Contains("Hand") || bones[h.Item1].Contains("Shoulder")))).ToArray();
			int[] points = null;
			Func<Vector3[], Vector3[]> shut = null;
			Vector3[] Placed(string name)
			{
				Vector3[] garment = ClothStand.Stand(mesh, bones, armsDown, ClothDrape.Shaped(mesh, name), false, Who(name));
				var beneath = ClothDrape.Stood(name, under.Append(name == "Female" ? female : male).ToArray(), Who(name));
				IReadOnlyList<Vector3[]> extents = beneath.Select(u => shape == ClothShape.Skirt ? u.At.Where((_, i) => !u.Arm(i)).ToArray() : u.At).ToArray();
				var fit = new Fit { Rows = Measure(garment, extents, ease, from), Under = ClothDrape.Measure(beneath, shoulder, shape == ClothShape.Wrap, false), From = from };
				Vector3[] set = garment.Select((v, i) => arm[i] ? v : fit.Place(v)).ToArray();
				if (shape != ClothShape.Wrap)
				{
					return set;
				}
				if (shut == null)
				{
					(shut, points) = ClothDrape.Slits(mesh, () => set);
				}
				return ClothDrape.Cleared(shut(set), beneath, mesh.triangles, points, shoulder);
			}
			Vector3[] placed = Placed(null);
			points ??= ClothDrape.Points(mesh.vertices);
			Set(mesh, bones, AtSides, placed, Follow(mesh, bones, placed, points, under.Append(male).ToArray(), mesh.boneWeights, shape, arm), Enumerable.Range(0, mesh.blendShapeCount).Select(mesh.GetBlendShapeName).Select(n => (n, Placed(n))).ToArray(), Who, points, _ => true);
		}

		/// <summary>
		/// What moves each vertex: where it lies on something, what moves that, so that neither comes through the other; where it
		/// hangs free, what it was skinned to. Evened out over the cloth, or it would tear between the one and the other.
		/// </summary>
		/// <param name="leave">Those that keep what they have.</param>
		internal static BoneWeight[] Follow(Mesh mesh, string[] bones, Vector3[] stood, int[] points, IReadOnlyList<(Mesh Mesh, string[] Bones)> under, BoneWeight[] have, ClothShape shape, bool[] leave)
		{
			var beneath = under.Select(u => (At: ClothStand.Stand(u.Mesh, u.Bones, AtSides, u.Mesh.vertices, false), Weights: u.Mesh.boneWeights, Arm: u.Mesh.boneWeights.Select(w => u.Bones[w.boneIndex0].Contains("Arm") || u.Bones[w.boneIndex0].Contains("Hand")).ToArray(), Map: u.Bones.Select(n => Array.IndexOf(bones, On(n, shape))).ToArray())).ToArray();
			// A skirt and what hangs behind the arms has nothing to do with them.
			float shoulder = ClothStand.Standing(mesh, bones, 0f)[Array.IndexOf(bones, "LeftUpperArm")].m13;
			bool Beside(int i) => shape == ClothShape.Skirt || shape == ClothShape.Back && stood[i].y < shoulder * 0.9f;
			var mine = new Dictionary<int, float>[stood.Length];
			for (int i = 0; i < stood.Length; i++)
			{
				var to = mine[i] = new Dictionary<int, float>();
				if (points[i] != i)
				{
					continue;
				}
				float share = 0f;
				if (!leave[i])
				{
					// Of the few nearest, or it would jump from one to the next.
					var near = new List<(float Far, int Of, int At)>();
					for (int u = 0; u < beneath.Length; u++)
					{
						for (int k = 0; k < beneath[u].At.Length; k++)
						{
							float far = (beneath[u].At[k] - stood[i]).sqrMagnitude;
							if (far < Reach * Reach && !(beneath[u].Arm[k] && Beside(i)))
							{
								near.Add((Mathf.Sqrt(far), u, k));
							}
						}
					}
					near.Sort((a, b) => a.Far.CompareTo(b.Far));
					float total = 0f;
					share = near.Count > 0 ? 1f - Mathf.Clamp01((near[0].Far - 0.06f) / (Reach - 0.06f)) : 0f;
					for (int n = 0; n < Mathf.Min(near.Count, 8); n++)
					{
						total += 1f / (0.005f + near[n].Far);
					}
					for (int n = 0; n < Mathf.Min(near.Count, 8); n++)
					{
						foreach ((int bone, float weight) in ClothStand.Hold(beneath[near[n].Of].Weights[near[n].At]))
						{
							int b = beneath[near[n].Of].Map[bone];
							if (weight > 0f && b >= 0)
							{
								to[b] = to.GetValueOrDefault(b) + weight * share / ((0.005f + near[n].Far) * total);
							}
						}
					}
				}
				foreach ((int bone, float weight) in ClothStand.Hold(have[i]))
				{
					to[bone] = to.GetValueOrDefault(bone) + weight * (1f - share);
				}
			}
			int[] triangles = mesh.triangles;
			var ring = new HashSet<int>[stood.Length];
			for (int t = 0; t < triangles.Length; t++)
			{
				int a = points[triangles[t]], b = points[triangles[t % 3 == 2 ? t - 2 : t + 1]];
				(ring[a] ??= new HashSet<int>()).Add(b);
				(ring[b] ??= new HashSet<int>()).Add(a);
			}
			for (int pass = 0; pass < (shape == ClothShape.Skirt ? 1 : 2) * Evened; pass++)
			{
				var next = new Dictionary<int, float>[stood.Length];
				for (int i = 0; i < stood.Length; i++)
				{
					if (points[i] != i || leave[i] || ring[i] == null)
					{
						next[i] = mine[i];
						continue;
					}
					var to = next[i] = new Dictionary<int, float>();
					foreach ((int bone, float weight) in mine[i])
					{
						to[bone] = weight * 0.5f;
					}
					float each = 0.5f / ring[i].Count;
					foreach (int j in ring[i])
					{
						foreach ((int bone, float weight) in mine[j])
						{
							to[bone] = to.GetValueOrDefault(bone) + weight * each;
						}
					}
				}
				mine = next;
			}
			return points.Select((p, i) => leave[i] ? have[i] : Packed(mine[p])).ToArray();
		}

		/// <summary>Farther than this from what is under it cloth hangs free, metres; and how often its weights are evened out.</summary>
		private const float Reach = 0.16f;
		private const int Evened = 6;

		/// <summary>What cloth follows for a bone of what is under it: over a hand it hangs from the wrist, over a foot from the shin.</summary>
		private static string On(string bone, ClothShape shape)
		{
			string side = bone.StartsWith("Left", StringComparison.Ordinal) ? "Left" : "Right";
			return bone.Contains("Hand") ? side + "LowerArm" : bone.Contains("Foot") || bone.Contains("Toe") ? side + "LowerLeg" : bone;
		}

		internal static BoneWeight Packed(Dictionary<int, float> weights)
		{
			KeyValuePair<int, float>[] most = weights.Where(w => w.Value > 0f).OrderByDescending(w => w.Value).Take(4).ToArray();
			float all = most.Sum(w => w.Value);
			(int, float) Of(int n) => n < most.Length ? (most[n].Key, most[n].Value / all) : (0, 0f);
			var packed = new BoneWeight();
			(packed.boneIndex0, packed.weight0) = Of(0);
			(packed.boneIndex1, packed.weight1) = Of(1);
			(packed.boneIndex2, packed.weight2) = Of(2);
			(packed.boneIndex3, packed.weight3) = Of(3);
			return packed;
		}

		/// <summary>Gives a mesh its cut: where it stands with its arms down, in every shape, and what moves it.</summary>
		/// <param name="armsDown">How far down the arms hang under it as it stands.</param>
		/// <param name="points">Which vertices are one point.</param>
		/// <param name="lit">Which have been moved, and are lit by how they lie now.</param>
		internal static void Set(Mesh mesh, string[] bones, float armsDown, Vector3[] stood, BoneWeight[] weights, IReadOnlyList<(string Name, Vector3[] At)> shapes, Func<string, (Mesh, string[])> who, int[] points, Func<int, bool> lit)
		{
			// Back into the pose the mesh is kept in.
			Matrix4x4[] back = ClothDrape.Backs(mesh, bones, armsDown, weights);
			Vector3[] facing = ClothDrape.Normals(stood, mesh.triangles, points), normals = mesh.normals;
			Vector3[] kept = stood.Select((v, i) => back[i].MultiplyPoint3x4(v)).ToArray();
			mesh.vertices = kept;
			// Where cloth is folded flat its sides cancel out: there as it was.
			mesh.normals = normals.Select((n, i) => lit(i) && facing[i].sqrMagnitude > 0.5f ? back[i].MultiplyVector(facing[i]).normalized : n.sqrMagnitude > 0.5f ? n.normalized : Vector3.up).ToArray();
			mesh.boneWeights = weights;
			mesh.ClearBlendShapes();
			foreach ((string name, Vector3[] at) in shapes)
			{
				Matrix4x4[] from = who(name).Item1 != null ? ClothDrape.Backs(mesh, bones, armsDown, weights, who(name)) : back;
				mesh.AddBlendShapeFrame(name, 100f, at.Select((v, i) => from[i].MultiplyPoint3x4(v) - kept[i]).ToArray(), null, null);
			}
			mesh.RecalculateTangents();
			mesh.RecalculateBounds();
		}

		/// <summary>How one shape of a garment is taken in, and the outline of what is under it, which it stays outside of.</summary>
		private struct Fit
		{
			public Row[] Rows;
			public ClothDrape.Outline Under;
			public float From;

			public Vector3 Place(Vector3 at)
			{
				Row row = At(Rows, at.y);
				var to = new Vector3(at.x * row.Across, at.y, row.To + (at.z - row.Middle) * row.Through);
				float far = new Vector2(to.x, to.z).magnitude, angle = Mathf.Atan2(to.x, -to.z), least = (Under.At(angle, at.y) + Off) * Mathf.Clamp01((From - at.y) / 0.1f + 2f);
				return far < least && far > 0.01f ? new Vector3(to.x * least / far, to.y, to.z * least / far) : to;
			}
		}

		/// <summary>How far off what is under it a garment is cut at the least, metres.</summary>
		private const float Off = 0.02f;

		/// <summary>What to take in, from the garment and what is worn under it, all with the arms let down.</summary>
		/// <param name="shoulder">The height of the shoulder joints; over them it is let be, more the nearer the neck.</param>
		public static Row[] Measure(Vector3[] garment, IReadOnlyList<Vector3[]> under, float ease, float shoulder)
		{
			float low = garment.Min(v => v.y), high = garment.Max(v => v.y);
			int count = Mathf.CeilToInt((high - low) / Step) + 1;
			var rows = new Row[count];
			for (int i = 0; i < count; i++)
			{
				float height = low + i * Step;
				var row = new Row { Height = height, Across = 1f, Through = 1f };
				(float half, float back, float front) = Extent(new[] { garment }, height);
				(float inHalf, float inBack, float inFront) = Extent(under, height);
				row.Middle = row.To = (back + front) * 0.5f;
				if (half > 0f && inHalf > 0f)
				{
					// Close at the shoulders, wider down to the hem, or no stride has room in it.
					float down = Mathf.Clamp01((shoulder - height) / Mathf.Max(0.1f, shoulder - low)), room = ease * (0.25f + 0.75f * down);
					row.Across = Mathf.Min(1f, (inHalf + room * 0.5f) / half);
					row.Through = Mathf.Min(1f, (inFront - inBack + room) / Mathf.Max(0.01f, front - back));
					row.To = Mathf.Lerp(row.Middle, (inBack + inFront) * 0.5f, Mathf.Clamp01((1f - row.Through) * 5f));
				}
				float over = Mathf.Clamp01((height - shoulder) / 0.12f);
				row.Across = Mathf.Lerp(row.Across, 1f, over);
				row.Through = Mathf.Lerp(row.Through, 1f, over);
				row.To = Mathf.Lerp(row.To, row.Middle, over);
				rows[i] = row;
			}
			// No steps in it from one height to the next.
			for (int pass = 0; pass < 4; pass++)
			{
				Row[] was = rows.ToArray();
				for (int i = 0; i < count; i++)
				{
					Row a = was[Mathf.Max(0, i - 1)], b = was[i], c = was[Mathf.Min(count - 1, i + 1)];
					rows[i].Across = (a.Across + 2f * b.Across + c.Across) * 0.25f;
					rows[i].Through = (a.Through + 2f * b.Through + c.Through) * 0.25f;
					rows[i].Middle = (a.Middle + 2f * b.Middle + c.Middle) * 0.25f;
					rows[i].To = (a.To + 2f * b.To + c.To) * 0.25f;
				}
			}
			return rows;
		}

		/// <summary>How far from the middle anything reaches at a height, and how far back and to the front.</summary>
		private static (float Half, float Back, float Front) Extent(IReadOnlyList<Vector3[]> meshes, float height)
		{
			float half = 0f, back = float.MaxValue, front = float.MinValue;
			foreach (Vector3[] mesh in meshes)
			{
				foreach (Vector3 v in mesh)
				{
					if (Mathf.Abs(v.y - height) <= Step * 0.7f)
					{
						half = Mathf.Max(half, Mathf.Abs(v.x));
						back = Mathf.Min(back, v.z);
						front = Mathf.Max(front, v.z);
					}
				}
			}
			return back <= front ? (half, back, front) : (0f, 0f, 0f);
		}

		private static Row At(Row[] rows, float height)
		{
			float at = Mathf.Clamp((height - rows[0].Height) / Step, 0f, rows.Length - 1);
			int i = Mathf.Min((int)at, rows.Length - 2);
			Row a = rows[i], b = rows[i + 1];
			float t = at - i;
			return new Row { Height = height, Across = Mathf.Lerp(a.Across, b.Across, t), Through = Mathf.Lerp(a.Through, b.Through, t), Middle = Mathf.Lerp(a.Middle, b.Middle, t), To = Mathf.Lerp(a.To, b.To, t) };
		}
	}
}
