using System.IO;
using System.Text;
using FishMMO.Core;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The scene server's process-wide hard caps on player-owned objects (pets, mercenaries: refused at the cap) and
	/// transient objects (spawner-less loot and containers: the oldest loot goes at the cap): their configuration, the
	/// counting path every spawn and despawn takes, the refusal, the summary line, that counting allocates nothing, and
	/// that every spawn site asks and every object counts itself in its own server start and stop.
	/// </summary>
	[TestFixture]
	public class ServerObjectCapsTests
	{
		private double savedInterval;

		[SetUp]
		public void SetUp()
		{
			savedInterval = ServerObjectCaps.SummaryIntervalSeconds;
			// No summary line falls due mid-test: a log write would read as an allocation.
			ServerObjectCaps.SummaryIntervalSeconds = 1e9;
			ServerObjectCaps.ApplySetting(ServerObjectCaps.PlayerOwnedCapKey, ServerObjectCaps.DefaultPlayerOwnedCap);
			ServerObjectCaps.ApplySetting(ServerObjectCaps.TransientCapKey, ServerObjectCaps.DefaultTransientCap);
			ServerObjectCaps.Reset();
		}

		[TearDown]
		public void TearDown()
		{
			ServerObjectCaps.ApplySetting(ServerObjectCaps.PlayerOwnedCapKey, ServerObjectCaps.DefaultPlayerOwnedCap);
			ServerObjectCaps.ApplySetting(ServerObjectCaps.TransientCapKey, ServerObjectCaps.DefaultTransientCap);
			ServerObjectCaps.Reset();
			ServerObjectCaps.SummaryIntervalSeconds = savedInterval;
		}

		// ── Configuration ─────────────────────────────────────────────

		[Test]
		public void TheDefaults_AreThePlannedBudget()
		{
			LogAssert.AreEqual(10000, ServerObjectCaps.DefaultPlayerOwnedCap, "pets and mercenaries: 10,000 of the 65,534 ids");
			LogAssert.AreEqual(8000, ServerObjectCaps.DefaultTransientCap, "transient objects: 8,000");
			LogAssert.AreEqual(ServerObjectCaps.DefaultPlayerOwnedCap, ServerObjectCaps.PlayerOwned.Cap);
			LogAssert.AreEqual(ServerObjectCaps.DefaultTransientCap, ServerObjectCaps.Transient.Counter.Cap);
		}

		[Test]
		public void Configure_ReadsBothKeys_AndLeavesAbsentOnesAlone()
		{
			ServerObjectCaps.Configure((string key, out int value) =>
			{
				value = 2500;
				return key == ServerObjectCaps.PlayerOwnedCapKey;
			});
			LogAssert.AreEqual(2500, ServerObjectCaps.PlayerOwned.Cap, "the configured player-owned cap");
			LogAssert.AreEqual(ServerObjectCaps.DefaultTransientCap, ServerObjectCaps.Transient.Counter.Cap, "an absent key keeps the default");

			ServerObjectCaps.Configure((string key, out int value) =>
			{
				value = 0;
				return key == ServerObjectCaps.TransientCapKey;
			});
			LogAssert.AreEqual(1, ServerObjectCaps.Transient.Counter.Cap, "a cap is never below one");

			ServerObjectCaps.Configure(null);
			LogAssert.AreEqual(2500, ServerObjectCaps.PlayerOwned.Cap, "no configuration changes nothing");
		}

		[Test]
		public void ApplySetting_KnowsOnlyItsOwnKeys()
		{
			LogAssert.IsTrue(ServerObjectCaps.ApplySetting("ObjectCapPlayerOwned", 12));
			LogAssert.IsTrue(ServerObjectCaps.ApplySetting("ObjectCapTransient", 34));
			LogAssert.IsFalse(ServerObjectCaps.ApplySetting("PlacementHardCapCharacters", 5));
			LogAssert.AreEqual(12, ServerObjectCaps.PlayerOwned.Cap);
			LogAssert.AreEqual(34, ServerObjectCaps.Transient.Counter.Cap);
		}

		// ── Player-owned: counting and refusal ────────────────────────

		[Test]
		public void PetsAndMercenaries_CountWhileOut_AndNoneLeakAfterEveryWayOut()
		{
			var pets = new CapMembership[6];
			for (int i = 0; i < pets.Length; i++)
			{
				LogAssert.IsTrue(ServerObjectCaps.TryAdmitPlayerOwned(), $"room for {i}");
				ServerObjectCaps.PlayerOwnedStarted(ref pets[i]);
			}
			LogAssert.AreEqual(6, ServerObjectCaps.PlayerOwned.Live);

			// Dismissed, killed, owner logged out, scene unloaded, pooled: each is one server stop, and the destroy that
			// follows an unload is a second stop of the same object.
			for (int i = 0; i < pets.Length; i++)
			{
				ServerObjectCaps.PlayerOwnedStopped(ref pets[i]);
			}
			ServerObjectCaps.PlayerOwnedStopped(ref pets[3]);
			LogAssert.AreEqual(0, ServerObjectCaps.PlayerOwned.Live, "no leak");
			LogAssert.AreEqual(6L, ServerObjectCaps.PlayerOwned.Stopped, "each counted once");
		}

		[Test]
		public void AtTheCap_ASummonOrHireIsRefused_AndCounted()
		{
			ServerObjectCaps.ApplySetting(ServerObjectCaps.PlayerOwnedCapKey, 2);
			var a = new CapMembership();
			var b = new CapMembership();
			ServerObjectCaps.PlayerOwnedStarted(ref a);
			ServerObjectCaps.PlayerOwnedStarted(ref b);

			LogAssert.IsFalse(ServerObjectCaps.TryAdmitPlayerOwned(), "full: refused");
			LogAssert.AreEqual(1L, ServerObjectCaps.PlayerOwned.Refused);

			ServerObjectCaps.PlayerOwnedStopped(ref a);
			LogAssert.IsTrue(ServerObjectCaps.TryAdmitPlayerOwned(), "a pet dismissed makes room");
		}

		// ── Transient ─────────────────────────────────────────────────

		[Test]
		public void NoObject_IsNotTransient_AndCountsNothing()
		{
			LogAssert.IsFalse(ServerObjectCaps.IsTransient(null));
			var membership = new CapMembership();
			ServerObjectCaps.TransientStarted(null, true, ref membership);
			LogAssert.IsFalse(membership.IsCounted);
			LogAssert.AreEqual(0, ServerObjectCaps.Transient.Counter.Live);
		}

		[Test]
		public void MakeRoom_WithRoomToSpare_EvictsNothing()
		{
			LogAssert.IsTrue(ServerObjectCaps.MakeRoomForTransient());
			LogAssert.AreEqual(0L, ServerObjectCaps.Transient.Counter.Evicted);
		}

		// ── Summary ───────────────────────────────────────────────────

		[Test]
		public void TheSummary_IsWrittenOnlyWhenSomethingMovedOrWasRefused()
		{
			var line = new StringBuilder();
			LogAssert.IsFalse(ServerObjectCaps.TryWriteSummary(60, line), "nothing happened: no line");

			var pet = new CapMembership();
			ServerObjectCaps.PlayerOwnedStarted(ref pet);
			LogAssert.IsTrue(ServerObjectCaps.TryWriteSummary(60, line));
			StringAssert.StartsWith("Object caps, last 60 s: player-owned 1/10000, peak 1 | +1 -0, refused 0", line.ToString());
			StringAssert.Contains("|| transient 0/8000", line.ToString());
			StringAssert.Contains("loot listed 0", line.ToString());
			LogAssert.IsFalse(ServerObjectCaps.TryWriteSummary(60, line), "nothing since");

			ServerObjectCaps.ApplySetting(ServerObjectCaps.PlayerOwnedCapKey, 1);
			ServerObjectCaps.TryAdmitPlayerOwned();
			LogAssert.IsTrue(ServerObjectCaps.TryWriteSummary(60, line), "a refusal alone is reported");
			StringAssert.Contains("refused 1", line.ToString());
			ServerObjectCaps.PlayerOwnedStopped(ref pet);
		}

		// ── Allocation ────────────────────────────────────────────────

		[Test]
		public void TheCountingPath_AllocatesNothing()
		{
			var pets = new CapMembership[32];
			AllocationAssert.Nothing(() =>
			{
				for (int i = 0; i < pets.Length; i++)
				{
					if (ServerObjectCaps.TryAdmitPlayerOwned())
					{
						ServerObjectCaps.PlayerOwnedStarted(ref pets[i]);
					}
				}
				for (int i = 0; i < pets.Length; i++)
				{
					ServerObjectCaps.PlayerOwnedStopped(ref pets[i]);
				}
				ServerObjectCaps.MakeRoomForTransient();
				ServerObjectCaps.Update();
			}, "admitting, counting and stopping player-owned objects, and the summary check");
		}

		// ── Wiring: every spawn site asks, every object counts itself ─

		private static string Read(string path) => ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), path)).Replace("\r\n", "\n");

		/// <summary>The text of the first method whose declaration contains <paramref name="signature"/>, braces matched.</summary>
		private static string Body(string source, string signature)
		{
			int at = source.IndexOf(signature, System.StringComparison.Ordinal);
			LogAssert.IsTrue(at >= 0, $"{signature} exists");
			int open = source.IndexOf('{', at);
			int depth = 0;
			for (int i = open; i < source.Length; i++)
			{
				if (source[i] == '{')
				{
					depth++;
				}
				else if (source[i] == '}' && --depth == 0)
				{
					return source.Substring(at, i - at + 1);
				}
			}
			return source.Substring(at);
		}

		private static void AssertBefore(string text, string first, string then, string what)
		{
			int a = text.IndexOf(first, System.StringComparison.Ordinal);
			int b = text.IndexOf(then, System.StringComparison.Ordinal);
			LogAssert.IsTrue(a >= 0 && b >= 0 && a < b, what);
		}

		[Test]
		public void PetsAndMercenaries_CountThemselvesInTheirOwnServerStartAndStop()
		{
			string pet = Read("Assets/FishMMO/Modules/Pets/Runtime/Pet/Pet.cs");
			StringAssert.Contains("ServerObjectCaps.PlayerOwnedStarted(ref playerOwnedCap)", Body(pet, "public override void OnStartServer()"));
			StringAssert.Contains("ServerObjectCaps.PlayerOwnedStopped(ref playerOwnedCap)", Body(pet, "public override void OnStopServer()"));

			string mercenary = Read("Assets/FishMMO/Modules/Mercenaries/Runtime/Mercenary.cs");
			StringAssert.Contains("ServerObjectCaps.PlayerOwnedStarted(ref playerOwnedCap)", Body(mercenary, "public override void OnStartServer()"));
			StringAssert.Contains("ServerObjectCaps.PlayerOwnedStopped(ref playerOwnedCap)", Body(mercenary, "public override void OnStopServer()"));
		}

		[Test]
		public void LootAndContainers_CountThemselvesInTheirOwnServerStartAndStop()
		{
			string item = Read("Assets/FishMMO/Shared/Implementation/Entity/Interactable/WorldItem.cs");
			StringAssert.Contains("ServerObjectCaps.TransientStarted(this, evictable: true, ref transientCap)", Body(item, "public override void OnStartServer()"));
			StringAssert.Contains("ServerObjectCaps.TransientStopped(this, ref transientCap)", Body(item, "public override void OnStopServer()"));

			string container = Read("Assets/FishMMO/Modules/WorldInteractables/Runtime/Container/Container.cs");
			StringAssert.Contains("ServerObjectCaps.TransientStarted(this, evictable: false, ref transientCap)", Body(container, "public override void OnStartServer()"));
			StringAssert.Contains("ServerObjectCaps.TransientStopped(this, ref transientCap)", Body(container, "public override void OnStopServer()"));
		}

		[Test]
		public void EveryPetSpawn_AsksTheCapBeforeTheSpawn()
		{
			// The summon (AbilityObject_OnPetSummon) and the restore (LoadAndSpawnPetAsync) both spawn through here.
			string pets = Read("Assets/FishMMO/Modules/Pets/Server/Pet/PetSystem.cs");
			string spawn = Body(pets, "private bool SpawnAndInitializePet(");
			AssertBefore(spawn, "MakeRoomForPet(", "ServerObjectCaps.TryAdmitPlayerOwned()", "a replaced pet stops counting before the cap is asked");
			AssertBefore(spawn, "ServerObjectCaps.TryAdmitPlayerOwned()", "PersistentPool.Spawn(", "the cap is asked before the spawn");
			StringAssert.Contains("TellPetRefusedAtCap(", spawn);
			LogAssert.AreEqual(1, Count(pets, "PersistentPool.Spawn("), "pets spawn in one place");
		}

		[Test]
		public void EveryMercenarySpawn_AsksTheCapFirst()
		{
			string system = Read("Assets/FishMMO/Modules/Mercenaries/Server/MercenarySystem.cs");
			string requests = Read("Assets/FishMMO/Modules/Mercenaries/Server/MercenarySystem.Requests.cs");
			LogAssert.AreEqual(1, Count(system, "PersistentPool.Spawn("), "mercenaries spawn in one place (SpawnMercenary)");

			AssertBefore(Body(system, "private void OnCharacterSpawned("), "ServerObjectCaps.TryAdmitPlayerOwned()", "SpawnMercenary(",
				"a restore on arrival asks first");
			AssertBefore(Body(requests, "private void OnHire("), "ServerObjectCaps.TryAdmitPlayerOwned()", "BeginSeat(",
				"a hire asks before a seat is taken");
			AssertBefore(Body(requests, "private void OnReturn("), "ServerObjectCaps.TryAdmitPlayerOwned()", "BeginSeat(",
				"a return asks before a seat is taken");
			string finish = Body(requests, "private void FinishSeat(");
			AssertBefore(finish, "ServerObjectCaps.TryAdmitPlayerOwned()", "CharacterCurrency.TrySpend(", "asked again before the fee is taken");
			AssertBefore(finish, "ServerObjectCaps.TryAdmitPlayerOwned()", "SpawnMercenary(", "and before the spawn");
		}

		private static int Count(string text, string what)
		{
			int count = 0;
			for (int at = text.IndexOf(what, System.StringComparison.Ordinal); at >= 0; at = text.IndexOf(what, at + what.Length, System.StringComparison.Ordinal))
			{
				count++;
			}
			return count;
		}
	}
}
