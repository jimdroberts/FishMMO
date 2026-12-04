using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FishMMO.KCCPatch.Editor
{
	/// <summary>
	/// The editor side of FishMMO's KCC patch (<see cref="KccPatch"/>): sets KCC up from the user's Asset Store download,
	/// re-applies the patch when a pull brings a new one, and (maintainers) rebuilds the patch from the working copy.
	/// </summary>
	/// <remarks>
	/// This assembly references nothing, so it compiles while KCC is still missing. A project without KCC does not compile
	/// as a whole, though, and Unity may open it in Safe Mode, where no editor code runs: the FishMMO-Installer applies the
	/// same patch before Unity opens (Unity &amp; Build → Set up Kinematic Character Controller).
	/// </remarks>
	[InitializeOnLoad]
	internal static class KccPatcherEditor
	{
		private const string Menu = "FishMMO/Kinematic Character Controller/";
		private const string Title = "Kinematic Character Controller";
		/// <summary>Asked once per editor session, not on every domain reload.</summary>
		private const string AskedKey = "FishMMO.KCCPatch.Asked";

		static KccPatcherEditor()
		{
			if (!Application.isBatchMode)
			{
				EditorApplication.delayCall += CheckOnLoad;
			}
		}

		private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
		private static string InstallRoot => Path.Combine(ProjectRoot, KccPatch.InstallRoot);
		private static string PatchFile => Path.Combine(ProjectRoot, KccPatch.PatchPath);

		private static void CheckOnLoad()
		{
			if (SessionState.GetBool(AskedKey, false) || !TryLoadPatch(out KccPatchFile patch))
			{
				return;
			}
			switch (KccPatch.Check(patch, InstallRoot, out List<string> differing))
			{
				case KccStatus.Missing:
					SessionState.SetBool(AskedKey, true);
					if (EditorUtility.DisplayDialog(Title,
						"FishMMO needs the Kinematic Character Controller (free on the Unity Asset Store). Its licence does not let " +
						"FishMMO publish its source, so FishMMO builds its copy from your own download.\n\n" +
						$"Missing: {string.Join(", ", differing)}",
						"Set Up Now", "Later"))
					{
						SetUp();
					}
					break;
				case KccStatus.PatchUpdated:
					SessionState.SetBool(AskedKey, true);
					if (EditorUtility.DisplayDialog(Title,
						$"FishMMO's KCC patch has changed since it was applied here ({differing.Count} file(s) differ). Apply it now?",
						"Apply", "Later"))
					{
						SetUp();
					}
					break;
				case KccStatus.EditedLocally:
					SessionState.SetBool(AskedKey, true);
					Debug.LogWarning($"[KCC] {differing.Count} KCC file(s) differ from FishMMO's patch ({string.Join(", ", differing)}). " +
						$"If you changed KCC on purpose, run {Menu}Build Patch From Working Copy so the patch carries the change.");
					break;
			}
		}

		[MenuItem(Menu + "Set Up (Apply Patch)", priority = 0)]
		public static void SetUp()
		{
			if (!TryLoadPatch(out KccPatchFile patch))
			{
				return;
			}
			string source = ChooseSource(patch);
			if (source != null)
			{
				ApplyFrom(patch, source);
			}
		}

		[MenuItem(Menu + "Check", priority = 1)]
		public static void CheckMenu()
		{
			if (!TryLoadPatch(out KccPatchFile patch))
			{
				return;
			}
			KccStatus status = KccPatch.Check(patch, InstallRoot, out List<string> differing);
			string detail = status switch
			{
				KccStatus.UpToDate => "Every KCC file is what FishMMO's patch makes.",
				KccStatus.Missing => $"Missing: {string.Join(", ", differing)}. Run Set Up.",
				KccStatus.PatchUpdated => $"The patch changed since it was applied: {string.Join(", ", differing)}. Run Set Up.",
				_ => $"Changed here, not in the patch: {string.Join(", ", differing)}. Maintainers: Build Patch From Working Copy.",
			};
			EditorUtility.DisplayDialog(Title, $"{status}\n\n{detail}", "OK");
		}

		[MenuItem(Menu + "Open Asset Store Page", priority = 2)]
		public static void OpenStorePage() => Application.OpenURL(KccPatch.AssetStoreUrl);

		[MenuItem(Menu + "Build Patch From Working Copy (Maintainers)", priority = 20)]
		public static void BuildPatch()
		{
			string version = File.Exists(PatchFile) && TryLoadPatch(out KccPatchFile current) ? current.UpstreamVersion : KccPatch.UpstreamVersion;
			string source = ChooseSource(null);
			if (source == null)
			{
				return;
			}
			try
			{
				KccPatchFile patch = KccPatch.Build(KccSource.Open(source), InstallRoot, version);
				patch.Save(PatchFile);
				KccPatch.Apply(patch, KccSource.Open(source), InstallRoot);
				AssetDatabase.ImportAsset(KccPatch.PatchPath);
				Debug.Log($"[KCC] Patch rebuilt from the working copy against {source}: {patch.Entries.Count} files.");
				EditorUtility.DisplayDialog(Title, $"Patch rebuilt ({patch.Entries.Count} files). Commit {KccPatch.PatchPath}.", "OK");
			}
			catch (KccPatchException e)
			{
				EditorUtility.DisplayDialog(Title, e.Message, "OK");
			}
		}

		/// <summary>
		/// Batch mode: <c>-executeMethod FishMMO.KCCPatch.Editor.KccPatcherEditor.ApplyFromCommandLine [-kccPackage path]</c>.
		/// Re-applies the patch in a project that already compiles; a project without KCC must be set up with the installer.
		/// </summary>
		public static void ApplyFromCommandLine()
		{
			int code = 1;
			try
			{
				KccPatchFile patch = KccPatchFile.Load(PatchFile);
				string source = CommandLineValue("-kccPackage") ?? FirstSource();
				if (source == null)
				{
					Debug.LogError($"[KCC] No Kinematic Character Controller package found; pass -kccPackage <path to '{KccPatch.PackageFileName}'>.");
				}
				else
				{
					ApplyResult result = KccPatch.Apply(patch, KccSource.Open(source), InstallRoot);
					Debug.Log($"[KCC] Applied from {source}: {result.Written.Count} written, {result.Unchanged.Count} unchanged.");
					code = 0;
				}
			}
			catch (Exception e)
			{
				Debug.LogError($"[KCC] {e.Message}");
			}
			EditorApplication.Exit(code);
		}

		private static void ApplyFrom(KccPatchFile patch, string path)
		{
			try
			{
				// Read everything first: the source may be the imported folder the patch is written into.
				KccSource source = KccSource.Open(path);
				ApplyResult result = KccPatch.Apply(patch, source, InstallRoot);
				AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
				Debug.Log($"[KCC] Set up from {source.Description}: {result.Written.Count} written, {result.Unchanged.Count} unchanged, " +
					$"{result.Removed.Count} sample file(s) removed.");
			}
			catch (KccPatchException e)
			{
				EditorUtility.DisplayDialog(Title, e.Message, "OK");
			}
		}

		/// <summary>A found package (asking which, when there are several), or one the user picks; null to stop.</summary>
		private static string ChooseSource(KccPatchFile patch)
		{
			string found = FirstSource();
			if (found != null)
			{
				return found;
			}
			int choice = EditorUtility.DisplayDialogComplex(Title,
				"Kinematic Character Controller was not found in the Asset Store download cache.\n\n" +
				"Add it to your assets on the Asset Store (free), then in Window > Package Manager > My Assets select it and " +
				"press Download (importing is not needed). Then run Set Up again, or choose the .unitypackage yourself." +
				(patch != null ? $"\n\nThe patch needs version {patch.UpstreamVersion}." : ""),
				"Choose Package File...", "Cancel", "Open Asset Store Page");
			if (choice == 2)
			{
				OpenStorePage();
				return null;
			}
			if (choice != 0)
			{
				return null;
			}
			string picked = EditorUtility.OpenFilePanel("Kinematic Character Controller package", "", "unitypackage");
			return string.IsNullOrEmpty(picked) ? null : picked;
		}

		private static string FirstSource()
		{
			List<string> sources = KccPatch.FindSources(ProjectRoot);
			return sources.Count > 0 ? sources[0] : null;
		}

		private static bool TryLoadPatch(out KccPatchFile patch)
		{
			patch = null;
			if (!File.Exists(PatchFile))
			{
				Debug.LogError($"[KCC] {KccPatch.PatchPath} is missing.");
				return false;
			}
			try
			{
				patch = KccPatchFile.Load(PatchFile);
				return true;
			}
			catch (KccPatchException e)
			{
				Debug.LogError($"[KCC] {e.Message}");
				return false;
			}
		}

		private static string CommandLineValue(string name)
		{
			string[] args = Environment.GetCommandLineArgs();
			for (int i = 0; i < args.Length - 1; ++i)
			{
				if (args[i] == name)
				{
					return args[i + 1];
				}
			}
			return null;
		}
	}
}
