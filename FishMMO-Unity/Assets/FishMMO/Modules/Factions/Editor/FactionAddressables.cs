#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where a faction template sits in Addressables, and the one code path that puts it there: the
	/// <see cref="Constants.SharedStaticLabel"/> group and label every template is loaded from at boot, at the address
	/// <c>Faction/&lt;name&gt;</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Templates are loaded by label, never by address, so a faction missing its entry or its label simply never loads: no
	/// error, it is just absent from every peer's relation table. The address is prefixed because a race faction is named as
	/// its race, whose own template already holds the bare name.
	/// </para>
	/// <para>
	/// The roster builder, the import guard (<see cref="FactionAssetGuard"/>) and the validation
	/// (<see cref="FactionRosterValidation"/>) all go through here, so they agree on what "registered" means. Kin groups
	/// (<see cref="FactionKinTemplate"/>) have no entry of their own: they travel as dependencies of the factions that
	/// reference them.
	/// </para>
	/// <para>
	/// Nothing here creates the group: a missing group is reported, as the builder does, rather than made with guessed
	/// schemas.
	/// </para>
	/// </remarks>
	public static class FactionAddressables
	{
		/// <summary>The group every faction template is in.</summary>
		public const string GroupName = Constants.SharedStaticLabel;

		/// <summary>The label every faction template carries: the one the client and server load all templates by.</summary>
		public const string Label = Constants.SharedStaticLabel;

		/// <summary>What a faction's address starts with (a race faction is named as its race, whose template has the bare name).</summary>
		public const string AddressPrefix = "Faction/";

		/// <summary>The address a faction of this name has.</summary>
		public static string AddressFor(string factionName)
		{
			return AddressPrefix + factionName;
		}

		/// <summary>The faction's name for an asset path: the file name, which is the asset's name.</summary>
		public static string NameOf(string assetPath)
		{
			return Path.GetFileNameWithoutExtension(assetPath);
		}

		/// <summary>
		/// Whether an asset at this path can hold an Addressables entry at all: not inside a <c>Resources</c> folder
		/// (Addressables deletes the entry of anything moved into one) nor an <c>Editor</c> folder (never in a build).
		/// </summary>
		public static bool IsPathAllowed(string assetPath, out string reason)
		{
			reason = null;
			if (string.IsNullOrEmpty(assetPath))
			{
				reason = "has no asset path";
				return false;
			}
			string[] segments = assetPath.Replace('\\', '/').Split('/');
			// The last segment is the file itself.
			for (int i = 0; i < segments.Length - 1; ++i)
			{
				if (string.Equals(segments[i], "Resources", StringComparison.OrdinalIgnoreCase))
				{
					reason = "is inside a Resources folder, where Addressables drops its entry (templates load through Addressables only)";
					return false;
				}
				if (string.Equals(segments[i], "Editor", StringComparison.OrdinalIgnoreCase))
				{
					reason = "is inside an Editor folder, which no build contains";
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// The Addressables settings and the faction group, without creating either (a project with no settings yet, or one
		/// still starting up, gets an error instead).
		/// </summary>
		public static bool TryGetGroup(out AddressableAssetSettings settings, out AddressableAssetGroup group, out string error)
		{
			group = null;
			settings = AddressableAssetSettingsDefaultObject.SettingsExists ? AddressableAssetSettingsDefaultObject.Settings : null;
			if (settings == null)
			{
				error = "Addressable Asset Settings not found.";
				return false;
			}
			group = settings.FindGroup(GroupName);
			if (group == null)
			{
				error = $"Addressables group '{GroupName}' not found.";
				return false;
			}
			error = null;
			return true;
		}

		/// <summary>What is wrong with the faction's Addressables entry (group, address, label), or null when it is right.</summary>
		public static string Problem(AddressableAssetSettings settings, string assetPath)
		{
			if (settings == null)
			{
				return "cannot be checked: Addressable Asset Settings not found";
			}
			if (!IsPathAllowed(assetPath, out string reason))
			{
				return reason;
			}
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			AddressableAssetEntry entry = string.IsNullOrEmpty(guid) ? null : settings.FindAssetEntry(guid);
			if (entry == null)
			{
				return "is not addressable, so it never loads";
			}
			var problems = new List<string>(3);
			string groupName = entry.parentGroup != null ? entry.parentGroup.Name : "(none)";
			if (!string.Equals(groupName, GroupName, StringComparison.Ordinal))
			{
				problems.Add($"is in group '{groupName}', not '{GroupName}'");
			}
			string address = AddressFor(NameOf(assetPath));
			if (!string.Equals(entry.address, address, StringComparison.Ordinal))
			{
				problems.Add($"has address '{entry.address}', not '{address}'");
			}
			if (entry.labels == null || !entry.labels.Contains(Label))
			{
				problems.Add($"lacks the '{Label}' label, so it is not loaded at boot");
			}
			return problems.Count == 0 ? null : string.Join("; ", problems);
		}

		/// <summary>
		/// Puts the faction's entry right: in the group, at its address, with the label. Leaves a right entry untouched.
		/// Raises no Addressables events and saves nothing: call <see cref="MarkDirty"/> once after a batch.
		/// </summary>
		/// <returns>What it changed, or null when the entry was already right (or it failed: see <paramref name="error"/>).</returns>
		public static string Ensure(AddressableAssetSettings settings, AddressableAssetGroup group, string assetPath, out string error)
		{
			error = null;
			if (settings == null || group == null)
			{
				error = "Addressable Asset Settings or the faction group not found";
				return null;
			}
			if (!IsPathAllowed(assetPath, out string reason))
			{
				error = reason;
				return null;
			}
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			if (string.IsNullOrEmpty(guid))
			{
				error = "has no GUID (not imported)";
				return null;
			}
			string name = NameOf(assetPath);
			string address = AddressFor(name);
			var changes = new List<string>(3);

			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			bool isNew = entry == null;
			if (entry == null || entry.parentGroup != group)
			{
				string from = entry != null && entry.parentGroup != null ? entry.parentGroup.Name : null;
				entry = settings.CreateOrMoveEntry(guid, group, false, false);
				if (entry == null)
				{
					error = $"could not be added to '{GroupName}'";
					return null;
				}
				changes.Add(from == null ? $"added to '{GroupName}' as '{address}'" : $"moved from '{from}' to '{GroupName}'");
			}
			if (!string.Equals(entry.address, address, StringComparison.Ordinal))
			{
				if (!isNew)
				{
					changes.Add($"address '{entry.address}' -> '{address}'");
				}
				entry.SetAddress(address, false);
			}
			if (entry.labels == null || !entry.labels.Contains(Label))
			{
				entry.SetLabel(Label, true, true, false);
				if (!isNew)
				{
					changes.Add($"label '{Label}' added");
				}
			}
			return changes.Count == 0 ? null : string.Join(", ", changes);
		}

		/// <summary>Marks the settings and groups changed once after a batch of <see cref="Ensure"/> calls (as the builder did).</summary>
		public static void MarkDirty(AddressableAssetSettings settings)
		{
			settings?.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true, true);
		}

		/// <summary>
		/// Registers every faction at the given paths: the batch entry point for the roster builder. Saves nothing (the caller
		/// saves its assets once at the end).
		/// </summary>
		/// <param name="assetPaths">The faction assets' paths.</param>
		/// <param name="changes">Filled with one line per faction whose entry changed; may be null.</param>
		/// <returns>The first error, or null when every faction is registered.</returns>
		public static string Register(IEnumerable<string> assetPaths, List<string> changes = null)
		{
			if (!TryGetGroup(out AddressableAssetSettings settings, out AddressableAssetGroup group, out string error))
			{
				return error;
			}
			bool any = false;
			string firstError = null;
			foreach (string path in assetPaths)
			{
				string change = Ensure(settings, group, path, out string failed);
				if (failed != null)
				{
					firstError ??= $"Could not register '{NameOf(path)}' in Addressables: it {failed}.";
					continue;
				}
				if (change != null)
				{
					any = true;
					changes?.Add($"{NameOf(path)}: {change}");
				}
			}
			if (any)
			{
				MarkDirty(settings);
			}
			return firstError;
		}

		/// <summary>The path of every faction template in the project (or under <paramref name="folders"/>).</summary>
		public static List<string> AllFactionPaths(params string[] folders)
		{
			string[] guids = folders != null && folders.Length > 0
				? AssetDatabase.FindAssets("t:" + nameof(FactionTemplate), folders)
				: AssetDatabase.FindAssets("t:" + nameof(FactionTemplate));
			var paths = new List<string>(guids.Length);
			var seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (string guid in guids)
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (!string.IsNullOrEmpty(path) && seen.Add(path) && IsFaction(path))
				{
					paths.Add(path);
				}
			}
			paths.Sort(StringComparer.Ordinal);
			return paths;
		}

		/// <summary>Whether the main asset at the path is a faction template (checked without loading it).</summary>
		public static bool IsFaction(string assetPath)
		{
			if (string.IsNullOrEmpty(assetPath) || !assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			Type type = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
			return type != null && typeof(FactionTemplate).IsAssignableFrom(type);
		}
	}
}
#endif
