using System;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Client;
using FishMMO.Shared;

namespace FishMMO.RenderScratch
{
	/// <summary>
	/// The play-mode leak probe's minimap and marker modes (<c>minimap</c>, <c>markers</c>, <c>markers-still</c>): the real
	/// map view in the probe's document, drawing a window of a baked image as the minimap does. Moved out of <see cref="PlayLeakProbe"/> with the Map module; registered by
	/// <see cref="MapRenderScratch"/>.
	/// </summary>
	public sealed class MinimapLeakModes : PlayLeakProbe.ILeakProbeMode
	{
		private Texture2D bakedImage;
		private UITKMapView mapView;
		private int minimapRenders;
		private int frame;

		/// <inheritdoc />
		public bool Handles(string mode) => mode.StartsWith("minimap", StringComparison.Ordinal) || mode.StartsWith("markers", StringComparison.Ordinal);

		/// <inheritdoc />
		public void Build(UIDocument document)
		{
			frame = 0;
			minimapRenders = 0;
			markerRefreshes = 0;
			nextMarkerRefresh = 0;
			markerBuffer.Clear();
			BuildMinimap(document);
		}

		/// <inheritdoc />
		public void Step(string mode)
		{
			++frame;
			switch (mode)
			{
				case "minimap":
					StepMinimap();
					return;

				case "markers":
				case "markers-still":
					StepMarkers(mode == "markers");
					return;
			}
		}

		/// <inheritdoc />
		public string Describe()
		{
			string map = mapView == null ? "n/a" : $"{mapView.resolvedStyle.width}x{mapView.resolvedStyle.height} panel={(mapView.panel == null ? "none" : "attached")} texture={(bakedImage == null ? "none" : bakedImage.width + "x" + bakedImage.height)}";
			return $"minimap {map}, minimap repaints {minimapRenders}, marker refreshes {markerRefreshes}, markers laid out {mapView?.childCount}";
		}

		/// <inheritdoc />
		public void Release()
		{
			if (mapView != null) { mapView.RemoveFromHierarchy(); mapView = null; }
			if (bakedImage != null) { UnityEngine.Object.Destroy(bakedImage); bakedImage = null; }
		}

		private const int MarkerCount = 40;
		private readonly System.Collections.Generic.List<MapMarkerSnapshot> markerBuffer = new System.Collections.Generic.List<MapMarkerSnapshot>(MarkerCount);
		private double nextMarkerRefresh;
		private int markerRefreshes;

		/// <summary>
		/// UITKMinimap.LateUpdate with NPC markers: a still view over the baked image, collect and set markers
		/// ten times a second, and re-lay them out on every other frame. Positions move every frame
		/// when <paramref name="moving"/>, as wandering NPCs do; the still mode is the control.
		/// </summary>
		private void StepMarkers(bool moving)
		{
			if (mapView == null)
			{
				return;
			}

			mapView.View = new MapViewTransform(Vector3.zero, 25.0f, 0.0f);

			double now = Time.unscaledTimeAsDouble;
			if (now >= nextMarkerRefresh)
			{
				nextMarkerRefresh = now + 0.1;
				++markerRefreshes;
				markerBuffer.Clear();
				for (int i = 0; i < MarkerCount; ++i)
				{
					float phase = moving ? frame * 0.01f + i : i;
					markerBuffer.Add(new MapMarkerSnapshot
					{
						Source = null,
						Position = new Vector3(Mathf.Sin(phase) * 18f, 0f, Mathf.Cos(phase * 0.7f) * 18f),
						TracksSource = false,
						HasFacing = false,
						Type = MapMarkerType.NPC,
						Relationship = default,
						Icon = null,
						Tint = Color.white,
						Label = "Wandering NPC " + (i % 5),
						Tooltip = "NPC",
						Size = 12f,
						ClampToEdge = false,
						Priority = i,
					});
				}
				mapView.SetMarkers(markerBuffer);
			}
			else
			{
				if (moving)
				{
					for (int i = 0; i < markerBuffer.Count; ++i)
					{
						MapMarkerSnapshot m = markerBuffer[i];
						float phase = frame * 0.01f + i;
						m.Position = new Vector3(Mathf.Sin(phase) * 18f, 0f, Mathf.Cos(phase * 0.7f) * 18f);
						markerBuffer[i] = m;
					}
					mapView.SetMarkers(markerBuffer);
				}
				else
				{
					mapView.RelayoutMarkers();
				}
			}
		}

		/// <summary>Builds the minimap as UITKMinimap does: a map view drawing a window of a baked image.</summary>
		private void BuildMinimap(UIDocument document)
		{
			bakedImage = new Texture2D(2048, 2048, TextureFormat.RGB24, false) { name = "LeakProbeBakedMap", wrapMode = TextureWrapMode.Clamp };

			mapView = new UITKMapView();
			mapView.MapTextureIsViewAligned = false;
			mapView.MapTexture = bakedImage;
			mapView.MapTextureRect = new Rect(-2000.0f, -2000.0f, 4000.0f, 4000.0f);
			mapView.style.position = Position.Absolute;
			mapView.style.left = 20;
			mapView.style.top = 20;
			mapView.style.width = 256;
			mapView.style.height = 256;
			if (document == null || document.rootVisualElement == null || document.rootVisualElement.panel == null)
			{
				throw new InvalidOperationException("the document has no root attached to a panel, so the minimap would never repaint; the measurement would be meaningless");
			}
			document.rootVisualElement.Add(mapView);
		}

		/// <summary>UITKMinimap.LateUpdate's surface path: the view moves and turns every frame, and the surface is rebuilt.</summary>
		private void StepMinimap()
		{
			if (mapView == null)
			{
				return;
			}

			mapView.View = new MapViewTransform(new Vector3(Mathf.Sin(frame * 0.01f) * 50.0f, 0.0f, frame * 0.05f), 107.0f, frame * 0.2f);
			mapView.RefreshSurface();
			++minimapRenders;
		}
	}
}
