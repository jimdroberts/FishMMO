using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// Where the kits' textures, materials, meshes and prefabs lie, and how they get there. They lie with the generated biome
	/// art and follow its rules (<see cref="ProceduralArtPayload"/>): none of it is committed, every file's GUID comes from its
	/// path, and what is missing is made again on the machine that needs it. The kits themselves are small, are committed, and
	/// find their parts anywhere by those GUIDs.
	/// </summary>
	internal sealed class StructureFiles
	{
		public const string Root = ProceduralArtCatalogue.Root + "/Structures";
		public const string Textures = Root + "/Textures", Materials = Root + "/Materials", Meshes = Root + "/Meshes", Prefabs = Root + "/Prefabs";
		public const string RecordPath = Root + "/Record.json";
		private const string Staging = ProceduralArtPayload.StagingFolder + "/Structures";

		[Serializable]
		private sealed class Record
		{
			public List<string> what = new List<string>(), prints = new List<string>();
		}

		private readonly SortedDictionary<string, string> record = new SortedDictionary<string, string>(StringComparer.Ordinal);
		private readonly HashSet<string> imports = new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> folders = new HashSet<string>(StringComparer.Ordinal);
		public readonly List<string> Problems = new List<string>();

		public StructureFiles()
		{
			if (!File.Exists(RecordPath)) return;
			Record read = null;
			try
			{
				read = JsonUtility.FromJson<Record>(File.ReadAllText(RecordPath));
			}
			catch (ArgumentException)
			{
				// Cut short by a crash: everything is looked at again.
			}
			for (int i = 0; read != null && i < read.what.Count && i < read.prints.Count; i++) record[read.what[i]] = read.prints[i];
		}

		// ── What was made from what ──

		/// <summary>Whether something was last made from the same as now.</summary>
		public bool Same(string what, string print) => record.TryGetValue(what, out string known) && known == print;

		/// <summary>Remembers what something was made from: call it once it is written.</summary>
		public void Made(string what, string print) => record[what] = print;

		public void Forget(string what) => record.Remove(what);

		/// <summary>Everything remembered whose name starts so.</summary>
		public List<string> Known(string start)
		{
			var known = new List<string>();
			foreach (string what in record.Keys)
			{
				if (what.StartsWith(start, StringComparison.Ordinal)) known.Add(what);
			}
			return known;
		}

		public void SaveRecord()
		{
			var written = new Record();
			foreach (KeyValuePair<string, string> pair in record)
			{
				written.what.Add(pair.Key);
				written.prints.Add(pair.Value);
			}
			if (ProceduralArtPayload.WriteBytes(RecordPath, Encoding.UTF8.GetBytes(JsonUtility.ToJson(written, true)), Problems)) AssetDatabase.ImportAsset(RecordPath, ImportAssetOptions.ForceUpdate);
		}

		/// <summary>How many files there are, the record left out: one that was deleted is missed.</summary>
		public static int Count()
		{
			int count = 0;
			if (!Directory.Exists(Root)) return count;
			foreach (string path in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
			{
				if (!path.EndsWith(".meta", StringComparison.Ordinal) && !path.EndsWith("Record.json", StringComparison.Ordinal)) count++;
			}
			return count;
		}

		// ── Writing ──

		public void Folder(string path)
		{
			if (folders.Add(path)) WorldEditorAssets.EnsureFolder(path);
		}

		/// <summary>Writes a file when its bytes are not there yet, and has it imported with the next <see cref="Import"/>.</summary>
		/// <param name="settings">True to write its import settings anew as well.</param>
		public bool Write(string path, byte[] bytes, Func<string, string> meta, bool settings = false)
		{
			bool changed = ProceduralArtPayload.WriteFile(path, bytes, meta, Problems);
			if (settings && ProceduralArtPayload.HasExpectedGuid(path))
			{
				File.WriteAllText(path + ".meta", meta(ProceduralArtPayload.GuidFor(path)));
				changed = true;
			}
			if (changed) imports.Add(path);
			return changed;
		}

		/// <summary>Imports what was written, all of it in one go.</summary>
		public void Import()
		{
			if (imports.Count == 0) return;
			Batch(() =>
			{
				foreach (string path in imports) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
			});
			imports.Clear();
		}

		/// <summary>
		/// Saves new assets, each with everything that goes into its file. Unity numbers a new asset at random, so each is saved
		/// to a staging folder first and its bytes are then put in place under the number its path gives it.
		/// </summary>
		/// <param name="save">Creates the asset of an index at the path it is given.</param>
		/// <param name="ready">Told the index of each that is in place, before the import.</param>
		/// <param name="together">False for files that hold several assets: a batch has not made the first yet when the next is added to it.</param>
		public void Stage(IReadOnlyList<string> paths, Action<int, string> save, Func<string, string> meta, Action<int> ready = null, bool together = true)
		{
			if (paths.Count == 0) return;
			// What an interrupted run left behind.
			ProceduralArtPayload.ClearStaging();
			var staged = new string[paths.Count];
			var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < paths.Count; i++)
			{
				string folder = Path.GetDirectoryName(paths[i]).Replace('\\', '/');
				if (!numbers.TryGetValue(folder, out int number))
				{
					numbers.Add(folder, number = numbers.Count);
					Folder(folder);
					WorldEditorAssets.EnsureFolder($"{Staging}/{number}");
				}
				staged[i] = $"{Staging}/{number}/{Path.GetFileName(paths[i])}";
			}
			Exception first = null;
			if (together) Batch(() =>
			{
				for (int i = 0; i < paths.Count; i++)
				{
					try
					{
						save(i, staged[i]);
					}
					catch (Exception problem)
					{
						// Some saves are refused inside a batch: it is tried again by itself below.
						first = first ?? problem;
					}
				}
			});
			for (int i = 0; i < paths.Count; i++)
			{
				if (!File.Exists(staged[i])) save(i, staged[i]);
				if (!File.Exists(staged[i]))
				{
					Problems.Add($"{paths[i]}: Unity did not save it. {first?.Message}");
					continue;
				}
				byte[] bytes = File.ReadAllBytes(staged[i]);
				if (paths[i].EndsWith(".prefab", StringComparison.Ordinal))
				{
					// The kits name a prefab by the number of its root: that has to be the same everywhere too.
					if (!ProceduralArtFileIds.TryRewrite(paths[i], Encoding.UTF8.GetString(bytes), out string rewritten, out _, out string error))
					{
						Problems.Add($"{paths[i]}: {error}.");
						continue;
					}
					bytes = Encoding.UTF8.GetBytes(rewritten);
				}
				Write(paths[i], bytes, meta);
				ready?.Invoke(i);
			}
			// The staged files go in the same batch the finished ones are imported in.
			Batch(() =>
			{
				foreach (string path in imports) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
				AssetDatabase.DeleteAsset(Staging);
			});
			imports.Clear();
			ProceduralArtPayload.ClearStaging();
		}

		public static void Batch(Action work)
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
