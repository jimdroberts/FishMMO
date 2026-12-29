using System.Linq;
using System.Reflection;
using FishMMO.Client;
using FishMMO.Shared;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The build window against the real UXML: what it lists, what each kind of visitor may press, and that it follows the
	/// server's answers. Nothing is sent: the session it has never reached a server.
	/// </summary>
	[TestFixture]
	public class BuildPanelTests
	{
		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const string UxmlPath = "Assets/FishMMO/Modules/Housing/Client/UIHousingBuild.uxml";
		private const string HouseName = "Test Window House";
		private static readonly Vector3 At = new Vector3(7000f, 5f, 7000f);

		private HousingTestPlot world;
		private PlotFoundation plot;
		private PlotStructureTemplate house;
		private GameObject host;
		private UITKHousingBuild window;
		private UIDocument document;
		private PanelSettings settings;
		private CoreManager session;
		private CoreManager sessionBefore;

		[SetUp]
		public void SetUp()
		{
			world = new HousingTestPlot();
			house = world.Structure(HouseName, price: 1500);
			plot = world.Plot(At);
			sessionBefore = Client.Client.NetworkManager;
			session = NucleusStandIns.IdleCoreManager();
			Client.Client.NetworkManager = session;

			settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(ProjectFiles.Path(PanelSettingsPath)));
			VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ProjectFiles.Path(UxmlPath));
			LogAssert.IsNotNull(uxml, $"the build window must exist at {UxmlPath}");
			host = new GameObject(UITKHousingBuild.ControlName);
			document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;
			document.visualTreeAsset = uxml;
			document.enabled = false;
			window = host.AddComponent<UITKHousingBuild>();
			window.Document = document;
			window.StartOpen = false;
			window.IsAlwaysOpen = false;
			window.CloseOnQuitToMenu = true;
			window.ReleasesCursor = false;
			window.CloseOnEscape = true;
			typeof(UITKControl).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
		}

		[TearDown]
		public void TearDown()
		{
			typeof(UITKHousingBuild).GetMethod("LetGo", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
			Object.DestroyImmediate(host);
			Object.DestroyImmediate(settings);
			Client.Client.NetworkManager = sessionBefore;
			session.Deinitialize();
			world.Dispose();
		}

		private void Open(PlotPermission permissions = PlotPermission.All) => window.Open(plot, permissions, 0);

		private void Answer(HousingRequest request, HousingResult result, long plotID = 17)
		{
			typeof(UITKHousingBuild).GetMethod("OnHousingResult", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[]
			{
				default(MessageContext),
				new HousingResultBroadcast { PlotID = plotID, Request = request, Result = result },
			});
		}

		private void Pick(PlotStructureTemplate template)
		{
			typeof(UITKHousingBuild).GetMethod("Select", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { template });
		}

		private T Find<T>(string name) where T : VisualElement
		{
			T element = document.rootVisualElement.Q<T>(name);
			LogAssert.IsNotNull(element, $"the window has a '{name}'");
			return element;
		}

		private bool Shown(string name) => !Find<VisualElement>(name).ClassListContains("build-hidden");

		[Test]
		public void EveryBuilding_IsListedWithItsPriceAndItsSize()
		{
			Open();
			string[] words = Find<ScrollView>("build-list").Query<Label>().ToList().Select(label => label.text).ToArray();
			CollectionAssert.Contains(words, HouseName, "by its name, without the asset's ending");
			LogAssert.IsTrue(words.Any(text => text.Contains(1500.ToString("N0")) && text.Contains("gold")), "with its price");
			CollectionAssert.Contains(words, HousingWords.Size(house));
		}

		[Test]
		public void NothingCanBeBuilt_BeforeTheServerOpensTheSession()
		{
			Open();
			Pick(house);
			LogAssert.IsFalse(window.SessionOpen);
			LogAssert.IsFalse(Find<Button>("build-place").enabledSelf);
			Answer(HousingRequest.BeginBuilding, HousingResult.Success, plotID: 18);
			LogAssert.IsFalse(window.SessionOpen, "an answer about another plot");
			Answer(HousingRequest.BeginBuilding, HousingResult.Success);
			LogAssert.IsTrue(window.SessionOpen);
			LogAssert.AreSame(house, window.Selected);
			LogAssert.IsFalse(Find<Button>("build-place").enabledSelf, "and not before it has been put somewhere");
		}

		[Test]
		public void ARefusal_IsSaidInWords()
		{
			Open();
			Answer(HousingRequest.BeginBuilding, HousingResult.SomeoneBuilding);
			LogAssert.IsFalse(window.SessionOpen);
			LogAssert.AreEqual(HousingWords.Describe(HousingResult.SomeoneBuilding), Find<Label>("build-message").text);
			Answer(HousingRequest.BeginBuilding, HousingResult.Success);
			Answer(HousingRequest.PlaceStructure, HousingResult.CannotAfford);
			LogAssert.AreEqual(HousingWords.Describe(HousingResult.CannotAfford), Find<Label>("build-message").text);
			LogAssert.IsTrue(window.SessionOpen, "the session outlives a refused building");
			Answer(HousingRequest.PlaceStructure, HousingResult.NotBuilding);
			LogAssert.IsFalse(window.SessionOpen, "unless that is what was refused");
		}

		[Test]
		public void ABuildingThatStands_IsLetGoOfAtThePointer()
		{
			Open();
			Answer(HousingRequest.BeginBuilding, HousingResult.Success);
			Pick(house);
			Answer(HousingRequest.PlaceStructure, HousingResult.Success);
			LogAssert.IsNull(window.Selected, "one press builds one house");
		}

		[Test]
		public void WhatStands_IsListed_AndCanBeRemovedByThoseWhoMay()
		{
			plot.ApplyStructures(new[] { HousingTestPlot.Placed(1, house, Vector3.zero) });
			Open(PlotPermission.Enter | PlotPermission.RemoveItems);
			LogAssert.IsTrue(Shown("build-standing") && !Shown("build-placing"), "a guest who may only remove sees nothing to build");
			LogAssert.AreEqual(1, Find<ScrollView>("build-standing").Query<Button>().ToList().Count);

			Open(PlotPermission.Enter | PlotPermission.PlaceItems);
			LogAssert.IsTrue(Shown("build-placing"));
			LogAssert.AreEqual(0, Find<ScrollView>("build-standing").Query<Button>().ToList().Count, "and one who may only build, no Remove button");

			plot.ApplyStructures(null);
			LogAssert.IsFalse(Shown("build-standing"), "the list follows the plot");
		}

		/// <summary>Every answer the server can give has words of its own, in letters the web client's font has.</summary>
		[Test]
		public void EveryAnswerHasWords_InPlainLetters()
		{
			string unknown = HousingWords.Describe((HousingResult)255);
			foreach (HousingResult result in System.Enum.GetValues(typeof(HousingResult)))
			{
				string words = HousingWords.Describe(result);
				LogAssert.IsTrue(words.All(letter => letter >= ' ' && letter <= '~'), $"{result}: {words}");
				LogAssert.IsTrue(words != unknown || result == HousingResult.Failed, $"{result} has no words of its own");
			}
		}
	}
}
