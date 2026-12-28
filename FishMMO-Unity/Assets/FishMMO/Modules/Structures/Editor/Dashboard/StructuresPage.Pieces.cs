using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Structures.Tools
{
	public sealed partial class StructuresPage
	{
		private PieceRole placeRole = PieceRole.Table;
		private int placeVariant;
		private bool placing;
		private PieceRole slotRole = PieceRole.Wall;

		// ── Right: the chosen piece and the kit ──

		private VisualElement Right()
		{
			var scroll = new ScrollView();
			scroll.AddToClassList("structures-right");
			scroll.Add(side);
			return scroll;
		}

		private void ShowSide()
		{
			side.Clear();
			var name = new TextField("Name") { value = houseName, tooltip = "What the baked prefab is called." };
			name.RegisterValueChangedCallback(e => houseName = e.newValue);
			side.Add(name);
			ShowPiece();
			ShowPlacing();
			ShowKit();
			ShowBaked();
			ShowStandIns();
		}

		private void ShowStandIns()
		{
			side.Add(Heading("Points of interest"));
			var on = new Toggle("Lay sites with these") { value = StructureStandIns.On, tooltip = "Until the editor is closed, scenes that are cut get structures from here where they can stand in for an older piece." };
			on.RegisterValueChangedCallback(e => StructureStandIns.On = e.newValue);
			side.Add(on);
			side.Add(Note("Only for trying it out: a scene cut while this is on keeps the new pieces."));
		}

		private void ShowPiece()
		{
			side.Add(Heading("Chosen piece"));
			var steps = Row();
			Button undo = Small("Undo", "Takes back the last change to the pieces.", session.Undo), redo = Small("Redo", "Makes the change again.", session.Redo);
			undo.SetEnabled(session.CanUndo);
			redo.SetEnabled(session.CanRedo);
			steps.Add(undo);
			steps.Add(redo);
			if (session.Selected < 0 || session.Models == null)
			{
				side.Add(Note("Click a wall, a window, a piece of furniture: anything you want to change."));
				side.Add(steps);
				return;
			}
			StructurePiece piece = session.Pieces[session.Selected];
			GameObject prefab = session.Models.Kits.Prefab(piece);
			int count = session.Models.Kits.VariantCount(piece.Role);
			side.Add(Note($"{Title(piece.Role)}: {(prefab == null ? "nothing in this slot" : prefab.name)}"));
			var looks = Row();
			Button before = Small("Previous Look", "The one before in the same slot.", () => session.Swap(-1)), next = Small("Next Look", "The next one in the same slot.", () => session.Swap(1));
			before.SetEnabled(count > 1);
			next.SetEnabled(count > 1);
			looks.Add(before);
			looks.Add(next);
			side.Add(looks);
			var turns = Row();
			turns.Add(Small("Turn Left", "A quarter turn.", () => session.Turn(-90f)));
			turns.Add(Small("Turn Right", "A quarter turn.", () => session.Turn(90f)));
			side.Add(turns);
			var moves = Row();
			moves.Add(Small("Left", "Ten centimetres to the left, seen from the street.", () => session.Move(new Vector3(0.1f, 0f, 0f))));
			moves.Add(Small("Right", "Ten centimetres to the right, seen from the street.", () => session.Move(new Vector3(-0.1f, 0f, 0f))));
			moves.Add(Small("Front", "Ten centimetres towards the street.", () => session.Move(new Vector3(0f, 0f, 0.1f))));
			moves.Add(Small("Back", "Ten centimetres away from the street.", () => session.Move(new Vector3(0f, 0f, -0.1f))));
			moves.Add(Small("Up", "Ten centimetres up.", () => session.Move(new Vector3(0f, 0.1f, 0f))));
			moves.Add(Small("Down", "Ten centimetres down.", () => session.Move(new Vector3(0f, -0.1f, 0f))));
			side.Add(moves);
			side.Add(Small("Use My Own Here", "Shows this piece's slot below, to put prefabs of yours in.", () =>
			{
				slotRole = piece.Role;
				ShowSide();
			}));
			side.Add(Small("Delete", "Takes this piece out. Undo brings it back.", session.Delete));
			side.Add(steps);
		}

		private void ShowPlacing()
		{
			if (session.Models == null) return;
			side.Add(Heading("Add a piece"));
			List<PieceRole> roles = Roles().Where(r => session.Models.Kits.VariantCount(r) > 0).ToList();
			if (roles.Count == 0) return;
			if (!roles.Contains(placeRole)) placeRole = roles[0];
			var role = new PopupField<PieceRole>("Kind", roles, placeRole, Title, Path) { tooltip = "What to put down." };
			role.RegisterValueChangedCallback(e =>
			{
				placeRole = e.newValue;
				placeVariant = 0;
				ShowSide();
			});
			side.Add(role);
			List<int> variants = Enumerable.Range(0, session.Models.Kits.VariantCount(placeRole)).ToList();
			string Name(int i)
			{
				GameObject prefab = session.Models.Kits.Prefab(new StructurePiece(placeRole, Facing.Any, Vector3.zero, 0f, 0) { Variant = i });
				return prefab != null ? prefab.name : "Empty";
			}
			var look = new PopupField<int>("Look", variants, Mathf.Clamp(placeVariant, 0, variants.Count - 1), Name, Name);
			look.RegisterValueChangedCallback(e => placeVariant = e.newValue);
			side.Add(look);
			var place = new Toggle("Click to put it down") { value = placing, tooltip = "While this is on, a click on a floor puts the piece there." };
			place.RegisterValueChangedCallback(e => placing = e.newValue);
			side.Add(place);
		}

		private void OnClicked(int piece, Vector3 point)
		{
			Focus();
			if (placing && piece >= 0)
			{
				session.Place(placeRole, placeVariant, point, 0f);
				placing = false;
				ShowSide();
				return;
			}
			session.Select(piece);
		}

		// ── The kit ──

		private void ShowKit()
		{
			side.Add(Heading("Kit"));
			var kitField = new ObjectField("Kit") { objectType = typeof(StructureKit), allowSceneObjects = false, value = session.Models?.Kit, tooltip = "The set of prefabs buildings are put together from." };
			kitField.RegisterValueChangedCallback(e => UseKit(e.newValue as StructureKit));
			side.Add(kitField);
			var tools = Row();
			List<string> missing = KitGenerator.Missing();
			if (missing.Count > 0)
			{
				side.Add(Note($"The pieces of {(missing.Count == 1 ? "the kit " + missing[0] : missing.Count + " kits")} are not on this machine: they are not kept with the project, and every machine makes its own."));
				side.Add(Small("Make Them", "Makes the prefabs, meshes and textures the kits name. It takes a few minutes once; afterwards only what changed.", MakeKit));
				if (session.Models == null) return;
			}
			else tools.Add(Small(session.Models == null ? "Make the Kits" : "Refresh the Kits", "Makes the module's own prefabs, textures and materials where they are not up to date. Prefabs you added stay.", MakeKit));
			if (session.Models == null)
			{
				side.Add(tools);
				side.Add(Note("There is no kit yet: make them, or choose your own."));
				return;
			}
			tools.Add(Small("New Kit of My Own", "Starts a kit that has everything this one has: what you put in a slot of it is used instead.", NewKit));
			side.Add(tools);
			var role = new PopupField<PieceRole>("Slot", Roles(), slotRole, Title, Path) { tooltip = "Which place in a building the prefabs below are for." };
			role.RegisterValueChangedCallback(e =>
			{
				slotRole = e.newValue;
				ShowSide();
			});
			side.Add(role);
			StructureKit kit = Editable(slotRole);
			KitSlot slot = kit.Slot(slotRole);
			if (slot == null)
			{
				int others = session.Models.Kits.VariantCount(slotRole);
				if (others > 0) side.Add(Note($"{kit.name} has none of its own here: the {others} of the kit it starts from are used until you add one."));
			}
			for (int i = 0; slot != null && i < slot.Pieces.Count; i++)
			{
				int index = i;
				KitPiece piece = slot.Pieces[i];
				var line = new VisualElement();
				line.AddToClassList("structures-slot");
				var prefab = new ObjectField { objectType = typeof(GameObject), allowSceneObjects = false, value = piece.Prefab };
				prefab.RegisterValueChangedCallback(e => ChangeKit(kit, () => piece.Prefab = e.newValue as GameObject));
				line.Add(prefab);
				var row = Row();
				var facing = new EnumField(piece.Facing) { tooltip = "What it is made of; Any suits every building." };
				facing.RegisterValueChangedCallback(e => ChangeKit(kit, () => piece.Facing = (Facing)e.newValue));
				row.Add(facing);
				var often = new Slider(0f, 3f) { value = piece.Weight, tooltip = "How often it is picked. All the way left is never." };
				often.AddToClassList("structures-often");
				often.RegisterValueChangedCallback(e => ChangeKit(kit, () => piece.Weight = e.newValue, false));
				row.Add(often);
				row.Add(Small("Remove", "Takes it out of the slot. The prefab itself stays.", () => ChangeKit(kit, () => slot.Pieces.RemoveAt(index))));
				line.Add(row);
				string wrong = Fits(piece.Prefab, slotRole);
				if (wrong != null)
				{
					Label note = Note(wrong);
					note.AddToClassList("structures-verdict--bad");
					line.Add(note);
				}
				side.Add(line);
			}
			var add = new ObjectField("Add a prefab") { objectType = typeof(GameObject), allowSceneObjects = false, tooltip = "Drop a prefab here to use it in this slot." };
			add.RegisterValueChangedCallback(e =>
			{
				if (!(e.newValue is GameObject prefab)) return;
				ChangeKit(kit, () =>
				{
					if (slot == null)
					{
						kit.Slots.Add(slot = new KitSlot { Role = slotRole });
						kit.Changed();
					}
					slot.Pieces.Add(new KitPiece { Prefab = prefab });
				});
			});
			side.Add(add);
		}

		private void ChangeKit(StructureKit kit, Action change, bool redraw = true)
		{
			UnityEditor.Undo.RecordObject(kit, "Change Structure Kit");
			change();
			kit.Changed();
			EditorUtility.SetDirty(kit);
			Try(() => session.UseKit(StructureAssets.Set(session.Models.Kit)));
			if (redraw) ShowSide();
		}

		private void UseKit(StructureKit kit)
		{
			Try(() => session.UseKit(StructureAssets.Set(kit)));
			ShowSide();
		}

		/// <summary>
		/// The kit a slot is changed in: a kit of one's own keeps the change to itself; without one it is the module's kit
		/// that fills the slot.
		/// </summary>
		private StructureKit Editable(PieceRole role)
		{
			StructureKit main = session.Models.Kit;
			if (main.Base != null) return main;
			int filled = session.Models.Kits.KitFor(role);
			return filled >= 0 ? session.Models.Kits.Kits[filled] : main;
		}

		/// <summary>What is wrong with a prefab for a slot, in one line; null when it fits.</summary>
		private string Fits(GameObject prefab, PieceRole role)
		{
			if (prefab == null) return "Empty: drop a prefab here.";
			List<string> fit = PieceFit.Check(session.Models.Model(prefab), role);
			return fit.Count == 0 ? null : string.Join(" ", fit);
		}

		private void NewKit()
		{
			string path = EditorUtility.SaveFilePanelInProject("New Kit", "My Kit", "asset", "Where to keep it.");
			if (string.IsNullOrEmpty(path)) return;
			var kit = ScriptableObject.CreateInstance<StructureKit>();
			kit.Base = session.Models.Kit;
			AssetDatabase.CreateAsset(kit, path);
			UseKit(kit);
		}

		private static List<PieceRole> roles;

		/// <summary>Every place there is, whole and broken.</summary>
		private static List<PieceRole> Roles() => roles ?? (roles = BuiltinPieces.All.Select(p => p.Role).Distinct().OrderBy(r => (int)r % BuiltinPiece.Broken).ThenBy(r => (int)r).ToList());

		/// <summary>A place's name under its family, for a menu of hundreds.</summary>
		private static string Path(PieceRole role) => $"{StructureFamilies.OfPart((int)role)?.Name ?? "Shared"}/{Title(role)}";

		private void MakeKit()
		{
			try
			{
				StructureKitSet kits = KitGenerator.Build((at, what) => EditorUtility.DisplayProgressBar("Kits", what, at));
				KitGenerator.Register(kits);
				session.UseKit(kits);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			ShowSide();
		}

		private void ShowBaked()
		{
			string path = $"{StructureAssets.HouseFolder}/{StructureAssets.FileName(houseName)} Plot Structure.asset";
			var template = AssetDatabase.LoadAssetAtPath<PlotStructureTemplate>(path);
			if (template == null) return;
			side.Add(Heading("Player housing"));
			var asset = new ObjectField("Plot structure") { objectType = typeof(PlotStructureTemplate), value = template };
			asset.SetEnabled(false);
			side.Add(asset);
			var price = new LongField("Price") { value = template.Price, isDelayed = true, tooltip = "What a player pays to build it." };
			price.RegisterValueChangedCallback(e =>
			{
				UnityEditor.Undo.RecordObject(template, "Change Price");
				template.Price = Math.Max(0L, e.newValue);
				EditorUtility.SetDirty(template);
			});
			side.Add(price);
			var offered = new Toggle("In the game") { value = StructureBaker.IsOffered(template), tooltip = "Loads it with the client and the server. It adds the building to the first download, so offer only what players can build." };
			offered.RegisterValueChangedCallback(e => StructureBaker.Offer(template, e.newValue));
			side.Add(offered);
		}

		// ── Small parts ──

		private static VisualElement Row()
		{
			var row = new VisualElement();
			row.AddToClassList("structures-row");
			return row;
		}

		private static Label Note(string text)
		{
			var label = new Label(text);
			label.AddToClassList("structures-note");
			return label;
		}

		private static Button Small(string text, string hint, Action action) => new Button(action) { text = text, tooltip = hint };

		private static string Title(PieceRole role) => ObjectNames.NicifyVariableName(StructureCheck.Name(role));
	}
}
