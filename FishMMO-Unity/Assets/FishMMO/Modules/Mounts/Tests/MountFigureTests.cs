using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The modelled mount: which gait its seen motion calls for, how it stands on a slope, and that the dragon's prefab, clips
	/// and saddle are what the code and the mount's template take them to be.
	/// </summary>
	[TestFixture]
	public class MountFigureTests
	{
		private const float Walk = 2.1f, Trot = 5.6f, Gallop = 8.4f;
		private const string DragonPrefab = "Assets/Prefabs/Client/Models/Dragon/Dragon.prefab";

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

		private static MountModel Dragon()
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DragonPrefab);
			if (prefab == null)
			{
				Assert.Ignore($"{DragonPrefab} is not built yet (Dashboard > Mounts > Build mounts).");
			}
			return prefab.GetComponent<MountModel>();
		}

		[Test]
		public void TheDragon_HasEveryClip_Looping()
		{
			MountModel dragon = Dragon();
			var seen = new HashSet<AnimationClip>();
			foreach (MountGait gait in System.Enum.GetValues(typeof(MountGait)))
			{
				AnimationClip clip = dragon.ClipFor(gait);
				Assert.That(clip, Is.Not.Null, gait.ToString());
				Assert.That(clip.isLooping, Is.True, $"{gait} loops");
				Assert.That(seen.Add(clip), Is.True, $"{gait} has a clip of its own");
			}
			Assert.That(System.Enum.GetValues(typeof(MountGait)).Length, Is.EqualTo(MountGaits.Count));
		}

		[Test]
		public void TheDragonMount_IsDrawnAsItsModel_ItsSaddleWhereTheTemplateSays()
		{
			MountModel dragon = Dragon();
			var mount = AssetDatabase.LoadAssetAtPath<MountBuffTemplate>($"{MountContentBuilder.MountFolder}/Dragon.asset");
			Assert.That(mount.HasModel, Is.True);
			Assert.That(mount.Model.AssetGUID, Is.EqualTo(AssetDatabase.AssetPathToGUID(DragonPrefab)));
			Assert.That(dragon.transform.InverseTransformPoint(dragon.Saddle.position).y, Is.EqualTo(mount.SaddleHeight).Within(0.02f));
			SkinnedMeshRenderer[] skins = dragon.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			Assert.That(skins.Length, Is.EqualTo(3), "three levels of detail");
			Assert.That(dragon.GetComponent<LODGroup>().lodCount, Is.EqualTo(3));
			Assert.That(skins.All(s => s.sharedMaterial != null && s.sharedMaterial.GetTexture("_BaseMap") != null), Is.True);
			Assert.That(skins.All(s => s.sharedMaterial.GetFloat("_FishShadowLift") >= 3f), Is.True, "its own shadow does not crawl over it");
			foreach (string name in new[] { "Cow", "Llama", "Horse", "Giant Frog" })
			{
				Assert.That(AssetDatabase.LoadAssetAtPath<MountBuffTemplate>($"{MountContentBuilder.MountFolder}/{name}.asset").HasModel, Is.False, $"{name} is still its procedural body");
			}
		}

		[TestCase(MountGait.Walk)]
		[TestCase(MountGait.Trot)]
		[TestCase(MountGait.Gallop)]
		public void TheDragonsPlantedFeet_TravelAtTheGaitsPace(MountGait gait)
		{
			MountModel source = Dragon();
			GameObject dragon = Object.Instantiate(source.gameObject);
			made.Add(dragon);
			AnimationClip clip = source.ClipFor(gait);
			float pace = gait == MountGait.Walk ? source.WalkSpeed : gait == MountGait.Trot ? source.TrotSpeed : source.GallopSpeed;
			const int Steps = 120;
			foreach (string foot in new[] { "LeftFingers", "RightFingers", "LeftToes", "RightToes" })
			{
				Transform ball = dragon.GetComponentsInChildren<Transform>(true).First(t => t.name == foot);
				var at = new Vector3[Steps];
				for (int i = 0; i < Steps; i++)
				{
					clip.SampleAnimation(dragon, clip.length * i / Steps);
					at[i] = ball.position;
				}
				float low = at.Min(p => p.y);
				// Between two of the clip's keys a planted foot rises by up to 2 cm: the joints turn far in one key of a gallop.
				const float Planted = 0.025f;
				var speeds = new List<float>();
				for (int i = 1; i < Steps; i++)
				{
					if (at[i].y < low + Planted && at[i - 1].y < low + Planted)
					{
						speeds.Add((at[i - 1].z - at[i].z) / (clip.length / Steps));
					}
				}
				Assert.That(speeds.Count, Is.GreaterThan(Steps / 10), $"{foot} is planted for part of the {gait}");
				speeds.Sort();
				Assert.That(speeds[speeds.Count / 2], Is.EqualTo(pace).Within(pace * 0.08f), $"{foot} in the {gait}");
			}
		}

		[Test]
		public void AFigure_PlaysItsGait_AndCarriesItsSaddle()
		{
			MountModel source = Dragon();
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
