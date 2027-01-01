using System;
using System.Collections.Generic;
using KinematicCharacterController;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where the player's camera sits relative to their character.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Stored as a player setting (ClientCameraSettings), so the values are ours and never reordered: a saved file keeps
	/// its meaning across releases. The order the Options dropdown shows them in is separate.
	/// </para>
	/// <para>
	/// The character faces the camera's heading in every style (FacingMode.Camera); the styles differ only
	/// in where the view is taken from. Where the shots go is the same rule in all three: from the character's eye to the
	/// point under the crosshair (<see cref="AimConvergence"/>), which is what lets the view sit off the character's
	/// line at all.
	/// </para>
	/// </remarks>
	public enum KCCCameraStyle : byte
	{
		/// <summary>Centred behind the character, orbiting and zooming freely. The original camera.</summary>
		ThirdPerson = 0,

		/// <summary>Close behind and to the right of the character, looking past their shoulder.</summary>
		OverShoulder = 1,

		/// <summary>At the character's eyes.</summary>
		FirstPerson = 2,
	}

	/// <summary>
	/// The player's camera: follows, orbits, zooms and keeps out of walls, in one of three styles
	/// (<see cref="KCCCameraStyle"/>): third person, over the shoulder, or first person.
	/// </summary>
	/// <remarks>
	/// The camera decides only what the player sees. Where shots go is worked out from it each tick in
	/// KCCPlayer.PopulateInput (<see cref="AimConvergence"/>), which is what keeps them on the crosshair when the view is
	/// off the character's line.
	/// </remarks>
	public class KCCCamera : MonoBehaviour
	{
		[Header("Turning")]
		/// <summary>Degrees the view turns per unit of look input (the player's sensitivity is applied before it).</summary>
		[FormerlySerializedAs("RotationSpeed")]
		public float TurnSpeed = 1f;
		/// <summary>How quickly the view's rotation catches up with the input: very high means at once.</summary>
		[FormerlySerializedAs("RotationSharpness")]
		public float TurnSharpness = 10000f;
		/// <summary>Mirrors left-right look input.</summary>
		[FormerlySerializedAs("InvertX")]
		public bool InvertYaw = false;
		/// <summary>Mirrors up-down look input.</summary>
		[FormerlySerializedAs("InvertY")]
		public bool InvertPitch = false;
		/// <summary>The lowest the view may tilt, degrees (negative looks up from below).</summary>
		[Range(-89f, 89f)]
		[FormerlySerializedAs("MinVerticalAngle")]
		public float MinPitch = -89f;
		/// <summary>The highest the view may tilt, degrees.</summary>
		[Range(-89f, 89f)]
		[FormerlySerializedAs("MaxVerticalAngle")]
		public float MaxPitch = 89f;
		/// <summary>The tilt a new view starts at, degrees; kept inside <see cref="MinPitch"/>..<see cref="MaxPitch"/>.</summary>
		[Range(-89f, 89f)]
		[FormerlySerializedAs("DefaultVerticalAngle")]
		public float StartPitch = 20f;
		/// <summary>True to carry the view round with a moving platform the character rides (PlayerInputController).</summary>
		[FormerlySerializedAs("RotateWithPhysicsMover")]
		public bool TurnWithMover = false;

		[Header("Zoom")]
		/// <summary>Third person's boom length when the view is first taken, metres.</summary>
		[FormerlySerializedAs("DefaultDistance")]
		public float StartZoom = 6f;
		/// <summary>Third person's shortest boom, metres.</summary>
		[FormerlySerializedAs("MinDistance")]
		public float MinZoom = 0f;
		/// <summary>Third person's longest boom, metres.</summary>
		[FormerlySerializedAs("MaxDistance")]
		public float MaxZoom = 10f;
		/// <summary>
		/// Metres one notch of the scroll wheel changes the boom by.
		/// </summary>
		/// <remarks>
		/// This is a distance per notch, not a rate: the scroll delta arrives normalised to -1..1
		/// (the Input System's default <c>ScrollDeltaBehavior</c>), so one notch moves the camera
		/// by exactly this much before smoothing.
		///
		/// Half a unit, down from five. Over the usual 0-10 range five gave two notches from fully
		/// in to fully out, so the wheel behaved as a toggle rather than a zoom and no intermediate
		/// framing was reachable. The value only reads as a "speed" if the delta is a rate; it is
		/// not, which is what made 5 look reasonable.
		/// </remarks>
		[FormerlySerializedAs("DistanceMovementSpeed")]
		public float ZoomStep = 0.5f;
		/// <summary>How quickly the boom eases to the zoom asked for when nothing is in the way.</summary>
		[FormerlySerializedAs("DistanceMovementSharpness")]
		public float ZoomSharpness = 10f;

		[Header("Follow")]
		/// <summary>How quickly the view's pivot follows the anchor: very high means rigidly.</summary>
		[FormerlySerializedAs("FollowingSharpness")]
		public float FollowSharpness = 10000f;
		/// <summary>Third person only: metres the view is shifted to its right (x) and up (y), after the boom is placed.</summary>
		[FormerlySerializedAs("FollowPointFraming")]
		public Vector2 FramingOffset = Vector2.zero;

		[Header("Occlusion")]
		/// <summary>Radius of the sphere swept along the boom to keep the view out of walls and ground.</summary>
		[FormerlySerializedAs("ObstructionCheckRadius")]
		public float OcclusionRadius = 0.28f;
		/// <summary>How much farther in front of a wall than it has to the view stops, metres: rock is drawn a little before what is solid of it.</summary>
		public float OcclusionClearance = 0.15f;
		/// <summary>The layers that can pull the view in.</summary>
		[FormerlySerializedAs("ObstructionLayers")]
		public LayerMask OcclusionLayers = -1;
		/// <summary>How quickly the boom shortens to clear something in the way: very high means at once.</summary>
		[FormerlySerializedAs("ObstructionSharpness")]
		public float OcclusionSharpness = 10000f;

		/// <summary>The bare ground under a point and the drawn snow surface over it; false where no snow lies on the ground there.</summary>
		public delegate bool SnowSurfaceQuery(Vector3 point, out float ground, out float surface);

		/// <summary>
		/// Where the snow's drawn surface stands, installed by the weather (it lives in a module this core camera does not
		/// know). The terrain shader lifts the ground under snow, a metre and more in a deep pack, while the terrain collider
		/// stays at the bare ground: a camera that only met the collider went down through the white surface and showed the
		/// world from under it. Null: nothing lies on the ground to keep out of.
		/// </summary>
		public static SnowSurfaceQuery SnowSurfaceAt;

		/// <summary>Metres between the boom's samples of the snow surface: a drift bends over metres, not centimetres.</summary>
		private const float SnowSampleSpacing = 0.5f;

		/// <summary>The most samples a boom takes of the snow surface in a frame, however long it is.</summary>
		private const int MaxSnowSamples = 40;
		/// <summary>The character's own colliders: the boom passes through them.</summary>
		[FormerlySerializedAs("IgnoredColliders")]
		public List<Collider> SeeThroughColliders = new List<Collider>();

		[Header("Over Shoulder")]
		/// <summary>
		/// Where the view pivots in <see cref="KCCCameraStyle.OverShoulder"/>, from the follow point: metres to the
		/// camera's right (x) and up (y).
		/// </summary>
		/// <remarks>
		/// The pivot is moved out sideways before the camera is pulled back from it, and that sideways move is itself
		/// cast against the world (<see cref="ResolvePivot"/>): a shoulder against a wall brings the view in towards the
		/// character instead of putting it through the wall.
		/// </remarks>
		public Vector2 ShoulderOffset = new Vector2(0.55f, 0.2f);
		/// <summary>Distance behind the shoulder when the style is first taken.</summary>
		public float ShoulderDefaultDistance = 2.5f;
		/// <summary>Closest the wheel brings the view to the shoulder.</summary>
		public float ShoulderMinDistance = 1.25f;
		/// <summary>Farthest the wheel takes the view from the shoulder.</summary>
		public float ShoulderMaxDistance = 4f;
		/// <summary>
		/// True to look past the LEFT shoulder: <see cref="ShoulderOffset"/>'s sideways part is mirrored. Changing it
		/// slides the view across rather than jumping (<see cref="ShoulderSwapSharpness"/>).
		/// </summary>
		public bool ShoulderLeft = false;
		/// <summary>How quickly the view slides to the other shoulder (higher = snappier).</summary>
		public float ShoulderSwapSharpness = 12f;

		/// <summary>
		/// The farthest the shoulder pivot may sit from the follow point, metres, whatever the player configures.
		/// </summary>
		/// <remarks>
		/// A view bound, not an aim one: the shot no longer depends on where the shoulder is
		/// (<see cref="ShoulderDisplacement"/>). Kept so a hand-edited settings file cannot put the view a body's width
		/// away from the character, where the follow point's own obstruction cast would no longer protect it.
		/// </remarks>
		public const float MaxShoulderReach = 1f;

		/// <summary>The sideways sign the view is easing toward: +1 right shoulder, -1 left.</summary>
		private float shoulderSide = 1f;

		[Header("First Person")]
		/// <summary>
		/// Eye height above the character's feet when no motor has been given (<see cref="EyeMotor"/>). With one, the
		/// eye is the one shots are aimed from (<see cref="CharacterAimOrigin"/>), so the view and the aim share it.
		/// </summary>
		public float FallbackEyeHeight = 1.6f;

		/// <summary>
		/// The style in effect. Set through <see cref="SetStyle"/>, which keeps each style's own zoom.
		/// </summary>
		public KCCCameraStyle Style { get; private set; } = KCCCameraStyle.ThirdPerson;

		/// <summary>
		/// The motor of the character being followed, for its eye height in first person. Optional: without it the
		/// eye is <see cref="FallbackEyeHeight"/> above the feet.
		/// </summary>
		public KinematicCharacterMotor EyeMotor { get; set; }

		/// <summary>The third-person zoom, kept while another style is in use so returning to it restores the framing.</summary>
		private float thirdPersonDistance = -1f;
		/// <summary>The over-the-shoulder zoom, kept the same way.</summary>
		private float shoulderDistance = -1f;

		/// <summary>
		/// The camera's transform.
		/// </summary>
		public Transform CameraTransform { get; private set; }
		/// <summary>
		/// The transform the camera follows/orbits around.
		/// </summary>
		public Transform Anchor { get; private set; }

		/// <summary>
		/// The current planar (horizontal) direction of the camera.
		/// </summary>
		public Vector3 Heading { get; set; }
		/// <summary>
		/// The target camera distance (zoom).
		/// </summary>
		public float ZoomDistance { get; set; }

		/// <summary>
		/// How far the view's pivot was moved off the follow point by the shoulder this update: zero in third and first
		/// person.
		/// </summary>
		/// <remarks>
		/// The crosshair's ray passes through the pivot, so over the shoulder it runs this far beside the character. The
		/// owner's aim takes it back out of the launch line (KCCPlayer.ResolveOwnerAim), so a projectile leaves the
		/// character exactly as it does in third person, and only the view sits off to the side.
		/// </remarks>
		public Vector3 ShoulderDisplacement { get; private set; }

		/// <summary>
		/// True if camera distance is currently obstructed.
		/// </summary>
		private bool boomBlocked;
		/// <summary>
		/// The current camera distance.
		/// </summary>
		private float boomLength;
		/// <summary>
		/// The current target vertical angle.
		/// </summary>
		private float pitch;
		/// <summary>
		/// Buffer the obstruction sphere cast fills. Grown through
		/// <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/> rather than fixed.
		/// </summary>
		private RaycastHit[] occlusionHits = new RaycastHit[TargetOrdering.QueryBufferSize(0)];
		/// <summary>
		/// The current position the camera is following.
		/// </summary>
		private Vector3 smoothedAnchor;

		/// <summary>The values a frame eases, as they stood before it.</summary>
		private struct EasedState
		{
			/// <summary>The camera's rotation.</summary>
			public Quaternion Rotation;
			/// <summary><see cref="smoothedAnchor"/>.</summary>
			public Vector3 SmoothedAnchor;
			/// <summary><see cref="boomLength"/>.</summary>
			public float BoomLength;
			/// <summary><see cref="boomBlocked"/>.</summary>
			public bool BoomBlocked;
			/// <summary><see cref="shoulderSide"/>.</summary>
			public float ShoulderSide;
		}

		/// <summary>What the last <see cref="ApplyInput"/> eased from: <see cref="FollowDrawnAnchor"/> starts there again.</summary>
		private EasedState frameStart;
		/// <summary>False until an <see cref="ApplyInput"/> has run for the current anchor.</summary>
		private bool hasFrameStart;

		/// <summary>
		/// The position authored in the scene, captured in <see cref="Awake"/> before anything can
		/// have moved the camera. What <see cref="ReleaseFollowTarget"/> puts back.
		/// </summary>
		private Vector3 restPosition;
		/// <summary>The camera this places, and the near plane it was authored with.</summary>
		private Camera lens;
		private float authoredNear;
		/// <summary>
		/// The rotation authored in the scene. See <see cref="restPosition"/>.
		/// </summary>
		private Quaternion restRotation;

		/// <summary>Keeps the starting zoom and tilt inside their limits as they are edited.</summary>
		private void OnValidate()
		{
			StartPitch = Mathf.Clamp(StartPitch, MinPitch, MaxPitch);
			StartZoom = Mathf.Clamp(StartZoom, MinZoom, MaxZoom);
		}

		/// <summary>Records the authored pose and puts the view into its unclaimed state.</summary>
		private void Awake()
		{
			CameraTransform = transform;

			/* Captured here rather than by whoever later wants the camera back where it started.
			 * This is the last moment before anything in the game can have moved it, and the pose
			 * belongs to the object that has to restore it. */
			restPosition = CameraTransform.position;
			restRotation = CameraTransform.rotation;
			TryGetComponent(out lens);
			authoredNear = lens != null ? lens.nearClipPlane : 0f;

			ResetMotionState();
		}

		/// <summary>The share of <see cref="OcclusionRadius"/> the near plane's corners may reach out to.</summary>
		private const float NearCornerShare = 0.9f;

		/// <summary>
		/// The near plane whose corners stay within <paramref name="radius"/> of the camera, never farther than
		/// <paramref name="authored"/>.
		/// </summary>
		/// <remarks>
		/// The boom keeps a sphere of <see cref="OcclusionRadius"/> clear of every wall. What is cut away is the near plane's
		/// rectangle, whose corners lie farther out than the plane itself, the more so the wider the picture: past the sphere
		/// they cut into a wall the camera only slides along, and one looks through it.
		/// </remarks>
		/// <param name="authored">The near plane the scene gives the camera, metres.</param>
		/// <param name="radius">The sphere kept clear, metres.</param>
		/// <param name="verticalDegrees">The camera's vertical field of view.</param>
		/// <param name="aspect">Width over height of the picture.</param>
		public static float NearPlaneWithin(float authored, float radius, float verticalDegrees, float aspect)
		{
			float up = Mathf.Tan(Mathf.Clamp(verticalDegrees, 1f, 170f) * 0.5f * Mathf.Deg2Rad), aside = up * Mathf.Max(0.1f, aspect);
			return Mathf.Clamp(radius * NearCornerShare / Mathf.Sqrt(1f + up * up + aside * aside), 0.03f, Mathf.Max(0.03f, authored));
		}

		/// <summary>
		/// How far from the camera the near plane's corners may reach where there is room, metres. What is left of
		/// <see cref="OcclusionRadius"/> is for what is drawn of a wall before what is solid of it: rock bulges, stones stand
		/// out, trims run along it.
		/// </summary>
		private const float NearReach = 0.1f;

		/// <summary>The share of the room there is round the camera that the near plane's corners take where there is less.</summary>
		private const float NearRoomShare = 0.35f;

		/// <summary>At the eye there is no boom and the near plane is the authored one, which also leaves the head out of the view.</summary>
		/// <param name="room">How far it is from the camera to the nearest thing it may not look into (<see cref="RoomAt"/>).</param>
		private void FitNearPlane(float room)
		{
			if (lens == null || lens.orthographic)
			{
				return;
			}
			float near = Style == KCCCameraStyle.FirstPerson ? authoredNear : NearPlaneWithin(authoredNear, Mathf.Min(NearReach, room * NearRoomShare), lens.fieldOfView, lens.aspect);
			if (Mathf.Abs(lens.nearClipPlane - near) > 1e-4f)
			{
				lens.nearClipPlane = near;
			}
		}

		/// <summary>
		/// Returns every field that decides where the camera sits and which way it looks to the
		/// values it holds before a character claims it.
		/// </summary>
		private void ResetMotionState()
		{
			/* The style survives (it is the player's setting, applied once at boot), but the zoom each style
			 * remembered belonged to the session that just ended. */
			thirdPersonDistance = -1f;
			shoulderDistance = -1f;
			boomLength = StyleStartZoom(Style);
			ZoomDistance = boomLength;

			pitch = 0f;

			Heading = Vector3.forward;

			boomBlocked = false;
			hasFrameStart = false;
			smoothedAnchor = Vector3.zero;
			shoulderSide = ShoulderLeft ? -1f : 1f;
			ShoulderDisplacement = Vector3.zero;
		}

		/// <summary>
		/// Gives the camera the point it orbits (the character's camera anchor); null leaves it unanchored.
		/// </summary>
		/// <remarks>
		/// The view starts out looking the way the anchor faces, with its pivot already at the anchor, so the first frame
		/// does not sweep in from wherever the camera was.
		/// </remarks>
		/// <param name="anchor">The point to orbit.</param>
		public void SetAnchor(Transform anchor)
		{
			Anchor = anchor;
			if (anchor == null)
			{
				return;
			}
			Heading = anchor.forward;
			smoothedAnchor = anchor.position;
			hasFrameStart = false;
		}

		/// <summary>
		/// Detaches the camera from the character it was following and puts it back where the scene
		/// authored it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Called when the world is left. Writing the transform from outside does not accomplish
		/// this: every <see cref="ApplyInput"/> re-derives both the position and the rotation
		/// from this component's own state, so a pose written from a teardown path is undone by the
		/// next LateUpdate and the camera ends up framed from wherever the player logged out.
		/// Clearing <see cref="Anchor"/> is what makes the restore stick — every update
		/// returns early from then on.
		/// </para>
		/// <para>
		/// Not a one-way door. <see cref="SetAnchor"/> is how the next character adopts the
		/// camera, and it re-seeds the direction from that character, so the state reset here is not
		/// something a later session inherits.
		/// </para>
		/// </remarks>
		public void ReleaseFollowTarget()
		{
			Anchor = null;
			EyeMotor = null;

			/* Cleared rather than kept: these were the departed character's own colliders, and the
			 * next character contributes its own on bind. Holding them would keep a list of
			 * destroyed objects alive for the remainder of the session. */
			SeeThroughColliders.Clear();

			ResetMotionState();

			CameraTransform.SetPositionAndRotation(restPosition, restRotation);
			if (lens != null)
			{
				lens.nearClipPlane = authoredNear;
			}
		}

		/// <summary>
		/// Moves the view for one frame: turns it by the look input, zooms it by the wheel, follows the anchor, keeps the
		/// boom out of the world and places the camera.
		/// </summary>
		/// <param name="deltaTime">Frame time, seconds.</param>
		/// <param name="zoomInput">Scroll wheel notches this frame (positive zooms out).</param>
		/// <param name="lookInput">Look input this frame: x turns, y tilts.</param>
		public void ApplyInput(float deltaTime, float zoomInput, Vector3 lookInput)
		{
			if (!Anchor)
			{
				return;
			}

			Turn(ApplyInversion(lookInput));
			StepZoom(zoomInput);

			frameStart = new EasedState
			{
				Rotation = CameraTransform.rotation,
				SmoothedAnchor = smoothedAnchor,
				BoomLength = boomLength,
				BoomBlocked = boomBlocked,
				ShoulderSide = shoulderSide,
			};
			hasFrameStart = true;

			Place(deltaTime);
		}

		/// <summary>
		/// Places the view again in a frame <see cref="ApplyInput"/> already ran in, from where the anchor is now.
		/// </summary>
		/// <remarks>
		/// For a frame that ticks: the view is moved before the tick, so the tick's aim is traced along it, while the
		/// character's smoother puts the anchor where this frame draws it only after the tick. Left at the pre-tick pose the
		/// view stood on the last tick's boundary for that one frame, up to a frame of movement behind the character it
		/// follows, and the whole world shook at the tick rate. Every eased value starts again from what it was before the
		/// frame, so nothing is eased twice, and the look and zoom input are not taken again.
		/// </remarks>
		/// <param name="deltaTime">The same frame time <see cref="ApplyInput"/> was given, seconds.</param>
		public void FollowDrawnAnchor(float deltaTime)
		{
			if (!Anchor || !hasFrameStart)
			{
				return;
			}
			CameraTransform.rotation = frameStart.Rotation;
			smoothedAnchor = frameStart.SmoothedAnchor;
			boomLength = frameStart.BoomLength;
			boomBlocked = frameStart.BoomBlocked;
			shoulderSide = frameStart.ShoulderSide;

			Place(deltaTime);
		}

		/// <summary>Eases the view to its heading, tilt, anchor and boom over a frame, and puts the camera there.</summary>
		/// <param name="deltaTime">Frame time, seconds.</param>
		private void Place(float deltaTime)
		{
			Quaternion view = EaseToHeading(deltaTime);
			CameraTransform.rotation = view;
			TrackAnchor(deltaTime);

			PhysicsScene physicsScene = ResolvePhysicsScene();

			// The view slides to the other shoulder rather than jumping a body's width.
			float side = ShoulderLeft ? -1f : 1f;
			shoulderSide = Style == KCCCameraStyle.OverShoulder
				? Mathf.Lerp(shoulderSide, side, 1f - Mathf.Exp(-ShoulderSwapSharpness * deltaTime))
				: side;

			// Where the view turns about this frame: the follow point, the shoulder, or the eye.
			Vector3 pivot = ResolvePivot(physicsScene);
			ShoulderDisplacement = Style == KCCCameraStyle.OverShoulder ? pivot - smoothedAnchor : Vector3.zero;

			if (Style == KCCCameraStyle.FirstPerson)
			{
				/* At the eye there is no boom to obstruct. The distance is dropped at once rather than eased, so the view
				 * never passes through the character's own head on the way in; leaving first person eases back out from
				 * zero as any zoom does. */
				boomLength = 0f;
				boomBlocked = false;
				CameraTransform.position = pivot;
				FitNearPlane(OcclusionRadius);
				return;
			}

			ResolveOcclusion(physicsScene, pivot, deltaTime);
			CameraTransform.position = KeepClear(physicsScene, pivot, view, out float room);
			FitNearPlane(room);
		}

		/// <summary>How many places between where the boom ends and the pivot are tried when it ends too close to something.</summary>
		private const int ClearTries = 8;

		/// <summary>
		/// Where the camera goes once the boom has its length: there, if nothing is nearer than the boom's sphere is wide; else at
		/// the farthest place along the boom where that is so, or where there is the most room.
		/// </summary>
		/// <remarks>
		/// The sphere swept along the boom tells nothing of what it began in: with the pivot close under a roof or in a corner it
		/// is a far thinner one that goes on, and it may end with a wall right beside the view. So the end is looked at by itself.
		/// </remarks>
		private Vector3 KeepClear(PhysicsScene physicsScene, Vector3 pivot, Quaternion view, out float room)
		{
			Vector3 at = PlaceOnBoom(physicsScene, pivot, view, boomLength);
			room = RoomAt(physicsScene, at);
			if (room >= OcclusionRadius)
			{
				return at;
			}
			float whole = boomLength, best = boomLength;
			for (int i = 1; i <= ClearTries && room < OcclusionRadius; i++)
			{
				float length = whole * (1f - i / (float)ClearTries);
				Vector3 nearer = PlaceOnBoom(physicsScene, pivot, view, length);
				float there = RoomAt(physicsScene, nearer);
				if (there > room)
				{
					(at, room, best) = (nearer, there, length);
				}
			}
			if (best < whole)
			{
				boomLength = best;
				boomBlocked = true;
			}
			return at;
		}

		/// <summary>What <see cref="RoomAt"/> tries, of <see cref="OcclusionRadius"/>, from the widest down.</summary>
		private static readonly float[] RoomShares = { 1f, 0.75f, 0.5f, 0.3f, 0.15f };

		/// <summary>The colliders <see cref="RoomAt"/> finds: with the character's own among them there is still space for one that is not.</summary>
		private Collider[] roomHits = new Collider[TargetOrdering.QueryBufferSize(0)];

		/// <summary>How wide a sphere fits round a place without touching anything that can stop the view: <see cref="OcclusionRadius"/>, one of its <see cref="RoomShares"/>, or 0.</summary>
		private float RoomAt(PhysicsScene physicsScene, Vector3 at)
		{
			foreach (float share in RoomShares)
			{
				// A hair less than was swept: a sphere that came to rest against a wall touches it.
				float radius = OcclusionRadius * share;
				int count;
				do
				{
					count = physicsScene.OverlapSphere(at, radius - 0.01f, roomHits, OcclusionLayers, QueryTriggerInteraction.Ignore);
				}
				while (TargetOrdering.TryGrowQueryBuffer(ref roomHits, count));
				bool free = true;
				for (int i = 0; i < count && free; i++)
				{
					free = IsColliderIgnored(roomHits[i]);
				}
				if (free)
				{
					return radius;
				}
			}
			return 0f;
		}

		/// <summary>
		/// Changes where the view is taken from, keeping the zoom each style was left at.
		/// </summary>
		/// <remarks>
		/// Safe before a character has claimed the camera: the style is held and used from the first update. The view's
		/// heading and pitch are untouched, so switching never turns the player.
		/// </remarks>
		/// <param name="style">The style to use. An undefined value is taken as <see cref="KCCCameraStyle.ThirdPerson"/>.</param>
		public void SetStyle(KCCCameraStyle style)
		{
			if (!Enum.IsDefined(typeof(KCCCameraStyle), style))
			{
				style = KCCCameraStyle.ThirdPerson;
			}
			if (style == Style)
			{
				return;
			}

			switch (Style)
			{
				case KCCCameraStyle.ThirdPerson:
					thirdPersonDistance = ZoomDistance;
					break;
				case KCCCameraStyle.OverShoulder:
					shoulderDistance = ZoomDistance;
					break;
			}

			Style = style;

			float remembered = style == KCCCameraStyle.ThirdPerson ? thirdPersonDistance
				: style == KCCCameraStyle.OverShoulder ? shoulderDistance
				: 0f;
			ZoomDistance = Mathf.Clamp(remembered >= 0f ? remembered : StyleStartZoom(style), ActiveMinZoom, ActiveMaxZoom);
		}

		/// <summary>The distance a style starts at.</summary>
		private float StyleStartZoom(KCCCameraStyle style)
		{
			switch (style)
			{
				case KCCCameraStyle.OverShoulder:
					return ShoulderDefaultDistance;
				case KCCCameraStyle.FirstPerson:
					return 0f;
				default:
					return StartZoom;
			}
		}

		/// <summary>The closest the wheel may bring the view, in the current style.</summary>
		public float ActiveMinZoom => Style == KCCCameraStyle.OverShoulder ? ShoulderMinDistance
			: Style == KCCCameraStyle.FirstPerson ? 0f
			: MinZoom;

		/// <summary>The farthest the wheel may take the view, in the current style.</summary>
		public float ActiveMaxZoom => Style == KCCCameraStyle.OverShoulder ? Mathf.Max(ShoulderMinDistance, ShoulderMaxDistance)
			: Style == KCCCameraStyle.FirstPerson ? 0f
			: MaxZoom;

		/// <summary>
		/// The point the view turns about this frame, and is pulled back from.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Third person:</b> the follow point.
		/// </para>
		/// <para>
		/// <b>Over the shoulder:</b> the follow point moved by <see cref="ShoulderOffset"/>, to the view's right and up
		/// the character. The move is cast first: pulling the camera back from a shoulder that is already inside a wall
		/// would start the boom's own cast inside it, and a cast that starts inside a collider does not report it.
		/// </para>
		/// <para>
		/// <b>First person:</b> the eye, measured up from the character's feet as drawn (the follow point's parent, the
		/// smoothed mesh root) by the same height shots are aimed from, so the view moves as smoothly as the body and
		/// sits where the aim begins.
		/// </para>
		/// </remarks>
		private Vector3 ResolvePivot(PhysicsScene physicsScene)
		{
			switch (Style)
			{
				case KCCCameraStyle.FirstPerson:
					{
						Transform feet = Anchor.parent;
						float eyeHeight = EyeMotor != null ? CharacterAimOrigin.EyeHeight(EyeMotor) : FallbackEyeHeight;
						return feet != null
							? feet.position + Anchor.up * eyeHeight
							: smoothedAnchor;
					}
				case KCCCameraStyle.OverShoulder:
					{
						Vector3 offset = Vector3.ClampMagnitude(
							CameraTransform.right * (ShoulderOffset.x * shoulderSide) + Anchor.up * ShoulderOffset.y,
							MaxShoulderReach);
						float length = offset.magnitude;
						if (length < 1e-4f)
						{
							return smoothedAnchor;
						}
						Vector3 direction = offset / length;
						float clear = NearestOccluder(physicsScene, smoothedAnchor, direction, length);
						return smoothedAnchor + direction * Mathf.Min(length, clear);
					}
				default:
					return smoothedAnchor;
			}
		}

		/// <summary>The share of the remaining gap closed this frame by an exponential ease of the given sharpness.</summary>
		private static float Ease(float sharpness, float deltaTime) => 1f - Mathf.Exp(-sharpness * deltaTime);

		/// <summary>The look input with the player's inversion settings applied.</summary>
		private Vector3 ApplyInversion(Vector3 look)
		{
			look.x = InvertYaw ? -look.x : look.x;
			look.y = InvertPitch ? -look.y : look.y;
			return look;
		}

		/// <summary>
		/// Turns the view's heading and tilt by this frame's look input.
		/// </summary>
		/// <remarks>
		/// The heading turns about the anchor's up and is laid back onto the anchor's horizontal plane each frame, so it
		/// follows a character standing on a tilted platform; the tilt is kept as an angle, held inside its limits.
		/// </remarks>
		private void Turn(Vector3 look)
		{
			Vector3 up = Anchor.up;
			Heading = Quaternion.Euler(up * (look.x * TurnSpeed)) * Heading;
			Heading = Vector3.Cross(up, Vector3.Cross(Heading, up));
			pitch = Mathf.Clamp(pitch - look.y * TurnSpeed, MinPitch, MaxPitch);
		}

		/// <summary>The rotation the view eases to this frame, toward its <see cref="Heading"/> and tilt.</summary>
		private Quaternion EaseToHeading(float deltaTime)
		{
			Quaternion wanted = Quaternion.LookRotation(Heading, Anchor.up) * Quaternion.Euler(pitch, 0f, 0f);
			return Quaternion.Slerp(CameraTransform.rotation, wanted, Ease(TurnSharpness, deltaTime));
		}

		/// <summary>
		/// Moves the zoom asked for by the wheel, within the current style's limits. A wheel turned while something holds
		/// the boom in starts from where the camera actually is, not from the longer zoom it could not reach.
		/// </summary>
		private void StepZoom(float zoomInput)
		{
			float from = boomBlocked && Mathf.Abs(zoomInput) > 0f ? boomLength : ZoomDistance;
			ZoomDistance = Mathf.Clamp(from + zoomInput * ZoomStep, ActiveMinZoom, ActiveMaxZoom);
		}

		/// <summary>Eases the view's pivot toward the anchor.</summary>
		private void TrackAnchor(float deltaTime)
		{
			smoothedAnchor = Vector3.Lerp(smoothedAnchor, Anchor.position, Ease(FollowSharpness, deltaTime));
		}

		/// <summary>
		/// Shortens the boom to the nearest thing behind the pivot, or eases it back out to the zoom asked for.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The cast runs in the physics scene the character lives in, not the default one.</b>
		/// Where a world scene has its own physics (<c>LocalPhysicsMode.Physics3D</c>, as each scene
		/// instance on the server does), the terrain, the walls and every other collider of the world
		/// sit in a private <see cref="PhysicsScene"/>. The static <c>Physics.*</c> queries only ever
		/// see the default scene, so a sphere cast through them would match nothing there however
		/// close the geometry was: the camera would keep its full distance and travel straight
		/// through the world. The client loads its world scene into the default physics scene.
		/// Resolving the scene from <see cref="Anchor"/> points the cast at the colliders the player
		/// is actually standing among either way.
		/// </para>
		/// <para>
		/// <b>The direction is this frame's rotation, not the camera's own position.</b> Deriving it
		/// from where the camera currently sits lags a frame behind the rotation the player just
		/// gave — and on the first update after a character claims the camera it is not a camera
		/// direction at all, it is the pose the scene authored. <see cref="ApplyInput"/> has
		/// already applied the rotation by the time this runs, so the camera is about to be placed
		/// backwards along <c>CameraTransform.forward</c> and that is the ray to test.
		/// </para>
		/// </remarks>
		/// <param name="physicsScene">The physics scene the character lives in (<see cref="ResolvePhysicsScene"/>).</param>
		/// <param name="pivot">Where the boom starts: the follow point, or the shoulder (<see cref="ResolvePivot"/>).</param>
		/// <param name="deltaTime">Frame time.</param>
		private void ResolveOcclusion(PhysicsScene physicsScene, Vector3 pivot, float deltaTime)
		{
			Vector3 back = -CameraTransform.forward;
			// Looked for a clearance farther than the view goes back, so it is eased in on the way to a wall and never jumps.
			float nearest = ShortOf(NearestOccluder(physicsScene, pivot, back, ZoomDistance + OcclusionClearance), OcclusionClearance);
			if (nearest >= ZoomDistance)
			{
				nearest = Mathf.Infinity;
			}
			// The snow lying on the ground stops the boom too, short of whatever the cast met.
			nearest = Mathf.Min(nearest, NearestSnowSurface(pivot, back, Mathf.Min(nearest, ZoomDistance)));

			boomBlocked = nearest < Mathf.Infinity;
			boomLength = boomBlocked
				? Mathf.Lerp(boomLength, nearest, Ease(OcclusionSharpness, deltaTime))
				: Mathf.Lerp(boomLength, ZoomDistance, Ease(ZoomSharpness, deltaTime));
		}

		/// <summary>Where the view stops before a wall it meets at <paramref name="met"/>: the clearance short of it, less where there is little room.</summary>
		internal static float ShortOf(float met, float clearance) => met - Mathf.Min(clearance, met * 0.25f);

		/// <summary>
		/// How far a sphere of <see cref="OcclusionRadius"/> travels from <paramref name="origin"/> before it
		/// touches something that is not the character's own; infinity when nothing is in reach.
		/// </summary>
		/// <remarks>
		/// A sphere that begins inside a collider is told nothing of it: under a low roof, or crouched beneath one, the pivot
		/// is nearer to it than the radius, and the boom would go straight through. A finer sphere from the same place is not
		/// inside it yet and meets it.
		/// </remarks>
		private float NearestOccluder(PhysicsScene physicsScene, Vector3 origin, Vector3 direction, float maxDistance)
		{
			float nearest = NearestOccluder(physicsScene, origin, direction, maxDistance, OcclusionRadius, out bool inside);
			if (inside)
			{
				float fine = OcclusionRadius * FineCastShare;
				float met = NearestOccluder(physicsScene, origin, direction, maxDistance, fine, out _);
				// As far off what it met as the full sphere would have been, or at the pivot when there is no room for that.
				nearest = Mathf.Min(nearest, Mathf.Max(0f, met - (OcclusionRadius - fine)));
			}
			return nearest;
		}

		/// <summary>The size of the finer sphere, of <see cref="OcclusionRadius"/>.</summary>
		private const float FineCastShare = 0.1f;

		private float NearestOccluder(PhysicsScene physicsScene, Vector3 origin, Vector3 direction, float maxDistance, float radius, out bool inside)
		{
			inside = false;
			if (maxDistance <= 0f)
			{
				return Mathf.Infinity;
			}

			/* A non-allocating query that comes back full has already discarded results in broadphase
			 * order, and the one it discarded may be the closest — which is the only entry this method
			 * reads. Grow until it stops coming back full. */
			int hitCount;
			while (true)
			{
				hitCount = physicsScene.SphereCast(origin, radius, direction, occlusionHits, maxDistance, OcclusionLayers, QueryTriggerInteraction.Ignore);
				if (!TargetOrdering.TryGrowQueryBuffer(ref occlusionHits, hitCount))
				{
					break;
				}
			}

			float closest = Mathf.Infinity;
			for (int i = 0; i < hitCount; i++)
			{
				if (IsColliderIgnored(occlusionHits[i].collider))
				{
					continue;
				}
				if (!(occlusionHits[i].distance > 0f))
				{
					inside = true;
				}
				else if (occlusionHits[i].distance < closest)
				{
					closest = occlusionHits[i].distance;
				}
			}
			return closest;
		}

		/// <summary>
		/// How far along the boom the camera (a sphere of <see cref="OcclusionRadius"/>, placed as
		/// <see cref="PlaceOnBoom"/> places it) can go before it enters the snow lying on the ground
		/// (<see cref="SnowSurfaceAt"/>); infinity when it never does within <paramref name="maxDistance"/>.
		/// </summary>
		/// <remarks>
		/// Sampled every <see cref="SnowSampleSpacing"/> and the crossing interpolated between the last sample above the surface
		/// and the first under it. Only the layer between the bare ground and the snow's surface counts: a point under the bare
		/// ground is the collider's business (the cast already stopped there) or inside a cave, whose roof the terrain's
		/// heightmap runs over. A pivot already under the surface (a character waist-deep in a drift) leaves the boom alone:
		/// there is nowhere short of it to pull the camera back to.
		/// </remarks>
		private float NearestSnowSurface(Vector3 origin, Vector3 direction, float maxDistance)
		{
			SnowSurfaceQuery query = SnowSurfaceAt;
			if (query == null)
			{
				return Mathf.Infinity;
			}
			return SnowCrossing(query, origin + FramingShift(), direction, maxDistance, OcclusionRadius);
		}

		/// <summary>
		/// How far a sphere of <paramref name="radius"/> goes from <paramref name="origin"/> along <paramref name="direction"/>
		/// before it enters the snow <paramref name="query"/> describes; infinity when it does not within
		/// <paramref name="maxDistance"/>, or when it starts inside it.
		/// </summary>
		public static float SnowCrossing(SnowSurfaceQuery query, Vector3 origin, Vector3 direction, float maxDistance, float radius)
		{
			if (query == null || maxDistance <= 0f || float.IsInfinity(maxDistance) || float.IsNaN(maxDistance))
			{
				return Mathf.Infinity;
			}
			float previousGap = SnowGap(query, origin, radius);
			if (previousGap < 0f)
			{
				return Mathf.Infinity;
			}
			int count = Mathf.Clamp(Mathf.CeilToInt(maxDistance / SnowSampleSpacing), 1, MaxSnowSamples);
			float step = maxDistance / count;
			for (int i = 1; i <= count; i++)
			{
				float gap = SnowGap(query, origin + direction * (step * i), radius);
				if (gap < 0f)
				{
					// Where the boom crossed the surface; the last sample's distance when that one was outside the layer.
					float t = float.IsPositiveInfinity(previousGap) ? 0f : previousGap / (previousGap - gap);
					return step * (i - 1 + t);
				}
				previousGap = gap;
			}
			return Mathf.Infinity;
		}

		/// <summary>
		/// How far a sphere of <paramref name="radius"/> at <paramref name="point"/> clears the snow's surface, metres (negative
		/// inside the snow); positive infinity where no snow lies or the point is under the bare ground.
		/// </summary>
		private static float SnowGap(SnowSurfaceQuery query, Vector3 point, float radius)
		{
			if (!query(point, out float ground, out float surface) || point.y < ground)
			{
				return float.PositiveInfinity;
			}
			return point.y - radius - surface;
		}

		/// <summary>
		/// Checks if the given collider should be ignored for obstruction checks.
		/// </summary>
		/// <param name="collider">Collider to check.</param>
		/// <returns>True if ignored, false otherwise.</returns>
		private bool IsColliderIgnored(Collider collider)
		{
			return SeeThroughColliders.Contains(collider);
		}

		/// <summary>
		/// The physics scene the obstruction cast has to run in: the one the character being followed
		/// lives in.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The scene is taken from <see cref="Anchor"/> rather than from this component's own
		/// <c>gameObject</c>. The camera is persistent — it is authored in ClientPreboot and outlives
		/// every world — while the character is spawned into a world scene, and when those are two
		/// different physics scenes the camera's own answers with the default one. The default scene
		/// holds none of the world's colliders, so a cast made there matches nothing at all.
		/// </para>
		/// <para>
		/// The <c>IsValid</c> check is not decoration: <c>Scene.GetPhysicsScene</c> throws on an
		/// invalid scene instead of answering, and a follow target that is mid-destruction has one.
		/// Everything else — including a scene that owns no physics of its own, which answers with the
		/// default scene — resolves without it.
		/// </para>
		/// </remarks>
		/// <returns>The physics scene to query for occluders.</returns>
		private PhysicsScene ResolvePhysicsScene()
		{
			if (Anchor != null)
			{
				Scene scene = Anchor.gameObject.scene;
				if (scene.IsValid())
				{
					return scene.GetPhysicsScene();
				}
			}

			return Physics.defaultPhysicsScene;
		}

		/// <summary>
		/// Where the camera is <paramref name="length"/> back from the pivot along the view, shifted by the framing.
		/// </summary>
		/// <param name="pivot">The point the boom starts from (<see cref="ResolvePivot"/>).</param>
		/// <param name="view">The view's rotation this frame.</param>
		/// <param name="length">How far back.</param>
		private Vector3 PlaceOnBoom(PhysicsScene physicsScene, Vector3 pivot, Quaternion view, float length)
		{
			Vector3 at = pivot - view * Vector3.forward * length, shift = FramingShift();
			float aside = shift.magnitude;
			// The boom was swept without the shift, so a wall beside its end is met here.
			return aside < 1e-4f ? at : at + shift / aside * Mathf.Min(aside, NearestOccluder(physicsScene, at, shift / aside, aside));
		}

		/// <summary>
		/// The sideways and upward shift <see cref="FramingOffset"/> gives the view, along the camera's own axes; zero
		/// outside third person and with no boom.
		/// </summary>
		/// <remarks>
		/// <see cref="FramingOffset"/> is third person's own: over the shoulder the offset is
		/// <see cref="ShoulderOffset"/>, applied to the pivot, where it is cast against the world.
		/// </remarks>
		private Vector3 FramingShift()
		{
			if (Style != KCCCameraStyle.ThirdPerson || !(ZoomDistance > 0.0f))
			{
				return Vector3.zero;
			}
			return CameraTransform.right * FramingOffset.x + CameraTransform.up * FramingOffset.y;
		}
	}
}