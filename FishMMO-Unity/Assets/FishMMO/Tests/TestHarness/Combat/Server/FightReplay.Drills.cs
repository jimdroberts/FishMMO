#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// Puts the players through <see cref="FightDrill"/>s. Every copy goes through all of them in the same order, each from
	/// another one on, so that at any moment the copies do different things.
	/// </summary>
	public sealed partial class FightReplay
	{
		/// <summary>From when the players are on their marks: their history, which hits are judged by, has to hold them there too.</summary>
		private const uint SettleTicks = 20;
		/// <summary>How far off its mark a player must be at the end of a drill to count as shifted, metres.</summary>
		private const float Shifted = 0.25f;
		/// <summary>Ticks between a player's leaving one copy and its coming in to the next.</summary>
		private const uint TravelTicks = 10;
		private const float VisitSeconds = 3f;

		/// <summary>One cast asked of a player, in ticks.</summary>
		private struct DrillCast
		{
			public uint Press, Release, AimUntil;
			public Ability Ability;
			public int Target;
			public Vector3 Direction;
		}

		/// <summary>Where one copy is in its round of the drills.</summary>
		private sealed class DrillRound
		{
			public int Copy, Done;
			public FightDrill Now;
			public uint Go, End;
			public readonly List<FightDrill.Order> Moves = new List<FightDrill.Order>();
			public int Visits;
		}

		/// <summary>A player between two copies, or a visitor due to leave.</summary>
		private struct Traveller
		{
			public uint At;
			public int Copy;
			public Player Visitor;
		}

		private readonly List<DrillRound> rounds = new List<DrillRound>();
		private readonly List<Traveller> travellers = new List<Traveller>();
		/// <summary>Where a player from another copy comes in: away from the drills and from those who wait.</summary>
		private static readonly Vector3 Arrival = new Vector3(-30f, 0f, 30f);

		private uint ToTicks(float seconds) => (uint)Mathf.RoundToInt(seconds * timeManager.TickRate);

		private int VisitsPerCopy()
		{
			int visits = 0;
			if (settings.Drills != null)
			{
				foreach (FightDrill drill in settings.Drills)
				{
					foreach (FightDrill.Order order in drill.Orders)
					{
						visits += order.Kind == FightDrill.OrderKind.ChangeCopy ? 1 : 0;
					}
				}
			}
			return visits;
		}

		/// <summary>Sets every copy to its first drill; returns how many ticks all of them take.</summary>
		private int BeginDrills()
		{
			if (settings.PlayersPerCopy < FightDrill.Team)
			{
				throw new InvalidOperationException($"The drills need {FightDrill.Team} players in each copy, not {settings.PlayersPerCopy}.");
			}
			uint ticks = 0;
			foreach (FightDrill drill in settings.Drills)
			{
				ticks += SettleTicks + ToTicks(drill.Seconds);
			}
			for (int copy = 0; copy < settings.Copies; copy++)
			{
				rounds.Add(new DrillRound { Copy = copy, End = timeManager.LocalTick });
			}
			return (int)ticks;
		}

		/// <summary>
		/// Between two ticks, as the server's own systems do it: ends and begins drills, and lets players come and go. Does
		/// nothing in a fight at random.
		/// </summary>
		private void Direct()
		{
			uint tick = timeManager.LocalTick;
			transport.CurrentTick = tick;
			foreach (DrillRound round in rounds)
			{
				if (tick == round.End)
				{
					EndDrill(round);
					if (round.Done < settings.Drills.Count)
					{
						BeginDrill(round, tick);
					}
				}
				for (int i = 0; i < round.Moves.Count; i++)
				{
					FightDrill.Order move = round.Moves[i];
					if (tick == round.Go + ToTicks(move.At))
					{
						Move(round, move, tick);
					}
				}
			}
			for (int i = 0; i < travellers.Count; i++)
			{
				Traveller traveller = travellers[i];
				if (tick < traveller.At)
				{
					continue;
				}
				travellers.RemoveAt(i--);
				if (traveller.Visitor != null)
				{
					Leave(traveller.Visitor);
					continue;
				}
				Visit(traveller.Copy, tick);
			}
		}

		private void EndDrill(DrillRound round)
		{
			if (round.Now == null)
			{
				return;
			}
			foreach (Player player in players)
			{
				if (player.Copy != round.Copy || !player.OnMark)
				{
					continue;
				}
				Vector3 off = player.Character.Transform.position - player.Mark;
				off.y = 0f;
				if (off.magnitude > Shifted)
				{
					NoteSeen(player, "shifted", $"by {off.magnitude:R}");
				}
			}
			transcript.BeginScope(round.Copy, null);
			round.Now = null;
		}

		private void BeginDrill(DrillRound round, uint tick)
		{
			int count = settings.Drills.Count;
			FightDrill drill = settings.Drills[(round.Copy * count / settings.Copies + round.Done) % count];
			round.Done++;
			round.Go = tick + SettleTicks;
			round.End = round.Go + ToTicks(drill.Seconds);
			round.Moves.Clear();
			foreach (Player player in players)
			{
				if (player.Copy == round.Copy && player.Number < settings.PlayersPerCopy)
				{
					Freshen(player);
				}
			}
			round.Now = drill;
			transcript.BeginScope(round.Copy, drill.Name);
			transcript.Event(round.Copy, tick, -1, "drill", drill.Name);
			foreach (FightDrill.Mark mark in drill.Marks)
			{
				Player player = InPlace(round.Copy, mark.Player);
				Put(player, mark.Position);
				if (mark.Health > 0f)
				{
					player.Damage.ResourceInstance.SetCurrentValue(mark.Health);
				}
			}
			foreach (FightDrill.Order order in drill.Orders)
			{
				if (order.Kind != FightDrill.OrderKind.Cast)
				{
					round.Moves.Add(order);
					continue;
				}
				Player player = InPlace(round.Copy, order.Player);
				DrillCast cast = CastOf(player, order.Ability, round.Go + ToTicks(order.At), ToTicks(order.Hold), order.Target, order.Direction);
				int last = player.Casts.Count - 1;
				if (last >= 0 && player.Casts[last].AimUntil > cast.Press)
				{
					// Still following the last shot when the next is due: the next one has it.
					DrillCast before = player.Casts[last];
					before.AimUntil = cast.Press;
					player.Casts[last] = before;
				}
				player.Casts.Add(cast);
			}
		}

		private Player InPlace(int copy, int number)
		{
			foreach (Player player in players)
			{
				if (player.Copy == copy && player.Number == number)
				{
					return player;
				}
			}
			throw new InvalidOperationException($"Copy {copy} has no player {number}.");
		}

		private DrillCast CastOf(Player player, string name, uint press, uint hold, int target, Vector3 direction)
		{
			foreach (Ability ability in player.Attacks)
			{
				if (ability.Template.name == name)
				{
					return new DrillCast
					{
						Ability = ability,
						Press = press,
						Release = press + hold,
						// Until it has left the hand, and a moment longer.
						AimUntil = press + Math.Max(hold, ToTicks(ability.ActivationTime)) + AimAfterCastTicks,
						Target = target,
						Direction = direction,
					};
				}
			}
			throw new InvalidOperationException($"No player knows {name}: it is not in the combat simulation's roster.");
		}

		/// <summary>As one who has just come in: alive and whole, with no buffs and no cooldowns, waiting out of the way.</summary>
		private void Freshen(Player player)
		{
			if (!player.Damage.IsAlive)
			{
				player.Damage.Revive(null, player.Damage.ResourceInstance.FinalValue);
			}
			player.ReviveTick = 0u;
			player.Buffs.RemoveAll();
			// Their end is the script's doing, not the fight's.
			player.SeenBuffs.Clear();
			if (player.Character.TryGet(out ICooldownController cooldowns))
			{
				cooldowns.Clear();
			}
			player.Damage.ResourceInstance.SetCurrentValue(player.Damage.ResourceInstance.FinalValue);
			if (player.Attributes.TryGetManaAttribute(out CharacterResourceAttribute mana))
			{
				mana.SetCurrentValue(mana.FinalValue);
			}
			if (player.Attributes.TryGetStaminaAttribute(out CharacterResourceAttribute stamina))
			{
				stamina.SetCurrentValue(stamina.FinalValue);
			}
			player.Casts.Clear();
			Put(player, FightDrill.Waiting(player.Number));
			player.OnMark = false;
		}

		/// <summary>Set down, at rest, as the server moves a player within a scene.</summary>
		private static void Put(Player player, Vector3 position)
		{
			player.Character.Motor.SetPositionAndRotationAndVelocity(position, player.Character.Transform.rotation, Vector3.zero);
			player.Mark = position;
			player.OnMark = true;
		}

		private void Move(DrillRound round, FightDrill.Order move, uint tick)
		{
			switch (move.Kind)
			{
				case FightDrill.OrderKind.Leave:
					Leave(InPlace(round.Copy, move.Player));
					return;
				case FightDrill.OrderKind.ChangeCopy:
					Leave(InPlace(round.Copy, move.Player));
					travellers.Add(new Traveller { At = tick + TravelTicks, Copy = (round.Copy + 1) % settings.Copies });
					return;
				case FightDrill.OrderKind.Return:
					Player player = Join(round.Copy, move.Player, FightDrill.Waiting(move.Player));
					NoteSeen(player, "join", "");
					return;
			}
		}

		/// <summary>A player from another copy comes in, away from the drills, shoots once into the open and goes again.</summary>
		private void Visit(int copy, uint tick)
		{
			DrillRound round = rounds[copy];
			Player visitor = Join(copy, settings.PlayersPerCopy + settings.NpcsPerCopy + round.Visits++, Arrival);
			NoteSeen(visitor, "join", "from another copy");
			visitor.Casts.Add(CastOf(visitor, "Orc Firebolt", tick + SettleTicks, 0u, -1, Vector3.left));
			travellers.Add(new Traveller { At = tick + ToTicks(VisitSeconds), Copy = copy, Visitor = visitor });
		}

		/// <summary>Standing still, looking where the next cast goes, with the key down when the script says.</summary>
		private void QueueDrillInput(Player player, uint tick, uint inputTick)
		{
			var data = new CharacterReplicateData
			{
				MoveAxisForward = MoveAxisCompression.Decode(MoveAxisCompression.Encode(0f)),
				MoveFlags = 1 << (int)KCCMoveFlags.IsActualData,
				ViewOffsetTicks = ViewOffsetTicks,
				ActivationFlags = 1 << (int)AbilityActivationFlags.IsActualData,
			};
			Vector3 aim = player.Character.Transform.forward;
			foreach (DrillCast cast in player.Casts)
			{
				if (tick >= cast.AimUntil)
				{
					continue;
				}
				// The first that is not over: the one being cast, or the next.
				aim = cast.Target < 0 ? cast.Direction : AimAt(player, cast.Target);
				if (tick == cast.Press)
				{
					data.QueuedAbilityID = cast.Ability.ID;
					transcript.Asked(player.Copy, tick, player.Number, cast.Ability.Template.name);
				}
				if (tick >= cast.Press && tick < cast.Release)
				{
					data.ActivationFlags |= 1 << (int)AbilityActivationFlags.IsHeld;
				}
				break;
			}
			aim = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector3.forward;
			data.AimDirection = AimDirectionCompression.Quantize(aim);
			Queue(player, data, inputTick);
		}

		/// <summary>From the eye to the middle of a team mate's body; straight ahead once it has left.</summary>
		private Vector3 AimAt(Player player, int target)
		{
			foreach (Player other in players)
			{
				if (other.Copy == player.Copy && other.Number == target)
				{
					Vector3 middle = other.Character.Transform.position + Vector3.up * (other.Character.Motor.Capsule.height * 0.5f);
					return middle - CharacterAimOrigin.Resolve(player.Character);
				}
			}
			return player.Character.Transform.forward;
		}
	}
}
#endif
