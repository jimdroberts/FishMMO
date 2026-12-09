using FishMMO.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The ground heights global stays bound to a texture of the real one's kind while there is none (SkyOcclusionStandInTests
	/// for the weather's map).
	/// Unity's WebGPU backend takes a texture's sample type and its sampler's kind from what is bound at the draw: an
	/// unbound slot took Unity's filterable default, the real texture (point-filtered or unfilterable) another layout, and
	/// the batch-group shaders that read it were built again on the page's first load (seconds in the browser's GPU process).
	/// </summary>
	public class WebGpuStableLayoutTests
	{
		[Test]
		public void GroundHeights_StayBoundToAStandInOfTheRealKind_WhenReleased()
		{
			GroundMaterialMap.Release();

			var bound = Shader.GetGlobalTexture("_FishGroundHeights") as Texture2DArray;
			Assert.That(bound, Is.Not.Null, "the heights slot is left unbound after a release");
			Assert.That(bound, Is.SameAs(GroundMaterialMap.BlankHeights()));
			GraphicsFormat format = GroundMaterialMap.HeightsFormat;
			Assert.That(bound.graphicsFormat, Is.EqualTo(format), "not the format the real heights take here");
			Assert.That(bound.filterMode, Is.EqualTo(format == GraphicsFormat.R8G8_UNorm ? FilterMode.Point : FilterMode.Bilinear),
				"not the filter the real heights take (a sampler's kind is part of the layout)");
			Assert.That(bound.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
		}
	}
}
