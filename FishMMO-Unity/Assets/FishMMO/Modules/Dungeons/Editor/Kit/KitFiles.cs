#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where the kits' meshes, textures, materials and prefabs are kept, and how they get there. They lie with the generated
	/// biome art and follow its rules (<see cref="ProceduralArtPayload"/>): none of it is committed, every file's GUID comes
	/// from its path, and what is missing is made again when it is first used or built, so the kits that are committed find it on any machine.
	/// </summary>
	internal sealed class KitFiles
	{
		public const string Root = ProceduralArtCatalogue.Root + "/Dungeons";
		public const string Pieces = Root + "/Pieces", Furniture = Root + "/Furniture", Textures = Root + "/Textures", Materials = Root + "/Materials", Own = Root + "/Own";
		private const string RecordPath = Root + "/Record.json";

		[Serializable]
		private sealed class Record
		{
			public List<string> what = new List<string>(), prints = new List<string>();
		}

		private readonly Dictionary<string, string> record = new Dictionary<string, string>(StringComparer.Ordinal);
		private readonly List<(Object made, string path, long id)> waiting = new List<(Object, string, long)>();
		private readonly List<(GameObject root, string path)> prefabs = new List<(GameObject, string)>();
		private readonly List<(Component on, string path)> meshes = new List<(Component, string)>();
		public readonly List<string> Problems = new List<string>();

		public KitFiles()
		{
			if (!File.Exists(RecordPath))
			{
				return;
			}
			Record read = JsonUtility.FromJson<Record>(File.ReadAllText(RecordPath));
			for (int i = 0; read != null && i < read.what.Count && i < read.prints.Count; i++)
			{
				record[read.what[i]] = read.prints[i];
			}
		}

		/// <summary>Whether some files were last made from the same as now. That they are still there is for the caller to see to.</summary>
		public bool Same(string what, string print) => record.TryGetValue(what, out string known) && known == print;

		/// <summary>Whether some files were ever made here.</summary>
		public bool Knows(string what) => record.ContainsKey(what);

		/// <summary>Remembers what some files were made from: call it once they are written.</summary>
		public void Made(string what, string print) => record[what] = print;

		public void Forget(string what) => record.Remove(what);

		public void SaveRecord()
		{
			var written = new Record();
			foreach (KeyValuePair<string, string> pair in new SortedDictionary<string, string>(record, StringComparer.Ordinal))
			{
				written.what.Add(pair.Key);
				written.prints.Add(pair.Value);
			}
			if (ProceduralArtPayload.WriteBytes(RecordPath, Encoding.UTF8.GetBytes(JsonUtility.ToJson(written, true)), Problems))
			{
				AssetDatabase.ImportAsset(RecordPath, ImportAssetOptions.ForceSynchronousImport);
			}
		}

		// ── Meshes and materials ──────────────────────────────────────

		/// <summary>Will write a material to a path with the next <see cref="Flush"/>, which uses it up.</summary>
		public void Add(Material made, string path) => waiting.Add((made, path, ProceduralArtPayload.MaterialFileId));

		/// <summary>The same for a mesh, which a filter or a collider of a prefab to be saved shows.</summary>
		public void Add(Mesh made, string path, Component on)
		{
			waiting.Add((made, path, ProceduralArtPayload.MeshFileId));
			meshes.Add((on, path));
		}

		/// <summary>Will save a prefab with the next <see cref="Flush"/>, which destroys the object.</summary>
		public void Add(GameObject root, string path) => prefabs.Add((root, path));

		/// <summary>
		/// Writes what is waiting. Unity numbers every new asset at random, so each is saved to a staging folder and its bytes
		/// are put in place under the number its path gives it; one whose bytes are as before is left alone.
		/// </summary>
		public void Flush()
		{
			if (waiting.Count == 0 && prefabs.Count == 0)
			{
				return;
			}
			var staged = new List<string>();
			var folders = new List<string>();
			try
			{
				foreach ((Object _, string path, long _) in waiting)
				{
					string folder = Path.GetDirectoryName(path).Replace('\\', '/');
					int at = folders.IndexOf(folder);
					if (at < 0)
					{
						at = folders.Count;
						folders.Add(folder);
						WorldEditorAssets.EnsureFolder(folder);
						WorldEditorAssets.EnsureFolder($"{ProceduralArtPayload.StagingFolder}/{at}");
					}
					staged.Add($"{ProceduralArtPayload.StagingFolder}/{at}/{Path.GetFileName(path)}");
				}
				Batch(() =>
				{
					for (int i = 0; i < waiting.Count; i++)
					{
						AssetDatabase.CreateAsset(waiting[i].made, staged[i]);
						AssetDatabase.SaveAssetIfDirty(waiting[i].made);
					}
				});
				var changed = new List<string>();
				for (int i = 0; i < waiting.Count; i++)
				{
					(Object made, string path, long id) = waiting[i];
					if (!File.Exists(staged[i]) && made != null && !EditorUtility.IsPersistent(made))
					{
						AssetDatabase.CreateAsset(made, staged[i]);
					}
					if (!File.Exists(staged[i]))
					{
						Problems.Add($"{path}: Unity did not save it.");
						continue;
					}
					long written = ProceduralArtPayload.MainFileIdOf(staged[i]);
					if (written != 0 && written != id)
					{
						Problems.Add($"{path}: Unity numbered it {written}, not {id}; kits made on another machine would not find it.");
						id = written;
					}
					if (ProceduralArtPayload.WriteFile(path, File.ReadAllBytes(staged[i]), guid => ProceduralArtPayload.MetaText(guid, id), Problems))
					{
						changed.Add(path);
					}
				}
				Batch(() =>
				{
					foreach (string path in changed)
					{
						AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
					}
				});
				foreach ((Component on, string path) in meshes)
				{
					Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
					if (on is MeshFilter filter)
					{
						filter.sharedMesh = mesh;
					}
					else
					{
						((MeshCollider)on).sharedMesh = mesh;
					}
				}
				foreach ((GameObject root, string path) in prefabs)
				{
					WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
					ProceduralArtPayload.SavePrefab(root, path, Problems);
				}
			}
			finally
			{
				foreach ((GameObject root, string _) in prefabs)
				{
					Object.DestroyImmediate(root);
				}
				waiting.Clear();
				meshes.Clear();
				prefabs.Clear();
				ProceduralArtPayload.ClearStaging();
			}
		}

		private static void Batch(Action work)
		{
			AssetDatabase.StartAssetEditing();
			try
			{
				work();
			}
			finally
			{
				AssetDatabase.StopAssetEditing();
			}
		}
	}
}
#endif
