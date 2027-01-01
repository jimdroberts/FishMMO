using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// The maps of places that are drawn while the game runs (<see cref="RuntimeMap"/>): a dungeon, floor by floor. While the
	/// character is inside one, the picture and the fog the panels show are its floor's; every picture is freed as they leave.
	/// </summary>
	public static partial class ClientMapSystem
	{
		/// <summary>How long a frame may draw at a picture.</summary>
		private const double PaintMilliseconds = 1.5;

		/// <summary>Pictures kept, so that a stair walked up and down is not drawn again and again.</summary>
		private const int KeptPictures = 4;

		private sealed class FloorPicture
		{
			public int Floor;
			public Texture2D Image;
			/// <summary>Something was found since it was drawn.</summary>
			public bool Stale;
			public int Used;
		}

		/// <summary>The map of the place the character is in, or null where the scene's own map holds.</summary>
		public static RuntimeMap Floors { get; private set; }

		/// <summary>The floor the character is on, or -1.</summary>
		public static int StandingFloor { get; private set; } = -1;

		/// <summary>The floor the world map shows: the character's, unless <see cref="ViewFloor"/> chose another.</summary>
		public static int ViewedFloor => chosenFloor ?? StandingFloor;

		private static int? chosenFloor;
		private static FogOfWarMap[] floorFog;
		private static readonly List<FloorPicture> pictures = new List<FloorPicture>();
		private static readonly List<Vector2Int> seen = new List<Vector2Int>();
		private static IEnumerator painting;
		private static int paintingFloor;
		private static Color32[] canvas;
		private static int pictureUse;

		/// <summary>Whether a place with a map of its own begins or ends where the character stands now.</summary>
		private static bool FloorsChanged()
		{
			Transform transform = Character.Transform;
			return transform != null && !ReferenceEquals(RuntimeMaps.At(transform.position), Floors);
		}

		/// <summary>Takes up the map of the place the character is in; false where there is none.</summary>
		private static bool LoadFloors()
		{
			Transform transform = Character != null ? Character.Transform : null;
			RuntimeMap map = transform != null ? RuntimeMaps.At(transform.position) : null;
			if (map == null)
			{
				return false;
			}
			Floors = map;
			// The scene's own picture and places are those of the ground above, or of nothing.
			Definition = null;
			SceneDetails = null;
			MapRect = map.Area;
			floorFog = new FogOfWarMap[map.Floors];
			if (map.Lasting)
			{
				LoadNotes();
			}
			TickFloors(true);
			return true;
		}

		/// <summary>Follows the character from floor to floor, explores round them, and draws what is wanted a little at a time.</summary>
		private static void TickFloors(bool explore)
		{
			Transform transform = Character.Transform;
			if (transform == null)
			{
				return;
			}
			StandingFloor = Floors.FloorAt(transform.position, StandingFloor);
			if (explore)
			{
				seen.Clear();
				if (Floors.See(transform.position, StandingFloor, seen))
				{
					foreach (FloorPicture picture in pictures)
					{
						picture.Stale = true;
					}
					painting = null;
				}
				FogOfWarMap fog = FogOf(StandingFloor);
				foreach (Vector2Int square in seen)
				{
					fog.RevealChunk(square.x, square.y);
				}
			}
			Draw();
			FloorPicture ready = PictureOf(StandingFloor);
			if (ready != null)
			{
				// Picture and fog change together, once the picture is there: until then the last floor stays on show.
				MapImage = ready.Image;
				Fog = FogOf(StandingFloor);
			}
			else if (Fog == null)
			{
				Fog = FogOf(StandingFloor);
			}
		}

		/// <summary>The fog of a floor: everywhere is dark, and only where there is something to explore counts.</summary>
		private static FogOfWarMap FogOf(int floor)
		{
			if (floorFog[floor] == null)
			{
				var counted = new bool[Floors.Across * Floors.Along];
				for (int i = 0; i < counted.Length; i++)
				{
					counted[i] = Floors.Used(floor, i % Floors.Across, i / Floors.Across);
				}
				floorFog[floor] = new FogOfWarMap(Floors.Area, Floors.Across, Floors.Along, counted);
			}
			return floorFog[floor];
		}

		private static FloorPicture PictureOf(int floor)
		{
			FloorPicture picture = pictures.Find(p => p.Floor == floor);
			if (picture != null)
			{
				picture.Used = ++pictureUse;
			}
			return picture;
		}

		private static bool Wanted(int floor)
		{
			FloorPicture picture = pictures.Find(p => p.Floor == floor);
			return picture == null || picture.Stale;
		}

		private static void Draw()
		{
			if (painting != null && paintingFloor != StandingFloor && paintingFloor != ViewedFloor)
			{
				// Fallen past it, or looked away.
				painting = null;
			}
			if (painting == null)
			{
				int next = Wanted(StandingFloor) ? StandingFloor : Wanted(ViewedFloor) ? ViewedFloor : -1;
				if (next < 0)
				{
					// Nothing more to draw: the canvas is as large as a picture.
					canvas = null;
					return;
				}
				canvas ??= new Color32[Floors.Picture.x * Floors.Picture.y];
				paintingFloor = next;
				painting = Floors.Paint(next, canvas);
			}
			long until = Stopwatch.GetTimestamp() + (long)(PaintMilliseconds * Stopwatch.Frequency / 1000.0);
			while (painting.MoveNext())
			{
				if (Stopwatch.GetTimestamp() >= until)
				{
					return;
				}
			}
			painting = null;
			Keep(paintingFloor);
		}

		/// <summary>Makes the finished canvas a floor's picture, and lets the one longest unused go when there are too many.</summary>
		private static void Keep(int floor)
		{
			FloorPicture picture = pictures.Find(p => p.Floor == floor);
			if (picture == null)
			{
				if (pictures.Count >= KeptPictures)
				{
					FloorPicture oldest = null;
					foreach (FloorPicture kept in pictures)
					{
						if (kept.Floor != StandingFloor && kept.Floor != ViewedFloor && kept.Image != MapImage && (oldest == null || kept.Used < oldest.Used))
						{
							oldest = kept;
						}
					}
					if (oldest != null)
					{
						Discard(oldest.Image);
						pictures.Remove(oldest);
					}
				}
				picture = new FloorPicture { Floor = floor };
				pictures.Add(picture);
			}
			Texture2D before = picture.Image;
			var image = new Texture2D(Floors.Picture.x, Floors.Picture.y, TextureFormat.RGBA32, false)
			{
				name = "Floor map",
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave,
			};
			image.SetPixels32(canvas);
			// The graphics card has it now; nobody reads it back.
			image.Apply(false, true);
			picture.Image = image;
			picture.Stale = false;
			picture.Used = ++pictureUse;
			if (before != null)
			{
				if (MapImage == before)
				{
					MapImage = image;
				}
				Discard(before);
			}
		}

		private static void Discard(Texture2D image)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(image);
			}
			else
			{
				Object.DestroyImmediate(image);
			}
		}

		/// <summary>Frees everything that was drawn for the place that is left.</summary>
		private static void ReleaseFloors()
		{
			foreach (FloorPicture picture in pictures)
			{
				Discard(picture.Image);
			}
			pictures.Clear();
			if (floorFog != null)
			{
				foreach (FogOfWarMap fog in floorFog)
				{
					fog?.ReleaseTexture();
				}
			}
			floorFog = null;
			painting = null;
			canvas = null;
			Floors = null;
			StandingFloor = -1;
			chosenFloor = null;
		}

		/// <summary>Explores every floor there is.</summary>
		private static void ExploreFloors()
		{
			for (int floor = 0; floor < Floors.Floors; floor++)
			{
				FogOf(floor).RevealAll();
			}
		}

		/// <summary>Shows a floor on the world map; null for the character's own, wherever that is.</summary>
		public static void ViewFloor(int? floor)
		{
			chosenFloor = Floors != null && floor.HasValue && floor.Value != StandingFloor ? Mathf.Clamp(floor.Value, 0, Floors.Floors - 1) : (int?)null;
		}

		/// <summary>The next floor over (1) or under (-1) the one on the world map where the character has been, or -1.</summary>
		public static int NextFloor(int way)
		{
			if (Floors == null)
			{
				return -1;
			}
			for (int floor = ViewedFloor + way; floor >= 0 && floor < Floors.Floors; floor += way)
			{
				if (floor == StandingFloor || floorFog[floor] != null && floorFog[floor].ExploredChunkCount > 0)
				{
					return floor;
				}
			}
			return -1;
		}

		/// <summary>Points the world map's view at the floor it shows.</summary>
		private static void ShowFloor(SceneView view)
		{
			if (Floors != null && chosenFloor.HasValue)
			{
				view.Fog = FogOf(chosenFloor.Value);
				view.MapImage = PictureOf(chosenFloor.Value)?.Image;
			}
		}

		/// <summary>
		/// Takes the markers of other floors out of a list: what is ten storeys down is not beside the character. The party stays,
		/// wherever they are.
		/// </summary>
		public static void KeepFloor(List<MapMarkerSnapshot> markers, int floor)
		{
			if (Floors == null || floor < 0)
			{
				return;
			}
			for (int i = markers.Count - 1; i >= 0; i--)
			{
				MapMarkerSnapshot marker = markers[i];
				if (marker.Type != MapMarkerType.PartyMember && Floors.FloorAt(marker.Position, floor) != floor)
				{
					markers.RemoveAt(i);
				}
			}
		}

		/// <summary>What the place at a point is called: the room, where it has a name, or else the scene.</summary>
		public static string PlaceNameAt(Vector3 world) => Floors?.PlaceAt(world) ?? SceneDisplayName;
	}
}
