using System.Collections.Generic;
using FishMMO.Bot;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The bot's brain is a pure function of its seed and what it is told: the same seed and senses give the same input
	/// sequence, so a bot run is repeatable and two bots with different seeds do not move in lockstep.
	/// </summary>
	[TestFixture]
	public class BotBrainTests
	{
		private const float Tick = 1f / 30f;

		/// <summary>
		/// Runs a brain for <paramref name="ticks"/> over scripted senses: walking where it asks, a target that comes and
		/// goes, a death in the middle and a teleport near the end.
		/// </summary>
		private static List<BotIntent> Run(int seed, int ticks, BotBrainSettings settings = null)
		{
			var brain = new BotBrain(seed, settings ?? new BotBrainSettings());
			var intents = new List<BotIntent>(ticks);
			Vector3 position = new Vector3(100f, 20f, -50f);
			for (int i = 0; i < ticks; ++i)
			{
				BotSenses senses;
				senses.Position = position;
				senses.Grounded = (i % 17) != 0;
				senses.Alive = i < 9000 || i > 9600;
				senses.HasTarget = (i / 600) % 2 == 1;
				senses.TargetPosition = position + new Vector3(10f, 0f, 5f);
				if (i == 15000)
				{
					position += new Vector3(500f, 0f, 0f);
					senses.Position = position;
				}
				brain.Step(in senses, Tick, out BotIntent intent);
				intents.Add(intent);
				// Move the way the intent asks, so the leash and home logic are exercised.
				Quaternion facing = Quaternion.Euler(0f, intent.Yaw, 0f);
				float speed = intent.Sprint ? 7f : 4f;
				position += facing * new Vector3(intent.Right, 0f, intent.Forward) * speed * Tick;
			}
			return intents;
		}

		[Test]
		public void SameSeed_SameInputSequence()
		{
			List<BotIntent> first = Run(1234, 18000);
			List<BotIntent> second = Run(1234, 18000);
			LogAssert.AreEqual(first.Count, second.Count);
			for (int i = 0; i < first.Count; ++i)
			{
				if (!first[i].Equals(second[i]))
				{
					LogAssert.Fail($"Tick {i}: {first[i]} then {second[i]}.");
				}
			}
		}

		[Test]
		public void DifferentSeeds_DifferentSequences()
		{
			List<BotIntent> a = Run(1, 3000);
			List<BotIntent> b = Run(2, 3000);
			int differing = 0;
			for (int i = 0; i < a.Count; ++i)
			{
				differing += a[i].Equals(b[i]) ? 0 : 1;
			}
			LogAssert.IsTrue(differing > a.Count / 2, $"bots 1 and 2 should not move alike ({differing} of {a.Count} ticks differ)");
		}

		[Test]
		public void TheBrain_DoesEverythingAPlayerDoes()
		{
			var settings = new BotBrainSettings { ChatMinSeconds = 20f, ChatMaxSeconds = 40f };
			List<BotIntent> intents = Run(77, 18000, settings);
			int walking = 0, sprinting = 0, jumps = 0, casts = 0, chats = 0, respawns = 0, strafing = 0;
			int lastChat = -1;
			foreach (BotIntent intent in intents)
			{
				walking += intent.Forward > 0f && !intent.Sprint ? 1 : 0;
				sprinting += intent.Sprint ? 1 : 0;
				strafing += intent.Right != 0f ? 1 : 0;
				jumps += intent.Jump ? 1 : 0;
				casts += intent.Cast ? 1 : 0;
				respawns += intent.Respawn ? 1 : 0;
				if (intent.ChatLine >= 0)
				{
					LogAssert.IsTrue(intent.ChatLine < BotChatLines.Lines.Length, "a line that exists");
					LogAssert.AreNotEqual(lastChat, intent.ChatLine, "never the same line twice in a row (the server drops a repeat)");
					lastChat = intent.ChatLine;
					chats++;
				}
			}
			LogAssert.IsTrue(walking > 0, "walks");
			LogAssert.IsTrue(sprinting > 0, "sprints");
			LogAssert.IsTrue(strafing > 0, "strafes");
			LogAssert.IsTrue(jumps > 0, "jumps");
			LogAssert.IsTrue(casts > 0, "casts when a target is near");
			LogAssert.IsTrue(chats > 0, "chats");
			LogAssert.IsTrue(respawns > 0, "asks to respawn while dead");
		}

		[Test]
		public void Casting_NeedsATargetInRange()
		{
			var brain = new BotBrain(5, new BotBrainSettings { CastMinSeconds = 1f, CastMaxSeconds = 1f });
			BotSenses senses = default;
			senses.Alive = true;
			senses.Grounded = true;
			senses.HasTarget = true;
			senses.TargetPosition = new Vector3(500f, 0f, 0f);
			for (int i = 0; i < 300; ++i)
			{
				brain.Step(in senses, Tick, out BotIntent intent);
				LogAssert.IsFalse(intent.Cast, "a target 500 m off is out of range");
			}
		}

		[Test]
		public void Dead_OnlyAsksToRespawn_AndNotEveryTick()
		{
			var brain = new BotBrain(9, new BotBrainSettings());
			BotSenses senses = default;
			senses.Alive = false;
			int asks = 0;
			for (int i = 0; i < 30 * 30; ++i)
			{
				brain.Step(in senses, Tick, out BotIntent intent);
				LogAssert.AreEqual(0f, intent.Forward, "a dead bot does not move");
				LogAssert.IsFalse(intent.Cast);
				asks += intent.Respawn ? 1 : 0;
			}
			// 30 s dead: first ask at 5 s, then every 10 s.
			LogAssert.AreEqual(3, asks);
		}

		[Test]
		public void FarFromHome_HeadsBack()
		{
			var settings = new BotBrainSettings { LeashRadius = 10f, LegMinSeconds = 0.1f, LegMaxSeconds = 0.1f, TeleportMetres = 1000f };
			var brain = new BotBrain(3, settings);
			BotSenses senses = default;
			senses.Alive = true;
			senses.Position = Vector3.zero;
			brain.Step(in senses, Tick, out _);
			senses.Position = new Vector3(0f, 0f, 200f);
			float yaw = 0f;
			for (int i = 0; i < 30; ++i)
			{
				brain.Step(in senses, Tick, out BotIntent intent);
				yaw = intent.Yaw;
			}
			// Home is due south (-z): a yaw of 180 give or take the 20 degree wobble.
			LogAssert.IsTrue(Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) <= 20.5f, $"heads home, yaw {yaw}");
		}

		[Test]
		public void MoveFlags_AlwaysMarkRealInput()
		{
			int actual = 1 << (int)KCCMoveFlags.IsActualData;
			BotIntent idle = default;
			LogAssert.AreEqual(actual, BotInput.MoveFlags(in idle));
			BotIntent both = new BotIntent { Jump = true, Sprint = true };
			LogAssert.AreEqual(actual | 1 << (int)KCCMoveFlags.Jump | 1 << (int)KCCMoveFlags.Sprint, BotInput.MoveFlags(in both));
		}

		[Test]
		public void Random_IsRepeatable_AndInRange()
		{
			var a = new BotRandom(42);
			var b = new BotRandom(42);
			for (int i = 0; i < 1000; ++i)
			{
				LogAssert.AreEqual(a.NextUInt(), b.NextUInt());
			}
			var zero = new BotRandom(0);
			for (int i = 0; i < 1000; ++i)
			{
				float value = zero.NextFloat();
				LogAssert.IsTrue(value >= 0f && value < 1f, "seed 0 still yields numbers in [0, 1)");
				int pick = zero.Next(7);
				LogAssert.IsTrue(pick >= 0 && pick < 7);
			}
		}
	}
}
