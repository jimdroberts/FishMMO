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
	/// FishMMO's changes and none of KCC's own text.
	/// </para>
	/// <para>
	/// This file uses nothing but the base class library: Unity's editor tool and the FishMMO-Installer (which links this
	/// file) share it, so the patch can be applied before Unity first opens the project.
	/// </para>
	/// </remarks>
	public static class KccPatch
	{
		/// <summary>The patch format this engine reads and writes.</summary>
		public const int Format = 1;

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

		// ── Applying ───────────────────────────────────────────────────────────────

		/// <summary>
		/// Writes FishMMO's KCC files (and their .meta files, which keep the package's GUIDs) under
		/// <paramref name="installRoot"/>, from <paramref name="source"/>, then removes the package's samples there (an
		/// import from the Asset Store brings them; they do not compile against FishMMO's KCC). Files already correct are
		/// left alone. Throws <see cref="KccPatchException"/> when the source is not the version the patch was made from.
		/// </summary>
		public static ApplyResult Apply(KccPatchFile patch, KccSource source, string installRoot)
		{
			var built = BuildOutputs(patch, source);
			var result = new ApplyResult();
			// Every .meta first: a Unity editor that sees a file before its meta gives it a new GUID.
			built.Sort((a, b) => IsMeta(b.Entry.Path).CompareTo(IsMeta(a.Entry.Path)));
			foreach (var output in built)
			{
				string path = Target(installRoot, output.Entry.Path);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				(WriteIfDifferent(path, output.Bytes) ? result.Written : result.Unchanged).Add(output.Entry.Path);
			}
			RemoveSamples(patch, installRoot, result.Removed);
			WriteStamp(patch, installRoot);
			return result;
		}

		private static bool IsMeta(string path) => path.EndsWith(".meta", StringComparison.Ordinal);

		/// <summary>An entry's file under <paramref name="installRoot"/>.</summary>
		private static string Target(string installRoot, string path) => Path.Combine(installRoot, path);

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
					if (!lines.TryGetValue((entry.From ?? "", entry.Indent, entry.Crlf), out string[] from))
					{
						from = original.Length == 0 ? Array.Empty<string>() : SourceLines(original, entry.Indent, entry.Crlf);
						lines[(entry.From ?? "", entry.Indent, entry.Crlf)] = from;
					}
					var text = new List<string>();
					foreach (KccPatchFile.Op op in entry.Ops)
					{
						if (op.Literal != null)
						{
							text.AddRange(op.Literal);
							continue;
						}
						if (op.Indent != null)
						{
							if (op.Start < 0 || op.Start >= from.Length)
							{
								throw new KccPatchException($"The patch re-indents line {op.Start + 1} of {entry.From}, which has {from.Length}: the patch is damaged.");
							}
							text.Add(op.Indent + Core(from[op.Start]) + op.Trail);
							continue;
						}
						if (op.Start < 0 || op.Count < 0 || op.Start + op.Count > from.Length)
						{
							throw new KccPatchException($"The patch copies lines {op.Start + 1}-{op.Start + op.Count} of {entry.From}, which has {from.Length}: the patch is damaged.");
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
				string path = Target(installRoot, entry.Path);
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
			foreach (string path in differing)
			{
				if (!stamped.TryGetValue(path, out string hash) || hash != Sha256(File.ReadAllBytes(Target(installRoot, path))))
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
		/// one FishMMO changed is copied line by line like a source file.
		/// </summary>
		public static KccPatchFile Build(KccSource source, string installRoot, string upstreamVersion,
			IReadOnlyList<(string Path, string From, bool Whole)> outputs = null)
		{
			var patch = new KccPatchFile { UpstreamVersion = upstreamVersion };
			var all = new List<(string Path, string From, bool Whole)>();
			var folders = new SortedSet<string>(StringComparer.Ordinal);
			foreach ((string path, string from, bool whole) in outputs ?? Outputs)
			{
				all.Add((path, from, whole));
				all.Add((path + ".meta", from != null && source.TryGet(from + ".meta", out _) ? from + ".meta" : null, false));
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
					all.Add((folder + ".meta", source.TryGet(folder + ".meta", out _) ? folder + ".meta" : null, false));
				}
			}
			foreach ((string path, string from, bool requestedWhole) in all)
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
				string target = Target(installRoot, path);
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
					Sha256 = Sha256(ours),
				};
				if (whole)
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
			public string Path;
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
		/// <see cref="Start"/> between FishMMO's own whitespace (<see cref="Indent"/> before, <see cref="Trail"/> after);
		/// or insert <see cref="Literal"/>.
		/// </summary>
		public sealed class Op
		{
			public int Start;
			public int Count;
			public string Indent;
			/// <summary>With <see cref="Indent"/>: the whitespace after the copied line's text.</summary>
			public string Trail = "";
			public string[] Literal;
		}

		private const string Magic = "FISHMMO-KCC-PATCH";

		public static KccPatchFile Load(string path) => Parse(File.ReadAllText(path, new UTF8Encoding(false)));

		public void Save(string path) => File.WriteAllText(path, Write(), new UTF8Encoding(false));

		public string Write()
		{
			var w = new StringBuilder();
			w.Append(Magic).Append(' ').Append(KccPatch.Format).Append('\n');
			w.Append("# FishMMO's changes to the Kinematic Character Controller (Asset Store, Philippe St-Amand). It holds no\n");
			w.Append("# line of KCC itself: every original line is copied from the user's own download. Made by\n");
			w.Append("# FishMMO > Kinematic Character Controller > Build Patch From Working Copy; do not edit by hand.\n");
			w.Append("upstream-version ").Append(UpstreamVersion).Append('\n');
			foreach (KeyValuePair<string, string> source in SourceHashes)
			{
				w.Append("source ").Append(source.Value).Append(' ').Append(source.Key).Append('\n');
			}
			foreach (Entry entry in Entries)
			{
				w.Append("file ").Append(entry.Path).Append('\n');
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
					foreach (Op op in entry.Ops)
					{
						if (op.Literal != null)
						{
							AppendLines(w, "text", op.Literal);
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
			if (version != KccPatch.Format.ToString())
			{
				throw new KccPatchException($"The patch is format {version}; this tool reads format {KccPatch.Format}. Update FishMMO.");
			}
			var patch = new KccPatchFile();
			Entry entry = null;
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
						Require(entry).Ops.Add(new Op { Start = Count(index), Count = 1, Indent = Unspell(indent, line), Trail = Unspell(trail, line) });
						break;
					case "copy":
						(string start, string count) = Split(rest);
						Require(entry).Ops.Add(new Op { Start = Count(start), Count = Count(count) });
						break;
					case "end":
						Entry done = Require(entry);
						if (done.From == null || done.Sha256 == null || (done.Whole && done.From == "-"))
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
