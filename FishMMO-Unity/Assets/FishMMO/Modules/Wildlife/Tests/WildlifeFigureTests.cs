using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The modelled animal: which pose its seen motion calls for, how it attacks on the move and dies, and that the boar's
	/// prefab and clips are what the code and its species take them to be.
	/// </summary>
	[TestFixture]
	public class WildlifeFigureTests
	{
		private const float Walk = 1.2f, Trot = 3.2f, Gallop = 7f, Frame = 1f / 60f;
		private const string BoarPrefab = "Assets/Prefabs/Client/Models/Boar/Boar.prefab";
		private const string BoarSpecies = "Assets/FishMMO/Modules/Wildlife/Templates/Wildlife/Boar.asset";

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

		private static WildlifePose Gait(WildlifePose current, float speed) => WildlifePoses.Gait(current, speed, Walk, Trot, Gallop);

		[TestCase(0f, WildlifePose.Idle)]
		[TestCase(Walk, WildlifePose.Walk)]
		[TestCase(Trot, WildlifePose.Trot)]
		[TestCase(Gallop, WildlifePose.Gallop)]
		public void EachPace_HasItsGait_WhateverItWasDoing(float speed, WildlifePose expected)
		{
			foreach (WildlifePose from in System.Enum.GetValues(typeof(WildlifePose)))
			{
				Assert.That(Gait(from, speed), Is.EqualTo(expected), $"from {from}");
			}
		}

		[Test]
		public void OnAThreshold_TheGaitDoesNotFlicker()
		{
			float line = (Trot + Gallop) * 0.5f;
			Assert.That(Gait(WildlifePose.Trot, line + 0.1f), Is.EqualTo(WildlifePose.Trot));
			Assert.That(Gait(WildlifePose.Gallop, line - 0.1f), Is.EqualTo(WildlifePose.Gallop));
		}

		[Test]
		public void LeftInPeace_ItFeeds_AndLooksAboutByTurns()
		{
			Assert.That(WildlifePoses.Forages(WildlifePoses.WarySeconds - 1f, 0f), Is.False, "watchful first");
			Assert.That(WildlifePoses.Forages(WildlifePoses.WarySeconds + 1f, 0f), Is.True);
			Assert.That(WildlifePoses.Forages(WildlifePoses.WarySeconds + WildlifePoses.ForageSeconds + 1f, 0f), Is.False, "it looks about");
			Assert.That(WildlifePoses.Forages(WildlifePoses.WarySeconds + 1f, WildlifePoses.ForageSeconds), Is.False, "another of the herd is out of step");
		}

		private static WildlifeModel Boar()
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoarPrefab);
			Assert.That(prefab, Is.Not.Null, $"{BoarPrefab} is not built (Dashboard > Maintenance > Build wildlife models).");
			return prefab.GetComponent<WildlifeModel>();
		}

		[Test]
		public void TheBoar_HasEveryClip_AndOnlyAttackAndDeathPlayOnce()
		{
			WildlifeModel boar = Boar();
			var seen = new HashSet<AnimationClip>();
			foreach (WildlifePose pose in System.Enum.GetValues(typeof(WildlifePose)))
			{
				AnimationClip clip = boar.ClipFor(pose);
				Assert.That(clip, Is.Not.Null, pose.ToString());
				Assert.That(clip.isLooping, Is.EqualTo(pose != WildlifePose.Attack && pose != WildlifePose.Death), $"{pose} loops");
				Assert.That(seen.Add(clip), Is.True, $"{pose} has a clip of its own");
			}
			Assert.That(System.Enum.GetValues(typeof(WildlifePose)).Length, Is.EqualTo(WildlifePoses.Count));
		}

		[Test]
		public void TheBoarSpecies_IsDrawnAsItsModel_ItsHeadAndHidePresent()
		{
			WildlifeModel boar = Boar();
			var species = AssetDatabase.LoadAssetAtPath<WildlifeTemplate>(BoarSpecies);
			Assert.That(species.HasModel, Is.True);
			Assert.That(species.Model.AssetGUID, Is.EqualTo(AssetDatabase.AssetPathToGUID(BoarPrefab)));
			Assert.That(boar.Neck, Is.Not.Null, "an attack on the move is played from the neck up");
			SkinnedMeshRenderer[] skins = boar.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			Assert.That(skins.Length, Is.EqualTo(3), "three levels of detail");
			Assert.That(boar.GetComponent<LODGroup>().lodCount, Is.EqualTo(3));
			Assert.That(skins.All(s => s.sharedMaterial != null && s.sharedMaterial.GetTexture("_BaseMap") != null), Is.True);
			Assert.That(skins.All(s => s.sharedMaterial.HasProperty("_FishVisible")), Is.True, "it can fade in");
			Assert.That(species.WalkSpeed, Is.EqualTo(boar.WalkSpeed).Within(0.3f));
			Assert.That(species.RunSpeed, Is.EqualTo(boar.GallopSpeed).Within(0.5f));
		}

		[Test]
		public void TheDireBoar_IsTheSameModel_AsMuchLargerAsItsBody()
		{
			var boar = AssetDatabase.LoadAssetAtPath<WildlifeTemplate>(BoarSpecies);
			var dire = AssetDatabase.LoadAssetAtPath<WildlifeTemplate>(BoarSpecies.Replace("Boar.asset", "Dire Boar.asset"));
			Assert.That(dire.HasModel, Is.True);
			Assert.That(dire.Model.AssetGUID, Is.EqualTo(boar.Model.AssetGUID));
			Assert.That(boar.ModelScale, Is.EqualTo(1f));
			Assert.That(dire.ModelScale, Is.EqualTo(dire.Body.ShoulderHeight / boar.Body.ShoulderHeight).Within(0.02f), "its collider is sized from its body");
			Assert.That(boar.ModelTint, Is.EqualTo(Color.white));
			Assert.That(dire.ModelTint.maxColorComponent, Is.LessThan(0.7f), "its hide is darker");
		}

		[Test]
		public void ALargerAnimal_IsDrawnLarger_AndStillGallopsAtItsRun()
		{
			var parent = new GameObject("WildlifeFigureTests");
			made.Add(parent);
			WildlifeFigure figure = WildlifeFigure.Create(Boar().gameObject, parent.transform, 0f, 1.46f, Color.gray);
			try
			{
				Material drawn = figure.GameObject.GetComponentInChildren<Renderer>().sharedMaterial, own = Boar().GetComponentInChildren<Renderer>().sharedMaterial;
				Assert.That(drawn.GetColor("_BaseColor").r, Is.EqualTo(own.GetColor("_BaseColor").r * Color.gray.r).Within(1e-3f), "tinted");
				Assert.That(drawn.GetTexture("_BaseMap"), Is.SameAs(own.GetTexture("_BaseMap")));
				Assert.That(figure.GameObject.transform.localScale.y, Is.EqualTo(Boar().transform.localScale.y * 1.46f).Within(1e-3f));
				Play(figure, 1f, 7.5f);
				Assert.That(figure.Pose, Is.EqualTo(WildlifePose.Gallop), "the dire boar's charge");
				Play(figure, 1f, 1.2f);
				Assert.That(figure.Pose, Is.EqualTo(WildlifePose.Walk));
			}
			finally
			{
				figure.Dispose();
			}
		}

		private GameObject Standing(out Transform[] bones)
		{
			GameObject boar = Object.Instantiate(Boar().gameObject);
			made.Add(boar);
			bones = boar.GetComponentsInChildren<Transform>(true);
			return boar;
		}

		[Test]
		public void TheBoar_FacesForward_OnItsFeet_AtItsSize()
		{
			GameObject boar = Standing(out Transform[] bones);
			Vector3 At(string bone) => bones.First(t => t.name == bone).position;
			Assert.That(At("Head").z, Is.GreaterThan(0.3f), "its head is ahead of it");
			Assert.That(At("Tail1").z, Is.LessThan(-0.3f));
			Assert.That(At("LeftEar").x, Is.LessThan(0f), "its left is its left");
			boar.GetComponent<WildlifeModel>().Idle.SampleAnimation(boar, 0f);
			Vector3[] skin = Skin(boar, new Mesh());
			Assert.That(skin.Min(v => v.y), Is.EqualTo(0f).Within(0.01f), "on the ground");
			Assert.That(skin.Max(v => v.y), Is.EqualTo(1.17f).Within(0.05f), "to the top of its mane, metres");
		}

		/// <summary>Its nearest mesh as it is posed now, in the world.</summary>
		private Vector3[] Skin(GameObject boar, Mesh into)
		{
			made.Add(into);
			SkinnedMeshRenderer skin = boar.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name.EndsWith("_LOD0"));
			skin.BakeMesh(into, true);
			return into.vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
		}

		[TestCase(WildlifePose.Walk)]
		[TestCase(WildlifePose.Trot)]
		[TestCase(WildlifePose.Gallop)]
		public void TheBoarsPlantedFeet_TravelAtTheGaitsPace(WildlifePose gait)
		{
			GameObject boar = Standing(out Transform[] bones);
			WildlifeModel model = boar.GetComponent<WildlifeModel>();
			AnimationClip clip = model.ClipFor(gait);
			float pace = gait == WildlifePose.Walk ? model.WalkSpeed : gait == WildlifePose.Trot ? model.TrotSpeed : model.GallopSpeed;
			const int Steps = 120;
			SkinnedMeshRenderer skin = boar.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith("_LOD0"));
			BoneWeight[] weights = skin.sharedMesh.boneWeights;
			var mesh = new Mesh();
			var at = new Vector3[Steps][];
			for (int i = 0; i < Steps; i++)
			{
				clip.SampleAnimation(boar, clip.length * i / Steps);
				at[i] = Skin(boar, mesh);
			}
			foreach (string foot in new[] { "LeftFingers", "RightFingers", "LeftToes", "RightToes" })
			{
				int bone = System.Array.FindIndex(skin.bones, t => t.name == foot);
				int[] hoof = Enumerable.Range(0, weights.Length).Where(v => weights[v].boneIndex0 == bone && weights[v].weight0 > 0.98f).ToArray();
				Assert.That(hoof, Is.Not.Empty, $"{foot} has a hoof");
				// The part of the hoof on the ground, not its joint: that rolls up over the tip as the foot pushes off.
				var speeds = new List<float>();
				for (int i = 1; i < Steps; i++)
				{
					int touching = hoof.OrderBy(v => at[i - 1][v].y).First();
					if (at[i - 1][touching].y < 0.006f && at[i][touching].y < 0.006f)
					{
						speeds.Add((at[i - 1][touching].z - at[i][touching].z) / (clip.length / Steps));
					}
				}
				Assert.That(speeds.Count, Is.GreaterThan(Steps / 10), $"{foot} is planted for part of the {gait}");
				speeds.Sort();
				Assert.That(speeds[speeds.Count / 2], Is.EqualTo(pace).Within(pace * 0.1f), $"{foot} in the {gait}");
			}
		}

		[Test]
		public void ItsDeath_EndsLyingOnItsSide_InsideItsBounds()
		{
			GameObject boar = Standing(out Transform[] bones);
			AnimationClip death = boar.GetComponent<WildlifeModel>().Death;
			Transform hips = bones.First(t => t.name == "Hips"), left = bones.First(t => t.name == "LeftThigh"), right = bones.First(t => t.name == "RightThigh");
			float stood = hips.position.y;
			death.SampleAnimation(boar, death.length);
			Assert.That(hips.position.y, Is.LessThan(stood * 0.6f));
			Assert.That(Mathf.Abs(left.position.y - right.position.y), Is.GreaterThan(0.2f), "one hip over the other");
			SkinnedMeshRenderer skin = boar.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name.EndsWith("_LOD0"));
			var mesh = new Mesh();
			made.Add(mesh);
			skin.BakeMesh(mesh, true);
			Matrix4x4 toBounds = skin.rootBone.worldToLocalMatrix * skin.transform.localToWorldMatrix;
			Bounds bounds = skin.localBounds;
			bounds.Expand(0.01f);
			Assert.That(mesh.vertices.All(v => bounds.Contains(toBounds.MultiplyPoint3x4(v))), Is.True, "a carcass on screen is drawn");
		}

		private WildlifeFigure Figure()
		{
			var parent = new GameObject("WildlifeFigureTests");
			made.Add(parent);
			WildlifeFigure figure = WildlifeFigure.Create(Boar().gameObject, parent.transform);
			Assert.That(figure, Is.Not.Null);
			return figure;
		}

		private static void Play(WildlifeFigure figure, float seconds, float speed, float deadFor = -1f)
		{
			for (float t = 0f; t < seconds; t += Frame)
			{
				figure.Animate(speed, 0f, deadFor < 0f ? -1f : deadFor + t, Frame);
			}
		}

		[Test]
		public void Standing_ItStrikesWithItsWholeBody_ThenStandsAgain()
		{
			WildlifeFigure figure = Figure();
			try
			{
				figure.Strike();
				Play(figure, 0.3f, 0f);
				Assert.That(figure.Pose, Is.EqualTo(WildlifePose.Attack));
				Assert.That(figure.Weight(WildlifePose.Attack), Is.GreaterThan(0.9f));
				Assert.That(figure.HeadWeight, Is.LessThan(0.01f));
				Play(figure, 1.2f, 0f);
				Assert.That(figure.Pose, Is.EqualTo(WildlifePose.Idle));
				Assert.That(figure.Weight(WildlifePose.Attack), Is.LessThan(0.05f));
			}
			finally
			{
				figure.Dispose();
			}
		}

		[Test]
		public void Charging_ItStrikesWithItsHead_AndKeepsRunning()
		{
			WildlifeFigure figure = Figure();
			try
			{
				Play(figure, 1f, Gallop);
				figure.Strike();
				Play(figure, 0.3f, Gallop);
				Assert.That(figure.Pose, Is.EqualTo(WildlifePose.Gallop));
				Assert.That(figure.HeadWeight, Is.GreaterThan(0.9f));
				Play(figure, 1f, Gallop);
				Assert.That(figure.HeadWeight, Is.LessThan(0.05f));
			}
			finally
			{
				figure.Dispose();
			}
		}

		[Test]
		public void Dead_ItStaysDown_UntilItIsMetAgainAlive()
		{
			WildlifeFigure figure = Figure();
			Transform parent = figure.GameObject.transform.parent;
			try
			{
				figure.Strike();
				Play(figure, 3f, 0f, 0f);
				figure.Strike();
				Play(figure, 1f, Walk, 3f);
				Assert.That(figure.Pose, Is.EqualTo(WildlifePose.Death), "a corpse that is slid along does not walk");
				Assert.That(figure.Weight(WildlifePose.Death), Is.GreaterThan(0.99f));
				figure.Settle();
				Assert.That(figure.Weight(WildlifePose.Idle), Is.EqualTo(1f), "respawned");
			}
			finally
			{
				figure.Dispose();
			}
			Assert.That(parent.childCount, Is.EqualTo(0), "it takes its model with it");
		}
	}
}
