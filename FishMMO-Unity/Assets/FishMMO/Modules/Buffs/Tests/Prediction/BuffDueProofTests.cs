using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Managers.NetworkLoop;
using NUnit.Framework;
using UnityEngine;
using BuffDue = FishMMO.Buffs.BuffDue;
using BuffTimerRules = FishMMO.Buffs.BuffTimerRules;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The quiet-step proof (<see cref="BuffDue"/>) and the batched step's hand-off (<see cref="BuffController.HandOffToStage"/>):
	/// after every kind of change to the buffs, the quiet answer is the one a full walk of the buffs gives; a step handed off
	/// leaves exactly what a quiet step through <see cref="BuffController.Tick"/> leaves, and is handed off only when quiet;
	/// and a quiet hand-off allocates nothing.
	/// </summary>
	[TestFixture]
	public class BuffDueProofTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
		private const float TickDelta30 = 1f / 30f;

		private static readonly MethodInfo IsQuietTickMethod = typeof(BuffController).GetMethod("IsQuietTick", Private, null, new[] { typeof(uint) }, null);
		private static readonly MethodInfo TranslateMethod = typeof(BuffController).GetMethod("TranslatePreReplicateBuffTicks", Private);
		private static readonly FieldInfo LastReplicateTickField = typeof(BuffController).GetField("lastReplicateTick", Private);
		private static readonly FieldInfo AnnouncementsPendingField = typeof(BuffController).GetField("announcementsPending", Private);

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<BaseBuffTemplate> templates = new List<BaseBuffTemplate>();
		private Action<IBuffController, Buff, uint> savedOnBuffTick;

		/// <summary>The tick the test is stepping, read by the recording template.</summary>
		private static uint clock;

		/// <summary>(character, template, tick) of every periodic effect fired.</summary>
		private static readonly List<(ICharacter Target, int Template, uint Tick)> fired = new List<(ICharacter, int, uint)>();

		[SetUp]
		public void SetUp()
		{
			// A UI listening to the per-tick event makes every tick a full walk; these tests are about the quiet path.
			savedOnBuffTick = IBuffController.OnBuffTick;
			IBuffController.OnBuffTick = null;
		}

		[TearDown]
		public void TearDown()
		{
			IBuffController.OnBuffTick = savedOnBuffTick;
			fired.Clear();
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

		[Test]
		public void EveryPlayerAndNpc_HasAProof_OnTheServerAndTheClient()
		{
			foreach (SimulationSide side in new[] { SimulationSide.Server, SimulationSide.Client })
			{
				var world = new World();
				var scheduler = new SystemScheduler(world);
				var problems = new List<string>();
				List<GameModule> found = ModuleCatalog.Discover(new[] { typeof(MessagingModule).Assembly, typeof(BuffsModule).Assembly }, problems);
				ModuleInstall install = ModuleCatalog.Resolve(found, problems).Install(world, scheduler, side);
				LogAssert.IsTrue(install.Problems.Count == 0, "installs without problems: " + string.Join("; ", install.Problems));
				LogAssert.IsTrue(world.Has<BuffDue>(world.Spawn(Archetypes.Player)), $"a player has one ({side})");
				LogAssert.IsTrue(world.Has<BuffDue>(world.Spawn(Archetypes.Npc)), $"an NPC has one ({side})");
				LogAssert.AreEqual((byte)0, world.Get<BuffDue>(world.Spawn(Archetypes.Player)).Valid, "and it proves nothing until a step looks");
			}
		}

		[TestCase(1, 100u)]
		[TestCase(2, uint.MaxValue - 150u)]
		[TestCase(3, 0x7FFFFF00u)]
		public void TheQuietAnswer_IsTheFullWalks_AfterEveryKindOfChange(int seed, uint start)
		{
			var random = new System.Random(seed);
			BaseBuffTemplate[] kinds =
			{
				MakeTemplate("Ticking", duration: 3f, tickRate: 0.5f, maxStacks: 3u),
				MakeTemplate("Plain", duration: 2f, tickRate: 0f, maxStacks: 0u),
				MakeTemplate("Slow", duration: 9f, tickRate: 2f, maxStacks: 0u),
				MakeTemplate("Forever", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true),
				MakeTemplate("Aura", duration: 0f, tickRate: 1f, maxStacks: 2u, permanent: true),
			};
			BuffController controller = MakeController("Walk", new StubCharacter(), start);
			uint tick = start;
			int quietAnswers = 0;
			int dueAnswers = 0;
			var kindsSeen = new HashSet<int>();

			for (int step = 0; step < 3000; step++)
			{
				int kind = random.Next(12);
				kindsSeen.Add(kind);
				BaseBuffTemplate template = kinds[random.Next(kinds.Length)];
				// Looked up without handing the dictionary out, which counts as a change and would make every proof stale.
				Buff held = Held(controller, template.ID);
				switch (kind)
				{
					case 0:
						// Apply: new, renewed or stacked.
						controller.ApplyAuthoritative(template, tick);
						break;
					case 1:
						controller.Remove(template.ID);
						break;
					case 2:
						// A timer written straight onto a held buff, from outside the controller.
						if (held != null)
						{
							held.ExpiryTick = random.Next(4) == 0 ? NetworkLoopManager.UnsetTick : tick + (uint)random.Next(-3, 120);
						}
						break;
					case 3:
						if (held != null)
						{
							held.NextTickTick = random.Next(4) == 0 ? NetworkLoopManager.UnsetTick : tick + (uint)random.Next(-3, 60);
						}
						break;
					case 4:
						if (held != null)
						{
							if (random.Next(2) == 0)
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
						// A reconcile restore with moved timers, one buff dropped and maybe one added.
						Restore(controller, random, kinds, tick);
						break;
					case 6:
						controller.RestoreBuff(template.ID, (float)random.NextDouble() * 4f, (float)random.NextDouble() * 2f, 0, 0, tick, TickDelta30);
						break;
					case 7:
						// The dictionary changed by a caller holding it.
						if (random.Next(2) == 0)
						{
							controller.Buffs[template.ID] = new Buff(template.ID, tick + (uint)random.Next(0, 90), tick + (uint)random.Next(0, 40), TickDelta30, 0, 0);
						}
						else
						{
							controller.Buffs.Remove(template.ID);
						}
						break;
					case 8:
						TranslateMethod.Invoke(controller, new object[] { random.Next(-5, 6) });
						break;
					case 9:
						if (random.Next(10) == 0)
						{
							controller.RemoveAll(includePermanent: random.Next(2) == 0);
						}
						break;
					default:
						// Time passes: steps run, effects fire, buffs expire.
						int steps = random.Next(1, 8);
						for (int i = 0; i < steps; i++)
						{
							tick++;
							clock = tick;
							LastReplicateTickField.SetValue(controller, tick);
							controller.Tick(tick);
						}
						break;
				}

				foreach (uint probe in new[] { tick, tick + 1u, tick + (uint)random.Next(2, 90), tick - 1u })
				{
					bool expected = WalkIsQuiet(controller, probe);
					bool quiet = IsQuiet(controller, probe);
					LogAssert.AreEqual(expected, quiet, $"step {step} (change {kind}) probe {probe}: the proof must answer as the walk");
					if (quiet)
					{
						quietAnswers++;
					}
					else
					{
						dueAnswers++;
					}
				}
			}
			LogAssert.IsTrue(quietAnswers > 500 && dueAnswers > 500, $"both answers reached: {quietAnswers} quiet, {dueAnswers} due");
			LogAssert.AreEqual(12, kindsSeen.Count, "every kind of change ran");
		}

		[Test]
		public void ABuffHeldByTwoControllers_KeepsBothProofsHonest()
		{
			BaseBuffTemplate template = MakeTemplate("Shared", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true);
			const uint tick = 500u;
			BuffController first = MakeController("SharedA", new StubCharacter(), tick);
			BuffController second = MakeController("SharedB", new StubCharacter(), tick);
			var shared = new Buff(template.ID, NetworkLoopManager.UnsetTick, NetworkLoopManager.UnsetTick, TickDelta30, 0, 0);
			first.Buffs[template.ID] = shared;
			second.Buffs[template.ID] = shared;

			LogAssert.IsTrue(IsQuiet(first, tick), "a permanent buff with no effect is quiet");
			LogAssert.IsTrue(IsQuiet(second, tick), "for both holders (the second claims it from the first)");

			shared.ExpiryTick = tick + 1u;
			LogAssert.IsFalse(IsQuiet(first, tick + 1u), "the first holder sees a change made after the second claimed it");
			LogAssert.IsFalse(IsQuiet(second, tick + 1u), "and so does the second");
			LogAssert.IsTrue(IsQuiet(first, tick), "both still quiet before it");
			LogAssert.IsTrue(IsQuiet(second, tick));
		}

		[Test]
		public void AQuietStep_HandedOff_LeavesWhatTheStepWould_AndOnlyQuietStepsAreHandedOff()
		{
			BaseBuffTemplate ticking = MakeTemplate("HandTicking", duration: 6f, tickRate: 1f, maxStacks: 0u);
			BaseBuffTemplate plain = MakeTemplate("HandPlain", duration: 4f, tickRate: 0f, maxStacks: 0u);
			BaseBuffTemplate aura = MakeTemplate("HandAura", duration: 0f, tickRate: 0.5f, maxStacks: 0u, permanent: true);
			const uint start = 1000u;
			var referenceCharacter = new StubCharacter();
			var stagedCharacter = new StubCharacter();
			BuffController reference = MakeController("HandReference", referenceCharacter, start);
			BuffController staged = MakeController("HandStaged", stagedCharacter, start);
			foreach (BuffController controller in new[] { reference, staged })
			{
				controller.ApplyAuthoritative(ticking, start);
				controller.ApplyAuthoritative(plain, start);
				controller.ApplyAuthoritative(aura, start);
			}

			int handedOff = 0;
			int stepped = 0;
			for (uint tick = start + 1u; tick <= start + 400u; tick++)
			{
				clock = tick;
				if (tick == start + 200u)
				{
					// A renewal half way: the proof is made again.
					reference.ApplyAuthoritative(ticking, tick - 1u);
					staged.ApplyAuthoritative(ticking, tick - 1u);
				}
				bool quiet = WalkIsQuiet(staged, tick);

				// The reference: what OnReplicate does on a live step (latch the tick, then Tick).
				LastReplicateTickField.SetValue(reference, tick);
				reference.Tick(tick);

				if (staged.HandOffToStage(tick, created: true))
				{
					handedOff++;
					LogAssert.IsTrue(quiet, $"tick {tick}: handed off only when nothing is due");
				}
				else
				{
					stepped++;
					LogAssert.IsFalse(quiet, $"tick {tick}: a quiet tick is handed off");
					LastReplicateTickField.SetValue(staged, tick);
					staged.Tick(tick);
				}
				LogAssert.AreEqual(tick, (uint)LastReplicateTickField.GetValue(staged), "the replicate tick is latched either way");
				AssertSameBuffs(reference, staged, tick);
			}

			CollectionAssert.AreEqual(Fired(referenceCharacter), Fired(stagedCharacter), "every periodic effect on the same tick");
			LogAssert.IsTrue(Fired(referenceCharacter).Count > 20, "the script did tick");
			LogAssert.IsTrue(handedOff > 300, $"most ticks are quiet and handed off ({handedOff})");
			LogAssert.IsTrue(stepped > 20, $"due ticks run the step ({stepped})");
		}

		[Test]
		public void TheHandOff_Declines_BeforeTheFirstReplicate_WithAnnouncementsPending_OrAListener()
		{
			BaseBuffTemplate template = MakeTemplate("Decline", duration: 0f, tickRate: 0f, maxStacks: 0u, permanent: true);
			const uint tick = 300u;
			BuffController controller = MakeController("Decline", new StubCharacter(), tick);
			controller.ApplyAuthoritative(template, tick);
			LogAssert.IsTrue(controller.HandOffToStage(tick + 1u, created: true), "a quiet tick is handed off");

			LastReplicateTickField.SetValue(controller, NetworkLoopManager.UnsetTick);
			LogAssert.IsFalse(controller.HandOffToStage(tick + 2u, created: true), "the first replicate translates earlier buffs: it runs in full");
			LastReplicateTickField.SetValue(controller, tick + 2u);
			LogAssert.IsFalse(controller.HandOffToStage(NetworkLoopManager.UnsetTick, created: false), "no tick, no hand-off");

			AnnouncementsPendingField.SetValue(controller, true);
			LogAssert.IsFalse(controller.HandOffToStage(tick + 3u, created: true), "announcements owed are told by the step");
			AnnouncementsPendingField.SetValue(controller, false);

			IBuffController.OnBuffTick = (owner, buff, at) => { };
			LogAssert.IsFalse(controller.HandOffToStage(tick + 4u, created: true), "a listener to the per-tick event hears every tick");
			IBuffController.OnBuffTick = null;
			LogAssert.IsTrue(controller.HandOffToStage(tick + 5u, created: true));
		}

		[Test]
		public void AQuietHandOff_AndAQuietTick_AllocateNothing_OnceWarm()
		{
			BuffController controller = MakeController("Alloc", new StubCharacter(), 100u);
			controller.ApplyAuthoritative(MakeTemplate("AllocA", 600f, 5f, 0u), 100u);
			controller.ApplyAuthoritative(MakeTemplate("AllocB", 600f, 0f, 0u), 100u);
			controller.ApplyAuthoritative(MakeTemplate("AllocC", 0f, 0f, 0u, permanent: true), 100u);
			uint tick = 101u;
			controller.HandOffToStage(tick, created: true);
			controller.Tick(++tick);

			long before = GC.GetAllocatedBytesForCurrentThread();
			int handedOff = 0;
			for (int i = 0; i < 100; i++)
			{
				++tick;
				clock = tick;
				if (controller.HandOffToStage(tick, created: true))
				{
					handedOff++;
				}
				else
				{
					LastReplicateTickField.SetValue(controller, tick);
					controller.Tick(tick);
				}
			}
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
			LogAssert.IsTrue(handedOff > 90, $"quiet ticks are handed off ({handedOff})");
			LogAssert.AreEqual(0L, bytes, "nothing allocated on the quiet path");
		}

		private static bool IsQuiet(BuffController controller, uint tick) => (bool)IsQuietTickMethod.Invoke(controller, new object[] { tick });

		/// <summary>
		/// The walk the controller ran on every tick before the proof: every buff present with a template, none due. Reads the
		/// buffs through the readers' mirror, not <see cref="BuffController.Buffs"/>: handing that out counts as a change, and
		/// the cached proof would never be the one tested.
		/// </summary>
		private static bool WalkIsQuiet(BuffController controller, uint tick)
		{
			List<Buff> values = BuffController.OrderedBuffsOf(controller);
			float tickDelta = (float)typeof(BuffController).GetField("tickDelta", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
			for (int i = 0; i < values.Count; i++)
			{
				Buff buff = values[i];
				if (buff == null || buff.Template == null)
				{
					return false;
				}
				// The walk's own rule (Buff.TryTick): a template with no periodic tick never ticks, whatever its stamp says.
				bool ticks = buff.Template.TickRate > 0f && tickDelta > 0f;
				if (BuffTimerRules.IsDue(buff.ExpiryTick, ticks ? buff.NextTickTick : BuffTimerRules.NoTick, tick))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The buff of <paramref name="templateID"/>, read without handing the dictionary out; null when none.</summary>
		private static Buff Held(BuffController controller, int templateID)
		{
			controller.GetBuffsInOrder(out List<int> keys, out List<Buff> values);
			int index = keys.IndexOf(templateID);
			return index < 0 ? null : values[index];
		}

		private static void Restore(BuffController controller, System.Random random, BaseBuffTemplate[] kinds, uint tick)
		{
			BuffReconcileEntry[] snapshot = controller.CreateReconcileSnapshot();
			var entries = snapshot == null ? new List<BuffReconcileEntry>() : snapshot.ToList();
			for (int i = 0; i < entries.Count; i++)
			{
				BuffReconcileEntry entry = entries[i];
				if (random.Next(2) == 0)
				{
					entry.ExpiryTick = random.Next(5) == 0 ? NetworkLoopManager.UnsetTick : tick + (uint)random.Next(-2, 100);
				}
				if (random.Next(2) == 0)
				{
					entry.NextTickTick = random.Next(5) == 0 ? NetworkLoopManager.UnsetTick : tick + (uint)random.Next(-2, 40);
				}
				entries[i] = entry;
			}
			if (entries.Count > 0 && random.Next(3) == 0)
			{
				entries.RemoveAt(random.Next(entries.Count));
			}
			BaseBuffTemplate added = kinds[random.Next(kinds.Length)];
			if (random.Next(3) == 0 && !entries.Any(e => e.TemplateID == added.ID))
			{
				entries.Add(new BuffReconcileEntry
				{
					TemplateID = added.ID,
					ExpiryTick = tick + (uint)random.Next(1, 100),
					NextTickTick = tick + (uint)random.Next(1, 40),
				});
				entries.Sort((a, b) => a.TemplateID.CompareTo(b.TemplateID));
			}
			controller.RestoreFromReconcile(entries.ToArray(), tick);
		}

		/// <summary>Both controllers hold the same buffs in the same state, read without handing either dictionary out.</summary>
		private static void AssertSameBuffs(BuffController reference, BuffController staged, uint tick)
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
				LogAssert.AreEqual(buff.IsReplaying, other.IsReplaying, at + " replay flag");
				LogAssert.AreEqual(buff.IsAuthoritative, other.IsAuthoritative, at + " authority flag");
				LogAssert.AreEqual(buff.RemainingSeconds(tick), other.RemainingSeconds(tick), at + " remaining seconds (tick length)");
			}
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

		private RecordingBuff MakeTemplate(string name, float duration, float tickRate, uint maxStacks, bool permanent = false)
		{
			RecordingBuff template = ScriptableObject.CreateInstance<RecordingBuff>();
			template.name = "BuffDueProof_" + name;
			template.Duration = duration;
			template.TickRate = tickRate;
			template.MaxStacks = maxStacks;
			template.IsPermanent = permanent;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		/// <summary>An unspawned controller on <paramref name="character"/>, ticking at 30 Hz, its replicate tick latched at <paramref name="tick"/>.</summary>
		private BuffController MakeController(string name, ICharacter character, uint tick)
		{
			GameObject go = new GameObject("BuffDueProof_" + name);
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
	}
}
