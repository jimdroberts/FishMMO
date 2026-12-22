using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Scene object interest: the 125 m cells, the cell distance on the ground, and the start and stay reach.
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
		public void AnObject_StartsWithinOneCell_AndStopsBeyondTwo()
		{
			Assert.IsTrue(SceneObjectInterest.IsStarted(0, isStreamed: false));
			Assert.IsTrue(SceneObjectInterest.IsStarted(1, isStreamed: false));
			Assert.IsFalse(SceneObjectInterest.IsStarted(2, isStreamed: false), "a stopped object waits until the player is within one cell");
			Assert.IsTrue(SceneObjectInterest.IsStarted(2, isStreamed: true), "a started object stays started one cell further");
			Assert.IsFalse(SceneObjectInterest.IsStarted(3, isStreamed: true));
		}
	}
}
