using System;
using System.Reflection;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the observed buff entry's duration encoding, its structural equality, and how a
	/// receiver takes in a stated strip.
	/// </summary>
	/// <remarks>
	/// The strip reaches observers as replicated state (<see cref="BuffControllerComponent.ObservedBuffs"/>),
	/// written only on a structural change or an imminent lapse. Structural equality is what decides
	/// a change, so remaining duration must never count as one.
	/// </remarks>
	[TestFixture]
	public class ObservedBuffDeltaTests
	{
		private const BindingFlags PrivateInstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;

		// ── Duration encoding ────────────────────────────────────────────────────────

		/// <summary>Remaining duration must survive a round trip within the wire's resolution.</summary>
		[Test]
		public void ObservedBuffEntry_RemainingSeconds_RoundTripsAtDecisecondResolution()
		{
			float[] cases = { 0f, 0.05f, 1f, 12.34f, 99.9f, 6553.4f };

			for (int i = 0; i < cases.Length; ++i)
			{
				float decoded = ObservedBuffEntry.DecodeSeconds(ObservedBuffEntry.EncodeSeconds(cases[i]));
				LogAssert.IsTrue(Mathf.Abs(decoded - cases[i]) <= 0.05f,
					$"{cases[i]}s decoded as {decoded}s; deciseconds must round trip within half a tenth.");
			}
		}

		/// <summary>A duration past the encodable range must clamp rather than wrap.</summary>
		/// <remarks>
		/// A wrap would turn a two-hour buff into a bar that shows a few seconds left and empties,
		/// which reads as a bug rather than as the clamp it is.
		/// </remarks>
		[Test]
		public void ObservedBuffEntry_RemainingSeconds_ClampsInsteadOfWrapping()
		{
			LogAssert.AreEqual(ushort.MaxValue, ObservedBuffEntry.EncodeSeconds(ObservedBuffEntry.MaxEncodableSeconds + 1000f),
				"A duration past the encodable range must saturate.");
			LogAssert.AreEqual((ushort)0, ObservedBuffEntry.EncodeSeconds(-5f),
				"A negative duration must encode as zero, not wrap to the top of the range.");
		}

		// ── Structural equality ──────────────────────────────────────────────────────

		/// <summary>
		/// Remaining duration must not count as a structural difference.
		/// </summary>
		/// <remarks>
		/// It moves on every buff on every tick. Counting it would mark the whole strip changed
		/// every tick and collapse the delta straight back into the full resend it replaced.
		/// </remarks>
		[Test]
		public void StructurallyEquals_IgnoresRemainingSeconds_ButNotStacks()
		{
			ObservedBuffEntry a = new ObservedBuffEntry { TemplateID = 1, Stacks = 2, RemainingSeconds = 30f };
			ObservedBuffEntry aged = new ObservedBuffEntry { TemplateID = 1, Stacks = 2, RemainingSeconds = 4f };
			ObservedBuffEntry restacked = new ObservedBuffEntry { TemplateID = 1, Stacks = 3, RemainingSeconds = 30f };

			LogAssert.IsTrue(a.StructurallyEquals(aged),
				"A buff whose duration merely advanced is the SAME buff. Treating it as changed would " +
				"put every visible buff in every delta, every tick.");
			LogAssert.IsFalse(a.StructurallyEquals(restacked),
				"A stack change is structural and must be sent.");
		}

		// ── Receiver merge ───────────────────────────────────────────────────────────

		/// <summary>A stated strip must add, replace, and remove without duplicating entries.</summary>
		[Test]
		public void ApplyObservedBuffs_AddsReplacesAndRemoves()
		{
			GameObject go = new GameObject("BuffStripApply");
			try
			{
				BuffController controller = go.AddComponent<BuffController>();
				/* Real cached templates: materialisation drops an entry whose template it cannot
				 * resolve, because there is nothing to tick or draw for one. */
				int t1 = CacheTemplate("MergeProbe_1", 10f).ID;
				int t2 = CacheTemplate("MergeProbe_2", 20f).ID;
				int t3 = CacheTemplate("MergeProbe_3", 30f).ID;

				SetObservedBuffs(controller,
					new ObservedBuffEntry { TemplateID = t1, Stacks = 0, RemainingSeconds = 10f },
					new ObservedBuffEntry { TemplateID = t2, Stacks = 0, RemainingSeconds = 20f });

				SetObservedBuffs(controller,
					new ObservedBuffEntry { TemplateID = t2, Stacks = 4, RemainingSeconds = 25f },
					new ObservedBuffEntry { TemplateID = t3, Stacks = 0, RemainingSeconds = 30f });

				LogAssert.AreEqual(2, controller.Buffs.Count,
					"Template 1 left, 2 restacked, 3 added: two entries should remain.");
				LogAssert.IsFalse(HasTemplate(controller, t1), "A template absent from the stated strip must leave.");

				LogAssert.AreEqual(4, FindTemplate(controller, t2).Stacks,
					"A restated entry must REPLACE the held one, not sit alongside it.");
				LogAssert.AreEqual(1, CountTemplate(controller, t2),
					"A restated entry must appear exactly once. Two copies of one template would draw two " +
					"icons and spawn a second FX instance for the same buff.");
				LogAssert.IsTrue(HasTemplate(controller, t3), "An added template must join the strip.");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		// ── Helpers ──────────────────────────────────────────────────────────────────

		/// <summary>A cached buff template — materialisation drops entries it cannot resolve.</summary>
		private static BaseBuffTemplate CacheTemplate(string name, float duration)
		{
			MergeProbeTemplate t = ScriptableObject.CreateInstance<MergeProbeTemplate>();
			t.name = name;
			t.Duration = duration;
			t.TickRate = 1f;
			t.AddToCache(t.name);
			return t;
		}

		private sealed class MergeProbeTemplate : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public override GameObject OnApplyFX(Buff buff, ICharacter target) => null;
			public override void OnRemoveFX(GameObject fxInstance, ICharacter target) { }
		}

		private static void SetObservedBuffs(BuffController controller, params ObservedBuffEntry[] entries)
		{
			/* Seeds the real container, materialising the entries the way an arriving strip is
			 * materialised in production. */
			typeof(BuffController)
				.GetMethod("ApplyObservedBuffs", PrivateInstanceFlags)
				.Invoke(controller, new object[] { entries });
		}

		private static void SetProperty(BuffController controller, string name, float value)
		{
			PropertyInfo property = typeof(BuffController).GetProperty(name);
			LogAssert.IsNotNull(property, $"BuffController.{name} must exist.");
			property.SetValue(controller, value);
		}

		private static bool HasTemplate(BuffController controller, int templateID)
		{
			return CountTemplate(controller, templateID) > 0;
		}

		private static int CountTemplate(BuffController controller, int templateID)
		{
			int count = 0;
			for (int i = 0; i < controller.Buffs.Count; ++i)
			{
				if (BuffList(controller)[i].Template.ID == templateID)
				{
					++count;
				}
			}
			return count;
		}

		/// <summary>The live buff for a template, or a failure naming what was missing.</summary>
		private static Buff FindTemplate(BuffController controller, int templateID)
		{
			if (controller.Buffs.TryGetValue(templateID, out Buff buff))
			{
				return buff;
			}
			throw new InvalidOperationException($"Template {templateID} is not in the buff container.");
		}

		/// <summary>The controller's buffs in template order — Buffs is the single container now.</summary>
		private static List<Buff> BuffList(BuffController controller)
		{
			List<Buff> list = new List<Buff>();
			foreach (Buff b in controller.Buffs.Values) { list.Add(b); }
			return list;
		}

		/// <summary>Remaining seconds for a buff, at the controller's current tick.</summary>
		private static float RemainingOf(BuffController controller, Buff buff)
			=> buff.RemainingSeconds(controller.GetCurrentDomainTick());

	}
}
