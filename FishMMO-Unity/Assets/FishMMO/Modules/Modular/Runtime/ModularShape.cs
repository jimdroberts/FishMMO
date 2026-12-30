using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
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
			/// <summary>
			/// Where its object has to stand in the building, xyz, and how large, w (0 for as it is): small points count from a corner
			/// of their mesh, in steps of a millimetre that are the same for all of a building.
			/// </summary>
			public Vector4 Place;

			/// <summary>Puts the object that draws it where it belongs.</summary>
			public void Stand(Transform host)
			{
				host.localPosition = Place;
				host.localScale = Vector3.one * (Place.w > 0f ? Place.w : 1f);
			}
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

		/// <summary>The boxes and ramps round one place, that come and go together.</summary>
		internal sealed class Yard
		{
			public Bounds Box;
			public readonly List<int> Blocks = new List<int>(), Slopes = new List<int>();
			public GameObject Host;
			/// <summary>How many of them stand.</summary>
			public int Stood;

			public int Count => Blocks.Count + Slopes.Count;
		}

		/// <summary>All of the boxes and ramps by where they are.</summary>
		internal List<Yard> Yards()
		{
			const float size = 32f;
			var yards = new Dictionary<Vector3Int, Yard>();
			Yard At(Bounds box)
			{
				Vector3Int key = Vector3Int.FloorToInt(box.center / size);
				if (!yards.TryGetValue(key, out Yard yard))
				{
					yards.Add(key, yard = new Yard { Box = box });
				}
				yard.Box.Encapsulate(box);
				return yard;
			}
			for (int i = 0; i < Blocks.Count; i++)
			{
				At(new Bounds((Blocks[i].Low + Blocks[i].High) * 0.5f, Blocks[i].High - Blocks[i].Low)).Blocks.Add(i);
			}
			for (int i = 0; i < Slopes.Count; i++)
			{
				At(new Bounds(Slopes[i].Centre, Vector3.one * Slopes[i].Size.magnitude)).Slopes.Add(i);
			}
			return new List<Yard>(yards.Values);
		}

		/// <summary>How many boxes and ramps a player's own copy holds at a place, at the most. For measuring.</summary>
		public int BoxesRound(Vector3 at)
		{
			int boxes = 0;
			foreach (Yard yard in Yards())
			{
				boxes += Mathf.Sqrt(yard.Box.SqrDistance(at)) < ModularStream.SolidGone ? yard.Count : 0;
			}
			return boxes;
		}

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
		/// The same in small steps, for a game that goes on meanwhile: what needs no asset is worked out on another thread,
		/// and the shells are cooked there too. A step gives <see cref="Waiting"/> while there is nothing to do but wait.
		/// </summary>
#if UNITY_WEBGL && !UNITY_EDITOR
		// There is no other thread in a browser.
		public IEnumerator<int> BuildSolidSlowly(bool grown = true) => BuildSolidSteps(false, grown);
#else
		public IEnumerator<int> BuildSolidSlowly(bool grown = true) => BuildSolidSteps(true, grown);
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
				ModularGrowth one = grown ? Sow() : null;
				Task gathering = Task.Run(() =>
				{
					Gather(hard, shells);
					if (Ripe(one))
					{
						// A great cavern is some seconds' work, but the others of this machine are being played on.
						GrowAll(one, Mathf.Clamp(Environment.ProcessorCount / 3, 2, 4), shells);
					}
				});
				while (!gathering.IsCompleted)
				{
					yield return Waiting;
				}
				gathering.GetAwaiter().GetResult();
			}
			else
			{
				Gather(hard, shells);
				ModularGrowth one = grown ? Sprout() : null;
#if UNITY_WEBGL && !UNITY_EDITOR
				for (int i = 0; one != null && i < one.Count; i++)
				{
					Grow(one, i, shells);
					yield return one.Count;
				}
#else
				if (one != null)
				{
					// Whoever asked waits for it.
					GrowAll(one, Mathf.Clamp(Environment.ProcessorCount - 2, 1, 8), shells);
				}
#endif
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

		/// <summary>What the design grows, worked out here and now.</summary>
		private ModularGrowth Sprout()
		{
			ModularGrowth growth = Sow();
			return Ripe(growth) ? growth : null;
		}

		/// <summary>What the design grows, not worked out yet (<see cref="Ripe"/>); nothing when that goes wrong, and the building stands without it. Main thread.</summary>
		internal ModularGrowth Sow()
		{
			try
			{
				return design.Sow();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception, design);
				return null;
			}
		}

		/// <summary>Works out what grows. False when there is nothing or it goes wrong. Any thread.</summary>
		internal static bool Ripe(ModularGrowth growth)
		{
			try
			{
				growth?.Ripen();
				return growth != null && growth.Count > 0;
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				return false;
			}
		}

		/// <summary>Adds the solid faces of everything grown, with so many at work on it: the same, point for point, however many they are. Any thread.</summary>
		private void GrowAll(ModularGrowth growth, int hands, SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)> shells)
		{
			int count = growth.Count, next = -1;
			var twins = new List<ModularGrowth>();
			while (twins.Count + 1 < hands && twins.Count * 8 + 8 < count && growth.Twin() is ModularGrowth twin)
			{
				twins.Add(twin);
			}
			if (twins.Count == 0)
			{
				for (int i = 0; i < count; i++)
				{
					Grow(growth, i, shells);
				}
				return;
			}
			var made = new SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)>[count];
			void Work(ModularGrowth own)
			{
				for (int i = Interlocked.Increment(ref next); i < count; i = Interlocked.Increment(ref next))
				{
					var one = new SortedDictionary<int, (List<Vector3> Positions, List<int> Triangles)>();
					Grow(own, i, one);
					made[i] = one;
				}
			}
			Task[] others = twins.ConvertAll(twin => Task.Run(() => Work(twin))).ToArray();
			Work(growth);
			Task.WaitAll(others);
			for (int i = 0; i < count; i++)
			{
				foreach (KeyValuePair<int, (List<Vector3> Positions, List<int> Triangles)> pair in made[i])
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
				made[i] = null;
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
			/// <summary>Its ink's row, and whether it is grown; only for small points.</summary>
			public int Row;
			public bool Grown;
			/// <summary>A piece whose pattern lies by its place, as a grown one's does.</summary>
			public bool Sideless;
			public Matrix4x4 At;
			public ModularInk Ink;
		}

		private sealed class Worn
		{
			public Material Material;
			public bool Inked;
			public readonly List<Laid> Parts = new List<Laid>();
		}

		/// <summary>How the points of a mesh are written.</summary>
		private enum Points : byte
		{
			/// <summary>In full, each with its ink where there is one.</summary>
			Full,
			/// <summary>Small, with a piece's own pattern.</summary>
			Small,
			/// <summary>Small, for what is grown and wears its pattern by the place.</summary>
			Grown,
		}

		/// <summary>So few grown points go in with the pieces': a mesh of their own would cost more than it saves.</summary>
		private const int FewGrown = 3000;

		/// <summary>Joins the meshes, one part and level a step, so a caller can spread the work over frames.</summary>
		/// <param name="small">Small points where the design can draw them. Not for meshes that are saved.</param>
		public IEnumerator<int> BuildLook(bool small = false)
		{
			Triangles = 0;
			if (growth == null)
			{
#if UNITY_WEBGL && !UNITY_EDITOR
				growth = Sprout();
#else
				ModularGrowth sown = Sow();
				Task<bool> ripening = Task.Run(() => Ripe(sown));
				while (!ripening.IsCompleted)
				{
					yield return Waiting;
				}
				growth = ripening.Result ? sown : null;
#endif
			}
			Measure();
			IEnumerator<int> work = Build(null, -1, 0, LevelCount - 1, growth, Meshes, small && design.Small);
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
			return Build(PiecesOf(part), part, level, level, of, into, design.Small);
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
		private IEnumerator<int> Build(List<ModularPiece> some, int only, int from, int to, ModularGrowth growth, List<Drawn> into, bool small)
		{
			var buckets = new SortedDictionary<(int Part, int Level, Points Points), List<Worn>>();
			var groups = new Dictionary<int, int>();
			var inks = new Dictionary<Material, (bool Inked, ModularInk Ink, Material Shared, int Row)>();
			Vector2[] least = some != null ? design.StreamLeast : null;
			void Lay(ModularKit kit, Material source, int group, int part, int level, ModularPrefab.Faces faces, int sub, in Matrix4x4 at, bool grown = false)
			{
				if (source == null || faces.Triangles[sub].Length == 0)
				{
					return;
				}
				Material material = design.Dress(kit, source);
				if (!inks.TryGetValue(material, out (bool Inked, ModularInk Ink, Material Shared, int Row) known))
				{
					known.Inked = design.TryInk(material, out known.Ink, out known.Shared);
					known.Row = small && known.Inked ? ModularInks.RowOf(known.Ink) : -1;
					inks.Add(material, known);
				}
				// What has no side of its own to its pattern needs no more than its place, its normal and its ink.
				bool plain = !grown && some != null && level >= design.StreamPlain && known.Row >= 0;
				bool sideless = plain || grown && faces.Tangents.Length > 0 && faces.Tangents[0].w == 0f;
				(int, int, Points) key = (design.SplitGroups ? part : 0, level, known.Row < 0 ? Points.Full : sideless ? Points.Grown : Points.Small);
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
				wearing.Parts.Add(new Laid { Faces = faces, Sub = sub, At = at, Ink = known.Ink, Row = known.Row, Grown = sideless && !plain, Sideless = plain });
			}
			var joined = new List<(ModularPiece Piece, ModularKit Kit, ModularPrefab Prefab)>(Joined(some));
			int[] stacks = some != null && to >= design.StreamPlain ? Stacks(joined) : null;
			for (int p = 0; p < joined.Count; p++)
			{
				(ModularPiece piece, ModularKit kit, ModularPrefab prefab) = joined[p];
				Matrix4x4 place = piece.Place;
				int part = PartOf(piece);
				Vector2 size = least != null ? prefab.Size * Mathf.Max(piece.Scale.x, Mathf.Max(piece.Scale.y, piece.Scale.z)) : Vector2.zero;
				for (int level = from; level <= to; level++)
				{
					if (least != null && level < least.Length && (size.x < least[level].x || size.y < least[level].y))
					{
						continue;
					}
					bool distant = stacks != null && level >= design.StreamPlain;
					if (distant && stacks[p] == 0)
					{
						continue;
					}
					Matrix4x4 stands = distant && stacks[p] > 1 ? place * prefab.Tall(stacks[p]) : place;
					foreach (ModularPrefab.Look look in prefab.Level(level))
					{
						ModularPrefab.Faces faces = distant && !float.IsInfinity(size.x) ? ModularPrefab.DistantOf(look.Mesh) : ModularPrefab.Of(look.Mesh);
						for (int sub = 0; faces != null && sub < faces.Triangles.Length && look.Materials.Length > 0; sub++)
						{
							Lay(kit, look.Materials[Mathf.Min(sub, look.Materials.Length - 1)], piece.Group, part, level, faces, sub, stands * look.Place);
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
				if (indices.Count > 0)
				{
					growth.Prepare();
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
							Lay(growth.Kit(indices[i]), growth.Wears(indices[i], list), growth.Group(indices[i]), growth.PartAt(indices[i]), part.Level, part.Faces, list, Matrix4x4.identity, true);
						}
					}
				}
			}
			Gather(buckets);
			int left = buckets.Count;
			foreach (KeyValuePair<(int Part, int Level, Points Points), List<Worn>> bucket in buckets)
			{
				bool inked = bucket.Value.Exists(w => w.Inked);
				Vector4 place = default;
				int[] wears = null;
				Mesh mesh = bucket.Key.Points switch
				{
					Points.Small => Join<Small>(bucket.Value, SmallLayout, SetSmall, true, out place, out wears),
					Points.Grown => Join<Grown>(bucket.Value, GrownLayout, SetGrown, true, out place, out wears),
					_ => inked ? Join<Inked>(bucket.Value, InkedLayout, SetInked, false, out place, out wears) : Join<Plain>(bucket.Value, PlainLayout, SetPlain, false, out place, out wears),
				};
				Material[] materials = Array.ConvertAll(wears, i => bucket.Value[i].Material);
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
				into.Add(new Drawn { Group = group, Part = bucket.Key.Part, Level = bucket.Key.Level, Mesh = mesh, Materials = materials, Place = place });
				yield return --left;
			}
		}

		/// <summary>
		/// Pieces of one kind that stand exactly on one another and are the same all the way up, as posts are, make one tall one: for every
		/// piece how many it stands for, 0 for one another stands for.
		/// </summary>
		private static int[] Stacks(List<(ModularPiece Piece, ModularKit Kit, ModularPrefab Prefab)> pieces)
		{
			var stacks = new int[pieces.Count];
			var columns = new Dictionary<(ModularPrefab, ModularKit, int, int, int, Quaternion, Vector3), List<int>>();
			for (int i = 0; i < stacks.Length; i++)
			{
				stacks[i] = 1;
				(ModularPiece piece, ModularKit kit, ModularPrefab prefab) = pieces[i];
				Matrix4x4 place = piece.Place;
				if (prefab.Prism <= 0f || Mathf.Abs(place.m01) + Mathf.Abs(place.m21) > 1e-4f)
				{
					continue;
				}
				(ModularPrefab, ModularKit, int, int, int, Quaternion, Vector3) key = (prefab, kit, piece.Group, Mathf.RoundToInt(place.m03 * 100f), Mathf.RoundToInt(place.m23 * 100f), place.rotation, piece.Scale);
				if (!columns.TryGetValue(key, out List<int> column))
				{
					columns.Add(key, column = new List<int>());
				}
				column.Add(i);
			}
			foreach (List<int> column in columns.Values)
			{
				column.Sort((a, b) => pieces[a].Piece.Place.m13.CompareTo(pieces[b].Piece.Place.m13));
				int foot = column[0];
				for (int k = 1; k < column.Count; k++)
				{
					Matrix4x4 low = pieces[foot].Piece.Place, next = pieces[column[k]].Piece.Place;
					if (Mathf.Abs(next.m13 - low.m13 - stacks[foot] * low.m11 * pieces[foot].Prefab.Prism) < 0.01f)
					{
						stacks[foot]++;
						stacks[column[k]] = 0;
					}
					else
					{
						foot = column[k];
					}
				}
			}
			return stacks;
		}

		/// <summary>Puts what is grown in with the pieces where there is little of it.</summary>
		private static void Gather(SortedDictionary<(int Part, int Level, Points Points), List<Worn>> buckets)
		{
			foreach ((int Part, int Level, Points Points) key in new List<(int, int, Points)>(buckets.Keys))
			{
				if (key.Points != Points.Grown || !buckets.TryGetValue((key.Part, key.Level, Points.Small), out List<Worn> pieces))
				{
					continue;
				}
				int points = 0;
				foreach (Worn worn in buckets[key])
				{
					foreach (Laid laid in worn.Parts)
					{
						// No more than so many: an index is a point at the most.
						points += Mathf.Min(laid.Faces.Positions.Length, laid.Faces.Triangles[laid.Sub].Length);
					}
				}
				if (points > FewGrown)
				{
					continue;
				}
				foreach (Worn worn in buckets[key])
				{
					Worn with = pieces.Find(other => other.Material == worn.Material);
					if (with == null)
					{
						pieces.Add(worn);
					}
					else
					{
						with.Parts.AddRange(worn.Parts);
					}
				}
				buckets.Remove(key);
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

		/// <summary>Its place in 65535ths of its mesh's size and, in the fourth, its ink's row; how light it is in the normal's fourth.</summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct Small
		{
			public ushort X, Y, Z, Row;
			public uint Normal, Tangent;
			public ushort U, V;
		}

		/// <summary>The same without a pattern of its own.</summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct Grown
		{
			public ushort X, Y, Z, Row;
			public uint Normal;
		}

		/// <summary>Added to the row of what is grown. 65535 is a point in full: 1 is what a shader reads where a place has no fourth number.</summary>
		private const int GrownRow = 0x8000;
		/// <summary>Added to the row of a piece whose pattern lies by its place.</summary>
		private const int SidelessRow = 0x4000;
		/// <summary>The steps small points are placed in, to a metre, and how many a mesh has.</summary>
		private const float Steps = 1024f, Span = 65535f;

		private static readonly VertexAttributeDescriptor[] SmallLayout =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.UNorm16, 4),
			new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
		};

		private static readonly VertexAttributeDescriptor[] GrownLayout =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.UNorm16, 4),
			new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
		};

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

		/// <summary>A point as it was read, before it is written.</summary>
		private struct Corner
		{
			public Vector3 Position, Normal, Tangent;
			public float Side;
			public Vector2 Uv;
			public ModularInk Ink;
			/// <summary>How light it is, 0 to 255.</summary>
			public int Light;
			public int Row;
		}

		private delegate void Setter<T>(ref T vertex, in Corner corner);

		private static void SetSmall(ref Small vertex, in Corner corner)
		{
			vertex.X = Step(corner.Position.x);
			vertex.Y = Step(corner.Position.y);
			vertex.Z = Step(corner.Position.z);
			vertex.Row = (ushort)corner.Row;
			vertex.Normal = Signed(corner.Normal, corner.Light / 255f);
			vertex.Tangent = Signed(corner.Tangent, corner.Side);
			vertex.U = Mathf.FloatToHalf(corner.Uv.x);
			vertex.V = Mathf.FloatToHalf(corner.Uv.y);
		}

		private static void SetGrown(ref Grown vertex, in Corner corner)
		{
			vertex.X = Step(corner.Position.x);
			vertex.Y = Step(corner.Position.y);
			vertex.Z = Step(corner.Position.z);
			vertex.Row = (ushort)corner.Row;
			vertex.Normal = Signed(corner.Normal, corner.Light / 255f);
		}

		private static ushort Step(float value) => (ushort)Mathf.Clamp(Mathf.RoundToInt(value * Span), 0, ushort.MaxValue);

		private static void SetPlain(ref Plain vertex, in Corner corner)
		{
			vertex.Position = corner.Position;
			vertex.Normal = Signed(corner.Normal, 0f);
			vertex.Tangent = Signed(corner.Tangent, corner.Side);
			vertex.U = Mathf.FloatToHalf(corner.Uv.x);
			vertex.V = Mathf.FloatToHalf(corner.Uv.y);
		}

		private static void SetInked(ref Inked vertex, in Corner corner)
		{
			ModularInk ink = corner.Ink;
			int light = corner.Light;
			vertex.Position = corner.Position;
			vertex.Normal = Signed(corner.Normal, 0f);
			vertex.Tangent = Signed(corner.Tangent, corner.Side);
			vertex.Colour = light == 255 ? ink.Colour : new Color32((byte)(ink.Colour.r * light / 255), (byte)(ink.Colour.g * light / 255), (byte)(ink.Colour.b * light / 255), ink.Colour.a);
			vertex.U = Mathf.FloatToHalf(corner.Uv.x);
			vertex.V = Mathf.FloatToHalf(corner.Uv.y);
			vertex.Layers = ink.Layers;
			vertex.A = Mathf.FloatToHalf(ink.Settings.x);
			vertex.B = Mathf.FloatToHalf(ink.Settings.y);
			vertex.C = Mathf.FloatToHalf(ink.Settings.z);
			vertex.D = Mathf.FloatToHalf(ink.Settings.w);
		}

		/// <summary>
		/// The corner small points count from and how large their mesh is: whole steps from the building's own corner, so that the same
		/// place is the same number in two meshes.
		/// </summary>
		private static Vector4 Frame(List<Worn> worn, Dictionary<(ModularPrefab.Faces, int, bool), int[]> maps)
		{
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (Worn part in worn)
			{
				foreach (Laid laid in part.Parts)
				{
					Matrix4x4 at = laid.At;
					foreach (int from in Used(maps, laid))
					{
						Vector3 position = at.MultiplyPoint3x4(laid.Faces.Positions[from]);
						low = Vector3.Min(low, position);
						high = Vector3.Max(high, position);
					}
				}
			}
			var corner = new Vector3(Mathf.Floor(low.x * Steps) / Steps, Mathf.Floor(low.y * Steps) / Steps, Mathf.Floor(low.z * Steps) / Steps);
			float wide = Mathf.Max(high.x - corner.x, Mathf.Max(high.y - corner.y, high.z - corner.z)), size = Span / Steps;
			while (size < wide)
			{
				size *= 2f;
			}
			return new Vector4(corner.x, corner.y, corner.z, size);
		}

		/// <summary>
		/// One mesh of all of it. Its corners are told in two bytes each however many points there are: a surface begins anew, counting from
		/// its own first point, wherever they would run out.
		/// </summary>
		/// <param name="wears">For every surface of the mesh which of <paramref name="worn"/> it is of.</param>
		private static Mesh Join<T>(List<Worn> worn, VertexAttributeDescriptor[] layout, Setter<T> set, bool framed, out Vector4 frame, out int[] wears) where T : struct
		{
			// A submesh of a prefab uses some of its mesh's vertices; only those are copied.
			var maps = new Dictionary<(ModularPrefab.Faces, int, bool), int[]>();
			int vertices = 0, indices = 0;
			bool counted = true;
			foreach (Worn part in worn)
			{
				foreach (Laid laid in part.Parts)
				{
					int own = Used(maps, laid).Length;
					vertices += own;
					counted &= own <= Counted;
					indices += laid.Faces.Triangles[laid.Sub].Length;
				}
			}
			frame = framed ? Frame(worn, maps) : default;
			Vector3 origin = frame;
			float share = framed ? 1f / frame.w : 1f;
			// Not from the managed heap, which a browser never gives back.
			using var data = new NativeArray<T>(vertices, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			using var small = new NativeArray<ushort>(counted ? indices : 0, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			using var large = new NativeArray<int>(counted ? 0 : indices, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			Span<T> corners = data.AsSpan();
			Span<ushort> shorts = small.AsSpan();
			Span<int> turns = large.AsSpan();
			var subs = new List<SubMeshDescriptor>(worn.Count);
			var of = new List<int>(worn.Count);
			// The point a surface counts from.
			int v = 0, t = 0, first = 0;
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			var place = new int[0];
			for (int s = 0; s < worn.Count; s++)
			{
				int start = t;
				foreach (Laid laid in worn[s].Parts)
				{
					ModularPrefab.Faces faces = laid.Faces;
					int[] used = Used(maps, laid);
					if (counted && v + used.Length - first > Counted)
					{
						if (t > start)
						{
							subs.Add(new SubMeshDescriptor(start, t - start) { baseVertex = first });
							of.Add(s);
						}
						start = t;
						first = v;
					}
					if (place.Length < faces.Positions.Length)
					{
						place = new int[faces.Positions.Length];
					}
					Matrix4x4 at = laid.At, turn = at.inverse.transpose;
					bool mirrored = at.determinant < 0f;
					var corner = new Corner { Ink = laid.Ink, Light = 255, Row = laid.Grown ? laid.Row + GrownRow : laid.Sideless ? laid.Row + SidelessRow : laid.Row };
					foreach (int from in used)
					{
						if (faces.Shade != null)
						{
							corner.Light = faces.Shade[from];
						}
						Vector4 along = faces.Tangents.Length > from ? faces.Tangents[from] : new Vector4(1f, 0f, 0f, 1f);
						corner.Position = (at.MultiplyPoint3x4(faces.Positions[from]) - origin) * share;
						corner.Normal = faces.Normals.Length > from ? turn.MultiplyVector(faces.Normals[from]).normalized : Vector3.up;
						corner.Tangent = at.MultiplyVector(along).normalized;
						corner.Side = mirrored ? -along.w : along.w;
						corner.Uv = faces.Uv.Length > from ? faces.Uv[from] : Vector2.zero;
						low = Vector3.Min(low, corner.Position);
						high = Vector3.Max(high, corner.Position);
						set(ref corners[v], corner);
						place[from] = v++ - (counted ? first : 0);
					}
					int[] triangles = faces.Triangles[laid.Sub];
					int[] same = laid.Sideless ? Merged(laid.Faces) : null;
					for (int i = 0; i < triangles.Length; i++)
					{
						// The other way round where it is mirrored.
						int turned = mirrored && i % 3 != 0 ? i % 3 == 1 ? i + 1 : i - 1 : i, number = same != null ? same[triangles[turned]] : triangles[turned];
						if (counted)
						{
							shorts[t++] = (ushort)place[number];
						}
						else
						{
							turns[t++] = place[number];
						}
					}
				}
				if (t > start || of.Count == 0 || of[of.Count - 1] != s)
				{
					subs.Add(new SubMeshDescriptor(start, t - start) { baseVertex = first });
					of.Add(s);
				}
			}
			wears = of.ToArray();
			var mesh = new Mesh { hideFlags = HideFlags.DontSave };
			mesh.SetVertexBufferParams(vertices, layout);
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
			mesh.SetVertexBufferData(data, 0, 0, vertices, 0, quiet);
			if (counted)
			{
				mesh.SetIndexBufferParams(indices, IndexFormat.UInt16);
				mesh.SetIndexBufferData(small, 0, 0, indices, quiet);
			}
			else
			{
				mesh.SetIndexBufferParams(indices, IndexFormat.UInt32);
				mesh.SetIndexBufferData(large, 0, 0, indices, quiet);
			}
			var bounds = new Bounds((low + high) * 0.5f, high - low);
			for (int i = 0; i < subs.Count; i++)
			{
				SubMeshDescriptor sub = subs[i];
				sub.bounds = bounds;
				sub.firstVertex = sub.baseVertex;
				sub.vertexCount = Math.Min(vertices - sub.baseVertex, counted ? Counted : vertices);
				subs[i] = sub;
			}
			mesh.SetSubMeshes(subs, quiet);
			mesh.bounds = bounds;
			return mesh;
		}

		/// <summary>How many points two bytes tell apart: the last number of all is kept, which some graphics cards take for a break.</summary>
		private const int Counted = ushort.MaxValue;

		/// <summary>For every point of a piece without a pattern the first that is as good: in the same place, with the same normal and as light.</summary>
		private static int[] Merged(ModularPrefab.Faces faces)
		{
			if (faces.Same == null)
			{
				var known = new Dictionary<(Vector3, uint, byte), int>();
				faces.Same = new int[faces.Positions.Length];
				for (int i = 0; i < faces.Same.Length; i++)
				{
					Vector3 at = faces.Positions[i] * 1000f;
					(Vector3, uint, byte) key = (new Vector3(Mathf.Round(at.x), Mathf.Round(at.y), Mathf.Round(at.z)), faces.Normals.Length > i ? Signed(faces.Normals[i], 0f) : 0u, faces.Shade != null ? faces.Shade[i] : (byte)255);
					if (!known.TryGetValue(key, out faces.Same[i]))
					{
						known.Add(key, faces.Same[i] = i);
					}
				}
			}
			return faces.Same;
		}

		private static int[] Used(Dictionary<(ModularPrefab.Faces, int, bool), int[]> maps, in Laid laid)
		{
			if (!maps.TryGetValue((laid.Faces, laid.Sub, laid.Sideless), out int[] used))
			{
				var seen = new bool[laid.Faces.Positions.Length];
				var list = new List<int>();
				int[] same = laid.Sideless ? Merged(laid.Faces) : null;
				foreach (int corner in laid.Faces.Triangles[laid.Sub])
				{
					int index = same != null ? same[corner] : corner;
					if (!seen[index])
					{
						seen[index] = true;
						list.Add(index);
					}
				}
				maps.Add((laid.Faces, laid.Sub, laid.Sideless), used = list.ToArray());
			}
			return used;
		}

		private static uint Signed(Vector3 v, float w)
		{
			return Byte(v.x) | Byte(v.y) << 8 | Byte(v.z) << 16 | Byte(w) << 24;

			static uint Byte(float value) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 127f);
		}

		/// <summary>
		/// Lets go of the list of pieces, the boxes and the readable copy of the solid faces: its colliders stand and have their own.
		/// Nothing can be built from it afterwards.
		/// </summary>
		public void Rest()
		{
			cooking.Complete();
			Empty(pieces);
			Empty(Blocks);
			Empty(Slopes);
			byPart = null;
			foreach (Mesh shell in Shells)
			{
				if (shell.isReadable)
				{
					shell.UploadMeshData(true);
				}
			}
		}

		private static void Empty<T>(List<T> list)
		{
			list.Clear();
			list.TrimExcess();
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
