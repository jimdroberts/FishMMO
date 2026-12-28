using System.Diagnostics;
using FishMMO.Logging;
using FishMMO.Shared.CustomBuildTool.Core;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// Makes the pieces of the structure kits before a build. A server needs them too: its walls are solid. When nothing they
	/// come from has changed since the last time this only looks.
	/// </summary>
	internal sealed class StructureKitBuildStep : BuildStep
	{
		public override string Name => "Generate structure kits";
		public override BuildStepPhase Phase => BuildStepPhase.PrepareContent;

		// After the biome art, before the dungeon kits.
		public override int Order => 105;

		public override void Run(BuildStepContext context)
		{
			Stopwatch clock = Stopwatch.StartNew();
			if (!KitGenerator.Present)
			{
				Log.Debug("BuildLogger", "Structure kits: the project has none.");
				return;
			}
			if (KitGenerator.UpToDate())
			{
				Log.Debug("BuildLogger", $"Structure kits: current, checked in {clock.Elapsed.TotalSeconds:0.00} s.");
				return;
			}
			// One that cannot be made stops the build: its buildings would have no walls.
			KitGenerator.Build();
			Log.Debug("BuildLogger", $"Structure kits: brought up to date in {clock.Elapsed.TotalSeconds:0.0} s.");
		}
	}
}
