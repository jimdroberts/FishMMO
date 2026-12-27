using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// How a player somebody else watches is drawn: what the server says of it (<see cref="ObservedMotion.Tell"/>) over
	/// what the watcher sees under its feet.
	/// </summary>
	[TestFixture]
	public class ObservedFootingTests
	{
		private static CharacterMotion Told(byte mode, bool seenGrounded, bool seenSwimming = false)
		{
			var motion = new CharacterMotion { Grounded = seenGrounded, Swimming = seenSwimming };
			ObservedMotion.Tell(mode, ref motion);
			return motion;
		}

		[Test]
		public void APlayerToldStanding_IsDrawnStanding_WhateverTheRayUnderItMisses([Values] bool seenGrounded, [Values] bool seenSwimming)
		{
			CharacterMotion motion = Told(MovementModeBits.Standing, seenGrounded, seenSwimming);
			Assert.IsTrue(motion.Grounded);
			Assert.IsFalse(motion.Swimming);
			Assert.IsFalse(motion.Climbing);
		}

		[Test]
		public void APlayerNotToldStanding_FallsUnlessGroundIsSeen()
		{
			Assert.IsFalse(Told(0, seenGrounded: false).Grounded, "in the air");
			Assert.IsTrue(Told(0, seenGrounded: true).Grounded, "a hop down a step is no fall");
		}

		[Test]
		public void SwimmingAndClimbing_AreNeverStanding()
		{
			Assert.IsFalse(Told(MovementModeBits.Swimming | MovementModeBits.Standing, seenGrounded: true).Grounded);
			Assert.IsTrue(Told(MovementModeBits.Swimming | MovementModeBits.Standing, seenGrounded: true).Swimming);
			Assert.IsFalse(Told(MovementModeBits.Climbing, seenGrounded: true).Grounded);
			Assert.IsTrue(Told(MovementModeBits.Climbing, seenGrounded: true).Climbing);
		}

		[Test]
		public void AFlyingGameMaster_StandsInTheAir_AndBeingHiddenChangesNothing()
		{
			Assert.IsTrue(Told(MovementModeBits.Flying, seenGrounded: false).Grounded);
			Assert.IsFalse(Told(MovementModeBits.Hidden, seenGrounded: false).Grounded);
			Assert.IsTrue(Told(MovementModeBits.Hidden | MovementModeBits.Standing, seenGrounded: false).Grounded);
		}

		[Test]
		public void EveryBit_IsItsOwn()
		{
			int all = 0;
			foreach (byte bit in new[] { MovementModeBits.Swimming, MovementModeBits.Climbing, MovementModeBits.Flying, MovementModeBits.Hidden, MovementModeBits.Standing })
			{
				Assert.IsTrue(Mathf.IsPowerOfTwo(bit));
				Assert.AreEqual(0, all & bit);
				all |= bit;
			}
		}
	}
}
