using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// The module's work without a window, for a build machine: make the kits and the houses it comes with, and take pictures
	/// of finished buildings to judge them by.
	/// </summary>
	public static class StructuresBatch
	{
		/// <summary>The houses the module comes with ready baked; every other preset is one click on the page.</summary>
		public static readonly string[] Shipped = { "Village Cottage", "Stone Cottage", "Log Cabin", "Family House" };

		/// <summary>Makes the kits and bakes the houses in <see cref="Shipped"/>. Safe to run again: it refreshes what is there.</summary>
		public static void Build()
		{
			var watch = System.Diagnostics.Stopwatch.StartNew();
			StructureKitSet kits = KitGenerator.Build();
			Debug.Log($"Structures: {StructureFiles.Count():N0} files made in {watch.Elapsed.TotalSeconds:0.0} s.");
			KitGenerator.Register(kits);
			foreach (StructureKit kit in kits.Kits) Debug.Log($"Structures: {kit.name} has {kit.Slots.Count} slots.");
			foreach (string name in Shipped)
			{
				var session = new StructureSession(kits);
				session.Load(BuiltinPresets.Find(name));
				StructureReport report = FindGood(session);
				StructureBaker.Result result = session.Bake(name);
				StructureAssets.Save(session.ToDesign(), $"{StructureAssets.HouseFolder}/{name} Design.asset");
				Debug.Log($"Structures: {name}: {result} {report}");
			}
			AssetDatabase.SaveAssets();
		}

		/// <summary>
		/// Cuts world scenes again with the module's structures on their sites: the arguments are those of
		/// <see cref="WorldDesign.WorldRecutBatch"/>. The kits have to be there (<see cref="Build"/>).
		/// </summary>
		public static void RecutWithStructures()
		{
			StructureStandIns.On = true;
			WorldDesign.WorldRecutBatch.RecutFromCommandLine();
		}

		/// <summary>Moves on to the next seed until the check has nothing to say.</summary>
		private static StructureReport FindGood(StructureSession session)
		{
			for (int i = 0; i < 20 && !session.Check().Good; i++) session.NewSeed();
			return session.Check();
		}

		/// <summary>A batch runs at the lowest quality, which shows the far look sooner than a picture of a building should.</summary>
		private const float PictureBias = 2f;

		/// <summary>
		/// Pictures of what <c>-structureNames</c> lists (presets by name, types by identity, a whole family by its name; split
		/// by commas, every preset when left out) into the folder after <c>-structureShots</c>: three from outside, and for
		/// houses one from inside and one cut open at every floor. <c>-structureStyle</c>, <c>-structureDecay</c> and
		/// <c>-structureSeed</c> change them. They show the baked prefabs, from a folder that is deleted again.
		/// </summary>
		public static void Shots()
		{
			string folder = Argument("-structureShots");
			if (string.IsNullOrEmpty(folder)) throw new ArgumentException("Say where the pictures go: -structureShots <folder>");
			Directory.CreateDirectory(folder);
			const string workshop = "Assets/ZzStructureShots";
			float bias = QualitySettings.lodBias;
			try
			{
				QualitySettings.lodBias = PictureBias;
				foreach (StructurePresetData preset in Asked(Argument("-structureNames")))
				{
					string style = Argument("-structureStyle"), decay = Argument("-structureDecay"), seed = Argument("-structureSeed");
					if (style != null)
					{
						preset.Spec.Style = style;
						preset.OwnColours = false;
					}
					if (decay != null) preset.Spec.Decay = float.Parse(decay, CultureInfo.InvariantCulture);
					if (seed != null) preset.Spec.Seed = int.Parse(seed, CultureInfo.InvariantCulture);
					// Every picture is taken in a new scene, which lets go of the kits the one before used.
					var session = new StructureSession(KitGenerator.Ensure());
					session.Load(preset);
					if (seed == null) FindGood(session);
					StructureBaker.Result baked = session.Bake(preset.Name, workshop);
					Take(session, baked.Prefab, Path.Combine(folder, StructureAssets.FileName(preset.Name)));
					Debug.Log($"Structures: pictures of {preset.Name}: {baked} {session.Check()}");
				}
			}
			finally
			{
				QualitySettings.lodBias = bias;
				AssetDatabase.DeleteAsset(workshop);
			}
		}

		private static IEnumerable<StructurePresetData> Asked(string names)
		{
			if (string.IsNullOrEmpty(names))
			{
				foreach (StructurePresetData preset in BuiltinPresets.All()) yield return preset;
				yield break;
			}
			if (names == "all") names = string.Join(",", Array.ConvertAll(StructureFamilies.All, family => family.Name));
			foreach (string name in names.Split(','))
			{
				StructurePresetData preset = BuiltinPresets.Find(name);
				if (preset != null) yield return preset;
				foreach (StructureType type in StructureTypes.All)
				{
					if (type.Id != name && type.Family != name) continue;
					yield return new StructurePresetData { Name = type.Name, Description = type.Description, OwnColours = false, Spec = new StructureSpec { Type = type.Id, Lot = type.Lot } };
				}
			}
		}

		private static string Argument(string name)
		{
			string[] all = Environment.GetCommandLineArgs();
			int at = Array.IndexOf(all, name);
			return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
		}

		/// <summary>
		/// One small picture of every type, a sheet for each family, into the folder after <c>-structureShots</c>, and
		/// structures.txt with what each costs: bytes saved, pieces, kits, vertices, renderers, and the time to stand it up.
		/// Takes the same choices as <see cref="Shots"/>; without names it takes every family. Saves nothing in the project.
		/// </summary>
		public static void Sheets()
		{
			string folder = Argument("-structureShots");
			if (string.IsNullOrEmpty(folder)) throw new ArgumentException("Say where the pictures go: -structureShots <folder>");
			Directory.CreateDirectory(folder);
			// The studio is a new scene, and a new scene lets go of every asset nothing in it holds: the kits come after it.
			Camera camera = Studio(out GameObject lawn);
			StructureKitSet kits = KitGenerator.Ensure();
			var models = new KitModels(kits);
			string names = Argument("-structureNames"), style = Argument("-structureStyle"), decay = Argument("-structureDecay"), seed = Argument("-structureSeed");
			var asked = new List<string>(string.IsNullOrEmpty(names) || names == "all" ? Array.ConvertAll(StructureFamilies.All, family => family.Name) : names.Split(','));
			const int width = 480, height = 360, columns = 5;
			using var list = new StreamWriter(Path.Combine(folder, "structures.txt"));
			list.WriteLine("family\tplace on the sheet\ttype\tbytes\tpieces\tkits\tmoving\tlights\tvertices near\tmeshes\tms to stand\tfaults");
			float bias = QualitySettings.lodBias;
			try
			{
				QualitySettings.lodBias = PictureBias;
				foreach (StructureFamily family in StructureFamilies.All)
				{
					var tiles = new List<Color32[]>();
					foreach (StructureType type in StructureTypes.All)
					{
						if (type.Family != family.Name || !asked.Contains(family.Name) && !asked.Contains(type.Id)) continue;
						var spec = new StructureSpec { Type = type.Id, Lot = type.Lot, Style = style ?? "", Seed = seed != null ? int.Parse(seed, CultureInfo.InvariantCulture) : 3 };
						if (decay != null) spec.Decay = float.Parse(decay, CultureInfo.InvariantCulture);
						StructureBuilding building = null;
						StructureLayout layout = null;
						try
						{
							StructureBuilt built = StructureGenerator.Make(spec, kits, models.Model);
							Bounds size = StructureLayout.Measure(built, models.Model);
							layout = StructureLayout.Of(built, kits, new Vector3(size.center.x, 0f, size.center.z), models.Model);
							var watch = System.Diagnostics.Stopwatch.StartNew();
							building = StructureBuilding.Stand(layout, null);
							building.Raise(true);
							watch.Stop();
							lawn.SetActive(!built.Afloat && built.Lowered.Count == 0);
							int vertices = 0, meshes = 0;
							foreach (LODGroup group in building.GetComponentsInChildren<LODGroup>())
							{
								foreach (Renderer renderer in group.GetLODs()[0].renderers)
								{
									var filter = renderer != null ? renderer.GetComponent<MeshFilter>() : null;
									if (filter == null || filter.sharedMesh == null) continue;
									vertices += filter.sharedMesh.vertexCount;
									meshes++;
								}
							}
							StructureReport report = StructureCheck.Run(built, models.Model);
							list.WriteLine($"{family.Name}\t{tiles.Count + 1}\t{type.Id}\t{layout.PackedSize}\t{built.Pieces.Count}\t{layout.Kits.Count}\t{built.Moving.Count}\t{layout.Lights.Count}\t{vertices}\t{meshes}\t{watch.ElapsedMilliseconds}\t{string.Join(" ", report.Problems)}");
							list.Flush();
							if (vertices == 0) Debug.LogError($"Structures: nothing of {type.Id} is drawn.");
							Quaternion turn = Quaternion.Euler(12f, 210f, 0f);
							camera.transform.SetPositionAndRotation(new Vector3(0f, size.center.y, 0f) - turn * Vector3.forward * (size.extents.magnitude * 2.7f + 0.6f), turn);
							Texture2D picture = Picture(camera, width, height);
							tiles.Add(picture.GetPixels32());
							Object.DestroyImmediate(picture);
						}
						catch (Exception problem)
						{
							// One that fails must not cost the pictures of the hundreds after it.
							Debug.LogException(problem);
							list.WriteLine($"{family.Name}\t{tiles.Count + 1}\t{type.Id}\tfailed: {problem.Message}");
							tiles.Add(new Color32[width * height]);
						}
						finally
						{
							if (building != null) Object.DestroyImmediate(building.gameObject);
							if (layout != null) Object.DestroyImmediate(layout);
						}
					}
					if (tiles.Count == 0) continue;
					int rows = (tiles.Count + columns - 1) / columns, across = Math.Min(columns, tiles.Count);
					var sheet = new Texture2D(across * width, rows * height, TextureFormat.RGB24, false);
					var blank = new Color32[width * height];
					for (int i = 0; i < across * rows; i++) sheet.SetPixels32(i % columns * width, (rows - 1 - i / columns) * height, width, height, i < tiles.Count ? tiles[i] : blank);
					File.WriteAllBytes(Path.Combine(folder, family.Name + ".png"), sheet.EncodeToPNG());
					Object.DestroyImmediate(sheet);
					Debug.Log($"Structures: {family.Name}: {tiles.Count} pictures.");
				}
			}
			finally
			{
				QualitySettings.lodBias = bias;
			}
		}

		private static void Take(StructureSession session, GameObject prefab, string file)
		{
			Camera camera = Studio(out GameObject lawn);
			GameObject house = Object.Instantiate(prefab);
			// A batch raises nothing by itself.
			house.GetComponent<StructureBuilding>().Raise(true);
			lawn.SetActive(!session.Built.Afloat && session.Built.Lowered.Count == 0);
			Bounds size = session.Size;
			float back = size.extents.magnitude * 2.4f + 2f;
			var look = new Vector3(0f, size.center.y, 0f);
			Outside(28f, 8f, "front");
			Outside(-55f, 22f, "left");
			Outside(200f, 15f, "back");
			void Outside(float yaw, float height, string view)
			{
				Quaternion turn = Quaternion.Euler(height, yaw + 180f, 0f);
				camera.transform.SetPositionAndRotation(look - turn * Vector3.forward * back, turn);
				Save(camera, $"{file} {view}.png");
			}

			if (session.Plan == null)
			{
				Object.DestroyImmediate(house);
				return;
			}
			// Inside, at a player's eye: from a corner of the largest room across it.
			RoomPlan room = null;
			foreach (RoomPlan each in session.Plan.Rooms)
			{
				if (each.Storey == session.Plan.Ground && (room == null || each.Cells.Count > room.Cells.Count)) room = each;
			}
			if (room != null)
			{
				PlanCell from = room.Cells[0], to = room.Cells[0];
				int far = -1;
				foreach (PlanCell a in room.Cells)
				{
					foreach (PlanCell b in room.Cells)
					{
						int d = (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);
						if (d <= far || !session.Plan.IsFloor(room.Storey, a)) continue;
						far = d;
						from = a;
						to = b;
					}
				}
				Vector3 shift = new Vector3(size.center.x, 0f, size.center.z);
				Vector3 eye = session.Plan.CellCentre(from) - shift + new Vector3(0f, session.Plan.FloorHeight(room.Storey) + 1.65f, 0f);
				Vector3 end = session.Plan.CellCentre(to) - shift + new Vector3(0f, session.Plan.FloorHeight(room.Storey) + 1f, 0f);
				if ((end - eye).sqrMagnitude < 0.5f) end = eye + Vector3.forward;
				var lamp = new GameObject("Lamp").AddComponent<Light>();
				lamp.type = LightType.Point;
				lamp.range = 14f;
				lamp.intensity = 6f;
				lamp.color = new Color(1f, 0.82f, 0.6f);
				lamp.transform.position = Vector3.Lerp(eye, end, 0.4f) + new Vector3(0f, 0.9f, 0f);
				camera.fieldOfView = 72f;
				Vector3 along = (end - eye).normalized;
				eye = Clear(session, eye - new Vector3(along.x, 0f, along.z) * 0.45f + shift) - shift;
				camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(end - eye));
				Save(camera, $"{file} inside.png");
				Object.DestroyImmediate(lamp.gameObject);
				camera.fieldOfView = 42f;
			}
			Object.DestroyImmediate(house);

			// Cut open: the pieces themselves, floor by floor.
			for (int storey = 0; storey < session.Plan.Storeys.Count; storey++)
			{
				var parent = new GameObject("Cut");
				foreach (StructurePiece piece in session.Pieces)
				{
					GameObject one = session.Models.Kits.Prefab(piece);
					if (one == null || !StructureSession.Shown(piece, storey)) continue;
					GameObject made = Object.Instantiate(one, parent.transform);
					made.transform.localPosition = piece.Position;
					made.transform.localRotation = Quaternion.Euler(0f, piece.Yaw, 0f);
					made.transform.localScale = piece.Scale;
					foreach (Renderer renderer in made.GetComponentsInChildren<Renderer>())
					{
						Material[] own = renderer.sharedMaterials;
						for (int i = 0; i < own.Length; i++) own[i] = session.Worn(own[i]);
						renderer.sharedMaterials = own;
					}
				}
				float floor = session.Plan.FloorHeight(storey), high = Mathf.Max(session.Plan.Width, session.Plan.Depth * 1.2f) * 2.1f + 4f;
				Vector3 at = session.Plan.Middle + new Vector3(0f, floor, 0f);
				camera.transform.position = at + new Vector3(1f, high, high * 0.5f);
				camera.transform.LookAt(at);
				Save(camera, $"{file} floor {storey + 1}.png");
				Object.DestroyImmediate(parent);
			}
		}

		/// <summary>Moves an eye off whatever is nearer than half a metre: a camera in a window frame sees the frame.</summary>
		private static Vector3 Clear(StructureSession session, Vector3 eye)
		{
			const float room = 0.5f;
			for (int turn = 0; turn < 48; turn++)
			{
				Vector3 along = Quaternion.Euler(0f, turn * 30f, 0f) * Vector3.forward;
				if (session.Pick(new Ray(eye, along), 99, out Vector3 met) < 0) continue;
				float near = Vector3.Distance(eye, met);
				if (near < room) eye -= along * (room - near);
			}
			return eye;
		}

		/// <summary>An empty scene with a sun, a lawn and a camera.</summary>
		private static Camera Studio(out GameObject lawn)
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			RenderSettings.ambientMode = AmbientMode.Trilight;
			RenderSettings.ambientSkyColor = new Color(0.52f, 0.60f, 0.70f);
			RenderSettings.ambientEquatorColor = new Color(0.44f, 0.46f, 0.46f);
			RenderSettings.ambientGroundColor = new Color(0.24f, 0.24f, 0.20f);
			var sun = new GameObject("Sun").AddComponent<Light>();
			sun.type = LightType.Directional;
			sun.intensity = 1.6f;
			sun.color = new Color(1f, 0.95f, 0.85f);
			sun.shadows = LightShadows.Soft;
			sun.transform.rotation = Quaternion.Euler(46f, 145f, 0f);
			lawn = GameObject.CreatePrimitive(PrimitiveType.Plane);
			lawn.transform.localScale = Vector3.one * 12f;
			var grass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			grass.SetColor("_BaseColor", new Color(0.30f, 0.40f, 0.18f));
			grass.SetFloat("_Smoothness", 0f);
			lawn.GetComponent<Renderer>().sharedMaterial = grass;
			var camera = new GameObject("Camera").AddComponent<Camera>();
			camera.clearFlags = CameraClearFlags.SolidColor;
			camera.backgroundColor = new Color(0.56f, 0.69f, 0.82f);
			camera.fieldOfView = 42f;
			camera.nearClipPlane = 0.1f;
			camera.farClipPlane = 1000f;
			return camera;
		}

		private static void Save(Camera camera, string path)
		{
			Texture2D picture = Picture(camera, 1280, 900);
			File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
		}

		private static Texture2D Picture(Camera camera, int width, int height)
		{
			var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
			camera.targetTexture = target;
			camera.Render();
			RenderTexture before = RenderTexture.active;
			RenderTexture.active = target;
			var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
			picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
			picture.Apply();
			RenderTexture.active = before;
			camera.targetTexture = null;
			Object.DestroyImmediate(target);
			return picture;
		}
	}
}
