using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Collision;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What the player's camera shows of a dungeon as it is drawn, and not only as it is solid: from beside walls, in corners and
	/// under roofs, turned every way and at every zoom, nobody may see the back of a wall or into the rock.
	/// </summary>
	[TestFixture]
	public class CameraWallsTests
	{
		private const int Solid = 1 << 0 | 1 << 7;
		private const float Radius = 0.3f, Height = 1.6f, Anchor = 1.5f, Field = 60f, Aspect = 16f / 9f, Far = 14f;
		private const int Across = 16, Down = 9;
		/// <summary>What the shaders are called that draw both sides of everything.</summary>
		private static readonly string[] TwoSided = { "Below", "Veil", "Wonder", "Air" };

		/// <summary>A mesh as it is drawn, with which of its triangles are seen from both sides.</summary>
		private sealed class Drawn
		{
			public Vector3[] Corners;
			public int[] Triangles;
			public bool[] BothSides;
			public string Name;
		}

		private Scene drawnScene;
		private PhysicsScene drawn;
		private readonly Dictionary<Collider, Drawn> meshes = new Dictionary<Collider, Drawn>();
		private readonly Dictionary<MeshRenderer, GameObject> copies = new Dictionary<MeshRenderer, GameObject>();
		private bool backfaces;

		[SetUp]
		public void SetUp()
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			drawnScene = EditorSceneManager.NewPreviewScene();
			drawn = drawnScene.GetPhysicsScene();
			backfaces = Physics.queriesHitBackfaces;
		}

		[TearDown]
		public void TearDown()
		{
			Physics.queriesHitBackfaces = backfaces;
			meshes.Clear();
			copies.Clear();
			EditorSceneManager.ClosePreviewScene(drawnScene);
			RandomDungeonCheck.ClearPreview();
			MotorCollisionWorlds.DisposeAll();
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		}

		/// <summary>Three of the dungeons there are, a long way apart in the list, or those <c>FISHMMO_CAMERA_DESIGNS</c> names, by semicolons.</summary>
		private static IEnumerable<string> Designs()
		{
			string only = Environment.GetEnvironmentVariable("FISHMMO_CAMERA_DESIGNS");
			List<string> all = AssetDatabase.FindAssets("t:" + nameof(RandomDungeonDesign)).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).ToList();
			return string.IsNullOrEmpty(only) ? all.Where((_, i) => i % Mathf.Max(1, all.Count / 3) == 0).Take(3) : all.Where(p => only.Split(';').Any(p.Contains));
		}

		[Test, Timeout(1200000)]
		public void NobodySeesThroughAWall_WhereverTheyStandAndTurn()
		{
			var wrong = new List<string>();
			foreach (string path in Designs().ToList())
			{
				var design = AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(path);
				RandomDungeon dungeon = RandomDungeonCheck.Plan(design, 11ul);
				DungeonBuilding building = RandomDungeonCheck.Preview(design, dungeon, Vector3.zero);
				string words = Look(building, dungeon.Plan, out int cut);
				TestContext.WriteLine($"{design.name}: {words}");
				if (cut > 0)
				{
					wrong.Add($"{design.name}: {words}");
				}
				Forget();
				RandomDungeonCheck.ClearPreview();
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		private string Look(DungeonBuilding building, DungeonPlan plan, out int cut)
		{
			var random = new System.Random(5);
			float scale = building.transform.localScale.x;
			Cell[] cells = plan.AllCells().Where(c => plan[c].Use == CellUse.Floor && Enumerable.Range(0, 4).Any(side => plan[c][side] == EdgeKind.Wall)).ToArray();
			var host = new GameObject("Camera") { hideFlags = HideFlags.DontSave };
			var feet = new GameObject("Feet") { hideFlags = HideFlags.DontSave };
			Camera lens = host.AddComponent<Camera>();
			lens.enabled = false;
			lens.nearClipPlane = 0.3f;
			lens.fieldOfView = Field;
			lens.aspect = Aspect;
			KCCCamera camera = host.AddComponent<KCCCamera>();
			typeof(KCCCamera).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(camera, null);
			camera.OcclusionLayers = Solid;
			int views = 0, tight = 0;
			cut = 0;
			float shortest = float.MaxValue;
			var by = new Dictionary<string, int>();
			var worst = new List<(int Rays, string Words)>();
			for (int spot = 0; spot < 24 && cells.Length > 0; spot++)
			{
				Cell cell = cells[random.Next(cells.Length)];
				Vector3 middle = building.transform.TransformPoint(plan.Stand(cell));
				building.Settle(middle + Vector3.up * Anchor);
				Physics.SyncTransforms();
				Copy(building.transform, middle);
				for (int stand = 0; stand < 10; stand++)
				{
					// As close to a wall as a body gets: walked from the middle of the cell until something stops it.
					Vector3 way = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward, at = middle + Vector3.up * 0.4f;
					Physics.queriesHitBackfaces = false;
					if (Physics.CheckCapsule(at + Vector3.up * Radius, at + Vector3.up * (Height - Radius), Radius, Solid, QueryTriggerInteraction.Ignore))
					{
						continue;
					}
					float room = 3f * scale;
					if (Physics.CapsuleCast(at + Vector3.up * Radius, at + Vector3.up * (Height - Radius), Radius, way, out RaycastHit wall, room, Solid, QueryTriggerInteraction.Ignore))
					{
						room = Mathf.Max(0f, wall.distance - 0.015f);
					}
					at += way * room;
					if (!Physics.SphereCast(at + Vector3.up * Radius, Radius * 0.9f, Vector3.down, out RaycastHit ground, 3f, Solid, QueryTriggerInteraction.Ignore))
					{
						continue;
					}
					at.y -= ground.distance - 0.03f;
					feet.transform.position = at + Vector3.up * Anchor;
					camera.SetAnchor(feet.transform);
					for (int turn = 0; turn < 14; turn++)
					{
						bool shoulder = turn % 7 == 6;
						camera.SetStyle(shoulder ? KCCCameraStyle.OverShoulder : KCCCameraStyle.ThirdPerson);
						camera.ShoulderLeft = random.Next(2) == 0;
						camera.ZoomDistance = shoulder ? 1.25f + 2.75f * (float)random.NextDouble() : 1f + 9f * (float)random.NextDouble();
						// Half of them with the wall right beside or behind the view.
						camera.Heading = turn % 2 == 0 ? Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward : Quaternion.Euler(0f, -100f + 200f * (float)random.NextDouble(), 0f) * -way;
						Physics.queriesHitBackfaces = false;
						camera.ApplyInput(20f, 0f, new Vector3(0f, 1000f, 0f));
						camera.ApplyInput(20f, 0f, new Vector3(0f, -(float)random.NextDouble() * 150f - 15f, 0f));
						views++;
						float back = (host.transform.position - feet.transform.position).magnitude;
						shortest = Mathf.Min(shortest, back);
						tight += back < 1f ? 1 : 0;
						int rays = Through(host.transform, lens.nearClipPlane, feet.transform.position, by, out string first);
						if (rays > 0)
						{
							cut++;
							worst.Add((rays, $"{rays} rays at {at:0.00}, view {host.transform.eulerAngles:0}, {back:0.00} m back, near plane {lens.nearClipPlane:0.000}: {first}"));
						}
					}
				}
			}
			UnityEngine.Object.DestroyImmediate(host);
			UnityEngine.Object.DestroyImmediate(feet);
			Assert.Greater(views, 500, "places to stand were found");
			return $"{cut} of {views} views show the back of something ({tight} closer than a metre). By what: {string.Join(", ", by.OrderByDescending(b => b.Value).Take(8).Select(b => $"{b.Key} {b.Value}"))}. " +
				$"Worst: {string.Join(" | ", worst.OrderByDescending(w => w.Rays).Take(6).Select(w => w.Words))}";
		}

		/// <summary>How many of a picture's rays end on the back of something first, that the player at the pivot does not see the back of as well.</summary>
		private int Through(Transform view, float near, Vector3 pivot, Dictionary<string, int> by, out string first)
		{
			first = null;
			Physics.queriesHitBackfaces = true;
			float up = Mathf.Tan(Field * 0.5f * Mathf.Deg2Rad), aside = up * Aspect;
			int count = 0;
			for (int i = 0; i < Across * Down; i++)
			{
				// To the very corners: those reach farthest into a wall.
				var ray = new Vector3(Mathf.Lerp(-aside, aside, i % Across / (Across - 1f)), Mathf.Lerp(-up, up, i / Across / (Down - 1f)), 1f);
				Vector3 way = view.rotation * ray, from = view.position + way * near;
				way.Normalize();
				if (!Met(from, way, Far, out RaycastHit hit, out Drawn what) || !Behind(hit, way, what))
				{
					continue;
				}
				Vector3 seen = hit.point - pivot;
				if (Met(pivot, seen.normalized, seen.magnitude + 0.01f, out RaycastHit same, out Drawn also) && same.triangleIndex == hit.triangleIndex && also == what && Behind(same, seen, also))
				{
					continue;
				}
				count++;
				by[what.Name] = by.TryGetValue(what.Name, out int had) ? had + 1 : 1;
				first ??= $"{what.Name} at {hit.point:0.00}, {hit.distance:0.00} m past the near plane";
			}
			return count;
		}

		private bool Met(Vector3 from, Vector3 way, float far, out RaycastHit hit, out Drawn what)
		{
			// What is drawn from both sides has no back.
			for (int layer = 0; layer < 6 && drawn.Raycast(from, way, out hit, far, ~0, QueryTriggerInteraction.Ignore); layer++)
			{
				what = meshes[hit.collider];
				if (!what.BothSides[hit.triangleIndex])
				{
					return true;
				}
				if (Vector3.Dot(way, way) <= 0f)
				{
					break;
				}
				float on = hit.distance + 0.002f;
				from += way * on;
				far -= on;
				if (far <= 0f)
				{
					break;
				}
			}
			hit = default;
			what = null;
			return false;
		}

		private static bool Behind(in RaycastHit hit, Vector3 way, Drawn what)
		{
			int t = hit.triangleIndex * 3;
			Vector3 a = what.Corners[what.Triangles[t]], b = what.Corners[what.Triangles[t + 1]], c = what.Corners[what.Triangles[t + 2]];
			return Vector3.Dot(Vector3.Cross(b - a, c - a), way) > 0f;
		}

		/// <summary>Makes something rays can meet of all that is drawn round a place, in a scene of its own.</summary>
		private void Copy(Transform building, Vector3 round)
		{
			var now = new HashSet<MeshRenderer>();
			var levels = new HashSet<Renderer>(building.GetComponentsInChildren<LODGroup>(false).SelectMany(g => g.GetLODs().Skip(1).SelectMany(l => l.renderers)));
			foreach (LODGroup group in building.GetComponentsInChildren<LODGroup>(false))
			{
				LOD[] all = group.GetLODs();
				if (all.Length > 0)
				{
					levels.ExceptWith(all[0].renderers);
				}
			}
			foreach (MeshRenderer renderer in building.GetComponentsInChildren<MeshRenderer>(false))
			{
				if (!renderer.enabled || renderer.forceRenderingOff || levels.Contains(renderer) || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly ||
					renderer.bounds.SqrDistance(round) > Far * Far || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
				{
					continue;
				}
				now.Add(renderer);
				if (copies.ContainsKey(renderer))
				{
					continue;
				}
				Mesh mesh = filter.sharedMesh;
				var triangles = new List<int>();
				var both = new List<bool>();
				var solid = new Mesh { indexFormat = IndexFormat.UInt32 };
				Material[] materials = renderer.sharedMaterials;
				for (int s = 0; s < mesh.subMeshCount; s++)
				{
					Material material = materials.Length == 0 ? null : materials[Mathf.Min(s, materials.Length - 1)];
					if (mesh.GetTopology(s) != MeshTopology.Triangles || material == null || material.renderQueue > 2500)
					{
						continue;
					}
					bool open = material.HasProperty("_Cull") ? material.GetFloat("_Cull") < 0.5f : TwoSided.Any(material.shader.name.Contains);
					int[] part = mesh.GetTriangles(s);
					triangles.AddRange(part);
					both.AddRange(Enumerable.Repeat(open, part.Length / 3));
				}
				var held = new GameObject(renderer.name) { hideFlags = HideFlags.DontSave };
				copies[renderer] = held;
				if (triangles.Count == 0)
				{
					continue;
				}
				Matrix4x4 place = renderer.transform.localToWorldMatrix;
				Vector3[] corners = mesh.vertices.Select(v => place.MultiplyPoint3x4(v)).ToArray();
				solid.vertices = corners;
				solid.SetTriangles(triangles, 0);
				SceneManager.MoveGameObjectToScene(held, drawnScene);
				MeshCollider collider = held.AddComponent<MeshCollider>();
				collider.cookingOptions = MeshColliderCookingOptions.None;
				collider.sharedMesh = solid;
				meshes[collider] = new Drawn { Corners = corners, Triangles = triangles.ToArray(), BothSides = both.ToArray(), Name = $"{renderer.transform.parent.name}/{renderer.name}" };
			}
			// What is no longer drawn, or has given way to a finer or coarser one.
			foreach (MeshRenderer gone in copies.Keys.Where(r => r == null || !now.Contains(r)).ToList())
			{
				Drop(copies[gone]);
				copies.Remove(gone);
			}
			Physics.SyncTransforms();
		}

		private void Drop(GameObject held)
		{
			if (held.TryGetComponent(out MeshCollider collider))
			{
				meshes.Remove(collider);
				Mesh mesh = collider.sharedMesh;
				UnityEngine.Object.DestroyImmediate(held);
				UnityEngine.Object.DestroyImmediate(mesh);
				return;
			}
			UnityEngine.Object.DestroyImmediate(held);
		}

		private void Forget()
		{
			foreach (GameObject held in copies.Values)
			{
				Drop(held);
			}
			copies.Clear();
			meshes.Clear();
		}
	}
}
