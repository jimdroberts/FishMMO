using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.NameGeneration.Editor;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementNaming"/>: an occupier's name for a town is drawn the same every time, never the old name, in
	/// the occupier's style; and the lines the map and the refusal show.
	/// </summary>
	[TestFixture]
	public class SettlementNamingTests
	{
		private RaceTemplate dwarf;
		private RaceTemplate elf;

		[OneTimeSetUp]
		public void LoadNaming()
		{
			NamingTemplateEditorLoader.EnsureLoaded();
			dwarf = RaceRegistry.Get("dwarf");
			elf = RaceRegistry.Get("elf");
		}

		private static SettlementSite Town(int id = 0x1234, string name = "Kharum")
			=> new SettlementSite(id, POIType.Town, "human", name, Vector3.zero, 40f);

		[Test]
		public void TheSameOccupationGivesTheSameName()
		{
			Assume.That(NameGenerator.IsReady && dwarf != null, "the naming templates are loaded");
			string first = SettlementNaming.NameFor(Town(), dwarf, 3);
			string second = SettlementNaming.NameFor(Town(), dwarf, 3);
			Assert.IsFalse(string.IsNullOrEmpty(first));
			Assert.AreEqual(first, second);
		}

		[Test]
		public void ALaterRevisionOrAnotherSiteDrawsAgain()
		{
			Assume.That(NameGenerator.IsReady && dwarf != null, "the naming templates are loaded");
			var names = new HashSet<string>();
			for (int revision = 1; revision <= 6; revision++)
			{
				names.Add(SettlementNaming.NameFor(Town(), dwarf, revision));
			}
			for (int id = 1; id <= 6; id++)
			{
				names.Add(SettlementNaming.NameFor(Town(id), dwarf, 1));
			}
			Assert.Greater(names.Count, 6, "twelve draws are not mostly one name");
		}

		[Test]
		public void TheNameIsInTheHoldersStyle()
		{
			Assume.That(NameGenerator.IsReady && dwarf != null && elf != null, "the naming templates are loaded");
			int differ = 0;
			for (int revision = 1; revision <= 8; revision++)
			{
				string dwarven = SettlementNaming.NameFor(Town(), dwarf, revision);
				string elven = SettlementNaming.NameFor(Town(), elf, revision);
				Assert.IsFalse(string.IsNullOrEmpty(dwarven));
				Assert.IsFalse(string.IsNullOrEmpty(elven));
				if (dwarven != elven)
				{
					differ++;
				}
			}
			Assert.GreaterOrEqual(differ, 7, "the same draw in two races' phonologies gives two names");
		}

		[Test]
		public void NeverTheOldName()
		{
			Assume.That(NameGenerator.IsReady && dwarf != null, "the naming templates are loaded");
			string drawn = SettlementNaming.NameFor(Town(), dwarf, 1);
			// Cut a town with exactly that name: the occupier must call it something else.
			string again = SettlementNaming.NameFor(Town(name: drawn), dwarf, 1);
			Assert.IsFalse(string.IsNullOrEmpty(again));
			Assert.AreNotEqual(drawn, again);
		}

		[Test]
		public void NoHolderNoName()
		{
			Assert.IsNull(SettlementNaming.NameFor(Town(), null, 1));
			Assert.IsNull(SettlementNaming.NameFor(null, dwarf, 1));
		}

		[Test]
		public void TheLinesTheMapAndTheRefusalShow()
		{
			Assume.That(dwarf != null, "the dwarf race is loaded");
			string plural = RaceNaming.PluralOf(dwarf);
			Assert.AreEqual("Held by the " + plural, SettlementNaming.HeldByLine(dwarf));
			Assert.IsNull(SettlementNaming.HeldByLine(null));
			Assert.AreEqual("Kharum (ruined)", SettlementNaming.MapLabel("Kharum", SettlementCondition.Sacked));
			Assert.AreEqual("Kharum", SettlementNaming.MapLabel("Kharum", SettlementCondition.Occupied));
			Assert.AreEqual("Kharum", SettlementNaming.MapLabel("Kharum", SettlementCondition.Held));
			Assert.AreEqual($"Kharum's {plural} will not deal with you.", SettlementNaming.RefusalLine("Kharum", dwarf));
		}
	}
}
