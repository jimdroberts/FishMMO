using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Interest;
using Nucleus.Systems;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The interest broadphase: scene copies are measured apart, no rule's cutoff reaches less far than the rule, and a rule
	/// that may only be stopped is never skipped inside its own scene copy.
	/// </summary>
	public class InterestBroadphaseTests
	{
		private sealed class StubRule : IBroadphaseRule
		{
			public InterestEffect Effects { get; set; }
			public float BroadphaseCutoff => 100f;
			public InterestResult Answer;
			public bool PrepareBroadphase(NetworkSystem networkSystem, NetworkSystemObject networkObject, out Vector3 standsAt)
			{
				standsAt = default;
				return true;
			}
			public InterestResult Evaluate(NetworkSystem networkSystem, Connection connection) => Answer;
		}

		/// <summary>The farthest from its origin anything in a world scene stands, in metres.</summary>
		private const float LargestCoordinate = 10000f;

		[Test]
		public void SceneCopies_AreFartherApart_ThanAnyCutoff()
		{
			var offsets = new List<Vector3>();
			for (int block = 0; block < 3000; ++block)
			{
				offsets.Add(InterestBroadphase.CopyOffset(block));
			}
			var seen = new HashSet<Vector3>(offsets);
			Assert.AreEqual(offsets.Count, seen.Count, "every copy has a block of its own");

			// Two objects of different copies, each as near the other's block as a scene allows.
			for (int a = 0; a < 64; ++a)
			{
				for (int b = a + 1; b < offsets.Count; ++b)
				{
					Vector3 gap = offsets[b] - offsets[a];
					float widest = Mathf.Max(Mathf.Abs(gap.x), Mathf.Abs(gap.y), Mathf.Abs(gap.z));
					if (widest - 2f * LargestCoordinate <= InterestBroadphase.SceneCutoff)
					{
						Assert.Fail($"copies {a} and {b} can be within the scene cutoff of each other");
					}
				}
			}
		}

		[Test]
		public void TheSceneCutoff_CoversAWholeScene()
		{
			float corner = new Vector3(LargestCoordinate, LargestCoordinate, LargestCoordinate).magnitude * 2f;
			Assert.Greater(InterestBroadphase.SceneCutoff, corner, "no two objects of one scene are ever farther apart");
		}

		[Test]
		public void EveryClassifiedAsset_IsCutOff_BeyondItsHideEdge()
		{
			string[] guids = AssetDatabase.FindAssets("t:ClassifiedDistanceCondition");
			Assert.IsNotEmpty(guids);
			foreach (string guid in guids)
			{
				var settings = AssetDatabase.LoadAssetAtPath<ClassifiedDistanceCondition>(AssetDatabase.GUIDToAssetPath(guid));
				float hideEdge = settings.GetMaximumDistance() * (1f + settings.GetHideDistancePercent());
				float cutoff = new ClassifiedDistanceInterestCondition(settings).BroadphaseCutoff;
				Assert.GreaterOrEqual(cutoff, hideEdge + 1f, settings.name);
				Assert.Less(cutoff, InterestBroadphase.CopySpacing - 2f * LargestCoordinate, settings.name);
				// Crowds only ever shorten a range, so the authored one is the farthest the rule holds an object.
				for (int neighbours = 0; neighbours < 400; neighbours += 20)
				{
					Assert.LessOrEqual(ObserverStreamingPolicy.ScaledRange(settings.GetMaximumDistance(), neighbours), settings.GetMaximumDistance(), settings.name);
				}
			}
		}

		[Test]
		public void RoundingInAFarBlock_IsWithinTheMargin()
		{
			foreach (int block in new[] { 1, 31, 32, 1023, 1024, 32767 })
			{
				Vector3 offset = InterestBroadphase.CopyOffset(block);
				var position = new Vector3(1234.567f, 89.012f, -3456.789f);
				Assert.Less(Vector3.Distance(position + offset - offset, position), 1f, $"block {block}");
			}
		}

		[Test]
		public void AWrappedRule_AnswersAsTheRule_AndCanAlwaysTakeAnObjectAway()
		{
			var rule = new StubRule { Effects = InterestEffect.Start, Answer = InterestResult.Start(false) };
			var wrapped = new BroadphaseInterestCondition(rule);
			Assert.AreSame(rule, wrapped.Rule);
			Assert.AreEqual(InterestEffect.Start | InterestEffect.Spawn, wrapped.Effects, "the engine narrows only a rule that declares Spawn");
			Assert.AreEqual(rule.Answer, wrapped.Evaluate(null, null));
			rule.Answer = InterestResult.Spawn(true);
			Assert.AreEqual(rule.Answer, wrapped.Evaluate(null, null));
		}

		[Test]
		public void WithoutABroadphase_ARuleIsRegisteredAsItIs()
		{
			InterestBroadphase.Uninstall();
			var rule = new StubRule { Effects = InterestEffect.Spawn };
			Assert.IsFalse(InterestBroadphase.IsInstalled);
			Assert.AreSame(rule, InterestBroadphase.Wrap(rule));
			Assert.IsFalse(InterestBroadphase.Install(null));
			Assert.AreSame(rule, InterestBroadphase.Wrap(rule));
		}

		[Test]
		public void APairIsLookedAt_AtLeastOnceARankingPass()
		{
			Assert.LessOrEqual(InterestBroadphase.EvaluationIntervalTicks, (uint)ObserverStreamingPolicy.RescheduleIntervalTicks);
			Assert.AreEqual(InterestBroadphase.LookPace.WithRanking, InterestBroadphase.Pace,
				"the server looks once a ranking pass unless a load test says otherwise");
		}
	}
}
