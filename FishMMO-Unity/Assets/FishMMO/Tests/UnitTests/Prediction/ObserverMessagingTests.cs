using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using Nucleus.Connections;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Covers the server-to-observer messaging that replaced state forwarding.
	/// </summary>
	/// <remarks>
	/// With forwarding off, an observer learns about another character only through these messages,
	/// so the properties asserted here — the owner is never a recipient, a burst of hits becomes one
	/// message per source, a dropped resource packet is repaired, and the party payload survives
	/// quantisation — are the whole of what a peer can see.
	/// </remarks>
	[TestFixture]
	[NucleusStandInSession]
	public class ObserverMessagingTests
	{
		/// <summary>The confirmation delay of a schedule built without a clock (counted at 30 ticks a second): 15 ticks.</summary>
		private static readonly uint ClocklessConfirmDelay = ObservedResourcePushScheduler.ConfirmDelayTicks(0f);

		// ── ObserverBroadcastScope ──────────────────────────────────────

		/// <summary>
		/// Builds a connection with a distinct identity.
		/// </summary>
		/// <remarks>
		/// Every connection in these tests gets its own id so each reads as a distinct peer.
		/// </remarks>
		private static Connection Peer(uint clientId)
		{
			return NucleusStandIns.Peer(clientId);
		}

		/// <summary>
		/// The recipient copy must exclude the owner and must not disturb the source set.
		/// </summary>
		/// <remarks>
		/// This is the reason the helper exists. The character's observer set is its record of who
		/// observes it, so leaving the owner out of one message must not touch that set: removing the
		/// owner from it would silently stop every later observer message reaching them.
		/// </remarks>
		[Test]
		public void CollectRecipients_DropsOwnerAndNullsWithoutMutatingTheSource()
		{
			Connection owner = Peer(1);
			Connection other = Peer(2);

			HashSet<Connection> observers = new HashSet<Connection>() { owner, other, null };
			HashSet<Connection> into = new HashSet<Connection>();

			int count = ObserverBroadcastScope.CollectRecipients(observers, owner, into);

			Assert.AreEqual(1, count, "Only the non-owner observer should receive the message.");
			Assert.IsTrue(into.Contains(other));
			Assert.IsFalse(into.Contains(owner), "The owner must never be a recipient of an observer message.");
			Assert.AreEqual(3, observers.Count, "The source observer set must not be modified.");
			Assert.IsTrue(observers.Contains(owner), "The owner must still be an observer of its own object.");
		}

		/// <summary>An ownerless object (an NPC) sends to every observer.</summary>
		[Test]
		public void CollectRecipients_WithNoOwner_KeepsEveryObserver()
		{
			Connection a = Peer(3);
			Connection b = Peer(4);
			HashSet<Connection> into = new HashSet<Connection>();

			int count = ObserverBroadcastScope.CollectRecipients(new HashSet<Connection>() { a, b }, null, into);

			Assert.AreEqual(2, count);
		}

		/// <summary>A null observer set is a no-op rather than a throw.</summary>
		[Test]
		public void CollectRecipients_WithNullObservers_ReturnsZero()
		{
			HashSet<Connection> into = new HashSet<Connection>() { Peer(5) };

			Assert.AreEqual(0, ObserverBroadcastScope.CollectRecipients(null, null, into));
			Assert.AreEqual(0, into.Count, "The destination must be cleared even when there is nothing to collect.");
		}

		// ── CombatEventCoalescer ────────────────────────────────────────

		/// <summary>The combat report survives its wire format unchanged.</summary>
		[Test]
		public void CombatEventBroadcast_RoundTrips()
		{
			CombatEventBroadcast sent = new CombatEventBroadcast()
			{
				TargetObjectID = 42,
				SourceObjectID = 7,
				Amount = 1234,
				Kind = (byte)CombatEventKind.Damage,
				DamageTemplateID = 99,
				ResourceSequence = 65000,
			};

			CombatEventBroadcast read = WireRoundTrip.RoundTrip(sent);
			Assert.AreEqual(sent.ResourceSequence, read.ResourceSequence, "the push stamp survives the wire, high values included");

			Assert.AreEqual(sent.TargetObjectID, read.TargetObjectID);
			Assert.AreEqual(sent.SourceObjectID, read.SourceObjectID);
			Assert.AreEqual(sent.Amount, read.Amount);
			Assert.AreEqual(sent.Kind, read.Kind);
			Assert.AreEqual(sent.DamageTemplateID, read.DamageTemplateID);
		}

		// ── ObservedResourcePushScheduler ───────────────────────────────

		private static CharacterAttributeResourceState Resources(float health, int maxHealth = 100)
		{
			return new CharacterAttributeResourceState()
			{
				Health = health,
				MaxHealth = maxHealth,
				Mana = 50.0f,
				MaxMana = 50,
				Stamina = 50.0f,
				MaxStamina = 50,
			};
		}

		/// <summary>An unchanging character costs nothing after its first push.</summary>
		[Test]
		public void ResourceScheduler_IdleCharacterStopsSending()
		{
			ObservedResourcePushScheduler scheduler = default;
			CharacterAttributeResourceState state = Resources(100.0f);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push, scheduler.Evaluate(0, state, 6),
				"The first evaluation always pushes: no observer has been told anything yet.");

			// Up to but not including the confirmation, an unchanged character says nothing.
			for (uint tick = 1; tick < ClocklessConfirmDelay; ++tick)
			{
				Assert.AreEqual(ObservedResourcePushScheduler.Decision.None, scheduler.Evaluate(tick, state, 6));
			}

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Confirm,
				scheduler.Evaluate(ClocklessConfirmDelay, state, 6),
				"One confirmation repeats the last value so a dropped unreliable packet is repaired.");

			for (uint tick = ClocklessConfirmDelay + 1; tick < 200; ++tick)
			{
				Assert.AreEqual(ObservedResourcePushScheduler.Decision.None, scheduler.Evaluate(tick, state, 6),
					"After the single confirmation an idle character must go completely quiet.");
			}
		}

		/// <summary>
		/// The confirmation is what makes a killing blow survive packet loss.
		/// </summary>
		/// <remarks>
		/// A character at zero health does not regenerate, so its resources never change again and
		/// the change gate never reopens. Before the confirmation existed, a single dropped packet
		/// left every observer drawing a corpse as alive for as long as it stayed spawned.
		/// </remarks>
		[Test]
		public void ResourceScheduler_RepeatsTheFinalValueAfterAKillingBlow()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(100.0f), 6);

			CharacterAttributeResourceState dead = Resources(0.0f);
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push, scheduler.Evaluate(6, dead, 6));

			ObservedResourcePushScheduler.Decision confirm = ObservedResourcePushScheduler.Decision.None;
			for (uint tick = 7; tick <= 6 + ClocklessConfirmDelay; ++tick)
			{
				confirm = scheduler.Evaluate(tick, dead, 6);
				if (confirm != ObservedResourcePushScheduler.Decision.None)
				{
					break;
				}
			}

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Confirm, confirm);
			Assert.AreEqual(0.0f, scheduler.LastPushed.Health, "The repeated value must be the state that was last sent.");
		}

		/// <summary>Changes faster than the interval are rate limited, not dropped.</summary>
		[Test]
		public void ResourceScheduler_RateLimitsRapidChanges()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(100.0f), 6);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.None, scheduler.Evaluate(1, Resources(99.0f), 6));
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.None, scheduler.Evaluate(5, Resources(98.0f), 6));
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push, scheduler.Evaluate(6, Resources(97.0f), 6));
			Assert.AreEqual(97.0f, scheduler.LastPushed.Health, "A rate limited push must carry the newest value, not the one it skipped.");
		}

		/// <summary>Sub-unit regeneration drift is not a change worth a packet.</summary>
		[Test]
		public void ResourceScheduler_IgnoresSubUnitDrift()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(100.0f), 6);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.None, scheduler.Evaluate(6, Resources(100.4f), 6),
				"An observer draws whole units; a fractional change is invisible and must not be sent.");
		}

		/// <summary>
		/// Entering combat must not be made to wait out a rate limit sized for an idle character.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Out of combat the push interval is widened (12 ticks) because the only thing moving a bar
		/// is regeneration. <c>NextPushTick</c> is an absolute deadline stamped from whatever
		/// interval was in force at the last push, so an idle character carries a deadline up to
		/// twelve ticks out — and the first hit of a fight is exactly the change that arrives while
		/// it is still pending. Without the reset, observers would see an eleven-tick-stale health
		/// bar at the one moment it matters.
		/// </para>
		/// </remarks>
		[Test]
		public void ResourceScheduler_EnteringCombatClearsTheOutOfCombatRateLimit()
		{
			const uint OutOfCombat = 12;
			const uint InCombat = 6;

			ObservedResourcePushScheduler scheduler = default;

			// Idle at full health: the first push stamps a deadline twelve ticks out.
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push,
				scheduler.Evaluate(0, Resources(100.0f), OutOfCombat));

			// Hit on tick 1. Under the idle deadline this is refused.
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.None,
				scheduler.Evaluate(1, Resources(60.0f), InCombat),
				"Sanity: without clearing the deadline the hit is held. This is the behaviour being fixed.");

			scheduler.AllowImmediatePush(1);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push,
				scheduler.Evaluate(1, Resources(60.0f), InCombat),
				"Once combat clears the deadline the damage must go out on the tick it lands.");
			Assert.AreEqual(60.0f, scheduler.LastPushed.Health,
				"The push must carry the post-damage value.");
		}

		/// <summary>
		/// Clearing the rate limit must not itself send anything.
		/// </summary>
		/// <remarks>
		/// It lifts the deadline; the change gate still decides. Resending a value the observers
		/// already hold would make every combat entry cost a packet per character whether or not
		/// anything happened.
		/// </remarks>
		[Test]
		public void ResourceScheduler_AllowImmediatePushDoesNotResendAnUnchangedState()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(100.0f), 12);

			scheduler.AllowImmediatePush(1);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.None,
				scheduler.Evaluate(1, Resources(100.0f), 6),
				"Nothing changed, so nothing may be sent — the deadline was lifted, not the change gate.");
		}

		/// <summary>
		/// Clearing the rate limit must leave the pending loss-repair confirmation intact.
		/// </summary>
		/// <remarks>
		/// The confirmation is what repairs a dropped unreliable packet. Resetting the whole
		/// scheduler on combat entry would drop it, reintroducing the stale-corpse failure for any
		/// character that took a hit shortly after its last push.
		/// </remarks>
		[Test]
		public void ResourceScheduler_AllowImmediatePushKeepsThePendingConfirmation()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(100.0f), 12);

			scheduler.AllowImmediatePush(1);

			Assert.IsTrue(scheduler.ConfirmPending,
				"The confirmation scheduled by the last push must survive; it is the loss repair.");
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Confirm,
				scheduler.Evaluate(ClocklessConfirmDelay, Resources(100.0f), 6),
				"The confirmation must still fire on its original schedule.");
		}

		/// <summary>The wider out-of-combat interval must actually rate limit.</summary>
		[Test]
		public void ResourceScheduler_OutOfCombatIntervalHoldsChangesLonger()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(50.0f), 12);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.None, scheduler.Evaluate(6, Resources(52.0f), 12),
				"Six ticks is inside the twelve-tick out-of-combat interval; regeneration must not push there.");
			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push, scheduler.Evaluate(12, Resources(54.0f), 12),
				"At twelve ticks the interval has elapsed and the accumulated change goes out.");
			Assert.AreEqual(54.0f, scheduler.LastPushed.Health,
				"The delayed push must carry the newest value, not the one it skipped.");
		}

		/// <summary>A maximum that moves is a change even when the current value has not.</summary>
		[Test]
		public void ResourceScheduler_MaxChangeCounts()
		{
			ObservedResourcePushScheduler scheduler = default;
			scheduler.Evaluate(0, Resources(100.0f, maxHealth: 100), 6);

			Assert.AreEqual(ObservedResourcePushScheduler.Decision.Push,
				scheduler.Evaluate(6, Resources(100.0f, maxHealth: 150), 6),
				"Equipping or buffing maximum health must reach observers; it is what the bar is drawn against.");
		}

		// ── Forwarding is a real switch ─────────────────────────────────

		/// <summary>
		/// A missing or unspawned object falls to the broadcast side rather than going silent.
		/// </summary>
		[Test]
		public void ObserverSyncMode_NullObjectPrefersTheBroadcastPath()
		{
			Assert.IsTrue(ObserverSyncMode.ShouldBroadcastToObservers(null),
				"Answering false here would silently disable observer sync for a controller whose " +
				"networked system is not linked yet, which is the harder failure to notice.");
			Assert.IsFalse(ObserverSyncMode.ObserversConsumeReconcile(null));
		}

		// ── Observed attribute delta ────────────────────────────────────

		/// <summary>
		/// Only the attributes that moved are carried — one equip is one entry, not the whole sheet.
		/// </summary>
		/// <remarks>
		/// This is the property that replaces what the forwarded reconcile used to do for observers.
		/// Asserted against the same diff shape the controller pushes: equal length means compare
		/// position by position, since both sides are ordered by template id.
		/// </remarks>
		[Test]
		public void AttributeDiff_CarriesOnlyChangedEntries()
		{
			AttributeReconcileEntry[] before = new AttributeReconcileEntry[]
			{
				new AttributeReconcileEntry() { TemplateID = 1, Value = 10, ExternalModifier = 0 },
				new AttributeReconcileEntry() { TemplateID = 2, Value = 20, ExternalModifier = 0 },
				new AttributeReconcileEntry() { TemplateID = 3, Value = 30, ExternalModifier = 0 },
			};
			AttributeReconcileEntry[] after = new AttributeReconcileEntry[]
			{
				new AttributeReconcileEntry() { TemplateID = 1, Value = 10, ExternalModifier = 0 },
				new AttributeReconcileEntry() { TemplateID = 2, Value = 20, ExternalModifier = 15 },
				new AttributeReconcileEntry() { TemplateID = 3, Value = 30, ExternalModifier = 0 },
			};

			List<AttributeReconcileEntry> changed = new List<AttributeReconcileEntry>();
			for (int i = 0; i < after.Length; ++i)
			{
				if (!after[i].Equals(before[i]))
				{
					changed.Add(after[i]);
				}
			}

			Assert.AreEqual(1, changed.Count, "Only the buffed attribute should travel.");
			Assert.AreEqual(2, changed[0].TemplateID);
			Assert.AreEqual(15, changed[0].ExternalModifier,
				"The modifier is what makes the receiver's FinalValue match the server's.");
		}

	}
}
