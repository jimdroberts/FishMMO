using System.IO;
using System.Text.RegularExpressions;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Regressions for the defects the third audit found and this pass fixed.
	/// </summary>
	/// <remarks>
	/// Each covers a case whose failure produced a plausible wrong outcome rather than an error:
	/// a charge that cancels itself early, a stun that reads as rubber-banding, an enemy that
	/// stops reporting its damage, and a query buffer shared between two casts.
	/// </remarks>
	[TestFixture]
	public class AuditFollowUpFixTests
	{
		#region F1 — the charged hold counter survives a reconcile.

		/// <summary>
		/// <c>ChargedHoldTicks</c> is recorded with the tick's result and handed back by a restore.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The counter is incremented once per invocation of the replicate body, and a reconcile
		/// replays every tick since the correction. Without an authoritative value the owner counts
		/// each replayed tick a second time and reaches the hold ceiling in a fraction of the real
		/// time — the charge drops on the player's screen and the ability then fires by itself when
		/// the server's own counter finally expires.
		/// </para>
		/// <para>
		/// Both directions are asserted because they are written separately: a field recorded and
		/// never read back (or the reverse) leaves the owner's copy uncorrected. Asserted on the
		/// source, because the members only hold values inside a running session.
		/// </para>
		/// </remarks>
		[Test]
		public void ChargedHoldTicks_IsRecordedAndRestoredByTheReconcileComponent()
		{
			string source = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionControllerComponent.cs");

			LogAssert.IsTrue(source.Contains("public readonly NetworkMember<uint> ChargedHoldTicks = new(role: PredictionRole.Validate);"),
				"The charged-hold counter must be one of the tick's validated results, so a misprediction of it is corrected.");
			LogAssert.IsTrue(source.Contains("ChargedHoldTicks.Value = data.ChargedHoldTicks;"),
				"The tick's result must record the counter.");
			LogAssert.IsTrue(source.Contains("data.ChargedHoldTicks = ChargedHoldTicks.Value;"),
				"And a restore must hand the server's counter back, or the owner's copy is never corrected.");
		}

		#endregion

		#region F2 — crowd control is predicted, death is not gated on a stale flag.

		/// <summary>
		/// The owner applies the crowd-control half of the movement gate.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Asserted on the source, because reproducing it needs a spawned networked system with a
		/// controlling connection, a motor and a live buff simulation — none of which an EditMode test
		/// can build. The same approach <c>PositionConditionTests</c> takes for the rewind rule.
		/// </para>
		/// <para>
		/// The whole gate used to sit behind <c>IsServerStarted</c>, so a stunned owner carried on
		/// predicting movement and the reconcile snapped it back on every tick. The correction was
		/// real; what the player saw was rubber-banding rather than a stun.
		/// </para>
		/// </remarks>
		[Test]
		public void MovementGate_PredictsCrowdControl_AndDoesNotGateDeathOnTheFlag()
		{
			string source = ReadSource("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");

			// The incapacitation test must not sit inside an IsServerStarted branch.
			Match gate = Regex.Match(source,
				@"if \(CharacterIncapacitation\.IsIncapacitated\(character\) \|\|\s*IsHealthDepleted\(character(,\s*ref \w+)*\)\)");
			LogAssert.IsTrue(gate.Success,
				"The owner must evaluate crowd control and death itself. Those come from the predicted " +
				"buff simulation and from reconciled resource state, so both peers reach the same answer " +
				"on the same tick.");

			/* Matched on the CALL, not the identifier: the remarks above the gate name the flag in
			 * order to say why it is not used, and a bare name match reads that as the defect. */
			LogAssert.IsFalse(Regex.IsMatch(source, @"IsFlagged\(\s*CharacterFlags\.IsDead\s*\)"),
				"Death must NOT be gated on CharacterFlags.IsDead here. Flags ride the spawn payload and " +
				"are never re-synced, so a client's copy is stale from its first death onward — gating on " +
				"it would freeze the owner permanently after one death.");

			// The server-only half must still exist for the predicates a client cannot evaluate.
			LogAssert.IsTrue(source.Contains("character.IsTeleporting"),
				"IsTeleporting is server bookkeeping and must stay in the server-only half.");
			LogAssert.IsTrue(Regex.IsMatch(source, @"(base\.IsServerStarted|isServer) &&\s*\(character\.IsTeleporting"),
				"...inside an IsServerStarted branch, because a client holds IsLoaded as true for its " +
				"whole session and would gate movement on a value that never changes there.");
		}

		#endregion

		#region F4 — the characters you are fighting cannot be evicted.

		/// <summary>
		/// The visibility budget pins characters in mutual combat with the viewer.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <c>ObserverBudgetCondition</c> despawns, it does not merely slow down — so an evicted
		/// enemy takes its combat reports with it, because <c>FlushCombatEvents</c> broadcasts to the
		/// VICTIM's observers. The player sees no damage numbers, and their own predicted numbers
		/// grey out as unconfirmed after a second, while every hit is landing.
		/// </para>
		/// <para>
		/// Pins previously covered party members and the viewer's current target only, so an enemy
		/// that was neither — one of several in a pull, or anything attacking you that you have not
		/// clicked — could be evicted mid-fight.
		/// </para>
		/// </remarks>
		[Test]
		public void VisibilityBudget_PinsCharactersTheViewerIsFighting()
		{
			string source = ReadSource(
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/ObserverStreaming/ObserverStreamingRegistry.cs");

			LogAssert.IsTrue(source.Contains("engagedWith"),
				"The pin rule must include characters the viewer is actually fighting.");

			LogAssert.IsTrue(source.Contains("observed.IsFoughtBy(viewer.Character.ID)"),
				"One direction: the viewer has damaged the observed character.");
			LogAssert.IsTrue(source.Contains("viewer.IsFoughtBy(observed.Character.ID)"),
				"And the other: the observed character has damaged the viewer. Either one is a fight, " +
				"and an enemy attacking a player who has not hit back yet is the case that matters most.");

			LogAssert.IsTrue(Regex.IsMatch(source, @"engagedWith\s*=\s*\(?observed\.InCombat"),
				"Gated on the observed character being in combat, so a stale contributor entry cannot " +
				"pin something the fight has long since left.");
			LogAssert.IsTrue(source.Contains("HasRecentBlow(ranking.Pairs, objectId)"),
				"A blow pins too, whoever struck: loot credit is earned only by players, so a monster striking a player " +
				"was no fight to the contributor test. The blow memory bounds it instead of the combat flag.");
		}

		/// <summary>
		/// The contributor query used by the pin does not consume the loot-rights ledger.
		/// </summary>
		/// <remarks>
		/// The only pre-existing way to read contributors was <c>TryConsumeContributors</c>, which
		/// hands the list out and clears it — it is how loot rights are awarded on death. Calling it
		/// once per viewer per scheduling pass would have handed out loot rights several times a
		/// second and left every real death with none.
		/// </remarks>
		[Test]
		public void CombatContributorQuery_IsAPeekAndNotAConsume()
		{
			string source = ReadSource(
				"Assets/FishMMO/Modules/Combat/Runtime/CharacterDamageController.cs");

			Match method = Regex.Match(source,
				@"public bool HasCombatContributor\(long characterID\)\s*\{(?<body>[^}]*)\}");
			LogAssert.IsTrue(method.Success, "HasCombatContributor must exist.");

			string body = method.Groups["body"].Value;
			LogAssert.IsFalse(body.Contains("Clear") || body.Contains("Remove"),
				"The query must not mutate the contributor ledger. It is read once per viewer per " +
				"observer pass, and the same ledger awards loot rights exactly once, on death.");
		}

		#endregion

		#region F6 — a selector's query buffer cannot be shared between two casts.

		/// <summary>
		/// No spatial selector holds its query buffer in a field.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Selectors are serialized inline on shared assets through <c>[SerializeReference]</c>, so
		/// one instance serves every character that casts the ability. A candidate's authored
		/// conditions can fire nested triggers that reach that same instance again, and the
		/// re-entrant gather re-ran the query into the shared array while the outer loop was still
		/// walking it — so the outer cast resolved against another cast's colliders.
		/// </para>
		/// <para>
		/// The scratch LISTS were made local for exactly this reason and the buffer was missed,
		/// which is why this is asserted for the whole set rather than for the one selector that
		/// prompted it.
		/// </para>
		/// </remarks>
		[Test]
		public void SpatialSelectors_DoNotShareAQueryBufferBetweenCasts()
		{
			string[] selectors =
			{
				"AreaTargetSelector.cs",
				"ConeTargetSelector.cs",
				"ChainTargetSelector.cs",
				"RandomTargetSelector.cs",
				"NearestTargetSelector.cs",
				"FurthestTargetSelector.cs",
				"LineTargetSelector.cs",
			};

			foreach (string selector in selectors)
			{
				string source = ReadSource(
					"Assets/FishMMO/Shared/Implementation/Entity/ECA/Target/" + selector);

				LogAssert.IsFalse(
					Regex.IsMatch(source, @"private\s+(Collider|RaycastHit)\[\]\s+hits\s*;"),
					$"{selector} holds its query buffer in a field. A nested trigger reaching the same " +
					"serialized instance re-runs the query into it while the outer gather is still " +
					"walking it. Allocate it inside the gather instead.");
			}
		}

		#endregion

		// ── Helpers ──────────────────────────────────────────────────────────────────

		private static string ReadSource(string projectRelativePath)
		{
			string path = Path.Combine(Directory.GetCurrentDirectory(), projectRelativePath);
			LogAssert.IsTrue(ProjectFiles.Exists(path), $"Source not found at {path}.");
			return ProjectFiles.ReadAllText(path);
		}
	}
}
