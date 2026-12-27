using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using FishMMO.Client;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The affinity cloud's zoom and framing, on an element that has been laid out: the fitted view shows everything, a zoom
	/// keeps what is under the pointer there, the view cannot be lost, and names appear once there is room for them.
	/// </summary>
	[TestFixture]
	public class FactionCloudZoomTests
	{
		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const float Size = 600f;

		private readonly List<Object> temporaries = new List<Object>();
		private readonly List<FactionTemplate> factions = new List<FactionTemplate>();

		private GameObject host;
		private PanelSettings settings;
		private RenderTexture target;
		private FactionCloudView cloud;

		[SetUp]
		public void SetUp()
		{
			PanelSettings authored = AssetDatabase.LoadAssetAtPath<PanelSettings>(ProjectFiles.Path(PanelSettingsPath));
			LogAssert.IsNotNull(authored, $"panel settings must exist at {PanelSettingsPath}");

			target = new RenderTexture(800, 800, 24, RenderTextureFormat.ARGB32);
			target.Create();
			settings = Object.Instantiate(authored);
			settings.targetTexture = target;
			settings.scaleMode = PanelScaleMode.ConstantPixelSize;
			settings.scale = 1f;

			host = new GameObject("FactionCloud");
			UIDocument document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;

			cloud = new FactionCloudView();
			cloud.style.position = Position.Absolute;
			cloud.style.width = Size;
			cloud.style.height = Size;
			document.rootVisualElement.Add(cloud);

			// The star near one corner of the cloud, as a people at one end of affinity space is.
			Add("Star", 60, 60, 60);
			for (int i = 0; i < 40; ++i)
			{
				Add($"F{i}", (i * 37) % 180 - 90, (i * 53) % 160 - 80, (i * 71) % 170 - 85);
			}
			cloud.SetData(factions, factions[0]);
		}

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			foreach (Object temporary in temporaries)
			{
				Object.DestroyImmediate(temporary);
			}
			temporaries.Clear();
			factions.Clear();
			if (settings != null)
			{
				Object.DestroyImmediate(settings);
			}
			if (target != null)
			{
				target.Release();
				Object.DestroyImmediate(target);
			}
		}

		private void Add(string name, int x, int y, int z)
		{
			FactionTemplate faction = ScriptableObject.CreateInstance<FactionTemplate>();
			faction.name = name;
			faction.Affinity = new Vector3Int(x, y, z);
			temporaries.Add(faction);
			factions.Add(faction);
		}

		private IEnumerator LaidOut()
		{
			for (int frame = 0; frame < 10; ++frame)
			{
				yield return null;
			}
			Assert.AreEqual(Size, cloud.contentRect.width, 0.5f, "the cloud must have been laid out");
		}

		private void Steps(int frames)
		{
			for (int i = 0; i < frames; ++i)
			{
				cloud.Step(1f / 60f);
			}
		}

		private static void AssertAt(Vector2 expected, Vector2 actual, float within, string why)
		{
			Assert.Less((expected - actual).magnitude, within, $"{why}: expected {expected}, got {actual}");
		}

		[UnityTest]
		public IEnumerator TheFittedViewShowsEveryFactionAndFillsTheFrame()
		{
			yield return LaidOut();
			Rect frame = cloud.contentRect;
			float farthest = 0f;
			for (int i = 0; i < cloud.Count; ++i)
			{
				Assert.IsTrue(frame.Contains(cloud.ScreenAt(i)), $"{cloud.FactionAt(i).name} is outside the frame at {cloud.ScreenAt(i)}");
				farthest = Mathf.Max(farthest, (cloud.ScreenAt(i) - frame.center).magnitude);
			}
			Assert.Greater(farthest, Size * 0.3f, "the cloud must use the frame rather than sit small in the middle of it");
			LogAssert.AreEqual(0, cloud.NamedCount, "and there is no room to name them one by one");
		}

		[UnityTest]
		public IEnumerator TheFittedViewIsCentredOnTheCharactersOwnFaction()
		{
			yield return LaidOut();
			AssertAt(cloud.contentRect.center, cloud.ScreenAt(0), 0.5f, "you are in the middle");
			Steps(120);
			AssertAt(cloud.contentRect.center, cloud.ScreenAt(0), 0.5f, "and stay there as the view turns");
		}

		[UnityTest]
		public IEnumerator TheAxesCrossAtTheCharactersOwnFactionAndReachAcrossTheFrame()
		{
			yield return LaidOut();
			for (int turn = 0; turn < 4; ++turn)
			{
				float longest = 0f;
				for (int end = 0; end < FactionCloudView.AxisEndCount; end += 2)
				{
					Vector2 from = cloud.AxisEndAt(end);
					Vector2 along = cloud.AxisEndAt(end + 1) - from;
					Assert.IsTrue(cloud.contentRect.Contains(from) && cloud.contentRect.Contains(from + along), $"axis {end / 2} leaves the frame");
					longest = Mathf.Max(longest, along.magnitude);
					if (along.magnitude < 1f)
					{
						continue;
					}
					Vector2 toStar = cloud.ScreenAt(0) - from;
					float off = Mathf.Abs(along.x * toStar.y - along.y * toStar.x) / along.magnitude;
					Assert.Less(off, 0.5f, $"axis {end / 2} passes {off} px from the star");
					Assert.That(Vector2.Dot(toStar, along) / along.sqrMagnitude, Is.InRange(0.35f, 0.65f), $"and the star is about half way along axis {end / 2}");
				}
				Assert.Greater(longest, Size * 0.6f, "the cross fills the frame");
				Steps(120);
			}
		}

		[UnityTest]
		public IEnumerator TheZoomStaysInItsRangeAndZoomingOutReturnsToTheFittedView()
		{
			yield return LaidOut();
			Vector3 home = cloud.Pivot;

			cloud.ZoomBy(0.1f);
			LogAssert.AreEqual(1f, cloud.Zoom, "no further out than the whole cloud");
			for (int i = 0; i < 30; ++i)
			{
				cloud.ZoomAt(new Vector2(90f, 140f), FactionCloudView.ButtonZoomStep);
			}
			LogAssert.AreEqual(FactionCloudView.MaxZoom, cloud.Zoom, "no further in than the closest");
			Assert.Greater((cloud.Pivot - home).magnitude, 0.1f, "a zoom off centre moves the view");

			for (int i = 0; i < 30; ++i)
			{
				cloud.ZoomAt(new Vector2(500f, 500f), 1f / FactionCloudView.ButtonZoomStep);
			}
			LogAssert.AreEqual(1f, cloud.Zoom, "all the way out");
			Assert.Less((cloud.Pivot - home).magnitude, 1e-4f, "is always the fitted view");
		}

		[UnityTest]
		public IEnumerator AZoomKeepsTheFactionUnderThePointerThere()
		{
			yield return LaidOut();
			// One well inside the cloud, so the hold on the view does not come into it.
			int near = 0;
			for (int i = 1; i < cloud.Count; ++i)
			{
				if ((FactionCloudView.AffinityOf(factions[i]) - cloud.Pivot).magnitude <
					(FactionCloudView.AffinityOf(factions[near]) - cloud.Pivot).magnitude)
				{
					near = i;
				}
			}
			Vector2 at = cloud.ScreenAt(near);
			for (int i = 0; i < 6; ++i)
			{
				cloud.ZoomAt(at, FactionCloudView.WheelZoomStep);
				AssertAt(at, cloud.ScreenAt(near), 1f, $"after {i + 1} notches in");
			}
		}

		[UnityTest]
		public IEnumerator ADragMovesTheViewWithThePointerButNeverLosesTheCloud()
		{
			yield return LaidOut();
			Vector3 home = cloud.Pivot;
			cloud.PanBy(new Vector2(80f, 0f));
			Assert.Less((cloud.Pivot - home).magnitude, 1e-4f, "the fitted view has nowhere to go");

			cloud.ZoomBy(4f);
			Vector3 before = cloud.Pivot;
			cloud.PanBy(new Vector2(40f, 0f));
			Vector3 moved = cloud.Rotation * (cloud.Pivot - before);
			Assert.Less(moved.x, 0f, "dragging right brings what is to the left into view");
			Assert.AreEqual(0f, moved.z, 1e-4f, "across the screen only");

			for (int i = 0; i < 100; ++i)
			{
				cloud.PanBy(new Vector2(200f, 120f));
			}
			float reach = (cloud.Pivot - home).magnitude;
			Assert.Less(reach, 2f, $"the view is held near the cloud, not {reach} away");
		}

		[UnityTest]
		public IEnumerator FitEasesBackToTheWholeCloud()
		{
			yield return LaidOut();
			Vector3 home = cloud.Pivot;
			cloud.ZoomAt(new Vector2(120f, 200f), 6f);
			cloud.Fit();
			Assert.Greater(cloud.Zoom, 1.5f, "it eases rather than jumps");
			Steps(180);
			LogAssert.AreEqual(1f, cloud.Zoom, "back to the fitted zoom");
			Assert.Less((cloud.Pivot - home).magnitude, 1e-4f, "and the middle");
		}

		[UnityTest]
		public IEnumerator ZoomedInAHoverLeavesTheViewAloneAndASelectionComesToTheMiddle()
		{
			yield return LaidOut();
			cloud.ZoomBy(5f);
			Steps(5);
			Quaternion rotation = cloud.Rotation;
			Vector3 pivot = cloud.Pivot;
			Steps(30);
			Assert.Less(Quaternion.Angle(rotation, cloud.Rotation), 0.01f, "a zoomed view does not drift");

			// A hand on the view is what zooming in on something usually ends with.
			cloud.SetFocus(null, false);
			int chosen = 0;
			for (int i = 1; i < cloud.Count; ++i)
			{
				if ((FactionCloudView.AffinityOf(factions[i]) - pivot).magnitude < 0.6f)
				{
					chosen = i;
				}
			}
			Assert.Greater(chosen, 0, "the fixture must have a faction within reach");
			cloud.SetFocus(factions[chosen], true);
			Steps(240);
			AssertAt(cloud.contentRect.center, cloud.ScreenAt(chosen), 2f, "the selected faction comes to the middle");
			Assert.AreEqual(5f, cloud.Zoom, 1e-3f, "at the zoom chosen");
		}

		[UnityTest]
		public IEnumerator NamesAppearZoomedInAndDoNotCoverEachOther()
		{
			yield return LaidOut();
			cloud.ZoomBy(FactionCloudView.NamesZoom + 0.5f);
			Assert.Greater(cloud.NamedCount, 0, "factions are named once zoomed in");
			for (int i = 0; i < 3; ++i)
			{
				yield return null;
			}

			List<Rect> boxes = new List<Rect>();
			foreach (Label label in cloud.Query<Label>(className: FactionCloudView.NAME_LABEL_CLASS).ToList())
			{
				if (label.style.display.value == DisplayStyle.None)
				{
					continue;
				}
				Translate at = label.style.translate.value;
				Rect box = new Rect(at.x.value, at.y.value, label.style.width.value.value, 12f);
				foreach (Rect other in boxes)
				{
					Assert.IsFalse(other.Overlaps(box), $"{label.text} at {box} covers another name at {other}");
				}
				boxes.Add(box);
			}
			LogAssert.AreEqual(cloud.NamedCount, boxes.Count, "every name counted is shown");

			cloud.ZoomBy(0.01f);
			LogAssert.AreEqual(0, cloud.NamedCount, "and they go when zoomed back out");
		}

		[Test]
		public void AZoomBeforeTheCloudHasASizeIsHarmless()
		{
			FactionCloudView detached = new FactionCloudView();
			detached.SetData(factions, factions[0]);
			detached.ZoomBy(3f);
			detached.PanBy(new Vector2(50f, 50f));
			detached.Step(1f / 60f);
			LogAssert.AreEqual(3f, detached.Zoom, "the zoom is kept for when it has one");
			Assert.IsFalse(float.IsNaN(detached.Pivot.x), "and the view is still somewhere");
		}
	}
}
