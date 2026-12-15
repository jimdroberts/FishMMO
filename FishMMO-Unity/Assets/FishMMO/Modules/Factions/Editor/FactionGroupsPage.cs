#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared
{
	/// <summary>
	/// Every group of factions against every other: how they stand, and so what a kill of one does to the killer's name with
	/// the rest. Pick a cell to change the two groups' bond, their temperament, or which factions are in them.
	/// </summary>
	/// <remarks>
	/// Edits go straight to the group and faction assets (with undo); Save writes them to disk. The numbers come from
	/// <see cref="FactionGroupMatrix"/>, which works them out as the game does.
	/// </remarks>
	public sealed class FactionGroupsPage : VisualElement
	{
		/// <summary>The page's name in the Dashboard's sidebar, in the Character group.</summary>
		public const string PageName = "Faction Groups";

		private const float RowHeaderWidth = 150f;
		private const float ColumnHeaderHeight = 130f;
		private const float CellWidth = 30f;
		private const float CellHeight = 20f;
		private const float DetailHeight = 260f;

		private static readonly Color Allied = new Color(0.25f, 0.55f, 0.30f);
		private static readonly Color Neutral = new Color(0.32f, 0.34f, 0.37f);
		private static readonly Color Hostile = new Color(0.62f, 0.24f, 0.22f);

		private readonly IMGUIContainer view;
		private FactionGroupMatrix matrix;
		private int row = -1;
		private int column = -1;
		private Vector2 gridScroll;
		private Vector2 detailScroll;
		private string newGroupName = string.Empty;
		private GUIStyle cellStyle;

		public FactionGroupsPage()
		{
			style.flexGrow = 1f;
			view = new IMGUIContainer(Draw);
			view.style.flexGrow = 1f;
			Add(view);
			Reload();
			RegisterCallback<AttachToPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed += Reload;
				EditorApplication.projectChanged += Reload;
			});
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed -= Reload;
				EditorApplication.projectChanged -= Reload;
			});
		}

		/// <summary>Selects a cell, as a click on it does.</summary>
		public void Select(int a, int b)
		{
			row = a;
			column = b;
			view.MarkDirtyRepaint();
		}

		private void Reload()
		{
			matrix = new FactionGroupMatrix(FactionRosterValidation.LoadAll<FactionKinTemplate>(), FactionRosterValidation.LoadAll<FactionTemplate>());
			if (row >= matrix.Groups.Count || column >= matrix.Groups.Count)
			{
				row = column = -1;
			}
			view.MarkDirtyRepaint();
		}

		/// <summary>After an edit: the cells, and the game's own table if it is running.</summary>
		private void Changed()
		{
			FactionRelations.Invalidate();
			Reload();
		}

		private void Draw()
		{
			cellStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };

			using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
			{
				newGroupName = GUILayout.TextField(newGroupName, EditorStyles.toolbarTextField, GUILayout.Width(140f));
				using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newGroupName)))
				{
					if (GUILayout.Button("New group", EditorStyles.toolbarButton))
					{
						CreateGroup(newGroupName.Trim());
					}
				}
				GUILayout.FlexibleSpace();
				if (GUILayout.Button(new GUIContent("Build roster", "Makes the group and faction assets the roster tables name and the project lacks, one faction per race. Existing ones keep their settings."), EditorStyles.toolbarButton))
				{
					FactionRosterBuilder.BuildWithDialog();
					Changed();
					GUIUtility.ExitGUI();
				}
				if (GUILayout.Button(new GUIContent("Check", "Validates every faction and group asset."), EditorStyles.toolbarButton))
				{
					FactionRosterValidation.ValidateWithDialog();
					GUIUtility.ExitGUI();
				}
				if (GUILayout.Button("Save", EditorStyles.toolbarButton))
				{
					AssetDatabase.SaveAssets();
				}
			}
			EditorGUILayout.LabelField("Hundreds of standing. A kill moves the killer by the victim's row: green falls, red rises, grey stays.", EditorStyles.wordWrappedMiniLabel);
			if (matrix.Ungrouped.Count > 0)
			{
				EditorGUILayout.HelpBox($"{matrix.Ungrouped.Count} faction(s) in no group, '{matrix.Ungrouped[0].name}' first.", MessageType.Warning);
			}

			gridScroll = EditorGUILayout.BeginScrollView(gridScroll, GUILayout.ExpandHeight(true));
			DrawGrid();
			EditorGUILayout.EndScrollView();

			detailScroll = EditorGUILayout.BeginScrollView(detailScroll, GUILayout.Height(DetailHeight));
			if (row >= 0 && column >= 0)
			{
				DrawPair(row, column);
			}
			else
			{
				EditorGUILayout.HelpBox("Select a cell to see and change how its two groups stand.", MessageType.Info);
			}
			EditorGUILayout.EndScrollView();
		}

		private void DrawGrid()
		{
			int count = matrix.Groups.Count;
			Rect area = GUILayoutUtility.GetRect(RowHeaderWidth + count * CellWidth + 20f, ColumnHeaderHeight + count * CellHeight);

			for (int i = 0; i < count; ++i)
			{
				var pivot = new Vector2(area.x + RowHeaderWidth + i * CellWidth + CellWidth * 0.5f, area.y + ColumnHeaderHeight - 4f);
				Matrix4x4 before = GUI.matrix;
				GUIUtility.RotateAroundPivot(-60f, pivot);
				GUI.Label(new Rect(pivot.x, pivot.y - 8f, ColumnHeaderHeight + 20f, 16f), matrix.Groups[i].Name, i == column ? EditorStyles.boldLabel : EditorStyles.miniLabel);
				GUI.matrix = before;
			}

			for (int a = 0; a < count; ++a)
			{
				float y = area.y + ColumnHeaderHeight + a * CellHeight;
				Color tint = matrix.Groups[a].Color;
				tint.a = 1f;
				EditorGUI.DrawRect(new Rect(area.x, y + 3f, 4f, CellHeight - 6f), tint);
				GUI.Label(new Rect(area.x + 8f, y, RowHeaderWidth - 8f, CellHeight), $"{matrix.Groups[a].Name} ({matrix.Members[a].Count})",
					a == row ? EditorStyles.boldLabel : EditorStyles.label);

				for (int b = 0; b < count; ++b)
				{
					var rect = new Rect(area.x + RowHeaderWidth + b * CellWidth, y, CellWidth - 1f, CellHeight - 1f);
					int score = matrix[a, b].Score;
					if (a == row && b == column)
					{
						EditorGUI.DrawRect(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Color.white);
					}
					EditorGUI.DrawRect(rect, ColorOf(score));
					GUI.Label(rect, new GUIContent((score / 100).ToString(), $"{matrix.Groups[a].Name} and {matrix.Groups[b].Name}: {score}"), cellStyle);
					if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
					{
						GUI.FocusControl(null);
						Event.current.Use();
						Select(a, b);
					}
				}
			}
		}

		/// <summary>Grey through the neutral band; green or red beyond it, stronger with the relation.</summary>
		private static Color ColorOf(int score)
		{
			int beyond = Mathf.Abs(score) - FactionTemplate.NeutralBand;
			if (beyond <= 0)
			{
				return Neutral;
			}
			float strength = 0.45f + 0.55f * beyond / (FactionRelations.BaselineLimit - FactionTemplate.NeutralBand);
			return Color.Lerp(Neutral, score > 0 ? Allied : Hostile, strength);
		}

		private void DrawPair(int a, int b)
		{
			FactionKinTemplate first = matrix.Groups[a];
			FactionKinTemplate second = matrix.Groups[b];
			FactionGroupMatrix.Cell cell = matrix[a, b];

			EditorGUILayout.LabelField(a == b ? first.Name : $"{first.Name} and {second.Name}", EditorStyles.boldLabel);
			int kill = FactionRelations.KillShift(cell.Score, 100, 100);
			string effect = kill == 0 ? "does not move" : $"moves by {kill:+0;-0}";
			EditorGUILayout.LabelField($"Standing {cell.Score} on average ({cell.Lowest} to {cell.Highest}): {cell.Allied} pairs allied, {cell.Neutral} neutral, {cell.Hostile} hostile. " +
				$"Killing a member of either, the killer's name with the other {effect}.", EditorStyles.wordWrappedLabel);

			if (a != b)
			{
				int bond = FactionGroupMatrix.Bond(first, second);
				int edited = EditorGUILayout.DelayedIntField(new GUIContent("Bond between them", "Added to the relation of every pair of their factions (-20000..20000). 0 for none."), bond);
				if (edited != bond)
				{
					FactionGroupMatrix.SetBond(first, second, Mathf.Clamp(edited, -FactionRosterValidation.ShiftLimit, FactionRosterValidation.ShiftLimit));
					Changed();
					return;
				}
			}

			using (new EditorGUILayout.HorizontalScope())
			{
				if (DrawGroup(a) || (a != b && DrawGroup(b)))
				{
					Changed();
					GUIUtility.ExitGUI();
				}
			}
		}

		/// <summary>One group's own settings and factions. True when something was changed.</summary>
		private bool DrawGroup(int index)
		{
			FactionKinTemplate group = matrix.Groups[index];
			bool changed = false;
			using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
			{
				if (GUILayout.Button(group.Name, EditorStyles.linkLabel))
				{
					Selection.activeObject = group;
					EditorGUIUtility.PingObject(group);
				}
				EditorGUI.BeginChangeCheck();
				int disposition = EditorGUILayout.DelayedIntField(new GUIContent("Temperament", "Added to its relation with every other group (-10000..10000)."), group.Disposition);
				bool neutral = EditorGUILayout.Toggle(new GUIContent("Neutral to others", "Keeps every relation outside the group inside the neutral band."), group.NeutralToOthers);
				if (EditorGUI.EndChangeCheck())
				{
					Undo.RecordObject(group, "Faction group");
					group.Disposition = Mathf.Clamp(disposition, FactionTemplate.Minimum, FactionTemplate.Maximum);
					group.NeutralToOthers = neutral;
					EditorUtility.SetDirty(group);
					changed = true;
				}

				EditorGUILayout.LabelField($"Factions ({matrix.Members[index].Count})", EditorStyles.miniBoldLabel);
				string[] names = matrix.Groups.ConvertAll(g => g.Name).ToArray();
				foreach (FactionTemplate faction in matrix.Members[index])
				{
					using (new EditorGUILayout.HorizontalScope())
					{
						if (GUILayout.Button(faction.name, EditorStyles.linkLabel))
						{
							Selection.activeObject = faction;
							EditorGUIUtility.PingObject(faction);
						}
						GUILayout.FlexibleSpace();
						int to = EditorGUILayout.Popup(index, names, GUILayout.Width(140f));
						if (to != index)
						{
							FactionGroupMatrix.MoveFaction(faction, matrix.Groups[to]);
							changed = true;
						}
					}
				}
			}
			return changed;
		}

		private void CreateGroup(string groupName)
		{
			if (groupName.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || matrix.Groups.Exists(g => string.Equals(g.Name, groupName, System.StringComparison.OrdinalIgnoreCase)))
			{
				EditorUtility.DisplayDialog("New group", $"'{groupName}' is taken or is not a file name.", "OK");
				return;
			}
			var group = ScriptableObject.CreateInstance<FactionKinTemplate>();
			group.DisplayOrder = matrix.Groups.Count > 0 ? matrix.Groups[matrix.Groups.Count - 1].DisplayOrder + 1 : 0;
			AssetDatabase.CreateAsset(group, $"{FactionRosterBuilder.KinFolder}/{groupName}.asset");
			newGroupName = string.Empty;
			Changed();
			row = column = matrix.Groups.IndexOf(group);
		}
	}
}
#endif
