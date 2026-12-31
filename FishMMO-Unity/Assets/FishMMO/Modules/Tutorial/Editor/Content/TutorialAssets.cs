#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Client;
using FishMMO.Shared;

namespace FishMMO.Tutorials
{
	/// <summary>What every tutorial's content is made with: assets written in place, so that made again they stay the same asset.</summary>
	public static class TutorialAssets
	{
		public const string Root = "Assets/FishMMO/Modules/Tutorial";
		public const string TemplateFolder = Root + "/Templates";
		public const string SharedGroup = "Shared_Static_Permanent", ServerGroup = "Server_Static_Permanent", ClientGroup = "Client_Dynamic", SharedDynamicGroup = "Shared_Dynamic";

		/// <summary>Loads what must be there.</summary>
		public static T Need<T>(string path) where T : UnityEngine.Object
		{
			T found = AssetDatabase.LoadAssetAtPath<T>(path);
			if (found == null)
			{
				throw new FileNotFoundException($"The tutorial needs a {typeof(T).Name} at '{path}'.");
			}
			return found;
		}

		/// <summary>The asset at a path, made if it is not there, then filled by <paramref name="fill"/>.</summary>
		public static T Write<T>(string folder, string name, Action<T> fill) where T : ScriptableObject => Write(folder, name, typeof(T), fill);

		private static T Write<T>(string folder, string name, Type kind, Action<T> fill) where T : ScriptableObject
		{
			Folder(folder);
			string path = $"{folder}/{name}.asset";
			T asset = AssetDatabase.LoadAssetAtPath<T>(path);
			if (asset == null)
			{
				asset = (T)ScriptableObject.CreateInstance(kind);
				asset.name = name;
				AssetDatabase.CreateAsset(asset, path);
			}
			fill(asset);
			EditorUtility.SetDirty(asset);
			return asset;
		}

		/// <summary>As <see cref="Write{T}"/>, beginning as a copy of another asset; only its picture stays its own.</summary>
		public static T Copy<T>(T from, string folder, string name, Action<T> fill) where T : ScriptableObject
		{
			return Write<T>(folder, name, from.GetType(), made =>
			{
				string picture = Picture(made)?.stringValue;
				EditorUtility.CopySerialized(from, made);
				made.name = name;
				if (!string.IsNullOrEmpty(picture))
				{
					SerializedProperty copied = Picture(made);
					copied.stringValue = picture;
					copied.serializedObject.ApplyModifiedPropertiesWithoutUndo();
				}
				fill(made);
			});
		}

		/// <summary>Which picture an item or ability shows, or null for what has none. Its own, once it has one, outlives a rebuild.</summary>
		private static SerializedProperty Picture(UnityEngine.Object asset) => new SerializedObject(asset).FindProperty("icon.m_AssetGUID");

		public static void Folder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
			Folder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}

		/// <summary>Enters an asset in an Addressables group under its own name.</summary>
		public static void Register(UnityEngine.Object asset, string groupName, string label = null, string address = null)
		{
			string path = AssetDatabase.GetAssetPath(asset);
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			AddressableAssetGroup group = settings.FindGroup(groupName) ?? throw new InvalidOperationException($"No Addressables group '{groupName}'.");
			AddressableAssetEntry entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), group, false, false);
			entry.address = address ?? Path.GetFileNameWithoutExtension(path);
			entry.SetLabel(label ?? groupName, true, true, false);
			EditorUtility.SetDirty(group);
		}

		/// <summary>A window's prefab: its document, its control, its Addressables entry.</summary>
		public static void Window<T>(string name, bool releasesCursor) where T : UITKControl
		{
			string folder = Root + "/Client";
			string path = $"{folder}/{name}.prefab";
			bool exists = File.Exists(path);
			GameObject window = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
			try
			{
				window.name = name;
				window.layer = 5;
				UIDocument document = window.GetComponent<UIDocument>();
				if (document == null)
				{
					document = window.AddComponent<UIDocument>();
				}
				document.panelSettings = Need<PanelSettings>(AssetDatabase.GUIDToAssetPath("b4f97f2eb547b52149cd75073347f1af"));
				document.visualTreeAsset = Need<VisualTreeAsset>($"{folder}/{name}.uxml");
				T control = window.GetComponent<T>();
				if (control == null)
				{
					control = window.AddComponent<T>();
				}
				control.Document = document;
				control.StartOpen = false;
				control.IsAlwaysOpen = false;
				control.CloseOnQuitToMenu = true;
				control.ReleasesCursor = releasesCursor;
				control.CloseOnEscape = false;
				GameObject saved = PrefabUtility.SaveAsPrefabAsset(window, path);
				Register(saved, ClientGroup, "ClientWorldGUI_Panels");
			}
			finally
			{
				if (exists)
				{
					PrefabUtility.UnloadPrefabContents(window);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(window);
				}
			}
		}
	}
}
#endif
