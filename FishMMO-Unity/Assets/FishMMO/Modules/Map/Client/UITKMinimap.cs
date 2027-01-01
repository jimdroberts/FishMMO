using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Logging;
using Nucleus.Managers.Messages;

namespace FishMMO.Client
{
	/// <summary>
	/// The heads-up minimap: the scene's baked map centred on the player, with markers, fog of war,
	/// a location readout and a way into the world map.
	/// </summary>
	/// <remarks>
	/// <para><b>What this panel owns and what it borrows.</b> It owns its zoom and its rotation
	/// mode; everything else — the baked map image, the explored map, the notes, the marker
	/// rules — lives in <see cref="ClientMapSystem"/> and is shared
	/// with the world map. The panel is also the map subsystem's heartbeat: it drives
	/// <see cref="ClientMapSystem.Tick"/> from its own update whether or not it is visible,
	/// because exploration happens when the character walks, not when the player looks at a
	/// map.</para>
	///
	/// <para><b>Why the baked image and not a camera.</b> The minimap used to photograph the world
	/// with its own overhead camera thirty times a second: a second render of the world for a
	/// 192-point square, measured at 3.6 ms a frame in the web client. The world map's baked image
	/// (<see cref="ClientMapSystem.MapImage"/>) is the same top-down picture, already loaded, so the
	/// minimap now draws a window of it, turned with the view, and costs two quads. The price is
	/// detail: the image is baked at a few metres a pixel for a large scene, so the closest zoom is
	/// set from the image (<see cref="ImageRangeFloor"/>) rather than from the definition alone.</para>
	/// </remarks>
	public class UITKMinimap : UITKCharacterControl
	{
		/// <summary>Draw order tier for this panel. See <see cref="UITKPanelLayer"/>.</summary>
		protected override UITKPanelLayer Layer => UITKPanelLayer.Hud;

		/// <summary>Name of the element the map view is mounted into.</summary>
		private const string MINIMAP_VIEW_NAME = "minimap-view";

		/// <summary>Name of the label showing the current region.</summary>
		private const string LOCATION_LABEL_NAME = "minimap-location";

		/// <summary>Name of the label showing the player's coordinates.</summary>
		private const string COORDINATE_LABEL_NAME = "minimap-coordinates";

		/// <summary>Name of the button that opens the world map.</summary>
		private const string MAP_BUTTON_NAME = "minimap-map-button";

		/// <summary>Name of the zoom-in button.</summary>
		private const string ZOOM_IN_BUTTON_NAME = "minimap-zoom-in";

		/// <summary>Name of the zoom-out button.</summary>
		private const string ZOOM_OUT_BUTTON_NAME = "minimap-zoom-out";

		/// <summary>Name of the north indicator.</summary>
		private const string COMPASS_NAME = "minimap-compass";

		/// <summary>Name of the world map panel this one opens.</summary>
		private const string WORLD_MAP_PANEL = "UIMap";

		/// <summary>How often the marker list is rebuilt, in seconds.</summary>
		/// <remarks>
		/// Ten times a second, independently of the camera's frame rate. Markers are UI elements
		/// whose positions are recomputed from scratch each time, and a creature crossing a
		/// two-hundred-pixel map at running speed moves about two pixels in a tenth of a second —
		/// so a faster refresh costs real work to move things by less than they are wide.
		/// </remarks>
		private const double MarkerRefreshInterval = 0.1;

		/// <summary>How much one notch of the scroll wheel changes the zoom, as a multiplier.</summary>
		private const float ZoomStep = 1.2f;

		/// <summary>
		/// The scene details cache, used to find the current scene's map definition.
		/// </summary>
		/// <remarks>
		/// Assigned in the inspector, and handed to <see cref="ClientMapSystem"/> rather than kept.
		/// The world map needs the same asset and is opened from here, so routing it through the
		/// shared system means only one panel has to carry the reference.
		/// </remarks>
		[Tooltip("World scene details cache. Supplies each scene's map definition and boundaries.")]
		public WorldSceneDetailsCache WorldSceneDetails;

		/// <summary>The map view mounted into the panel.</summary>
		private UITKMapView mapView;

		/// <summary>Label showing the current region name.</summary>
		private Label locationLabel;

		/// <summary>Label showing the player's coordinates.</summary>
		private Label coordinateLabel;

		/// <summary>The north indicator: an "N" on the map's rim in the planet's north (<see cref="PlaceCompass"/>).</summary>
		private VisualElement compass;

		/// <summary>Snapshot buffer, reused so a refresh allocates nothing.</summary>
		private readonly List<MapMarkerSnapshot> markerBuffer = new List<MapMarkerSnapshot>();

		/// <summary>Time, on the unscaled clock, of the next marker rebuild.</summary>
		private double nextMarkerRefreshTime;

		/// <summary>The current zoom, as the view's half-extent in world metres.</summary>
		private float zoom = 25.0f;

		/// <summary>
		/// The most the baked image may be magnified on the minimap: one image pixel over this many
		/// screen points.
		/// </summary>
		/// <remarks>
		/// Two, because bilinear filtering still reads as a map at twice its size; past that a
		/// large scene's image turns into a smear of a few dozen pixels across the whole panel.
		/// </remarks>
		public const float MaximumImageMagnification = 2.0f;

		/// <summary>The minimap's size in points, used before its layout has been resolved.</summary>
		private const float DefaultViewPoints = 192.0f;

		/// <summary>The image the view was last pointed at.</summary>
		private Texture2D shownImage;

		/// <summary>The world rectangle the view was last told the image covers.</summary>
		private Rect shownRect;

		/// <summary>The view last drawn, so a still character costs no repaint.</summary>
		private MapViewTransform shownView;

		/// <summary>Whether <see cref="shownView"/> holds a drawn view.</summary>
		private bool hasShownView;

		/// <summary>
		/// Builds the view, mounts it, and wires the panel's controls.
		/// </summary>
		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}

			ClientMapSystem.DetailsCache = WorldSceneDetails;
			if (WorldSceneDetails == null)
			{
				Log.Warning("UITKMinimap", $"No WorldSceneDetailsCache is assigned to '{Name}'. The minimap will still render, but there is nothing to look a scene's map bounds up in, so fog of war and the world map are unavailable. Assign the cache on the GameObject.");
			}

			VisualElement host = root.Q<VisualElement>(MINIMAP_VIEW_NAME);
			if (host == null)
			{
				Log.Error("UITKMinimap", $"The minimap UXML has no element named '{MINIMAP_VIEW_NAME}'; there is nowhere to mount the map.");
				return;
			}

			mapView = new UITKMapView()
			{
				name = "minimap-surface",
				/* Position, not Ignore. The minimap accepts a scroll to zoom and a click to ping,
				 * and an element that ignores picking receives neither. The wrapper above it in
				 * the UXML stays Ignore so the rest of the screen is unaffected. */
				pickingMode = PickingMode.Position,
			};
			mapView.style.flexGrow = 1.0f;
			mapView.MapTextureIsViewAligned = false;
			mapView.OnMapScrolled += MapView_OnScrolled;
			host.Clear();
			host.Add(mapView);

			locationLabel = root.Q<Label>(LOCATION_LABEL_NAME);
			coordinateLabel = root.Q<Label>(COORDINATE_LABEL_NAME);
			compass = root.Q<VisualElement>(COMPASS_NAME);

			Button mapButton = root.Q<Button>(MAP_BUTTON_NAME);
			if (mapButton != null)
			{
				mapButton.clicked += () => UIManager.ToggleVisibility(WORLD_MAP_PANEL);
			}

			Button zoomIn = root.Q<Button>(ZOOM_IN_BUTTON_NAME);
			if (zoomIn != null)
			{
				zoomIn.clicked += () => ApplyZoom(zoom / ZoomStep);
			}

			Button zoomOut = root.Q<Button>(ZOOM_OUT_BUTTON_NAME);
			if (zoomOut != null)
			{
				zoomOut.clicked += () => ApplyZoom(zoom * ZoomStep);
			}

			zoom = ClientSettings.GetFloat(ClientSettings.MinimapZoomKey, 25.0f, 5.0f, 2000.0f);

			/* Removed before adding. OnStarting runs again whenever the panel's visual tree is
			 * replaced (UITKControl.ReinitializeIfTreeReplaced), and these are static events, so
			 * every rebuild used to add another copy of each handler: the scene-change handler
			 * then flushed and reloaded the map once per copy. */
			ClientMapSystem.OnSceneMapChanged -= MapSystem_OnSceneChanged;
			ClientMapSystem.OnSceneMapChanged += MapSystem_OnSceneChanged;
			ClientMapSystem.OnNotesChanged -= MapSystem_OnNotesChanged;
			ClientMapSystem.OnNotesChanged += MapSystem_OnNotesChanged;
			ExploreMapAction.OnExploreMap -= MapSystem_OnExploreMap;
			ExploreMapAction.OnExploreMap += MapSystem_OnExploreMap;
		}

		/// <summary>
		/// Drops subscriptions and shuts the map subsystem down.
		/// </summary>
		public override void OnDestroying()
		{
			ClientMapSystem.OnSceneMapChanged -= MapSystem_OnSceneChanged;
			ClientMapSystem.OnNotesChanged -= MapSystem_OnNotesChanged;
			ExploreMapAction.OnExploreMap -= MapSystem_OnExploreMap;

			/* The panel outlives nothing here — the map subsystem is static and this is the panel
			 * that drives it, so tearing it down with the panel is what stops a camera and a
			 * quarter-megabyte fog grid surviving a scene change with nothing to update them. */
			ClientMapSystem.Shutdown();
			ClientMapSystem.RequestFog = null;

			base.OnDestroying();
		}

		/// <summary>
		/// Listens for the server's map messages: the whole-map reveal (<c>/gm reveal map</c>) and the account's fog and scene
		/// list (exploration is kept by the server), and lets the map system ask for another scene's fog.
		/// </summary>
		public override void OnClientSet()
		{
			base.OnClientSet();
			Client.NetworkManager.MessageManager.RegisterMessageHandler<MapRevealBroadcast>(OnMapRevealBroadcast);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<FogOfWarSceneBroadcast>(OnFogSceneBroadcast);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<FogOfWarScenesBroadcast>(OnFogScenesBroadcast);
			ClientMapSystem.RequestFog = RequestFog;
		}

		/// <summary>Stops listening.</summary>
		public override void OnClientUnset()
		{
			base.OnClientUnset();
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<MapRevealBroadcast>(OnMapRevealBroadcast);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<FogOfWarSceneBroadcast>(OnFogSceneBroadcast);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<FogOfWarScenesBroadcast>(OnFogScenesBroadcast);
			if (ClientMapSystem.RequestFog == RequestFog)
			{
				ClientMapSystem.RequestFog = null;
			}
		}

		private void OnFogSceneBroadcast(in MessageContext context, FogOfWarSceneBroadcast msg)
		{
			ClientMapSystem.ApplyServerFog(msg.SceneName, msg.Data);
		}

		private void OnFogScenesBroadcast(in MessageContext context, FogOfWarScenesBroadcast msg)
		{
			ClientMapSystem.ApplyServerScenes(msg.SceneNames, msg.ExploredCounts);
		}

		private void RequestFog(string sceneName)
		{
			if (Client.NetworkManager != null && Client.NetworkManager.TransportManager.IsClientStarted && !string.IsNullOrEmpty(sceneName))
			{
				Client.Broadcast(new FogOfWarRequestBroadcast { SceneName = sceneName }, Nucleus.Transports.Channel.Reliable);
			}
		}

		/// <summary>
		/// Explores the whole of the scene the reveal names, when the map is showing it. One that arrives after a scene
		/// change is dropped rather than exploring the scene the character went on to.
		/// </summary>
		private void OnMapRevealBroadcast(in MessageContext context, MapRevealBroadcast msg)
		{
			if (string.IsNullOrEmpty(msg.SceneName) || msg.SceneName != ClientMapSystem.SceneName)
			{
				return;
			}
			ClientMapSystem.ExploreEverything();
		}

		/// <summary>
		/// Grants map exploration that was not walked for — a map item, a discovery, a reward.
		/// </summary>
		/// <param name="worldCenter">Where the exploration is centred, in world space.</param>
		/// <param name="radius">How far it reaches, in metres. Infinite means the whole scene.</param>
		/// <remarks>
		/// Applied here rather than in the action itself because <c>ExploreMapAction</c> lives in
		/// the shared assembly, which cannot see the client's map subsystem. This panel already
		/// owns that subsystem's lifetime, so it is where the event lands.
		/// </remarks>
		private void MapSystem_OnExploreMap(Vector3 worldCenter, float radius)
		{
			if (float.IsPositiveInfinity(radius))
			{
				ClientMapSystem.ExploreEverything();
				return;
			}

			ClientMapSystem.ExploreAround(worldCenter, radius);
		}

		/// <summary>
		/// Points the map subsystem at the new character.
		/// </summary>
		public override void OnPostSetCharacter()
		{
			base.OnPostSetCharacter();

			ClientMapSystem.DetailsCache = WorldSceneDetails;
			ClientMapSystem.SetCharacter(Character);
			RefreshChrome();
		}

		/// <summary>
		/// Writes anything outstanding and clears the map.
		/// </summary>
		public override void OnPostUnsetCharacter()
		{
			base.OnPostUnsetCharacter();
			ClientMapSystem.SetCharacter(null);
			mapView?.ReleaseMarkers();
		}

		/// <summary>
		/// Flushes the explored map before the client returns to the login screen.
		/// </summary>
		public override void OnQuitToLogin()
		{
			ClientMapSystem.Shutdown();
			base.OnQuitToLogin();
		}

		/// <summary>
		/// Advances the map subsystem, whether or not the panel is on screen.
		/// </summary>
		/// <remarks>
		/// <see cref="UITKControl"/> drives this from its own <c>Update</c> for every control, so
		/// there is no second <c>Update</c> here to shadow the base one — a mistake this codebase
		/// has made before and documents at length on <c>UITKControl.Update</c>.
		/// </remarks>
		protected override void OnTick()
		{
			ClientMapSystem.Tick();
		}

		/// <summary>
		/// Follows the character over the baked map, and refreshes the markers.
		/// </summary>
		/// <remarks>
		/// <c>LateUpdate</c> so the view is centred on the position the character actually finished
		/// the frame at, after movement and the camera rig have run. Following in <c>Update</c>
		/// lags by a frame, which shows up as the map sliding a little behind the player.
		/// </remarks>
		private void LateUpdate()
		{
			if (!Visible || mapView == null || Character == null || Character.Transform == null)
			{
				return;
			}

			bool imageChanged = ApplySceneImage();

			Vector3 center = Character.Transform.position;
			float rotation = ClientSettings.MinimapRotates && Character.MeshRoot != null
				? Character.MeshRoot.eulerAngles.y
				: 0.0f;

			MapViewTransform view = new MapViewTransform(center, ClampZoom(zoom), rotation);
			mapView.View = view;

			/* The image and fog are one quad each, sampled through the view, so they are rebuilt
			 * only when the view moves; a character standing still costs no repaint at all. */
			if (imageChanged || !hasShownView || view.Center != shownView.Center
				|| view.Range != shownView.Range || view.RotationDegrees != shownView.RotationDegrees)
			{
				shownView = view;
				hasShownView = true;
				mapView.RefreshSurface();
			}

			mapView.Fog = ClientMapSystem.Fog;
			mapView.SceneName = ClientMapSystem.SceneName;
			UpdateGuide(center);

			double now = Time.unscaledTimeAsDouble;
			if (now >= nextMarkerRefreshTime)
			{
				nextMarkerRefreshTime = now + MarkerRefreshInterval;
				RefreshMarkers();
				RefreshChrome();
			}
			else
			{
				/* The markers themselves are only collected ten times a second, but the view moves
				 * with the player every frame — so their screen positions have to be recomputed
				 * every frame or the icons sit still while the terrain slides underneath them. */
				mapView.RelayoutMarkers();
			}

			if (compass != null)
			{
				PlaceCompass(view.WorldToViewAngle(TrueNorth.BearingAt(Character.Transform.gameObject.scene, center)));
			}
		}

		/// <summary>The whole metres the guide's readout was last written for; -1 when it shows nothing.</summary>
		private int guideMetres = -1;

		/// <summary>Whether the guide's readout was last written for a target lost from the map.</summary>
		private bool guideLastKnown;

		/// <summary>The guide's readout, kept so it is rebuilt only when the whole metres change.</summary>
		private string guideText;

		/// <summary>
		/// Points the overlay at the guide's target (<see cref="MapGuide"/>), with the distance to it across
		/// the ground; a target lost from the map is shown at the last place it was seen, marked "~".
		/// </summary>
		/// <param name="center">Where the character stands.</param>
		private void UpdateGuide(Vector3 center)
		{
			if (!MapGuide.TryGetTarget(Character, ClientMapSystem.Fog, out Vector3 target))
			{
				mapView.GuideTarget = null;
				mapView.GuideText = null;
				guideMetres = -1;
				return;
			}

			Vector3 offset = target - center;
			offset.y = 0.0f;
			int metres = Mathf.RoundToInt(offset.magnitude);
			bool lastKnown = MapGuide.IsLastKnown;
			if (metres != guideMetres || lastKnown != guideLastKnown || guideText == null)
			{
				guideMetres = metres;
				guideLastKnown = lastKnown;
				guideText = (lastKnown ? "~" : string.Empty) + metres.ToString() + " m";
			}

			mapView.GuideTarget = target;
			mapView.GuideText = guideText;
		}

		/// <summary>How far in from the map's edge the compass letter sits, in points.</summary>
		private const float CompassInset = 9.0f;

		/// <summary>
		/// Puts the "N" on the map's rim in the planet's north (<see cref="TrueNorth"/>), as the view draws it.
		/// </summary>
		/// <remarks>
		/// On the rim rather than spun in a corner: a letter turned in place says nothing about which way north is. Projected
		/// onto the inset square along the line from the centre, as edge markers are (UITKMapView.ClampToFrame), so it follows
		/// the frame and stays clear of the corners' rounding. Upright, so it reads at any angle.
		/// </remarks>
		/// <param name="northDegrees">North's direction in the view, degrees clockwise from its top.</param>
		private void PlaceCompass(float northDegrees)
		{
			VisualElement frame = compass.parent;
			float width = frame != null ? frame.layout.width : float.NaN;
			float height = frame != null ? frame.layout.height : float.NaN;
			if (float.IsNaN(width) || float.IsNaN(height) || width <= 2.0f * CompassInset || height <= 2.0f * CompassInset)
			{
				return;
			}
			float radians = northDegrees * Mathf.Deg2Rad;
			Vector2 direction = new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
			float reachX = (width * 0.5f - CompassInset) / Mathf.Max(1e-4f, Mathf.Abs(direction.x));
			float reachY = (height * 0.5f - CompassInset) / Mathf.Max(1e-4f, Mathf.Abs(direction.y));
			float reach = Mathf.Min(reachX, reachY);
			compass.style.left = width * 0.5f + direction.x * reach;
			compass.style.top = height * 0.5f + direction.y * reach;
		}

		/// <summary>
		/// Points the view at the current scene's baked map, once it has loaded and whenever the
		/// scene changes.
		/// </summary>
		/// <returns>True when the view was pointed at a different image or rectangle.</returns>
		/// <remarks>
		/// Checked every frame because the image loads asynchronously: it can arrive frames after
		/// the scene changed, and until it does the panel shows the map's background colour.
		/// </remarks>
		private bool ApplySceneImage()
		{
			Texture2D image = ClientMapSystem.MapImage;
			Rect rect = ClientMapSystem.MapRect;
			if (image == shownImage && rect == shownRect)
			{
				return false;
			}

			shownImage = image;
			shownRect = rect;

			WorldMapDefinition definition = ClientMapSystem.Definition;
			mapView.MapTexture = image;
			mapView.MapTextureRect = rect;
			mapView.MapTextureNorthDegrees = definition != null ? definition.NorthOffsetDegrees : 0.0f;
			mapView.MapTint = definition != null ? definition.MapTint : Color.white;
			mapView.MapBackground = definition != null ? definition.MapBackground : new Color(0.02f, 0.04f, 0.06f, 1.0f);
			return true;
		}

		/// <summary>
		/// Rebuilds the marker list from the registry and the character's notes.
		/// </summary>
		private void RefreshMarkers()
		{
			ClientMapSystem.Filter.Collect(markerBuffer, Character, false, ClientMapSystem.Fog);
			MapContent.AppendNotes(markerBuffer, ClientMapSystem.Notes, false);
			MapContent.AppendPointsOfInterest(markerBuffer, ClientMapSystem.SceneDetails, ClientMapSystem.Definition, ClientMapSystem.Fog, false,
				sceneName: ClientMapSystem.SceneName);
			IWaypointController waypointController = null;
			Character?.TryGet(out waypointController);
			MapContent.AppendWaypoints(markerBuffer, ClientMapSystem.SceneDetails, ClientMapSystem.SceneName, waypointController, false);
			ClientMapSystem.KeepFloor(markerBuffer, ClientMapSystem.StandingFloor);
			mapView.SetMarkers(markerBuffer);
		}

		/// <summary>
		/// Updates the region name and coordinate readouts.
		/// </summary>
		private void RefreshChrome()
		{
			if (Character == null || Character.Transform == null)
			{
				return;
			}

			Vector3 position = Character.Transform.position;

			if (locationLabel != null)
			{
				locationLabel.text = MapContent.ResolveLocationName(
					ClientMapSystem.Definition,
					ClientMapSystem.Fog,
					ClientMapSystem.PlaceNameAt(position),
					position);
			}

			if (coordinateLabel != null)
			{
				bool show = ClientSettings.MapShowCoordinates && Cartography.ShowsCoordinates;
				coordinateLabel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
				if (show)
				{
					coordinateLabel.text = $"{Mathf.RoundToInt(position.x)}, {Mathf.RoundToInt(position.z)}";
				}
			}
		}

		/// <summary>
		/// Zooms the minimap in response to the scroll wheel.
		/// </summary>
		/// <param name="delta">The wheel movement. Positive scrolls down, which zooms out.</param>
		private void MapView_OnScrolled(float delta)
		{
			ApplyZoom(delta > 0.0f ? zoom * ZoomStep : zoom / ZoomStep);
		}

		/// <summary>
		/// Applies and persists a new zoom.
		/// </summary>
		/// <param name="value">The requested half-extent in world metres.</param>
		private void ApplyZoom(float value)
		{
			float clamped = ClampZoom(value);
			if (Mathf.Approximately(clamped, zoom))
			{
				return;
			}

			zoom = clamped;
			ClientSettings.Set(ClientSettings.MinimapZoomKey, zoom);
		}

		/// <summary>
		/// Holds the zoom inside the range the current scene allows.
		/// </summary>
		/// <param name="value">The requested half-extent in world metres.</param>
		/// <returns>The clamped value.</returns>
		/// <remarks>
		/// The bounds come from the scene's map definition, so a cramped interior can forbid the
		/// wide view that suits an open zone, raised where the baked image is too coarse for the
		/// definition's closest zoom (<see cref="ClampRange"/>).
		/// </remarks>
		private float ClampZoom(float value)
		{
			float points = DefaultViewPoints;
			if (mapView != null)
			{
				float measured = Mathf.Max(mapView.contentRect.width, mapView.contentRect.height);
				if (!float.IsNaN(measured) && measured > 0.0f)
				{
					points = measured;
				}
			}

			return ClampRange(value, ClientMapSystem.Definition, ClientMapSystem.MapRect, ClientMapSystem.MapImage, points);
		}

		/// <summary>
		/// Clamps a minimap range to the definition's bounds, raised to what the baked image can show.
		/// </summary>
		/// <param name="value">The requested half-extent in world metres.</param>
		/// <param name="definition">The scene's map definition, or null for the defaults.</param>
		/// <param name="mapRect">The world rectangle the image covers.</param>
		/// <param name="image">The baked image, or null while none is loaded.</param>
		/// <param name="viewPoints">The minimap's size in points.</param>
		/// <returns>The clamped half-extent.</returns>
		/// <remarks>
		/// When the image forces the closest zoom out, the farthest zoom moves out by the same
		/// ratio, so the player keeps the same zoom range the definition meant to give.
		/// </remarks>
		public static float ClampRange(float value, WorldMapDefinition definition, Rect mapRect, Texture image, float viewPoints)
		{
			float minimum = definition != null ? definition.MinimapMinimumRange : 12.0f;
			float maximum = definition != null ? definition.MinimapMaximumRange : 60.0f;
			float floor = ImageRangeFloor(mapRect, image, viewPoints);
			if (floor > minimum && minimum > 0.0f)
			{
				maximum = Mathf.Max(maximum, maximum * (floor / minimum));
				minimum = floor;
			}
			return Mathf.Clamp(value, minimum, maximum);
		}

		/// <summary>
		/// The closest range at which the baked image is magnified no more than
		/// <see cref="MaximumImageMagnification"/>.
		/// </summary>
		/// <param name="mapRect">The world rectangle the image covers.</param>
		/// <param name="image">The baked image, or null while none is loaded.</param>
		/// <param name="viewPoints">The minimap's size in points.</param>
		/// <returns>The half-extent in metres, or zero when there is no image to limit it.</returns>
		public static float ImageRangeFloor(Rect mapRect, Texture image, float viewPoints)
		{
			if (image == null || image.width <= 0 || image.height <= 0 || viewPoints <= 0.0f)
			{
				return 0.0f;
			}

			float metresPerPixel = Mathf.Max(mapRect.width / image.width, mapRect.height / image.height);
			return metresPerPixel * viewPoints / (2.0f * MaximumImageMagnification);
		}

		/// <summary>
		/// Refreshes the markers at once when the minimap is shown again, instead of on the next interval.
		/// </summary>
		protected override void OnAfterShow()
		{
			nextMarkerRefreshTime = 0.0;
		}

		/// <summary>
		/// Re-reads everything derived from the scene when the character changes zone.
		/// </summary>
		private void MapSystem_OnSceneChanged()
		{
			zoom = ClampZoom(zoom);
			nextMarkerRefreshTime = 0.0;

			if (mapView != null)
			{
				mapView.Fog = ClientMapSystem.Fog;
				ApplySceneImage();
				mapView.RefreshSurface();
			}

			RefreshChrome();
		}

		/// <summary>
		/// Redraws the markers when the player's notes change.
		/// </summary>
		private void MapSystem_OnNotesChanged()
		{
			nextMarkerRefreshTime = 0.0;
		}
	}
}
