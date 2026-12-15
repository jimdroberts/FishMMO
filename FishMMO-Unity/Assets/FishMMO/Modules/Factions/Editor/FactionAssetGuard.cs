#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared.CustomBuildTool.Core;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Keeps every faction template under <c>Assets/FishMMO</c> registered in Addressables
	/// (<see cref="FactionAddressables"/>) however it came to exist: made from the Create menu or the Dashboard, duplicated,
	/// moved, renamed, pulled from version control, or brought back after its folder was moved out and in again (which
	/// makes Addressables drop the entries). A faction with no entry never loads, and nothing says so.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Deferred, outside the import.</b> The import only notes the paths (kept in <see cref="SessionState"/>, so a
	/// domain reload in between loses nothing); the entries are put right on the next editor tick, after Addressables' own
	/// postprocessor has seen the same import, and never while scripts compile, assets import, or a player or server content
	/// build runs. The group and settings it changed are saved there and then, and one line says what changed.
	/// </para>
	/// <para>
	/// <b>Quiet when right.</b> An entry already in the group, at its address, with the label, is not touched and nothing is
	/// saved. Saving the group re-imports the group asset, which is not a faction, so the guard never triggers itself.
	/// </para>
	/// <para>
	/// <b>Not in batch mode.</b> Builds, test runs and <c>-executeMethod</c> tools run in batch mode and change nothing here:
	/// the roster builder registers what it makes, and <see cref="FactionRosterValidation"/> (and its test) reports any
	/// faction left unregistered.
	/// </para>
	/// <para>
	/// <b>Renames.</b> A faction's ID is a hash of its asset name, so a rename gives it a new ID and every character's
	/// standing with the old one stops applying. The address follows the new name, and a warning says what happened.
	/// </para>
	/// </remarks>
	public sealed class FactionAssetGuard : AssetPostprocessor
	{
		/// <summary>Faction templates under this folder are kept registered.</summary>
		public const string WatchedRoot = "Assets/FishMMO/";

		private const string PendingKey = "FishMMO.Factions.AssetGuard.Pending";
		private const string LogTag = "[Factions]";

		private static bool scheduled;
		private static bool warnedNoSettings;

		/// <summary>Picks up paths noted before a domain reload.</summary>
		[InitializeOnLoadMethod]
		private static void Resume()
		{
			if (!Application.isBatchMode && !string.IsNullOrEmpty(SessionState.GetString(PendingKey, string.Empty)))
			{
				Schedule();
			}
		}

		private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
		{
			if (Application.isBatchMode)
			{
				return;
			}
			List<string> found = null;
			if (imported != null)
			{
				foreach (string path in imported)
				{
					if (IsWatched(path))
					{
						(found ??= new List<string>()).Add(path);
					}
				}
			}
			if (moved != null)
			{
				for (int i = 0; i < moved.Length; ++i)
				{
					if (!IsWatched(moved[i]))
					{
						continue;
					}
					(found ??= new List<string>()).Add(moved[i]);
					if (movedFrom != null && i < movedFrom.Length)
					{
						WarnIfRenamed(movedFrom[i], moved[i]);
					}
				}
			}
			if (found != null)
			{
				Note(found);
				Schedule();
			}
		}

		/// <summary>Whether the path is a faction template the guard looks after.</summary>
		public static bool IsWatched(string assetPath)
		{
			return assetPath != null
				&& assetPath.StartsWith(WatchedRoot, StringComparison.Ordinal)
				&& FactionAddressables.IsFaction(assetPath);
		}

		/// <summary>
		/// Registers every faction template under <see cref="WatchedRoot"/> now, saving what changed; the lines it logged.
		/// For the validation's fix-up, or after the guard was skipped (batch mode, missing settings).
		/// </summary>
		public static List<string> RegisterAll()
		{
			var paths = new List<string>();
			foreach (string path in FactionAddressables.AllFactionPaths(WatchedRoot.TrimEnd('/')))
			{
				paths.Add(path);
			}
			return Apply(paths, true);
		}

		private static void WarnIfRenamed(string from, string to)
		{
			string oldName = FactionAddressables.NameOf(from);
			string newName = FactionAddressables.NameOf(to);
			if (string.Equals(oldName, newName, StringComparison.Ordinal))
			{
				return;
			}
			Type type = AssetDatabase.GetMainAssetTypeAtPath(to) ?? typeof(FactionTemplate);
			Debug.LogWarning($"{LogTag} Faction '{oldName}' renamed to '{newName}': its ID changed from " +
				$"{FactionRosterValidation.IdOf(type, oldName)} to {FactionRosterValidation.IdOf(type, newName)}. Characters' " +
				$"standings are kept by ID, so any standing earned with '{oldName}' no longer applies: rename it back unless the " +
				"faction is new.");
		}

		private static void Note(List<string> paths)
		{
			var pending = new SortedSet<string>(ReadPending(), StringComparer.Ordinal);
			foreach (string path in paths)
			{
				pending.Add(path);
			}
			SessionState.SetString(PendingKey, string.Join("\n", pending));
		}

		private static string[] ReadPending()
		{
			string pending = SessionState.GetString(PendingKey, string.Empty);
			return string.IsNullOrEmpty(pending) ? Array.Empty<string>() : pending.Split('\n');
		}

		private static void Schedule()
		{
			if (scheduled)
			{
				return;
			}
			scheduled = true;
			EditorApplication.delayCall += Run;
		}

		private static bool Busy()
		{
			return EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer
				|| ServerContentBuildScope.IsActive;
		}

		private static void Run()
		{
			scheduled = false;
			if (Application.isBatchMode)
			{
				SessionState.EraseString(PendingKey);
				return;
			}
			if (Busy())
			{
				// Transient: look again once it has settled.
				Schedule();
				return;
			}
			string[] pending = ReadPending();
			SessionState.EraseString(PendingKey);
			if (pending.Length > 0)
			{
				Apply(pending, false);
			}
		}

		/// <summary>Puts the entries of the factions at these paths right; saves and logs once if anything changed.</summary>
		private static List<string> Apply(IEnumerable<string> paths, bool reportWhenRight)
		{
			var changes = new List<string>();
			if (!FactionAddressables.TryGetGroup(out AddressableAssetSettings settings, out AddressableAssetGroup group, out string error))
			{
				if (!warnedNoSettings || reportWhenRight)
				{
					warnedNoSettings = true;
					Debug.LogWarning($"{LogTag} {error} New or moved faction templates were not registered in Addressables; " +
						$"they will not load until they are ({FactionRosterValidation.CheckTool} offers to do it).");
				}
				return changes;
			}

			var added = new List<string>();
			var errors = new List<string>();
			foreach (string path in paths)
			{
				// Deleted or moved again since it was noted, or no longer a faction.
				if (string.IsNullOrEmpty(path)
					|| string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets))
					|| !IsWatched(path))
				{
					continue;
				}
				bool wasAddressable = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(path)) != null;
				string change = FactionAddressables.Ensure(settings, group, path, out string failed);
				if (failed != null)
				{
					errors.Add($"'{path}' {failed}.");
					continue;
				}
				if (change != null)
				{
					changes.Add($"{FactionAddressables.NameOf(path)}: {change}");
					if (!wasAddressable)
					{
						added.Add(path);
					}
				}
			}

			if (changes.Count > 0)
			{
				FactionAddressables.MarkDirty(settings);
				AssetDatabase.SaveAssetIfDirty(group);
				AssetDatabase.SaveAssetIfDirty(settings);
				Debug.Log($"{LogTag} Addressables entries put right for {changes.Count} faction(s): {string.Join("; ", changes)}");
				WarnOfSharedAddresses(group);
			}
			else if (reportWhenRight)
			{
				Debug.Log($"{LogTag} Every faction template is already registered in Addressables.");
			}
			foreach (string message in errors)
			{
				Debug.LogError($"{LogTag} Faction template {message} Faction templates load through Addressables only.");
			}
			if (added.Count > 0)
			{
				WarnOfNewFactions(added);
			}
			return changes;
		}

		/// <summary>Two faction entries at one address are two factions of one name, and so of one ID.</summary>
		private static void WarnOfSharedAddresses(AddressableAssetGroup group)
		{
			var byAddress = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (AddressableAssetEntry entry in group.entries)
			{
				if (entry == null || entry.address == null || !entry.address.StartsWith(FactionAddressables.AddressPrefix, StringComparison.Ordinal))
				{
					continue;
				}
				if (byAddress.TryGetValue(entry.address, out string other))
				{
					Debug.LogError($"{LogTag} '{other}' and '{entry.AssetPath}' are both '{entry.address}': two factions of one " +
						"name share one ID, and only one of them loads. Rename one.");
				}
				else
				{
					byAddress[entry.address] = entry.AssetPath;
				}
			}
		}

		/// <summary>
		/// A new faction (made, duplicated, or brought in) that starts a race another faction already starts: a duplicated race
		/// faction, most likely. Said at once, so it is fixed before anyone plays it.
		/// </summary>
		private static void WarnOfNewFactions(List<string> added)
		{
			List<FactionTemplate> all = FactionRosterValidation.LoadAll<FactionTemplate>();
			foreach (string path in added)
			{
				FactionTemplate faction = AssetDatabase.LoadAssetAtPath<FactionTemplate>(path);
				if (faction == null)
				{
					continue;
				}
				foreach (string problem in FactionRosterValidation.RaceClaimConflicts(faction, all))
				{
					Debug.LogWarning($"{LogTag} {problem}", faction);
				}
			}
			Debug.Log($"{LogTag} New faction(s) registered: give each a Kind, a Kin and an Affinity, then run " +
				$"{FactionRosterValidation.CheckTool}.");
		}
	}
}
#endif
