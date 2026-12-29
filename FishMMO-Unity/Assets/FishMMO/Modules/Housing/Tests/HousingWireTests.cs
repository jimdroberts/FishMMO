using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>The building messages arrive as they were sent.</summary>
	[TestFixture]
	public class HousingWireTests
	{
		private static T RoundTrip<T>(T value) => Harness.WireRoundTrip.RoundTrip(value);

		[Test]
		public void APlacement_ArrivesWhole()
		{
			// Half of all template IDs are negative.
			HousingPlaceStructureBroadcast read = RoundTrip(new HousingPlaceStructureBroadcast
			{
				PlotID = 17, TemplateID = -123456789, LocalPosition = new Vector3(2.25f, 0f, -1.2f), Yaw = 270f, QuotedPrice = 19000, UseKit = true,
			});
			Assert.AreEqual(17, read.PlotID);
			Assert.AreEqual(-123456789, read.TemplateID);
			Assert.AreEqual(0f, (read.LocalPosition - new Vector3(2.25f, 0f, -1.2f)).magnitude, 0.002f);
			Assert.IsTrue(PlotBuildRules.TrySnapYaw(read.Yaw, out float yaw) && yaw == 270f);
			Assert.AreEqual(19000, read.QuotedPrice);
			Assert.IsTrue(read.UseKit);
		}

		[Test]
		public void AStandingBuilding_AndAnAnswer_ArriveWhole()
		{
			HousingPlacedStructure placed = RoundTrip(new HousingPlacedStructure { StructureID = 5000000000, TemplateID = -7, LocalPosition = new Vector3(1.5f, 0.125f, 3f), Yaw = 90f });
			Assert.AreEqual(5000000000, placed.StructureID);
			Assert.AreEqual(-7, placed.TemplateID);
			Assert.AreEqual(0.125f, placed.LocalPosition.y, 0.002f);
			Assert.AreEqual(90f, placed.Yaw, 0.01f);

			HousingResultBroadcast answer = RoundTrip(new HousingResultBroadcast { PlotID = 17, Result = HousingResult.SpaceTaken, Request = HousingRequest.PlaceStructure });
			Assert.AreEqual(HousingResult.SpaceTaken, answer.Result);
			Assert.AreEqual(HousingRequest.PlaceStructure, answer.Request);
		}
	}
}
