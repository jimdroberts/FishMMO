using NUnit.Framework;
using UnityEngine;
using FishMMO.Client;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The minimap draws the scene's baked map image rather than rendering the world again, and its
	/// closest zoom follows that image's detail (<see cref="UITKMinimap.ClampRange"/>).
	/// </summary>
	[TestFixture]
	public class MinimapBakedImageTests
	{
		private Texture2D image;
		private WorldMapDefinition definition;

		[SetUp]
		public void SetUp()
		{
			image = new Texture2D(2048, 2048, TextureFormat.RGB24, false);
			definition = ScriptableObject.CreateInstance<WorldMapDefinition>();
			definition.MinimapMinimumRange = 12.0f;
			definition.MinimapMaximumRange = 60.0f;
		}

		[TearDown]
		public void TearDown()
		{
			Object.DestroyImmediate(image);
			Object.DestroyImmediate(definition);
		}

		[Test]
		public void LargeSceneRaisesTheClosestZoomToTwiceTheImageDetail()
		{
			// A 4590 m scene in 2048 pixels: 2.24 m a pixel. At 192 points and 2x, the closest half-extent is 2.24 * 192 / 4.
			Rect rect = new Rect(-2295.0f, -2295.0f, 4590.0f, 4590.0f);
			float floor = UITKMinimap.ImageRangeFloor(rect, image, 192.0f);
			Assert.That(floor, Is.EqualTo(4590.0f / 2048.0f * 192.0f / 4.0f).Within(1e-3f));

			Assert.That(UITKMinimap.ClampRange(25.0f, definition, rect, image, 192.0f), Is.EqualTo(floor).Within(1e-3f),
				"the definition's default zoom is pulled out to what the image can show");
			Assert.That(UITKMinimap.ClampRange(10000.0f, definition, rect, image, 192.0f), Is.EqualTo(floor * 5.0f).Within(1e-2f),
				"the farthest zoom moves out by the same ratio, keeping the definition's 5x range");
		}

		[Test]
		public void SmallSceneKeepsTheDefinitionsRange()
		{
			// 400 m in 2048 pixels: 0.2 m a pixel, so 2x reaches 9.4 m, inside the definition's 12 m.
			Rect rect = new Rect(-200.0f, -200.0f, 400.0f, 400.0f);
			Assert.That(UITKMinimap.ClampRange(1.0f, definition, rect, image, 192.0f), Is.EqualTo(12.0f));
			Assert.That(UITKMinimap.ClampRange(1000.0f, definition, rect, image, 192.0f), Is.EqualTo(60.0f));
		}

		[Test]
		public void NoImageYetFallsBackToTheDefinition()
		{
			Rect rect = new Rect(-2295.0f, -2295.0f, 4590.0f, 4590.0f);
			Assert.That(UITKMinimap.ImageRangeFloor(rect, null, 192.0f), Is.EqualTo(0.0f));
			Assert.That(UITKMinimap.ClampRange(25.0f, definition, rect, null, 192.0f), Is.EqualTo(25.0f));
		}
	}
}
