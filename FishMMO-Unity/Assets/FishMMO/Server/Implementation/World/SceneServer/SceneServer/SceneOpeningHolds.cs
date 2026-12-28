using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Scenes that have been loaded but are not finished: somebody is still building something in them that a character
	/// needs. <see cref="SceneServerSystem"/> sends nobody into a scene while it is held. Main thread only.
	/// </summary>
	public static class SceneOpeningHolds
	{
		private static readonly HashSet<SceneHandle> held = new HashSet<SceneHandle>(FishMMO.Core.KeyComparers.For<SceneHandle>());

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset() => held.Clear();

		/// <summary>Holds a scene shut. Called as it is loaded (<c>NetworkScenes.SceneOpened</c>), before it can be opened.</summary>
		public static void Hold(Scene scene) => held.Add(scene.handle);

		/// <summary>Lets a scene be opened. Called for every hold, also when its scene has gone.</summary>
		public static void Release(SceneHandle scene) => held.Remove(scene);

		public static bool IsHeld(Scene scene) => held.Count > 0 && held.Contains(scene.handle);
	}
}
