using UnityEngine;
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace FishMMO.Shared
{
	public static class Constants
	{
		/// <summary>
		/// Label used for shared static GameObjects that persist across scenes.
		/// </summary>
		public const string SharedStaticLabel = "Shared_Static_Permanent";

		/// <summary>
		/// Group and label of the biome templates. Each biome template references its whole art set, so they are not
		/// in the boot preload: the server loads the label at boot (its builds strip the art), and the client loads only
		/// the biomes on a world scene's biome map, while that scene is loaded (SceneBiomeLoader).
		/// </summary>
		public const string SharedBiomesLabel = "Shared_Biomes";

		/// <summary>
		/// Returns the working directory for the application.
		/// In the Unity Editor, this is the project root.
		/// In standalone builds, this is the base directory of the executable.
		/// On WebGL (non-Editor), returns <see cref="Application.persistentDataPath"/>
		/// since <c>AppDomain.CurrentDomain.BaseDirectory</c> is not available at runtime.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static string GetWorkingDirectory()
		{
#if !UNITY_WEBGL || UNITY_EDITOR
#if UNITY_EDITOR
			return Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName;
#else
			// Under IL2CPP, AppContext.BaseDirectory may be stripped if not preserved
			// in link.xml. The Addressables-generated link.xml (in Library/) currently
			// preserves the System namespace, so this is safe. If this throws
			// MissingMethodException, add System.AppContext to the manual link.xml.
			return AppDomain.CurrentDomain.BaseDirectory;
#endif
#else
			// WebGL: AppDomain.CurrentDomain.BaseDirectory is not available.
			// Use persistentDataPath as a safe fallback for configuration reads.
			return Application.persistentDataPath;
#endif
		}

		/// <summary>
		/// Returns the path to the temporary directory used for transient files.
		/// </summary>
		/// <remarks>
		/// This is a <em>directory</em>, not a file path. Patch downloads must not be
		/// written here — the Updater only reads from <see cref="GetPatchesDirectory"/>.
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static string GetTemporaryPath()
		{
			return Path.Combine(GetWorkingDirectory(), "Temp");
		}

		/// <summary>
		/// Returns the directory that patch archives are downloaded into by the launcher
		/// and read from by the standalone Updater executable.
		/// </summary>
		/// <remarks>
		/// The Updater resolves the same location from its own base directory. Both
		/// processes run from the client install root, so the two agree. See
		/// <see cref="Configuration.PatchesDirectoryName"/>.
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static string GetPatchesDirectory()
		{
			return Path.Combine(GetWorkingDirectory(), Configuration.PatchesDirectoryName);
		}

		/// <summary>
		/// Characters a version string may contribute to a patch file name.
		/// </summary>
		/// <remarks>
		/// An allowlist, not a denylist. The set is exactly what
		/// <see cref="VersionConfig.Parse"/> can produce — digits, dots, alphanumerics and
		/// hyphens — so a name built from two parsed versions always passes, and anything else
		/// is by definition not a version.
		/// </remarks>
		private static bool IsPatchNameSafeChar(char c)
		{
			return (c >= '0' && c <= '9') ||
				   (c >= 'a' && c <= 'z') ||
				   (c >= 'A' && c <= 'Z') ||
				   c == '.' || c == '-' || c == '_';
		}

		/// <summary>
		/// Builds the patch archive file name for an upgrade from
		/// <paramref name="fromVersion"/> to <paramref name="toVersion"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This naming scheme is a three-way contract between the patch generator, the
		/// patcher web server's index regex, and the Updater's lookup. Changing it
		/// requires changing all three.
		/// </para>
		/// <para>
		/// <b>Security:</b> <paramref name="toVersion"/> comes from the update server, and the
		/// result is fed straight to <c>Path.Combine</c> by the launcher's download path. A bare
		/// interpolation therefore made the server the author of a filesystem path — a version
		/// carrying <c>../</c> put the downloaded archive wherever the server liked, and since
		/// the same response supplies the expected SHA-256, the integrity check passed and the
		/// file was kept.
		/// </para>
		/// <para>
		/// <see cref="VersionConfig.Parse"/> now rejects those version strings at the grammar
		/// level, which is the first line of defence. This is the second, and it is here rather
		/// than only there because the two are separated by several call frames and a serialized
		/// field: this function's contract is "produce a file name", and a file name containing
		/// a separator is not one. It returns null rather than throwing so the caller can report
		/// a normal update failure; a null is a programming-visible refusal, not a crash in front
		/// of the player.
		/// </para>
		/// </remarks>
		/// <returns>
		/// The archive file name, or <c>null</c> when either version is missing or contains
		/// anything that is not a version character. Callers MUST null-check.
		/// </returns>
		public static string GetPatchFileName(string fromVersion, string toVersion)
		{
			if (string.IsNullOrWhiteSpace(fromVersion) || string.IsNullOrWhiteSpace(toVersion))
			{
				Debug.LogError("Constants.GetPatchFileName: refusing to build a patch file name from an empty version.");
				return null;
			}

			// Generous, but bounded: two 64-character versions plus a separator and ".zip" is
			// already far longer than any real name, and an unbounded one is a path-length
			// denial of service on Windows.
			const int MaxVersionLength = 64;
			if (fromVersion.Length > MaxVersionLength || toVersion.Length > MaxVersionLength)
			{
				Debug.LogError("Constants.GetPatchFileName: refusing to build a patch file name from an over-long version string.");
				return null;
			}

			foreach (string version in new[] { fromVersion, toVersion })
			{
				for (int i = 0; i < version.Length; ++i)
				{
					if (!IsPatchNameSafeChar(version[i]))
					{
						Debug.LogError($"Constants.GetPatchFileName: refusing version '{version}' — character at index {i} is not permitted in a patch file name.");
						return null;
					}
				}

				// A run of dots is the traversal primitive even without a separator: combined
				// with the caller's directory, ".." IS the parent. The allowlist above cannot
				// see it because '.' is legitimately a version separator.
				if (version.Contains("..") || version == "." || version == "..")
				{
					Debug.LogError($"Constants.GetPatchFileName: refusing version '{version}' — it contains a '..' sequence.");
					return null;
				}
			}

			return $"{fromVersion}-{toVersion}.zip";
		}

		public static class Configuration
		{
			/// <summary>
			/// Display name of the game project, used in UI labels and window titles.
			///
			/// <para>
			/// <c>static readonly</c> rather than <c>const</c> to allow the name to be
			/// overridden by a config file or branding patch without recompiling.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string ProjectName = "FishMMO";

			/// <summary>
			/// File name of the client executable. Platform-conditional:
			/// Windows uses ".exe" suffix; Linux and macOS omit it.
			/// <c>static readonly</c> required because of the <c>#if</c> conditional compilation.
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string ClientExecutable =
#if UNITY_STANDALONE_WIN
				ProjectName + ".exe";
#elif UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX
				ProjectName;
#else
				ProjectName + ".exe";
#endif

			/// <summary>
			/// File name of the updater executable. Platform-conditional:
			/// Windows uses ".exe" suffix; Linux and macOS omit it.
			/// <c>static readonly</c> required because of the <c>#if</c> conditional compilation.
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string UpdaterExecutable =
#if UNITY_STANDALONE_WIN
				"Updater.exe";
#elif UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX
				"Updater";
#else
				"Updater.exe";
#endif

			/// <summary>
			/// Name of the directory (relative to the working directory) that patch
			/// archives are downloaded into and applied from.
			///
			/// <para>
			/// This is a contract shared with the standalone Updater executable, which
			/// resolves <c>AppDomain.CurrentDomain.BaseDirectory/Patches</c> independently
			/// (it cannot reference this assembly). Changing this value requires the same
			/// change in <c>FishMMO-Patcher/Updater/Program.cs</c>.
			/// </para>
			/// </summary>
			public const string PatchesDirectoryName = "Patches";

			/// <summary>
			/// Relative path to the FishMMO-Setup directory containing deployment config files.
			///
			/// <para>
			/// <c>static readonly</c> rather than <c>const</c> to allow future runtime
			/// configuration (e.g. from a setup config file or environment variable).
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string SetupDirectory = "FishMMO-Setup";

			/// <summary>
			/// Unified API Host URL. NGINX routes to the correct backend by path.
			///
			/// <para>
			/// Set at build time via <see cref="HostConfig.ApiHost"/>,
			/// which CI substitutes from the FISHMMO_API_HOST environment variable.
			/// The committed source contains a sentinel placeholder — the build
			/// validator blocks release builds that still contain the sentinel.
			/// </para>
			/// <para>
			/// For development/testing against different servers, use the
			/// <see cref="GlobalSettings"/> override mechanism (see
			/// <c>ApiHostResolver</c>) instead of modifying this constant.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string APIHost = HostConfig.ApiHost;

			/// <summary>
			/// Game server hostname. All clients (standalone + WebGL) connect via
			/// WebTransport (QUIC/HTTP3) to https://GameHost:{port}. NGINX forwards
			/// raw UDP to the correct backend game server on loopback.
			///
			/// <para>
			/// Set at build time via <see cref="HostConfig.GameHost"/>,
			/// which CI substitutes from the FISHMMO_GAME_HOST environment variable.
			/// </para>
			/// <para>
			/// For development/testing against different servers, use the
			/// <see cref="GlobalSettings"/> override mechanism (see
			/// <c>ApiHostResolver</c>) instead of modifying this constant.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string GameHost = HostConfig.GameHost;

			/// <summary>
			/// Launcher HTML/news page URL.
			///
			/// <para>
			/// Set at build time via <see cref="HostConfig.LauncherHtmlUrl"/>,
			/// which CI substitutes from the FISHMMO_ROOT_DOMAIN environment variable.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string LauncherHtmlUrl = HostConfig.LauncherHtmlUrl;

			/// <summary>
			/// SMTP from address for verification/notification emails.
			///
			/// <para>
			/// Set at build time via <see cref="HostConfig.SmtpFromAddress"/>,
			/// which CI substitutes from the FISHMMO_ROOT_DOMAIN environment variable.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string SmtpFromAddress = HostConfig.SmtpFromAddress;

			/// <summary>
			/// SMTP from display name for outgoing emails.
			///
			/// <para>
			/// Set at build time via <see cref="HostConfig.SmtpFromName"/>.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string SmtpFromName = HostConfig.SmtpFromName;

			/// <summary>
			/// Root path for Unity scene assets.
			///
			/// <para>
			/// <c>static readonly</c> (not <c>const</c>) so that downstream references
			/// resolve at runtime and can be replaced for specialized layouts.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string ScenePath = "Assets/Scenes/";

			/// <summary>
			/// Root path for bootstrap scene assets.
			///
			/// <para>
			/// Kept as a separate constant alongside the otherwise-identical <see cref="ScenePath"/>
			/// for API clarity (bootstrap vs. gameplay scenes are conceptually distinct) and so that
			/// bootstrap scenes can be moved to a different root without breaking every reference.
			/// Currently both resolve to <c>"Assets/Scenes/"</c> by design — all scenes share one
			/// directory tree. If bootstrap scenes are ever relocated, update this value independently
			/// of <see cref="ScenePath"/>; all references (dashboard, build tool, editor shortcuts)
			/// will pick it up automatically.
			/// </para>
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string BootstrapScenePath = "Assets/Scenes/";

			/// <summary>
			/// Path for client-specific bootstrap scenes.
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string ClientBootstrapScenePath = "Assets/Scenes/Client/";

			/// <summary>
			/// Path for server-specific bootstrap scenes.
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string ServerBootstrapScenePath = "Assets/Scenes/Server/";

			/// <summary>
			/// Path template for world scene assets.
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string WorldScenePath = "Assets/Scenes/WorldScene";

			/// <summary>
			/// Path for local development scene assets (not source-controlled).
			/// </summary>
			/// <remarks>Configuration value baked at compile time; changing requires a rebuild.</remarks>
			public static readonly string LocalScenePath = "Assets/LOCAL/Scenes/";

			/// <summary>
			/// Number of hotkey bars every character has. A game-specific setting: one reproduces
			/// the classic single strip, and anything above it gives the player that many bars.
			/// </summary>
			/// <remarks>
			/// <para>Configuration value baked at compile time; changing requires a rebuild of the
			/// client AND the servers, which must agree on it — the server validates every binding
			/// against <see cref="MaximumPlayerHotkeys"/>.</para>
			/// <para>
			/// Safe to change on a live game. Bars are appended after the ones that exist, so
			/// raising it adds empty bars and lowering it only stops loading the trailing ones;
			/// their rows stay in the database and come back if the count is raised again, when the
			/// connect-time prune revalidates them like any other binding.
			/// </para>
			/// <para>
			/// How the extra bars are laid out — all stacked, or one at a time with pages — is the
			/// player's choice in Options, not the game's; see <c>ClientHotbarSettings</c>. The
			/// keys that reach them are one modifier per bar (Ctrl for the second, Alt for the
			/// third, unbound beyond that) held with the first bar's keys; see <c>HotkeyKeyMap</c>.
			/// </para>
			/// </remarks>
			public const int HotkeyBarCount = 1;

			/// <summary>
			/// Number of slots on each hotkey bar.
			/// </summary>
			/// <remarks>
			/// <para>Configuration value baked at compile time; changing requires a rebuild.</para>
			/// <para>
			/// Twelve matches the first bar's default keys — left and right mouse, then 1 to 0 — so
			/// every slot has a key. More slots than that are clickable and can be given a key in
			/// Options only by rebinding; fewer simply leave the last keys unused.
			/// </para>
			/// <para>
			/// Unlike <see cref="HotkeyBarCount"/>, NOT safe to change once characters have
			/// bindings. Slots are stored under one flat index, bar by bar
			/// (<c>bar * HotkeySlotsPerBar + position</c>), so a different width re-deals every
			/// stored binding after the first bar onto a different bar and position.
			/// </para>
			/// </remarks>
			public const int HotkeySlotsPerBar = 12;

			/// <summary>
			/// Total hotkey slots per character: every slot on every bar.
			/// </summary>
			/// <remarks>
			/// Configuration value baked at compile time; derived from <see cref="HotkeyBarCount"/>
			/// and <see cref="HotkeySlotsPerBar"/>, which are the two values a game sets. Everything
			/// that sizes, validates or persists the bar — the character's hotkey list, the server's
			/// slot check, the stored rows — works in this flat index and knows nothing of bars.
			/// </remarks>
			public const int MaximumPlayerHotkeys = HotkeyBarCount * HotkeySlotsPerBar;
		}

		public static class Layers
		{
			/// <summary>
			/// Layer <em>indices</em> (0-31), for APIs that take a single layer such as
			/// <see cref="GameObject.layer"/>. The members of the enclosing class are
			/// <see cref="LayerMask"/> bit masks instead, for APIs that take a mask such as
			/// <c>Physics.Raycast</c>: assigning a mask where an index is expected sets a
			/// wildly out-of-range layer (mask 256 for layer 8), and shifting a mask again
			/// (<c>1 &lt;&lt; mask</c>) silently selects the wrong layer because C# masks the
			/// shift count to 5 bits.
			/// </summary>
			/// <remarks>
			/// A value is -1 when the layer is missing from the project's Tag Manager;
			/// callers must check before assigning. See <see cref="Validate"/>.
			/// </remarks>
			public static class Index
			{
				/// <summary>Index of the Default layer, or -1 if missing.</summary>
				public static readonly int DefaultLayer = LayerMask.NameToLayer("Default");

				/// <summary>Index of the Ignore Raycast layer, or -1 if missing.</summary>
				public static readonly int IgnoreRaycast = LayerMask.NameToLayer("Ignore Raycast");

				/// <summary>Index of the Ground layer, or -1 if missing.</summary>
				public static readonly int Ground = LayerMask.NameToLayer("Ground");

				/// <summary>Index of the Player layer, or -1 if missing.</summary>
				public static readonly int Player = LayerMask.NameToLayer("Player");

				/// <summary>
				/// Index of the CharacterPreview layer, or -1 if missing. Nothing lives on it: the
				/// equipment preview moves one character's renderers onto it for the duration of a
				/// render so its camera photographs that character and no other.
				/// </summary>
				public static readonly int CharacterPreview = LayerMask.NameToLayer("CharacterPreview");
			}

			/// <summary>
			/// DefaultLayer (Layer 0), used for most GameObjects.
			/// </summary>
			/// <remarks>
			/// NOTE: Does not throw on missing layers — only logs a warning. This allows
			/// the editor to partially function with missing layer configuration during development.
			/// </remarks>
			public static readonly LayerMask DefaultLayer = SafeGetLayerMask("Default");

			/// <summary>
			/// Ignore Raycast layer, used for UI and non-interactive objects.
			/// </summary>
			/// <remarks>
			/// NOTE: Does not throw on missing layers — only logs a warning. This allows
			/// the editor to partially function with missing layer configuration during development.
			/// </remarks>
			public static readonly LayerMask IgnoreRaycast = SafeGetLayerMask("Ignore Raycast");

			/// <summary>
			/// Ground layer, used for terrain and walkable surfaces.
			/// </summary>
			/// <remarks>
			/// NOTE: Does not throw on missing layers — only logs a warning. This allows
			/// the editor to partially function with missing layer configuration during development.
			/// </remarks>
			public static readonly LayerMask Ground = SafeGetLayerMask("Ground");

			/// <summary>
			/// Obstruction layer mask combining Default and Ground layers,
			/// used for line-of-sight and occlusion checks.
			/// </summary>
			/// <remarks>
			/// NOTE: Does not throw on missing layers — only logs a warning. This allows
			/// the editor to partially function with missing layer configuration during development.
			/// </remarks>
			public static readonly LayerMask Obstruction = LayerMask.GetMask("Default", "Ground");

			/// <summary>
			/// Player layer, used for player characters.
			/// </summary>
			/// <remarks>
			/// NOTE: Does not throw on missing layers — only logs a warning. This allows
			/// the editor to partially function with missing layer configuration during development.
			/// </remarks>
			public static readonly LayerMask Player = SafeGetLayerMask("Player");

			/// <summary>
			/// Calls <see cref="LayerMask.NameToLayer"/> and converts the result to a bit mask.
			/// Returns 0 (empty mask) instead of 0x80000000 when the layer name is not found.
			/// This prevents <c>1 &lt;&lt; -1</c> which produces an incorrect sign-extended bit.
			/// </summary>
			/// <param name="layerName">The name of the layer.</param>
			/// <returns>A bit mask with the layer bit set, or 0 if the layer was not found.</returns>
			private static int SafeGetLayerMask(string layerName)
			{
				int layer = LayerMask.NameToLayer(layerName);
				if (layer < 0) return 0;
				return 1 << layer;
			}

			static Layers()
			{
				var missing = Validate();
				if (missing.Count > 0)
				{
					UnityEngine.Debug.LogWarning("[Constants.Layers] Missing layer(s): " + string.Join(", ", missing) + ". "
					+ "Check Project Settings > Tags and Layers.");
				}
			}

			/// <summary>
			/// Validates that all required layers exist in the project's Tag Manager.
			/// Returns a list of missing layer names, or an empty list if all are present.
			/// Call during bootstrap to catch misconfigured projects early.
			/// </summary>
			/// <remarks>
			/// NOTE: Does not throw on missing layers — only logs a warning. This allows
			/// the editor to partially function with missing layer configuration during development.
			/// </remarks>
			public static System.Collections.Generic.List<string> Validate()
			{
				var missing = new System.Collections.Generic.List<string>();
				void Check(int layerIndex, string name) { if (layerIndex < 0) missing.Add(name); }

				Check(LayerMask.NameToLayer("Default"), "Default");
				Check(LayerMask.NameToLayer("Ignore Raycast"), "Ignore Raycast");
				Check(LayerMask.NameToLayer("Ground"), "Ground");
				Check(LayerMask.NameToLayer("Player"), "Player");

				// Obstruction is a combined mask of Default + Ground layers;
				// verify its bitmask is non-zero (both constituent layers must exist).
				if (Obstruction.value == 0) missing.Add("Default and/or Ground (Obstruction mask is empty)");

				return missing;
			}
		}

		public static class Character
		{
			/// <summary>
			/// Movement speed while walking.
			/// </summary>
			/// <remarks>Movement speed in meters per second.</remarks>
			public const float WalkSpeed = 1.5f;

			/// <summary>
			/// Movement speed while running.
			/// </summary>
			/// <remarks>Movement speed in meters per second.</remarks>
			public const float RunSpeed = 4.0f;

			/// <summary>
			/// Movement speed while sprinting.
			/// </summary>
			/// <remarks>Movement speed in meters per second.</remarks>
			public const float SprintSpeed = 6.0f;

			/// <summary>
			/// Stamina cost per second while sprinting.
			/// </summary>
			/// <remarks>Stamina units consumed per second while sprinting.</remarks>
			public const float SprintStaminaCost = 5.0f;

			/// <summary>
			/// Movement speed while crouching.
			/// </summary>
			/// <remarks>Movement speed in meters per second.</remarks>
			public const float CrouchSpeed = 2.0f;

			/// <summary>
			/// Upward velocity applied when jumping.
			/// </summary>
			/// <remarks>
			/// Upward velocity in meters per second. The jump peaks at JumpUpSpeed² / (2 × |Gravity|), about 1.51 m before air
			/// drag, at any tick rate: the controller integrates gravity half before and half after each move.
			/// </remarks>
			public const float JumpUpSpeed = 6.5f;

			/// <summary>
			/// Stamina cost per jump.
			/// </summary>
			/// <remarks>Stamina units consumed per jump.</remarks>
			public const float JumpStaminaCost = 5.0f;

			/// <summary>Swimming speed, m/s, before the Swim Speed attribute.</summary>
			public const float SwimSpeed = 2.0f;

			/// <summary>Swimming speed with sprint held (paid for in stamina at <see cref="SwimSprintStaminaCost"/>), m/s.</summary>
			public const float SwimSprintSpeed = 3.2f;

			/// <summary>Stamina per second a fast swim costs.</summary>
			public const float SwimSprintStaminaCost = 6.0f;

			/// <summary>How fast holding Jump or Crouch rises or dives, m/s.</summary>
			public const float SwimVerticalSpeed = 1.8f;

			/// <summary>Submersion (share of the capsule's height under the surface) at which a wading character starts to swim.</summary>
			public const float SwimEnterSubmersion = 0.6f;

			/// <summary>Submersion under which a swimmer with ground under it stands up again. Below the enter mark, so the two never flicker.</summary>
			public const float SwimExitSubmersion = 0.45f;

			/// <summary>Submersion a swimmer floats at: head and shoulders out.</summary>
			public const float SwimFloatSubmersion = 0.75f;

			/// <summary>Looking further down than this, degrees, while moving dives.</summary>
			public const float SwimDiveLookDegrees = 20f;

			/// <summary>
			/// Seconds a climb out of the water lasts. Counted in whole ticks at the tick rate (<c>KCCController.SwimClimbOutTicks</c>,
			/// rounded up: 12 at 30 Hz, 8 at 20 Hz), since the count is reconciled state.
			/// </summary>
			public const float SwimClimbOutSeconds = 0.4f;

			/// <summary>How high a ledge over the water a swimmer can climb out onto, metres.</summary>
			public const float SwimClimbOutLedgeMetres = 1.3f;

			/// <summary>Climbing speed up or down a ladder, m/s, before Move Speed (and Climb Speed, where a character has it). A rope ladder and a rope are slower (<see cref="ClimbingRules.KindShare"/>).</summary>
			public const float ClimbSpeed = 1.8f;

			/// <summary>How fast holding Crouch slides down a climbable, m/s: hands loose on the rails or the rope.</summary>
			public const float ClimbSlideSpeed = 4.0f;

			/// <summary>How fast a climber shuffles across a ladder, m/s.</summary>
			public const float ClimbShuffleSpeed = 0.8f;

			/// <summary>How fast the step on or off at the top goes (up over the edge, or out over it), m/s.</summary>
			public const float ClimbMantleSpeed = 2.5f;

			/// <summary>The fastest a climber is drawn onto its hold, m/s: a grab from a little way off is a short glide, not a snap.</summary>
			public const float ClimbSnapSpeed = 6.0f;

			/// <summary>How far past the body's radius a climber hangs off the climbable's line, metres.</summary>
			public const float ClimbHangClearance = 0.15f;

			/// <summary>How far a climbable can be reached from, metres past where its climber would hang (and either side of its width).</summary>
			public const float ClimbReach = 0.5f;

			/// <summary>How far below the top of a climbable a climber's feet are when it starts to step off, metres.</summary>
			public const float ClimbTopHoldMetres = 1.0f;

			/// <summary>How far past the top a climber steps off onto the upper floor, metres along the top's exit.</summary>
			public const float ClimbLandingMetres = 0.6f;

			/// <summary>How far over the top the feet are lifted to clear the edge on the way off (and on), metres.</summary>
			public const float ClimbStepClearance = 0.2f;

			/// <summary>Seconds a step on or off at the top may take before it is given up (geometry in the way).</summary>
			public const float ClimbStepTimeoutSeconds = 2.5f;

			/// <summary>Seconds after letting go (at the bottom, off the top or by a jump) before a character takes hold again.</summary>
			public const float ClimbRegrabSeconds = 0.4f;

			/// <summary>Seconds after a jump off a climbable before taking hold again: longer, so a jump off carries away.</summary>
			public const float ClimbJumpRegrabSeconds = 0.75f;

			/// <summary>How fast a jump off a climbable pushes away from it, m/s.</summary>
			public const float ClimbJumpOffSpeed = 2.5f;

			/// <summary>How fast a jump off a climbable lifts, m/s.</summary>
			public const float ClimbJumpOffUpSpeed = 2.0f;

			/// <summary>
			/// Gravity vector applied to characters.
			/// <c>static readonly</c> because <see cref="Vector3"/> is a non-primitive type and cannot be <c>const</c>.
			/// </summary>
			/// <remarks>Standard gravity vector applied to character movement.</remarks>
			public static readonly Vector3 Gravity = new Vector3(0, -14.0f, 0);
		}
	}
}