using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.NameGeneration.Editor;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementPlaceNames"/> through <see cref="PlaceNameOverrides"/>: what the map, the waypoints and the
	/// region toast show for a town that changed hands.
	/// </summary>
	[TestFixture]
	public class SettlementPlaceNamesTests
	{
		private SettlementTestScene scene;
		private PlaceNameOverrides.Resolver previous;

		[SetUp]
		public void SetUp()
		{
			previous = PlaceNameOverrides.Source;
			SettlementsClient.Install(); // [RuntimeInitializeOnLoadMethod] does not run in EditMode.
			scene = new SettlementTestScene();
			scene.Site(1, POIType.Town, "dwarf", "Kharum", Vector3.zero, 40f);
			scene.Site(2, POIType.Village, "elf", "Lindale", new Vector3(200, 0, 0), 25f);
			scene.Register();
		}

		[TearDown]
		public void TearDown()
		{
			scene.Dispose();
			PlaceNameOverrides.Source = previous;
		}

		private static void Set(int site, SettlementCondition condition, int race = 0, string name = null)
			=> SettlementStates.Apply(SettlementTestScene.Name,
				new SettlementState { SiteId = site, Condition = condition, HolderRaceID = race, Name = name, Revision = 1 });

		[Test]
		public void TheModuleIsThePlaceNameSource()
		{
			Assert.IsNotNull(PlaceNameOverrides.Source);
		}

		[Test]
		public void AHeldTownReadsAsBaked()
		{
			Assert.IsFalse(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, Vector3.zero, "Kharum", out _));
			Assert.AreEqual("Kharum", PlaceNameOverrides.NameOr(SettlementTestScene.Name, Vector3.zero, "Kharum"));
		}

		[Test]
		public void AnOccupiedTownShowsItsNewNameAndHolders()
		{
			NamingTemplateEditorLoader.EnsureLoaded();
			RaceTemplate orc = RaceRegistry.Get("orc");
			Assume.That(orc != null, "the orc race is loaded");
			Set(1, SettlementCondition.Occupied, RaceRegistry.IDOf(orc), "Gorzag");

			Assert.IsTrue(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, Vector3.zero, "Kharum", out PlaceNameOverride result));
			Assert.AreEqual("Gorzag", result.Name);
			Assert.AreEqual("Gorzag", result.MapLabel);
			Assert.AreEqual("Held by the " + RaceNaming.PluralOf(orc), result.Note);

			Assert.AreEqual("Gorzag", PlaceNameOverrides.NameOr(SettlementTestScene.Name, new Vector3(10, 0, 10), "Kharum"), "its waypoint, its region");
			Assert.AreEqual("Gorzag Graveyard", PlaceNameOverrides.NameOr(SettlementTestScene.Name, new Vector3(30, 0, 0), "Kharum Graveyard"),
				"a place named after the town follows it");
			Assert.IsTrue(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, new Vector3(30, 0, 0), "Kharum Graveyard", out result));
			Assert.IsNull(result.Note, "only the town's own entry says who holds it");
		}

		[Test]
		public void ASackedTownIsRuinedOnTheMapOnly()
		{
			Set(1, SettlementCondition.Sacked);
			Assert.IsTrue(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, Vector3.zero, "Kharum", out PlaceNameOverride result));
			Assert.AreEqual("Kharum (ruined)", result.MapLabel);
			Assert.AreEqual("Kharum", result.Name, "the toast and the waypoint keep the name");
			Assert.IsNull(result.Note);
		}

		[Test]
		public void OtherPlacesKeepTheirNames()
		{
			Set(1, SettlementCondition.Occupied, 0, "Gorzag");
			Assert.IsFalse(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, new Vector3(5, 0, 5), "Old Well", out _),
				"a place in the town not named after it");
			Assert.IsFalse(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, new Vector3(100, 0, 0), "Kharum", out _),
				"outside the town's footprint");
			Assert.IsFalse(PlaceNameOverrides.TryResolve(SettlementTestScene.Name, new Vector3(200, 0, 0), "Lindale", out _),
				"another town, held as cut");
			Assert.IsFalse(PlaceNameOverrides.TryResolve("Another Scene", Vector3.zero, "Kharum", out _), "another scene");
		}
	}
}
