using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The bird the camera came in with, flying on as the camera comes to rest: on along the camera's way, across in front of
	/// what the camera settles on, and up and away out of its sight. Pure arithmetic: no scene, no camera.
	/// </summary>
	public sealed class BirdDeparture
	{
		/// <summary>It starts this far under the camera, so it comes into sight from beneath the view and not through it, metres.</summary>
		public const float Under = 0.55f;

		/// <summary>Where it crosses what the camera settles on: ahead of the camera, aside and above it, metres.</summary>
		private const float CrossAhead = 4.5f, CrossAside = 0.7f, CrossAbove = 0.75f;

		/// <summary>Where it is gone: this far aside and above. More above than is in sight at any width of screen.</summary>
		private const float GoneAside = 14f, GoneAbove = 11f;

		/// <summary>Its own speed once it is away, metres a second, and how quickly it comes down (or up) to it.</summary>
		private const float Cruise = 9f, SlowingDown = 5f, SpeedingUp = 6f;

		/// <summary>The share of a true banked turn it leans by, and the most it leans, degrees.</summary>
		private const float LeanShare = 0.6f, MostLean = 32f;

		/// <summary>The most its body points up or down, as a slope.</summary>
		private const float SteepestBody = 0.75f;

		private readonly Vector3[] points;
		private readonly float startSpeed;

		/// <summary>The path's length, metres.</summary>
		public float Length => (points.Length - 1) * BirdFlight.Step;

		/// <param name="along">The rest of the camera's way, from where it leaves the camera; one point or more.</param>
		/// <param name="heading">The way the camera is flying at the last of those.</param>
		/// <param name="speed">How fast the camera is flying where it leaves it.</param>
		/// <param name="end">Where the camera settles.</param>
		/// <param name="view">What the camera sees there.</param>
		/// <param name="side">1 to leave to the right of the view, -1 to the left.</param>
		/// <param name="goneAhead">How far ahead of the camera it is when gone, metres.</param>
		public BirdDeparture(IReadOnlyList<Vector3> along, Vector3 heading, float speed, Vector3 end, Quaternion view, float side, float goneAhead)
		{
			Vector3 forward = view * Vector3.forward;
			forward = new Vector3(forward.x, 0f, forward.z).normalized;
			Vector3 right = Vector3.Cross(Vector3.up, forward);
			Vector3 cross = end + forward * CrossAhead + right * (side * CrossAside) + Vector3.up * CrossAbove;
			Vector3 gone = end + forward * goneAhead + right * (side * GoneAside) + Vector3.up * GoneAbove;

			var raw = new List<Vector3>();
			for (int i = 0; i < along.Count; i++)
			{
				raw.Add(along[i] + Vector3.down * Under);
			}
			Vector3 crossing = (forward + right * (side * 0.8f) + Vector3.up * 0.35f).normalized;
			BirdFlight.Curve(raw, heading.normalized, 1f, cross, crossing, 1f);
			BirdFlight.Curve(raw, crossing, 1f, gone, (gone - cross).normalized, 1f);
			points = BirdFlight.Smooth(BirdFlight.Even(raw));
			startSpeed = speed;
		}

		/// <summary>Where it is <paramref name="metres"/> along its way.</summary>
		public Vector3 At(float metres)
		{
			float f = Mathf.Clamp(metres, 0f, Length) / BirdFlight.Step;
			int i = Mathf.Min((int)f, points.Length - 2);
			return Vector3.Lerp(points[i], points[i + 1], f - i);
		}

		/// <summary>How fast it flies there: the camera's speed where it left it, eased to its own.</summary>
		public float SpeedAt(float metres)
		{
			return startSpeed > Cruise
				? Mathf.Sqrt(Mathf.Max(Cruise * Cruise, startSpeed * startSpeed - 2f * SlowingDown * metres))
				: Mathf.Sqrt(Mathf.Min(Cruise * Cruise, startSpeed * startSpeed + 2f * SpeedingUp * metres) + 0.01f);
		}

		/// <summary>How it lies there: nose along its way, leaning into its turns.</summary>
		public Quaternion RotationAt(float metres)
		{
			const float reach = 2f;
			float middle = Mathf.Clamp(metres, reach, Mathf.Max(reach, Length - reach));
			Vector3 was = At(middle) - At(middle - reach), will = At(middle + reach) - At(middle);
			Vector3 forward = (was + will).normalized;
			if (forward.sqrMagnitude < 0.5f)
			{
				return Quaternion.identity;
			}
			forward.y = Mathf.Clamp(forward.y, -SteepestBody, SteepestBody);
			float turned = Vector2.SignedAngle(new Vector2(will.x, will.z), new Vector2(was.x, was.z)) * Mathf.Deg2Rad;
			float speed = SpeedAt(metres);
			float lean = Mathf.Atan(speed * speed * turned / reach / 9.81f) * Mathf.Rad2Deg * LeanShare;
			return Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(lean, -MostLean, MostLean));
		}
	}
}
