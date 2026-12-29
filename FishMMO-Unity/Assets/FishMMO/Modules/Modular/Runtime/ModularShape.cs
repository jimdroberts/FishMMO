using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Modular
{
	/// <summary>
	/// A building put together: a few joined meshes to draw and a few colliders to walk on, shared by every copy of it.
	/// </summary>
	/// <remarks>
	/// Pieces are joined by group and level, a submesh for each material (one for all the materials that can be drawn as one,
	/// <see cref="ModularDesign.TryInk"/>), so a building of thousands of pieces is a handful of draw calls. Upright boxes that
	/// line up become one box, which leaves no seam for a body to catch on.
	/// </remarks>
	public sealed class ModularShape
	{
		public struct Drawn
		{
			public int Group, Level;
			/// <summary>The part of its group it is; the group's own number when that is one.</summary>
			public int Part;
			public Mesh Mesh;
			public Material[] Materials;
		}

		/// <summary>An upright box by its corners.</summary>
		public struct Block
		{
			public Vector3 Low, High;
		}

		/// <summary>A box that leans or stands at an angle: a ramp under a stair.</summary>
		public struct Slope
		{
			public Vector3 Centre, Size;
			public Quaternion Turn;
		}

		public readonly List<Drawn> Meshes = new List<Drawn>();
		public readonly List<Block> Blocks = new List<Block>();
		public readonly List<Slope> Slopes = new List<Slope>();
		/// <summary>Solid faces that are no boxes, one mesh for each part.</summary>
		public readonly List<Mesh> Shells = new List<Mesh>();
		/// <summary>Pieces that stay objects of their own.</summary>
		public readonly List<ModularPiece> Loose = new List<ModularPiece>();
		public int LevelCount { get; private set; } = 1;
		public int Triangles { get; private set; }

		/// <summary>What a step of <see cref="BuildSolidSlowly"/> gives when it waits for another thread: come back next frame.</summary>
		public const int Waiting = -1;

		private readonly ModularDesign design;
		private readonly List<ModularPiece> pieces;
		private JobHandle cooking;
		private ModularGrowth growth;

		public ModularShape(ModularDesign design, List<ModularPiece> pieces = null)
		{
			this.design = design;
			this.pieces = pieces ?? design.Unpack();
			foreach (ModularPiece piece in this.pieces)
			{
				ModularKit kit = design.KitOf(piece);
				if (kit != null && kit.IsLoose(piece.Slot))
				{
					Loose.Add(piece);
				}
			}
		}

		public IReadOnlyList<ModularPiece> Pieces => pieces;

		private int PartOf(in ModularPiece piece) => design.SplitGroups ? design.PartOf(piece.Group, piece.Position) : 0;

		/// <summary>The pieces of each part, for a building whose parts come and go.</summary>
		private Dictionary<int, List<ModularPiece>> byPart;

		private List<ModularPiece> PiecesOf(int part)
		{
			if (byPart == null)
			{
				byPart = new Dictionary<int, List<ModularPiece>>();
				foreach (ModularPiece piece in pieces)
				{
					int at = PartOf(piece);
					if (!byPart.TryGetValue(at, out List<ModularPiece> some))
					{
						byPart.Add(at, some = new List<ModularPiece>());
					}
					some.Add(piece);
				}
			}
			return byPart.TryGetValue(part, out List<ModularPiece> found) ? found : new List<ModularPiece>();
		}

		private IEnumerable<(ModularPiece Piece, ModularKit Kit, ModularPrefab Prefab)> Joined(List<ModularPiece> some = null)
		{
			foreach (ModularPiece piece in some ?? pieces)
			{
				ModularKit kit = design.KitOf(piece);
				if (kit == null || kit.IsLoose(piece.Slot))
				{
					continue;
				}
				GameObject prefab = kit.Prefab(piece.Slot, piece.Variant);
				if (prefab != null)
				{
					yield return (piece, kit, ModularPrefab.Of(prefab));
				}
			}
		}

		// ── What is walked on ────────────────────────────────────────

		/// <summary>A piece that stops a body, with all that is read from its prefab.</summary>
		private struct Hard
		{
			public Matrix4x4 Place;
			public int Group;
			public ModularPrefab Prefab;
			public ModularPrefab.Faces[] Faces;
		}

		private struct Cook : IJob
		{
			public EntityId Mesh;

			public void Execute() => Physics.BakeMesh(Mesh, false);
		}

		/// <summary>Gathers everything solid. Done at once: a body may already be standing there.</summary>
		public void BuildSolid()
		{
			IEnumerator<int> work = BuildSolidSteps(false);
			while (work.MoveNext())
			{
			}
		}

		/// <summary>
		/// The same in small steps, for a server that is being played on: what needs no asset is worked out on another thread,
		/// and the shells are cooked there too. A step gives <see cref="Waiting"/> while there is nothing to do but wait.
		/// </summary>
#if UNITY_WEBGL && !UNITY_EDITOR
		// There is no other thread in a browser.
		public IEnumerator<int> BuildSolidSlowly() => BuildSolidSteps(false);
#else
		public IEnumerator<int> BuildSolidSlowly() => BuildSolidSteps(true);
#endif

		/// <param name="grown">Off when what is grown comes part by part, where a player is.</param>
		internal IEnumerator<int> BuildSolidSteps(bool aside, bool grown = true)
		{
			var hard = new List<Hard>(pieces.Count);
			foreach ((ModularPiece piece, _, ModularPrefab prefab) in Joined())
			{
				if (prefab.Boxes.Count == 0 && prefab.Shells.Count == 0)
				{
					continue;
				}
				var faces = new ModularPrefab.Faces[prefab.Shells.Count];
				for (int i = 0; i < faces.Length; i++)
				{
					faces[i] = ModularPrefab.Of(prefab.Shells[i].Mesh);
				}
				hard.Add(new Hard { Place = piece.Place, Group = PartOf(piece), Prefab = prefab, Faces = faces });
				yield return pieces.Count;
			}
			var shells = new SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)>();
			if (aside)
			{
				// Two at it, each with its own: a great cavern is some seconds' work.
				ModularGrowth one = grown ? Sprout() : null, two = one != null && one.Count > 8 ? Sprout() : null;
				var other = new SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)>();
				Task gathering = Task.Run(() =>
				{
					Gather(hard, shells);
					for (int i = 0; one != null && i < one.Count; i += two != null ? 2 : 1)
					{
						Grow(one, i, shells);
					}
				});
				Task beside = two == null ? Task.CompletedTask : Task.Run(() =>
				{
					for (int i = 1; i < two.Count; i += 2)
					{
						Grow(two, i, other);
					}
				});
				while (!gathering.IsCompleted || !beside.IsCompleted)
				{
					yield return Waiting;
				}
				gathering.GetAwaiter().GetResult();
				beside.GetAwaiter().GetResult();
				foreach (KeyValuePair<int, (List<Vector3> Positions, List<int> Triangles)> pair in other)
				{
					if (!shells.TryGetValue(pair.Key, out (List<Vector3> Positions, List<int> Triangles) into))
					{
						shells.Add(pair.Key, pair.Value);
						continue;
					}
					int first = into.Positions.Count;
					into.Positions.AddRange(pair.Value.Positions);
					foreach (int corner in pair.Value.Triangles)
					{
						into.Triangles.Add(first + corner);
					}
				}
			}
			else
			{
				Gather(hard, shells);
				ModularGrowth one = grown ? Sprout() : null;
				for (int i = 0; one != null && i < one.Count; i++)
				{
					Grow(one, i, shells);
					yield return one.Count;
				}
				// What is seen is made from it next.
				growth = one;
			}
			foreach (KeyValuePair<int, (List<Vector3> Positions, List<int> Triangles)> pair in shells)
			{
				if (pair.Value.Triangles.Count == 0)
				{
					continue;
				}
				Mesh mesh = Shell(pair.Key, pair.Value.Positions, pair.Value.Triangles);
				Shells.Add(mesh);
				if (aside)
				{
					cooking = JobHandle.CombineDependencies(cooking, new Cook { Mesh = mesh.GetEntityId() }.Schedule());
				}
				yield return shells.Count;
			}
			if (aside && Shells.Count > 0)
			{
				JobHandle.ScheduleBatchedJobs();
				while (!cooking.IsCompleted)
				{
					yield return Waiting;
				}
				cooking.Complete();
			}
		}

		private Mesh Shell(int part, List<Vector3> positions, List<int> triangles)
		{
			var mesh = new Mesh { name = $"{design.name} solid {part}", indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16, hideFlags = HideFlags.DontSave };
			mesh.SetVertices(positions);
			mesh.SetTriangles(triangles, 0);
			return mesh;
		}

		/// <summary>What is grown of one part and solid, worked out and cooked on another thread where there is one.</summary>
		internal IEnumerator<int> BuildShell(int part, ModularGrowth of, List<Mesh> into)
		{
			var shells = new SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)>();
			for (int i = 0; of != null && i < of.Count; i++)
			{
				if (of.PartAt(i) != part)
				{
					continue;
				}
#if UNITY_WEBGL && !UNITY_EDITOR
				Grow(of, i, shells);
				yield return i;
#else
				int index = i;
				Task work = Task.Run(() => Grow(of, index, shells));
				while (!work.IsCompleted)
				{
					yield return Waiting;
				}
				work.GetAwaiter().GetResult();
#endif
			}
			foreach (KeyValuePair<int, (List<Vector3> Positions, List<int> Triangles)> pair in shells)
			{
				if (pair.Value.Triangles.Count == 0)
				{
					continue;
				}
				Mesh mesh = Shell(part, pair.Value.Positions, pair.Value.Triangles);
				into.Add(mesh);
#if !UNITY_WEBGL || UNITY_EDITOR
				JobHandle cook = new Cook { Mesh = mesh.GetEntityId() }.Schedule();
				JobHandle.ScheduleBatchedJobs();
				while (!cook.IsCompleted)
				{
					yield return Waiting;
				}
				cook.Complete();
#endif
				yield return part;
			}
		}

		/// <summary>What the design grows; nothing when that goes wrong, and the building stands without it.</summary>
		internal ModularGrowth Sprout()
		{
			try
			{
				return design.Growth();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception, design);
				return null;
			}
		}

		/// <summary>Adds the solid faces of something grown to those of its part. Any thread.</summary>
		private void Grow(ModularGrowth growth, int index, SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)> shells)
		{
			int group = design.SplitGroups ? growth.PartAt(index) : 0;
			if (!shells.TryGetValue(group, out (List<Vector3> Positions, List<int> Triangles) part))
			{
				shells.Add(group, part = (new List<Vector3>(), new List<int>()));
			}
			int positions = part.Positions.Count, triangles = part.Triangles.Count;
			try
			{
				growth.Solid(index, part.Positions, part.Triangles);
			}
			catch (Exception exception)
			{
				// The rest of the building stands without it.
				part.Positions.RemoveRange(positions, part.Positions.Count - positions);
				part.Triangles.RemoveRange(triangles, part.Triangles.Count - triangles);
				Debug.LogException(exception);
			}
		}

		/// <summary>Puts the boxes and faces of all pieces together. Touches no asset, so any thread may do it.</summary>
		private void Gather(List<Hard> hard, SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)> shells)
		{
			foreach (Hard piece in hard)
			{
				ModularPrefab prefab = piece.Prefab;
				Matrix4x4 place = piece.Place;
				foreach (ModularPrefab.Box box in prefab.Boxes)
				{
					Matrix4x4 at = place * box.Place;
					Vector3 x = at.MultiplyVector(new Vector3(box.Size.x, 0f, 0f)), y = at.MultiplyVector(new Vector3(0f, box.Size.y, 0f)), z = at.MultiplyVector(new Vector3(0f, 0f, box.Size.z));
					Vector3 centre = at.MultiplyPoint3x4(box.Centre);
					if (Straight(x) && Straight(y) && Straight(z))
					{
						Vector3 half = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 0.5f;
						Blocks.Add(new Block { Low = centre - half, High = centre + half });
					}
					else
					{
						Slopes.Add(new Slope { Centre = centre, Size = new Vector3(x.magnitude, y.magnitude, z.magnitude), Turn = Quaternion.LookRotation(z, y) });
					}
				}
				for (int s = 0; s < prefab.Shells.Count; s++)
				{
					ModularPrefab.Faces faces = piece.Faces[s];
					if (faces == null)
					{
						continue;
					}
					if (!shells.TryGetValue(piece.Group, out (List<Vector3> Positions, List<int> Triangles) part))
					{
						shells.Add(piece.Group, part = (new List<Vector3>(), new List<int>()));
					}
					Matrix4x4 at = place * prefab.Shells[s].Place;
					int first = part.Positions.Count;
					foreach (Vector3 p in faces.Positions)
					{
						part.Positions.Add(at.MultiplyPoint3x4(p));
					}
					bool mirrored = at.determinant < 0f;
					foreach (int[] triangles in faces.Triangles)
					{
						for (int i = 0; i < triangles.Length; i += 3)
						{
							part.Triangles.Add(first + triangles[i]);
							part.Triangles.Add(first + triangles[mirrored ? i + 2 : i + 1]);
							part.Triangles.Add(first + triangles[mirrored ? i + 1 : i + 2]);
						}
					}
				}
			}
			while (ModularBlocks.JoinAlong(Blocks, 0) | ModularBlocks.JoinAlong(Blocks, 2) | ModularBlocks.JoinAlong(Blocks, 1)) { }
		}

		private static bool Straight(Vector3 v)
		{
			float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z), slack = (x + y + z) * 1e-4f + 1e-6f;
			return (x < slack ? 1 : 0) + (y < slack ? 1 : 0) + (z < slack ? 1 : 0) >= 2;
		}

		// ── What is seen ─────────────────────────────────────────────

		private struct Laid
		{
			public ModularPrefab.Faces Faces;
			public int Sub;
			public Matrix4x4 At;
			public ModularInk Ink;
		}

		private sealed class Worn
		{
			public Material Material;
			public bool Inked;
			public readonly List<Laid> Parts = new List<Laid>();
		}

		/// <summary>Joins the meshes, one part and level a step, so a caller can spread the work over frames.</summary>
		public IEnumerator<int> BuildLook()
		{
			Triangles = 0;
			growth ??= Sprout();
			Measure();
			IEnumerator<int> work = Build(null, -1, 0, LevelCount - 1, growth, Meshes);
			while (work.MoveNext())
			{
				yield return work.Current;
			}
			growth = null;
		}

		/// <summary>One part at one level of detail.</summary>
		internal IEnumerator<int> BuildPart(int part, int level, ModularGrowth of, List<Drawn> into)
		{
			if (!measured)
			{
				growth = of;
				Measure();
				growth = null;
			}
			return Build(PiecesOf(part), part, level, level, of, into);
		}

		private bool measured;

		private void Measure()
		{
			measured = true;
			LevelCount = 1;
			foreach ((_, _, ModularPrefab prefab) in Joined())
			{
				LevelCount = Mathf.Max(LevelCount, prefab.Levels.Count);
			}
			LevelCount = Mathf.Min(Mathf.Max(LevelCount, growth != null && growth.Count > 0 ? growth.LevelCount : 1), design.LevelHeights.Length);
		}

		/// <param name="some">The pieces; all of them when null.</param>
		/// <param name="only">The one part to be grown; all when less than nothing.</param>
		private IEnumerator<int> Build(List<ModularPiece> some, int only, int from, int to, ModularGrowth growth, List<Drawn> into)
		{
			var buckets = new SortedDictionary<(int Part, int Level), List<Worn>>();
			var groups = new Dictionary<int, int>();
			var inks = new Dictionary<Material, (bool Inked, ModularInk Ink, Material Shared)>();
			void Lay(ModularKit kit, Material source, int group, int part, int level, ModularPrefab.Faces faces, int sub, in Matrix4x4 at)
			{
				if (source == null || faces.Triangles[sub].Length == 0)
				{
					return;
				}
				Material material = design.Dress(kit, source);
				if (!inks.TryGetValue(material, out (bool Inked, ModularInk Ink, Material Shared) known))
				{
					known.Inked = design.TryInk(material, out known.Ink, out known.Shared);
					inks.Add(material, known);
				}
				(int, int) key = (design.SplitGroups ? part : 0, level);
				if (!buckets.TryGetValue(key, out List<Worn> worn))
				{
					buckets.Add(key, worn = new List<Worn>());
					groups[key.Item1] = design.SplitGroups ? group : 0;
				}
				Material drawn = known.Inked ? known.Shared : material;
				Worn wearing = worn.Find(w => w.Material == drawn);
				if (wearing == null)
				{
					worn.Add(wearing = new Worn { Material = drawn, Inked = known.Inked });
				}
				wearing.Parts.Add(new Laid { Faces = faces, Sub = sub, At = at, Ink = known.Ink });
			}
			foreach ((ModularPiece piece, ModularKit kit, ModularPrefab prefab) in Joined(some))
			{
				Matrix4x4 place = piece.Place;
				int part = PartOf(piece);
				for (int level = from; level <= to; level++)
				{
					foreach (ModularPrefab.Look look in prefab.Level(level))
					{
						ModularPrefab.Faces faces = ModularPrefab.Of(look.Mesh);
						for (int sub = 0; faces != null && sub < faces.Triangles.Length && look.Materials.Length > 0; sub++)
						{
							Lay(kit, look.Materials[Mathf.Min(sub, look.Materials.Length - 1)], piece.Group, part, level, faces, sub, place * look.Place);
						}
					}
				}
			}
			yield return buckets.Count;
			if (growth != null)
			{
				var indices = new List<int>();
				for (int i = 0; i < growth.Count; i++)
				{
					if (only < 0 || growth.PartAt(i) == only)
					{
						indices.Add(i);
					}
				}
				var grown = new List<ModularGrowth.Part>[indices.Count];
				IEnumerator<int> growing = Grow(growth, indices, from, to, grown);
#if UNITY_WEBGL && !UNITY_EDITOR
				// There is no other thread in a browser: a few milliseconds of every frame.
				var clock = new System.Diagnostics.Stopwatch();
				bool more = indices.Count > 0;
				while (more)
				{
					clock.Restart();
					while (more && clock.ElapsedMilliseconds < 8)
					{
						more = growing.MoveNext();
					}
					yield return Waiting;
				}
#else
				if (indices.Count > 0)
				{
					Task work = Task.Run(() =>
					{
						while (growing.MoveNext())
						{
						}
					});
					while (!work.IsCompleted)
					{
						yield return Waiting;
					}
					work.GetAwaiter().GetResult();
				}
#endif
				for (int i = 0; i < grown.Length; i++)
				{
					foreach (ModularGrowth.Part part in grown[i])
					{
						for (int list = 0; list < part.Faces.Triangles.Length; list++)
						{
							Lay(growth.Kit(indices[i]), growth.Wears(indices[i], list), growth.Group(indices[i]), growth.PartAt(indices[i]), part.Level, part.Faces, list, Matrix4x4.identity);
						}
					}
				}
			}
			int left = buckets.Count;
			foreach (KeyValuePair<(int Part, int Level), List<Worn>> bucket in buckets)
			{
				bool inked = bucket.Value.Exists(w => w.Inked);
				var materials = new Material[bucket.Value.Count];
				for (int i = 0; i < materials.Length; i++)
				{
					materials[i] = bucket.Value[i].Material;
				}
				Mesh mesh = inked ? Join<Inked>(bucket.Value, InkedLayout, SetInked) : Join<Plain>(bucket.Value, PlainLayout, SetPlain);
				int group = groups[bucket.Key.Part];
				mesh.name = $"{design.name} {group} {bucket.Key.Level}";
				if (bucket.Key.Level == 0)
				{
					for (int i = 0; i < mesh.subMeshCount; i++)
					{
						Triangles += (int)(mesh.GetIndexCount(i) / 3);
					}
				}
				mesh.UploadMeshData(Application.isPlaying);
				into.Add(new Drawn { Group = group, Part = bucket.Key.Part, Level = bucket.Key.Level, Mesh = mesh, Materials = materials });
				yield return --left;
			}
		}

		private static IEnumerator<int> Grow(ModularGrowth growth, List<int> indices, int from, int to, List<ModularGrowth.Part>[] into)
		{
			for (int i = 0; i < into.Length; i++)
			{
				into[i] = new List<ModularGrowth.Part>();
				for (int level = from; level <= to && level < growth.LevelCount; level++)
				{
					int before = into[i].Count;
					IEnumerator<int> work = growth.Look(indices[i], level, into[i]);
					bool more = true;
					while (more)
					{
						try
						{
							more = work.MoveNext();
						}
						catch (Exception exception)
						{
							// The rest of the building is seen without it.
							into[i].RemoveRange(before, into[i].Count - before);
							more = false;
							Debug.LogException(exception);
						}
						yield return i;
					}
				}
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct Plain
		{
			public Vector3 Position;
			public uint Normal, Tangent;
			public ushort U, V;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct Inked
		{
			public Vector3 Position;
			public uint Normal, Tangent;
			public Color32 Colour;
			public ushort U, V;
			public Color32 Layers;
			public ushort A, B, C, D;
		}

		private static readonly VertexAttributeDescriptor[] PlainLayout =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
			new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
		};

		private static readonly VertexAttributeDescriptor[] InkedLayout =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
			new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 4),
		};

		private delegate void Setter<T>(ref T vertex, Vector3 position, uint normal, uint tangent, Vector2 uv, in ModularInk ink);

		private static void SetPlain(ref Plain vertex, Vector3 position, uint normal, uint tangent, Vector2 uv, in ModularInk ink)
		{
			vertex.Position = position;
			vertex.Normal = normal;
			vertex.Tangent = tangent;
			vertex.U = Mathf.FloatToHalf(uv.x);
			vertex.V = Mathf.FloatToHalf(uv.y);
		}

		private static void SetInked(ref Inked vertex, Vector3 position, uint normal, uint tangent, Vector2 uv, in ModularInk ink)
		{
			vertex.Position = position;
			vertex.Normal = normal;
			vertex.Tangent = tangent;
			vertex.Colour = ink.Colour;
			vertex.U = Mathf.FloatToHalf(uv.x);
			vertex.V = Mathf.FloatToHalf(uv.y);
			vertex.Layers = ink.Layers;
			vertex.A = Mathf.FloatToHalf(ink.Settings.x);
			vertex.B = Mathf.FloatToHalf(ink.Settings.y);
			vertex.C = Mathf.FloatToHalf(ink.Settings.z);
			vertex.D = Mathf.FloatToHalf(ink.Settings.w);
		}

		private static Mesh Join<T>(List<Worn> worn, VertexAttributeDescriptor[] layout, Setter<T> set) where T : struct
		{
			// A submesh of a prefab uses some of its mesh's vertices; only those are copied.
			var maps = new Dictionary<(ModularPrefab.Faces, int), int[]>();
			int vertices = 0, indices = 0;
			foreach (Worn part in worn)
			{
				foreach (Laid laid in part.Parts)
				{
					vertices += Used(maps, laid).Length;
					indices += laid.Faces.Triangles[laid.Sub].Length;
				}
			}
			// Not from the managed heap, which a browser never gives back.
			using var data = new NativeArray<T>(vertices, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			using var order = new NativeArray<int>(indices, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			Span<T> corners = data.AsSpan();
			Span<int> turns = order.AsSpan();
			var subs = new SubMeshDescriptor[worn.Count];
			int v = 0, t = 0;
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			var place = new int[0];
			for (int s = 0; s < worn.Count; s++)
			{
				int start = t;
				foreach (Laid laid in worn[s].Parts)
				{
					ModularPrefab.Faces faces = laid.Faces;
					int[] used = Used(maps, laid);
					if (place.Length < faces.Positions.Length)
					{
						place = new int[faces.Positions.Length];
					}
					Matrix4x4 at = laid.At, turn = at.inverse.transpose;
					bool mirrored = at.determinant < 0f;
					ModularInk ink = laid.Ink;
					foreach (int from in used)
					{
						if (faces.Shade != null)
						{
							int light = faces.Shade[from];
							Color32 whole = laid.Ink.Colour;
							ink.Colour = new Color32((byte)(whole.r * light / 255), (byte)(whole.g * light / 255), (byte)(whole.b * light / 255), whole.a);
						}
						Vector3 position = at.MultiplyPoint3x4(faces.Positions[from]);
						Vector3 normal = faces.Normals.Length > from ? turn.MultiplyVector(faces.Normals[from]).normalized : Vector3.up;
						Vector4 along = faces.Tangents.Length > from ? faces.Tangents[from] : new Vector4(1f, 0f, 0f, 1f);
						Vector3 tangent = at.MultiplyVector(along).normalized;
						low = Vector3.Min(low, position);
						high = Vector3.Max(high, position);
						set(ref corners[v], position, Signed(normal, 0f), Signed(tangent, mirrored ? -along.w : along.w), faces.Uv.Length > from ? faces.Uv[from] : Vector2.zero, ink);
						place[from] = v++;
					}
					int[] triangles = faces.Triangles[laid.Sub];
					for (int i = 0; i < triangles.Length; i += 3)
					{
						turns[t++] = place[triangles[i]];
						turns[t++] = place[triangles[mirrored ? i + 2 : i + 1]];
						turns[t++] = place[triangles[mirrored ? i + 1 : i + 2]];
					}
				}
				subs[s] = new SubMeshDescriptor(start, t - start);
			}
			var mesh = new Mesh { hideFlags = HideFlags.DontSave };
			mesh.SetVertexBufferParams(vertices, layout);
			mesh.SetVertexBufferData(data, 0, 0, vertices);
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
			if (vertices <= ushort.MaxValue)
			{
				using var small = new NativeArray<ushort>(indices, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
				Span<ushort> shorts = small.AsSpan();
				for (int i = 0; i < indices; i++)
				{
					shorts[i] = (ushort)turns[i];
				}
				mesh.SetIndexBufferParams(indices, IndexFormat.UInt16);
				mesh.SetIndexBufferData(small, 0, 0, indices, quiet);
			}
			else
			{
				mesh.SetIndexBufferParams(indices, IndexFormat.UInt32);
				mesh.SetIndexBufferData(order, 0, 0, indices, quiet);
			}
			mesh.subMeshCount = subs.Length;
			var bounds = new Bounds((low + high) * 0.5f, high - low);
			for (int i = 0; i < subs.Length; i++)
			{
				subs[i].bounds = bounds;
				subs[i].firstVertex = 0;
				subs[i].vertexCount = vertices;
				mesh.SetSubMesh(i, subs[i], quiet);
			}
			mesh.bounds = bounds;
			return mesh;
		}

		private static int[] Used(Dictionary<(ModularPrefab.Faces, int), int[]> maps, in Laid laid)
		{
			if (!maps.TryGetValue((laid.Faces, laid.Sub), out int[] used))
			{
				var seen = new bool[laid.Faces.Positions.Length];
				var list = new List<int>();
				foreach (int index in laid.Faces.Triangles[laid.Sub])
				{
					if (!seen[index])
					{
						seen[index] = true;
						list.Add(index);
					}
				}
				maps.Add((laid.Faces, laid.Sub), used = list.ToArray());
			}
			return used;
		}

		private static uint Signed(Vector3 v, float w)
		{
			return Byte(v.x) | Byte(v.y) << 8 | Byte(v.z) << 16 | Byte(w) << 24;

			static uint Byte(float value) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 127f);
		}

		/// <summary>Destroys the meshes made. Nothing may be drawing them any more.</summary>
		public void Release()
		{
			cooking.Complete();
			foreach (Drawn drawn in Meshes)
			{
				Destroy(drawn.Mesh);
			}
			foreach (Mesh shell in Shells)
			{
				Destroy(shell);
			}
			Meshes.Clear();
			Shells.Clear();
		}

		internal static void Destroy(Object made)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(made);
			}
			else
			{
				Object.DestroyImmediate(made);
			}
		}
	}

	/// <summary>Joins boxes that line up into longer ones.</summary>
	public static class ModularBlocks
	{
		private const float Same = 0.002f;

		/// <summary>Joins boxes end to end along an axis; true when any were.</summary>
		public static bool JoinAlong(List<ModularShape.Block> blocks, int axis)
		{
			int u = (axis + 1) % 3, v = (axis + 2) % 3;
			blocks.Sort((a, b) =>
			{
				int by = Compare(a.Low[u], b.Low[u]);
				by = by != 0 ? by : Compare(a.Low[v], b.Low[v]);
				by = by != 0 ? by : Compare(a.High[u], b.High[u]);
				by = by != 0 ? by : Compare(a.High[v], b.High[v]);
				return by != 0 ? by : a.Low[axis].CompareTo(b.Low[axis]);
			});
			bool joined = false;
			int kept = 0;
			for (int i = 1; i < blocks.Count; i++)
			{
				ModularShape.Block last = blocks[kept], next = blocks[i];
				bool line = Near(last.Low[u], next.Low[u]) && Near(last.High[u], next.High[u]) && Near(last.Low[v], next.Low[v]) && Near(last.High[v], next.High[v]);
				if (line && next.Low[axis] <= last.High[axis] + Same)
				{
					last.High[axis] = Math.Max(last.High[axis], next.High[axis]);
					blocks[kept] = last;
					joined = true;
					continue;
				}
				blocks[++kept] = next;
			}
			if (blocks.Count > 0)
			{
				blocks.RemoveRange(kept + 1, blocks.Count - kept - 1);
			}
			return joined;
		}

		private static bool Near(float a, float b) => Math.Abs(a - b) <= Same;

		/// <summary>
		/// Orders by steps of 8 mm, so numbers a rounding apart sort as one. The steps change a quarter of a millimetre off the
		/// millimetres that places are kept in: on one of them, 0.5 and 0.4999999 would fall apart.
		/// </summary>
		private static int Compare(float a, float b) => Math.Round((a + 0.00025) / 0.008).CompareTo(Math.Round((b + 0.00025) / 0.008));
	}
}
