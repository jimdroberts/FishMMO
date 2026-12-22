using System;
using FishMMO.Client;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Bot
{
	/// <summary>
	/// Starts a bot: when the process was launched with <c>-bot</c>, reads the bot's arguments before the first scene
	/// loads, puts the client in bot mode (<see cref="BotMode"/>), points it at the requested hosts and creates the
	/// <see cref="BotDriver"/>. Without <c>-bot</c> it does nothing, so the editor's play mode is unaffected.
	/// </summary>
	/// <remarks>
	/// This assembly exists only in a BotClient build (<c>FISHMMO_BOT_CLIENT</c>) and the editor; a player's client
	/// does not contain it, whatever its command line says.
	/// </remarks>
	public static class BotBootstrap
	{
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		[UnityEngine.Scripting.Preserve]
		private static void Boot()
		{
			string[] args = Environment.GetCommandLineArgs();
			if (!BotArgs.IsBotRequested(args))
			{
				return;
			}
			if (!BotArgs.TryParse(args, Environment.GetEnvironmentVariable, out BotOptions options, out string error))
			{
				Debug.LogError($"[Bot] FATAL: {error}");
				Application.Quit(2);
				return;
			}

			BotMode.Activate();
			ClientHostOverrides.SetGameHost(options.LoginHost);
			ClientHostOverrides.SetApiHost(options.ApiHost);

			// Nothing to hear (a bot build has no audio engine; this covers a run of the full client too) or to draw.
			AudioListener.pause = true;
			AudioListener.volume = 0f;
			QualitySettings.vSyncCount = 0;
			Application.targetFrameRate = options.FrameRate;
			Application.runInBackground = true;

			var host = new GameObject("Bot");
			UnityEngine.Object.DontDestroyOnLoad(host);
			host.AddComponent<BotDriver>().Begin(options);

			Debug.Log($"[Bot] {options.Account} as '{options.CharacterName}', seed {options.Seed}, world {options.World}, " +
				$"{options.FrameRate} fps, login {(options.LoginHost != null ? options.LoginHost + ":" + options.LoginPort : "from the API host")}, " +
				$"api {options.ApiHost ?? "the build's"}, cast {(options.Cast ? "on" : "off")}, chat {(options.Chat ? "on" : "off")}{(options.Idle ? ", idle (standing still)" : string.Empty)}.");
		}
	}
}
