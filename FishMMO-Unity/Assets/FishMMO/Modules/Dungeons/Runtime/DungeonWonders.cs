#if !UNITY_SERVER || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared.Modular;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What shines by itself in a dungeon's great areas: crystals, lit windows, falls, hoops of signs, beams of light. Made from
	/// the plan in small steps after the dungeon is stood up, and never saved; its light on the stone is the dungeon's own
	/// (<see cref="AreaWorks.Glows"/>).
	/// </summary>
	internal sealed class DungeonWonders
	{
		private static readonly int KindId = Shader.PropertyToID("_WonderKind"), BackId = Shader.PropertyToID("_WonderBack");

		/// <summary>How large a block is that is drawn or not as one, metres; and one of the small things on the ground.</summary>
		private const float Block = 80f, SmallBlock = 32f;
		/// <summary>From how near on the small things on the ground stand, and how far off they are taken away again, metres.</summary>
		private const float SmallNear = 60f, SmallFar = 76f;

		/// <summary>The small things of one piece of the ground: grass, bones, books. There only while somebody is near.</summary>
		private sealed class Patch
		{
			internal AreaWorks Works;
			internal AreaRock Rock;
			internal Material[] Materials;
			/// <summary>Where what all of its area's have together is kept.</summary>
			internal List<Object> Home;
			internal Bounds Round;
			internal readonly List<int> Within = new List<int>();
			internal readonly List<Object> Stood = new List<Object>();
			internal bool Stands;
		}

		/// <summary>What shines of one great area. There only while the area is held at all.</summary>
		private sealed class Area
		{
			internal AreaSurface Surface;
			internal readonly List<Object> Made = new List<Object>();
			internal readonly List<Patch> Patches = new List<Patch>();
			internal bool Stands;
		}

		private readonly List<Area> areas = new List<Area>();
		private readonly DungeonPlan plan;
		private readonly IReadOnlyList<SculptLook> looks;
		private readonly List<Patch> patches = new List<Patch>();
		private readonly GlowMesh[] patchGlow = AreaWorks.Glowing();
		private readonly Transform under;
		private readonly Shader stone;
		private IEnumerator<int> work;
		private Area working;
		private IEnumerator<int> patching;
		private List<Object> into;
		private bool done;

		/// <summary>Null when there is nothing of the kind.</summary>
		/// <param name="stone">The shader of the dungeon's stone, which names the others.</param>
		internal static DungeonWonders Of(DungeonPlan plan, IReadOnlyList<SculptLook> looks, Transform under, Shader stone)
		{
			List<AreaSurface> surfaces = AreaSurface.Furnished(plan);
			return surfaces.Count > 0 && stone != null ? new DungeonWonders(plan, surfaces, looks, under, stone) : null;
		}

		private DungeonWonders(DungeonPlan plan, List<AreaSurface> surfaces, IReadOnlyList<SculptLook> looks, Transform under, Shader stone)
		{
			this.under = under;
			this.stone = stone;
			this.plan = plan;
			this.looks = looks;
			surfaces.ForEach(surface => areas.Add(new Area { Surface = surface }));
		}

		/// <summary>Does a little more; false once nothing is left to do for one who looks from here.</summary>
		/// <param name="eye">Where from, in the dungeon's own metres.</param>
		/// <param name="whole">All of it, wherever one looks from.</param>
		/// <param name="stream">Says which areas are held; null for all.</param>
		internal bool Step(Vector3 eye, bool whole, ModularStream stream)
		{
			if (done)
			{
				return false;
			}
			if (work != null)
			{
				into = working.Made;
				if (!work.MoveNext())
				{
					work = null;
				}
				return true;
			}
			if (patching != null)
			{
				if (!patching.MoveNext())
				{
					patching = null;
				}
				return true;
			}
			foreach (Area area in areas)
			{
				bool wanted = stream == null || stream.Wants(area.Surface.Space.Id);
				if (wanted && !area.Stands)
				{
					area.Stands = true;
					working = area;
					work = Work(area);
					return true;
				}
				if (!wanted && area.Stands)
				{
					Leave(area);
				}
			}
			Patch next = null;
			float nearest = whole ? float.MaxValue : SmallNear * SmallNear;
			foreach (Patch patch in patches)
			{
				float off = patch.Round.SqrDistance(eye);
				if (patch.Stands && !whole && off > SmallFar * SmallFar)
				{
					Remove(patch.Stood);
					patch.Stands = false;
				}
				else if (!patch.Stands && off < nearest)
				{
					nearest = off;
					next = patch;
				}
			}
			if (next == null)
			{
				return false;
			}
			next.Stands = true;
			patching = Stand(next);
			return true;
		}

		private void Leave(Area area)
		{
			area.Stands = false;
			foreach (Patch patch in area.Patches)
			{
				Remove(patch.Stood);
				patches.Remove(patch);
			}
			area.Patches.Clear();
			Remove(area.Made);
		}

		private IEnumerator<int> Work(Area area)
		{
			{
				AreaSurface surface = area.Surface;
				AreaWorks works = AreaWorks.Of(surface);
				yield return 0;
				var rock = new AreaRock(plan, surface.Space.Id, looks);
				yield return 0;
				// By blocks of the area: what is behind one is not drawn, and a mesh is never larger than a block's.
				var blocks = new SortedDictionary<int, List<int>>();
				var small = new SortedDictionary<int, Patch>();
				var materials = new Material[AreaWorks.Glowing().Length];
				for (int i = 0; i < works.Count; i++)
				{
					if (!works.Shines(i))
					{
						continue;
					}
					if (works.Small(i))
					{
						Vector3 on = works.PlaceOf(i);
						int spot = Key(on / SmallBlock);
						if (!small.TryGetValue(spot, out Patch patch))
						{
							small.Add(spot, patch = new Patch { Works = works, Rock = rock, Materials = materials, Home = area.Made, Round = new Bounds(on, Vector3.zero) });
							patches.Add(patch);
							area.Patches.Add(patch);
						}
						patch.Round.Encapsulate(on);
						patch.Within.Add(i);
						continue;
					}
					int key = Key(works.PlaceOf(i) / Block);
					if (!blocks.TryGetValue(key, out List<int> within))
					{
						blocks.Add(key, within = new List<int>());
					}
					within.Add(i);
				}
				foreach (List<int> within in blocks.Values)
				{
					GlowMesh[] glow = AreaWorks.Glowing();
					foreach (int i in within)
					{
						works.Make(i, rock, null, glow);
						yield return 0;
					}
					for (int kind = 0; kind < glow.Length; kind++)
					{
						if (glow[kind].Triangles.Count > 0)
						{
							Stand(Look(works, materials, kind), (GlowKind)kind, glow[kind]);
							yield return 0;
						}
					}
				}
			}
		}

		private static int Key(Vector3 at) => (Mathf.FloorToInt(at.y) * 256 + Mathf.FloorToInt(at.z)) * 256 + Mathf.FloorToInt(at.x);

		private IEnumerator<int> Stand(Patch patch)
		{
			foreach (GlowMesh mesh in patchGlow)
			{
				mesh.Clear();
			}
			foreach (int i in patch.Within)
			{
				patch.Works.Make(i, patch.Rock, null, patchGlow);
				yield return 0;
			}
			for (int kind = 0; kind < patchGlow.Length; kind++)
			{
				if (patchGlow[kind].Triangles.Count > 0)
				{
					into = patch.Home;
					Material look = Look(patch.Works, patch.Materials, kind);
					into = patch.Stood;
					Stand(look, (GlowKind)kind, patchGlow[kind]);
					yield return 0;
				}
			}
		}

		private Material Look(AreaWorks works, Material[] materials, int kind) => materials[kind] = materials[kind] != null ? materials[kind] : Look(works.Design, (GlowKind)kind);

		private Material Look(AreaDesign design, GlowKind kind)
		{
			Material look = Made(new Material(stone.GetDependency(kind == GlowKind.Beam ? "DungeonVeil" : "DungeonWonder")) { name = design.Name + " " + kind });
			look.SetFloat(KindId, (float)kind);
			// What a crystal throws back of the light round it.
			look.SetVector(BackId, design.Air.Over * 0.6f + design.Air.Under * 0.25f);
			return look;
		}

		private static uint Part(float v, int shift) => (uint)(byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f) << shift;

		private static uint Pair(float low, float high) => Mathf.FloatToHalf(low) | (uint)Mathf.FloatToHalf(high) << 16;

		private static uint Whole(float v) => unchecked((uint)BitConverter.SingleToInt32Bits(v));

		/// <summary>
		/// The corners of a mesh, of what stays where it is or of what goes round or up and down. A point is 24 bytes: its place, its normal
		/// and its colour; the normal's fourth is 1 where there follows what it turns round, 24 bytes more. Its place in a pattern, 4 bytes,
		/// is there only for those the shader has one for.
		/// </summary>
		private void Stand(Material look, GlowKind kind, GlowMesh glow)
		{
			// Of what falls and of beams the shader reads all, of the rest only what moves needs what it turns round.
			bool all = kind == GlowKind.Fall || kind == GlowKind.Beam, patterned = all || kind == GlowKind.Crystal;
			var stays = new List<int>(glow.Triangles.Count);
			var goes = new List<int>();
			for (int i = 0; i < glow.Triangles.Count; i += 3)
			{
				List<int> to = all || glow.Moves(glow.Triangles[i]) ? goes : stays;
				to.Add(glow.Triangles[i]);
				to.Add(glow.Triangles[i + 1]);
				to.Add(glow.Triangles[i + 2]);
			}
			Stand(look, glow, stays, false, patterned, 1f);
			Stand(look, glow, goes, true, patterned, kind == GlowKind.Fall ? 1f : 12f);
		}

		private void Stand(Material look, GlowMesh glow, List<int> corners, bool moves, bool patterned, float room)
		{
			// As many meshes as it takes to tell their points apart in two bytes.
			var place = new Dictionary<int, ushort>();
			var points = new List<int>();
			var turns = new List<ushort>();
			for (int i = 0; i < corners.Count; i += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					if (!place.TryGetValue(corners[i + k], out ushort at))
					{
						place.Add(corners[i + k], at = (ushort)points.Count);
						points.Add(corners[i + k]);
					}
					turns.Add(at);
				}
				if (points.Count > ushort.MaxValue - 4 || i + 3 >= corners.Count)
				{
					Stand(look, Shape(look, glow, points, turns, moves, patterned), room);
					place.Clear();
					points.Clear();
					turns.Clear();
				}
			}
		}

		private Mesh Shape(Material look, GlowMesh glow, List<int> points, List<ushort> turns, bool moves, bool patterned)
		{
			var layout = new List<VertexAttributeDescriptor>
			{
				new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
				new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
			};
			if (patterned)
			{
				layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
			}
			layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4));
			if (moves)
			{
				layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4));
				layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float16, 4));
			}
			int size = 6 + (patterned ? 1 : 0) + (moves ? 6 : 0), w = 0;
			using var data = new NativeArray<uint>(points.Count * size, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
			Span<uint> words = data.AsSpan();
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (int i in points)
			{
				Vector3 at = glow.Positions[i], n = glow.Normals[i];
				Vector4 colour = glow.Colours[i];
				low = Vector3.Min(low, at);
				high = Vector3.Max(high, at);
				words[w++] = Whole(at.x);
				words[w++] = Whole(at.y);
				words[w++] = Whole(at.z);
				words[w++] = Part(n.x, 0) | Part(n.y, 8) | Part(n.z, 16) | Part(moves ? 1f : 0f, 24);
				if (patterned)
				{
					words[w++] = Pair(glow.Uv[i].x, glow.Uv[i].y);
				}
				words[w++] = Pair(colour.x, colour.y);
				words[w++] = Pair(colour.z, colour.w);
				if (moves)
				{
					Vector4 pivot = glow.Pivots[i], axis = glow.Axes[i];
					words[w++] = Whole(pivot.x);
					words[w++] = Whole(pivot.y);
					words[w++] = Whole(pivot.z);
					words[w++] = Whole(pivot.w);
					words[w++] = Pair(axis.x, axis.y);
					words[w++] = Pair(axis.z, axis.w);
				}
			}
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
			// Points in a layout of one's own have no size until it is told: without it, it would only be drawn while the dungeon's corner is in sight.
			var bounds = new Bounds((low + high) * 0.5f, high - low);
			Mesh mesh = Made(new Mesh { name = moves ? look.name + " moving" : look.name });
			mesh.SetVertexBufferParams(points.Count, layout.ToArray());
			mesh.SetVertexBufferData(data, 0, 0, data.Length, 0, quiet);
			mesh.SetIndexBufferParams(turns.Count, IndexFormat.UInt16);
			mesh.SetIndexBufferData(turns, 0, 0, turns.Count, quiet);
			mesh.SetSubMeshes(new[] { new SubMeshDescriptor(0, turns.Count) { bounds = bounds, vertexCount = points.Count } }, quiet);
			mesh.bounds = bounds;
			return mesh;
		}

		private void Stand(Material look, Mesh mesh, float room)
		{
			Bounds round = mesh.bounds;
			// Some of it goes round.
			round.Expand(room);
			mesh.bounds = round;
			mesh.UploadMeshData(true);
			var stood = Made(new GameObject(look.name) { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave });
			stood.transform.SetParent(under, false);
			stood.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = stood.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = look;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
			renderer.lightProbeUsage = LightProbeUsage.Off;
			renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
		}

		private T Made<T>(T thing) where T : Object
		{
			if (!Application.isPlaying)
			{
				thing.hideFlags = HideFlags.HideAndDontSave;
			}
			into.Add(thing);
			return thing;
		}

		internal void Clear()
		{
			done = true;
			work = null;
			patching = null;
			areas.ForEach(Leave);
		}

		private static void Remove(List<Object> things)
		{
			foreach (Object thing in things)
			{
				if (thing == null)
				{
					continue;
				}
				if (Application.isPlaying)
				{
					Object.Destroy(thing);
				}
				else
				{
					Object.DestroyImmediate(thing);
				}
			}
			things.Clear();
		}
	}
}
#endif
