#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A drop-down list with a search box, its entries in groups.</summary>
	public sealed class DungeonPicker : AdvancedDropdown
	{
		/// <summary>One entry; with no action it is shown but cannot be chosen.</summary>
		public readonly struct Entry
		{
			public readonly string Group, Name;
			public readonly Action Pick;

			public Entry(string group, string name, Action pick)
			{
				Group = group;
				Name = name;
				Pick = pick;
			}
		}

		private sealed class Item : AdvancedDropdownItem
		{
			public readonly Action Pick;

			public Item(string name, Action pick) : base(name)
			{
				Pick = pick;
				enabled = pick != null;
			}
		}

		private readonly string title;
		private readonly IReadOnlyList<Entry> entries;

		private DungeonPicker(string title, IReadOnlyList<Entry> entries, float width) : base(new AdvancedDropdownState())
		{
			this.title = title;
			this.entries = entries;
			minimumSize = new Vector2(Mathf.Max(width, 280f), 340f);
		}

		/// <summary>Opens the list under a control.</summary>
		public static void Show(Rect under, string title, IReadOnlyList<Entry> entries) => new DungeonPicker(title, entries, under.width).Show(under);

		protected override AdvancedDropdownItem BuildRoot()
		{
			var root = new AdvancedDropdownItem(title);
			var groups = new Dictionary<string, AdvancedDropdownItem>(StringComparer.Ordinal);
			foreach (Entry entry in entries)
			{
				var item = new Item(entry.Name, entry.Pick);
				if (string.IsNullOrEmpty(entry.Group))
				{
					root.AddChild(item);
					continue;
				}
				if (!groups.TryGetValue(entry.Group, out AdvancedDropdownItem group))
				{
					groups[entry.Group] = group = new AdvancedDropdownItem(entry.Group);
					root.AddChild(group);
				}
				group.AddChild(item);
			}
			return root;
		}

		protected override void ItemSelected(AdvancedDropdownItem item) => (item as Item)?.Pick?.Invoke();
	}
}
#endif
