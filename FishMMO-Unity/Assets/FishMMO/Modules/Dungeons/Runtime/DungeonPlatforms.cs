using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Stands up what moves by itself in a dungeon's great areas (<see cref="DungeonMover"/>) from its plan: on the server and on
	/// every client alike, as its lifts are (<see cref="DungeonPillars"/>).
	/// </summary>
	public static class DungeonPlatforms
	{
		/// <summary>The child of the dungeon they stand under.</summary>
		public const string Name = "Platforms";

		/// <summary>Metres of what stops a body under where one stands, for one that hangs in the air.</summary>
		private const float Depth = 1.1f;

		/// <summary>Makes them under a building, or returns null when the plan has none.</summary>
		public static GameObject Stand(DungeonPlan plan, DungeonLayout layout, Transform building, int layer)
		{
			if (plan.Movers.Count == 0)
			{
				return null;
			}
			HideFlags flags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave | HideFlags.NotEditable;
			var all = new GameObject(Name) { hideFlags = flags };
			all.transform.SetParent(building, false);
			foreach (DungeonMover mover in plan.Movers)
			{
				if (mover.Kind == MoverKinds.Draft)
				{
					Wind(mover, plan, all.transform, layer, flags);
					continue;
				}
				float foot = DungeonMovers.Foot(plan, mover);
				foreach (MoverDeck deck in DungeonMovers.Decks(plan, mover))
				{
					Platform(mover, deck, foot, plan, layout, all.transform, layer, flags);
				}
			}
			return all;
		}

		private static void Wind(in DungeonMover mover, DungeonPlan plan, Transform parent, int layer, HideFlags flags)
		{
			var made = new GameObject($"{mover.Kind} {mover.From}") { layer = layer, hideFlags = flags };
			made.SetActive(false);
			made.transform.SetParent(parent, false);
			made.transform.localPosition = DungeonMovers.Wind(plan, mover, out float high);
			made.AddComponent<Updraft>().Configure(high, DungeonMovers.DraftReach, 7f);
			made.SetActive(true);
		}

		private static void Platform(in DungeonMover mover, in MoverDeck deck, float foot, DungeonPlan plan, DungeonLayout layout, Transform parent, int layer, HideFlags flags)
		{
			// One that stands on the bottom goes down into it as deep as it rises out of it.
			float high = foot > float.MinValue ? Mathf.Max(Depth, deck.Rest.y + Mathf.Max(0f, deck.Way.y) - foot) : 0f;
			var made = new GameObject($"{mover.Kind} {mover.From}") { layer = layer, hideFlags = flags };
			// Whole before it wakes: it reads where it stands as its near end.
			made.SetActive(false);
			made.transform.SetParent(parent, false);
			made.transform.localPosition = deck.Rest;
			made.transform.localRotation = Quaternion.LookRotation(Sides.Out(mover.Side), Vector3.up);
			float solid = Mathf.Max(Depth, high);
			var body = new Bounds(new Vector3(0f, -solid * 0.5f, 0f), new Vector3(deck.Across * 2f, solid, deck.Along * 2f));
			BoxCollider box = made.AddComponent<BoxCollider>();
			box.center = body.center;
			box.size = body.size;
			Transform drawn = null;
#if !UNITY_SERVER || UNITY_EDITOR
			drawn = Draw(made.transform, mover, deck, high, plan, layout, flags);
#endif
			// In a place built for giants the way is longer, and no faster than a rider can follow down.
			float speed = Mathf.Min(deck.Speed, DungeonLifts.Fastest / Mathf.Max(1f, parent.lossyScale.y));
			made.AddComponent<Lift>().Configure(deck.Way, speed, deck.Ramp, body, drawn, true, deck.Wait, deck.Phase);
			made.SetActive(true);
		}

#if !UNITY_SERVER || UNITY_EDITOR
		private static Transform Draw(Transform under, in DungeonMover mover, in MoverDeck deck, float high, DungeonPlan plan, DungeonLayout layout, HideFlags flags)
		{
			var look = new GameObject("Look") { hideFlags = flags };
			look.transform.SetParent(under, false);
			int number = plan.KitAt(mover.From);
			DungeonKit kit = number >= 0 && number < layout.DungeonKits.Count ? layout.DungeonKits[number] : null;
			if (kit == null)
			{
				return look.transform;
			}
			WorkMesh shape = PlatformShapes.Of(mover, deck, high, plan.FormAt(mover.From) == SpaceForm.Built);
			var materials = new List<Material>();
			Mesh mesh = MeshOf(shape, list =>
			{
				Material material = kit.MaterialOf((int)WorkMesh.Surfaces[list]) ?? kit.MaterialOf((int)DungeonSurface.Wall);
				if (material == null)
				{
					return false;
				}
				materials.Add(layout.Dress(kit, material));
				return true;
			});
			look.AddComponent<MeshFilter>().sharedMesh = mesh;
			look.AddComponent<OwnMesh>().Mesh = mesh;
			MeshRenderer renderer = look.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = materials.ToArray();
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
			renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
			uint painted = layout.PaintedOf(mover.Space);
			if (painted != 0u)
			{
				renderer.SetShaderUserValue(painted);
			}
			return look.transform;
		}

		/// <summary>Frees a mesh with the thing it was made for.</summary>
		[ExecuteAlways]
		private sealed class OwnMesh : MonoBehaviour
		{
			public Mesh Mesh;

			private void OnDestroy()
			{
				if (Application.isPlaying)
				{
					Destroy(Mesh);
				}
				else
				{
					DestroyImmediate(Mesh);
				}
			}
		}

		/// <summary>
		/// What was made of stone as a mesh whose pattern goes with it: the rest of a dungeon has its laid on by the place, and
		/// would swim over something that moves.
		/// </summary>
		private static Mesh MeshOf(WorkMesh shape, System.Func<int, bool> wanted)
		{
			// Face by face, from the side each looks to: the light may go round an edge, the pattern may not, or it would be drawn
			// out between two corners that lay it differently.
			var positions = new List<Vector3>();
			var normals = new List<Vector3>();
			var tangents = new List<Vector4>();
			var paint = new List<Vector2>();
			var known = new Dictionary<(int, int), int>();
			var lists = new List<List<int>>();
			for (int list = 0; list < WorkMesh.Lists; list++)
			{
				List<int> three = shape.Triangles[list];
				if (three.Count == 0 || !wanted(list))
				{
					continue;
				}
				var corners = new List<int>(three.Count);
				for (int t = 0; t < three.Count; t += 3)
				{
					Vector3 a = shape.Positions[three[t]], flat = Vector3.Cross(shape.Positions[three[t + 1]] - a, shape.Positions[three[t + 2]] - a);
					float x = Mathf.Abs(flat.x), y = Mathf.Abs(flat.y), z = Mathf.Abs(flat.z);
					int side = y >= x && y >= z ? 0 : x > z ? flat.x > 0f ? 1 : 2 : flat.z > 0f ? 3 : 4;
					Vector3 across = side == 1 ? Vector3.back : side == 2 ? Vector3.forward : side == 4 ? Vector3.left : Vector3.right, up = side == 0 ? Vector3.forward : Vector3.up;
					for (int e = 0; e < 3; e++)
					{
						int from = three[t + e];
						if (!known.TryGetValue((from, side), out int at))
						{
							Vector3 place = shape.Positions[from], normal = shape.Normals[from], along = across - normal * Vector3.Dot(across, normal);
							along = along.sqrMagnitude > 1e-4f ? along.normalized : across;
							at = positions.Count;
							positions.Add(place);
							normals.Add(normal);
							tangents.Add(new Vector4(along.x, along.y, along.z, Vector3.Dot(Vector3.Cross(normal, along), up) < 0f ? -1f : 1f));
							paint.Add(new Vector2(Vector3.Dot(place, across), Vector3.Dot(place, up)));
							known.Add((from, side), at);
						}
						corners.Add(at);
					}
				}
				lists.Add(corners);
			}
			var mesh = new Mesh { name = "Platform", hideFlags = HideFlags.DontSave, subMeshCount = lists.Count };
			mesh.SetVertices(positions);
			mesh.SetNormals(normals);
			mesh.SetTangents(tangents);
			mesh.SetUVs(0, paint);
			for (int i = 0; i < lists.Count; i++)
			{
				mesh.SetTriangles(lists[i], i);
			}
			mesh.RecalculateBounds();
			mesh.UploadMeshData(true);
			return mesh;
		}
#endif
	}
}
