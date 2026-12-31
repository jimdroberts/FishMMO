using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Structures;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The eruption: the mountain's ash and sparks, embers over the lava, ash that falls on everything, rocks that come down
	/// beside the pillars, the red cloud over it all and the flames in the slavers' baskets. Seen only: servers never hold it,
	/// and nothing of it touches anybody.
	/// </summary>
	internal static class BlackQuarryFire
	{
		internal const string RootName = "Eruption", CloudName = "Ash Cloud";
		private const string Folder = BlackQuarryBuilder.Folder + "/" + BlackQuarryPlan.SceneName + " Fire";
		private const string ParticleMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

		/// <summary>Everything written beside the scene for it.</summary>
		public static readonly HashSet<string> Files = new HashSet<string>();

		/// <summary>The looks in one picture, two to a side, and how many pixels each is wide.</summary>
		private const int Side = 2, Pixels = 128;

		public static void Raise(Scene scene, List<string> notes)
		{
			Files.Clear();
			WorldEditorAssets.EnsureFolder(Folder);
			Transform root = BlackQuarryBuilder.Root(scene, RootName);
			root.gameObject.AddComponent<ClientOnlyObject>();
			Material puff = Paint("Ash Puff", Puff, Color.white), tongue = Paint("Flame", Tongue, new Color(2.6f, 2.1f, 1.7f, 1f)), spark = Paint("Spark", Spark, new Color(3f, 1.6f, 0.9f, 1f)), flake = Paint("Flake", Flake, Color.white);

			Mountain(root, puff, spark);
			Lava(root, spark, puff);
			Ash(root, flake);
			Rocks(root, spark, puff);
			Cloud(root);
			Mirror(root);
			Glow(root);
			GameObject flame = Flame(tongue);
			int fires = 0, lanterns = 0;
			foreach (StructureBuilding building in HarrowsEndBuilder.Of<StructureBuilding>(scene))
			{
				foreach (SceneEmitter light in ((StructureLayout)building.Design).Lights)
				{
					if (light.Kind == SceneEmitterKind.Lamp && building.transform.position.x < FarShore)
					{
						Lantern(root, building.name + " Lantern", building.transform.TransformPoint(light.Position));
						lanterns++;
					}
					if (light.Kind != SceneEmitterKind.Fire) continue;
					var one = (GameObject)PrefabUtility.InstantiatePrefab(flame, root);
					one.name = building.name + " Flame";
					one.transform.position = building.transform.TransformPoint(light.Position) - Vector3.up * 0.16f;
					one.transform.localScale = Vector3.one * Mathf.Lerp(0.56f, 0.72f, (light.Seed & 0xFF) / 255f);
					fires++;
				}
			}
			foreach (string guid in AssetDatabase.FindAssets("", new[] { Folder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (!Files.Contains(path)) AssetDatabase.DeleteAsset(path);
			}
			AssetDatabase.SaveAssets();
			notes.Add($"Eruption: {fires} fires and {lanterns} lanterns burn in the quarry.");
		}

		// ── Particles ──

		private static Color Rgba(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

		private static ParticleSystem.MinMaxCurve Between(float a, float b) => new ParticleSystem.MinMaxCurve(a, b);

		/// <summary>A particle system that runs by itself and forever, stopped while it is made ready.</summary>
		private static ParticleSystem System(Transform root, string name, Vector3 at, Quaternion turn, uint seed, float seconds, ParticleSystem.MinMaxCurve life, ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size, float rate, int most, Material material, bool sheeted = true)
		{
			var host = new GameObject(name);
			host.transform.SetParent(root, false);
			host.transform.SetPositionAndRotation(at, turn);
			var system = host.AddComponent<ParticleSystem>();
			system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
			system.useAutoRandomSeed = false;
			system.randomSeed = seed;
			ParticleSystem.MainModule main = system.main;
			main.duration = seconds;
			main.loop = true;
			main.prewarm = true;
			main.playOnAwake = true;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startLifetime = life;
			main.startSpeed = speed;
			main.startSize = size;
			main.maxParticles = most;
			main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
			ParticleSystem.EmissionModule emission = system.emission;
			emission.rateOverTime = rate;
			if (sheeted)
			{
				ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
				sheet.enabled = true;
				sheet.numTilesX = Side;
				sheet.numTilesY = Side;
				sheet.frameOverTime = 0f;
				sheet.startFrame = Between(0f, 0.999f);
			}
			var drawn = host.GetComponent<ParticleSystemRenderer>();
			drawn.sharedMaterial = material;
			drawn.renderMode = ParticleSystemRenderMode.Billboard;
			drawn.shadowCastingMode = ShadowCastingMode.Off;
			drawn.receiveShadows = false;
			drawn.maxParticleSize = 4f;
			return system;
		}

		private static void Boxed(ParticleSystem system, Vector3 size)
		{
			ParticleSystem.ShapeModule shape = system.shape;
			shape.shapeType = ParticleSystemShapeType.Box;
			shape.scale = size;
		}

		private static void Coned(ParticleSystem system, float angle, float radius)
		{
			ParticleSystem.ShapeModule shape = system.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.angle = angle;
			shape.radius = radius;
		}

		private static void Coloured(ParticleSystem system, params (float At, Color Colour)[] keys)
		{
			var over = new Gradient();
			var colours = new GradientColorKey[keys.Length];
			var alphas = new GradientAlphaKey[keys.Length];
			for (int i = 0; i < keys.Length; i++)
			{
				colours[i] = new GradientColorKey(keys[i].Colour, keys[i].At);
				alphas[i] = new GradientAlphaKey(keys[i].Colour.a, keys[i].At);
			}
			over.SetKeys(colours, alphas);
			ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
			colour.enabled = true;
			colour.color = over;
		}

		private static void Grows(ParticleSystem system, float from, float bend = 1.6f)
		{
			ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, bend), new Keyframe(1f, 1f, 0.4f, 0f)));
		}

		/// <summary>The same push on all of them along the world's axes.</summary>
		private static void Blown(ParticleSystem system, Vector3 push)
		{
			ParticleSystem.ForceOverLifetimeModule wind = system.forceOverLifetime;
			wind.enabled = true;
			wind.space = ParticleSystemSimulationSpace.World;
			wind.x = push.x;
			wind.y = push.y;
			wind.z = push.z;
		}

		private static void Turned(ParticleSystem system, float most)
		{
			ParticleSystem.MainModule main = system.main;
			main.startRotation = Between(0f, Mathf.PI * 2f);
			ParticleSystem.RotationOverLifetimeModule turn = system.rotationOverLifetime;
			turn.enabled = true;
			turn.z = Between(-most, most);
		}

		private static readonly Quaternion Up = Quaternion.Euler(-90f, 0f, 0f);

		/// <summary>The ash that stands over the crater and leans inland, and the glowing rock thrown up through it.</summary>
		private static void Mountain(Transform root, Material puff, Material spark)
		{
			var crater = new Vector3(BlackQuarryLand.PeakX, BlackQuarryLand.CraterLava + 3f, BlackQuarryLand.PeakZ);
			ParticleSystem plume = System(root, "Ash Plume", crater, Up, 21, 44f, Between(36f, 44f), Between(3.4f, 4.6f), Between(62f, 92f), 2.1f, 100, puff);
			Coned(plume, 7f, 5f);
			Grows(plume, 0.16f, 2f);
			Turned(plume, 0.05f);
			Blown(plume, new Vector3(-0.055f, 0f, 0.05f));
			Coloured(plume, (0f, Rgba(1f, 0.36f, 0.1f, 0f)), (0.03f, Rgba(0.95f, 0.3f, 0.09f, 1f)), (0.12f, Rgba(0.36f, 0.13f, 0.07f, 1f)), (0.3f, Rgba(0.15f, 0.085f, 0.075f, 1f)), (0.65f, Rgba(0.13f, 0.09f, 0.085f, 0.85f)), (1f, Rgba(0.2f, 0.11f, 0.09f, 0f)));
			plume.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.OldestInFront;

			ParticleSystem fountain = System(root, "Fire Fountain", crater - Vector3.up * 2f, Up, 22, 5f, Between(3f, 4.6f), Between(22f, 38f), Between(0.4f, 1.1f), 52f, 250, spark);
			// Straight up, and never large before the eye: the opening film passes over the rim.
			Coned(fountain, 6f, 3.5f);
			fountain.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.012f;
			ParticleSystem.MainModule main = fountain.main;
			main.gravityModifier = 1f;
			Coloured(fountain, (0f, Rgba(1f, 0.85f, 0.5f, 1f)), (0.45f, Rgba(1f, 0.42f, 0.1f, 1f)), (0.85f, Rgba(0.75f, 0.12f, 0.03f, 1f)), (1f, Rgba(0.2f, 0.03f, 0.02f, 0f)));
			Stretched(fountain, 0.05f, 1.4f);
		}

		private static void Stretched(ParticleSystem system, float bySpeed, float length)
		{
			var drawn = system.GetComponent<ParticleSystemRenderer>();
			drawn.renderMode = ParticleSystemRenderMode.Stretch;
			drawn.velocityScale = bySpeed;
			drawn.lengthScale = length;
		}

		/// <summary>Sparks that ride the hot air over the lake, and the haze it lies under.</summary>
		private static void Lava(Transform root, Material spark, Material puff)
		{
			const float middle = -78f;
			ParticleSystem embers = System(root, "Embers", new Vector3(middle, BlackQuarryLand.Lava + 0.2f, 0f), Quaternion.identity, 31, 9f, Between(5f, 9f), 0f, Between(0.03f, 0.09f), 44f, 420, spark);
			embers.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.01f;
			Boxed(embers, new Vector3(84f, 0.4f, 44f));
			Rising(embers, new Vector2(-0.4f, 0.7f), new Vector2(1.2f, 3f), new Vector2(-0.4f, 0.4f));
			ParticleSystem.NoiseModule sway = embers.noise;
			sway.enabled = true;
			sway.strength = 0.9f;
			sway.frequency = 0.22f;
			sway.scrollSpeed = 0.3f;
			sway.quality = ParticleSystemNoiseQuality.Medium;
			Coloured(embers, (0f, Rgba(1f, 0.8f, 0.4f, 0f)), (0.06f, Rgba(1f, 0.72f, 0.3f, 1f)), (0.6f, Rgba(1f, 0.36f, 0.08f, 1f)), (1f, Rgba(0.5f, 0.06f, 0.02f, 0f)));

			ParticleSystem fume = System(root, "Lava Fume", new Vector3(middle, BlackQuarryLand.Lava + 1.2f, 0f), Quaternion.identity, 32, 13f, Between(9f, 13f), 0f, Between(9f, 17f), 2.6f, 36, puff);
			Boxed(fume, new Vector3(80f, 0.5f, 40f));
			Rising(fume, new Vector2(0f, 0.7f), new Vector2(0.35f, 0.8f), new Vector2(-0.2f, 0.3f));
			Turned(fume, 0.05f);
			Coloured(fume, (0f, Rgba(0.85f, 0.26f, 0.08f, 0f)), (0.3f, Rgba(0.6f, 0.19f, 0.07f, 0.12f)), (0.7f, Rgba(0.34f, 0.12f, 0.06f, 0.1f)), (1f, Rgba(0.2f, 0.09f, 0.06f, 0f)));

			// Where the second stream runs into the sea.
			Vector2[] stream = BlackQuarryLand.Streams[1];
			Vector2 mouth = stream[stream.Length - 1];
			ParticleSystem steam = System(root, "Steam", new Vector3(mouth.x - 2f, BlackQuarryLand.Water + 0.5f, mouth.y), Up, 33, 15f, Between(10f, 15f), Between(1.6f, 2.8f), Between(12f, 20f), 3f, 48, puff);
			Coned(steam, 12f, 4f);
			Grows(steam, 0.24f);
			Turned(steam, 0.08f);
			Blown(steam, new Vector3(0.06f, 0f, 0.02f));
			Coloured(steam, (0f, Rgba(1f, 0.5f, 0.25f, 0f)), (0.08f, Rgba(0.85f, 0.42f, 0.27f, 0.6f)), (0.4f, Rgba(0.5f, 0.35f, 0.32f, 0.45f)), (1f, Rgba(0.4f, 0.27f, 0.25f, 0f)));
		}

		private static void Rising(ParticleSystem system, Vector2 x, Vector2 y, Vector2 z)
		{
			ParticleSystem.VelocityOverLifetimeModule rise = system.velocityOverLifetime;
			rise.enabled = true;
			rise.space = ParticleSystemSimulationSpace.World;
			rise.x = Between(x.x, x.y);
			rise.y = Between(y.x, y.y);
			rise.z = Between(z.x, z.y);
		}

		/// <summary>Grey flakes that come down on everything under the open sky; none in the cave.</summary>
		private static void Ash(Transform root, Material flake)
		{
			uint seed = 41;
			foreach ((float from, float to, float half, float foot, float high) in new[] { (-128f, -34f, 20f, 5f, 24f), (-34f, 49f, 13f, 4f, 16f), (75f, 108f, 16f, 0f, 15f) })
			{
				float area = (to - from) * half * 2f, falls = high - foot;
				const float seconds = 16f;
				int count = Mathf.RoundToInt(Mathf.Min(420f, area * falls * 0.011f));
				ParticleSystem ash = System(root, "Falling Ash", new Vector3((from + to) * 0.5f, high, 0f), Quaternion.identity, seed++, seconds, Between(seconds * 0.7f, seconds), 0f, Between(0.05f, 0.13f), count / (seconds * 0.85f), count + 20, flake);
				// A flake right before the eye is a flake, not a grey rag over the picture.
				ash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.008f;
				Boxed(ash, new Vector3(to - from, 1f, half * 2f));
				Rising(ash, new Vector2(0.1f, 0.6f), new Vector2(-falls / seconds * 1.35f, -falls / seconds * 0.85f), new Vector2(-0.35f, 0.15f));
				Turned(ash, 1.4f);
				Coloured(ash, (0f, Rgba(0.46f, 0.40f, 0.38f, 0f)), (0.1f, Rgba(0.46f, 0.40f, 0.38f, 0.9f)), (0.9f, Rgba(0.42f, 0.36f, 0.34f, 0.9f)), (1f, Rgba(0.4f, 0.35f, 0.33f, 0f)));
			}
		}

		/// <summary>Rocks from the mountain, burning behind them, that strike the lava on both sides of the pillars.</summary>
		private static void Rocks(Transform root, Material spark, Material puff)
		{
			const float high = 60f, speed = 16f, pull = 0.9f, seconds = 2.45f;
			(Mesh[] levels, Surface[][] skins) = BlackQuarryMeshes.Meshes("Falling Rock", b => BlackQuarryRocks.Block(b, 0.5f, 0.42f, 0.5f, 17), 17, BlackQuarryMeshes.Folder);
			Material stone = BlackQuarryMeshes.Skin(skins[1][0], default);
			foreach (int side in new[] { -1, 1 })
			{
				// Through the last of its fall it slants towards the pillars, and never reaches one.
				ParticleSystem rocks = System(root, side < 0 ? "Falling Rocks South" : "Falling Rocks North", new Vector3(-74f, BlackQuarryLand.Lava + high, side * 14f), Quaternion.Euler(90f, 0f, 0f), side < 0 ? 51u : 52u, 7f, seconds, speed, Between(0.7f, 2f), 0.55f, 10, stone, false);
				ParticleSystem.ShapeModule shape = rocks.shape;
				shape.shapeType = ParticleSystemShapeType.Box;
				shape.scale = new Vector3(78f, 13f, 0.2f);
				ParticleSystem.MainModule main = rocks.main;
				main.gravityModifier = pull;
				main.startRotation3D = true;
				main.startRotationX = main.startRotationY = main.startRotationZ = Between(0f, Mathf.PI * 2f);
				ParticleSystem.RotationOverLifetimeModule turn = rocks.rotationOverLifetime;
				turn.enabled = true;
				turn.separateAxes = true;
				turn.x = Between(-3f, 3f);
				turn.y = Between(-2f, 2f);
				turn.z = Between(-3f, 3f);
				var drawn = rocks.GetComponent<ParticleSystemRenderer>();
				drawn.renderMode = ParticleSystemRenderMode.Mesh;
				drawn.mesh = levels[1];
				drawn.alignment = ParticleSystemRenderSpace.World;
				drawn.shadowCastingMode = ShadowCastingMode.On;

				ParticleSystem.SubEmittersModule after = rocks.subEmitters;
				after.enabled = true;
				after.AddSubEmitter(Trail(rocks.transform, puff, (uint)(61 + side)), ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing);
				after.AddSubEmitter(Splash(rocks.transform, spark, (uint)(65 + side)), ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritNothing);
			}
		}

		private static ParticleSystem Trail(Transform under, Material puff, uint seed)
		{
			ParticleSystem trail = System(under, "Trail", under.position, Quaternion.identity, seed, 2.45f, Between(1f, 1.9f), 0f, Between(1f, 2.1f), 26f, 420, puff);
			Loose(trail);
			Turned(trail, 0.4f);
			Grows(trail, 0.4f);
			ParticleSystem.ShapeModule shape = trail.shape;
			shape.enabled = false;
			Coloured(trail, (0f, Rgba(1f, 0.62f, 0.22f, 0.95f)), (0.15f, Rgba(0.9f, 0.3f, 0.08f, 0.8f)), (0.4f, Rgba(0.28f, 0.13f, 0.09f, 0.5f)), (1f, Rgba(0.13f, 0.09f, 0.08f, 0f)));
			return trail;
		}

		private static ParticleSystem Splash(Transform under, Material spark, uint seed)
		{
			ParticleSystem splash = System(under, "Splash", under.position, Up, seed, 1f, Between(0.8f, 1.7f), Between(5f, 13f), Between(0.2f, 0.62f), 0f, 260, spark);
			Loose(splash);
			Coned(splash, 32f, 0.6f);
			ParticleSystem.EmissionModule emission = splash.emission;
			emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
			ParticleSystem.MainModule main = splash.main;
			main.gravityModifier = 1.1f;
			Coloured(splash, (0f, Rgba(1f, 0.9f, 0.55f, 1f)), (0.5f, Rgba(1f, 0.45f, 0.1f, 1f)), (1f, Rgba(0.7f, 0.1f, 0.03f, 0f)));
			Stretched(splash, 0.06f, 1.2f);
			return splash;
		}

		/// <summary>One that only another sets off.</summary>
		private static void Loose(ParticleSystem system)
		{
			ParticleSystem.MainModule main = system.main;
			main.loop = false;
			main.prewarm = false;
			main.playOnAwake = false;
		}

		/// <summary>One basket's fire: tongues a metre and a half high, scaled where it is lit.</summary>
		private static GameObject Flame(Material material)
		{
			string path = Folder + "/Quarry Flame.prefab";
			Files.Add(path);
			var holder = new GameObject("Holder");
			try
			{
				ParticleSystem fire = System(holder.transform, "Quarry Flame", Vector3.zero, Quaternion.identity, 71, 2f, Between(0.5f, 0.95f), 0f, 1f, 14f, 18, material);
				fire.useAutoRandomSeed = true;
				ParticleSystem.MainModule main = fire.main;
				main.simulationSpace = ParticleSystemSimulationSpace.Local;
				main.scalingMode = ParticleSystemScalingMode.Hierarchy;
				main.startSize3D = true;
				main.startSizeX = Between(0.7f, 1.15f);
				main.startSizeY = Between(1.2f, 2.1f);
				main.startSizeZ = 1f;
				main.startColor = new ParticleSystem.MinMaxGradient(Rgba(1f, 0.88f, 0.75f, 0.95f), Rgba(1f, 1f, 1f, 1f));
				Boxed(fire, new Vector3(0.7f, 0.1f, 0.6f));
				Rising(fire, new Vector2(-0.05f, 0.25f), new Vector2(0.8f, 1.6f), new Vector2(-0.1f, 0.15f));
				ParticleSystem.SizeOverLifetimeModule size = fire.sizeOverLifetime;
				size.enabled = true;
				size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 4f), new Keyframe(0.3f, 1f, 0f, 0f), new Keyframe(1f, 0.25f, -1.4f, 0f)));
				Coloured(fire, (0f, Rgba(1f, 0.72f, 0.3f, 0f)), (0.15f, Rgba(1f, 0.6f, 0.2f, 0.95f)), (0.45f, Rgba(1f, 0.38f, 0.07f, 0.9f)), (0.75f, Rgba(0.8f, 0.16f, 0.03f, 0.6f)), (1f, Rgba(0.2f, 0.05f, 0.03f, 0f)));
				var drawn = fire.GetComponent<ParticleSystemRenderer>();
				drawn.renderMode = ParticleSystemRenderMode.VerticalBillboard;
				drawn.sortMode = ParticleSystemSortMode.OldestInFront;
				drawn.maxParticleSize = 2f;
				return PrefabUtility.SaveAsPrefabAsset(fire.gameObject, path);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(holder);
			}
		}

		// ── The cloud over the island ──

		/// <summary>
		/// The eruption's cloud, hung over everything as far as one sees: nearly black above, lit from below by the mountain, and
		/// red where it lets the last light in along the horizon. It is painted, for no weather the sky knows looks like it.
		/// </summary>
		private static void Cloud(Transform root)
		{
			const float away = 1300f;
			const int around = 48, up = 20;
			string file = Folder + "/" + CloudName + ".asset";
			Files.Add(file);
			var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
			if (mesh == null)
			{
				mesh = new Mesh { name = CloudName };
				AssetDatabase.CreateAsset(mesh, file);
			}
			var points = new List<Vector3>();
			var uvs = new List<Vector2>();
			var colours = new List<Color>();
			var triangles = new List<int>();
			for (int k = 0; k <= up; k++)
			{
				// Closer rows by the horizon, where it changes most.
				float height = Mathf.Lerp(-4f, 90f, Mathf.Pow(k / (float)up, 2f));
				for (int i = 0; i <= around; i++)
				{
					Vector3 to = Quaternion.Euler(-height, i * 360f / around, 0f) * Vector3.forward;
					points.Add(to * away);
					uvs.Add(new Vector2(i / (float)around, Mathf.Clamp01((height + 4f) / 94f)));
					// Whole down to where the sea ends, and gone under it.
					colours.Add(new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.4f, 0.4f, height))));
				}
			}
			for (int k = 0; k < up; k++)
			{
				for (int i = 0; i < around; i++)
				{
					int a = k * (around + 1) + i, b = a + around + 1;
					triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
				}
			}
			mesh.Clear();
			mesh.SetVertices(points);
			mesh.SetUVs(0, uvs);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			EditorUtility.SetDirty(mesh);

			Material material = Material(CloudName, Picture(CloudName, 1024, 512, Overcast, false), Color.white);
			material.SetFloat("_Cull", (float)CullMode.Off);
			// Over the sky with its moons, under the sea and everything else that is seen through.
			material.renderQueue = (int)RenderQueue.Transparent - 440;
			EditorUtility.SetDirty(material);
			var host = new GameObject(CloudName);
			host.transform.SetParent(root, false);
			host.transform.position = new Vector3(0f, -20f, 0f);
			host.AddComponent<MeshFilter>().sharedMesh = mesh;
			var drawn = host.AddComponent<MeshRenderer>();
			drawn.sharedMaterial = material;
			drawn.shadowCastingMode = ShadowCastingMode.Off;
			drawn.receiveShadows = false;
		}

		/// <summary>The cloud's picture: once round across it, from the horizon to overhead up it.</summary>
		private static Color Overcast(float u, float v)
		{
			float height = v * 94f - 4f, turn = u * 360f;
			Vector3 to = Quaternion.Euler(-height, turn, 0f) * Vector3.forward;
			// Billows of one size all over a flat ceiling: they crowd towards the horizon as a real one's do.
			float reach = 1f / Mathf.Max(0.11f, to.y + 0.06f);
			Vector2 on = new Vector2(to.x, to.z) * reach;
			float great = Billow(on.x * 0.62f + 40f, on.y * 0.62f + 11f), small = Billow(on.x * 1.9f + 7f, on.y * 1.9f + 63f);
			float belly = Mathf.Clamp01(great * 0.72f + small * 0.34f);
			// Lit from under by the mountain, and by the sun that sets behind the slaves' terrace.
			float peak = Mathf.Exp(-Mathf.Pow(Mathf.DeltaAngle(turn, Mathf.Atan2(BlackQuarryLand.PeakX + 40f, BlackQuarryLand.PeakZ) * Mathf.Rad2Deg) / 52f, 2f));
			float west = Mathf.Exp(-Mathf.Pow(Mathf.DeltaAngle(turn, 268f) / 62f, 2f));
			float low = Mathf.Exp(-Mathf.Max(0f, height) / 15f), middle = Mathf.Exp(-Mathf.Max(0f, height) / 34f);
			var dark = new Color(0.055f, 0.034f, 0.036f);
			var red = new Color(0.62f, 0.115f, 0.045f);
			var gold = new Color(1.0f, 0.36f, 0.10f);
			float lit = Mathf.Clamp01(low * 0.55f + middle * (0.16f + 0.55f * peak + 0.42f * west));
			Color sky = Color.Lerp(dark, red, lit * Mathf.Lerp(0.35f, 1.1f, belly));
			sky = Color.Lerp(sky, gold, Mathf.Clamp01(low * (0.2f + 0.6f * peak + 0.75f * west) * Mathf.Lerp(0.3f, 1f, belly)));
			sky += new Color(0.05f, 0.022f, 0.018f) * (belly - 0.4f);
			sky.a = 1f;
			return sky;
		}

		/// <summary>What water and stone mirror: the same cloud. The sky's own mirror sees only what lies above it, and plain quality has none.</summary>
		private static void Mirror(Transform root)
		{
			const int wide = 64, levels = 7;
			string path = Folder + "/Mirrored Cloud.asset";
			Files.Add(path);
			var mirrored = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
			if (mirrored == null)
			{
				mirrored = new Cubemap(wide, TextureFormat.RGBAHalf, true) { name = "Mirrored Cloud" };
				AssetDatabase.CreateAsset(mirrored, path);
			}
			for (int level = 0; level < levels; level++)
			{
				int side = wide >> level, looks = level == 0 ? 1 : 28;
				// The rougher the stone, the wider it looks.
				float spread = Mathf.Tan(Mathf.Min(1.3f, level * 0.2f));
				for (int face = 0; face < 6; face++)
				{
					var pixels = new Color[side * side];
					for (int j = 0; j < side; j++)
					{
						for (int i = 0; i < side; i++)
						{
							Vector3 to = Towards((CubemapFace)face, (i + 0.5f) / side * 2f - 1f, (j + 0.5f) / side * 2f - 1f);
							Quaternion turn = Quaternion.LookRotation(to);
							Color sum = Color.clear;
							for (int k = 0; k < looks; k++)
							{
								float off = Mathf.Sqrt((k + 0.5f) / looks) * spread, a = k * 2.39996f;
								sum += Mirrored(looks == 1 ? to : turn * new Vector3(Mathf.Cos(a) * off, Mathf.Sin(a) * off, 1f).normalized);
							}
							pixels[j * side + i] = sum / looks;
						}
					}
					mirrored.SetPixels(pixels, (CubemapFace)face, level);
				}
			}
			mirrored.Apply(false);
			EditorUtility.SetDirty(mirrored);
			AssetDatabase.SaveAssetIfDirty(mirrored);
			var probe = new GameObject("Mirrored Cloud").AddComponent<ReflectionProbe>();
			probe.transform.SetParent(root, false);
			probe.mode = ReflectionProbeMode.Custom;
			probe.customBakedTexture = mirrored;
			probe.size = new Vector3(6000f, 2000f, 6000f);
			probe.importance = 20;
			probe.intensity = 1f;
		}

		private static Vector3 Towards(CubemapFace face, float s, float t)
		{
			switch (face)
			{
				case CubemapFace.PositiveX: return new Vector3(1f, -t, -s).normalized;
				case CubemapFace.NegativeX: return new Vector3(-1f, -t, s).normalized;
				case CubemapFace.PositiveY: return new Vector3(s, 1f, t).normalized;
				case CubemapFace.NegativeY: return new Vector3(s, -1f, -t).normalized;
				case CubemapFace.PositiveZ: return new Vector3(s, -t, 1f).normalized;
				default: return new Vector3(-s, -t, -1f).normalized;
			}
		}

		/// <summary>The cloud one way, as light; under the horizon, the dim ground it shines on.</summary>
		private static Color Mirrored(Vector3 to)
		{
			float height = Mathf.Asin(Mathf.Clamp(to.y, -1f, 1f)) * Mathf.Rad2Deg, turn = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
			Color sky = Overcast(Mathf.Repeat(turn / 360f, 1f), (Mathf.Max(0f, height) + 4f) / 94f).linear * 1.35f;
			sky *= Mathf.Lerp(1f, 0.22f, Mathf.InverseLerp(0f, -25f, height));
			sky.a = 1f;
			return sky;
		}

		/// <summary>The burning crater's own light on its rim and on the mountain's shoulders; it ends before the quarry.</summary>
		private static void Glow(Transform root)
		{
			var light = new GameObject("Crater Light").AddComponent<Light>();
			light.transform.SetParent(root, false);
			light.transform.position = new Vector3(BlackQuarryLand.PeakX, BlackQuarryLand.PeakHigh + 16f, BlackQuarryLand.PeakZ);
			light.type = LightType.Point;
			light.color = new Color(1f, 0.42f, 0.14f);
			light.intensity = 3200f;
			light.range = 135f;
			light.shadows = LightShadows.None;
		}

		/// <summary>From here on it is the other shore: its lights are seen, and light nothing anybody walks on.</summary>
		private const float FarShore = 150f;

		/// <summary>A lantern lit in the dark of the cloud: the game lights its lamps only from dusk on.</summary>
		private static void Lantern(Transform root, string name, Vector3 at)
		{
			var light = new GameObject(name).AddComponent<Light>();
			light.transform.SetParent(root, false);
			light.transform.position = at;
			light.type = LightType.Point;
			light.color = new Color(1f, 0.66f, 0.34f);
			light.intensity = 3.4f;
			light.range = 10f;
			light.shadows = LightShadows.None;
		}

		// ── The pictures ──

		private static Material Paint(string name, Func<float, float, int, Color> look, Color tint)
		{
			const int wide = Side * Pixels;
			return Material(name, Picture(name, wide, wide, (s, t) =>
			{
				int x = Mathf.Min(Side - 1, (int)(s * Side)), y = Mathf.Min(Side - 1, (int)(t * Side));
				return look((s * Side - x) * 2f - 1f, (t * Side - y) * 2f - 1f, x + y * Side);
			}, true), tint);
		}

		private static Texture2D Picture(string name, int wide, int high, Func<float, float, Color> look, bool seenThrough)
		{
			string path = $"{Folder}/{name}.png";
			Files.Add(path);
			var picture = new Texture2D(wide, high, TextureFormat.RGBA32, false);
			var pixels = new Color[wide * high];
			for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) pixels[y * wide + x] = look((x + 0.5f) / wide, (y + 0.5f) / high);
			picture.SetPixels(pixels);
			File.WriteAllBytes(path, picture.EncodeToPNG());
			UnityEngine.Object.DestroyImmediate(picture);
			AssetDatabase.ImportAsset(path);
			var importer = (TextureImporter)AssetImporter.GetAtPath(path);
			if (importer.alphaIsTransparency != seenThrough || importer.wrapMode != TextureWrapMode.Clamp)
			{
				importer.alphaIsTransparency = seenThrough;
				importer.wrapMode = TextureWrapMode.Clamp;
				importer.SaveAndReimport();
			}
			return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
		}

		private static Material Material(string name, Texture2D picture, Color tint)
		{
			string path = $"{Folder}/{name}.mat";
			Files.Add(path);
			var material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				var model = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterial);
				if (model == null) throw new FileNotFoundException($"There is no particle material at '{ParticleMaterial}'.");
				material = new Material(model);
				AssetDatabase.CreateAsset(material, path);
			}
			material.SetTexture("_BaseMap", picture);
			material.SetColor("_BaseColor", tint);
			EditorUtility.SetDirty(material);
			AssetDatabase.SaveAssetIfDirty(material);
			return material;
		}

		/// <summary>A heap of billows.</summary>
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

		/// <summary>A round spark, soft at its rim.</summary>
		private static Color Spark(float u, float v, int tile)
		{
			float off = Mathf.Sqrt(u * u + v * v) * (1f + 0.25f * Mathf.PerlinNoise(u * 2f + tile * 9f, v * 2f + 4f));
			return new Color(1f, 1f, 1f, Soft(0.92f, 0.2f, off));
		}

		/// <summary>A torn flake.</summary>
		private static Color Flake(float u, float v, int tile)
		{
			float edge = 0.42f + 0.5f * Mathf.PerlinNoise(u * 1.8f + tile * 17f + 3f, v * 1.8f + tile * 5f + 8f), light = 0.75f + 0.25f * Mathf.PerlinNoise(u * 4f + 30f, v * 4f + tile);
			return new Color(light, light, light, Soft(edge, edge - 0.2f, Mathf.Sqrt(u * u + v * v)));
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
