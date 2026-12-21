using FishMMO.Logging;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace FishMMO.Installer
{
	/// <summary>
	/// Installs MsQuic, the QUIC library the Nucleus QUIC transport loads on Linux. Windows builds carry the
	/// <c>msquic.dll</c> that ships in the add-on and need nothing here; MsQuic has no supported macOS build.
	/// </summary>
	/// <remarks>
	/// Debian, Ubuntu, Fedora and RHEL install <c>libmsquic</c> from Microsoft's package repository. Arch and CachyOS have
	/// only an older community package, so the installer takes Microsoft's pinned Ubuntu package, checks its SHA-256,
	/// and copies the library into <c>/usr/local/lib</c>. Every route ends with the unversioned <c>libmsquic.so</c> link
	/// the transport opens.
	/// </remarks>
	public static class MsQuicInstaller
	{
		private const string LocalLibDirectory = "/usr/local/lib";
		private const string LoaderConfigFile = "/etc/ld.so.conf.d/fishmmo-msquic.conf";

		/// <summary>Installs MsQuic when the installed one is missing or older than the minimum.</summary>
		/// <returns>True when a usable MsQuic is in place afterwards.</returns>
		public static async Task<bool> InstallAsync()
		{
			await Log.Info("FishMMOInstaller", "--- Install MsQuic (QUIC library for the Nucleus QUIC transport) ---");

			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			{
				await Log.Info("FishMMOInstaller", "Windows builds use the msquic.dll inside the Nucleus QUIC add-on. Nothing to install.");
				return true;
			}
			if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
			{
				await Log.Warning("FishMMOInstaller", "MsQuic has no supported build for this platform; players here connect from a browser.");
				return true;
			}

			Version? installed = await FindInstalledVersionAsync();
			Version minimum = Version.Parse(InstallationConstants.MsQuicMinimumVersion);
			if (installed != null && installed >= minimum)
			{
				await Log.Info("FishMMOInstaller", $"MsQuic {installed} is already installed.");
				return await EnsureUnversionedLinkAsync();
			}
			if (installed != null)
			{
				await Log.Info("FishMMOInstaller", $"MsQuic {installed} is older than {minimum}; installing a newer one.");
			}

			IPlatform platform = PlatformFactory.Current;
			bool done;
			if (await platform.IsCommandAvailableAsync("apt-get"))
			{
				done = await InstallFromMicrosoftRepositoryAsync("apt-get");
			}
			else if (await platform.IsCommandAvailableAsync("dnf"))
			{
				done = await InstallFromMicrosoftRepositoryAsync("dnf");
			}
			else if (await platform.IsCommandAvailableAsync("yum"))
			{
				done = await InstallFromMicrosoftRepositoryAsync("yum");
			}
			else
			{
				done = await InstallPinnedPackageAsync(platform);
			}
			if (!done)
			{
				return false;
			}

			installed = await FindInstalledVersionAsync();
			if (installed == null || installed < minimum)
			{
				await Log.Error("FishMMOInstaller", $"MsQuic {minimum} or newer was not found after the install.");
				return false;
			}
			await Log.Info("FishMMOInstaller", $"MsQuic {installed} installed.");
			return await EnsureUnversionedLinkAsync();
		}

		/// <summary>
		/// The highest MsQuic version the dynamic loader knows, read from the real file name
		/// (<c>libmsquic.so.2.6.5</c>) behind each <c>libmsquic.so</c> entry of <c>ldconfig -p</c>; null when there is none.
		/// </summary>
		public static async Task<Version?> FindInstalledVersionAsync()
		{
			Version? best = null;
			string output = string.Empty;
			await InstallerProcessHelper.RunProcessAsync("/bin/sh", "-c \"ldconfig -p 2>/dev/null | grep libmsquic.so\"",
				(code, stdout, stderr) => { output = stdout; return true; });
			foreach (Match match in Regex.Matches(output, @"=>\s*(\S+)"))
			{
				string path = match.Groups[1].Value;
				string real;
				try
				{
					FileSystemInfo? target = File.ResolveLinkTarget(path, returnFinalTarget: true);
					real = target?.FullName ?? path;
				}
				catch (IOException)
				{
					continue;
				}
				Match version = Regex.Match(Path.GetFileName(real), @"libmsquic\.so\.(\d+\.\d+\.\d+)$");
				if (version.Success && Version.TryParse(version.Groups[1].Value, out Version? found) && (best == null || found > best))
				{
					best = found;
				}
			}
			return best;
		}

		/// <summary>Adds Microsoft's package repository for this distribution, then installs <c>libmsquic</c> from it.</summary>
		private static async Task<bool> InstallFromMicrosoftRepositoryAsync(string manager)
		{
			(string id, string version) = ReadOsRelease();
			if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(version))
			{
				await Log.Error("FishMMOInstaller", "Could not read the distribution and version from /etc/os-release.");
				return false;
			}
			string repoFamily = id switch
			{
				"ubuntu" or "debian" or "fedora" => id,
				"rhel" or "rocky" or "almalinux" or "centos" => "rhel",
				_ => id,
			};
			if (repoFamily == "rhel")
			{
				version = version.Split('.')[0];
			}
			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();
			string configUrl = $"{InstallationConstants.MicrosoftPackagesConfigUrl}/{repoFamily}/{version}";

			if (manager == "apt-get")
			{
				string deb = Path.Combine(Path.GetTempPath(), "packages-microsoft-prod.deb");
				return await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
						$"curl -fsSL -o '{deb}' '{configUrl}/packages-microsoft-prod.deb'",
						$"Microsoft has no package repository for {id} {version}.")
					&& await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
						$"sudo dpkg -i '{deb}' && rm -f '{deb}'", "Failed to add Microsoft's package repository.")
					&& await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
						"sudo apt-get update -qq && sudo apt-get install -y libmsquic", "Failed to install libmsquic.");
			}
			return await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"sudo rpm -Uvh --replacepkgs '{configUrl}/packages-microsoft-prod.rpm'",
					$"Failed to add Microsoft's package repository for {id} {version}.")
				&& await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"sudo {manager} install -y libmsquic", "Failed to install libmsquic.");
		}

		/// <summary>
		/// Downloads Microsoft's pinned Ubuntu package, checks its SHA-256 and copies the library into
		/// <c>/usr/local/lib</c>. Used where no package manager carries a recent enough MsQuic.
		/// </summary>
		private static async Task<bool> InstallPinnedPackageAsync(IPlatform platform)
		{
			if (!await platform.IsCommandAvailableAsync("bsdtar"))
			{
				await Log.Error("FishMMOInstaller", "bsdtar (libarchive) is needed to unpack the MsQuic package; install it and retry.");
				return false;
			}
			if (await platform.IsCommandAvailableAsync("pacman"))
			{
				// MsQuic links libnuma; OpenSSL 3, zlib, brotli and zstd are part of every Arch base install.
				(string pacShell, string pacPrefix) = InstallerProcessHelper.GetShellCommand();
				if (!await InstallerProcessHelper.RunShellCommandAsync(pacShell, pacPrefix,
					"sudo pacman -S --noconfirm --needed numactl", "Failed to install numactl (libnuma)."))
				{
					return false;
				}
			}

			string work = Path.Combine(Path.GetTempPath(), "fishmmo-msquic");
			if (Directory.Exists(work))
			{
				Directory.Delete(work, recursive: true);
			}
			Directory.CreateDirectory(work);
			string deb = Path.Combine(work, "libmsquic.deb");
			await Log.Info("FishMMOInstaller", $"Downloading MsQuic {InstallationConstants.MsQuicPinnedVersion} from Microsoft...");
			using (HttpResponseMessage response = await DownloadHelper.Client.GetAsync(InstallationConstants.MsQuicPinnedPackageUrl))
			{
				if (!response.IsSuccessStatusCode)
				{
					await Log.Error("FishMMOInstaller", $"Download failed: HTTP {(int)response.StatusCode}.");
					return false;
				}
				await using FileStream file = File.Create(deb);
				await response.Content.CopyToAsync(file);
			}
			string hash;
			await using (FileStream file = File.OpenRead(deb))
			{
				hash = Convert.ToHexString(await SHA256.HashDataAsync(file)).ToLowerInvariant();
			}
			if (hash != InstallationConstants.MsQuicPinnedPackageSha256)
			{
				await Log.Error("FishMMOInstaller", $"MsQuic package checksum mismatch (got {hash}); not installing it.");
				return false;
			}

			string library = $"libmsquic.so.{InstallationConstants.MsQuicPinnedVersion}";
			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();
			bool ok = await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"cd '{work}' && bsdtar -xf libmsquic.deb && bsdtar -xf data.tar.* ./usr/lib/x86_64-linux-gnu/{library}",
					"Failed to unpack the MsQuic package.")
				&& await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
					$"sudo install -m 0755 '{work}/usr/lib/x86_64-linux-gnu/{library}' '{LocalLibDirectory}/{library}'"
					+ $" && sudo ln -sf '{library}' '{LocalLibDirectory}/libmsquic.so.2'"
					+ $" && sudo ln -sf libmsquic.so.2 '{LocalLibDirectory}/libmsquic.so'"
					// Arch and its derivatives leave /usr/local/lib off the loader path; add it when ldconfig does not search it.
					+ $" && sudo sh -c 'ldconfig -v 2>/dev/null | grep -q ^{LocalLibDirectory}: || echo {LocalLibDirectory} > {LoaderConfigFile}'"
					+ " && sudo ldconfig",
					$"Failed to install {library} into {LocalLibDirectory}.");
			Directory.Delete(work, recursive: true);
			return ok;
		}

		/// <summary>
		/// The transport opens <c>libmsquic.so</c>; distribution packages ship only <c>libmsquic.so.2</c>. Adds the
		/// unversioned link beside it when it is missing.
		/// </summary>
		private static async Task<bool> EnsureUnversionedLinkAsync()
		{
			string output = string.Empty;
			await InstallerProcessHelper.RunProcessAsync("/bin/sh", "-c \"ldconfig -p 2>/dev/null | grep libmsquic.so\"",
				(code, stdout, stderr) => { output = stdout; return true; });
			if (Regex.IsMatch(output, @"libmsquic\.so\s"))
			{
				return true;
			}
			Match versioned = Regex.Match(output, @"=>\s*(\S*/libmsquic\.so\.2)\b");
			if (!versioned.Success)
			{
				await Log.Error("FishMMOInstaller", "libmsquic.so.2 is not known to the dynamic loader.");
				return false;
			}
			string directory = Path.GetDirectoryName(versioned.Groups[1].Value)!;
			(string shell, string argPrefix) = InstallerProcessHelper.GetShellCommand();
			return await InstallerProcessHelper.RunShellCommandAsync(shell, argPrefix,
				$"sudo ln -sf libmsquic.so.2 '{directory}/libmsquic.so' && sudo ldconfig",
				"Failed to add the libmsquic.so link.");
		}

		/// <summary>The distribution id and version from <c>/etc/os-release</c>, lowercase; empty when unreadable.</summary>
		private static (string id, string version) ReadOsRelease()
		{
			const string path = "/etc/os-release";
			if (!File.Exists(path))
			{
				return (string.Empty, string.Empty);
			}
			string id = string.Empty, version = string.Empty;
			foreach (string line in File.ReadAllLines(path))
			{
				if (line.StartsWith("ID="))
				{
					id = line.Substring(3).Trim('"').ToLowerInvariant();
				}
				else if (line.StartsWith("VERSION_ID="))
				{
					version = line.Substring(11).Trim('"');
				}
			}
			return (id, version);
		}
	}
}
