#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace FishMMO.KCCPatch
{
	/// <summary>
	/// Builds FishMMO's copy of the Kinematic Character Controller (KCC) from the user's own download of it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// KCC is an Asset Store package (Philippe St-Amand). Its licence lets a project modify it and ship it inside a game,
	/// but not publish its source, so FishMMO's repository does not hold it. It holds a patch instead
	/// (<see cref="KccPatchFile"/>): for every file FishMMO needs, a list of "copy these lines of the original" and
	/// "insert these lines of FishMMO's own" steps, with SHA-256 checks of the original and of the result. A line that
	/// appears anywhere in the original is always copied from it, never written into the patch, so the patch carries
	/// FishMMO's changes and none of KCC's own text. A line FishMMO changed a little (a renamed field, another type) is
	/// copied too and edited: runs of its characters kept or dropped and FishMMO's own characters put in, so the patch
	/// holds only FishMMO's characters of it.
	/// </para>
	/// <para>
	/// Some of FishMMO's own files outside KCC's folder are made from KCC's code too (<see cref="Generated"/>: the compiled
	/// motor step follows the motor's methods line for line). They are built the same way, from lines of any of the
	/// package's scripts. Git ignores those files: an apply writes them.
	/// </para>
	/// <para>
	/// This file uses nothing but the base class library: Unity's editor tool and the FishMMO-Installer (which links this
	/// file) share it, so the patch can be applied before Unity first opens the project.
	/// </para>
	/// </remarks>
	public static class KccPatch
	{
		/// <summary>
		/// The newest patch format this engine reads and writes. Format 2 adds files outside KCC's folder
		/// (<see cref="Generated"/>), copies from several originals in one file ("use") and edited lines ("edit"); a patch
		/// without them is still written as format 1.
		/// </summary>
		public const int Format = 2;

		/// <summary>The oldest patch format this engine reads.</summary>
		public const int OldestFormat = 1;

		/// <summary>Where the package puts KCC (paths in a patch are relative to it).</summary>
		public const string PackageRoot = "Assets/KinematicCharacterController";

		/// <summary>
		/// Where FishMMO's patched copy goes, relative to the Unity project: the package's own folder, so an import from the
		/// Asset Store lands where the patch expects it. The whole folder is ignored by git.
		/// </summary>
		public const string InstallRoot = PackageRoot;

		/// <summary>FishMMO's own KCC files (tracked): the patcher, the patch, the assembly definitions, the notice.</summary>
		public const string OwnRoot = "Assets/FishMMO/KCC";

		/// <summary>The patch, relative to the Unity project.</summary>
		public const string PatchPath = OwnRoot + "/Patcher/FishMMO.kccpatch";

		/// <summary>
		/// The package's sample folders. Their scripts implement KCC's interfaces as the package ships them, which FishMMO's
		/// changes alter, so they do not compile here: an apply removes them, except the files FishMMO uses.
		/// </summary>
		public static readonly string[] SampleFolders = { "Examples", "ExampleCharacter", "Walkthrough" };

		/// <summary>Written next to the patched files after an apply: the patch and output hashes it produced.</summary>
		public const string StampName = ".kcc-patch-applied";

		/// <summary>The package file name in the Asset Store download cache.</summary>
		public const string PackageFileName = "Kinematic Character Controller.unitypackage";

		/// <summary>The KCC release the patch is made from (the latest on the Asset Store).</summary>
		public const string UpstreamVersion = "3.4.4";

		/// <summary>The asset's store page.</summary>
		public const string AssetStoreUrl = "https://assetstore.unity.com/packages/tools/physics/kinematic-character-controller-99131";

		/// <summary>Where the humanoid animation clips FishMMO uses sit in the package (its root-motion walkthrough).</summary>
		public const string ClipFolder = "Walkthrough/15- Root motion example/EthanCharacter/Animation/";

		/// <summary>
		/// The files FishMMO builds from KCC (maintainers: <see cref="Build"/> regenerates the patch for exactly these):
		/// the path in FishMMO's copy, and the original file its lines are copied from (null: a file of FishMMO's own).
		/// Each file's .meta, and the .meta of each folder they sit in, come along on their own.
		/// </summary>
		public static readonly (string Path, string From, bool Whole)[] Outputs =
		{
			("APIReference.zip", "APIReference.zip", true),
			("UserGuide.pdf", "UserGuide.pdf", true),
			("UpgradeGuide.pdf", "UpgradeGuide.pdf", true),
			("Walkthrough.pdf", "Walkthrough.pdf", true),
			// Puts KCC's runtime and editor scripts in FishMMO's assembly definitions (Assets/FishMMO/KCC).
			("Core/KinematicCharacterController.asmref", null, false),
			("Core/Editor/KinematicCharacterController.Editor.asmref", null, false),
			("Core/ICharacterController.cs", "Core/ICharacterController.cs", false),
			("Core/IMoverController.cs", "Core/IMoverController.cs", false),
			("Core/KCCSettings.cs", "Core/KCCSettings.cs", false),
			("Core/KinematicCharacterMotor.cs", "Core/KinematicCharacterMotor.cs", false),
			// The motor's state struct, moved into a file of its own.
			("Core/KinematicCharacterMotorState.cs", "Core/KinematicCharacterMotor.cs", false),
			("Core/KinematicCharacterSystem.cs", "Core/KinematicCharacterSystem.cs", false),
			("Core/PhysicsMover.cs", "Core/PhysicsMover.cs", false),
			("Core/ReadOnlyAttribute.cs", "Core/ReadOnlyAttribute.cs", false),
			("Core/Editor/KinematicCharacterMotorEditor.cs", "Core/Editor/KinematicCharacterMotorEditor.cs", false),
			("Core/Editor/ReadOnlyPropertyDrawer.cs", "Core/Editor/ReadOnlyPropertyDrawer.cs", false),
			// The character animation clips (their .meta files hold FishMMO's clip settings).
			(ClipFolder + "HumanoidCrouch.fbx", ClipFolder + "HumanoidCrouch.fbx", true),
			(ClipFolder + "HumanoidIdle.fbx", ClipFolder + "HumanoidIdle.fbx", true),
			(ClipFolder + "HumanoidIdleJumpUp.fbx", ClipFolder + "HumanoidIdleJumpUp.fbx", true),
			(ClipFolder + "HumanoidJumpAndFall.fbx", ClipFolder + "HumanoidJumpAndFall.fbx", true),
			(ClipFolder + "HumanoidMidAir.fbx", ClipFolder + "HumanoidMidAir.fbx", true),
			(ClipFolder + "HumanoidRun.fbx", ClipFolder + "HumanoidRun.fbx", true),
			(ClipFolder + "HumanoidRunTurn.fbx", ClipFolder + "HumanoidRunTurn.fbx", true),
			(ClipFolder + "HumanoidRunTurnSharp.fbx", ClipFolder + "HumanoidRunTurnSharp.fbx", true),
			(ClipFolder + "HumanoidStandTurn.fbx", ClipFolder + "HumanoidStandTurn.fbx", true),
			(ClipFolder + "HumanoidWalk.fbx", ClipFolder + "HumanoidWalk.fbx", true),
			(ClipFolder + "HumanoidWalkTurn.fbx", ClipFolder + "HumanoidWalkTurn.fbx", true),
			(ClipFolder + "HumanoidWalkTurnSharp.fbx", ClipFolder + "HumanoidWalkTurnSharp.fbx", true),
		};

		/// <summary>
		/// FishMMO's files made from KCC's code that live outside KCC's folder (paths relative to the Unity project; git
		/// ignores them): <see cref="Build"/> matches each against all of the package's scripts, and an apply writes it (and
		/// its .meta, FishMMO's own, so its GUID stays) from the user's download.
		/// </summary>
		public static readonly string[] Generated =
		{
			// The compiled (Burst) motor step: the motor's and the controller's methods, ported line for line.
			"Assets/FishMMO/Shared/Collision/MotorKernel.cs",
		};

		// ── Applying ───────────────────────────────────────────────────────────────

		/// <summary>
		/// Writes FishMMO's KCC files (and their .meta files, which keep the package's GUIDs) under
		/// <paramref name="installRoot"/>, from <paramref name="source"/>, then removes the package's samples there (an
		/// import from the Asset Store brings them; they do not compile against FishMMO's KCC). Files already correct are
		/// left alone. Throws <see cref="KccPatchException"/> when the source is not the version the patch was made from.
		/// </summary>
		public static ApplyResult Apply(KccPatchFile patch, KccSource source, string installRoot)
		{
			RequireProjectLayout(patch, installRoot);
			var built = BuildOutputs(patch, source);
			var result = new ApplyResult();
			// Every .meta first: a Unity editor that sees a file before its meta gives it a new GUID.
			built.Sort((a, b) => IsMeta(b.Entry.Path).CompareTo(IsMeta(a.Entry.Path)));
			foreach (var output in built)
			{
				string path = Target(installRoot, output.Entry);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				(WriteIfDifferent(path, output.Bytes) ? result.Written : result.Unchanged).Add(output.Entry.Path);
			}
			RemoveSamples(patch, installRoot, result.Removed);
			WriteStamp(patch, installRoot);
			return result;
		}

		private static bool IsMeta(string path) => path.EndsWith(".meta", StringComparison.Ordinal);

		/// <summary>A path under <paramref name="installRoot"/>.</summary>
		private static string Target(string installRoot, string path) => Path.Combine(installRoot, path);

		/// <summary>
		/// Where an entry's file goes: under <paramref name="installRoot"/>, or (a generated file of FishMMO's own) under the
		/// Unity project that holds it (<see cref="ProjectRoot"/>).
		/// </summary>
		public static string Target(string installRoot, KccPatchFile.Entry entry) =>
			entry.Project ? Path.Combine(ProjectRoot(installRoot), entry.Path) : Target(installRoot, entry.Path);

		/// <summary>The Unity project holding <paramref name="installRoot"/> (which is <see cref="InstallRoot"/> in it).</summary>
		public static string ProjectRoot(string installRoot)
		{
			string root = Path.GetFullPath(installRoot).TrimEnd('/', '\\');
			for (int i = 0; i < InstallRoot.Split('/').Length; ++i)
			{
				root = Path.GetDirectoryName(root);
			}
			return root;
		}

		/// <summary>
		/// Generated files go into the Unity project, found from <paramref name="installRoot"/>: refuses an install folder
		/// that is not a project's <see cref="InstallRoot"/>, so a patch never writes outside a project.
		/// </summary>
		private static void RequireProjectLayout(KccPatchFile patch, string installRoot)
		{
			bool project = false;
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				project |= entry.Project;
			}
			string full = Path.GetFullPath(installRoot).TrimEnd('/', '\\').Replace('\\', '/');
			if (project && !full.EndsWith("/" + InstallRoot, StringComparison.OrdinalIgnoreCase))
			{
				throw new KccPatchException($"The patch writes files into the Unity project, so it must be applied to a project's {InstallRoot}, not to {installRoot}.");
			}
		}

		/// <summary>Deletes what the package's sample folders hold, except the patch's own files (and their folders).</summary>
		private static void RemoveSamples(KccPatchFile patch, string installRoot, List<string> removed)
		{
			var keep = new HashSet<string>(StringComparer.Ordinal);
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				keep.Add(entry.Path);
			}
			foreach (string folder in SampleFolders)
			{
				string root = Path.Combine(installRoot, folder);
				if (!Directory.Exists(root))
				{
					continue;
				}
				foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
				{
					string relative = Relative(installRoot, file);
					if (!keep.Contains(relative))
					{
						File.Delete(file);
						removed.Add(relative);
					}
				}
				// Folders left empty, deepest first, with their .meta files.
				var folders = new List<string>(Directory.GetDirectories(root, "*", SearchOption.AllDirectories)) { root };
				folders.Sort((a, b) => b.Length.CompareTo(a.Length));
				foreach (string directory in folders)
				{
					if (Directory.Exists(directory) && Directory.GetFileSystemEntries(directory).Length == 0)
					{
						Directory.Delete(directory);
						if (File.Exists(directory + ".meta") && !keep.Contains(Relative(installRoot, directory) + ".meta"))
						{
							File.Delete(directory + ".meta");
						}
					}
				}
			}
		}

		private static string Relative(string root, string path) =>
			Path.GetFullPath(path).Substring(Path.GetFullPath(root).TrimEnd('/', '\\').Length + 1).Replace('\\', '/');

		/// <summary>Every output's bytes, checked against the patch, without writing anything.</summary>
		public static List<(KccPatchFile.Entry Entry, byte[] Bytes)> BuildOutputs(KccPatchFile patch, KccSource source)
		{
			var lines = new Dictionary<(string, IndentMode, bool), string[]>();
			var outputs = new List<(KccPatchFile.Entry, byte[])>();
			var checkedSources = new HashSet<string>(StringComparer.Ordinal);
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				// A file of FishMMO's own has no original: all its lines are in the patch.
				byte[] original = entry.From == null ? Array.Empty<byte>() : RequireSource(patch, source, entry.From, checkedSources);
				byte[] bytes;
				if (entry.Whole)
				{
					bytes = original;
				}
				else
				{
					// The original's lines as this entry reads them; an op may name another original ("use").
					string[] LinesOf(string path)
					{
						if (!lines.TryGetValue((path ?? "", entry.Indent, entry.Crlf), out string[] read))
						{
							byte[] bytes = path == null ? Array.Empty<byte>() : path == entry.From ? original : RequireSource(patch, source, path, checkedSources);
							read = bytes.Length == 0 ? Array.Empty<string>() : SourceLines(bytes, entry.Indent, entry.Crlf);
							lines[(path ?? "", entry.Indent, entry.Crlf)] = read;
						}
						return read;
					}
					var text = new List<string>();
					foreach (KccPatchFile.Op op in entry.Ops)
					{
						if (op.Literal != null)
						{
							text.AddRange(op.Literal);
							continue;
						}
						string fromPath = op.Source ?? entry.From;
						string[] from = LinesOf(fromPath);
						if (op.Indent != null)
						{
							if (op.Start < 0 || op.Start >= from.Length)
							{
								throw new KccPatchException($"The patch re-indents line {op.Start + 1} of {fromPath}, which has {from.Length}: the patch is damaged.");
							}
							// An edited line: the original line's text, runs of it kept or dropped and FishMMO's own characters put in.
							string core = op.Edit != null ? ApplyEdit(Core(from[op.Start]), op.Edit) : Core(from[op.Start]);
							text.Add(op.Indent + core + op.Trail);
							continue;
						}
						if (op.Start < 0 || op.Count < 0 || op.Start + op.Count > from.Length)
						{
							throw new KccPatchException($"The patch copies lines {op.Start + 1}-{op.Start + op.Count} of {fromPath}, which has {from.Length}: the patch is damaged.");
						}
						for (int i = 0; i < op.Count; ++i)
						{
							text.Add(from[op.Start + i]);
						}
					}
					bytes = Encode(text, entry.Bom);
				}
				string hash = Sha256(bytes);
				if (hash != entry.Sha256)
				{
					throw new KccPatchException($"{entry.Path} came out different from the patch's ({hash}, expected {entry.Sha256}): the patch or the engine is damaged.");
				}
				outputs.Add((entry, bytes));
			}
			return outputs;
		}

		private static byte[] RequireSource(KccPatchFile patch, KccSource source, string path, HashSet<string> checkedSources)
		{
			if (!source.TryGet(path, out byte[] bytes))
			{
				throw new KccPatchException($"{source.Description} has no {PackageRoot}/{path}. Is it the Kinematic Character Controller package ({patch.UpstreamVersion})?");
			}
			if (checkedSources.Add(path))
			{
				if (!patch.SourceHashes.TryGetValue(path, out string expected))
				{
					throw new KccPatchException($"The patch has no hash for {path}: the patch is damaged.");
				}
				string hash = Sha256(bytes);
				if (hash != expected)
				{
					string other = source.Version != null && source.Version != patch.UpstreamVersion
						? $" That package is version {source.Version}." : "";
					throw new KccPatchException(
						$"{PackageRoot}/{path} in {source.Description} is not the file the patch was made from (expected SHA-256 {expected}, found {hash}). " +
						$"FishMMO's patch needs Kinematic Character Controller {patch.UpstreamVersion} exactly as downloaded from the Asset Store.{other}");
				}
			}
			return bytes;
		}

		private static bool WriteIfDifferent(string path, byte[] bytes)
		{
			if (File.Exists(path))
			{
				byte[] existing = File.ReadAllBytes(path);
				if (existing.AsSpan().SequenceEqual(bytes))
				{
					return false;
				}
			}
			File.WriteAllBytes(path, bytes);
			return true;
		}

		// ── Status ─────────────────────────────────────────────────────────────────

		/// <summary>Where FishMMO's KCC files stand against the patch.</summary>
		public static KccStatus Check(KccPatchFile patch, string installRoot, out List<string> differing)
		{
			differing = new List<string>();
			bool missing = false;
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				string path = Target(installRoot, entry);
				if (!File.Exists(path))
				{
					missing = true;
					differing.Add(entry.Path);
					continue;
				}
				if (Sha256(File.ReadAllBytes(path)) != entry.Sha256)
				{
					differing.Add(entry.Path);
				}
			}
			// Never applied here: KCC as imported from the Asset Store, or nothing at all.
			if (missing || (differing.Count > 0 && !File.Exists(Path.Combine(installRoot, StampName))))
			{
				return KccStatus.Missing;
			}
			if (differing.Count == 0)
			{
				return KccStatus.UpToDate;
			}
			// The files are what the last apply wrote, so the patch moved on (a pull brought a new one): apply again.
			// Otherwise they were edited here: a maintainer's change that the patch does not hold yet.
			Dictionary<string, string> stamped = ReadStamp(installRoot);
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				string path = entry.Path;
				if (differing.Contains(path) &&
					(!stamped.TryGetValue(path, out string hash) || hash != Sha256(File.ReadAllBytes(Target(installRoot, entry)))))
				{
					return KccStatus.EditedLocally;
				}
			}
			return KccStatus.PatchUpdated;
		}

		private static void WriteStamp(KccPatchFile patch, string installRoot)
		{
			var text = new StringBuilder();
			text.Append("# What the FishMMO KCC patch wrote here last (KccPatch.Check reads it). Not under version control.\n");
			foreach (KccPatchFile.Entry entry in patch.Entries)
			{
				text.Append(entry.Sha256).Append(' ').Append(entry.Path).Append('\n');
			}
			File.WriteAllText(Path.Combine(installRoot, StampName), text.ToString());
		}

		private static Dictionary<string, string> ReadStamp(string installRoot)
		{
			var stamped = new Dictionary<string, string>(StringComparer.Ordinal);
			string path = Path.Combine(installRoot, StampName);
			if (!File.Exists(path))
			{
				return stamped;
			}
			foreach (string line in File.ReadAllLines(path))
			{
				int space = line.IndexOf(' ');
				if (line.StartsWith("#", StringComparison.Ordinal) || space <= 0)
				{
					continue;
				}
				stamped[line.Substring(space + 1)] = line.Substring(0, space);
			}
			return stamped;
		}

		// ── Building the patch (maintainers) ───────────────────────────────────────

		/// <summary>
		/// Makes the patch that turns <paramref name="source"/> into FishMMO's files under <paramref name="installRoot"/>
		/// (every entry of <paramref name="outputs"/>, <see cref="Outputs"/> unless given, with its .meta and the .meta of
		/// each folder it sits in), and proves it by applying it in memory. A .meta equal to the package's is copied whole;
		/// one FishMMO changed is copied line by line like a source file. Then every file of <paramref name="generated"/>
		/// (<see cref="Generated"/> unless given, none when <paramref name="outputs"/> is given), relative to the project
		/// holding <paramref name="installRoot"/>: matched against all of the package's scripts (<see cref="PlanGenerated"/>),
		/// its .meta held as FishMMO's own lines.
		/// </summary>
		public static KccPatchFile Build(KccSource source, string installRoot, string upstreamVersion,
			IReadOnlyList<(string Path, string From, bool Whole)> outputs = null, IReadOnlyList<string> generated = null)
		{
			var patch = new KccPatchFile { UpstreamVersion = upstreamVersion };
			var all = new List<(string Path, string From, bool Whole, bool Project)>();
			var folders = new SortedSet<string>(StringComparer.Ordinal);
			foreach ((string path, string from, bool whole) in outputs ?? Outputs)
			{
				all.Add((path, from, whole, false));
				all.Add((path + ".meta", from != null && source.TryGet(from + ".meta", out _) ? from + ".meta" : null, false, false));
				for (int slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
				{
					folders.Add(path.Substring(0, slash));
				}
			}
			foreach (string folder in folders)
			{
				// A folder's .meta only keeps its GUID steady; Unity makes one where there is none.
				if (File.Exists(Target(installRoot, folder + ".meta")))
				{
					all.Add((folder + ".meta", source.TryGet(folder + ".meta", out _) ? folder + ".meta" : null, false, false));
				}
			}
			foreach (string path in generated ?? (outputs == null ? Generated : Array.Empty<string>()))
			{
				if (!KccPatchFile.IsProjectPath(path))
				{
					throw new KccPatchException($"{path} is not a path in the Unity project's Assets folder.");
				}
				// Its .meta first, as an apply writes it: FishMMO's own (it keeps the GUID Unity gave the file).
				all.Add((path + ".meta", null, false, true));
				all.Add((path, null, false, true));
			}
			ScriptIndex index = null;
			foreach ((string path, string from, bool requestedWhole, bool project) in all)
			{
				byte[] original = Array.Empty<byte>();
				if (from != null)
				{
					if (!source.TryGet(from, out original))
					{
						throw new KccPatchException($"{source.Description} has no {PackageRoot}/{from}.");
					}
					patch.SourceHashes[from] = Sha256(original);
				}
				string target = project ? Path.Combine(ProjectRoot(installRoot), path) : Target(installRoot, path);
				if (!File.Exists(target))
				{
					throw new KccPatchException($"{target} is missing: build the patch from a working copy that has every KCC file.");
				}
				byte[] ours = File.ReadAllBytes(target);
				bool whole = requestedWhole || (from != null && IsMeta(path) && ours.AsSpan().SequenceEqual(original));
				var entry = new KccPatchFile.Entry
				{
					Path = path,
					From = from,
					Whole = whole,
					Project = project,
					Sha256 = Sha256(ours),
				};
				if (project && !IsMeta(path))
				{
					entry.Bom = HasBom(ours);
					string[] wanted = Lines(ours);
					index ??= ScriptIndex.Of(source);
					// Which line of the package each line comes from (the lines' text is the same however they are read).
					GeneratedLine[] plan = PlanGenerated(index, wanted);
					List<KccPatchFile.Op> best = null;
					foreach (IndentMode mode in new[] { IndentMode.Keep, IndentMode.Tabs })
					{
						foreach (bool crlf in new[] { false, true })
						{
							List<KccPatchFile.Op> ops = GeneratedOps(Read(source, index.Paths, mode, crlf), plan, wanted);
							// The lines matched are the same in every mode; the fewest steps win (copies in runs, not re-indents).
							if (best == null || ops.Count < best.Count)
							{
								best = ops;
								entry.Indent = mode;
								entry.Crlf = crlf;
							}
						}
					}
					entry.Ops = best;
				}
				else if (whole)
				{
					if (!ours.AsSpan().SequenceEqual(original))
					{
						throw new KccPatchException($"{path} is copied whole from the package, but FishMMO's copy differs from it.");
					}
				}
				else
				{
					entry.Bom = HasBom(ours);
					// FishMMO's file exactly as it is (only the byte order mark set aside): its line endings are its own.
					string[] wanted = Lines(ours);
					List<KccPatchFile.Op> best = null;
					int bestLiteral = int.MaxValue;
					foreach (IndentMode mode in new[] { IndentMode.Keep, IndentMode.Tabs })
					{
						foreach (bool crlf in new[] { false, true })
						{
							List<KccPatchFile.Op> ops = Diff(original.Length == 0 ? Array.Empty<string>() : SourceLines(original, mode, crlf), wanted, out int literal);
							// Fewest lines of FishMMO's own, then fewest steps (a re-indent mode that matches copies in runs).
							if (literal < bestLiteral || (literal == bestLiteral && ops.Count < best.Count))
							{
								best = ops;
								bestLiteral = literal;
								entry.Indent = mode;
								entry.Crlf = crlf;
							}
						}
					}
					entry.Ops = best;
					if (from != null && path.EndsWith(".cs", StringComparison.Ordinal))
					{
						// A line FishMMO changed a little is copied and edited, not written out.
						index ??= ScriptIndex.Of(source);
						entry.Ops = EditOwnLines(best, from, index);
					}
				}
				foreach (KccPatchFile.Op op in entry.Ops)
				{
					if (op.Source != null && !patch.SourceHashes.ContainsKey(op.Source))
					{
						patch.SourceHashes[op.Source] = Sha256(source.Get(op.Source));
					}
				}
				patch.Entries.Add(entry);
			}
			// The patch must rebuild every file exactly; BuildOutputs throws if not.
			BuildOutputs(patch, source);
			return patch;
		}

		/// <summary>
		/// The steps that make <paramref name="wanted"/> from <paramref name="from"/>: runs of copied lines (the longest
		/// common subsequence) and FishMMO's own lines between them. A line of FishMMO's that is also a line of the
		/// original anywhere is copied from there rather than written out.
		/// </summary>
		internal static List<KccPatchFile.Op> Diff(string[] from, string[] wanted, out int literalLines)
		{
			// Lines as small integers, so the comparison is cheap.
			var ids = new Dictionary<string, int>(StringComparer.Ordinal);
			int[] a = Ids(from, ids);
			int[] b = Ids(wanted, ids);
			var firstInSource = new Dictionary<int, int>();
			for (int i = 0; i < a.Length; ++i)
			{
				if (!firstInSource.ContainsKey(a[i]))
				{
					firstInSource[a[i]] = i;
				}
			}
			// A line FishMMO only re-indented is copied too, with FishMMO's indentation.
			var trimmedInSource = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < from.Length; ++i)
			{
				string trimmed = Core(from[i]);
				if (trimmed.Length > 0 && !trimmedInSource.ContainsKey(trimmed))
				{
					trimmedInSource[trimmed] = i;
				}
			}
			int[] match = MyersMatches(a, b);

			var ops = new List<KccPatchFile.Op>();
			literalLines = 0;
			List<string> literal = null;
			for (int j = 0; j < b.Length; ++j)
			{
				int i = match[j];
				if (i < 0 && firstInSource.TryGetValue(b[j], out int elsewhere))
				{
					i = elsewhere;
				}
				if (i < 0 && trimmedInSource.TryGetValue(Core(wanted[j]), out int reindented))
				{
					if (literal != null)
					{
						ops.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
						literal = null;
					}
					string line = wanted[j];
					string core = Core(line);
					int at = line.IndexOf(core, StringComparison.Ordinal);
					ops.Add(new KccPatchFile.Op { Start = reindented, Count = 1, Indent = line.Substring(0, at), Trail = line.Substring(at + core.Length) });
					continue;
				}
				if (i < 0)
				{
					literal ??= new List<string>();
					literal.Add(wanted[j]);
					literalLines++;
					continue;
				}
				if (literal != null)
				{
					ops.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
					literal = null;
				}
				KccPatchFile.Op last = ops.Count > 0 ? ops[ops.Count - 1] : null;
				if (last != null && last.Literal == null && last.Indent == null && last.Start + last.Count == i)
				{
					last.Count++;
				}
				else
				{
					ops.Add(new KccPatchFile.Op { Start = i, Count = 1 });
				}
			}
			if (literal != null)
			{
				ops.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
			}
			return ops;
		}

		private static int[] Ids(string[] lines, Dictionary<string, int> ids)
		{
			var result = new int[lines.Length];
			for (int i = 0; i < lines.Length; ++i)
			{
				if (!ids.TryGetValue(lines[i], out int id))
				{
					id = ids.Count;
					ids[lines[i]] = id;
				}
				result[i] = id;
			}
			return result;
		}

		/// <summary>For each line of <paramref name="b"/>, the line of <paramref name="a"/> it matches in a shortest edit script (Myers), or -1.</summary>
		private static int[] MyersMatches(int[] a, int[] b)
		{
			int n = a.Length, m = b.Length;
			var match = new int[m];
			for (int j = 0; j < m; ++j)
			{
				match[j] = -1;
			}
			// Common head and tail first: most of a lightly edited file, and they keep the search small.
			int head = 0;
			while (head < n && head < m && a[head] == b[head])
			{
				match[head] = head;
				head++;
			}
			int tail = 0;
			while (tail < n - head && tail < m - head && a[n - 1 - tail] == b[m - 1 - tail])
			{
				match[m - 1 - tail] = n - 1 - tail;
				tail++;
			}
			int an = n - head - tail, bm = m - head - tail;
			if (an == 0 || bm == 0)
			{
				return match;
			}
			int max = an + bm;
			var v = new int[2 * max + 2];
			var trace = new List<int[]>();
			int final = -1;
			for (int d = 0; d <= max && final < 0; ++d)
			{
				for (int k = -d; k <= d; k += 2)
				{
					int x = k == -d || (k != d && v[max + k - 1] < v[max + k + 1]) ? v[max + k + 1] : v[max + k - 1] + 1;
					int y = x - k;
					while (x < an && y < bm && a[head + x] == b[head + y])
					{
						x++;
						y++;
					}
					v[max + k] = x;
					if (x >= an && y >= bm)
					{
						final = d;
						break;
					}
				}
				// This round's reach on every diagonal it touched, for the walk back.
				var row = new int[2 * d + 1];
				Array.Copy(v, max - d, row, 0, 2 * d + 1);
				trace.Add(row);
			}
			int cx = an, cy = bm;
			for (int d = final; d > 0; --d)
			{
				int[] prev = trace[d - 1];
				int k = cx - cy;
				int prevK = k == -d || (k != d && prev[k - 1 + d - 1] < prev[k + 1 + d - 1]) ? k + 1 : k - 1;
				int prevX = prev[prevK + d - 1];
				int prevY = prevX - prevK;
				while (cx > prevX && cy > prevY)
				{
					cx--;
					cy--;
					match[head + cy] = head + cx;
				}
				cx = prevX;
				cy = prevY;
			}
			while (cx > 0 && cy > 0)
			{
				cx--;
				cy--;
				match[head + cy] = head + cx;
			}
			return match;
		}

		// ── Matching against all of the package's scripts (maintainers) ────────────

		/// <summary>Lines the package has in a row are copied as a run from this many lines up.</summary>
		internal const int MinRunLines = 3;

		/// <summary>A shorter run (a single line too) is copied when its first line has this much text.</summary>
		internal const int MinCopyChars = 10;

		/// <summary>A line with this much text that the package does not have is copied and edited from its most alike line...</summary>
		internal const int MinEditChars = 10;

		/// <summary>...when the edit keeps at least this share of the two lines' characters (2 × kept / both lengths).</summary>
		internal const double MinEditShare = 0.6;

		/// <summary>An edit keeps runs of the original's characters this long or longer; shorter ones are written as FishMMO's.</summary>
		internal const int MinKeptRun = 3;

		/// <summary>Where one line of a generated file comes from: a line of a package script (edited, or not), or the patch (File -1).</summary>
		internal struct GeneratedLine
		{
			public int File;
			public int Line;
			public string Edit;
		}

		/// <summary>The package's scripts (.cs files, in ordinal order of their paths): each line's text and where each text sits.</summary>
		internal sealed class ScriptIndex
		{
			public readonly List<string> Paths = new List<string>();
			/// <summary>Each script's lines without the whitespace around them.</summary>
			public readonly List<string[]> Cores = new List<string[]>();
			/// <summary>Every place (script, line) of each text, in script and line order.</summary>
			public readonly Dictionary<string, List<(int File, int Line)>> Places = new Dictionary<string, List<(int File, int Line)>>(StringComparer.Ordinal);
			private readonly AlikeLines alike;

			public ScriptIndex(IReadOnlyList<(string Path, string[] Lines)> scripts)
			{
				for (int f = 0; f < scripts.Count; ++f)
				{
					Paths.Add(scripts[f].Path);
					string[] lines = scripts[f].Lines;
					var cores = new string[lines.Length];
					for (int i = 0; i < lines.Length; ++i)
					{
						string core = Core(lines[i]);
						cores[i] = core;
						if (core.Length == 0)
						{
							continue;
						}
						if (!Places.TryGetValue(core, out List<(int File, int Line)> list))
						{
							list = new List<(int File, int Line)>();
							Places[core] = list;
						}
						list.Add((f, i));
					}
					Cores.Add(cores);
				}
				alike = new AlikeLines(Places.Keys);
			}

			public static ScriptIndex Of(KccSource source) => new ScriptIndex(Read(source, Scripts(source), IndentMode.Keep, false));

			/// <summary>
			/// Orders places for a tie: the one that carries on from <paramref name="lastFile"/>'s line
			/// <paramref name="lastEnd"/> first, then the same script nearest it, then the first script and line.
			/// </summary>
			public static (int, int, int, int, int) Key((int File, int Line) place, int lastFile, int lastEnd) => (
				place.File == lastFile && place.Line == lastEnd ? 0 : 1,
				place.File == lastFile ? 0 : 1,
				place.File == lastFile ? Math.Abs(place.Line - lastEnd) : 0,
				place.File,
				place.Line);

			/// <summary>
			/// The package's line most like <paramref name="core"/> (text of <see cref="MinEditChars"/> or more that the package
			/// does not have) and the edit that makes it, when the edit keeps <see cref="MinEditShare"/> or more.
			/// </summary>
			public bool TryEdit(string core, int lastFile, int lastEnd, out int file, out int line, out string edit)
			{
				bool found = false;
				(int File, int Line) chosen = default;
				edit = null;
				if (core.Length >= MinEditChars)
				{
					foreach ((string text, string script) in alike.Find(core))
					{
						foreach ((int File, int Line) place in Places[text])
						{
							if (!found || Key(place, lastFile, lastEnd).CompareTo(Key(chosen, lastFile, lastEnd)) < 0)
							{
								found = true;
								chosen = place;
								edit = script;
							}
						}
					}
				}
				file = chosen.File;
				line = chosen.Line;
				return found;
			}
		}

		/// <summary>The package's scripts (.cs files), in ordinal order of their paths.</summary>
		private static List<string> Scripts(KccSource source)
		{
			var scripts = new List<string>();
			foreach (string path in source.Paths)
			{
				if (path.EndsWith(".cs", StringComparison.Ordinal))
				{
					scripts.Add(path);
				}
			}
			return scripts;
		}

		private static List<(string Path, string[] Lines)> Read(KccSource source, List<string> scripts, IndentMode mode, bool crlf)
		{
			var read = new List<(string Path, string[] Lines)>();
			foreach (string script in scripts)
			{
				read.Add((script, SourceLines(source.Get(script), mode, crlf)));
			}
			return read;
		}

		/// <summary>
		/// Where each line of <paramref name="wanted"/> comes from in the package's scripts: longest runs of lines whose
		/// text the package has in a row (<see cref="MinRunLines"/>, <see cref="MinCopyChars"/>), then for each other line
		/// with enough text the package's most alike line, edited (<see cref="MinEditShare"/>); else the line is
		/// FishMMO's own. Ties go to the place nearest the line before's (same script, next line), then to the first
		/// script and line, so a build is repeatable.
		/// </summary>
		internal static GeneratedLine[] PlanGenerated(ScriptIndex index, string[] wanted)
		{
			var wantedCores = new string[wanted.Length];
			for (int j = 0; j < wanted.Length; ++j)
			{
				wantedCores[j] = Core(wanted[j]);
			}
			var plan = new GeneratedLine[wanted.Length];
			int lastFile = -1, lastEnd = 0;
			for (int j = 0; j < wanted.Length;)
			{
				string core = wantedCores[j];
				int runLength = 0;
				(int File, int Line) run = default;
				if (core.Length > 0 && index.Places.TryGetValue(core, out List<(int File, int Line)> at))
				{
					foreach ((int File, int Line) place in at)
					{
						string[] cores = index.Cores[place.File];
						int length = 1;
						while (j + length < wanted.Length && place.Line + length < cores.Length && cores[place.Line + length] == wantedCores[j + length])
						{
							length++;
						}
						if (length > runLength ||
							(length == runLength && ScriptIndex.Key(place, lastFile, lastEnd).CompareTo(ScriptIndex.Key(run, lastFile, lastEnd)) < 0))
						{
							runLength = length;
							run = place;
						}
					}
				}
				if (runLength >= MinRunLines || (runLength > 0 && core.Length >= MinCopyChars))
				{
					for (int k = 0; k < runLength; ++k)
					{
						plan[j + k] = new GeneratedLine { File = run.File, Line = run.Line + k };
					}
					lastFile = run.File;
					lastEnd = run.Line + runLength;
					j += runLength;
					continue;
				}
				if (index.TryEdit(core, lastFile, lastEnd, out int file, out int line, out string edit))
				{
					plan[j] = new GeneratedLine { File = file, Line = line, Edit = edit };
					lastFile = file;
					lastEnd = line + 1;
				}
				else
				{
					plan[j] = new GeneratedLine { File = -1 };
				}
				j++;
			}
			return plan;
		}

		/// <summary>
		/// The steps that make <paramref name="wanted"/> by <paramref name="plan"/>, from <paramref name="scripts"/> as an
		/// entry reads them: copies in runs, re-indented and edited lines naming their script ("use"), and FishMMO's own lines.
		/// </summary>
		internal static List<KccPatchFile.Op> GeneratedOps(IReadOnlyList<(string Path, string[] Lines)> scripts, GeneratedLine[] plan, string[] wanted)
		{
			var ops = new List<KccPatchFile.Op>();
			List<string> literal = null;
			for (int j = 0; j < wanted.Length; ++j)
			{
				GeneratedLine from = plan[j];
				if (from.File < 0)
				{
					literal ??= new List<string>();
					literal.Add(wanted[j]);
					continue;
				}
				if (literal != null)
				{
					ops.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
					literal = null;
				}
				string source = scripts[from.File].Path;
				string line = scripts[from.File].Lines[from.Line];
				if (from.Edit == null && line == wanted[j])
				{
					KccPatchFile.Op last = ops.Count > 0 ? ops[ops.Count - 1] : null;
					if (last != null && last.Literal == null && last.Indent == null && last.Source == source && last.Start + last.Count == from.Line)
					{
						last.Count++;
					}
					else
					{
						ops.Add(new KccPatchFile.Op { Source = source, Start = from.Line, Count = 1 });
					}
					continue;
				}
				(string indent, string trail) = Whitespace(wanted[j]);
				ops.Add(new KccPatchFile.Op { Source = source, Start = from.Line, Count = 1, Indent = indent, Trail = trail, Edit = from.Edit });
			}
			if (literal != null)
			{
				ops.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
			}
			return ops;
		}

		/// <summary>
		/// Turns each of FishMMO's own lines in <paramref name="ops"/> (an entry made from the original
		/// <paramref name="from"/>) that the package has a line much like into that line, edited: so a line FishMMO changed
		/// a little is not written out. The edit's original is <paramref name="from"/> where it ties.
		/// </summary>
		internal static List<KccPatchFile.Op> EditOwnLines(List<KccPatchFile.Op> ops, string from, ScriptIndex index)
		{
			int fromFile = index.Paths.IndexOf(from);
			var result = new List<KccPatchFile.Op>();
			int lastEnd = 0;
			foreach (KccPatchFile.Op op in ops)
			{
				if (op.Literal == null)
				{
					result.Add(op);
					lastEnd = op.Start + op.Count;
					continue;
				}
				var literal = new List<string>();
				foreach (string text in op.Literal)
				{
					if (!index.TryEdit(Core(text), fromFile, lastEnd, out int file, out int line, out string edit))
					{
						literal.Add(text);
						continue;
					}
					if (literal.Count > 0)
					{
						result.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
						literal.Clear();
					}
					(string indent, string trail) = Whitespace(text);
					result.Add(new KccPatchFile.Op
					{
						Source = file == fromFile ? null : index.Paths[file],
						Start = line, Count = 1, Indent = indent, Trail = trail, Edit = edit,
					});
					if (file == fromFile)
					{
						lastEnd = line + 1;
					}
				}
				if (literal.Count > 0)
				{
					result.Add(new KccPatchFile.Op { Literal = literal.ToArray() });
				}
			}
			return result;
		}

		/// <summary>The whitespace before and after a line's text (all of it before, for a line with none).</summary>
		private static (string Indent, string Trail) Whitespace(string line)
		{
			string core = Core(line);
			if (core.Length == 0)
			{
				return (line, "");
			}
			int at = line.IndexOf(core, StringComparison.Ordinal);
			return (line.Substring(0, at), line.Substring(at + core.Length));
		}

		/// <summary>
		/// The edit that makes <paramref name="to"/> from <paramref name="from"/>: "=n" keeps the next n characters of the
		/// original, "-n" drops them, "+n:text" puts in n characters of FishMMO's own; steps separated by one space. Runs kept
		/// are a longest common subsequence's, those shorter than <see cref="MinKeptRun"/> written out instead (so the edit
		/// reads as kept runs and FishMMO's own text). <paramref name="kept"/>: the characters kept.
		/// </summary>
		public static string EditScript(string from, string to, out int kept)
		{
			int n = from.Length, m = to.Length, w = m + 1;
			// suffix[i, j]: the longest common subsequence of from[i..] and to[j..].
			var suffix = new int[(n + 1) * w];
			for (int i = n - 1; i >= 0; --i)
			{
				for (int j = m - 1; j >= 0; --j)
				{
					suffix[i * w + j] = from[i] == to[j] ? suffix[(i + 1) * w + j + 1] + 1 : Math.Max(suffix[(i + 1) * w + j], suffix[i * w + j + 1]);
				}
			}
			// Each step: 'k' keep, 'd' drop a character of the original, 'i' put in one of FishMMO's.
			var steps = new List<char>(n + m);
			for (int i = 0, j = 0; i < n || j < m;)
			{
				if (i < n && j < m && from[i] == to[j] && suffix[i * w + j] == suffix[(i + 1) * w + j + 1] + 1)
				{
					steps.Add('k');
					i++;
					j++;
				}
				else if (i < n && (j >= m || suffix[(i + 1) * w + j] >= suffix[i * w + j + 1]))
				{
					steps.Add('d');
					i++;
				}
				else
				{
					steps.Add('i');
					j++;
				}
			}
			// Short kept runs become a drop and a put-in.
			for (int s = 0; s < steps.Count;)
			{
				int end = s;
				while (end < steps.Count && steps[end] == steps[s])
				{
					end++;
				}
				if (steps[s] == 'k' && end - s < MinKeptRun)
				{
					var replaced = new List<char>();
					for (int r = s; r < end; ++r)
					{
						replaced.Add('d');
					}
					for (int r = s; r < end; ++r)
					{
						replaced.Add('i');
					}
					steps.RemoveRange(s, end - s);
					steps.InsertRange(s, replaced);
					end = s + replaced.Count;
				}
				s = end;
			}
			var script = new StringBuilder();
			kept = 0;
			int fi = 0, ti = 0;
			for (int s = 0; s < steps.Count;)
			{
				if (script.Length > 0)
				{
					script.Append(' ');
				}
				if (steps[s] == 'k')
				{
					int count = 0;
					while (s < steps.Count && steps[s] == 'k')
					{
						count++;
						s++;
					}
					script.Append('=').Append(count);
					kept += count;
					fi += count;
					ti += count;
					continue;
				}
				// A change: every drop and put-in up to the next kept run.
				int drop = 0;
				var put = new StringBuilder();
				while (s < steps.Count && steps[s] != 'k')
				{
					if (steps[s] == 'd')
					{
						drop++;
						fi++;
					}
					else
					{
						put.Append(to[ti++]);
					}
					s++;
				}
				if (drop > 0)
				{
					script.Append('-').Append(drop);
				}
				if (put.Length > 0)
				{
					if (drop > 0)
					{
						script.Append(' ');
					}
					script.Append('+').Append(put.Length).Append(':').Append(put);
				}
			}
			return script.ToString();
		}

		/// <summary>Makes a line from the text of an original line by an edit (<see cref="EditScript"/>).</summary>
		public static string ApplyEdit(string from, string edit)
		{
			var text = new StringBuilder();
			int at = 0;
			for (int i = 0; i < edit.Length;)
			{
				char step = edit[i++];
				int count = 0, digits = 0;
				while (i < edit.Length && edit[i] >= '0' && edit[i] <= '9' && digits < 9)
				{
					count = count * 10 + (edit[i++] - '0');
					digits++;
				}
				if (digits == 0)
				{
					throw new KccPatchException($"The edit '{edit}' has a step without a count: the patch is damaged.");
				}
				switch (step)
				{
					case '=':
					case '-':
						if (at + count > from.Length)
						{
							throw new KccPatchException($"The edit '{edit}' runs past the end of its line: the patch is damaged.");
						}
						if (step == '=')
						{
							text.Append(from, at, count);
						}
						at += count;
						break;
					case '+':
						if (i >= edit.Length || edit[i] != ':' || i + 1 + count > edit.Length)
						{
							throw new KccPatchException($"The edit '{edit}' has a bad put-in: the patch is damaged.");
						}
						text.Append(edit, i + 1, count);
						i += 1 + count;
						break;
					default:
						throw new KccPatchException($"The edit '{edit}' has an unknown step '{step}': the patch is damaged.");
				}
				if (i < edit.Length && edit[i++] != ' ')
				{
					throw new KccPatchException($"The edit '{edit}' has steps run together: the patch is damaged.");
				}
			}
			if (at != from.Length)
			{
				throw new KccPatchException($"The edit '{edit}' leaves part of its line unread: the patch is damaged.");
			}
			return text.ToString();
		}

		/// <summary>The package's lines by text, searched for the one most like a line of FishMMO's.</summary>
		private sealed class AlikeLines
		{
			private readonly string[] texts;
			// Each text's characters as (character, count) pairs, for a quick upper bound on what two lines share.
			private readonly (char Char, int Count)[][] counts;

			public AlikeLines(IEnumerable<string> lines)
			{
				var sorted = new List<string>();
				foreach (string line in lines)
				{
					if (line.Length >= MinKeptRun)
					{
						sorted.Add(line);
					}
				}
				sorted.Sort(StringComparer.Ordinal);
				texts = sorted.ToArray();
				counts = new (char, int)[texts.Length][];
				for (int t = 0; t < texts.Length; ++t)
				{
					counts[t] = Count(texts[t]);
				}
			}

			private static (char Char, int Count)[] Count(string text)
			{
				var tally = new SortedDictionary<char, int>();
				foreach (char c in text)
				{
					tally.TryGetValue(c, out int count);
					tally[c] = count + 1;
				}
				var result = new (char, int)[tally.Count];
				int i = 0;
				foreach (KeyValuePair<char, int> pair in tally)
				{
					result[i++] = (pair.Key, pair.Value);
				}
				return result;
			}

			/// <summary>The package's texts that an edit makes <paramref name="line"/> from keeping the largest share (with the edits); empty when none reaches <see cref="MinEditShare"/>.</summary>
			public List<(string Text, string Edit)> Find(string line)
			{
				var mine = new Dictionary<char, int>();
				foreach (char c in line)
				{
					mine.TryGetValue(c, out int count);
					mine[c] = count + 1;
				}
				// Every text that could reach the share, by its upper bound (shared characters, ignoring order), best first.
				var candidates = new List<(double Bound, int Index)>();
				for (int t = 0; t < texts.Length; ++t)
				{
					int total = texts[t].Length + line.Length;
					if (2.0 * Math.Min(texts[t].Length, line.Length) / total < MinEditShare)
					{
						continue;
					}
					int shared = 0;
					foreach ((char c, int count) in counts[t])
					{
						if (mine.TryGetValue(c, out int have))
						{
							shared += Math.Min(have, count);
						}
					}
					double bound = 2.0 * shared / total;
					if (bound >= MinEditShare)
					{
						candidates.Add((bound, t));
					}
				}
				candidates.Sort((a, b) => a.Bound != b.Bound ? b.Bound.CompareTo(a.Bound) : a.Index.CompareTo(b.Index));
				var best = new List<(string Text, string Edit)>();
				double bestShare = MinEditShare;
				foreach ((double bound, int index) in candidates)
				{
					if (bound < bestShare)
					{
						break;
					}
					string edit = EditScript(texts[index], line, out int kept);
					double share = 2.0 * kept / (texts[index].Length + line.Length);
					if (share < bestShare)
					{
						continue;
					}
					if (share > bestShare)
					{
						best.Clear();
						bestShare = share;
					}
					best.Add((texts[index], edit));
				}
				return best;
			}
		}

		// ── Text ───────────────────────────────────────────────────────────────────

		/// <summary>How the original's lines are read before copying (FishMMO re-indented some files with tabs).</summary>
		public enum IndentMode
		{
			/// <summary>As they are (line endings aside).</summary>
			Keep,
			/// <summary>Each four leading spaces become a tab.</summary>
			Tabs,
		}

		/// <summary>
		/// An original file's lines: UTF-8, byte order mark dropped, line endings read as LF (or as CRLF when
		/// <paramref name="crlf"/>), re-indented as asked.
		/// </summary>
		public static string[] SourceLines(byte[] bytes, IndentMode mode, bool crlf)
		{
			string[] lines = Lines(bytes);
			for (int i = 0; i < lines.Length; ++i)
			{
				string line = lines[i].EndsWith("\r", StringComparison.Ordinal) ? lines[i].Substring(0, lines[i].Length - 1) : lines[i];
				lines[i] = crlf ? line + "\r" : line;
			}
			if (mode == IndentMode.Tabs)
			{
				for (int i = 0; i < lines.Length; ++i)
				{
					string line = lines[i];
					int spaces = 0;
					while (spaces < line.Length && line[spaces] == ' ')
					{
						spaces++;
					}
					if (spaces >= 4)
					{
						lines[i] = new string('\t', spaces / 4) + line.Substring(spaces - spaces % 4);
					}
				}
			}
			return lines;
		}

		/// <summary>A line without the whitespace (tabs, spaces, a CR) around it.</summary>
		private static string Core(string line) => line.Trim(' ', '\t', '\r');

		/// <summary>A file's lines split at LF, each keeping any CR before it; the byte order mark dropped.</summary>
		private static string[] Lines(byte[] bytes)
		{
			string text = new UTF8Encoding(false).GetString(bytes);
			if (text.Length > 0 && text[0] == '\uFEFF')
			{
				text = text.Substring(1);
			}
			return text.Split('\n');
		}

		private static byte[] Encode(List<string> lines, bool bom)
		{
			byte[] body = new UTF8Encoding(false).GetBytes(string.Join("\n", lines));
			if (!bom)
			{
				return body;
			}
			var withBom = new byte[body.Length + 3];
			withBom[0] = 0xEF;
			withBom[1] = 0xBB;
			withBom[2] = 0xBF;
			Buffer.BlockCopy(body, 0, withBom, 3, body.Length);
			return withBom;
		}

		private static bool HasBom(byte[] bytes) => bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;

		/// <summary>Lower-case hex SHA-256.</summary>
		public static string Sha256(byte[] bytes)
		{
			using (SHA256 sha = SHA256.Create())
			{
				byte[] hash = sha.ComputeHash(bytes);
				var text = new StringBuilder(hash.Length * 2);
				foreach (byte b in hash)
				{
					text.Append(b.ToString("x2"));
				}
				return text.ToString();
			}
		}

		// ── Finding the package ────────────────────────────────────────────────────

		/// <summary>
		/// Where KCC can be read from on this machine, best first: the package in the Asset Store download cache (Package
		/// Manager → My Assets → Download), then a copy imported into the project at <see cref="PackageRoot"/>.
		/// </summary>
		public static List<string> FindSources(string unityProject)
		{
			var found = new List<string>();
			foreach (string cache in AssetStoreCaches())
			{
				if (!Directory.Exists(cache))
				{
					continue;
				}
				try
				{
					foreach (string file in Directory.EnumerateFiles(cache, PackageFileName, SearchOption.AllDirectories))
					{
						found.Add(file);
					}
				}
				catch (Exception)
				{
					// An unreadable cache folder: look elsewhere.
				}
			}
			if (unityProject != null)
			{
				string imported = Path.Combine(unityProject, PackageRoot);
				if (File.Exists(Path.Combine(imported, "Core", "KinematicCharacterMotor.cs")))
				{
					found.Add(imported);
				}
			}
			return found;
		}

		/// <summary>The Asset Store download caches Unity uses on this platform (ASSETSTORE_CACHE_PATH first, when set).</summary>
		public static List<string> AssetStoreCaches()
		{
			var caches = new List<string>();
			string custom = Environment.GetEnvironmentVariable("ASSETSTORE_CACHE_PATH");
			if (!string.IsNullOrEmpty(custom))
			{
				caches.Add(custom);
			}
			string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (!string.IsNullOrEmpty(appData))
			{
				caches.Add(Path.Combine(appData, "Unity", "Asset Store-5.x"));
			}
			if (!string.IsNullOrEmpty(home))
			{
				caches.Add(Path.Combine(home, "Library", "Unity", "Asset Store-5.x"));
				caches.Add(Path.Combine(home, ".local", "share", "unity3d", "Asset Store-5.x"));
			}
			return caches;
		}
	}

	/// <summary>Where FishMMO's KCC files stand.</summary>
	public enum KccStatus
	{
		/// <summary>Every file is what the patch makes.</summary>
		UpToDate,
		/// <summary>Some file (or its .meta) is not there: apply the patch.</summary>
		Missing,
		/// <summary>The files are what an older patch made: apply the patch again.</summary>
		PatchUpdated,
		/// <summary>The files were changed here and the patch does not hold the change yet: build the patch (maintainers).</summary>
		EditedLocally,
	}

	/// <summary>What <see cref="KccPatch.Apply"/> did.</summary>
	public sealed class ApplyResult
	{
		public readonly List<string> Written = new List<string>();
		public readonly List<string> Unchanged = new List<string>();
		/// <summary>The package's sample files removed (relative to the install folder).</summary>
		public readonly List<string> Removed = new List<string>();
	}

	/// <summary>A patch that cannot be applied or built, with the reason in words.</summary>
	public sealed class KccPatchException : Exception
	{
		public KccPatchException(string message) : base(message)
		{
		}
	}

	/// <summary>
	/// The patch file: plain text, one directive per line, FishMMO's own lines counted so nothing needs escaping.
	/// </summary>
	public sealed class KccPatchFile
	{
		public string UpstreamVersion;
		/// <summary>SHA-256 of each original file the patch reads, by its path under <see cref="KccPatch.PackageRoot"/>.</summary>
		public readonly Dictionary<string, string> SourceHashes = new Dictionary<string, string>(StringComparer.Ordinal);
		public readonly List<Entry> Entries = new List<Entry>();

		/// <summary>One file of FishMMO's copy.</summary>
		public sealed class Entry
		{
			/// <summary>Relative to <see cref="KccPatch.PackageRoot"/>, or to the Unity project when <see cref="Project"/>.</summary>
			public string Path;
			/// <summary>
			/// A file of FishMMO's own outside KCC's folder, made from KCC's code (<see cref="KccPatch.Generated"/>): its
			/// steps name their originals ("use"). Patch format 2.
			/// </summary>
			public bool Project;
			public string From;
			/// <summary>Copied byte for byte.</summary>
			public bool Whole;
			public KccPatch.IndentMode Indent;
			/// <summary>The original's lines are read with CRLF endings (else LF).</summary>
			public bool Crlf;
			public bool Bom;
			public string Sha256;
			public List<Op> Ops = new List<Op>();
		}

		/// <summary>
		/// Copy <see cref="Count"/> lines of the original from <see cref="Start"/>; or copy the text of line
		/// <see cref="Start"/> between FishMMO's own whitespace (<see cref="Indent"/> before, <see cref="Trail"/> after),
		/// edited by <see cref="Edit"/> when set; or insert <see cref="Literal"/>.
		/// </summary>
		public sealed class Op
		{
			/// <summary>The original copied from (a path under <see cref="KccPatch.PackageRoot"/>); null: the entry's own.</summary>
			public string Source;
			public int Start;
			public int Count;
			public string Indent;
			/// <summary>With <see cref="Indent"/>: the whitespace after the copied line's text.</summary>
			public string Trail = "";
			/// <summary>With <see cref="Indent"/>: what to keep, drop and put in on the copied text (<see cref="KccPatch.EditScript"/>). Patch format 2.</summary>
			public string Edit;
			public string[] Literal;
		}

		/// <summary>A path a generated file may have: in the project's Assets folder, without "." or ".." parts.</summary>
		public static bool IsProjectPath(string path)
		{
			if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || path.IndexOf('\\') >= 0 || path.IndexOf(':') >= 0)
			{
				return false;
			}
			foreach (string part in path.Split('/'))
			{
				if (part.Length == 0 || part == "." || part == "..")
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The oldest format that holds this patch: 2 for generated files, other originals named, or edits; else 1.</summary>
		public int RequiredFormat
		{
			get
			{
				foreach (Entry entry in Entries)
				{
					if (entry.Project)
					{
						return 2;
					}
					foreach (Op op in entry.Ops)
					{
						if (op.Source != null || op.Edit != null)
						{
							return 2;
						}
					}
				}
				return 1;
			}
		}

		private const string Magic = "FISHMMO-KCC-PATCH";

		public static KccPatchFile Load(string path) => Parse(File.ReadAllText(path, new UTF8Encoding(false)));

		public void Save(string path) => File.WriteAllText(path, Write(), new UTF8Encoding(false));

		public string Write()
		{
			var w = new StringBuilder();
			int format = RequiredFormat;
			w.Append(Magic).Append(' ').Append(format).Append('\n');
			w.Append("# FishMMO's changes to the Kinematic Character Controller (Asset Store, Philippe St-Amand). It holds no\n");
			w.Append("# line of KCC itself: every original line is copied from the user's own download. Made by\n");
			w.Append("# FishMMO > Kinematic Character Controller > Build Patch From Working Copy; do not edit by hand.\n");
			if (format >= 2)
			{
				w.Append("# \"generate\" files are FishMMO's own, outside KCC's folder, made the same way from lines of KCC's scripts;\n");
				w.Append("# \"edit\" keeps (=n) or drops (-n) runs of a copied line's characters and puts in (+n:) FishMMO's own.\n");
			}
			w.Append("upstream-version ").Append(UpstreamVersion).Append('\n');
			foreach (KeyValuePair<string, string> source in SourceHashes)
			{
				w.Append("source ").Append(source.Value).Append(' ').Append(source.Key).Append('\n');
			}
			foreach (Entry entry in Entries)
			{
				w.Append(entry.Project ? "generate " : "file ").Append(entry.Path).Append('\n');
				// "-": a file of FishMMO's own, with no original.
				w.Append("from ").Append(entry.From ?? "-").Append('\n');
				w.Append("sha256 ").Append(entry.Sha256).Append('\n');
				if (entry.Whole)
				{
					w.Append("whole\n");
				}
				else
				{
					w.Append("indent ").Append(entry.Indent == KccPatch.IndentMode.Tabs ? "tabs" : "keep").Append('\n');
					w.Append("eol ").Append(entry.Crlf ? "crlf" : "lf").Append('\n');
					w.Append("bom ").Append(entry.Bom ? 1 : 0).Append('\n');
				}
				if (!entry.Whole)
				{
					string source = null;
					foreach (Op op in entry.Ops)
					{
						if (op.Literal == null && op.Source != source)
						{
							// The original the steps below copy from ("-": the entry's own).
							source = op.Source;
							w.Append("use ").Append(source ?? "-").Append('\n');
						}
						if (op.Literal != null)
						{
							AppendLines(w, "text", op.Literal);
						}
						else if (op.Edit != null)
						{
							w.Append("edit ").Append(op.Start).Append(' ').Append(Spell(op.Indent)).Append(' ').Append(Spell(op.Trail)).Append(' ').Append(op.Edit).Append('\n');
						}
						else if (op.Indent != null)
						{
							// The whitespace spelled t (tab), s (space) and r (CR), "-" for none.
							w.Append("line ").Append(op.Start).Append(' ').Append(Spell(op.Indent)).Append(' ').Append(Spell(op.Trail)).Append('\n');
						}
						else
						{
							w.Append("copy ").Append(op.Start).Append(' ').Append(op.Count).Append('\n');
						}
					}
				}
				w.Append("end\n");
			}
			return w.ToString();
		}

		private static string Spell(string whitespace) =>
			whitespace.Length == 0 ? "-" : whitespace.Replace('\t', 't').Replace(' ', 's').Replace('\r', 'r');

		private static string Unspell(string spelled, string line)
		{
			if (spelled == "-")
			{
				return "";
			}
			if (spelled.Length == 0 || spelled.Trim('t', 's', 'r').Length > 0)
			{
				throw new KccPatchException($"'{line}' has bad whitespace: the patch is damaged.");
			}
			return spelled.Replace('t', '\t').Replace('s', ' ').Replace('r', '\r');
		}

		private static void AppendLines(StringBuilder w, string directive, string[] lines)
		{
			w.Append(directive).Append(' ').Append(lines.Length).Append('\n');
			foreach (string line in lines)
			{
				w.Append(line).Append('\n');
			}
		}

		public static KccPatchFile Parse(string text)
		{
			// Split on LF only: a line of FishMMO's may hold any other character.
			string[] lines = text.Split('\n');
			int at = 0;
			string Next()
			{
				if (at >= lines.Length)
				{
					throw new KccPatchException("The patch ends early: it is damaged.");
				}
				return lines[at++];
			}
			string[] Take(int count)
			{
				var taken = new string[count];
				for (int i = 0; i < count; ++i)
				{
					taken[i] = Next();
				}
				return taken;
			}
			static (string, string) Split(string line)
			{
				int space = line.IndexOf(' ');
				return space < 0 ? (line, "") : (line.Substring(0, space), line.Substring(space + 1));
			}

			(string magic, string version) = Split(Next());
			if (magic != Magic)
			{
				throw new KccPatchException("Not a FishMMO KCC patch.");
			}
			if (!int.TryParse(version, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int format) ||
				format < KccPatch.OldestFormat || format > KccPatch.Format)
			{
				throw new KccPatchException($"The patch is format {version}; this tool reads formats {KccPatch.OldestFormat} to {KccPatch.Format}. Update FishMMO.");
			}
			var patch = new KccPatchFile();
			Entry entry = null;
			// The original the next copy, line or edit reads ("use"; null: the entry's own).
			string source = null;
			Entry Format2(Entry of, string directive) => format >= 2
				? Require(of)
				: throw new KccPatchException($"'{directive}' needs patch format 2, but the patch says format {format}: it is damaged.");
			while (at < lines.Length)
			{
				string line = Next();
				if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
				{
					continue;
				}
				(string directive, string rest) = Split(line);
				switch (directive)
				{
					case "upstream-version":
						patch.UpstreamVersion = rest;
						break;
					case "source":
						(string hash, string path) = Split(rest);
						patch.SourceHashes[path] = hash;
						break;
					case "file":
						entry = new Entry { Path = rest };
						source = null;
						break;
					case "generate":
						if (format < 2 || !IsProjectPath(rest))
						{
							throw new KccPatchException($"'{line}' is not a file in the project's Assets folder (or needs patch format 2): the patch is damaged.");
						}
						entry = new Entry { Path = rest, Project = true };
						source = null;
						break;
					case "use":
						Format2(entry, directive);
						source = rest == "-" ? null : rest.Length > 0 ? rest : throw new KccPatchException($"'{line}' names no original: the patch is damaged.");
						break;
					case "from":
						Require(entry).From = rest;
						break;
					case "sha256":
						Require(entry).Sha256 = rest;
						break;
					case "whole":
						Require(entry).Whole = true;
						break;
					case "indent":
						Require(entry).Indent = rest == "tabs" ? KccPatch.IndentMode.Tabs : KccPatch.IndentMode.Keep;
						break;
					case "eol":
						Require(entry).Crlf = rest == "crlf";
						break;
					case "bom":
						Require(entry).Bom = rest == "1";
						break;
					case "text":
						Require(entry).Ops.Add(new Op { Literal = Take(Count(rest)) });
						break;
					case "line":
						(string index, string spaces) = Split(rest);
						(string indent, string trail) = Split(spaces);
						Require(entry).Ops.Add(new Op { Source = source, Start = Count(index), Count = 1, Indent = Unspell(indent, line), Trail = Unspell(trail, line) });
						break;
					case "edit":
						(string editIndex, string editRest) = Split(rest);
						(string editIndent, string editAfter) = Split(editRest);
						(string editTrail, string edit) = Split(editAfter);
						Format2(entry, directive).Ops.Add(new Op
						{
							Source = source, Start = Count(editIndex), Count = 1,
							Indent = Unspell(editIndent, line), Trail = Unspell(editTrail, line),
							Edit = edit.Length > 0 ? edit : throw new KccPatchException($"'{line}' has no edit: the patch is damaged."),
						});
						break;
					case "copy":
						(string start, string count) = Split(rest);
						Require(entry).Ops.Add(new Op { Source = source, Start = Count(start), Count = Count(count) });
						break;
					case "end":
						Entry done = Require(entry);
						if (done.From == null || done.Sha256 == null || (done.Whole && (done.From == "-" || done.Project)))
						{
							throw new KccPatchException($"The patch's entry for {done.Path} is incomplete: it is damaged.");
						}
						if (done.From == "-")
						{
							done.From = null;
						}
						patch.Entries.Add(done);
						entry = null;
						break;
					default:
						throw new KccPatchException($"Unknown line in the patch: '{line}'.");
				}
			}
			if (entry != null)
			{
				throw new KccPatchException($"The patch's entry for {entry.Path} has no end: it is damaged.");
			}
			return patch;
		}

		private static Entry Require(Entry entry) => entry ?? throw new KccPatchException("A patch line comes before any 'file' line: the patch is damaged.");

		private static int Count(string text) =>
			int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int value)
				? value
				: throw new KccPatchException($"'{text}' is not a count: the patch is damaged.");
	}

	/// <summary>The original KCC files, read from the Asset Store package or from a copy of it imported into a project.</summary>
	public sealed class KccSource
	{
		/// <summary>Where the files came from, for messages.</summary>
		public readonly string Description;
		/// <summary>The package's version from its Asset Store header, or null (an imported folder, a package without one).</summary>
		public readonly string Version;
		private readonly Dictionary<string, byte[]> files;

		private KccSource(string description, Dictionary<string, byte[]> files, string version = null)
		{
			Description = description;
			this.files = files;
			Version = version;
		}

		/// <summary>The original file at <paramref name="path"/> (relative to <see cref="KccPatch.PackageRoot"/>).</summary>
		public bool TryGet(string path, out byte[] bytes) => files.TryGetValue(path, out bytes);

		/// <summary>The original file at <paramref name="path"/>; throws when the source has none.</summary>
		public byte[] Get(string path) => TryGet(path, out byte[] bytes) ? bytes : throw new KccPatchException($"{Description} has no {KccPatch.PackageRoot}/{path}.");

		/// <summary>Every file's path (relative to <see cref="KccPatch.PackageRoot"/>, .meta files too), in ordinal order.</summary>
		public List<string> Paths
		{
			get
			{
				var paths = new List<string>(files.Keys);
				paths.Sort(StringComparer.Ordinal);
				return paths;
			}
		}

		/// <summary>A .unitypackage file, or a folder holding the imported KCC (its Core folder inside).</summary>
		public static KccSource Open(string path) => Directory.Exists(path) ? FromFolder(path) : FromUnityPackage(path);

		/// <summary>The KCC folder as the package imports it (<see cref="KccPatch.PackageRoot"/>).</summary>
		public static KccSource FromFolder(string folder)
		{
			var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
			if (!Directory.Exists(folder))
			{
				throw new KccPatchException($"There is no folder {folder}.");
			}
			// Every file with its .meta, as the package names them (a folder's .meta too).
			foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
			{
				files[file.Substring(folder.Length).TrimStart('/', '\\').Replace('\\', '/')] = File.ReadAllBytes(file);
			}
			return new KccSource($"the folder {folder}", files);
		}

		/// <summary>
		/// A .unitypackage: a gzipped tar of one folder per asset (named by GUID) holding the asset, its .meta and a
		/// "pathname" file with the asset's project path.
		/// </summary>
		public static KccSource FromUnityPackage(string package)
		{
			if (!File.Exists(package))
			{
				throw new KccPatchException($"There is no file {package}.");
			}
			var assets = new Dictionary<string, byte[]>(StringComparer.Ordinal);
			var metas = new Dictionary<string, byte[]>(StringComparer.Ordinal);
			var paths = new Dictionary<string, string>(StringComparer.Ordinal);
			try
			{
				using (FileStream file = File.OpenRead(package))
				using (var gzip = new GZipStream(file, CompressionMode.Decompress))
				{
					foreach ((string name, byte[] data) in ReadTar(gzip))
					{
						int slash = name.IndexOf('/');
						if (slash <= 0)
						{
							continue;
						}
						string guid = name.Substring(0, slash);
						string part = name.Substring(slash + 1);
						if (part == "pathname")
						{
							string text = Encoding.UTF8.GetString(data);
							int end = text.IndexOfAny(new[] { '\r', '\n' });
							paths[guid] = (end < 0 ? text : text.Substring(0, end)).Trim();
						}
						else if (part == "asset")
						{
							assets[guid] = data;
						}
						else if (part == "asset.meta")
						{
							metas[guid] = data;
						}
					}
				}
			}
			catch (InvalidDataException e)
			{
				throw new KccPatchException($"{package} is not a readable .unitypackage ({e.Message}).");
			}
			var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
			string prefix = KccPatch.PackageRoot + "/";
			foreach (KeyValuePair<string, string> path in paths)
			{
				if (!path.Value.StartsWith(prefix, StringComparison.Ordinal))
				{
					continue;
				}
				string relative = path.Value.Substring(prefix.Length);
				if (assets.TryGetValue(path.Key, out byte[] data))
				{
					files[relative] = data;
				}
				// A folder has a .meta and no asset.
				if (metas.TryGetValue(path.Key, out byte[] meta))
				{
					files[relative + ".meta"] = meta;
				}
			}
			string version = AssetStoreVersion(package);
			return new KccSource($"the package {package}" + (version != null ? $" (version {version})" : ""), files, version);
		}

		/// <summary>
		/// The "version" an Asset Store package records in its gzip header's extra field (a JSON description); null when
		/// there is none. Read as text: the patch engine takes no JSON library.
		/// </summary>
		private static string AssetStoreVersion(string package)
		{
			try
			{
				using (FileStream file = File.OpenRead(package))
				{
					var header = new byte[12];
					if (file.Read(header, 0, 12) < 12 || header[0] != 0x1F || header[1] != 0x8B || (header[3] & 4) == 0)
					{
						return null;
					}
					int length = header[10] | (header[11] << 8);
					var extra = new byte[length];
					if (file.Read(extra, 0, length) < length)
					{
						return null;
					}
					string text = Encoding.UTF8.GetString(extra);
					const string key = "\"version\":\"";
					int at = text.IndexOf(key, StringComparison.Ordinal);
					int end = at < 0 ? -1 : text.IndexOf('"', at + key.Length);
					return end < 0 ? null : text.Substring(at + key.Length, end - at - key.Length);
				}
			}
			catch (IOException)
			{
				return null;
			}
		}

		/// <summary>The regular files of a tar stream (ustar names, GNU long names; other entries skipped).</summary>
		private static IEnumerable<(string Name, byte[] Data)> ReadTar(Stream stream)
		{
			var header = new byte[512];
			string longName = null;
			while (ReadFully(stream, header, 512))
			{
				if (IsZero(header))
				{
					yield break;
				}
				string name = Field(header, 0, 100);
				string prefix = Field(header, 345, 155);
				long size = Octal(header, 124, 12);
				char type = (char)header[156];
				byte[] data = new byte[size];
				if (!ReadFully(stream, data, (int)size))
				{
					throw new InvalidDataException("the archive ends inside an entry");
				}
				int pad = (int)((512 - size % 512) % 512);
				if (pad > 0 && !ReadFully(stream, new byte[pad], pad))
				{
					throw new InvalidDataException("the archive ends inside an entry");
				}
				if (type == 'L')
				{
					longName = Encoding.UTF8.GetString(data).TrimEnd('\0');
					continue;
				}
				string full = longName ?? (prefix.Length > 0 ? prefix + "/" + name : name);
				longName = null;
				if (type == '0' || type == '\0')
				{
					yield return (full.StartsWith("./", StringComparison.Ordinal) ? full.Substring(2) : full, data);
				}
			}
		}

		private static bool ReadFully(Stream stream, byte[] buffer, int count)
		{
			int read = 0;
			while (read < count)
			{
				int n = stream.Read(buffer, read, count - read);
				if (n <= 0)
				{
					return read == 0 && count > 0 ? false : throw new InvalidDataException("the archive is cut short");
				}
				read += n;
			}
			return true;
		}

		private static bool IsZero(byte[] block)
		{
			foreach (byte b in block)
			{
				if (b != 0)
				{
					return false;
				}
			}
			return true;
		}

		private static string Field(byte[] header, int offset, int length)
		{
			int end = offset;
			while (end < offset + length && header[end] != 0)
			{
				end++;
			}
			return Encoding.UTF8.GetString(header, offset, end - offset);
		}

		private static long Octal(byte[] header, int offset, int length)
		{
			long value = 0;
			for (int i = offset; i < offset + length; ++i)
			{
				byte c = header[i];
				if (c == 0 || c == ' ')
				{
					if (value > 0)
					{
						break;
					}
					continue;
				}
				if (c < '0' || c > '7')
				{
					throw new InvalidDataException("a tar header has a bad size");
				}
				value = value * 8 + (c - '0');
			}
			return value;
		}
	}
}
