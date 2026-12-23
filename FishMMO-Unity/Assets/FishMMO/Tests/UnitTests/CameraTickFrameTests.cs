using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The player camera on the frames that run a network tick: it is drawn at the same distance from the drawn character as
	/// on every other frame.
	/// </summary>
	/// <remarks>
	/// The character's graphic stands at the tick boundary while a tick runs and slides to the frame's own place after it
	/// (Nucleus's GraphicalSmoother). The camera moves before the tick, for the aim, so it has to be placed again after the
	/// slide. Without that the view stood behind the character on every frame that ticked, and the world shook at the tick rate.
	/// </remarks>
	[TestFixture]
	public class CameraTickFrameTests
	{
		private const float TickSeconds = 0.05f;
		private const float Speed = 6f;

		private GameObject cameraObject;
		private GameObject anchorObject;
		private KCCCamera view;

		[SetUp]
		public void SetUp()
		{
			anchorObject = new GameObject("CameraTickFrameTestAnchor");
			cameraObject = new GameObject("CameraTickFrameTestCamera");
			view = cameraObject.AddComponent<KCCCamera>();
			if (view.CameraTransform == null)
			{
				// Awake does not run in edit mode.
				typeof(KCCCamera).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
			}
			view.OcclusionLayers = 0;
			view.SetAnchor(anchorObject.transform);
		}

		[TearDown]
		public void TearDown()
		{
			Object.DestroyImmediate(cameraObject);
			Object.DestroyImmediate(anchorObject);
		}

		/// <summary>
		/// A run at a steady speed, in the order a frame has: on a frame that ticks the anchor is at the last slide's end when
		/// the camera takes its input, and at the frame's own place when it is drawn.
		/// </summary>
		[TestCase(144f)]
		[TestCase(58f)]
		[TestCase(41f)]
		public void ARunningCharacter_KeepsItsPlaceInTheView_OnEveryFrame(float framesPerSecond)
		{
			float frame = 1f / framesPerSecond;
			float sinceTick = 0f;
			int ticks = 0;
			Settle();
			Vector3 offset = cameraObject.transform.position - anchorObject.transform.position;
			int tickFrames = 0;
			float beforeTheSlide = 0f;

			for (int i = 0; i < 600; i++)
			{
				sinceTick += frame;
				bool ticked = sinceTick >= TickSeconds;
				if (ticked)
				{
					sinceTick -= TickSeconds;
					ticks++;
					tickFrames++;
					// The slide just ended: the boundary the tick starts from.
					anchorObject.transform.position = Vector3.forward * (ticks * TickSeconds * Speed);
					view.ApplyInput(frame, 0f, Vector3.zero);
				}

				// The slide, drawn after the tick.
				anchorObject.transform.position = Vector3.forward * ((ticks * TickSeconds + sinceTick) * Speed);
				if (ticked)
				{
					beforeTheSlide = Mathf.Max(beforeTheSlide, (cameraObject.transform.position - anchorObject.transform.position - offset).magnitude);
					view.FollowDrawnAnchor(frame);
				}
				else
				{
					view.ApplyInput(frame, 0f, Vector3.zero);
				}

				Vector3 drift = cameraObject.transform.position - anchorObject.transform.position - offset;
				Assert.Less(drift.magnitude, 0.002f, $"frame {i} (ticked: {ticked}): the view stands {drift.magnitude * 100f:0.0} cm off the character it follows");
			}
			Assert.Greater(tickFrames, 50, "the run ticked");
			Assert.Greater(beforeTheSlide, 0.03f, "left where the tick's input had it, the view would have stood off the character");
		}

		/// <summary>Placing the view a second time in a frame eases nothing twice, and takes no input again.</summary>
		[Test]
		public void PlacingTheViewAgain_EasesOnce()
		{
			const float frame = 1f / 60f;
			view.FollowSharpness = 5f;
			view.TurnSharpness = 5f;
			view.ZoomSharpness = 5f;
			Settle();
			view.SetAnchor(anchorObject.transform);
			Vector3 position = cameraObject.transform.position;
			Quaternion rotation = cameraObject.transform.rotation;
			anchorObject.transform.position = new Vector3(1f, 0f, 2f);

			view.ApplyInput(frame, 1f, new Vector3(20f, 5f, 0f));
			Vector3 once = cameraObject.transform.position;
			Quaternion onceTurned = cameraObject.transform.rotation;
			Assert.Greater((once - position).magnitude, 0.01f, "the view moved");
			Assert.Greater(Quaternion.Angle(rotation, onceTurned), 0.1f, "the view turned");

			view.FollowDrawnAnchor(frame);
			view.FollowDrawnAnchor(frame);

			Assert.Less((cameraObject.transform.position - once).magnitude, 1e-4f, "the same anchor gives the same place");
			Assert.Less(Quaternion.Angle(cameraObject.transform.rotation, onceTurned), 0.05f, "and the same view");
		}

		/// <summary>The camera does not go back to where a character it no longer follows was.</summary>
		[Test]
		public void ANewAnchor_ForgetsTheLastFrame()
		{
			Settle();
			GameObject next = new GameObject("CameraTickFrameTestNextAnchor");
			try
			{
				next.transform.position = new Vector3(500f, 0f, 0f);
				view.SetAnchor(next.transform);
				Vector3 before = cameraObject.transform.position;
				view.FollowDrawnAnchor(1f / 60f);
				Assert.AreEqual(before, cameraObject.transform.position, "nothing to place again before the new anchor's first frame");
			}
			finally
			{
				Object.DestroyImmediate(next);
			}
		}

		/// <summary>The owner's camera is placed after the smoother on a frame that ticked, and a ship's drawn turn is read there only.</summary>
		[Test]
		public void TheInputController_PlacesTheCameraAfterTheSlide()
		{
			string source = ReadSource("Assets/FishMMO/Client/Input/PlayerInputController.cs");
			string late = Body(source, "private void LateUpdate()");
			StringAssert.Contains("TurnCameraWithGround();", late);
			StringAssert.Contains("Character.KCCPlayer.CharacterCamera.FollowDrawnAnchor(Time.unscaledDeltaTime);", late);
			string preTick = Body(source, "private void OnPreTickMoveCamera()");
			StringAssert.Contains("HandleCameraInput();", preTick);
			Assert.IsFalse(preTick.Contains("TurnCameraWithGround"), "before the tick a ship's drawn place is still the last frame's");
			Assert.IsFalse(Body(source, "private void HandleCameraInput()").Contains("TryGetDrawnYaw"), "nor through the input");
		}

		/// <summary>Runs the camera at rest until every eased value has landed.</summary>
		private void Settle()
		{
			for (int i = 0; i < 20; i++)
			{
				view.ApplyInput(1f, 0f, Vector3.zero);
			}
		}

		private static string Body(string source, string signature)
		{
			int start = source.IndexOf(signature, System.StringComparison.Ordinal);
			Assert.GreaterOrEqual(start, 0, $"{signature} not found");
			int end = source.IndexOf("\n\t\t}", start, System.StringComparison.Ordinal);
			return source.Substring(start, end - start);
		}

		private static string ReadSource(string relativePath)
		{
			return ProjectFiles.ReadAllText(System.IO.Path.Combine(ProjectFiles.ProjectRoot, relativePath));
		}
	}
}
