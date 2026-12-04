#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared.CustomBuildTool.Core;

namespace FishMMO.Shared.CustomBuildTool.Execution
{
	/// <summary>
	/// Executes the Unity build process, including scene selection, build options, configuration copying, and result reporting.
	/// </summary>
	public class BuildExecutor : IBuildExecutor
	{
		/// <summary>
		/// The scripting define a bot client build adds (<see cref="CustomBuildType.BotClient"/>): the FishMMO.Bot
		/// assembly's define constraint, so no other player contains the bot.
		/// </summary>
		public const string BotClientDefine = "FISHMMO_BOT_CLIENT";

		/// <summary>
		/// Builds an executable with the specified parameters and handles all build steps, configuration, and error reporting.
		/// </summary>
		public void ExecuteBuild(string rootPath, string executableName, string[] bootstrapScenes, CustomBuildType customBuildType, BuildOptions buildOptions, StandaloneBuildSubtarget subTarget, BuildTarget buildTarget)
		{
			string tmpPath = rootPath;
			if (string.IsNullOrWhiteSpace(rootPath))
			{
				string defaultDirectory = Path.GetFullPath(Path.Combine(
					UnityEngine.Application.dataPath, "..", "..", "Builds",
					customBuildType == CustomBuildType.Server ? "Server" : customBuildType == CustomBuildType.BotClient ? "Bot" : "Client"));
				Directory.CreateDirectory(defaultDirectory);
				rootPath = EditorUtility.SaveFolderPanel("Pick a save directory", defaultDirectory, "");
				if (string.IsNullOrWhiteSpace(rootPath))
				{
					Log.Warning("BuildExecutor", "No build directory selected. Build cancelled.");
					return;
				}
			}

			if (string.IsNullOrWhiteSpace(executableName))
			{
				Log.Error("BuildExecutor", "Executable name is required. Build cancelled.");
				return;
			}

			BuildTargetGroup targetGroup = BuildPipeline.GetBuildTargetGroup(buildTarget);

			// The player gets the bootstrap scenes only. World scenes ship as Addressables (Scene_Shared) and are loaded
			// through AddressableSceneProcessor on the client and the scene server alike.
			string[] scenes = AppendLocalScenePaths(bootstrapScenes);

			string folderName = executableName;
			if (customBuildType == CustomBuildType.Server)
			{
				folderName = "FishMMO " + folderName;
			}
			if (string.IsNullOrEmpty(tmpPath))
			{
				folderName += GetBuildTargetShortName(buildTarget);
			}
			folderName = folderName.Trim();
			string buildPath = Path.Combine(rootPath, folderName);

			// Align EditorUserBuildSettings.development with this build request.
			// ClientSecurityBuildValidator gates TLS pins / secrets / hosts when
			// development is false. CustomBuildTool may pass BuildOptions.Development
			// and/or WorkingEnvironment=Development without flipping the EditorUser flag
			// (and WebGL Development intentionally omits BuildOptions.Development).
			// Without this sync, Development Dashboard builds still hit the production pin gate.
			bool previousDevelopment = EditorUserBuildSettings.development;
			bool isDevelopmentBuild =
				(buildOptions & BuildOptions.Development) != 0 ||
				WorkingEnvironmentOptions.GetWorkingEnvironmentState() == WorkingEnvironmentState.Development;

			try
			{
				EditorUserBuildSettings.development = isDevelopmentBuild;

				BuildPlayerOptions options = new BuildPlayerOptions()
				{
					locationPathName = Path.Combine(buildPath, GetPlayerFileName(executableName, buildTarget, customBuildType)),
					options = buildOptions,
					scenes = scenes,
					subtarget = (int)subTarget,
					target = buildTarget,
					targetGroup = targetGroup,
					// The bot client's code (the FishMMO.Bot assembly) compiles only with this define.
					extraScriptingDefines = customBuildType == CustomBuildType.BotClient ? new[] { BotClientDefine } : null,
				};

				BuildReport report = BuildPipeline.BuildPlayer(options);
				BuildSummary summary = report.summary;
				if (summary.result == BuildResult.Succeeded)
				{
					Log.Debug("BuildExecutor", $"Build Succeeded: {summary.totalSize} bytes {DateTime.UtcNow}");
					Log.Debug("BuildExecutor", $"Build Duration: {summary.totalTime}");
					Log.Debug("BuildExecutor", $"Scenes Included: {string.Join(", ", bootstrapScenes)}");
					Log.Debug("BuildExecutor", $"Build Target: {buildTarget}");
					Log.Debug("BuildExecutor", $"Build Subtarget: {subTarget}");
					Log.Debug("BuildExecutor", $"Development build (security gate skip): {isDevelopmentBuild}");
					LogBuildSteps(report);

					string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", ".."));
					string configurationPath = WorkingEnvironmentOptions.AppendEnvironmentToPath(Constants.Configuration.SetupDirectory);
					string setupRoot = Path.Combine(root, Constants.Configuration.SetupDirectory);
					CopyConfigurationFiles(buildTarget, customBuildType, Path.Combine(root, configurationPath), buildPath, setupRoot);
					CopyRemoteAddressablesToBuild(buildPath, executableName, buildTarget, customBuildType);
					CopyUpdaterToBuild(root, buildPath, buildTarget, customBuildType);
					WriteVersionFile(buildPath, buildTarget, customBuildType);
					CopyLicenseNotices(root, buildPath, buildTarget, customBuildType);

					if (buildTarget == BuildTarget.WebGL)
					{
						Log.Debug("BuildExecutor", "Please visit https://docs.unity3d.com/2022.3/Documentation/Manual/webgl-server-configuration-code-samples.html for further WebGL WebServer configuration.");
					}
				}
				else if (summary.result == BuildResult.Failed)
				{
					Log.Error("BuildExecutor", $"Build {report.summary.result}!");
					Log.Error("BuildExecutor", $"Total Errors: {summary.totalErrors}");
					Log.Error("BuildExecutor", $"Build Target: {buildTarget}");
					Log.Error("BuildExecutor", $"Build Subtarget: {subTarget}");
					LogBuildSteps(report);
				}
			}
			catch (Exception ex)
			{
				Log.Error("BuildExecutor", $"Exception during build: {ex.Message}");
				Log.Error("BuildExecutor", $"Stack trace: {ex.StackTrace}");
			}
			finally
			{
				EditorUserBuildSettings.development = previousDevelopment;
				Log.Debug("BuildExecutor", "Build finished.");
			}
		}

		/// <summary>
		/// Logs details about each build step in the build report.
		/// </summary>
		private void LogBuildSteps(BuildReport report)
		{
			Log.Debug("BuildExecutor", "Build Steps:");
			int i = 0;
			foreach (var step in report.steps)
			{
				Log.Debug("BuildExecutor", $"Step {i}: {step.name}, Duration: {step.duration}");
				if (step.messages.Length > 0)
				{
					foreach (var message in step.messages)
					{
						if (message.type == UnityEngine.LogType.Error)
						{
							Log.Error("BuildExecutor", $"Error in step {step.name}: {message.content}");
						}
						else if (message.type == UnityEngine.LogType.Warning)
						{
							Log.Warning("BuildExecutor", $"Warning in step {step.name}: {message.content}");
						}
						else
						{
							Log.Debug("BuildExecutor", $"Message in step {step.name}: {message.content}");
						}
					}
				}
				++i;
			}
		}

		/// <summary>
		/// Appends the local scenes, when the local directory is enabled, to the required bootstrap scenes.
		/// </summary>
		/// <remarks>
		/// World scenes are deliberately not in the player. Every world scene is an Addressables entry (Scene_Shared) and
		/// is loaded by AddressableSceneProcessor, so a copy in the player's scene list was never loaded: it only doubled
		/// the build. It also put every world, with its terrain arrays, biome atlases and backdrops, into data.unity3d
		/// (1.08 GB), which a WebGL player unpacks into its memory heap at startup, so the web client ran out of memory
		/// before the first frame.
		/// </remarks>
		private string[] AppendLocalScenePaths(string[] requiredPaths)
		{
			HashSet<string> allPaths = new HashSet<string>(requiredPaths);
			if (UnityEditor.EditorPrefs.GetBool("FishMMOEnableLocalDirectory"))
			{
				HashSet<string> localScenes = DirectoryExtensions.GetAllFiles(Constants.Configuration.LocalScenePath, ".unity");
				allPaths.UnionWith(localScenes);
			}
			return allPaths.ToArray();
		}

		/// <summary>
		/// Copies configuration files to the build output directory based on build type and target.
		/// </summary>
		private void CopyConfigurationFiles(BuildTarget buildTarget, CustomBuildType customBuildType, string configurationPath, string buildPath, string setupRoot)
		{
			switch (customBuildType)
			{
				case CustomBuildType.Server:
					FileUtil.ReplaceFile(Path.Combine(configurationPath, "LoginServer.cfg"), Path.Combine(buildPath, "LoginServer.cfg"));
					FileUtil.ReplaceFile(Path.Combine(configurationPath, "WorldServer.cfg"), Path.Combine(buildPath, "WorldServer.cfg"));
					FileUtil.ReplaceFile(Path.Combine(configurationPath, "SceneServer.cfg"), Path.Combine(buildPath, "SceneServer.cfg"));
					// Shared logging configuration from FishMMO-Setup.
					FileUtil.ReplaceFile(Path.Combine(setupRoot, "logging.json"), Path.Combine(buildPath, "logging.json"));
					break;
				case CustomBuildType.Client:
					if (buildTarget == BuildTarget.WebGL)
					{
						// WebGL-specific config copy logic if needed
					}
					break;
				default: break;
			}
			// The servers' database settings: a server build's only. A bot client has no database.
			if (customBuildType == CustomBuildType.Server)
			{
				FileUtil.ReplaceFile(Path.Combine(configurationPath, "appsettings.json"), Path.Combine(buildPath, "appsettings.json"));
			}
		}

		/// <summary>
		/// Copies remote addressable bundles from the project-level ServerData directory
		/// into the built player's StreamingAssets so the server can load them via file://.
		/// Only executes for server builds where DynamicAddressableLoadPathSystem expects
		/// bundles at StreamingAssets/ServerData/[BuildTarget]/.
		/// </summary>
		/// <param name="buildPath">The root build output path.</param>
		/// <param name="executableName">The executable name (used to derive the _Data folder).</param>
		/// <param name="buildTarget">The active build target (e.g. StandaloneLinux64).</param>
		/// <param name="customBuildType">The build type — only server builds need the copy.</param>
		private void CopyRemoteAddressablesToBuild(string buildPath, string executableName, BuildTarget buildTarget, CustomBuildType customBuildType)
		{
			if (customBuildType != CustomBuildType.Server)
			{
				return;
			}

			string buildTargetName = buildTarget.ToString();
			string serverDataSource = Path.Combine(Directory.GetCurrentDirectory(), "ServerData", buildTargetName);

			if (!Directory.Exists(serverDataSource))
			{
				Log.Debug("BuildExecutor", $"No ServerData directory at '{serverDataSource}'. Remote addressable copy skipped.");
				return;
			}

			// Standalone builds place data in <buildPath>/<execName>_Data/StreamingAssets/
			string dataFolderName = executableName + "_Data";
			string streamingAssetsDest = Path.Combine(buildPath, dataFolderName, "StreamingAssets", "ServerData", buildTargetName);

			try
			{
				CopyDirectoryRecursive(serverDataSource, streamingAssetsDest);
				Log.Info("BuildExecutor", $"Copied remote addressable bundles from '{serverDataSource}' to '{streamingAssetsDest}'.");
			}
			catch (Exception ex)
			{
				Log.Error("BuildExecutor", $"Failed to copy remote addressable bundles: {ex.Message}");
			}
		}

		/// <summary>
		/// The file name the player is written under inside the build folder.
		/// </summary>
		/// <remarks>
		/// <para>A Linux client is <c>&lt;name&gt;</c> with no extension, the name
		/// <c>Constants.Configuration.ClientExecutable</c> gives it on Linux. The launcher hands
		/// that name to the Updater, which restarts the game with it after a patch; a Linux client
		/// written as <c>&lt;name&gt;.exe</c> applied the patch and then failed to start.</para>
		/// <para>Everything else keeps <c>&lt;name&gt;.exe</c>. On Windows that is the real name.
		/// A Linux server stays <c>GameServer.exe</c> because the AppHealthMonitor and installer
		/// configuration name it so, and for WebGL the path is the output folder that the deploy
		/// and WebGL server configuration point at.</para>
		/// </remarks>
		/// <param name="executableName">The executable name without extension.</param>
		/// <param name="buildTarget">The target being built (not the editor's active target).</param>
		/// <param name="customBuildType">Client or server.</param>
		/// <returns>The file name to pass as the player's location.</returns>
		internal static string GetPlayerFileName(string executableName, BuildTarget buildTarget, CustomBuildType customBuildType)
		{
			if ((customBuildType == CustomBuildType.Client || customBuildType == CustomBuildType.BotClient) &&
				buildTarget == BuildTarget.StandaloneLinux64)
			{
				return executableName;
			}
			return executableName + ".exe";
		}

		/// <summary>
		/// Writes <c>version.txt</c> (the project's <see cref="VersionConfig.FullVersion"/>) into the root
		/// of a standalone client build.
		/// </summary>
		/// <remarks>
		/// The patch generator reads each client folder's version from this file and refuses a folder
		/// without one, so a build without it cannot be patched from or to. The client itself takes its
		/// version from the VersionConfig asset, so this file only has to agree with the build it sits in.
		/// It is then a patched file like any other and moves to the new version with the update.
		/// Skipped for server and WebGL builds, which are deployed, not patched.
		/// </remarks>
		/// <param name="buildPath">The root build output path.</param>
		/// <param name="buildTarget">The target being built.</param>
		/// <param name="customBuildType">Only standalone clients get the file.</param>
		private static void WriteVersionFile(string buildPath, BuildTarget buildTarget, CustomBuildType customBuildType)
		{
			if (customBuildType != CustomBuildType.Client || buildTarget == BuildTarget.WebGL)
			{
				return;
			}

			VersionConfig config = VersionConfig.FindProjectAsset(out int assetCount);
			if (config == null)
			{
				Log.Error("BuildExecutor", "No VersionConfig asset was found, so version.txt was not written. Patches cannot be generated for this build.");
				return;
			}
			if (assetCount > 1)
			{
				Log.Warning("BuildExecutor", $"{assetCount} VersionConfig assets exist; version.txt uses '{AssetDatabase.GetAssetPath(config)}'.");
			}

			try
			{
				string versionPath = Path.Combine(buildPath, "version.txt");
				File.WriteAllText(versionPath, config.FullVersion);
				Log.Info("BuildExecutor", $"Wrote version.txt ({config.FullVersion}) to '{buildPath}'.");
			}
			catch (Exception ex)
			{
				Log.Error("BuildExecutor", $"Failed to write version.txt: {ex.Message}. Patches cannot be generated for this build.");
			}
		}

		/// <summary>The FishMMO licence's file name in a build: the repository's <c>LICENSE</c>, with an extension players' systems open.</summary>
		private const string LicenseFileName = "LICENSE.txt";

		/// <summary>The product's third-party notices' file name in a build.</summary>
		private const string NoticesFileName = "THIRD-PARTY-NOTICES.txt";

		/// <summary>The Updater's own notices beside the client: names that cannot clash with the client's.</summary>
		private const string UpdaterNoticesFileName = "Updater-THIRD-PARTY-NOTICES.txt";
		private const string UpdaterRuntimeLicenseFileName = "Updater-dotnet-LICENSE.txt";
		private const string UpdaterRuntimeNoticesFileName = "Updater-dotnet-THIRD-PARTY-NOTICES.txt";

		/// <summary>
		/// Copies FishMMO's licence and the product's third-party notices into the root of a build.
		/// </summary>
		/// <remarks>
		/// <para>The notices are generated into <c>Licenses/</c> at the repository root by
		/// <c>Licenses/generate_notices.py</c> from <c>Licenses/components.json</c>: one file per
		/// product, because the client, the servers and the browser build carry different
		/// components. Standalone builds get theirs as <see cref="NoticesFileName"/> next to the
		/// executable.</para>
		/// <para>A WebGL build gets its notices from the WebGL template, which holds a generated
		/// copy, so here it only gets the licence, and a warning if the template's copy did not
		/// arrive.</para>
		/// <para>A missing source is an error in the log, not a failed build: the build itself is
		/// sound, but it must not be distributed until the notices are in it.</para>
		/// </remarks>
		/// <param name="root">The FishMMO repository root (parent of the Unity project).</param>
		/// <param name="buildPath">The root build output path.</param>
		/// <param name="buildTarget">The target being built.</param>
		/// <param name="customBuildType">Client or server.</param>
		private static void CopyLicenseNotices(string root, string buildPath, BuildTarget buildTarget, CustomBuildType customBuildType)
		{
			if (buildTarget == BuildTarget.WebGL)
			{
				/* The web root is the folder holding index.html, which Unity writes one level below
				 * the build path (<build>/<product>.exe/). That is the folder the deploy publishes and
				 * where the template's notices land, so the licence goes beside them; written to the
				 * build path it was never served, and the check below reported a missing notices file
				 * that was in fact present. */
				string webRoot = File.Exists(Path.Combine(buildPath, "index.html"))
					? buildPath
					: Directory.GetDirectories(buildPath).FirstOrDefault(d => File.Exists(Path.Combine(d, "index.html"))) ?? buildPath;
				CopyNoticeFile(Path.Combine(root, "LICENSE"), Path.Combine(webRoot, LicenseFileName));
				if (!File.Exists(Path.Combine(webRoot, NoticesFileName)))
				{
					Log.Error("BuildExecutor", $"The WebGL build has no {NoticesFileName}. It comes from the FishMMO WebGL template; " +
						"check the build used that template, then run 'python3 Licenses/generate_notices.py'. Do not deploy this build without it.");
				}
				return;
			}

			CopyNoticeFile(Path.Combine(root, "LICENSE"), Path.Combine(buildPath, LicenseFileName));

			string product = customBuildType == CustomBuildType.Server ? "Server" : "Client";
			CopyNoticeFile(Path.Combine(root, "Licenses", $"THIRD-PARTY-NOTICES-{product}.txt"), Path.Combine(buildPath, NoticesFileName));
		}

		/// <summary>
		/// Makes sure a client build carries the Updater's notices, whichever way the Updater was published.
		/// </summary>
		/// <remarks>
		/// <c>FishMMO-Patcher/publish-updater.sh</c> (and <c>.ps1</c>) put these files into each
		/// publish folder, and <see cref="CopyUpdaterFiles"/> carries them over. A publish made by
		/// <see cref="TryPublishUpdater"/> or by hand has none, so they are filled in here: the
		/// Updater's notices from <c>Licenses/</c>, and the .NET runtime's licence and notices from
		/// the runtime pack the Updater project restored (read from its <c>project.assets.json</c>).
		/// </remarks>
		/// <param name="root">The FishMMO repository root.</param>
		/// <param name="updaterProject">The Updater project folder.</param>
		/// <param name="sourceDirectory">The per-RID publish folder that was copied (<c>.../&lt;rid&gt;/publish</c>).</param>
		/// <param name="buildPath">The root build output path.</param>
		private static void EnsureUpdaterNotices(string root, string updaterProject, string sourceDirectory, string buildPath)
		{
			string notices = Path.Combine(buildPath, UpdaterNoticesFileName);
			if (!File.Exists(notices))
			{
				CopyNoticeFile(Path.Combine(root, "Licenses", "THIRD-PARTY-NOTICES-Updater.txt"), notices);
			}

			string runtimeLicense = Path.Combine(buildPath, UpdaterRuntimeLicenseFileName);
			string runtimeNotices = Path.Combine(buildPath, UpdaterRuntimeNoticesFileName);
			if (File.Exists(runtimeLicense) && File.Exists(runtimeNotices))
			{
				return;
			}

			string runtimeIdentifier = Path.GetFileName(Path.GetDirectoryName(sourceDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
			string runtimePack = FindRuntimePackDirectory(Path.Combine(updaterProject, "obj", "project.assets.json"), runtimeIdentifier);
			if (runtimePack == null)
			{
				Log.Error("BuildExecutor", $"The .NET runtime pack for '{runtimeIdentifier}' was not found, so {UpdaterRuntimeLicenseFileName} and " +
					$"{UpdaterRuntimeNoticesFileName} are missing from the build. Publish the Updater with FishMMO-Patcher/publish-updater.sh " +
					"(or .ps1), which adds them, before distributing this build.");
				return;
			}
			CopyNoticeFile(Path.Combine(runtimePack, "LICENSE.TXT"), runtimeLicense);
			CopyNoticeFile(Path.Combine(runtimePack, "THIRD-PARTY-NOTICES.TXT"), runtimeNotices);
		}

		/// <summary>
		/// The folder of the <c>Microsoft.NETCore.App.Runtime.&lt;rid&gt;</c> pack a restore resolved,
		/// or null when the assets file does not name one or the folder is not on disk.
		/// </summary>
		/// <param name="assetsFile">The project's <c>obj/project.assets.json</c>.</param>
		/// <param name="runtimeIdentifier">The RID the Updater was published for.</param>
		private static string FindRuntimePackDirectory(string assetsFile, string runtimeIdentifier)
		{
			if (string.IsNullOrEmpty(runtimeIdentifier) || !File.Exists(assetsFile))
			{
				return null;
			}
			try
			{
				string json = File.ReadAllText(assetsFile);
				System.Text.RegularExpressions.Match packages = System.Text.RegularExpressions.Regex.Match(json, "\"packagesPath\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
				string packName = "Microsoft.NETCore.App.Runtime." + runtimeIdentifier;
				System.Text.RegularExpressions.Match version = System.Text.RegularExpressions.Regex.Match(json,
					"\"name\"\\s*:\\s*\"" + System.Text.RegularExpressions.Regex.Escape(packName) + "\"\\s*,\\s*\"version\"\\s*:\\s*\"\\[([^,\\]]+)");
				if (!packages.Success || !version.Success)
				{
					return null;
				}
				string packagesPath = packages.Groups[1].Value.Replace("\\\\", "\\");
				string directory = Path.Combine(packagesPath, packName.ToLowerInvariant(), version.Groups[1].Value.Trim());
				return Directory.Exists(directory) ? directory : null;
			}
			catch (Exception ex)
			{
				Log.Warning("BuildExecutor", $"Could not read '{assetsFile}': {ex.Message}");
				return null;
			}
		}

		/// <summary>Copies one licence or notice file, logging an error when the source is missing.</summary>
		private static void CopyNoticeFile(string source, string destination)
		{
			if (!File.Exists(source))
			{
				Log.Error("BuildExecutor", $"'{source}' was not found, so '{Path.GetFileName(destination)}' is missing from the build. " +
					"Run 'python3 Licenses/generate_notices.py' and rebuild before distributing it.");
				return;
			}
			try
			{
				File.Copy(source, destination, true);
				Log.Info("BuildExecutor", $"Copied '{Path.GetFileName(source)}' to '{destination}'.");
			}
			catch (Exception ex)
			{
				Log.Error("BuildExecutor", $"Failed to copy '{source}' to '{destination}': {ex.Message}. Do not distribute the build without it.");
			}
		}

		/// <summary>
		/// Copies the standalone Updater executable into a standalone client build,
		/// publishing it for the target platform first if that has not already been done.
		/// </summary>
		/// <remarks>
		/// <para>The launcher resolves the updater as
		/// <c>Constants.GetWorkingDirectory()/Constants.Configuration.UpdaterExecutable</c>
		/// — the install root. Without this copy that file never exists in a shipped build,
		/// so every attempt to apply a patch fails with "Updater executable not found" and
		/// the player is stuck on a version they cannot update away from.</para>
		/// <para>Skipped for server and WebGL builds: servers are deployed, not patched,
		/// and the browser sandbox cannot spawn a child process.</para>
		/// </remarks>
		/// <param name="root">The FishMMO repository root (parent of the Unity project).</param>
		/// <param name="buildPath">The root build output path.</param>
		/// <param name="buildTarget">The active build target.</param>
		/// <param name="customBuildType">The build type — only standalone clients need the updater.</param>
		private void CopyUpdaterToBuild(string root, string buildPath, BuildTarget buildTarget, CustomBuildType customBuildType)
		{
			if (customBuildType != CustomBuildType.Client || buildTarget == BuildTarget.WebGL)
			{
				return;
			}

			string updaterProject = Path.Combine(root, "FishMMO-Patcher", "Updater");
			string projectFile = Path.Combine(updaterProject, "Updater.csproj");
			if (!File.Exists(projectFile))
			{
				Log.Error("BuildExecutor",
					$"The Updater project was not found at '{projectFile}'. The client will NOT be able to apply patches.");
				return;
			}

			/* Derive the executable name from the build target rather than from
			 * Constants.Configuration.UpdaterExecutable. That constant is resolved by the
			 * UNITY_STANDALONE_* defines active when this editor assembly was compiled —
			 * i.e. the editor's current build target, which is not necessarily the target
			 * being built here. Getting this wrong copies a Linux apphost into a Windows
			 * build (or vice versa) and the mismatch only surfaces when a player tries to
			 * patch. */
			bool targetIsWindows = buildTarget == BuildTarget.StandaloneWindows ||
								   buildTarget == BuildTarget.StandaloneWindows64;
			string executableName = targetIsWindows ? "Updater.exe" : "Updater";

			string[] runtimeIdentifiers = GetRuntimeIdentifiers(buildTarget);
			if (runtimeIdentifiers.Length == 0)
			{
				Log.Error("BuildExecutor",
					$"No .NET runtime identifier is known for build target '{buildTarget}', so the Updater cannot be " +
					"published for it. The client will NOT be able to apply patches.");
				return;
			}

			/* Only ever accept a per-RID publish directory.
			 *
			 * The RID-less output (Builds/Updater/<config>/net8.0[/publish]) carries a native apphost
			 * built for whatever machine produced it. Accepting it as a fallback is how a
			 * Linux editor host ends up shipping its own apphost inside a macOS client, or
			 * an Arch host ships an 'arch-x64' apphost that only resolves against a locally
			 * installed runtime. Both look like a successful build and fail on the player's
			 * machine, at the one moment the client has already shut itself down. A
			 * RID-tagged directory is the only output whose target platform is knowable. */
			string sourceDirectory = FindUpdaterPublishDirectory(updaterProject, runtimeIdentifiers, executableName);

			// Publish on demand when nothing usable is present, or when the Updater sources
			// have moved on since the last publish — a client that ships a stale updater is
			// the same class of bug as one that ships none, just harder to spot.
			if (sourceDirectory == null || IsUpdaterPublishStale(updaterProject, sourceDirectory, executableName))
			{
				string reason = sourceDirectory == null ? "no publish output was found" : "the publish output is older than the Updater sources";
				Log.Info("BuildExecutor", $"Publishing the Updater for '{runtimeIdentifiers[0]}' ({reason}).");

				if (TryPublishUpdater(projectFile, runtimeIdentifiers[0]))
				{
					sourceDirectory = FindUpdaterPublishDirectory(updaterProject, runtimeIdentifiers, executableName)
									  ?? sourceDirectory;
				}
				else if (sourceDirectory != null)
				{
					// Publishing failed but a previous output is still on disk. Shipping the
					// stale one beats shipping nothing — a client with no updater cannot patch
					// at all — but it must not pass silently, because the updater that ends up
					// in this build is not the one in the working tree.
					Log.Warning("BuildExecutor",
						$"Publishing the Updater failed; falling back to the existing output in '{sourceDirectory}'. " +
						"It may not match the current Updater sources.");
				}
			}

			if (sourceDirectory == null)
			{
				Log.Error("BuildExecutor",
					$"No Updater build output containing '{executableName}' was found for {buildTarget}, and publishing one failed. " +
					"The client will NOT be able to apply patches. Publish it manually with: " +
					$"dotnet publish -c Release -r {runtimeIdentifiers[0]} FishMMO-Patcher/Updater/Updater.csproj " +
					"(or run FishMMO-Patcher/publish-updater.sh).");
				return;
			}

			try
			{
				int copiedCount = CopyUpdaterFiles(sourceDirectory, buildPath);
				Log.Info("BuildExecutor", $"Copied Updater ({copiedCount} file(s), '{executableName}') from '{sourceDirectory}' to '{buildPath}'.");
				EnsureUpdaterNotices(root, updaterProject, sourceDirectory, buildPath);

				// Mark the updater executable runnable. File.Copy does not preserve the
				// executable bit, and a non-executable updater fails at launch with a
				// permission error the player cannot act on. Only meaningful when the
				// editor host itself is Unix.
				if (!targetIsWindows &&
					(UnityEngine.Application.platform == UnityEngine.RuntimePlatform.LinuxEditor ||
					 UnityEngine.Application.platform == UnityEngine.RuntimePlatform.OSXEditor))
				{
					TrySetExecutableBit(Path.Combine(buildPath, executableName));
				}
			}
			catch (Exception ex)
			{
				Log.Error("BuildExecutor", $"Failed to copy the Updater into the build: {ex.Message}. The client will NOT be able to apply patches.");
			}
		}

		/// <summary>
		/// Returns the first per-RID publish directory that actually contains
		/// <paramref name="executableName"/>, or null when there is none.
		/// </summary>
		/// <remarks>
		/// Release is preferred over Debug, and the RIDs are tried in the order
		/// <see cref="GetRuntimeIdentifiers"/> returns them (most likely first).
		/// </remarks>
		private static string FindUpdaterPublishDirectory(string updaterProject, string[] runtimeIdentifiers, string executableName)
		{
			string binRoot = Path.GetFullPath(Path.Combine(updaterProject, "..", "..", "Builds", "Updater"));

			foreach (string configuration in new[] { "Release", "Debug" })
			{
				string frameworkDir = Path.Combine(binRoot, configuration, "net8.0");
				foreach (string rid in runtimeIdentifiers)
				{
					// publish/ first: that is the self-contained single-file output the
					// updater ships as. The sibling build directory is accepted as a
					// fallback because it is still RID-correct, just framework-dependent.
					foreach (string candidate in new[]
					{
						Path.Combine(frameworkDir, rid, "publish"),
						Path.Combine(frameworkDir, rid),
					})
					{
						if (File.Exists(Path.Combine(candidate, executableName)))
						{
							return candidate;
						}
					}
				}
			}
			return null;
		}

		/// <summary>
		/// True when any Updater source file is newer than the published executable.
		/// </summary>
		/// <remarks>
		/// Deliberately coarse — a timestamp comparison, not a real dependency graph. Its
		/// job is to catch the common case of editing the Updater and then building a
		/// client without republishing; MSBuild does the accurate incremental work once we
		/// decide to invoke it. Errors resolve to "not stale" so an unreadable directory
		/// cannot wedge the build in a publish loop.
		/// </remarks>
		private static bool IsUpdaterPublishStale(string updaterProject, string publishDirectory, string executableName)
		{
			try
			{
				DateTime publishedAt = File.GetLastWriteTimeUtc(Path.Combine(publishDirectory, executableName));

				foreach (string sourceFile in Directory.EnumerateFiles(updaterProject, "*.*", SearchOption.AllDirectories))
				{
					// bin/ and obj/ are outputs, not sources; including them would compare
					// the publish output against itself.
					string relative = sourceFile.Substring(updaterProject.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
					if (relative.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
						relative.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					string extension = Path.GetExtension(sourceFile);
					if (!extension.Equals(".cs", StringComparison.OrdinalIgnoreCase) &&
						!extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					if (File.GetLastWriteTimeUtc(sourceFile) > publishedAt)
					{
						return true;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warning("BuildExecutor", $"Could not determine whether the published Updater is up to date: {ex.Message}. Using the existing publish output.");
			}
			return false;
		}

		/// <summary>
		/// Runs <c>dotnet publish</c> for the Updater against a single runtime identifier.
		/// </summary>
		/// <remarks>
		/// Self-contained, single-file and compression settings all live in Updater.csproj
		/// under a <c>RuntimeIdentifier != ''</c> condition, so passing <c>-r</c> is enough
		/// to get the shipping shape and there is no second copy of those settings to drift.
		/// </remarks>
		/// <returns>True when publish exited 0.</returns>
		private static bool TryPublishUpdater(string projectFile, string runtimeIdentifier)
		{
			try
			{
				System.Diagnostics.ProcessStartInfo startInfo = new System.Diagnostics.ProcessStartInfo("dotnet")
				{
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					CreateNoWindow = true,
					WorkingDirectory = Path.GetDirectoryName(projectFile),
				};
				startInfo.ArgumentList.Add("publish");
				startInfo.ArgumentList.Add(projectFile);
				startInfo.ArgumentList.Add("-c");
				startInfo.ArgumentList.Add("Release");
				startInfo.ArgumentList.Add("-r");
				startInfo.ArgumentList.Add(runtimeIdentifier);
				startInfo.ArgumentList.Add("--nologo");

				using (System.Diagnostics.Process publish = System.Diagnostics.Process.Start(startInfo))
				{
					if (publish == null)
					{
						Log.Error("BuildExecutor", "Could not start 'dotnet publish' for the Updater.");
						return false;
					}

					/* Read both pipes to completion before waiting on the process. A publish
					 * writes more than a pipe buffer holds, and a process blocked writing to
					 * a full pipe never exits — waiting first would deadlock the editor. */
					string standardOutput = publish.StandardOutput.ReadToEnd();
					string standardError = publish.StandardError.ReadToEnd();

					const int PublishTimeoutMs = 300000;
					if (!publish.WaitForExit(PublishTimeoutMs))
					{
						Log.Error("BuildExecutor", $"'dotnet publish' for the Updater did not finish within {PublishTimeoutMs / 1000}s; giving up.");
						try { publish.Kill(); } catch { /* already gone */ }
						return false;
					}

					if (publish.ExitCode != 0)
					{
						Log.Error("BuildExecutor",
							$"'dotnet publish -r {runtimeIdentifier}' failed with exit code {publish.ExitCode}.\n{standardOutput}\n{standardError}");
						return false;
					}

					Log.Debug("BuildExecutor", $"Published the Updater for '{runtimeIdentifier}'.\n{standardOutput}");
					return true;
				}
			}
			catch (Exception ex)
			{
				// Most often: dotnet is not on PATH. Unity launched from a desktop shell
				// does not always inherit the shell's PATH, so this is a normal-enough
				// outcome to explain rather than just report.
				Log.Error("BuildExecutor",
					$"Could not run 'dotnet publish' for the Updater: {ex.Message}. " +
					"Ensure the .NET 8 SDK is installed and 'dotnet' is on the PATH Unity was launched with, " +
					"or publish it ahead of time with FishMMO-Patcher/publish-updater.sh.");
				return false;
			}
		}

		/// <summary>
		/// Copies the Updater publish output into the build root, skipping debug symbols.
		/// </summary>
		/// <remarks>
		/// The updater ships as a self-contained single file, but the framework-dependent
		/// fallback needs its managed dependencies and runtime config alongside it, so the
		/// whole directory is copied rather than just the executable. <c>.pdb</c> files are
		/// excluded: they are build artefacts of no use to a player, and every byte here is
		/// also a byte the patch generator has to diff.
		/// </remarks>
		/// <returns>The number of files copied.</returns>
		private static int CopyUpdaterFiles(string sourceDirectory, string destinationDirectory)
		{
			Directory.CreateDirectory(destinationDirectory);

			int copiedCount = 0;
			foreach (string filePath in Directory.GetFiles(sourceDirectory))
			{
				if (Path.GetExtension(filePath).Equals(".pdb", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				File.Copy(filePath, Path.Combine(destinationDirectory, Path.GetFileName(filePath)), true);
				++copiedCount;
			}

			foreach (string subDirectory in Directory.GetDirectories(sourceDirectory))
			{
				copiedCount += CopyUpdaterFiles(subDirectory, Path.Combine(destinationDirectory, Path.GetFileName(subDirectory)));
			}
			return copiedCount;
		}

		/// <summary>
		/// Returns the .NET runtime identifiers that match a Unity standalone build target,
		/// most likely first. Used to locate — or publish — a per-RID Updater output.
		/// </summary>
		/// <remarks>
		/// Portable RIDs only. A distro-specific RID (an Arch/CachyOS SDK reports its own
		/// as <c>arch-x64</c>) has no runtime pack on nuget.org and would pin the output to
		/// that distro; <c>linux-x64</c> runs on Arch and every other glibc distro because
		/// it is not distro-specific. Every RID listed here is declared in Updater.csproj.
		/// </remarks>
		private static string[] GetRuntimeIdentifiers(BuildTarget buildTarget)
		{
			switch (buildTarget)
			{
				case BuildTarget.StandaloneWindows64:
					return new[] { "win-x64" };
				case BuildTarget.StandaloneWindows:
					return new[] { "win-x86", "win-x64" };
				case BuildTarget.StandaloneLinux64:
					return new[] { "linux-x64" };
				case BuildTarget.StandaloneOSX:
					// Unity's macOS player is a universal binary; the updater is not, so the
					// architecture the editor host runs on is the best available guess at the
					// one the build is meant for.
					return UnityEngine.SystemInfo.processorType.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0
						? new[] { "osx-arm64", "osx-x64" }
						: new[] { "osx-x64", "osx-arm64" };
				default:
					return Array.Empty<string>();
			}
		}

		/// <summary>
		/// Best-effort <c>chmod +x</c> on a copied executable. Failures are logged, not thrown.
		/// </summary>
		private static void TrySetExecutableBit(string filePath)
		{
			if (!File.Exists(filePath))
			{
				return;
			}
			try
			{
				using (System.Diagnostics.Process chmod = System.Diagnostics.Process.Start(
					new System.Diagnostics.ProcessStartInfo("chmod", $"+x \"{filePath}\"")
					{
						UseShellExecute = false,
						CreateNoWindow = true,
					}))
				{
					chmod?.WaitForExit(5000);
				}
			}
			catch (Exception ex)
			{
				Log.Warning("BuildExecutor", $"Could not mark '{filePath}' executable: {ex.Message}. Run 'chmod +x' on it manually before distributing.");
			}
		}

		/// <summary>
		/// Recursively copies all files and subdirectories from source to destination.
		/// Creates the destination directory if it does not exist.
		/// </summary>
		/// <param name="sourceDir">The source directory path.</param>
		/// <param name="destDir">The destination directory path.</param>
		private static void CopyDirectoryRecursive(string sourceDir, string destDir)
		{
			Directory.CreateDirectory(destDir);

			foreach (string filePath in Directory.GetFiles(sourceDir))
			{
				string fileName = Path.GetFileName(filePath);
				string destFile = Path.Combine(destDir, fileName);
				File.Copy(filePath, destFile, true);
			}

			foreach (string subDir in Directory.GetDirectories(sourceDir))
			{
				string dirName = Path.GetFileName(subDir);
				CopyDirectoryRecursive(subDir, Path.Combine(destDir, dirName));
			}
		}

		/// <summary>
		/// Returns a short name string for the given build target.
		/// </summary>
		private string GetBuildTargetShortName(BuildTarget target)
		{
			switch (target)
			{
				case BuildTarget.StandaloneWindows:
					return " Windows(x86)";
				case BuildTarget.StandaloneWindows64:
					return " Windows";
				case BuildTarget.StandaloneLinux64:
					return " Linux";
				case BuildTarget.WebGL:
					return " WebGL";
				default:
					return "";
			}
		}
	}
}
#endif
