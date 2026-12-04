using FishMMO.KCCPatch;
using FishMMO.Logging;

namespace FishMMO.Installer
{
	/// <summary>
	/// Sets up FishMMO's copy of the Kinematic Character Controller from the user's own Asset Store download, with the
	/// same patch engine the Unity editor uses (linked from FishMMO-Unity). Runs before Unity opens the project: without
	/// KCC the project does not compile.
	/// </summary>
	public static class KccPatchInstaller
	{
		private const string Tag = "FishMMOInstaller";

		/// <summary>Environment variable naming the package (or an imported KCC folder) to read, instead of searching.</summary>
		public const string PackageVariable = "FISHMMO_KCC_PACKAGE";

		/// <summary>Applies the patch when the files are missing or older than it; true when KCC is in place afterwards.</summary>
		public static async Task<bool> SetUpAsync(bool interactive)
		{
			string project = InstallationConstants.FishMMOUnityProjectPath;
			string patchPath = Path.Combine(project, KccPatch.PatchPath);
			if (!File.Exists(patchPath))
			{
				await Log.Warning(Tag, $"The KCC patch was not found at '{patchPath}'. Is the FishMMO-Unity project checked out?");
				return false;
			}
			try
			{
				KccPatchFile patch = KccPatchFile.Load(patchPath);
				string installRoot = Path.Combine(project, KccPatch.InstallRoot);
				KccStatus status = KccPatch.Check(patch, installRoot, out List<string> differing);
				if (status == KccStatus.UpToDate)
				{
					await Log.Info(Tag, "Kinematic Character Controller is set up and matches FishMMO's patch.");
					return true;
				}
				if (status == KccStatus.EditedLocally)
				{
					await Log.Warning(Tag,
						$"KCC files were changed in this project and the patch does not hold the change ({string.Join(", ", differing)}). " +
						"Nothing was overwritten. Maintainers: run FishMMO > Kinematic Character Controller > Build Patch From Working Copy " +
						"in Unity. To discard the change instead, delete those files and run this again.");
					return false;
				}

				string? source = ChooseSource(project, patch, interactive);
				if (source == null)
				{
					await Log.Warning(Tag, Instructions(patch));
					return false;
				}

				// Read everything first: the source may be the imported folder the patch is written into.
				KccSource original = KccSource.Open(source);
				ApplyResult result = KccPatch.Apply(patch, original, installRoot);
				await Log.Info(Tag, $"Kinematic Character Controller set up in {KccPatch.InstallRoot} from {original.Description}: " +
					$"{result.Written.Count} file(s) written, {result.Unchanged.Count} unchanged, {result.Removed.Count} sample file(s) removed " +
					"(they do not compile against FishMMO's changes).");
				return true;
			}
			catch (KccPatchException e)
			{
				await Log.Warning(Tag, e.Message);
				return false;
			}
		}

		private static string? ChooseSource(string project, KccPatchFile patch, bool interactive)
		{
			string? named = Environment.GetEnvironmentVariable(PackageVariable);
			if (!string.IsNullOrWhiteSpace(named))
			{
				return named;
			}
			List<string> found = KccPatch.FindSources(project);
			if (found.Count > 0)
			{
				return found[0];
			}
			if (!interactive)
			{
				return null;
			}
			Console.WriteLine(Instructions(patch));
			Console.Write($"Path to '{KccPatch.PackageFileName}' (empty to stop): ");
			string? typed = Console.ReadLine()?.Trim().Trim('"');
			return string.IsNullOrEmpty(typed) ? null : typed;
		}

		private static string Instructions(KccPatchFile patch) =>
			$"FishMMO needs the Kinematic Character Controller {patch.UpstreamVersion} (free on the Unity Asset Store: {KccPatch.AssetStoreUrl}). " +
			"Its licence does not let FishMMO publish its source, so FishMMO builds its copy from your own download. " +
			"Add it to your assets on the Asset Store, then in any Unity project open Window > Package Manager > My Assets, select " +
			"it and press Download (importing is not needed). Then run this again; or set " + PackageVariable +
			$" to the downloaded '{KccPatch.PackageFileName}'.";
	}
}
