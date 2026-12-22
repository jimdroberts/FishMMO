using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FishMMO.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace FishMMO.Client.Editor
{
	/// <summary>
	/// Renders the network statistics overlay, driven by realistic fabricated traffic, to PNGs
	/// outside the project: a client in a busy scene, a client that has not connected yet, and the
	/// tooltips of its two rows.
	/// </summary>
	/// <remarks>
	/// <para><b>Invocation.</b> Batch mode with a graphics device and without <c>-quit</c>: the
	/// capture needs editor frames to elapse, so this runs as an <c>EditorApplication.update</c>
	/// state machine and exits the editor itself (see <see cref="UITKPanelValidator.RenderPreviews"/>
	/// for why a plain loop renders blank images):</para>
	/// <code>
	/// xvfb-run -a -s "-screen 0 1600x1000x24" &lt;Unity&gt; -batchmode -projectPath &lt;FishMMO-Unity&gt; \
	///   -executeMethod FishMMO.Client.Editor.NetworkStatsRender.Render \
	///   -netstatsOut &lt;checkout&gt;/PanelRenders/NetworkStats -logFile /tmp/netstats-render.log
	/// </code>
	/// <para><b>Output.</b> The directory comes from <c>-netstatsOut &lt;dir&gt;</c>, else the
	/// <c>FISHMMO_NETSTATS_RENDER_DIR</c> environment variable, else
	/// <c>&lt;repo&gt;/PanelRenders/NetworkStats</c>. A directory inside the project's Assets folder
	/// is refused: Unity would import every PNG and write a .meta beside it. Each capture writes a
	/// full 16:9 frame (<c>&lt;name&gt;.png</c>) and a crop of the drawn content
	/// (<c>&lt;name&gt;-crop.png</c>), both at twice the reference resolution.</para>
	/// <para><b>What is real and what is fabricated.</b> The panel, its stylesheet, the sampler,
	/// every formatting rule and the tooltip renderer are the shipped ones. Only the snapshots are
	/// made up, shaped like the traffic of a client in a crowded town. A browser client is not
	/// rendered separately: the overlay shows its traffic and its link the same way.
	/// The player's configuration is not touched: a scratch store is swapped in for the run and
	/// the original put back.</para>
	/// </remarks>
	public static class NetworkStatsRender
	{
		/// <summary>Command-line switch naming the output directory.</summary>
		public const string OutputArgument = "-netstatsOut";

		/// <summary>Environment variable naming the output directory.</summary>
		public const string OutputEnvironmentVariable = "FISHMMO_NETSTATS_RENDER_DIR";

		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const string PanelUxmlPath = "Assets/FishMMO/Client/GUI/Shared/NetworkStats/UINetworkStats.uxml";
		private const string TooltipUxmlPath = "Assets/FishMMO/Client/GUI/Shared/Tooltip/UITooltip.uxml";

		/// <summary>Twice the 1200-unit reference width, at 16:9, so text is legible when cropped.</summary>
		private const int CaptureWidth = 2400;
		private const int CaptureHeight = 1350;

		/// <summary>
		/// A muted ground colour standing in for the world behind the overlay, so its translucency
		/// shows. The crop reads it back from the texture rather than trusting this value.
		/// </summary>
		private static readonly Color Ground = new Color(0.20f, 0.25f, 0.21f, 1.0f);

		/// <summary>Editor frames to let a mounted capture lay out and repaint before reading it.</summary>
		private const int SettleFrames = 12;

		/// <summary>Pixels of ground kept around the drawn content in a crop.</summary>
		private const int CropPadding = 16;

		private enum Scenario
		{
			DesktopBusy,
			DesktopNotConnected,
		}

		private sealed class Capture
		{
			public string Name;
			public Scenario Scenario;
			/// <summary>When set, the tooltip for this row is drawn beside the overlay.</summary>
			public NetworkStatsRow? Tooltip;
		}

		private sealed class Mounted
		{
			public Capture Capture;
			public GameObject Host;
			public UITKNetworkStats Panel;
			public GameObject TooltipHost;
			public PanelSettings Settings;
			public RenderTexture Texture;
		}

		private static readonly Capture[] Captures =
		{
			new Capture { Name = "netstats-desktop-busy", Scenario = Scenario.DesktopBusy },
			new Capture { Name = "netstats-desktop-not-connected", Scenario = Scenario.DesktopNotConnected },
			new Capture { Name = "netstats-desktop-app-tooltip", Scenario = Scenario.DesktopBusy, Tooltip = NetworkStatsRow.App },
			new Capture { Name = "netstats-desktop-link-tooltip", Scenario = Scenario.DesktopBusy, Tooltip = NetworkStatsRow.Link },
		};

		private static Queue<Capture> queue;
		private static Mounted pending;
		private static int framesWaited;
		private static string outputDirectory;
		private static PanelSettings panelSettingsSource;
		private static Configuration previousConfiguration;
		/// <summary>True while the scratch store is in place and the original is owed back.</summary>
		private static bool configurationSwapped;
		private static readonly List<string> problems = new List<string>();
		private static readonly List<string> written = new List<string>();

		/// <summary>Renders every capture. Batch mode: do not pass -quit; this exits the editor.</summary>
		public static void Render()
		{
			problems.Clear();
			written.Clear();

			if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
			{
				Finish("no graphics device; run without -nographics");
				return;
			}

			outputDirectory = ResolveOutputDirectory(out string refusal);
			if (outputDirectory == null)
			{
				Finish(refusal);
				return;
			}
			Directory.CreateDirectory(outputDirectory);
			Log($"writing to {outputDirectory}");

			panelSettingsSource = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
			if (panelSettingsSource == null)
			{
				Finish($"PanelSettings not found at {PanelSettingsPath}");
				return;
			}

			/* A scratch store with the overlay switched on. The panel decides its own visibility
			 * from this setting, and the developer's configuration must not be where that is
			 * written. Restored in Finish. */
			previousConfiguration = Configuration.GlobalSettings;
			configurationSwapped = true;
			Configuration.SetGlobalSettings(new Configuration(Path.Combine(Path.GetTempPath(), "FishMMO-NetworkStatsRender")));
			ClientSettings.Set(ClientSettings.NetworkStatsEnabledKey, true);
			ClientSettings.Set(ClientSettings.NetworkStatsGraphKey, true);

			queue = new Queue<Capture>(Captures);
			pending = null;
			EditorApplication.update -= Pump;
			EditorApplication.update += Pump;
		}

		/// <summary>
		/// The output directory, or null with the reason: the switch, then the environment variable,
		/// then the default beside the project. Never inside Assets.
		/// </summary>
		private static string ResolveOutputDirectory(out string refusal)
		{
			refusal = null;
			string chosen = null;
			string[] args = Environment.GetCommandLineArgs();
			for (int i = 0; i < args.Length - 1; ++i)
			{
				if (args[i] == OutputArgument)
				{
					chosen = args[i + 1];
				}
			}
			if (string.IsNullOrWhiteSpace(chosen))
			{
				chosen = Environment.GetEnvironmentVariable(OutputEnvironmentVariable);
			}
			string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
			if (string.IsNullOrWhiteSpace(chosen))
			{
				chosen = Path.Combine(project, "..", "PanelRenders", "NetworkStats");
			}

			string full = Path.GetFullPath(chosen);
			string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			if ((full.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.Ordinal))
			{
				refusal = $"refusing to write renders inside Assets ({full}); Unity would import them";
				return null;
			}
			return full;
		}

		private static void Pump()
		{
			try
			{
				if (pending != null)
				{
					++framesWaited;
					if (framesWaited < SettleFrames)
					{
						pending.Panel?.Document?.rootVisualElement?.MarkDirtyRepaint();
						return;
					}
					Write(pending);
					Teardown(pending);
					pending = null;
					return;
				}

				if (queue == null || queue.Count == 0)
				{
					Finish(null);
					return;
				}

				pending = Mount(queue.Dequeue());
				framesWaited = 0;
			}
			catch (Exception ex)
			{
				problems.Add($"pump: {ex}");
				if (pending != null)
				{
					Teardown(pending);
					pending = null;
				}
				Finish(null);
			}
		}

		private static Mounted Mount(Capture capture)
		{
			VisualTreeAsset panelTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PanelUxmlPath);
			if (panelTree == null)
			{
				throw new InvalidOperationException($"{PanelUxmlPath} did not load");
			}

			RenderTexture texture = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32)
			{
				name = "NetworkStatsRender_" + capture.Name,
			};
			texture.Create();

			// A clone: pointing the shared asset at a texture would redirect every live panel.
			PanelSettings settings = Object.Instantiate(panelSettingsSource);
			settings.hideFlags = HideFlags.HideAndDontSave;
			settings.targetTexture = texture;
			settings.clearColor = true;
			settings.colorClearValue = Ground;

			GameObject host = new GameObject(UITKNetworkStats.PanelName) { hideFlags = HideFlags.HideAndDontSave };
			UIDocument document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;
			document.visualTreeAsset = panelTree;
			document.enabled = false;

			UITKNetworkStats panel = host.AddComponent<UITKNetworkStats>();
			panel.Document = document;
			panel.StartOpen = false;
			panel.CloseOnQuitToMenu = false;

			/* The real lifecycle: Awake registers and hides, Show enables the document, which
			 * clones the tree and runs OnStarting against it. Awake never fires in edit mode on
			 * its own. */
			Invoke(panel, "Awake");
			panel.Show();
			if (!panel.Visible)
			{
				throw new InvalidOperationException("the overlay did not come up; its setting should have been on");
			}

			foreach (NetworkStatsSnapshot snapshot in Traffic(capture.Scenario))
			{
				panel.Ingest(in snapshot);
			}
			panel.Refresh();

			GameObject tooltipHost = null;
			if (capture.Tooltip.HasValue)
			{
				tooltipHost = MountTooltip(settings, panel, capture.Tooltip.Value);
			}

			return new Mounted
			{
				Capture = capture,
				Host = host,
				Panel = panel,
				TooltipHost = tooltipHost,
				Settings = settings,
				Texture = texture,
			};
		}

		/// <summary>
		/// Draws one row's tooltip with the shipped tooltip markup and renderer, placed to the left
		/// of the overlay where a pointer on that row would open it.
		/// </summary>
		private static GameObject MountTooltip(PanelSettings settings, UITKNetworkStats panel, NetworkStatsRow row)
		{
			VisualTreeAsset tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(TooltipUxmlPath);
			if (tree == null)
			{
				throw new InvalidOperationException($"{TooltipUxmlPath} did not load");
			}

			GameObject host = new GameObject("NetworkStatsRender_Tooltip") { hideFlags = HideFlags.HideAndDontSave };
			UIDocument document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;
			document.visualTreeAsset = tree;
			document.sortingOrder = (float)UITKPanelLayer.Tooltip;

			VisualElement root = document.rootVisualElement;
			VisualElement box = root?.Q<VisualElement>("tooltip-box");
			VisualElement content = root?.Q<VisualElement>("tooltip-content");
			if (box == null || content == null)
			{
				throw new InvalidOperationException("the tooltip markup has no tooltip-box or tooltip-content");
			}

			TooltipContent tooltip = new TooltipContent();
			NetworkStatsReadout readout = panel.CurrentReadout;
			NetworkStatsPresentation.BuildTooltip(tooltip, row, in readout);
			UITKTooltipView.Render(content, tooltip);

			// Bottom-anchored beside the overlay's right-hand corner: 8 of margin, 280 of overlay.
			box.style.position = Position.Absolute;
			box.style.right = 8 + 280 + 10;
			box.style.bottom = 40;
			box.style.left = StyleKeyword.Auto;
			box.style.top = StyleKeyword.Auto;
			return host;
		}

		private static void Write(Mounted mounted)
		{
			Texture2D shot = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, false);
			RenderTexture previous = RenderTexture.active;
			RenderTexture.active = mounted.Texture;
			shot.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
			shot.Apply();
			RenderTexture.active = previous;

			string full = Path.Combine(outputDirectory, mounted.Capture.Name + ".png");
			File.WriteAllBytes(full, shot.EncodeToPNG());
			written.Add(full);

			/* The crop is the bounding box of everything that is not ground, rather than the
			 * panel's worldBound turned into pixels: that would depend on which way up this
			 * graphics device's render textures are, and the drawn pixels do not. */
			if (TryFindContent(shot, out RectInt content))
			{
				Texture2D crop = new Texture2D(content.width, content.height, TextureFormat.RGBA32, false);
				crop.SetPixels(shot.GetPixels(content.x, content.y, content.width, content.height));
				crop.Apply();
				string cropped = Path.Combine(outputDirectory, mounted.Capture.Name + "-crop.png");
				File.WriteAllBytes(cropped, crop.EncodeToPNG());
				written.Add(cropped);
				Object.DestroyImmediate(crop);
			}
			else
			{
				problems.Add($"{mounted.Capture.Name}: rendered nothing but the ground colour");
			}

			ReportGeometry(mounted);
			Object.DestroyImmediate(shot);
		}

		/// <summary>Logs where the overlay laid out and whether its rows fit, for reading alongside the images.</summary>
		private static void ReportGeometry(Mounted mounted)
		{
			VisualElement root = mounted.Panel.Document.rootVisualElement;
			VisualElement box = root.Q<VisualElement>("netstats-panel");
			if (box == null)
			{
				problems.Add($"{mounted.Capture.Name}: netstats-panel missing");
				return;
			}
			Rect panelRect = box.worldBound;
			Log($"{mounted.Capture.Name}: overlay {panelRect.x:0}x{panelRect.y:0} {panelRect.width:0}x{panelRect.height:0} (panel units)");

			/* A badge or value pushed past the box's right edge is clipped silently, so every
			 * label is checked against the box it lives in. */
			root.Query<Label>().ForEach(label =>
			{
				Rect r = label.worldBound;
				if (r.width <= 0 || float.IsNaN(r.width) || string.IsNullOrEmpty(label.text))
				{
					return;
				}
				if (r.xMax > panelRect.xMax + 0.5f || r.yMax > panelRect.yMax + 0.5f)
				{
					problems.Add($"{mounted.Capture.Name}: '{label.name}' ({label.text}) spills outside the overlay");
				}
			});
		}

		private static bool TryFindContent(Texture2D shot, out RectInt rect)
		{
			Color32[] pixels = shot.GetPixels32();

			/* The ground as it came out of the texture, not as it was asked for: a linear-space
			 * project stores the clear colour converted, so comparing against Ground itself would
			 * count every pixel as content. The left-hand corner is always ground; the overlay and
			 * its tooltip sit on the right. */
			Color32 ground = pixels[0];
			int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
			for (int y = 0; y < CaptureHeight; ++y)
			{
				int row = y * CaptureWidth;
				for (int x = 0; x < CaptureWidth; ++x)
				{
					Color32 p = pixels[row + x];
					if (Math.Abs(p.r - ground.r) > 3 || Math.Abs(p.g - ground.g) > 3 || Math.Abs(p.b - ground.b) > 3)
					{
						if (x < minX) minX = x;
						if (x > maxX) maxX = x;
						if (y < minY) minY = y;
						if (y > maxY) maxY = y;
					}
				}
			}
			if (maxX < 0)
			{
				rect = default;
				return false;
			}
			minX = Math.Max(0, minX - CropPadding);
			minY = Math.Max(0, minY - CropPadding);
			maxX = Math.Min(CaptureWidth - 1, maxX + CropPadding);
			maxY = Math.Min(CaptureHeight - 1, maxY + CropPadding);
			rect = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
			return true;
		}

		private static void Teardown(Mounted mounted)
		{
			if (mounted.Panel != null)
			{
				// Unregisters from UIManager and the settings event, as a real destroy would.
				Invoke(mounted.Panel, "OnDestroy");
			}
			if (mounted.TooltipHost != null) Object.DestroyImmediate(mounted.TooltipHost);
			if (mounted.Host != null) Object.DestroyImmediate(mounted.Host);
			if (mounted.Settings != null) Object.DestroyImmediate(mounted.Settings);
			if (mounted.Texture != null)
			{
				mounted.Texture.Release();
				Object.DestroyImmediate(mounted.Texture);
			}
		}

		private static void Invoke(UITKControl control, string method)
		{
			MethodInfo info = typeof(UITKControl).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
			if (info == null)
			{
				throw new MissingMethodException(nameof(UITKControl), method);
			}
			info.Invoke(control, null);
		}

		private static void Finish(string failure)
		{
			EditorApplication.update -= Pump;
			if (failure != null)
			{
				problems.Add(failure);
			}

			/* Put the developer's store back exactly, including "there was none": SetGlobalSettings
			 * refuses null, so the field is reached directly. Only if it was swapped: a run that
			 * failed before the swap must not null out a live store. */
			if (configurationSwapped)
			{
				FieldInfo field = typeof(Configuration).GetField("globalSettings", BindingFlags.NonPublic | BindingFlags.Static);
				if (field != null)
				{
					field.SetValue(null, previousConfiguration);
				}
				else if (previousConfiguration != null)
				{
					Configuration.SetGlobalSettings(previousConfiguration);
				}
				previousConfiguration = null;
				configurationSwapped = false;
			}

			foreach (string path in written)
			{
				Log("wrote " + path);
			}
			if (problems.Count == 0)
			{
				Log($"RESULT: OK, {written.Count} images");
			}
			else
			{
				foreach (string problem in problems)
				{
					Log("PROBLEM " + problem);
				}
				Log($"RESULT: {problems.Count} problem(s), {written.Count} images");
			}

			if (Application.isBatchMode)
			{
				EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
			}
		}

		private static void Log(string message)
		{
			Debug.Log("[NetworkStatsRender] " + message);
			Console.WriteLine("[NetworkStatsRender] " + message);
		}

		// ── Fabricated traffic ──────────────────────────────────────────────

		/// <summary>Seventy seconds of one client's snapshots, oldest first.</summary>
		private static IEnumerable<NetworkStatsSnapshot> Traffic(Scenario scenario)
		{
			return scenario == Scenario.DesktopBusy ? DesktopBusy() : DesktopNotConnected();
		}

		/// <summary>
		/// Application traffic of a player in a crowded town about twenty-five minutes into a
		/// session: server-to-client state dominates, with a zone-change burst of spawn messages
		/// forty seconds in. Deterministic, so a re-render is comparable with the last one.
		/// </summary>
		private struct AppTraffic
		{
			public long RecvBytes, SentBytes;
			public long RecvPackets, SentPackets;
			public long RecvTransportBytes, SentTransportBytes;

			public void Advance(int second, double scale)
			{
				double wave = Math.Sin(second / 6.5);
				bool burst = second >= 40 && second < 44;

				// State and messages from the server, then inputs and acknowledgements to it; the burst is the zone change's spawns.
				long recv = (long)((40500 + 9200 * wave + (burst ? 74000 : 0)) * scale);
				long sent = (long)((6500 + 500 * wave + (burst ? 1400 : 0)) * scale);
				RecvBytes += recv;
				SentBytes += sent;

				// A packet a tick each way at 20 Hz, more in the burst; compression saves about 7% down and 35% up.
				RecvPackets += (long)((20 + (burst ? 70 : 0)) * scale);
				SentPackets += (long)(20 * scale);
				RecvTransportBytes += (long)(recv * 0.93);
				SentTransportBytes += (long)(sent * 0.65);
			}

			public void WriteTo(ref NetworkStatsSnapshot s)
			{
				s.AppRecvBytes = RecvBytes;
				s.AppSentBytes = SentBytes;
				s.HasPackets = true;
				s.Compressing = true;
				s.RecvPackets = RecvPackets;
				s.SentPackets = SentPackets;
				s.RecvGameBytes = RecvBytes;
				s.SentGameBytes = SentBytes;
				s.RecvTransportBytes = RecvTransportBytes;
				s.SentTransportBytes = SentTransportBytes;
				s.DatagramOverheadBytes = 64;
				s.TransmissionUnitBytes = 936;
			}

			/// <summary>A session already twenty-five minutes old, so the totals read like one.</summary>
			public static AppTraffic Warm(double scale)
			{
				AppTraffic t = default;
				for (int second = -1500; second < 0; ++second)
				{
					t.Advance(second, scale * 0.8);
				}
				return t;
			}
		}

		/// <summary>
		/// A connected client in a crowded town: the game data above, and a link whose round trip
		/// wanders a few milliseconds around 38 and that loses one probe in sixteen (6.25%) for
		/// the seconds after the zone-change burst.
		/// </summary>
		private static IEnumerable<NetworkStatsSnapshot> DesktopBusy()
		{
			AppTraffic app = AppTraffic.Warm(1.0);
			double time = 5000.0;

			for (int second = 0; second < 70; ++second)
			{
				app.Advance(second, 1.0);
				time += 1.0 + (second % 3) * 0.004;

				NetworkStatsSnapshot s = default;
				s.TimestampSeconds = time;
				app.WriteTo(ref s);
				s.HasLink = true;
				s.RoundTripTimeMilliseconds = (uint)Math.Round(38.4 + 3.0 * Math.Sin(second / 4.0));
				s.RoundTripTimeDeviationMilliseconds = 4;
				s.PacketLossPercentage = second >= 41 && second < 47 ? 6.25f : 0.0f;
				yield return s;
			}
		}

		/// <summary>
		/// A client at the login screen before its first connection: nothing sent or received yet,
		/// and no server connection to measure.
		/// </summary>
		private static IEnumerable<NetworkStatsSnapshot> DesktopNotConnected()
		{
			double time = 12.0;
			for (int second = 0; second < 4; ++second)
			{
				time += 1.0;
				NetworkStatsSnapshot s = default;
				s.TimestampSeconds = time;
				s.HasLink = false;
				yield return s;
			}
		}
	}
}
