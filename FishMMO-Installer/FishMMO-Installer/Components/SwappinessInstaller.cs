using FishMMO.Logging;
using System.Globalization;

namespace FishMMO.Installer
{
	/// <summary>
	/// Kernel memory tuning for a game-server host: sets <c>vm.swappiness</c> so the kernel keeps
	/// game-server memory in RAM. Linux only.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A high swappiness swaps out memory a busy server is still using; faulting it back in stalls
	/// the server for seconds at a time, which players see as frozen frames. CachyOS sets 150 from a
	/// udev rule when zram starts, other distributions 60, and Fedora/RHEL may leave it to a tuned
	/// profile.
	/// </para>
	/// <para>
	/// What it writes, all marked with <see cref="SwappinessPlanner.ManagedMarker"/>:
	/// </para>
	/// <list type="bullet">
	///   <item>A drop-in in <c>/etc/sysctl.d</c> (normally <c>99-fishmmo.conf</c>), named to sort after
	///   every other sysctl.d file that sets swappiness.</item>
	///   <item>For each udev rule that sets swappiness, an override of the same name in
	///   <c>/etc/udev/rules.d</c>: the original with only the value changed. A rule already in
	///   <c>/etc/udev/rules.d</c> is edited in place, its original backed up beside it.</item>
	///   <item><c>/etc/sysctl.conf</c>, edited in place with a backup, only when it sets a different
	///   value: <c>sysctl --system</c> applies it after every sysctl.d file, so no name can beat it.</item>
	/// </list>
	/// <para>
	/// tuned is never changed. With tuned's default <c>reapply_sysctl = 1</c> the system sysctl
	/// files are applied again after the profile, so the drop-in still wins; when that is off and
	/// the profile sets a value, the operator is shown the custom profile to add.
	/// </para>
	/// <para>
	/// All parsing and rewriting is in <see cref="SwappinessPlanner"/>; this class reads, prompts,
	/// writes through sudo and verifies.
	/// </para>
	/// </remarks>
	public static class SwappinessInstaller
	{
		/// <summary>Component name for the CLI, the manifest and results.</summary>
		public const string ComponentName = "swappiness";

		/// <summary>Environment variable a <c>--component swappiness</c> run takes its value from.</summary>
		public const string ValueEnvironmentVariable = "FISHMMO_SWAPPINESS";

		/// <summary>Everything found on this machine that sets or affects swappiness.</summary>
		private sealed class SwappinessScan
		{
			/// <summary>The live value, or null when it could not be read.</summary>
			public string? Current { get; init; }

			/// <summary>Every sysctl.d file found, masked or not.</summary>
			public List<SwappinessConfigFile> AllSysctlFiles { get; } = new();

			/// <summary>The sysctl.d files actually read, sorted by name.</summary>
			public IReadOnlyList<SwappinessConfigFile> EffectiveSysctlFiles { get; set; } = Array.Empty<SwappinessConfigFile>();

			/// <summary><c>/etc/sysctl.conf</c>, when present.</summary>
			public SwappinessConfigFile? SysctlConf { get; set; }

			/// <summary>Every udev rules file found, masked or not.</summary>
			public List<SwappinessConfigFile> AllUdevRules { get; } = new();

			/// <summary>The udev rules files actually read, sorted by name.</summary>
			public IReadOnlyList<SwappinessConfigFile> EffectiveUdevRules { get; set; } = Array.Empty<SwappinessConfigFile>();

			/// <summary>The active tuned profile(s), or null.</summary>
			public string? TunedProfile { get; set; }

			/// <summary>The swappiness the active tuned profile sets, or null.</summary>
			public string? TunedSwappiness { get; set; }

			/// <summary>Whether tuned re-applies the system sysctl files after its profile.</summary>
			public bool TunedReapplySysctl { get; set; } = true;

			/// <summary>
			/// Full paths of the files found that are symbolic links. Debian and Ubuntu link
			/// <c>/etc/sysctl.d/99-sysctl.conf</c> to <c>/etc/sysctl.conf</c>: it shows that file's
			/// content, marker included, but is never this installer's to rewrite or delete.
			/// </summary>
			public HashSet<string> Symlinks { get; } = new(StringComparer.Ordinal);

			/// <summary>True for this installer's own file: marked, and not a link to someone else's.</summary>
			public bool IsOurs(SwappinessConfigFile file) =>
				SwappinessPlanner.IsManaged(file.Content) && !Symlinks.Contains(file.FullPath);

			/// <summary>zram swap devices with their use.</summary>
			public IReadOnlyList<string> ZramDevices { get; set; } = Array.Empty<string>();

			/// <summary>This installer's files: drop-ins, udev overrides and in-place edits.</summary>
			public IEnumerable<SwappinessConfigFile> ManagedFiles =>
				AllSysctlFiles.Where(f => f.Directory == SwappinessPlanner.EtcSysctlDirectory)
					.Concat(AllUdevRules.Where(f => f.Directory == SwappinessPlanner.EtcUdevRulesDirectory))
					.Concat(SysctlConf != null ? new[] { SysctlConf } : Array.Empty<SwappinessConfigFile>())
					.Where(IsOurs);
		}

		/// <summary>One file to write.</summary>
		/// <param name="Path">Destination.</param>
		/// <param name="Content">Full new contents.</param>
		/// <param name="BackUpFirst">True when the destination is someone else's file being edited in place.</param>
		/// <param name="Description">What the write does, for the confirmation list.</param>
		private sealed record PlannedWrite(string Path, string Content, bool BackUpFirst, string Description);

		// ──────────────────────────────────────────────────────────────────────
		//  Apply
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>
		/// The value for a non-interactive run: the manifest's <c>swappiness</c>, else
		/// <see cref="ValueEnvironmentVariable"/>, else <see cref="SwappinessPlanner.DefaultValue"/>.
		/// </summary>
		/// <returns>False with a message when the configured value is out of range.</returns>
		public static bool TryResolveConfiguredValue(InstallManifest? manifest, out int value, out string? error)
		{
			error = null;
			if (manifest?.Swappiness is int fromManifest)
			{
				value = fromManifest;
				if (fromManifest < SwappinessPlanner.MinValue || fromManifest > SwappinessPlanner.MaxValue)
				{
					error = $"install-config 'swappiness' is {fromManifest}; it must be {SwappinessPlanner.MinValue}-{SwappinessPlanner.MaxValue}.";
					return false;
				}
				return true;
			}

			string? fromEnvironment = Environment.GetEnvironmentVariable(ValueEnvironmentVariable);
			if (!SwappinessPlanner.TryParseValue(fromEnvironment, SwappinessPlanner.DefaultValue, out value))
			{
				error = $"{ValueEnvironmentVariable}='{fromEnvironment}' is not a whole number from {SwappinessPlanner.MinValue} to {SwappinessPlanner.MaxValue}.";
				return false;
			}
			return true;
		}

		/// <summary>
		/// Detects every source of swappiness, shows it, takes the value, writes the FishMMO files,
		/// applies them and reads the live value back.
		/// </summary>
		/// <param name="configuredValue">The value to use without asking; null asks (interactive) or uses the default.</param>
		/// <param name="interactive">True for the menu: ask for the value and confirm before writing.</param>
		public static async Task<InstallResult> ApplyAsync(int? configuredValue, bool interactive)
		{
			if (!OperatingSystem.IsLinux())
			{
				await Log.Info("FishMMOInstaller", "Kernel memory tuning (swappiness): not applicable on this operating system (Linux only).");
				return InstallResult.Ok(ComponentName);
			}

			Console.WriteLine("=== Kernel Memory Tuning (swappiness) ===");
			Console.WriteLine();

			SwappinessScan scan = await ScanAsync();
			PrintScan(scan);

			Console.WriteLine();
			Console.WriteLine("Lower swappiness keeps game-server memory in RAM, so busy servers are not swapped out and do not stall.");
			Console.WriteLine("Under real memory pressure the kernel then drops file cache first, so disk reads may rise.");
			Console.WriteLine();

			int value = configuredValue ?? SwappinessPlanner.DefaultValue;
			if (interactive)
			{
				while (true)
				{
					string? input = InstallerProcessHelper.PromptForInput(
						$"Swappiness value ({SwappinessPlanner.MinValue}-{SwappinessPlanner.MaxValue}) [{value}]: ");
					if (SwappinessPlanner.TryParseValue(input, value, out int chosen))
					{
						value = chosen;
						break;
					}
					Console.WriteLine($"  Enter a whole number from {SwappinessPlanner.MinValue} to {SwappinessPlanner.MaxValue}, or press Enter for {value}.");
				}
			}

			(List<PlannedWrite> writes, List<string> removals, List<string> notes) = Plan(scan, value);

			Console.WriteLine();
			Console.WriteLine($"Target: vm.swappiness = {value}");
			foreach (PlannedWrite write in writes)
			{
				Console.WriteLine($"  write   {write.Path} — {write.Description}");
			}
			foreach (string path in removals)
			{
				Console.WriteLine($"  remove  {path} — an earlier FishMMO drop-in under a name that no longer sorts last");
			}
			foreach (string note in notes)
			{
				Console.WriteLine($"  note    {note}");
			}
			Console.WriteLine($"  then    sudo sysctl --system{(writes.Any(IsUdevWrite) ? "; sudo udevadm control --reload" : string.Empty)}");
			Console.WriteLine();

			if (interactive && !InstallerProcessHelper.PromptForYesNo("Write these files and apply the value now?"))
			{
				await Log.Info("FishMMOInstaller", "Swappiness tuning cancelled. Nothing was changed.");
				return InstallResult.Fail(ComponentName, "User cancelled.");
			}

			foreach (string path in removals)
			{
				if (!await RemoveManagedFileAsync(path))
				{
					return InstallResult.Fail(ComponentName, $"Could not remove the earlier drop-in {path}.");
				}
			}

			foreach (PlannedWrite write in writes)
			{
				if (write.BackUpFirst && !await LinuxConfigHardeningHelper.EnsureBackupAsync(write.Path))
				{
					return InstallResult.Fail(ComponentName, $"Could not back up {write.Path}; it was not changed.");
				}

				if (!await LinuxConfigHardeningHelper.SudoInstallAsync(write.Content, write.Path, "root", "root", "0644"))
				{
					return InstallResult.Fail(ComponentName, $"Could not write {write.Path}.");
				}
				await Log.Info("FishMMOInstaller", $"Wrote {write.Path}");
			}

			await ApplyNowAsync(value, reloadUdev: writes.Any(IsUdevWrite));
			return await VerifyAsync(value);
		}

		/// <summary>
		/// Decides what to write for <paramref name="value"/>: the drop-in, udev overrides, and an
		/// in-place edit of <c>/etc/sysctl.conf</c> when it would otherwise win.
		/// </summary>
		private static (List<PlannedWrite> Writes, List<string> Removals, List<string> Notes) Plan(SwappinessScan scan, int value)
		{
			var writes = new List<PlannedWrite>();
			var removals = new List<string>();
			var notes = new List<string>();

			// sysctl.d drop-in, named to sort after every other file that sets swappiness.
			List<string> competitors = scan.EffectiveSysctlFiles
				.Where(f => SwappinessPlanner.ParseSysctlSwappiness(f.Content) != null && !scan.IsOurs(f))
				.Select(f => f.FileName)
				.ToList();
			string? chosen = SwappinessPlanner.ChooseSysctlFileName(competitors);
			if (chosen == null)
			{
				chosen = SwappinessPlanner.DefaultSysctlFileName;
				string later = string.Join(", ", competitors.Where(n => string.CompareOrdinal(n, chosen) > 0));
				notes.Add($"{later} sort(s) after every name FishMMO can use and set swappiness; edit them so {chosen} wins.");
			}

			string dropInPath = $"{SwappinessPlanner.EtcSysctlDirectory}/{chosen}";
			SwappinessConfigFile? occupant = scan.AllSysctlFiles.FirstOrDefault(f =>
				f.Directory == SwappinessPlanner.EtcSysctlDirectory && f.FileName == chosen);
			bool occupantIsOurs = occupant != null && scan.IsOurs(occupant);
			if (occupant != null && (!occupantIsOurs || HasBackup(dropInPath)))
			{
				// Someone else's file of that name: edit it in place so its other settings survive.
				writes.Add(new PlannedWrite(dropInPath,
					SwappinessPlanner.RewriteSysctlSwappiness(occupant.Content, value, chosen),
					BackUpFirst: !occupantIsOurs,
					"an existing file of that name, edited in place (original backed up beside it)"));
			}
			else
			{
				writes.Add(new PlannedWrite(dropInPath, SwappinessPlanner.BuildSysctlDropIn(value),
					BackUpFirst: false, "sysctl drop-in, applied after every other sysctl.d file"));
			}

			removals.AddRange(scan.AllSysctlFiles
				.Where(f => f.Directory == SwappinessPlanner.EtcSysctlDirectory && f.FileName != chosen && scan.IsOurs(f))
				.Select(f => f.FullPath));

			// /etc/sysctl.conf is applied after every sysctl.d file by sysctl --system.
			if (scan.SysctlConf != null)
			{
				string? confValue = SwappinessPlanner.ParseSysctlSwappiness(scan.SysctlConf.Content);
				if (confValue != null && !SwappinessPlanner.SameValue(confValue, value))
				{
					writes.Add(new PlannedWrite(SwappinessPlanner.SysctlConfPath,
						SwappinessPlanner.RewriteSysctlSwappiness(scan.SysctlConf.Content, value, Path.GetFileName(SwappinessPlanner.SysctlConfPath)),
						BackUpFirst: !SwappinessPlanner.IsManaged(scan.SysctlConf.Content),
						$"sets {confValue} and is applied after every sysctl.d file; only that value is changed (original backed up beside it)"));
				}
			}

			// udev rules that set swappiness when a device (zram) appears, after boot-time sysctl.
			foreach (SwappinessConfigFile rule in scan.EffectiveUdevRules)
			{
				IReadOnlyList<string> values = SwappinessPlanner.FindUdevSwappinessValues(rule.Content);
				if (values.Count == 0 || values.All(v => SwappinessPlanner.SameValue(v, value)))
				{
					continue;
				}

				string target = $"{SwappinessPlanner.EtcUdevRulesDirectory}/{rule.FileName}";
				bool inEtc = rule.Directory == SwappinessPlanner.EtcUdevRulesDirectory;
				bool managed = scan.IsOurs(rule);
				SwappinessConfigFile? shadowed = SwappinessPlanner.FindShadowed(scan.AllUdevRules, rule, SwappinessPlanner.UdevRuleDirectories);

				if (!inEtc)
				{
					writes.Add(new PlannedWrite(target,
						SwappinessPlanner.BuildUdevOverride(rule.Content, rule.FullPath, value),
						BackUpFirst: false,
						$"overrides {rule.FullPath} (sets {string.Join(", ", values)}); only the value differs"));
				}
				else if (managed && shadowed != null && !HasBackup(target))
				{
					// Our own override from an earlier run: rebuild it from the distribution's rule.
					writes.Add(new PlannedWrite(target,
						SwappinessPlanner.BuildUdevOverride(shadowed.Content, shadowed.FullPath, value),
						BackUpFirst: false,
						$"FishMMO override of {shadowed.FullPath}, value updated"));
				}
				else
				{
					writes.Add(new PlannedWrite(target,
						SwappinessPlanner.BuildUdevInPlaceEdit(rule.Content, rule.FileName, value),
						BackUpFirst: !managed,
						$"sets {string.Join(", ", values)}; edited in place, only the value changed (original backed up beside it)"));
				}
			}

			// tuned: explained, never changed.
			if (scan.TunedProfile != null)
			{
				if (scan.TunedReapplySysctl)
				{
					notes.Add($"tuned profile '{scan.TunedProfile}' is active; tuned re-applies the sysctl files after it (reapply_sysctl = 1), so the drop-in wins.");
				}
				else if (scan.TunedSwappiness != null && !SwappinessPlanner.SameValue(scan.TunedSwappiness, value))
				{
					notes.Add($"tuned profile '{scan.TunedProfile}' sets vm.swappiness={scan.TunedSwappiness} and reapply_sysctl is off, so it wins whenever tuned starts. " +
						"See the tuned instructions printed after applying.");
				}
			}

			return (writes, removals, notes);
		}

		/// <summary>True when a file was backed up beside <paramref name="path"/> by an earlier in-place edit.</summary>
		private static bool HasBackup(string path) => File.Exists(path + SwappinessPlanner.BackupSuffix);

		/// <summary>True for a write into the udev rules directory.</summary>
		private static bool IsUdevWrite(PlannedWrite write) =>
			write.Path.StartsWith(SwappinessPlanner.EtcUdevRulesDirectory + "/", StringComparison.Ordinal);

		/// <summary>Loads the files into the kernel: <c>sysctl --system</c>, falling back to <c>sysctl -w</c>; reloads udev when rules changed.</summary>
		private static async Task ApplyNowAsync(int value, bool reloadUdev)
		{
			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();

			// sysctl --system exits non-zero when any unrelated key fails (a key this kernel lacks),
			// so its exit code is not the verdict: the value read back is.
			if (!await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix, "sudo sysctl --system",
					"sysctl --system reported an error (often an unrelated key); setting the value directly."))
			{
				await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"sudo sysctl -w vm.swappiness={value.ToString(CultureInfo.InvariantCulture)}",
					"sysctl -w vm.swappiness failed.");
			}

			if (reloadUdev && await PlatformFactory.Current.IsCommandAvailableAsync("udevadm"))
			{
				await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix, "sudo udevadm control --reload",
					"udevadm control --reload failed; the new rules are read at the next boot.");
			}
		}

		/// <summary>Reads the live value back and explains which source won when it is not <paramref name="value"/>.</summary>
		private static async Task<InstallResult> VerifyAsync(int value)
		{
			SwappinessScan after = await ScanAsync();

			Console.WriteLine();
			if (SwappinessPlanner.SameValue(after.Current, value))
			{
				Console.WriteLine($"vm.swappiness is now {after.Current}.");
				if (after.ZramDevices.Count > 0)
				{
					Console.WriteLine("Memory already swapped out stays there until it is used; it is not pulled back in by this change.");
				}
				PrintTunedAdvice(after, value);
				await Log.Info("FishMMOInstaller", $"Swappiness set to {value}.");
				return InstallResult.Ok(ComponentName);
			}

			string reason;
			SwappinessConfigFile? winner = SwappinessPlanner.PredictSysctlSystemWinner(after.EffectiveSysctlFiles, after.SysctlConf);
			string? winnerValue = winner == null ? null : SwappinessPlanner.ParseSysctlSwappiness(winner.Content);
			if (winner != null && winnerValue != null && !SwappinessPlanner.SameValue(winnerValue, value))
			{
				reason = $"{winner.FullPath} sets {winnerValue} and is applied last.";
			}
			else if (after.TunedProfile != null && after.TunedSwappiness != null && SwappinessPlanner.SameValue(after.TunedSwappiness, ParseOrMinus(after.Current)))
			{
				reason = $"the tuned profile '{after.TunedProfile}' sets {after.TunedSwappiness}.";
			}
			else
			{
				reason = "no file found sets that value: something changed it after sysctl --system " +
					"(tuned or another tuning daemon), or /proc/sys is read-only (a container), or sudo failed (see the warnings above).";
			}

			PrintTunedAdvice(after, value);
			string message = $"vm.swappiness reads {after.Current ?? "unknown"}, not {value}. Likely cause: {reason}";
			await Log.Error("FishMMOInstaller", message);
			return InstallResult.Fail(ComponentName, message);
		}

		/// <summary>Parses a live value for comparison, or -1.</summary>
		private static int ParseOrMinus(string? text) =>
			int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ? parsed : -1;

		/// <summary>Shows how to make a tuned profile carry the value, when tuned would otherwise override it.</summary>
		private static void PrintTunedAdvice(SwappinessScan scan, int value)
		{
			if (scan.TunedProfile == null || scan.TunedReapplySysctl ||
				scan.TunedSwappiness == null || SwappinessPlanner.SameValue(scan.TunedSwappiness, value))
			{
				return;
			}

			string v = value.ToString(CultureInfo.InvariantCulture);
			Console.WriteLine();
			Console.WriteLine($"tuned profile '{scan.TunedProfile}' sets vm.swappiness={scan.TunedSwappiness}, and tuned is set not to");
			Console.WriteLine("re-apply the system sysctl files after it, so it puts its value back whenever tuned starts.");
			Console.WriteLine("This installer does not change tuned. To carry the value in a profile of your own:");
			Console.WriteLine("  sudo mkdir -p /etc/tuned/fishmmo");
			Console.WriteLine($"  printf '[main]\\ninclude={scan.TunedProfile}\\n\\n[sysctl]\\nvm.swappiness={v}\\n' | sudo tee /etc/tuned/fishmmo/tuned.conf");
			Console.WriteLine("  sudo tuned-adm profile fishmmo");
			Console.WriteLine($"Or set reapply_sysctl = 1 in {SwappinessPlanner.TunedMainConfPath} and restart tuned.");
		}

		// ──────────────────────────────────────────────────────────────────────
		//  Health check
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>
		/// The live value and whether the FishMMO files are present. Not installed is a pass: the
		/// tuning is optional. Installed but not in effect is a failure.
		/// </summary>
		public static async Task<HealthCheckResult> CheckHealthAsync()
		{
			const string checkName = "Kernel swappiness";
			SwappinessScan scan = await ScanAsync();
			List<SwappinessConfigFile> managed = scan.ManagedFiles.ToList();

			SwappinessConfigFile? dropIn = managed.FirstOrDefault(f =>
				f.Directory == SwappinessPlanner.EtcSysctlDirectory && SwappinessPlanner.ParseSysctlSwappiness(f.Content) != null);
			if (dropIn == null)
			{
				return new HealthCheckResult(checkName, true,
					$"vm.swappiness={scan.Current ?? "unknown"}; FishMMO tuning not installed (optional: menu 3 → 8).");
			}

			string configured = SwappinessPlanner.ParseSysctlSwappiness(dropIn.Content)!;
			bool inEffect = scan.Current != null && scan.Current.Trim() == configured.Trim();
			string files = string.Join(", ", managed.Select(f => f.FullPath));
			return new HealthCheckResult(checkName, inEffect,
				inEffect
					? $"vm.swappiness={scan.Current}; FishMMO files: {files}"
					: $"vm.swappiness={scan.Current ?? "unknown"} but FishMMO files set {configured} ({files}). Re-run menu 3 → 8 to see what overrides it.");
		}

		// ──────────────────────────────────────────────────────────────────────
		//  Removal
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>The FishMMO files present and what removal does to each, for the confirmation screen.</summary>
		public static async Task<IReadOnlyList<string>> DescribeRemovalAsync()
		{
			if (!OperatingSystem.IsLinux())
			{
				return Array.Empty<string>();
			}

			SwappinessScan scan = await ScanAsync();
			return scan.ManagedFiles
				.Select(f => HasBackup(f.FullPath)
					? $"{f.FullPath}: restore the original from {f.FileName}{SwappinessPlanner.BackupSuffix}"
					: $"{f.FullPath}: delete")
				.ToList();
		}

		/// <summary>
		/// Removes every FishMMO swappiness file (restoring originals where a file was edited in
		/// place), re-applies the remaining sysctl files and reloads udev. Confirmation is the caller's.
		/// </summary>
		/// <returns>True when every file was removed or restored.</returns>
		public static async Task<bool> RemoveAsync()
		{
			if (!OperatingSystem.IsLinux())
			{
				await Log.Info("FishMMOInstaller", "Kernel memory tuning (swappiness): not applicable on this operating system (Linux only).");
				return true;
			}

			SwappinessScan scan = await ScanAsync();
			List<SwappinessConfigFile> managed = scan.ManagedFiles.ToList();
			if (managed.Count == 0)
			{
				Console.WriteLine("No FishMMO swappiness files were found. Nothing to remove.");
				return true;
			}

			bool allRemoved = true;
			foreach (SwappinessConfigFile file in managed)
			{
				allRemoved &= await RemoveManagedFileAsync(file.FullPath);
			}

			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();
			await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix, "sudo sysctl --system",
				"sysctl --system reported an error (often an unrelated key).");
			if (managed.Any(f => f.Directory == SwappinessPlanner.EtcUdevRulesDirectory) &&
				await PlatformFactory.Current.IsCommandAvailableAsync("udevadm"))
			{
				await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix, "sudo udevadm control --reload",
					"udevadm control --reload failed.");
			}

			string? current = await ReadCurrentAsync();
			Console.WriteLine();
			Console.WriteLine($"vm.swappiness now reads {current ?? "unknown"}. A value a udev rule sets (zram) returns at the next boot.");
			return allRemoved;
		}

		/// <summary>Restores the backup beside <paramref name="path"/> when there is one, otherwise deletes the file.</summary>
		private static async Task<bool> RemoveManagedFileAsync(string path)
		{
			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();
			string backup = path + SwappinessPlanner.BackupSuffix;
			string quotedPath = GameServerCertificateInstaller.Quote(path);

			bool ok;
			if (HasBackup(path))
			{
				ok = await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"sudo mv -f {GameServerCertificateInstaller.Quote(backup)} {quotedPath}",
					$"Could not restore {path} from {backup}.");
				if (ok) await Log.Info("FishMMOInstaller", $"Restored {path} from its backup.");
			}
			else
			{
				ok = await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"sudo rm -f {quotedPath}",
					$"Could not delete {path}.");
				if (ok) await Log.Info("FishMMOInstaller", $"Deleted {path}.");
			}
			return ok;
		}

		// ──────────────────────────────────────────────────────────────────────
		//  Detection
		// ──────────────────────────────────────────────────────────────────────

		/// <summary>Reads every place that sets swappiness. Reads only; nothing is changed.</summary>
		private static async Task<SwappinessScan> ScanAsync()
		{
			var scan = new SwappinessScan { Current = await ReadCurrentAsync() };

			foreach (string directory in SwappinessPlanner.SysctlDirectories)
			{
				scan.AllSysctlFiles.AddRange(await ReadDirectoryAsync(directory, ".conf", scan.Symlinks));
			}
			scan.EffectiveSysctlFiles = SwappinessPlanner.ResolveEffective(scan.AllSysctlFiles, SwappinessPlanner.SysctlDirectories);

			string? sysctlConf = await ReadFileAsync(SwappinessPlanner.SysctlConfPath);
			if (sysctlConf != null)
			{
				scan.SysctlConf = new SwappinessConfigFile("/etc", Path.GetFileName(SwappinessPlanner.SysctlConfPath), sysctlConf);
			}

			foreach (string directory in SwappinessPlanner.UdevRuleDirectories)
			{
				scan.AllUdevRules.AddRange(await ReadDirectoryAsync(directory, ".rules", scan.Symlinks));
			}
			scan.EffectiveUdevRules = SwappinessPlanner.ResolveEffective(scan.AllUdevRules, SwappinessPlanner.UdevRuleDirectories);

			string? swaps = await ReadFileAsync(SwappinessPlanner.ProcSwapsPath);
			scan.ZramDevices = swaps == null ? Array.Empty<string>() : SwappinessPlanner.ParseZramSwaps(swaps);

			await ScanTunedAsync(scan);
			return scan;
		}

		/// <summary>The live <c>vm.swappiness</c>, or null.</summary>
		private static async Task<string?> ReadCurrentAsync() =>
			(await ReadFileAsync(SwappinessPlanner.ProcSwappinessPath))?.Trim();

		/// <summary>Finds the active tuned profile, what it sets, and whether tuned re-applies sysctl files after it.</summary>
		private static async Task ScanTunedAsync(SwappinessScan scan)
		{
			if (!await PlatformFactory.Current.IsCommandAvailableAsync("tuned-adm"))
			{
				return;
			}

			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();
			string output = string.Empty;
			await InstallerProcessHelper.RunProcessAsync(shell, $"{argPrefix} \"tuned-adm active\"",
				(exitCode, stdout, _) => { output = stdout ?? string.Empty; return exitCode == 0; });

			scan.TunedProfile = SwappinessPlanner.ParseTunedActiveProfile(output);
			if (scan.TunedProfile == null)
			{
				return;
			}

			scan.TunedReapplySysctl = SwappinessPlanner.ParseTunedReapplySysctl(await ReadFileAsync(SwappinessPlanner.TunedMainConfPath));

			// A merged profile ("a b") applies left to right; the last one setting the key wins.
			foreach (string profile in scan.TunedProfile.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			{
				string? value = await ReadTunedProfileSwappinessAsync(profile, depth: 0);
				if (value != null)
				{
					scan.TunedSwappiness = value;
				}
			}
		}

		/// <summary>The swappiness a tuned profile sets, following its includes (its own value overrides theirs).</summary>
		private static async Task<string?> ReadTunedProfileSwappinessAsync(string profile, int depth)
		{
			if (depth > 8 || profile.Contains('/') || profile.Contains(".."))
			{
				return null;
			}

			foreach (string directory in SwappinessPlanner.TunedProfileDirectories)
			{
				string? content = await ReadFileAsync($"{directory}/{profile}/tuned.conf");
				if (content == null)
				{
					continue;
				}

				(string? own, IReadOnlyList<string> includes) = SwappinessPlanner.ParseTunedProfile(content);
				if (own != null)
				{
					return own;
				}

				string? inherited = null;
				foreach (string include in includes)
				{
					inherited = await ReadTunedProfileSwappinessAsync(include, depth + 1) ?? inherited;
				}
				return inherited;
			}
			return null;
		}

		/// <summary>
		/// Every file in <paramref name="directory"/> ending in <paramref name="extension"/>; empty when
		/// the directory is absent. Symbolic links are read through and added to <paramref name="symlinks"/>.
		/// </summary>
		private static async Task<List<SwappinessConfigFile>> ReadDirectoryAsync(string directory, string extension, HashSet<string> symlinks)
		{
			var files = new List<SwappinessConfigFile>();
			if (!Directory.Exists(directory))
			{
				return files;
			}

			IEnumerable<string> paths;
			try
			{
				paths = Directory.EnumerateFiles(directory, "*" + extension).ToList();
			}
			catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
			{
				await Log.Warning("FishMMOInstaller", $"Could not list {directory}: {ex.Message}");
				return files;
			}

			foreach (string path in paths)
			{
				string? content = await ReadFileAsync(path);
				if (content != null)
				{
					var file = new SwappinessConfigFile(directory, Path.GetFileName(path), content);
					if (new FileInfo(path).LinkTarget != null)
					{
						symlinks.Add(file.FullPath);
					}
					files.Add(file);
				}
			}
			return files;
		}

		/// <summary>Reads a file, through sudo when this user may not; null when it is absent or unreadable.</summary>
		private static async Task<string?> ReadFileAsync(string path)
		{
			try
			{
				return File.Exists(path) ? await File.ReadAllTextAsync(path) : null;
			}
			catch (UnauthorizedAccessException)
			{
				return await LinuxConfigHardeningHelper.SudoReadAsync(path);
			}
			catch (IOException)
			{
				return null;
			}
		}

		/// <summary>Prints what the scan found.</summary>
		private static void PrintScan(SwappinessScan scan)
		{
			Console.WriteLine($"Current vm.swappiness: {scan.Current ?? "unknown"}");
			Console.WriteLine();

			Console.WriteLine("sysctl files that set it (applied in this order; the last one wins at boot):");
			bool anySysctl = false;
			foreach (SwappinessConfigFile file in scan.EffectiveSysctlFiles)
			{
				string? value = SwappinessPlanner.ParseSysctlSwappiness(file.Content);
				if (value != null)
				{
					anySysctl = true;
					Console.WriteLine($"  {file.FullPath}: {value}{ManagedTag(scan, file)}");
				}
			}
			foreach (SwappinessConfigFile file in scan.AllSysctlFiles.Except(scan.EffectiveSysctlFiles))
			{
				string? value = SwappinessPlanner.ParseSysctlSwappiness(file.Content);
				if (value != null)
				{
					anySysctl = true;
					Console.WriteLine($"  {file.FullPath}: {value} (masked by a file of the same name, not read)");
				}
			}
			string? confValue = scan.SysctlConf == null ? null : SwappinessPlanner.ParseSysctlSwappiness(scan.SysctlConf.Content);
			if (confValue != null)
			{
				anySysctl = true;
				Console.WriteLine($"  {SwappinessPlanner.SysctlConfPath}: {confValue} (sysctl --system applies it after every sysctl.d file){ManagedTag(scan, scan.SysctlConf!)}");
			}
			if (!anySysctl)
			{
				Console.WriteLine("  none (the kernel default, 60, applies)");
			}

			Console.WriteLine("udev rules that set it when a device appears (after boot-time sysctl):");
			bool anyUdev = false;
			foreach (SwappinessConfigFile rule in scan.AllUdevRules)
			{
				IReadOnlyList<string> values = SwappinessPlanner.FindUdevSwappinessValues(rule.Content);
				if (values.Count == 0)
				{
					continue;
				}

				anyUdev = true;
				bool effective = scan.EffectiveUdevRules.Contains(rule);
				Console.WriteLine($"  {rule.FullPath}: {string.Join(", ", values)}" +
					(effective ? ManagedTag(scan, rule) : " (overridden by a rule of the same name, not read)"));
			}
			if (!anyUdev)
			{
				Console.WriteLine("  none");
			}

			Console.WriteLine($"tuned: {(scan.TunedProfile == null ? "not active" : $"profile '{scan.TunedProfile}'" + (scan.TunedSwappiness != null ? $" sets {scan.TunedSwappiness}" : " does not set it") + (scan.TunedReapplySysctl ? "; sysctl files are re-applied after it" : "; reapply_sysctl is off"))}");
			Console.WriteLine($"zram swap: {(scan.ZramDevices.Count == 0 ? "not in use" : string.Join(", ", scan.ZramDevices))}");
		}

		/// <summary>Tag for files this installer wrote.</summary>
		private static string ManagedTag(SwappinessScan scan, SwappinessConfigFile file) =>
			scan.IsOurs(file) ? " [FishMMO]" : string.Empty;
	}
}
