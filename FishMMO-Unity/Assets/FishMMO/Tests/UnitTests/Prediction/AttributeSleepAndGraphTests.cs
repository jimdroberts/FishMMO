using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Shared;
using FishNet.Object.Prediction;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The attribute controller's sleep on a dedicated server's batched player step, with beats on the player-state stage,
	/// and its flat attribute graph, against the controller as it steps without either.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Sleep.</b> Two real controllers with real health, mana and stamina (as <see cref="VitalsStageControllerTests"/> builds
	/// them). The reference runs <c>ProcessReplicateTick</c> every tick. The sleeping one is linked to an entity in a Core world
	/// with the stage's system and a sleep handle, and is called as the prediction controller calls it: on a batched step only
	/// when awake or due (<see cref="PlayerStateWake.Sleeps"/>), after <see cref="CharacterAttributeController.HandOffToStage"/>;
	/// the once-a-tick housekeeping runs after every step. Both must end every tick with the same values, samples, spends,
	/// schedule and notifications in the same order, and the sleeping one must actually sleep.
	/// </para>
	/// <para>
	/// <b>Wakes.</b> Every outside change that can move what a beat reads wakes a sleeping controller.
	/// </para>
	/// <para>
	/// <b>Graph.</b> Two controllers with the same attributes, formulas (flat and percentage) and wiring; one bound to its flat
	/// graph, one walking its objects. The same changes give the same values and the same notifications in the same order.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class AttributeSleepAndGraphTests
	{
		private const int TickRate = 30;

		private const ReplicateState Live = ReplicateState.Ticked | ReplicateState.Created;

		private readonly List<GameObject> hosts = new List<GameObject>();
		private readonly List<ScriptableObject> assets = new List<ScriptableObject>();
		private readonly List<CharacterAttributeTemplate> templates = new List<CharacterAttributeTemplate>();
		private CharacterAttributeTemplate health, mana, stamina, healthRegen, manaRegen, staminaRegen;

		[SetUp]
		public void SetUp()
		{
			health = Template("AttributeSleepTestHealth", 200);
			mana = Template("AttributeSleepTestMana", 120);
			stamina = Template("AttributeSleepTestStamina", 100);
			healthRegen = Template("AttributeSleepTestHealthRegeneration", 10);
			manaRegen = Template("AttributeSleepTestManaRegeneration", 5);
			staminaRegen = Template("AttributeSleepTestStaminaRegeneration", 20);
		}

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject host in hosts)
			{
				UnityEngine.Object.DestroyImmediate(host);
			}
			hosts.Clear();
			foreach (CharacterAttributeTemplate template in templates)
			{
				template.RemoveFromCache();
			}
			templates.Clear();
			foreach (ScriptableObject asset in assets)
			{
				UnityEngine.Object.DestroyImmediate(asset);
			}
			assets.Clear();
		}

		private CharacterAttributeTemplate Template(string name, int initialValue)
		{
			CharacterAttributeTemplate template = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
			template.name = name;
			template.InitialValue = initialValue;
			template.AddToCache(template.name);
			templates.Add(template);
			assets.Add(template);
			return template;
		}

		private sealed class Side
		{
			public CharacterAttributeController Controller;
			public Harness.StubCharacter Character;
			public CharacterResourceAttribute[] Pools;
			public CharacterAttribute[] Regens;
			public readonly List<string> Notifications = new List<string>();
		}

		private static void SetField(object target, string name, object value)
		{
			FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			LogAssert.IsNotNull(field, $"{target.GetType().Name} must declare '{name}'.");
			field.SetValue(target, value);
		}

		private static T Field<T>(object target, string name)
		{
			FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			LogAssert.IsNotNull(field, $"{target.GetType().Name} must declare '{name}'.");
			return (T)field.GetValue(target);
		}

		private static void Invoke(object target, string name)
		{
			MethodInfo method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
			LogAssert.IsNotNull(method, $"{target.GetType().Name} must declare '{name}()'.");
			method.Invoke(target, null);
		}

		/// <summary>A loaded character with health, mana and stamina at the given values, regenerating once a second with a one second lockout.</summary>
		private Side Create(string name, float healthValue, float manaValue, float staminaValue)
		{
			GameObject host = new GameObject("AttributeSleep_" + name);
			hosts.Add(host);
			CharacterAttributeController controller = host.AddComponent<CharacterAttributeController>();
			int flags = 0;
			flags.EnableBit(CharacterFlags.IsLoaded);
			var character = new Harness.StubCharacter { Flags = flags };
			typeof(CharacterBehaviour)
				.GetProperty("Character", BindingFlags.Instance | BindingFlags.Public)
				.SetValue(controller, character);

			var side = new Side { Controller = controller, Character = character };
			Dictionary<int, CharacterResourceAttribute> resources = Field<Dictionary<int, CharacterResourceAttribute>>(controller, "resourceAttributes");
			CharacterResourceAttribute Add(CharacterAttributeTemplate template, float current)
			{
				var resource = new CharacterResourceAttribute(controller, template.ID, template.InitialValue, current, 0);
				resources[template.ID] = resource;
				return resource;
			}
			side.Pools = new[] { Add(health, healthValue), Add(mana, manaValue), Add(stamina, staminaValue) };
			controller.HealthResourceTemplateID = health.ID;
			controller.ManaResourceTemplateID = mana.ID;
			controller.StaminaResourceTemplateID = stamina.ID;
			side.Regens = new[]
			{
				new CharacterAttribute(controller, healthRegen.ID, healthRegen.InitialValue, initialModifier: 0),
				new CharacterAttribute(controller, manaRegen.ID, manaRegen.InitialValue, initialModifier: 0),
				new CharacterAttribute(controller, staminaRegen.ID, staminaRegen.InitialValue, initialModifier: 0),
			};
			SetField(controller, "cachedHealthRegen", side.Regens[0]);
			SetField(controller, "cachedManaRegen", side.Regens[1]);
			SetField(controller, "cachedStaminaRegen", side.Regens[2]);
			SetField(controller, "regenTickInterval", (uint)TickRate);
			SetField(controller, "regenConsumptionLockoutTicks", (uint)TickRate);

			for (int i = 0; i < side.Pools.Length; i++)
			{
				int pool = i;
				CharacterResourceAttribute resource = side.Pools[i];
				resource.OnAttributeUpdated += _ => side.Notifications.Add($"{pool}:{BitConverter.SingleToInt32Bits(resource.CurrentValue)}");
			}
			return side;
		}

		private void AssertSame(Side reference, Side staged, string at)
		{
			int[] ids = { health.ID, mana.ID, stamina.ID };
			for (int i = 0; i < 3; i++)
			{
				LogAssert.AreEqual(BitConverter.SingleToInt32Bits(reference.Pools[i].CurrentValue), BitConverter.SingleToInt32Bits(staged.Pools[i].CurrentValue),
					$"{at}: pool {i} value {reference.Pools[i].CurrentValue} vs {staged.Pools[i].CurrentValue}");
				bool referenceSampled = reference.Controller.TryGetObservedValue(ids[i], out float referenceSample);
				bool stagedSampled = staged.Controller.TryGetObservedValue(ids[i], out float stagedSample);
				LogAssert.AreEqual(referenceSampled, stagedSampled, $"{at}: pool {i} sampled");
				LogAssert.AreEqual(BitConverter.SingleToInt32Bits(referenceSample), BitConverter.SingleToInt32Bits(stagedSample), $"{at}: pool {i} sample");
				bool referenceSpent = reference.Controller.TryGetConsumedTick(ids[i], out uint referenceSpend);
				bool stagedSpent = staged.Controller.TryGetConsumedTick(ids[i], out uint stagedSpend);
				LogAssert.AreEqual(referenceSpent, stagedSpent, $"{at}: pool {i} spent");
				LogAssert.AreEqual(referenceSpend, stagedSpend, $"{at}: pool {i} spend tick");
			}
			foreach (string field in new[] { "nextRegenTick", "lastProcessedRegenTick" })
			{
				LogAssert.AreEqual(Field<uint>(reference.Controller, field), Field<uint>(staged.Controller, field), $"{at}: {field}");
			}
			foreach (string field in new[] { "hasNextRegenTick", "hasLastProcessedRegenTick", "hasSeenCreatedReplicate" })
			{
				LogAssert.AreEqual(Field<bool>(reference.Controller, field), Field<bool>(staged.Controller, field), $"{at}: {field}");
			}
			LogAssert.AreEqual(reference.Notifications.Count, staged.Notifications.Count, $"{at}: notifications");
			for (int i = 0; i < reference.Notifications.Count; i++)
			{
				LogAssert.AreEqual(reference.Notifications[i], staged.Notifications[i], $"{at}: notification {i}");
			}
		}

		/// <summary>A sleeping controller in a world with the stage, a sleep handle bound as the prediction controller binds it.</summary>
		private sealed class Rig
		{
			public World World;
			public SystemScheduler Scheduler;
			public VitalsStageSystem System;
			public Entity Entity;
			public uint[] Until = new uint[1];
			public byte[] Inputs = new byte[1];
			public PlayerStateWake Wake;
		}

		private static Rig Link(Side side)
		{
			var rig = new Rig { World = new World() };
			rig.Scheduler = new SystemScheduler(rig.World);
			rig.System = new VitalsStageSystem();
			rig.Scheduler.Add(rig.System);
			rig.Entity = rig.World.Create();
			rig.World.Add(rig.Entity, new CharacterVitals());
			rig.World.Add(rig.Entity, new PlayerStep());
			side.Character.CoreLink = new EntityLink(rig.World, rig.Entity);
			rig.Wake = new PlayerStateWake(rig.Until, rig.Inputs, 0);
			side.Controller.BindWake(rig.Wake);
			return rig;
		}

		/// <summary>One server tick as the prediction controller runs it for this player: the stage, then the controller if called, then OnServerTick.</summary>
		private static bool Tick(Rig rig, Side side, uint tick, uint serverTick, bool batched)
		{
			ref PlayerStep step = ref rig.World.Get<PlayerStep>(rig.Entity);
			step.ServerTick = serverTick;
			step.Tick = tick;
			step.State = (int)Live;
			step.Created = 1;
			step.Batched = batched ? (byte)1 : (byte)0;
			rig.Scheduler.RunStage(PlayerStepRules.Stage, new TickContext(serverTick, 0d, 1f / TickRate, true));
			bool called = !batched || !PlayerStateWake.Sleeps(rig.Until[0], rig.Inputs[0], tick, 0);
			if (called)
			{
				if (batched)
				{
					LogAssert.IsFalse(side.Controller.HandOffToStage(tick, created: true), "the controller steps itself");
				}
				side.Controller.StepReplicate(tick, Live, serverTick);
			}
			rig.World.Get<PlayerStep>(rig.Entity).Batched = 0;
			Invoke(side.Controller, "StageSleepHousekeeping");
			Invoke(side.Controller, "CheckStageSleepInputs");
			return called;
		}

		[Test]
		public void ASleepingPlayer_EndsEveryTickWhereItsOwnStepWould()
		{
			Side reference = Create("Reference", 150f, 40f, 10f);
			Side staged = Create("Staged", 150f, 40f, 10f);
			Rig rig = Link(staged);

			var random = new System.Random(23);
			uint tick = uint.MaxValue - 95u;
			uint serverTick = 5000u;
			int ticks = TickRate * 60;
			int skipped = 0;
			for (int i = 0; i < ticks; i++, tick++, serverTick++)
			{
				// Before the attributes step: rarely a change (most of the run the pools fill and stay full).
				int roll = random.Next(300);
				int pool = random.Next(3);
				float amount = (float)(random.NextDouble() * 25.0);
				if (roll < 4)
				{
					reference.Pools[pool].Consume(amount);
					staged.Pools[pool].Consume(amount);
				}
				else if (roll < 6)
				{
					reference.Pools[pool].Gain(amount);
					staged.Pools[pool].Gain(amount);
				}
				else if (roll == 6)
				{
					int delta = random.Next(-3, 6);
					reference.Regens[pool].AddValue(delta);
					staged.Regens[pool].AddValue(delta);
				}
				else if (roll == 7)
				{
					int delta = random.Next(-20, 20);
					reference.Pools[pool].AddModifier(delta);
					staged.Pools[pool].AddModifier(delta);
				}
				else if (roll == 8)
				{
					CharacterAttributeResourceState state = reference.Controller.GetResourceState();
					reference.Controller.ApplyResourceState(state);
					staged.Controller.ApplyResourceState(state);
				}

				bool batched = random.Next(20) != 0;
				reference.Controller.ProcessReplicateTick(tick, Live);
				if (!Tick(rig, staged, tick, serverTick, batched))
				{
					skipped++;
				}
				AssertSame(reference, staged, $"tick {i} (asleep {staged.Controller.IsStageAsleep})");
			}
			LogAssert.IsTrue(skipped > ticks / 4, $"the controller slept through many of its steps ({skipped} of {ticks})");
			LogAssert.IsTrue(reference.Notifications.Count > 0, "regeneration was stored and announced");
		}

		/// <summary>Steps until the controller sleeps: full pools sleep with no due tick, a pool below its ceiling until the next beat.</summary>
		private static void SleepNow(Rig rig, Side side, ref uint tick, ref uint serverTick, string after = "the start")
		{
			for (int i = 0; i < TickRate * 4 && !side.Controller.IsStageAsleep; i++, tick++, serverTick++)
			{
				Tick(rig, side, tick, serverTick, batched: true);
			}
			LogAssert.IsTrue(side.Controller.IsStageAsleep, $"the controller fell asleep after {after}");
			LogAssert.IsTrue(rig.Wake.IsAsleep, $"its handle says so after {after}");
		}

		[Test]
		public void EveryOutsideChange_WakesASleepingController()
		{
			Side side = Create("Wakes", 200f, 120f, 100f);
			Rig rig = Link(side);
			uint tick = 1000u, serverTick = 9000u;
			var changes = new List<(string Name, Action Change)>
			{
				("a spend", () => side.Pools[2].Consume(5f)),
				("damage below full", () => side.Pools[0].Consume(1f)),
				("a rate", () => side.Regens[1].AddValue(1)),
				("a ceiling", () => side.Pools[0].AddModifier(10)),
				("a reconcile restore", () => side.Controller.ApplyResourceState(side.Controller.GetResourceState())),
				("the resources handed out", () => _ = side.Controller.ResourceAttributes),
				("the water", () => side.Controller.NoteWaterChanged()),
				("the loaded flag", () => side.Controller.NoteLoadedChanged()),
				("a reset", () => side.Controller.ResetState(asServer: true)),
			};
			string previous = "the start";
			foreach ((string name, Action change) in changes)
			{
				// Full again (and wired again after a reset), then asleep, then the change.
				if (Field<uint>(side.Controller, "regenTickInterval") == 0u)
				{
					SetField(side.Controller, "regenTickInterval", (uint)TickRate);
				}
				foreach (CharacterResourceAttribute pool in side.Pools)
				{
					pool.Gain(10000f);
				}
				SleepNow(rig, side, ref tick, ref serverTick, previous);
				change();
				previous = name;
				LogAssert.IsFalse(side.Controller.IsStageAsleep, $"{name} wakes the controller");
				LogAssert.IsFalse(rig.Wake.IsAsleep, $"{name} wakes its handle");
			}

			// A due sleep (a pool below its ceiling) ends on the beat: the controller is called for it. A fresh controller,
			// since a reset leaves one waiting for a new spawn's first replicate.
			Side dueSide = Create("WakesDue", 200f, 120f, 100f);
			Rig dueRig = Link(dueSide);
			SleepNow(dueRig, dueSide, ref tick, ref serverTick, "a fresh spawn");
			dueSide.Pools[1].Consume(30f);
			SleepNow(dueRig, dueSide, ref tick, ref serverTick, "a spend below the ceiling");
			uint due = dueRig.Until[0];
			LogAssert.IsTrue(due != PlayerStateWake.NoDueTick, "a beat can fill the pool: asleep until it");
			LogAssert.AreEqual(Field<uint>(dueSide.Controller, "nextRegenTick"), due, "until the next beat");
		}

		[Test]
		public void AControllerNeverSleeps_OffTheBatchedStep_OrWhileUnloaded()
		{
			Side side = Create("Awake", 200f, 120f, 100f);
			Rig rig = Link(side);
			uint tick = 1000u, serverTick = 9000u;
			for (int i = 0; i < TickRate * 3; i++, tick++, serverTick++)
			{
				Tick(rig, side, tick, serverTick, batched: false);
				LogAssert.IsFalse(side.Controller.IsStageAsleep, "an unbatched step never ends in a sleep");
			}
			side.Character.Flags = 0;
			for (int i = 0; i < TickRate * 3; i++, tick++, serverTick++)
			{
				Tick(rig, side, tick, serverTick, batched: true);
				LogAssert.IsFalse(side.Controller.IsStageAsleep, "an unloaded character never sleeps");
			}
		}

		private T Formula<T>() where T : CharacterAttributeFormulaTemplate
		{
			T formula = ScriptableObject.CreateInstance<T>();
			assets.Add(formula);
			return formula;
		}

		/// <summary>Strength feeds Might (flat) and Vigor (a percentage); Might and Vigor both feed Health (a diamond); Vigor feeds Mana.</summary>
		private Side Wired(string name, bool flat, CharacterAttributeTemplate strength, CharacterAttributeTemplate might, CharacterAttributeTemplate vigor)
		{
			Side side = Create(name, 150f, 60f, 50f);
			Dictionary<int, CharacterAttribute> attributes = side.Controller.Attributes;
			var s = new CharacterAttribute(side.Controller, strength.ID, strength.InitialValue, 0);
			var m = new CharacterAttribute(side.Controller, might.ID, might.InitialValue, 0);
			var v = new CharacterAttribute(side.Controller, vigor.ID, vigor.InitialValue, 0);
			attributes[strength.ID] = s;
			attributes[might.ID] = m;
			attributes[vigor.ID] = v;
			for (int i = 0; i < 3; i++)
			{
				attributes[side.Regens[i].Template.ID] = side.Regens[i];
			}
			void Wire(CharacterAttribute parent, CharacterAttribute child)
			{
				parent.AddChild(child);
				child.AddParent(parent);
			}
			Wire(m, s);
			Wire(v, s);
			Wire(side.Pools[0], m);
			Wire(side.Pools[0], v);
			Wire(side.Pools[1], v);
			Wire(side.Regens[0], v);
			foreach (CharacterAttribute attribute in attributes.Values)
			{
				attribute.UpdateValues(true);
			}
			foreach (CharacterResourceAttribute pool in side.Pools)
			{
				pool.UpdateValues(true);
			}
			if (flat)
			{
				side.Controller.RebuildAttributeGraph();
				LogAssert.IsNotNull(side.Controller.AttributeGraph, $"the graph builds: {side.Controller.AttributeGraphFailure}");
			}
			else
			{
				LogAssert.IsNull(side.Controller.AttributeGraph, "the reference walks its objects");
			}
			foreach (CharacterAttribute attribute in attributes.Values)
			{
				CharacterAttribute captured = attribute;
				attribute.OnAttributeUpdated += _ => side.Notifications.Add($"{captured.Template.ID}:{captured.FinalValue}");
			}
			return side;
		}

		[Test]
		public void TheFlatGraph_MatchesTheObjectsWalk()
		{
			CharacterAttributeTemplate strength = Template("AttributeSleepTestStrength", 10);
			CharacterAttributeTemplate might = Template("AttributeSleepTestMight", 3);
			CharacterAttributeTemplate vigor = Template("AttributeSleepTestVigor", 0);
			might.Formulas[strength] = Formula<FlatBonusFormulaTemplate>();
			PercentageBonusFormulaTemplate third = Formula<PercentageBonusFormulaTemplate>();
			third.Percentage = 0.33f;
			vigor.Formulas[strength] = third;
			health.Formulas[might] = Formula<FlatBonusFormulaTemplate>();
			PercentageBonusFormulaTemplate negative = Formula<PercentageBonusFormulaTemplate>();
			negative.Percentage = -1.5f;
			health.Formulas[vigor] = negative;
			mana.Formulas[vigor] = Formula<FlatBonusFormulaTemplate>();
			healthRegen.Formulas[vigor] = Formula<FlatBonusFormulaTemplate>();
			health.ClampFinalValue = true;
			health.MinValue = 1;
			health.MaxValue = 400;

			Side reference = Wired("GraphReference", false, strength, might, vigor);
			Side flat = Wired("GraphFlat", true, strength, might, vigor);

			var random = new System.Random(5);
			for (int i = 0; i < 400; i++)
			{
				int which = random.Next(4);
				int amount = random.Next(-40, 60);
				CharacterAttribute Pick(Side side) => which switch
				{
					0 => side.Controller.Attributes[strength.ID],
					1 => side.Controller.Attributes[might.ID],
					2 => side.Controller.Attributes[vigor.ID],
					_ => side.Pools[0],
				};
				if (random.Next(2) == 0)
				{
					Pick(reference).AddValue(amount);
					Pick(flat).AddValue(amount);
				}
				else
				{
					Pick(reference).AddModifier(amount);
					Pick(flat).AddModifier(amount);
				}
				foreach (KeyValuePair<int, CharacterAttribute> pair in reference.Controller.Attributes)
				{
					CharacterAttribute other = flat.Controller.Attributes[pair.Key];
					LogAssert.AreEqual(pair.Value.Value, other.Value, $"change {i}: value of {pair.Key}");
					LogAssert.AreEqual(pair.Value.Modifier, other.Modifier, $"change {i}: modifier of {pair.Key}");
					LogAssert.AreEqual(pair.Value.FinalValue, other.FinalValue, $"change {i}: final of {pair.Key}");
				}
				for (int p = 0; p < 3; p++)
				{
					LogAssert.AreEqual(reference.Pools[p].FinalValue, flat.Pools[p].FinalValue, $"change {i}: ceiling of pool {p}");
					LogAssert.AreEqual(BitConverter.SingleToInt32Bits(reference.Pools[p].CurrentValue), BitConverter.SingleToInt32Bits(flat.Pools[p].CurrentValue), $"change {i}: pool {p}");
				}
				LogAssert.AreEqual(reference.Notifications.Count, flat.Notifications.Count, $"change {i}: notifications");
				for (int n = 0; n < reference.Notifications.Count; n++)
				{
					LogAssert.AreEqual(reference.Notifications[n], flat.Notifications[n], $"change {i}: notification {n}");
				}
			}

			// Rewired, the graph ends and the objects walk themselves with the graph's numbers.
			CharacterAttribute strengthFlat = flat.Controller.Attributes[strength.ID];
			int before = strengthFlat.FinalValue;
			flat.Pools[2].AddChild(strengthFlat);
			LogAssert.IsNull(flat.Controller.AttributeGraph, "a rewiring ends the graph");
			LogAssert.AreEqual(before, strengthFlat.FinalValue, "the numbers go back into the objects");
		}
	}
}
