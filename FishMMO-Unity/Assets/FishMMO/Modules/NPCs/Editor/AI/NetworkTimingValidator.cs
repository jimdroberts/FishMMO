using System.Collections.Generic;
using System.Text;
using Nucleus.Integrations.Unity.Managers.Client;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Managers.NetworkLoop;
using Nucleus.Integrations.Unity.Managers.Server;
using Nucleus.Managers.NetworkLoop;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Checks that every scene's <see cref="UnityCoreManager"/> agrees on network timing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Every scene must use the same tick rate.</b> <see cref="UnityNetworkLoopManager.TickRate"/> is a
	/// per-scene serialized value that must be set identically on the client and on every server
	/// independently. This tool is what checks that they match.
	/// </para>
	/// <para>
	/// A mismatch shows only in its symptoms. The client simulates on a
	/// different timeline to the server, so every predicted input reconciles against a tick that
	/// means something else — movement rubber-bands, abilities fire at the wrong moment, and the
	/// symptoms look like network latency rather than a one-character config error. Editing the
	/// tick rate in one scene and forgetting the other three is an easy mistake to make and a very
	/// hard one to diagnose, so it is worth catching at edit time.
	/// </para>
	/// <para>
	/// Frame rate is deliberately <em>not</em> checked across scenes: client and server frame rates
	/// are independent by design and are expected to differ. The only frame-rate rule that matters
	/// is per-machine — it must be at least the tick rate — and that is checked here too.
	/// </para>
	/// </remarks>
	public static class NetworkTimingValidator
	{
		/// <summary>Log category.</summary>
		private const string LOG = "NetworkTimingValidator";

		/// <summary>
		/// One scene's network timing configuration.
		/// </summary>
		private struct TimingConfig
		{
			/// <summary>Scene asset path.</summary>
			public string ScenePath;

			/// <summary>The scene's configured tick rate.</summary>
			public uint TickRate;

			/// <summary>Whether the scene places a client manager, which caps the render frame rate (one the core adds keeps its default cap).</summary>
			public bool ClientChangesFrameRate;

			/// <summary>The client manager's frame rate cap.</summary>
			public ushort ClientFrameRate;

			/// <summary>Whether the scene places a server manager, which caps the frame rate (one the core adds keeps its default cap).</summary>
			public bool ServerChangesFrameRate;

			/// <summary>The server manager's frame rate cap.</summary>
			public ushort ServerFrameRate;
		}

		/// <summary>
		/// Reports any disagreement in network timing across the project's scenes.
		/// </summary>
		[DashboardTool(DashboardToolAttribute.Validate, "Validate Network Timing", Section = "Networking", Order = 2, Tooltip = "Reports any disagreement in network timing across the project scenes. Changes nothing.")]
		public static void ValidateNetworkTiming()
		{
			List<TimingConfig> configs = CollectConfigs();

			if (configs.Count == 0)
			{
				Debug.Log($"[{LOG}] No scenes with a UnityCoreManager were found.");
				return;
			}

			StringBuilder report = new StringBuilder();
			int problems = 0;

			// --- Every scene must agree on the tick rate. ---
			uint reference = configs[0].TickRate;
			for (int i = 1; i < configs.Count; ++i)
			{
				if (configs[i].TickRate != reference)
				{
					problems++;
					report.AppendLine(
						$"  Tick rate mismatch: '{configs[0].ScenePath}' is {reference} Hz but " +
						$"'{configs[i].ScenePath}' is {configs[i].TickRate} Hz. The client and server " +
						"will simulate on different timelines and prediction will silently misbehave.");
				}
			}

			// --- Each scene's own frame rate must clear its own tick rate. ---
			foreach (TimingConfig config in configs)
			{
				if (config.ClientChangesFrameRate && config.ClientFrameRate < config.TickRate)
				{
					problems++;
					report.AppendLine(
						$"  '{config.ScenePath}': ClientManager caps the frame rate at " +
						$"{config.ClientFrameRate} but the tick rate is {config.TickRate}. Ticks " +
						"cannot keep up with a frame rate below the tick rate.");
				}

				if (config.ServerChangesFrameRate && config.ServerFrameRate < config.TickRate)
				{
					problems++;
					report.AppendLine(
						$"  '{config.ScenePath}': ServerManager caps the frame rate at " +
						$"{config.ServerFrameRate} but the tick rate is {config.TickRate}.");
				}
			}

			StringBuilder summary = new StringBuilder();
			summary.AppendLine($"[{LOG}] Checked {configs.Count} scene(s). Tick rate: {reference} Hz.");
			foreach (TimingConfig config in configs)
			{
				summary.AppendLine(
					$"  {config.ScenePath}: tick {config.TickRate} Hz | " +
					$"client fps {(config.ClientChangesFrameRate ? config.ClientFrameRate.ToString() : "default")} | " +
					$"server fps {(config.ServerChangesFrameRate ? config.ServerFrameRate.ToString() : "default")}");
			}

			if (problems == 0)
			{
				Debug.Log(summary.ToString());
				return;
			}

			Debug.LogWarning(summary + "\n" + problems + " problem(s):\n" + report);
		}

		/// <summary>
		/// Loads every scene in the build-relevant set and reads its network timing.
		/// </summary>
		/// <returns>One entry per scene that has a UnityCoreManager.</returns>
		private static List<TimingConfig> CollectConfigs()
		{
			List<TimingConfig> configs = new List<TimingConfig>();

			foreach (string guid in AssetDatabase.FindAssets("t:Scene"))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);

				// Only project scenes; skip anything vendored under Plugins or Packages.
				if (!path.StartsWith("Assets/Scenes/", System.StringComparison.Ordinal))
				{
					continue;
				}

				Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
				try
				{
					if (TryReadConfig(scene, path, out TimingConfig config))
					{
						configs.Add(config);
					}
				}
				finally
				{
					EditorSceneManager.CloseScene(scene, removeScene: true);
				}
			}

			return configs;
		}

		/// <summary>
		/// Reads the network timing from a loaded scene.
		/// </summary>
		/// <param name="scene">The open scene.</param>
		/// <param name="path">The scene's asset path.</param>
		/// <param name="config">The configuration read.</param>
		/// <returns>True if the scene contains a UnityCoreManager.</returns>
		/// <remarks>
		/// A manager the scene does not place is added by the core manager as it wakes, with its defaults: a missing
		/// <see cref="UnityNetworkLoopManager"/> runs at <see cref="NetworkLoopManager.DefaultTickRate"/>, and a missing client
		/// or server manager keeps its default frame rate cap, which clears every tick rate the engine accepts.
		/// </remarks>
		private static bool TryReadConfig(Scene scene, string path, out TimingConfig config)
		{
			config = default;

			if (!scene.IsValid())
			{
				return false;
			}

			foreach (GameObject root in scene.GetRootGameObjects())
			{
				UnityCoreManager manager = root.GetComponentInChildren<UnityCoreManager>(includeInactive: true);
				if (manager == null)
				{
					continue;
				}

				UnityNetworkLoopManager networkLoopManager = manager.GetComponentInChildren<UnityNetworkLoopManager>(includeInactive: true);

				config.ScenePath = path;
				config.TickRate = networkLoopManager != null ? networkLoopManager.TickRate : NetworkLoopManager.DefaultTickRate;

				UnityClientManager clientManager = manager.GetComponentInChildren<UnityClientManager>(includeInactive: true);
				config.ClientChangesFrameRate = clientManager != null;
				config.ClientFrameRate = clientManager != null ? clientManager.GetMaximumFrameRate() : (ushort)0;

				UnityServerManager serverManager = manager.GetComponentInChildren<UnityServerManager>(includeInactive: true);
				config.ServerChangesFrameRate = serverManager != null;
				config.ServerFrameRate = serverManager != null ? serverManager.GetMaximumFrameRate() : (ushort)0;

				return true;
			}

			return false;
		}
	}
}
