#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Putting another mesh in a piece's place: drop it, and it is fitted and shown in every dungeon.</summary>
	public sealed partial class DungeonKitView
	{
		private const string HereKey = "FishMMO.Dungeons.SwapHere";

		private IVisualElementScheduledItem later;

		/// <summary>Whether what is dropped is for the kit shown alone; the shapes all kits share have no kit of their own.</summary>
		private bool OnlyHere
		{
			get => SessionState.GetBool(HereKey, false) && address != null && !DungeonKitBook.IsBase(address);
			set => SessionState.SetBool(HereKey, value);
		}

		private static bool TakesHere(Object given) => DungeonSwapDesk.IsModel(given) || given is GameObject prefab && EditorUtility.IsPersistent(prefab);

		/// <summary>Something was dropped on a line of a slot, or on the empty place behind them.</summary>
		private void Given(DungeonKitSlots.Row row, int number, Object given)
		{
			GameObject there = number != New ? PrefabOf(row, number) : null;
			string piece = DungeonSwapDesk.PieceOf(there, out MeshSwap old);
			if (piece != null && DungeonSwapDesk.IsModel(given))
			{
				MeshSwap swap = old != null ? old.Copy() : DungeonSwapDesk.Suggest(piece, row.Role, given);
				swap.Model = given;
				// How the last one was turned says nothing about this one.
				swap.Turns = default;
				swap.Kit = old != null ? old.Kit : OnlyHere ? DungeonKitBuilder.NameOf(Kit) : string.Empty;
				Swapped(row, number, swap, $"{given.name} is in the place of {there.name}{(string.IsNullOrEmpty(swap.Kit) ? " in every dungeon" : " in this kit")}.");
			}
			else if (given is GameObject prefab)
			{
				Drop(row, number, prefab);
			}
			else
			{
				page.Say("dungeons-notice--bad", "A mesh by itself can take a piece's place: drop it on one. To add one more to the slot, make a prefab of it first.", null);
			}
		}

		/// <summary>Writes a swap and shows it.</summary>
		private void Swapped(DungeonKitSlots.Row row, int number, MeshSwap swap, string said)
		{
			Work("Fitting it in", notes =>
			{
				if (string.IsNullOrEmpty(swap.Kit))
				{
					DungeonSwapDesk.Put(swap, notes);
				}
				else
				{
					DungeonSwapDesk.PutInKit(Kit, row.Role, number, swap, notes);
				}
			}, said);
			chosen = rows.Find(r => r.Role == row.Role && r.Piece == row.Piece);
			variant = number;
			slotList.RefreshItems();
			RefreshDetail();
		}

		/// <summary>Does something that takes a moment, and says how it went.</summary>
		private bool Work(string what, Action<List<string>> work, string said)
		{
			var notes = new List<string>();
			bool good = false;
			try
			{
				EditorUtility.DisplayProgressBar("Dungeons", what + "…", 0.4f);
				work(notes);
				good = notes.Count == 0;
				page.Say(good ? "dungeons-notice--good" : "dungeons-notice--bad", good ? said : "Not all of it went well:", notes);
			}
			catch (InvalidOperationException problem)
			{
				page.Say("dungeons-notice--bad", problem.Message, notes);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			fit = null;
			shots.Forget();
			page.KitChanged();
			FillSlots();
			return good;
		}

		/// <summary>The part of the right-hand side about a piece's mesh.</summary>
		private void MeshControls(DungeonKitSlots.Row row, int number, GameObject prefab)
		{
			string piece = DungeonSwapDesk.PieceOf(prefab, out MeshSwap swap);
			if (piece == null)
			{
				return;
			}
			VisualElement section = Section(detail, "Its mesh");
			VisualElement drop = Box(section, "dungeons-dropzone");
			Text(drop, swap == null ? "Drop your model here" : "Drop another model here", "dungeons-dropzone__title").pickingMode = PickingMode.Ignore;
			Text(drop, "From the project or straight from a folder: FBX, OBJ, prefab or mesh. It is turned and sized to fit by itself.", "dungeons-small").pickingMode = PickingMode.Ignore;
			Takes(drop, TakesHere, DungeonSwapDesk.IsModelFile, given =>
			{
				if (given.Count > 0)
				{
					Given(row, number, given[0]);
				}
			});
			var field = new ObjectField("Or pick it") { objectType = typeof(Object), allowSceneObjects = false, value = swap?.Model };
			field.RegisterValueChangedCallback(evt =>
			{
				if (evt.newValue != null && TakesHere(evt.newValue))
				{
					Given(row, number, evt.newValue);
				}
				else if (evt.newValue != null)
				{
					field.SetValueWithoutNotify(evt.previousValue);
					page.Say("dungeons-notice--bad", $"{evt.newValue.name} has no mesh to show. Pick a model, a prefab or a mesh.", null);
				}
			});
			section.Add(field);
			if (!DungeonKitBook.IsBase(address))
			{
				var where = new DropdownField("Where", new List<string> { "In every dungeon", "Only in this kit" }, (swap != null ? !string.IsNullOrEmpty(swap.Kit) : OnlyHere) ? 1 : 0);
				where.RegisterValueChangedCallback(_ =>
				{
					OnlyHere = where.index == 1;
					if (swap != null)
					{
						Move(row, number, swap, where.index == 1);
					}
				});
				section.Add(where);
			}
			Text(section, Counts(prefab), "dungeons-small");
			if (swap == null)
			{
				Text(section, "What blocks players and how big the piece counts stay as they are, so nothing in a dungeon has to be laid out again.", "dungeons-small");
				return;
			}
			Knobs(section, swap, prefab.name, () => DungeonSwapDesk.Suggest(swap.Piece, row.Role, swap.Model, swap.Kit), (next, said) => Swapped(row, number, next, said));

			List<(int number, string piece)> others = Others(row, piece);
			if (others.Count > 0)
			{
				Press(section, $"Use it for all {others.Count + 1} of this slot", "Puts the same model in the place of the slot's other pieces too, each fitted by itself.", () =>
				{
					Work("Fitting it in everywhere", notes =>
					{
						foreach ((int number, string piece) other in others)
						{
							MeshSwap same = swap.Copy();
							same.Piece = other.piece;
							if (string.IsNullOrEmpty(same.Kit))
							{
								DungeonSwapDesk.Put(same, notes);
							}
							else
							{
								DungeonSwapDesk.PutInKit(Kit, row.Role, other.number, same, notes);
							}
						}
					}, $"{swap.Model.name} is in all of them.");
					slotList.RefreshItems();
					RefreshDetail();
				});
			}
			Press(section, "Put the old one back", "Shows the generated piece again. Your model stays in the project.", () =>
			{
				Back(row, number, swap);
				slotList.RefreshItems();
				RefreshDetail();
			});
		}

		/// <summary>How a model stands in its place: turned, sized, thinned, and what it is made of.</summary>
		/// <param name="anew">As it would be fitted by itself.</param>
		private void Knobs(VisualElement section, MeshSwap swap, string what, Func<MeshSwap> anew, Action<MeshSwap, string> put)
		{
			void Turn(Vector3Int by)
			{
				MeshSwap turned = swap.Copy();
				turned.Turns = new Vector3Int((swap.Turns.x + by.x) % 4, (swap.Turns.y + by.y) % 4, (swap.Turns.z + by.z) % 4);
				put(turned, $"{what} is turned.");
			}
			VisualElement turns = Box(section, "dungeons-row");
			Press(turns, "Turn", "A quarter turn on the spot.", () => Turn(new Vector3Int(0, 1, 0)));
			Press(turns, "Tip", "A quarter turn forward.", () => Turn(new Vector3Int(1, 0, 0)));
			Press(turns, "Roll", "A quarter turn to the side.", () => Turn(new Vector3Int(0, 0, 1)));
			Press(turns, "As at first", "Undoes the turns, the size and the shift.", () =>
			{
				MeshSwap fresh = anew();
				fresh.Wear = swap.Wear;
				put(fresh, $"{what} is fitted by itself again.");
			});
			void Changed(Action<MeshSwap> change)
			{
				// A slider that is pulled asks many times a second.
				MeshSwap next = swap.Copy();
				change(next);
				swap = next;
				later?.Pause();
				later = schedule.Execute(() => put(next, $"{what} is changed."));
				later.ExecuteLater(500);
			}
			var fits = new DropdownField("Size it", new List<string> { "Stretched to fill the place", "In its own shape, as large as fits", "As large as it was made" }, (int)swap.Fit) { tooltip = "Walls and floors have to fill their place or there are gaps beside them." };
			fits.RegisterValueChangedCallback(_ => Changed(s => s.Fit = (SwapFit)fits.index));
			section.Add(fits);
			var size = new Slider("Larger or smaller", 0.25f, 3f) { value = swap.Size, showInputField = true };
			size.RegisterValueChangedCallback(evt => Changed(s => s.Size = Mathf.Round(evt.newValue * 100f) / 100f));
			section.Add(size);
			var away = new Slider("Out or up (m)", -1f, 1f) { value = swap.Out, showInputField = true, tooltip = "Out of its wall, or up from its floor." };
			away.RegisterValueChangedCallback(evt => Changed(s => s.Out = Mathf.Round(evt.newValue * 100f) / 100f));
			section.Add(away);
			var most = new IntegerField("Most triangles") { value = swap.Most, isDelayed = true, tooltip = "It is thinned to about this many near by; 0 keeps all it has. A wall stands hundreds of times in a dungeon, so its triangles count hundreds of times." };
			most.RegisterValueChangedCallback(evt => Changed(s => s.Most = Mathf.Max(0, evt.newValue)));
			section.Add(most);
			var wear = new DropdownField("Made of", new List<string> { "Its own textures", "The dungeon's stone or wood" }, (int)swap.Wear) { tooltip = "With the dungeon's own it looks different in every land." };
			wear.RegisterValueChangedCallback(_ => Changed(s => s.Wear = (SwapWear)wear.index));
			section.Add(wear);
		}

		private void Back(DungeonKitSlots.Row row, int number, MeshSwap swap)
		{
			later?.Pause();
			Work("Putting the old one back", notes =>
			{
				if (string.IsNullOrEmpty(swap.Kit))
				{
					DungeonSwapDesk.Undo(swap, notes);
				}
				else
				{
					DungeonSwapDesk.UndoInKit(Kit, row.Role, number, swap);
				}
			}, "The old piece is back.");
		}

		/// <summary>From one kit to all of them, or the other way.</summary>
		private void Move(DungeonKitSlots.Row row, int number, MeshSwap swap, bool here)
		{
			Back(row, number, swap);
			MeshSwap moved = swap.Copy();
			moved.Kit = here ? DungeonKitBuilder.NameOf(Kit) : string.Empty;
			Swapped(row, number, moved, here ? "Only this kit shows it now." : "Every dungeon shows it now.");
		}

		/// <summary>The slot's other made pieces that nothing was put in the place of.</summary>
		private static List<(int, string)> Others(DungeonKitSlots.Row row, string piece)
		{
			var others = new List<(int, string)>();
			foreach (int each in row.Variants)
			{
				string id = DungeonSwapDesk.PieceOf(PrefabOf(row, each), out MeshSwap swap);
				if (id != null && id != piece && swap == null)
				{
					others.Add((each, id));
				}
			}
			return others;
		}

		/// <summary>How heavy a piece is, near and far.</summary>
		private static string Counts(GameObject prefab)
		{
			int near = 0, far = 0;
			foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
			{
				int count = 0;
				for (int sub = 0; filter.sharedMesh != null && sub < filter.sharedMesh.subMeshCount; sub++)
				{
					count += (int)filter.sharedMesh.GetIndexCount(sub) / 3;
				}
				near += filter.name == "Far" ? 0 : count;
				far += filter.name == "Far" ? count : 0;
			}
			return far > 0 ? $"{near:N0} triangles near by, {far:N0} from afar." : $"{near:N0} triangles.";
		}
	}
}
#endif
