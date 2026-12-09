using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where a region's sound goes: the client installs a player at start (on its Ambient channel); a server has none, and a
	/// region sound there does nothing.
	/// </summary>
	public static class RegionAudio
	{
		/// <summary>Plays a loaded clip once, at a volume from 0 to 1. Null on a server.</summary>
		public static Action<AudioClip, float> Player;

		/// <summary>Plays <paramref name="clip"/> through <see cref="Player"/>, when there is one.</summary>
		public static void Play(AudioClip clip, float volume)
		{
			if (clip != null)
			{
				Player?.Invoke(clip, Mathf.Clamp01(volume));
			}
		}
	}
}
