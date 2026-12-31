using System.Collections.Generic;
using System.Linq;
using FishMMO.Client;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>An instruction taken apart: words, and the keys the player has bound.</summary>
	[TestFixture]
	public class TutorialTextTests
	{
		private static string Key(string action) => action == "Jump" ? "Space" : action == "Move/up" ? "W" : null;

		private static string Shape(string text)
		{
			List<TutorialText.Piece> pieces = TutorialText.Split(text, Key);
			return string.Concat(pieces.Select(p => (p.Joined ? "" : " ") + (p.IsKey ? $"<{p.Text}>" : p.Text))).TrimStart();
		}

		[Test]
		public void AKey_IsDrawnAsItIsBound_WithItsFullStop()
		{
			Assert.AreEqual("Press <Space>. Hold <W> to run", Shape("Press [Jump].  Hold [Move/up]\nto run"));
		}

		[Test]
		public void TwoKeysTogether_StayTogether()
		{
			Assert.AreEqual("<W><Space>", Shape("[Move/up][Jump]"));
		}

		[Test]
		public void AnUnknownAction_IsDrawnAsWritten_AndAnOpenBracketIsAWord()
		{
			Assert.AreEqual("<Fly> up", Shape("[Fly] up"));
			Assert.AreEqual("a [Jump", Shape("a [Jump"));
			Assert.AreEqual("[] is nothing", Shape("[] is nothing"));
		}

		[Test]
		public void NoText_IsNoPieces()
		{
			CollectionAssert.IsEmpty(TutorialText.Split(null, Key));
			CollectionAssert.IsEmpty(TutorialText.Split("  \n ", Key));
		}

		[Test]
		public void EveryTip_HasABitOfItsOwn()
		{
			List<byte> bits = TutorialGuide.Tips.Select(tip => tip.Bit).Append(TutorialGuide.WelcomeBit).ToList();
			CollectionAssert.AllItemsAreUnique(bits);
			Assert.IsTrue(bits.All(bit => bit <= 62), "The record is one signed 64-bit number.");
			Assert.IsTrue(TutorialGuide.Tips.All(tip => (tip.Window != null) != (tip.When != null)), "A tip comes with its window or at its moment.");
		}
	}
}
