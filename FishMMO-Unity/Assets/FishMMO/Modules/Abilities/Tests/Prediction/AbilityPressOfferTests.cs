using System.Reflection;
using FishMMO.Abilities;
using FishMMO.Client;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An ability press survives inputs that never reach the server: the owner puts it on several in a row under one number
	/// (<see cref="AbilityPressOffer"/>) and leaves what it has begun standing until the server has had them all. And the cast
	/// bar that shows the cast moves between its reports (<see cref="CastBarMotion"/>).
	/// </summary>
	[TestFixture]
	public class AbilityPressOfferTests
	{
		private const long Mount = 7L;
		private static int Data => 1 << (int)AbilityActivationFlags.IsActualData;

		[Test]
		public void APress_IsOnSixInputsUnderOneNumber()
		{
			AbilityPressOffer offer = default;
			for (uint tick = 100u; tick < 110u; ++tick)
			{
				long pressed = tick == 100u ? Mount : AbilityController.NO_ABILITY;
				int flags = Data;
				AbilityController.OfferPress(ref offer, 3, tick, ref pressed, ref flags);
				bool carries = tick < 100u + AbilityPressOffer.TicksOffered;
				LogAssert.AreEqual(carries ? Mount : AbilityController.NO_ABILITY, pressed, $"tick {tick}");
				LogAssert.AreEqual(carries ? (byte)4 : (byte)0, AbilityPressNumber.Read(flags), $"tick {tick}: its number");
				LogAssert.IsTrue(flags.IsFlagged(AbilityActivationFlags.IsActualData), "the other flags stand");
			}
		}

		[Test]
		public void AnItemsPress_IsAnItemsOnEveryInput()
		{
			AbilityPressOffer offer = default;
			long pressed = Mount;
			int flags = Data;
			flags.EnableBit(AbilityActivationFlags.IsConsumable);
			AbilityController.OfferPress(ref offer, 0, 100u, ref pressed, ref flags);
			pressed = AbilityController.NO_ABILITY;
			flags = Data;
			AbilityController.OfferPress(ref offer, 1, 101u, ref pressed, ref flags);
			LogAssert.IsTrue(pressed == Mount && flags.IsFlagged(AbilityActivationFlags.IsConsumable), "the repeat says what kind of id it carries");
		}

		[Test]
		public void ACancel_TakesTheRepeatsBack_AndANewPressReplacesThem()
		{
			AbilityPressOffer offer = AbilityPressOffer.Begin(Mount, false, 1, 100u);
			long pressed = AbilityController.NO_ABILITY;
			int flags = Data;
			flags.EnableBit(AbilityActivationFlags.Interrupt);
			AbilityController.OfferPress(ref offer, 1, 101u, ref pressed, ref flags);
			flags = Data;
			AbilityController.OfferPress(ref offer, 1, 102u, ref pressed, ref flags);
			LogAssert.AreEqual(AbilityController.NO_ABILITY, pressed, "a cancelled press is not asked for again");
			LogAssert.IsTrue(flags.IsFlagged(AbilityActivationFlags.Interrupt) && AbilityPressNumber.Read(flags) == 2, "the cancel is, under its own number");

			offer = AbilityPressOffer.Begin(Mount, false, 1, 100u);
			pressed = 9L;
			flags = Data;
			AbilityController.OfferPress(ref offer, 1, 101u, ref pressed, ref flags);
			LogAssert.IsTrue(offer.Id == 9L && offer.Number == 2 && offer.FirstTick == 101u, "the new press");
			LogAssert.IsFalse(flags.IsFlagged(AbilityActivationFlags.Interrupt), "a press after a press cancels nothing");
		}

		[Test]
		public void ACancel_IsOnSixInputsUnderOneNumber()
		{
			AbilityPressOffer offer = default;
			for (uint tick = 100u; tick < 110u; ++tick)
			{
				// Pressed and cancelled within one tick: the cancel stands.
				long pressed = tick == 100u ? Mount : AbilityController.NO_ABILITY;
				int flags = Data;
				if (tick == 100u)
				{
					flags.EnableBit(AbilityActivationFlags.Interrupt);
				}
				AbilityController.OfferPress(ref offer, 3, tick, ref pressed, ref flags);
				bool carries = tick < 100u + AbilityPressOffer.TicksOffered;
				LogAssert.AreEqual(carries, flags.IsFlagged(AbilityActivationFlags.Interrupt), $"tick {tick}");
				LogAssert.AreEqual(carries ? (byte)4 : (byte)0, AbilityPressNumber.Read(flags), $"tick {tick}: its number");
				LogAssert.AreEqual(AbilityController.NO_ABILITY, pressed, $"tick {tick}: it asks for nothing");
			}
		}

		[Test]
		public void APressSoonAfterACancel_CancelsAsWell_AndALaterOneDoesNot([Values(1, 5, 6)] int after)
		{
			AbilityPressOffer offer = default;
			long pressed = AbilityController.NO_ABILITY;
			int flags = Data;
			flags.EnableBit(AbilityActivationFlags.Interrupt);
			AbilityController.OfferPress(ref offer, 3, 100u, ref pressed, ref flags);
			for (uint i = 1; i < after; ++i)
			{
				pressed = AbilityController.NO_ABILITY;
				flags = Data;
				AbilityController.OfferPress(ref offer, 4, 100u + i, ref pressed, ref flags);
			}
			bool soon = after < AbilityPressOffer.TicksOffered;
			for (uint i = 0; i < 3; ++i)
			{
				pressed = i == 0 ? Mount : AbilityController.NO_ABILITY;
				flags = Data;
				AbilityController.OfferPress(ref offer, i == 0 ? (byte)4 : (byte)5, 100u + (uint)after + i, ref pressed, ref flags);
				LogAssert.IsTrue(pressed == Mount && AbilityPressNumber.Read(flags) == 5, "the press");
				LogAssert.AreEqual(soon, flags.IsFlagged(AbilityActivationFlags.Interrupt), "the cancel may still be unheard while its inputs run");
			}
			pressed = 9L;
			flags = Data;
			AbilityController.OfferPress(ref offer, 5, 120u, ref pressed, ref flags);
			LogAssert.IsFalse(flags.IsFlagged(AbilityActivationFlags.Interrupt), "the press after that one cancels nothing");
		}

		[Test]
		public void APress_DoesNotTakeTheNumberOfTheOneItReplaces()
		{
			AbilityPressOffer offer = AbilityPressOffer.Begin(Mount, false, 5, 100u);
			long pressed = 9L;
			int flags = Data;
			// A reconcile from before the first press has just set the owner back to 4.
			AbilityController.OfferPress(ref offer, 4, 101u, ref pressed, ref flags);
			LogAssert.AreEqual((byte)6, AbilityPressNumber.Read(flags), "the server may yet take 5 for the first");
		}

		[Test]
		public void Numbers_GoRoundWithoutZero_AndLeaveTheOtherBitsAlone()
		{
			byte number = 0;
			for (int i = 0; i < 40; ++i)
			{
				byte next = AbilityPressNumber.Next(number);
				LogAssert.IsTrue(next != 0 && next != number, "a new number");
				number = next;
				LogAssert.AreEqual(number, AbilityPressNumber.Read(AbilityPressNumber.Write(0x0FFF, number)), "it reads back");
				LogAssert.AreEqual(0x0FFF, AbilityPressNumber.Write(AbilityPressNumber.Write(0x0FFF, number), 0), "and leaves the flags");
			}
			foreach (AbilityActivationFlags flag in System.Enum.GetValues(typeof(AbilityActivationFlags)))
			{
				LogAssert.AreEqual(0, (1 << (int)flag) & AbilityPressNumber.Mask, $"{flag} is not a bit of the number");
			}
		}

		[Test]
		public void TheServersState_SaysWhetherThePressIsStillComing()
		{
			AbilityPressOffer offer = AbilityPressOffer.Begin(Mount, false, 4, 100u);
			LogAssert.AreEqual(AbilityPressVerdict.None, offer.Judge(99u, 3), "a tick before the press");
			LogAssert.AreEqual(AbilityPressVerdict.Waiting, offer.Judge(100u, 3), "its own input was lost, the next is still to go");
			LogAssert.AreEqual(AbilityPressVerdict.Taken, offer.Judge(100u, 4), "it came");
			for (uint tick = 101u; offer.TryRepeat(tick); ++tick)
			{
			}
			LogAssert.AreEqual(105u, offer.LastTick, "six inputs");
			LogAssert.AreEqual(AbilityPressVerdict.Waiting, offer.Judge(104u, 3), "one may still bring it");
			LogAssert.AreEqual(AbilityPressVerdict.Lost, offer.Judge(105u, 3), "none did");
			LogAssert.AreEqual(AbilityPressVerdict.None, default(AbilityPressOffer).Judge(105u, 0), "no press at all");
		}

		/// <summary>The owner's correction: nothing is taken back, and no cast bar closed, while a later input still brings the press.</summary>
		[Test]
		public void WhileThePressIsStillComing_TheCastBarStays()
		{
			const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;
			GameObject host = new GameObject("AbilityPressOffer");
			try
			{
				AbilityController controller = host.AddComponent<AbilityController>();
				if (controller.KnownAbilities == null)
				{
					controller.OnAwake();
				}
				int cancels = 0;
				controller.OnCancel += () => cancels++;
				var history = (PredictedAbilityStateHistory)typeof(AbilityController).GetField("predictedStateHistory", Any).GetValue(controller);
				for (uint tick = 99u; tick < 110u; ++tick)
				{
					history.Record(tick, 0, tick < 100u ? AbilityController.NO_ABILITY : Mount);
				}
				AbilityPressOffer offer = AbilityPressOffer.Begin(Mount, false, 4, 100u);
				for (uint tick = 101u; offer.TryRepeat(tick); ++tick)
				{
				}
				typeof(AbilityController).GetField("pressOffer", Any).SetValue(controller, offer);
				MethodInfo reconcile = typeof(AbilityController).GetMethod("ReconcilePredictedHistory", Any);

				void Answer(uint tick, byte taken)
				{
					CharacterReconcileData state = default;
					state.PackedFlagsAndSlot = CharacterReconcileData.Pack(AbilityPressNumber.Write(0, taken), -1);
					reconcile.Invoke(controller, new object[] { state, tick });
				}
				Answer(100u, 3);
				Answer(102u, 3);
				LogAssert.AreEqual(0, cancels, "the server has not had it yet: the cast goes on");
				Answer(105u, 3);
				LogAssert.AreEqual(1, cancels, "it never came: the cast is taken back");
			}
			finally
			{
				Object.DestroyImmediate(host);
			}
		}

		/// <summary>Twenty reports a second, two hundred frames: every frame moves the bar a little, and none moves it back.</summary>
		[Test]
		public void TheCastBar_MovesEveryFrame_Evenly()
		{
			const float Total = 1.5f, Frame = 1f / 130f, Tick = 0.05f;
			CastBarMotion bar = default;
			float now = 10f, next = 10f, remaining = Total;
			float last = 1f, largest = 0f;
			int still = 0, frames = 0;
			bool isNew = true;
			while (remaining > 0.001f)
			{
				if (now >= next)
				{
					bar.Report(remaining, Total, now, isNew);
					isNew = false;
					remaining -= Tick;
					next += Tick;
				}
				float shown = bar.Advance(now);
				LogAssert.IsTrue(shown <= last, "never back");
				if (frames > 0)
				{
					still += shown == last ? 1 : 0;
					largest = Mathf.Max(largest, last - shown);
				}
				last = shown;
				now += Frame;
				frames++;
			}
			LogAssert.IsTrue(still <= frames / 20, $"{still} of {frames} frames stood still");
			LogAssert.IsTrue(largest < 2f * Frame / Total, $"the largest step, {largest}, is under two frames' worth; a tick's is {Tick / Total}");
			LogAssert.IsTrue(last < 0.05f, "and it runs out with the cast");
		}

		[Test]
		public void TheCastBar_WaitsOutASmallCorrection_AndFollowsALargeOne()
		{
			CastBarMotion bar = default;
			bar.Report(1.5f, 1.5f, 0f, isNewCast: true);
			float at = bar.Advance(0.5f);
			bar.Report(1.2f, 1.5f, 0.5f, isNewCast: false);
			LogAssert.IsTrue(bar.Advance(0.5f) <= at, "a fifth of a second back: it waits");
			bar.Report(1.5f, 1.5f, 0.5f, isNewCast: false);
			LogAssert.AreEqual(1f, bar.Advance(0.5f), "the cast began over");
			LogAssert.AreEqual(0f, bar.Advance(9f), "it never runs past its end");
			bar.Report(2f, 2f, 9f, isNewCast: true);
			LogAssert.AreEqual(1f, bar.Advance(9f), "another cast starts full");
			LogAssert.AreEqual(0f, default(CastBarMotion).Advance(1f), "no cast, nothing to show");
		}
	}
}
