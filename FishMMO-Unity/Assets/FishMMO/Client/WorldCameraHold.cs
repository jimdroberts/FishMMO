using System.Collections.Generic;

namespace FishMMO.Client
{
	/// <summary>
	/// Who holds the world camera in place of the player's own: a film, a free camera. While anybody does, the character's
	/// camera is not moved and the player's movement keys drive nobody.
	/// </summary>
	public static class WorldCameraHold
	{
		private static readonly List<object> holders = new List<object>();

		/// <summary>Whether the camera is held.</summary>
		public static bool Held => holders.Count > 0 || ArenaSpectatorCamera.Active;

		/// <summary>Takes the camera for <paramref name="holder"/>; taking it twice is taking it once.</summary>
		public static void Take(object holder)
		{
			if (holder != null && !holders.Contains(holder))
			{
				holders.Add(holder);
			}
		}

		/// <summary>Gives it back.</summary>
		public static void Release(object holder)
		{
			holders.Remove(holder);
		}

		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Forget() => holders.Clear();
	}
}
