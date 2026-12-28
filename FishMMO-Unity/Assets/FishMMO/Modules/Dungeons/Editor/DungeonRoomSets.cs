#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The project's own rooms (<see cref="DungeonRoomSet"/>): reading them, adding one, and giving them to a dungeon that is
	/// being designed. A dungeon keeps the copies it was given, so changing a room here never changes one that is made already.
	/// </summary>
	public static class DungeonRoomSets
	{
		public const string Path = "Assets/FishMMO/Modules/Dungeons/Templates/Dungeon Rooms.asset";
		private const string GroupName = "Shared_Dynamic";

		/// <summary>The set, or null while nobody has drawn a room.</summary>
		public static DungeonRoomSet Load() => AssetDatabase.LoadAssetAtPath<DungeonRoomSet>(Path);

		/// <summary>The rooms' texts; empty while there are none.</summary>
		public static IReadOnlyList<string> Rooms()
		{
			DungeonRoomSet set = Load();
			return set != null && set.Rooms != null ? set.Rooms : (IReadOnlyList<string>)Array.Empty<string>();
		}

		/// <summary>Gives settings that are being made the project's rooms.</summary>
		public static DungeonSettings Give(DungeonSettings settings)
		{
			RoomBook.GiveAll(settings, Rooms());
			return settings;
		}

		/// <summary>Adds a room, or puts it in place of the one of the same name. It can be undone.</summary>
		public static void Save(string text)
		{
			DungeonRoomSet set = Load();
			if (set == null)
			{
				string folder = System.IO.Path.GetDirectoryName(Path).Replace('\\', '/');
				if (!AssetDatabase.IsValidFolder(folder))
				{
					Directory.CreateDirectory(folder);
					AssetDatabase.Refresh();
				}
				set = ScriptableObject.CreateInstance<DungeonRoomSet>();
				AssetDatabase.CreateAsset(set, Path);
			}
			Undo.RecordObject(set, "Save a room");
			set.Rooms ??= new List<string>();
			RoomBook.Give(set.Rooms, text);
			EditorUtility.SetDirty(set);
			AssetDatabase.SaveAssetIfDirty(set);
			Register();
		}

		/// <summary>Takes a room out. Dungeons that were made with it keep theirs.</summary>
		public static void Remove(string name)
		{
			DungeonRoomSet set = Load();
			if (set != null)
			{
				Undo.RecordObject(set, "Delete a room");
				RoomBook.Take(set.Rooms, name);
				EditorUtility.SetDirty(set);
				AssetDatabase.SaveAssetIfDirty(set);
			}
		}

		/// <summary>Gives the set its address, where the suites have theirs.</summary>
		public static void Register()
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.SettingsExists ? AddressableAssetSettingsDefaultObject.Settings : null;
			AddressableAssetGroup group = settings != null ? settings.FindGroup(GroupName) ?? settings.DefaultGroup : null;
			string guid = AssetDatabase.AssetPathToGUID(Path, AssetPathToGUIDOptions.OnlyExistingAssets);
			if (group == null || string.IsNullOrEmpty(guid))
			{
				return;
			}
			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			if (entry != null && entry.address == DungeonRoomSet.Address)
			{
				return;
			}
			entry ??= settings.CreateOrMoveEntry(guid, group, false, false);
			entry?.SetAddress(DungeonRoomSet.Address, false);
			settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true, true);
		}
	}
}
#endif
