using System;
using System.Collections;
using System.Collections.Generic;

namespace FishMMO.Server.Core
{
	/// <summary>
	/// Which of several server processes started from the same folder this one is, and the configuration values that set it
	/// apart from the others.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One machine can run more than one scene server from one build folder: each process has its own main thread, which is
	/// what limits how many players one process can hold. They share the folder's SceneServer.cfg, so what must differ between
	/// them (the port, the name the world server and the health monitor know it by, its job worker count) comes from the
	/// process's environment instead: <c>FISHMMO_CFG_&lt;Key&gt;=&lt;value&gt;</c> replaces that key of the file for this
	/// process only, and is never written back to the file.
	/// </para>
	/// <para>
	/// <c>FISHMMO_SERVER_INSTANCE=&lt;name&gt;</c> names the process, so the files it watches or writes beside the executable
	/// (a load test's request file, heap reports) are its own. Unset, nothing changes: the first process keeps today's names.
	/// </para>
	/// </remarks>
	public static class ServerInstance
	{
		/// <summary>The environment variable that names this process among several started from one folder.</summary>
		public const string InstanceVariable = "FISHMMO_SERVER_INSTANCE";

		/// <summary>The prefix of environment variables that replace one configuration key each for this process.</summary>
		public const string OverridePrefix = "FISHMMO_CFG_";

		private static string name;
		private static bool resolved;

		/// <summary>This process's instance name, or empty for the first (unnamed) one.</summary>
		public static string Name
		{
			get
			{
				if (!resolved)
				{
					name = Clean(Environment.GetEnvironmentVariable(InstanceVariable));
					resolved = true;
				}
				return name;
			}
		}

		/// <summary>
		/// The name of a file beside the executable that belongs to this process: <paramref name="fileName"/> itself for the
		/// unnamed instance, otherwise the instance name put before the extension ("simulate.request" becomes
		/// "simulate-2.request" for instance "2").
		/// </summary>
		public static string FileName(string fileName)
		{
			return FileName(fileName, Name);
		}

		/// <summary><see cref="FileName(string)"/> for a given instance name.</summary>
		public static string FileName(string fileName, string instance)
		{
			instance = Clean(instance);
			if (instance.Length == 0 || string.IsNullOrEmpty(fileName))
			{
				return fileName;
			}
			int dot = fileName.LastIndexOf('.');
			return dot <= 0 ? $"{fileName}-{instance}" : $"{fileName.Substring(0, dot)}-{instance}{fileName.Substring(dot)}";
		}

		/// <summary>
		/// The configuration keys the environment replaces, and their values, in key order: every <see cref="OverridePrefix"/>
		/// variable with a key after the prefix. An empty value is kept (it sets the key to empty).
		/// </summary>
		public static List<KeyValuePair<string, string>> Overrides(IDictionary environment)
		{
			List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
			if (environment == null)
			{
				return found;
			}
			foreach (DictionaryEntry entry in environment)
			{
				if (entry.Key is not string variable || !variable.StartsWith(OverridePrefix, StringComparison.Ordinal))
				{
					continue;
				}
				string key = variable.Substring(OverridePrefix.Length).Trim();
				if (key.Length == 0)
				{
					continue;
				}
				found.Add(new KeyValuePair<string, string>(key, (entry.Value as string ?? string.Empty).Trim()));
			}
			found.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
			return found;
		}

		/// <summary>Only letters, digits, '-' and '_' are kept, so the name is safe inside a file name.</summary>
		private static string Clean(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return string.Empty;
			}
			char[] kept = new char[value.Length];
			int count = 0;
			foreach (char c in value.Trim())
			{
				if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
				{
					kept[count++] = c;
				}
			}
			return new string(kept, 0, count);
		}
	}
}
