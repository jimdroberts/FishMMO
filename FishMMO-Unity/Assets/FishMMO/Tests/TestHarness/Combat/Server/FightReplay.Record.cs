#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// What a fight is written down from: the events the server raises, and what can be seen of every player after each tick.
	/// </summary>
	/// <remarks>
	/// Buffs and ability objects are looked at, not listened to. A listener to the buffs' tick event makes every buff take every
	/// step the long way, which no live server does, and an ability object raises no event when it turns or ends.
	/// </remarks>
	public sealed partial class FightReplay
	{
		/// <summary>One buff as it was after the last tick.</summary>
		private struct SeenBuff
		{
			public string Name;
			public int Stacks, Ticks, Charges;
			public uint Expiry;
		}

		/// <summary>One ability object as it was after the last tick; the object's own fields can be read after it ended.</summary>
		private sealed class SeenObject
		{
			public AbilityObject Object;
			public string Name;
			public int HitCount;
			public uint TurnedAt;
			/// <summary>A swing that lives no longer than a few hundredths of a second: noted in <see cref="Swings"/>.</summary>
			public bool Swing;
			public ICharacter Opponent;
			public string AbilityName;
			public float Distance, Angle;
		}

		/// <summary>A melee swing as it was launched and as it ended, for comparing what decides whether swings land.</summary>
		public struct MeleeSwing
		{
			public string Ability;
			/// <summary>From the swinger to its opponent on the ground, metres, when the swing was first seen and when it ended.</summary>
			public float Distance, DistanceAtEnd;
			/// <summary>Between where the swinger faced and where its opponent stood, degrees, when the swing was first seen.</summary>
			public float Angle;
			public string End;
		}

		/// <summary>Every melee swing of the fight and how it ended.</summary>
		public readonly List<MeleeSwing> Swings = new List<MeleeSwing>();

		private static bool IsSwing(AbilityObject one) => one.Ability != null && one.Ability.Speed <= 0f && one.Ability.LifeTime > 0f && one.Ability.LifeTime <= 0.06f;

		private static void Measure(Player player, ICharacter opponent, out float distance, out float angle)
		{
			distance = -1f;
			angle = -1f;
			if (opponent == null || opponent.Transform == null || player.Character == null)
			{
				return;
			}
			Vector3 to = opponent.Transform.position - player.Character.Transform.position;
			to.y = 0f;
			distance = to.magnitude;
			Vector3 facing = player.Character.Transform.forward;
			facing.y = 0f;
			angle = to.sqrMagnitude > 0.0001f && facing.sqrMagnitude > 0.0001f ? Vector3.Angle(facing, to) : 0f;
		}

		private FieldInfo endedOnCharacter, currentAbility;
		private bool subscribed;

		private void Subscribe(bool on)
		{
			if (on == subscribed)
			{
				return;
			}
			subscribed = on;
			if (on)
			{
				ICharacterDamageController.OnDamaged += OnDamaged;
				ICharacterDamageController.OnAttackAbsorbed += OnAbsorbed;
				ICharacterDamageController.OnHealed += OnHealed;
				ICharacterDamageController.OnKilled += OnKilled;
				IBuffController.OnAddBuff += OnAddBuff;
				IBuffController.OnAddDebuff += OnAddBuff;
				IBuffController.OnRemoveBuff += OnRemoveBuff;
				IBuffController.OnRemoveDebuff += OnRemoveBuff;
				Trigger.OnExecuted += OnExecuted;
				if (settings.HearBuffTicks)
				{
					IBuffController.OnBuffTick += HearBuffTick;
				}
			}
			else
			{
				ICharacterDamageController.OnDamaged -= OnDamaged;
				ICharacterDamageController.OnAttackAbsorbed -= OnAbsorbed;
				ICharacterDamageController.OnHealed -= OnHealed;
				ICharacterDamageController.OnKilled -= OnKilled;
				IBuffController.OnAddBuff -= OnAddBuff;
				IBuffController.OnAddDebuff -= OnAddBuff;
				IBuffController.OnRemoveBuff -= OnRemoveBuff;
				IBuffController.OnRemoveDebuff -= OnRemoveBuff;
				Trigger.OnExecuted -= OnExecuted;
				IBuffController.OnBuffTick -= HearBuffTick;
			}
		}

		private string Name(ICharacter character) =>
			character == null ? "nobody" : byCharacter.TryGetValue(character, out Player player) ? $"{player.Copy}.{player.Number}" :
			monsterByCharacter.TryGetValue(character, out Monster monster) ? $"{monster.Copy}.npc{monster.Number}" : "stranger";

		/// <summary>Files an event under the copy of the first of the two that is a player of this fight.</summary>
		private void Note(string kind, ICharacter subject, ICharacter other, string detail)
		{
			if ((subject != null && byCharacter.TryGetValue(subject, out Player player)) || (other != null && byCharacter.TryGetValue(other, out player)))
			{
				int about = subject != null && monsterByCharacter.TryGetValue(subject, out Monster hurt) ? settings.PlayersPerCopy + hurt.Number : player.Number;
				transcript.Event(player.Copy, transport.CurrentTick, about, kind, $"{Name(subject)} {Name(other)} {detail}");
			}
			else if (subject != null && monsterByCharacter.TryGetValue(subject, out Monster monster))
			{
				transcript.Event(monster.Copy, transport.CurrentTick, settings.PlayersPerCopy + monster.Number, "npc " + kind, $"{Name(subject)} {Name(other)} {detail}");
			}
		}

		/// <summary>The same, of one player's own.</summary>
		private void NoteSeen(Player player, string kind, string detail) =>
			transcript.Event(player.Copy, transport.CurrentTick, player.Number, kind, $"{player.Copy}.{player.Number} {detail}");

		private void OnDamaged(ICharacter attacker, ICharacter defender, int amount, DamageAttributeTemplate type)
		{
			Note("damage", defender, attacker, $"{amount} {(type != null ? type.name : "-")}");
			if (defender != null && byCharacter.TryGetValue(defender, out Player player))
			{
				transcript.Amount(player.Copy, player.Number, "health lost", amount);
			}
		}

		private void OnAbsorbed(ICharacter attacker, ICharacter defender) => Note("absorb", defender, attacker, "");
		private void OnHealed(ICharacter healer, ICharacter target, int amount) => Note("heal", target, healer, amount.ToString());
		private void OnAddBuff(IBuffController controller, Buff buff) => Note("buff+", controller?.Character, null, $"{buff?.Template?.name} x{buff?.Stacks} until {buff?.ExpiryTick}");
		private void OnRemoveBuff(IBuffController controller, Buff buff) => Note("buff-", controller?.Character, null, buff?.Template?.name);
		private void OnExecuted(Trigger trigger, EventData data) => Note("trigger", data?.Initiator, null, trigger != null ? trigger.name : "-");
		private static void HearBuffTick(IBuffController controller, Buff buff, uint tick) { }

		private void OnKilled(ICharacter killer, ICharacter victim)
		{
			Note("kill", victim, killer, "");
			// The server's death rules, without the ones that need a database: buffs end; the dead rise again a moment later.
			if (victim.TryGet(out IBuffController buffs))
			{
				buffs.RemoveAll();
			}
			if (byCharacter.TryGetValue(victim, out Player player))
			{
				player.ReviveTick = timeManager.LocalTick + ReviveAfterTicks;
			}
			else if (monsterByCharacter.TryGetValue(victim, out Monster monster))
			{
				transcript.Event(monster.Copy, transport.CurrentTick, settings.PlayersPerCopy + monster.Number, "npc death", Name(victim));
				monster.Gone = true;
				monster.Npc.Despawn();
			}
		}

		// ── After each tick ─────────────────────────────────────────────────────────

		private void RecordState()
		{
			foreach (Player player in players)
			{
				// The server logs a controller that throws and carries on: two fights in which nobody can move are the same too.
				if ((bool)replicateFailed.GetValue(player.Prediction))
				{
					throw new InvalidOperationException($"A controller of player {player.Copy}.{player.Number} threw in its tick (CharacterPredictionController.ReportReplicateFailure): {replicateFailure.GetValue(player.Prediction)}");
				}
				Transform body = player.Character.Transform;
				player.Attributes.TryGetManaAttribute(out CharacterResourceAttribute mana);
				player.Attributes.TryGetStaminaAttribute(out CharacterResourceAttribute stamina);
				object casting = activation.GetValue(player.Casting);
				long cast = (long)currentAbility.GetValue(casting);
				if (cast != player.LastCast && player.Casting.IsActivating)
				{
					NoteSeen(player, "cast", AbilityName(player, cast));
				}
				player.LastCast = cast;
				transcript.State(player.Copy, player.Number, new FightTranscript.PlayerState
				{
					Tick = transport.CurrentTick,
					Position = body.position,
					Rotation = body.rotation,
					Health = player.Damage.ResourceInstance.CurrentValue,
					Mana = mana != null ? mana.CurrentValue : 0f,
					Stamina = stamina != null ? stamina.CurrentValue : 0f,
					Seed = (int)activationSeed.GetValue(casting),
					Cast = player.Casting.IsActivating ? cast : 0L,
					Buffs = LookAtBuffs(player),
					Objects = LookAtObjects(player),
				});
			}
			foreach (Monster monster in monsters)
			{
				var state = new FightTranscript.PlayerState { Tick = transport.CurrentTick };
				if (!monster.Gone)
				{
					state.Position = monster.Npc.Transform.position;
					state.Rotation = monster.Npc.Transform.rotation;
					state.Health = monster.Damage.ResourceInstance.CurrentValue;
					if (monster.Brain != null && monster.Brain.Formation != null && ReferenceEquals(monster.Brain.CurrentState, monster.Brain.PatrolState))
					{
						transcript.Amount(monster.Copy, settings.PlayersPerCopy + monster.Number, "patrol steps", 1);
					}
				}
				transcript.State(monster.Copy, settings.PlayersPerCopy + monster.Number, state);
			}
		}

		private static string AbilityName(Player player, long id)
		{
			foreach (Ability ability in player.Attacks)
			{
				if (ability.ID == id)
				{
					return ability.Template.name;
				}
			}
			return id.ToString();
		}

		private static ulong Mix(ulong hash, uint value)
		{
			for (int shift = 0; shift < 32; shift += 8)
			{
				hash = (hash ^ ((value >> shift) & 0xFFu)) * 1099511628211UL;
			}
			return hash;
		}

		private static ulong Mix(ulong hash, float value) => Mix(hash, unchecked((uint)BitConverter.SingleToInt32Bits(value)));

		private static ulong Mix(ulong hash, Vector3 value) => Mix(Mix(Mix(hash, value.x), value.y), value.z);

		private readonly List<int> goneBuffs = new List<int>();

		/// <summary>
		/// Writes down what became of a player's buffs in this tick: a stack more or less, a renewal, a periodic effect, a charge
		/// spent, an end. Returns a hash over all of them.
		/// </summary>
		private ulong LookAtBuffs(Player player)
		{
			uint tick = transport.CurrentTick;
			// A read: it does not count as a change to the buffs.
			SortedDictionary<int, Buff> now = BuffController.ReadBuffs(player.Buffs);
			goneBuffs.Clear();
			foreach (KeyValuePair<int, SeenBuff> pair in player.SeenBuffs)
			{
				if (!now.ContainsKey(pair.Key))
				{
					goneBuffs.Add(pair.Key);
				}
			}
			foreach (int id in goneBuffs)
			{
				SeenBuff was = player.SeenBuffs[id];
				player.SeenBuffs.Remove(id);
				// Its timers count in the player's input ticks, which run a little ahead of the server's.
				string end = !player.Damage.IsAlive ? "buff lost in death" : was.Expiry <= tick + InputLeadTicks + 1u ? "buff expired" : "buff cut";
				NoteSeen(player, end, $"{was.Name}, until {was.Expiry}");
			}
			ulong hash = 14695981039346656037UL;
			foreach (KeyValuePair<int, Buff> pair in now)
			{
				Buff buff = pair.Value;
				var seen = new SeenBuff
				{
					Name = buff.Template != null ? buff.Template.name : "-",
					Stacks = buff.Stacks,
					Ticks = buff.TickCount,
					Charges = buff.RemainingCharges,
					Expiry = buff.ExpiryTick,
				};
				if (player.SeenBuffs.TryGetValue(pair.Key, out SeenBuff was))
				{
					if (seen.Ticks != was.Ticks)
					{
						NoteSeen(player, "buff tick", $"{seen.Name} {seen.Ticks}, next at {buff.NextTickTick}");
					}
					if (seen.Charges != was.Charges)
					{
						NoteSeen(player, "buff charge", $"{seen.Name} {was.Charges} to {seen.Charges}");
					}
					if (seen.Stacks > was.Stacks)
					{
						NoteSeen(player, "buff stack", $"{seen.Name} x{seen.Stacks} until {seen.Expiry}");
					}
					else if (seen.Stacks < was.Stacks)
					{
						NoteSeen(player, "buff unstack", $"{seen.Name} x{seen.Stacks} until {seen.Expiry}");
					}
					else if (seen.Expiry != was.Expiry)
					{
						NoteSeen(player, "buff refresh", $"{seen.Name} until {seen.Expiry}");
					}
				}
				player.SeenBuffs[pair.Key] = seen;
				hash = Mix(Mix(hash, unchecked((uint)pair.Key)), unchecked((uint)seen.Stacks));
				hash = Mix(Mix(hash, seen.Expiry), buff.NextTickTick);
				hash = Mix(Mix(hash, unchecked((uint)seen.Ticks)), unchecked((uint)seen.Charges));
			}
			return now.Count > 0 ? hash : 0UL;
		}

		private readonly List<AbilityObject> newObjects = new List<AbilityObject>();

		/// <summary>
		/// Writes down what became of a player's ability objects in this tick, and which are new. Returns a hash over those in
		/// the world. An object made in a tick takes its first step in the next, so each is seen at least once.
		/// </summary>
		private ulong LookAtObjects(Player player)
		{
			for (int i = 0; i < player.SeenObjects.Count; i++)
			{
				if (!Follow(player, player.SeenObjects[i]))
				{
					player.SeenObjects.RemoveAt(i--);
				}
			}
			newObjects.Clear();
			foreach (Ability ability in player.Attacks)
			{
				if (ability.Objects == null || ability.Objects.Count == 0)
				{
					continue;
				}
				foreach (Dictionary<int, AbilityObject> container in ability.Objects.Values)
				{
					foreach (AbilityObject one in container.Values)
					{
						if (one is not null && !one.IsDestroyed && !IsSeen(player, one))
						{
							newObjects.Add(one);
						}
					}
				}
			}
			// By what the cast gave them: the dictionaries' order is not part of a fight.
			newObjects.Sort((a, b) => a.ContainerID != b.ContainerID ? a.ContainerID.CompareTo(b.ContainerID) : a.ID.CompareTo(b.ID));
			foreach (AbilityObject one in newObjects)
			{
				var seen = new SeenObject
				{
					Object = one,
					Name = $"{one.Ability.Template.name} #{++player.ObjectsSeen}",
					HitCount = one.HitCount,
					TurnedAt = one.PreRedirectElapsedTicks,
				};
				if (IsSwing(one))
				{
					seen.Swing = true;
					seen.Opponent = player.Opponent;
					seen.AbilityName = one.Ability.Template.name;
					Measure(player, seen.Opponent, out seen.Distance, out seen.Angle);
				}
				player.SeenObjects.Add(seen);
				NoteSeen(player, one.IsForkChild ? "fork" : "launch", $"{seen.Name} at {Exact(one.SpawnPosition)}");
			}
			ulong hash = 14695981039346656037UL;
			foreach (SeenObject seen in player.SeenObjects)
			{
				AbilityObject one = seen.Object;
				Transform at = one.Transform != null ? one.Transform : one.transform;
				hash = Mix(Mix(Mix(hash, at.position), one.SpawnPosition), at.forward);
				hash = Mix(Mix(Mix(hash, unchecked((uint)one.HitCount)), one.ElapsedTicks), one.RemainingLifeTime);
			}
			return player.SeenObjects.Count > 0 ? hash : 0UL;
		}

		private static bool IsSeen(Player player, AbilityObject one)
		{
			foreach (SeenObject seen in player.SeenObjects)
			{
				if (ReferenceEquals(seen.Object, one))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>What one object did in this tick; false when it ended.</summary>
		private bool Follow(Player player, SeenObject seen)
		{
			AbilityObject one = seen.Object;
			bool ended = one.IsDestroyed || one == null;
			int spent = seen.HitCount - one.HitCount;
			if (one.PreRedirectElapsedTicks != seen.TurnedAt)
			{
				// A bounce costs a hit; a parry does not.
				NoteSeen(player, spent > 0 ? "ricochet" : "deflect", $"{seen.Name} at {Exact(one.SpawnPosition)}");
			}
			else if (spent > 0 && !ended)
			{
				NoteSeen(player, "pierce", $"{seen.Name}, {one.HitCount} left");
			}
			seen.HitCount = one.HitCount;
			seen.TurnedAt = one.PreRedirectElapsedTicks;
			if (!ended)
			{
				return true;
			}
			bool onCharacter = (bool)endedOnCharacter.GetValue(one);
			string end = one.HitCount < 1 ? (onCharacter ? "strike" : "scenery") : onCharacter ? "shielded" : one.RemainingLifeTime <= 0f ? "flew past" : "removed";
			NoteSeen(player, end, $"{seen.Name} after {one.PreRedirectElapsedTicks + one.ElapsedTicks} steps");
			if (seen.Swing)
			{
				Measure(player, seen.Opponent, out float distanceAtEnd, out _);
				Swings.Add(new MeleeSwing
				{
					Ability = seen.AbilityName,
					Distance = seen.Distance,
					DistanceAtEnd = distanceAtEnd,
					Angle = seen.Angle,
					End = end,
				});
			}
			return false;
		}

		private static string Exact(Vector3 at) => $"({at.x:R}, {at.y:R}, {at.z:R})";
	}
}
#endif
