using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// Merges a draw pool's parts into one mesh, part i its submesh i, writing the final vertices and 32-bit indices once,
	/// straight into the mesh's own data, which the caller then uploads and frees (UploadMeshData(true)). It replaces
	/// Mesh.CombineMeshes plus SetUVs for the pools: those made the merged copy, a second whole copy for every channel
	/// added (SetUVs re-lays out the vertex buffer) and managed arrays of every vertex, all wasm heap on the web, where a
	/// heap never shrinks. Here the vertex bytes are copied as the parts hold them (same formats, compressed channels
	/// stay compressed), each part only the vertex range its submesh's indices reach, and an added channel goes in a stream of its own.
	/// Indices are absolute (base vertex 0), as CombineMeshes writes them, so consecutive parts can be drawn as one run.
	/// </summary>
	public static class MeshPoolWriter
	{
		public struct Part
		{
			public Mesh Mesh;
			public int Submesh;
			/// <summary>Scale (xy) and offset (zw) baked into the part's uv0 when uv0 is transformed (TerrainLookMath.BakeLook).</summary>
			public Vector4 UvST;
			/// <summary>The x every vertex of the part carries in the added channel (a look, a table row).</summary>
			public float Tag;
		}

		private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

		/// <summary>
		/// The merged mesh, still readable (the caller uploads it), or null when a part cannot be written this way: unreadable,
		/// not triangles or without indices, a layout unlike the first part's, the added channel already present or no stream
		/// left for it, a uv0 that is neither 32- nor 16-bit float, or an index outside the mesh. The caller then merges
		/// the old way. <paramref name="tagChannel"/> is the uv channel that gets (Tag, 0) as two floats on every vertex, or
		/// −1 for none; <paramref name="transformUv0"/> bakes each part's <see cref="Part.UvST"/> into its uv0.
		/// </summary>
		public static Mesh Build(string name, IReadOnlyList<Part> parts, int tagChannel, bool transformUv0)
		{
			if (parts == null || parts.Count == 0)
			{
				return null;
			}
			var meshes = new List<Mesh>();
			var slots = new Dictionary<Mesh, int>();
			for (int i = 0; i < parts.Count; i++)
			{
				Mesh m = parts[i].Mesh;
				if (m == null || !m.isReadable || parts[i].Submesh < 0 || parts[i].Submesh >= m.subMeshCount || m.GetTopology(parts[i].Submesh) != MeshTopology.Triangles)
				{
					return null;
				}
				if (!slots.ContainsKey(m))
				{
					slots.Add(m, meshes.Count);
					meshes.Add(m);
				}
			}

			VertexAttributeDescriptor[] layout = meshes[0].GetVertexAttributes();
			for (int k = 1; k < meshes.Count; k++)
			{
				if (!SameLayout(layout, meshes[k].GetVertexAttributes()))
				{
					return null;
				}
			}
			int streams = 0;
			int uv0Stream = -1;
			VertexAttributeFormat uv0Format = VertexAttributeFormat.Float32;
			foreach (VertexAttributeDescriptor d in layout)
			{
				streams = Mathf.Max(streams, d.stream + 1);
				if (tagChannel >= 0 && d.attribute == VertexAttribute.TexCoord0 + tagChannel)
				{
					return null;
				}
				if (d.attribute == VertexAttribute.TexCoord0)
				{
					uv0Stream = d.stream;
					uv0Format = d.format;
					if (transformUv0 && (d.dimension < 2 || (d.format != VertexAttributeFormat.Float32 && d.format != VertexAttributeFormat.Float16)))
					{
						return null;
					}
				}
			}
			int tagStream = tagChannel >= 0 ? streams : -1;
			if (tagStream > 3)
			{
				return null;
			}
			var attributes = new VertexAttributeDescriptor[layout.Length + (tagStream >= 0 ? 1 : 0)];
			layout.CopyTo(attributes, 0);
			if (tagStream >= 0)
			{
				attributes[layout.Length] = new VertexAttributeDescriptor(VertexAttribute.TexCoord0 + tagChannel, VertexAttributeFormat.Float32, 2, tagStream);
			}

			Mesh.MeshDataArray source = Mesh.AcquireReadOnlyMeshData(meshes);
			Mesh.MeshDataArray target = default;
			bool written = false;
			try
			{
				// Each part's vertex range: the lowest to the highest vertex its submesh's indices reach (base vertex applied).
				var first = new int[parts.Count];
				var count = new int[parts.Count];
				long vertices = 0, indices = 0;
				for (int i = 0; i < parts.Count; i++)
				{
					Mesh.MeshData data = source[slots[parts[i].Mesh]];
					SubMeshDescriptor sub = data.GetSubMesh(parts[i].Submesh);
					if (!IndexRange(data, sub, out first[i], out int last) || first[i] < 0 || last >= data.vertexCount)
					{
						return null;
					}
					count[i] = last - first[i] + 1;
					vertices += count[i];
					indices += sub.indexCount;
				}
				if (vertices <= 0 || vertices > int.MaxValue || indices <= 0 || indices > int.MaxValue)
				{
					return null;
				}

				target = Mesh.AllocateWritableMeshData(1);
				Mesh.MeshData mesh = target[0];
				mesh.SetVertexBufferParams((int)vertices, attributes);
				mesh.SetIndexBufferParams((int)indices, IndexFormat.UInt32);
				for (int s = 0; s < streams; s++)
				{
					if (mesh.GetVertexBufferStride(s) != source[0].GetVertexBufferStride(s))
					{
						return null;
					}
				}
				int uv0Offset = uv0Stream >= 0 ? mesh.GetVertexAttributeOffset(VertexAttribute.TexCoord0) : -1;
				mesh.subMeshCount = parts.Count;
				NativeArray<uint> pooledIndices = mesh.GetIndexData<uint>();
				var bounds = new Bounds();
				int at = 0, ix = 0;
				for (int i = 0; i < parts.Count; i++)
				{
					Mesh.MeshData data = source[slots[parts[i].Mesh]];
					for (int s = 0; s < streams; s++)
					{
						int stride = data.GetVertexBufferStride(s);
						NativeArray<byte>.Copy(data.GetVertexData<byte>(s), first[i] * stride, mesh.GetVertexData<byte>(s), at * stride, count[i] * stride);
					}
					if (transformUv0 && uv0Stream >= 0 && parts[i].UvST != new Vector4(1f, 1f, 0f, 0f))
					{
						TransformUv0(mesh.GetVertexData<byte>(uv0Stream), mesh.GetVertexBufferStride(uv0Stream), uv0Offset, uv0Format, at, count[i], parts[i].UvST);
					}
					if (tagStream >= 0)
					{
						NativeArray<Vector2> tags = mesh.GetVertexData<Vector2>(tagStream);
						var tag = new Vector2(parts[i].Tag, 0f);
						for (int v = at; v < at + count[i]; v++)
						{
							tags[v] = tag;
						}
					}
					SubMeshDescriptor sub = data.GetSubMesh(parts[i].Submesh);
					if (!CopyIndices(data, sub, first[i], count[i], at, pooledIndices, ix))
					{
						return null;
					}
					mesh.SetSubMesh(i, new SubMeshDescriptor(ix, sub.indexCount, MeshTopology.Triangles)
					{
						baseVertex = 0,
						firstVertex = at,
						vertexCount = count[i],
						bounds = sub.bounds,
					}, Quiet);
					if (i == 0)
					{
						bounds = sub.bounds;
					}
					else
					{
						bounds.Encapsulate(sub.bounds);
					}
					at += count[i];
					ix += sub.indexCount;
				}

				var pool = new Mesh { name = name, hideFlags = HideFlags.DontSave };
				Mesh.ApplyAndDisposeWritableMeshData(target, pool, Quiet);
				written = true;
				pool.bounds = bounds;
				return pool;
			}
			finally
			{
				if (!written && target.Length > 0)
				{
					target.Dispose();
				}
				source.Dispose();
			}
		}

		private static bool SameLayout(VertexAttributeDescriptor[] a, VertexAttributeDescriptor[] b)
		{
			if (a.Length != b.Length)
			{
				return false;
			}
			for (int i = 0; i < a.Length; i++)
			{
				if (a[i].attribute != b[i].attribute || a[i].format != b[i].format || a[i].dimension != b[i].dimension || a[i].stream != b[i].stream)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>uv = uv * st.xy + st.zw on a range of vertices, in the channel's own float format (TerrainLookMath.BakeLook's math).</summary>
		private static unsafe void TransformUv0(NativeArray<byte> stream, int stride, int offset, VertexAttributeFormat format, int start, int count, Vector4 st)
		{
			byte* p = (byte*)NativeArrayUnsafeUtility.GetUnsafePtr(stream) + (long)start * stride + offset;
			if (format == VertexAttributeFormat.Float32)
			{
				for (int v = 0; v < count; v++, p += stride)
				{
					float* uv = (float*)p;
					uv[0] = uv[0] * st.x + st.z;
					uv[1] = uv[1] * st.y + st.w;
				}
			}
			else
			{
				for (int v = 0; v < count; v++, p += stride)
				{
					ushort* uv = (ushort*)p;
					uv[0] = Mathf.FloatToHalf(Mathf.HalfToFloat(uv[0]) * st.x + st.z);
					uv[1] = Mathf.FloatToHalf(Mathf.HalfToFloat(uv[1]) * st.y + st.w);
				}
			}
		}

		/// <summary>The lowest and highest vertex a submesh's indices reach (base vertex applied); false for a submesh with none.</summary>
		private static unsafe bool IndexRange(Mesh.MeshData data, SubMeshDescriptor sub, out int first, out int last)
		{
			long lo = long.MaxValue, hi = long.MinValue;
			if (data.indexFormat == IndexFormat.UInt16)
			{
				ushort* src = (ushort*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(data.GetIndexData<ushort>()) + sub.indexStart;
				for (int k = 0; k < sub.indexCount; k++)
				{
					lo = src[k] < lo ? src[k] : lo;
					hi = src[k] > hi ? src[k] : hi;
				}
			}
			else
			{
				uint* src = (uint*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(data.GetIndexData<uint>()) + sub.indexStart;
				for (int k = 0; k < sub.indexCount; k++)
				{
					lo = src[k] < lo ? src[k] : lo;
					hi = src[k] > hi ? src[k] : hi;
				}
			}
			first = last = 0;
			if (sub.indexCount <= 0 || lo + sub.baseVertex < int.MinValue || hi + sub.baseVertex > int.MaxValue)
			{
				return false;
			}
			first = (int)(lo + sub.baseVertex);
			last = (int)(hi + sub.baseVertex);
			return true;
		}

		/// <summary>A submesh's indices made absolute in the pool (its base vertex applied, moved to the part's range); false if one falls outside that range.</summary>
		private static unsafe bool CopyIndices(Mesh.MeshData data, SubMeshDescriptor sub, int first, int count, int at, NativeArray<uint> pooled, int ix)
		{
			uint* dst = (uint*)NativeArrayUnsafeUtility.GetUnsafePtr(pooled) + ix;
			long shift = (long)sub.baseVertex - first;
			if (data.indexFormat == IndexFormat.UInt16)
			{
				ushort* src = (ushort*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(data.GetIndexData<ushort>()) + sub.indexStart;
				for (int k = 0; k < sub.indexCount; k++)
				{
					long v = src[k] + shift;
					if (v < 0 || v >= count)
					{
						return false;
					}
					dst[k] = (uint)(v + at);
				}
			}
			else
			{
				uint* src = (uint*)NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(data.GetIndexData<uint>()) + sub.indexStart;
				for (int k = 0; k < sub.indexCount; k++)
				{
					long v = src[k] + shift;
					if (v < 0 || v >= count)
					{
						return false;
					}
					dst[k] = (uint)(v + at);
				}
			}
			return true;
		}
	}
}
