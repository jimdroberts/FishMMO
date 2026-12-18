using UnityEngine;
using UnityEngine.Rendering.Universal;
using FishMMO.Shared;
using FishMMO.Logging;

namespace FishMMO.Client
{
	/// <summary>
	/// Camera preferences the player owns: how far the mouse turns the view, and how its edges
	/// are smoothed.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Separate from <see cref="ClientDisplaySettings"/> because it writes to a scene object rather
	/// than to Unity's global state, and that object does not exist for the whole session. The
	/// camera lives in ClientPreboot and is picked up by <c>KCCPlayer</c> when it takes ownership,
	/// so a value applied at boot has to survive until then — it does, because
	/// <see cref="KCCCamera.RotationSpeed"/> is a plain field on a component that outlives the
	/// scene loads between boot and play.
	/// </para>
	/// <para>
	/// Sensitivity only has an observable effect while the cursor is locked, which is the state the
	/// mouse drives the camera in. With mouse mode on the cursor is free and the camera does not
	/// turn at all, so the slider looks broken if tested there — it is not, there is simply no look
	/// input to scale.
	/// </para>
	/// </remarks>
	public static class ClientCameraSettings
	{
		/// <summary>
		/// Sensitivity when nothing has been chosen.
		/// </summary>
		/// <remarks>
		/// Two on the scale described at <see cref="MouseDegreesPerCount"/>: about 13 inches of mouse for a full turn at
		/// 800 DPI, a moderate setting.
		/// </remarks>
		public const float DefaultLookSensitivity = 2.0f;

		/// <summary>Slowest the view may turn. Above zero: zero is a camera that cannot be moved.</summary>
		public const float MinimumLookSensitivity = 0.05f;

		/// <summary>Fastest the view may turn: wide enough for any value a player brings from another game.</summary>
		public const float MaximumLookSensitivity = 20.0f;

		/// <summary>
		/// Degrees the view turns per mouse count at sensitivity 1.
		/// </summary>
		/// <remarks>
		/// The common scale for mouse look in first-person games, so a sensitivity a player already uses carries
		/// over unchanged.
		/// </remarks>
		private const float DegreesPerCount = 0.022f;

		/// <summary>Degrees a second the view turns at full deflection of a stick, per unit of sensitivity: 150 at the default.</summary>
		private const float StickDegreesPerSecond = 75.0f;

		/// <summary>The sensitivity in effect, clamped. Read every frame by the look input.</summary>
		public static float LookSensitivity { get; private set; } = DefaultLookSensitivity;

		/// <summary>
		/// Degrees the view turns for one count of mouse movement: sensitivity × 0.022.
		/// </summary>
		/// <remarks>
		/// The common mouse-look scale, so the same number turns the view by the same amount for the same movement of
		/// the mouse. Nothing is scaled by frame time, and the counts come in raw (the browser is asked for
		/// unaccelerated movement, see PointerLockGuard.jslib).
		/// <para>
		/// Not scaled by the field of view. It was, by tan(fov/2) against a 73.74-degree reference, to keep the picture
		/// moving the same at any view: at the camera's 60 degrees that turned 23% less per count than the same number
		/// elsewhere, and a player's usual sensitivity felt slow, so the scale is the plain one.
		/// </para>
		/// </remarks>
		public static float MouseDegreesPerCount => LookSensitivity * DegreesPerCount;

		/// <summary>Degrees a second the view turns at full deflection of a stick.</summary>
		/// <remarks>A stick reports a position, not a movement, so unlike the mouse this is a rate, scaled by frame time.</remarks>
		public static float StickDegreesPerSecondAtFullDeflection => LookSensitivity * StickDegreesPerSecond;

		/// <summary>
		/// The saved sensitivity, carrying over one stored under the old meaning.
		/// </summary>
		/// <remarks>
		/// The setting used to be the degrees turned per count outright (0.1 to 1, default 0.5), stored under
		/// <see cref="ClientSettings.LegacyLookSensitivityKey"/>. It is converted once into the sensitivity that
		/// turns the same amount per count, so nobody's view changes speed under them except where the old value lies
		/// past the new maximum; the old key is then removed.
		/// </remarks>
		public static float LoadSaved()
		{
			if (!ClientSettings.Exists(ClientSettings.LookSensitivityKey) && ClientSettings.Exists(ClientSettings.LegacyLookSensitivityKey))
			{
				float degreesPerCount = ClientSettings.GetFloat(ClientSettings.LegacyLookSensitivityKey, 0.5f, 0.001f, 100f);
				float carried = Mathf.Clamp(degreesPerCount / DegreesPerCount, MinimumLookSensitivity, MaximumLookSensitivity);
				ClientSettings.Set(ClientSettings.LookSensitivityKey, carried);
				ClientSettings.Remove(ClientSettings.LegacyLookSensitivityKey);
				Log.Debug("ClientCameraSettings", $"Look sensitivity {degreesPerCount} degrees per count carried over as {carried}.");
			}
			return ClientSettings.GetFloat(
				ClientSettings.LookSensitivityKey,
				DefaultLookSensitivity,
				MinimumLookSensitivity,
				MaximumLookSensitivity);
		}

		/// <summary>
		/// Applies the stored look sensitivity.
		/// </summary>
		/// <remarks>
		/// Reports what it did, at Debug. Only this path logs: ApplyLookSensitivity is also called for every
		/// value change while the player drags the slider, which would be pure noise.
		/// </remarks>
		public static void ApplySaved()
		{
			float sensitivity = LoadSaved();

			/* Applied alongside sensitivity so both reach the camera at the same moment, which
			 * is the point where one exists. */
			ApplySavedAntialiasing();
			ApplyStyle(LoadSavedStyle());
			LoadSavedView();
			ApplyView();

			if (ApplyLookSensitivity(sensitivity))
			{
				Log.Debug("ClientCameraSettings",
					$"Look sensitivity {sensitivity} applied; the camera takes its input in degrees.");
			}
			else
			{
				Log.Debug("ClientCameraSettings",
					$"Look sensitivity {sensitivity} applied; no camera yet. Expected during " +
					"boot, and applied again once the character is in the world.");
			}
		}

		/// <summary>
		/// Sets the look sensitivity, and puts the camera into degrees.
		/// </summary>
		/// <remarks>
		/// Clamped rather than trusted. The value is a float in a text file the player can edit, and it scales
		/// raw mouse movement: a large one makes the view unusable at exactly the moment the player would need to
		/// reach the menu to put it back, and zero makes the camera immovable.
		/// <para>
		/// The look input now arrives at the camera already in degrees (PlayerInputController converts counts with
		/// <see cref="MouseDegreesPerCount"/>), so the camera's own
		/// <see cref="KCCCamera.RotationSpeed"/> multiplier is held at 1 rather than carrying the sensitivity.
		/// </para>
		/// </remarks>
		/// <param name="value">The sensitivity. Clamped to the supported range.</param>
		/// <returns><c>true</c> if a camera was found and set to take degrees; <c>false</c> if there is none yet.</returns>
		public static bool ApplyLookSensitivity(float value)
		{
			LookSensitivity = float.IsNaN(value)
				? DefaultLookSensitivity
				: Mathf.Clamp(value, MinimumLookSensitivity, MaximumLookSensitivity);

			KCCCamera camera = ResolveCamera();
			if (camera == null)
			{
				/* Not an error: boot applies settings before a world camera exists. The sensitivity is held
				 * here and read every frame, so it already takes effect; PlayerInputController.Initialize
				 * applies again once the character is in the world, which sets the camera to degrees. */
				return false;
			}

			camera.TurnSpeed = 1f;
			return true;
		}

		/// <summary>The camera style when nothing has been chosen: the original centred camera.</summary>
		public const KCCCameraStyle DefaultStyle = KCCCameraStyle.ThirdPerson;

		/// <summary>The styles in the order the Options dropdown lists them. The stored value is the enum's, not this index.</summary>
		public static readonly KCCCameraStyle[] StyleOrder =
		{
			KCCCameraStyle.FirstPerson,
			KCCCameraStyle.ThirdPerson,
			KCCCameraStyle.OverShoulder,
		};

		/// <summary>Labels for <see cref="StyleOrder"/>, index for index.</summary>
		public static readonly string[] StyleLabels =
		{
			"First Person",
			"Third Person",
			"Over Shoulder",
		};

		/// <summary>The camera style in effect.</summary>
		public static KCCCameraStyle Style { get; private set; } = DefaultStyle;

		/// <summary>
		/// The style the first-person key returns to: the last one that was not first person.
		/// </summary>
		private static KCCCameraStyle lastOutsideFirstPerson = DefaultStyle;

		/// <summary>
		/// Raised when the style changes, from the Options panel or from the first-person key, so whichever of the two
		/// did not make the change can show it.
		/// </summary>
		public static event System.Action<KCCCameraStyle> OnStyleChanged;

		/// <summary>The saved style, or the default for a missing or unknown value (the file is the player's to edit).</summary>
		public static KCCCameraStyle LoadSavedStyle()
		{
			int stored = ClientSettings.GetInt(ClientSettings.CameraStyleKey, (int)DefaultStyle);
			if (stored < 0 || stored > byte.MaxValue)
			{
				return DefaultStyle;
			}
			KCCCameraStyle style = (KCCCameraStyle)(byte)stored;
			return System.Enum.IsDefined(typeof(KCCCameraStyle), style) ? style : DefaultStyle;
		}

		/// <summary>Saves a style and applies it.</summary>
		public static void SetStyle(KCCCameraStyle style)
		{
			ClientSettings.Set(ClientSettings.CameraStyleKey, (int)style);
			ApplyStyle(style);
		}

		/// <summary>
		/// The first-person key: into first person, or back out to the style the player was using before. Saved, so the
		/// Options panel and the next session agree with what the key did.
		/// </summary>
		public static void ToggleFirstPerson()
		{
			SetStyle(Style == KCCCameraStyle.FirstPerson ? lastOutsideFirstPerson : KCCCameraStyle.FirstPerson);
		}

		/// <summary>
		/// Puts a style into effect on the camera, if there is one yet.
		/// </summary>
		/// <remarks>
		/// Held here as well as on the camera: boot applies settings before the world camera is picked up, and
		/// PlayerInputController applies them again once it is (see <see cref="ApplySaved"/>).
		/// </remarks>
		/// <returns><c>true</c> if a camera received it.</returns>
		public static bool ApplyStyle(KCCCameraStyle style)
		{
			if (!System.Enum.IsDefined(typeof(KCCCameraStyle), style))
			{
				style = DefaultStyle;
			}

			bool changed = style != Style;
			Style = style;
			if (style != KCCCameraStyle.FirstPerson)
			{
				lastOutsideFirstPerson = style;
			}

			KCCCamera camera = ResolveCamera();
			if (camera != null)
			{
				camera.SetStyle(style);
			}

			if (changed)
			{
				OnStyleChanged?.Invoke(style);
			}
			return camera != null;
		}

		// ── View: field of view, zoom, inversion, shoulder ─────────

		/// <summary>Vertical field of view when nothing has been chosen: what ClientPreboot's camera is authored with.</summary>
		public const float DefaultFieldOfView = 60f;
		/// <summary>Narrowest field of view offered, degrees (vertical).</summary>
		public const float MinimumFieldOfView = 50f;
		/// <summary>Widest field of view offered, degrees (vertical; about 121 across at 16:9).</summary>
		public const float MaximumFieldOfView = 90f;

		/// <summary>Farthest the third-person view zooms out when nothing has been chosen: the authored camera's.</summary>
		public const float DefaultMaxZoom = 10f;
		/// <summary>Lowest the third-person zoom limit may be set.</summary>
		public const float MinimumMaxZoom = 2f;
		/// <summary>Highest the third-person zoom limit may be set: double the authored one.</summary>
		public const float MaximumMaxZoom = 20f;

		/// <summary>Metres one notch of the wheel moves the view when nothing has been chosen: the authored camera's.</summary>
		public const float DefaultZoomStep = 0.5f;
		/// <summary>Smallest zoom step offered.</summary>
		public const float MinimumZoomStep = 0.1f;
		/// <summary>Largest zoom step offered.</summary>
		public const float MaximumZoomStep = 2f;

		/// <summary>Sideways distance of the over-the-shoulder view when nothing has been chosen.</summary>
		public const float DefaultShoulderOffset = 0.55f;
		/// <summary>Least sideways distance offered: any less is third person with a nearer camera.</summary>
		public const float MinimumShoulderOffset = 0.2f;
		/// <summary>Most sideways distance offered. The pivot is also held to <see cref="KCCCamera.MaxShoulderReach"/>.</summary>
		public const float MaximumShoulderOffset = 0.9f;

		/// <summary>Height of the over-the-shoulder view above the follow point when nothing has been chosen.</summary>
		public const float DefaultShoulderHeight = 0.2f;
		/// <summary>Lowest the over-the-shoulder view may sit, below the follow point.</summary>
		public const float MinimumShoulderHeight = -0.3f;
		/// <summary>Highest the over-the-shoulder view may sit.</summary>
		public const float MaximumShoulderHeight = 0.6f;

		/// <summary>Farthest the over-the-shoulder view zooms out when nothing has been chosen: the authored camera's.</summary>
		public const float DefaultShoulderMaxZoom = 4f;
		/// <summary>Lowest the over-the-shoulder zoom limit may be set.</summary>
		public const float MinimumShoulderMaxZoom = 2f;
		/// <summary>Highest the over-the-shoulder zoom limit may be set: double the authored one.</summary>
		public const float MaximumShoulderMaxZoom = 8f;

		/// <summary>Labels for the shoulder dropdown: index 0 is the right shoulder, 1 the left, as stored.</summary>
		public static readonly string[] ShoulderSideLabels = { "Right", "Left" };

		/// <summary>Vertical field of view, degrees.</summary>
		public static float FieldOfView { get; private set; } = DefaultFieldOfView;
		/// <summary>Farthest the wheel takes the third-person view, metres.</summary>
		public static float MaxZoom { get; private set; } = DefaultMaxZoom;
		/// <summary>Metres one notch of the wheel moves the view.</summary>
		public static float ZoomStep { get; private set; } = DefaultZoomStep;
		/// <summary>Sideways look input reversed.</summary>
		public static bool InvertX { get; private set; }
		/// <summary>Vertical look input reversed.</summary>
		public static bool InvertY { get; private set; }
		/// <summary>The over-the-shoulder view looks past the left shoulder.</summary>
		public static bool ShoulderLeft { get; private set; }
		/// <summary>How far to the side of the character the over-the-shoulder view sits, metres.</summary>
		public static float ShoulderOffset { get; private set; } = DefaultShoulderOffset;
		/// <summary>How far above the follow point the over-the-shoulder view sits, metres.</summary>
		public static float ShoulderHeight { get; private set; } = DefaultShoulderHeight;
		/// <summary>Farthest the wheel takes the over-the-shoulder view, metres.</summary>
		public static float ShoulderMaxZoom { get; private set; } = DefaultShoulderMaxZoom;

		/// <summary>Raised when the shoulder changes, so the Options panel shows what the Swap Shoulder key did.</summary>
		public static event System.Action<bool> OnShoulderChanged;

		/// <summary>
		/// Reads every view setting from the file, clamped: the file is the player's to edit, and an out-of-range zoom or
		/// field of view would otherwise reach the camera as it stands.
		/// </summary>
		public static void LoadSavedView()
		{
			FieldOfView = ClientSettings.GetFloat(ClientSettings.CameraFieldOfViewKey, DefaultFieldOfView, MinimumFieldOfView, MaximumFieldOfView);
			MaxZoom = ClientSettings.GetFloat(ClientSettings.CameraMaxZoomKey, DefaultMaxZoom, MinimumMaxZoom, MaximumMaxZoom);
			ZoomStep = ClientSettings.GetFloat(ClientSettings.CameraZoomStepKey, DefaultZoomStep, MinimumZoomStep, MaximumZoomStep);
			InvertX = ClientSettings.GetBool(ClientSettings.CameraInvertXKey, false);
			InvertY = ClientSettings.GetBool(ClientSettings.CameraInvertYKey, false);
			ShoulderLeft = ClientSettings.GetInt(ClientSettings.ShoulderSideKey, 0) == 1;
			ShoulderOffset = ClientSettings.GetFloat(ClientSettings.ShoulderOffsetKey, DefaultShoulderOffset, MinimumShoulderOffset, MaximumShoulderOffset);
			ShoulderHeight = ClientSettings.GetFloat(ClientSettings.ShoulderHeightKey, DefaultShoulderHeight, MinimumShoulderHeight, MaximumShoulderHeight);
			ShoulderMaxZoom = ClientSettings.GetFloat(ClientSettings.ShoulderMaxZoomKey, DefaultShoulderMaxZoom, MinimumShoulderMaxZoom, MaximumShoulderMaxZoom);
		}

		/// <summary>
		/// Puts every view setting onto the camera, if there is one yet.
		/// </summary>
		/// <remarks>
		/// Plain fields on the camera. The zoom limits need no more than that: the camera clamps its zoom to the limit
		/// every update, so lowering the limit below the current zoom eases the view in rather than jumping it.
		/// </remarks>
		/// <returns><c>true</c> if a camera received them.</returns>
		public static bool ApplyView()
		{
			Camera main = Camera.main;
			if (main == null)
			{
				return false;
			}
			main.fieldOfView = FieldOfView;

			KCCCamera camera = main.GetComponent<KCCCamera>();
			if (camera == null)
			{
				return false;
			}
			camera.MaxZoom = MaxZoom;
			camera.ZoomStep = ZoomStep;
			camera.InvertYaw = InvertX;
			camera.InvertPitch = InvertY;
			camera.ShoulderLeft = ShoulderLeft;
			camera.ShoulderOffset = new Vector2(ShoulderOffset, ShoulderHeight);
			camera.ShoulderMaxDistance = ShoulderMaxZoom;
			return true;
		}

		/// <summary>Saves and applies the field of view.</summary>
		public static void SetFieldOfView(float value)
		{
			FieldOfView = Save(ClientSettings.CameraFieldOfViewKey, value, DefaultFieldOfView, MinimumFieldOfView, MaximumFieldOfView);
			ApplyView();
		}

		/// <summary>Saves and applies the third-person zoom limit.</summary>
		public static void SetMaxZoom(float value)
		{
			MaxZoom = Save(ClientSettings.CameraMaxZoomKey, value, DefaultMaxZoom, MinimumMaxZoom, MaximumMaxZoom);
			ApplyView();
		}

		/// <summary>Saves and applies the zoom step.</summary>
		public static void SetZoomStep(float value)
		{
			ZoomStep = Save(ClientSettings.CameraZoomStepKey, value, DefaultZoomStep, MinimumZoomStep, MaximumZoomStep);
			ApplyView();
		}

		/// <summary>Saves and applies sideways look inversion.</summary>
		public static void SetInvertX(bool value)
		{
			InvertX = value;
			ClientSettings.Set(ClientSettings.CameraInvertXKey, value);
			ApplyView();
		}

		/// <summary>Saves and applies vertical look inversion.</summary>
		public static void SetInvertY(bool value)
		{
			InvertY = value;
			ClientSettings.Set(ClientSettings.CameraInvertYKey, value);
			ApplyView();
		}

		/// <summary>Saves and applies which shoulder the view looks past.</summary>
		public static void SetShoulderLeft(bool left)
		{
			bool changed = left != ShoulderLeft;
			ShoulderLeft = left;
			ClientSettings.Set(ClientSettings.ShoulderSideKey, left ? 1 : 0);
			ApplyView();
			if (changed)
			{
				OnShoulderChanged?.Invoke(left);
			}
		}

		/// <summary>The Swap Shoulder key: the view slides to the other shoulder. Saved, so the next session keeps it.</summary>
		public static void SwapShoulder()
		{
			SetShoulderLeft(!ShoulderLeft);
		}

		/// <summary>Saves and applies the over-the-shoulder view's sideways distance.</summary>
		public static void SetShoulderOffset(float value)
		{
			ShoulderOffset = Save(ClientSettings.ShoulderOffsetKey, value, DefaultShoulderOffset, MinimumShoulderOffset, MaximumShoulderOffset);
			ApplyView();
		}

		/// <summary>Saves and applies the over-the-shoulder view's height.</summary>
		public static void SetShoulderHeight(float value)
		{
			ShoulderHeight = Save(ClientSettings.ShoulderHeightKey, value, DefaultShoulderHeight, MinimumShoulderHeight, MaximumShoulderHeight);
			ApplyView();
		}

		/// <summary>Saves and applies the over-the-shoulder zoom limit.</summary>
		public static void SetShoulderMaxZoom(float value)
		{
			ShoulderMaxZoom = Save(ClientSettings.ShoulderMaxZoomKey, value, DefaultShoulderMaxZoom, MinimumShoulderMaxZoom, MaximumShoulderMaxZoom);
			ApplyView();
		}

		/// <summary>Puts every view setting back to its default, saved and applied.</summary>
		public static void ResetView()
		{
			SetFieldOfView(DefaultFieldOfView);
			SetMaxZoom(DefaultMaxZoom);
			SetZoomStep(DefaultZoomStep);
			SetInvertX(false);
			SetInvertY(false);
			SetShoulderLeft(false);
			SetShoulderOffset(DefaultShoulderOffset);
			SetShoulderHeight(DefaultShoulderHeight);
			SetShoulderMaxZoom(DefaultShoulderMaxZoom);
		}

		/// <summary>Clamps a value (a non-number becomes the default), saves it, and returns what was saved.</summary>
		private static float Save(string key, float value, float fallback, float minimum, float maximum)
		{
			float clamped = float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, minimum, maximum);
			ClientSettings.Set(key, clamped);
			return clamped;
		}

		/// <summary>
		/// Edge smoothing modes offered to the player, in the order the dropdown shows them.
		/// </summary>
		/// <remarks>
		/// Deliberately not <c>AntialiasingMode</c> itself. What is stored is a player setting that
		/// has to keep its meaning across Unity upgrades, and persisting a framework enum means a
		/// reordering there silently changes what an existing saved file says. This order is ours.
		///
		/// Post-process antialiasing rather than MSAA. MSAA lives on the render pipeline asset and has
		/// its own option (ClientDisplaySettings.MsaaOption), written onto whichever asset the quality
		/// level uses; the two stack rather than fight: MSAA for geometry and leaf edges, this over
		/// the finished image.
		/// </remarks>
		public enum AntialiasingOption
		{
			/// <summary>No edge smoothing. Cheapest, and what the camera currently ships with.</summary>
			Off = 0,

			/// <summary>Fast approximate. Very cheap, softens the whole image somewhat.</summary>
			Fast = 1,

			/// <summary>Subpixel morphological. Sharper than FXAA for a modest cost.</summary>
			Balanced = 2,

			/// <summary>Temporal. Best on still edges, and the only one that can ghost in motion.</summary>
			Temporal = 3,
		}

		/// <summary>
		/// Edge smoothing when nothing has been chosen.
		/// </summary>
		/// <remarks>
		/// SMAA rather than Off. The camera ships with antialiasing disabled, which is what made
		/// character silhouettes visibly stair-stepped; a default that looks broken is a poor one.
		/// Chosen over FXAA because it keeps texture detail instead of softening the whole frame,
		/// and over TAA because TAA ghosts on a camera that orbits the player.
		/// </remarks>
		public const AntialiasingOption DefaultAntialiasing = AntialiasingOption.Balanced;

		/// <summary>
		/// Applies the stored antialiasing mode to the live camera.
		/// </summary>
		public static void ApplySavedAntialiasing()
		{
			/* Clamped rather than cast straight through. The value comes from a text file the
			 * player can edit, and an out-of-range ordinal would reach the switch below as an
			 * unnamed enum value -- which the default arm already handles, but landing on the
			 * default by accident and by intent should not be the same code path. */
			int stored = Mathf.Clamp(
				ClientSettings.GetInt(ClientSettings.AntialiasingKey, (int)DefaultAntialiasing),
				(int)AntialiasingOption.Off,
				(int)AntialiasingOption.Temporal);

			ApplyAntialiasing((AntialiasingOption)stored);
		}

		/// <summary>
		/// Writes an antialiasing mode onto the camera.
		/// </summary>
		/// <param name="option">The mode to apply. An unrecognised value falls back to the default.</param>
		/// <returns><c>true</c> if a camera received it; <c>false</c> if there is none yet.</returns>
		public static bool ApplyAntialiasing(AntialiasingOption option)
		{
			Camera main = Camera.main;
			if (main == null)
			{
				return false;
			}

			UniversalAdditionalCameraData data = main.GetComponent<UniversalAdditionalCameraData>();
			if (data == null)
			{
				/* Not an error. A camera the pipeline is not driving has nothing to smooth, which is
				 * a legitimate configuration rather than a fault. */
				return false;
			}

			switch (option)
			{
				case AntialiasingOption.Off:
					data.antialiasing = AntialiasingMode.None;
					break;
				case AntialiasingOption.Fast:
					data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
					break;
				case AntialiasingOption.Temporal:
					data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
					break;
				case AntialiasingOption.Balanced:
				default:
					data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
					break;
			}

			/* SMAA is the only mode that reads this and is also the default, so it is set here
			 * rather than left at whatever the scene happened to author. */
			data.antialiasingQuality = AntialiasingQuality.High;
			/* The final image is eight bits a channel, and a dark sky's gradients — a storm at night, a deck under
			 * the moon — span only a few of its levels: without noise each level is a band with an edge. The
			 * pipeline's dither breaks the edges up for next to nothing. Set here, beside the antialiasing, so every
			 * scene's camera gets it whatever was authored on it. */
			data.dithering = true;
			return true;
		}

		/// <summary>
		/// Finds the <see cref="KCCCamera"/> on the main camera, if there is one yet.
		/// </summary>
		/// <remarks>
		/// Resolved on each call rather than cached. <c>Camera.main</c> answers differently across
		/// scene loads, and a cached reference to a camera from a previous session is the kind of
		/// stale handle that fails silently — the setting appears to save and never applies.
		/// </remarks>
		private static KCCCamera ResolveCamera()
		{
			Camera main = Camera.main;
			return main == null ? null : main.GetComponent<KCCCamera>();
		}
	}
}
