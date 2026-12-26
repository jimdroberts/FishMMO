using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FishMMO.Auth.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The NPC buff and debuff pool caps (<see cref="NpcStorageCaps.MaxBuffs"/>, <see cref="NpcStorageCaps.MaxDebuffs"/>):
	/// the pure rule (<see cref="BuffPools.Decide"/>) and the controller acting on it through its normal removal path.
	/// </summary>
	/// <remarks>
	/// The controller here is unspawned, so it is not the server and <c>ApplyResolved</c> does not enforce the cap by
	/// itself (only the server does). The tests fill a pool past nothing, then ask the controller to make room exactly
	/// as <c>ApplyResolved</c> does on the server (<c>TryMakeRoomInPool</c>), and check what left and how.
	/// </remarks>
	[TestFixture]
	public class BuffPoolCapTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
		private const float TickDelta30 = 1f / 30f;
		private const uint ApplyTick = 100u;

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<BaseBuffTemplate> templates = new List<BaseBuffTemplate>();
		private readonly List<int> removedBuffs = new List<int>();
		private readonly List<int> removedDebuffs = new List<int>();

		[SetUp]
		public void SetUp()
		{
			IBuffController.OnRemoveBuff += RecordRemovedBuff;
			IBuffController.OnRemoveDebuff += RecordRemovedDebuff;
		}

		[TearDown]
		public void TearDown()
		{
			IBuffController.OnRemoveBuff -= RecordRemovedBuff;
			IBuffController.OnRemoveDebuff -= RecordRemovedDebuff;
			removedBuffs.Clear();
			removedDebuffs.Clear();

			for (int i = 0; i < templates.Count; ++i)
			{
				templates[i].RemoveFromCache();
				Object.DestroyImmediate(templates[i]);
			}
			templates.Clear();

			for (int i = 0; i < gameObjects.Count; ++i)
			{
				if (gameObjects[i] != null)
				{
					Object.DestroyImmediate(gameObjects[i]);
				}
			}
			gameObjects.Clear();
		}

		private void RecordRemovedBuff(IBuffController controller, Buff buff) => removedBuffs.Add(buff.Template.ID);
		private void RecordRemovedDebuff(IBuffController controller, Buff buff) => removedDebuffs.Add(buff.Template.ID);

		// ── The caps ─────────────────────────────────────────────────────────────────

		[Test]
		public void Caps_AreSixteenBuffsAndSixteenDebuffs_InSeparatePools()
		{
			Assert.AreEqual(16, NpcStorageCaps.MaxBuffs);
			Assert.AreEqual(16, NpcStorageCaps.MaxDebuffs);
			Assert.AreEqual(NpcStorageCaps.MaxBuffs, NpcStorageCaps.MaxInPool(false));
			Assert.AreEqual(NpcStorageCaps.MaxDebuffs, NpcStorageCaps.MaxInPool(true));
		}

		[Test]
		public void ReplaceLeastTimeLeft_DefaultsOff()
		{
			ProbeBuff template = ScriptableObject.CreateInstance<ProbeBuff>();
			try
			{
				Assert.IsFalse(template.ReplaceLeastTimeLeft, "Existing buffs keep the first-applied rule unless a designer opts in.");
			}
			finally
			{
				Object.DestroyImmediate(template);
			}
		}

		// ── The pure rule ────────────────────────────────────────────────────────────

		[Test]
		public void Decide_WithRoom_Admits()
		{
			List<BuffPoolEntry> pool = Pool(3);
			Assert.AreEqual(BuffPoolVerdict.Admit, BuffPools.Decide(pool, 4, false, ApplyTick + 30u, ApplyTick, out int replaced));
			Assert.AreEqual(0, replaced);
		}

		[Test]
		public void Decide_Full_ReplacesTheFirstApplied()
		{
			// Template order is not application order: the oldest application sits in the middle.
			List<BuffPoolEntry> pool = new List<BuffPoolEntry>
			{
				new BuffPoolEntry(1, 7, ApplyTick + 300u),
				new BuffPoolEntry(2, 3, ApplyTick + 10u),
				new BuffPoolEntry(3, 2, ApplyTick + 900u),
				new BuffPoolEntry(4, 9, ApplyTick + 5u),
			};
			Assert.AreEqual(BuffPoolVerdict.Replace, BuffPools.Decide(pool, 4, false, ApplyTick + 30u, ApplyTick, out int replaced));
			Assert.AreEqual(3, replaced, "First applied (order 2) goes, whatever its time left.");
		}

		[Test]
		public void Decide_LeastTimeLeft_ReplacesTheShortest_WhenTheIncomingOutlastsIt()
		{
			List<BuffPoolEntry> pool = new List<BuffPoolEntry>
			{
				new BuffPoolEntry(1, 1, ApplyTick + 300u),
				new BuffPoolEntry(2, 2, ApplyTick + 10u),
				new BuffPoolEntry(3, 3, NetworkLoopManager.UnsetTick),
			};
			Assert.AreEqual(BuffPoolVerdict.Replace, BuffPools.Decide(pool, 3, true, ApplyTick + 11u, ApplyTick, out int replaced));
			Assert.AreEqual(2, replaced, "The buff closest to running out goes, not the first applied.");
		}

		[Test]
		public void Decide_LeastTimeLeft_RefusesAnIncomingThatWouldNotOutlastIt()
		{
			List<BuffPoolEntry> pool = new List<BuffPoolEntry>
			{
				new BuffPoolEntry(1, 1, ApplyTick + 300u),
				new BuffPoolEntry(2, 2, ApplyTick + 10u),
			};
			Assert.AreEqual(BuffPoolVerdict.Refuse, BuffPools.Decide(pool, 2, true, ApplyTick + 10u, ApplyTick, out int equal),
				"Equal time left is not outlasting it.");
			Assert.AreEqual(0, equal);
			Assert.AreEqual(BuffPoolVerdict.Refuse, BuffPools.Decide(pool, 2, true, ApplyTick + 4u, ApplyTick, out int shorter));
			Assert.AreEqual(0, shorter);
		}

		[Test]
		public void Decide_LeastTimeLeft_TreatsABuffWithNoEndAsNeverRunningOut()
		{
			List<BuffPoolEntry> endless = new List<BuffPoolEntry>
			{
				new BuffPoolEntry(1, 1, NetworkLoopManager.UnsetTick),
				new BuffPoolEntry(2, 2, NetworkLoopManager.UnsetTick),
			};
			Assert.AreEqual(BuffPoolVerdict.Refuse, BuffPools.Decide(endless, 2, true, ApplyTick + 10000u, ApplyTick, out _),
				"Nothing with a duration outlasts a buff with no end.");
			Assert.AreEqual(BuffPoolVerdict.Refuse, BuffPools.Decide(endless, 2, true, NetworkLoopManager.UnsetTick, ApplyTick, out _),
				"Nor does another endless one.");

			List<BuffPoolEntry> mixed = new List<BuffPoolEntry>
			{
				new BuffPoolEntry(1, 1, NetworkLoopManager.UnsetTick),
				new BuffPoolEntry(2, 2, ApplyTick + 50u),
			};
			Assert.AreEqual(BuffPoolVerdict.Replace, BuffPools.Decide(mixed, 2, true, NetworkLoopManager.UnsetTick, ApplyTick, out int replaced));
			Assert.AreEqual(2, replaced, "An endless incoming outlasts anything with an end.");
		}

		[Test]
		public void Decide_LeastTimeLeft_TieGoesToTheFirstApplied()
		{
			List<BuffPoolEntry> pool = new List<BuffPoolEntry>
			{
				new BuffPoolEntry(1, 5, ApplyTick + 10u),
				new BuffPoolEntry(2, 4, ApplyTick + 10u),
			};
			Assert.AreEqual(BuffPoolVerdict.Replace, BuffPools.Decide(pool, 2, true, ApplyTick + 60u, ApplyTick, out int replaced));
			Assert.AreEqual(2, replaced);
		}

		[Test]
		public void RemainingTicks_IsWrapSafe()
		{
			Assert.AreEqual(11UL, BuffPools.RemainingTicks(4u, uint.MaxValue - 6u), "Expiry past the wrap.");
			Assert.AreEqual(0UL, BuffPools.RemainingTicks(ApplyTick, ApplyTick + 1u), "Already expired.");
			Assert.AreEqual(ulong.MaxValue, BuffPools.RemainingTicks(NetworkLoopManager.UnsetTick, ApplyTick));
		}

		// ── Who is capped ────────────────────────────────────────────────────────────

		[Test]
		public void OnlyTheServer_CapsOnlyNonPlayers()
		{
			ICharacter npc = new NpcProbe();
			ICharacter player = new PlayerProbe();

			Assert.IsTrue(BuffController.ShouldEnforceBuffPoolCaps(npc, authoritative: true), "The server caps an NPC.");
			Assert.IsFalse(BuffController.ShouldEnforceBuffPoolCaps(npc, authoritative: false),
				"A client never decides an NPC's pool: its set is the server's.");
			Assert.IsFalse(BuffController.ShouldEnforceBuffPoolCaps(player, authoritative: true), "Players keep an uncapped set.");
			Assert.IsFalse(BuffController.ShouldEnforceBuffPoolCaps(player, authoritative: false));
			Assert.IsFalse(BuffController.ShouldEnforceBuffPoolCaps(null, authoritative: true));
		}

		[Test]
		public void Players_HoldMoreThanAPoolOfBuffs()
		{
			BuffController controller = MakeController("Player", new PlayerProbe());
			for (int i = 0; i < NpcStorageCaps.MaxBuffs + 4; ++i)
			{
				controller.ApplyAuthoritative(MakeTemplate($"Player_{i}", 30f), ApplyTick);
			}
			Assert.AreEqual(NpcStorageCaps.MaxBuffs + 4, controller.Buffs.Count);
			Assert.IsEmpty(removedBuffs, "Nothing on a player makes way.");
		}

		[Test]
		public void ApplyResolved_MakesRoomBeforeAddingANewBuff_OnlyWhereItEnforces()
		{
			/* The gate sits in the apply core, ahead of the new-buff branch, so a refused buff runs nothing (no OnApply,
			 * no event, no trigger). Pinned in source because the gate is the server's and this controller is not. */
			string source = File.ReadAllText(Path.Combine("Assets", "FishMMO", "Modules", "Buffs", "Runtime", "Buff", "BuffController.cs"));
			int core = source.IndexOf("private void ApplyResolved(", StringComparison.Ordinal);
			int gate = source.IndexOf("EnforcesBuffPoolCaps && !TryMakeRoomInPool(template, replicateDomainTick)", core, StringComparison.Ordinal);
			int newBranch = source.IndexOf("buffInstance = new Buff(template.ID, replicateDomainTick, tickDelta);", core, StringComparison.Ordinal);
			Assert.Greater(core, 0);
			Assert.Greater(gate, core, "ApplyResolved must consult the pool cap.");
			Assert.Less(gate, newBranch, "...before it creates the buff.");
		}

		// ── The controller ───────────────────────────────────────────────────────────

		[Test]
		public void FullPool_ReplacesTheFirstApplied_ThroughTheNormalRemoval()
		{
			BuffController controller = MakeController("Fifo", new NpcProbe());
			ProbeBuff[] pool = FillPool(controller, "Fifo", NpcStorageCaps.MaxBuffs, isDebuff: false);
			ProbeBuff incoming = MakeTemplate("Fifo_Incoming", 30f);

			Assert.IsTrue(controller.TryMakeRoomInPool(incoming, ApplyTick));
			Assert.IsFalse(controller.Buffs.ContainsKey(pool[0].ID), "The first applied makes way.");
			CollectionAssert.AreEqual(new[] { pool[0].ID }, removedBuffs,
				"It leaves through Remove: the remove event (and so the strip, the triggers, the reconcile and the save) sees it go.");

			controller.ApplyAuthoritative(incoming, ApplyTick);
			Assert.AreEqual(NpcStorageCaps.MaxBuffs, controller.PoolCount(false));
			Assert.IsTrue(controller.Buffs.ContainsKey(incoming.ID));
		}

		[Test]
		public void PoolWithRoom_RemovesNothing()
		{
			BuffController controller = MakeController("Room", new NpcProbe());
			FillPool(controller, "Room", NpcStorageCaps.MaxBuffs - 1, isDebuff: false);

			Assert.IsTrue(controller.TryMakeRoomInPool(MakeTemplate("Room_Incoming", 30f), ApplyTick));
			Assert.IsEmpty(removedBuffs);
		}

		[Test]
		public void Refresh_CountsAsTheNewestApplication()
		{
			BuffController controller = MakeController("Refresh", new NpcProbe());
			ProbeBuff[] pool = FillPool(controller, "Refresh", NpcStorageCaps.MaxBuffs, isDebuff: false);

			// Re-applied: a refresh, not a new buff. It takes no new slot and is now the newest.
			controller.ApplyAuthoritative(pool[0], ApplyTick + 30u);
			Assert.AreEqual(NpcStorageCaps.MaxBuffs, controller.PoolCount(false), "A refresh takes no slot.");

			Assert.IsTrue(controller.TryMakeRoomInPool(MakeTemplate("Refresh_Incoming", 30f), ApplyTick + 30u));
			Assert.IsTrue(controller.Buffs.ContainsKey(pool[0].ID), "The refreshed buff is the newest, so it stays.");
			CollectionAssert.AreEqual(new[] { pool[1].ID }, removedBuffs, "The next oldest goes instead.");
		}

		[Test]
		public void NewStack_CountsAsTheNewestApplication()
		{
			BuffController controller = MakeController("Stack", new NpcProbe());
			ProbeBuff stacking = MakeTemplate("Stack_00", 30f);
			stacking.MaxStacks = 3;
			controller.ApplyAuthoritative(stacking, ApplyTick);
			ProbeBuff[] rest = FillPool(controller, "Stack_Rest", NpcStorageCaps.MaxBuffs - 1, isDebuff: false);

			controller.ApplyAuthoritative(stacking, ApplyTick);
			Assert.AreEqual(1, controller.Buffs[stacking.ID].Stacks, "A second application stacked.");
			Assert.AreEqual(NpcStorageCaps.MaxBuffs, controller.PoolCount(false), "A stack takes no slot.");

			Assert.IsTrue(controller.TryMakeRoomInPool(MakeTemplate("Stack_Incoming", 30f), ApplyTick));
			Assert.IsTrue(controller.Buffs.ContainsKey(stacking.ID));
			CollectionAssert.AreEqual(new[] { rest[0].ID }, removedBuffs);
		}

		[Test]
		public void BuffsAndDebuffs_AreSeparatePools()
		{
			BuffController controller = MakeController("Pools", new NpcProbe());
			// Debuffs first, so every debuff is older than every buff.
			ProbeBuff[] debuffs = FillPool(controller, "Pools_Debuff", NpcStorageCaps.MaxDebuffs, isDebuff: true);
			ProbeBuff[] buffs = FillPool(controller, "Pools_Buff", NpcStorageCaps.MaxBuffs, isDebuff: false);
			Assert.AreEqual(NpcStorageCaps.MaxBuffs + NpcStorageCaps.MaxDebuffs, controller.Buffs.Count);

			Assert.IsTrue(controller.TryMakeRoomInPool(MakeTemplate("Pools_NewBuff", 30f), ApplyTick));
			CollectionAssert.AreEqual(new[] { buffs[0].ID }, removedBuffs, "A buff only ever pushes out a buff...");
			Assert.IsEmpty(removedDebuffs, "...never one of the (older) debuffs.");

			ProbeBuff newDebuff = MakeTemplate("Pools_NewDebuff", 30f);
			newDebuff.IsDebuff = true;
			Assert.IsTrue(controller.TryMakeRoomInPool(newDebuff, ApplyTick));
			CollectionAssert.AreEqual(new[] { debuffs[0].ID }, removedDebuffs, "A debuff only ever pushes out a debuff.");
			Assert.AreEqual(1, removedBuffs.Count, "The NPC's own buffs are untouched by it.");
		}

		[Test]
		public void LeastTimeLeft_ReplacesTheShortest_OrIsRefused()
		{
			BuffController controller = MakeController("Least", new NpcProbe());
			ProbeBuff[] pool = new ProbeBuff[NpcStorageCaps.MaxDebuffs];
			for (int i = 0; i < pool.Length; ++i)
			{
				// The first applied lasts long; the one closest to running out is in the middle.
				pool[i] = MakeTemplate($"Least_{i:00}", i == 7 ? 5f : 60f);
				pool[i].IsDebuff = true;
				controller.ApplyAuthoritative(pool[i], ApplyTick);
			}

			ProbeBuff tooShort = MakeTemplate("Least_TooShort", 3f);
			tooShort.IsDebuff = true;
			tooShort.ReplaceLeastTimeLeft = true;
			Assert.IsFalse(controller.TryMakeRoomInPool(tooShort, ApplyTick), "It would not outlast the shortest: refused.");
			Assert.IsEmpty(removedDebuffs, "A refusal removes nothing.");
			Assert.AreEqual(NpcStorageCaps.MaxDebuffs, controller.PoolCount(true));

			ProbeBuff outlasting = MakeTemplate("Least_Outlasting", 20f);
			outlasting.IsDebuff = true;
			outlasting.ReplaceLeastTimeLeft = true;
			Assert.IsTrue(controller.TryMakeRoomInPool(outlasting, ApplyTick));
			CollectionAssert.AreEqual(new[] { pool[7].ID }, removedDebuffs, "The one with the least time left goes, not the first applied.");

			// The same incoming without the toggle takes the first applied.
			ProbeBuff fifo = MakeTemplate("Least_Fifo", 20f);
			fifo.IsDebuff = true;
			controller.ApplyAuthoritative(outlasting, ApplyTick);
			Assert.IsTrue(controller.TryMakeRoomInPool(fifo, ApplyTick));
			Assert.AreEqual(pool[0].ID, removedDebuffs[1]);
		}

		// ── Helpers ──────────────────────────────────────────────────────────────────

		private static List<BuffPoolEntry> Pool(int count)
		{
			List<BuffPoolEntry> pool = new List<BuffPoolEntry>();
			for (int i = 0; i < count; ++i)
			{
				pool.Add(new BuffPoolEntry(i + 1, (ulong)(i + 1), ApplyTick + 30u));
			}
			return pool;
		}

		private ProbeBuff[] FillPool(BuffController controller, string prefix, int count, bool isDebuff)
		{
			ProbeBuff[] pool = new ProbeBuff[count];
			for (int i = 0; i < count; ++i)
			{
				pool[i] = MakeTemplate($"{prefix}_{i:00}", 30f);
				pool[i].IsDebuff = isDebuff;
				controller.ApplyAuthoritative(pool[i], ApplyTick);
			}
			return pool;
		}

		private ProbeBuff MakeTemplate(string name, float duration)
		{
			ProbeBuff template = ScriptableObject.CreateInstance<ProbeBuff>();
			template.name = "BuffPoolCap_" + name;
			template.Duration = duration;
			template.TickRate = 1f;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		/// <summary>An unspawned controller on the given character, ticking at 30 Hz from <see cref="ApplyTick"/>.</summary>
		private BuffController MakeController(string name, ICharacter character)
		{
			GameObject go = new GameObject("BuffPoolCap_" + name);
			gameObjects.Add(go);

			BuffController controller = go.AddComponent<BuffController>();
			typeof(BuffController).GetField("tickDelta", Private).SetValue(controller, TickDelta30);
			typeof(BuffController).GetField("lastReplicateTick", Private).SetValue(controller, ApplyTick);
			typeof(BuffController).GetField("hasSeenFirstReplicate", Private).SetValue(controller, true);
			controller.InitializeOnce(character);
			return controller;
		}

		/// <summary>A template with no effects and no FX.</summary>
		private sealed class ProbeBuff : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public override void OnApplyStack(Buff buff, ICharacter target) { }
			public override void OnRemoveStack(Buff buff, ICharacter target) { }
			public override GameObject OnApplyFX(Buff buff, ICharacter target) => null;
			public override void OnRemoveFX(GameObject fxInstance, ICharacter target) { }
		}

		/// <summary>A minimal character; on its own not a player, so what the caps apply to.</summary>
		private class ProbeCharacter : ICharacter
		{
			public long ID { get; set; } = 1;
			public string Name => "BuffPoolCapProbe";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Connection Owner => null;
			public NetworkSystemObject NetworkObject => null;
			public NetworkSystem NetworkSystem => null;
			public HashSet<Connection> Observers { get; } = new HashSet<Connection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}

		/// <summary>A character that is not a player.</summary>
		private sealed class NpcProbe : ProbeCharacter { }

		/// <summary>A player: never capped.</summary>
		private sealed class PlayerProbe : ProbeCharacter, IPlayerCharacter
		{
			public string CharacterName { get; set; }
			public string CharacterNameLower { get; set; }
			public long WorldServerID { get; set; }
			public string Account { get; set; }
			public long Version { get; set; }
			public DateTime TimeCreated { get; set; }
			public AccessLevel AccessLevel { get; set; }
			public string TeleporterName { get; set; }
			public int RaceID { get; set; }
			public RaceTemplate RaceTemplate => null;
			public string RaceName => null;
			public int ModelIndex { get; set; }
			public CharacterGender Gender { get; set; }
			public string BindScene { get; set; }
			public Vector3 BindPosition { get; set; }
			public string SceneName { get; set; }
			public long SceneHandle { get; set; }
			public long InstanceID { get; set; }
			public string InstanceSceneName { get; set; }
			public long InstanceSceneHandle { get; set; }
			public Vector3 InstancePosition { get; set; }
			public Quaternion InstanceRotation { get; set; }
			public Vector3 LastWorldPosition { get; set; }
			public Quaternion LastWorldRotation { get; set; }
			public bool IsInInstance() => false;
			public string CurrentSceneName() => null;
			public bool IsLoaded() => true;
			public KinematicCharacterMotor Motor => null;
			public KCCController CharacterController => null;
			public KCCPlayer KCCPlayer => null;
			public void Teleport(string teleporterName) { }
		}
	}
}
