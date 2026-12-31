using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The land beyond Harrow's End: fields parted by hedges out to the hills, woods and hedgerow trees, and the morning haze
	/// that takes the far end of it into the sky. Seen only; nobody ever gets there.
	/// </summary>
	internal static class HarrowsEndFar
	{
		private const string HazeRoot = "Morning Haze", TreeSource = "Far Trees", TreePrefix = "Tree_";
		internal const string HazePath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Haze.asset";
		internal const string HazeMaterialPath = HarrowsEndBuilder.Folder + "/" + HarrowsEndPlan.SceneName + " Haze.mat";

		/// <summary>What is written beside the scene for it.</summary>
		public static readonly string[] Files = { HazePath, HazeMaterialPath };

		/// <summary>
		/// The atlas radius the scene is cut at, kilometres. The far land reaches a share of it: three kilometres, so that its
		/// one picture is fine enough to show fields; the haze has closed by then.
		/// </summary>
		public const double RadiusKm = 9.2;

		/// <summary>What a piece of the far land is.</summary>
		internal enum Land
		{
			None, Corn, Grass, Fallow, Hedge, Wood
		}

		/// <summary>From the middle of the scene, along the longer side.</summary>
		private static float Out(float x, float z) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));

		/// <summary>What grows at a place beyond the village's own fields, and how far it is from the field's edge.</summary>
		public static Land At(float x, float z, out float edge)
		{
			edge = 0f;
			float across = HarrowsEndLand.AcrossRiver(x, z), out_ = Out(x, z);
			bool over = across > 0f;
			if (Mathf.Abs(across) < (over ? 47f : 60f)) return Land.None;
			if (!over && x > -245f && Mathf.Abs(z) < 165f) return Land.None;
			// The hill the towers stand on is grazed.
			if (new Vector2(x - 199f, z - 12f).magnitude < 46f) return Land.None;
			if (out_ > 285f && Mathf.PerlinNoise(x * 0.0042f + 61.3f, z * 0.0042f + 23.9f) > 0.63f) return Land.Wood;
			const float wide = 71f, deep = 52f;
			float turn = over ? 0.5f : -0.22f, u = (x * Mathf.Cos(turn) - z * Mathf.Sin(turn)) / wide + 100f, v = (x * Mathf.Sin(turn) + z * Mathf.Cos(turn)) / deep + 100f;
			int column = Mathf.FloorToInt(u), row = Mathf.FloorToInt(v);
			edge = Mathf.Min(Mathf.Min(u - column, column + 1 - u) * wide, Mathf.Min(v - row, row + 1 - v) * deep);
			if (edge < (out_ > HarrowsEndLand.SizeMetres * 0.5f ? 3.4f : 1.2f)) return Land.Hedge;
			switch ((column * 5 + row * 3) % 8)
			{
				case 0: case 3: return Land.Grass;
				case 6: return Land.Fallow;
				default: return Land.Corn;
			}
		}

		private static readonly Dictionary<Land, Color> colours = new Dictionary<Land, Color>
		{
			{ Land.Corn, new Color(0.62f, 0.515f, 0.30f) }, { Land.Grass, new Color(0.36f, 0.385f, 0.195f) }, { Land.Fallow, new Color(0.44f, 0.345f, 0.235f) },
			{ Land.Hedge, new Color(0.20f, 0.245f, 0.125f) }, { Land.Wood, new Color(0.18f, 0.22f, 0.115f) },
		};

		/// <summary>Everything beyond the scene's own ground, once that is cut.</summary>
		public static void Raise(Scene scene, List<string> notes)
		{
			Sow(scene, notes);
			Plant(scene, notes);
			Haze(scene);
		}

		// ── The fields ──

		/// <summary>Paints the fields into the far land's pictures: its colours for afar, and its straw next to the scene.</summary>
		private static void Sow(Scene scene, List<string> notes)
		{
			SceneBackdrop far = HarrowsEndBuilder.Of<SceneBackdrop>(scene).FirstOrDefault();
			Terrain terrain = HarrowsEndBuilder.Of<Terrain>(scene).FirstOrDefault();
			if (far == null || terrain == null) throw new InvalidOperationException("The cut has no land beyond the scene.");
			int straw = Array.FindIndex(terrain.terrainData.terrainLayers, layer => layer != null && layer.name == HarrowsEndGround.StrawLayer);
			if (straw < 0) throw new InvalidOperationException($"'{terrain.name}' has no {HarrowsEndGround.StrawLayer}.");
			// A tile keeps only the layers it wears; the far land counts in the whole scene's.
			int[] kept = TerrainTileLayers.Of(terrain);
			if (kept != null && kept.Length > 0) straw = kept[straw];
			int channel = far.ControlLayers == null || far.ControlLayers.Length == 0 ? straw : Array.IndexOf(far.ControlLayers, straw);
			float reach = far.ReachMetres, half = HarrowsEndLand.SizeMetres * 0.5f + reach;
			string stem = $"{HarrowsEndBuilder.TerrainFolder}/{HarrowsEndPlan.SceneName} Backdrop";

			Repaint(stem + ".png", half, (x, z, was) =>
			{
				Land land = At(x, z, out _);
				if (land == Land.None) return was;
				Color now = colours[land] * Mathf.Lerp(0.88f, 1.12f, Mathf.PerlinNoise(x * 0.021f + 5f, z * 0.021f + 80f));
				now.a = was.a;
				return now;
			});
			for (int map = 0; channel >= 0 && File.Exists($"{stem} Control {map}.png"); map++)
			{
				int here = channel - map * 4;
				Repaint($"{stem} Control {map}.png", half, (x, z, was) =>
				{
					float share = At(x, z, out _) == Land.Corn ? 0.85f : 0f;
					if (share <= 0f) return was;
					was *= 1f - share;
					if (here >= 0 && here < 4) was[here] += share;
					return was;
				});
			}
			notes.Add($"Beyond the scene: fields out to {reach:0} m, {half * 2f / SceneBackdropBuilder.AlbedoResolution:0.0} m to a pixel; straw is channel {channel}.");
		}

		private static void Repaint(string path, float half, Func<float, float, Color, Color> paint)
		{
			var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			picture.LoadImage(File.ReadAllBytes(path));
			int wide = picture.width, deep = picture.height;
			Color[] pixels = picture.GetPixels();
			for (int j = 0; j < deep; j++)
			{
				for (int i = 0; i < wide; i++) pixels[j * wide + i] = paint(-half + (i + 0.5f) / wide * half * 2f, -half + (j + 0.5f) / deep * half * 2f, pixels[j * wide + i]);
			}
			picture.SetPixels(pixels);
			File.WriteAllBytes(path, picture.EncodeToPNG());
			UnityEngine.Object.DestroyImmediate(picture);
			AssetDatabase.ImportAsset(path);
		}

		// ── The trees ──

		/// <summary>Woods and hedgerow trees round the scene and over the river, of the kinds that grow in it; the props' own drawer draws them.</summary>
		private static void Plant(Scene scene, List<string> notes)
		{
			ScenePropSet near = HarrowsEndBuilder.Of<SceneProps>(scene).SelectMany(props => props.Sets).FirstOrDefault(set => set != null && set.Source == ScenePropBaker.ScatterSource);
			List<ScenePropSet.Prototype> kinds = near != null ? near.Prototypes.Where(kind => kind.Prefab != null && kind.Prefab.name.StartsWith(TreePrefix, StringComparison.Ordinal)).ToList() : new List<ScenePropSet.Prototype>();
			if (kinds.Count == 0) throw new InvalidOperationException("No tree grows in the scene that the woods beyond it could be made of.");
			var trees = new List<ScenePropSet.Prop>();
			var random = new System.Random(77);
			float Between(float low, float high) => low + (float)random.NextDouble() * (high - low);
			const float each = 13f, furthest = 640f;
			for (float gz = -furthest; gz < furthest; gz += each)
			{
				for (float gx = -furthest; gx < furthest; gx += each)
				{
					float x = gx + Between(0f, each), z = gz + Between(0f, each), chance = Between(0f, 1f), scale = Between(0.8f, 1.2f), yaw = Between(0f, 360f);
					int kind = random.Next(kinds.Count);
					// Inside the scene only over the river, where nobody can walk into one.
					if (Out(x, z) < 268f && HarrowsEndLand.AcrossRiver(x, z) < 47f) continue;
					Land land = At(x, z, out _);
					if (land != Land.Wood && land != Land.Hedge || chance > (land == Land.Wood ? 0.42f : 0.3f)) continue;
					// The ferry's passengers look at the towers.
					if (x < 240f && x > 140f && Mathf.Abs(z - 8f) < 44f) continue;
					trees.Add(new ScenePropSet.Prop { Prototype = kind, Position = new Vector3(x, HarrowsEndVillage.Ground(x, z) - 0.25f, z), Rotation = Quaternion.Euler(0f, yaw, 0f), Scale = Vector3.one * scale });
				}
			}
			ScenePropBaker.WriteSet(scene, TreeSource, kinds, trees);
			notes.Add($"Beyond the scene: {trees.Count} trees of {string.Join(", ", kinds.Select(kind => kind.Prefab.name))}.");
		}

		// ── The haze ──

		/// <summary>
		/// Veils one behind the other, each letting through what that much more of the morning's air does. They wear the sky's
		/// own colour over the horizon, so the land's far end has no line. One mesh, drawn over water and under smoke.
		/// </summary>
		private static void Haze(Scene scene)
		{
			GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == HazeRoot);
			if (old != null) UnityEngine.Object.DestroyImmediate(old);

			const int veils = 11, sides = 72, rows = 4;
			const float nearest = 330f, furthest = 3000f;
			var points = new List<Vector3>();
			var tints = new List<Color>();
			var faces = new List<int>();
			// How much of a thing's own light comes through the air from there.
			float Through(float metres) => Mathf.Exp(-Mathf.Pow(metres / 1450f, 1.5f));
			float before = 1f;
			for (int veil = 0; veil < veils; veil++)
			{
				float away = nearest * Mathf.Pow(furthest / nearest, veil / (veils - 1f)), through = Through(away), thick = veil == veils - 1 ? 0.985f : 1f - through / before;
				before = through;
				float full = 14f + away * 0.014f, top = 46f + away * 0.085f;
				for (int side = 0; side <= sides; side++)
				{
					float turn = side % sides * Mathf.PI * 2f / sides;
					// Never a clean arc over the fields.
					float wander = veil == veils - 1 ? 1f : 1f + 0.07f * Mathf.Sin(turn * 3f + veil * 1.7f) + 0.03f * Mathf.Sin(turn * 7f + veil * 2.9f);
					var on = new Vector3(Mathf.Sin(turn) * away * wander, 0f, Mathf.Cos(turn) * away * wander);
					Color tint = Sky(on.normalized);
					for (int row = 0; row < rows; row++)
					{
						float y = row == 0 ? -70f : row == 1 ? full : row == 2 ? Mathf.Lerp(full, top, 0.45f) : top;
						points.Add(on + Vector3.up * y);
						tint.a = thick * (row < 2 ? 1f : row == 2 ? 0.42f : 0f);
						tints.Add(tint);
						if (side == sides || row == rows - 1) continue;
						int at = points.Count - 1;
						faces.AddRange(new[] { at, at + 1, at + rows, at + 1, at + rows + 1, at + rows });
					}
				}
			}
			// Far veils first: what is nearer lies over them.
			var ordered = new List<int>();
			int per = faces.Count / veils;
			for (int veil = veils - 1; veil >= 0; veil--) ordered.AddRange(faces.GetRange(veil * per, per));

			var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(HazePath);
			bool fresh = mesh == null;
			if (fresh) mesh = new Mesh();
			mesh.Clear();
			mesh.name = Path.GetFileNameWithoutExtension(HazePath);
			mesh.SetVertices(points);
			mesh.SetColors(tints);
			mesh.SetUVs(0, points.ConvertAll(_ => new Vector2(0.5f, 0.5f)));
			mesh.SetNormals(points.ConvertAll(p => -new Vector3(p.x, 0f, p.z).normalized));
			mesh.SetTriangles(ordered, 0);
			mesh.RecalculateBounds();
			if (fresh) AssetDatabase.CreateAsset(mesh, HazePath);
			EditorUtility.SetDirty(mesh);

			var material = AssetDatabase.LoadAssetAtPath<Material>(HazeMaterialPath);
			if (material == null)
			{
				material = new Material(AssetDatabase.LoadAssetAtPath<Material>(HarrowsEndSmoke.ParticleMaterial));
				AssetDatabase.CreateAsset(material, HazeMaterialPath);
			}
			material.SetTexture("_BaseMap", null);
			material.SetColor("_BaseColor", Color.white);
			// Seen from within, whichever way the faces turn.
			material.SetFloat("_Cull", 0f);
			material.renderQueue = 2990;
			EditorUtility.SetDirty(material);

			var root = new GameObject(HazeRoot);
			SceneManager.MoveGameObjectToScene(root, scene);
			root.AddComponent<ClientOnlyObject>();
			root.AddComponent<MeshFilter>().sharedMesh = mesh;
			var drawn = root.AddComponent<MeshRenderer>();
			drawn.sharedMaterial = material;
			drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			drawn.receiveShadows = false;
			drawn.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
			drawn.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
		}

		/// <summary>The dawn sky's light just over the horizon, brighter where the sun comes up; the scene's hour never changes.</summary>
		private static Color Sky(Vector3 towards)
		{
			float sun = Mathf.Clamp01(Vector3.Dot(towards, new Vector3(0.826f, 0f, -0.564f)) * 0.5f + 0.5f);
			Color away = new Color(0.82f, 0.845f, 0.795f).linear, facing = new Color(0.975f, 0.95f, 0.83f).linear;
			// A little over: the picture's tone curve takes that much off.
			return Color.Lerp(away, facing, sun * sun) * 1.3f;
		}
	}
}
