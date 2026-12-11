using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FishMMO.Installer
{
	/// <summary>One configuration file read from disk: a sysctl.d file, <c>/etc/sysctl.conf</c> or a udev rule.</summary>
	/// <param name="Directory">The directory it was found in, without a trailing slash.</param>
	/// <param name="FileName">The bare file name. Same-named files mask each other across directories.</param>
	/// <param name="Content">The file's full text.</param>
	public sealed record SwappinessConfigFile(string Directory, string FileName, string Content)
	{
		/// <summary>Directory and file name joined with a forward slash (these are always Linux paths).</summary>
		public string FullPath => Directory.TrimEnd('/') + "/" + FileName;
	}

	/// <summary>
	/// Detection and text rewriting for the kernel swappiness tuning. Touches nothing: every
	/// method takes text and returns text, so the rules can be asserted without a Linux host.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A high <c>vm.swappiness</c> lets the kernel swap out memory a busy game server is using, and
	/// faulting it back in stalls the server's frame for whole seconds. Distributions set the value
	/// in three places, and all three are covered here:
	/// </para>
	/// <list type="bullet">
	///   <item>sysctl.d files. systemd-sysctl and <c>sysctl --system</c> merge the directories by
	///   file name (a name in an earlier directory masks the same name in a later one), sort the
	///   result by name, and apply it in that order, so the last file to set a key wins.</item>
	///   <item><c>/etc/sysctl.conf</c>, which <c>sysctl --system</c> applies after every sysctl.d
	///   file whatever the names (Debian and Ubuntu also link it in as <c>99-sysctl.conf</c>).</item>
	///   <item>udev rules with <c>SYSCTL{vm.swappiness}="N"</c>, which run when a device appears,
	///   after boot-time sysctl. CachyOS sets 150 this way when zram starts, overriding every
	///   sysctl file. A rule is overridden by a rule of the same name in <c>/etc/udev/rules.d</c>.</item>
	/// </list>
	/// </remarks>
	public static class SwappinessPlanner
	{
		/// <summary>
		/// Marks every file this installer writes or edits. The same marker
		/// <see cref="LinuxConfigHardeningHelper"/> uses, repeated here so this file compiles on its own.
		/// </summary>
		public const string ManagedMarker = "# fishmmo-managed";

		/// <summary>
		/// Suffix of the one-time backup beside a file edited in place. The same suffix
		/// <see cref="LinuxConfigHardeningHelper"/> uses, repeated here so this file compiles on its own.
		/// </summary>
		public const string BackupSuffix = ".pre-fishmmo.bak";

		/// <summary>The recommended value for a FishMMO server.</summary>
		public const int DefaultValue = 10;

		/// <summary>Lowest value the kernel accepts.</summary>
		public const int MinValue = 0;

		/// <summary>Highest value the kernel accepts.</summary>
		public const int MaxValue = 200;

		/// <summary>The live value.</summary>
		public const string ProcSwappinessPath = "/proc/sys/vm/swappiness";

		/// <summary>The kernel's list of active swap areas.</summary>
		public const string ProcSwapsPath = "/proc/swaps";

		/// <summary>Applied by <c>sysctl --system</c> after every sysctl.d file.</summary>
		public const string SysctlConfPath = "/etc/sysctl.conf";

		/// <summary>Where the drop-in is written.</summary>
		public const string EtcSysctlDirectory = "/etc/sysctl.d";

		/// <summary>Where udev overrides are written.</summary>
		public const string EtcUdevRulesDirectory = "/etc/udev/rules.d";

		/// <summary>The drop-in's name when nothing else needs it to sort later.</summary>
		public const string DefaultSysctlFileName = "99-fishmmo.conf";

		/// <summary>sysctl.d directories, highest precedence first.</summary>
		public static readonly IReadOnlyList<string> SysctlDirectories = new[]
		{
			"/etc/sysctl.d",
			"/run/sysctl.d",
			"/usr/local/lib/sysctl.d",
			"/usr/lib/sysctl.d",
			"/lib/sysctl.d",
		};

		/// <summary>udev rule directories, highest precedence first.</summary>
		public static readonly IReadOnlyList<string> UdevRuleDirectories = new[]
		{
			"/etc/udev/rules.d",
			"/run/udev/rules.d",
			"/usr/local/lib/udev/rules.d",
			"/usr/lib/udev/rules.d",
			"/lib/udev/rules.d",
		};

		/// <summary>
		/// Names the drop-in may take, in order of preference. Each sorts after the one before it,
		/// so the first that sorts after every other file setting swappiness is the one used.
		/// </summary>
		public static readonly IReadOnlyList<string> SysctlFileNameCandidates = new[]
		{
			DefaultSysctlFileName,
			"99-zz-fishmmo.conf",
			"zz-fishmmo.conf",
			"zzzz-fishmmo.conf",
		};

		/// <summary>Directories where tuned keeps profiles, highest precedence first.</summary>
		public static readonly IReadOnlyList<string> TunedProfileDirectories = new[]
		{
			"/etc/tuned/profiles",
			"/etc/tuned",
			"/usr/lib/tuned/profiles",
			"/usr/lib/tuned",
		};

		/// <summary>tuned's daemon settings, which say whether system sysctl files are re-applied after a profile.</summary>
		public const string TunedMainConfPath = "/etc/tuned/tuned-main.conf";

		/// <summary>
		/// A udev <c>SYSCTL{vm.swappiness}</c> assignment. <c>==</c> and <c>!=</c> are match keys,
		/// not assignments, and are left alone.
		/// </summary>
		private static readonly Regex UdevAssignment = new(
			@"(?<head>SYSCTL\{vm[./]swappiness\}\s*:?=(?!=)\s*"")(?<value>[^""]*)(?<tail>"")",
			RegexOptions.CultureInvariant);

		/// <summary>A sysctl assignment line: optional leading <c>-</c> (ignore errors), dotted or slashed key.</summary>
		private static readonly Regex SysctlAssignment = new(
			@"^(?<head>\s*-?\s*vm[./]swappiness\s*=\s*)(?<value>.*?)(?<tail>\s*)$",
			RegexOptions.CultureInvariant);

		// ──────────────────────────────────────────────────────────────────────
		//  Values
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Parses an operator's or manifest's value. Empty text means <paramref name="defaultValue"/>.
		/// </summary>
		/// <returns>False when the text is not a whole number from 0 to 200.</returns>
		public static bool TryParseValue(string? text, int defaultValue, out int value)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				value = defaultValue;
				return defaultValue >= MinValue && defaultValue <= MaxValue;
			}

			if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
				value >= MinValue && value <= MaxValue)
			{
				return true;
			}

			value = defaultValue;
			return false;
		}

		/// <summary>True when <paramref name="text"/> holds the same number as <paramref name="value"/>.</summary>
		public static bool SameValue(string? text, int value) =>
			int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) && parsed == value;

		// ──────────────────────────────────────────────────────────────────────
		//  Detection
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>True when the file carries <see cref="ManagedMarker"/>, i.e. this installer wrote or edited it.</summary>
		public static bool IsManaged(string content) =>
			SplitLines(content).Any(line => line.TrimStart().StartsWith(ManagedMarker, StringComparison.Ordinal));

		/// <summary>
		/// The value a sysctl file gives <c>vm.swappiness</c>: the last assignment in the file, or null
		/// when it sets none. Comments (<c>#</c>, <c>;</c>), spaces around <c>=</c>, a slashed key and
		/// a leading <c>-</c> are all handled.
		/// </summary>
		public static string? ParseSysctlSwappiness(string content)
		{
			string? value = null;
			foreach (string rawLine in SplitLines(content))
			{
				if (IsSysctlComment(rawLine))
				{
					continue;
				}

				Match match = SysctlAssignment.Match(rawLine.TrimEnd('\r'));
				if (match.Success)
				{
					value = match.Groups["value"].Value.Trim();
				}
			}
			return value;
		}

		/// <summary>
		/// Every value a udev rules file assigns with <c>SYSCTL{vm.swappiness}="N"</c>, in file order.
		/// Commented-out lines are ignored.
		/// </summary>
		public static IReadOnlyList<string> FindUdevSwappinessValues(string content)
		{
			var values = new List<string>();
			foreach (string line in SplitLines(content))
			{
				if (IsUdevComment(line))
				{
					continue;
				}

				foreach (Match match in UdevAssignment.Matches(line))
				{
					values.Add(match.Groups["value"].Value);
				}
			}
			return values;
		}

		/// <summary>
		/// The files that are actually read: for each file name, the copy in the highest-precedence
		/// directory. Sorted by name, which is the order they are applied in.
		/// </summary>
		/// <param name="files">Every file found, in any directory.</param>
		/// <param name="directoryPrecedence">Directories, highest precedence first.</param>
		public static IReadOnlyList<SwappinessConfigFile> ResolveEffective(
			IEnumerable<SwappinessConfigFile> files, IReadOnlyList<string> directoryPrecedence)
		{
			return files
				.GroupBy(f => f.FileName, StringComparer.Ordinal)
				.Select(group => group.OrderBy(f => Precedence(f.Directory, directoryPrecedence)).First())
				.OrderBy(f => f.FileName, StringComparer.Ordinal)
				.ToList();
		}

		/// <summary>
		/// The file <paramref name="file"/> masks: the same name in the next directory down, or null.
		/// For an override in <c>/etc</c> this is the distribution's original.
		/// </summary>
		public static SwappinessConfigFile? FindShadowed(
			IEnumerable<SwappinessConfigFile> files, SwappinessConfigFile file, IReadOnlyList<string> directoryPrecedence)
		{
			int own = Precedence(file.Directory, directoryPrecedence);
			return files
				.Where(f => f.FileName.Equals(file.FileName, StringComparison.Ordinal))
				.Where(f => Precedence(f.Directory, directoryPrecedence) > own)
				.OrderBy(f => Precedence(f.Directory, directoryPrecedence))
				.FirstOrDefault();
		}

		/// <summary>
		/// Picks the drop-in's name: the first of <see cref="SysctlFileNameCandidates"/> that sorts
		/// after every other sysctl.d file setting swappiness, so the drop-in is applied last.
		/// </summary>
		/// <param name="competitorFileNames">
		/// Names of the effective sysctl.d files that set swappiness and are not this installer's.
		/// A file with the chosen name itself is not a competitor: the drop-in replaces it.
		/// </param>
		/// <returns>The name, or null when even the last candidate would not sort last.</returns>
		public static string? ChooseSysctlFileName(IEnumerable<string> competitorFileNames)
		{
			List<string> competitors = competitorFileNames.ToList();
			foreach (string candidate in SysctlFileNameCandidates)
			{
				bool sortsLast = competitors
					.Where(name => !name.Equals(candidate, StringComparison.Ordinal))
					.All(name => string.CompareOrdinal(name, candidate) < 0);
				if (sortsLast)
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>
		/// The file whose value <c>sysctl --system</c> leaves in place: the last sysctl.d file (by
		/// name) to set swappiness, unless <c>/etc/sysctl.conf</c> sets it, which is applied after them all.
		/// </summary>
		/// <param name="effectiveSysctlFiles">The output of <see cref="ResolveEffective"/> for sysctl.d.</param>
		/// <param name="sysctlConf"><c>/etc/sysctl.conf</c>, or null when absent.</param>
		public static SwappinessConfigFile? PredictSysctlSystemWinner(
			IEnumerable<SwappinessConfigFile> effectiveSysctlFiles, SwappinessConfigFile? sysctlConf)
		{
			if (sysctlConf != null && ParseSysctlSwappiness(sysctlConf.Content) != null)
			{
				return sysctlConf;
			}

			return effectiveSysctlFiles
				.OrderBy(f => f.FileName, StringComparer.Ordinal)
				.LastOrDefault(f => ParseSysctlSwappiness(f.Content) != null);
		}

		/// <summary>The zram devices in <c>/proc/swaps</c>, each with its use, e.g. <c>/dev/zram0 (10210452 of 31935484 KiB used)</c>.</summary>
		public static IReadOnlyList<string> ParseZramSwaps(string procSwaps)
		{
			var devices = new List<string>();
			foreach (string line in SplitLines(procSwaps).Skip(1))
			{
				string[] fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
				if (fields.Length >= 4 && fields[0].StartsWith("/dev/zram", StringComparison.Ordinal))
				{
					devices.Add($"{fields[0]} ({fields[3]} of {fields[2]} KiB used)");
				}
			}
			return devices;
		}

		/// <summary>The profile name(s) in <c>tuned-adm active</c> output, or null when none is active.</summary>
		public static string? ParseTunedActiveProfile(string output)
		{
			const string prefix = "Current active profile:";
			foreach (string line in SplitLines(output))
			{
				string trimmed = line.Trim();
				if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				{
					string name = trimmed[prefix.Length..].Trim();
					return name.Length == 0 ? null : name;
				}
			}
			return null;
		}

		/// <summary>
		/// tuned's <c>reapply_sysctl</c>: when true (tuned's default), tuned applies the system sysctl
		/// files again after its profile, so the drop-in still wins over the profile.
		/// </summary>
		public static bool ParseTunedReapplySysctl(string? tunedMainConf)
		{
			bool reapply = true;
			foreach (string line in SplitLines(tunedMainConf ?? string.Empty))
			{
				string trimmed = line.Trim();
				if (trimmed.StartsWith('#') || !trimmed.StartsWith("reapply_sysctl", StringComparison.Ordinal))
				{
					continue;
				}

				int equals = trimmed.IndexOf('=');
				if (equals < 0)
				{
					continue;
				}

				string value = trimmed[(equals + 1)..].Trim().ToLowerInvariant();
				reapply = value is "1" or "true" or "yes" or "on";
			}
			return reapply;
		}

		/// <summary>
		/// The <c>vm.swappiness</c> a tuned profile sets in its <c>[sysctl]</c> section, and the
		/// profiles it includes from <c>[main]</c> (which it overrides).
		/// </summary>
		public static (string? Swappiness, IReadOnlyList<string> Includes) ParseTunedProfile(string content)
		{
			string? swappiness = null;
			var includes = new List<string>();
			string section = string.Empty;

			foreach (string line in SplitLines(content))
			{
				string trimmed = line.Trim();
				if (trimmed.Length == 0 || trimmed.StartsWith('#'))
				{
					continue;
				}

				if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
				{
					section = trimmed[1..^1].Trim();
					continue;
				}

				int equals = trimmed.IndexOf('=');
				if (equals < 0)
				{
					continue;
				}

				string key = trimmed[..equals].Trim();
				string value = trimmed[(equals + 1)..].Trim();

				if (section == "main" && key == "include")
				{
					includes.AddRange(value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
				}
				else if (section == "sysctl" && key.Replace('/', '.') == "vm.swappiness")
				{
					swappiness = value;
				}
			}

			return (swappiness, includes);
		}

		// ──────────────────────────────────────────────────────────────────────
		//  Text written to disk
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>The drop-in this installer owns in <c>/etc/sysctl.d</c>.</summary>
		public static string BuildSysctlDropIn(int value)
		{
			var builder = new StringBuilder();
			builder.Append(ManagedMarker).Append(": FishMMO server swappiness. Keeps game-server memory in RAM so busy servers\n");
			builder.Append("# are not swapped out and do not stall when it is read back. Under real memory pressure the\n");
			builder.Append("# kernel drops file cache first, so disk reads may rise. Remove it from the installer's Uninstall menu.\n");
			builder.Append("vm.swappiness = ").Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
			return builder.ToString();
		}

		/// <summary>
		/// A sysctl file that is not this installer's, edited in place: every swappiness assignment
		/// takes <paramref name="value"/> (one is appended if there is none), and a marker comment is
		/// added. Everything else is kept as it was.
		/// </summary>
		public static string RewriteSysctlSwappiness(string content, int value, string fileName)
		{
			string text = value.ToString(CultureInfo.InvariantCulture);
			bool replaced = false;
			var lines = SplitLines(StripManagedLines(content)).ToList();

			for (int i = 0; i < lines.Count; i++)
			{
				if (IsSysctlComment(lines[i]))
				{
					continue;
				}

				string carriage = lines[i].EndsWith('\r') ? "\r" : string.Empty;
				Match match = SysctlAssignment.Match(lines[i].TrimEnd('\r'));
				if (match.Success)
				{
					lines[i] = match.Groups["head"].Value + text + match.Groups["tail"].Value + carriage;
					replaced = true;
				}
			}

			string body = string.Join('\n', lines);
			if (!replaced)
			{
				if (body.Length > 0 && !body.EndsWith('\n'))
				{
					body += "\n";
				}
				body += $"vm.swappiness = {text}\n";
			}

			return InPlaceComment(fileName) + "\n" + body;
		}

		/// <summary>
		/// Every <c>SYSCTL{vm.swappiness}="N"</c> assignment set to <paramref name="value"/>, and
		/// nothing else changed: other keys, actions, comments and line continuations stay as they are.
		/// </summary>
		public static string ReplaceUdevSwappiness(string content, int value)
		{
			string text = value.ToString(CultureInfo.InvariantCulture);
			IEnumerable<string> lines = SplitLines(content).Select(line => IsUdevComment(line)
				? line
				: UdevAssignment.Replace(line, m => m.Groups["head"].Value + text + m.Groups["tail"].Value));
			return string.Join('\n', lines);
		}

		/// <summary>
		/// A udev override for <c>/etc/udev/rules.d</c> with the same name as
		/// <paramref name="originalPath"/>: the original rule text with only the swappiness value
		/// changed, under a marker comment that says where it came from.
		/// </summary>
		public static string BuildUdevOverride(string originalContent, string originalPath, int value)
		{
			string comment = ManagedMarker +
				": FishMMO server swappiness, keeps game-server memory in RAM. Same as " + originalPath +
				" except the SYSCTL{vm.swappiness} value; delete this file to undo.";
			return comment + "\n" + ReplaceUdevSwappiness(StripManagedLines(originalContent), value);
		}

		/// <summary>
		/// A udev rule in <c>/etc/udev/rules.d</c> edited in place: only the swappiness value changed,
		/// under a marker comment naming the backup beside it.
		/// </summary>
		public static string BuildUdevInPlaceEdit(string content, string fileName, int value) =>
			InPlaceComment(fileName) + "\n" + ReplaceUdevSwappiness(StripManagedLines(content), value);

		/// <summary>The text with every line carrying <see cref="ManagedMarker"/> removed, so a rewrite does not stack comments.</summary>
		public static string StripManagedLines(string content) =>
			string.Join('\n', SplitLines(content)
				.Where(line => !line.TrimStart().StartsWith(ManagedMarker, StringComparison.Ordinal)));

		// ──────────────────────────────────────────────────────────────────────
		//  Helpers
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>The marker comment for a file edited in place.</summary>
		private static string InPlaceComment(string fileName) =>
			ManagedMarker + ": FishMMO server swappiness, keeps game-server memory in RAM. Only the swappiness " +
			"value was changed; the original is saved beside this file as " + fileName + BackupSuffix + ".";

		/// <summary>Index of <paramref name="directory"/> in the precedence list; unknown directories rank last.</summary>
		private static int Precedence(string directory, IReadOnlyList<string> directoryPrecedence)
		{
			string trimmed = directory.TrimEnd('/');
			for (int i = 0; i < directoryPrecedence.Count; i++)
			{
				if (directoryPrecedence[i].TrimEnd('/').Equals(trimmed, StringComparison.Ordinal))
				{
					return i;
				}
			}
			return int.MaxValue;
		}

		/// <summary>Splits on <c>\n</c> only, so a <c>\r</c> stays on its line and joining with <c>\n</c> restores the text exactly.</summary>
		private static string[] SplitLines(string content) => content.Split('\n');

		/// <summary>sysctl comment or blank line.</summary>
		private static bool IsSysctlComment(string line)
		{
			string trimmed = line.Trim();
			return trimmed.Length == 0 || trimmed.StartsWith('#') || trimmed.StartsWith(';');
		}

		/// <summary>udev comment line.</summary>
		private static bool IsUdevComment(string line) => line.TrimStart().StartsWith('#');
	}
}
