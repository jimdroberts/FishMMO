using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// The dashboard's Structures page: pick a building on the left, look at it in the middle, change a piece on the right,
	/// bake it and put it in the scene.
	/// </summary>
	public sealed partial class StructuresPage : VisualElement
	{
		public const string PageName = "Structures", PageGroup = "World Building";
		public const int PageOrder = 20;

		private const string StylePath = "Assets/FishMMO/Modules/Structures/Editor/Dashboard/StructuresPage.uss";

		private readonly StructureSession session;
		private readonly StructurePreview preview;
		private readonly VisualElement gallery = new VisualElement();
		private readonly VisualElement choices = new VisualElement();
		private readonly VisualElement side = new VisualElement();
		private readonly Label verdict = new Label();
		private readonly Label status = new Label();
		private readonly VisualElement settings = new VisualElement();
		private SliderInt floors;
		private string search = "";
		private string openFamily = "Houses";
		private string houseName = "House";
		private bool changing;
		private IVisualElementScheduledItem later;

		public StructuresPage()
		{
			name = "structures-page";
			AddToClassList("structures-page");
			var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
			if (sheet != null) styleSheets.Add(sheet);
			session = new StructureSession(KitGenerator.Missing().Count > 0 ? null : StructureAssets.DefaultSet());
			preview = new StructurePreview(session);
			preview.Clicked += OnClicked;
			session.Changed += OnChanged;

			Add(Left());
			Add(Middle());
			Add(Right());
			focusable = true;
			RegisterCallback<KeyDownEvent>(OnKey);
			RegisterCallback<AttachToPanelEvent>(_ => Opened());
			RegisterCallback<DetachFromPanelEvent>(_ => Closed());
			Load(BuiltinPresets.All()[0]);
		}

		// ── What outlasts another scene, new scripts and a closed window ──

		private const string DesignKey = "FishMMO.Structures.Design";
		private bool opened;

		private void Opened()
		{
			EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
			AssemblyReloadEvents.beforeAssemblyReload += Remember;
			// Moving the window takes the page out and puts it back in: only a new one starts from what was kept.
			if (opened) return;
			opened = true;
			Try(() => Restore(SessionState.GetString(DesignKey, "")));
		}

		private void Closed()
		{
			EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
			AssemblyReloadEvents.beforeAssemblyReload -= Remember;
			Remember();
		}

		private void Remember() => SessionState.SetString(DesignKey, Written());

		/// <summary>The kits this page shows were let go of with the old scene. The session takes them up again; the lists here name the old ones.</summary>
		private void OnSceneChanged(Scene from, Scene to)
		{
			schedule.Execute(() =>
			{
				ShowSide();
				preview.Redraw();
			});
		}

		/// <summary>The building as it stands, changes made by hand and all, as text.</summary>
		internal string Written()
		{
			StructureDesign design = session.ToDesign();
			design.Data.Name = houseName;
			string text = EditorJsonUtility.ToJson(design);
			UnityEngine.Object.DestroyImmediate(design);
			return text;
		}

		/// <summary>Goes on with what <see cref="Written"/> gave.</summary>
		internal void Restore(string text)
		{
			if (string.IsNullOrEmpty(text)) return;
			var design = ScriptableObject.CreateInstance<StructureDesign>();
			try
			{
				EditorJsonUtility.FromJsonOverwrite(text, design);
				// A type may have gone with the scripts that were just loaded.
				StructureType type = StructureTypes.Find(design.Data.Spec.Type);
				if (type == null && !string.IsNullOrEmpty(design.Data.Spec.Type)) return;
				houseName = design.Data.Name;
				openFamily = type?.Family ?? "Houses";
				session.Load(design);
				Show();
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(design);
			}
		}

		/// <summary>The building being worked on, for tests.</summary>
		internal StructureSession Session => session;

		// ── Left: what to build ──

		private VisualElement Left()
		{
			var column = new VisualElement();
			column.AddToClassList("structures-left");
			column.Add(Heading("What to build"));
			var find = new ToolbarSearchField { name = "structures-search", tooltip = "Finds buildings by name, by what they are, or by the land they belong to: snow, jungle, coast." };
			find.AddToClassList("structures-search");
			find.RegisterValueChangedCallback(e =>
			{
				search = e.newValue ?? "";
				ShowGallery();
			});
			column.Add(find);
			var scroll = new ScrollView { name = "structures-choices" };
			scroll.AddToClassList("structures-scroll");
			gallery.AddToClassList("structures-families");
			scroll.Add(gallery);
			scroll.Add(choices);
			column.Add(scroll);

			var both = Row();
			both.Add(Big("Another One", "Another building of the same kind.", () => Try(() =>
			{
				session.NewSeed();
				ShowChoices();
			}), "structures-main"));
			both.Add(Big("Surprise Me", "Any building from the list above, whichever comes up.", () => Try(Surprise)));
			column.Add(both);
			column.Add(Big("Start Over", "Makes this one again from the choices above. Pieces changed by hand go back to what they were; Undo brings them back.", () => Try(session.Generate)));
			var last = Row();
			last.Add(Big("Bake", "Saves it as a prefab a few kilobytes large, with the plot structure players would build it from.", () => Bake(), "structures-bake"));
			last.Add(Big("Place in Scene", "Bakes it when it is not yet, and puts it where the scene view looks.", PlaceInScene));
			column.Add(last);
			status.AddToClassList("structures-status");
			column.Add(status);
			ShowGallery();
			return column;
		}

		// ── The gallery ──

		private void ShowGallery()
		{
			gallery.Clear();
			List<StructurePresetData> saved = Saved().Where(p => Found(p.Name, p.Description, StructureTypes.Find(p.Spec.Type))).ToList();
			if (saved.Count > 0) gallery.Add(Shelf("Saved", "Presets saved in this project.", saved.Count, shelf =>
			{
				foreach (StructurePresetData preset in saved)
				{
					StructurePresetData data = preset;
					shelf.Add(Entry(data.Name, data.Description, data.Name == session.Data.Name, () => Load(data)));
				}
			}));
			foreach (StructureFamily family in StructureFamilies.All)
			{
				List<StructureType> types = StructureTypes.All.Where(t => t.Family == family.Name && Found(t.Name, t.Description, t)).ToList();
				if (types.Count == 0) continue;
				gallery.Add(Shelf(family.Name, family.Description, types.Count, shelf =>
				{
					foreach (StructureType type in types)
					{
						StructureType one = type;
						string lands = one.Lands.Length > 0 ? $"\nBelongs to: {string.Join(", ", one.Lands)}." : "";
						shelf.Add(Entry(one.Name, one.Description + lands, one.Name == session.Data.Name, () => Load(one)));
					}
				}));
			}
			if (gallery.childCount == 0) gallery.Add(Note($"Nothing here is called \"{search}\"."));
		}

		/// <summary>A family's buildings under its name; filled when it is opened, for there are hundreds.</summary>
		private VisualElement Shelf(string title, string hint, int count, Action<VisualElement> fill)
		{
			bool open = search.Length > 0 || openFamily == title;
			var shelf = new Foldout { text = $"{title} ({count})", value = open, tooltip = hint };
			var list = new VisualElement();
			list.AddToClassList("structures-gallery");
			shelf.Add(list);
			if (open) fill(list);
			shelf.RegisterValueChangedCallback(e =>
			{
				if (e.target != shelf) return;
				if (e.newValue) openFamily = title;
				if (e.newValue && list.childCount == 0) fill(list);
			});
			return shelf;
		}

		private Button Entry(string title, string hint, bool on, Action load)
		{
			var button = new Button(() => Try(load)) { text = title, tooltip = string.IsNullOrEmpty(hint) ? title : hint };
			button.AddToClassList("structures-preset");
			button.EnableInClassList("structures-preset--on", on);
			return button;
		}

		private bool Found(string title, string description, StructureType type)
		{
			foreach (string word in search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
			{
				bool Has(string text) => !string.IsNullOrEmpty(text) && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
				if (!Has(title) && !Has(description) && !(type != null && (Has(type.Family) || type.Lands.Any(Has)))) return false;
			}
			return true;
		}

		private void Surprise()
		{
			List<StructureType> types = StructureTypes.All.Where(t => Found(t.Name, t.Description, t)).ToList();
			if (types.Count == 0) return;
			Load(types[UnityEngine.Random.Range(0, types.Count)], UnityEngine.Random.Range(1, 100000));
		}

		private static IEnumerable<StructurePresetData> Saved()
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(StructurePreset)))
			{
				var asset = AssetDatabase.LoadAssetAtPath<StructurePreset>(AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null) yield return asset.Data;
			}
		}

		private void Load(StructureType type) => Load(type, 1);

		private void Load(StructureType type, int seed)
		{
			// The planner's houses have more to choose from than their type tells.
			StructurePresetData data = type.Family == "Houses" ? BuiltinPresets.Find(type.Name) : null;
			data = data ?? new StructurePresetData { Name = type.Name, Description = type.Description, OwnColours = false, Spec = new StructureSpec { Type = type.Id, Lot = type.Lot } };
			data.Spec.Seed = seed;
			openFamily = type.Family;
			Load(data);
		}

		private void Load(StructurePresetData data)
		{
			houseName = data.Name;
			session.Load(data);
			Show();
		}

		private void Show()
		{
			preview.Cut(99);
			preview.Frame();
			ShowGallery();
			ShowChoices();
		}

		private void ShowChoices()
		{
			choices.Clear();
			ShowClimate();
			settings.Clear();
			choices.Add(settings);
			StructureType type = StructureTypes.Find(session.Data.Spec.Type);
			if (type == null) ShowHouse();
			else ShowSettings(type);
			ShowColours();
			choices.Add(new Button(SavePreset) { text = "Save as Preset", tooltip = "Keeps these choices and colours in the list above." });
		}

		// ── What every building can be asked ──

		private void ShowClimate()
		{
			StructureSpec spec = session.Data.Spec;
			var land = new Foldout { text = "Land and age", value = true };
			var ids = new List<string> { "" };
			ids.AddRange(StructureStyles.All.Select(style => style.Id));
			if (!ids.Contains(spec.Style)) ids.Add(spec.Style);
			string Name(string id) => string.IsNullOrEmpty(id) ? "Its own" : StructureStyles.Find(id)?.Name ?? id;
			var style = new PopupField<string>("Style", ids, spec.Style ?? "", Name, Name) { tooltip = "What it is made of and the colours it wears: one for each kind of land." };
			style.RegisterValueChangedCallback(e =>
			{
				spec.Style = e.newValue;
				StructureStyleData worn = StructureStyles.Find(e.newValue);
				if (worn != null)
				{
					session.Data.OwnColours = false;
					if (string.IsNullOrEmpty(spec.Type))
					{
						spec.GroundWalls = worn.Ground;
						spec.UpperWalls = worn.Upper;
						spec.RoofCover = worn.Roof;
						spec.RoofPitch = worn.Pitch;
						spec.Roof = worn.RoofForm;
					}
				}
				Replan(true);
			});
			land.Add(style);
			land.Add(Part("Decay", "All the way left it is whole; all the way right little more than foundations are left.", 0f, 1f, spec.Decay, v => spec.Decay = v < 0.02f ? 0f : v));
			var seed = new IntegerField("Number") { value = spec.Seed, isDelayed = true, tooltip = "The same choices with the same number give the same building everywhere." };
			seed.RegisterValueChangedCallback(e =>
			{
				spec.Seed = e.newValue;
				Replan();
			});
			land.Add(seed);
			choices.Add(land);
		}

		/// <summary>A control for each setting the type lists.</summary>
		private void ShowSettings(StructureType type)
		{
			if (type.Settings.Count == 0) return;
			StructureSpec spec = session.Data.Spec;
			var own = new Foldout { text = type.Name, value = true };
			foreach (StructureSetting each in type.Settings)
			{
				StructureSetting setting = each;
				bool set = spec.TryGet(setting.Name, out float value);
				if (!set) value = setting.Default;
				string label = ObjectNames.NicifyVariableName(setting.Name);
				if (setting.Tick) own.Add(Tick(label, setting.Tooltip, value > 0.5f, v => spec.With(setting.Name, v ? 1f : 0f)));
				else if (setting.Choices != null)
				{
					var options = new List<int>();
					if (setting.Seeded || value < 0f) options.Add(-1);
					for (int i = 0; i < setting.Choices.Length; i++) options.Add(i);
					string Say(int i) => i < 0 ? "You decide" : ObjectNames.NicifyVariableName(setting.Choices[i]);
					var field = new PopupField<int>(label, options, Mathf.Clamp((int)value, options[0], setting.Choices.Length - 1), Say, Say) { tooltip = setting.Tooltip };
					field.RegisterValueChangedCallback(e =>
					{
						spec.With(setting.Name, e.newValue);
						Replan();
					});
					own.Add(field);
				}
				// One step below the least there is means: let the number above decide.
				else if (setting.Whole) own.Add(Whole(label, setting.Tooltip, (int)setting.Min - (setting.Seeded ? 1 : 0), (int)setting.Max, (int)Mathf.Max(value, setting.Min - 1f), v => spec.With(setting.Name, v < setting.Min ? setting.Min - 1f : v)));
				else own.Add(Part(label, setting.Tooltip, setting.Min, setting.Max, Mathf.Max(value, setting.Min), v => spec.With(setting.Name, v)));
			}
			settings.Add(own);
		}

		private void ShowHouse()
		{
			StructureSpec spec = session.Data.Spec;
			var size = new Foldout { text = "Size and shape", value = true };
			size.Add(Choice("Lot", "The plot it has to fit on, metres.", new List<string> { "16", "24", "32" }, ((int)spec.Lot.x).ToString(), v => spec.Lot = Vector2.one * int.Parse(v)));
			size.Add(Whole("Width", "How wide the main part is along the street, in steps of two metres. 0 lets the house decide.", 0, 12, spec.Width, v => spec.Width = v));
			size.Add(Whole("Depth", "How deep the main part is, in steps of two metres. 0 lets the house decide.", 0, 12, spec.Depth, v => spec.Depth = v));
			size.Add(Whole("Floors", "Floors above ground. 0 lets the house decide.", 0, 3, spec.Storeys, v => spec.Storeys = v));
			size.Add(Of("Shape", "The outline seen from above.", spec.Shape, v => spec.Shape = v));
			settings.Add(size);

			var look = new Foldout { text = "Look", value = true };
			look.Add(Of("Walls below", "What the ground floor is built of.", spec.GroundWalls, v => spec.GroundWalls = v, walls));
			look.Add(Of("Walls above", "What the floors above are built of.", spec.UpperWalls, v => spec.UpperWalls = v, walls));
			look.Add(Of("Roof cover", "Shingles or thatch.", spec.RoofCover, v => spec.RoofCover = v, covers));
			look.Add(Of("Roof shape", "Gable: a wall in a triangle at each end. Hip: slopes on every side.", spec.Roof, v => spec.Roof = v));
			look.Add(Part("Roof steepness", "How steep the roof is.", 0.45f, 1.35f, spec.RoofPitch, v => spec.RoofPitch = v));
			look.Add(Part("Windows", "How many of the walls get one.", 0f, 1f, spec.Windows, v => spec.Windows = v));
			look.Add(Of("Front door", "What stands at the way in.", spec.Entry, v => spec.Entry = v));
			settings.Add(look);

			var extras = new Foldout { text = "Extras", value = true };
			extras.Add(Tick("Fireplaces", "Hearths inside and chimneys outside.", spec.Chimney, v => spec.Chimney = v));
			extras.Add(Tick("Balcony", "A balcony where one fits.", spec.Balcony, v => spec.Balcony = v));
			extras.Add(Tick("Roof windows", "Little windows in the slope of the roof, where they fit.", spec.Dormers, v => spec.Dormers = v));
			extras.Add(Tick("Furniture", "Beds, tables and shelves, by what each room is for.", spec.Furnished, v => spec.Furnished = v));
			extras.Add(Tick("Fence and path", "A fence round the lot with a gate and a path to the door.", spec.Yard, v => spec.Yard = v));
			extras.Add(Tick("Cellar", "A room below the ground floor. It needs a hole in the ground, so leave it off for player plots.", spec.Cellar, v => spec.Cellar = v));
			settings.Add(extras);
		}

		private void ShowColours()
		{
			StructurePresetData data = session.Data;
			var colours = new Foldout { text = "Colours", value = data.OwnColours };
			var own = new Toggle("Colours of its own") { value = data.OwnColours, tooltip = "Off, it wears the colours of its style." };
			var list = new VisualElement();
			list.SetEnabled(data.OwnColours);
			own.RegisterValueChangedCallback(e =>
			{
				data.OwnColours = e.newValue;
				session.Recolour();
				ShowChoices();
			});
			colours.Add(own);
			StructurePalette palette = data.Palette;
			list.Add(Colour("Doors, shutters", palette.Paint, v => palette.Paint = v));
			list.Add(Colour("Roof", palette.Roof, v => palette.Roof = v));
			list.Add(Colour("Beams, logs", palette.Timber, v => palette.Timber = v));
			list.Add(Colour("Plaster", palette.Plaster, v => palette.Plaster = v));
			list.Add(Colour("Boards", palette.Board, v => palette.Board = v));
			list.Add(Colour("Stone, brick", palette.Stone, v => palette.Stone = v));
			list.Add(Colour("Raw rock", palette.Rock, v => palette.Rock = v));
			list.Add(Colour("Cut stone", palette.Trim, v => palette.Trim = v));
			list.Add(Colour("Cloth", palette.Cloth, v => palette.Cloth = v));
			list.Add(Colour("Trim on cloth", palette.ClothTrim, v => palette.ClothTrim = v));
			list.Add(Colour("Bare ground", palette.Earth, v => palette.Earth = v));
			list.Add(Colour("Leaves", palette.Leaf, v => palette.Leaf = v));
			list.Add(Colour("What glows", palette.Glow, v => palette.Glow = v));
			colours.Add(list);
			choices.Add(colours);
		}

		private static readonly List<Facing> walls = new List<Facing> { Facing.Timber, Facing.Stone, Facing.Log, Facing.Board, Facing.Brick, Facing.Adobe, Facing.Bamboo };
		private static readonly List<Facing> covers = new List<Facing> { Facing.Shingle, Facing.Thatch, Facing.Adobe };

		/// <summary>Plans again a moment after the last change, so dragging a slider stays smooth.</summary>
		/// <param name="choicesToo">True when the change set other choices too, so they are shown afresh.</param>
		private void Replan(bool choicesToo = false)
		{
			later?.Pause();
			later = schedule.Execute(() => Try(() =>
			{
				session.Generate();
				if (choicesToo) ShowChoices();
			})).StartingIn(80);
		}

		private VisualElement Choice(string label, string hint, List<string> options, string value, Action<string> set)
		{
			if (!options.Contains(value)) options.Add(value);
			var field = new DropdownField(label, options, value) { tooltip = hint };
			field.RegisterValueChangedCallback(e =>
			{
				set(e.newValue);
				Replan();
			});
			return field;
		}

		private VisualElement Of<T>(string label, string hint, T value, Action<T> set, List<T> options = null) where T : struct, Enum
		{
			options = options ?? ((T[])Enum.GetValues(typeof(T))).ToList();
			if (!options.Contains(value)) value = options[0];
			var field = new PopupField<T>(label, options, value, Say, Say) { tooltip = hint };
			field.RegisterValueChangedCallback(e =>
			{
				set(e.newValue);
				Replan();
			});
			return field;
		}

		private static string Say<T>(T value) where T : struct, Enum
		{
			string text = value.ToString();
			return text == "Any" ? "You decide" : ObjectNames.NicifyVariableName(text);
		}

		private VisualElement Whole(string label, string hint, int low, int high, int value, Action<int> set)
		{
			var field = new SliderInt(label, low, high) { value = value, tooltip = hint, showInputField = true };
			field.RegisterValueChangedCallback(e =>
			{
				set(e.newValue);
				Replan();
			});
			return field;
		}

		private VisualElement Part(string label, string hint, float low, float high, float value, Action<float> set)
		{
			var field = new Slider(label, low, high) { value = value, tooltip = hint };
			field.RegisterValueChangedCallback(e =>
			{
				set(e.newValue);
				Replan();
			});
			return field;
		}

		private VisualElement Tick(string label, string hint, bool value, Action<bool> set)
		{
			var field = new Toggle(label) { value = value, tooltip = hint };
			field.RegisterValueChangedCallback(e =>
			{
				set(e.newValue);
				Replan();
			});
			return field;
		}

		private VisualElement Colour(string label, Color value, Action<Color> set)
		{
			var field = new ColorField(label) { value = value, showAlpha = false, tooltip = "Laid over the painted surface: white leaves it as it is." };
			field.RegisterValueChangedCallback(e =>
			{
				set(e.newValue);
				session.Recolour();
			});
			return field;
		}

		// ── Middle: the building ──

		private VisualElement Middle()
		{
			var column = new VisualElement();
			column.AddToClassList("structures-middle");
			column.Add(preview);
			var bar = new VisualElement();
			bar.AddToClassList("structures-bar");
			floors = new SliderInt("Look inside", 0, 3) { value = 3, tooltip = "Slide left to lift off the roof and the floors above." };
			floors.AddToClassList("structures-floors");
			floors.RegisterValueChangedCallback(e => preview.Cut(e.newValue >= floors.highValue ? 99 : e.newValue));
			bar.Add(floors);
			var walk = new Toggle("Show the walk") { tooltip = "Marks every spot a player can get to from the street." };
			walk.RegisterValueChangedCallback(e =>
			{
				if (e.newValue) session.Check();
				preview.Walk(e.newValue);
			});
			bar.Add(walk);
			bar.Add(new Button(preview.Frame) { text = "Whole View", tooltip = "Steps back to see all of it." });
			column.Add(bar);
			verdict.AddToClassList("structures-verdict");
			column.Add(verdict);
			var hint = new Label("Drag to turn. Right-drag to slide. Scroll to come closer. Click a piece to change it.");
			hint.AddToClassList("structures-hint");
			column.Add(hint);
			return column;
		}

		private void OnChanged()
		{
			if (session.Built != null && floors != null)
			{
				int top = session.TopStorey + 1;
				floors.SetEnabled(session.TopStorey > 0);
				bool whole = preview.TopStorey >= floors.highValue || preview.TopStorey >= 99;
				floors.highValue = top;
				if (whole) floors.SetValueWithoutNotify(top);
			}
			verdict.text = "Checking...";
			schedule.Execute(ShowVerdict).StartingIn(150);
			ShowSide();
			preview.Redraw();
		}

		private void ShowVerdict()
		{
			StructureReport report = session.Check();
			if (report == null)
			{
				verdict.text = "";
				return;
			}
			Vector3 size = report.High - report.Low;
			verdict.EnableInClassList("structures-verdict--good", report.Good);
			verdict.EnableInClassList("structures-verdict--bad", !report.Good);
			verdict.text = report.Good
				? $"Ready. {(report.Rooms > 0 ? $"A player can walk to all {report.Rooms} places in it. " : "")}It takes {size.x:0.0} x {size.z:0.0} m, {report.High.y:0.0} m high: {report.Cost}."
				: string.Join("\n", report.Problems.Take(5)) + (report.Problems.Count > 5 ? $"\nand {report.Problems.Count - 5} more" : "");
			preview.Redraw();
		}

		// ── Finishing ──

		private bool Bake()
		{
			if (session.Models == null || session.Built == null)
			{
				status.text = "Make the kits first, on the right.";
				return false;
			}
			StructureReport report = session.Check();
			if (!report.Good && !EditorUtility.DisplayDialog("Bake anyway?", string.Join("\n", report.Problems.Take(8)), "Bake", "Cancel")) return false;
			bool done = false;
			Try(() =>
			{
				string file = Baked;
				bool there = AssetDatabase.LoadAssetAtPath<GameObject>(file) != null;
				if (there && !EditorUtility.DisplayDialog("Replace it?", $"There is already a baked \"{houseName}\". Everything that uses it gets the new one.", "Replace", "Cancel")) return;
				session.Data.Name = houseName;
				StructureBaker.Result result = session.Bake(houseName);
				StructureAssets.Save(session.ToDesign(), $"{StructureAssets.HouseFolder}/{StructureAssets.FileName(houseName)} Design.asset");
				AssetDatabase.SaveAssets();
				status.text = result.ToString();
				EditorGUIUtility.PingObject(result.Prefab);
				ShowSide();
				done = true;
			});
			return done;
		}

		private string Baked => $"{StructureAssets.HouseFolder}/{StructureAssets.FileName(houseName)}.prefab";

		private void PlaceInScene()
		{
			if (AssetDatabase.LoadAssetAtPath<GameObject>(Baked) == null && !Bake()) return;
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Baked);
			if (prefab == null) return;
			var stood = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
			UnityEditor.Undo.RegisterCreatedObjectUndo(stood, "Place " + houseName);
			SceneView view = SceneView.lastActiveSceneView;
			if (view != null)
			{
				// On what the view looks at, else on its pivot.
				Transform eye = view.camera.transform;
				stood.transform.position = stood.scene.GetPhysicsScene().Raycast(eye.position, eye.forward, out RaycastHit hit, 2000f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(stood.transform) ? hit.point : view.pivot;
			}
			Selection.activeGameObject = stood;
			status.text = $"\"{houseName}\" stands in the scene {stood.scene.name}.";
		}

		private void SavePreset()
		{
			Try(() =>
			{
				var preset = ScriptableObject.CreateInstance<StructurePreset>();
				preset.Data = session.Data.Clone();
				preset.Data.Name = houseName;
				StructureAssets.Save(preset, $"{StructureAssets.PresetFolder}/{StructureAssets.FileName(houseName)}.asset");
				AssetDatabase.SaveAssets();
				status.text = $"Saved the preset \"{houseName}\".";
				ShowGallery();
			});
		}

		private void OnKey(KeyDownEvent e)
		{
			if (e.target is TextField || (!e.actionKey && e.keyCode != KeyCode.Delete)) return;
			if (e.keyCode == KeyCode.Z && !e.shiftKey) session.Undo();
			else if (e.keyCode == KeyCode.Y || (e.keyCode == KeyCode.Z && e.shiftKey)) session.Redo();
			else if (e.keyCode == KeyCode.Delete && session.Selected >= 0) session.Delete();
			else return;
			e.StopPropagation();
		}

		/// <summary>Runs something the choices may not allow, and says so in place of an error.</summary>
		private void Try(Action action)
		{
			if (changing) return;
			changing = true;
			try
			{
				status.text = "";
				action();
			}
			catch (InvalidOperationException problem)
			{
				status.text = problem.Message;
			}
			finally
			{
				changing = false;
			}
		}

		private static Label Heading(string text)
		{
			var label = new Label(text);
			label.AddToClassList("structures-heading");
			return label;
		}

		private static Button Big(string text, string hint, Action action, string style = null)
		{
			var button = new Button(action) { text = text, tooltip = hint };
			button.AddToClassList("structures-big");
			if (style != null) button.AddToClassList(style);
			return button;
		}
	}
}
