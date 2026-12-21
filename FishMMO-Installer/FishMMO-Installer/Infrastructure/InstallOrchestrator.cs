using FishMMO.Database;
using FishMMO.Logging;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FishMMO.Installer
{
    /// <summary>
    /// Orchestrates multi-component installations in dependency order.
    /// Handles both single-component dispatch and full manifest-driven installs
    /// for the non-interactive pipeline.
    /// </summary>
    public static class InstallOrchestrator
    {
        /// <summary>
        /// Component dependency ordering. Lower number = installed first.
        /// Components not listed here are assigned order 999 (last).
        /// </summary>
        private static readonly Dictionary<string, int> DependencyOrder =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["dotnet-ef"] = 0,
                ["aspnet-runtime"] = 1,
                ["vs-build-tools"] = 1,
                // The game servers load it on Linux (Nucleus QUIC transport).
                ["msquic"] = 1,
                ["postgresql"] = 2,
                ["pgbouncer"] = 3,
                ["fishmmo-db"] = 4,
                ["nginx"] = 5,
                ["letsencrypt"] = 6,
                ["dev-certificates"] = 6,
                ["firewall"] = 7,
                ["swappiness"] = 7,
                ["systemd-services"] = 8,
                ["unity-hub"] = 9,
                ["unity-editor"] = 10,
                ["build-projects"] = 11,
                // Before any Unity build: the project does not compile without KCC.
                ["kcc"] = 11,
                ["build-unity"] = 12,
                ["appsettings"] = 13,
                ["create-migration"] = 14,
            };

        /// <summary>
        /// Runs a single component by name. Dispatches to the correct installer.
        /// </summary>
        /// <param name="manifest">
        /// When running from an install config, the manifest whose <c>firewallPorts</c> and
        /// <c>webServers</c> parameterise the <c>firewall</c> and <c>systemd-services</c>
        /// components. Null for single-component CLI dispatch, which uses the defaults.
        /// </param>
        public static async Task<InstallResult> RunComponentAsync(
            string componentName, AppSettings appSettings, InstallManifest? manifest = null)
        {
            var sw = Stopwatch.StartNew();
            InstallResult result;

            try
            {
                result = componentName.ToLowerInvariant() switch
                {
                    "dotnet-ef" => await FromBoolAsync("dotnet-ef", () => DotNetInstaller.InstallDotNetEF()),
                    "aspnet-runtime" => await FromBoolAsync("aspnet-runtime", () => DotNetInstaller.InstallAspNetRuntime()),
                    "vs-build-tools" => await FromVoidAsync("vs-build-tools", async () =>
                    {
                        await VSBuildToolsInstaller.InstallVSBuildTools();
                        return true;
                    }),
                    "msquic" => await FromBoolAsync("msquic", () => MsQuicInstaller.InstallAsync()),
                    "postgresql" => await FromVoidAsync("postgresql", async () =>
                    {
                        await PostgreSQLInstaller.InstallPostgreSQL(appSettings);
                        return true;
                    }),
                    "pgbouncer" => await FromVoidAsync("pgbouncer", async () =>
                    {
                        await PgBouncerInstaller.InstallPgBouncer(appSettings);
                        return true;
                    }),
                    "fishmmo-db" => await FromVoidAsync("fishmmo-db", async () =>
                    {
                        string superUser = InstallationConstants.PostgreSQLDefaultSuperuser;
                        string? superPass = Environment.GetEnvironmentVariable("FISHMMO_PG_SUPERUSER_PASSWORD");
                        if (string.IsNullOrEmpty(superPass))
                        {
                            superPass = InstallerProcessHelper.PromptForRequiredPassword(
                                $"Enter PostgreSQL superuser password (user '{superUser}'): ");
                        }
                        else
                        {
                            await Log.Info("FishMMOInstaller",
                                "Using PostgreSQL superuser password from FISHMMO_PG_SUPERUSER_PASSWORD environment variable.");
                        }
                        await PostgreSQLInstaller.InstallFishMMODatabase(superUser, superPass, appSettings);
                        return true;
                    }),
                    "nginx" => await FromVoidAsync("nginx", async () =>
                    {
                        await NGINXInstaller.InstallNGINX();
                        return true;
                    }),
                    "letsencrypt" => await FromVoidAsync("letsencrypt", async () =>
                    {
                        await LetsEncryptInstaller.InstallLetsEncryptCertificate();
                        return true;
                    }),
                    "dev-certificates" => await FromBoolAsync("dev-certificates", () => DevelopmentCertificateInstaller.InstallAsync()),
                    "unity-hub" => await FromVoidAsync("unity-hub", async () =>
                    {
                        await UnityInstaller.InstallUnityHub();
                        return true;
                    }),
                    "unity-editor" => await FromVoidAsync("unity-editor", async () =>
                    {
                        await UnityInstaller.InstallUnityVersion();
                        return true;
                    }),
                    "build-projects" => await FromVoidAsync("build-projects", async () =>
                    {
                        await ProjectBuildInstaller.BuildAllProjectsInSelectedRootAsync();
                        return true;
                    }),
                    "kcc" => await FromBoolAsync("kcc", () => KccPatchInstaller.SetUpAsync(interactive: false)),
                    "build-unity" => await FromVoidAsync("build-unity", async () =>
                    {
                        await UnityBuildInstaller.RunInteractiveBuild();
                        return true;
                    }),
                    "appsettings" => await FromVoidAsync("appsettings", async () =>
                    {
                        await AppSettingsInstaller.ConfigureAppSettings();
                        return true;
                    }),
                    "firewall" => await FirewallInstaller.OpenPortsAsync(FirewallPortsFor(manifest), prompt: false),
                    "swappiness" => await RunSwappinessAsync(manifest),
                    "systemd-services" => await SystemdServiceInstaller.InstallAllAsync(
                        InstallationConstants.FishMMOMonorepoRoot, WebServersFor(manifest)),
                    "create-migration" => await FromVoidAsync("create-migration", async () =>
                    {
                        await PostgreSQLInstaller.CreateMigration(appSettings);
                        return true;
                    }),
                    "all" => await RunAllComponentsAsync(appSettings, manifest),
                    _ => InstallResult.Fail(componentName, $"Unknown component: '{componentName}'. Use --help for component list."),
                };
            }
            catch (Exception ex)
            {
                await Log.Error("FishMMOInstaller", $"Component '{componentName}' threw an exception", ex);
                result = InstallResult.Fail(componentName, ex.Message);
            }

            sw.Stop();
            return result with { Duration = sw.Elapsed };
        }

        /// <summary>The manifest's firewall rules, or HTTPS plus the UDP game range when it names none.</summary>
        private static IReadOnlyList<FirewallPortSpec> FirewallPortsFor(InstallManifest? manifest) =>
            manifest is { FirewallPorts.Count: > 0 } ? manifest.FirewallPorts : FirewallInstaller.DefaultPorts;

        /// <summary>
        /// Runs the swappiness component without prompts, with the manifest's value, else
        /// <c>FISHMMO_SWAPPINESS</c>, else the default.
        /// </summary>
        private static async Task<InstallResult> RunSwappinessAsync(InstallManifest? manifest)
        {
            if (!SwappinessInstaller.TryResolveConfiguredValue(manifest, out int value, out string? error))
                return InstallResult.Fail(SwappinessInstaller.ComponentName, error);
            return await SwappinessInstaller.ApplyAsync(value, interactive: false);
        }

        /// <summary>The manifest's web server selection, or null (all servers) when it names none.</summary>
        private static IReadOnlyList<string>? WebServersFor(InstallManifest? manifest) =>
            manifest is { WebServers.Count: > 0 } ? manifest.WebServers : null;

        /// <summary>
        /// True when the component list will run <paramref name="component"/> itself,
        /// either by name or through the <c>all</c> pseudo-component.
        /// </summary>
        private static bool ComponentsInclude(InstallManifest manifest, string component) =>
            manifest.Components.Any(c =>
                c.Equals(component, StringComparison.OrdinalIgnoreCase) ||
                c.Equals("all", StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Runs a full install manifest — validates component names, pre-sorts by
        /// dependency order, installs each, configures firewall and systemd services
        /// if requested, and optionally validates the result.
        /// </summary>
        public static async Task<List<InstallResult>> RunManifestAsync(
            InstallManifest manifest,
            AppSettings appSettings)
        {
            var results = new List<InstallResult>();

            // Validate component names before starting
            var unknown = manifest.Components
                .Where(c => !DependencyOrder.ContainsKey(c) && !c.Equals("all", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (unknown.Count > 0)
            {
                await Log.Error("FishMMOInstaller",
                    $"Unknown component(s) in install config: {string.Join(", ", unknown)}. " +
                    "Run --list-components for valid names. Aborting.");
                results.Add(InstallResult.Fail("validate",
                    $"Unknown component(s): {string.Join(", ", unknown)}"));
                return results;
            }

            // Sort components by dependency order
            var sorted = manifest.Components
                .Select(c => (name: c, order: DependencyOrder.GetValueOrDefault(c, 999)))
                .OrderBy(x => x.order)
                .ToList();

            await Log.Info("FishMMOInstaller",
                $"Installing {sorted.Count} component(s) in dependency order: " +
                string.Join(" → ", sorted.Select(s => s.name)));

            foreach (var (name, _) in sorted)
            {
                if (manifest.DryRun)
                {
                    string detail = name.ToLowerInvariant() switch
                    {
                        "firewall" => $" (ports: {string.Join(", ", FirewallPortsFor(manifest))})",
                        "systemd-services" => $" (servers: {string.Join(", ", WebServersFor(manifest) ?? new[] { "all" })})",
                        "swappiness" => SwappinessInstaller.TryResolveConfiguredValue(manifest, out int swappiness, out string? swappinessError)
                            ? $" (vm.swappiness = {swappiness})"
                            : $" ({swappinessError})",
                        _ => string.Empty,
                    };
                    await Log.Info("FishMMOInstaller", $"[DRY-RUN] Would install: {name}{detail}");
                    results.Add(InstallResult.Ok(name));
                    continue;
                }

                _ = Log.Info("FishMMOInstaller", $"--- Installing: {name} ---");
                InstallResult result = await RunComponentAsync(name, appSettings, manifest);
                results.Add(result);

                if (!result.Success)
                {
                    await Log.Error("FishMMOInstaller",
                        $"Component '{name}' failed: {result.ErrorMessage}. Aborting remaining installations.");
                    break;
                }
            }

            // Post-install: firewall.
            // Skipped when the component list already ran "firewall" with the same
            // port list; running it twice duplicated netsh rules on Windows, and the
            // component pass used to ignore the manifest's ports entirely.
            if (manifest.ConfigureFirewall && ComponentsInclude(manifest, "firewall"))
            {
                await Log.Info("FishMMOInstaller",
                    "configureFirewall is set but 'firewall' is already in components; rules were applied in that step.");
            }
            else if (manifest.ConfigureFirewall)
            {
                var ports = FirewallPortsFor(manifest);

                if (manifest.DryRun)
                {
                    await Log.Info("FishMMOInstaller",
                        $"[DRY-RUN] Would configure firewall for ports: {string.Join(", ", ports)}");
                    results.Add(InstallResult.Ok("firewall"));
                }
                else
                {
                    _ = Log.Info("FishMMOInstaller", "--- Configuring firewall ---");
                    results.Add(await FirewallInstaller.OpenPortsAsync(ports, prompt: false));
                }
            }

            // Post-install: systemd services. Same dedup rule as the firewall above.
            if (manifest.RegisterSystemdServices && ComponentsInclude(manifest, "systemd-services"))
            {
                await Log.Info("FishMMOInstaller",
                    "registerSystemdServices is set but 'systemd-services' is already in components; services were registered in that step.");
            }
            else if (manifest.RegisterSystemdServices && RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                if (manifest.DryRun)
                {
                    await Log.Info("FishMMOInstaller", "[DRY-RUN] Would register systemd services for web servers.");
                    results.Add(InstallResult.Ok("systemd-services"));
                }
                else
                {
                    _ = Log.Info("FishMMOInstaller", "--- Registering systemd services ---");
                    results.Add(await SystemdServiceInstaller.InstallAllAsync(
                        InstallationConstants.FishMMOMonorepoRoot, WebServersFor(manifest)));
                }
            }

            // Post-install: validation
            if (manifest.ValidateAfterInstall && !manifest.DryRun)
            {
                _ = Log.Info("FishMMOInstaller", "--- Running post-install validation ---");
                var healthResults = await HealthChecker.RunAllChecksAsync(appSettings);
                foreach (var hr in healthResults)
                {
                    string status = hr.Passed ? "PASS" : "FAIL";
                    string line = $"[{status}] {hr.CheckName}";
                    if (hr.Detail != null) line += $" — {hr.Detail}";
                    Console.WriteLine(line);
                }
            }

            // Summary
            int succeeded = results.Count(r => r.Success);
            int failed = results.Count(r => !r.Success);
            await Log.Info("FishMMOInstaller",
                $"Installation complete: {succeeded} succeeded, {failed} failed.");

            return results;
        }

        /// <summary>
        /// Runs every known component in dependency order. Used by the "all" pseudo-component.
        /// Stops on the first failure.
        /// </summary>
        private static async Task<InstallResult> RunAllComponentsAsync(AppSettings appSettings, InstallManifest? manifest)
        {
            // Development CA trust and kernel tuning must be explicitly selected, never installed by "all".
            var allComponents = DependencyOrder
                .Where(kv => !kv.Key.Equals("dev-certificates", StringComparison.OrdinalIgnoreCase)
                             && !kv.Key.Equals("swappiness", StringComparison.OrdinalIgnoreCase))
                .OrderBy(kv => kv.Value)
                .Select(kv => kv.Key)
                .ToList();

            await Log.Info("FishMMOInstaller",
                $"Installing all {allComponents.Count} components in dependency order: " +
                string.Join(" → ", allComponents));

            int succeeded = 0;
            int failed = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();

            foreach (string name in allComponents)
            {
                _ = Log.Info("FishMMOInstaller", $"--- Installing: {name} ---");
                InstallResult result = await RunComponentAsync(name, appSettings, manifest);

                if (result.Success)
                {
                    succeeded++;
                }
                else
                {
                    failed++;
                    await Log.Error("FishMMOInstaller",
                        $"Component '{name}' failed: {result.ErrorMessage}. Stopping.");
                    sw.Stop();
                    return InstallResult.Fail("all",
                        $"{succeeded} succeeded, {failed} failed (stopped at '{name}': {result.ErrorMessage})",
                        sw.Elapsed);
                }
            }

            sw.Stop();
            return InstallResult.Ok("all", sw.Elapsed);
        }

        /// <summary>Wraps a bool-returning async install method in an InstallResult.</summary>
        private static async Task<InstallResult> FromBoolAsync(string name, Func<Task<bool>> action)
        {
            try
            {
                bool ok = await action();
                return ok
                    ? InstallResult.Ok(name)
                    : InstallResult.Fail(name, "Installation returned failure.");
            }
            catch (Exception ex)
            {
                return InstallResult.Fail(name, ex.Message);
            }
        }

        /// <summary>Wraps a void-returning install method in an InstallResult with error handling.</summary>
        private static async Task<InstallResult> FromVoidAsync(string name, Func<Task<bool>> action)
        {
            try
            {
                bool ok = await action();
                return ok
                    ? InstallResult.Ok(name)
                    : InstallResult.Fail(name, "Installation returned failure.");
            }
            catch (Exception ex)
            {
                return InstallResult.Fail(name, ex.Message);
            }
        }
    }
}