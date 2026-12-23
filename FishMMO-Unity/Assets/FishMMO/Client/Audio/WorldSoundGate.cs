using UnityEngine;
using Nucleus.Managers.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// Lets the world's ambient sound (wind, rain, falls, thunder) be heard only in the world: silent on the login screen,
	/// whose backdrop is a world scene with its own weather, and behind the loading screen; faded in once the player
	/// sees the world and out when they leave it.
	/// </summary>
	/// <remarks>
	/// It moves <see cref="ClientAudioSettings.WorldHeard"/>, which scales the whole Ambient channel, so every ambient
	/// source follows it without asking where the player is. A scene run without a client (the world test bed) has no gate
	/// and hears everything.
	/// </remarks>
	public sealed class WorldSoundGate : IClientService
	{
		/// <summary>The gate's id among the client's services.</summary>
		public const string ServiceId = "client.world-sound-gate";

		/// <summary>Seconds the world's sound takes to come in, and to go.</summary>
		public const float FadeInSeconds = 2.5f, FadeOutSeconds = 0.4f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Install()
		{
			ClientServices.Register(ServiceId, () => new WorldSoundGate());
		}

		public void Initialize(CoreManager manager) => ClientAudioSettings.SetWorldHeard(0f);

		public void Tick(float deltaTime)
		{
			// LoadingSuppressed is set when the player's character enters the world and cleared when they leave it.
			bool covered = UIManager.TryGetTK("UILoadingScreen", out UITKLoadingScreen loading) && loading.Visible;
			ClientAudioSettings.SetWorldHeard(Step(ClientAudioSettings.WorldHeard, Client.LoadingSuppressed && !covered, deltaTime));
		}

		/// <summary>Where the fade goes next: toward 1 in the world, toward 0 out of it.</summary>
		public static float Step(float heard, bool inWorld, float deltaTime)
		{
			return Mathf.MoveTowards(heard, inWorld ? 1f : 0f, deltaTime / (inWorld ? FadeInSeconds : FadeOutSeconds));
		}

		public void Clear()
		{
		}

		public void Shutdown() => ClientAudioSettings.SetWorldHeard(1f);
	}
}
