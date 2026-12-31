using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.AbilityContent
{
	/// <summary>
	/// The starting abilities: what a new character chooses one of besides Punch. Four of steel, and one of each element.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Balance</b>, against Punch (5 physical a second, free) and pools of 100: each is worth more than one Punch and
	/// does something a Punch cannot, for 8 to 12 of its pool.
	/// </para>
	/// <list type="bullet">
	///   <item>Steel, paid in stamina: Cleave (6 to three foes in front, 4 s), Lunge (a 4 m rush ending in 8, 6 s), Pommel
	///   Strike (5 and a 1.5 s stun, 10 s), Rend (4 and a bleed of 8 over 4 s, 6 s). A sword's physical damage is added to the
	///   blow of each, never to the bleed.</item>
	///   <item>Elements, paid in mana: Ember Dart (8 fire, 2.5 s), Frost Shard (5 water, 30% slower for 3 s, 4 s), Stone
	///   Spike (6 earth to everyone within 2.5 m of the target, 6 s), Gale Palm (4 wind and a shove, 7 s), Grave Siphon
	///   (5 death, and 3 health back, 5 s).</item>
	/// </list>
	/// </remarks>
	public static partial class TestAbilitySuiteGenerator
	{
		public const string StartingAbilityFolder = "Assets/FishMMO/Modules/Abilities/Templates/Types/Starting";
		public const string StartingEventFolder = "Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Starting";
		public const string MoveEventFolder = "Assets/FishMMO/Modules/Abilities/Templates/Events/Move";
		private const int ForwardMotionPrice = 10, EmberOrbPrice = 10;
		public const string StartingPrefabFolder = "Assets/Prefabs/Shared/Entity/Abilities/Types/Starting";

		private const string PathEarthDamage = "Assets/FishMMO/Templates/Entity/CharacterAttributes/Damage/Earth Damage.asset";

		private const float CleaveRadius = 3f, CleaveArc = 120f, LungeMetres = 4f, PommelStunSeconds = 1.5f;
		private const int CleaveMaxHits = 3, RendPerTick = 2, RendSeconds = 4;
		private const float ShardSlowSeconds = 3f, SpikeRadius = 2.5f, SpikeRange = 20f, PalmRadius = 3.5f, PalmArc = 90f;
		private const int ShardSlowPercent = 30, SpikeMaxHits = 5;

		/// <summary>The push that slides a foe about five metres before <see cref="KnockbackHitAction.DefaultDeceleration"/> stops it.</summary>
		private const float PalmForce = 15.5f;

		[DashboardTool(DashboardToolAttribute.Maintenance, "Generate Starting Abilities", Section = "Ability Content", Order = 5,
			Tooltip = "Generates the nine starting abilities (Cleave, Lunge, Pommel Strike, Rend, Ember Dart, Frost Shard, Stone Spike, Gale Palm, Grave Siphon) with their buffs, effects and premades, registers them and adds them to the General Goods merchant. Touches nothing else.")]
		public static void GenerateStartingAbilitiesOnly()
		{
			written.Clear();
			problems.Clear();
			try
			{
				EnsureFolder(FXFolder);
				EnsureFolder(PremadeFolder);
				LoadDependencies();
				List<AbilityTemplate> abilities = new List<AbilityTemplate>();
				List<AbilityEvent> events = new List<AbilityEvent>();
				GenerateStartingAbilities(abilities, events);
				WireMerchant(abilities, events, GeneratePremades(abilities));
				AssetDatabase.SaveAssets();
				RegisterAddressables();
				AssetDatabase.SaveAssets();
				AssetDatabase.Refresh();
				foreach (string problem in problems)
				{
					Debug.LogWarning($"[TestAbilitySuiteGenerator] PROBLEM: {problem}");
				}
				Debug.Log($"[TestAbilitySuiteGenerator] DONE assets={written.Count} problems={problems.Count}");
			}
			catch (Exception ex)
			{
				Debug.LogError($"[TestAbilitySuiteGenerator] FAILED: {ex}");
				throw;
			}
		}

		private static void GenerateStartingAbilities(List<AbilityTemplate> abilities, List<AbilityEvent> events)
		{
			foreach (string folder in new[] { StartingAbilityFolder, StartingEventFolder, StartingPrefabFolder, AreaSpawnEventFolder, BuffFolder })
			{
				EnsureFolder(folder);
			}

			DamageAttributeTemplate waterDamage = Require<DamageAttributeTemplate>(PathWaterDamage);
			DamageAttributeTemplate earthDamage = Require<DamageAttributeTemplate>(PathEarthDamage);
			DamageAttributeTemplate windDamage = Require<DamageAttributeTemplate>(PathWindDamage);
			DamageAttributeTemplate deathDamage = Require<DamageAttributeTemplate>(PathDeathDamage);
			CharacterAttributeTemplate health = Require<CharacterAttributeTemplate>(PathHealth);
			CharacterAttributeTemplate moveSpeed = Require<CharacterAttributeTemplate>(PathMoveSpeed);
			GameObject punch = Require<GameObject>(PathPunchPrefab);
			GameObject areaPulse = Require<GameObject>(PathAreaPulse);
			GameObject chargeVolume = Require<GameObject>($"{MovementPrefabFolder}/Charge Volume.prefab");
			GameObject sparks = Require<GameObject>($"{FXFolder}/Strike Sparks.prefab");
			GameObject sweep = Require<GameObject>($"{FXFolder}/Swipe Arc.prefab");
			GameObject stunBurst = Require<GameObject>($"{FXFolder}/Stun Burst.prefab");
			GameObject stunStars = Require<GameObject>($"{FXFolder}/Stun Stars.prefab");
			GameObject frostBolt = Require<GameObject>($"{FXFolder}/Frost Bolt.prefab");
			GameObject frostBurst = Require<GameObject>($"{FXFolder}/Frost Burst.prefab");
			GameObject drainBolt = Require<GameObject>($"{FXFolder}/Drain Bolt.prefab");
			GameObject drainBurst = Require<GameObject>($"{FXFolder}/Drain Burst.prefab");
			GameObject drainStream = Require<GameObject>($"{FXFolder}/Drain Stream.prefab");
			GameObject hamstrung = Require<GameObject>($"{FXFolder}/Hamstrung.prefab");
			AbilityOnTickEvent chargeFollow = Require<AbilityOnTickEvent>($"{MovementEventFolder}/Short Charge Follow Event.asset");
			AbilityOnHitEvent chargeStop = Require<AbilityOnHitEvent>($"{MovementEventFolder}/Short Charge Stop Event.asset");
			if (problems.Count > 0)
			{
				throw new InvalidOperationException("Missing dependencies:\n" + string.Join("\n", problems));
			}

			GameObject spikeBurst = BuildEffect(explosionFX, "Stone Spike Burst", go => Recolour(go, EarthPalette));
			GameObject galeRing = BuildEffect(explosionFX, "Gale Palm Gust", go => { Recolour(go, ForkPalette); MakeGroundRing(go); });
			GameObject emberDart = BuildFireballLikeProjectile(fireFX, "Ember Dart", $"{StartingPrefabFolder}/Ember Dart Projectile.prefab");
			GameObject frostShard = BuildFireballLikeProjectile(frostBolt, "Frost Shard", $"{StartingPrefabFolder}/Frost Shard Projectile.prefab");
			GameObject graveSiphon = BuildFireballLikeProjectile(drainBolt, "Grave Siphon", $"{StartingPrefabFolder}/Grave Siphon Projectile.prefab");

			// ── What the riders leave on a foe ──────────────────────────────────────────────────
			StateBuffTemplate dazed = ScriptableObject.CreateInstance<StateBuffTemplate>();
			dazed.Description = "Dazed: cannot move, turn, cast or use items.";
			dazed.Duration = PommelStunSeconds;
			dazed.IsDebuff = true;
			dazed.MaxStacks = 1u;
			dazed.Flag = CharacterFlags.IsStunned;
			dazed.FXPrefabReference = Reference(stunStars);
			dazed = Save(dazed, BuffFolder, "Dazed");

			ResourceTickBuffTemplate bleeding = ScriptableObject.CreateInstance<ResourceTickBuffTemplate>();
			bleeding.Description = $"Bleeding: {RendPerTick} physical damage every second.";
			bleeding.Duration = RendSeconds;
			bleeding.TickRate = 1f;
			bleeding.IsDebuff = true;
			bleeding.MaxStacks = 1u;
			bleeding.DamageAttribute = physicalDamage;
			bleeding.TickAttributes = new List<BuffAttributeTemplate> { new BuffAttributeTemplate { Template = health, Value = -RendPerTick } };
			bleeding = Save(bleeding, BuffFolder, "Bleeding");

			AttributeBuffTemplate frostbitten = ScriptableObject.CreateInstance<AttributeBuffTemplate>();
			frostbitten.Description = $"Frostbitten: {ShardSlowPercent}% slower.";
			frostbitten.Duration = ShardSlowSeconds;
			frostbitten.IsDebuff = true;
			frostbitten.MaxStacks = 1u;
			frostbitten.BonusAttributes = new List<BuffAttributeTemplate> { new BuffAttributeTemplate { Template = moveSpeed, Value = -ShardSlowPercent } };
			frostbitten.FXPrefabReference = Reference(hamstrung);
			frostbitten = Save(frostbitten, BuffFolder, "Frostbitten");

			AbilityOnHitEvent Strike(string name, params BaseAction[] actions)
			{
				AbilityOnHitEvent made = SaveEvent<AbilityOnHitEvent>(StartingEventFolder, name, ev =>
				{
					ev.TargetSelector = Hostiles(new EventTargetSelector { FallbackToInitiator = false });
					ev.OnConditionsMetActions.AddRange(actions);
				});
				events.Add(made);
				return made;
			}
			AbilityOnSpawnEvent Burst(string name, GameObject effect, float radius, int most, float arc, float height)
			{
				AbilityOnSpawnEvent made = SaveEvent<AbilityOnSpawnEvent>(AreaSpawnEventFolder, name, ev =>
				{
					ev.OnConditionsMetActions.Add(new PlayFXAction { FXPrefab = effect, Size = radius * 2f, HeightOffset = height });
					ev.OnConditionsMetActions.Add(new AbilityApplyAreaAction
					{
						RadiusValue = new ConstantFloatValue { Amount = radius },
						MaxHitsValue = new ConstantValue { Amount = most },
						TargetLayerMask = ~0,
						ArcDegrees = arc,
					});
				});
				events.Add(made);
				return made;
			}
			PlayFXAction Sparks(float size) => new PlayFXAction { FXPrefab = sparks, Size = size, HeightOffset = 1.1f };

			// ── Steel ───────────────────────────────────────────────────────────────────────────
			AbilityOnHitEvent cleaveHit = Strike("Cleave Strike", Damage(6, physicalDamage), Sparks(0.6f));
			AbilityOnSpawnEvent cleaveBurst = Burst("Cleave Burst", sweep, CleaveRadius, CleaveMaxHits, CleaveArc, 0.9f);
			abilities.Add(SaveAbility(StartingAbilityFolder, "Cleave", a =>
			{
				a.Description = $"A broad cut: 6 physical damage to up to {CleaveMaxHits} foes in front of you.";
				InFront(a, areaPulse, AbilityType.GroundedPhysical, 0.2f, 4f, Cost(stamina, 10));
				a.OnSpawnEvents.Add(cleaveBurst);
				a.OnHitEvents.Add(cleaveHit);
			}));

			AbilityOnSpawnEvent lungeRush = SaveEvent<AbilityOnSpawnEvent>(MovementEventFolder, "Lunge Rush Event", ev =>
			{
				ev.OnConditionsMetActions.Add(new CasterRushAction { StageDistances = new[] { LungeMetres }, StageSeconds = new[] { 0.25f } });
			});
			events.Add(lungeRush);
			AbilityOnHitEvent lungeHit = Strike("Lunge Strike", Damage(8, physicalDamage), Sparks(0.7f));
			abilities.Add(SaveAbility(StartingAbilityFolder, "Lunge", a =>
			{
				a.Description = $"Throw yourself {LungeMetres:0} m forward: the first foe in your path takes 8 physical damage.";
				a.AbilityObjectPrefab = chargeVolume;
				a.AbilitySpawnTarget = AbilitySpawnTarget.Forward;
				a.Type = AbilityType.GroundedPhysical;
				a.LifeTime = 0.4f; // outlasts the rush, and ends with it
				a.Cooldown = 6f;
				a.HitCount = 1;
				a.AdditionalEventSlots = 1;
				a.StrikesCharactersOnly = true;
				a.ActivationConditions.Add(Cost(stamina, 12));
				a.OnSpawnEvents.Add(lungeRush);
				a.OnTickEvents.Add(chargeFollow);
				a.OnHitEvents.Add(lungeHit);
				a.OnHitEvents.Add(chargeStop);
			}));

			AbilityOnHitEvent pommelHit = Strike("Pommel Strike Impact", Damage(5, physicalDamage), Buff(dazed),
				new PlayFXAction { FXPrefab = stunBurst, Size = 0.8f, HeightOffset = 1.5f });
			abilities.Add(SaveAbility(StartingAbilityFolder, "Pommel Strike", a =>
			{
				a.Description = $"A knock on the head: 5 physical damage, and the foe is stunned for {PommelStunSeconds:0.#} seconds.";
				Blow(a, punch, 0.2f, 10f, 12);
				a.OnHitEvents.Add(pommelHit);
			}));

			AbilityOnHitEvent rendHit = Strike("Rend Impact", Damage(4, physicalDamage), Buff(bleeding), Sparks(0.6f));
			abilities.Add(SaveAbility(StartingAbilityFolder, "Rend", a =>
			{
				a.Description = $"A ragged cut: 4 physical damage, and the foe bleeds for {RendPerTick * RendSeconds} more over {RendSeconds} seconds.";
				Blow(a, punch, 0f, 6f, 10);
				a.OnHitEvents.Add(rendHit);
			}));

			// ── The elements ────────────────────────────────────────────────────────────────────
			AbilityOnDestroyEvent fireImpact = Require<AbilityOnDestroyEvent>($"{DestroyEventFolder}/Fire Impact FX Event.asset");
			AbilityOnDestroyEvent frostImpact = Require<AbilityOnDestroyEvent>($"{DestroyEventFolder}/Frost Impact FX Event.asset");
			AbilityOnDestroyEvent graveImpact = Require<AbilityOnDestroyEvent>($"{DestroyEventFolder}/Drain Life FX Event.asset");

			AbilityOnHitEvent emberHit = Strike("Ember Dart Impact", Damage(8, fireDamage));
			abilities.Add(SaveAbility(StartingAbilityFolder, "Ember Dart", a =>
			{
				a.Description = "A dart of fire: 8 fire damage to the first foe it strikes.";
				Dart(a, emberDart, 0.6f, 2.5f, 8);
				a.OnHitEvents.Add(emberHit);
				a.OnDestroyEvents.Add(fireImpact);
			}));

			AbilityOnHitEvent shardHit = Strike("Frost Shard Impact", Damage(5, waterDamage), Buff(frostbitten));
			abilities.Add(SaveAbility(StartingAbilityFolder, "Frost Shard", a =>
			{
				a.Description = $"A splinter of ice: 5 water damage, and the foe moves {ShardSlowPercent}% slower for {ShardSlowSeconds:0} seconds.";
				Dart(a, frostShard, 0.6f, 4f, 9);
				a.OnHitEvents.Add(shardHit);
				a.OnDestroyEvents.Add(frostImpact);
			}));

			AbilityOnHitEvent spikeHit = Strike("Stone Spike Impact", Damage(6, earthDamage));
			AbilityOnSpawnEvent spikeRise = Burst("Stone Spike Burst", spikeBurst, SpikeRadius, SpikeMaxHits, 360f, 0.3f);
			abilities.Add(SaveAbility(StartingAbilityFolder, "Stone Spike", a =>
			{
				a.Description = $"The ground breaks open under your target: 6 earth damage to every foe within {SpikeRadius:0.#} m of it.";
				InFront(a, areaPulse, AbilityType.GroundedMagic, 0.9f, 6f, Cost(mana, 12));
				a.AbilitySpawnTarget = AbilitySpawnTarget.Target;
				a.RequiresTarget = true;
				a.Speed = SpikeRange / a.LifeTime; // no travel: Speed x LifeTime is the reach a targeted cast is checked against
				a.OnSpawnEvents.Add(spikeRise);
				a.OnHitEvents.Add(spikeHit);
			}));

			AbilityOnHitEvent palmHit = Strike("Gale Palm Impact", Damage(4, windDamage),
				new KnockbackHitAction { ForceValue = new ConstantFloatValue { Amount = PalmForce }, Direction = KnockbackDirection.AwayFromCaster });
			AbilityOnSpawnEvent palmGust = Burst("Gale Palm Burst", galeRing, PalmRadius, SpikeMaxHits, PalmArc, 0.9f);
			abilities.Add(SaveAbility(StartingAbilityFolder, "Gale Palm", a =>
			{
				a.Description = "A clap of wind from your open hand: 4 wind damage to the foes in front of you, and they are thrown back 5 m.";
				InFront(a, areaPulse, AbilityType.GroundedMagic, 0f, 7f, Cost(mana, 9));
				a.OnSpawnEvents.Add(palmGust);
				a.OnHitEvents.Add(palmHit);
			}));

			AbilityOnHitEvent siphonHit = Strike("Grave Siphon Impact", Damage(5, deathDamage),
				new ApplyHealAction { HealValue = new ConstantValue { Amount = 3 }, TargetSelector = new InitiatorTargetSelector() },
				new PlayLinkFXAction { LinkPrefab = drainStream });
			abilities.Add(SaveAbility(StartingAbilityFolder, "Grave Siphon", a =>
			{
				a.Description = "A cold breath from the grave: 5 death damage to the first foe it strikes, and you regain 3 health.";
				Dart(a, graveSiphon, 0.6f, 5f, 10);
				a.OnHitEvents.Add(siphonHit);
				a.OnDestroyEvents.Add(graveImpact);
			}));

			// ── What the tutorial teaches crafting with ─────────────────────────────────────────
			/* Not sold with the others: the orb hangs where it is made until an effect moves it, which is the lesson. The
			 * effect is a twin of the projectile's own move event under a name a player can read. */
			AbilityOnTickEvent forward = SaveEvent<AbilityOnTickEvent>(MoveEventFolder, "Forward Motion", ev =>
			{
				ev.Price = ForwardMotionPrice;
				ev.OnConditionsMetActions.Add(new AbilityMoveTransformAction { MoveDirection = Vector3.forward });
			});
			// What the tutorial's enemies strike with: slow and weak enough for somebody's first fight.
			AbilityOnHitEvent clumsyHit = Strike("Clumsy Blow Impact", Damage(4, physicalDamage), Sparks(0.4f));
			events.Remove(clumsyHit);
			SaveAbility(StartingAbilityFolder, "Clumsy Blow", a =>
			{
				a.Description = "A wild swing: 4 physical damage.";
				Blow(a, punch, 0.5f, 2.5f, 0);
				a.ActivationConditions.Clear();
				a.AdditionalEventSlots = 0;
				a.OnHitEvents.Add(clumsyHit);
			});
			AbilityOnHitEvent orbHit = Strike("Ember Orb Impact", Damage(6, fireDamage));
			events.Remove(orbHit);
			SaveAbility(StartingAbilityFolder, "Ember Orb", a =>
			{
				a.Description = "A small flame that hangs in the air where you make it. 6 fire damage to whoever touches it. Add Forward Motion to send it flying.";
				Dart(a, emberDart, 0.6f, 3f, 8);
				a.Price = EmberOrbPrice;
				a.Speed = 16f;
				a.LifeTime = 1.6f;
				a.OnTickEvents.Clear();
				a.OnHitEvents.Add(orbHit);
				a.OnDestroyEvents.Add(fireImpact);
			});
		}

		/// <summary>One blow at arm's length, with Punch's reach.</summary>
		private static void Blow(AbilityTemplate a, GameObject volume, float windUp, float cooldown, int staminaCost)
		{
			a.AbilityObjectPrefab = volume;
			a.AbilitySpawnTarget = AbilitySpawnTarget.Forward;
			a.Type = AbilityType.GroundedPhysical;
			a.ActivationTime = windUp;
			a.LifeTime = 0.05f;
			a.Cooldown = cooldown;
			a.HitCount = 1;
			a.AdditionalEventSlots = 1;
			a.ActivationConditions.Add(Cost(stamina, staminaCost));
		}

		/// <summary>An unseen object that carries an area to everyone who watches; its spawn event does the work.</summary>
		private static void InFront(AbilityTemplate a, GameObject pulse, AbilityType type, float windUp, float cooldown, HasResourceCondition cost)
		{
			a.AbilityObjectPrefab = pulse;
			a.AbilitySpawnTarget = AbilitySpawnTarget.PointBlank;
			a.Type = type;
			a.ActivationTime = windUp;
			a.Speed = 0f;
			a.LifeTime = 0.5f;
			a.Cooldown = cooldown;
			a.HitCount = 1;
			a.AdditionalEventSlots = 1;
			a.ActivationConditions.Add(cost);
		}

		/// <summary>A small, quick projectile: 20 m/s for 1.25 s (25 m).</summary>
		private static void Dart(AbilityTemplate a, GameObject projectile, float cast, float cooldown, int manaCost)
		{
			a.AbilityObjectPrefab = projectile;
			a.AbilitySpawnTarget = AbilitySpawnTarget.SpawnerWithCameraRotation;
			a.Type = AbilityType.GroundedMagic;
			a.ActivationTime = cast;
			a.Speed = 20f;
			a.LifeTime = 1.25f;
			a.Cooldown = cooldown;
			a.HitCount = 1;
			a.AdditionalEventSlots = 1;
			a.ActivationConditions.Add(Cost(mana, manaCost));
			a.OnTickEvents.Add(projectileMove);
		}
	}
}
