#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The small pieces every part of the Dungeons page is put together from.</summary>
	internal static class DungeonUi
	{
		public static VisualElement Box(VisualElement parent, string look)
		{
			var box = new VisualElement();
			if (look != null)
			{
				box.AddToClassList(look);
			}
			parent.Add(box);
			return box;
		}

		public static Label Text(VisualElement parent, string words, string look)
		{
			var label = new Label(words);
			if (look != null)
			{
				label.AddToClassList(look);
			}
			parent.Add(label);
			return label;
		}

		public static Button Press(VisualElement parent, string words, string tip, Action pressed)
		{
			var button = new Button(pressed) { text = words, tooltip = tip };
			parent.Add(button);
			return button;
		}

		public static void Hide(VisualElement element) => element.style.display = DisplayStyle.None;

		public static void Show(VisualElement element, bool on) => element.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

		public static VisualElement Section(VisualElement parent, string words)
		{
			VisualElement section = Box(parent, "dungeons-section");
			Text(section, words, "dungeons-section__title");
			return section;
		}

		public static ScrollView Scroll(VisualElement parent, string look)
		{
			var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
			scroll.AddToClassList(look);
			parent.Add(scroll);
			return scroll;
		}

		/// <summary>A list that only makes the rows in sight, however long it is.</summary>
		public static ListView Rows(VisualElement parent, float height, Func<VisualElement> make, Action<VisualElement, int> bind, SelectionType selection = SelectionType.Single)
		{
			var list = new ListView
			{
				fixedItemHeight = height,
				virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
				selectionType = selection,
				makeItem = make,
				bindItem = bind,
				itemsSource = Array.Empty<object>(),
				// What an empty list means is said beside it.
				makeNoneElement = () => new VisualElement(),
			};
			list.AddToClassList("dungeons-list");
			parent.Add(list);
			return list;
		}

		/// <summary>Gives a list its rows and marks one of them, telling nobody.</summary>
		public static void Fill(ListView list, IList rows, int selected)
		{
			list.itemsSource = rows;
			list.RefreshItems();
			list.SetSelectionWithoutNotify(selected >= 0 ? new[] { selected } : Array.Empty<int>());
		}

		public static VisualElement Chip(VisualElement parent, Color colour, string tip = null)
		{
			VisualElement chip = Box(parent, "dungeons-chip");
			chip.style.backgroundColor = colour;
			chip.tooltip = tip;
			return chip;
		}

		/// <summary>A bar of coloured parts, each as long as its number.</summary>
		public static VisualElement Bar(VisualElement parent, IReadOnlyList<Color> colours, IReadOnlyList<int> parts)
		{
			VisualElement bar = Box(parent, "dungeons-share");
			for (int i = 0; i < parts.Count; i++)
			{
				if (parts[i] > 0)
				{
					VisualElement part = Box(bar, null);
					part.style.flexGrow = parts[i];
					part.style.flexBasis = 0f;
					part.style.backgroundColor = colours[i];
				}
			}
			return bar;
		}

		/// <summary>
		/// Takes whatever of a kind is dropped on an element, from the project or from a folder outside it; anything else is turned away.
		/// </summary>
		public static void Takes(VisualElement element, Predicate<UnityEngine.Object> wanted, Predicate<string> wantedFile, Action<List<UnityEngine.Object>> drop)
		{
			List<UnityEngine.Object> Dragged()
			{
				var found = new List<UnityEngine.Object>();
				foreach (UnityEngine.Object dragged in UnityEditor.DragAndDrop.objectReferences)
				{
					if (dragged != null && wanted(dragged))
					{
						found.Add(dragged);
					}
				}
				return found;
			}
			List<string> Files()
			{
				var found = new List<string>();
				// The project's own come as paths too.
				foreach (string path in UnityEditor.DragAndDrop.objectReferences.Length == 0 ? UnityEditor.DragAndDrop.paths : Array.Empty<string>())
				{
					if (wantedFile(path))
					{
						found.Add(path);
					}
				}
				return found;
			}
			void Mark(bool on) => element.EnableInClassList("dungeons-drop--over", on);
			element.RegisterCallback<DragUpdatedEvent>(evt =>
			{
				bool takes = Dragged().Count > 0 || Files().Count > 0;
				UnityEditor.DragAndDrop.visualMode = takes ? UnityEditor.DragAndDropVisualMode.Copy : UnityEditor.DragAndDropVisualMode.Rejected;
				Mark(takes);
				evt.StopPropagation();
			});
			element.RegisterCallback<DragLeaveEvent>(_ => Mark(false));
			element.RegisterCallback<DragPerformEvent>(evt =>
			{
				Mark(false);
				List<UnityEngine.Object> dropped = Dragged();
				List<string> files = Files();
				if (dropped.Count > 0 || files.Count > 0)
				{
					UnityEditor.DragAndDrop.AcceptDrag();
					var all = new List<string>(UnityEditor.DragAndDrop.paths);
					// Importing asks for the editor's whole attention: not in the middle of a drag.
					element.schedule.Execute(() => drop(dropped.Count > 0 ? dropped : DungeonSwapDesk.Bring(all).FindAll(wanted)));
				}
				evt.StopPropagation();
			});
		}

		/// <summary>Takes a prefab dropped on an element; anything else is turned away.</summary>
		public static void TakesPrefabs(VisualElement element, Action<GameObject> drop)
		{
			GameObject Dragged()
			{
				foreach (UnityEngine.Object dragged in UnityEditor.DragAndDrop.objectReferences)
				{
					if (dragged is GameObject prefab && UnityEditor.EditorUtility.IsPersistent(prefab))
					{
						return prefab;
					}
				}
				return null;
			}
			void Mark(bool on) => element.EnableInClassList("dungeons-drop--over", on);
			element.RegisterCallback<DragUpdatedEvent>(evt =>
			{
				bool takes = Dragged() != null;
				UnityEditor.DragAndDrop.visualMode = takes ? UnityEditor.DragAndDropVisualMode.Copy : UnityEditor.DragAndDropVisualMode.Rejected;
				Mark(takes);
				evt.StopPropagation();
			});
			element.RegisterCallback<DragLeaveEvent>(_ => Mark(false));
			element.RegisterCallback<DragPerformEvent>(evt =>
			{
				Mark(false);
				GameObject prefab = Dragged();
				if (prefab != null)
				{
					UnityEditor.DragAndDrop.AcceptDrag();
					drop(prefab);
				}
				evt.StopPropagation();
			});
		}
	}
}
#endif
