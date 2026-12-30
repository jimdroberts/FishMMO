#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.Dungeons;
using FishMMO.Shared.Modular;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What a dungeon takes of memory: of a player's machine, at the most crowded of the places it is stood in, and of a server's.
	/// Counted from the real things, stood up as the game does it and taken down again.
	/// </summary>
	public sealed class DungeonMemory
	{
		/// <summary>What a dungeon may take of a player's machine, a browser's too, and of a server's, where many stand side by side, in megabytes.</summary>
		public const double MostOfPlayer = 500.0, MostOfServer = 200.0;

		private const double Mega = 1024.0 * 1024.0;
		/// <summary>What the numbers a great area's rock is made from take, in megabytes: measured, the largest there are.</summary>
		private const double RockOfOne = 4.0;

		/// <summary>Of a player's machine, in megabytes: what is seen, what is solid round the player, its light, the kits' textures, the kits' own meshes, the plan and the rock it is made from.</summary>
		public double Seen, Solid, Light, Textures, Pieces, Plan;
		/// <summary>The same of the textures in a browser, which takes smaller ones.</summary>
		public double WebTextures;
		/// <summary>What is seen in a browser, where less is held in full.</summary>
		public double WebSeen;
		/// <summary>Of a server's: its solid faces with what the physics makes of them, its boxes, its navigation, the plan.</summary>
		public double ServerSolid, ServerBoxes, ServerNavigation;
		public int Boxes, Triangles, Parts, Areas;
		/// <summary>How long it took, in seconds.</summary>
		public double Seconds;

		public double Player => Seen + Solid + Light + Textures + Pieces + Plan;
		public double Web => Player - Textures + WebTextures - Seen + WebSeen;
		public double Server => ServerSolid + ServerBoxes + ServerNavigation + Plan;

		/// <summary>Whether it takes no more than it may, of either.</summary>
		public bool Fits => Web <= MostOfPlayer && Player <= MostOfPlayer && Server <= MostOfServer;

		public string Words => $"A player holds about {Web:0} MB in a browser and {Player:0} MB on a PC, the server {Server:0} MB.";

		/// <summary>The same part by part, the largest first, for a list.</summary>
		public IEnumerable<string> Lines()
		{
			var player = new List<(string name, double size)>
			{
				("textures", WebTextures), ("what is seen", WebSeen), ("light", Light), ("what is solid round the player", Solid), ("pieces of the kits", Pieces), ("the plan and its rock", Plan),
			};
			player.Sort((a, b) => b.size.CompareTo(a.size));
			foreach ((string name, double size) in player)
			{
				yield return $"Player, {name}: {size:0.0} MB";
			}
			yield return $"Server: solid faces {ServerSolid:0.0} MB, {Boxes} boxes {ServerBoxes:0.0} MB, ways for creatures {ServerNavigation:0.0} MB";
		}

		public string Details =>
			$"player: seen {WebSeen:0.0} in a browser and {Seen:0.0} on a PC ({Triangles / 1000}k triangles in {Parts} parts), solid {Solid:0.0}, light {Light:0.0}, textures {WebTextures:0.0} in a browser and {Textures:0.0} on a PC, pieces {Pieces:0.0}, plan and rock {Plan:0.0}; "
			+ $"server: solid {ServerSolid:0.0}, {Boxes} boxes {ServerBoxes:0.0}, navigation {ServerNavigation:0.0} MB\n{LightBy}\n{TexturesBy}\n{RoomsBy}\n{SeenBy}\n{Heaviest}";

		/// <summary>Stands one up in the open scene, weighs it and takes it down again. Some seconds for a great one.</summary>
		/// <param name="navigation">Off to leave out the server's navigation, which takes the longest.</param>
		public static DungeonMemory Of(RandomDungeonDesign design, RandomDungeon dungeon, bool navigation = true)
		{
			var clock = System.Diagnostics.Stopwatch.StartNew();
			var made = new DungeonMemory();
			var stage = new GameObject("Dungeon Memory") { hideFlags = HideFlags.DontSave };
			var floor = new RandomDungeonNavigation();
			try
			{
				List<DungeonKit> kits = design.Variants[dungeon.Variant].Kits;
				RandomDungeonHost host = stage.AddComponent<RandomDungeonHost>();
				host.Design = design;
				host.Stand(dungeon, new Vector3(0f, 3000f, 0f));
				DungeonBuilding building = host.Building;
				DungeonLayout layout = building.Layout;
				made.Weigh(building, layout, dungeon);
				made.WeighKits(kits);
				DungeonLamps lamps = building.Lamps;
				if (lamps != null)
				{
					made.Light = lamps.Bytes / Mega;
					made.LightBy = $"{lamps.Field.Weighed()}";
				}
				DungeonPlan plan = dungeon.Plan;
				// Sixteen bytes a cell, and the rock of the areas it was last at work in.
				double cells = (double)plan.SizeX * plan.SizeY * plan.SizeZ;
				made.Areas = AreaSurface.Furnished(plan).Count;
				made.Plan = cells * 16.0 / Mega + Math.Min(made.Areas, 2) * RockOfOne;
				if (navigation && floor.Now(host))
				{
					made.ServerNavigation = floor.Bytes / Mega;
				}
				made.Count(layout);
			}
			finally
			{
				floor.Remove();
				stage.GetComponent<RandomDungeonHost>()?.Clear();
				Object.DestroyImmediate(stage);
				ModularPrefab.Forget();
			}
			made.Seconds = clock.Elapsed.TotalSeconds;
			return made;
		}

		private void Weigh(DungeonBuilding building, DungeonLayout layout, RandomDungeon dungeon)
		{
			plan = dungeon.Plan;
			ModularShape shape = building.Shape;
			Boxes = shape.Blocks.Count + shape.Slopes.Count;
			// An actor's shape and the component over it.
			ServerBoxes = Boxes * 700.0 / Mega;
			var shells = new Dictionary<int, double>();
			for (int i = 0; i < shape.Shells.Count; i++)
			{
				Mesh shell = shape.Shells[i];
				double bytes = Cooked(shell);
				ServerSolid += bytes / Mega;
				string number = shell.name.Substring(shell.name.LastIndexOf(' ') + 1);
				shells[int.Parse(number)] = bytes;
			}
			if (building.Stream == null)
			{
				Solid = ServerSolid + ServerBoxes;
				Seen = Drawn(building, out Triangles) / Mega;
				List();
				WebSeen = Seen;
				Parts = shape.Meshes.Count;
				return;
			}
			building.Stream.Whole = false;
			foreach (Vector3 at in Places(layout, dungeon))
			{
				double boxes = shape.BoxesRound(at) * 700.0 / Mega;
				building.Stream.MostNear = ModularStream.MostNearElsewhere;
				building.Settle(building.transform.TransformPoint(at));
				double seen = Drawn(building, out int triangles) / Mega;
				if (seen > Seen)
				{
					List();
					Seen = seen;
					Triangles = triangles;
				}
				building.Stream.MostNear = ModularStream.MostNearWeb;
				building.Settle(building.transform.TransformPoint(at));
				WebSeen = Math.Max(WebSeen, Drawn(building, out _) / Mega);
				double solid = 0.0;
				int parts = 0;
				foreach (ModularPart part in layout.Parts)
				{
					if (Mathf.Sqrt(part.Box.SqrDistance(at)) < ModularStream.SolidGone && shells.TryGetValue(part.Part, out double bytes))
					{
						// The readable copy and what the physics made of it.
						solid += bytes;
						parts++;
					}
				}
				Solid = Math.Max(Solid, solid / Mega + boxes);
				Parts = Math.Max(Parts, parts);
			}
		}

		/// <summary>Where a player may hold the most: at the arrival, and in the middle of what is walked on in every great area, low, half way and high.</summary>
		private static IEnumerable<Vector3> Places(DungeonLayout layout, RandomDungeon dungeon)
		{
			yield return dungeon.Arrival(0).Position + Vector3.up * 1.6f;
			foreach (AreaSurface area in AreaSurface.Furnished(dungeon.Plan))
			{
				var by = new List<Cell>(area.Space.Floors);
				by.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X != b.X ? a.X.CompareTo(b.X) : a.Z.CompareTo(b.Z));
				foreach (int share in new[] { 1, 2, 3 })
				{
					Cell cell = by[by.Count * share / 4];
					yield return dungeon.Plan.Stand(cell) + Vector3.up * 1.6f;
				}
			}
		}

		/// <summary>Which pieces of the kits weigh the most as seen from very far away: how many there are of each and their triangles.</summary>
		public string Heaviest { get; private set; } = "";

		private void Count(DungeonLayout layout)
		{
			var by = new Dictionary<GameObject, (int Times, long Far, long Near)>();
			foreach (ModularPiece piece in layout.Unpack())
			{
				GameObject prefab = layout.PrefabOf(piece);
				if (prefab == null)
				{
					continue;
				}
				ModularPrefab read = ModularPrefab.Of(prefab);
				by.TryGetValue(prefab, out (int Times, long Far, long Near) sum);
				by[prefab] = (sum.Times + 1, sum.Far + Faces(read.Level(2)), sum.Near + Faces(read.Level(0)));
			}
			var list = new List<KeyValuePair<GameObject, (int Times, long Far, long Near)>>(by);
			list.Sort((a, b) => b.Value.Far.CompareTo(a.Value.Far));
			long far = 0, near = 0;
			int times = 0;
			list.ForEach(one => { far += one.Value.Far; near += one.Value.Near; times += one.Value.Times; });
			Heaviest = $"{times} pieces of {list.Count} kinds, {near / 1000}k triangles near and {far / 1000}k far: "
				+ string.Join("; ", list.GetRange(0, Math.Min(40, list.Count)).ConvertAll(one => $"{one.Key.name} x{one.Value.Times} {one.Value.Far / 1000}k ({ModularPrefab.Of(one.Key).Size.x:0.0} by {ModularPrefab.Of(one.Key).Size.y:0.0} m)"));
		}

		private static long Faces(List<ModularPrefab.Look> looks)
		{
			long corners = 0;
			foreach (ModularPrefab.Look look in looks)
			{
				for (int i = 0; i < look.Mesh.subMeshCount; i++)
				{
					corners += look.Mesh.GetIndexCount(i);
				}
			}
			return corners / 3;
		}

		/// <summary>The rooms that take the most, level by level.</summary>
		public string RoomsBy { get; private set; } = "";
		private readonly Dictionary<string, double> rooms = new Dictionary<string, double>();
		private DungeonPlan plan;

		private readonly Dictionary<string, (double Size, long Faces)> kinds = new Dictionary<string, (double, long)>();

		/// <summary>What is seen, kind by kind, the largest first.</summary>
		public string SeenBy { get; private set; } = "";

		/// <summary>What of the light takes how much.</summary>
		public string LightBy { get; private set; } = "";

		private void List()
		{
			var list = new List<KeyValuePair<string, (double Size, long Faces)>>(kinds);
			list.Sort((a, b) => b.Value.Size.CompareTo(a.Value.Size));
			var most = new List<KeyValuePair<string, double>>(rooms);
			most.Sort((a, b) => b.Value.CompareTo(a.Value));
			RoomsBy = string.Join("; ", most.GetRange(0, Math.Min(12, most.Count)).ConvertAll(one => $"{one.Key} {one.Value / Mega:0.0} MB"));
			SeenBy = string.Join("; ", list.ConvertAll(one => $"{one.Key} {one.Value.Size / Mega:0.0} MB, {one.Value.Faces / 1000}k"));
		}

		/// <summary>A streamed part by its level and the bytes of a point; anything else by what it stands under.</summary>
		private static string KindOf(Transform building, Transform of, Mesh mesh)
		{
			int stride = 0;
			for (int i = 0; i < mesh.vertexBufferCount; i++)
			{
				stride += mesh.GetVertexBufferStride(i);
			}
			Transform top = of;
			for (Transform up = of; up != null && up != building; up = up.parent)
			{
				if (up.name.StartsWith(ModularStream.PartName))
				{
					return $"level {up.name.Substring(up.name.LastIndexOf(' ') + 1)} of {stride} bytes";
				}
				top = up;
			}
			return $"{top.name} of {stride} bytes";
		}

		private double Drawn(DungeonBuilding building, out int triangles)
		{
			double bytes = 0.0;
			long corners = 0;
			var known = new HashSet<Mesh>();
			kinds.Clear();
			rooms.Clear();
			foreach (MeshFilter filter in building.GetComponentsInChildren<MeshFilter>(true))
			{
				Mesh mesh = filter.sharedMesh;
				if (mesh != null && known.Add(mesh) && !EditorUtility.IsPersistent(mesh))
				{
					double size = Bytes(mesh);
					bytes += size;
					long before = corners;
					for (int i = 0; i < mesh.subMeshCount; i++)
					{
						corners += mesh.GetIndexCount(i);
					}
					string kind = KindOf(building.transform, filter.transform, mesh);
					kinds.TryGetValue(kind, out (double Size, long Faces) sum);
					kinds[kind] = (sum.Size + size, sum.Faces + (corners - before) / 3);
					string[] words = mesh.name.Split(' ');
					if (kind.StartsWith("level") && words.Length > 2 && int.TryParse(words[words.Length - 2], out int space) && plan != null && space < plan.Spaces.Count && plan.Spaces[space].IsRoom)
					{
						kind = $"{plan.Spaces[space].Preset} {space} {kind.Substring(0, 7)}";
						rooms.TryGetValue(kind, out double all);
						rooms[kind] = all + size;
					}
				}
			}
			triangles = (int)(corners / 3);
			return bytes;
		}

		/// <summary>What a mesh takes on the graphics card.</summary>
		private static double Bytes(Mesh mesh)
		{
			double bytes = 0.0;
			for (int i = 0; i < mesh.vertexBufferCount; i++)
			{
				bytes += (double)mesh.vertexCount * mesh.GetVertexBufferStride(i);
			}
			long indices = 0;
			for (int i = 0; i < mesh.subMeshCount; i++)
			{
				indices += mesh.GetIndexCount(i);
			}
			return bytes + indices * (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2.0 : 4.0);
		}

		/// <summary>What solid faces take once they are cooked: corners, corners' numbers, a material and a neighbour each, and a tree to find them by.</summary>
		private static double Cooked(Mesh mesh) => mesh.vertexCount * 12.0 + mesh.GetIndexCount(0) / 3.0 * 24.0;

		private readonly List<(double Size, string Words)> pictures = new List<(double, string)>();

		/// <summary>The kits' textures, the largest first.</summary>
		public string TexturesBy
		{
			get
			{
				pictures.Sort((a, b) => b.Size.CompareTo(a.Size));
				return string.Join("; ", pictures.ConvertAll(one => one.Words));
			}
		}

		/// <summary>What the kits themselves take: every texture and mesh they refer to is there as long as one of them is used.</summary>
		private void WeighKits(List<DungeonKit> kits)
		{
			var paths = kits.ConvertAll(AssetDatabase.GetAssetPath).ToArray();
			foreach (string path in AssetDatabase.GetDependencies(paths, true))
			{
				Type kind = AssetDatabase.GetMainAssetTypeAtPath(path);
				if (kind != null && typeof(Texture).IsAssignableFrom(kind))
				{
					var importer = AssetImporter.GetAtPath(path) as TextureImporter;
					var texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
					if (importer == null || texture == null)
					{
						continue;
					}
					// Not as it is imported here: that is for whatever platform the editor is set to.
					importer.GetSourceTextureWidthAndHeight(out int wide, out int high);
					var sheet = new TextureImporterSettings();
					importer.ReadTextureSettings(sheet);
					bool layered = texture is Texture2DArray;
					int layers = layered ? ((Texture2DArray)texture).depth : 1;
					double shown = (double)wide * high / (layered ? Mathf.Max(1, sheet.flipbookRows * sheet.flipbookColumns) : 1);
					int side = layered ? Mathf.Max(wide / Mathf.Max(1, sheet.flipbookColumns), high / Mathf.Max(1, sheet.flipbookRows)) : Mathf.Max(wide, high);
					TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL"), other = importer.GetPlatformTextureSettings("Standalone");
					// A byte a point in every format they are packed in, and a third more for the smaller ones.
					double At(int most) => shown * layers * 4.0 / 3.0 / Mega * Math.Min(1.0, (double)most / side) * Math.Min(1.0, (double)most / side);
					double here = At(other.overridden ? other.maxTextureSize : importer.maxTextureSize), there = At(web.overridden ? web.maxTextureSize : importer.maxTextureSize);
					Textures += here;
					WebTextures += there;
					pictures.Add((here, $"{texture.name} {layers} of {Math.Min(side, other.overridden ? other.maxTextureSize : importer.maxTextureSize)}: {here:0.0}, web {there:0.0}"));
				}
				else if (kind == typeof(GameObject) || kind == typeof(Mesh))
				{
					foreach (Object one in AssetDatabase.LoadAllAssetsAtPath(path))
					{
						if (one is Mesh mesh)
						{
							// It is drawn and read: once on the graphics card, once beside it.
							Pieces += Bytes(mesh) * (mesh.isReadable ? 2.0 : 1.0) / Mega;
						}
					}
				}
			}
		}
	}
}
#endif
