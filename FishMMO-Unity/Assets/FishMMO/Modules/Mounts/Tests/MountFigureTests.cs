using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The modelled mount: which gait its seen motion calls for, how it stands on a slope, and that each model's prefab,
	/// clips and saddle are what the code and the mount's template take them to be.
	/// </summary>
	[TestFixture]
	public class MountFigureTests
	{
		private const float Walk = 2.1f, Trot = 5.6f, Gallop = 8.4f;

		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object o in made)
			{
				if (o != null)
				{
					Object.DestroyImmediate(o);
				}
			}
			made.Clear();
		}

		private static MountGait Ground(MountGait current, float speed) =>
			MountGaits.Choose(current, speed, 0f, false, 0f, Walk, Trot, Gallop);

		private static MountGait Air(MountGait current, float speed, float vertical, float cruise = 0f) =>
			MountGaits.Choose(current, speed, vertical, true, cruise, Walk, Trot, Gallop);

		[TestCase(0f, MountGait.Idle)]
		[TestCase(2.1f, MountGait.Walk)]
		[TestCase(5.6f, MountGait.Trot)]
		[TestCase(8.4f, MountGait.Gallop)]
		public void EachPace_HasItsGait(float speed, MountGait expected)
		{
			foreach (MountGait from in new[] { MountGait.Idle, MountGait.Walk, MountGait.Trot, MountGait.Gallop, MountGait.Glide })
			{
				Assert.That(Ground(from, speed), Is.EqualTo(expected), $"from {from}");
			}
		}

		[Test]
		public void OnAThreshold_TheGaitDoesNotFlicker()
		{
			float line = (Trot + Gallop) * 0.5f;
			Assert.That(Ground(MountGait.Trot, line + 0.1f), Is.EqualTo(MountGait.Trot));
			Assert.That(Ground(MountGait.Gallop, line - 0.1f), Is.EqualTo(MountGait.Gallop));
		}

		[Test]
		public void InTheAir_ItHoversClimbsGlidesAndCruises()
		{
			Assert.That(Air(MountGait.Idle, 0f, 0f), Is.EqualTo(MountGait.Hover), "standing in the air");
			Assert.That(Air(MountGait.Hover, 15f, 3f), Is.EqualTo(MountGait.Fly), "climbing at speed");
			Assert.That(Air(MountGait.Fly, 9f, -3f), Is.EqualTo(MountGait.Glide), "its stamina spent, sinking");
			Assert.That(Air(MountGait.Fly, 15f, 0f, 1f), Is.EqualTo(MountGait.Fly), "level flight beats");
			Assert.That(Air(MountGait.Fly, 15f, 0f, MountGaits.CruiseBeatSeconds + 0.5f), Is.EqualTo(MountGait.Glide), "and then glides");
		}

		[TestCase(0f)]
		[TestCase(20f)]
		[TestCase(-30f)]
		public void Leaning_KeepsTheSaddleOverTheRider_AndTheFeetOnTheSlope(float lean)
		{
			var saddle = new Vector3(0f, 1.71f, 0.95f);
			Vector3 at = MountGaits.Seat(saddle, lean, out Quaternion rotation);
			Vector3 seat = at + rotation * saddle;
			Assert.That(seat.z, Is.EqualTo(0f).Within(1e-4f), "the saddle is over the rider's feet");
			Assert.That(seat.x, Is.EqualTo(0f).Within(1e-4f));
			float slope = Mathf.Tan(lean * Mathf.Deg2Rad);
			foreach (float foot in new[] { 0.5f, 2.6f })
			{
				Vector3 stands = at + rotation * new Vector3(0f, 0f, foot);
				Assert.That(stands.y, Is.EqualTo(stands.z * slope).Within(1e-4f), "the feet are on the slope through the rider's feet");
			}
		}

		[Test]
		public void Lean_IsTheSlopeBetweenTheFeet_WithinItsLimit()
		{
			Assert.That(MountGaits.Lean(1f, 0f, 1f), Is.EqualTo(MountGaits.MaxLean));
			Assert.That(MountGaits.Lean(0.2f, -0.2f, 2f), Is.EqualTo(Mathf.Atan2(0.4f, 2f) * Mathf.Rad2Deg).Within(1e-3f));
		}

		private static string PrefabOf(string mount) => $"Assets/Prefabs/Client/Models/{mount}/{mount}.prefab";

		private static MountModel Model(string mount)
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabOf(mount));
			if (prefab == null)
			{
				Assert.Ignore($"{PrefabOf(mount)} is not built yet (Dashboard > Mounts > Build mounts).");
			}
			return prefab.GetComponent<MountModel>();
		}

		[TestCase("Dragon", MountGait.Fly, MountGait.Hover, MountGait.Glide)]
		[TestCase("Horse")]
		[TestCase("Cow")]
		[TestCase("Llama")]
		[TestCase("Giant Frog", MountGait.Leap, MountGait.Land)]
		public void AModel_HasEveryClipItNeeds_AndNoOther(string mount, params MountGait[] beyondWalking)
		{
			MountModel model = Model(mount);
			var seen = new HashSet<AnimationClip>();
			foreach (MountGait gait in System.Enum.GetValues(typeof(MountGait)))
			{
				AnimationClip clip = model.ClipFor(gait);
				if (gait > MountGait.Gallop && !beyondWalking.Contains(gait))
				{
					Assert.That(clip == null, Is.True, $"a {mount} has no {gait}");
					continue;
				}
				Assert.That(clip != null, Is.True, gait.ToString());
				bool once = gait == MountGait.Leap || gait == MountGait.Land;
				Assert.That(clip.isLooping, Is.EqualTo(!once), $"{gait} loops, but for a leap and its landing");
				Assert.That(seen.Add(clip), Is.True, $"{gait} has a clip of its own");
			}
			Assert.That(System.Enum.GetValues(typeof(MountGait)).Length, Is.EqualTo(MountGaits.Count));
		}

		[TestCase("Dragon", 3f)]
		[TestCase("Horse", 2f)]
		[TestCase("Cow", 2f)]
		[TestCase("Llama", 2f)]
		[TestCase("Giant Frog", 2f)]
		public void AModelledMount_IsDrawnAsItsModel_ItsSaddleWhereTheTemplateSays(string name, float shadowLift)
		{
			MountModel model = Model(name);
			var mount = AssetDatabase.LoadAssetAtPath<MountBuffTemplate>($"{MountContentBuilder.MountFolder}/{name}.asset");
			Assert.That(mount.HasModel, Is.True);
			Assert.That(mount.Model.AssetGUID, Is.EqualTo(AssetDatabase.AssetPathToGUID(PrefabOf(name))));
			Assert.That(model.transform.InverseTransformPoint(model.Saddle.position).y, Is.EqualTo(mount.SaddleHeight).Within(0.02f));
			SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			Assert.That(skins.Length, Is.EqualTo(3), "three levels of detail");
			Assert.That(model.GetComponent<LODGroup>().lodCount, Is.EqualTo(3));
			Assert.That(skins.All(s => s.sharedMaterial != null && s.sharedMaterial.GetTexture("_BaseMap") != null), Is.True);
			Assert.That(skins.All(s => s.sharedMaterial.GetFloat("_FishShadowLift") >= shadowLift), Is.True, "its own shadow does not crawl over it");
		}

		[Test]
		public void PlantedFeet_TravelAtTheGaitsPace(
			[Values("Dragon", "Horse", "Cow", "Llama", "Giant Frog")] string mount,
			[Values(MountGait.Walk, MountGait.Trot, MountGait.Gallop)] MountGait gait)
		{
			MountModel source = Model(mount);
			GameObject animal = Object.Instantiate(source.gameObject);
			made.Add(animal);
			AnimationClip clip = source.ClipFor(gait);
			float pace = gait == MountGait.Walk ? source.WalkSpeed : gait == MountGait.Trot ? source.TrotSpeed : source.GallopSpeed;
			const int Steps = 120;
			foreach (string foot in new[] { "LeftFingers", "RightFingers", "LeftToes", "RightToes" })
			{
				Transform ball = animal.GetComponentsInChildren<Transform>(true).First(t => t.name == foot);
				var at = new Vector3[Steps];
				for (int i = 0; i < Steps; i++)
				{
					clip.SampleAnimation(animal, clip.length * i / Steps);
					at[i] = ball.position;
				}
				float low = at.Min(p => p.y);
				// Between two of the clip's keys a planted foot rises by up to 2 cm: the joints turn far in one key of a gallop.
				const float Planted = 0.025f;
				var steps = new List<(float Height, float Speed)>();
				for (int i = 1; i < Steps; i++)
				{
					if (at[i].y < low + Planted && at[i - 1].y < low + Planted)
					{
						steps.Add((Mathf.Max(at[i].y, at[i - 1].y), (at[i - 1].z - at[i].z) / (clip.length / Steps)));
					}
				}
				Assert.That(steps.Count, Is.GreaterThan(Steps / 10), $"{foot} is planted for part of the {gait}");
				// Its lowest tenth of the stride: so near the ground it is also setting down and lifting off, slower than it travels.
				List<float> speeds = steps.OrderBy(step => step.Height).Take(Steps / 10).Select(step => step.Speed).OrderBy(speed => speed).ToList();
				Assert.That(speeds[speeds.Count / 2], Is.EqualTo(pace).Within(pace * 0.08f), $"{foot} in the {gait}");
			}
		}

		private const float Frame = 1f / 60f;

		[TestCase(60)]
		[TestCase(20)]
		public void ALeap_IsPlayedByItsRiseAndFall_OnceThrough(int seen)
		{
			const float TakeOff = 10.28f, Gravity = 14f;
			float leap = 0f, last = 0f, rising = 0f;
			float top = TakeOff / Gravity;
			for (int i = 0; i * Frame < top * 2f; i++)
			{
				float at = Mathf.Floor(i * Frame * seen) / seen;
				rising = TakeOff - Gravity * at;
				leap = MountGaits.LeapPhase(leap, rising, TakeOff, Frame);
				Assert.That(leap, Is.GreaterThanOrEqualTo(last), "never backward");
				Assert.That(leap - last, Is.LessThanOrEqualTo(MountGaits.LeapRate * Frame + 1e-5f));
				Assert.That(leap, Is.EqualTo(i * Frame / (top * 2f)).Within(0.06f), "with the jump");
				last = leap;
			}
			Assert.That(leap, Is.GreaterThan(0.9f));
		}

		[Test]
		public void AStair_IsNoLeap_AndALeapLastsUntilItIsDown()
		{
			Assert.That(MountGaits.Aloft(false, 0.3f), Is.False, "over a kerb it keeps its stride");
			Assert.That(MountGaits.Aloft(false, 0.6f), Is.True);
			Assert.That(MountGaits.Aloft(true, 0.3f), Is.True, "still coming down");
			Assert.That(MountGaits.Aloft(true, 0.1f), Is.False);
		}

		/// <summary>Jumps a frog and returns what it did in the air's last frame and in the frames after.</summary>
		private static List<MountGait> Jump(MountFigure figure, float speed, int framesAfter)
		{
			const float TakeOff = 10.28f, Gravity = 14f;
			var did = new List<MountGait>();
			for (int i = 0; i < 60; i++)
			{
				figure.Watch(0f, 0f, Frame);
				figure.Animate(speed, 0f, false, Frame);
			}
			float time = 0f, height;
			do
			{
				time += Frame;
				height = Mathf.Max(0f, TakeOff * time - Gravity * time * time * 0.5f);
				figure.Watch(height, TakeOff - Gravity * time, Frame);
				figure.Animate(speed, 0f, false, Frame);
				if (height > 1f)
				{
					Assert.That(figure.Gait, Is.EqualTo(MountGait.Leap), $"{height:0.0} m up");
				}
			}
			while (height > 0f);
			for (int i = 0; i < framesAfter; i++)
			{
				did.Add(figure.Gait);
				figure.Watch(0f, 0f, Frame);
				figure.Animate(speed, 0f, false, Frame);
			}
			return did;
		}

		[Test]
		public void AFrog_LeapsLandsAndSettles_OrIsAwayAgain()
		{
			var parent = new GameObject("MountFigureTests");
			made.Add(parent);
			MountFigure figure = MountFigure.Create(Model("Giant Frog").gameObject, parent.transform);
			Assert.That(figure, Is.Not.Null);
			try
			{
				List<MountGait> still = Jump(figure, 0f, 60);
				Assert.That(still[0], Is.EqualTo(MountGait.Land), "down on the spot it takes the weight");
				Assert.That(still[still.Count - 1], Is.EqualTo(MountGait.Idle), "and sits");
				Assert.That(still.Distinct().Count(), Is.EqualTo(2));
				List<MountGait> moving = Jump(figure, 4.8f, 10);
				Assert.That(moving.All(g => g == MountGait.Trot), Is.True, "down at a run it hops on");
			}
			finally
			{
				figure.Dispose();
			}
		}

		[Test]
		public void AMountWithoutALeap_NeverLeaps()
		{
			var parent = new GameObject("MountFigureTests");
			made.Add(parent);
			MountFigure figure = MountFigure.Create(Model("Cow").gameObject, parent.transform);
			Assert.That(figure, Is.Not.Null);
			try
			{
				for (int i = 0; i < 30; i++)
				{
					figure.Watch(parent.scene.GetPhysicsScene(), ~0, 6f, Frame);
					figure.Animate(0f, 0f, false, Frame);
				}
				Assert.That(figure.Gait, Is.EqualTo(MountGait.Idle));
			}
			finally
			{
				figure.Dispose();
			}
		}

		[Test]
		public void TheFrogsLeap_IsTimedToTheJumpItsTemplateGives()
		{
			var mount = AssetDatabase.LoadAssetAtPath<MountBuffTemplate>($"{MountContentBuilder.MountFolder}/Giant Frog.asset");
			Assert.That(Model("Giant Frog").TakeOffSpeed,
				Is.EqualTo(Constants.Character.JumpUpSpeed * Mathf.Sqrt(mount.JumpHeightMultiplier)).Within(0.05f));
		}

		[Test]
		public void AFigure_PlaysItsGait_AndCarriesItsSaddle()
		{
			MountModel source = Model("Dragon");
			var parent = new GameObject("MountFigureTests");
			made.Add(parent);
			MountFigure figure = MountFigure.Create(source.gameObject, parent.transform);
			Assert.That(figure, Is.Not.Null);
			try
			{
				Assert.That(figure.SaddleHeight, Is.EqualTo(DragonSaddle).Within(0.02f));
				for (int i = 0; i < 60; i++)
				{
					figure.Animate(Gallop, 0f, false, 1f / 60f);
				}
				Assert.That(figure.Gait, Is.EqualTo(MountGait.Gallop));
				for (int i = 0; i < 60; i++)
				{
					figure.Animate(0f, 2f, true, 1f / 60f);
				}
				Assert.That(figure.Gait, Is.EqualTo(MountGait.Hover));
			}
			finally
			{
				figure.Dispose();
			}
			Assert.That(parent.transform.childCount, Is.EqualTo(0), "it takes its model with it");
		}

		private const float DragonSaddle = 1.71f;
	}
}
