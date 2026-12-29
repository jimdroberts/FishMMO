using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Lifts: where one stands is worked out from the server's tick alone, and the game's own movement rides it up, down and
	/// across without slipping off, sinking in or floating.
	/// </summary>
	[TestFixture]
	public class LiftTests
	{
		private const double Tick = 1.0 / 20.0;
		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void Clear()
		{
			foreach (GameObject one in made)
			{
				if (one != null)
				{
					Send(one.GetComponent<Lift>(), "OnDisable");
					Object.DestroyImmediate(one);
				}
			}
			made.Clear();
		}

		private static void Send(Lift lift, string message) => typeof(Lift).GetMethod(message, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(lift, null);

		private Lift Platform(Vector3 at, Vector3 way, float speed, bool shuttle = false, float phase = 0f)
		{
			var host = new GameObject("Lift");
			made.Add(host);
			host.SetActive(false);
			host.transform.position = at;
			BoxCollider box = host.AddComponent<BoxCollider>();
			box.center = new Vector3(0f, -0.15f, 0f);
			box.size = new Vector3(3f, 0.3f, 3f);
			Lift lift = host.AddComponent<Lift>();
			lift.Configure(way, speed, 0.8f, new Bounds(box.center, box.size), null, shuttle, 1f, phase);
			host.SetActive(true);
			// EditMode sends no OnEnable: the lift joins its scene's list here.
			Send(lift, "OnEnable");
			Physics.SyncTransforms();
			return lift;
		}

		[Test]
		public void AJourney_StartsAndStopsGently_AndCoversTheWholeWay([Values(0.5, 3.0, 20.0)] double metres, [Values(0.0, 0.8)] double ramp)
		{
			const double speed = 2.5;
			double total = LiftCourse.Seconds(metres, speed, ramp), last = 0.0;
			for (double t = 0.0; t <= total + 0.2; t += Tick)
			{
				double at = LiftCourse.Covered(t, metres, speed, ramp);
				Assert.That(at, Is.GreaterThanOrEqualTo(last - 1e-9), "never backwards");
				Assert.That(at - last, Is.LessThanOrEqualTo(speed * Tick + 1e-6), "never faster than its speed");
				last = at;
			}
			Assert.That(last, Is.EqualTo(metres).Within(1e-9));
		}

		[Test]
		public void AShuttle_IsAtTheSamePlaceEachRound_AndWaitsAtBothEnds()
		{
			double round = 2.0 * (LiftCourse.Seconds(10.0, 2.5, 0.8) + 3.0);
			double near = 0.0, far = 0.0;
			for (double t = 0.0; t < round; t += Tick)
			{
				double at = LiftCourse.Shuttle(t / Tick, Tick, 10.0, 2.5, 0.8, 3.0, 0.0);
				Assert.That(LiftCourse.Shuttle((t + round * 1000.0) / Tick, Tick, 10.0, 2.5, 0.8, 3.0, 0.0), Is.EqualTo(at).Within(1e-5));
				near += at <= 1e-9 ? Tick : 0.0;
				far += at >= 1.0 - 1e-9 ? Tick : 0.0;
			}
			Assert.That(near, Is.EqualTo(3.0).Within(0.11));
			Assert.That(far, Is.EqualTo(3.0).Within(0.11));
		}

		[Test]
		public void ACalledLift_StandsWhereItStood_ForTheTicksBeforeItsJourney()
		{
			Lift lift = Platform(Vector3.zero, new Vector3(0f, 10f, 0f), 2.5f);
			lift.SetState(true, 500u, 0f, 1u);
			Assert.That(lift.TravelAt(480, Tick), Is.EqualTo(0.0), "before it sets off");
			uint up = LiftCourse.Arrival(new LiftLeg { Out = true, From = 500u }, Tick, 10.0, 2.5, 0.8);
			Assert.That(lift.TravelAt(up, Tick), Is.EqualTo(1.0));
			double halfway = lift.TravelAt(540, Tick);
			lift.SetState(false, 900u, 1f, 1u);
			Assert.That(lift.TravelAt(540, Tick), Is.EqualTo(halfway), "a replay reaching back into the journey before");
			Assert.That(lift.TravelAt(899, Tick), Is.EqualTo(1.0));
			Assert.That(lift.TravelAt(2000, Tick), Is.EqualTo(0.0));
		}

		/// <summary>How far into its round a shuttle must be ahead to begin its wait at the near end at a tick.</summary>
		private static float PhaseToWaitAt(uint tick, double metres, double speed)
		{
			double round = 2.0 * (LiftCourse.Seconds(metres, speed, 0.8) + 1.0), gone = tick * Tick / round;
			return (float)(1.0 - (gone - System.Math.Floor(gone))) % 1f;
		}

		/// <summary>Someone who drops onto a deck under way slips a little until the feet hold, and is carried from then on.</summary>
		[Test]
		public void SomeoneLandingOnAMovingDeck_StaysAboard([Values(1.5f, 2.5f, 5f)] float speed, [Values(0.02f, 0.4f)] float drop)
		{
			Lift lift = Platform(new Vector3(200f, 50f, 200f), new Vector3(12f, 0f, 0f), speed, true, PhaseToWaitAt(1000u - 40u, 12.0, speed));
			lift.PoseForTick(1000u, Tick);
			Physics.SyncTransforms();
			var body = new DungeonBody(lift.transform.position + new Vector3(0f, drop, 0f), 0.3f, 1.8f);
			var log = new System.Text.StringBuilder();
			try
			{
				for (int i = 0; i < 200; i++)
				{
					if (lift.PoseForTick(body.Tick, Tick))
					{
						Physics.SyncTransforms();
					}
					Lift.TryGetCarry(SceneManager.GetActiveScene(), body.Tick, Tick, body.Feet, (float)Tick, out Vector3 carry);
					body.Step(body.Feet, false, carry);
					Vector3 on = body.Feet - lift.transform.position;
					if (i < 14)
					{
						log.AppendLine($"{i}: deck {lift.transform.position.x:0.000}, on it {on.x:0.000} {on.y:0.000} {on.z:0.000}, carry {carry.x:0.00}, {(body.Grounded ? "ground" : "air")}");
					}
					Assert.That(on.y, Is.GreaterThan(-0.1f), "through the deck\n" + log);
				}
				Assert.IsTrue(body.Grounded, log.ToString());
				// The deck goes on under whoever is still in the air, a fifth of a second for this drop; the rest is the slide until the feet hold.
				Assert.That(Mathf.Abs(body.Feet.x - lift.transform.position.x), Is.LessThan(speed * 0.2f + 0.3f), "swept off\n" + log);
			}
			finally
			{
				body.Remove();
			}
		}

		/// <summary>A rider stands on the deck for a whole round, posed and carried tick by tick exactly as the player's step does it.</summary>
		[Test]
		public void ARider_StaysOnTheDeck([Values(1.5f, 2.5f, 5f)] float speed, [Values("up", "across", "aslant")] string kind)
		{
			Vector3 way = kind == "up" ? new Vector3(0f, 12f, 0f) : kind == "across" ? new Vector3(12f, 0f, 0f) : new Vector3(6f, 8f, 4f);
			var origin = new Vector3(200f, 50f, 200f);
			Lift lift = Platform(origin, way, speed, true, PhaseToWaitAt(1000u, way.magnitude, speed));
			uint tick = 1000u;
			lift.PoseForTick(tick, Tick);
			Physics.SyncTransforms();
			Vector3 feet = lift.transform.position + new Vector3(0.4f, 0.02f, -0.3f);
			var body = new DungeonBody(feet, 0.3f, 1.8f);
			try
			{
				float high = 0f, low = 0f, slid = 0f;
				int air = 0;
				var log = new System.Text.StringBuilder();
				uint rounds = (uint)(2.0 * (LiftCourse.Seconds(way.magnitude, speed, 0.8) + 1.0) / Tick) + 20u;
				for (uint i = 0; i < rounds; i++)
				{
					tick = body.Tick;
					if (lift.PoseForTick(tick, Tick))
					{
						Physics.SyncTransforms();
					}
					Lift.TryGetCarry(SceneManager.GetActiveScene(), tick, Tick, body.Feet, (float)Tick, out Vector3 carry);
					body.Step(body.Feet, false, carry);
					Vector3 on = body.Feet - lift.transform.position;
					if (i > 5)
					{
						if (on.y > high + 0.02f || on.y < low - 0.02f || new Vector2(on.x - 0.4f, on.z + 0.3f).magnitude > slid + 0.02f)
						{
							log.AppendLine($"{i}: {on.x - 0.4f:0.000} {on.y:0.000} {on.z + 0.3f:0.000}, carry {carry}, {(body.Grounded ? "ground" : "air")}");
						}
						high = Mathf.Max(high, on.y);
						low = Mathf.Min(low, on.y);
						slid = Mathf.Max(slid, new Vector2(on.x - 0.4f, on.z + 0.3f).magnitude);
						air += body.Grounded ? 0 : 1;
					}
				}
				TestContext.WriteLine($"{kind} at {speed} m/s: over the deck by at most {high:0.000} m, into it by {-low:0.000} m, slid {slid:0.000} m, {air} of {rounds} ticks in the air");
				Assert.That(high, Is.LessThan(0.05f), "floats over the deck\n" + log);
				Assert.That(low, Is.GreaterThan(-0.05f), "sinks into the deck\n" + log);
				Assert.That(slid, Is.LessThan(0.1f), "slides across the deck\n" + log);
				Assert.That(air, Is.EqualTo(0), "leaves the ground");
			}
			finally
			{
				body.Remove();
			}
		}
	}
}
