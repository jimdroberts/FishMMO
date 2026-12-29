using System.Reflection;
using Nucleus.Managers.Messages;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Client;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The plot window's buttons, against the real UXML: what each visitor may press in each state, and that an owner is
	/// never left in a state with no way on.
	/// </summary>
	[TestFixture]
	public class PlotPanelTests
	{
		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const string UxmlPath = "Assets/FishMMO/Modules/Housing/Client/UIHousingPlot.uxml";
		private const string Finish = "plot-finish";
		private const string Build = "plot-build";
		private const string Reopen = "plot-reopen";
		private const string Buy = "plot-buy";
		private const string Release = "plot-release";
		private const string GateReturn = "plot-gate-return";

		private GameObject host;
		private UITKHousingPlot panel;
		private UIDocument document;
		private PanelSettings settings;

		[SetUp]
		public void SetUp()
		{
			settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(ProjectFiles.Path(PanelSettingsPath)));
			VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ProjectFiles.Path(UxmlPath));
			LogAssert.IsNotNull(uxml, $"the plot window must exist at {UxmlPath}");

			host = new GameObject("UIHousingPlot");
			document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;
			document.visualTreeAsset = uxml;
			document.enabled = false;

			panel = host.AddComponent<UITKHousingPlot>();
			panel.Document = document;
			panel.StartOpen = false;
			panel.IsAlwaysOpen = false;
			panel.CloseOnQuitToMenu = true;
			panel.ReleasesCursor = false;
			panel.CloseOnEscape = true;

			typeof(UITKControl).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel, null);
			panel.Show();
		}

		[TearDown]
		public void TearDown()
		{
			Object.DestroyImmediate(host);
			Object.DestroyImmediate(settings);
		}

		private void Describe(PlotState state, PlotRelation relation, float gateReturnSeconds = 0f, PlotPermission permissions = PlotPermission.None)
		{
			MethodInfo onPlotInfo = typeof(UITKHousingPlot).GetMethod("OnPlotInfo", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(onPlotInfo, "the window must still take the server's description");
			onPlotInfo.Invoke(panel, new object[]
			{
				default(MessageContext),
				new HousingPlotInfoBroadcast { PlotID = 7, State = (byte)state, Relation = relation, OwnerName = "Somebody", Width = 16f, Depth = 16f, GateReturnSeconds = gateReturnSeconds, Permissions = (int)permissions },
			});
		}

		private bool Shown(string button)
		{
			VisualElement element = document.rootVisualElement.Q(button);
			LogAssert.IsNotNull(element, $"the window has a '{button}' button");
			return !element.ClassListContains("plot-hidden");
		}

		[Test]
		public void AnOwnerMayFinishAndBuildAgain_AsOftenAsTheyLike()
		{
			for (int round = 0; round < 2; round++)
			{
				Describe(PlotState.Building, PlotRelation.Owner);
				LogAssert.IsTrue(Shown(Finish) && Shown(Build) && !Shown(Reopen), "a building site offers Build and Finish building");
				Describe(PlotState.Occupied, PlotRelation.Owner);
				LogAssert.IsTrue(Shown(Build) && Shown(Reopen) && !Shown(Finish), "a finished house offers Build and the way back to a building site");
				LogAssert.IsTrue(Shown(Release), "and may be given up either way");
			}
		}

		/// <summary>As the server has it: a guest builds in a finished house, with a permission to place or remove, and nowhere else.</summary>
		[Test]
		public void AGuestWhoMayBuild_IsOfferedBuild_InAFinishedHouse()
		{
			foreach (PlotPermission permission in new[] { PlotPermission.PlaceItems, PlotPermission.RemoveItems })
			{
				Describe(PlotState.Occupied, PlotRelation.Guest, permissions: PlotPermission.Enter | permission);
				LogAssert.IsTrue(Shown(Build) && !Shown(Reopen) && !Shown(Finish) && !Shown(Release), $"a guest with {permission}");
			}
			Describe(PlotState.Occupied, PlotRelation.Guest, permissions: PlotPermission.Enter);
			LogAssert.IsFalse(Shown(Build), "a key to the door is not enough");
			Describe(PlotState.Building, PlotRelation.Guest, permissions: PlotPermission.Enter | PlotPermission.PlaceItems);
			LogAssert.IsFalse(Shown(Build), "a building site is its owner's alone");
		}

		[Test]
		public void NobodyElseIsOfferedTheOwnersButtons()
		{
			foreach (PlotRelation relation in new[] { PlotRelation.None, PlotRelation.Guest })
			{
				foreach (PlotState state in new[] { PlotState.Building, PlotState.Occupied })
				{
					Describe(state, relation);
					LogAssert.IsTrue(!Shown(Build) && !Shown(Reopen) && !Shown(Finish) && !Shown(Release) && !Shown(Buy), $"{relation} at a plot that is {state}");
				}
			}
		}

		[Test]
		public void OnlyATravellerAGateBroughtHere_IsOfferedTheWayBack()
		{
			Describe(PlotState.Occupied, PlotRelation.None, 20f);
			LogAssert.IsTrue(Shown(GateReturn), "a stranger who came through the owner's gate");
			Describe(PlotState.Occupied, PlotRelation.Owner, 20f);
			LogAssert.IsTrue(Shown(GateReturn) && Shown(Build), "and the owner, beside their own buttons");
			Describe(PlotState.Occupied, PlotRelation.Owner);
			LogAssert.IsFalse(Shown(GateReturn), "nobody once the gate is gone");
		}

		[Test]
		public void UnownedLandIsForSale()
		{
			foreach (PlotState state in new[] { PlotState.Empty, PlotState.Abandoned })
			{
				Describe(state, PlotRelation.None);
				LogAssert.IsTrue(Shown(Buy) && !Shown(Build) && !Shown(Finish), $"a plot that is {state} can be bought, and nothing else");
			}
		}
	}
}
