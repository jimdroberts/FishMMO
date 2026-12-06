using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Managing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/admin simulate &lt;count&gt; ... connected combat</c>: connected simulated players that fight as well as walk. Each
	/// knows the projectile abilities of the game's own combat NPC kits and, every few seconds, stands, aims at another
	/// player near it and casts one, through its input as a client's key press arrives.
	/// </summary>
	/// <remarks>
	/// What a walking run never does, and this measures: the cast state machine and its cooldowns, ability objects and their
	/// sweeps in each caster's rewound view, hits resolved against players, the cast and hit messages, and mana that moves
	/// and regenerates. The players stay immortal, as in a walking run, so a hit ends where damage would begin: health
	/// never moves and nobody dies (a death would reach systems that keep real characters).
	/// </remarks>
	public partial class StaffSystem
	{
		/// <summary>Seconds between a fighter's casts.</summary>
		private const float HarnessCastMinSeconds = 2f;
		private const float HarnessCastMaxSeconds = 4f;

		/// <summary>How far a fighter picks an opponent from, and how many players it looks at to find a near one.</summary>
		private const float HarnessOpponentMetres = 30f;
		private const int HarnessOpponentLooks = 24;

		/// <summary>Where a player aims from and at, above its feet.</summary>
		private const float HarnessEyeMetres = 1.6f;
		private const float HarnessChestMetres = 1.0f;

		/// <summary>The longest a fighter stands for one cast.</summary>
		private const float HarnessLongestCastSeconds = 3f;

		/// <summary>The projectile abilities fighters are given, from the combat NPCs' kits; made once.</summary>
		private List<AbilityTemplate> harnessAttacks;

		/// <summary>Casts the connected fighters have asked for.</summary>
		private long harnessCastsAsked;

		/// <summary>Finds the fighters' abilities. Null when there are some, else what is wrong.</summary>
		private string PrepareConnectedFight(NetworkManager networkManager)
		{
			if (harnessAttacks == null)
			{
				if (!AIBrainHost.TryGet(networkManager, out AIBrainHost host) || host.Catalogue == null)
				{
					return "This server has no AI brain host; connected players have no combat kit to borrow.";
				}
				harnessAttacks = new List<AbilityTemplate>();
				foreach (SimulatedCombatKit kit in SimulatedCombatKits(host.Catalogue))
				{
					foreach (CachedScriptableObject entry in kit.Abilities)
					{
						if (entry is AbilityTemplate template && IsHarnessAttack(template) && !harnessAttacks.Contains(template))
						{
							harnessAttacks.Add(template);
						}
					}
				}
			}
			return harnessAttacks.Count > 0 ? null : "No combat NPC kit has an aimed projectile ability; connected players have nothing to cast.";
		}

		/// <summary>True for an ability a fighter can cast by aiming: a world object launched along the aim, with no target to pick.</summary>
		internal static bool IsHarnessAttack(AbilityTemplate template) =>
			AbilityObject.SpawnsWorldObject(template) && !template.RequiresTarget &&
			template.AbilitySpawnTarget == AbilitySpawnTarget.SpawnerWithCameraRotation;

		/// <summary>Makes a spawned connected player a fighter: it learns the attacks and may strike neutral players. Both go with the body's reset when it returns to the pool.</summary>
		private void ArmConnectedFighter(ConnectedSimulatedPlayer player, double now)
		{
			if (!player.Character.TryGet(out IAbilityKnowledgeController knowledge))
			{
				return;
			}
			for (int i = 0; i < harnessAttacks.Count; ++i)
			{
				var ability = new Ability((long)harnessAttacks[i].ID, harnessAttacks[i]);
				knowledge.LearnAbility(ability);
				player.Attacks.Add(ability);
			}
			if (player.Character.TryGet(out IFactionController faction))
			{
				faction.TrySetAggression(true, out _);
			}
			player.NextAttack = player.Attacks.Count > 0 ? UnityEngine.Random.Range(0, player.Attacks.Count) : 0;
			// Spread over the interval, so the crowd does not cast on one tick.
			player.NextCastAt = now + UnityEngine.Random.Range(0f, HarnessCastMaxSeconds);
		}

		/// <summary>
		/// A fighter's part of its input for this tick: the cast it starts, and while it casts, its aim at its opponent and
		/// no movement. Leaves the walking input alone otherwise.
		/// </summary>
		private void AddFightInput(ConnectedSimulatedPlayer player, Vector3 position, double now, ref CharacterReplicateData data)
		{
			if (player.Attacks.Count == 0)
			{
				return;
			}
			if (now >= player.NextCastAt)
			{
				player.NextCastAt = now + UnityEngine.Random.Range(HarnessCastMinSeconds, HarnessCastMaxSeconds);
				player.Opponent = FindHarnessOpponent(player, position);
				if (player.Opponent != null)
				{
					Ability attack = player.Attacks[player.NextAttack];
					player.NextAttack = (player.NextAttack + 1) % player.Attacks.Count;
					data.QueuedAbilityID = attack.ID;
					player.AimUntil = now + Mathf.Clamp(attack.ActivationTime, 0f, HarnessLongestCastSeconds) + 0.2f;
					RefillHarnessMana(player.Character);
					harnessCastsAsked++;
				}
			}
			data.ActivationFlags = 1 << (int)AbilityActivationFlags.IsActualData;
			if (now >= player.AimUntil || player.Opponent == null || player.Opponent.Instance == null || !player.Opponent.Instance.IsSpawned)
			{
				return;
			}
			Vector3 aim = player.Opponent.Character.Transform.position + Vector3.up * HarnessChestMetres - (position + Vector3.up * HarnessEyeMetres);
			if (aim.sqrMagnitude > 0.0001f)
			{
				data.AimDirection = AimDirectionCompression.Quantize(aim.normalized);
			}
			data.MoveAxisForward = MoveAxisCompression.Decode(MoveAxisCompression.Encode(0f));
		}

		/// <summary>The nearest of a few players picked at random from the fighter's own scene copy, within reach; null for none.</summary>
		/// <remarks>A few, not all: the search is the harness's own cost, and it runs on the thread being measured.</remarks>
		private ConnectedSimulatedPlayer FindHarnessOpponent(ConnectedSimulatedPlayer player, Vector3 position)
		{
			ConnectedSimulatedPlayer best = null;
			float bestSqr = HarnessOpponentMetres * HarnessOpponentMetres;
			for (int look = 0; look < HarnessOpponentLooks; ++look)
			{
				ConnectedSimulatedPlayer other = connectedPlayers[UnityEngine.Random.Range(0, connectedPlayers.Count)];
				if (ReferenceEquals(other, player) || other.Scene != player.Scene || other.Instance == null || !other.Instance.IsSpawned)
				{
					continue;
				}
				float sqr = (other.Character.Transform.position - position).sqrMagnitude;
				if (sqr < bestSqr)
				{
					bestSqr = sqr;
					best = other;
				}
			}
			return best;
		}

		/// <summary>Mana back to full once it is under half, so a fighter never stops for want of it.</summary>
		private static void RefillHarnessMana(IPlayerCharacter character)
		{
			if (character.TryGet(out ICharacterAttributeController attributes) && attributes.TryGetManaAttribute(out CharacterResourceAttribute mana) &&
				mana.CurrentValue < mana.FinalValue * 0.5f)
			{
				mana.SetCurrentValue(mana.FinalValue);
			}
		}

		/// <summary>Casts asked for, then the ability objects' spawns, steps and step time (microseconds), so far.</summary>
		private long[] FightStats() => new[]
		{
			harnessCastsAsked,
			AbilityObject.ServerObjectsSpawned,
			AbilityObject.ServerObjectSteps,
			(long)(AbilityObject.ServerStepMilliseconds * 1000.0),
			RewoundBodies.Queries,
			RewoundBodies.Placements,
			RewoundBodies.Declined,
			LagCompensationRegistry.RewindsOpened,
		};

		/// <summary>The ability objects' line of a run's report.</summary>
		private string DescribeFight(long[] atStart, double seconds)
		{
			if (atStart == null || seconds <= 0.0)
			{
				return "Ability objects: not measured.";
			}
			long[] now = FightStats();
			long steps = now[2] - atStart[2];
			double milliseconds = (now[3] - atStart[3]) / 1000.0;
			return $"Ability objects: {now[0] - atStart[0]} casts asked by connected players, {now[1] - atStart[1]} objects spawned, {steps} steps " +
				$"({steps / seconds:0} a second), {(steps > 0 ? milliseconds * 1000.0 / steps : 0.0):0.0} us each, {milliseconds / seconds:0.00} ms of every second. " +
				$"Rewound hit checks: {now[4] - atStart[4]} by stand-ins ({(double)(now[5] - atStart[5]) / System.Math.Max(1L, now[4] - atStart[4]):0.00} placed each), " +
				$"{now[6] - atStart[6]} declined; {now[7] - atStart[7]} rewinds moved characters ({(now[7] - atStart[7]) / seconds:0.0} a second, two physics syncs each).";
		}
	}
}
