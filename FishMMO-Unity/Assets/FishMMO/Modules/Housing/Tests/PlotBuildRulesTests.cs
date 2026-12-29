using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Where a building may stand (<see cref="PlotBuildRules"/>): the rules the build window colours its ghost with and the
	/// server decides with.
	/// </summary>
	[TestFixture]
	public class PlotBuildRulesTests
	{
		private static readonly Vector3 Origin = new Vector3(100f, 10f, -50f);

		private HousingTestPlot world;
		private PlotStructureTemplate house;

		[SetUp]
		public void SetUp()
		{
			world = new HousingTestPlot();
			house = world.Structure("Test Rules House");
		}

		[TearDown]
		public void TearDown() => world.Dispose();

		/// <summary>20 by 20 m and 12 m high, resting on the origin.</summary>
		private static Bounds Plot() => new Bounds(Origin + new Vector3(0f, 6f, 0f), new Vector3(20f, 12f, 20f));

		private static PlotBuildRules.GroundProbe Ground(float lowest, float highest)
		{
			return (Bounds footprint, out float low, out float high) =>
			{
				low = lowest;
				high = highest;
				return true;
			};
		}

		private static bool NoGround(Bounds footprint, out float low, out float high)
		{
			low = high = 0f;
			return false;
		}

		private PlotPlacementResult Ask(Vector3 local, float yaw = 0f, List<Bounds> standing = null, Vector3? post = null,
			PlotBuildRules.GroundProbe ground = null, PlotStructureTemplate template = null)
		{
			return PlotBuildRules.Evaluate(Plot(), Origin, post, template ?? house, ref local, ref yaw, standing, ground ?? Ground(Origin.y, Origin.y), out _);
		}

		[Test]
		public void AHouseInTheMiddle_MayStand()
		{
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(Vector3.zero));
		}

		[Test]
		public void NumbersThatAreNone_AreRefusedBeforeAnythingElse()
		{
			foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
			{
				Assert.AreEqual(PlotPlacementResult.InvalidPosition, Ask(new Vector3(bad, 0f, 0f)));
				Assert.AreEqual(PlotPlacementResult.InvalidPosition, Ask(new Vector3(0f, bad, 0f)));
				Assert.AreEqual(PlotPlacementResult.InvalidPosition, Ask(new Vector3(0f, 0f, bad)));
				Assert.AreEqual(PlotPlacementResult.InvalidTurn, Ask(Vector3.zero, bad));
				Assert.IsFalse(PlotBuildRules.IsInReach(Plot(), new Vector3(bad, Origin.y, Origin.z)), "nor is that anywhere to stand");
			}
		}

		[TestCase(0f, 0f)]
		[TestCase(90f, 90f)]
		[TestCase(359.8f, 0f)]
		[TestCase(-90f, 270f)]
		[TestCase(450.2f, 90f)]
		public void ATurnOnAStep_IsMadeExact(float asked, float exact)
		{
			Assert.IsTrue(PlotBuildRules.TrySnapYaw(asked, out float snapped));
			Assert.AreEqual(exact, snapped);
		}

		[TestCase(45f)]
		[TestCase(89f)]
		[TestCase(1f)]
		[TestCase(1e9f)]
		public void ATurnBetweenSteps_IsRefused(float asked)
		{
			Assert.IsFalse(PlotBuildRules.TrySnapYaw(asked, out _));
			Assert.AreEqual(PlotPlacementResult.InvalidTurn, Ask(Vector3.zero, asked));
		}

		[Test]
		public void FourPresses_ComeBackRound()
		{
			float yaw = 0f;
			for (int i = 0; i < 4; i++)
			{
				yaw = PlotBuildRules.Turn(yaw, -1);
				Assert.IsTrue(PlotBuildRules.TrySnapYaw(yaw, out float snapped) && snapped == yaw);
			}
			Assert.AreEqual(0f, yaw);
		}

		/// <summary>6 wide and 4 deep: its middle may be 7 m from the side it is 6 along, and 8 m from the other.</summary>
		[Test]
		public void AHouseMayTouchThePlotLine_AndNotCrossIt()
		{
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(new Vector3(7f, 0f, 8f)));
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Ask(new Vector3(7.25f, 0f, 0f)));
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Ask(new Vector3(0f, 0f, -8.25f)));
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Ask(new Vector3(7f, 0f, 8f), 90f), "turned, it is 6 deep");
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(new Vector3(8f, 0f, 7f), 90f));
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Ask(new Vector3(500f, 0f, 0f)));
		}

		[Test]
		public void TwoHousesMayTouch_AndNotOverlap()
		{
			var standing = new List<Bounds> { house.GetBounds(Origin, 0f) };
			Assert.AreEqual(PlotPlacementResult.Occupied, Ask(Vector3.zero, 0f, standing));
			Assert.AreEqual(PlotPlacementResult.Occupied, Ask(new Vector3(0f, 0f, 3.75f), 0f, standing));
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(new Vector3(0f, 0f, 4f), 0f, standing));

			// Ground is what they share: a house does not stand on another's roof, whatever heights are asked for.
			var high = new List<Bounds> { house.GetBounds(Origin + new Vector3(0f, 8f, 0f), 0f) };
			Assert.AreEqual(PlotPlacementResult.Occupied, Ask(Vector3.zero, 0f, high));
		}

		[Test]
		public void TheDeedPostStaysFree()
		{
			Vector3 post = Origin + new Vector3(0f, 0f, 10f);
			Assert.AreEqual(PlotPlacementResult.CoversPost, Ask(new Vector3(0f, 0f, 8f), 0f, null, post), "right up against it");
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(new Vector3(0f, 0f, 7f), 0f, null, post), "a metre short of it");
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(new Vector3(6f, 0f, 8f), 0f, null, post), "beside it");
		}

		[Test]
		public void TheGroundHasToBeThere_AndNearlyLevel()
		{
			float y = Origin.y;
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(Vector3.zero, ground: Ground(y - 0.25f, y + 0.25f)));
			Assert.AreEqual(PlotPlacementResult.NotLevel, Ask(Vector3.zero, ground: Ground(y - 0.5f, y + 0.5f)));
			Assert.AreEqual(PlotPlacementResult.NotLevel, Ask(Vector3.zero, ground: NoGround));
		}

		/// <summary>The height a client asks for is no part of the answer: the house stands on the highest ground under it.</summary>
		[Test]
		public void TheHeightIsTheGrounds_WhateverWasAskedFor()
		{
			var local = new Vector3(1f, 500f, 2f);
			float yaw = 90.3f;
			PlotPlacementResult verdict = PlotBuildRules.Evaluate(Plot(), Origin, null, house, ref local, ref yaw, null, Ground(Origin.y, Origin.y + 0.5f), out Bounds bounds);
			Assert.AreEqual(PlotPlacementResult.Allowed, verdict);
			Assert.AreEqual(0.5f, local.y, 1e-4f);
			Assert.AreEqual(90f, yaw);
			Assert.AreEqual(Origin.y + 0.5f, bounds.min.y, 1e-3f);
		}

		[Test]
		public void AHouseTallerThanThePlotAllows_DoesNotFit()
		{
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(Vector3.zero, template: world.Structure("Test Rules Tower", height: 12f)));
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(Vector3.zero, template: world.Structure("Test Rules Taller", height: 12.4f)), "ground is never quite level with the post");
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Ask(Vector3.zero, template: world.Structure("Test Rules Tallest", height: 13f)));
		}

		[Test]
		public void AnUnknownStructure_IsRefused()
		{
			var local = Vector3.zero;
			float yaw = 0f;
			Assert.AreEqual(PlotPlacementResult.UnknownStructure, PlotBuildRules.Evaluate(Plot(), Origin, null, null, ref local, ref yaw, null, Ground(10f, 10f), out _));
			Assert.AreEqual(PlotPlacementResult.UnknownPlot, PlotBuildRules.Evaluate(null, house, ref local, ref yaw, null, out _));
		}

		[Test]
		public void ReachIsMeasuredFromThePlotsEdge()
		{
			Bounds plot = Plot();
			Assert.IsTrue(PlotBuildRules.IsInReach(plot, Origin));
			Assert.IsTrue(PlotBuildRules.IsInReach(plot, Origin + new Vector3(10f + PlotBuildRules.ReachMetres - 0.1f, 0f, 0f)));
			Assert.IsFalse(PlotBuildRules.IsInReach(plot, Origin + new Vector3(10f + PlotBuildRules.ReachMetres + 0.1f, 0f, 0f)));
			Assert.IsFalse(PlotBuildRules.IsInReach(plot, Origin + new Vector3(0f, 200f, 0f)), "nor from high above it");
		}

		/// <summary>Pointing near the plot line still finds a place for the house, inside it.</summary>
		[Test]
		public void PointingAtTheEdge_PushesTheHouseIn()
		{
			Vector3 settled = PlotBuildRules.Settle(Plot(), Origin, house, Origin + new Vector3(9.9f, 3f, -9.9f), 0f);
			Assert.AreEqual(7f, settled.x, 1e-3f);
			Assert.AreEqual(-8f, settled.z, 1e-3f);
			Assert.AreEqual(PlotPlacementResult.Allowed, Ask(settled));

			Vector3 outside = PlotBuildRules.Settle(Plot(), Origin, house, Origin + new Vector3(15f, 0f, 0f), 0f);
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Ask(outside), "pointing past the line is answered as that");
		}

		/// <summary>Every verdict has an answer of its own to give, or is a request no window can make.</summary>
		[Test]
		public void EveryVerdictBecomesAnAnswer()
		{
			foreach (PlotPlacementResult verdict in System.Enum.GetValues(typeof(PlotPlacementResult)))
			{
				HousingResult answer = PlotBuildRules.ToHousingResult(verdict);
				Assert.AreEqual(verdict == PlotPlacementResult.Allowed, answer == HousingResult.Success, verdict.ToString());
			}
			Assert.AreEqual(HousingResult.SpaceTaken, PlotBuildRules.ToHousingResult(PlotPlacementResult.Occupied));
			Assert.AreEqual(HousingResult.GroundNotLevel, PlotBuildRules.ToHousingResult(PlotPlacementResult.NotLevel));
		}

		// ── Measured in the scene ──

		[Test]
		public void TheGroundIsMeasuredInTheScene_ThroughWhoeverStandsOnIt()
		{
			var at = new Vector3(4000f, 20f, 4000f);
			PlotFoundation plot = world.Plot(at);
			world.Ground(at, new Vector3(60f, 1f, 60f));
			plot.gameObject.AddComponent<BoxCollider>().size = new Vector3(1f, 4f, 1f);
			Physics.SyncTransforms();

			var local = Vector3.zero;
			float yaw = 0f;
			Assert.AreEqual(PlotPlacementResult.Allowed, PlotBuildRules.Evaluate(plot, house, ref local, ref yaw, null, out _), "the plot's own post is no ground");
			Assert.AreEqual(0f, local.y, 0.01f);

			// A boulder under one corner.
			world.Ground(at + new Vector3(3f, 1.5f, 2f), new Vector3(1f, 1.5f, 1f));
			local = Vector3.zero;
			Assert.AreEqual(PlotPlacementResult.NotLevel, PlotBuildRules.Evaluate(plot, house, ref local, ref yaw, null, out _));
			local = new Vector3(-6f, 0f, 0f);
			Assert.AreEqual(PlotPlacementResult.Allowed, PlotBuildRules.Evaluate(plot, house, ref local, ref yaw, null, out _), "clear of it");
		}

		[Test]
		public void APlotOverNothing_HasNoGroundToBuildOn()
		{
			PlotFoundation plot = world.Plot(new Vector3(6000f, 20f, 4000f));
			var local = Vector3.zero;
			float yaw = 0f;
			Assert.AreEqual(PlotPlacementResult.NotLevel, PlotBuildRules.Evaluate(plot, house, ref local, ref yaw, null, out _));
		}
	}
}
