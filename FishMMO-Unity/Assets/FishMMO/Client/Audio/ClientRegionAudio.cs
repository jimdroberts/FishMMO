using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The client's player for region sounds (<see cref="RegionAudio"/>): one non-spatial source on the Ambient channel, so the
	/// player's Ambient volume setting governs them.
	/// </summary>
	public static class ClientRegionAudio
	{
		private static AudioSource source;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Install()
		{
#if !UNITY_SERVER
			if (Application.isBatchMode)
			{
				return;
			}
			RegionAudio.Player = Play;
#endif
		}

		/// <summary>Plays <paramref name="clip"/> once at <paramref name="volume"/> (0 to 1) on the Ambient channel.</summary>
		public static void Play(AudioClip clip, float volume)
		{
			if (clip == null)
			{
				return;
			}
			AudioSource audioSource = Resolve();
			audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
		}

		private static AudioSource Resolve()
		{
			if (source != null)
			{
				return source;
			}
			GameObject host = new GameObject("RegionAudio");
			Object.DontDestroyOnLoad(host);
			source = host.AddComponent<AudioSource>();
			source.playOnAwake = false;
			source.loop = false;
			source.spatialBlend = 0.0f;
			source.volume = 1.0f;
			ChannelAudioSource channel = host.AddComponent<ChannelAudioSource>();
			channel.SetChannel(AudioChannel.Ambient);
			channel.AuthoredVolume = 1.0f;
			return source;
		}
	}
}
