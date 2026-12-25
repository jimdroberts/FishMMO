using System;
using System.Collections.Generic;
using FishMMO.Logging;

namespace FishMMO.Shared
{
	/// <summary>
	/// The players' frames of a tick on a server split into lanes: every lane records its own players at once
	/// (<see cref="NetworkLanes.AfterFixedSteps"/>).
	/// </summary>
	/// <remarks>
	/// A frame is read from its own character's parts and written to its own network system, so no two lanes touch the same
	/// thing. What a character does after its frame (<see cref="IPredictableController.OnServerTick"/>) reaches further and
	/// stays on the main thread, in the order the characters were stepped.
	/// </remarks>
	internal sealed class LaneRecordingPass : ILanePass
	{
		private static readonly LaneRecordingPass instance = new LaneRecordingPass();

		private readonly List<CharacterPredictionController>[] byLane = new List<CharacterPredictionController>[NetworkLanes.MaximumLanes];
		private int count;

		private LaneRecordingPass()
		{
			for (int i = 0; i < byLane.Length; i++)
			{
				byLane[i] = new List<CharacterPredictionController>();
			}
		}

		/// <summary>Leaves a stepped player's frame to its lane.</summary>
		/// <returns>False while the process is not split: the caller records it at once.</returns>
		public static bool Take(CharacterPredictionController controller)
		{
			if (!NetworkLanes.IsSplit)
			{
				return false;
			}
			NetworkLanes.AfterFixedSteps = instance;
			instance.byLane[NetworkLanes.Current].Add(controller);
			instance.count++;
			return true;
		}

		/// <inheritdoc/>
		public bool HasWork => count > 0;

		/// <inheritdoc/>
		public void RunLane(int lane)
		{
			List<CharacterPredictionController> players = byLane[lane];
			for (int i = 0; i < players.Count; i++)
			{
				try
				{
					players[i].RecordOnLane();
				}
				catch (Exception exception)
				{
					// One player's trouble is not the lane's.
					Log.Error("LaneRecordingPass", $"A player's frame was not recorded: {exception}");
				}
			}
		}

		/// <inheritdoc/>
		public void Finish()
		{
			count = 0;
			for (int lane = 0; lane < byLane.Length; lane++)
			{
				List<CharacterPredictionController> players = byLane[lane];
				for (int i = 0; i < players.Count; i++)
				{
					players[i].FinishRecordOnMain();
				}
				players.Clear();
			}
		}
	}
}
