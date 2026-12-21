#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Nucleus.Integrations.Unity.Editor;
using Nucleus.Integrations.Unity.Scenes;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Keeps the network scene manifest and the networked prefab collection at FishMMO's own paths as Addressables
	/// (<see cref="NetworkContent"/>), and fails a build that would ship anything from a runtime <c>Resources</c> folder.
	/// </summary>
	/// <remarks>
	/// FishMMO loads no content from <c>Resources</c>. Whenever either asset turns up under <c>Assets/Resources</c> (the editor's
	/// default place for them), <see cref="Apply"/> moves it to its <see cref="NetworkContent"/> path, keeping its GUID and every
	/// id in it, deletes the emptied folder, and makes it an entry of <see cref="GroupName"/>. Addressables changes are made
	/// without their modification events, so they do not set off another rebuild of the manifest.
	/// </remarks>
	public static class NetworkContentSetup
	{
		/// <summary>The editor's default folder for both assets.</summary>
		public const string NucleusResourcesFolder = "Assets/Resources";

		/// <summary>The scene manifest's default path.</summary>
		public const string NucleusManifestPath = NucleusResourcesFolder + "/NetworkSceneManifest.asset";

		/// <summary>The prefab collection's default path.</summary>
		public const string NucleusCollectionPath = NucleusResourcesFolder + "/NetworkPrefabCollection.asset";

		/// <summary>The Addressables group both assets are entries of: shipped by the client and the server, loaded on demand.</summary>
		public const string GroupName = "Shared_Dynamic";

		/// <summary>
		/// Moves both assets out of <c>Resources</c> when they are there, and makes sure each is an entry of
		/// <see cref="GroupName"/> under its <see cref="NetworkContent"/> address. Changes nothing when all is already right.
		/// </summary>
		/// <returns>The problems that remain, empty when the content is ready.</returns>
		public static List<string> Apply()
		{
			List<string> problems = new List<string>();
			MoveOut(NucleusManifestPath, NetworkContent.SceneManifestPath, problems);
			MoveOut(NucleusCollectionPath, NetworkContent.PrefabCollectionPath, problems);
			DeleteIfEmpty(NucleusResourcesFolder);

			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null)
			{
				problems.Add("The project has no Addressables settings.");
				return problems;
			}
			AddressableAssetGroup group = settings.FindGroup(GroupName);
			if (group == null)
			{
				problems.Add($"The Addressables group {GroupName} is missing.");
				return problems;
			}

			bool isChanged = EnsureEntry(settings, group, NetworkContent.SceneManifestPath, NetworkContent.SceneManifestAddress, problems);
			isChanged |= EnsureEntry(settings, group, NetworkContent.PrefabCollectionPath, NetworkContent.PrefabCollectionAddress, problems);
			if (isChanged)
			{
				EditorUtility.SetDirty(group);
				EditorUtility.SetDirty(settings);
				AssetDatabase.SaveAssets();
				Debug.Log($"[NetworkContent] the scene manifest and the prefab collection are entries of {GroupName}.");
			}
			return problems;
		}

		/// <summary>
		/// Rebuilds the prefab collection and the scene manifest, puts both in place as Addressables and checks them. Called before
		/// every Addressables content build, so the bundles carry the ids the player build will use.
		/// </summary>
		/// <exception cref="BuildFailedException">The content is not ready, or a runtime <c>Resources</c> folder holds files.</exception>
		public static void PrepareForContentBuild()
		{
			ExcludeEngineFolderFromPrefabCollection();
			NetworkPrefabCollectionBuilder.Rebuild();
			NetworkSceneManifestBuilder.Rebuild();
			List<string> problems = Apply();
			if (AssetDatabase.LoadAssetAtPath<NetworkPrefabCollection>(NetworkContent.PrefabCollectionPath) is NetworkPrefabCollection collection)
			{
				foreach (GameObject prefab in collection.Prefabs)
				{
					string path = prefab != null ? AssetDatabase.GetAssetPath(prefab) : null;
					if (path != null && path.StartsWith(EngineFolder + "/"))
					{
						problems.Add($"{path} (an engine sample) is in the network prefab collection. Restart the editor so the folder exclusion is read, then build again.");
					}
				}
			}
			ThrowIfNotReady(problems);
		}

		/// <summary>The networking engine's install folder, whose sample prefabs never ship.</summary>
		public const string EngineFolder = "Assets/Nucleus";

		/// <summary>The project setting that lists folders left out of the network prefab collection.</summary>
		private const string PrefabCollectionSettingsPath = "ProjectSettings/NucleusPrefabCollectionSettings.asset";

		/// <summary>
		/// Lists <see cref="EngineFolder"/> as excluded from the network prefab collection. The folder is installed by each developer
		/// and is not in the repository, so its GUID differs between machines and the setting is written from this machine's GUID.
		/// The editor reads the setting once per session; a change made here is in force from the next editor start.
		/// </summary>
		private static void ExcludeEngineFolderFromPrefabCollection()
		{
			string folderGuid = AssetDatabase.AssetPathToGUID(EngineFolder);
			string scriptGuid = AssetDatabase.AssetPathToGUID("Assets/Nucleus/Integrations/Unity/Editor/NetworkPrefabCollectionSettings.cs");
			if (string.IsNullOrEmpty(folderGuid) || string.IsNullOrEmpty(scriptGuid))
			{
				return;
			}
			if (File.Exists(PrefabCollectionSettingsPath) && File.ReadAllText(PrefabCollectionSettingsPath).Contains(folderGuid))
			{
				return;
			}
			File.WriteAllText(PrefabCollectionSettingsPath,
				"%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &1\nMonoBehaviour:\n  m_ObjectHideFlags: 61\n" +
				"  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n" +
				"  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n" +
				$"  m_Script: {{fileID: 11500000, guid: {scriptGuid}, type: 3}}\n  m_Name: \n  m_EditorClassIdentifier: \n" +
				$"  _excludedFolders:\n  - {{fileID: 102900000, guid: {folderGuid}, type: 3}}\n");
			Debug.Log($"[NetworkContent] {EngineFolder} is now left out of the network prefab collection (from the next editor start).");
		}

		/// <summary>
		/// Adds the runtime <c>Resources</c> files and empty network content to <paramref name="problems"/>, and fails the build when
		/// there are any.
		/// </summary>
		public static void ThrowIfNotReady(List<string> problems)
		{
			foreach (string file in FindRuntimeResources())
			{
				problems.Add($"{file} is in a runtime Resources folder and would ship in the player; FishMMO loads content through Addressables only.");
			}
			if (AssetDatabase.LoadAssetAtPath<NetworkSceneManifest>(NetworkContent.SceneManifestPath) is NetworkSceneManifest manifest && manifest.Entries.Count == 0)
			{
				problems.Add($"{NetworkContent.SceneManifestPath} maps no scenes.");
			}
			if (AssetDatabase.LoadAssetAtPath<NetworkPrefabCollection>(NetworkContent.PrefabCollectionPath) is NetworkPrefabCollection collection && collection.Prefabs.Count == 0)
			{
				problems.Add($"{NetworkContent.PrefabCollectionPath} lists no prefabs.");
			}
			if (problems.Count > 0)
			{
				throw new BuildFailedException("Network content is not ready:\n- " + string.Join("\n- ", problems));
			}
		}

		/// <summary>
		/// Every file in a runtime <c>Resources</c> folder under Assets. Folders under an <c>Editor</c> folder never ship and are
		/// left out.
		/// </summary>
		public static List<string> FindRuntimeResources()
		{
			List<string> files = new List<string>();
			foreach (string directory in Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories))
			{
				string folder = directory.Replace('\\', '/');
				if (folder.Contains("/Editor/"))
				{
					continue;
				}
				foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
				{
					if (!file.EndsWith(".meta"))
					{
						files.Add(file.Replace('\\', '/'));
					}
				}
			}
			return files;
		}

		/// <summary>
		/// Moves one asset from its default path to FishMMO's, keeping its GUID.
		/// </summary>
		private static void MoveOut(string from, string to, List<string> problems)
		{
			if (AssetDatabase.LoadMainAssetAtPath(from) == null)
			{
				return;
			}
			if (AssetDatabase.LoadMainAssetAtPath(to) != null)
			{
				problems.Add($"{from} and {to} both exist. Keep the one whose ids the live builds shipped (normally {to}) and delete the other.");
				return;
			}
			string folder = Path.GetDirectoryName(to).Replace('\\', '/');
			EnsureFolder(folder);
			string error = AssetDatabase.MoveAsset(from, to);
			if (!string.IsNullOrEmpty(error))
			{
				problems.Add($"{from} could not be moved to {to}: {error}");
				return;
			}
			Debug.Log($"[NetworkContent] moved {from} out of Resources to {to}.");
		}

		/// <summary>
		/// Adds or moves an asset's entry into the group under its address, without the modification event.
		/// </summary>
		/// <returns>True when anything changed.</returns>
		private static bool EnsureEntry(AddressableAssetSettings settings, AddressableAssetGroup group, string assetPath, string address, List<string> problems)
		{
			string guid = AssetDatabase.AssetPathToGUID(assetPath);
			if (string.IsNullOrEmpty(guid) || AssetDatabase.LoadMainAssetAtPath(assetPath) == null)
			{
				problems.Add($"{assetPath} is missing. Rebuild the network prefab collection and scene manifest (Tools > Nucleus, Build tab), then build again (the build moves them into place).");
				return false;
			}

			bool isChanged = false;
			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			if (entry == null || entry.parentGroup != group)
			{
				entry = settings.CreateOrMoveEntry(guid, group, readOnly: false, postEvent: false);
				isChanged = true;
			}
			if (entry.address != address)
			{
				entry.SetAddress(address, postEvent: false);
				isChanged = true;
			}
			return isChanged;
		}

		/// <summary>Creates a folder and its parents in the AssetDatabase.</summary>
		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}

		/// <summary>Deletes a folder (and its meta) that holds nothing.</summary>
		private static void DeleteIfEmpty(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder) && Directory.GetFileSystemEntries(folder).Length == 0)
			{
				AssetDatabase.DeleteAsset(folder);
			}
		}
	}

	/// <summary>
	/// Moves either asset out of <c>Resources</c> as soon as it appears there, so the editor's own play sessions load it from
	/// Addressables too.
	/// </summary>
	internal sealed class NetworkContentPostprocessor : AssetPostprocessor
	{
		private static bool isQueued;

		private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
		{
			if (isQueued || (!Lists(importedAssets) && !Lists(movedAssets)))
			{
				return;
			}
			isQueued = true;
			EditorApplication.delayCall += () =>
			{
				isQueued = false;
				if (BuildPipeline.isBuildingPlayer)
				{
					return;
				}
				foreach (string problem in NetworkContentSetup.Apply())
				{
					Debug.LogError($"[NetworkContent] {problem}");
				}
			};
		}

		private static bool Lists(string[] paths)
		{
			foreach (string path in paths)
			{
				if (path == NetworkContentSetup.NucleusManifestPath || path == NetworkContentSetup.NucleusCollectionPath)
				{
					return true;
				}
			}
			return false;
		}
	}

	/// <summary>
	/// Runs late in the player build's pre-build passes: puts the network content in place again and fails the build on any
	/// runtime <c>Resources</c> file or missing network content.
	/// </summary>
	internal sealed class NetworkContentBuildCheck : IPreprocessBuildWithReport
	{
		public int callbackOrder => 100;

		public void OnPreprocessBuild(BuildReport report)
		{
			NetworkContentSetup.ThrowIfNotReady(NetworkContentSetup.Apply());
		}
	}
}
#endif
