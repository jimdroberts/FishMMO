using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The fire and the tall smoke of the raid. A structure's own flames are a hearth's, drawn close by and only the nearest
	/// few, and its smoke rises some ten metres; a burning mill has to be seen from everywhere in the valley, and still stand
	/// behind the player when the ferry leaves. Seen only: servers never hold it.
	/// </summary>
	internal static class HarrowsEndSmoke
	{
		private const string Root = "Fires of the Raid";
		internal const string PuffPath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Smoke.png";
		internal const string MaterialPath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Smoke.mat";
		internal const string TonguePath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Flame.png";
		internal const string FlameMaterialPath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Flame.mat";
		internal const string FlamePath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Flame.prefab";
		internal const string ParticleMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

		/// <summary>What is written beside the scene for them.</summary>
		public static readonly string[] Files = { PuffPath, MaterialPath, TonguePath, FlameMaterialPath, FlamePath };

		/// <summary>After the haze over the far land, which lies behind all of it.</summary>
		private const int SmokeQueue = 3010;

		/// <summary>Four puffs to a side of the picture, and how many pixels each is wide.</summary>
		private const int Side = 2, Pixels = 128;

		/// <summary>Stands the columns in the scene.</summary>
		public static void Raise(Scene scene)
		{
			GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == Root);
			if (old != null) Object.DestroyImmediate(old);
			var root = new GameObject(Root);
			SceneManager.MoveGameObjectToScene(root, scene);
			root.AddComponent<ClientOnlyObject>();
			Material material = Paint(PuffPath, MaterialPath, Puff, Color.white);

			material.renderQueue = SmokeQueue;
			Vector2 mill = HarrowsEndVillage.MillAt;
			uint seed = 11;
			void Rise(string name, float x, float z, float up, float narrow, float wide, float seconds, float rise, int puffs, float thick) =>
				Column(root.transform, name, new Vector3(x, HarrowsEndVillage.Ground(x, z) + up, z), narrow, wide, seconds, rise, puffs, thick, material, seed++);
			Rise("Mill Smoke", mill.x, mill.y, 13f, 2.6f, 19f, 50f, 1.9f, 80, 0.78f);
			Rise("Barn Smoke", 66f, -27f, 6.5f, 1.8f, 9f, 28f, 1.4f, 36, 0.62f);
			foreach (Vector2 rick in HarrowsEndVillage.Ricks) Rise("Rick Smoke", rick.x, rick.y, 4f, 1.4f, 8f, 30f, 1.3f, 30, 0.55f);

			Material burning = Paint(TonguePath, FlameMaterialPath, Tongue, new Color(2.6f, 2.1f, 1.7f, 1f));
			burning.renderQueue = SmokeQueue + 1;
			GameObject flame = Flame(burning);
			void Burn(string name, Vector3 at, float scale)
			{
				var one = (GameObject)PrefabUtility.InstantiatePrefab(flame, root.transform);
				one.name = name;
				one.transform.position = at;
				one.transform.localScale = Vector3.one * scale;
			}
			foreach (StructureBuilding building in HarrowsEndBuilder.Of<StructureBuilding>(scene))
			{
				if (!building.name.StartsWith("Burning") && building.name != "Smoking Barn") continue;
				bool sails = building.name == "Burning Mill";
				foreach (SceneEmitter light in ((StructureLayout)building.Design).Lights)
				{
					if (light.Kind != SceneEmitterKind.Fire) continue;
					Burn(building.name + " Flame", building.transform.TransformPoint(light.Position) - Vector3.up * (sails ? 0.5f : 0.4f), (sails ? 1.3f : 1.45f) * Mathf.Lerp(0.8f, 1.25f, (light.Seed & 0xFF) / 255f));
				}
				// Each roof has its own smoke; it starts over the ridge, higher than anybody on the roofs looks.
				if (building.name.StartsWith("Burning House")) Rise(building.name + " Smoke", building.transform.position.x, building.transform.position.z, 7f, 2f, 9f, 26f, 1.5f, 26, 0.6f);
			}
			foreach (KeyValuePair<Vector3, float> fire in HarrowsEndVillage.Fires) Burn("Fire", fire.Key, fire.Value);
		}

		private static void Column(Transform root, string name, Vector3 at, float narrow, float wide, float seconds, float rise, int puffs, float thick, Material material, uint seed)
		{
			var host = new GameObject(name);
			host.transform.SetParent(root, false);
			// A cone's particles leave along its forward.
			host.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
			var smoke = host.AddComponent<ParticleSystem>();
			smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			smoke.useAutoRandomSeed = false;
			smoke.randomSeed = seed;

			ParticleSystem.MainModule main = smoke.main;
			main.duration = seconds;
			main.loop = true;
			main.prewarm = true;
			main.playOnAwake = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = new ParticleSystem.MinMaxCurve(seconds * 0.8f, seconds);
			main.startSpeed = new ParticleSystem.MinMaxCurve(rise * 0.85f, rise * 1.15f);
			main.startSize = new ParticleSystem.MinMaxCurve(wide * 0.8f, wide * 1.2f);
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.8f, 0.8f, thick), new Color(1f, 1f, 1f, thick));
			main.maxParticles = puffs + 8;
			main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;

			ParticleSystem.EmissionModule emission = smoke.emission;
			emission.rateOverTime = puffs / (seconds * 0.9f);

			ParticleSystem.ShapeModule shape = smoke.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.angle = 4f;
			shape.radius = narrow * 0.4f;

			// It leans the more the higher it is: the air is still by the ground at dawn.
			ParticleSystem.ForceOverLifetimeModule wind = smoke.forceOverLifetime;
			wind.enabled = true;
			wind.space = ParticleSystemSimulationSpace.World;
			wind.x = 0.028f;
			wind.y = 0f;
			wind.z = 0.016f;

			ParticleSystem.SizeOverLifetimeModule size = smoke.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, narrow / wide, 0f, 1.6f), new Keyframe(1f, 1f, 0.5f, 0f)));

			// Lit by the fire at its foot, soot over it, then the low sun's warm grey as it thins.
			ParticleSystem.ColorOverLifetimeModule colour = smoke.colorOverLifetime;
			colour.enabled = true;
			var over = new Gradient();
			over.SetKeys(new[]
				{
					new GradientColorKey(new Color(0.62f, 0.27f, 0.1f), 0f), new GradientColorKey(new Color(0.2f, 0.155f, 0.13f), 0.09f),
					new GradientColorKey(new Color(0.25f, 0.215f, 0.2f), 0.4f), new GradientColorKey(new Color(0.5f, 0.43f, 0.38f), 1f)
				},
				new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
			colour.color = over;

			ParticleSystem.RotationOverLifetimeModule turn = smoke.rotationOverLifetime;
			turn.enabled = true;
			turn.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

			ParticleSystem.TextureSheetAnimationModule sheet = smoke.textureSheetAnimation;
			sheet.enabled = true;
			sheet.numTilesX = Side;
			sheet.numTilesY = Side;
			sheet.frameOverTime = 0f;
			sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

			var drawn = host.GetComponent<ParticleSystemRenderer>();
			drawn.sharedMaterial = material;
			drawn.renderMode = ParticleSystemRenderMode.Billboard;
			drawn.sortMode = ParticleSystemSortMode.Distance;
			drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			drawn.receiveShadows = false;
			drawn.maxParticleSize = 4f;
			smoke.Play();
		}

		/// <summary>One place that burns: a dozen tongues a second or so, a metre and a half high.</summary>
		private static GameObject Flame(Material material)
		{
			var host = new GameObject("Flame");
			try
			{
				var fire = host.AddComponent<ParticleSystem>();
				fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
				ParticleSystem.MainModule main = fire.main;
				main.duration = 2f;
				main.loop = true;
				main.prewarm = true;
				main.playOnAwake = true;
				main.simulationSpace = ParticleSystemSimulationSpace.Local;
				main.scalingMode = ParticleSystemScalingMode.Hierarchy;
				main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
				main.startSpeed = 0f;
				main.startSize3D = true;
				main.startSizeX = new ParticleSystem.MinMaxCurve(0.6f, 1.05f);
				main.startSizeY = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
				main.startSizeZ = 1f;
				main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.8f, 0.95f), new Color(1f, 1f, 1f, 1f));
				main.maxParticles = 16;
				main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;

				ParticleSystem.EmissionModule emission = fire.emission;
				emission.rateOverTime = 12f;

				ParticleSystem.ShapeModule shape = fire.shape;
				shape.shapeType = ParticleSystemShapeType.Box;
				shape.scale = new Vector3(0.9f, 0.1f, 0.7f);

				ParticleSystem.VelocityOverLifetimeModule rise = fire.velocityOverLifetime;
				rise.enabled = true;
				rise.space = ParticleSystemSimulationSpace.World;
				rise.x = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
				rise.y = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
				rise.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.2f);

				ParticleSystem.SizeOverLifetimeModule size = fire.sizeOverLifetime;
				size.enabled = true;
				size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 4f), new Keyframe(0.3f, 1f, 0f, 0f), new Keyframe(1f, 0.25f, -1.4f, 0f)));

				ParticleSystem.ColorOverLifetimeModule colour = fire.colorOverLifetime;
				colour.enabled = true;
				var over = new Gradient();
				over.SetKeys(new[]
					{
						new GradientColorKey(new Color(1f, 0.72f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.4f),
						new GradientColorKey(new Color(0.8f, 0.17f, 0.03f), 0.75f), new GradientColorKey(new Color(0.2f, 0.06f, 0.03f), 1f)
					},
					new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.15f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
				colour.color = over;

				ParticleSystem.TextureSheetAnimationModule sheet = fire.textureSheetAnimation;
				sheet.enabled = true;
				sheet.numTilesX = Side;
				sheet.numTilesY = Side;
				sheet.frameOverTime = 0f;
				sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

				var drawn = host.GetComponent<ParticleSystemRenderer>();
				drawn.sharedMaterial = material;
				drawn.renderMode = ParticleSystemRenderMode.VerticalBillboard;
				drawn.sortMode = ParticleSystemSortMode.OldestInFront;
				drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				drawn.receiveShadows = false;
				drawn.maxParticleSize = 3f;
				return PrefabUtility.SaveAsPrefabAsset(host, FlamePath);
			}
			finally
			{
				Object.DestroyImmediate(host);
			}
		}

		/// <summary>A picture of four looks, painted from a rule, and the material that draws it.</summary>
		private static Material Paint(string picturePath, string materialPath, System.Func<float, float, int, Color> look, Color tint)
		{
			int wide = Side * Pixels;
			var picture = new Texture2D(wide, wide, TextureFormat.RGBA32, false);
			var pixels = new Color[wide * wide];
			for (int y = 0; y < wide; y++)
			{
				for (int x = 0; x < wide; x++)
				{
					float u = (x % Pixels + 0.5f) / Pixels * 2f - 1f, v = (y % Pixels + 0.5f) / Pixels * 2f - 1f;
					pixels[y * wide + x] = look(u, v, x / Pixels + y / Pixels * Side);
				}
			}
			picture.SetPixels(pixels);
			File.WriteAllBytes(picturePath, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
			AssetDatabase.ImportAsset(picturePath);
			var importer = (TextureImporter)AssetImporter.GetAtPath(picturePath);
			if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
			{
				importer.alphaIsTransparency = true;
				importer.wrapMode = TextureWrapMode.Clamp;
				importer.SaveAndReimport();
			}

			var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
			if (material == null)
			{
				var model = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterial);
				if (model == null) throw new FileNotFoundException($"There is no particle material at '{ParticleMaterial}'.");
				material = new Material(model);
				AssetDatabase.CreateAsset(material, materialPath);
			}
			material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picturePath));
			material.SetColor("_BaseColor", tint);
			EditorUtility.SetDirty(material);
			return material;
		}

		/// <summary>A round heap of billows.</summary>
		private static Color Puff(float u, float v, int tile)
		{
			float billow = Billow(u * 1.7f + tile * 13.7f, v * 1.7f + tile * 5.3f);
			float round = Mathf.Sqrt(u * u + v * v) + (0.5f - billow) * 0.55f;
			float alpha = Soft(0.86f, 0.25f, round) * Soft(0.98f, 0.8f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)));
			float light = Mathf.Clamp01(0.62f + (billow - 0.5f) * 0.9f);
			return new Color(light, light, light, alpha * (0.7f + 0.3f * billow));
		}

		/// <summary>A tongue of flame: broad at the foot, licking to a bent point, bright within.</summary>
		private static Color Tongue(float u, float v, int tile)
		{
			float up = Mathf.Clamp01((v + 0.92f) / 1.8f);
			float bend = (Mathf.PerlinNoise(tile * 7.3f + 0.5f, up * 2.2f + tile) - 0.5f) * 1.3f * up;
			float broad = 0.62f * Mathf.Sqrt(Mathf.Clamp01(up * 6f)) * Mathf.Pow(1f - up, 0.75f) + 0.02f;
			float lick = (Mathf.PerlinNoise(u * 3.1f + tile * 11f, v * 1.9f + tile * 3f) - 0.5f) * 0.3f;
			float off = Mathf.Abs(u - bend) / (broad * (1f + lick));
			float alpha = Soft(1f, 0.55f, off) * Soft(0f, 0.08f, up) * Soft(1f, 0.93f, up);
			float hot = Mathf.Clamp01(1.05f - off * 0.55f - up * 0.35f);
			return new Color(1f, Mathf.Lerp(0.55f, 1f, hot), Mathf.Lerp(0.3f, 0.95f, hot * hot), alpha);
		}

		/// <summary>From 0 where a value stands at the first bound to 1 at the second, eased.</summary>
		private static float Soft(float none, float full, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(none, full, value));

		/// <summary>Heaped noise in 0 to 1: rounded tops with creases between.</summary>
		private static float Billow(float x, float y)
		{
			float sum = 0f, share = 0.5f, all = 0f;
			for (int octave = 0; octave < 4; octave++)
			{
				sum += share * (1f - Mathf.Abs(Mathf.PerlinNoise(x + 31.4f, y + 17.9f) * 2f - 1f));
				all += share;
				share *= 0.55f;
				x = x * 2.03f + 7.1f;
				y = y * 2.03f + 3.7f;
			}
			return Mathf.Clamp01(sum / all * 1.25f - 0.2f);
		}
	}
}
