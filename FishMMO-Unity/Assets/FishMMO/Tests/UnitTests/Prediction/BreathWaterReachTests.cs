using FishMMO.Shared;
using FishMMO.Shared.Weather;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What counts as being in the water for breath: a sea is sampled everywhere in its scene, so a character on dry land
	/// above it must count as out of it (its attribute controller never slept in any scene with a sea while it did not).
	/// </summary>
	public class BreathWaterReachTests
	{
		private static bool Reaches(WaterBody body, float surface, float feet, float height = 1.8f)
		{
			var water = new WaterSample { Body = body, Surface = surface };
			return BreathRules.WaterReaches(water, feet, water.Present ? surface - (feet + height) : float.NegativeInfinity);
		}

		[Test]
		public void OnAHillAboveTheSea_TheWaterDoesNotReach() => Assert.IsFalse(Reaches(WaterBody.Sea, 0f, 40f));

		[Test]
		public void Wading_WithTheHeadOut_DoesNotReach() => Assert.IsFalse(Reaches(WaterBody.Lake, 1f, 0f));

		[Test]
		public void WithTheHeadUnder_Reaches()
		{
			Assert.IsTrue(Reaches(WaterBody.Sea, 2f, 0f));
			Assert.IsTrue(Reaches(WaterBody.River, 1.81f, 0f));
		}

		[Test]
		public void LavaReaches_AtTheFeet_AndNotFromBelow()
		{
			Assert.IsTrue(Reaches(WaterBody.Lava, 0.1f, 0f));
			Assert.IsFalse(Reaches(WaterBody.Lava, 0f, 0.1f));
		}

		[Test]
		public void SteppedOnlyWhileTheWaterReaches_BreathAndDamageAreTheSame()
		{
			const float height = 1.8f, max = 4f, delta = 1f / 30f;
			var random = new System.Random(7);
			float always = max, slept = max, feet = 5f, drift = 0f;
			bool asleep = false;
			int skipped = 0, emptied = 0, burned = 0, naps = 0;
			for (int tick = 0; tick < 60000; tick++)
			{
				if (tick % 150 == 0)
				{
					drift = (float)(random.NextDouble() - 0.5) * 0.2f;
				}
				feet = UnityEngine.Mathf.Clamp(feet + drift, -6f, 8f);
				// A lava sea for the last third; its swimmers here are not immune.
				var water = new WaterSample { Body = tick < 40000 ? WaterBody.Sea : WaterBody.Lava, Surface = 0f };
				float headDepth = water.Surface - (feet + height);
				bool holding = headDepth > 0f;
				bool burns = water.Body == WaterBody.Lava && water.DepthOf(feet) > 0f;
				bool reaches = BreathRules.WaterReaches(water, feet, headDepth);

				always = BreathRules.Step(always, max, holding, delta);
				// As the server does it: the motor's step wakes the sleeper, then the controllers that are awake run.
				if (reaches)
				{
					asleep = false;
				}
				if (asleep)
				{
					skipped++;
					Assert.IsFalse(burns, $"tick {tick}: lava burned a sleeping character");
					Assert.IsFalse(holding, $"tick {tick}: a sleeping character held its breath");
				}
				else
				{
					slept = BreathRules.Step(slept, max, holding, delta);
					asleep = !holding && slept == max && !reaches;
					naps += asleep ? 1 : 0;
				}
				Assert.AreEqual(always, slept, $"tick {tick}: breath");
				emptied += always <= 0f ? 1 : 0;
				burned += burns ? 1 : 0;
			}
			Assert.Greater(skipped, 5000);
			Assert.Greater(naps, 10);
			Assert.Greater(emptied, 100);
			Assert.Greater(burned, 100);
		}

		[Test]
		public void TheMotorStep_AndTheSleep_AskTheSameQuestion()
		{
			const string prediction = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/";
			string after = SourceScanPins.Body(SourceScanPins.ReadCode(prediction + "KCC/KCCPlayer.cs"), "private void AfterMotorStep(");
			Assert.IsNull(SourceScanPins.InOrder(after, "if (CharacterController.WaterReachesBreath)", "NoteWaterChanged()"));
			string step = SourceScanPins.Body(SourceScanPins.ReadCode(prediction + "CharacterAttribute/CharacterAttributeController.Breath.cs"), "private void StepBreath(");
			StringAssert.Contains("breathQuiet = !holding && breath == max && !kcc.WaterReachesBreath;", step);
		}

		[Test]
		public void NoWater_DoesNotReach() => Assert.IsFalse(Reaches(WaterBody.None, float.NegativeInfinity, 0f));
	}
}
