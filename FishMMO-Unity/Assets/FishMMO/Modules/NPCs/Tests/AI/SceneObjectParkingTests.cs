using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.SceneParking;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// Scene object parking: which scene-placed objects park, the wake and park rules counted in observer grid cells, the
	/// parked row, the fixed slot pool, and a pass that allocates nothing.
	/// </summary>
	public class SceneObjectParkingTests
	{
		#region Rig (pure Core data)

		private sealed class Rig
		{
			public readonly FishMMO.Core.World World;
			public readonly SceneObjectParkingState State;
			public readonly Table Parked, Live;

			public Rig(int slots = 64, int viewers = 16, SceneObjectParkingSettings settings = null)
			{
				World = new FishMMO.Core.World();
				TableSignature[] signatures = SceneObjectParkingHost.TableSignatures();
				World.CreateTables(TableStorage.BytesFor(signatures[0], slots) + TableStorage.BytesFor(signatures[1], slots), 2 * slots);
				World.Tables.TryCreateTable(signatures[0], 0, slots, out Parked);
				World.Tables.TryCreateTable(signatures[1], 0, slots, out Live);
				State = new SceneObjectParkingState(settings ?? new SceneObjectParkingSettings(), Live, slots, viewers) { ViewersKnown = true };
			}

			public int CellSize => State.Settings.GridCellSize;

			/// <summary>An object standing at (<paramref name="x"/>, <paramref name="z"/>), parked or live.</summary>
			public Entity Object(int slot, bool parked, float x, float z, int partition = 0)
			{
				Entity entity = World.Create();
				World.Tables.Insert(entity, parked ? Parked : Live);
				int cx = SceneObjectParkingRules.GridCell(x, CellSize), cz = SceneObjectParkingRules.GridCell(z, CellSize);
				World.Tables.Get<SceneObjectSlot>(entity) = new SceneObjectSlot { Id = slot, Partition = partition };
				World.Tables.Get<SceneObjectCell>(entity) = new SceneObjectCell { X = cx, Z = cz };
				State.SlotEntities[slot] = entity;
				(parked ? State.Parked : State.Live).Set(slot, cx, cz, partition);
				return entity;
			}

			public void Viewer(float x, float z, int partition = 0) => State.Feed.Add(x, 0f, z, partition);

			public void Pass(float seconds = 0.5f)
			{
				State.PassSeconds = seconds;
				SceneObjectProximitySystem.RunPass(State);
			}

			public List<Entity> Woken()
			{
				var woken = new List<Entity>();
				for (int i = 0; i < State.WakeCount; i++)
				{
					woken.Add(State.WakeQueue[i].Entity);
				}
				return woken;
			}

			public List<Entity> Parking()
			{
				var parking = new List<Entity>();
				for (int i = 0; i < State.ParkCount; i++)
				{
					parking.Add(State.ParkQueue[i]);
				}
				return parking;
			}

			public int PassesForDelay => Mathf.CeilToInt(State.Settings.ParkDelaySeconds / 0.5f);
		}

		#endregion

		#region Which objects park

		private static SceneObjectTraits Placed(int behaviours, int parkable) => new SceneObjectTraits
		{
			IsSceneObject = true,
			IsSpawned = true,
			Behaviours = behaviours,
			Parkable = parkable,
		};

		[Test]
		public void ADoor_EveryBehaviourWilling_Parks()
		{
			// Switch, SceneObjectNamer and SwitchTargetMover, all three opted in.
			Assert.AreEqual(SceneObjectVerdict.Parkable, SceneObjectParkingRules.Classify(Placed(3, 3), SceneObjectParkingHost.MaxBehavioursPerObject));
		}

		[Test]
		public void AnythingOnTheObjectNotWilling_KeepsItInTheWorld()
		{
			int max = SceneObjectParkingHost.MaxBehavioursPerObject;
			// A region: NetworkTrigger, Region and PointOfInterestDiscovery, none willing.
			Assert.AreEqual(SceneObjectVerdict.NotOptedIn, SceneObjectParkingRules.Classify(Placed(3, 0), max));
			// A housing plot: PlotFoundation (sync vars, a registry of plots) and its visual are not; its namer is.
			Assert.AreEqual(SceneObjectVerdict.NotOptedIn, SceneObjectParkingRules.Classify(Placed(3, 1), max));
			// A bare network object with nothing on it to vouch for it.
			Assert.AreEqual(SceneObjectVerdict.NotOptedIn, SceneObjectParkingRules.Classify(Placed(0, 0), max));
		}

		[Test]
		public void ObjectsTheGridDoesNotGovern_OrThatParkingDoesNotOwn_StayInTheWorld()
		{
			int max = SceneObjectParkingHost.MaxBehavioursPerObject;
			SceneObjectTraits traits = Placed(3, 3);
			traits.IsSceneObject = false;
			Assert.AreEqual(SceneObjectVerdict.NotSceneObject, SceneObjectParkingRules.Classify(traits, max), "spawned from a prefab: a spawner's");

			traits = Placed(3, 3);
			traits.IsSpawned = false;
			Assert.AreEqual(SceneObjectVerdict.NotSpawned, SceneObjectParkingRules.Classify(traits, max), "left inactive in the scene");

			traits = Placed(3, 3);
			traits.IsGlobal = true;
			Assert.AreEqual(SceneObjectVerdict.Global, SceneObjectParkingRules.Classify(traits, max));

			traits = Placed(3, 3);
			traits.IsNested = true;
			Assert.AreEqual(SceneObjectVerdict.Nested, SceneObjectParkingRules.Classify(traits, max));

			traits = Placed(3, 3);
			traits.HoldsNetworkObjects = true;
			Assert.AreEqual(SceneObjectVerdict.HoldsNetworkObjects, SceneObjectParkingRules.Classify(traits, max));

			traits = Placed(3, 3);
			traits.IgnoresManagerConditions = true;
			Assert.AreEqual(SceneObjectVerdict.OwnObserverRules, SceneObjectParkingRules.Classify(traits, max), "seen past the grid (a Titan's 1000 m)");
		}

		[Test]
		public void MoreWillingBehavioursThanASlotKeeps_IsRefused()
		{
			int max = SceneObjectParkingHost.MaxBehavioursPerObject;
			Assert.AreEqual(SceneObjectVerdict.Parkable, SceneObjectParkingRules.Classify(Placed(max, max), max));
			Assert.AreEqual(SceneObjectVerdict.TooManyBehaviours, SceneObjectParkingRules.Classify(Placed(max + 1, max + 1), max));
		}

		#endregion

		#region Cells

		[Test]
		public void GridCells_AreWorkedOutAsFishNetsHashGridDoes()
		{
			// (int)x / halfAccuracy: truncated toward zero, so the cell either side of zero is twice as wide.
			Assert.AreEqual(0, SceneObjectParkingRules.GridCell(124.9f, 125));
			Assert.AreEqual(0, SceneObjectParkingRules.GridCell(-124.9f, 125));
			Assert.AreEqual(1, SceneObjectParkingRules.GridCell(125f, 125));
			Assert.AreEqual(-1, SceneObjectParkingRules.GridCell(-125f, 125));
			Assert.AreEqual(1, SceneObjectParkingRules.GridCell(249.9f, 125));
			Assert.AreEqual(2, SceneObjectParkingRules.GridCell(250f, 125));
			Assert.AreEqual(125, SceneObjectParkingRules.CellSizeForAccuracy(250), "Mathf.CeilToInt(250 / 2f)");
			Assert.AreEqual(126, SceneObjectParkingRules.CellSizeForAccuracy(251));
			Assert.AreEqual(2, SceneObjectParkingRules.CellDistance(0, 0, -2, 1), "the larger axis, as the 3 x 3 block counts");
		}

		/// <summary>
		/// The reach is counted in the scene server's own observer grid cells. Scene-placed objects have no distance
		/// condition; the hash grid alone decides who sees them, so a cell size that no longer matches the grid would wake
		/// objects too late (or keep them for nothing).
		/// </summary>
		[Test]
		public void TheDefaultCellSize_IsTheSceneServersHashGridCell_OnTheGround()
		{
			string scene = ProjectFiles.ReadAllText(Path.Combine(Application.dataPath, "Scenes/Server/SceneServer.unity"));
			Match accuracy = Regex.Match(scene, @"_accuracy: (\d+)");
			LogAssert.IsTrue(accuracy.Success, "The SceneServer must configure a HashGrid accuracy.");
			Match axes = Regex.Match(scene, @"_gridAxes: (\d+)");
			LogAssert.IsTrue(axes.Success && axes.Groups[1].Value == "2", "the grid must be on the ground (GridAxes.XZ = 2), as the rules read x and z");
			Assert.AreEqual(SceneObjectParkingRules.CellSizeForAccuracy(int.Parse(accuracy.Groups[1].Value)), new SceneObjectParkingSettings().GridCellSize,
				"SceneObjectParkingSettings.GridCellSize must follow the HashGrid accuracy");

			int defaults = scene.IndexOf("_defaultConditions:", System.StringComparison.Ordinal);
			LogAssert.IsTrue(defaults >= 0, "The ObserverManager must declare default conditions.");
			string block = scene.Substring(defaults, scene.IndexOf("--- !u!", defaults, System.StringComparison.Ordinal) - defaults);
			LogAssert.IsTrue(block.Contains("cc503f7541ebd424c94541e6a767efee"), "the grid is a default condition: it is what scene-placed objects are seen through");
		}

		[Test]
		public void SettingsKeepALeadCell_AndAParkReachNoShorterThanTheWakeReach()
		{
			var settings = new SceneObjectParkingSettings { WakeCells = 1, ParkCells = 0, GridCellSize = 0 };
			SceneObjectParkingRules.Sanitize(settings);
			Assert.AreEqual(2, settings.WakeCells, "the grid admits at 1 cell; waking there would be too late");
			Assert.AreEqual(2, settings.ParkCells);
			Assert.AreEqual(1, settings.GridCellSize);
		}

		#endregion

		#region Wake and park

		[Test]
		public void ParkedObjectsWakeWithinTwoCells_NearestFirst_OncePerPass()
		{
			var rig = new Rig();
			// The player stands in cell (2, 2), at (300, 300).
			Entity same = rig.Object(0, parked: true, 260f, 260f);  // cell (2, 2): 0
			Entity next = rig.Object(1, parked: true, 400f, 300f);  // cell (3, 2): 1
			Entity lead = rig.Object(2, parked: true, 550f, 300f);  // cell (4, 2): 2, the lead cell
			rig.Object(3, parked: true, 700f, 300f);                // cell (5, 2): 3, too far
			rig.Viewer(300f, 300f);
			rig.Viewer(310f, 300f);                                 // a second player on the same cell

			rig.Pass();

			Assert.That(rig.Woken(), Is.EqualTo(new[] { same, next, lead }), "nearest cell first, each object once");
			Assert.AreEqual(2, rig.State.WakeQueue[2].CellDistance);
		}

		[Test]
		public void TheCellEitherSideOfZeroIsTwiceAsWide_AndTheReachFollowsIt()
		{
			var rig = new Rig();
			// 470 m apart across zero, yet cells 0 and 2: the grid would show it at one cell's lead less, so it wakes.
			Entity acrossZero = rig.Object(0, parked: true, -100f, 0f);
			rig.Viewer(370f, 0f);
			rig.Pass();
			Assert.That(rig.Woken(), Is.EqualTo(new[] { acrossZero }));
		}

		[Test]
		public void APlayerInAnotherSceneInstanceWakesNothingHere()
		{
			var rig = new Rig();
			rig.Object(0, parked: true, 5f, 5f, partition: 1);
			rig.Viewer(0f, 0f, partition: 2);
			rig.Pass();
			Assert.AreEqual(0, rig.State.WakeCount);
		}

		[Test]
		public void LiveObjectsParkOnlyAfterTheDelay_WithNobodyWithinTwoCells()
		{
			var rig = new Rig();
			Entity lonely = rig.Object(0, parked: false, 1000f, 0f);   // cell (8, 0): 8 cells away
			Entity edge = rig.Object(1, parked: false, 300f, 0f);      // cell (2, 0): 2 cells, stays
			Entity justPast = rig.Object(2, parked: false, 400f, 0f);  // cell (3, 0): 3 cells, parks
			rig.Viewer(10f, 0f);

			for (int i = 0; i < rig.PassesForDelay - 1; i++)
			{
				rig.Pass();
				Assert.AreEqual(0, rig.State.ParkCount, $"not before the delay (pass {i})");
			}
			rig.Pass();
			Assert.That(rig.Parking(), Is.EquivalentTo(new[] { lonely, justPast }));
			Assert.That(rig.Parking(), Has.No.Member(edge));
		}

		[Test]
		public void APlayerComingNearRestartsTheParkDelay()
		{
			var rig = new Rig();
			Entity door = rig.Object(0, parked: false, 1000f, 0f);
			rig.Viewer(0f, 0f);
			for (int i = 0; i < 40; i++)
			{
				rig.Pass();
			}
			rig.State.Feed.Clear();
			rig.Viewer(900f, 0f);
			rig.Pass();
			Assert.AreEqual(0f, rig.World.Tables.Get<LiveSceneObject>(door).FarSeconds);
			Assert.AreEqual(0, rig.State.ParkCount);
		}

		[Test]
		public void NothingParksWhenPlayerPositionsAreNotKnown()
		{
			var rig = new Rig();
			rig.Object(0, parked: false, 1000f, 0f);
			rig.State.ViewersKnown = false;
			for (int i = 0; i < 2 * rig.PassesForDelay; i++)
			{
				rig.Pass();
			}
			Assert.AreEqual(0, rig.State.ParkCount, "an unmeasured \"no player near\" is never an answer");
		}

		[Test]
		public void AnEmptySceneParksEverything_AfterTheDelay()
		{
			var rig = new Rig();
			for (int slot = 0; slot < 10; slot++)
			{
				rig.Object(slot, parked: false, slot * 50f, 0f);
			}
			for (int i = 0; i < rig.PassesForDelay; i++)
			{
				rig.Pass();
			}
			Assert.AreEqual(10, rig.State.ParkCount);
		}

		#endregion

		#region The parked row

		[Test]
		public void TheParkedRow_KeepsTheStateAndTheCell_ThroughParkingAndWaking()
		{
			var rig = new Rig();
			Entity door = rig.Object(5, parked: false, 1234f, -567f, partition: 3);
			SceneObjectCell cell = rig.World.Tables.Get<SceneObjectCell>(door);
			var state = new ParkedSceneState { Flag = true, Tick = 123456u, Value = 0.25f, SecondTick = 123499u };

			// Parking: to the parked table, with what the carrier captured.
			Assert.IsTrue(rig.World.Tables.Move(door, rig.Parked));
			rig.World.Tables.Get<ParkedSceneObject>(door) = new ParkedSceneObject { State = state, Carrier = 0 };

			ParkedSceneObject parked = rig.World.Tables.Get<ParkedSceneObject>(door);
			Assert.AreEqual(state, parked.State, "the state the object comes back with");
			Assert.AreEqual(0, parked.Carrier);
			Assert.AreEqual(5, rig.World.Tables.Get<SceneObjectSlot>(door).Id, "slot and scene kept across the move");
			Assert.AreEqual(3, rig.World.Tables.Get<SceneObjectSlot>(door).Partition);
			Assert.AreEqual(cell, rig.World.Tables.Get<SceneObjectCell>(door));

			// Waking: back to live, the park delay starting over.
			Assert.IsTrue(rig.World.Tables.Move(door, rig.Live));
			Assert.AreEqual(0f, rig.World.Tables.Get<LiveSceneObject>(door).FarSeconds);
			Assert.AreEqual(cell, rig.World.Tables.Get<SceneObjectCell>(door));
		}

		#endregion

		#region Fixed memory

		[Test]
		public void SlotsPastTheCapacity_AreRefusedAndCounted_NeverGrown()
		{
			var slots = new SceneObjectSlots(2);
			int a = slots.Take(), b = slots.Take();
			Assert.AreEqual(0, a);
			Assert.AreEqual(1, b);
			Assert.AreEqual(-1, slots.Take(), "the third is refused");
			Assert.AreEqual(1, slots.Refused);
			Assert.AreEqual(2, slots.InUse);

			Assert.IsTrue(slots.Return(a));
			Assert.IsFalse(slots.Return(a), "a slot given back twice is ignored");
			Assert.AreEqual(a, slots.Take(), "a freed slot is handed out again");
			slots.CountRefusal();
			Assert.AreEqual(2, slots.Refused, "a full table counts in the same number");
		}

		[Test]
		public void TheCellIndex_RefusesIdsPastItsCapacity_AndMovesAndRemovesInPlace()
		{
			var index = new SceneObjectCellIndex(4);
			Assert.IsFalse(index.Set(4, 0, 0, 0), "past the capacity");
			Assert.IsTrue(index.Set(0, 3, -2, 1));
			Assert.IsTrue(index.Set(1, 3, -2, 1));
			Assert.IsTrue(index.Set(2, 3, -2, 0), "another scene instance");
			var inCell = new List<int>();
			for (int id = index.First(3, -2, 1); id != SceneObjectCellIndex.None; id = index.Next(id))
			{
				inCell.Add(id);
			}
			Assert.That(inCell, Is.EquivalentTo(new[] { 0, 1 }));

			Assert.IsTrue(index.Set(0, 4, -2, 1), "moved");
			Assert.AreEqual(1, index.First(3, -2, 1));
			Assert.AreEqual(SceneObjectCellIndex.None, index.Next(1));
			Assert.IsTrue(index.Remove(1));
			Assert.AreEqual(SceneObjectCellIndex.None, index.First(3, -2, 1));
			Assert.AreEqual(2, index.Count);
			Assert.AreNotEqual(SceneObjectCellIndex.Key(-1, 0, 0), SceneObjectCellIndex.Key(0, -1, 0));
			Assert.AreNotEqual(SceneObjectCellIndex.Key(0, 0, 0), SceneObjectCellIndex.Key(0, 0, 1));
		}

		[Test]
		public void TheTablesAreReservedInTheServerArena()
		{
			var world = new FishMMO.Core.World();
			var scheduler = new SystemScheduler(world);
			ModuleInstall install = ModuleCatalog.Resolve(new GameModule[] { new FishMMO.Shared.NpcsModule(), new FishMMO.Server.NpcsServerModule() })
				.Install(world, scheduler, SimulationSide.Server);
			Assert.IsEmpty(install.Problems);
			foreach (TableSignature signature in SceneObjectParkingHost.TableSignatures())
			{
				Assert.IsTrue(world.Tables.TryGetTable(signature, 0, out Table table), $"{signature} reserved");
				Assert.AreEqual(SceneObjectParkingHost.DefaultSlotCapacity, table.Capacity);
			}
			Assert.IsNotNull(scheduler.Get<SceneObjectProximitySystem>());
		}

		[Test]
		public void APass_AllocatesNothing()
		{
			var rig = new Rig(slots: 256, viewers: 32);
			int slot = 0;
			for (int i = 0; i < 64; i++)
			{
				rig.Object(slot++, parked: true, i * 40f, (i % 8) * 60f);
			}
			for (int i = 0; i < 64; i++)
			{
				rig.Object(slot++, parked: false, 3000f + i * 40f, (i % 8) * 60f);
			}
			bool near = false;
			FishMMO.UnitTests.Harness.AllocationAssert.Nothing(() =>
			{
				near = !near;
				rig.State.Feed.Clear();
				rig.State.Feed.Known = true;
				rig.Viewer(100f, 100f);
				rig.Viewer(near ? 3100f : 900f, 100f);
				rig.Pass(seconds: 20f);
				// The engine side's moves between the cell indexes, as a wake and a park make them.
				rig.State.Parked.Remove(0);
				rig.State.Live.Set(0, 0, 0, 0);
				rig.State.Live.Remove(0);
				rig.State.Parked.Set(0, 0, 0, 0);
			}, "a scene object parking pass");
			Assert.Greater(rig.State.Passes, 0);
		}

		#endregion
	}
}
