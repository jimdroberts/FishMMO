using System;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A jump as the body is animated through it: the speed its pose is chosen by is the drawn figure's, and its feet are
	/// not set on ground it is not drawn standing on.
	/// </summary>
	/// <remarks>
	/// The frames here run in the order the game's do. On a frame that ticks, the character stands at the tick's new place
	/// from the network loop's <c>Update</c> until its <c>LateUpdate</c>, where Nucleus's GraphicalSmoother puts the figure
	/// back on its slide, one tick behind.
	/// </remarks>
	[TestFixture]
	public class JumpAnimationTests
	{
		private const float TickSeconds = 0.05f;
		private const float RunSpeed = 6f;
		/// <summary>The tick the character launches on, after a second of standing or running.</summary>
		private const int LaunchTick = 20;

		private GameObject character;
		private GameObject figure;
		private CharacterBody body;

		[TearDown]
		public void TearDown()
		{
			body?.Dispose();
			body = null;
			if (character != null)
			{
				Object.DestroyImmediate(character);
			}
			if (figure != null)
			{
				Object.DestroyImmediate(figure);
			}
		}

		/// <summary>Seconds a jump straight up is in the air.</summary>
		private static float AirSeconds => 2f * Constants.Character.JumpUpSpeed / -Constants.Character.Gravity.y;

		/// <summary>The first tick it stands on the ground again.</summary>
		private static int LandingTick => LaunchTick + Mathf.CeilToInt(AirSeconds / TickSeconds);

		/// <summary>Where the movement puts the character on a tick.</summary>
		private static Vector3 AtTick(int tick, float forward, bool jumps)
		{
			float t = Mathf.Max(0, tick - LaunchTick) * TickSeconds;
			float height = jumps ? Mathf.Max(0f, Constants.Character.JumpUpSpeed * t + 0.5f * Constants.Character.Gravity.y * t * t) : 0f;
			return new Vector3(0f, height, forward * tick * TickSeconds);
		}

		/// <summary>One frame: its time, the tick it is in, and whether that tick ran on it.</summary>
		private struct Frame
		{
			public float Time;
			public int Tick;
			public bool Ticked;
			/// <summary>Where the figure stands in <c>Update</c>.</summary>
			public Vector3 InUpdate;
			/// <summary>Where the frame draws it.</summary>
			public Vector3 Drawn;
		}

		private static void Play(float framesPerSecond, float seconds, float forward, bool jumps, Action<Frame> update, Action<Frame> lateUpdate)
		{
			float frame = 1f / framesPerSecond;
			float sinceTick = 0f;
			int tick = 0;
			Vector3 drawn = AtTick(0, forward, jumps);
			for (int i = 1; i * frame < seconds; i++)
			{
				sinceTick += frame;
				bool ticked = sinceTick >= TickSeconds;
				if (ticked)
				{
					sinceTick -= TickSeconds;
					tick++;
				}
				Vector3 now = AtTick(tick, forward, jumps);
				var at = new Frame { Time = i * frame, Tick = tick, Ticked = ticked, InUpdate = ticked ? now : drawn };
				drawn = tick == 0 ? now : Vector3.Lerp(AtTick(tick - 1, forward, jumps), now, sinceTick / TickSeconds);
				at.Drawn = drawn;
				update(at);
				lateUpdate(at);
			}
		}

		// ── The speed the pose is chosen by ───────────────────────────────

		private CharacterAnimationController Controller(out Transform shown)
		{
			character = new GameObject("JumpAnimationTests Character");
			shown = new GameObject("MeshRoot").transform;
			shown.SetParent(character.transform, false);
			CharacterAnimationController controller = character.AddComponent<CharacterAnimationController>();
			Field("bodyRoot").SetValue(controller, shown);
			return controller;
		}

		private static FieldInfo Field(string name)
		{
			FieldInfo field = typeof(CharacterAnimationController).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.IsNotNull(field, name);
			return field;
		}

		[TestCase(41f)]
		[TestCase(60f)]
		[TestCase(144f)]
		[TestCase(240f)]
		public void AJumpsVerticalSpeed_OnlyEverFalls_FromTheRiseToTheLanding(float framesPerSecond)
		{
			CharacterAnimationController controller = Controller(out Transform shown);
			FieldInfo velocity = Field("velocity");
			float frame = 1f / framesPerSecond;
			float last = float.NaN;
			float rises = 0f;
			int checkedFrames = 0;
			// What a reading in Update would have made of the same jump.
			Vector3 lastInUpdate = Vector3.zero;
			float inUpdate = 0f, lastSpeedInUpdate = float.NaN, risesInUpdate = 0f;

			Play(framesPerSecond, LandingTick * TickSeconds, 0f, true,
				at =>
				{
					// The tick has moved the character, and the figure with it.
					shown.position = at.InUpdate;
					float moved = (at.InUpdate.y - lastInUpdate.y) / frame;
					inUpdate = Mathf.Lerp(inUpdate, moved, 1f - Mathf.Exp(-ObservedMotion.VelocityRate * frame));
					lastInUpdate = at.InUpdate;
				},
				at =>
				{
					shown.position = at.Drawn;
					controller.MeasureDrawnMotion(frame);
					// Once the measure has caught up with the launch.
					if (at.Time < LaunchTick * TickSeconds + 0.3f)
					{
						return;
					}
					float speed = ((Vector3)velocity.GetValue(controller)).y;
					if (!float.IsNaN(last))
					{
						rises = Mathf.Max(rises, speed - last);
						risesInUpdate = Mathf.Max(risesInUpdate, inUpdate - lastSpeedInUpdate);
						checkedFrames++;
					}
					last = speed;
					lastSpeedInUpdate = inUpdate;
				});

			Assert.Greater(checkedFrames, 15, "the jump was watched");
			Assert.Less(rises, 0.02f, $"the measured speed rose by {rises:0.00} m/s in one frame of a jump that was only slowing");
			Assert.Less(last, -2f, "and it came down");
			Assert.Greater(risesInUpdate, 1f, "read in Update, the speed would have swung with every tick");
		}

		[TestCase(41f)]
		[TestCase(60f)]
		[TestCase(144f)]
		[TestCase(240f)]
		public void ARun_IsMeasuredAtItsOwnSpeed_AtAnyFrameRate(float framesPerSecond)
		{
			CharacterAnimationController controller = Controller(out Transform shown);
			FieldInfo velocity = Field("velocity");
			float slowest = float.MaxValue, fastest = 0f;
			Play(framesPerSecond, 2f, RunSpeed, false,
				at => shown.position = at.InUpdate,
				at =>
				{
					shown.position = at.Drawn;
					controller.MeasureDrawnMotion(1f / framesPerSecond);
					if (at.Time > 1f)
					{
						float speed = ((Vector3)velocity.GetValue(controller)).z;
						slowest = Mathf.Min(slowest, speed);
						fastest = Mathf.Max(fastest, speed);
					}
				});
			Assert.That(slowest, Is.EqualTo(RunSpeed).Within(0.05f), "the slowest it read");
			Assert.That(fastest, Is.EqualTo(RunSpeed).Within(0.05f), "the fastest it read");
		}

		[Test]
		public void TheController_MeasuresAfterTheSlide_AndNeverInUpdate()
		{
			string source = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Animation/CharacterAnimationController.cs");
			string late = Method(source, "private void LateUpdate()");
			int measured = late.IndexOf("MeasureDrawnMotion(Time.deltaTime);", StringComparison.Ordinal);
			Assert.GreaterOrEqual(measured, 0, "LateUpdate measures the drawn motion");
			Assert.Less(measured, late.IndexOf("Place(Time.deltaTime)", StringComparison.Ordinal), "before the figure is set down");
			string update = Method(source, "private void Update()");
			Assert.IsFalse(update.Contains("MeasureDrawnMotion("), "in Update the figure stands where the tick put it, not where it is drawn");
			StringAssert.Contains("hasLastPosition ? lastPosition : bodyRoot.position", update);
		}

		// ── The feet ──────────────────────────────────────────────────────

		private void Wear()
		{
			var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Client/Models/HumanoidMale/HumanoidMale.prefab");
			figure = Object.Instantiate(prefab);
			body = CharacterBody.Create(figure.GetComponentInChildren<Animator>(), figure.GetComponentInChildren<CharacterModel>().Animations, "JumpAnimationTests");
			Assert.IsNotNull(body);
		}

		private void Pose(bool grounded, float drawnBehind, float deltaTime)
		{
			var motion = new CharacterMotion { Grounded = grounded, StillWater = float.NaN, DrawnBehind = drawnBehind };
			body.Pose(in motion, deltaTime);
		}

		[Test]
		public void ALanding_WaitsUntilItIsDrawn_BeforeTheFeetAreSet()
		{
			Wear();
			for (int i = 0; i < 30; i++)
			{
				Pose(true, TickSeconds, 0.01f);
			}
			Assert.IsTrue(body.SeatsFeet, "standing");
			Pose(false, TickSeconds, 0.01f);
			Assert.IsFalse(body.SeatsFeet, "in the air");
			for (int i = 0; i < 5; i++)
			{
				Pose(true, TickSeconds, 0.01f);
				Assert.IsFalse(body.SeatsFeet, $"{i * 10} ms after it landed, it is still drawn coming down");
			}
			Pose(true, TickSeconds, 0.011f);
			Assert.IsTrue(body.SeatsFeet, "a tick later it stands");

			Pose(false, 0f, 0.01f);
			Pose(true, 0f, 0.01f);
			Assert.IsTrue(body.SeatsFeet, "a figure drawn where it is lands at once");
		}

		/// <summary>
		/// The figure's lift through a whole jump, its feet reaching for the ground under them on the frames they are set on it.
		/// </summary>
		[TestCase(41f)]
		[TestCase(60f)]
		[TestCase(144f)]
		public void AJump_NeverPullsTheFigureDown(float framesPerSecond)
		{
			Wear();
			float frame = 1f / framesPerSecond;
			float lift = 0f, lowest = 0f;
			// By the movement's own report alone: it still stands on the tick it launches, and stands again before it is drawn to.
			float reportedLift = 0f, reportedLowest = 0f;
			Play(framesPerSecond, LandingTick * TickSeconds + 0.5f, 0f, true,
				at => Pose(at.Tick <= LaunchTick || at.Tick >= LandingTick, TickSeconds, frame),
				at =>
				{
					if (body.SeatsFeet)
					{
						lift = CharacterBody.SeatFeet(lift, at.Drawn.y + lift, frame);
						lowest = Mathf.Min(lowest, lift);
					}
					if ((at.Tick <= LaunchTick + 1 || at.Tick >= LandingTick) && at.Drawn.y < 0.6f)
					{
						reportedLift = CharacterBody.SeatFeet(reportedLift, at.Drawn.y + reportedLift, frame);
						reportedLowest = Mathf.Min(reportedLowest, reportedLift);
					}
				});
			Assert.Greater(lowest, -0.005f, $"the figure was pulled {-lowest * 100f:0.0} cm under where it is drawn");
			Assert.Less(reportedLowest, -0.04f, "by the movement's report alone it would have been");
		}

		private static string Method(string source, string signature)
		{
			int start = source.IndexOf(signature, StringComparison.Ordinal);
			Assert.GreaterOrEqual(start, 0, $"{signature} not found");
			return source.Substring(start, source.IndexOf("\n\t\t}", start, StringComparison.Ordinal) - start);
		}

		private static string ReadSource(string relativePath)
		{
			return ProjectFiles.ReadAllText(System.IO.Path.Combine(ProjectFiles.ProjectRoot, relativePath));
		}
	}
}
