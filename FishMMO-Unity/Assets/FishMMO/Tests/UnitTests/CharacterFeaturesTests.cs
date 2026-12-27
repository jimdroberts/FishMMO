using System;
using System.Linq;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The body and face a player chooses: kept in two numbers that are stored and sent, refused when no slider could have
	/// made them, and turned into a height and a skin colour of the character's own race.
	/// </summary>
	[TestFixture]
	public class CharacterFeaturesTests
	{
		private static CharacterFeature[] All => (CharacterFeature[])Enum.GetValues(typeof(CharacterFeature));

		private static RaceTemplate Race(string name) =>
			AssetDatabase.LoadAssetAtPath<RaceTemplate>($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{name}.asset");

		private static CharacterFeatures Everything()
		{
			var features = new CharacterFeatures();
			foreach (CharacterFeature feature in All)
			{
				features[feature] = feature == CharacterFeature.Muscle ? 71 : ((int)feature % 2 == 0 ? -1 : 1) * (int)(90 - (int)feature);
			}
			return features;
		}

		[Test]
		public void EachFeatureKeepsItsOwnPlace()
		{
			Assert.That(All.Select(f => (int)f), Is.EqualTo(Enumerable.Range(0, CharacterFeatures.Count)));
			foreach (CharacterFeature feature in All)
			{
				CharacterFeatures features = Everything();
				features[feature] = CharacterFeatures.Least(feature);
				foreach (CharacterFeature other in All)
				{
					Assert.That(features[other], Is.EqualTo(other == feature ? CharacterFeatures.Least(feature) : Everything()[other]), $"{other} after {feature} was set");
				}
			}
			// Stored as these numbers: a feature that moves changes the face of everybody made before.
			Assert.That(new CharacterFeatures { [CharacterFeature.Height] = 1, [CharacterFeature.Skin] = -1 }.Low, Is.EqualTo(0xFF000001L));
			Assert.That(new CharacterFeatures { [CharacterFeature.Chin] = 2, [CharacterFeature.FaceLength] = 1 }.High, Is.EqualTo((1L << 48) | 2L));
		}

		[Test]
		public void OnlyWhatASliderCanMake_IsValid()
		{
			Assert.That(default(CharacterFeatures).IsValid, Is.True, "a character made before there was a choice");
			Assert.That(Everything().IsValid, Is.True);
			Assert.That(new CharacterFeatures(0x7F, 0).IsValid, Is.False, "taller than the tallest");
			Assert.That(new CharacterFeatures(0x80, 0).IsValid, Is.False, "shorter than the shortest");
			Assert.That(new CharacterFeatures(0xFFL << 16, 0).IsValid, Is.False, "less than no muscle");
			Assert.That(new CharacterFeatures(0, 1L << 56).IsValid, Is.False, "past the last feature");
			CharacterFeatures clamped = default;
			clamped[CharacterFeature.Jaw] = 4000;
			clamped[CharacterFeature.Muscle] = -5;
			Assert.That(clamped[CharacterFeature.Jaw], Is.EqualTo(100));
			Assert.That(clamped[CharacterFeature.Muscle], Is.Zero);
		}

		[Test]
		public void SomebodyAtRandom_IsValid_AndNotSomebodyElse()
		{
			var random = new System.Random(5);
			CharacterFeatures[] people = Enumerable.Range(0, 200).Select(_ => CharacterFeatures.Random(random.NextDouble)).ToArray();
			Assert.That(people.All(p => p.IsValid), Is.True);
			Assert.That(people.Distinct().Count(), Is.EqualTo(people.Length));
			foreach (CharacterFeature feature in All)
			{
				Assert.That(people.Max(p => p[feature]), Is.GreaterThan(60), $"{feature} goes far up");
				Assert.That(people.Min(p => p[feature]), Is.LessThan(CharacterFeatures.Least(feature) + 40), $"{feature} goes far down");
			}
		}

		[Test]
		public void TheRequestAndTheList_CarryThem()
		{
			CharacterFeatures features = Everything();
			CharacterCreateBroadcast request = WireRoundTrip.RoundTrip(new CharacterCreateBroadcast
			{
				CharacterName = "Somebody",
				ModelIndex = 1,
				Features = features,
				SceneName = "Somewhere",
				SpawnerName = "Spawn",
			});
			Assert.That(request.Features, Is.EqualTo(features));
			Assert.That(request.SpawnerName, Is.EqualTo("Spawn"), "nothing after it moved");
			Assert.That(WireRoundTrip.RoundTrip(new CharacterDetails { CharacterName = "Somebody", Features = features }).Features, Is.EqualTo(features));
		}

		/// <summary>The client adds the character to its list itself, before the server lists it.</summary>
		[Test]
		public void ACharacterJustMade_IsListedAsItWasMade()
		{
			var made = new CharacterCreateBroadcast
			{
				CharacterName = "Somebody",
				RaceTemplateID = Race("Human").ID,
				Gender = CharacterGender.Female,
				ModelIndex = 1,
				Features = Everything(),
				SceneName = "Somewhere",
			};
			CharacterDetails listed = UITKCharacterSelect.Created(made);
			Assert.That(listed.Features, Is.EqualTo(made.Features), "its body and face");
			Assert.That(listed.CharacterName, Is.EqualTo(made.CharacterName));
			Assert.That(listed.SceneName, Is.EqualTo(made.SceneName));
			Assert.That(listed.RaceTemplateID, Is.EqualTo(made.RaceTemplateID));
			Assert.That(listed.Gender, Is.EqualTo(made.Gender));
			Assert.That(listed.ModelIndex, Is.EqualTo(made.ModelIndex));
		}

		/// <summary>
		/// An animated body takes a new build and face at any time: a clip that keys a shape holds it at the clip's own value,
		/// and a slider moved after the model stands there changes nothing.
		/// </summary>
		[Test]
		public void NoClipHoldsAShapeOfTheBodyOrTheFace([Values("HumanoidMale", "HumanoidFemale")] string body)
		{
			string folder = $"Assets/Prefabs/Client/Models/{body}/{body}";
			AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath($"{folder}.fbx").OfType<AnimationClip>()
				.Where(clip => !clip.name.StartsWith("__preview__")).ToArray();
			Assert.That(clips, Is.Not.Empty);
			GameObject model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}.prefab"));
			try
			{
				Animator animator = model.GetComponentInChildren<Animator>();
				var shapes = (from skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
					where skin.sharedMesh != null
					from shape in Enumerable.Range(0, skin.sharedMesh.blendShapeCount)
					select (skin, shape)).ToArray();
				Assert.That(shapes, Is.Not.Empty);
				// Nothing is on screen in a test, and an animator that is not drawn writes nothing.
				animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
				var held = new System.Collections.Generic.List<string>();
				foreach (AnimationClip clip in clips)
				{
					AnimationPlayableUtilities.PlayClip(animator, clip, out PlayableGraph graph);
					graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
					graph.Evaluate(0.05f);
					foreach ((SkinnedMeshRenderer skin, int shape) in shapes)
					{
						skin.SetBlendShapeWeight(shape, 37f);
					}
					graph.Evaluate(0.05f);
					held.AddRange(shapes.Where(s => Mathf.Abs(s.skin.GetBlendShapeWeight(s.shape) - 37f) > 0.01f)
						.Select(s => $"{clip.name}: {s.skin.name} {s.skin.sharedMesh.GetBlendShapeName(s.shape)}"));
					graph.Destroy();
				}
				Assert.That(held, Is.Empty, "shapes a clip holds");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(model);
			}
		}

		[TestCase("Human", 1.8f)]
		[TestCase("Elf", 1.88f)]
		[TestCase("Orc", 1.98f)]
		[TestCase("Dwarf", 1.35f)]
		[TestCase("Halfling", 1.1f)]
		public void ARaceStandsAsTallAsItWasPlanned(string name, float metres) =>
			Assert.That(Race(name).BodyHeight, Is.EqualTo(metres).Within(1e-4f));

		[TestCase("Human")]
		[TestCase("Elf")]
		[TestCase("Orc")]
		public void ARaceKeepsToItsOwnHeightsAndColours(string name)
		{
			RaceTemplate race = Race(name);
			// The model is 1.6 m tall; the race says how tall it stands in the world.
			Assert.That(1.6f * race.Stature(0), Is.EqualTo(race.BodyHeight).Within(1e-5f));
			Assert.That(1.6f * race.Stature(-100), Is.EqualTo(race.BodyHeight * race.HeightRange.x).Within(1e-5f));
			Assert.That(1.6f * race.Stature(100), Is.EqualTo(race.BodyHeight * race.HeightRange.y).Within(1e-5f));
			Assert.That(race.BodyHeight * race.HeightRange.y, Is.LessThan(2.25f), "everybody fits a house's door");
			Assert.That(race.HasSkinTones, Is.True);
			Assert.That(race.SkinTones.Length, Is.GreaterThanOrEqualTo(13), "a wide choice");
			Assert.That(race.SkinTones.Length % 2, Is.EqualTo(1), "the painted skin is in the middle");
			Assert.That(race.SkinTones[race.SkinTones.Length / 2], Is.EqualTo(Color.white));
			Assert.That(race.SkinTone(0), Is.EqualTo(Color.white));
			float before = float.MaxValue;
			for (int step = -100; step <= 100; step += 5)
			{
				float light = race.SkinTone(step).grayscale;
				Assert.That(light, Is.LessThan(before), $"darker at every step ({step})");
				Assert.That(race.SkinTone(step).b, Is.GreaterThan(0.2f));
				before = light;
			}
		}

		[Test]
		public void TheCreationScreen_HasAPageAndASliderForEveryFeature()
		{
			var field = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
			var body = ((CharacterFeature Feature, string Label)[])typeof(UITKCharacterCreate).GetField("BodyFeatures", field).GetValue(null);
			var face = ((CharacterFeature Feature, string Label)[])typeof(UITKCharacterCreate).GetField("FaceFeatures", field).GetValue(null);
			Assert.That(body.Concat(face).Select(f => f.Feature), Is.EquivalentTo(All));
			Assert.That(body.Concat(face).Select(f => f.Label), Is.Unique);
			string screen = ProjectFiles.ReadAllText("Assets/FishMMO/Client/GUI/Login/CharacterCreate/UICharacterCreate.uxml");
			foreach (string list in new[] { "TabNames", "PageNames" })
			{
				foreach (string element in (string[])typeof(UITKCharacterCreate).GetField(list, field).GetValue(null))
				{
					Assert.That(screen, Does.Contain($"name=\"{element}\""));
				}
			}
		}

		[Test]
		public void TheServer_RefusesWhatNoSliderMade()
		{
			string server = ProjectFiles.ReadAllText("Assets/FishMMO/Server/Implementation/LoginServer/CharacterCreate/CharacterCreateSystem.cs");
			Assert.That(server, Does.Contain("!msg.Features.IsValid"));
		}
	}
}
