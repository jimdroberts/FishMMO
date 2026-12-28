using UnityEngine.UIElements;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>Puts the Structures page in the dashboard's World Building group.</summary>
	internal sealed class StructuresDashboardCategories : IDashboardCategoryProvider
	{
		/// <inheritdoc />
		public int Order => 320;

		/// <inheritdoc />
		public void AddCategories(DashboardCategoryList list)
		{
			DashboardFullPages.Register(StructuresPage.PageName, StructuresPage.PageGroup, StructuresPage.PageOrder, Create);
			list.Dashboard.RegisterFullPageCategories(StructuresPage.PageGroup);
		}

		private static VisualElement Create() => new StructuresPage();
	}
}
