using System.IO;
using NUnit.Framework;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The exact view tick: a client sends the server tick it was drawing its peers at with each input, and the server
	/// rewinds lag compensation to exactly that tick rather than to an estimate of it.
	/// </summary>
	public class TimedPlaybackTests
	{
		private static string Read(string relative) =>
			ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), relative)).Replace("\r\n", "\n");

		// ── The exact view tick: the client sends the tick it draws at, the server rewinds there ──

		private static double Resolve(uint anchor, double drawn)
		{
			LagCompensationTick.EncodeViewTick(drawn, out ushort whole, out byte fraction);
			LogAssert.IsTrue(LagCompensationTick.ResolveExactViewTick(anchor, whole, fraction, out RewindTarget target),
				$"resolves (anchor {anchor}, drawn {drawn})");
			return target.AsFractionalTick;
		}

		[Test]
		public void TheServerRewindsToExactlyTheTickTheClientDrew()
		{
			// The drawn server tick is far past 16 bits, and only its low 16 bits travel.
			uint serverNow = 5_000_000u;
			double drawn = serverNow - 9.375;
			double rewound = Resolve(serverNow, drawn);
			LogAssert.IsTrue(System.Math.Abs(rewound - drawn) < 1d / 254d, $"rewound to {rewound}, drawn {drawn}");

			// A whole-tick claim and one just short of a whole tick both land exactly.
			LogAssert.IsTrue(System.Math.Abs(Resolve(serverNow, serverNow - 6d) - (serverNow - 6d)) < 1e-6, "whole tick");
			double nearlyWhole = serverNow - 4.999;
			LogAssert.IsTrue(System.Math.Abs(Resolve(serverNow, nearlyWhole) - nearlyWhole) < 1d / 254d, "fraction near 1");
		}

		[Test]
		public void AClaimFromTheFutureRewindsNothing_AndAnAncientOneIsCapped()
		{
			uint serverNow = 900_000u;
			LagCompensationTick.EncodeViewTick(serverNow + 2.5, out ushort whole, out byte fraction);
			LogAssert.IsFalse(LagCompensationTick.ResolveExactViewTick(serverNow, whole, fraction, out _),
				"a tick ahead of the server is not a view of the past");

			double rewound = Resolve(serverNow, serverNow - 400d);
			LogAssert.AreEqual((double)(serverNow - (LagCompensationTick.MaximumCompensationTicks + 1)), rewound,
				"a claim further back than the cap reaches only as far as the cap");

			LogAssert.IsFalse(LagCompensationTick.ResolveExactViewTick(serverNow, 0, 0, out _),
				"fraction code 0 means no exact claim: the round-trip estimate is used instead");
		}

		/// <summary>The exact view tick rides the controlling client's input, both halves of it.</summary>
		[Test]
		public void TheExactViewTickRidesTheReplicateInput()
		{
			string source = Read("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionControllerComponent.cs");
			LogAssert.IsTrue(source.Contains("public readonly NetworkMember<CharacterViewInput> View = new(role: PredictionRole.Predict);"),
				"the view is an input member, held over a lost tick");
			LogAssert.AreEqual(typeof(ushort), typeof(CharacterViewInput).GetField(nameof(CharacterViewInput.ViewTickOffset)).FieldType,
				"the whole ticks are in it");
			LogAssert.AreEqual(typeof(byte), typeof(CharacterViewInput).GetField(nameof(CharacterViewInput.ViewTickFraction)).FieldType,
				"and the fraction");
			LogAssert.IsTrue(source.Contains("ViewTickOffset = input.ViewTickOffset,") &&
				source.Contains("ViewTickFraction = input.ViewTickFraction,"),
				"and the input writes both");
		}
	}
}
