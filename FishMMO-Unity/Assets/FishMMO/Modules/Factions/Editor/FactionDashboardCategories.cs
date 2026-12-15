#if UNITY_EDITOR
namespace FishMMO.Shared
{
	/// <summary>The Factions module's Dashboard entries (they were in the Character categories; the module brings its own).</summary>
	/// <remarks>
	/// A faction made here is filed with the non-race factions: race factions come from the roster builder, one per race,
	/// so a hand-made one is a banner of no one race. Wherever it is made, <see cref="FactionAssetGuard"/> registers it in
	/// Addressables, and <see cref="FactionRosterValidation"/> says what it still needs.
	/// </remarks>
	internal sealed class FactionDashboardCategories : IDashboardCategoryProvider
	{
		public int Order => 110;

		public void AddCategories(DashboardCategoryList list)
		{
			list.Add<FactionTemplate>("Factions", "Character",
				FactionRosterBuilder.NonRaceFolder,
				"FishMMO/Character/Faction/Faction");

			list.Add<FactionKinTemplate>("Faction Kin Groups", "Character",
				FactionRosterBuilder.KinFolder,
				"FishMMO/Character/Faction/Kin Group");

			// The groups against each other, full width, with the roster builder and the check.
			DashboardFullPages.Register(FactionGroupsPage.PageName, "Character", 0, () => new FactionGroupsPage());
			list.AddToolPage(FactionGroupsPage.PageName, "Character");
		}
	}
}
#endif
