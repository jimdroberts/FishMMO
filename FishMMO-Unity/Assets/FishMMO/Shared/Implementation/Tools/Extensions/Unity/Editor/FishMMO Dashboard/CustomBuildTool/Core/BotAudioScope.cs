#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.CustomBuildTool.Core
{
	/// <summary>
	/// Turns Unity audio off (Project Settings → Audio → Disable Unity Audio) for the length of a bot client build, and
	/// back to what it was afterwards.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A bot has nothing to hear, and hundreds of bot processes each running an audio mixer thread (and each opening the
	/// machine's sound server) would spend CPU the load test is trying to measure. With the setting on, the player is
	/// built without the audio engine at all.
	/// </para>
	/// <para>
	/// The setting lives in a project settings asset that other build steps save, so an interrupted build could leave
	/// the project with audio off. The previous value is written to <see cref="RecoveryPath"/> before the change and
	/// the file is removed when the scope ends; the editor restores from it on its next load if a build was killed
	/// mid-way, the same way <see cref="ServerRenderPipelineScope"/> recovers the render pipelines.
	/// </para>
	/// </remarks>
	public sealed class BotAudioScope : IDisposable
	{
		private const string AudioManagerPath = "ProjectSettings/AudioManager.asset";
		private const string DisableAudioProperty = "m_DisableAudio";
		private const string RecoveryPath = "Library/FishMMO/BotAudioRecovery.txt";

		private static int activeScopes;
		private readonly bool active;
		private readonly bool previous;
		private bool disposed;

		/// <summary>Disables audio when <paramref name="disableAudio"/> is true; otherwise does nothing.</summary>
		public BotAudioScope(bool disableAudio)
		{
			if (!disableAudio || !TryRead(out previous))
			{
				return;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(RecoveryPath));
			File.WriteAllText(RecoveryPath, previous ? "1" : "0");
			activeScopes++;
			active = true;
			Write(true);
			Debug.Log($"[BotAudioScope] Unity audio disabled for the bot client build (was {(previous ? "disabled" : "enabled")}).");
		}

		/// <summary>Restores the previous audio setting.</summary>
		public void Dispose()
		{
			if (disposed || !active)
			{
				return;
			}
			disposed = true;
			activeScopes--;
			Write(previous);
			// A build step's SaveAssets may have written the temporary value to disk; write the restored one back.
			AssetDatabase.SaveAssets();
			try
			{
				File.Delete(RecoveryPath);
			}
			catch (Exception exception)
			{
				Debug.LogWarning($"[BotAudioScope] Could not remove {RecoveryPath}: {exception.Message}");
			}
			Debug.Log("[BotAudioScope] Unity audio setting restored.");
		}

		[InitializeOnLoadMethod]
		private static void ScheduleRecovery() => EditorApplication.delayCall += RecoverInterruptedBuild;

		/// <summary>Restores the audio setting a killed bot build left behind, if any.</summary>
		public static void RecoverInterruptedBuild()
		{
			if (activeScopes != 0 || !File.Exists(RecoveryPath))
			{
				return;
			}
			try
			{
				bool wasDisabled = File.ReadAllText(RecoveryPath).Trim() == "1";
				Write(wasDisabled);
				AssetDatabase.SaveAssets();
				File.Delete(RecoveryPath);
				Debug.Log("Restored the Unity audio setting after an interrupted FishMMO bot client build.");
			}
			catch (Exception exception)
			{
				Debug.LogError("FishMMO bot build audio recovery failed: " + exception);
			}
		}

		private static bool TryRead(out bool disabled)
		{
			disabled = false;
			SerializedObject settings = Load();
			SerializedProperty property = settings?.FindProperty(DisableAudioProperty);
			if (property == null)
			{
				Debug.LogWarning($"[BotAudioScope] {AudioManagerPath} has no {DisableAudioProperty}; the bot build keeps audio.");
				return false;
			}
			disabled = property.boolValue;
			return true;
		}

		private static void Write(bool disabled)
		{
			SerializedObject settings = Load();
			SerializedProperty property = settings?.FindProperty(DisableAudioProperty);
			if (property == null)
			{
				return;
			}
			property.boolValue = disabled;
			settings.ApplyModifiedPropertiesWithoutUndo();
		}

		private static SerializedObject Load()
		{
			UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(AudioManagerPath);
			return assets != null && assets.Length > 0 && assets[0] != null ? new SerializedObject(assets[0]) : null;
		}
	}
}
#endif
