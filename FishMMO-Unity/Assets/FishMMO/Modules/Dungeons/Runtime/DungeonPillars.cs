using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Stands up a dungeon's lifts (<see cref="DungeonLifts"/>) from its plan: on the server and on every client alike, so there
	/// is nothing to save with the scene and nothing to send.
	/// </summary>
	public static class DungeonPillars
	{
		/// <summary>The child of the dungeon the lifts stand under.</summary>
		public const string Name = "Lifts";

		/// <summary>Metres: how thick the slab on top is, and how far the shaft under it stands back.</summary>
		private const float Slab = 0.35f, Inset = 0.12f;

		/// <summary>Makes them under a building, or returns null when the plan has none.</summary>
		public static GameObject Stand(DungeonPlan plan, DungeonLayout layout, Transform building, int layer)
		{
			List<DungeonLift> lifts = DungeonLifts.Of(plan);
			if (lifts.Count == 0)
			{
				return null;
			}
			HideFlags flags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave | HideFlags.NotEditable;
			var all = new GameObject(Name) { hideFlags = flags };
			all.transform.SetParent(building, false);
			foreach (DungeonLift lift in lifts)
			{
				Pillar(lift, plan, layout, all.transform, layer, flags);
			}
			return all;
		}

		private static void Pillar(DungeonLift lift, DungeonPlan plan, DungeonLayout layout, Transform parent, int layer, HideFlags flags)
		{
			float high = lift.Storeys * DungeonPlan.StoreyHeight;
			var made = new GameObject($"Lift {lift.Foot}") { layer = layer, hideFlags = flags };
			// Whole before it wakes: it reads where it stands as its lower end.
			made.SetActive(false);
			made.transform.SetParent(parent, false);
			made.transform.localPosition = lift.Rest;
			made.transform.localRotation = Quaternion.LookRotation(Sides.Out(lift.Side), Vector3.up);
			var deck = new Bounds(new Vector3(0f, -high * 0.5f, 0f), new Vector3(DungeonLifts.Width, high, DungeonLifts.Width));
			BoxCollider box = made.AddComponent<BoxCollider>();
			box.center = deck.center;
			box.size = deck.size;
			Transform drawn = null;
#if !UNITY_SERVER || UNITY_EDITOR
			drawn = Draw(made.transform, high, layout, plan.KitAt(lift.Foot), flags);
#endif
			made.AddComponent<Lift>().Configure(new Vector3(0f, high, 0f), Mathf.Min(DungeonLifts.Speed, DungeonLifts.Fastest / Mathf.Max(1f, parent.lossyScale.y)), DungeonLifts.Ramp, deck, drawn, true, DungeonLifts.Wait, lift.Phase);
			made.SetActive(true);
		}

#if !UNITY_SERVER || UNITY_EDITOR
		private static Transform Draw(Transform under, float high, DungeonLayout layout, int kitNumber, HideFlags flags)
		{
			var look = new GameObject("Look") { hideFlags = flags };
			look.transform.SetParent(under, false);
			DungeonKit kit = kitNumber >= 0 && kitNumber < layout.DungeonKits.Count ? layout.DungeonKits[kitNumber] : null;
			Material shaft = Worn(layout, kit, DungeonSurface.Wall), slab = Worn(layout, kit, DungeonSurface.Trim);
			if (shaft == null || slab == null)
			{
				return look.transform;
			}
			look.AddComponent<MeshFilter>().sharedMesh = MeshOf(high);
			MeshRenderer renderer = look.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = new[] { shaft, slab };
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
			renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
			return look.transform;
		}

		private static Material Worn(DungeonLayout layout, DungeonKit kit, DungeonSurface surface)
		{
			Material material = kit != null ? kit.MaterialOf((int)surface) : null;
			return material != null ? layout.Dress(kit, material) : null;
		}

		/// <summary>One mesh for each height there is, kept for good: a handful of small ones.</summary>
		private static readonly Dictionary<float, Mesh> meshes = new Dictionary<float, Mesh>();

		private static Mesh MeshOf(float high)
		{
			if (meshes.TryGetValue(high, out Mesh known) && known != null)
			{
				return known;
			}
			var corners = new List<Vector3>();
			var normals = new List<Vector3>();
			var tangents = new List<Vector4>();
			var paint = new List<Vector2>();
			var shaft = new List<int>();
			var slab = new List<int>();
			const float half = DungeonLifts.Width * 0.5f, back = half - Inset, edge = 0.06f;

			void Quad(List<int> into, Vector3 normal, Vector3 along, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
			{
				Vector3 over = Vector3.Cross(normal, along);
				if (over.y < -0.01f)
				{
					over = -over;
				}
				int first = corners.Count;
				float hand = Vector3.Dot(Vector3.Cross(normal, along), over) < 0f ? -1f : 1f;
				foreach (Vector3 at in new[] { a, b, c, d })
				{
					corners.Add(at);
					normals.Add(normal);
					tangents.Add(new Vector4(along.x, along.y, along.z, hand));
					paint.Add(new Vector2(Vector3.Dot(at, along), Vector3.Dot(at, over)));
				}
				bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
				into.AddRange(turned ? new[] { first, first + 2, first + 1, first, first + 3, first + 2 } : new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
			}

			for (int side = 0; side < 4; side++)
			{
				Vector3 normal = Sides.Out(side), along = Sides.Right(side);
				Vector3 P(float across, float y, float away) => along * across + Vector3.up * y + normal * away;
				// The shaft, the slab over it with its upper edge broken, and the underside of what stands out.
				Quad(shaft, normal, along, P(-back, -high, back), P(back, -high, back), P(back, -Slab, back), P(-back, -Slab, back));
				Quad(slab, normal, along, P(-half, -Slab, half), P(half, -Slab, half), P(half, -edge, half), P(-half, -edge, half));
				Quad(slab, (normal + Vector3.up).normalized, along, P(-half, -edge, half), P(half, -edge, half), P(half - edge, 0f, half - edge), P(-half + edge, 0f, half - edge));
				Quad(slab, Vector3.down, along, P(-half, -Slab, half), P(half, -Slab, half), P(back, -Slab, back), P(-back, -Slab, back));
			}
			const float top = half - edge;
			Quad(slab, Vector3.up, Vector3.right, new Vector3(-top, 0f, -top), new Vector3(top, 0f, -top), new Vector3(top, 0f, top), new Vector3(-top, 0f, top));

			var mesh = new Mesh { name = $"Lift {high:0}", hideFlags = HideFlags.DontSave, subMeshCount = 2 };
			mesh.SetVertices(corners);
			mesh.SetNormals(normals);
			mesh.SetTangents(tangents);
			mesh.SetUVs(0, paint);
			mesh.SetTriangles(shaft, 0);
			mesh.SetTriangles(slab, 1);
			mesh.RecalculateBounds();
			meshes[high] = mesh;
			return mesh;
		}
#endif
	}
}
