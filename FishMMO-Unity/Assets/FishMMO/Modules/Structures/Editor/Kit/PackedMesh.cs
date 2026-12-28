using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// A piece's faces as a kit keeps them: corners that are alike shared, each in 20 or 24 bytes instead of 48. Hundreds of
	/// pieces in three levels of detail are most of what the kits weigh, on disk and in a download.
	/// </summary>
	/// <remarks>Only numbers, so that many can be made at once away from the main thread.</remarks>
	internal sealed class PackedMesh
	{
		/// <summary>Beyond this far from the pivot a half-precision place is more than two millimetres off.</summary>
		private const float HalfReach = 8f;

		public string Name;

		/// <summary>True when places are kept in full precision: a part that closes against another may not leave a gap.</summary>
		public bool Fine;

		/// <summary>The corners, <see cref="Stride"/> bytes each: place, normal, tangent, texture place.</summary>
		public uint[] Vertices;

		public int Count;
		public int[] Triangles;

		/// <summary>Where each surface's corners and triangles start and how many there are.</summary>
		public readonly List<(Surface surface, int corner, int corners, int index, int indices)> Parts = new List<(Surface, int, int, int, int)>();

		public Vector3 Low, High;

		public int Stride => Fine ? 24 : 20;

		/// <summary>The faces of a model, or null when it has none.</summary>
		/// <param name="closes">True for a part that has to meet others without a gap.</param>
		public static PackedMesh Of(PieceModel model, string name, bool closes)
		{
			model.Extent(out Vector3 low, out Vector3 high);
			float reach = Math.Max(Math.Max(Math.Max(-low.x, high.x), Math.Max(-low.y, high.y)), Math.Max(-low.z, high.z));
			var made = new PackedMesh { Name = name, Low = low, High = high, Fine = closes || reach > HalfReach };
			var vertices = new List<uint>();
			var triangles = new List<int>();
			foreach (KeyValuePair<Surface, MeshPart> pair in model.Parts)
			{
				if (pair.Value.Triangles.Count == 0) continue;
				int corner = made.Count, index = triangles.Count;
				made.Add(pair.Value, vertices, triangles);
				if (triangles.Count > index) made.Parts.Add((pair.Key, corner, made.Count - corner, index, triangles.Count - index));
			}
			if (made.Parts.Count == 0) return null;
			made.Vertices = vertices.ToArray();
			made.Triangles = triangles.ToArray();
			return made;
		}

		private void Add(MeshPart part, List<uint> vertices, List<int> triangles)
		{
			// The pictures repeat, so whole tiles are taken off: small numbers keep more of their precision.
			float leastU = float.MaxValue, mostU = float.MinValue, leastV = float.MaxValue, mostV = float.MinValue;
			foreach (int t in part.Triangles)
			{
				Vector2 uv = part.Uvs[t];
				leastU = Math.Min(leastU, uv.x);
				mostU = Math.Max(mostU, uv.x);
				leastV = Math.Min(leastV, uv.y);
				mostV = Math.Max(mostV, uv.y);
			}
			float offU = (float)Math.Floor((leastU + mostU) * 0.5f), offV = (float)Math.Floor((leastV + mostV) * 0.5f);
			var known = new Dictionary<(uint, uint, uint, uint, uint, bool), int>();
			var along = new List<Vector3>();
			var corners = new List<((uint x, uint y, uint z) place, uint normal, uint uv, bool turned, Vector3 facing)>();
			for (int t = 0; t < part.Triangles.Count; t += 3)
			{
				int i0 = part.Triangles[t], i1 = part.Triangles[t + 1], i2 = part.Triangles[t + 2];
				Vector3 a = part.Positions[i1] - part.Positions[i0], b = part.Positions[i2] - part.Positions[i0];
				// Which way the picture runs across this triangle, and whether it is seen in a mirror.
				Vector2 ua = part.Uvs[i1] - part.Uvs[i0], ub = part.Uvs[i2] - part.Uvs[i0];
				float area = ua.x * ub.y - ub.x * ua.y;
				Vector3 run = Vector3.zero, rise = Vector3.zero;
				if (Math.Abs(area) > 1e-12f)
				{
					run = (a * ub.y - b * ua.y) * (1f / area);
					rise = (b * ua.x - a * ub.x) * (1f / area);
				}
				int first = -1, second = -1;
				for (int k = 0; k < 3; k++)
				{
					int i = k == 0 ? i0 : k == 1 ? i1 : i2;
					Vector3 p = part.Positions[i], n = part.Normals[i];
					bool turned = Vector3.Dot(Vector3.Cross(n, run), rise) < 0f;
					(uint x, uint y, uint z) place = Fine ? (Bits(p.x), Bits(p.y), Bits(p.z)) : ((uint)Half(p.x) | (uint)Half(p.y) << 16, Half(p.z), 0u);
					uint normal = Direction(n, 0f), uv = (uint)Half(part.Uvs[i].x - offU) | (uint)Half(part.Uvs[i].y - offV) << 16;
					var key = (place.x, place.y, place.z, normal, uv, turned);
					if (!known.TryGetValue(key, out int at))
					{
						known.Add(key, at = corners.Count);
						corners.Add((place, normal, uv, turned, n));
						along.Add(Vector3.zero);
					}
					along[at] += run;
					if (k == 0) first = at;
					else if (k == 1) second = at;
					// A sliver whose corners fell together shows nothing.
					else if (first != second && second != at && at != first)
					{
						triangles.Add(Count + first);
						triangles.Add(Count + second);
						triangles.Add(Count + at);
					}
				}
			}
			for (int i = 0; i < corners.Count; i++)
			{
				var corner = corners[i];
				vertices.Add(corner.place.x);
				vertices.Add(corner.place.y);
				if (Fine) vertices.Add(corner.place.z);
				vertices.Add(corner.normal);
				vertices.Add(Direction(Across(along[i], corner.facing), corner.turned ? -1f : 1f));
				vertices.Add(corner.uv);
			}
			Count += corners.Count;
		}

		/// <summary>The part of a direction that lies in the face, one long; any such where there is none.</summary>
		private static Vector3 Across(Vector3 run, Vector3 facing)
		{
			Vector3 flat = run - facing * Vector3.Dot(run, facing);
			float length = (float)Math.Sqrt(Vector3.Dot(flat, flat));
			if (length < 1e-6f)
			{
				flat = Vector3.Cross(facing, Math.Abs(facing.y) < 0.9f ? new Vector3(0f, 1f, 0f) : new Vector3(1f, 0f, 0f));
				length = (float)Math.Sqrt(Vector3.Dot(flat, flat));
				if (length < 1e-6f) return new Vector3(1f, 0f, 0f);
			}
			return flat * (1f / length);
		}

		/// <summary>A number for all of it, the same whenever it is the same: two halves, worked out at once.</summary>
		public void Print(ref Digest digest)
		{
			digest.Add(Name);
			digest.Add(Stride);
			digest.Add(Count);
			foreach (var part in Parts)
			{
				digest.Add((int)part.surface);
				digest.Add(part.corners);
				digest.Add(part.indices);
			}
			foreach (uint v in Vertices) digest.Add(v);
			foreach (int t in Triangles) digest.Add(t);
		}

		// ── Small numbers ──

		private static uint Bits(float value) => (uint)BitConverter.SingleToInt32Bits(value == 0f ? 0f : value);

		/// <summary>A direction and a sign in four signed bytes.</summary>
		private static uint Direction(Vector3 v, float sign)
		{
			float length = (float)Math.Sqrt(Vector3.Dot(v, v));
			if (length > 1e-6f) v *= 1f / length;
			return Byte(v.x) | Byte(v.y) << 8 | Byte(v.z) << 16 | Byte(sign) << 24;
		}

		private static uint Byte(float value) => (uint)(byte)(sbyte)Math.Round(Math.Max(-1f, Math.Min(1f, value)) * 127f);

		/// <summary>The nearest half-precision number.</summary>
		internal static ushort Half(float value)
		{
			int bits = BitConverter.SingleToInt32Bits(value), sign = bits >> 16 & 0x8000;
			float size = Math.Abs(value);
			if (size < 5.9604645e-8f) return 0;
			if (size >= 65504f) return (ushort)(sign | 0x7bff);
			// Below the smallest ordinary half the steps are all alike.
			if (size < 6.1035156e-5f) return (ushort)(sign | (int)Math.Round(size * 16777216f));
			int whole = bits & 0x7fffffff;
			return (ushort)(sign | (whole - 0x38000000 + 0x0fff + (whole >> 13 & 1) >> 13));
		}
	}

	/// <summary>A content key: whatever is added in the same order gives the same 32 letters on every machine.</summary>
	internal struct Digest
	{
		private ulong a, b;

		public void Add(uint value)
		{
			a = (a ^ value) * 0x9E3779B97F4A7C15UL;
			a ^= a >> 29;
			b = (b + value) * 0xC2B2AE3D27D4EB4FUL + 0x165667B19E3779F9UL;
			b ^= b >> 31;
		}

		public void Add(int value) => Add((uint)value);
		public void Add(float value) => Add((uint)BitConverter.SingleToInt32Bits(value == 0f ? 0f : value));

		public void Add(Vector3 value)
		{
			Add(value.x);
			Add(value.y);
			Add(value.z);
		}

		public void Add(string value)
		{
			Add(value.Length);
			foreach (char c in value) Add((uint)c);
		}

		public override string ToString() => a.ToString("x16") + b.ToString("x16");
	}
}
