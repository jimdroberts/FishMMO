using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// What each character's kills in a dungeon run under way will do to their standings if they are there when it is
	/// completed. The run holds it and not the character, so it is never saved and never leaves with them: a player who
	/// walks out has nothing, and one who lost their connection and came back to the same run has lost nothing.
	/// </summary>
	/// <remarks>Forgotten when the run is over, completed or not (<see cref="DungeonRunRegistry.OnEnded"/>). Main thread only.</remarks>
	public static class DungeonKillLedger
	{
		private static readonly Dictionary<SceneHandle, Dictionary<long, Dictionary<FactionKinTemplate, int>>> runs =
			new Dictionary<SceneHandle, Dictionary<long, Dictionary<FactionKinTemplate, int>>>();

		static DungeonKillLedger()
		{
			DungeonRunRegistry.OnEnded += sceneHandle => runs.Remove(sceneHandle);
		}

		/// <summary>Adds one kill's effect on a group to a character's tally for the run in a scene.</summary>
		public static void Add(SceneHandle sceneHandle, long characterID, FactionKinTemplate group, int shift)
		{
			if (!runs.TryGetValue(sceneHandle, out Dictionary<long, Dictionary<FactionKinTemplate, int>> run))
			{
				runs.Add(sceneHandle, run = new Dictionary<long, Dictionary<FactionKinTemplate, int>>(FishMMO.Core.KeyComparers.Long));
			}
			if (!run.TryGetValue(characterID, out Dictionary<FactionKinTemplate, int> tally))
			{
				run.Add(characterID, tally = new Dictionary<FactionKinTemplate, int>());
			}
			tally.TryGetValue(group, out int sum);
			tally[group] = sum + shift;
		}

		/// <summary>Takes a character's tally out of a run: by group, what its kills come to. False when it has made none.</summary>
		public static bool TryTake(SceneHandle sceneHandle, long characterID, out Dictionary<FactionKinTemplate, int> tally)
		{
			tally = null;
			return runs.TryGetValue(sceneHandle, out Dictionary<long, Dictionary<FactionKinTemplate, int>> run) &&
				run.Remove(characterID, out tally);
		}
	}
}
