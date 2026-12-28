#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Modular;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Structures.Tools;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Builds the entrance of a dungeon out in the world: a face from the structure kit's entrances that wears what the
	/// dungeon's first room is made of, and behind its opening the first stretch of that dungeon in the kit's own pieces,
	/// ending in the dark. It answers the world's cut (<see cref="DungeonEntranceArt"/>) and the Dungeons page.
	/// </summary>
	/// <remarks>
	/// Out there the surfaces are drawn with the world's own shader, so rain, snow and moss lie on them as on everything
	/// round them, and with the world's own textures, which a scene has loaded anyway.
	/// </remarks>
	public static class DungeonEntranceBuilder
	{
		private const string FaceName = "Face", ThroatName = "Way In", DarkName = "Dark";

		/// <summary>Everything that decides what an entrance looks like.</summary>
		internal sealed class Order
		{
			public string Biome, StartKit;
			public EntranceFace Face;
			public EntranceGround Ground;
			public ulong Seed;
			public float Scale = 1f;
			/// <summary>It ends in the dark right behind its arch.</summary>
			public bool Shallow;

			public EntranceFrame Frame => Face.Frame(Scale, Ground);

			public override string ToString() => FormattableString.Invariant($"{StartKit}|{Face.Type}|{Ground}|{Seed}|{Scale:0.###}|{Shallow}");
		}

		// ── The world's cut ──────────────────────────────────────────

		[InitializeOnLoadMethod]
		private static void AnswerCuts()
		{
			DungeonEntranceArt.RoomFor = RoomFor;
			DungeonEntranceArt.Stand = Stand;
			DungeonEntranceArt.IsCurrent = (ask, folder) =>
			{
				AssetImporter importer = AssetImporter.GetAtPath(PathOf(ask, folder));
				Order order = importer != null ? Settle(ask, null) : null;
				// One that cannot be made now stays as it is.
				return importer != null && (order == null || importer.userData == order.ToString());
			};
		}

		private static string PathOf(DungeonEntranceAsk ask, string folder) => $"{folder}/Dungeon Entrance {WorldEditorAssets.Sanitize(ask.SiteId)}.asset";

		private static DungeonEntranceRoom? RoomFor(DungeonEntranceAsk ask)
		{
			Order order = Settle(ask, null);
			return order == null ? (DungeonEntranceRoom?)null : RoomOf(order);
		}

		/// <summary>The room an entrance takes in its ground.</summary>
		internal static DungeonEntranceRoom RoomOf(Order order)
		{
			EntranceFrame frame = order.Frame;
			return new DungeonEntranceRoom
			{
				Half = frame.Half, Front = frame.Front, Rear = frame.Rear, Bed = frame.Bed, Into = frame.Into, Scale = order.Scale,
				WayHalf = EntranceFaces.WayHalf * order.Scale,
				WayLong = (order.Shallow ? 1f : EntranceFaces.WayLong) * order.Scale,
				PitHalf = frame.PitHalf, PitLong = frame.PitTo, PitDeep = frame.Sunk ? -frame.Floor : 0f,
			};
		}

		private static StructureDoorway? Stand(DungeonEntranceAsk ask, Transform parent, Vector3 threshold, float facing, string folder, List<string> notes)
		{
			Order order = Settle(ask, notes);
			if (order == null)
			{
				return null;
			}
			parent.SetPositionAndRotation(threshold, Quaternion.Euler(0f, facing, 0f));
			string path = PathOf(ask, folder);
			if (!Build(order, parent, path, notes))
			{
				return null;
			}
			AssetImporter importer = AssetImporter.GetAtPath(path);
			if (importer != null && importer.userData != order.ToString())
			{
				// What it was made from, to know later whether it still is right.
				importer.userData = order.ToString();
				importer.SaveAndReimport();
			}
			EntranceFrame frame = order.Frame;
			return DungeonEntranceArt.DoorwayOf(RoomOf(order), frame.Floor, 2f * frame.OpenHalf, frame.Spring + frame.Rise);
		}

		/// <summary>Whether the structure kits are here with their pieces, which are made on each machine and not kept with the kits.</summary>
		private static bool KitsStand => StructureAssets.DefaultKit() != null && KitGenerator.Missing().Count == 0;

		/// <summary>Which entrance a site gets: that of the dungeon made for it, or what the site turns into. Null leaves the site its old door.</summary>
		internal static Order Settle(DungeonEntranceAsk ask, List<string> notes)
		{
			if (!KitsStand)
			{
				notes?.Add("The structure kits were never made on this machine, so dungeon entrances keep the old doors. Make them on the Structures page.");
				return null;
			}
			DungeonDesign design = DungeonPlaces.Designs().Find(d => d.HostScene == ask.SceneName && (d.HostSite ?? string.Empty) == (ask.SiteId ?? string.Empty));
			Order order = design != null ? Of(design) : null;
			if (order == null)
			{
				// Not the short form: that one asks here what stands on the ground.
				DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(ask.Biome, ask.SceneName, ask.SiteId, null);
				if (choice == null)
				{
					return null;
				}
				if (choice.Note.Length > 0)
				{
					notes?.Add(choice.Note);
				}
				order = new Order { Biome = choice.Biome, StartKit = choice.StartKit, Seed = choice.Seed, Scale = choice.Scale };
			}
			return Fit(order, ask, design, notes) ? order : null;
		}

		/// <summary>Gives an order the face that stands on the ground asked about; false when none does.</summary>
		private static bool Fit(Order order, DungeonEntranceAsk ask, DungeonDesign design, List<string> notes)
		{
			EntranceGround ground = ask.Ground == DungeonEntranceGround.Hill ? EntranceGround.Hill : ask.Ground == DungeonEntranceGround.Cliff ? EntranceGround.Cliff : EntranceGround.None;
			order.Shallow = ask.Shallow;
			bool Fits(EntranceFace face)
			{
				EntranceFrame frame = face.Frame(order.Scale, ground);
				return face.Stands(ground) && (ask.Pits || !frame.Sunk) && (ask.MostHalf <= 0f || frame.Half <= ask.MostHalf) && (ask.MostHigh <= 0f || face.High * order.Scale <= ask.MostHigh);
			}
			EntranceFace chosen = design != null && !string.IsNullOrEmpty(design.EntranceFace) ? EntranceFaces.Find(design.EntranceFace) : null;
			// A crypt among graves keeps looking like one whatever is under it, and so do a barrow and a dwarves' hall.
			EntranceFace kind = EntranceFaces.Find(ask.Kind == POIType.Crypt ? "entrance.crypt" : ask.Kind == POIType.Barrow ? "entrance.barrow" : ask.Kind == POIType.DwarvenGate ? "entrance.dwarven" : string.Empty);
			if (chosen != null && !Fits(chosen))
			{
				notes?.Add($"The entrance chosen for {design.SceneName}, {chosen.Name}, does not fit the ground there; another was taken.");
				chosen = null;
			}
			if (chosen == null && kind != null && Fits(kind))
			{
				chosen = kind;
			}
			order.Face = chosen ?? EntranceFaces.Find(DungeonEntrancePick.FaceFor(order.StartKit, order.Seed, ground, Fits) ?? string.Empty);
			if (order.Face == null)
			{
				notes?.Add($"No dungeon entrance {order.Scale:0.##} times the usual size fits the ground there, so the old door was taken.");
				return false;
			}
			// In a cavern the rock it is let into is there already.
			order.Ground = ask.Shallow && order.Face.Stands(EntranceGround.None) ? EntranceGround.None : ground;
			return true;
		}

		/// <summary>The face a site of a cut scene has, or gets when it is cut again; null when nothing is known of its ground.</summary>
		internal static string FaceAt(string sceneName, string siteId, DungeonEntrancePick.Choice choice)
		{
			WorldAtlasScene entry = string.IsNullOrEmpty(sceneName) || string.IsNullOrEmpty(siteId) ? null : WorldAtlasScene.Find(sceneName);
			DungeonEntranceAsk ask = entry == null ? null : DungeonEntranceFeature.AskOf(AtlasPointsOfInterest.Load(entry.Body, sceneName), siteId);
			if (ask == null)
			{
				return null;
			}
			var order = new Order { Biome = choice.Biome, StartKit = choice.StartKit, Seed = choice.Seed, Scale = choice.Scale };
			return Fit(order, ask, null, null) ? order.Face.Type : null;
		}

		/// <summary>A design's entrance as far as the design settles it; null when its dungeon cannot be made out.</summary>
		private static Order Of(DungeonDesign design)
		{
			string start = DungeonEntrancePick.StartKit(DungeonPlaces.Plan(design));
			if (start.Length == 0)
			{
				return null;
			}
			KitRecipe recipe = DungeonEntrancePick.RecipeOf(start);
			ulong seed = design.EntranceSeed != 0UL ? design.EntranceSeed : string.IsNullOrEmpty(design.HostScene) ? unchecked((ulong)design.Seed) : DungeonEntrancePick.SeedOf(design.HostScene, design.HostSite);
			return new Order { Biome = recipe != null && recipe.Lands.Count > 0 ? recipe.Lands[0] : start, StartKit = start, Seed = seed, Scale = DungeonScale.Of(design.Settings) };
		}

		// ── For the page ─────────────────────────────────────────────

		/// <summary>
		/// The entrance of a design to be looked at: nothing of it is saved. Its opening stands at the origin with the outside
		/// towards +z, as large as it is in the world. Null when it cannot be built.
		/// </summary>
		public static GameObject Stand(DungeonDesign design)
		{
			if (design == null || !KitsStand)
			{
				return null;
			}
			Order order = Of(design);
			return order != null && Choose(order, design, EntranceGround.Hill, EntranceGround.None, EntranceGround.Cliff) ? Show(order) : null;
		}

		/// <summary>Gives an order its design's face, against the first of some grounds that the face can stand on.</summary>
		private static bool Choose(Order order, DungeonDesign design, params EntranceGround[] grounds)
		{
			EntranceFace face = string.IsNullOrEmpty(design.EntranceFace) ? null : EntranceFaces.Find(design.EntranceFace);
			order.Face = face ?? EntranceFaces.Find(DungeonEntrancePick.FaceFor(order.StartKit, order.Seed) ?? string.Empty);
			if (order.Face == null)
			{
				return false;
			}
			order.Ground = Array.Find(grounds, order.Face.Stands);
			return true;
		}

		/// <summary>
		/// The face of a design's entrance and nothing behind its opening: for the dungeon's own scene, where its first room is
		/// behind it. Only to be looked at, with nothing solid. The parent's origin is the middle of the threshold, the outside
		/// towards +z. False when it cannot be built.
		/// </summary>
		/// <param name="path">Where it is saved.</param>
		internal static bool StandFace(DungeonDesign design, Transform parent, string path, List<string> notes)
		{
			if (design == null || !KitsStand)
			{
				notes?.Add("The structure kits were never made on this machine, so the entrance is not seen from inside. Make them on the Structures page.");
				return false;
			}
			Order order = Of(design);
			if (order == null || !Choose(order, design, EntranceGround.Cliff, EntranceGround.Hill, EntranceGround.None))
			{
				notes?.Add($"No entrance could be made out for {design.SceneName}, so none is seen from inside.");
				return false;
			}
			DungeonKit kit = DungeonKitBuilder.Ensure(order.StartKit, notes);
			if (kit == null)
			{
				notes?.Add($"The kit {order.StartKit} is not made yet, so the entrance is not seen from inside.");
				return false;
			}
			var made = new List<UnityEngine.Object>();
			var clothes = new DungeonEntranceClothes(kit, DungeonEntrancePick.RecipeOf(order.StartKit), order.Scale, notes, made);
			StandFace(Save(FaceOf(order, clothes), made, path), parent, true);
			return true;
		}

		private static void StandFace(StructureLayout face, Transform parent, bool hollow)
		{
			var home = new GameObject(FaceName);
			// It must know what it is before it wakes.
			home.SetActive(false);
			home.transform.SetParent(parent, false);
			StructureBuilding building = home.AddComponent<StructureBuilding>();
			building.Design = face;
			building.SolidLayer = DungeonAssembler.SolidLayer;
			building.Hollow = hollow;
			home.SetActive(true);
			building.Raise(true);
		}

		/// <summary>An entrance into a kit, unsaved, standing as <see cref="Stand(DungeonDesign)"/> does: for pictures and tests. Null when it cannot be built.</summary>
		/// <param name="startKit">The kit's address or its recipe's id.</param>
		public static GameObject Show(string biome, string startKit, string face, EntranceGround ground, ulong seed = 1UL, float scale = 1f)
		{
			EntranceFace found = EntranceFaces.Find(face);
			return found == null || !KitsStand ? null : Show(new Order { Biome = biome, StartKit = DungeonEntrancePick.RecipeOf(startKit)?.Address ?? startKit, Face = found, Ground = ground, Seed = seed, Scale = scale });
		}

		/// <remarks>What it is made of goes when the returned object is destroyed.</remarks>
		private static GameObject Show(Order order)
		{
			// The editor looks once a frame; a loop that shows many has none in between.
			DungeonEntranceLoans.Sweep();
			var root = new GameObject("Entrance");
			var parts = new List<UnityEngine.Object>();
			bool stands = false;
			try
			{
				EntranceFrame frame = order.Frame;
				var threshold = new GameObject(DungeonEntranceArt.RootName);
				threshold.transform.SetParent(root.transform, false);
				threshold.transform.localPosition = new Vector3(0f, -frame.Floor, frame.Into);
				stands = Build(order, threshold.transform, null, null, parts);
			}
			finally
			{
				if (!stands)
				{
					UnityEngine.Object.DestroyImmediate(root);
					DungeonEntranceLoans.Destroy(parts);
				}
			}
			if (!stands)
			{
				return null;
			}
			DungeonEntranceLoans.Lend(root, parts);
			foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
			{
				part.gameObject.hideFlags = HideFlags.DontSave;
			}
			return root;
		}

		// ── Building it ──────────────────────────────────────────────

		/// <summary>Stands an entrance under a parent whose origin is the middle of the threshold, the outside towards +z. With no path nothing is saved.</summary>
		/// <param name="loose">Takes everything made for one that is not saved, for the caller to destroy with it; also when this fails halfway.</param>
		internal static bool Build(Order order, Transform parent, string path, List<string> notes, List<UnityEngine.Object> loose = null)
		{
			DungeonKit kit = DungeonKitBuilder.Ensure(order.StartKit, notes);
			if (kit == null)
			{
				notes?.Add($"The kit {order.StartKit} is not made yet, so its entrance keeps the old door.");
				return false;
			}
			// Each thing goes on the list as it is made.
			List<UnityEngine.Object> made = loose ?? new List<UnityEngine.Object>();
			var clothes = new DungeonEntranceClothes(kit, DungeonEntrancePick.RecipeOf(order.StartKit), order.Scale, notes, made);
			EntranceFrame frame = order.Frame;
			DungeonLayout throat = null;
			if (!order.Shallow)
			{
				DungeonKit outside = clothes.Outside();
				throat = DungeonCorridor.Layout(outside, 1, order.Seed, order.Scale);
				throat.name = ThroatName;
				made.Add(throat);
			}
			Material dark = clothes.Dark();
			StructureLayout face = FaceOf(order, clothes);
			if (path != null)
			{
				face = Save(face, made, path);
			}
			else
			{
				made.Add(face);
				foreach (UnityEngine.Object part in made)
				{
					part.hideFlags = HideFlags.DontSave;
				}
			}
			StandFace(face, parent, false);
			var opening = new Vector3(0f, frame.Floor, -frame.Into);
			if (throat != null)
			{
				var home = new GameObject(ThroatName);
				home.SetActive(false);
				home.transform.SetParent(parent, false);
				home.transform.localPosition = opening;
				home.transform.localScale = Vector3.one * order.Scale;
				ModularBuilding building = home.AddComponent<ModularBuilding>();
				building.Design = throat;
				building.SolidLayer = DungeonAssembler.SolidLayer;
				home.SetActive(true);
				building.Raise(true);
			}
			// Nobody sees where it ends: from outside the way goes on into the dark.
			GameObject end = GameObject.CreatePrimitive(PrimitiveType.Quad);
			end.name = DarkName;
			UnityEngine.Object.DestroyImmediate(end.GetComponent<Collider>());
			end.layer = DungeonAssembler.SolidLayer;
			end.transform.SetParent(parent, false);
			end.transform.localPosition = opening + new Vector3(0f, 0.5f * EntranceFaces.WayHigh * order.Scale, order.Shallow ? -0.05f : -0.86f * EntranceFaces.WayLong * order.Scale);
			// A quad is seen from its back.
			end.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			end.transform.localScale = new Vector3(2f * EntranceFaces.WayHalf, EntranceFaces.WayHigh, 1f) * order.Scale;
			MeshRenderer renderer = end.GetComponent<MeshRenderer>();
			renderer.sharedMaterial = dark;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			BoxCollider stop = end.AddComponent<BoxCollider>();
			stop.size = new Vector3(1f, 1f, 0.1f);
			return true;
		}

		private static StructureLayout FaceOf(Order order, DungeonEntranceClothes clothes)
		{
			var spec = new StructureSpec { Type = order.Face.Type, Seed = (int)(order.Seed & 0x3FFFFFFF) };
			spec.With("Size", order.Scale);
			// Its choices are the grounds it stands on, in their own order.
			int at = 0;
			foreach (EntranceGround ground in new[] { EntranceGround.Hill, EntranceGround.Cliff, EntranceGround.None })
			{
				if (ground == order.Ground)
				{
					break;
				}
				if (order.Face.Stands(ground))
				{
					at++;
				}
			}
			spec.With("Ground", at);
			spec.With("Fires", DungeonEntranceClothes.Burns(order.Biome) ? 1f : 0f);
			StructureKitSet kits = StructureAssets.DefaultSet();
			StructureBuilt built = StructureGenerator.Make(spec, clothes.Style(order.Biome), kits);
			StructureLayout layout = StructureLayout.Of(built, kits);
			layout.name = FaceName;
			return layout;
		}

		/// <summary>Keeps an entrance in one file: its face, what is behind it and what both wear. A file already there keeps its identity.</summary>
		private static StructureLayout Save(StructureLayout face, List<UnityEngine.Object> with, string path)
		{
			var old = AssetDatabase.LoadAssetAtPath<StructureLayout>(path);
			if (old != null)
			{
				foreach (UnityEngine.Object part in AssetDatabase.LoadAllAssetsAtPath(path))
				{
					if (part != null && part != old)
					{
						UnityEngine.Object.DestroyImmediate(part, true);
					}
				}
				string name = old.name;
				EditorUtility.CopySerialized(face, old);
				old.name = name;
				old.Changed();
				UnityEngine.Object.DestroyImmediate(face);
				face = old;
			}
			else
			{
				WorldEditorAssets.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
				face.name = System.IO.Path.GetFileNameWithoutExtension(path);
				AssetDatabase.CreateAsset(face, path);
			}
			foreach (UnityEngine.Object part in with)
			{
				AssetDatabase.AddObjectToAsset(part, path);
			}
			EditorUtility.SetDirty(face);
			AssetDatabase.SaveAssetIfDirty(face);
			return face;
		}
	}
}
#endif
