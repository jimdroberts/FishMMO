using System.Collections.Generic;
using FishMMO.Client;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The login camera's flight: a circle in the sky, one unbroken way down from anywhere on it to the characters, and the
	/// bird that flies on once the camera rests.
	/// </summary>
	public class BirdFlightTests
	{
		private const float Dive = 52f, Low = 22f;

		private static readonly SoaringCircle Circle = new SoaringCircle(new Vector3(0f, 90f, -250f), 65f, 62f);

		private static List<Vector3> Route()
		{
			var route = new List<Vector3>();
			for (int i = 0; i <= 170; i++)
			{
				route.Add(new Vector3(Mathf.Sin(i / 40f) * 4f, 1.8f, -60f + i));
			}
			return route;
		}

		private static IEnumerable<float> Turns()
		{
			for (int i = 0; i < 12; i++)
			{
				yield return i * Mathf.PI / 6f;
			}
		}

		private static BirdFlight Flight(float turn) => new BirdFlight(Circle, turn, Route(), Dive, Low);

		[Test]
		public void TheCircleClosesAndStaysNearItsRadius()
		{
			Assert.That(Vector3.Distance(Circle.At(0f), Circle.At(2f * Mathf.PI)), Is.LessThan(0.01f));
			foreach (float turn in Turns())
			{
				Vector3 off = Circle.At(turn) - Circle.Centre;
				Assert.That(new Vector2(off.x, off.z).magnitude, Is.InRange(55f, 75f));
				Assert.That(Mathf.Abs(off.y), Is.LessThan(5f));
			}
		}

		[Test]
		public void TheCircleLooksOverTheLandAndNotAtTheSky()
		{
			foreach (float turn in Turns())
			{
				Assert.That((Circle.View(turn) * Vector3.forward).y, Is.LessThan(-0.1f));
			}
		}

		[TestCaseSource(nameof(Turns))]
		public void TheFlightStartsWhereAndAsFastAsTheCircleAndEndsOnItsPerch(float turn)
		{
			BirdFlight flight = Flight(turn);
			List<Vector3> route = Route();
			Assert.That(Vector3.Distance(flight.At(0f), Circle.At(turn)), Is.LessThan(0.01f));
			Assert.That(flight.SpeedAt(0f), Is.EqualTo(Circle.Speed).Within(0.01f));
			Assert.That(Vector3.Distance(flight.At(flight.Length), route[route.Count - 1]), Is.LessThan(0.01f));
			Assert.That(flight.SpeedAt(flight.Length), Is.LessThan(1f));
			Assert.That(flight.Landing(0f), Is.EqualTo(0f));
			Assert.That(flight.Landing(flight.Length), Is.EqualTo(1f));
		}

		[TestCaseSource(nameof(Turns))]
		public void TheFlightIsUnbroken(float turn)
		{
			BirdFlight flight = Flight(turn);
			for (float m = 0f; m < flight.Length - 1f; m += 1f)
			{
				Assert.That(Vector3.Distance(flight.At(m), flight.At(m + 1f)), Is.LessThan(1.1f), $"a gap at {m} m");
				Assert.That(Quaternion.Angle(flight.View(m), flight.View(m + 1f)), Is.LessThan(12f), $"the view jumps at {m} m");
				Assert.That(Mathf.Abs(flight.SpeedAt(m + 1f) - flight.SpeedAt(m)), Is.LessThan(3.5f), $"the speed jumps at {m} m");
			}
		}

		[TestCaseSource(nameof(Turns))]
		public void TheViewNeverWhipsRound(float turn)
		{
			BirdFlight flight = Flight(turn);
			for (float m = 0f; m < flight.Length - 1f; m += 1f)
			{
				float swing = Vector3.Angle(flight.View(m) * Vector3.forward, flight.View(m + 1f) * Vector3.forward);
				Assert.That(swing * flight.SpeedAt(m), Is.LessThan(90f), $"degrees a second at {m} m");
			}
		}

		[TestCaseSource(nameof(Turns))]
		public void TheFlightKeepsItsSpeedsAndStaysShortEnoughToWatch(float turn)
		{
			BirdFlight flight = Flight(turn);
			for (float m = 0f; m <= flight.Length; m += 1f)
			{
				Assert.That(flight.SpeedAt(m), Is.LessThanOrEqualTo(Dive + 0.01f));
			}
			Assert.That(flight.SpeedAt(flight.RouteStart + 60f), Is.LessThanOrEqualTo(Low + 0.01f));
			Assert.That(flight.Seconds, Is.InRange(8f, 23f));
		}

		[TestCaseSource(nameof(Turns))]
		public void TheLandAheadStaysInSightAllTheWayDown(float turn)
		{
			BirdFlight flight = Flight(turn);
			for (float m = 0f; m <= flight.Length; m += 1f)
			{
				float pitch = Mathf.Asin((flight.View(m) * Vector3.forward).y) * Mathf.Rad2Deg;
				Assert.That(pitch, Is.InRange(-35f, 6f), $"at {m} m");
			}
		}

		private static BirdDeparture Departure(float side, float speed = 20f, bool skipped = false)
		{
			var along = new List<Vector3>();
			for (int i = skipped ? 18 : 0; i <= 18; i++)
			{
				along.Add(new Vector3(0f, 2f, -25f + i));
			}
			if (skipped)
			{
				along[0] = End;
			}
			return new BirdDeparture(along, Vector3.forward, speed, End, View, side, 9f);
		}

		private static readonly Vector3 End = new Vector3(0f, 2f, 0f);
		private static readonly Quaternion View = Quaternion.LookRotation(Vector3.left);

		/// <summary>Where a point is on a screen of this shape, seen from the end of the flight: inside -1 to 1 both ways is in sight.</summary>
		private static Vector2 Seen(Vector3 point, float aspect)
		{
			Vector3 local = Quaternion.Inverse(View) * (point - End);
			float half = Mathf.Tan(30f * Mathf.Deg2Rad);
			return new Vector2(local.x / (local.z * half * aspect), local.y / (local.z * half));
		}

		[Test]
		public void TheBirdStartsUnderTheCameraAtItsSpeed([Values(1f, -1f)] float side)
		{
			BirdDeparture bird = Departure(side);
			Assert.That(Vector3.Distance(bird.At(0f), new Vector3(0f, 2f - BirdDeparture.Under, -25f)), Is.LessThan(0.01f));
			Assert.That(bird.SpeedAt(0f), Is.EqualTo(20f).Within(0.1f));
		}

		[Test]
		public void TheBirdIsNeverSlowerThanTheLandingCamera()
		{
			BirdDeparture bird = Departure(1f);
			for (float m = 0f; m <= bird.Length; m += 1f)
			{
				float camera = Mathf.Sqrt(Mathf.Max(0f, 20f * 20f - 2f * 8f * m));
				Assert.That(bird.SpeedAt(m), Is.GreaterThanOrEqualTo(camera - 0.01f));
			}
		}

		[Test]
		public void TheBirdCrossesTheViewAndLeavesItByTheTop([Values(1f, -1f)] float side, [Values(1f, 16f / 9f, 32f / 9f)] float aspect, [Values] bool skipped)
		{
			BirdDeparture bird = Departure(side, skipped ? 6f : 20f, skipped);
			bool crossed = false;
			for (float m = 0f; m <= bird.Length; m += 0.5f)
			{
				Vector3 at = bird.At(m);
				if ((Quaternion.Inverse(View) * (at - End)).z > 1f)
				{
					Vector2 seen = Seen(at, aspect);
					crossed |= Mathf.Abs(seen.x) < 0.8f && Mathf.Abs(seen.y) < 0.8f;
				}
			}
			Assert.That(crossed, Is.True, "never in sight");
			Assert.That(Seen(bird.At(bird.Length), aspect).y, Is.GreaterThan(1.2f), "still in sight at the end");
		}

		[Test]
		public void TheBirdFliesSmoothlyAndOnItsBelly([Values(1f, -1f)] float side)
		{
			BirdDeparture bird = Departure(side);
			for (float m = 0f; m < bird.Length - 1f; m += 1f)
			{
				Assert.That(Vector3.Distance(bird.At(m), bird.At(m + 1f)), Is.LessThan(1.2f));
				Assert.That((bird.RotationAt(m) * Vector3.up).y, Is.GreaterThan(0.5f), $"over on its side at {m} m");
				Assert.That(Quaternion.Angle(bird.RotationAt(m), bird.RotationAt(m + 1f)), Is.LessThan(45f), $"it snaps round at {m} m");
			}
		}

		[Test]
		public void AStagedBirdIsShownUntilHidden()
		{
			StagedBird.Show(Vector3.one, Quaternion.identity, 0.5f, 3.25f, 2f);
			Assert.That(StagedBird.Shown, Is.True);
			Assert.That(StagedBird.WingPhase, Is.EqualTo(0.25f).Within(0.001f));
			Assert.That(StagedBird.Beating, Is.EqualTo(1f));
			StagedBird.Hide();
			Assert.That(StagedBird.Shown, Is.False);
		}
	}
}
