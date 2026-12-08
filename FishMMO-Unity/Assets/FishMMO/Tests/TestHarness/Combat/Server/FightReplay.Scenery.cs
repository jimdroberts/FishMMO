#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using FishMMO.Collision;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// Copies of one scene file, which share a static collision world as the live server's copies do, and the loop a patrol
	/// rides round them.
	/// </summary>
	/// <remarks>
	/// The server keeps one static world for each scene file, by its path (<see cref="MotorCollisionWorlds"/>), and a scene made
	/// in memory has none. The file the copies are loaded from is empty and part of the project, so a test writes nothing to
	/// disk and has nothing to clean up there; the terrain and props are made here and are the same objects in every copy, as
	/// copies of a real scene share their assets.
	/// </remarks>
	public sealed partial class FightReplay
	{
		private const string ArenaScene = "Assets/FishMMO/Tests/TestHarness/Combat/Server/FightArena.unity";
		private const float TerrainSize = 96f, TerrainHeight = 4f;
		private const int TerrainResolution = 65;
		private static readonly Vector3 TerrainCorner = new Vector3(-TerrainSize * 0.5f, 0f, -TerrainSize * 0.5f);

		/// <summary>Baked props among the hills: position and size.</summary>
		private static readonly (Vector3 Position, Vector3 Size)[] Posts =
		{
			(new Vector3(8f, 0f, 10f), new Vector3(0.6f, 2.5f, 0.6f)),
			(new Vector3(-8f, 0f, 7f), new Vector3(1.2f, 2f, 0.8f)),
			(new Vector3(2f, 0f, 8.5f), new Vector3(0.8f, 3f, 0.8f)),
			(new Vector3(-2.5f, 0f, 3f), new Vector3(0.5f, 2.5f, 1.5f)),
			(new Vector3(9f, 0f, 5f), new Vector3(1f, 1f, 1f)),
		};

		private TerrainData terrain;
		private ScenePropCollisionSet props;
		private Mesh postMesh;
		private readonly List<GameObject> postObjects = new List<GameObject>();

		/// <summary>Low hills over the half of the arena the fights at random cross and the drills do not use; level ground elsewhere.</summary>
		private static float HillHeight(float x, float z)
		{
			if (Mathf.Abs(x) >= 12f || z <= 0f || z >= 12f)
			{
				return 0f;
			}
			return 0.15f * (1f - Mathf.Cos(Mathf.PI * x / 6f)) * (1f - Mathf.Cos(Mathf.PI * z / 6f));
		}

		/// <summary>A place on the ground, or just above it where the ground is not level.</summary>
		private Vector3 OnGround(Vector3 position)
		{
			float height = settings.SharedScenery ? HillHeight(position.x, position.z) : 0f;
			return height > 0f ? new Vector3(position.x, height + 0.05f, position.z) : position;
		}

		/// <summary>Adds one more copy of the arena's scene file, with its own physics.</summary>
		private IEnumerator LoadCopy()
		{
			int before = scenes.Count;
			AsyncOperation loading = EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaScene, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
			if (loading == null)
			{
				throw new InvalidOperationException($"{ArenaScene} could not be loaded: it is an empty scene, and part of the project.");
			}
			loading.completed += TakeCopy;
			while (!loading.isDone)
			{
				yield return null;
			}
			if (scenes.Count != before + 1)
			{
				throw new InvalidOperationException($"{ArenaScene} was loaded and is not among the loaded scenes.");
			}
		}

		/// <summary>The copy that has just loaded joins the others; one that comes after the fight was broken off goes again.</summary>
		private void TakeCopy(AsyncOperation loading)
		{
			for (int i = UnityEngine.SceneManagement.SceneManager.sceneCount - 1; i >= 0; i--)
			{
				Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
				if (!scene.isLoaded || scene.path != ArenaScene || scenes.Contains(scene))
				{
					continue;
				}
				if (over)
				{
					UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
				}
				else
				{
					scenes.Add(scene);
				}
				return;
			}
		}

		private void AddScenery(Scene scene)
		{
			if (terrain == null)
			{
				MakeScenery();
			}
			var ground = new GameObject("Terrain");
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ground, scene);
			ground.transform.position = TerrainCorner;
			ground.AddComponent<TerrainCollider>().terrainData = terrain;
			// Inactive until it is in its scene and has its set: waking is what hands it to the streamer.
			var posts = new GameObject(ScenePropColliders.ObjectName);
			posts.SetActive(false);
			posts.AddComponent<ScenePropColliders>().Put(props);
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(posts, scene);
			posts.SetActive(true);
			postObjects.Add(posts);
		}

		private void MakeScenery()
		{
			terrain = new TerrainData { name = "FightReplay Terrain", heightmapResolution = TerrainResolution };
			terrain.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
			var heights = new float[TerrainResolution, TerrainResolution];
			float cell = TerrainSize / (TerrainResolution - 1);
			for (int z = 0; z < TerrainResolution; z++)
			{
				for (int x = 0; x < TerrainResolution; x++)
				{
					heights[z, x] = HillHeight(TerrainCorner.x + x * cell, TerrainCorner.z + z * cell) / TerrainHeight;
				}
			}
			terrain.SetHeights(0, 0, heights);

			postMesh = PostMesh();
			props = ScriptableObject.CreateInstance<ScenePropCollisionSet>();
			props.name = "FightReplay Props";
			props.Source = "FightReplay";
			props.Prototypes = new[] { new ScenePropCollisionSet.Prototype { Mesh = postMesh, Layer = 0 } };
			props.Instances = new ScenePropCollisionSet.Instance[Posts.Length];
			for (int i = 0; i < Posts.Length; i++)
			{
				props.Instances[i] = new ScenePropCollisionSet.Instance { Prototype = 0, Position = Posts[i].Position, Rotation = Quaternion.Euler(0f, 20f * i, 0f), Scale = Posts[i].Size };
			}
		}

		/// <summary>A closed box a metre each way, standing on its origin, that scripts can read as baked props' meshes can be.</summary>
		private static Mesh PostMesh()
		{
			var mesh = new Mesh { name = "FightReplay Post" };
			mesh.SetVertices(new List<Vector3>
			{
				new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f),
				new Vector3(-0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(-0.5f, 1f, 0.5f),
			});
			// Clockwise seen from outside.
			mesh.SetTriangles(new[]
			{
				0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 5, 1, 0, 4, 5, 1, 6, 2, 1, 5, 6, 2, 7, 3, 2, 6, 7, 3, 4, 0, 3, 7, 4,
			}, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// <summary>A fight that says it shares its static world, and does not, would prove nothing about sharing.</summary>
		private void AssertSharedWorld()
		{
			if (!settings.SharedScenery || !settings.Live)
			{
				return;
			}
			SceneAssetCollisionWorld shared = MotorCollisionWorlds.ForScene(scenes[0]).Asset;
			foreach (Scene scene in scenes)
			{
				if (!ReferenceEquals(shared, MotorCollisionWorlds.ForScene(scene).Asset))
				{
					throw new InvalidOperationException("The copies do not share one static collision world.");
				}
			}
			if (shared.Terrains != 1 || shared.Props != Posts.Length)
			{
				throw new InvalidOperationException($"The shared static world holds {shared.Terrains} terrains and {shared.Props} props, not 1 and {Posts.Length}.");
			}
		}

		private void AddTerrainSource(List<NavMeshBuildSource> sources)
		{
			if (terrain != null)
			{
				sources.Add(new NavMeshBuildSource
				{
					shape = NavMeshBuildSourceShape.Terrain,
					sourceObject = terrain,
					transform = Matrix4x4.TRS(TerrainCorner, Quaternion.identity, Vector3.one),
				});
			}
		}

		private void DestroyScenery()
		{
			// The streamer reads the props' mesh until their object sleeps, and the scenes take a few frames to go.
			foreach (GameObject posts in postObjects)
			{
				if (posts != null)
				{
					posts.SetActive(false);
				}
			}
			postObjects.Clear();
			if (terrain == null)
			{
				return;
			}
			UnityEngine.Object.Destroy(terrain);
			UnityEngine.Object.Destroy(props);
			UnityEngine.Object.Destroy(postMesh);
			terrain = null;
			props = null;
			postMesh = null;
		}

		// ── The patrol ──────────────────────────────────────────────────────────────

		/// <summary>The loop a patrol rides, away from the fight in the middle.</summary>
		private static readonly Vector3[] PatrolLoop =
		{
			new Vector3(-20f, 0f, 24f), new Vector3(20f, 0f, 24f), new Vector3(20f, 0f, 34f), new Vector3(-20f, 0f, 34f),
		};

		/// <summary>The settlement the patrol belongs to: far enough off that the fight is none of its business until it is hurt.</summary>
		private static readonly NPCWardSettings PatrolWard = new NPCWardSettings
		{
			Enabled = true,
			WardId = 1,
			WardName = "FightReplay",
			Centre = new Vector3(0f, 0f, 29f),
			Radius = 10f,
			Duty = NPCWardDuty.Patrol,
		};

		private PatrolFormation PatrolOf(int copy)
		{
			while (patrols.Count <= copy)
			{
				patrols.Add(new PatrolFormation());
			}
			return patrols[copy];
		}
	}
}
#endif
