using System.Collections.Generic;
using FishMMO.Shared.WorldDesign;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Where a Gate Stone stands at its site (<see cref="GateStoneSpot"/>): never inside a piece laid there. A ley nexus's
	/// obelisk fills the site's middle, where the stone stood hidden.
	/// </summary>
	public class GateStoneSpotTests
	{
		private static GateStoneSpot.Obstacle At(float x, float y, float radius) => new GateStoneSpot.Obstacle { Centre = new Vector2(x, y), Radius = radius };

		[Test]
		public void AClearMiddleKeepsTheTemplateSpot()
		{
			// A stone circle: a ring of stones round an open middle.
			var ring = new List<GateStoneSpot.Obstacle>();
			for (int i = 0; i < 6; ++i)
			{
				float a = i * Mathf.PI / 3.0f;
				ring.Add(At(Mathf.Sin(a) * 6.0f, Mathf.Cos(a) * 6.0f, 0.8f));
			}
			Vector2 spot = GateStoneSpot.Choose(Vector2.zero, ring, 10.0f, out bool found);
			Assert.That(found, Is.True);
			Assert.That(spot, Is.EqualTo(Vector2.zero));
		}

		[Test]
		public void AnObeliskInTheMiddleMovesTheStoneOutBehindIt()
		{
			var obelisk = new List<GateStoneSpot.Obstacle> { At(0.0f, 0.0f, 1.2f) };
			Vector2 spot = GateStoneSpot.Choose(Vector2.zero, obelisk, 10.0f, out bool found);
			Assert.That(found, Is.True);
			Assert.That(GateStoneSpot.IsClear(spot, obelisk), Is.True);
			// Straight behind the site, where a waypoint stands, on the first ring that is clear (1.2 + 0.5 + 0.75 = 2.45 -> 3 m).
			Assert.That(spot.x, Is.EqualTo(0.0f).Within(1e-4f));
			Assert.That(spot.y, Is.EqualTo(-3.0f).Within(1e-4f));
		}

		[Test]
		public void AnObeliskInsideARingFindsTheGapBetween()
		{
			var pieces = new List<GateStoneSpot.Obstacle> { At(0.0f, 0.0f, 1.2f) };
			for (int i = 0; i < 6; ++i)
			{
				float a = i * Mathf.PI / 3.0f;
				pieces.Add(At(Mathf.Sin(a) * 4.0f, Mathf.Cos(a) * 4.0f, 0.6f));
			}
			Vector2 spot = GateStoneSpot.Choose(Vector2.zero, pieces, 10.0f, out bool found);
			Assert.That(found, Is.True);
			Assert.That(GateStoneSpot.IsClear(spot, pieces), Is.True);
		}

		[Test]
		public void TheChoiceIsDeterministic()
		{
			var obelisk = new List<GateStoneSpot.Obstacle> { At(0.3f, -0.2f, 1.5f), At(-2.0f, -3.0f, 1.0f) };
			Vector2 first = GateStoneSpot.Choose(Vector2.zero, obelisk, 10.0f, out _);
			Vector2 second = GateStoneSpot.Choose(Vector2.zero, obelisk, 10.0f, out _);
			Assert.That(second, Is.EqualTo(first));
		}

		[Test]
		public void NothingClearKeepsTheTemplateSpotAndSaysSo()
		{
			var wall = new List<GateStoneSpot.Obstacle> { At(0.0f, 0.0f, 50.0f) };
			Vector2 spot = GateStoneSpot.Choose(new Vector2(1.0f, 2.0f), wall, 10.0f, out bool found);
			Assert.That(found, Is.False);
			Assert.That(spot, Is.EqualTo(new Vector2(1.0f, 2.0f)));
		}

		[Test]
		public void AnAlreadyClearStoneIsNotMoved()
		{
			// Re-running the placement tool must leave a stone that is already clear where it is.
			var obelisk = new List<GateStoneSpot.Obstacle> { At(0.0f, 0.0f, 1.2f) };
			Vector2 placed = new Vector2(2.0f, 3.0f);
			Assert.That(GateStoneSpot.Choose(placed, obelisk, 10.0f, out _), Is.EqualTo(placed));
		}
	}
}
