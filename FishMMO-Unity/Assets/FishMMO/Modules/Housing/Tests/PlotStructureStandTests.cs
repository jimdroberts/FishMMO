using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What stands on a plot follows the plot's list (<see cref="PlotFoundation.ApplyStructures"/>), the same way on the server
	/// and on a client.
	/// </summary>
	[TestFixture]
	public class PlotStructureStandTests
	{
		private static readonly Vector3 At = new Vector3(3000f, 5f, 3000f);

		private HousingTestPlot world;
		private PlotStructureTemplate house;
		private PlotStructureTemplate barn;

		[SetUp]
		public void SetUp()
		{
			world = new HousingTestPlot();
			house = world.Structure("Test Stand House");
			barn = world.Structure("Test Stand Barn");
		}

		[TearDown]
		public void TearDown() => world.Dispose();

		[Test]
		public void AListedStructure_StandsWhereItWasPut_InThePlotsScene()
		{
			PlotFoundation plot = world.Plot(At);
			plot.ApplyStructures(new[] { HousingTestPlot.Placed(1, house, new Vector3(3f, 0.5f, -2f), 90f) });

			GameObject stood = plot.StandingObject(1);
			Assert.IsNotNull(stood);
			Assert.AreEqual(0f, (stood.transform.position - (At + new Vector3(3f, 0.5f, -2f))).magnitude, 1e-3f);
			Assert.AreEqual(90f, stood.transform.eulerAngles.y, 1e-2f);
			Assert.AreEqual(plot.gameObject.scene, stood.scene, "copies of a scene are stacked, and it collides only in its own");
			Assert.IsNull(stood.transform.parent, "a house is no part of the deed post");
			Assert.IsNotNull(stood.GetComponent<Collider>(), "and it is solid");
		}

		[Test]
		public void AStructureThatStays_IsNotBuiltAgain_AndOneThatLeavesTheList_IsTakenDown()
		{
			PlotFoundation plot = world.Plot(At);
			HousingPlacedStructure first = HousingTestPlot.Placed(1, house, Vector3.zero);
			HousingPlacedStructure second = HousingTestPlot.Placed(2, barn, new Vector3(0f, 0f, 6f));
			plot.ApplyStructures(new[] { first });
			GameObject stood = plot.StandingObject(1);

			plot.ApplyStructures(new[] { first, second });
			Assert.AreSame(stood, plot.StandingObject(1));
			GameObject other = plot.StandingObject(2);
			Assert.IsNotNull(other);

			plot.ApplyStructures(new[] { second });
			Assert.IsTrue(stood == null, "it is gone from the scene");
			Assert.IsNull(plot.StandingObject(1));
			Assert.AreSame(other, plot.StandingObject(2));
		}

		[Test]
		public void AStructureThatMoved_StandsAnew()
		{
			PlotFoundation plot = world.Plot(At);
			plot.ApplyStructures(new[] { HousingTestPlot.Placed(1, house, Vector3.zero) });
			GameObject before = plot.StandingObject(1);
			plot.ApplyStructures(new[] { HousingTestPlot.Placed(1, house, new Vector3(2f, 0f, 0f)) });
			Assert.IsTrue(before == null);
			Assert.AreEqual(At.x + 2f, plot.StandingObject(1).transform.position.x, 1e-3f);
		}

		[Test]
		public void ListenersHearOfAChange_AndNotOfTheSameListAgain()
		{
			PlotFoundation plot = world.Plot(At);
			int changes = 0;
			var stood = new List<long>();
			var gone = new List<long>();
			void Stood(PlotFoundation at, HousingPlacedStructure placed, GameObject _) { if (at == plot) stood.Add(placed.StructureID); }
			void Gone(PlotFoundation at, long id) { if (at == plot) gone.Add(id); }
			plot.OnStructuresChanged += _ => changes++;
			PlotFoundation.Registry.OnStructureStood += Stood;
			PlotFoundation.Registry.OnStructureGone += Gone;
			try
			{
				var list = new[] { HousingTestPlot.Placed(1, house, Vector3.zero) };
				plot.ApplyStructures(list);
				plot.ApplyStructures(list);
				Assert.AreEqual(1, changes);
				plot.ApplyStructures(null);
				Assert.AreEqual(2, changes);
				CollectionAssert.AreEqual(new long[] { 1 }, stood);
				CollectionAssert.AreEqual(new long[] { 1 }, gone);
			}
			finally
			{
				PlotFoundation.Registry.OnStructureStood -= Stood;
				PlotFoundation.Registry.OnStructureGone -= Gone;
			}
		}

		/// <summary>What a client is sent: the row it names the plot by, and the houses, in one read. Late arrivals get the same.</summary>
		[Test]
		public void AClientTakesTheWholeState_InOneRead()
		{
			PlotFoundation plot = world.Plot(At, plotID: 17);
			plot.ReadState(PlotState.Building, 99, 23, new[] { HousingTestPlot.Placed(7, house, Vector3.zero) });
			Assert.AreEqual(23, plot.PlotID);
			Assert.AreEqual(PlotState.Building, plot.State);
			Assert.AreEqual(99, plot.BuilderCharacterID);
			Assert.AreEqual(1, plot.Structures.Count);
			Assert.IsNotNull(plot.StandingObject(7));
		}

		[Test]
		public void TheVolumesOfWhatStands_AreThoseOfItsTemplates()
		{
			var into = new List<Bounds>();
			HousingPlacedStructure unknown = HousingTestPlot.Placed(3, house, Vector3.zero);
			unknown.TemplateID = 1234567;
			PlotBuildRules.CollectBounds(At, new[] { HousingTestPlot.Placed(1, house, new Vector3(3f, 0f, 0f), 90f), unknown }, into);
			Assert.AreEqual(1, into.Count, "one that is not in this build takes no room");
			Assert.AreEqual(4f, into[0].size.x, 1e-3f);
			Assert.AreEqual(6f, into[0].size.z, 1e-3f);
			Assert.AreEqual(At.x + 3f, into[0].center.x, 1e-3f);
		}
	}
}
