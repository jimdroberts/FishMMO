using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A model shown in place of one kind of carved thing: a statue, an urn, a colossus.</summary>
	[Serializable]
	public sealed class DungeonCarving
	{
		/// <summary>What it stands in place of (<see cref="AreaWorks.CarvingAt"/>).</summary>
		public string Name;
		[Tooltip("The model, near and far. Only looked at: what stops a body stays the carved thing's.")]
		public GameObject Prefab;
		[Tooltip("Stretched to the carved thing's size each way, instead of as large as fits in its own shape.")]
		public bool Fills;
		[Tooltip("As large as it was made, whatever the carved thing's size is.")]
		public bool AsMade;
		[Tooltip("Drawn in the stone of the dungeon it stands in.")]
		public bool Plain;
		public float Size = 1f;
		[Tooltip("Metres it is raised.")]
		public float Up;
	}

	/// <summary>One carving, read once and laid in the place of each thing it is shown for.</summary>
	internal sealed class DungeonCarver
	{
		private struct Level
		{
			public Vector3[] Positions, Normals;
			public Vector4[] Tangents;
			public Vector2[] Uv;
			/// <summary>A list for each of <see cref="Materials"/>.</summary>
			public int[][] Triangles;
		}

		public readonly DungeonCarving Carving;
		public Material[] Materials { get; private set; } = Array.Empty<Material>();
		private Level near, far;
		private Bounds bounds;
		private bool read;

		public DungeonCarver(DungeonCarving carving) => Carving = carving;

		/// <summary>Reads the model. Main thread only, and never where nothing is drawn.</summary>
		public void Read()
		{
			if (read)
			{
				return;
			}
			read = true;
			ModularPrefab prefab = ModularPrefab.Of(Carving.Prefab);
			var materials = new List<Material>();
			near = Read(prefab.Level(0), materials);
			far = prefab.Levels.Count > 1 ? Read(prefab.Level(1), materials) : near;
			Materials = materials.ToArray();
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (Vector3 p in near.Positions)
			{
				low = Vector3.Min(low, p);
				high = Vector3.Max(high, p);
			}
			if (near.Positions.Length > 0)
			{
				bounds.SetMinMax(low, high);
			}
		}

		private static Level Read(List<ModularPrefab.Look> looks, List<Material> materials)
		{
			var positions = new List<Vector3>();
			var normals = new List<Vector3>();
			var tangents = new List<Vector4>();
			var uv = new List<Vector2>();
			var triangles = new List<List<int>>();
			foreach (ModularPrefab.Look look in looks)
			{
				ModularPrefab.Faces faces = ModularPrefab.Of(look.Mesh);
				if (faces == null || look.Materials.Length == 0)
				{
					continue;
				}
				int first = positions.Count;
				for (int i = 0; i < faces.Positions.Length; i++)
				{
					positions.Add(look.Place.MultiplyPoint3x4(faces.Positions[i]));
					normals.Add(look.Place.MultiplyVector(faces.Normals[i]).normalized);
					Vector4 t = faces.Tangents.Length > i ? faces.Tangents[i] : new Vector4(1f, 0f, 0f, 1f);
					Vector3 along = look.Place.MultiplyVector(t).normalized;
					tangents.Add(new Vector4(along.x, along.y, along.z, t.w));
					uv.Add(faces.Uv.Length > i ? faces.Uv[i] : Vector2.zero);
				}
				for (int sub = 0; sub < faces.Triangles.Length; sub++)
				{
					Material material = look.Materials[Mathf.Min(sub, look.Materials.Length - 1)];
					int list = materials.IndexOf(material);
					if (list < 0)
					{
						list = materials.Count;
						materials.Add(material);
					}
					while (triangles.Count <= list)
					{
						triangles.Add(new List<int>());
					}
					foreach (int corner in faces.Triangles[sub])
					{
						triangles[list].Add(first + corner);
					}
				}
			}
			return new Level { Positions = positions.ToArray(), Normals = normals.ToArray(), Tangents = tangents.ToArray(), Uv = uv.ToArray(), Triangles = triangles.ConvertAll(list => list.ToArray()).ToArray() };
		}

		/// <summary>How much of the room beside it a model may take more than the carved thing did.</summary>
		private const float Wider = 1.35f;

		/// <summary>From the model's space into where a thing of these bounds stands, both in the thing's own frame.</summary>
		private Matrix4x4 Fit(Bounds into)
		{
			Vector3 had = Vector3.Max(bounds.size, Vector3.one * 1e-3f), want = into.size, scale;
			if (Carving.Fills)
			{
				scale = new Vector3(want.x / had.x, want.y / had.y, want.z / had.z);
			}
			else if (Carving.AsMade)
			{
				scale = Vector3.one;
			}
			else
			{
				// As high as the old one, unless it would stand in the way beside it.
				float across = Mathf.Max(want.x, want.z) * Wider / Mathf.Max(had.x, had.z);
				scale = Vector3.one * Mathf.Min(want.y / had.y, across);
			}
			scale *= Carving.Size > 0f ? Carving.Size : 1f;
			var foot = new Vector3(into.center.x - bounds.center.x * scale.x, into.min.y - bounds.min.y * scale.y + Carving.Up, into.center.z - bounds.center.z * scale.z);
			return Matrix4x4.TRS(foot, Quaternion.identity, scale);
		}

		/// <summary>Lays the model where a thing stood. Any thread, once it is read.</summary>
		/// <param name="old">The thing as it is carved, near by.</param>
		/// <param name="into">What is drawn in the model's own materials; null to lay it into <paramref name="stone"/> as plain stone.</param>
		public void Lay(WorkMesh old, Matrix4x4 frame, int level, WorkMesh stone, Joined into)
		{
			if (old.Positions.Count == 0 || near.Positions.Length == 0)
			{
				return;
			}
			Matrix4x4 home = frame.inverse;
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (Vector3 p in old.Positions)
			{
				Vector3 q = home.MultiplyPoint3x4(p);
				low = Vector3.Min(low, q);
				high = Vector3.Max(high, q);
			}
			var room = new Bounds();
			room.SetMinMax(low, high);
			Matrix4x4 at = frame * Fit(room), lit = at.inverse.transpose;
			Level seen = level == 0 ? near : far;
			if (into == null)
			{
				int list = 0;
				for (int i = 1; i < WorkMesh.Lists; i++)
				{
					list = old.Triangles[i].Count > old.Triangles[list].Count ? i : list;
				}
				int first = stone.Positions.Count;
				for (int i = 0; i < seen.Positions.Length; i++)
				{
					stone.Positions.Add(at.MultiplyPoint3x4(seen.Positions[i]));
					stone.Normals.Add(lit.MultiplyVector(seen.Normals[i]).normalized);
					stone.Shade.Add(255);
				}
				foreach (int[] triangles in seen.Triangles)
				{
					foreach (int corner in triangles)
					{
						stone.Triangles[list].Add(first + corner);
					}
				}
				return;
			}
			into.Add(seen.Positions.Length, i => (at.MultiplyPoint3x4(seen.Positions[i]), lit.MultiplyVector(seen.Normals[i]).normalized, Along(at, seen.Tangents[i]), seen.Uv[i]), seen.Triangles);
		}

		private static Vector4 Along(in Matrix4x4 at, Vector4 tangent)
		{
			Vector3 along = at.MultiplyVector(tangent).normalized;
			return new Vector4(along.x, along.y, along.z, tangent.w);
		}

		/// <summary>Many of one model in one mesh.</summary>
		public sealed class Joined
		{
			private readonly List<Vector3> positions = new List<Vector3>(), normals = new List<Vector3>();
			private readonly List<Vector4> tangents = new List<Vector4>();
			private readonly List<Vector2> uv = new List<Vector2>();
			private readonly List<int>[] triangles;

			public Joined(int lists)
			{
				triangles = new List<int>[lists];
				for (int i = 0; i < lists; i++)
				{
					triangles[i] = new List<int>();
				}
			}

			public int Count => positions.Count;

			public void Add(int count, Func<int, (Vector3, Vector3, Vector4, Vector2)> point, int[][] faces)
			{
				int first = positions.Count;
				for (int i = 0; i < count; i++)
				{
					(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 at) = point(i);
					positions.Add(position);
					normals.Add(normal);
					tangents.Add(tangent);
					uv.Add(at);
				}
				for (int list = 0; list < faces.Length; list++)
				{
					foreach (int corner in faces[list])
					{
						triangles[list].Add(first + corner);
					}
				}
			}

			public ModularPrefab.Faces Faces() => new ModularPrefab.Faces { Positions = positions.ToArray(), Normals = normals.ToArray(), Tangents = tangents.ToArray(), Uv = uv.ToArray(), Triangles = Array.ConvertAll(triangles, list => list.ToArray()) };
		}
	}
}
