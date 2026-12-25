using FishMMO.Shared;
using Nucleus.Managers.Interest;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Scene object interest: the start and stay reach along the ground, and the parking grid's 125 m cells that must cover it.
	/// </summary>
	public class SceneObjectInterestTests
	{
		[Test]
		public void Cells_TruncateToWholeMetres_AndDivideTowardZero()
		{
			Assert.AreEqual(0, SceneObjectInterest.GridCell(0f));
			Assert.AreEqual(0, SceneObjectInterest.GridCell(124.9f));
			Assert.AreEqual(1, SceneObjectInterest.GridCell(125f));
			Assert.AreEqual(0, SceneObjectInterest.GridCell(-124.9f), "the cell either side of zero is twice as wide");
			Assert.AreEqual(-1, SceneObjectInterest.GridCell(-125f));
		}

		[Test]
		public void CellDistance_IsTheLargerGroundAxis_AndIgnoresHeight()
		{
			Assert.AreEqual(0, SceneObjectInterest.CellDistance(new Vector3(10f, 0f, 10f), new Vector3(100f, 900f, 100f)));
			Assert.AreEqual(2, SceneObjectInterest.CellDistance(new Vector3(0f, 0f, 0f), new Vector3(130f, 0f, 260f)));
			Assert.AreEqual(3, SceneObjectInterest.CellDistance(new Vector3(-200f, 0f, 0f), new Vector3(260f, 0f, 0f)));
		}

		[Test]
		public void AnObject_StartsNear_AndStaysALittleFurther_WhateverTheHeight()
		{
			Vector3 door = new Vector3(1000f, 50f, -700f);
			Vector3 At(float metres) => door + new Vector3(metres * 0.6f, 400f, metres * 0.8f);
			Assert.IsTrue(SceneObjectInterest.IsStarted(door, door, isStreamed: false));
			Assert.IsTrue(SceneObjectInterest.IsStarted(At(SceneObjectInterest.StartMetres - 1f), door, isStreamed: false));
			Assert.IsFalse(SceneObjectInterest.IsStarted(At(SceneObjectInterest.StartMetres + 1f), door, isStreamed: false), "an object the player does not hold waits until they are near");
			Assert.IsTrue(SceneObjectInterest.IsStarted(At(SceneObjectInterest.StartMetres + 1f), door, isStreamed: true), "one they hold stays a little further");
			Assert.IsFalse(SceneObjectInterest.IsStarted(At(SceneObjectInterest.StayMetres + 1f), door, isStreamed: true));
		}

		/// <summary>An object parks two cells from every player, and parking is all that would stop a started one from working.</summary>
		[Test]
		public void EveryObjectInReach_IsWithinTheCellsThatKeepItAwake()
		{
			for (float player = -700f; player <= 700f; player += 0.5f)
			{
				foreach (float side in new[] { -1f, 1f })
				{
					Vector3 placed = new Vector3(player + side * SceneObjectInterest.StayMetres, 0f, 0f);
					Assert.LessOrEqual(SceneObjectInterest.CellDistance(new Vector3(player, 0f, 0f), placed), SceneObjectInterest.WithinReachCells, $"player at {player}, object at {placed.x}");
				}
			}
		}

		/// <summary>A pair is skipped only where the object can neither start nor still be held.</summary>
		[Test]
		public void OnlyWhatCannotBeHeld_IsSkipped()
		{
			var rule = new SceneObjectInterestCondition(null);
			if (SceneObjectInterest.IsCullingSafe)
			{
				Assert.AreEqual(InterestEffect.Spawn, rule.Effects);
				Assert.Greater(rule.BroadphaseCutoff, SceneObjectInterest.StayMetres);
			}
			else
			{
				Assert.AreEqual(InterestEffect.Start, rule.Effects, "an engine that destroys a scene object it takes away may only stop it");
				Assert.AreEqual(InterestBroadphase.SceneCutoff, rule.BroadphaseCutoff);
			}
		}
	}
}
