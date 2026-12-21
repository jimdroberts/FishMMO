using System.Collections.Generic;
using FishMMO.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The draw pools' merge (MeshPoolWriter): every part's submesh must draw exactly its own triangles, read the way the
	/// indirect args read them (raw indices from the submesh's start plus its base vertex),
	/// with each part's uv0 tiling and tag baked in, and anything it cannot write must come back null for the old merge.
	/// </summary>
	public class MeshPoolWriterTests
	{
		private static readonly Vector4 Identity = new Vector4(1f, 1f, 0f, 0f);
		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object o in made)
			{
				Object.DestroyImmediate(o);
			}
			made.Clear();
		}

		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		private struct FloatVertex
		{
			public Vector3 Position, Normal;
			public Vector2 Uv;
		}

		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		private struct HalfVertex
		{
			public Vector3 Position, Normal;
			public ushort U, V;
		}

		/// <summary>A mesh of two submeshes over separate vertex ranges, the second one indexed from a base vertex; uv0 in the given float format.</summary>
		private Mesh TwoSubmeshes(int seed, IndexFormat format, VertexAttributeFormat uvFormat = VertexAttributeFormat.Float32)
		{
			var random = new System.Random(seed);
			int a = 6 + seed % 3, b = 5 + seed % 4;
			var mesh = new Mesh { indexFormat = format };
			mesh.SetVertexBufferParams(a + b,
				new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
				new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord0, uvFormat, 2));
			var floats = new FloatVertex[a + b];
			var halves = new HalfVertex[a + b];
			for (int i = 0; i < a + b; i++)
			{
				var position = new Vector3((float)random.NextDouble(), i, seed);
				var uv = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
				floats[i] = new FloatVertex { Position = position, Normal = Vector3.up, Uv = uv };
				halves[i] = new HalfVertex { Position = position, Normal = Vector3.up, U = Mathf.FloatToHalf(uv.x), V = Mathf.FloatToHalf(uv.y) };
			}
			if (uvFormat == VertexAttributeFormat.Float16)
			{
				mesh.SetVertexBufferData(halves, 0, 0, a + b);
			}
			else
			{
				mesh.SetVertexBufferData(floats, 0, 0, a + b);
			}
			mesh.subMeshCount = 2;
			var first = new List<int>();
			for (int i = 0; i + 2 < a; i++)
			{
				first.AddRange(new[] { 0, i + 1, i + 2 });
			}
			var second = new List<int>();
			for (int i = 0; i + 2 < b; i++)
			{
				second.AddRange(new[] { i + 2, i + 1, 0 });
			}
			mesh.SetTriangles(first, 0);
			mesh.SetTriangles(second, 1, true, a);
			Assert.That(mesh.GetVertexAttributeFormat(VertexAttribute.TexCoord0), Is.EqualTo(uvFormat), "the test mesh holds the format asked for");
			made.Add(mesh);
			return mesh;
		}

		/// <summary>Vertices from the lowest to the highest one a submesh's indices reach.</summary>
		private static int RangeOf(Mesh mesh, int submesh)
		{
			int[] tris = mesh.GetIndices(submesh, true);
			int lo = int.MaxValue, hi = int.MinValue;
			foreach (int v in tris)
			{
				lo = Mathf.Min(lo, v);
				hi = Mathf.Max(hi, v);
			}
			return hi - lo + 1;
		}

		private Mesh Keep(Mesh mesh)
		{
			made.Add(mesh);
			return mesh;
		}

		/// <summary>The vertex (and its uv channels) each index of a submesh reaches, as the GPU reads it.</summary>
		private static List<(Vector3 Position, Vector2 Uv0, Vector2 Tag)> Drawn(Mesh mesh, int submesh, int tagChannel)
		{
			Vector3[] positions = mesh.vertices;
			var uv0 = new List<Vector2>();
			mesh.GetUVs(0, uv0);
			var tag = new List<Vector2>();
			if (tagChannel >= 0)
			{
				mesh.GetUVs(tagChannel, tag);
			}
			using Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(mesh);
			uint[] indices = data[0].indexFormat == IndexFormat.UInt32 ? data[0].GetIndexData<uint>().ToArray() : System.Array.ConvertAll(data[0].GetIndexData<ushort>().ToArray(), x => (uint)x);
			int start = (int)mesh.GetIndexStart(submesh), count = (int)mesh.GetIndexCount(submesh), baseVertex = (int)mesh.GetBaseVertex(submesh);
			var drawn = new List<(Vector3, Vector2, Vector2)>();
			for (int k = 0; k < count; k++)
			{
				int v = (int)indices[start + k] + baseVertex;
				drawn.Add((positions[v], uv0[v], tagChannel >= 0 ? tag[v] : Vector2.zero));
			}
			return drawn;
		}

		/// <summary>A part's own triangles as its source mesh draws them.</summary>
		private static List<(Vector3 Position, Vector2 Uv0, Vector2 Tag)> Own(Mesh mesh, int submesh)
		{
			Vector3[] positions = mesh.vertices;
			var uvs = new List<Vector2>();
			mesh.GetUVs(0, uvs);
			var own = new List<(Vector3, Vector2, Vector2)>();
			foreach (int v in mesh.GetIndices(submesh, true))
			{
				own.Add((positions[v], uvs[v], Vector2.zero));
			}
			return own;
		}

		[Test]
		public void EveryPart_DrawsExactlyItsOwnTriangles_FromOnlyTheVerticesItReaches()
		{
			Mesh m16 = TwoSubmeshes(1, IndexFormat.UInt16), m32 = TwoSubmeshes(2, IndexFormat.UInt32);
			var parts = new[]
			{
				new MeshPoolWriter.Part { Mesh = m16, Submesh = 1, UvST = Identity },
				new MeshPoolWriter.Part { Mesh = m32, Submesh = 0, UvST = Identity },
				new MeshPoolWriter.Part { Mesh = m16, Submesh = 0, UvST = Identity },
				new MeshPoolWriter.Part { Mesh = m32, Submesh = 1, UvST = Identity },
			};
			Mesh pool = Keep(MeshPoolWriter.Build("pool", parts, -1, false));
			Assert.That(pool, Is.Not.Null);
			Assert.That(pool.subMeshCount, Is.EqualTo(parts.Length));
			Assert.That(pool.indexFormat, Is.EqualTo(IndexFormat.UInt32));
			int vertices = 0, whole = 0;
			for (int i = 0; i < parts.Length; i++)
			{
				Assert.That(pool.GetBaseVertex(i), Is.EqualTo(0), "absolute indices, so consecutive parts draw as one run");
				Assert.That(Drawn(pool, i, -1), Is.EqualTo(Own(parts[i].Mesh, parts[i].Submesh)), "part " + i);
				vertices += RangeOf(parts[i].Mesh, parts[i].Submesh);
				whole += parts[i].Mesh.vertexCount;
			}
			Assert.That(pool.vertexCount, Is.EqualTo(vertices), "each part copies only the vertices its submesh reaches");
			Assert.That(pool.vertexCount, Is.LessThan(whole), "not every part's whole mesh");
			// Consecutive parts' index ranges follow one another (JoinSlotParts draws a run from the first one's start).
			for (int i = 1; i < parts.Length; i++)
			{
				Assert.That(pool.GetIndexStart(i), Is.EqualTo(pool.GetIndexStart(i - 1) + pool.GetIndexCount(i - 1)));
			}
		}

		[TestCase(VertexAttributeFormat.Float32)]
		[TestCase(VertexAttributeFormat.Float16)]
		public void ALookPool_BakesEachPartsTiling_AndTagsItsVertices(VertexAttributeFormat uvFormat)
		{
			Mesh mesh = TwoSubmeshes(3, IndexFormat.UInt16, uvFormat);
			var st0 = new Vector4(0.5f, 0.25f, 0.125f, 0.5f);
			var st1 = new Vector4(2f, 1f, 0f, 0.25f);
			var parts = new[]
			{
				new MeshPoolWriter.Part { Mesh = mesh, Submesh = 0, UvST = st0, Tag = 6 },
				new MeshPoolWriter.Part { Mesh = mesh, Submesh = 0, UvST = st1, Tag = 2 },
				new MeshPoolWriter.Part { Mesh = mesh, Submesh = 1, UvST = Identity, Tag = -1 },
			};
			Mesh pool = Keep(MeshPoolWriter.Build("looks", parts, 3, true));
			Assert.That(pool, Is.Not.Null);
			float tolerance = uvFormat == VertexAttributeFormat.Float32 ? 1e-6f : 2e-3f;
			for (int i = 0; i < parts.Length; i++)
			{
				var own = new List<(Vector3 Position, Vector2 Uv0, Vector2 Tag)>();
				Vector3[] positions = mesh.vertices;
				var uvs = new List<Vector2>();
				mesh.GetUVs(0, uvs);
				int[] tris = mesh.GetIndices(parts[i].Submesh, true);
				List<(Vector3 Position, Vector2 Uv0, Vector2 Tag)> drawn = Drawn(pool, i, 3);
				Assert.That(drawn.Count, Is.EqualTo(tris.Length));
				Vector4 st = parts[i].UvST;
				for (int k = 0; k < tris.Length; k++)
				{
					Vector2 uv = uvs[tris[k]];
					Assert.That(drawn[k].Position, Is.EqualTo(positions[tris[k]]), $"part {i} index {k}");
					Assert.That(drawn[k].Uv0.x, Is.EqualTo(uv.x * st.x + st.z).Within(tolerance), $"part {i} index {k} uv0.x");
					Assert.That(drawn[k].Uv0.y, Is.EqualTo(uv.y * st.y + st.w).Within(tolerance), $"part {i} index {k} uv0.y");
					Assert.That(drawn[k].Tag, Is.EqualTo(new Vector2(parts[i].Tag, 0f)), $"part {i} index {k} tag");
				}
			}
			// The source's own uv0 is untouched.
			var after = new List<Vector2>();
			mesh.GetUVs(0, after);
			Assert.That(after, Is.EqualTo(new List<Vector2>(TwoSubmeshesUvs(3, uvFormat))));
			// The tag has a stream of its own: the parts' stream is copied as it is.
			Assert.That(pool.GetVertexAttributeStream(VertexAttribute.TexCoord3), Is.EqualTo(1));
			Assert.That(pool.GetVertexAttributeFormat(VertexAttribute.TexCoord0), Is.EqualTo(uvFormat), "formats kept as the parts hold them");
		}

		private IEnumerable<Vector2> TwoSubmeshesUvs(int seed, VertexAttributeFormat uvFormat)
		{
			var uvs = new List<Vector2>();
			TwoSubmeshes(seed, IndexFormat.UInt16, uvFormat).GetUVs(0, uvs);
			return uvs;
		}

		[Test]
		public void WhatItCannotWrite_ComesBackNull_ForTheOldMerge()
		{
			Mesh mesh = TwoSubmeshes(4, IndexFormat.UInt16);
			// The tag channel is already one of the part's channels.
			mesh.SetUVs(3, new Vector2[mesh.vertexCount]);
			Assert.That(MeshPoolWriter.Build("taken", new[] { new MeshPoolWriter.Part { Mesh = mesh, Submesh = 0, UvST = Identity } }, 3, false), Is.Null);
			// Parts of different layouts.
			Mesh other = TwoSubmeshes(5, IndexFormat.UInt16);
			Assert.That(MeshPoolWriter.Build("mixed", new[]
			{
				new MeshPoolWriter.Part { Mesh = mesh, Submesh = 0, UvST = Identity },
				new MeshPoolWriter.Part { Mesh = other, Submesh = 0, UvST = Identity },
			}, -1, false), Is.Null);
			// An unreadable part.
			Mesh sealedMesh = TwoSubmeshes(6, IndexFormat.UInt16);
			sealedMesh.UploadMeshData(true);
			Assert.That(MeshPoolWriter.Build("sealed", new[] { new MeshPoolWriter.Part { Mesh = sealedMesh, Submesh = 0, UvST = Identity } }, -1, false), Is.Null);
			// A submesh with no indices.
			Mesh empty = TwoSubmeshes(7, IndexFormat.UInt16);
			empty.SetTriangles(new int[0], 0);
			Assert.That(MeshPoolWriter.Build("empty", new[] { new MeshPoolWriter.Part { Mesh = empty, Submesh = 0, UvST = Identity } }, -1, false), Is.Null);
		}
	}
}
