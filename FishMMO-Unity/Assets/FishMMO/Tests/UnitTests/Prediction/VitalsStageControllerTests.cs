using System;
using System.Collections.Generic;
using System.Linq;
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
	/// A player whose regeneration the player-state stage steps (<see cref="VitalsStageSystem"/>) ends every tick exactly
	/// where the attribute controller's own step leaves a character: the same resource values, samples, spends, schedule
	/// and acceptance, and the same notifications in the same order.
	/// </summary>
	/// <remarks>
	/// Two real controllers with real health, mana and stamina, as <see cref="StaminaReplayTests"/> builds them. The
	/// reference has no entity and runs <c>ProcessReplicateTick</c>, the step every peer ran before the stage. The staged one
	/// starts without an entity too (its vitals held on the controller, as before a spawn), is then linked to one in a Core
	/// world with the stage's system, and from then on steps as a dedicated server's batched player does: its
	/// <see cref="PlayerStep"/> marked, the stage run, then <c>StepVitals</c>. Both take the same spends, heals, deaths,
	/// revivals and reconcile restores, across the tick wrap.
	/// </remarks>
	[TestFixture]
	public class VitalsStageControllerTests
	{
		private const int TickRate = 30;

		private const ReplicateState Live = ReplicateState.Ticked | ReplicateState.Created;

		private readonly List<GameObject> hosts = new List<GameObject>();
		private readonly List<CharacterAttributeTemplate> templates = new List<CharacterAttributeTemplate>();
		private CharacterAttributeTemplate health, mana, stamina, healthRegen, manaRegen, staminaRegen;

		[SetUp]
		public void SetUp()
		{
			health = Template("VitalsStageTestHealth", 200);
			mana = Template("VitalsStageTestMana", 120);
			stamina = Template("VitalsStageTestStamina", 100);
			healthRegen = Template("VitalsStageTestHealthRegeneration", 10);
			manaRegen = Template("VitalsStageTestManaRegeneration", 5);
			staminaRegen = Template("VitalsStageTestStaminaRegeneration", 20);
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
				UnityEngine.Object.DestroyImmediate(template);
			}
			templates.Clear();
		}

		private CharacterAttributeTemplate Template(string name, int initialValue)
		{
			CharacterAttributeTemplate template = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
			template.name = name;
			template.InitialValue = initialValue;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		private sealed class Side
		{
			public CharacterAttributeController Controller;
			public Harness.StubCharacter Character;
			public CharacterResourceAttribute[] Pools;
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

		/// <summary>A loaded character with health, mana and stamina part spent, regenerating once a second with a one second lockout.</summary>
		private Side Create(string name)
		{
			GameObject host = new GameObject("VitalsStage_" + name);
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
			side.Pools = new[] { Add(health, 150f), Add(mana, 40f), Add(stamina, 10f) };
			controller.HealthResourceTemplateID = health.ID;
			controller.ManaResourceTemplateID = mana.ID;
			controller.StaminaResourceTemplateID = stamina.ID;
			SetField(controller, "cachedHealthRegen", new CharacterAttribute(controller, healthRegen.ID, healthRegen.InitialValue, initialModifier: 0));
			SetField(controller, "cachedManaRegen", new CharacterAttribute(controller, manaRegen.ID, manaRegen.InitialValue, initialModifier: 0));
			SetField(controller, "cachedStaminaRegen", new CharacterAttribute(controller, staminaRegen.ID, staminaRegen.InitialValue, initialModifier: 0));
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

		[Test]
		public void ABatchedPlayer_EndsEveryTickWhereItsOwnStepWould()
		{
			var world = new World();
			var scheduler = new SystemScheduler(world);
			var system = new VitalsStageSystem();
			scheduler.Add(system);
			Entity entity = world.Create();
			world.Add(entity, new CharacterVitals());
			world.Add(entity, new PlayerStep());

			Side reference = Create("Reference");
			Side staged = Create("Staged");

			var random = new System.Random(11);
			// Across the wrap: the schedule and the lockout compare ticks signed.
			uint tick = uint.MaxValue - 95u;
			uint serverTick = 5000u;
			int ticks = TickRate * 40;
			for (int i = 0; i < ticks; i++, tick++, serverTick++)
			{
				if (i == 10)
				{
					// Spawned: the entity's vitals take over from the ones held on the controller.
					staged.Character.CoreLink = new EntityLink(world, entity);
				}

				// Before the attributes step: what the motor, buffs and the world did, the same on both.
				int roll = random.Next(100);
				int pool = random.Next(3);
				float amount = (float)(random.NextDouble() * 25.0);
				if (roll < 20)
				{
					reference.Pools[pool].Consume(amount);
					staged.Pools[pool].Consume(amount);
				}
				else if (roll < 24)
				{
					reference.Pools[pool].Gain(amount);
					staged.Pools[pool].Gain(amount);
				}
				else if (roll == 24)
				{
					reference.Pools[0].Consume(10000f);
					staged.Pools[0].Consume(10000f);
				}
				else if (roll == 25 && reference.Pools[0].CurrentValue <= 0f)
				{
					reference.Pools[0].Gain(60f);
					staged.Pools[0].Gain(60f);
				}
				else if (roll == 26)
				{
					// A restore of the schedule and the spends outside a step: the stage leaves the next tick to the controller.
					CharacterAttributeResourceState state = reference.Controller.GetResourceState();
					reference.Controller.ApplyResourceState(state);
					staged.Controller.ApplyResourceState(state);
				}

				ref PlayerStep step = ref world.Get<PlayerStep>(entity);
				step.ServerTick = serverTick;
				step.Tick = tick;
				step.State = (int)Live;
				step.Created = 1;
				step.Batched = 1;
				scheduler.RunStage(PlayerStepRules.Stage, new TickContext(serverTick, 0d, 1f / TickRate, true));

				reference.Controller.ProcessReplicateTick(tick, Live);
				staged.Controller.StepVitals(tick, Live, serverTick);
				world.Get<PlayerStep>(entity).Batched = 0;

				AssertSame(reference, staged, $"tick {i}");
			}

			LogAssert.IsTrue(system.Stepped > ticks / 2, $"the stage stepped most ticks ({system.Stepped} of {ticks})");
			LogAssert.IsTrue(reference.Notifications.Count > 0, "regeneration was stored and announced");

			// The samples are the entity's: what the stage steps is what the controller reads.
			CharacterVitals onEntity = world.Get<CharacterVitals>(entity);
			LogAssert.IsTrue(staged.Controller.TryGetObservedValue(health.ID, out float sample), "health is sampled");
			LogAssert.AreEqual(BitConverter.SingleToInt32Bits(sample), BitConverter.SingleToInt32Bits(onEntity.Health.LastObserved), "the controller reads the entity's sample");

			// And each value is the resource's, kept current as it changes, with no step in between.
			staged.Pools[2].Consume(3f);
			staged.Pools[1].Gain(2f);
			onEntity = world.Get<CharacterVitals>(entity);
			LogAssert.AreEqual(BitConverter.SingleToInt32Bits(staged.Pools[2].CurrentValue), BitConverter.SingleToInt32Bits(onEntity.Stamina.Current), "a spend reaches the pool at once");
			LogAssert.AreEqual(BitConverter.SingleToInt32Bits(staged.Pools[1].CurrentValue), BitConverter.SingleToInt32Bits(onEntity.Mana.Current), "a heal reaches the pool at once");
		}

		[Test]
		public void TheStage_NeverStepsABeat_NorATickNotArmed()
		{
			var world = new World();
			var scheduler = new SystemScheduler(world);
			var system = new VitalsStageSystem();
			scheduler.Add(system);
			Entity entity = world.Create();
			world.Add(entity, new CharacterVitals());
			world.Add(entity, new PlayerStep());
			Side staged = Create("Beats");
			staged.Character.CoreLink = new EntityLink(world, entity);

			uint serverTick = 100u;
			int beats = 0;
			for (uint tick = 1u; tick <= TickRate * 6; tick++, serverTick++)
			{
				ref PlayerStep step = ref world.Get<PlayerStep>(entity);
				step.ServerTick = serverTick;
				step.Tick = tick;
				step.Created = 1;
				step.Batched = 1;
				bool beat = VitalsRules.IsPulseDue(in world.Get<CharacterVitals>(entity), tick);
				long before = system.Stepped;
				scheduler.RunStage(PlayerStepRules.Stage, new TickContext(serverTick, 0d, 1f / TickRate, true));
				bool stepped = system.Stepped != before;
				if (beat)
				{
					beats++;
					LogAssert.IsFalse(stepped, $"tick {tick}: a beat is the controller's own");
				}
				staged.Controller.StepVitals(tick, Live, serverTick);
				world.Get<PlayerStep>(entity).Batched = 0;
			}
			LogAssert.IsTrue(beats >= 5, $"the run crossed beats ({beats})");

			// Handed out, the resources may change outside the controller: the next stage leaves the vitals alone.
			_ = staged.Controller.ResourceAttributes;
			ref PlayerStep last = ref world.Get<PlayerStep>(entity);
			last.ServerTick = serverTick;
			last.Tick = TickRate * 6 + 1;
			last.Created = 1;
			last.Batched = 1;
			long count = system.Stepped;
			scheduler.RunStage(PlayerStepRules.Stage, new TickContext(serverTick, 0d, 1f / TickRate, true));
			LogAssert.AreEqual(count, system.Stepped, "disarmed vitals are not stepped");
		}

		[Test]
		public void TheVitalsModule_GivesPlayersAndNpcsVitals_AndTheServerItsStage()
		{
			foreach (SimulationSide side in new[] { SimulationSide.Server, SimulationSide.Client })
			{
				var world = new World();
				var scheduler = new SystemScheduler(world);
				var problems = new List<string>();
				List<GameModule> found = ModuleCatalog.Discover(new[] { typeof(VitalsModule).Assembly }, problems);
				ModuleInstall install = ModuleCatalog.Resolve(found, problems).Install(world, scheduler, side);
				LogAssert.IsTrue(world.Has<CharacterVitals>(world.Spawn(Archetypes.Player)), $"{side}: a player has vitals");
				LogAssert.IsTrue(world.Has<CharacterVitals>(world.Spawn(Archetypes.Npc)), $"{side}: an NPC has vitals");
				bool staged = install.SystemsOf(VitalsModule.ModuleId).Contains(nameof(VitalsStageSystem));
				LogAssert.AreEqual(side == SimulationSide.Server, staged, $"{side}: the stage's system runs on the server only");
			}
		}
	}
}
