using FishMMO.Installer;

// Assertion harness for SwappinessPlanner. Pure text in, text out: no file under /etc, /usr or
// /proc is read or written. Exit code 0 = all pass.

int passed = 0;
var failures = new List<string>();

void Check(string name, bool condition, string detail = "")
{
	if (condition)
	{
		passed++;
		Console.WriteLine($"  PASS  {name}");
	}
	else
	{
		string message = $"  FAIL  {name}{(detail.Length > 0 ? ": " + detail : string.Empty)}";
		failures.Add(message);
		Console.WriteLine(message);
	}
}

void Equal<T>(string name, T expected, T actual) =>
	Check(name, EqualityComparer<T>.Default.Equals(expected, actual), $"expected <{expected}>, got <{actual}>");

void SequenceEqual(string name, IEnumerable<string> expected, IEnumerable<string> actual) =>
	Check(name, expected.SequenceEqual(actual),
		$"expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");

// ──────────────────────────────────────────────────────────────────────
//  CachyOS's zram rule, exactly as shipped in /usr/lib/udev/rules.d/30-zram.rules
// ──────────────────────────────────────────────────────────────────────

const string cachyRule =
	"# When used with ZRAM, it is better to prefer page out only anonymous pages,\n" +
	"# because it ensures that they do not go out of memory, but will be just\n" +
	"# compressed. If we do frequent flushing of file pages, that increases the\n" +
	"# percentage of page cache misses, which in the long term gives additional\n" +
	"# cycles to re-read the same data from disk that was previously in page cache.\n" +
	"# This is the reason why it is recommended to use high values from 100 to keep\n" +
	"# the page cache as hermetic as possible, because otherwise it is \"expensive\"\n" +
	"# to read data from disk again. At the same time, uncompressing pages from ZRAM\n" +
	"# is not as expensive and is usually very fast on modern CPUs.\n" +
	"#\n" +
	"# Also it's better to disable Zswap, as this may prevent ZRAM from working\n" +
	"# properly or keeping a proper count of compressed pages via zramctl.\n" +
	"ACTION==\"change\", KERNEL==\"zram0\", ATTR{initstate}==\"1\", SYSCTL{vm.swappiness}=\"150\", \\\n" +
	"    RUN+=\"/bin/sh -c 'echo N > /sys/module/zswap/parameters/enabled'\"\n";

const string cachyPath = "/usr/lib/udev/rules.d/30-zram.rules";

Console.WriteLine("-- CachyOS zram rule --");
SequenceEqual("finds the one value", new[] { "150" }, SwappinessPlanner.FindUdevSwappinessValues(cachyRule));
Check("not ours", !SwappinessPlanner.IsManaged(cachyRule));

string cachyOverride = SwappinessPlanner.BuildUdevOverride(cachyRule, cachyPath, 10);
string[] overrideLines = cachyOverride.Split('\n');
Check("override starts with the marker comment", overrideLines[0].StartsWith(SwappinessPlanner.ManagedMarker + ":"), overrideLines[0]);
Check("marker comment names the original", overrideLines[0].Contains(cachyPath));
Equal("override is the original with only the value changed",
	cachyRule.Replace("SYSCTL{vm.swappiness}=\"150\"", "SYSCTL{vm.swappiness}=\"10\""),
	string.Join('\n', overrideLines.Skip(1)));
Check("rule lines match the reference fix",
	cachyOverride.Contains(
		"ACTION==\"change\", KERNEL==\"zram0\", ATTR{initstate}==\"1\", SYSCTL{vm.swappiness}=\"10\", \\\n" +
		"    RUN+=\"/bin/sh -c 'echo N > /sys/module/zswap/parameters/enabled'\"\n"));
Check("ATTR{initstate} match key untouched", cachyOverride.Contains("ATTR{initstate}==\"1\""));
Check("override is ours", SwappinessPlanner.IsManaged(cachyOverride));
SequenceEqual("override sets 10", new[] { "10" }, SwappinessPlanner.FindUdevSwappinessValues(cachyOverride));
Equal("rebuilding an override does not stack comments",
	cachyOverride, SwappinessPlanner.BuildUdevOverride(cachyOverride, cachyPath, 10));
Equal("re-running with a new value changes only the value",
	cachyOverride.Replace("=\"10\"", "=\"30\""), SwappinessPlanner.BuildUdevOverride(cachyOverride, cachyPath, 30));

string inPlace = SwappinessPlanner.BuildUdevInPlaceEdit(cachyRule, "30-zram.rules", 10);
Check("in-place edit names its backup", inPlace.Split('\n')[0].Contains("30-zram.rules" + SwappinessPlanner.BackupSuffix));
Equal("in-place edit keeps the rest", string.Join('\n', overrideLines.Skip(1)), string.Join('\n', inPlace.Split('\n').Skip(1)));

// The hand-written fix: a comment that is not the marker, value already 10.
const string handRule =
	"# FishMMO server: keep game-server memory in RAM (CachyOS default 150 swapped busy servers out; 0.4-2.2 s stalls).\n" +
	"ACTION==\"change\", KERNEL==\"zram0\", ATTR{initstate}==\"1\", SYSCTL{vm.swappiness}=\"10\", \\\n" +
	"    RUN+=\"/bin/sh -c 'echo N > /sys/module/zswap/parameters/enabled'\"\n";
Check("a hand-written rule is not taken for ours", !SwappinessPlanner.IsManaged(handRule));
SequenceEqual("hand-written rule reads 10", new[] { "10" }, SwappinessPlanner.FindUdevSwappinessValues(handRule));

// ──────────────────────────────────────────────────────────────────────
//  Other rule shapes
// ──────────────────────────────────────────────────────────────────────

Console.WriteLine("-- rule with no other actions --");
const string bareRule = "ACTION==\"add\", KERNEL==\"zram0\", SYSCTL{vm.swappiness}=\"180\"\n";
SequenceEqual("finds 180", new[] { "180" }, SwappinessPlanner.FindUdevSwappinessValues(bareRule));
Equal("replaced", "ACTION==\"add\", KERNEL==\"zram0\", SYSCTL{vm.swappiness}=\"10\"\n",
	SwappinessPlanner.ReplaceUdevSwappiness(bareRule, 10));
Equal("slashed key and spaced operator",
	"KERNEL==\"zram*\", SYSCTL{vm/swappiness} = \"10\"",
	SwappinessPlanner.ReplaceUdevSwappiness("KERNEL==\"zram*\", SYSCTL{vm/swappiness} = \"133\"", 10));

Console.WriteLine("-- two rules in one file --");
const string twoRules =
	"# two devices\n" +
	"ACTION==\"change\", KERNEL==\"zram0\", ATTR{initstate}==\"1\", SYSCTL{vm.swappiness}=\"150\"\n" +
	"# ACTION==\"change\", KERNEL==\"zram9\", SYSCTL{vm.swappiness}=\"199\"\n" +
	"ACTION==\"change\", SYSCTL{vm.swappiness}==\"150\", KERNEL==\"zram1\", SYSCTL{vm.swappiness}=\"100\", SYSCTL{vm.dirty_ratio}=\"20\"\n";
SequenceEqual("finds both assignments, skips the comment and the == match",
	new[] { "150", "100" }, SwappinessPlanner.FindUdevSwappinessValues(twoRules));
string twoReplaced = SwappinessPlanner.ReplaceUdevSwappiness(twoRules, 10);
Equal("both set, comment, match key and other sysctl untouched",
	"# two devices\n" +
	"ACTION==\"change\", KERNEL==\"zram0\", ATTR{initstate}==\"1\", SYSCTL{vm.swappiness}=\"10\"\n" +
	"# ACTION==\"change\", KERNEL==\"zram9\", SYSCTL{vm.swappiness}=\"199\"\n" +
	"ACTION==\"change\", SYSCTL{vm.swappiness}==\"150\", KERNEL==\"zram1\", SYSCTL{vm.swappiness}=\"10\", SYSCTL{vm.dirty_ratio}=\"20\"\n",
	twoReplaced);
Equal("CRLF line endings kept", "A\r\nSYSCTL{vm.swappiness}=\"10\"\r\n",
	SwappinessPlanner.ReplaceUdevSwappiness("A\r\nSYSCTL{vm.swappiness}=\"60\"\r\n", 10));
Check("a rule without swappiness has no values",
	SwappinessPlanner.FindUdevSwappinessValues("ACTION==\"add\", SUBSYSTEM==\"block\", RUN+=\"/bin/true\"\n").Count == 0);

// ──────────────────────────────────────────────────────────────────────
//  sysctl files
// ──────────────────────────────────────────────────────────────────────

Console.WriteLine("-- sysctl file with comments and spaces --");
const string cachySysctl =
	"# The sysctl swappiness parameter determines the kernel's preference for pushing anonymous pages or page cache to disk in memory-starved situations.\n" +
	"# A low value causes the kernel to prefer freeing up open files (page cache), a high value causes the kernel to try to use swap space,\n" +
	"# and a value of 100 means IO cost is assumed to be equal.\n" +
	"vm.swappiness = 100\n" +
	"\n" +
	"# vm.swappiness = 5\n" +
	"; vm.swappiness = 7\n" +
	"vm.vfs_cache_pressure = 50\n";
Equal("parses 100", "100", SwappinessPlanner.ParseSysctlSwappiness(cachySysctl));
string rewritten = SwappinessPlanner.RewriteSysctlSwappiness(cachySysctl, 10, "70-cachyos-settings.conf");
Check("rewrite keeps the spacing", rewritten.Contains("\nvm.swappiness = 10\n"));
Check("rewrite keeps the commented lines", rewritten.Contains("# vm.swappiness = 5\n") && rewritten.Contains("; vm.swappiness = 7\n"));
Check("rewrite keeps other keys", rewritten.Contains("vm.vfs_cache_pressure = 50\n"));
Check("rewrite is marked", SwappinessPlanner.IsManaged(rewritten));
Equal("rewrite reads 10", "10", SwappinessPlanner.ParseSysctlSwappiness(rewritten));
Equal("rewrite is the original plus one comment line",
	cachySysctl.Replace("vm.swappiness = 100", "vm.swappiness = 10"),
	string.Join('\n', rewritten.Split('\n').Skip(1)));
Equal("rewriting a rewrite does not stack comments",
	rewritten, SwappinessPlanner.RewriteSysctlSwappiness(rewritten, 10, "70-cachyos-settings.conf"));

Equal("last assignment wins", "30",
	SwappinessPlanner.ParseSysctlSwappiness("vm.swappiness=60\n  -vm/swappiness =  30  \n"));
Equal("no tabs or spaces at all", "1", SwappinessPlanner.ParseSysctlSwappiness("vm.swappiness=1"));
Equal("unset is null", null, SwappinessPlanner.ParseSysctlSwappiness("# nothing\nvm.dirty_ratio = 10\nvm.swappiness_other = 3\n"));
Equal("assignment appended when absent",
	"kernel.pid_max = 4194304\nvm.swappiness = 10\n",
	string.Join('\n', SwappinessPlanner.RewriteSysctlSwappiness("kernel.pid_max = 4194304", 10, "x.conf").Split('\n').Skip(1)));

string dropIn = SwappinessPlanner.BuildSysctlDropIn(10);
Check("drop-in is marked", dropIn.StartsWith(SwappinessPlanner.ManagedMarker));
Equal("drop-in reads 10", "10", SwappinessPlanner.ParseSysctlSwappiness(dropIn));

// ──────────────────────────────────────────────────────────────────────
//  Ordering
// ──────────────────────────────────────────────────────────────────────

Console.WriteLine("-- ordering --");
var files = new[]
{
	new SwappinessConfigFile("/usr/lib/sysctl.d", "70-cachyos-settings.conf", "vm.swappiness = 100\n"),
	new SwappinessConfigFile("/usr/lib/sysctl.d", "50-default.conf", "kernel.sysrq = 16\n"),
	new SwappinessConfigFile("/usr/lib/sysctl.d", "80-masked.conf", "vm.swappiness = 200\n"),
	new SwappinessConfigFile("/etc/sysctl.d", "80-masked.conf", ""),
	new SwappinessConfigFile("/run/sysctl.d", "75-run.conf", "vm.swappiness = 90\n"),
	new SwappinessConfigFile("/lib/sysctl.d", "75-run.conf", "vm.swappiness = 1\n"),
};
IReadOnlyList<SwappinessConfigFile> effective = SwappinessPlanner.ResolveEffective(files, SwappinessPlanner.SysctlDirectories);
SequenceEqual("effective files sorted by name",
	new[] { "50-default.conf", "70-cachyos-settings.conf", "75-run.conf", "80-masked.conf" },
	effective.Select(f => f.FileName));
Equal("/etc masks /usr/lib of the same name", "/etc/sysctl.d/80-masked.conf",
	effective.Single(f => f.FileName == "80-masked.conf").FullPath);
Equal("/run masks /lib of the same name", "/run/sysctl.d/75-run.conf",
	effective.Single(f => f.FileName == "75-run.conf").FullPath);
Equal("winner is the last name that sets it", "/run/sysctl.d/75-run.conf",
	SwappinessPlanner.PredictSysctlSystemWinner(effective, null)?.FullPath);
var sysctlConf = new SwappinessConfigFile("/etc", "sysctl.conf", "vm.swappiness=60\n");
Equal("/etc/sysctl.conf is applied after every sysctl.d file", "/etc/sysctl.conf",
	SwappinessPlanner.PredictSysctlSystemWinner(effective, sysctlConf)?.FullPath);
Equal("/etc/sysctl.conf without the key does not win", "/run/sysctl.d/75-run.conf",
	SwappinessPlanner.PredictSysctlSystemWinner(effective, new SwappinessConfigFile("/etc", "sysctl.conf", "# empty\n"))?.FullPath);
Equal("shadowed original of an /etc override", "/usr/lib/sysctl.d/80-masked.conf",
	SwappinessPlanner.FindShadowed(files, effective.Single(f => f.FileName == "80-masked.conf"), SwappinessPlanner.SysctlDirectories)?.FullPath);

Equal("CachyOS: 99-fishmmo.conf sorts after 70-cachyos-settings.conf", "99-fishmmo.conf",
	SwappinessPlanner.ChooseSysctlFileName(new[] { "70-cachyos-settings.conf" }));
Equal("no competitors: default name", "99-fishmmo.conf",
	SwappinessPlanner.ChooseSysctlFileName(Array.Empty<string>()));
Equal("Debian/Ubuntu 99-sysctl.conf link sorts after 99-fishmmo.conf", "99-zz-fishmmo.conf",
	SwappinessPlanner.ChooseSysctlFileName(new[] { "10-pop-default-settings.conf", "99-sysctl.conf" }));
Equal("a hand-made file of our own name is replaced, not beaten", "99-fishmmo.conf",
	SwappinessPlanner.ChooseSysctlFileName(new[] { "99-fishmmo.conf" }));
Equal("99-zzz sorts after 99-zz-fishmmo", "zz-fishmmo.conf",
	SwappinessPlanner.ChooseSysctlFileName(new[] { "99-zzz-local.conf" }));
Equal("nothing sorts after zzzzz", null,
	SwappinessPlanner.ChooseSysctlFileName(new[] { "zzzzz.conf" }));
Equal("byte order, not culture: 'Z' sorts after digits and before 'z'", "zz-fishmmo.conf",
	SwappinessPlanner.ChooseSysctlFileName(new[] { "Z-upper.conf" }));

var rules = new[]
{
	new SwappinessConfigFile("/usr/lib/udev/rules.d", "30-zram.rules", cachyRule),
	new SwappinessConfigFile("/etc/udev/rules.d", "30-zram.rules", cachyOverride),
	new SwappinessConfigFile("/lib/udev/rules.d", "30-zram.rules", cachyRule),
};
IReadOnlyList<SwappinessConfigFile> effectiveRules = SwappinessPlanner.ResolveEffective(rules, SwappinessPlanner.UdevRuleDirectories);
Equal("udev: the /etc override is the rule read", "/etc/udev/rules.d/30-zram.rules", effectiveRules.Single().FullPath);
Equal("udev: the override shadows the /usr/lib original", cachyPath,
	SwappinessPlanner.FindShadowed(rules, effectiveRules.Single(), SwappinessPlanner.UdevRuleDirectories)?.FullPath);

// ──────────────────────────────────────────────────────────────────────
//  Values, tuned and zram
// ──────────────────────────────────────────────────────────────────────

Console.WriteLine("-- values, tuned, zram --");
Check("empty input takes the default", SwappinessPlanner.TryParseValue("  ", 10, out int v1) && v1 == 10);
Check("0 accepted", SwappinessPlanner.TryParseValue("0", 10, out int v2) && v2 == 0);
Check("200 accepted", SwappinessPlanner.TryParseValue("200", 10, out int v3) && v3 == 200);
Check("201 refused", !SwappinessPlanner.TryParseValue("201", 10, out _));
Check("-1 refused", !SwappinessPlanner.TryParseValue("-1", 10, out _));
Check("text refused", !SwappinessPlanner.TryParseValue("ten", 10, out _));
Check("SameValue ignores spaces", SwappinessPlanner.SameValue(" 10\n", 10));

Equal("tuned active profile", "throughput-performance",
	SwappinessPlanner.ParseTunedActiveProfile("Current active profile: throughput-performance\n"));
Equal("tuned no profile", null, SwappinessPlanner.ParseTunedActiveProfile("No current active profile.\n"));
Check("tuned reapply_sysctl defaults on", SwappinessPlanner.ParseTunedReapplySysctl(null));
Check("tuned reapply_sysctl = 0 read", !SwappinessPlanner.ParseTunedReapplySysctl("# comment\nreapply_sysctl = 0\n"));
(string? tunedSwappiness, IReadOnlyList<string> includes) = SwappinessPlanner.ParseTunedProfile(
	"[main]\nsummary=Optimize for a virtual guest\ninclude=throughput-performance\n\n[sysctl]\nvm.dirty_ratio = 30\nvm.swappiness = 30\n");
Equal("tuned profile swappiness", "30", tunedSwappiness);
SequenceEqual("tuned profile includes", new[] { "throughput-performance" }, includes);
Equal("tuned profile without swappiness", null,
	SwappinessPlanner.ParseTunedProfile("[main]\nsummary=x\n[cpu]\ngovernor=performance\n").Swappiness);

SequenceEqual("zram in /proc/swaps",
	new[] { "/dev/zram0 (10210452 of 31935484 KiB used)" },
	SwappinessPlanner.ParseZramSwaps(
		"Filename\t\t\t\tType\t\tSize\t\tUsed\t\tPriority\n" +
		"/dev/zram0                              partition\t31935484\t10210452\t100\n" +
		"/swapfile                               file\t\t8388604\t\t0\t\t-2\n"));
Check("no zram", SwappinessPlanner.ParseZramSwaps("Filename\tType\tSize\tUsed\tPriority\n").Count == 0);

Console.WriteLine();
Console.WriteLine($"{passed} passed, {failures.Count} failed");
if (failures.Count > 0)
{
	Console.WriteLine();
	Console.WriteLine("Failures:");
	foreach (string failure in failures)
	{
		Console.WriteLine(failure);
	}
}
return failures.Count == 0 ? 0 : 1;
