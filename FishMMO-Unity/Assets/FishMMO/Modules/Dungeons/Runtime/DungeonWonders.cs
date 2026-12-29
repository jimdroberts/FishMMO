#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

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
			internal Bounds Round;
			internal readonly List<int> Within = new List<int>();
			internal readonly List<Object> Stood = new List<Object>();
			internal bool Stands;
		}

		private readonly List<Object> made = new List<Object>();
		private readonly List<Patch> patches = new List<Patch>();
		private readonly GlowMesh[] patchGlow = AreaWorks.Glowing();
		private readonly Transform under;
		private readonly Shader stone;
		private readonly IEnumerator<int> work;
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
			into = made;
			work = Work(plan, surfaces, looks);
		}

		/// <summary>Does a little more; false once nothing is left to do for one who looks from here.</summary>
		/// <param name="eye">Where from, in the dungeon's own metres.</param>
		/// <param name="whole">All of it, wherever one looks from.</param>
		internal bool Step(Vector3 eye, bool whole)
		{
			if (!done)
			{
				done = !work.MoveNext();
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

		private IEnumerator<int> Work(DungeonPlan plan, List<AreaSurface> surfaces, IReadOnlyList<SculptLook> looks)
		{
			foreach (AreaSurface surface in surfaces)
			{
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
							small.Add(spot, patch = new Patch { Works = works, Rock = rock, Materials = materials, Round = new Bounds(on, Vector3.zero) });
							patches.Add(patch);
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
					Material look = Look(patch.Works, patch.Materials, kind);
					into = patch.Stood;
					Stand(look, (GlowKind)kind, patchGlow[kind]);
					into = made;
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

		/// <summary>A point that stays where it is, in 36 bytes: most of all there is. What it turns round is there for the shader, and nought.</summary>
		[StructLayout(LayoutKind.Sequential)]
		private struct StillPoint
		{
			internal Vector3 At;
			internal uint Normal;
			internal ushort U, V;
			internal ushort Red, Green, Blue, Heart;
			internal uint Pivot, Axis;

			internal static readonly VertexAttributeDescriptor[] Layout =
			{
				new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
				new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.SNorm8, 4),
				new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.SNorm8, 4),
			};

			private static uint Part(float v, int shift) => (uint)(byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f) << shift;

			internal static StillPoint Of(GlowMesh glow, int i)
			{
				Vector3 n = glow.Normals[i];
				Vector2 uv = glow.Uv[i];
				Vector4 colour = glow.Colours[i];
				return new StillPoint
				{
					At = glow.Positions[i],
					Normal = Part(n.x, 0) | Part(n.y, 8) | Part(n.z, 16),
					U = Mathf.FloatToHalf(uv.x), V = Mathf.FloatToHalf(uv.y),
					Red = Mathf.FloatToHalf(colour.x), Green = Mathf.FloatToHalf(colour.y), Blue = Mathf.FloatToHalf(colour.z), Heart = Mathf.FloatToHalf(colour.w),
				};
			}
		}

		private void Stand(Material look, GlowKind kind, GlowMesh glow)
		{
			// Of what falls and of beams the shader reads all, of the rest only what moves needs what it turns round.
			bool all = kind == GlowKind.Fall || kind == GlowKind.Beam;
			var place = new int[glow.Positions.Count];
			var still = new List<StillPoint>();
			var moving = new List<int>();
			for (int i = 0; i < place.Length; i++)
			{
				if (all || glow.Moves(i))
				{
					place[i] = -1 - moving.Count;
					moving.Add(i);
				}
				else
				{
					place[i] = still.Count;
					still.Add(StillPoint.Of(glow, i));
				}
			}
			var stays = new List<int>(glow.Triangles.Count);
			var goes = new List<int>();
			for (int i = 0; i < glow.Triangles.Count; i += 3)
			{
				int a = place[glow.Triangles[i]], b = place[glow.Triangles[i + 1]], c = place[glow.Triangles[i + 2]];
				List<int> to = a < 0 ? goes : stays;
				to.Add(a < 0 ? -1 - a : a);
				to.Add(b < 0 ? -1 - b : b);
				to.Add(c < 0 ? -1 - c : c);
			}
			if (stays.Count > 0)
			{
				Mesh mesh = Made(new Mesh { name = look.name, indexFormat = still.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
				mesh.SetVertexBufferParams(still.Count, StillPoint.Layout);
				mesh.SetVertexBufferData(still, 0, 0, still.Count);
				mesh.SetTriangles(stays, 0, false);
				// Points in a layout of one's own have no size until it is asked for: without it, it would only be drawn while the dungeon's corner is in sight.
				mesh.RecalculateBounds();
				Stand(look, mesh, 1f);
			}
			if (goes.Count > 0)
			{
				Mesh mesh = Made(new Mesh { name = look.name + " moving", indexFormat = moving.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
				mesh.SetVertices(moving.ConvertAll(i => glow.Positions[i]));
				mesh.SetNormals(moving.ConvertAll(i => glow.Normals[i]));
				mesh.SetUVs(0, moving.ConvertAll(i => glow.Uv[i]));
				mesh.SetUVs(1, moving.ConvertAll(i => glow.Colours[i]));
				mesh.SetUVs(2, moving.ConvertAll(i => glow.Pivots[i]));
				mesh.SetUVs(3, moving.ConvertAll(i => glow.Axes[i]));
				mesh.SetTriangles(goes, 0);
				Stand(look, mesh, kind == GlowKind.Fall ? 1f : 12f);
			}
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
			patching = null;
			patches.ForEach(patch => Remove(patch.Stood));
			patches.Clear();
			Remove(made);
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
