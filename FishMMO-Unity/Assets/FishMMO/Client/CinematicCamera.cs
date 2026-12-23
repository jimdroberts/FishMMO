using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines;
using System;
using System.Collections;
using System.Collections.Generic;
using FishMMO.Logging;

namespace FishMMO.Client
{
	/// <summary>
	/// The camera as a bird: it soars in a slow circle in the sky, and when sent, dives onto the start of a spline, flies
	/// low along it and settles at its end. As it comes to rest the bird itself flies on, out from under the view and away.
	/// </summary>
	/// <remarks>
	/// The spline is only the low part of the flight (the road and the street). The way down onto it is worked out when it
	/// leaves, from wherever on the circle it is (<see cref="BirdFlight"/>), so nothing jumps.
	/// </remarks>
	public class CinematicCamera : MonoBehaviour
	{
		[Tooltip("The low part of the flight, from where the dive comes down to where the camera settles.")]
		public SplineContainer SplineContainer;

		[Tooltip("What the camera looks at once settled, unless it is told otherwise (EndAt).")]
		public Transform LookAtTarget;

		[Header("The circle")]
		[Tooltip("The middle of the circle it soars in.")]
		public Transform CircleCentre;
		[Min(1f)] public float CircleRadius = 65f;
		[Tooltip("Seconds once round.")]
		[Min(1f)] public float CircleSeconds = 62f;

		[Header("The flight")]
		[Tooltip("The fastest it flies on the way down, metres a second.")]
		[Min(1f)] public float DiveSpeed = 52f;
		[Tooltip("Its speed along the spline, metres a second.")]
		[Min(1f)] public float SpeedInUnitsPerSecond = 22f;

		/// <summary>Seconds over which it turns from its view of the circle onto its way.</summary>
		private const float LeavingSeconds = 1.4f;

		/// <summary>The end of the way that leans over to where it was told to end, metres.</summary>
		private const float LeanInMetres = 30f;

		/// <summary>The longest one frame moves it, seconds: a slow frame shows less of the way, never a leap.</summary>
		private const float LongestFrame = 1f / 15f;

		/// <summary>Wingbeats: metres up and down, beats a second, and seconds from one flurry of them to the next.</summary>
		private const float BeatMetres = 0.05f, BeatsPerSecond = 2.3f, BetweenFlurries = 3.4f;

		[Header("The bird")]
		[Tooltip("Whether the bird is seen flying on as the camera comes to rest.")]
		public bool BirdFliesOn = true;

		/// <summary>The bird is let go this far before the end, where the camera starts to slow, metres.</summary>
		private const float LetGoMetres = 25f;

		/// <summary>It leaves the camera's way this far before its end, metres.</summary>
		private const float PartMetres = 7f;

		/// <summary>Its length in metres, its wingbeats a second, and how long it glides on before it beats them, seconds.</summary>
		private const float BirdMetres = 0.5f, BirdBeats = 3.8f, BirdGlides = 0.25f;

		/// <summary>The room it needs on its way out, metres.</summary>
		private const float BirdClearance = 0.6f;

		private BirdDeparture bird;
		private float birdAlong, birdSeconds, birdPhase;

		private bool hasEnd;
		private Vector3 endPosition;
		private Vector3 endLookAt;
		private float turn;
		private BirdFlight rehearsed;
		private readonly List<Vector3> route = new List<Vector3>();

		/// <summary>Whether it is soaring in its circle, and so moves the camera each frame (<see cref="Soar"/>).</summary>
		public bool Soaring { get; private set; }

		private SoaringCircle Circle => new SoaringCircle(CircleCentre != null ? CircleCentre.position : transform.position, CircleRadius, CircleSeconds);

		/// <summary>Starts soaring where the circle looks at the start of the way; already soaring, it carries on.</summary>
		public void StartSoaring()
		{
			if (Soaring)
			{
				return;
			}
			Soaring = true;
			hasEnd = false;
			HideBird();
			if (Route())
			{
				turn = Circle.TurnFacing(route[0]);
			}
		}

		/// <summary>Moves <paramref name="camera"/> on round the circle.</summary>
		public void Soar(Transform camera, float deltaTime)
		{
			turn = Mathf.Repeat(turn + Mathf.Min(deltaTime, LongestFrame) * 2f * Mathf.PI / CircleSeconds, 2f * Mathf.PI);
			SoaringCircle circle = Circle;
			camera.SetPositionAndRotation(circle.At(turn), circle.View(turn));
		}

		/// <summary>What is seen <paramref name="share"/> (0 to 1) of the way round the circle.</summary>
		public void GetSoaringView(float share, out Vector3 position, out Quaternion rotation)
		{
			SoaringCircle circle = Circle;
			position = circle.At(share * 2f * Mathf.PI);
			rotation = circle.View(share * 2f * Mathf.PI);
		}

		/// <summary>
		/// Has the way end at <paramref name="position"/> looking at <paramref name="lookAt"/> instead of at its own end: the
		/// last of it leans over there. May be called while it is flying.
		/// </summary>
		public void EndAt(Vector3 position, Vector3 lookAt)
		{
			hasEnd = true;
			endPosition = position;
			endLookAt = lookAt;
		}

		/// <summary>
		/// What is seen <paramref name="progress"/> (0 to 1) of the way from where it is on the circle to the end. False with
		/// no way to fly.
		/// </summary>
		public bool TryGetView(float progress, out Vector3 position, out Quaternion rotation)
		{
			position = default;
			rotation = Quaternion.identity;
			if (rehearsed == null)
			{
				rehearsed = Plan();
				if (rehearsed == null)
				{
					return false;
				}
			}
			Pose(rehearsed, Mathf.Clamp01(progress) * rehearsed.Length, out position, out rotation);
			return true;
		}

		private bool Route()
		{
			route.Clear();
			if (SplineContainer == null || SplineContainer.Splines.Count == 0 || SplineContainer.Splines[0].Count < 2)
			{
				return false;
			}
			int count = Mathf.Max(2, Mathf.CeilToInt(SplineContainer.CalculateLength()));
			for (int i = 0; i <= count; i++)
			{
				route.Add(SplineContainer.EvaluatePosition(i / (float)count));
			}
			return true;
		}

		private BirdFlight Plan() => Route() ? new BirdFlight(Circle, turn, route, DiveSpeed, SpeedInUnitsPerSecond) : null;

		/// <summary>Where the camera is and what it sees <paramref name="metres"/> along <paramref name="flight"/>, wingbeats aside.</summary>
		private void Pose(BirdFlight flight, float metres, out Vector3 position, out Quaternion rotation)
		{
			position = flight.At(metres);
			rotation = flight.View(metres);
			if (hasEnd)
			{
				position += (endPosition - flight.At(flight.Length)) * Mathf.SmoothStep(0f, 1f, 1f - (flight.Length - metres) / LeanInMetres);
			}
			float landing = flight.Landing(metres);
			if (landing > 0f && (hasEnd || LookAtTarget != null))
			{
				Vector3 to = (hasEnd ? endLookAt : LookAtTarget.position) - position;
				if (to.sqrMagnitude > 1e-4f)
				{
					rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(to), landing);
				}
			}
		}

		/// <summary>
		/// Returns true when any keyboard key or primary mouse button was pressed this frame.
		/// Used to skip the cinematic via the new Input System.
		/// </summary>
		private static bool AnyInputPressedThisFrame()
		{
			Keyboard keyboard = Keyboard.current;
			if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
			{
				return true;
			}
			Mouse mouse = Mouse.current;
			if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
			{
				return true;
			}
			return false;
		}

		/// <summary>Flies the main camera from its circle to the end of the way.</summary>
		/// <param name="onComplete">Called once it has settled.</param>
		/// <param name="allowInputSkip">Whether a key or a click takes it straight to the end.</param>
		public IEnumerator MoveToNextWaypoint(Action onComplete, bool allowInputSkip = false)
		{
			BirdFlight flight = Camera.main != null ? Plan() : null;
			Soaring = false;
			rehearsed = null;
			if (flight == null)
			{
				Log.Error("CinematicCamera", "Camera or SplineContainer is missing.");
				yield break;
			}

			HideBird();
			bool letGo = !BirdFliesOn;
			Transform view = Camera.main.transform;
			// How its view of the circle differs from the view along its way, given up over the first moments.
			Pose(flight, 0f, out _, out Quaternion first);
			Quaternion offset = Quaternion.Inverse(first) * view.rotation;
			float along = 0f, seconds = 0f;
			while (along < flight.Length)
			{
				float deltaTime = Mathf.Min(Time.deltaTime, LongestFrame);
				seconds += deltaTime;
				along = allowInputSkip && AnyInputPressedThisFrame()
					? flight.Length
					: Mathf.Min(flight.Length, along + flight.SpeedAt(along) * deltaTime);

				Pose(flight, along, out Vector3 position, out Quaternion rotation);
				float leaving = 1f - Mathf.SmoothStep(0f, 1f, seconds / LeavingSeconds);
				if (along < flight.Length && leaving > 0f)
				{
					rotation *= Quaternion.Slerp(Quaternion.identity, offset, leaving);
				}
				view.SetPositionAndRotation(position + Vector3.up * Wingbeat(flight, along, seconds), rotation);

				if (!letGo && along >= flight.Length - LetGoMetres)
				{
					letGo = true;
					LetBirdGo(flight, along);
				}

				yield return null;
			}

			onComplete?.Invoke();
		}

		private void Update()
		{
			if (bird == null)
			{
				return;
			}
			float deltaTime = Mathf.Min(Time.deltaTime, LongestFrame);
			birdSeconds += deltaTime;
			birdAlong += bird.SpeedAt(birdAlong) * deltaTime;
			if (birdAlong >= bird.Length)
			{
				HideBird();
				return;
			}
			float beating = Mathf.SmoothStep(0f, 1f, (birdSeconds - BirdGlides) / 0.3f);
			birdPhase += BirdBeats * deltaTime * Mathf.Max(0.3f, beating);
			StagedBird.Show(bird.At(birdAlong), bird.RotationAt(birdAlong), BirdMetres, birdPhase, beating);
		}

		private void OnDisable() => HideBird();

		private void HideBird()
		{
			bird = null;
			StagedBird.Hide();
		}

		/// <summary>Shows the bird, still, ahead of the end of the way, so that what it is drawn with is ready; or hides it again.</summary>
		public void RehearseBird(bool shown)
		{
			if (shown && BirdFliesOn && bird == null && TryGetView(1f, out Vector3 position, out Quaternion rotation))
			{
				StagedBird.Show(position + rotation * new Vector3(0.6f, 0.4f, 4f), rotation, BirdMetres, 0f, 1f);
			}
			else if (bird == null)
			{
				StagedBird.Hide();
			}
		}

		/// <summary>Has the bird fly on from <paramref name="along"/> the camera's way, out by the clearest of a few ways.</summary>
		private void LetBirdGo(BirdFlight flight, float along)
		{
			var shared = new List<Vector3>();
			for (float metres = along; metres < flight.Length - PartMetres; metres += 1f)
			{
				Pose(flight, metres, out Vector3 at, out _);
				shared.Add(at);
			}
			Pose(flight, flight.Length, out Vector3 end, out Quaternion view);
			Vector3 heading;
			if (shared.Count > 1)
			{
				heading = shared[shared.Count - 1] - shared[shared.Count - 2];
			}
			else
			{
				// Taken straight to the end: it starts there, under the view and flying into it.
				shared.Clear();
				shared.Add(end);
				heading = view * Vector3.forward;
			}
			PhysicsScene physics = gameObject.scene.GetPhysicsScene();
			int fewest = int.MaxValue;
			BirdDeparture best = null;
			for (int i = 0; i < 6 && fewest > 0; i++)
			{
				var way = new BirdDeparture(shared, heading, Mathf.Max(6f, flight.SpeedAt(along)), end, view, i % 2 == 0 ? 1f : -1f, 9f - 3f * (i / 2));
				int hits = 0;
				for (float metres = 0f; metres < way.Length; metres += 1f)
				{
					Vector3 from = way.At(metres), to = way.At(metres + 1f);
					if (physics.SphereCast(from, BirdClearance, (to - from).normalized, out _, Vector3.Distance(from, to), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
					{
						hits++;
					}
				}
				if (hits < fewest)
				{
					fewest = hits;
					best = way;
				}
			}
			bird = best;
			birdAlong = birdSeconds = birdPhase = 0f;
		}

		/// <summary>The rise and fall of flapping wings: in flurries, only along the way itself, and stilled for the landing.</summary>
		private static float Wingbeat(BirdFlight flight, float along, float seconds)
		{
			float flying = Mathf.Clamp01((along - flight.RouteStart) / 10f) * (1f - flight.Landing(along));
			float flurry = Mathf.Clamp01(Mathf.Sin(seconds * 2f * Mathf.PI / BetweenFlurries) * 2f);
			return BeatMetres * flying * flurry * Mathf.Sin(seconds * 2f * Mathf.PI * BeatsPerSecond);
		}
	}
}
