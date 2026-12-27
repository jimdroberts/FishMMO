using System.Collections;
using System.Collections.Generic;
using FishMMO.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What the character creation screen shows a player: starting places by their own names, torches that stand clear of
	/// the characters, and an open list and label colours that come from the game's theme.
	/// </summary>
	[TestFixture]
	public class CharacterCreationScreenTests
	{
		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const string UxmlPath = "Assets/FishMMO/Client/GUI/Login/CharacterCreate/UICharacterCreate.uxml";

		private GameObject host;
		private PanelSettings settings;

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			if (settings != null)
			{
				Object.DestroyImmediate(settings);
			}
		}

		private VisualElement Mount()
		{
			settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(ProjectFiles.Path(PanelSettingsPath)));
			host = new GameObject("UICharacterCreate");
			UIDocument document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;
			document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ProjectFiles.Path(UxmlPath));
			return document.rootVisualElement;
		}

		[Test]
		public void PlaceNames_DropTheCutsOwnMarks_AndStayInOrder()
		{
			List<string> names = UITKCharacterCreate.PlaceNames(new[]
			{
				"Ungate Respawn [7c14b111]", "Hollow Camp", "Ungate Respawn [00ff]", "North Respawn", "[7c14b111]",
			});
			CollectionAssert.AreEqual(new[] { "Ungate", "Hollow Camp", "Ungate (2)", "North", "[7c14b111]" }, names);
		}

		[Test]
		public void Torches_StandOutsideTheRow_AndInFrontOfIt([Values(0, 1, 2, 6, 8)] int count)
		{
			Vector2 left = CharacterSelectLayout.Torch(-1, count), right = CharacterSelectLayout.Torch(1, count);
			LogAssert.IsTrue(Mathf.Abs(left.x + right.x) < 1e-3f && Mathf.Abs(left.y - right.y) < 1e-3f, "one each side, alike");
			for (int i = 0; i < count; i++)
			{
				Vector2 slot = CharacterSelectLayout.Slot(i, count);
				LogAssert.IsTrue(right.x - slot.x >= CharacterSelectLayout.HalfWidth, $"clear of character {i}'s right");
				LogAssert.IsTrue(slot.x - left.x >= CharacterSelectLayout.HalfWidth, $"clear of character {i}'s left");
				LogAssert.IsTrue(right.y > slot.y, $"in front of character {i}");
			}
		}

		[UnityTest]
		public IEnumerator AnOpenList_WearsTheGamesColours()
		{
			VisualElement root = Mount();
			DropdownField field = root.Q<DropdownField>("create-race");
			LogAssert.IsNotNull(field, "the race list");
			field.choices = new List<string> { "Human", "Elf", "Orc" };
			field.index = 0;
			yield return null;
			yield return null;

			using (NavigationSubmitEvent open = NavigationSubmitEvent.GetPooled())
			{
				open.target = field;
				field.SendEvent(open);
			}
			// The list is added, then styled, some frames later: how many depends on what else the editor is doing.
			VisualElement list = null;
			for (int frame = 0; frame < 120 && (list == null || list.resolvedStyle.backgroundColor.a <= 0f); frame++)
			{
				yield return null;
				list = root.panel.visualTree.Q(className: "unity-base-dropdown__container-outer");
			}
			LogAssert.IsNotNull(list, "the list opened");
			LogAssert.AreEqual(new Color32(0, 14, 20, 255), (Color32)list.resolvedStyle.backgroundColor, "--abyss-850 behind it");
			Label row = list.Q<Label>(className: "unity-base-dropdown__label");
			LogAssert.IsNotNull(row, "a row");
			LogAssert.AreEqual(new Color32(199, 220, 234, 255), (Color32)row.resolvedStyle.color, "--abyss-100 text on it");
		}

		[UnityTest]
		public IEnumerator ALabelsVariant_IsWhatIsDrawn()
		{
			VisualElement root = Mount();
			VisualElement themed = root.Q("create-panel") ?? root[0];
			var plain = new Label("plain");
			plain.AddToClassList("fish-label");
			themed.Add(plain);
			var variants = new Dictionary<string, Label>();
			foreach (string variant in new[] { "danger", "good", "accent", "muted", "title" })
			{
				var label = new Label(variant);
				label.AddToClassList("fish-label");
				label.AddToClassList($"fish-label--{variant}");
				themed.Add(label);
				variants.Add(variant, label);
			}
			yield return null;
			yield return null;

			foreach (string variant in new[] { "danger", "good", "accent", "muted" })
			{
				LogAssert.IsTrue(variants[variant].resolvedStyle.color != plain.resolvedStyle.color, $"{variant} has a colour of its own");
			}
			LogAssert.IsTrue(variants["title"].resolvedStyle.fontSize > plain.resolvedStyle.fontSize, "a title is larger");
		}
	}
}
