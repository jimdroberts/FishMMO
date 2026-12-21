using System;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using AuthTestTrace = FishMMO.UnitTests.Harness.AuthTestTrace;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Equality and wire coverage for <see cref="CooldownReconcileEntry"/>, the entry type that
	/// carries active ability cooldowns (AbilityID + StartTick + DurationTicks) through the
	/// cooldown controller's reconcile list.
	///
	/// The list member discards an entry equal to the one it holds, so any per-field omission in
	/// <see cref="CooldownReconcileEntry.Equals"/> would let a changed cooldown skip the wire,
	/// silently desyncing ability availability — a client could fire an ability the server still
	/// considers on cooldown.
	///
	/// Tests use the real generated serializer — no in-test reimplementation.
	/// </summary>
	[TestFixture]
	public class CooldownReconcileEntryTests
	{
		[Test]
		public void Equals_DetectsEveryFieldDivergence()
		{
			try
			{
				AuthTestTrace.LogTestStart(nameof(Equals_DetectsEveryFieldDivergence),
					"CooldownReconcileEntry.Equals must detect divergence in AbilityID, StartTick and DurationTicks.")
					.GetAwaiter().GetResult();

				var baseline = new CooldownReconcileEntry { AbilityID = 7L, StartTick = 1_000u, DurationTicks = 30u };
				AuthTestTrace.Log("CooldownReconcileEntryTests", "STEP",
					"baseline { AbilityID=7, StartTick=1000, DurationTicks=30 } — probing each field divergence.")
					.GetAwaiter().GetResult();
				LogAssert.IsTrue(baseline.Equals(baseline), "An entry must equal itself.");

				var diffAbility = baseline; diffAbility.AbilityID = 8L;
				LogAssert.IsFalse(baseline.Equals(diffAbility),
					"AbilityID divergence must be detected — otherwise a snapshot-position swap is silent.");

				var diffStart = baseline; diffStart.StartTick = baseline.StartTick + 1u;
				LogAssert.IsFalse(baseline.Equals(diffStart),
					"StartTick divergence must be detected — primary cooldown-window desync field.");

				var diffDuration = baseline; diffDuration.DurationTicks = baseline.DurationTicks + 1u;
				LogAssert.IsFalse(baseline.Equals(diffDuration),
					"DurationTicks divergence must be detected — cooldown-length desync field.");

				AuthTestTrace.Log("CooldownReconcileEntryTests", "SUCCESS", nameof(Equals_DetectsEveryFieldDivergence)).GetAwaiter().GetResult();
			}
			catch (Exception ex)
			{
				AuthTestTrace.Log("CooldownReconcileEntryTests", "FAILURE", $"{nameof(Equals_DetectsEveryFieldDivergence)}: {ex.Message}\n{ex.StackTrace}").GetAwaiter().GetResult();
				throw;
			}
			finally
			{
				AuthTestTrace.LogTestEnd(nameof(Equals_DetectsEveryFieldDivergence)).GetAwaiter().GetResult();
			}
		}

		[Test]
		public void EqualsHashCodeContract_Holds()
		{
			try
			{
				AuthTestTrace.LogTestStart(nameof(EqualsHashCodeContract_Holds),
					"Two cooldown entries with identical fields must be Equal and produce identical hash codes.")
					.GetAwaiter().GetResult();

				var a = new CooldownReconcileEntry { AbilityID = 11L, StartTick = 5_000u, DurationTicks = 90u };
				var b = new CooldownReconcileEntry { AbilityID = 11L, StartTick = 5_000u, DurationTicks = 90u };
				AuthTestTrace.Log("CooldownReconcileEntryTests", "STEP",
					$"a.GetHashCode()={a.GetHashCode()} b.GetHashCode()={b.GetHashCode()} a.Equals(b)={a.Equals(b)}")
					.GetAwaiter().GetResult();

				LogAssert.IsTrue(a.Equals(b), "Identical-field entries must compare equal.");
				LogAssert.AreEqual(a.GetHashCode(), b.GetHashCode(),
					"Equal entries must produce equal hash codes (Equals/GetHashCode contract).");

				AuthTestTrace.Log("CooldownReconcileEntryTests", "SUCCESS", nameof(EqualsHashCodeContract_Holds)).GetAwaiter().GetResult();
			}
			catch (Exception ex)
			{
				AuthTestTrace.Log("CooldownReconcileEntryTests", "FAILURE", $"{nameof(EqualsHashCodeContract_Holds)}: {ex.Message}\n{ex.StackTrace}").GetAwaiter().GetResult();
				throw;
			}
			finally
			{
				AuthTestTrace.LogTestEnd(nameof(EqualsHashCodeContract_Holds)).GetAwaiter().GetResult();
			}
		}

		/// <summary>Every field of an entry survives the generated serializer.</summary>
		[Test]
		public void WireRoundTrip_PreservesEveryField()
		{
			CooldownReconcileEntry[] entries =
			{
				new CooldownReconcileEntry { AbilityID = 1L, StartTick = 100u, DurationTicks = 30u },
				new CooldownReconcileEntry { AbilityID = -9_000_000_000L, StartTick = uint.MaxValue, DurationTicks = 15u },
				default,
			};

			foreach (CooldownReconcileEntry sent in entries)
			{
				CooldownReconcileEntry received = WireRoundTrip.RoundTrip(sent);
				LogAssert.IsTrue(sent.Equals(received),
					$"Entry {{ AbilityID={sent.AbilityID}, StartTick={sent.StartTick}, DurationTicks={sent.DurationTicks} }} must survive the wire unchanged.");
			}
		}
	}
}
