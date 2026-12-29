using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using FishMMO.Client;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The Housing module: the housing system, its windows, its operator commands and the bank's
	/// vault link live in <c>Assets/FishMMO/Modules/Housing</c>; the plot foundations in the world scenes stay in the core.
	/// </summary>
	[TestFixture]
	public class HousingModuleTests
	{
		private const string ModuleFolder = "Assets/FishMMO/Modules/Housing";

		[Test]
		public void TheSceneServerAdoptsTheHousingSystem()
		{
			string guid = AssetDatabase.AssetPathToGUID(ProjectFiles.Path(ModuleFolder + "/Server/HousingSystem.asset"));
			string group = ProjectFiles.ReadAllText("Assets/AddressableAssetsData/AssetGroups/Server_Static_Permanent.asset").Replace("\r\n", "\n");
			LogAssert.IsTrue(Regex.IsMatch(group, $@"- m_GUID: {guid}\n(?:    .*\n)*?    - SceneServer_Systems\n"), "it carries the SceneServer_Systems label");
			LogAssert.IsFalse(ProjectFiles.ReadAllText("Assets/Scenes/Server/SceneServer.unity").Contains(guid), "the scene server's own list does not name it");
		}

		[Test]
		public void EveryWindowIsPlacedIntoTheWorldGui()
		{
			string client = ProjectFiles.ReadAllText("Assets/AddressableAssetsData/AssetGroups/Client_Dynamic.asset").Replace("\r\n", "\n");
			string scene = ProjectFiles.ReadAllText("Assets/Scenes/Client/ClientWorldGUI.unity");
			foreach ((string prefab, string script) in new[] { ("UIHousingPlot", "UITKHousingPlot"), ("UIHousingVault", "UITKHousingVault"), ("UIHousingBuild", "UITKHousingBuild") })
			{
				string guid = AssetDatabase.AssetPathToGUID(ProjectFiles.Path($"{ModuleFolder}/Client/{prefab}.prefab"));
				LogAssert.IsTrue(Regex.IsMatch(client, $@"- m_GUID: {guid}\n    m_Address: {prefab}\n(?:    .*\n)*?    - ClientWorldGUI_Panels\n"),
					$"{prefab} is labelled for ClientWorldGUI under its UIManager key");
				string scriptGuid = AssetDatabase.AssetPathToGUID(ProjectFiles.Path($"{ModuleFolder}/Client/{script}.cs"));
				LogAssert.IsFalse(scene.Contains(scriptGuid), $"the world GUI scene no longer holds {prefab}");
			}
		}

		[Test]
		public void TheBuildWindowHasItsGhostMaterial()
		{
			UnityEngine.GameObject prefab = AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(ProjectFiles.Path(ModuleFolder + "/Client/UIHousingBuild.prefab"));
			LogAssert.IsNotNull(prefab, "the build window's prefab");
			LogAssert.AreEqual(UITKHousingBuild.ControlName, prefab.name, "the plot window opens it by this name");
			UITKHousingBuild window = prefab.GetComponent<UITKHousingBuild>();
			LogAssert.IsTrue(window != null && window.GhostMaterial != null, "with something to draw the ghost with");
			LogAssert.IsTrue(window.GhostMaterial.shader.name == "Universal Render Pipeline/Unlit" && window.GhostMaterial.renderQueue >= 3000, "that is see-through");
			LogAssert.IsTrue(window.ReleasesCursor && window.CloseOnEscape, "placing needs the pointer, and Escape ends it");
		}

		/// <summary>
		/// The ready-made houses: each is loaded by the client and the server at start, has a prefab to stand up, a price, room
		/// on a small lot, and a kit to come back out of the house vault as. The kit is loaded too: a bag naming an item that
		/// is not would lose it.
		/// </summary>
		[Test]
		public void TheReadyMadeHousesAreOffered_WithTheirKits()
		{
			const string Houses = "Assets/FishMMO/Modules/Structures/Templates/Houses";
			if (!AssetDatabase.IsValidFolder(Houses))
			{
				Assert.Ignore("The Structures module (the ready-made houses) is not installed.");
			}
			string group = ProjectFiles.ReadAllText("Assets/AddressableAssetsData/AssetGroups/Shared_Static_Permanent.asset").Replace("\r\n", "\n");
			bool Loaded(UnityEngine.Object asset, string address)
			{
				string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
				return Regex.IsMatch(group, $@"- m_GUID: {guid}\n    m_Address: {Regex.Escape(address)}\n(?:    .*\n)*?    - Shared_Static_Permanent\n");
			}

			PlotStructureTemplate[] houses = AssetDatabase.FindAssets("t:PlotStructureTemplate", new[] { Houses })
				.Select(guid => AssetDatabase.LoadAssetAtPath<PlotStructureTemplate>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
			LogAssert.IsTrue(houses.Length >= 4, "the houses the Structures module ships");
			foreach (PlotStructureTemplate house in houses)
			{
				LogAssert.IsTrue(Loaded(house, "Structure/" + house.name), $"{house.name} is loaded at start");
				LogAssert.IsTrue(house.Prefab != null && house.Price > 0, $"{house.name} has a prefab and a price");
				LogAssert.IsTrue(house.SafeFootprint.x <= 16f && house.SafeFootprint.y <= 16f && house.SafeHeight <= 12f + PlotBuildRules.HeightTolerance,
					$"{house.name} fits on the smallest lot");
				LogAssert.IsFalse(house.DisplayName.EndsWith("Plot Structure"), "players read its name without the asset's ending");
				LogAssert.IsNotNull(house.Kit, $"{house.name} can be bought back out of the vault");
				LogAssert.AreSame(house, house.Kit.Structure, "as a kit that builds the same house");
				LogAssert.IsTrue(Loaded(house.Kit, house.Kit.name), $"{house.Kit.name} is loaded at start");
			}
		}

		[Test]
		public void ThePlotCommandsComeFromTheModule()
		{
			LogAssert.IsTrue(OperatorCommandProviders.All.Any(p => p is HousingOperatorCommands), "the module adds /gm plot and /admin plot");
			HousingOperatorCommands commands = new HousingOperatorCommands();
			LogAssert.IsTrue(commands.GameMasterCommands(null).Any(c => c.Name == "plot") &&
				commands.AdministratorCommands(null).Any(c => c.Name == "plot" && c.Destructive), "both tiers, the administrator's marked destructive");

			// The /gm and /admin sets are the Staff module's; checked when it is installed.
			const string AdminPath = "Assets/FishMMO/Modules/Staff/Server/StaffSystem.AdminCommands.cs";
			const string GameMasterPath = "Assets/FishMMO/Modules/Staff/Server/StaffSystem.GameMasterCommands.cs";
			if (ProjectFiles.Exists(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), AdminPath)))
			{
				string admin = ProjectFiles.ReadAllText(AdminPath);
				string gm = ProjectFiles.ReadAllText(GameMasterPath);
				LogAssert.IsFalse(admin.Contains("BuildAdminHousingCommands"), "the admin set names nothing of housing");
				LogAssert.IsTrue(admin.Contains("provider.AdministratorCommands(this)") && gm.Contains("provider.GameMasterCommands(this)"),
					"both sets take the modules' commands");
			}
		}

		[Test]
		public void TheBankOffersTheVaultThroughAModuleLink()
		{
			HousingClient.Install(); // [RuntimeInitializeOnLoadMethod] does not run in EditMode.
			LogAssert.IsTrue(BankWindowLinks.All.Any(l => l.Id == HousingClient.VaultLinkId && l.Label == "House vault"), "the module registers the link");

			// The bank window is the Items module's; without it there is no window to offer the link from.
			if (!ProjectFiles.Exists(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Assets/FishMMO/Modules/Items/Client/UITKBank.cs")))
			{
				Assert.Ignore("The Items module (the bank window) is not installed.");
			}
			string bank = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Items/Client/UITKBank.cs");
			string bankUxml = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Items/Client/UIBank.uxml");
			LogAssert.IsFalse(bank.Contains("UITKHousingVault") || bankUxml.Contains("bank-vault-button"), "the bank names nothing of housing");
			LogAssert.IsTrue(bankUxml.Contains("name=\"bank-module-links\""), "it has a place for module links");
		}
	}
}
