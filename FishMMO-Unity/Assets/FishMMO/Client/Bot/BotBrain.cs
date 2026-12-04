using System;
using UnityEngine;

namespace FishMMO.Bot
{
	/// <summary>What the bot's brain is told each tick.</summary>
	public struct BotSenses
	{
		/// <summary>The character's position.</summary>
		public Vector3 Position;

		/// <summary>Standing on stable ground (may jump).</summary>
		public bool Grounded;

		/// <summary>Alive. A dead bot only asks to respawn.</summary>
		public bool Alive;

		/// <summary>A live NPC is in view (the driver's nearest, refreshed every second).</summary>
		public bool HasTarget;

		/// <summary>That NPC's position.</summary>
		public Vector3 TargetPosition;
	}

	/// <summary>What the brain wants this tick: the input a player's keys would make, and the odd action.</summary>
	public struct BotIntent : IEquatable<BotIntent>
	{
		/// <summary>Forward axis, -1 to 1.</summary>
		public float Forward;

		/// <summary>Right axis, -1 to 1.</summary>
		public float Right;

		/// <summary>Sprint held.</summary>
		public bool Sprint;

		/// <summary>Jump pressed this tick (one-shot).</summary>
		public bool Jump;

		/// <summary>Heading the camera faces, degrees about up. Movement is relative to it, as a player's is.</summary>
		public float Yaw;

		/// <summary>Turn the camera on the target instead of <see cref="Yaw"/> (aiming a cast).</summary>
		public bool FaceTarget;

		/// <summary>Cast a hotbar ability at the target.</summary>
		public bool Cast;

		/// <summary>The chat line to say this tick, or -1.</summary>
		public int ChatLine;

		/// <summary>Ask to respawn at the bind point (dead).</summary>
		public bool Respawn;

		/// <inheritdoc/>
		public bool Equals(BotIntent other) =>
			Forward == other.Forward && Right == other.Right && Sprint == other.Sprint && Jump == other.Jump &&
			Yaw == other.Yaw && FaceTarget == other.FaceTarget && Cast == other.Cast && ChatLine == other.ChatLine &&
			Respawn == other.Respawn;

		/// <inheritdoc/>
		public override bool Equals(object obj) => obj is BotIntent other && Equals(other);

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = Forward.GetHashCode();
				hash = hash * 31 + Right.GetHashCode();
				hash = hash * 31 + Yaw.GetHashCode();
				hash = hash * 31 + ChatLine;
				hash = hash * 31 + (Sprint ? 1 : 0) + (Jump ? 2 : 0) + (FaceTarget ? 4 : 0) + (Cast ? 8 : 0) + (Respawn ? 16 : 0);
				return hash;
			}
		}

		/// <inheritdoc/>
		public override string ToString() =>
			$"fwd {Forward:0.##} right {Right:0.##} yaw {Yaw:0.#}{(Sprint ? " sprint" : string.Empty)}{(Jump ? " jump" : string.Empty)}" +
			$"{(FaceTarget ? " face" : string.Empty)}{(Cast ? " cast" : string.Empty)}{(ChatLine >= 0 ? $" chat {ChatLine}" : string.Empty)}{(Respawn ? " respawn" : string.Empty)}";
	}

	/// <summary>The brain's tunables. The defaults are a casual player's pace.</summary>
	public sealed class BotBrainSettings
	{
		/// <summary>Casts at all.</summary>
		public bool CastEnabled = true;

		/// <summary>Chats at all.</summary>
		public bool ChatEnabled = true;

		/// <summary>How many chat lines there are to choose from.</summary>
		public int ChatLineCount = BotChatLines.Lines.Length;

		/// <summary>Metres from home before the bot turns back.</summary>
		public float LeashRadius = 60f;

		/// <summary>Metres to the target a cast is tried within.</summary>
		public float CastRange = 30f;

		/// <summary>Seconds between cast attempts, lower bound.</summary>
		public float CastMinSeconds = 6f;

		/// <summary>Seconds between cast attempts, upper bound.</summary>
		public float CastMaxSeconds = 15f;

		/// <summary>Seconds the bot stands and faces its target after a cast.</summary>
		public float CastWindowSeconds = 1.5f;

		/// <summary>Seconds between chat lines, lower bound. Well above the server's chat rate limit.</summary>
		public float ChatMinSeconds = 90f;

		/// <summary>Seconds between chat lines, upper bound.</summary>
		public float ChatMaxSeconds = 300f;

		/// <summary>Chance per second of a jump while moving on the ground.</summary>
		public float JumpChancePerSecond = 0.08f;

		/// <summary>Seconds dead before the first respawn request.</summary>
		public float RespawnDelaySeconds = 5f;

		/// <summary>Seconds between respawn requests while still dead.</summary>
		public float RespawnRetrySeconds = 10f;

		/// <summary>Shortest stretch of one movement (walk, sprint, strafe, stand).</summary>
		public float LegMinSeconds = 2f;

		/// <summary>Longest stretch of one movement.</summary>
		public float LegMaxSeconds = 6f;

		/// <summary>A move further than this in one tick is a teleport: home moves with it.</summary>
		public float TeleportMetres = 30f;
	}

	/// <summary>
	/// The bot's decisions: wander around a home point, sprint and jump now and then, stop to cast at the nearest NPC,
	/// chat rarely, ask to respawn when dead. A pure function of its seed and what it is told each tick, so one seed and
	/// one sequence of senses always give the same sequence of intents.
	/// </summary>
	/// <remarks>Allocation-free: it is stepped once a tick by every bot, inside the client's input pass.</remarks>
	public sealed class BotBrain
	{
		private enum Leg : byte { Stand, Walk, Sprint, Strafe }

		private readonly BotBrainSettings settings;
		private BotRandom random;
		private float time;
		private bool homeSet;
		private Vector3 home;
		private Vector3 lastPosition;
		private Leg leg;
		private float legEndsAt;
		private float yaw;
		private float strafeSign = 1f;
		private float nextCastAt;
		private float castingUntil;
		private float nextChatAt;
		private int chatCursor;
		private float deadFor;
		private float nextRespawnAt;

		/// <summary>A brain for <paramref name="seed"/>.</summary>
		public BotBrain(int seed, BotBrainSettings settings)
		{
			this.settings = settings ?? new BotBrainSettings();
			random = new BotRandom(seed);
			yaw = random.Range(0f, 360f);
			nextCastAt = random.Range(this.settings.CastMinSeconds, this.settings.CastMaxSeconds);
			nextChatAt = random.Range(this.settings.ChatMinSeconds, this.settings.ChatMaxSeconds);
			chatCursor = random.Next(Math.Max(1, this.settings.ChatLineCount));
		}

		/// <summary>Seconds of brain time so far.</summary>
		public float Time => time;

		/// <summary>The point it wanders around: where it first stood, moved by teleports.</summary>
		public Vector3 Home => home;

		/// <summary>Decides one tick.</summary>
		/// <param name="senses">What it knows this tick.</param>
		/// <param name="deltaTime">The tick's length in seconds.</param>
		/// <param name="intent">What it wants.</param>
		public void Step(in BotSenses senses, float deltaTime, out BotIntent intent)
		{
			time += deltaTime;
			intent = default;
			intent.ChatLine = -1;

			Vector3 position = senses.Position;
			if (!homeSet || (position - lastPosition).sqrMagnitude > settings.TeleportMetres * settings.TeleportMetres)
			{
				// First tick, a respawn or a teleport: the new spot is home.
				home = position;
				homeSet = true;
				legEndsAt = time;
			}
			lastPosition = position;

			if (!senses.Alive)
			{
				deadFor += deltaTime;
				if (deadFor >= settings.RespawnDelaySeconds && time >= nextRespawnAt)
				{
					intent.Respawn = true;
					nextRespawnAt = time + settings.RespawnRetrySeconds;
				}
				intent.Yaw = yaw;
				return;
			}
			deadFor = 0f;

			if (settings.ChatEnabled && settings.ChatLineCount > 0 && time >= nextChatAt)
			{
				// In turn from a seeded start, so no line follows itself (the server drops a repeated line).
				intent.ChatLine = chatCursor % settings.ChatLineCount;
				chatCursor++;
				nextChatAt = time + random.Range(settings.ChatMinSeconds, settings.ChatMaxSeconds);
			}

			// Standing to cast: face the target, do not move.
			if (time < castingUntil)
			{
				intent.FaceTarget = senses.HasTarget;
				intent.Yaw = yaw;
				return;
			}

			if (settings.CastEnabled && time >= nextCastAt)
			{
				nextCastAt = time + random.Range(settings.CastMinSeconds, settings.CastMaxSeconds);
				if (senses.HasTarget &&
					(senses.TargetPosition - position).sqrMagnitude <= settings.CastRange * settings.CastRange)
				{
					intent.Cast = true;
					intent.FaceTarget = true;
					intent.Yaw = yaw;
					castingUntil = time + settings.CastWindowSeconds;
					return;
				}
			}

			if (time >= legEndsAt)
			{
				StartLeg(position);
			}

			switch (leg)
			{
				case Leg.Walk:
					intent.Forward = 1f;
					break;
				case Leg.Sprint:
					intent.Forward = 1f;
					intent.Sprint = true;
					break;
				case Leg.Strafe:
					intent.Forward = 0.5f;
					intent.Right = strafeSign;
					break;
			}

			if (leg != Leg.Stand && senses.Grounded && random.Chance(settings.JumpChancePerSecond * deltaTime))
			{
				intent.Jump = true;
			}
			intent.Yaw = yaw;
		}

		private void StartLeg(Vector3 position)
		{
			legEndsAt = time + random.Range(settings.LegMinSeconds, settings.LegMaxSeconds);
			float roll = random.NextFloat();
			leg = roll < 0.15f ? Leg.Stand : roll < 0.30f ? Leg.Sprint : roll < 0.40f ? Leg.Strafe : Leg.Walk;
			strafeSign = random.Chance(0.5f) ? 1f : -1f;

			Vector3 away = position - home;
			away.y = 0f;
			if (away.sqrMagnitude > settings.LeashRadius * settings.LeashRadius)
			{
				// Too far out: head home, give or take.
				float homeward = Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg;
				yaw = Wrap(homeward + random.Range(-20f, 20f));
				if (leg == Leg.Stand || leg == Leg.Strafe)
				{
					leg = Leg.Walk;
				}
			}
			else
			{
				yaw = Wrap(yaw + random.Range(-120f, 120f));
			}
		}

		private static float Wrap(float degrees)
		{
			degrees %= 360f;
			return degrees < 0f ? degrees + 360f : degrees;
		}
	}

	/// <summary>The lines a bot says in local chat, in turn.</summary>
	public static class BotChatLines
	{
		/// <summary>The lines. Plain, in the world's voice, and each different from the next.</summary>
		public static readonly string[] Lines =
		{
			"Well met, traveller.",
			"Fair winds to you.",
			"Any word from the road?",
			"Mind the wolves past the gate.",
			"Safe travels, friend.",
			"Has anyone seen the smith?",
			"Long day on the road.",
			"The bell rings at dusk.",
		};
	}

	/// <summary>Turns an intent into the input a player's keys would make (KCCInputReplicateData's flags).</summary>
	public static class BotInput
	{
		/// <summary>The move flags for <paramref name="intent"/>: always marked as real input, plus jump and sprint.</summary>
		public static int MoveFlags(in BotIntent intent)
		{
			int flags = 1 << (int)FishMMO.Shared.KCCMoveFlags.IsActualData;
			if (intent.Jump)
			{
				flags |= 1 << (int)FishMMO.Shared.KCCMoveFlags.Jump;
			}
			if (intent.Sprint)
			{
				flags |= 1 << (int)FishMMO.Shared.KCCMoveFlags.Sprint;
			}
			return flags;
		}
	}
}
