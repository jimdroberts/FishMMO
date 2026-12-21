using System;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using AuthTestTrace = FishMMO.UnitTests.Harness.AuthTestTrace;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Equality and wire coverage for <see cref="AttributeReconcileEntry"/>, the entry type that
	/// carries non-resource character attributes (Value + ExternalModifier) through the attribute
	/// controller's reconcile and observer lists.
	///
	/// The list members discard an entry equal to the one they hold, so any per-field omission in
	/// <see cref="AttributeReconcileEntry.Equals"/> would let a changed attribute skip the wire,
	/// silently desyncing strength / agility / resistance values.
	///
	/// Tests use the real generated serializer — no in-test reimplementation.
	/// </summary>
	[TestFixture]
	public class AttributeReconcileEntryTests
	{
		[Test]
		public void Equals_DetectsEveryFieldDivergence()
		{
			try
			{
				AuthTestTrace.LogTestStart(nameof(Equals_DetectsEveryFieldDivergence),
					"AttributeReconcileEntry.Equals must detect divergence in every field (TemplateID, Value, ExternalModifier).")
					.GetAwaiter().GetResult();

				var baseline = new AttributeReconcileEntry { TemplateID = 7, Value = 100, ExternalModifier = 25 };
				AuthTestTrace.Log("AttributeReconcileEntryTests", "STEP",
					"baseline { TemplateID=7, Value=100, ExternalModifier=25 } — probing each field divergence.")
					.GetAwaiter().GetResult();
				LogAssert.IsTrue(baseline.Equals(baseline), "An entry must equal itself.");

				var diffTemplate = baseline; diffTemplate.TemplateID = 8;
				LogAssert.IsFalse(baseline.Equals(diffTemplate),
					"TemplateID divergence must be detected — otherwise a snapshot-position swap is silent.");

				var diffValue = baseline; diffValue.Value = 101;
				LogAssert.IsFalse(baseline.Equals(diffValue),
					"Value divergence must be detected — primary attribute desync field.");

				var diffMod = baseline; diffMod.ExternalModifier = 26;
				LogAssert.IsFalse(baseline.Equals(diffMod),
					"ExternalModifier divergence must be detected — buff/equip/region desync field.");

				AuthTestTrace.Log("AttributeReconcileEntryTests", "SUCCESS", nameof(Equals_DetectsEveryFieldDivergence)).GetAwaiter().GetResult();
			}
			catch (Exception ex)
			{
				AuthTestTrace.Log("AttributeReconcileEntryTests", "FAILURE", $"{nameof(Equals_DetectsEveryFieldDivergence)}: {ex.Message}\n{ex.StackTrace}").GetAwaiter().GetResult();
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
					"Two entries with identical fields must be Equal and must produce identical hash codes.")
					.GetAwaiter().GetResult();

				var a = new AttributeReconcileEntry { TemplateID = 11, Value = 50, ExternalModifier = 7 };
				var b = new AttributeReconcileEntry { TemplateID = 11, Value = 50, ExternalModifier = 7 };
				AuthTestTrace.Log("AttributeReconcileEntryTests", "STEP",
					$"a.GetHashCode()={a.GetHashCode()} b.GetHashCode()={b.GetHashCode()} a.Equals(b)={a.Equals(b)}")
					.GetAwaiter().GetResult();

				LogAssert.IsTrue(a.Equals(b), "Identical-field entries must compare equal.");
				LogAssert.AreEqual(a.GetHashCode(), b.GetHashCode(),
					"Equal entries must produce equal hash codes (Equals/GetHashCode contract).");

				AuthTestTrace.Log("AttributeReconcileEntryTests", "SUCCESS", nameof(EqualsHashCodeContract_Holds)).GetAwaiter().GetResult();
			}
			catch (Exception ex)
			{
				AuthTestTrace.Log("AttributeReconcileEntryTests", "FAILURE", $"{nameof(EqualsHashCodeContract_Holds)}: {ex.Message}\n{ex.StackTrace}").GetAwaiter().GetResult();
				throw;
			}
			finally
			{
				AuthTestTrace.LogTestEnd(nameof(EqualsHashCodeContract_Holds)).GetAwaiter().GetResult();
			}
		}

		/// <summary>Every field of an entry survives the generated serializer, negative template ids included.</summary>
		[Test]
		public void WireRoundTrip_PreservesEveryField()
		{
			AttributeReconcileEntry[] entries =
			{
				new AttributeReconcileEntry { TemplateID = 5, Value = 30, ExternalModifier = 7 },
				new AttributeReconcileEntry { TemplateID = -1_900_000_001, Value = -4, ExternalModifier = int.MinValue },
				default,
			};

			foreach (AttributeReconcileEntry sent in entries)
			{
				AttributeReconcileEntry received = WireRoundTrip.RoundTrip(sent);
				LogAssert.IsTrue(sent.Equals(received),
					$"Entry {{ TemplateID={sent.TemplateID}, Value={sent.Value}, ExternalModifier={sent.ExternalModifier} }} must survive the wire unchanged.");
			}
		}
	}
}