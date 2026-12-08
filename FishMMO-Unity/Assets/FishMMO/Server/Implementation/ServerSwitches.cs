using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Server.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// The server's ways of doing the same work that can be changed while it runs, by name. Each system lists its own as it
	/// starts; the server's configuration may set one (a key of the switch's name), and a load test may compare two values of
	/// one within a single run.
	/// </summary>
	/// <remarks>
	/// Only what players cannot tell apart belongs here: how work is done, never what it results in. Main thread, outside a tick.
	/// </remarks>
	public static class ServerSwitches
	{
		private sealed class Entry
		{
			public string Name;
			public Func<string> Get;
			/// <summary>Sets the value written as text; false when there is no such value.</summary>
			public Func<string, bool> TrySet;
			public string Values;
		}

		private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

		/// <summary>Lists a switch with named values and takes its value from <paramref name="configuration"/> when that has one.</summary>
		public static void Add<T>(string name, Func<T> get, Action<T> set, IServerConfiguration configuration) where T : struct, Enum
		{
			Add(new Entry
			{
				Name = name,
				Get = () => get().ToString(),
				TrySet = text =>
				{
					// By name alone: the parser also takes any number, whether or not it is a value.
					foreach (T value in (T[])Enum.GetValues(typeof(T)))
					{
						if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase))
						{
							set(value);
							return true;
						}
					}
					return false;
				},
				Values = string.Join(", ", Enum.GetNames(typeof(T))),
			}, configuration);
		}

		/// <summary>Lists a switch that is on or off and takes its value from <paramref name="configuration"/> when that has one.</summary>
		public static void Add(string name, Func<bool> get, Action<bool> set, IServerConfiguration configuration)
		{
			Add(new Entry
			{
				Name = name,
				Get = () => get() ? "On" : "Off",
				TrySet = text =>
				{
					bool on = string.Equals(text, "on", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
					if (!on && !string.Equals(text, "off", StringComparison.OrdinalIgnoreCase) && !string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
					{
						return false;
					}
					set(on);
					return true;
				},
				Values = "Off, On",
			}, configuration);
		}

		private static void Add(Entry entry, IServerConfiguration configuration)
		{
			entries[entry.Name] = entry;
			if (configuration != null && configuration.TryGetString(entry.Name, out string text) && !string.IsNullOrWhiteSpace(text) &&
				!entry.TrySet(text.Trim()))
			{
				_ = Log.Warning("ServerSwitches", $"{entry.Name}={text.Trim()} is not one of {entry.Values}; it stays {entry.Get()}.");
			}
			_ = Log.Info("ServerSwitches", $"{entry.Name}: {entry.Get()}.");
		}

		private static readonly List<(string Name, Func<long> Compared, Func<long> Differed)> checks = new List<(string, Func<long>, Func<long>)>();

		/// <summary>Lists the counts a switch keeps while it works both ways out and compares them: how many, and how many differed.</summary>
		public static void AddCheck(string name, Func<long> compared, Func<long> differed)
		{
			checks.RemoveAll(check => check.Name == name);
			checks.Add((name, compared, differed));
		}

		/// <summary>What the switches that compared anything found since the server started, or null when none did.</summary>
		public static string DescribeChecks()
		{
			var parts = new List<string>();
			foreach ((string name, Func<long> compared, Func<long> differed) in checks)
			{
				long count = compared(), wrong = differed();
				if (count > 0 || wrong > 0)
				{
					parts.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1:N0} of {2:N0}", name, wrong, count));
				}
			}
			return parts.Count == 0 ? null : $"Both ways compared since the server started, and different: {string.Join("; ", parts)}.";
		}

		/// <summary>The value of a switch now, or null when there is none of that name.</summary>
		public static string Get(string name) => name != null && entries.TryGetValue(name, out Entry entry) ? entry.Get() : null;

		/// <summary>Sets a switch; false, with why, when there is no such switch or no such value.</summary>
		public static bool TrySet(string name, string value, out string problem)
		{
			if (name == null || !entries.TryGetValue(name, out Entry entry))
			{
				problem = $"No switch is called '{name}'. There are: {string.Join(", ", entries.Keys)}.";
				return false;
			}
			if (!entry.TrySet(value))
			{
				problem = $"{entry.Name} is one of {entry.Values}, not '{value}'.";
				return false;
			}
			problem = null;
			return true;
		}

		/// <summary>Forgets every switch (tests; a play session that starts without a domain reload). Their values stay.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		internal static void Clear()
		{
			entries.Clear();
			checks.Clear();
		}
	}
}
