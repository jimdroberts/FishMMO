using System.Collections.Generic;
using System.Reflection;
using FishMMO.Client;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The character select screen's stage: every character has a place the camera sees, a click finds the one it is on,
	/// and the shipped markup keeps all six buttons in a bar with nothing in front of the characters.
	/// </summary>
	[TestFixture]
	public class CharacterSelectStageTests
	{
		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const string UxmlPath = "Assets/FishMMO/Client/GUI/Login/CharacterSelect/UICharacterSelect.uxml";

		private static readonly string[] Buttons =
		{
			"character-quit-btn", "character-quit-login-btn", "character-refresh-btn",
			"character-delete-btn", "character-create-btn", "character-connect-btn",
		};

		private GameObject host;
		private PanelSettings settings;
		private UIDocument document;
		private UITKCharacterSelect panel;
		private CharacterDetails selected;
		private int shown;

		[TearDown]
		public void TearDown()
		{
			UITKCharacterSelect.OnSelectedCharacterChanged -= NoteSelected;
			UITKCharacterSelect.OnCharactersChanged -= NoteCharacters;
			if (panel != null)
			{
				typeof(UITKControl).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel, null);
				panel = null;
			}
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			if (settings != null)
			{
				Object.DestroyImmediate(settings);
			}
		}

		private void NoteSelected(CharacterDetails details) => selected = details;

		private void NoteCharacters(IReadOnlyList<CharacterDetails> characters) => shown = characters.Count;

		[Test]
		public void Row_IsCentred_FirstOnTheLeft_AndSpaced([NUnit.Framework.Range(1, 8)] int count)
		{
			float sum = 0f;
			for (int i = 0; i < count; i++)
			{
				Vector2 slot = CharacterSelectLayout.Slot(i, count);
				sum += slot.x;
				LogAssert.IsTrue(slot.y >= 0f, "nobody stands behind the stand");
				if (i > 0)
				{
					Vector2 before = CharacterSelectLayout.Slot(i - 1, count);
					LogAssert.IsTrue(slot.x > before.x, "in order from the left");
					LogAssert.IsTrue((slot - before).magnitude >= CharacterSelectLayout.Spacing - 1e-4f, "not in each other");
				}
			}
			LogAssert.IsTrue(Mathf.Abs(sum) < 1e-3f, "the row is centred on the stand");
		}

		[Test]
		public void Camera_SeesEveryCharacter([Values(1, 2, 5, 8)] int count, [Values(0.6f, 1.33f, 1.78f, 2.4f)] float aspect)
		{
			const float FieldOfView = 60f;
			float distance = CharacterSelectLayout.CameraDistance(count, FieldOfView, aspect);
			LogAssert.IsTrue(distance >= CharacterSelectLayout.ClosestDistance, "never nearer than one character's view");
			float half = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) * aspect;
			for (int i = 0; i < count; i++)
			{
				Vector2 slot = CharacterSelectLayout.Slot(i, count);
				float edge = (Mathf.Abs(slot.x) + CharacterSelectLayout.HalfWidth) / (distance - slot.y);
				LogAssert.IsTrue(edge <= half, $"character {i} of {count} is inside the picture at {aspect}");
			}
		}

		[Test]
		public void Pick_FindsTheCharacterUnderThePointer()
		{
			var rects = new List<Rect>
			{
				CharacterSelectLayout.ScreenRect(new Vector2(100f, 400f), new Vector2(100f, 200f)),
				CharacterSelectLayout.ScreenRect(new Vector2(200f, 400f), new Vector2(200f, 200f)),
				Rect.zero,
			};
			LogAssert.AreEqual(0, CharacterSelectLayout.Pick(rects, new Vector2(95f, 300f)));
			LogAssert.AreEqual(1, CharacterSelectLayout.Pick(rects, new Vector2(230f, 390f)));
			LogAssert.AreEqual(0, CharacterSelectLayout.Pick(rects, new Vector2(149f, 300f)), "overlapping: the nearer middle");
			LogAssert.AreEqual(1, CharacterSelectLayout.Pick(rects, new Vector2(151f, 300f)));
			LogAssert.AreEqual(-1, CharacterSelectLayout.Pick(rects, new Vector2(150f, 150f)), "over their heads");
			LogAssert.AreEqual(-1, CharacterSelectLayout.Pick(rects, Vector2.zero), "one not in view is not at the corner");
		}

		[Test]
		public void PanelPoint_TurnsTheViewportUpsideDown()
		{
			var size = new Vector2(1600f, 900f);
			LogAssert.AreEqual(new Vector2(0f, 900f), CharacterSelectLayout.PanelPoint(Vector2.zero, size), "bottom left");
			LogAssert.AreEqual(new Vector2(1600f, 0f), CharacterSelectLayout.PanelPoint(Vector2.one, size), "top right");
			LogAssert.AreEqual(new Vector2(400f, 225f), CharacterSelectLayout.PanelPoint(new Vector2(0.25f, 0.75f), size));
		}

		private void Mount()
		{
			settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(ProjectFiles.Path(PanelSettingsPath)));
			host = new GameObject("UICharacterSelect");
			document = host.AddComponent<UIDocument>();
			document.panelSettings = settings;
			document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ProjectFiles.Path(UxmlPath));
			document.enabled = false;
			panel = host.AddComponent<UITKCharacterSelect>();
			panel.Document = document;
			panel.StartOpen = false;
			typeof(UITKControl).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel, null);
			panel.Show();
		}

		private void Send(string handler, object message)
		{
			MethodInfo info = typeof(UITKCharacterSelect).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(info, $"{handler} must exist");
			info.Invoke(panel, new object[] { null, message });
		}

		private static string Class(int index) => index switch { 0 => "Asha", 1 => "Bren", _ => "Cole" };

		private void Create(int index) => Send("OnClientCharacterCreateBroadcastReceived", new CharacterCreateBroadcast { CharacterName = Class(index), SceneName = "Somewhere" });

		[Test]
		public void Markup_KeepsEveryButton_InOneBar_UnderTheOpenStage()
		{
			Mount();
			VisualElement bar = document.rootVisualElement.Q("character-buttons");
			LogAssert.IsNotNull(bar, "the bar");
			for (int i = 0; i < Buttons.Length; i++)
			{
				string name = Buttons[i];
				Button button = document.rootVisualElement.Q<Button>(name);
				LogAssert.IsNotNull(button, name);
				LogAssert.IsTrue(ReferenceEquals(button.parent, bar), $"{name} is in the bar");
				LogAssert.AreEqual(i, bar.IndexOf(button), $"{name}'s place: the way out on the left, Play on the right");
			}
			VisualElement stage = document.rootVisualElement.Q("character-stage");
			LogAssert.IsNotNull(stage, "the stage");
			LogAssert.AreEqual(PickingMode.Position, stage.pickingMode, "the stage takes the clicks");
			LogAssert.AreEqual(PickingMode.Ignore, document.rootVisualElement.Q("character-list").pickingMode, "the names' layer lets them through");
		}

		[Test]
		public void Characters_AreAllShown_AndOneIsAlwaysSelected()
		{
			UITKCharacterSelect.OnSelectedCharacterChanged += NoteSelected;
			UITKCharacterSelect.OnCharactersChanged += NoteCharacters;
			Mount();
			Create(0);
			Create(1);
			Create(2);
			LogAssert.AreEqual(3, shown, "all of them stand");
			LogAssert.AreEqual(3, document.rootVisualElement.Q("character-list").childCount, "a name each");
			LogAssert.AreEqual("Cole", selected?.CharacterName, "the one just made");

			MethodInfo step = typeof(UITKCharacterSelect).GetMethod("SelectNeighbour", BindingFlags.Instance | BindingFlags.NonPublic);
			step.Invoke(panel, new object[] { 1 });
			LogAssert.AreEqual("Asha", selected?.CharacterName, "round the end");
			step.Invoke(panel, new object[] { 1 });
			LogAssert.AreEqual("Bren", selected?.CharacterName);

			Send("OnClientCharacterDeleteBroadcastReceived", new CharacterDeleteBroadcast { CharacterName = "Bren" });
			LogAssert.AreEqual(2, shown);
			LogAssert.AreEqual("Asha", selected?.CharacterName, "deleting the selected one selects the first");

			Send("OnClientCharacterDeleteBroadcastReceived", new CharacterDeleteBroadcast { CharacterName = "Asha" });
			Send("OnClientCharacterDeleteBroadcastReceived", new CharacterDeleteBroadcast { CharacterName = "Cole" });
			LogAssert.AreEqual(0, shown);
			LogAssert.IsNull(selected, "nobody left to select");
			LogAssert.AreEqual(DisplayStyle.Flex, document.rootVisualElement.Q("character-status").style.display.value, "and the screen says what to do");
		}
	}
}
