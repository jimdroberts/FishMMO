using System.Collections.Generic;
using System.Reflection;
using FishMMO.Database.Data;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server's side of building: who may, where, for what, and that every copy of a plot shows the same.
	/// </summary>
	/// <remarks>
	/// The database is not here. What is written, and that it is undone together, is for a server with one.
	/// </remarks>
	[TestFixture]
	public class HousingBuildingTests
	{
		private const long Owner = HousingTestPlot.OwnerID;
		private const long Guest = 99;
		private const long PlotID = 17;
		private static readonly Vector3 At = new Vector3(5000f, 5f, 5000f);

		private HousingTestPlot world;
		private HousingSystem housing;
		private PlotStructureTemplate house;

		[SetUp]
		public void SetUp()
		{
			world = new HousingTestPlot();
			house = world.Structure("Test Built House");
			housing = ScriptableObject.CreateInstance<HousingSystem>();
			typeof(HousingSystem).GetField("ownershipMode", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(housing, HousingOwnershipMode.Player);
			Assert.IsTrue(housing.IsHousingEnabled, "the mode set for the tests lets players own land");
		}

		[TearDown]
		public void TearDown()
		{
			world.Dispose();
			Object.DestroyImmediate(housing);
		}

		private static Dictionary<long, PlotPermission> Grant(PlotPermission permissions) => new Dictionary<long, PlotPermission> { { Guest, permissions } };

		private void Hold(params PlotStructureData[] structures) => Call("SetStructures", PlotID, new List<PlotStructureData>(structures), false);

		private void Call(string method, params object[] arguments)
		{
			typeof(HousingSystem).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(housing, arguments);
		}

		private PlotStructureData Row(long id, Vector3 local) => new PlotStructureData(id, PlotID, house.ID, local.x, local.y, local.z, 0f);

		// ── Who ──

		[Test]
		public void TheOwnerMayBuild_InABuildingSiteAndInAFinishedHouse()
		{
			foreach (PlotState state in new[] { PlotState.Building, PlotState.Occupied })
			{
				Assert.AreEqual(HousingResult.Success, HousingSystem.MayBuild(world.Plot(At, PlotID, state), Owner, 0), state.ToString());
			}
			Assert.AreEqual(HousingResult.WrongState, HousingSystem.MayBuild(world.Plot(At, PlotID, PlotState.Empty), Owner, 0));
			Assert.AreEqual(HousingResult.UnknownPlot, HousingSystem.MayBuild(null, Owner, 0));
		}

		[Test]
		public void AGuestMayDoWhatTheyWereGranted_AndOnlyInAFinishedHouse()
		{
			PlotFoundation plot = world.Plot(At, PlotID, PlotState.Occupied, Grant(PlotPermission.Enter | PlotPermission.PlaceItems));
			Assert.AreEqual(HousingResult.Success, HousingSystem.MayBuild(plot, Guest, 0), "either permission opens the window");
			Assert.AreEqual(HousingResult.Success, HousingSystem.MayBuild(plot, Guest, 0, PlotPermission.PlaceItems));
			Assert.AreEqual(HousingResult.NotPermitted, HousingSystem.MayBuild(plot, Guest, 0, PlotPermission.RemoveItems));

			PlotFoundation visited = world.Plot(At, PlotID, PlotState.Occupied, Grant(PlotPermission.Enter));
			Assert.AreEqual(HousingResult.NotPermitted, HousingSystem.MayBuild(visited, Guest, 0), "a key to the door is no permission to build");

			PlotFoundation site = world.Plot(At, PlotID, PlotState.Building, Grant(PlotPermission.Enter | PlotPermission.PlaceItems));
			Assert.AreEqual(HousingResult.NotPermitted, HousingSystem.MayBuild(site, Guest, 0));
		}

		[Test]
		public void GuildLand_CannotBeBuiltOn()
		{
			PlotFoundation plot = world.Plot(At, PlotID);
			plot.ApplyOwner(PlotOwner.ForGuild(5));
			Assert.AreEqual(HousingResult.NotPermitted, HousingSystem.MayBuild(plot, Owner, 5));
		}

		// ── The session ──

		[Test]
		public void ASessionOpensNearThePlot_ForWhoeverMayBuild()
		{
			PlotFoundation plot = world.Plot(At, PlotID);
			Assert.AreEqual(HousingResult.TooFar, housing.BeginBuilding(world.Player(Owner, At + new Vector3(200f, 0f, 0f)), plot));
			Assert.AreEqual(HousingResult.NotPermitted, housing.BeginBuilding(world.Player(7, At), plot));
			Assert.IsFalse(plot.IsBeingBuilt);
			Assert.AreEqual(HousingResult.Success, housing.BeginBuilding(world.Player(Owner, At), plot));
			Assert.AreEqual(Owner, plot.BuilderCharacterID);
		}

		[Test]
		public void AGuestWaitsForTheOwner_AndTheOwnerDoesNotWaitForAGuest()
		{
			PlotFoundation plot = world.Plot(At, PlotID, PlotState.Occupied, Grant(PlotPermission.Enter | PlotPermission.PlaceItems));
			IPlayerCharacter owner = world.Player(Owner, At), guest = world.Player(Guest, At);

			Assert.AreEqual(HousingResult.Success, housing.BeginBuilding(guest, plot));
			Assert.IsTrue(plot.AllowsEntry(Owner, 0), "nobody shuts an owner out of their house");
			Assert.AreEqual(HousingResult.Success, housing.BeginBuilding(owner, plot));
			Assert.AreEqual(Owner, plot.BuilderCharacterID);
			Assert.AreEqual(HousingResult.SomeoneBuilding, housing.BeginBuilding(guest, plot));
			Assert.IsFalse(housing.TryEndBuilding(guest, plot), "and cannot close the owner's session");
			Assert.IsTrue(housing.TryEndBuilding(owner, plot));
			Assert.IsFalse(plot.IsBeingBuilt);
		}

		[Test]
		public void SomebodyWhoLeaves_LeavesNoSessionBehind()
		{
			PlotFoundation plot = world.Plot(At, PlotID);
			housing.BeginBuilding(world.Player(Owner, At), plot);
			housing.EndBuildingFor(Owner);
			Assert.IsFalse(plot.IsBeingBuilt);
		}

		// ── Placing ──

		private PlotPlacementResult Place(IPlayerCharacter player, PlotFoundation plot, Vector3 local, float yaw = 0f, List<Bounds> standing = null, PlotStructureTemplate template = null)
		{
			return housing.EvaluatePlacement(player, plot, template != null ? template : house, ref local, ref yaw, standing, out _);
		}

		[Test]
		public void PlacingNeedsASession_ThePermission_AndTheGround()
		{
			PlotFoundation plot = world.Plot(At, PlotID, PlotState.Occupied, Grant(PlotPermission.Enter | PlotPermission.PlaceItems));
			world.Ground(At, new Vector3(80f, 1f, 80f));
			IPlayerCharacter owner = world.Player(Owner, At), guest = world.Player(Guest, At);

			Assert.AreEqual(PlotPlacementResult.NotBuilding, Place(owner, plot, Vector3.zero), "no session");
			housing.BeginBuilding(guest, plot);
			Assert.AreEqual(PlotPlacementResult.Allowed, Place(guest, plot, Vector3.zero), "a guest who may place things");
			Assert.AreEqual(PlotPlacementResult.NotBuilding, Place(owner, plot, Vector3.zero), "the session is the guest's");
			plot.ApplyAccessGrant(Guest, PlotPermission.Enter);
			Assert.AreEqual(PlotPlacementResult.NotTheOwner, Place(guest, plot, Vector3.zero), "a permission taken away counts at once");
		}

		[Test]
		public void AForgedRequest_IsHeldToTheSameRules()
		{
			PlotFoundation plot = world.Plot(At, PlotID);
			world.Ground(At, new Vector3(80f, 1f, 80f));
			IPlayerCharacter owner = world.Player(Owner, At);
			housing.BeginBuilding(owner, plot);

			Assert.AreEqual(PlotPlacementResult.InvalidPosition, Place(owner, plot, new Vector3(float.NaN, 0f, 0f)));
			Assert.AreEqual(PlotPlacementResult.InvalidTurn, Place(owner, plot, Vector3.zero, 33f));
			Assert.AreEqual(PlotPlacementResult.OutOfBounds, Place(owner, plot, new Vector3(12f, 0f, 0f)));
			Assert.AreEqual(PlotPlacementResult.Occupied, Place(owner, plot, Vector3.zero, 0f, new List<Bounds> { house.GetBounds(At, 0f) }));

			PlotStructureTemplate bare = world.Structure("Test Built Nothing");
			bare.Prefab = null;
			Assert.AreEqual(PlotPlacementResult.UnknownStructure, Place(owner, plot, Vector3.zero, template: bare), "a row with nothing to show for it");

			var full = new List<Bounds>();
			for (int i = 0; i < PlotBuildRules.MaxStructuresPerPlot; i++)
			{
				full.Add(new Bounds(At + new Vector3(500f, 0f, 0f), Vector3.one));
			}
			Assert.AreEqual(PlotPlacementResult.PlotFull, Place(owner, plot, Vector3.zero, 0f, full));

			owner.Transform.position = At + new Vector3(100f, 0f, 0f);
			Assert.AreEqual(PlotPlacementResult.TooFar, Place(owner, plot, Vector3.zero), "walked away with the session open");
		}

		// ── Paying ──

		[Test]
		public void ThePriceIsTheServers_AndTheOneThePlayerSaw()
		{
			Assert.AreEqual(HousingResult.Success, StructurePayment.Quote(house, false, 100, 0, out long price));
			Assert.AreEqual(100, price);
			Assert.AreEqual(HousingResult.PriceChanged, StructurePayment.Quote(house, false, 1, 0, out price));
			Assert.AreEqual(0, price);
			Assert.AreEqual(HousingResult.BadRequest, StructurePayment.Quote(null, false, 0, 0, out _));

			PlotStructureTemplate odd = world.Structure("Test Built Gift", price: -500);
			Assert.AreEqual(HousingResult.Success, StructurePayment.Quote(odd, false, 0, 0, out price));
			Assert.AreEqual(0, price, "a price below nothing pays nobody");
		}

		[Test]
		public void AKitStandsInForThePrice_WhenThereIsOne()
		{
			Assert.AreEqual(HousingResult.NoKit, StructurePayment.Quote(house, true, 100, 3, out _), "this structure has no kit");
			StructureKitTemplate kit = ScriptableObject.CreateInstance<StructureKitTemplate>();
			try
			{
				house.Kit = kit;
				Assert.AreEqual(HousingResult.NoKit, StructurePayment.Quote(house, true, 100, 0, out _), "none in the bags");
				Assert.AreEqual(HousingResult.Success, StructurePayment.Quote(house, true, 100, 1, out long price));
				Assert.AreEqual(0, price);
			}
			finally
			{
				house.Kit = null;
				Object.DestroyImmediate(kit);
			}
		}

		/// <summary>Kept or given back, never both and never twice: whoever settles it first decides.</summary>
		[Test]
		public void APaymentIsSettledOnce()
		{
			var payment = new StructurePayment(Owner, 100, null);
			int settled = 0;
			System.Threading.Tasks.Parallel.For(0, 64, _ =>
			{
				if (payment.TrySettle())
				{
					System.Threading.Interlocked.Increment(ref settled);
				}
			});
			Assert.AreEqual(1, settled);
			Assert.IsFalse(payment.TrySettle());
		}

		// ── Taking down ──

		[Test]
		public void TakingDownNeedsTheSession_ThePermission_AndTheBuilding()
		{
			PlotFoundation plot = world.Register(world.Plot(At, PlotID, PlotState.Occupied, Grant(PlotPermission.Enter | PlotPermission.PlaceItems)));
			IPlayerCharacter owner = world.Player(Owner, At), guest = world.Player(Guest, At);
			Hold(Row(1, Vector3.zero));

			Assert.AreEqual(HousingResult.NotPermitted, housing.EvaluateRemoval(guest, plot, 1, out _), "placing is not removing");
			Assert.AreEqual(HousingResult.NotBuilding, housing.EvaluateRemoval(owner, plot, 1, out _));
			housing.BeginBuilding(owner, plot);
			Assert.AreEqual(HousingResult.NoSuchStructure, housing.EvaluateRemoval(owner, plot, 2, out _));
			Assert.AreEqual(HousingResult.Success, housing.EvaluateRemoval(owner, plot, 1, out int templateID));
			Assert.AreEqual(house.ID, templateID);
			owner.Transform.position = At + new Vector3(0f, 0f, 90f);
			Assert.AreEqual(HousingResult.TooFar, housing.EvaluateRemoval(owner, plot, 1, out _));
		}

		// ── Every copy ──

		[Test]
		public void EveryCopyOfAPlot_ShowsTheSameBuildings()
		{
			PlotFoundation here = world.Register(world.Plot(At, PlotID)), there = world.Register(world.Plot(At + new Vector3(300f, 0f, 0f), PlotID));
			PlotFoundation neighbour = world.Register(world.Plot(At + new Vector3(0f, 0f, 300f), 18));
			Hold(Row(1, Vector3.zero), Row(2, new Vector3(0f, 0f, 6f)));
			foreach (PlotFoundation copy in new[] { here, there })
			{
				Assert.AreEqual(2, copy.Structures.Count);
				Assert.IsNotNull(copy.StandingObject(1));
			}
			Assert.AreEqual(0, neighbour.Structures.Count);

			Call("DropStructure", PlotID, 1L);
			foreach (PlotFoundation copy in new[] { here, there })
			{
				Assert.AreEqual(1, copy.Structures.Count);
				Assert.IsNull(copy.StandingObject(1));
				Assert.IsNotNull(copy.StandingObject(2));
			}
		}

		[Test]
		public void APlotThatChangesHands_IsBareAndNobodysBuildingSite()
		{
			PlotFoundation plot = world.Register(world.Plot(At, PlotID));
			housing.BeginBuilding(world.Player(Owner, At), plot);
			Hold(Row(1, Vector3.zero));
			Call("ForgetPlotContents", PlotID);
			Assert.AreEqual(0, plot.Structures.Count);
			Assert.IsNull(plot.StandingObject(1));
			Assert.IsFalse(plot.IsBeingBuilt);
		}

		/// <summary>A read that left before a house was built must not take it down again when it lands.</summary>
		[Test]
		public void AReadOlderThanTheLastChange_IsKnownForOne()
		{
			var clock = new PlotChangeClock();
			long before = clock.Now;
			Assert.IsFalse(clock.HasChangedSince(PlotID, before));
			clock.Mark(PlotID);
			Assert.IsTrue(clock.HasChangedSince(PlotID, before));
			Assert.IsFalse(clock.HasChangedSince(18, before), "another plot is not held back by it");
			Assert.IsFalse(clock.HasChangedSince(PlotID, clock.Now), "nor is a read taken since");
			long later = clock.Now;
			clock.Clear();
			clock.Mark(PlotID);
			Assert.IsTrue(clock.HasChangedSince(PlotID, later), "the moments go on over a restart");
		}
	}
}
