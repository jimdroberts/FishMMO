using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Client;
using FishMMO.Collision;
using FishMMO.Server.Implementation.World.SceneServer.Dungeons;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using Nucleus.Integrations.Unity.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Switch = FishMMO.Shared.Switch;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The dungeons that are made as they are entered: that a seed is one dungeon wherever and however often it is made, that
	/// every one of them can be finished, and that what the server puts into it stands where the plan says.
	/// </summary>
	[TestFixture]
	public class DungeonRandomTests
	{
		/// <summary>The longest a default dungeon may take to plan and lay, milliseconds.</summary>
		private const double Budget = 300.0;
		private readonly List<Object> made = new List<Object>();
		private bool fromKits;

		[SetUp]
		public void SetUp()
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			MotorCollisionWorlds.DisposeAll();
		}

		[TearDown]
		public void TearDown()
		{
			foreach (RandomDungeonHost host in Object.FindObjectsByType<RandomDungeonHost>(FindObjectsInactive.Include))
			{
				host.Clear();
			}
			MotorCollisionWorlds.DisposeAll();
			foreach (Object thing in made)
			{
				if (thing != null)
				{
					Object.DestroyImmediate(thing);
				}
			}
			made.Clear();
			if (fromKits)
			{
				// The next test's kits are others.
				fromKits = false;
				EditorUtility.UnloadUnusedAssetsImmediate();
			}
		}

		private T Keep<T>(T thing) where T : Object
		{
			made.Add(thing);
			return thing;
		}

		private static RandomDungeonOrder Plain(int i, ulong seed) => new RandomDungeonOrder(Sized(DungeonProofTests.Settings(i, i % 3 != 0), i), new PlainPieces(), seed);

		/// <summary>Every other dungeon is made for larger bodies: up to dragons in the halls, and a boss larger still.</summary>
		private static DungeonSettings Sized(DungeonSettings settings, int i)
		{
			if (i % 2 == 1)
			{
				var random = new DungeonRandom((ulong)i * 131 + 9);
				settings.Fits = random.Range(2.5f, DungeonScale.TallestFit);
				settings.FitsWide = random.Range(0, 3) == 0 ? random.Range(1f, DungeonScale.WidestFit) : 0f;
				settings.BossFits = random.Range(0, 2) == 0 ? random.Range(settings.Fits, DungeonScale.TallestBoss) : 0f;
			}
			return settings;
		}

		private static ulong SeedOf(int i) => (ulong)i * 7919 + 3;

		// ── One seed, one dungeon ────────────────────────────────────

		[Test, Timeout(1200000)]
		public void AThousandSeeds_GiveTheSameDungeonOnEveryThread_AndEachCanBeFinished()
		{
			var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
			var seen = new System.Collections.Concurrent.ConcurrentDictionary<ulong, int>();
			int large = 0, larger = 0;
			Parallel.For(0, 1000, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
			{
				RandomDungeon first = Plain(i, SeedOf(i)).Make(), again = Plain(i, SeedOf(i)).Make();
				string different = RandomDungeonCheck.Different(first, again);
				if (different != null)
				{
					wrong.Add($"{i}: {different} differs");
				}
				if (!seen.TryAdd(first.Hash, i))
				{
					wrong.Add($"{i}: the same number as {seen[first.Hash]}");
				}
				string tooLarge = RandomDungeonSlots.TooLarge(first.Plan);
				foreach (string problem in RandomDungeonCheck.Wrong(first))
				{
					if (problem != tooLarge)
					{
						wrong.Add($"{i}: {problem}");
					}
				}
				Interlocked.Add(ref large, tooLarge != null ? 1 : 0);
				Interlocked.Add(ref larger, first.Scale > 1f ? 1 : 0);
				if (first.Plan.Vistas.Count > 0)
				{
					wrong.Add($"{i}: a view out over nothing");
				}
			});
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
			Assert.Greater(larger, 400, "half of them are built larger");
			Assert.Greater(1000 - large, 500, "and most have room in their place");
		}

		[Test]
		public void ADungeonThatHasRoom_StaysInItsPlace_AndOneThatHasNotIsPassedOver()
		{
			int fits = 0, large = 0;
			for (int i = 0; i < 200; i++)
			{
				RandomDungeonOrder order = Plain(i, SeedOf(i));
				RandomDungeon dungeon = order.Make();
				int slot = i % RandomDungeonSlots.Count;
				Vector3 middle = RandomDungeonSlots.Middle(slot);
				Bounds box = dungeon.Bounds;
				box.center += RandomDungeonSlots.Origin(slot, dungeon.Plan);
				const float half = RandomDungeonSlots.Spacing * 0.5f;
				bool within = box.min.x > middle.x - half && box.max.x < middle.x + half && box.min.z > middle.z - half && box.max.z < middle.z + half
					&& box.max.y < RandomDungeonBuilder.Porch.y - 10f;
				if (RandomDungeonSlots.TooLarge(dungeon.Plan) == null)
				{
					fits++;
					Assert.IsTrue(within, $"{i}: {box} is out of its place round {middle}");
					Assert.IsNull(order.Unfit(dungeon));
				}
				else
				{
					large++;
					var passed = new List<string>();
					Assert.Throws<InvalidOperationException>(() => RandomDungeonSearch.First(new[] { order }, one => one.Make(), passed), "it is never stood up");
					Assert.AreEqual(1, passed.Count);
				}
			}
			Assert.Greater(fits, 100);
			Assert.Greater(large, 0, "one too large was looked at");
		}

		[Test]
		public void ADefaultDungeon_IsMadeWellWithinItsTime()
		{
			Plain(0, 1).Make();
			var took = new List<double>();
			for (int i = 0; i < 60; i++)
			{
				var order = new RandomDungeonOrder(new DungeonSettings(), new PlainPieces(), SeedOf(i));
				var clock = Stopwatch.StartNew();
				order.Make();
				took.Add(clock.Elapsed.TotalMilliseconds);
			}
			took.Sort();
			TestContext.WriteLine($"median {took[30]:0.0} ms, worst {took[59]:0.0} ms");
			Assert.Less(took[30], Budget);
		}

		[Test]
		public void TheSeedRules_SayWhenADungeonChanges()
		{
			var morning = new DateTime(2000, 1, 1, 0, 0, 1, DateTimeKind.Utc);
			ulong Daily(ulong own, DateTime when, ulong fresh) => RandomDungeonSeed.Pick(RandomDungeonSeedRule.Daily, own, when, fresh);
			Assert.AreEqual(Daily(5, morning, 1), Daily(5, morning.AddHours(23.9), 2), "one dungeon all day");
			Assert.AreNotEqual(Daily(5, morning, 1), Daily(5, morning.AddDays(1), 1), "another the next");
			Assert.AreNotEqual(Daily(5, morning, 1), Daily(6, morning, 1), "and another in another design");
			Assert.AreEqual(5UL, RandomDungeonSeed.Pick(RandomDungeonSeedRule.Fixed, 5, morning, 9));
			Assert.AreNotEqual(RandomDungeonSeed.Pick(RandomDungeonSeedRule.EveryRun, 5, morning, 1), RandomDungeonSeed.Pick(RandomDungeonSeedRule.EveryRun, 5, morning, 2));
		}

		// ── When a seed gives nothing that can be finished ───────────

		private static List<RandomDungeonOrder> Chain(ulong seed, int count)
		{
			var orders = new List<RandomDungeonOrder>();
			for (int i = 0; i < count; i++, seed = RandomDungeonSeed.Next(seed))
			{
				orders.Add(new RandomDungeonOrder(new DungeonSettings { LockedDoors = 2 }, new PlainPieces(), seed));
			}
			return orders;
		}

		private static RandomDungeon WithoutSeals(RandomDungeonOrder order)
		{
			RandomDungeon dungeon = order.Make();
			dungeon.Build.Marks.RemoveAll(mark => mark.Kind == DungeonMarkKind.Key);
			return dungeon;
		}

		[Test]
		public void ADungeonThatCannotBeFinished_IsPassedOverForTheNextSeed()
		{
			List<RandomDungeonOrder> orders = Chain(77, 4);
			var passed = new List<string>();
			int tried = 0;
			RandomDungeon found = RandomDungeonSearch.First(orders, order => tried++ < 2 ? WithoutSeals(order) : order.Make(), passed);
			Assert.AreEqual(RandomDungeonSeed.Next(RandomDungeonSeed.Next(77)), found.Seed, "the next is worked out from the seed before it");
			Assert.AreEqual(2, passed.Count);
			StringAssert.Contains("77", passed[0], "the log names the seed");
			// A client is told only the seed that was found.
			RandomDungeon client = new RandomDungeonOrder(new DungeonSettings { LockedDoors = 2 }, new PlainPieces(), found.Seed).Make();
			Assert.IsNull(RandomDungeonCheck.Different(found, client));
		}

		[Test]
		public void ASeedThatThrows_IsPassedOverToo_AndNoneAtAllIsAnError()
		{
			var passed = new List<string>();
			int tried = 0;
			RandomDungeon found = RandomDungeonSearch.First(Chain(5, 4), order => tried++ == 0 ? throw new ArgumentException("broken") : order.Make(), passed);
			Assert.AreEqual(RandomDungeonSeed.Next(5), found.Seed);
			Assert.AreEqual(1, passed.Count);
			passed.Clear();
			Assert.Throws<InvalidOperationException>(() => RandomDungeonSearch.First(Chain(5, 4), WithoutSeals, passed));
			Assert.AreEqual(4, passed.Count);
		}

		// ── A client that differs ────────────────────────────────────

		/// <summary>A browser is sent the plan and lays it a little a frame: it has to be the dungeon everybody else works out.</summary>
		[Test]
		public void APlanThatWasSent_LaysTheSameDungeon([Values(11ul, 12ul)] ulong seed)
		{
			RandomDungeonOrder order = Plain(1, seed);
			RandomDungeon server = order.Make(), laid = null;
			IEnumerator<int> steps = order.Lay((byte[])server.PlanBytes.Clone(), made => laid = made);
			int count = 0;
			for (; steps.MoveNext(); count++)
			{
				Assert.IsNull(laid, "nothing is given before all of it is laid");
			}
			Assert.Greater(count, 10);
			Assert.AreEqual(server.Hash, laid.Hash);
			CollectionAssert.AreEqual(server.PlanBytes, laid.PlanBytes);
			CollectionAssert.AreEqual(server.Build.Pieces, laid.Build.Pieces);
			Assert.AreEqual(server.Build.Marks.Count, laid.Build.Marks.Count);
			Assert.AreEqual(server.Build.Flames.Count, laid.Build.Flames.Count);
			Assert.Throws<FormatException>(() => order.Lay(new byte[] { 200, 1, 2 }, made => { }).MoveNext());
		}

		[Test]
		public void AClientWhoseDungeonDiffers_KnowsIt()
		{
			RandomDungeon server = Plain(1, 11).Make();
			var word = new RandomDungeonBroadcast { Design = 1, Seed = server.Seed, Hash = server.Hash };
			Assert.IsNull(RandomDungeonClient.Differs(word, Plain(1, 11).Make()), "the same design");
			Assert.IsNotNull(RandomDungeonClient.Differs(word, Plain(2, 11).Make()), "other settings, the same seed");
			// A kit with one wall more: the plan is the same and the building is not.
			DungeonBuild build = DungeonPlacer.Place(server.Plan, new PlainPieces());
			build.Pieces.RemoveAt(build.Pieces.Count - 1);
			Assert.IsNotNull(RandomDungeonClient.Differs(word, new RandomDungeon(Plain(1, 11), server.Plan, build)), "a piece short");
			// One door more to walk through.
			DungeonPlan bent = DungeonPlanCodec.Read(server.PlanBytes);
			bent.Holes.Clear();
			bent.Doors.RemoveAt(0);
			Assert.IsNotNull(RandomDungeonClient.Differs(word, new RandomDungeon(Plain(1, 11), bent, server.Build)), "another plan");
		}

		// ── Places ───────────────────────────────────────────────────

		[Test]
		public void EveryDungeonHasAPlaceOfItsOwn_AndGivesItBack()
		{
			var slots = new RandomDungeonSlots();
			var middles = new List<Vector3>();
			for (int i = 0; i < RandomDungeonSlots.Count; i++)
			{
				Assert.IsTrue(slots.TryTake(out int slot));
				Vector3 middle = RandomDungeonSlots.Middle(slot);
				foreach (Vector3 other in middles)
				{
					Assert.GreaterOrEqual(Mathf.Max(Mathf.Abs(middle.x - other.x), Mathf.Abs(middle.z - other.z)), RandomDungeonSlots.Spacing - 0.01f);
				}
				// Over height 0 the climate would take the dungeon for a mountain.
				Assert.Less(middle.y + RandomDungeonSlots.Highest, 0f);
				middles.Add(middle);
			}
			Assert.IsFalse(slots.TryTake(out _), "no more than there is room for");
			slots.Give(17);
			Assert.IsTrue(slots.TryTake(out int again));
			Assert.AreEqual(17, again);
			slots.Give(-1);
			Assert.AreEqual(0, slots.Free, "a run that never had a place gives none back");
		}

		[Test]
		public void DoorsSealsAndLevers_WearTheKitOfTheirOwnRoom()
		{
			for (int i = 0; i < 60; i++)
			{
				RandomDungeon dungeon = Plain(i, SeedOf(i)).Make();
				foreach (DungeonLeaf leaf in dungeon.Build.Leaves)
				{
					Assert.AreEqual(leaf.Kit, RandomDungeonClient.KitAt(dungeon, DungeonRole.LeafLocked, leaf.Hinge));
				}
				foreach (DungeonMark mark in dungeon.Build.Marks)
				{
					if (mark.Kind == DungeonMarkKind.Key)
					{
						Assert.AreEqual(dungeon.Plan.Spaces[mark.Space].Kit, RandomDungeonClient.KitAt(dungeon, DungeonRole.Seal, mark.Position + Vector3.up * RandomDungeonFurniture.SealHeight));
					}
				}
			}
		}

		[Test]
		public void OnlySpacesWithARoof_AreDarkAtNoon()
		{
			int open = 0;
			for (int i = 0; i < 60; i++)
			{
				DungeonPlan plan = Plain(i, SeedOf(i)).Make().Plan;
				float scale = DungeonScale.Of(plan.Settings);
				List<SceneRoom> rooms = RandomDungeonRooms.Of(plan, Vector3.zero);
				foreach (DungeonSpace space in plan.Spaces)
				{
					Cell cell = space.Floors[space.Floors.Count / 2];
					Vector3 at = (DungeonPlan.World(cell) + Vector3.up * 1.5f) * scale;
					bool centred = rooms.Exists(room => Mathf.Abs(at.x - room.Centre.x) < room.HalfSize.x && Mathf.Abs(at.y - room.Centre.y) < room.HalfSize.y && Mathf.Abs(at.z - room.Centre.z) < room.HalfSize.z);
					if (plan.FormAt(cell) != SpaceForm.Open)
					{
						Assert.IsTrue(centred, $"{i}: the {space.Role} space {space.Id} lets the day in");
					}
					else if (space.IsRoom)
					{
						open++;
						Assert.IsFalse(centred, $"{i}: the open space {space.Id} is dark");
					}
				}
			}
			Assert.Greater(open, 5, "open ground was looked at");
		}

		// ── Who lives there ──────────────────────────────────────────

		private RandomDungeonCreature Creature(string name, float weight = 1f, float height = 0f, float width = 0f)
		{
			GameObject prefab = Keep(new GameObject(name));
			prefab.AddComponent<NetworkSystemObject>();
			return new RandomDungeonCreature { Prefab = prefab, Weight = weight, Height = height, Width = width };
		}

		[Test]
		public void ThePathsAreMadeForTheSameBody_AsAnAuthoredDungeons()
		{
			for (int i = 0; i < 400; i++)
			{
				DungeonSettings settings = Sized(new DungeonSettings(), i);
				Assert.AreEqual(DungeonSceneBaker.Walker(settings), RandomDungeonNavigation.Walker(settings), $"{i}: made for {settings.Fits} by {settings.FitsWide}");
			}
		}

		[Test]
		public void NobodyIsTurnedAwayAtRunTime_AndWhoeverIsTooLargeForTheDoorsStaysInTheRoom()
		{
			int kept = 0, used = 0;
			for (int i = 0; i < 200; i++)
			{
				var random = new DungeonRandom((ulong)i + 500);
				RandomDungeonDesign design = Keep(ScriptableObject.CreateInstance<RandomDungeonDesign>());
				RandomDungeonDwellers who = design.Variants[0].Dwellers;
				DungeonSettings settings = Sized(DungeonProofTests.Settings(i, true), i);
				float scale = DungeonScale.Of(settings);
				who.Creatures.Add(Creature("small", 1f, 1.8f, 0.8f));
				who.Creatures.Add(Creature("large", 1f, random.Range(2f, 4.5f) * scale));
				who.Champions.Add(Creature("champion", 1f, random.Range(2f, 3.5f) * scale));
				who.Bosses.Add(Creature("boss", 1f, settings.BossFits > 0f ? settings.BossFits : 2.4f * scale));
				who.Creatures.ForEach(Widen);
				who.Champions.ForEach(Widen);
				who.Bosses.ForEach(Widen);
				var order = new RandomDungeonOrder(settings, new PlainPieces(), SeedOf(i), 0, who);
				RandomDungeon dungeon = order.Make();
				if (order.Unfit(dungeon) != null)
				{
					continue;
				}
				used++;
				Vector3 origin = RandomDungeonSlots.Origin(i % RandomDungeonSlots.Count, dungeon.Plan);
				SceneSpawnTable table = Keep(RandomDungeonPopulation.Table(design, dungeon, origin, "A Test", out List<string> without));
				Assert.IsEmpty(without, $"{i}: {string.Join(" ", without)}");
				foreach (SpawnerDefinition spawner in table.Spawners)
				{
					Vector3 grid = (spawner.Position - origin) / scale;
					var cell = new Cell(Mathf.FloorToInt(grid.x / DungeonPlan.CellSize), Mathf.FloorToInt((grid.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(grid.z / DungeonPlan.CellSize));
					DungeonSpace space = dungeon.Plan.SpaceAt(cell);
					foreach (SpawnableSettings settingsOf in spawner.Spawnables)
					{
						if (!(settingsOf is NPCSpawnableSettings npc))
						{
							continue;
						}
						RandomDungeonCreature one = new List<RandomDungeonCreature>(who.Creatures) { who.Champions[0], who.Bosses[0] }.Find(c => c.Prefab == npc.NetworkObject.gameObject);
						DungeonStay stay = DungeonBodies.Check(dungeon.Plan, space, one.Height, one.Width, scale);
						Assert.AreNotEqual(DungeonStay.TooBig, stay, $"{i}: {spawner.Name}");
						Assert.AreEqual(stay == DungeonStay.KeptIn, npc.StaysIn.size != Vector3.zero, $"{i}: {spawner.Name} {stay}");
						if (stay == DungeonStay.KeptIn)
						{
							kept++;
							Assert.IsTrue(npc.StaysIn.Contains(spawner.Position), $"{i}: {spawner.Name} stands at {spawner.Position}, out of {npc.StaysIn}");
						}
					}
				}
			}
			Assert.Greater(used, 80);
			Assert.Greater(kept, 20, "somebody was too large for the doors");
		}

		private static void Widen(RandomDungeonCreature one) => one.Width = DungeonScale.WidthOf(one.Height, one.Width);

		[Test]
		public void ADesignForSomebodyWithNoRoom_IsNotBuilt()
		{
			RandomDungeonDesign design = FromKits(1);
			design.Variants.ForEach(variant => variant.Dwellers.Creatures.Add(Creature("a person", 1f, 1.8f, 0.8f)));
			foreach (RandomDungeonVariant variant in design.Variants)
			{
				DungeonMix mix = variant.Settings.Mix;
				variant.Settings = new DungeonSettings { MainRooms = 6, SideRooms = 2, Fits = 5f, Mix = mix };
			}
			Assert.IsNull(RandomDungeonCheck.Refusal(design));
			design.Variants[1].Dwellers.Creatures.Add(Creature("A Colossus", 1f, 60f, 30f));
			StringAssert.Contains("A Colossus", RandomDungeonCheck.Refusal(design), "named, though others fit");
			design.Variants[1].Dwellers.Creatures.RemoveAt(1);
			design.Variants[1].Settings.Fits = DungeonScale.TallestFit;
			design.Variants[1].Settings.MainRooms = 24;
			design.Variants[1].Settings.SideRooms = 24;
			design.Variants[1].Settings.Floors = 1;
			StringAssert.Contains("too large", RandomDungeonCheck.Refusal(design), "a palace for dragons has no place");
		}

		[Test, Timeout(1200000)]
		public void ADungeonBehindAnEntrance_AlwaysStartsInTheKitItsEntranceWears()
		{
			var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
			var all = new List<(string Name, DungeonEntrancePick.Choice Choice, DungeonSettings Settings, int Seed)>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				for (int site = 0; site < 4; site++)
				{
					DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(suite.Biome, "A Test Scene", site.ToString());
					RandomDungeonVariant variant = RandomDungeonSuites.For(choice);
					for (int i = 0; i < 10; i++)
					{
						all.Add(($"{suite.Biome} {site}, {choice.Preset.Name}", choice, variant.Settings, i));
					}
				}
			}
			Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 6 }, one =>
			{
				string start = DungeonEntrancePick.StartKit(DungeonGenerator.Generate(one.Settings, SeedOf(one.Seed)));
				if (start != one.Choice.StartKit)
				{
					wrong.Add($"{one.Name}, seed {SeedOf(one.Seed)}: starts in {start} behind an entrance of {one.Choice.StartKit}");
				}
			});
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		[Test, Timeout(1200000)]
		public void TwoEntrancesOfALand_GetDifferentDungeons_AndEachStillStartsInItsDoorsKit()
		{
			var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
			var all = new List<(string Name, string Start, DungeonSettings Settings, int Seed)>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(suite.Biome, "A Test Scene", "0");
				string drawn = choice.Preset.Name, face = choice.Face, start = choice.StartKit;
				Assert.IsFalse(DungeonEntrancePick.Another(choice, new HashSet<string>(), "A Test Scene", "0"), "nobody has it");
				Assert.AreEqual(drawn, choice.Preset.Name);
				var taken = new HashSet<string>();
				while (true)
				{
					taken.Add(choice.Preset.Name);
					if (!DungeonEntrancePick.Another(choice, taken, "A Test Scene", "0"))
					{
						break;
					}
					Assert.IsFalse(taken.Contains(choice.Preset.Name), $"{suite.Biome}: {choice.Preset.Name} twice");
					Assert.AreEqual((face, start), (choice.Face, choice.StartKit), "the door stands already");
					Assert.LessOrEqual(choice.Preset.Settings.Mix.Kits.Count, DungeonMix.MostKits);
					RandomDungeonVariant variant = RandomDungeonSuites.For(choice);
					for (int i = 0; i < 6; i++)
					{
						all.Add(($"{suite.Biome}, {choice.Preset.Name}", start, variant.Settings, i));
					}
				}
				Assert.AreEqual(suite.Presets.Count, taken.Count, $"{suite.Biome}: every one of the land's is used before one comes twice");
			}
			Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 6 }, one =>
			{
				string start = DungeonEntrancePick.StartKit(DungeonGenerator.Generate(one.Settings, SeedOf(one.Seed)));
				if (start != one.Start)
				{
					wrong.Add($"{one.Name}, seed {SeedOf(one.Seed)}: starts in {start} behind an entrance of {one.Start}");
				}
			});
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		[Test]
		public void TheSpawners_StandAtTheMarks_AndOnlyTheBossEndsTheRun()
		{
			RandomDungeonDesign design = Keep(ScriptableObject.CreateInstance<RandomDungeonDesign>());
			RandomDungeonDwellers who = design.Variants[0].Dwellers;
			who.Creatures.Add(Creature("a"));
			who.Creatures.Add(Creature("b", 0.5f));
			who.Champions.Add(Creature("c"));
			who.Bosses.Add(Creature("d"));
			who.Bosses.Add(Creature("e"));
			design.Chest = Creature("chest").Prefab;
			design.Completed = Keep(ScriptableObject.CreateInstance<Trigger>());
			var origin = new Vector3(512f, -400f, 0f);
			for (int i = 0; i < 40; i++)
			{
				RandomDungeon dungeon = Plain(i, SeedOf(i)).Make();
				SceneSpawnTable table = Keep(RandomDungeonPopulation.Table(design, dungeon, origin, "A Test", out _));
				SceneSpawnTable same = Keep(RandomDungeonPopulation.Table(design, dungeon, origin, "A Test", out _));
				int bosses = 0;
				foreach (SpawnerDefinition spawner in table.Spawners)
				{
					Assert.IsTrue(dungeon.Build.Marks.Exists(mark => (origin + mark.Position * dungeon.Scale - spawner.Position).sqrMagnitude < 1e-4f), $"{spawner.Name} stands nowhere");
					Assert.Greater(spawner.Spawnables.Count, 0);
					foreach (SpawnableSettings settings in spawner.Spawnables)
					{
						if (settings is NPCSpawnableSettings npc && npc.OnKilledTriggers.Contains(design.Completed))
						{
							bosses++;
							Assert.AreEqual("Dungeon Boss", spawner.Name);
							Assert.AreSame(settings.NetworkObject, same.Spawners.Find(s => s.Name == "Dungeon Boss").Spawnables[0].NetworkObject, "one seed, one boss");
						}
					}
				}
				Assert.AreEqual(1, bosses, $"{i}: one boss");
				Assert.LessOrEqual(SceneSpawnTable.CountSlots(table.Spawners), SceneSpawnTable.DungeonSlotCap);
			}
		}

		// ── What it is furnished with ────────────────────────────────

		[Test]
		public void TheFixtures_AreWhole_AndASealOpensItsDoor()
		{
			RandomDungeonFixtures fixtures = RandomDungeonParts.Ensure();
			Assert.IsEmpty(RandomDungeonParts.Problems(fixtures), string.Join("\n", RandomDungeonParts.Problems(fixtures)));
			GameObject door = Keep(Object.Instantiate(fixtures.Door(EdgeKind.Locked, 1))), seal = Keep(Object.Instantiate(fixtures.Seal(1)));
			var opens = seal.GetComponent<RandomDungeonLock>();
			var shut = door.GetComponent<RandomDungeonDoor>();
			BoxCollider solid = door.transform.Find("Leaf/Panel").GetComponent<BoxCollider>();
			shut.SnapTo(false);
			opens.SnapTo(false);
			Assert.IsFalse(solid.isTrigger, "shut, it stops a body");
			Vector3 root = door.transform.position;
			opens.Door = shut;
			shut.SnapTo(true);
			Assert.IsTrue(shut.IsActivated);
			Assert.IsTrue(solid.isTrigger, "open, it does not");
			Assert.AreEqual(root, door.transform.position, "the door's object stays at its hinge");
			opens.SnapTo(true);
			Assert.AreEqual(Vector3.zero, opens.GetComponent<RandomDungeonPart>().Look.localScale, "a seal is used up");
			// Built larger, the door grows with the wall it hangs in; what is for hands grows less, and is reached from farther off.
			RandomDungeonPart wide = door.GetComponent<RandomDungeonPart>(), held = seal.GetComponent<RandomDungeonPart>();
			wide.Fit(3f);
			held.Fit(3f);
			Assert.AreEqual(Vector3.one * 3f, wide.transform.localScale);
			Assert.AreEqual(Vector3.one * RandomDungeonPart.MostHandy, held.transform.localScale);
			var reach = seal.GetComponent<Switch>();
			Assert.AreEqual(6f, reach.InteractionRange, 1e-4f, "over an altar as wide as a giant's");
			held.Fit(1f);
			Assert.AreEqual(3f, reach.InteractionRange, 1e-4f, "and as before once it stands in an ordinary one again");
			Assert.AreEqual(Vector3.one, held.transform.localScale);
			// Colours of locks past the last start over, and so must their doors and seals.
			Assert.AreSame(fixtures.Seal(0), fixtures.Seal(4));
			Assert.AreSame(fixtures.Door(EdgeKind.Locked, 0), fixtures.Door(EdgeKind.Locked, 4));
		}

		// ── Built from the project's kits ────────────────────────────

		/// <summary>A design of two variants from the kits the project has: one kit alone, and up to three together.</summary>
		/// <summary>One of the kits a dungeon can be built from. Only those that are tried are loaded: a kit brings every picture of its own along, and there are hundreds.</summary>
		private static DungeonKit OneOf(List<string> names, DungeonRandom random, bool built)
		{
			var left = new List<string>(names);
			while (left.Count > 0)
			{
				string name = random.Pick(left);
				left.Remove(name);
				DungeonKit kit = DungeonKitLibrary.Kit(name);
				// The bases only lend their pieces.
				if (kit != null && !kit.name.StartsWith("Base ", StringComparison.Ordinal) && kit.Variants((int)DungeonRole.Floor) > 0 && (!built || kit.Forms.Contains(SpaceForm.Built)))
				{
					return kit;
				}
			}
			Assert.Fail("No kit can build a dungeon.");
			return null;
		}

		private RandomDungeonDesign FromKits(int number)
		{
			fromKits = true;
			var names = new List<string>(DungeonKitLibrary.Made());
			names.Sort(string.CompareOrdinal);
			Assert.IsNotEmpty(names, "The project has no dungeon kits: build them on the Dungeons page first.");
			RandomDungeonDesign design = Keep(ScriptableObject.CreateInstance<RandomDungeonDesign>());
			design.SceneName = $"A Test Random Dungeon {number}";
			design.Variants.Clear();
			for (int v = 0; v < 2; v++)
			{
				var variant = new RandomDungeonVariant { Name = $"{v}", Settings = Sized(DungeonProofTests.Settings(number * 2 + v, false), number) };
				var random = new DungeonRandom((ulong)(number * 2 + v));
				variant.Kits.Add(OneOf(names, random, true));
				for (int k = 0; k < 2 * v; k++)
				{
					DungeonKit more = OneOf(names, random, false);
					if (!variant.Kits.Contains(more))
					{
						variant.Kits.Add(more);
					}
				}
				foreach (DungeonKit kit in variant.Kits)
				{
					variant.Settings.Mix.Kits.Add(new DungeonMixKit(kit.name, 0.5f, MixPlace.Anywhere, kit.Forms.ToArray()));
				}
				design.Variants.Add(variant);
			}
			return design;
		}

		private RandomDungeonHost Stand(RandomDungeonDesign design, ulong seed, int slot)
		{
			var host = Keep(new GameObject("Host")).AddComponent<RandomDungeonHost>();
			host.Design = design;
			RandomDungeon dungeon = RandomDungeonCheck.Plan(design, seed);
			while (RandomDungeonSlots.TooLarge(dungeon.Plan) != null)
			{
				seed = RandomDungeonSeed.Next(seed);
				dungeon = RandomDungeonCheck.Plan(design, seed);
			}
			host.Stand(dungeon, RandomDungeonSlots.Origin(slot, dungeon.Plan));
			Physics.SyncTransforms();
			return host;
		}

		[Test]
		public void WhatIsSolid_IsMadeWithoutTheLook()
		{
			RandomDungeonDesign design = FromKits(0);
			DungeonLayout layout = Keep(RandomDungeonCheck.Plan(design, 3, 0).Layout(design.Variants[0].Kits));
			var shape = new ModularShape(layout);
			shape.BuildSolid();
			Assert.Greater(shape.Blocks.Count, 0);
			Assert.AreEqual(0, shape.Meshes.Count, "a server draws nothing");
			shape.Release();
		}

		/// <summary>Once it stands, a dungeon keeps nothing of what it was made from, and one walks on it all the same.</summary>
		[Test]
		public void WhatItWasMadeFrom_IsLetGo_OnceItStands()
		{
			RandomDungeonHost host = Stand(FromKits(2), SeedOf(2), 6);
			ModularShape shape = host.Building.Shape;
			int solids = host.Building.GetComponentsInChildren<Collider>().Length, pieces = host.Dungeon.Build.Pieces.Count;
			Assert.Greater(pieces, 100);
			Vector3 over = host.World(host.Dungeon.Arrival(0).Position) + Vector3.up;
			Assert.IsTrue(Physics.Raycast(over, Vector3.down, out RaycastHit before, 3f));
			host.Rest();
			Assert.AreEqual(0, host.Dungeon.Build.Pieces.Count);
			Assert.AreEqual(solids, host.Building.GetComponentsInChildren<Collider>().Length);
			// One that comes in parts goes on being built from, here in the editor; on a server nothing of it does.
			if (host.Building.Stream == null)
			{
				Assert.IsTrue(shape.Shells.TrueForAll(shell => shell == null || !shell.isReadable), "what is solid is kept a second time");
			}
			else
			{
				shape.Rest();
				Assert.IsTrue(shape.Shells.TrueForAll(shell => shell == null || !shell.isReadable), "what is solid is kept a second time where nothing is seen");
			}
			Physics.SyncTransforms();
			Assert.IsTrue(Physics.Raycast(over, Vector3.down, out RaycastHit after, 3f));
			Assert.AreEqual(before.distance, after.distance, 1e-4f);
		}

		/// <summary>
		/// A server lets go of the triangles as soon as a dungeon stands, and a player's body needs them once: it has a floor
		/// under it all the way only when they were taken in before.
		/// </summary>
		[Test]
		public void APlayer_StillHasAFloor_OnceWhatItWasMadeFromIsLetGo([Values(0, 1, 2, 3)] int number)
		{
			UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
			// The empty scene is open before the dungeon is put into it.
			while (!MotorCollisionWorlds.Prepare(scene, 2.0))
			{
				System.Threading.Thread.Sleep(0);
			}
			RandomDungeonHost host = Stand(FromKits(number), SeedOf(number), number * 4);
			var watch = new System.Diagnostics.Stopwatch();
			double longest = 0.0, all = 0.0;
			for (bool done = false; !done;)
			{
				watch.Restart();
				done = MotorCollisionWorlds.TakeIn(scene, 2.0);
				longest = System.Math.Max(longest, watch.Elapsed.TotalMilliseconds);
				all += watch.Elapsed.TotalMilliseconds;
				System.Threading.Thread.Sleep(0);
			}
			SceneCopyCollisionWorld copy = MotorCollisionWorlds.ForScene(scene).Copy;
			TestContext.WriteLine($"{copy.SettledColliders.Count} colliders taken in, {all:0.0} ms in all, {longest:0.0} ms at one time");
			Assert.IsEmpty(copy.WithoutShape());
			ModularShape shape = host.Building.Shape;
			host.Rest();
			shape.Rest();
			Assert.IsTrue(shape.Shells.TrueForAll(shell => shell == null || !shell.isReadable));
			DungeonPlan plan = host.Dungeon.Plan;
			List<Cell> way = new DungeonWalk(plan).Visit(false, out _);
			var body = new DungeonBody(host.World(host.Dungeon.Arrival(0).Position) + Vector3.up * 0.05f, 0.33f, 2.14f);
			try
			{
				for (int t = 0; t < 10; t++)
				{
					body.Step(body.Feet, false);
				}
				Assert.IsTrue(body.Grounded, Under(host, host.Dungeon.Arrival(0), body));
				Assert.IsNull(Follow(body, host, DungeonFooting.WithFlights(plan, way)));
			}
			finally
			{
				body.Remove();
			}
		}

		/// <summary>What a player holds of a great dungeon and what a server does, counted from the real thing.</summary>
		[Test]
		public void ADungeon_TakesNoMoreMemoryThanItMay([Values(1, 4)] int areas)
		{
			RandomDungeonDesign design = FromKits(0);
			design.Variants[0].Settings.Areas = areas;
			DungeonMemory memory = DungeonMemory.Of(design, RandomDungeonCheck.Plan(design, SeedOf(areas), 0));
			TestContext.WriteLine($"{areas}: {memory.Words}\n{memory.Details}");
			Assert.Greater(memory.Seen, 0.5);
			Assert.Greater(memory.Light, 0.5);
			Assert.Greater(memory.ServerSolid + memory.ServerBoxes, 0.1);
			Assert.Less(memory.Web, DungeonMemory.MostOfPlayer, memory.Details);
			Assert.Less(memory.Player, DungeonMemory.MostOfPlayer, memory.Details);
			Assert.Less(memory.Server, DungeonMemory.MostOfServer, memory.Details);
			Assert.IsTrue(memory.Fits);
		}

		[Test]
		public void StoodUpALittleAFrame_ItIsTheSameDungeon()
		{
			RandomDungeonDesign design = FromKits(1);
			RandomDungeonHost atOnce = Stand(design, SeedOf(1), 0), slowly = Keep(new GameObject("Slow Host")).AddComponent<RandomDungeonHost>();
			slowly.Design = design;
			slowly.BeginStand(RandomDungeonCheck.Plan(design, atOnce.Dungeon.Seed), atOnce.Origin);
			Assert.IsEmpty(slowly.Building.GetComponentsInChildren<MeshCollider>(), "nothing stands yet");
			int frames = 1;
			for (; !slowly.StandMore(0.5); frames++)
			{
				Assert.Less(frames, 60000, "it never ends");
				Thread.Sleep(1);
			}
			Assert.Greater(frames, 2, "it took more than one frame");
			ModularShape one = atOnce.Building.Shape, other = slowly.Building.Shape;
			CollectionAssert.AreEqual(one.Blocks, other.Blocks);
			CollectionAssert.AreEqual(one.Slopes, other.Slopes);
			Assert.AreEqual(one.Shells.Count, other.Shells.Count);
			for (int i = 0; i < one.Shells.Count; i++)
			{
				CollectionAssert.AreEqual(one.Shells[i].triangles, other.Shells[i].triangles);
			}
			Assert.AreEqual(atOnce.Building.GetComponentsInChildren<Collider>().Length, slowly.Building.GetComponentsInChildren<Collider>().Length);
			// Taken down halfway, it leaves nothing behind.
			slowly.BeginStand(RandomDungeonCheck.Plan(design, atOnce.Dungeon.Seed), atOnce.Origin);
			slowly.StandMore(0.5);
			GameObject half = slowly.Building.gameObject;
			slowly.Clear();
			Assert.IsTrue(half == null);
		}

		/// <summary>Walks a body from floor to floor along a way of cells. Null when it gets there, else where it stopped.</summary>
		private static string Follow(DungeonBody body, RandomDungeonHost host, IReadOnlyList<Cell> way)
		{
			DungeonPlan plan = host.Dungeon.Plan;
			for (int i = 1; i < way.Count; i++)
			{
				Vector3 to = host.World(DungeonFooting.Standing(plan, way[i]));
				for (int left = Mathf.CeilToInt(20 * 12 * host.Scale); ; left--)
				{
					Vector3 off = to - body.Feet;
					float up = Mathf.Abs(off.y);
					off.y = 0f;
					if (off.magnitude < 0.35f && up < 0.6f * host.Scale && body.Grounded)
					{
						break;
					}
					if (left == 0)
					{
						return $"stopped at {host.Grid(body.Feet):0.00}, {off.magnitude:0.00} m short of {way[i]} ({plan[way[i]].Use}) coming from {way[i - 1]}, height off by {up:0.00}";
					}
					body.Step(to);
				}
			}
			return null;
		}

		/// <summary>What stands at an arrival, for a failure's message: a floor that is not there and one a body fell past are told apart.</summary>
		private static string Under(RandomDungeonHost host, DungeonMark arrival, DungeonBody body)
		{
			Vector3 at = host.World(arrival.Position);
			var hits = Physics.RaycastAll(at + Vector3.up * 4f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
			System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
			return $"seed {host.Dungeon.Seed}, at {arrival.Position}, the body at {body.Feet - at:0.000} from it, solids there at "
				+ string.Join(", ", System.Linq.Enumerable.Select(hits, h => $"{h.point.y - at.y:0.000} ({h.collider.GetType().Name})"));
		}

		/// <summary>As deep as uneven ground may lie under the level it is planned at (0.17), and the gap a body keeps to it.</summary>
		private const float Dip = 0.185f;

		[Test]
		public void APlayer_WalksFromTheArrivalToTheBossAndBack([NUnit.Framework.Range(0, 11)] int number)
		{
			// Every slot but the first is far from the middle, where a place is less exact.
			RandomDungeonHost host = Stand(FromKits(number), SeedOf(number), number * 4);
			DungeonPlan plan = host.Dungeon.Plan;
			List<Cell> way = new DungeonWalk(plan).Visit(false, out int bossAt);
			Assert.IsNotNull(way);
			Assert.AreEqual(plan.BossSpace, plan[way[bossAt]].Space);
			for (int i = 0; i < 4; i++)
			{
				DungeonMark arrival = host.Dungeon.Arrival(i);
				var body = new DungeonBody(host.World(arrival.Position) + Vector3.up * 0.05f, 0.33f, 2.14f);
				try
				{
					for (int t = 0; t < 10; t++)
					{
						body.Step(body.Feet, false);
					}
					string found = Under(host, arrival, body);
					Assert.IsTrue(body.Grounded, $"arrival {i} has a floor; {found}");
					// Never in the ground. How far over it goes by the size of the dungeon: ground dips a little, and more where all is larger.
					float down = host.World(arrival.Position).y - body.Feet.y;
					Assert.Less(-down, Dip, $"arrival {i} is in the ground; {found}");
					Assert.Less(down, Dip * host.Scale, $"arrival {i} is over the ground; {found}");
					Assert.IsTrue(host.Holds(body.Feet));
					Vector3 under = body.Feet;
					under.y = host.Origin.y - 3f;
					Assert.IsFalse(host.Holds(under), "whoever falls out below the lowest floor is fetched back");
					if (i == 0)
					{
						Assert.IsNull(Follow(body, host, DungeonFooting.WithFlights(plan, way)));
					}
				}
				finally
				{
					body.Remove();
				}
			}
		}

		[Test]
		public void Creatures_FindTheirWayFromTheirRoomsToTheArrival_AndTheMeshGoesWithTheDungeon([NUnit.Framework.Range(0, 5)] int number)
		{
			RandomDungeonHost host = Stand(FromKits(number), SeedOf(number), 5);
			var navigation = new RandomDungeonNavigation();
			Vector3 arrival = host.World(host.Dungeon.Arrival(0).Position);
			try
			{
				var clock = Stopwatch.StartNew();
				Assert.IsTrue(navigation.Now(host));
				TestContext.WriteLine($"{host.Dungeon.Plan.Spaces.Count} spaces, NavMesh in {clock.Elapsed.TotalMilliseconds:0} ms");
				Assert.IsTrue(NavMesh.SamplePosition(arrival, out NavMeshHit start, host.Scale, NavMesh.AllAreas), "the arrival is on the mesh");
				foreach (DungeonMark mark in host.Dungeon.Build.Marks)
				{
					if (mark.Kind != DungeonMarkKind.Enemies && mark.Kind != DungeonMarkKind.StrongEnemy && mark.Kind != DungeonMarkKind.Boss)
					{
						continue;
					}
					Assert.IsTrue(NavMesh.SamplePosition(host.World(mark.Position), out NavMeshHit from, 1.5f * host.Scale, NavMesh.AllAreas), $"{mark.Kind} in {mark.Space} has no mesh");
					var path = new NavMeshPath();
					Assert.IsTrue(NavMesh.CalculatePath(from.position, start.position, NavMesh.AllAreas, path));
					Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, $"{mark.Kind} in {mark.Space} cannot reach the arrival");
				}
			}
			finally
			{
				navigation.Remove();
			}
			Assert.IsFalse(navigation.InWorld);
			Assert.IsFalse(NavMesh.SamplePosition(arrival, out _, host.Scale, NavMesh.AllAreas), "nothing of it is left");
		}

		[Test]
		public void TheHostScene_HoldsWhatARunNeeds()
		{
			RandomDungeonDesign design = Keep(ScriptableObject.CreateInstance<RandomDungeonDesign>());
			design.SceneName = "A Test";
			Scene scene = SceneManager.GetActiveScene();
			RandomDungeonBuilder.Furnish(scene, design);
			var host = Object.FindAnyObjectByType<RandomDungeonHost>();
			Assert.AreSame(design, host.Design);
			Assert.IsNotNull(Object.FindAnyObjectByType<WorldSceneSettings>());
			var marker = Object.FindAnyObjectByType<CharacterRespawnPosition>();
			Assert.IsNotNull(marker, "the world's scene details need somewhere to put a character");
			Physics.SyncTransforms();
			Assert.IsTrue(Physics.Raycast(marker.transform.position + Vector3.up, Vector3.down, 3f), "and a floor under it");
			Assert.IsFalse(host.Holds(marker.transform.position), "whoever stands there is brought into the dungeon");
			var boundary = Object.FindAnyObjectByType<SceneBoundary>();
			Assert.IsNotNull(boundary, "a scene without a boundary is no world scene to the server");
			var within = new Bounds(boundary.GetBoundaryOffset(), boundary.GetBoundarySize());
			Assert.IsTrue(within.Contains(marker.transform.position), "whoever is set down there stays there");
			for (int slot = 0; slot < RandomDungeonSlots.Count; slot++)
			{
				var half = new Vector3(RandomDungeonSlots.Widest * 0.5f, 0f, RandomDungeonSlots.Widest * 0.5f);
				Vector3 middle = RandomDungeonSlots.Middle(slot);
				Assert.IsTrue(within.Contains(middle - half) && within.Contains(middle + half + Vector3.up * RandomDungeonSlots.Highest), $"place {slot} lies outside, and the server would take everybody out of it");
			}
		}
	}
}
