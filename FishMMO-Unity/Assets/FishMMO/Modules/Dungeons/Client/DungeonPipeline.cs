using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FishMMO.Shared.Dungeons;

// Nothing refers to this assembly: without this a build leaves it out.
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace FishMMO.Client.Dungeons
{
	/// <summary>Tells the dungeons' light whether the quality in use draws lights of its own (<see cref="DungeonLighting.PipelineDrawsLights"/>).</summary>
	internal static class DungeonPipeline
	{
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Answer() => DungeonLighting.PipelineDrawsLights = DrawsLights;

		private static bool DrawsLights()
		{
			// Asked for every camera: the quality can be changed while a dungeon stands.
			return !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset) || asset.additionalLightsRenderingMode != LightRenderingMode.Disabled;
		}
	}
}
