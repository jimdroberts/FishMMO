using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.Shared.Dungeons.Tests
{
	/// <summary>
	/// That the shapes everything in a great area is made of are whole and face outward: only a triangle's front is drawn, so a
	/// hole or a face turned inside out is something one looks right through.
	/// </summary>
	public class WorkMeshTests
	{
		private static readonly Vector3 Middle = new Vector3(3f, 2f, -4f);

		[Test]
		public void Block_IsClosedAndFacesOutward([Values(0f, 0.03f, 0.2f)] float cut, [Values(false, true)] bool far)
		{
			var mesh = new WorkMesh(far);
			mesh.Block(WorkMesh.Rock, Middle, new Vector3(1f, 0.7f, 0.5f), Quaternion.Euler(10f, 35f, 5f), cut);
			// The edges cut off a box take a little of it, never more than a third at these cuts.
			Assert.That(Volume(mesh), Is.InRange(1.4f * 1.33f, 2.81f));
			Assert.AreEqual(0, OpenEdges(mesh), "edges with nothing beyond them");
		}

		[Test]
		public void Lathe_FacesOutward_WhicheverWayItsOutlineRuns([Values(8, 14)] int sides)
		{
			// Heights and widths. Up the outside of a bowl, over its rim and down into it again, as the bowls, basins and urns are drawn.
			var bowl = new[] { new Vector2(0f, 0f), new Vector2(0.05f, 0.5f), new Vector2(0.6f, 1f), new Vector2(0.62f, 0.9f), new Vector2(0.2f, 0.4f), new Vector2(0.16f, 0f) };
			var post = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(1.5f, 0.4f), new Vector2(1.5f, 0f) };
			foreach (Vector2[] outline in new[] { bowl, post })
			{
				var mesh = new WorkMesh(false);
				mesh.Lathe(WorkMesh.Trim, Middle, sides, outline);
				Assert.Greater(Volume(mesh), 0.05f, outline == bowl ? "bowl" : "post");
				Assert.AreEqual(0, Twisted(mesh), "triangles turned away from the light that falls on them");
			}
		}

		[Test]
		public void Post_WithItsHeadAndItsSole_IsClosed()
		{
			var mesh = new WorkMesh(false);
			mesh.Post(WorkMesh.Rock, Middle, 3f, 0.5f, 6, 20f, 0.8f, 0.2f, 0.7f, true, true);
			Assert.Greater(Volume(mesh), 1f);
			Assert.AreEqual(0, OpenEdges(mesh), "edges with nothing beyond them");
		}

		/// <summary>What the triangles close in, positive when they face outward (clockwise is the front).</summary>
		private static float Volume(WorkMesh mesh)
		{
			float sum = 0f;
			foreach (List<int> list in mesh.Triangles)
			{
				for (int i = 0; i < list.Count; i += 3)
				{
					Vector3 a = mesh.Positions[list[i]] - Middle, b = mesh.Positions[list[i + 1]] - Middle, c = mesh.Positions[list[i + 2]] - Middle;
					sum += Vector3.Dot(a, Vector3.Cross(b, c)) / 6f;
				}
			}
			return sum;
		}

		/// <summary>Edges that no second triangle goes on from the other way about; points at one place are one.</summary>
		private static int OpenEdges(WorkMesh mesh)
		{
			var ends = new Dictionary<(Vector3Int, Vector3Int), int>();
			Vector3Int At(int i) => Vector3Int.RoundToInt(mesh.Positions[i] * 2000f);
			foreach (List<int> list in mesh.Triangles)
			{
				for (int i = 0; i < list.Count; i += 3)
				{
					for (int k = 0; k < 3; k++)
					{
						Vector3Int a = At(list[i + k]), b = At(list[i + (k + 1) % 3]);
						if (a == b)
						{
							continue;
						}
						ends[(a, b)] = ends.TryGetValue((a, b), out int there) ? there + 1 : 1;
						ends[(b, a)] = ends.TryGetValue((b, a), out there) ? there - 1 : -1;
					}
				}
			}
			int open = 0;
			foreach (int left in ends.Values)
			{
				open += left > 0 ? left : 0;
			}
			return open;
		}

		/// <summary>Triangles whose front looks the other way than their own points say.</summary>
		private static int Twisted(WorkMesh mesh)
		{
			int twisted = 0;
			foreach (List<int> list in mesh.Triangles)
			{
				for (int i = 0; i < list.Count; i += 3)
				{
					Vector3 a = mesh.Positions[list[i]], b = mesh.Positions[list[i + 1]], c = mesh.Positions[list[i + 2]], front = Vector3.Cross(b - a, c - a);
					Vector3 said = mesh.Normals[list[i]] + mesh.Normals[list[i + 1]] + mesh.Normals[list[i + 2]];
					twisted += front.sqrMagnitude > 1e-10f && Vector3.Dot(front, said) < 0f ? 1 : 0;
				}
			}
			return twisted;
		}
	}
}
