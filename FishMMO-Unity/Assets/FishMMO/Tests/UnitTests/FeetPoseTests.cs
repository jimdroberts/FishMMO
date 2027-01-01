using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A figure's feet on ground that is not level (<see cref="FeetPose"/>, <see cref="CharacterBody.Place"/>): on the steps of
	/// a flight it walks as a slope, on a slope, and on level ground as before.
	/// </summary>
	[TestFixture]
	public class FeetPoseTests
	{
		private const float Rise = 0.2f, Run = 0.4f, Frame = 1f / 60f;
		private const int Steps = 40;

		private GameObject figure, ground;
		private CharacterBody body;
		private Animator animator;
		private Flight flight;

		/// <summary>Steps drawn over a slope through their middles, up along Z from the origin.</summary>
		private sealed class Flight : ISteppedGround
		{
			public bool TryTread(Vector3 point, Vector3 normal, out float tread, out float nose)
			{
				tread = nose = point.y;
				if (normal.y > 0.985f || normal.y < 0.68f)
				{
					return false;
				}
				tread = Drawn(point.z);
				nose = point.y + Rise * 0.5f;
				return true;
			}

			public static float Drawn(float z) => z < 0f ? 0f : Mathf.Min(Steps, Mathf.Floor(z / Run) + 1f) * Rise;
		}

		[SetUp]
		public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

		[TearDown]
		public void TearDown()
		{
			body?.Dispose();
			body = null;
			SteppedGround.Remove(flight);
			Object.DestroyImmediate(figure);
			Object.DestroyImmediate(ground);
		}

		private void Wear(string model)
		{
			figure = new GameObject("Feet");
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Client/Models/{model}/{model}.prefab");
			GameObject shape = Object.Instantiate(prefab, figure.transform);
			animator = shape.GetComponentInChildren<Animator>();
			body = CharacterBody.Create(animator, shape.GetComponentInChildren<CharacterModel>().Animations, "FeetPoseTests");
			Assert.IsNotNull(body);
			body.SeenAnyway = true;
			animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
		}

		/// <summary>The slope a flight is walked as, with level ground before and behind it.</summary>
		private void Lay(float gradient)
		{
			float length = Steps * Run, high = length * gradient, back = gradient > 0f ? Run * 0.5f : 0f;
			var points = new List<Vector3>();
			foreach (Vector2 at in new[] { new Vector2(-20f, 0f), new Vector2(-back, 0f), new Vector2(length - back, high), new Vector2(length + 20f, high) })
			{
				points.Add(new Vector3(-3f, at.y, at.x));
				points.Add(new Vector3(3f, at.y, at.x));
			}
			var mesh = new Mesh();
			mesh.SetVertices(points);
			mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5, 4, 6, 5, 5, 6, 7 }, 0);
			ground = new GameObject("Ground") { layer = LayerMask.NameToLayer("Ground") };
			ground.AddComponent<MeshCollider>().sharedMesh = mesh;
			Physics.SyncTransforms();
		}

		private struct Sample
		{
			/// <summary>The figure over the slope, its lower standing foot over what is drawn under it, and the most either foot is under it.</summary>
			public float Figure, Standing, Sunk;
		}

		/// <summary>Walks it along the ground and says what every frame but the first second's looks like.</summary>
		private List<Sample> Walk(float gradient, float speed, bool up, System.Func<float, float> drawn)
		{
			Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
			Transform[] toes = { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
			Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
			float ankle = feet[0].position.y - figure.transform.position.y, toe = toes[0].position.y - figure.transform.position.y;
			float length = Steps * Run, z = up ? 1f : length - 1f;
			figure.transform.rotation = Quaternion.Euler(0f, up ? 0f : 180f, 0f);
			var seen = new List<Sample>();
			for (int i = 0; i < 1000 && z > 0.8f && z < length - 0.8f; i++)
			{
				float on = gradient > 0f ? (z + Run * 0.5f) * gradient : 0f;
				figure.transform.position = new Vector3(0f, on, z);
				Physics.SyncTransforms();
				float pace = up ? speed : -speed;
				var motion = new CharacterMotion { Velocity = new Vector3(0f, pace * gradient, pace), Grounded = true, StillWater = float.NaN };
				body.Pose(in motion, Frame);
				body.Evaluate(Frame);
				body.Place(Frame);
				if (i > 60 || speed == 0f && i > 30)
				{
					var s = new Sample { Figure = hips.position.y - on, Standing = float.MaxValue, Sunk = float.MaxValue };
					for (int f = 0; f < 2; f++)
					{
						float over = Mathf.Min(feet[f].position.y - ankle, toes[f].position.y - toe) - drawn(feet[f].position.z);
						s.Standing = Mathf.Min(s.Standing, over);
						s.Sunk = Mathf.Min(s.Sunk, over);
					}
					seen.Add(s);
				}
				z += pace * Frame;
				if (speed == 0f && i > 90)
				{
					break;
				}
			}
			Assert.That(seen.Count, Is.GreaterThan(20));
			return seen;
		}

		private static float Bob(List<Sample> seen) => seen.Max(s => s.Figure) - seen.Min(s => s.Figure);

		private static float Share(List<Sample> seen, System.Func<Sample, float> of, float share) => seen.Select(of).OrderBy(v => v).ElementAt((int)(share * (seen.Count - 1)));

		[Test]
		public void OnAFlight_TheFeetStandOnTheSteps_AndTheBodyDoesNotBob([Values("HumanoidMale", "HumanoidFemale")] string model, [Values(1.5f, 4f, 6f)] float speed, [Values(true, false)] bool up)
		{
			Wear(model);
			Lay(0f);
			float level = Bob(Walk(0f, speed, up, _ => 0f));
			Assert.That(level, Is.GreaterThan(0.002f), "control: the clips move the figure");
			TearDown();
			Wear(model);
			Lay(Rise / Run);
			SteppedGround.Add(flight = new Flight());
			List<Sample> seen = Walk(Rise / Run, speed, up, Flight.Drawn);
			float low = Share(seen, s => s.Standing, 0.1f), mid = Share(seen, s => s.Standing, 0.5f), high = Share(seen, s => s.Standing, 0.9f), bob = Bob(seen);
			TestContext.WriteLine($"FEET {model} {speed} m/s {(up ? "up" : "down")}: lower foot over its step {low:0.000} / {mid:0.000} / {high:0.000}, hips move {bob:0.000} m against {level:0.000} on the level");
			Assert.That(low, Is.GreaterThan(-0.07f), "a foot is in the step");
			Assert.That(Mathf.Abs(mid), Is.LessThan(0.04f), "the standing foot is not on its step");
			Assert.That(bob, Is.LessThan(level + 0.1f), "the body rises and sinks with every stride");
		}

		[Test]
		public void StandingOnAFlight_BothFeetAreOnSteps([Values("HumanoidMale", "HumanoidFemale")] string model, [Values(true, false)] bool up)
		{
			Wear(model);
			Lay(Rise / Run);
			SteppedGround.Add(flight = new Flight());
			Sample last = Walk(Rise / Run, 0f, up, Flight.Drawn).Last();
			TestContext.WriteLine($"FEET standing {model} {(up ? "up" : "down")}: {last.Standing:0.000}");
			Assert.That(last.Standing, Is.EqualTo(0f).Within(0.03f));
		}

		[Test]
		public void OnLevelGround_NothingIsBent([Values(0f, 1.5f, 4f)] float speed)
		{
			Wear("HumanoidMale");
			Lay(0f);
			List<Sample> seen = Walk(0f, speed, true, _ => 0f);
			Assert.That(Mathf.Abs(Share(seen, s => s.Standing, 0.5f)), Is.LessThan(0.03f));
			var pose = new FeetPose(animator, animator.transform);
			Assert.IsTrue(pose.Valid);
			Transform foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
			Vector3 before = foot.position;
			for (int i = 0; i < 30; i++)
			{
				pose.Restore();
				pose.Seat(0, 0f, Vector3.up, 1f, Frame);
				pose.Seat(1, 0f, Vector3.up, 1f, Frame);
				pose.Apply(animator.transform, figure.transform, 1f, Frame);
			}
			Assert.That(Vector3.Distance(foot.position, before), Is.LessThan(0.002f));
		}

		[Test]
		public void ALegComesDownOnlyAsFarAsItMustStretch()
		{
			Assert.That(FeetPose.ShortBy(0.8f, 0f, 0.9f), Is.EqualTo(0f), "within reach");
			Assert.That(FeetPose.ShortBy(1f, 0f, 0.9f), Is.EqualTo(0.1f).Within(1e-4f));
			Assert.That(FeetPose.ShortBy(0.9f, 0.54f, 0.9f), Is.EqualTo(0.18f).Within(1e-4f), "further when the foot is ahead");
		}
	}
}
