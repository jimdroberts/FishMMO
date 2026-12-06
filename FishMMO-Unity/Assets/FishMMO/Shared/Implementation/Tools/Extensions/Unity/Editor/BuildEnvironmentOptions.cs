using UnityEditor;
using UnityEditor.Build;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents the build type for the project (Server or Client).
	/// </summary>
	public enum BuildTypeEnvironment
	{
		/// <summary>Server build type.</summary>
		Server = 0,
		/// <summary>Client build type.</summary>
		Client = 1,
	}

	/// <summary>
	/// Represents the operating system target for builds.
	/// </summary>
	public enum OSTargetEnvironment
	{
		/// <summary>Windows x64 build target.</summary>
		Windows = 0,
		/// <summary>Linux x64 build target.</summary>
		Linux = 1,
		/// <summary>WebGL build target.</summary>
		WebGL = 2,
	}

	/// <summary>
	/// Provides menu options and utilities for managing build environment settings (Build Type and OS Target).
	/// </summary>
	[InitializeOnLoad]
	public class BuildEnvironmentOptions
	{
		private const string PREF_BUILD_TYPE = "FishMMOBuildType";
		private const string PREF_OS_TARGET = "FishMMOOSTarget";
		internal const string PREF_SERVER_USE_IL2CPP = "FishMMOServerUseIL2CPP";

		/*#region Build Type Menu Items

		/// <summary>
		/// Sets the build type to Server and switches the Unity Editor to the appropriate build target.
		/// </summary>
		[MenuItem("FishMMO/Build/Build Type/Server")]
		static void SetBuildTypeServer()
		{
			EditorPrefs.SetInt(PREF_BUILD_TYPE, (int)BuildTypeEnvironment.Server);
			SwitchToEnvironmentBuildTarget();
		}

		/// <summary>
		/// Sets the build type to Client and switches the Unity Editor to the appropriate build target.
		/// </summary>
		[MenuItem("FishMMO/Build/Build Type/Client")]
		static void SetBuildTypeClient()
		{
			EditorPrefs.SetInt(PREF_BUILD_TYPE, (int)BuildTypeEnvironment.Client);
			SwitchToEnvironmentBuildTarget();
		}

		/// <summary>
		/// Validation method for build type menu. Updates checkmarks based on current build type.
		/// </summary>
		[MenuItem("FishMMO/Build/Build Type/Server", true)]
		static bool ValidateBuildType()
		{
			Menu.SetChecked("FishMMO/Build/Build Type/Server", false);
			Menu.SetChecked("FishMMO/Build/Build Type/Client", false);

			BuildTypeEnvironment buildType = GetBuildType();
			switch (buildType)
			{
				case BuildTypeEnvironment.Server:
					Menu.SetChecked("FishMMO/Build/Build Type/Server", true);
					break;
				case BuildTypeEnvironment.Client:
					Menu.SetChecked("FishMMO/Build/Build Type/Client", true);
					break;
			}
			return true;
		}

		#endregion

		#region OS Target Menu Items

		/// <summary>
		/// Sets the OS target to Windows x64 and switches the Unity Editor to the appropriate build target.
		/// </summary>
		[MenuItem("FishMMO/Build/OS Target/Windows x64")]
		static void SetOSTargetWindows()
		{
			EditorPrefs.SetInt(PREF_OS_TARGET, (int)OSTargetEnvironment.Windows);
			SwitchToEnvironmentBuildTarget();
		}

		/// <summary>
		/// Sets the OS target to Linux x64 and switches the Unity Editor to the appropriate build target.
		/// </summary>
		[MenuItem("FishMMO/Build/OS Target/Linux x64")]
		static void SetOSTargetLinux()
		{
			EditorPrefs.SetInt(PREF_OS_TARGET, (int)OSTargetEnvironment.Linux);
			SwitchToEnvironmentBuildTarget();
		}

		/// <summary>
		/// Sets the OS target to WebGL and switches the Unity Editor to the appropriate build target.
		/// </summary>
		[MenuItem("FishMMO/Build/OS Target/WebGL")]
		static void SetOSTargetWebGL()
		{
			EditorPrefs.SetInt(PREF_OS_TARGET, (int)OSTargetEnvironment.WebGL);
			SwitchToEnvironmentBuildTarget();
		}

		/// <summary>
		/// Validation method for OS target menu. Updates checkmarks based on current OS target.
		/// </summary>
		[MenuItem("FishMMO/Build/OS Target/Windows x64", true)]
		static bool ValidateOSTarget()
		{
			Menu.SetChecked("FishMMO/Build/OS Target/Windows x64", false);
			Menu.SetChecked("FishMMO/Build/OS Target/Linux x64", false);
			Menu.SetChecked("FishMMO/Build/OS Target/WebGL", false);

			OSTargetEnvironment osTarget = GetOSTarget();
			switch (osTarget)
			{
				case OSTargetEnvironment.Windows:
					Menu.SetChecked("FishMMO/Build/OS Target/Windows x64", true);
					break;
				case OSTargetEnvironment.Linux:
					Menu.SetChecked("FishMMO/Build/OS Target/Linux x64", true);
					break;
				case OSTargetEnvironment.WebGL:
					Menu.SetChecked("FishMMO/Build/OS Target/WebGL", true);
					break;
			}
			return true;
		}

		#endregion*/

		#region Public API

		/// <summary>
		/// Gets the current build type environment (Server or Client).
		/// </summary>
		/// <returns>The current BuildTypeEnvironment.</returns>
		public static BuildTypeEnvironment GetBuildType()
		{
			return (BuildTypeEnvironment)EditorPrefs.GetInt(PREF_BUILD_TYPE, (int)BuildTypeEnvironment.Server);
		}

		/// <summary>
		/// Persists the build type environment to EditorPrefs.
		/// Used by Dashboard popups and CLI build entry points.
		/// </summary>
		public static void SetBuildType(BuildTypeEnvironment buildType)
		{
			EditorPrefs.SetInt(PREF_BUILD_TYPE, (int)buildType);
		}

		/// <summary>
		/// Gets the current OS target environment (Windows, Linux, or WebGL).
		/// </summary>
		/// <returns>The current OSTargetEnvironment.</returns>
		public static OSTargetEnvironment GetOSTarget()
		{
			return (OSTargetEnvironment)EditorPrefs.GetInt(PREF_OS_TARGET, (int)OSTargetEnvironment.Windows);
		}

		/// <summary>
		/// Persists the OS target environment to EditorPrefs.
		/// Used by Dashboard popups and CLI build entry points.
		/// </summary>
		public static void SetOSTarget(OSTargetEnvironment osTarget)
		{
			EditorPrefs.SetInt(PREF_OS_TARGET, (int)osTarget);
		}

		/// <summary>
		/// Converts the OS target environment to Unity BuildTarget.
		/// </summary>
		/// <param name="osTarget">The OS target to convert.</param>
		/// <returns>The corresponding Unity BuildTarget.</returns>
		public static BuildTarget GetBuildTarget(OSTargetEnvironment osTarget)
		{
			switch (osTarget)
			{
				case OSTargetEnvironment.Windows:
					return BuildTarget.StandaloneWindows64;
				case OSTargetEnvironment.Linux:
					return BuildTarget.StandaloneLinux64;
				case OSTargetEnvironment.WebGL:
					return BuildTarget.WebGL;
				default:
					return BuildTarget.StandaloneWindows64;
			}
		}

		/// <summary>
		/// Gets the Unity BuildTarget based on the current OS target environment.
		/// </summary>
		/// <returns>The current Unity BuildTarget.</returns>
		public static BuildTarget GetCurrentBuildTarget()
		{
			return GetBuildTarget(GetOSTarget());
		}

		/// <summary>
		/// Converts the build type environment to Unity StandaloneBuildSubtarget.
		/// </summary>
		/// <param name="buildType">The build type to convert.</param>
		/// <returns>The corresponding Unity StandaloneBuildSubtarget.</returns>
		public static StandaloneBuildSubtarget GetBuildSubtarget(BuildTypeEnvironment buildType)
		{
			switch (buildType)
			{
				case BuildTypeEnvironment.Server:
					return StandaloneBuildSubtarget.Server;
				case BuildTypeEnvironment.Client:
					return StandaloneBuildSubtarget.Player;
				default:
					return StandaloneBuildSubtarget.Player;
			}
		}

		/// <summary>
		/// Gets the Unity StandaloneBuildSubtarget based on the current build type environment.
		/// </summary>
		/// <returns>The current Unity StandaloneBuildSubtarget.</returns>
		public static StandaloneBuildSubtarget GetCurrentBuildSubtarget()
		{
			return GetBuildSubtarget(GetBuildType());
		}

		/// <summary>
		/// Gets the CustomBuildType based on the current build type environment.
		/// </summary>
		/// <returns>The current CustomBuildType.</returns>
		public static CustomBuildTool.CustomBuildType GetCustomBuildType()
		{
			BuildTypeEnvironment buildType = GetBuildType();
			return buildType == BuildTypeEnvironment.Server
				? CustomBuildTool.CustomBuildType.Server
				: CustomBuildTool.CustomBuildType.Client;
		}

		/// <summary>
		/// Switches the Unity Editor to the build target specified in the environment options.
		/// Forces asset reimport and script recompilation immediately.
		/// </summary>
		/// <returns>True if the switch was successful or already at target, false otherwise.</returns>
		public static bool SwitchToEnvironmentBuildTarget()
		{
			BuildTarget targetBuild = GetCurrentBuildTarget();
			StandaloneBuildSubtarget targetSubtarget = GetCurrentBuildSubtarget();

			// Check if already at target
			if (EditorUserBuildSettings.activeBuildTarget == targetBuild &&
				EditorUserBuildSettings.standaloneBuildSubtarget == targetSubtarget)
			{
				UnityEngine.Debug.Log($"[BuildEnvironmentOptions] Already at target: {targetBuild}:{targetSubtarget}");
				return true;
			}

			// Switch the build target immediately
			UnityEngine.Debug.Log($"[BuildEnvironmentOptions] Switching to: {targetBuild}:{targetSubtarget}");
			BuildTargetGroup targetGroup = BuildPipeline.GetBuildTargetGroup(targetBuild);
			bool result = EditorUserBuildSettings.SwitchActiveBuildTarget(targetGroup, targetBuild);

			if (result)
			{
				// Set the subtarget
				EditorUserBuildSettings.standaloneBuildSubtarget = targetSubtarget;

				// Force asset database refresh and reimport
				AssetDatabase.SaveAssets();
				AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

				/* Force script recompilation (non-blocking).
				 *
				 * Skipped in batch mode. SwitchActiveBuildTarget above is synchronous and
				 * already recompiles for the new target, and the ForceUpdate refresh settles
				 * the define symbols this was added to refresh. Queueing a further compile on
				 * top of that is actively harmful under -executeMethod: nothing runs the editor
				 * loop until the method returns, so that compile stays pending, and the CLI
				 * build that follows is rejected for running while scripts compile. That is
				 * what made every batch-mode build following a target switch fail. */
				if (!UnityEngine.Application.isBatchMode)
				{
					ForceEditorScriptRecompile();
				}

				UnityEngine.Debug.Log($"[BuildEnvironmentOptions] Build target switched to: {targetBuild}:{targetSubtarget}. Scripts will recompile automatically.");
			}
			else
			{
				UnityEngine.Debug.LogWarning($"[BuildEnvironmentOptions] Failed to switch to: {targetBuild}:{targetSubtarget}. Target module may not be installed.");
			}

			return result;
		}

		/// <summary>
		/// Environment variable that picks the server's IL2CPP code generation for one build: "size" (faster, smaller builds:
		/// full generic sharing) or "speed" (the default, see below). For measuring the trade-off without editing settings.
		/// </summary>
		internal const string ServerCodeGenerationVariable = "FISHMMO_SERVER_IL2CPP_CODEGEN";

		/// <summary>The server's code generation for <paramref name="value"/> of <see cref="ServerCodeGenerationVariable"/>; speed unless "size".</summary>
		internal static Il2CppCodeGeneration ServerCodeGeneration(string value) =>
			string.Equals(value?.Trim(), "size", System.StringComparison.OrdinalIgnoreCase) ? Il2CppCodeGeneration.OptimizeSize : Il2CppCodeGeneration.OptimizeSpeed;

		/// <summary>
		/// Environment variable that turns the incremental garbage collector back on for one server build: "on" builds the
		/// server incremental; anything else (or unset) builds it with the stop-the-world collector, the server default.
		/// </summary>
		/// <remarks>
		/// The incremental collector makes IL2CPP emit a write barrier for every managed reference stored to the heap,
		/// and that barrier is a shared, contended call on the job workers. Without it the server's main thread and tick
		/// are cheaper, and because the server allocates almost nothing per tick a collection is rare: measured at 1,000
		/// simulated players, one collection after load, shorter than the worst frame the incremental build showed.
		/// "on" is for measuring the other side. Client builds always build incremental.
		/// </remarks>
		internal const string ServerIncrementalGCVariable = "FISHMMO_SERVER_INCREMENTAL_GC";

		/// <summary>Whether the server builds with the incremental collector for <paramref name="value"/> of <see cref="ServerIncrementalGCVariable"/>; only for "on".</summary>
		public static bool ServerIncrementalGC(string value) =>
			string.Equals(value?.Trim(), "on", System.StringComparison.OrdinalIgnoreCase);

		/// <summary>
		/// Applies the dedicated-server scripting backend selected in the FishMMO Dashboard.
		/// </summary>
		/// <param name="useIl2Cpp">Whether the dedicated server should use IL2CPP; false uses Mono2x.</param>
		/// <returns>True if any PlayerSettings value was changed.</returns>
		internal static bool ApplyServerScriptingBackend(bool useIl2Cpp)
		{
			bool changed = false;
			ScriptingImplementation backend = useIl2Cpp
				? ScriptingImplementation.IL2CPP
				: ScriptingImplementation.Mono2x;

			if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Server) != backend)
			{
				PlayerSettings.SetScriptingBackend(NamedBuildTarget.Server, backend);
				changed = true;
			}

			if (useIl2Cpp)
			{
				if (PlayerSettings.GetIl2CppCompilerConfiguration(NamedBuildTarget.Server) != Il2CppCompilerConfiguration.Release)
				{
					PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Server, Il2CppCompilerConfiguration.Release);
					changed = true;
				}

				/* Speed, not size. OptimizeSize turns on full generic sharing: every value-type generic
				 * (Dictionary<long, int>, List<struct>, the per-character lookups) runs through one shared,
				 * runtime-invoked body. Profiled live, that shared dictionary code was the scene server's
				 * single largest cost with two big scenes loaded. A server's main thread is its capacity;
				 * a bigger binary and a longer IL2CPP build cost nothing that matters. */
				Il2CppCodeGeneration codeGeneration = ServerCodeGeneration(System.Environment.GetEnvironmentVariable(ServerCodeGenerationVariable));
				if (PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Server) != codeGeneration)
				{
					PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Server, codeGeneration);
					changed = true;
				}
			}

			if (changed)
			{
				AssetDatabase.SaveAssets();
			}

			return changed;
		}

		/// <summary>
		/// Gets whether scripts are currently compiling in the Unity Editor.
		/// </summary>
		/// <returns>True if scripts are compiling, false otherwise.</returns>
		public static bool IsCompiling()
		{
			return EditorApplication.isCompiling;
		}

		/// <summary>
		/// Forces the Unity Editor to recompile scripts by reimporting a script asset.
		/// </summary>
		private static void ForceEditorScriptRecompile()
		{
			string[] allScriptGuids = AssetDatabase.FindAssets("t:Script");
			if (allScriptGuids.Length > 0)
			{
				string scriptPath = AssetDatabase.GUIDToAssetPath(allScriptGuids[0]);
				if (System.IO.File.Exists(scriptPath))
				{
					UnityEngine.Debug.Log($"[BuildEnvironmentOptions] Forcing editor script recompile via: {scriptPath}");
					AssetDatabase.ImportAsset(scriptPath, ImportAssetOptions.ForceUpdate);
				}
				else
				{
					UnityEngine.Debug.LogWarning($"[BuildEnvironmentOptions] Found script GUID but file does not exist to reimport. Define symbols might not update as expected.");
				}
			}
			else
			{
				UnityEngine.Debug.LogWarning($"[BuildEnvironmentOptions] No script files found to force editor recompile. Define symbols might not update.");
			}
		}

		#endregion
	}
}