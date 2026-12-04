#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared.CustomBuildTool.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Re-bakes every humanoid model's per-bone hitbox tracks (<see cref="HitboxTrackBaker"/>) before the addressables are
	/// built, so a build always ships tracks that match the models and clips it ships.
	/// </summary>
	/// <remarks>
	/// Client builds bake too: the sets live in the shared static group both sides load (the server decides hits by them,
	/// the client's <c>/gm hitboxes</c> view draws them). A failure is a warning, not a stopped build: per-bone hits fall
	/// back to whole-body hits for any character without tracks.
	/// </remarks>
	internal sealed class HitboxTrackBuildStep : BuildStep
	{
		public override string Name => "Bake hitbox tracks";
		public override BuildStepPhase Phase => BuildStepPhase.PrepareContent;
		public override int Order => 210;

		public override void Run(BuildStepContext context)
		{
			var problems = new List<string>();
			int written;
			try
			{
				written = HitboxTrackBaker.BakeAll(problems);
			}
			catch (Exception ex)
			{
				Log.Warning("BuildLogger", $"Hitbox tracks were not baked; characters are hit whole until they are. {ex.Message}");
				return;
			}
			for (int i = 0; i < problems.Count; ++i)
			{
				Log.Warning("BuildLogger", "Hitbox bake: " + problems[i]);
			}
			Log.Debug("BuildLogger", $"Baked {written} hitbox track set(s).");
		}
	}
}
#endif
