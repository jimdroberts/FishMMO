using System;
using System.Linq;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>How a skinned mesh stands with its arms let down, which is how a garment hangs.</summary>
	internal static class ClothStand
	{
		/// <summary>Where each bone stands with the arms let down, in the mesh's own space.</summary>
		/// <param name="who">The body whose bones they are; none for the one the mesh was made on.</param>
		internal static Matrix4x4[] Standing(Mesh mesh, string[] bones, float armsDown, (Mesh Mesh, string[] Bones) who = default)
		{
			Matrix4x4[] stood = mesh.bindposes.Select((b, i) => who.Mesh != null && Array.IndexOf(who.Bones, bones[i]) is int on && on >= 0 ? who.Mesh.bindposes[on].inverse : b.inverse).ToArray();
			foreach (string side in new[] { "Left", "Right" })
			{
				int arm = Array.IndexOf(bones, side + "UpperArm");
				if (arm < 0 || armsDown <= 0f)
				{
					continue;
				}
				Vector3 joint = stood[arm].MultiplyPoint3x4(Vector3.zero);
				Matrix4x4 turn = Matrix4x4.Translate(joint) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, joint.x < 0f ? armsDown : -armsDown)) * Matrix4x4.Translate(-joint);
				for (int b = 0; b < bones.Length; b++)
				{
					if (bones[b].StartsWith(side + "UpperArm") || bones[b].StartsWith(side + "LowerArm") || bones[b].StartsWith(side + "Hand"))
					{
						stood[b] = turn * stood[b];
					}
				}
			}
			return stood;
		}

		/// <summary>A mesh's points, or (<paramref name="ways"/>) what a shape adds to them, with the arms let down.</summary>
		internal static Vector3[] Stand(Mesh mesh, string[] bones, float armsDown, Vector3[] points, bool ways, (Mesh Mesh, string[] Bones) who = default)
		{
			if (armsDown <= 0f || bones == null)
			{
				return points;
			}
			Matrix4x4[] stood = Standing(mesh, bones, armsDown, who), binds = mesh.bindposes;
			Matrix4x4[] move = stood.Select((s, b) => s * binds[b]).ToArray();
			BoneWeight[] weights = mesh.boneWeights;
			return points.Select((p, i) =>
			{
				Vector3 sum = Vector3.zero;
				float total = 0f;
				foreach ((int bone, float share) in Hold(weights[i]))
				{
					if (share > 0f)
					{
						sum += (ways ? move[bone].MultiplyVector(p) : move[bone].MultiplyPoint3x4(p)) * share;
						total += share;
					}
				}
				return total > 0f ? sum / total : p;
			}).ToArray();
		}

		/// <summary>The bones a vertex is held by, and how much each holds.</summary>
		internal static (int, float)[] Hold(BoneWeight w) => new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) };
	}
}
