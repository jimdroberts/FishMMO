using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Connection;
using FishNet.Managing.Predicting;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using BuffDue = FishMMO.Buffs.BuffDue;
using BuffDueSystem = FishMMO.Buffs.BuffDueSystem;
using BuffTimerSet = FishMMO.Buffs.BuffTimerSet;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The buff controller's sleep on the server's batched player step (<see cref="PlayerStateWake"/>): a controller that is
	/// not called on the ticks its proof covers ends every tick with exactly the buffs, timers, flags, effects, events and
	/// replicate tick of one called on every tick, under random changes from every mutation path; every one of those paths
	/// wakes it, and a read does not; it sleeps only when the skipped step would write nothing; and the buff volume
	/// controller sleeps only with no volume to test and wakes when one registers.
	/// </summary>
	/// <remarks>
	/// The prediction controller's loop is played by <see cref="Harness"/>: the player's <see cref="PlayerStep"/> marked
	/// before the step, a sleeping controller skipped (<see cref="PlayerStateWake.Sleeps"/>), the hand-off asked first, the
	/// player-state stage (<see cref="BuffDueSystem"/>) run after the step, and the end-of-tick hook
	/// (<see cref="BuffController.TrySleep"/>, which <c>OnServerTick</c> calls) last. The reference controller has no entity
	/// and no sleep handle and runs <see cref="BuffController.OnReplicate"/> on every tick.
	/// </remarks>
	[TestFixture]
	public class BuffSleepWakeTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
		private const float TickDelta30 = 1f / 30f;
		private const ReplicateState Live = ReplicateState.Ticked | ReplicateState.Created;

		private static readonly FieldInfo LastReplicateTickField = typeof(BuffController).GetField("lastReplicateTick", Private);
		private static readonly FieldInfo AnnouncementsPendingField = typeof(BuffController).GetField("announcementsPending", Private);

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<ScriptableObject> templates = new List<ScriptableObject>();
		private Action<IBuffController, Buff, uint> savedOnBuffTick;
		private Action<IBuffController, Buff> savedOnAdd, savedOnRemove, savedOnAddDebuff, savedOnRemoveDebuff;

		/// <summary>The tick the test is stepping, read by the recording template and the event recorder.</summary>
		private static uint clock;

		/// <summary>(character, template, tick) of every periodic effect fired.</summary>
		private static readonly List<(ICharacter Target, int Template, uint Tick)> fired = new List<(ICharacter, int, uint)>();

		/// <summary>(controller, "add"/"remove", template, tick) of every add and remove event.</summary>
		private static readonly List<(IBuffController Owner, string Kind, int Template, uint Tick)> events =
			new List<(IBuffController, string, int, uint)>();

		[SetUp]
		public void SetUp()
		{
			// A listener to the per-tick event makes every tick a full step (and forbids sleep); these tests are about sleep.
			savedOnBuffTick = IBuffController.OnBuffTick;
			IBuffController.OnBuffTick = null;
			savedOnAdd = IBuffController.OnAddBuff;
			savedOnRemove = IBuffController.OnRemoveBuff;
			savedOnAddDebuff = IBuffController.OnAddDebuff;
			savedOnRemoveDebuff = IBuffController.OnRemoveDebuff;
			IBuffController.OnAddBuff = (owner, buff) => events.Add((owner, "add", buff.Template.ID, clock));
			IBuffController.OnRemoveBuff = (owner, buff) => events.Add((owner, "remove", buff.Template.ID, clock));
			IBuffController.OnAddDebuff = (owner, buff) => events.Add((owner, "add", buff.Template.ID, clock));
			IBuffController.OnRemoveDebuff = (owner, buff) => events.Add((owner, "remove", buff.Template.ID, clock));
		}

		[TearDown]
		public void TearDown()
		{
			IBuffController.OnBuffTick = savedOnBuffTick;
			IBuffController.OnAddBuff = savedOnAdd;
			IBuffController.OnRemoveBuff = savedOnRemove;
			IBuffController.OnAddDebuff = savedOnAddDebuff;
			IBuffController.OnRemoveDebuff = savedOnRemoveDebuff;
			fired.Clear();
			events.Clear();
			for (int i = 0; i < gameObjects.Count; ++i)
			{
				if (gameObjects[i] != null)
				{
					Object.DestroyImmediate(gameObjects[i]);
				}
			}
			gameObjects.Clear();
			for (int i = 0; i < templates.Count; ++i)
			{
				if (templates[i] is BaseBuffTemplate buffTemplate)
				{
					buffTemplate.RemoveFromCache();
				}
				Object.DestroyImmediate(templates[i]);
			}
			templates.Clear();
		}

		[TestCase(1, 1000u)]
		[TestCase(2, uint.MaxValue - 4100u)]
		[TestCase(3, 0x7FFFFE00u)]
		public void ASleepingController_EndsEveryTick_AsOneCalledEveryTick(int seed, uint start)
		{
			var random = new System.Random(seed);
			BaseBuffTemplate[] kinds =
			{
				MakeTemplate("Ticking", duration: 3f, tickRate: 0.5f, maxStacks: 3u),
				MakeTemplate("Plain", duration: 2f, tickRate: 0f, maxStacks: 0u),
				MakeTemplate("Slow", duration: 9f, tickRate: 2f, maxStacks: 0u),
				MakeTemplate("Forever", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true),
				MakeTemplate("Aura", duration: 0f, tickRate: 1f, maxStacks: 2u, permanent: true),
				MakeTemplate("Long", duration: 40f, tickRate: 0f, maxStacks: 0u),
			};
			var referenceCharacter = new StubCharacter();
			var stagedCharacter = new StubCharacter();
			BuffController reference = MakeController("Reference", referenceCharacter, start);
			BuffController staged = MakeController("Staged", stagedCharacter, start);
			var harness = new Harness(staged);
			foreach (BuffController controller in new[] { reference, staged })
			{
				controller.ApplyAuthoritative(kinds[3], start);
				controller.ApplyAuthoritative(kinds[5], start);
			}

			int skipped = 0;
			int called = 0;
			int changes = 0;
			var kindsSeen = new HashSet<int>();
			uint tick = start;
			for (int n = 0; n < 4000; n++)
			{
				tick++;
				clock = tick;
				harness.MarkBatched(tick);

				// The reference: what the prediction controller runs on every live step.
				CharacterReplicateData referenceInput = Input(tick);
				reference.OnReplicate(ref referenceInput, Live, Channel.Unreliable);

				if (harness.Step(tick))
				{
					called++;
				}
				else
				{
					skipped++;
				}
				harness.RunStage(tick);

				// Pass B and the other players' steps: a change from outside, made to both alike.
				if (random.Next(30) == 0)
				{
					kindsSeen.Add(Change(random, kinds, tick, reference, staged));
					changes++;
				}
				staged.TrySleep();
				harness.EndStep();

				// Between ticks (a message, a save, an admin): a change made after the sleep was decided.
				if (random.Next(45) == 0)
				{
					kindsSeen.Add(Change(random, kinds, tick, reference, staged));
					changes++;
				}

				AssertSame(reference, staged, tick);
			}

			CollectionAssert.AreEqual(Fired(referenceCharacter), Fired(stagedCharacter), "every periodic effect on the same tick");
			CollectionAssert.AreEqual(Events(reference), Events(staged), "every add and remove event on the same tick");
			LogAssert.IsTrue(Fired(referenceCharacter).Count > 20, $"effects fired ({Fired(referenceCharacter).Count})");
			LogAssert.IsTrue(skipped > 1500, $"most quiet ticks were slept through ({skipped} skipped, {called} called)");
			LogAssert.IsTrue(called > 100, $"due ticks and woken ticks were called ({called})");
			LogAssert.IsTrue(harness.System.Proved > 20, $"the stage proved the rows written after due steps ({harness.System.Proved})");
			LogAssert.IsTrue(changes > 100 && kindsSeen.Count == ChangeKinds, $"every kind of change ran ({kindsSeen.Count} kinds, {changes} changes)");
		}

		[Test]
		public void EveryMutationPath_WakesASleepingController_AndAReadDoesNot()
		{
			BaseBuffTemplate forever = MakeTemplate("WakeForever", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true);
			BaseBuffTemplate shield = MakeTemplate("WakeShield", duration: 60f, tickRate: 0f, maxStacks: 3u);
			BaseBuffTemplate other = MakeTemplate("WakeOther", duration: 30f, tickRate: 0f, maxStacks: 0u);
			const uint start = 5000u;
			BuffController controller = MakeController("Wake", new StubCharacter(), start);
			var harness = new Harness(controller);
			controller.ApplyAuthoritative(forever, start);
			controller.ApplyAuthoritative(shield, start);
			uint tick = start;

			var paths = new List<(string Name, Action Change)>
			{
				("apply a new buff", () => controller.ApplyAuthoritative(other, tick)),
				("renew a held buff", () => controller.ApplyAuthoritative(shield, tick)),
				("apply a predicted buff", () => controller.Apply(other, new PredictionTick(tick))),
				("apply through the template seam", () => controller.ApplyTemplate(other, new PredictionTick(tick))),
				("apply a built buff", () => controller.Apply(new Buff(other.ID, tick + 300u, TimeManager.UNSET_TICK, TickDelta30, 0, 0))),
				("remove a buff", () => controller.Remove(shield.ID)),
				("remove a random buff", () => controller.RemoveRandom(new DeterministicRNG(7), includeBuffs: true, includeDebuffs: true)),
				("remove all", () => controller.RemoveAll()),
				("dismiss by the player", () => controller.TryDismissByPlayer(shield.ID)),
				("hand out the dictionary", () => { SortedDictionary<int, Buff> handed = controller.Buffs; }),
				("write a held buff's expiry", () => Held(controller, shield.ID).ExpiryTick = tick + 9u),
				("write a held buff's next tick", () => Held(controller, shield.ID).NextTickTick = tick + 9u),
				("renew a held buff from outside", () => Held(controller, shield.ID).ResetDuration(tick, TickDelta30)),
				("restore from a reconcile", () => controller.RestoreFromReconcile(Array.Empty<BuffReconcileEntry>(), tick)),
				("restore from the database", () => controller.RestoreBuff(other.ID, 5f, 1f, 0, 0, tick, TickDelta30)),
				("spend a charge", () => controller.MarkBuffStateDirty()),
				("reset for the pool", () => controller.ResetState(true)),
			};

			foreach ((string name, Action change) in paths)
			{
				// Back to a sleeping state with both buffs held.
				if (Held(controller, forever.ID) == null)
				{
					controller.ApplyAuthoritative(forever, tick);
				}
				if (Held(controller, shield.ID) == null)
				{
					controller.ApplyAuthoritative(shield, tick);
				}
				if (Held(controller, other.ID) != null)
				{
					controller.Remove(other.ID);
				}
				tick = SleepAgain(controller, harness, tick);
				LogAssert.IsTrue(controller.IsSleeping && harness.IsAsleep, $"{name}: asleep before the change");

				// Reads: none of them wakes it.
				BuffController.ReadBuffs(controller);
				controller.HasBuff(shield.ID);
				controller.GetBuffsInOrder(out List<int> _, out List<Buff> _);
				controller.CreateReconcileSnapshot();
				controller.CaptureBuffs(tick, TickDelta30, (id, remaining, next, stacks, count) => { });
				controller.GetCurrentDomainTick();
				LogAssert.IsTrue(controller.IsSleeping && harness.IsAsleep, $"{name}: a read leaves it asleep");

				change();
				LogAssert.IsFalse(controller.IsSleeping, $"{name}: the controller knows it is awake");
				LogAssert.IsFalse(harness.IsAsleep, $"{name}: the prediction controller calls it on the next batched step");

				if (name == "reset for the pool")
				{
					break;
				}
			}
		}

		[Test]
		public void AHitThatSpendsNothing_LeavesTheBuffStepAsleep_AndOneThatSpendsWakesIt()
		{
			BaseBuffTemplate forever = MakeTemplate("HitForever", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true);
			DamageNegationBuffTemplate shield = MakeShield("HitShield", 100, duration: 60f);
			const uint start = 4000u;
			var character = new StubCharacter();
			BuffController controller = MakeController("Hit", character, start);
			character.Behaviour = controller;
			var harness = new Harness(controller);
			controller.ApplyAuthoritative(forever, start);
			uint tick = SleepAgain(controller, harness, start);

			LogAssert.AreEqual(25, DamageMitigation.Negate(character, null, 25, mutate: true), "nothing stops it");
			LogAssert.IsFalse(DamageMitigation.TryDeflect(character, Vector3.forward, Vector3.back, true, out Vector3 _));
			LogAssert.IsFalse(DamageMitigation.TryBlockAtVolume(character, Vector3.zero, true));
			DamageMitigation.CollectShieldVolumes(character, new List<ShieldVolume>());
			LogAssert.IsTrue(controller.IsSleeping && harness.IsAsleep, "a hit that changes no buff wakes nothing");

			controller.ApplyAuthoritative(shield, tick);
			SleepAgain(controller, harness, tick);
			LogAssert.AreEqual(0, DamageMitigation.Negate(character, null, 25, mutate: false));
			LogAssert.IsTrue(controller.IsSleeping && harness.IsAsleep, "asking what a shield would take wakes nothing");
			LogAssert.AreEqual(0, DamageMitigation.Negate(character, null, 25, mutate: true));
			LogAssert.IsFalse(controller.IsSleeping || harness.IsAsleep, "a shield spent is a change");
			LogAssert.AreEqual(75, Held(controller, shield.ID).RemainingCharges);
		}

		/// <summary>
		/// Buffs applied, stacked, renewed, dispelled and expired while the character is hit: a step that sleeps through the hits
		/// against one called every tick whose set is handed out on every hit, as a hit used to do.
		/// </summary>
		[TestCase(11, 2000u)]
		[TestCase(12, uint.MaxValue - 2500u)]
		public void HitsDuringLongSequences_TakeTheSameFromTheSameShields_AsWithEveryHitWaking(int seed, uint start)
		{
			var random = new System.Random(seed);
			BaseBuffTemplate[] kinds =
			{
				MakeTemplate("HitsTicking", duration: 3f, tickRate: 0.5f, maxStacks: 3u),
				MakeTemplate("HitsPlain", duration: 2f, tickRate: 0f, maxStacks: 0u),
				MakeTemplate("HitsAura", duration: 0f, tickRate: 1f, maxStacks: 2u, permanent: true),
				MakeShield("HitsStacking", 60, duration: 6f, maxStacks: 3u),
				MakeShield("HitsSmall", 15, duration: 4f),
				MakeShield("HitsReduce", 30, duration: 2f, mode: DamageNegationMode.Reduce),
			};
			var referenceCharacter = new StubCharacter();
			var stagedCharacter = new StubCharacter();
			BuffController reference = MakeController("HitsReference", referenceCharacter, start);
			BuffController staged = MakeController("HitsStaged", stagedCharacter, start);
			referenceCharacter.Behaviour = reference;
			stagedCharacter.Behaviour = staged;
			var harness = new Harness(staged);

			int skipped = 0;
			int hits = 0;
			int stopped = 0;
			int sleptThrough = 0;
			uint tick = start;
			for (int n = 0; n < 4000; n++)
			{
				tick++;
				clock = tick;
				harness.MarkBatched(tick);
				CharacterReplicateData input = Input(tick);
				reference.OnReplicate(ref input, Live, Channel.Unreliable);
				if (!harness.Step(tick))
				{
					skipped++;
				}
				harness.RunStage(tick);
				if (random.Next(14) == 0)
				{
					Change(random, kinds, tick, reference, staged);
				}
				staged.TrySleep();
				harness.EndStep();

				if (random.Next(5) == 0)
				{
					int amount = random.Next(1, 40);
					bool asleep = harness.IsAsleep;
					SortedDictionary<int, Buff> handed = reference.Buffs;
					int expected = DamageMitigation.Negate(referenceCharacter, null, amount, mutate: true);
					LogAssert.AreEqual(expected, DamageMitigation.Negate(stagedCharacter, null, amount, mutate: true), $"tick {tick}: what the hit leaves");
					hits++;
					stopped += expected < amount ? 1 : 0;
					sleptThrough += asleep && harness.IsAsleep ? 1 : 0;
				}
				AssertSame(reference, staged, tick);
			}

			CollectionAssert.AreEqual(Fired(referenceCharacter), Fired(stagedCharacter), "every periodic effect on the same tick");
			CollectionAssert.AreEqual(Events(reference), Events(staged), "every add and remove event on the same tick");
			LogAssert.IsTrue(hits > 500 && stopped > 40, $"shields took part ({hits} hits, {stopped} stopped in part)");
			LogAssert.IsTrue(skipped > 500 && sleptThrough > 50, $"steps were slept through ({skipped}), hits too ({sleptThrough})");
		}

		[Test]
		public void ItSleeps_OnlyWhenTheSkippedStepWouldWriteNothing()
		{
			BaseBuffTemplate forever = MakeTemplate("OnlyForever", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true);
			const uint start = 800u;
			BuffController controller = MakeController("Only", new StubCharacter(), start);
			var harness = new Harness(controller);
			controller.ApplyAuthoritative(forever, start);
			uint tick = SleepAgain(controller, harness, start);
			LogAssert.IsTrue(harness.IsAsleep, "a quiet player sleeps");
			LogAssert.AreEqual(PlayerStateWake.NoDueTick, harness.Until, "with no timer, until woken");

			// A listener to the per-tick event hears every step.
			controller.MarkBuffStateDirty();
			IBuffController.OnBuffTick = (owner, buff, at) => { };
			tick = StepOnce(controller, harness, tick);
			LogAssert.IsFalse(harness.IsAsleep, "a listener keeps it awake");
			IBuffController.OnBuffTick = null;

			// Announcements owed are told by a step.
			tick = StepOnce(controller, harness, tick);
			LogAssert.IsTrue(harness.IsAsleep);
			controller.MarkBuffStateDirty();
			AnnouncementsPendingField.SetValue(controller, true);
			controller.TrySleep();
			LogAssert.IsFalse(harness.IsAsleep, "announcements owed keep it awake");
			AnnouncementsPendingField.SetValue(controller, false);

			// Before the first replicate the step translates earlier buffs. (One that has not had it has not slept either.)
			LastReplicateTickField.SetValue(controller, TimeManager.UNSET_TICK);
			typeof(BuffController).GetField("slept", Private).SetValue(controller, false);
			controller.TrySleep();
			LogAssert.IsFalse(harness.IsAsleep, "no replicate yet, no sleep");
			LastReplicateTickField.SetValue(controller, tick);

			// A buff whose bookkeeping is not in place (restored with another tick length): not asleep over it; the next
			// step writes it, and only then does it sleep.
			BaseBuffTemplate odd = MakeTemplate("OnlyOdd", 60f, 0f, 0u);
			controller.RestoreBuff(odd.ID, 30f, 0f, 0, 0, tick, 0.05f);
			controller.TrySleep();
			LogAssert.IsFalse(harness.IsAsleep, "a buff that a quiet step would still write to keeps it awake");
			// The step that writes it raises the change count after its rows, so the proof may take one more quiet step.
			var trace = new System.Text.StringBuilder();
			for (int i = 0; i < 4 && !harness.IsAsleep; i++)
			{
				tick = StepOnce(controller, harness, tick);
				trace.Append(Describe(controller, harness, tick)).Append(" | ");
			}
			LogAssert.IsTrue(harness.IsAsleep, "once the step has written it, it sleeps: " + trace);
			LogAssert.IsTrue(controller.HasBuff(odd.ID), "the restored buff is still held");

			// An NPC (no PlayerStep on its entity) never sleeps: it steps from its own schedule.
			BuffController npc = MakeController("OnlyNpc", new StubCharacter(), start);
			var npcHarness = new Harness(npc, withPlayerStep: false);
			npc.ApplyAuthoritative(forever, start);
			StepOnce(npc, npcHarness, start);
			StepOnce(npc, npcHarness, start + 1u);
			LogAssert.IsFalse(npcHarness.IsAsleep, "an NPC is not put to sleep");
		}

		[Test]
		public void AWokenController_StampsFromTheLastBatchedTick_AsIfItHadBeenCalled()
		{
			BaseBuffTemplate forever = MakeTemplate("CatchForever", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true);
			BaseBuffTemplate late = MakeTemplate("CatchLate", duration: 4f, tickRate: 1f, maxStacks: 0u);
			const uint start = 200u;
			BuffController reference = MakeController("CatchReference", new StubCharacter(), start);
			BuffController staged = MakeController("CatchStaged", new StubCharacter(), start);
			var harness = new Harness(staged);
			reference.ApplyAuthoritative(forever, start);
			staged.ApplyAuthoritative(forever, start);
			uint tick = SleepAgain(staged, harness, start);
			for (uint t = start + 1u; t <= tick; t++)
			{
				CharacterReplicateData input = Input(t);
				reference.OnReplicate(ref input, Live, Channel.Unreliable);
			}

			int skipped = 0;
			for (int i = 0; i < 50; i++)
			{
				tick++;
				harness.MarkBatched(tick);
				CharacterReplicateData input = Input(tick);
				reference.OnReplicate(ref input, Live, Channel.Unreliable);
				if (!harness.Step(tick))
				{
					skipped++;
				}
				harness.RunStage(tick);
				staged.TrySleep();
				harness.EndStep();
			}
			LogAssert.AreEqual(50, skipped, "asleep the whole time");
			LogAssert.AreEqual(reference.GetCurrentDomainTick(), staged.GetCurrentDomainTick(), "the latched tick is the last batched step's");

			// A buff applied from outside (another player's hit) is stamped from that tick on both.
			reference.ApplyAuthoritative(late, 1u);
			staged.ApplyAuthoritative(late, 1u);
			LogAssert.AreEqual(Held(reference, late.ID).ExpiryTick, Held(staged, late.ID).ExpiryTick, "the same expiry");
			LogAssert.AreEqual(Held(reference, late.ID).NextTickTick, Held(staged, late.ID).NextTickTick, "the same first tick");
			LogAssert.IsFalse(harness.IsAsleep, "and the apply woke it");
		}

		[Test]
		public void TheLapseThreshold_IsTheFirstTickTheRenewalRuleCanAnswerTrue()
		{
			var random = new System.Random(31);
			const uint margin = 4u;
			for (int i = 0; i < 100000; i++)
			{
				uint around = (uint)random.Next() * 2u + (uint)random.Next(2);
				uint observer = random.Next(10) == 0 ? TimeManager.UNSET_TICK : around + (uint)random.Next(-200, 200);
				uint server = random.Next(10) == 0 ? TimeManager.UNSET_TICK : observer + (uint)random.Next(-20, 200);
				bool can = BuffController.ObservedLapseFromTick(server, observer, margin, out uint from);
				string at = $"server {server} observer {observer}";
				for (int probe = 0; probe < 8; probe++)
				{
					uint tick = around + (uint)random.Next(-400, 400);
					if (tick == TimeManager.UNSET_TICK)
					{
						continue;
					}
					bool rule = BuffController.ObservedRenewalNeedsPush(tick, server, observer, margin);
					if (!can)
					{
						LogAssert.IsFalse(rule, $"never: tick {tick} {at}");
					}
					else if ((int)(tick - from) < 0)
					{
						LogAssert.IsFalse(rule, $"before the threshold {from}: tick {tick} {at}");
					}
				}
				if (can && from != TimeManager.UNSET_TICK && (server == TimeManager.UNSET_TICK || (int)(from - server) < 0))
				{
					LogAssert.IsTrue(BuffController.ObservedRenewalNeedsPush(from, server, observer, margin), $"the threshold itself fires: {at}");
				}
			}
		}

		[Test]
		public void TheVolumeController_SleepsOnlyWithNoVolumeToTest_AndAVolumeWakesIt()
		{
			GameObject go = new GameObject("BuffSleepWake_Volume");
			gameObjects.Add(go);
			BuffVolumeController volumes = go.AddComponent<BuffVolumeController>();
			volumes.InitializeOnce(new VolumeCharacter(go));
			uint[] until = new uint[1];
			byte[] inputs = new byte[1];
			volumes.BindWake(new PlayerStateWake(until, inputs, 0));
			BuffVolumeRegistry.Clear();
			LogAssert.IsFalse(volumes.HandOffToStage(10u, true), "it never hands a step to the stage");

			CharacterReplicateData input = Input(10u);
			volumes.OnReplicate(ref input, Live, Channel.Unreliable);
			LogAssert.AreEqual(PlayerStateWake.NoDueTick, until[0], "no volume and nothing held: asleep until woken");
			LogAssert.IsTrue(volumes.IsListedAsSleeper);

			GameObject host = new GameObject("BuffSleepWake_VolumeHost");
			gameObjects.Add(host);
			host.AddComponent<BoxCollider>().size = Vector3.one * 10f;
			BuffVolume volume = host.AddComponent<BuffVolume>();
			// Registered by hand: edit mode does not run OnEnable on it.
			volume.Register();
			try
			{
				LogAssert.AreEqual(PlayerStateWake.Awake, until[0], "a volume registering wakes every sleeper");
				LogAssert.IsFalse(volumes.IsListedAsSleeper);

				input = Input(11u);
				volumes.OnReplicate(ref input, Live, Channel.Unreliable);
				LogAssert.AreEqual(PlayerStateWake.Awake, until[0], "with a volume in its scene it tests the position every step");
			}
			finally
			{
				volume.Unregister();
			}

			input = Input(12u);
			volumes.OnReplicate(ref input, Live, Channel.Unreliable);
			LogAssert.AreEqual(PlayerStateWake.NoDueTick, until[0], "the volume gone, it sleeps again");
			volumes.ResetState(true);
			LogAssert.AreEqual(PlayerStateWake.Awake, until[0], "a reset wakes it");
			BuffVolumeRegistry.Clear();
		}

		// ── The prediction controller's loop, played for one staged controller ─────────────────

		/// <summary>The staged controller's entity, sleep handle and player-state stage.</summary>
		private sealed class Harness
		{
			public readonly World World = new World();
			public readonly SystemScheduler Scheduler;
			public readonly BuffDueSystem System = new BuffDueSystem();
			public readonly Entity Entity;
			private readonly BuffController controller;
			private readonly uint[] until = new uint[1];
			private readonly byte[] inputs = new byte[1];
			private readonly bool withPlayerStep;

			public Harness(BuffController controller, bool withPlayerStep = true)
			{
				this.controller = controller;
				this.withPlayerStep = withPlayerStep;
				Scheduler = new SystemScheduler(World);
				Scheduler.Add(System);
				Entity = World.Create();
				World.Add(Entity, new BuffDue());
				World.Add(Entity, BuffTimerSet.Create());
				if (withPlayerStep)
				{
					World.Add(Entity, new PlayerStep());
				}
				controller.LinkEntity(new EntityLink(World, Entity));
				controller.BindWake(new PlayerStateWake(until, inputs, 0));
			}

			public bool IsAsleep => until[0] != PlayerStateWake.Awake;

			public uint Until => until[0];

			/// <summary>What the prediction controller writes before a batched step's controllers run.</summary>
			public void MarkBatched(uint tick)
			{
				if (!withPlayerStep)
				{
					return;
				}
				ref PlayerStep step = ref World.Get<PlayerStep>(Entity);
				step.ServerTick = tick;
				step.Tick = tick;
				step.Created = 1;
				step.Batched = 1;
				step.LastBatchedTick = tick;
				step.HasBatchedTick = 1;
			}

			/// <summary>The controller's turn in a batched step: false when it slept through it.</summary>
			public bool Step(uint tick)
			{
				if (withPlayerStep && PlayerStateWake.Sleeps(until[0], inputs[0], tick, 0))
				{
					return false;
				}
				if (!withPlayerStep || !controller.HandOffToStage(tick, true))
				{
					CharacterReplicateData input = Input(tick);
					controller.OnReplicate(ref input, Live, Channel.Unreliable);
				}
				return true;
			}

			public void RunStage(uint tick)
			{
				Scheduler.RunStage(PlayerStepRules.Stage, new TickContext(tick, 0d, TickDelta30, true));
			}

			public void EndStep()
			{
				if (withPlayerStep)
				{
					World.Get<PlayerStep>(Entity).Batched = 0;
				}
			}
		}

		/// <summary>One whole batched tick for <paramref name="controller"/> after <paramref name="tick"/>; returns the new tick.</summary>
		/// <summary>What decides a sleep, for a failure message.</summary>
		private static string Describe(BuffController controller, Harness harness, uint tick)
		{
			BuffDue due = harness.World.Get<BuffDue>(harness.Entity);
			BuffTimerSet timers = harness.World.Get<BuffTimerSet>(harness.Entity);
			object version = typeof(BuffController).GetProperty("DueVersion", Private)?.GetValue(controller);
			object delta = typeof(BuffController).GetField("tickDelta", Private)?.GetValue(controller);
			var rows = new System.Text.StringBuilder();
			for (int i = 0; i < timers.Count; i++)
			{
				rows.Append($"[{timers.Rows[i].TemplateId} e{timers.Rows[i].ExpiryTick} n{timers.Rows[i].NextTickTick} p{timers.Rows[i].Provable}]");
			}
			return $"t{tick} asleep={harness.IsAsleep} ver={version} delta={delta} due(v{due.Version} c{due.Count} ok{due.Valid} at{due.CheckedTick} " +
				$"quiet{due.QuietTicks} step{due.SettledStep} d{due.SettledTickDelta}) rows(v{timers.Version} c{timers.Count} ok{timers.Valid} " +
				$"held{timers.HeldStep} d{timers.HeldTickDelta} {rows})";
		}

		private static uint StepOnce(BuffController controller, Harness harness, uint tick)
		{
			tick++;
			clock = tick;
			harness.MarkBatched(tick);
			harness.Step(tick);
			harness.RunStage(tick);
			controller.TrySleep();
			harness.EndStep();
			return tick;
		}

		/// <summary>Steps until the controller sleeps (a few ticks at most); returns the last tick stepped.</summary>
		private static uint SleepAgain(BuffController controller, Harness harness, uint tick)
		{
			for (int i = 0; i < 4 && !harness.IsAsleep; i++)
			{
				tick = StepOnce(controller, harness, tick);
			}
			LogAssert.IsTrue(harness.IsAsleep, "the controller goes to sleep within a few quiet ticks");
			return tick;
		}

		private static CharacterReplicateData Input(uint tick)
		{
			CharacterReplicateData input = default;
			input.SetTick(tick);
			return input;
		}

		/// <summary>How many kinds of change <see cref="Change"/> makes.</summary>
		private const int ChangeKinds = 12;

		/// <summary>One random change from outside the step, made to both controllers alike; returns its kind.</summary>
		private int Change(System.Random random, BaseBuffTemplate[] kinds, uint tick, BuffController reference, BuffController staged)
		{
			int kind = random.Next(ChangeKinds);
			BaseBuffTemplate template = kinds[random.Next(kinds.Length)];
			int offset = random.Next(-3, 120);
			bool unset = random.Next(5) == 0;
			bool flip = random.Next(2) == 0;
			float seconds = (float)random.NextDouble() * 4f;
			int seed = random.Next();
			foreach (BuffController controller in new[] { reference, staged })
			{
				Buff held = Held(controller, template.ID);
				switch (kind)
				{
					case 0:
						controller.ApplyAuthoritative(template, tick);
						break;
					case 1:
						controller.Remove(template.ID);
						break;
					case 2:
						if (held != null)
						{
							held.ExpiryTick = unset ? TimeManager.UNSET_TICK : tick + (uint)offset;
						}
						break;
					case 3:
						if (held != null)
						{
							held.NextTickTick = unset ? TimeManager.UNSET_TICK : tick + (uint)(offset / 2);
						}
						break;
					case 4:
						if (held != null)
						{
							if (flip)
							{
								held.ResetDuration(tick, TickDelta30);
							}
							else
							{
								held.ResetTickTime(tick, TickDelta30);
							}
						}
						break;
					case 5:
						controller.RestoreBuff(template.ID, seconds, seconds / 2f, 0, 0, tick, TickDelta30);
						break;
					case 6:
						if (flip)
						{
							controller.Buffs[template.ID] = new Buff(template.ID, tick + (uint)Math.Max(1, offset), tick + (uint)Math.Max(1, offset / 3), TickDelta30, 0, 0);
						}
						else
						{
							controller.Buffs.Remove(template.ID);
						}
						break;
					case 7:
						controller.MarkBuffStateDirty();
						break;
					case 8:
						if (flip)
						{
							controller.RemoveAll();
						}
						break;
					case 9:
						controller.Apply(template, new PredictionTick(tick));
						break;
					case 10:
						controller.RemoveRandom(new DeterministicRNG(seed), includeBuffs: true, includeDebuffs: true);
						break;
					default:
						// A reconcile restating the controller's own state with one timer moved.
						BuffReconcileEntry[] snapshot = controller.CreateReconcileSnapshot();
						if (snapshot != null && snapshot.Length > 0)
						{
							var entries = (BuffReconcileEntry[])snapshot.Clone();
							int index = seed % entries.Length;
							entries[index].ExpiryTick = unset ? TimeManager.UNSET_TICK : tick + (uint)Math.Max(1, offset);
							controller.RestoreFromReconcile(entries, tick);
						}
						break;
				}
			}
			return kind;
		}

		/// <summary>Both controllers hold the same buffs in the same state and latch the same replicate tick, read without waking either.</summary>
		private static void AssertSame(BuffController reference, BuffController staged, uint tick)
		{
			reference.GetBuffsInOrder(out List<int> keys, out List<Buff> values);
			staged.GetBuffsInOrder(out List<int> otherKeys, out List<Buff> otherValues);
			CollectionAssert.AreEqual(keys, otherKeys, $"tick {tick}: the same buffs");
			for (int i = 0; i < values.Count; i++)
			{
				Buff buff = values[i];
				Buff other = otherValues[i];
				string at = $"tick {tick} buff {keys[i]}";
				LogAssert.AreEqual(buff.ExpiryTick, other.ExpiryTick, at + " expiry");
				LogAssert.AreEqual(buff.NextTickTick, other.NextTickTick, at + " next tick");
				LogAssert.AreEqual(buff.Stacks, other.Stacks, at + " stacks");
				LogAssert.AreEqual(buff.TickCount, other.TickCount, at + " tick count");
				LogAssert.AreEqual(buff.CumulativeTickMultiplier, other.CumulativeTickMultiplier, at + " multiplier");
				LogAssert.AreEqual(buff.RemainingCharges, other.RemainingCharges, at + " charges");
				LogAssert.AreEqual(buff.IsReplaying, other.IsReplaying, at + " replay flag");
				LogAssert.AreEqual(buff.IsAuthoritative, other.IsAuthoritative, at + " authority flag");
				LogAssert.AreEqual(buff.RemainingSeconds(tick), other.RemainingSeconds(tick), at + " remaining seconds (tick length)");
			}
			LogAssert.AreEqual(reference.GetCurrentDomainTick(), staged.GetCurrentDomainTick(), $"tick {tick}: the latched replicate tick");
		}

		private static List<(int, uint)> Fired(ICharacter character)
		{
			var ticks = new List<(int, uint)>();
			foreach ((ICharacter target, int template, uint tick) in fired)
			{
				if (ReferenceEquals(target, character))
				{
					ticks.Add((template, tick));
				}
			}
			return ticks;
		}

		private static List<(string, int, uint)> Events(IBuffController owner)
		{
			var list = new List<(string, int, uint)>();
			foreach ((IBuffController who, string kind, int template, uint tick) in events)
			{
				if (ReferenceEquals(who, owner))
				{
					list.Add((kind, template, tick));
				}
			}
			return list;
		}

		/// <summary>The buff of <paramref name="templateID"/>, read without handing the dictionary out; null when none.</summary>
		private static Buff Held(BuffController controller, int templateID)
		{
			controller.GetBuffsInOrder(out List<int> keys, out List<Buff> values);
			int index = keys.IndexOf(templateID);
			return index < 0 ? null : values[index];
		}

		private RecordingBuff MakeTemplate(string name, float duration, float tickRate, uint maxStacks, bool permanent = false)
		{
			RecordingBuff template = ScriptableObject.CreateInstance<RecordingBuff>();
			template.name = "BuffSleepWake_" + name;
			template.Duration = duration;
			template.TickRate = tickRate;
			template.MaxStacks = maxStacks;
			template.IsPermanent = permanent;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		/// <summary>A shield that works from every side: no transform is needed to ask it.</summary>
		private DamageNegationBuffTemplate MakeShield(string name, int amount, float duration, uint maxStacks = 0u,
			DamageNegationMode mode = DamageNegationMode.Absorb)
		{
			DamageNegationBuffTemplate shield = ScriptableObject.CreateInstance<DamageNegationBuffTemplate>();
			shield.name = "BuffSleepWake_" + name;
			shield.Mode = mode;
			shield.Amount = amount;
			shield.RequiresFacing = false;
			shield.Duration = duration;
			shield.MaxStacks = maxStacks;
			shield.AddToCache(shield.name);
			templates.Add(shield);
			return shield;
		}

		/// <summary>An unspawned controller on <paramref name="character"/>, ticking at 30 Hz, its replicate tick latched at <paramref name="tick"/>.</summary>
		private BuffController MakeController(string name, ICharacter character, uint tick)
		{
			GameObject go = new GameObject("BuffSleepWake_" + name);
			gameObjects.Add(go);
			BuffController controller = go.AddComponent<BuffController>();
			typeof(BuffController).GetField("tickDelta", Private).SetValue(controller, TickDelta30);
			LastReplicateTickField.SetValue(controller, tick);
			typeof(BuffController).GetField("hasSeenFirstReplicate", Private).SetValue(controller, true);
			controller.InitializeOnce(character);
			return controller;
		}

		/// <summary>A template that records the character, template and tick of each periodic effect, with no other effect.</summary>
		private sealed class RecordingBuff : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public override void OnApplyStack(Buff buff, ICharacter target) { }
			public override void OnRemoveStack(Buff buff, ICharacter target) { }
			public override void OnTick(Buff buff, ICharacter target) => fired.Add((target, buff.Template.ID, clock));
			public override GameObject OnApplyFX(Buff buff, ICharacter target) => null;
			public override void OnRemoveFX(GameObject fxInstance, ICharacter target) { }
		}

		/// <summary>A character standing where <paramref name="go"/> stands, with no other behaviour (no buff controller).</summary>
		private sealed class VolumeCharacter : ICharacter
		{
			private readonly GameObject go;

			public VolumeCharacter(GameObject go)
			{
				this.go = go;
			}

			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour
			{
				control = null;
				return false;
			}

			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public long ID { get; set; }
			public int Flags { get; set; }
			public Collider Collider { get; set; }
			public Nameplate CharacterNameplate { get; set; }
			public string Name => "VolumeStub";
			public Transform Transform => go.transform;
			public GameObject GameObject => go;
			public NetworkConnection Owner => null;
			public NetworkObject NetworkObject => null;
			public PredictionManager PredictionManager => null;
			public HashSet<NetworkConnection> Observers => null;
			public bool IsTeleporting => false;
			public bool IsSpawned => false;
			public Transform MeshRoot { get; set; }
			public void EnableFlags(CharacterFlags flags) { }
			public void DisableFlags(CharacterFlags flags) { }
			public bool IsFlagged(CharacterFlags flags) => false;
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) => throw new NotImplementedException();
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) => throw new NotImplementedException();
			public void Invoke(List<Trigger> triggers, EventData eventData) => throw new NotImplementedException();
		}
	}
}
