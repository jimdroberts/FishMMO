#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using FishMMO.Logging;
using FishMMO.Shared.CustomBuildTool.Core;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Makes the art of every dungeon kit in the project before a build, after the biome art it is cut from. A server needs it
	/// too: its walls are solid. When nothing it comes from has changed since the last time this only looks.
	/// </summary>
	internal sealed class DungeonKitBuildStep : BuildStep
	{
		public override string Name => "Generate dungeon kits";
		public override BuildStepPhase Phase => BuildStepPhase.PrepareContent;
		public override int Order => 110;

		public override void Run(BuildStepContext context)
		{
			Stopwatch clock = Stopwatch.StartNew();
			List<KitRecipe> present = DungeonKitBuilder.Present();
			if (present.Count == 0 || DungeonKitBuilder.UpToDate(present))
			{
				Log.Debug("BuildLogger", $"Dungeon kits: {present.Count} current, checked in {clock.Elapsed.TotalSeconds:0.00} s.");
				return;
			}
			var notes = new List<string>();
			int made = DungeonKitBuilder.Build(present, null, notes);
			foreach (string note in notes)
			{
				Log.Debug("BuildLogger", note);
			}
			if (made < present.Count)
			{
				throw new InvalidOperationException($"{present.Count - made} of {present.Count} dungeon kits could not be made: their dungeons would have no walls.");
			}
			DungeonKitBuilder.Remember(present);
			Log.Debug("BuildLogger", $"Dungeon kits: {made} brought up to date in {clock.Elapsed.TotalSeconds:0.0} s.");
		}
	}
}
#endif
