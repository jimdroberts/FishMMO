using System;
using System.Collections.Generic;
using FishMMO.Logging;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// The dungeon runs under way on this process, by scene, and the moment one is completed.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The scene server begins a run as a dungeon's scene loads and ends it as the scene unloads, beside
	/// <see cref="DungeonDifficultyRegistry"/> and keyed by the scene handle for the same reason. What completes a run is
	/// the dungeon's own content: <see cref="CompleteDungeonAction"/> on whatever finishes it, as a rule the last boss's
	/// death. A dungeon with no such trigger is never completed; it only ends.
	/// </para>
	/// <para>Server only: a client begins no runs, so it finds none under way. Main thread only.</para>
	/// </remarks>
	public static class DungeonRunRegistry
	{
		private static readonly HashSet<SceneHandle> underWay = new HashSet<SceneHandle>();

		/// <summary>A run has been completed: its scene. Raised once a run, with the run no longer under way.</summary>
		public static event Action<SceneHandle> OnCompleted;

		/// <summary>
		/// A run is over: its scene. Raised once a run, after <see cref="OnCompleted"/> when it was completed, and alone when
		/// its scene unloaded first. Whatever was being kept for the run can be dropped.
		/// </summary>
		public static event Action<SceneHandle> OnEnded;

		/// <summary>Begins a run in a dungeon scene that has loaded.</summary>
		public static void Begin(SceneHandle sceneHandle)
		{
			if (sceneHandle != SceneHandle.None)
			{
				underWay.Add(sceneHandle);
			}
		}

		/// <summary>Whether a scene holds a dungeon run that is not completed yet.</summary>
		public static bool IsUnderWay(SceneHandle sceneHandle) => underWay.Contains(sceneHandle);

		/// <summary>Completes the run in a scene. False, and nothing is raised, when none is under way there.</summary>
		public static bool Complete(SceneHandle sceneHandle)
		{
			if (!underWay.Remove(sceneHandle))
			{
				return false;
			}
			Raise(OnCompleted, sceneHandle);
			Raise(OnEnded, sceneHandle);
			return true;
		}

		/// <summary>
		/// Ends the run in a scene that is unloading, if it was never completed. Must be called for every scene: handles are
		/// reused.
		/// </summary>
		public static void End(SceneHandle sceneHandle)
		{
			if (underWay.Remove(sceneHandle))
			{
				Raise(OnEnded, sceneHandle);
			}
		}

		/// <summary>Ends every run: server shutdown, and play mode without a domain reload.</summary>
		public static void Clear()
		{
			foreach (SceneHandle sceneHandle in new List<SceneHandle>(underWay))
			{
				End(sceneHandle);
			}
		}

		private static void Raise(Action<SceneHandle> raised, SceneHandle sceneHandle)
		{
			if (raised == null)
			{
				return;
			}
			foreach (Delegate subscriber in raised.GetInvocationList())
			{
				// One player's failure must not cost the rest of the party theirs.
				try
				{
					((Action<SceneHandle>)subscriber)(sceneHandle);
				}
				catch (Exception ex)
				{
					Log.Error("DungeonRunRegistry", $"A subscriber threw while a dungeon run ended: {ex}");
				}
			}
		}
	}
}
