using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// What is only air and light in the Lantern Boughs: the fog's closed top, the forest painted round the horizon, the
	/// blight's smoke and the sparks that drift between the lanterns. Seen only: servers never hold it.
	/// </summary>
	internal static class LanternBoughsMist
	{
		public static void Raise(Transform root)
		{
			Host(root, "Fog", Disc(LanternBoughsLand.Fog, LanternBoughsScenery.Rim + 1f, 0.011f, new Vector2(0f, 0f)), LanternBoughsArt.Fog);
			Host(root, "Horizon", Wall(), LanternBoughsArt.Horizon);

			// Banks that drift over the fog and climb a little.
			Cloud(root, "Fog Banks West", new Vector3(-80f, LanternBoughsLand.Fog + 2.5f, 0f), new Vector3(110f, 2f, 76f), LanternBoughsArt.Puff, 46, 17f, new Vector2(10f, 19f), new Color(0.3f, 0.15f, 0.46f, 0.3f), new Vector3(0.5f, 0.12f, 0.25f), 21);
			Cloud(root, "Fog Banks East", new Vector3(118f, LanternBoughsLand.Fog + 3f, 0f), new Vector3(26f, 2f, 70f), LanternBoughsArt.Puff, 16, 17f, new Vector2(9f, 16f), new Color(0.26f, 0.14f, 0.42f, 0.28f), new Vector3(-0.4f, 0.1f, 0.2f), 22);
			for (int i = 0; i < LanternBoughsScenery.Made.Smokes.Count; i++) Cloud(root, "Blight Smoke " + (i + 1), LanternBoughsScenery.Made.Smokes[i], new Vector3(0.4f, 0.2f, 0.4f), LanternBoughsArt.Puff, 9, 4.5f, new Vector2(0.6f, 1.3f), new Color(0.42f, 0.13f, 0.7f, 0.2f), new Vector3(0.06f, 0.42f, 0.04f), 31u + (uint)i);
			// Sparks: small, slow, warm by the village and pale in the glade and on the road.
			Cloud(root, "Sparks of the Run", new Vector3(-78f, LanternBoughsLand.Up + 16f, 0f), new Vector3(96f, 12f, 26f), LanternBoughsArt.Spark, 90, 9f, new Vector2(0.05f, 0.11f), new Color(1f, 0.62f, 0.25f, 0.85f), new Vector3(0.18f, 0.1f, 0.12f), 41);
			Cloud(root, "Sparks of the Glade", new Vector3(-2f, LanternBoughsLand.Up + 7.4f, 0f), new Vector3(30f, 3f, 16f), LanternBoughsArt.Spark, 34, 8f, new Vector2(0.04f, 0.09f), new Color(0.5f, 0.95f, 0.85f, 0.8f), new Vector3(0.1f, 0.12f, 0.06f), 42);
			Cloud(root, "Dust in the Moonlight", new Vector3(34f, LanternBoughsLand.Up + 8f, 1f), new Vector3(7f, 7f, 5f), LanternBoughsArt.Spark, 26, 9f, new Vector2(0.025f, 0.05f), new Color(0.6f, 0.8f, 1f, 0.6f), new Vector3(0.05f, -0.08f, 0.04f), 43);
			Cloud(root, "Sparks of the Gate", new Vector3(LanternBoughsPlan.GateAt - 1.6f, LanternBoughsPlan.GateHigh + 2.6f, 0f), new Vector3(3f, 5f, 5.4f), LanternBoughsArt.Spark, 36, 4f, new Vector2(0.04f, 0.09f), new Color(0.6f, 0.9f, 1f, 0.9f), new Vector3(0.34f, 0.1f, 0f), 44);
		}

		/// <summary>An object that is only seen.</summary>
		public static GameObject Host(Transform root, string name, Mesh mesh, params Material[] materials)
		{
			var host = new GameObject(name);
			host.transform.SetParent(root, false);
			host.AddComponent<MeshFilter>().sharedMesh = mesh;
			var drawn = host.AddComponent<MeshRenderer>();
			drawn.sharedMaterials = materials;
			drawn.shadowCastingMode = ShadowCastingMode.Off;
			drawn.receiveShadows = false;
			drawn.lightProbeUsage = LightProbeUsage.Off;
			drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
			return host;
		}

		private static Mesh Keep(string name, List<Vector3> points, List<Vector2> places, List<int> triangles)
		{
			string path = $"{LanternBoughsArt.Folder}/{name}.asset";
			var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
			bool made = mesh == null;
			if (made) mesh = new Mesh();
			mesh.Clear();
			mesh.name = name;
			mesh.SetVertices(points);
			mesh.SetNormals(points.ConvertAll(_ => Vector3.up));
			mesh.SetUVs(0, places);
			mesh.SetColors(Enumerable.Repeat(new Color32(255, 255, 255, 255), points.Count).ToList());
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			if (made) AssetDatabase.CreateAsset(mesh, path);
			EditorUtility.SetDirty(mesh);
			return mesh;
		}

		private static Mesh Disc(float y, float radius, float tiles, Vector2 shift)
		{
			var points = new List<Vector3>();
			var places = new List<Vector2>();
			var triangles = new List<int>();
			const int round = 48, rings = 6;
			for (int j = 0; j <= rings; j++)
			{
				for (int i = 0; i <= round; i++)
				{
					float a = i / (float)round * Mathf.PI * 2f, r = radius * j / rings;
					var at = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
					points.Add(at);
					places.Add(new Vector2(at.x, at.z) * tiles + shift);
					if (i == round || j == rings) continue;
					int p = j * (round + 1) + i, q = p + round + 1;
					triangles.AddRange(new[] { p, q + 1, q, p, p + 1, q + 1 });
				}
			}
			return Keep("Fog Top", points, places, triangles);
		}

		/// <summary>The painted forest, looked at from within.</summary>
		private static Mesh Wall()
		{
			var points = new List<Vector3>();
			var places = new List<Vector2>();
			var triangles = new List<int>();
			const int round = 72;
			float low = LanternBoughsLand.Fog - 2f;
			for (int i = 0; i <= round; i++)
			{
				float a = i / (float)round * Mathf.PI * 2f;
				for (int j = 0; j < 2; j++)
				{
					points.Add(new Vector3(Mathf.Cos(a) * LanternBoughsScenery.Rim, low + j * LanternBoughsScenery.RimHigh, Mathf.Sin(a) * LanternBoughsScenery.Rim));
					places.Add(new Vector2(i / (float)round, j));
				}
				if (i == round) continue;
				int p = i * 2;
				triangles.AddRange(new[] { p, p + 3, p + 1, p, p + 2, p + 3 });
			}
			return Keep("Horizon Wall", points, places, triangles);
		}

		private static void Cloud(Transform root, string name, Vector3 at, Vector3 box, Material material, int count, float seconds, Vector2 wide, Color colour, Vector3 drift, uint seed)
		{
			var host = new GameObject(name);
			host.transform.SetParent(root, false);
			host.transform.position = at;
			var cloud = host.AddComponent<ParticleSystem>();
			cloud.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			cloud.useAutoRandomSeed = false;
			cloud.randomSeed = seed;
			ParticleSystem.MainModule main = cloud.main;
			main.duration = seconds;
			main.loop = true;
			main.prewarm = true;
			main.playOnAwake = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(seconds * 0.75f, seconds);
			main.startSpeed = 0f;
			main.startSize = new ParticleSystem.MinMaxCurve(wide.x, wide.y);
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
			main.startColor = colour;
			main.maxParticles = count + 8;
			main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
			ParticleSystem.EmissionModule emission = cloud.emission;
			emission.rateOverTime = count / (seconds * 0.87f);
			ParticleSystem.ShapeModule shape = cloud.shape;
			shape.shapeType = ParticleSystemShapeType.Box;
			shape.scale = box;
			ParticleSystem.VelocityOverLifetimeModule move = cloud.velocityOverLifetime;
			move.enabled = true;
			move.space = ParticleSystemSimulationSpace.World;
			move.x = new ParticleSystem.MinMaxCurve(drift.x * 0.4f, drift.x * 1.4f);
			move.y = new ParticleSystem.MinMaxCurve(drift.y * 0.4f, drift.y * 1.4f);
			move.z = new ParticleSystem.MinMaxCurve(-drift.z, drift.z);
			ParticleSystem.ColorOverLifetimeModule fade = cloud.colorOverLifetime;
			fade.enabled = true;
			var over = new Gradient();
			over.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
			fade.color = over;
			var drawn = host.GetComponent<ParticleSystemRenderer>();
			drawn.sharedMaterial = material;
			drawn.renderMode = ParticleSystemRenderMode.Billboard;
			drawn.shadowCastingMode = ShadowCastingMode.Off;
			drawn.receiveShadows = false;
			drawn.maxParticleSize = 3f;
			cloud.Play();
		}
	}
}
