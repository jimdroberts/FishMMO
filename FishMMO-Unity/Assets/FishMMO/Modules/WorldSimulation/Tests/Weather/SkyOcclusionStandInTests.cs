using FishMMO.Client;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// The sky occlusion global stays bound to a map of the real one's kind while there is none: Unity's WebGPU backend lays
	/// pipelines out from what is bound at the draw, the sampler's kind included, and the real map's point filter is a
	/// non-filtering sampler where Unity's default filters (WebGpuStableLayoutTests for the ground heights).
	/// </summary>
	public class SkyOcclusionStandInTests
	{
		[Test]
		public void SkyOcclusion_StaysBoundToAStandInOfTheRealKind_WhenDisposed()
		{
			var map = new SkyOcclusionMap();
			try
			{
				map.Allocate(4, 2f);
				var heights = new float[16];
				map.Publish(heights, Vector2.zero);
				var real = Shader.GetGlobalTexture(SkyOcclusionMap.TextureId) as Texture2D;
				Assert.That(real, Is.Not.Null, "a published map is bound");
				// Read before the map goes: Dispose destroys it.
				TextureFormat realFormat = real.format;
				FilterMode realFilter = real.filterMode;
				bool realSrgb = real.isDataSRGB;

				map.Dispose();
				var bound = Shader.GetGlobalTexture(SkyOcclusionMap.TextureId) as Texture2D;
				Assert.That(bound, Is.SameAs(SkyOcclusionMap.Blank), "a disposed map is left bound");
				Assert.That(bound.format, Is.EqualTo(realFormat), "not the real map's format");
				Assert.That(bound.filterMode, Is.EqualTo(realFilter), "not the real map's filter");
				Assert.That(bound.isDataSRGB, Is.EqualTo(realSrgb));
				Assert.That(bound.format, Is.EqualTo(TextureFormat.RGBA32));
				Assert.That(bound.filterMode, Is.EqualTo(FilterMode.Point), "the real map is point-filtered: a non-filtering sampler");
				Assert.That(bound.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
				Assert.That(bound.isDataSRGB, Is.False, "the real map is linear");
				Assert.That(Shader.GetGlobalVector(SkyOcclusionMap.RangeId).z, Is.EqualTo(0f), "a stand-in is never read");
			}
			finally
			{
				map.Dispose();
			}
		}
	}
}
