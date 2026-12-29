#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What is seen at the bottom of a dungeon's great areas: molten rock, raw magic, rot, or mist over nothing. Made from the plan
	/// when the dungeon is stood up, and never saved.
	/// </summary>
	internal sealed class DungeonDepths
	{
		private static readonly int KindId = Shader.PropertyToID("_BelowKind"), LowId = Shader.PropertyToID("_BelowLow"), MidId = Shader.PropertyToID("_BelowMid"), HighId = Shader.PropertyToID("_BelowHigh"),
			ColourId = Shader.PropertyToID("_MistColour"), ThickId = Shader.PropertyToID("_MistThick"), FacesId = Shader.PropertyToID("_MistFaces"), BedId = Shader.PropertyToID("_MistBed");

		/// <summary>How many squares to a cell each way.</summary>
		private const int Fine = 2;

		private readonly List<Object> made = new List<Object>();

		/// <summary>Stands them under a building; null when it has none.</summary>
		/// <param name="stone">The shader of the dungeon's stone, which names the others.</param>
		internal static DungeonDepths Stand(DungeonPlan plan, Transform under, Shader stone)
		{
			List<AreaSurface> surfaces = AreaSurface.Of(plan);
			if (surfaces.Count == 0 || stone == null)
			{
				return null;
			}
			var depths = new DungeonDepths();
			foreach (AreaSurface surface in surfaces)
			{
				depths.Stand(surface, under, stone);
			}
			return depths;
		}

		private void Stand(AreaSurface surface, Transform under, Shader stone)
		{
			AreaDesign design = surface.Design;
			AreaAir air = design.Air;
			if (design.Below == AreaBelow.Lava || design.Below == AreaBelow.Spirit || design.Below == AreaBelow.Blight)
			{
				Material look = Made(new Material(stone.GetDependency("DungeonBelow")) { name = design.Name + " Below" });
				look.SetFloat(KindId, design.Below == AreaBelow.Lava ? 0f : design.Below == AreaBelow.Spirit ? 1f : 2f);
				if (design.Below != AreaBelow.Lava)
				{
					// In the colour of the light it gives.
					Color light = air.Under;
					bool dark = design.Deep.maxColorComponent > 0f;
					look.SetVector(LowId, dark ? design.Deep * 0.3f : light * 0.05f);
					look.SetVector(MidId, dark ? design.Deep : light * 0.42f);
					look.SetVector(HighId, dark ? design.Deep * 2.4f + new Color(0.03f, 0.03f, 0.03f, 0f) : light * 1.6f + new Color(0.35f, 0.35f, 0.35f, 0f));
				}
				Sheet(surface, under, look, 0f, 0f, "Below");
			}
			if (design.Below == AreaBelow.Abyss)
			{
				Material look = Made(new Material(stone.GetDependency("DungeonBelowMist")) { name = design.Name + " Bed" });
				look.SetVector(ColourId, air.Mist * 0.8f);
				look.SetFloat(BedId, 1f);
				Sheet(surface, under, look, -1.1f, 0f, "Bed");
			}
			if (air.Thick >= 0.5f)
			{
				Material look = Made(new Material(stone.GetDependency("DungeonBelowMist")) { name = design.Name + " Mist" });
				look.SetVector(ColourId, air.Mist);
				look.SetFloat(ThickId, Mathf.Clamp01(air.Thick * 0.85f));
				look.SetFloat(FacesId, design.Faces ? 1f : 0f);
				for (int i = 0; i < 3; i++)
				{
					Sheet(surface, under, look, 0.2f + i * 1.05f, i * 0.5f, "Mist " + (i + 1));
				}
			}
		}

		/// <summary>A level sheet over every open column and a little into the rock beside them, which hides its edge.</summary>
		private void Sheet(AreaSurface surface, Transform under, Material look, float over, float number, string name)
		{
			int across = surface.CountX * Fine + 1, along = surface.CountZ * Fine + 1;
			var points = new List<Vector3>();
			var uv = new List<Vector2>();
			var triangles = new List<int>();
			var known = new int[across * along];
			float step = DungeonPlan.CellSize / Fine;
			int Point(int x, int z)
			{
				int at = z * across + x;
				if (known[at] == 0)
				{
					var p = new Vector3(surface.FromX * DungeonPlan.CellSize + x * step, surface.Height + over, surface.FromZ * DungeonPlan.CellSize + z * step);
					points.Add(p);
					uv.Add(new Vector2(surface.Shore(p.x, p.z), number));
					known[at] = points.Count;
				}
				return known[at] - 1;
			}
			for (int z = 0; z < surface.CountZ; z++)
			{
				for (int x = 0; x < surface.CountX; x++)
				{
					bool near = false;
					for (int i = 0; i < 9 && !near; i++)
					{
						near = surface.Open(surface.FromX + x + i % 3 - 1, surface.FromZ + z + i / 3 - 1);
					}
					if (!near)
					{
						continue;
					}
					for (int i = 0; i < Fine * Fine; i++)
					{
						int px = x * Fine + i % Fine, pz = z * Fine + i / Fine;
						int a = Point(px, pz), b = Point(px + 1, pz), c = Point(px, pz + 1), d = Point(px + 1, pz + 1);
						triangles.Add(a);
						triangles.Add(c);
						triangles.Add(b);
						triangles.Add(b);
						triangles.Add(c);
						triangles.Add(d);
					}
				}
			}
			if (points.Count == 0)
			{
				return;
			}
			Mesh mesh = Made(new Mesh { name = name, indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
			mesh.SetVertices(points);
			mesh.SetUVs(0, uv);
			mesh.SetTriangles(triangles, 0);
			Bounds round = mesh.bounds;
			round.Expand(new Vector3(0f, 2f, 0f));
			mesh.bounds = round;
			mesh.UploadMeshData(true);
			var stood = Made(new GameObject(name) { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.HideAndDontSave });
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
			made.Add(thing);
			return thing;
		}

		internal void Clear()
		{
			foreach (Object thing in made)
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
			made.Clear();
		}
	}
}
#endif
