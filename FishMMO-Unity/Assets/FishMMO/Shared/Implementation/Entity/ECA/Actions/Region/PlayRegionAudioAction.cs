using System;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using FishMMO.Shared.Core;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA action that plays a sound for the local player when its character enters (or stays in, or leaves) a region.
	/// Client-only: suppressed on server and during prediction reconciliation.
	/// </summary>
	/// <remarks>
	/// The clip is an Addressable, loaded on the first play and kept while the action exists (a region's sounds are few
	/// and small); a play asked for while it loads plays when it arrives. Played through <see cref="RegionAudio"/>, which
	/// the client routes to its Ambient channel.
	/// </remarks>
	[Serializable]
	public class PlayRegionAudioAction : BaseAction
	{
		/// <summary>
		/// Addressable reference to the audio clip to play.
		/// </summary>
		[Tooltip("Addressable reference to the audio clip to play.")]
		public AssetReference ClipReference;

		/// <summary>Loudness, 0 to 1, under the Ambient channel's volume.</summary>
		[Tooltip("Loudness, 0 to 1, under the player's Ambient volume setting.")]
		[Range(0f, 1f)]
		public float Volume = 1f;

		/// <summary>True while a load started here is under way and a play waits for it.</summary>
		[NonSerialized]
		private bool playWhenLoaded;

		/// <inheritdoc />
		public override void Execute(ICharacter initiator, EventData eventData)
		{
#if !UNITY_SERVER
			if (initiator == null ||
				initiator.NetworkSystem == null ||
				ClipReference == null ||
				!ClipReference.RuntimeKeyIsValid())
			{
				return;
			}

			if (!initiator.NetworkSystem.IsController(ControllerType.Client))
			{
				return;
			}

			if (eventData != null &&
				eventData.TryGet(out RegionEventData regionData) &&
				regionData.IsReconciling)
			{
				return;
			}

			Play();
#endif
		}

		/// <summary>Plays the clip now if it is loaded, otherwise once it is.</summary>
		private void Play()
		{
			AsyncOperationHandle handle = ClipReference.OperationHandle;
			if (handle.IsValid())
			{
				if (handle.IsDone)
				{
					RegionAudio.Play(handle.Result as AudioClip, Volume);
				}
				else
				{
					playWhenLoaded = true;
				}
				return;
			}
			playWhenLoaded = true;
			AsyncOperationHandle<AudioClip> load = ClipReference.LoadAssetAsync<AudioClip>();
			load.Completed += OnLoaded;
		}

		private void OnLoaded(AsyncOperationHandle<AudioClip> load)
		{
			if (!playWhenLoaded)
			{
				return;
			}
			playWhenLoaded = false;
			if (load.Status == AsyncOperationStatus.Succeeded)
			{
				RegionAudio.Play(load.Result, Volume);
			}
		}
	}
}
