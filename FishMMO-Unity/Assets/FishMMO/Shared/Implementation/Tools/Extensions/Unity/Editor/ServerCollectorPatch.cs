#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace FishMMO.Shared
{
	/// <summary>
	/// Builds the Linux server with a changed copy of IL2CPP's garbage collector (bdwgc): marking on several threads, a cheaper
	/// write barrier, and more passes before the world is stopped for good. Unity's own files are not touched: the changed ones
	/// are written under Library and laid over the originals by a compiler flag.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Never pass PARALLEL_MARK without these edits.</b> The collector's parallel path skips the hook IL2CPP marks weak
	/// tables through, so every value held only by a ConditionalWeakTable is freed while in use.
	/// </para>
	/// <para>
	/// <b>Unity upgrades.</b> Every edit must match its file exactly once. When one does not, the build stops rather than
	/// shipping a collector with half the edits; the edit then has to be carried over to the new source by hand.
	/// </para>
	/// </remarks>
	public static class ServerCollectorPatch
	{
		/// <summary>One replacement in one of the collector's files.</summary>
		public readonly struct Edit
		{
			public readonly string File;
			public readonly string Find;
			public readonly string Replace;

			public Edit(string file, string find, string replace)
			{
				File = file;
				Find = find;
				Replace = replace;
			}
		}

		/// <summary>
		/// Times the collector may try to finish within its time slice before it stops the world until it is done. Each try
		/// leaves less changed memory for the next, so the last stop is short; the collector's own default is 1.
		/// </summary>
		public const int FinishAttempts = 8;

		public static readonly IReadOnlyList<Edit> Edits = new[]
		{
			new Edit("mark.c",
@"                if (GC_parallel) {
                  GC_do_parallel_mark();",
@"                /* FISHMMO EDIT: only when this mark may not be cut short;  */
                /* a time-sliced mark goes on in small steps below.         */
                if (GC_parallel && GC_mark_to_completion) {
                  GC_do_parallel_mark();"),
			new Edit("mark.c",
@"                  if (GC_mark_state == MS_ROOTS_PUSHED) {
                    GC_mark_state = MS_NONE;
                    return(TRUE);
                  }
                  break;
                }
#           endif",
@"                  if (GC_mark_state == MS_ROOTS_PUSHED) {
                    /* FISHMMO EDIT: as in the single-threaded case below.  */
                    /* Without it the values of weak tables (ephemerons)    */
                    /* are never marked and are freed while in use.         */
                    GC_mark_stack_empty_proc empty_proc = GC_get_mark_stack_empty();
                    if (empty_proc) {
                      GC_mark_stack_top = empty_proc(GC_mark_stack_top, GC_mark_stack_limit);
                      if ((word)GC_mark_stack_top >= (word)GC_mark_stack)
                        break;
                    }
                    if (GC_mark_state != MS_ROOTS_PUSHED)
                      break;
                    GC_mark_state = MS_NONE;
                    return(TRUE);
                  }
                  break;
                }
#           endif"),
			new Edit("alloc.c",
@"        GC_initiate_gc();
        for (i = 0;;i++) {",
@"        GC_initiate_gc();
#       ifdef PARALLEL_MARK
          /* FISHMMO EDIT: see GC_mark_some. */
          GC_mark_to_completion = stop_func == GC_never_stop_func;
#       endif
        for (i = 0;;i++) {"),
			new Edit("alloc.c",
@"          if (GC_mark_some(GC_approx_sp())) break;
        }
",
@"          if (GC_mark_some(GC_approx_sp())) break;
        }
#       ifdef PARALLEL_MARK
          GC_mark_to_completion = FALSE;
#       endif
"),
			new Edit("alloc.c",
@"  int GC_parallel = FALSE;      /* By default, parallel GC is off.      */
",
@"  int GC_parallel = FALSE;      /* By default, parallel GC is off.      */
  /* FISHMMO EDIT: whether the mark under way runs to its end with the      */
  /* world stopped, so that the parallel markers may take it.               */
  GC_INNER GC_bool GC_mark_to_completion = FALSE;
"),
			new Edit("os_dep.c",
@"    word index = PHT_HASH(p);
    async_set_pht_entry_from_index(GC_dirty_pages, index);
  }
#endif",
@"    word index = PHT_HASH(p);
    /* FISHMMO EDIT: a page already dirty is left alone. The bits are only  */
    /* cleared with the world stopped, so a bit seen set after the store    */
    /* covers it, and writers stop sharing a contended cache line.          */
    if (get_pht_entry_from_index((volatile word *)GC_dirty_pages, index))
      return;
    async_set_pht_entry_from_index(GC_dirty_pages, index);
  }
#endif")
		};

		/// <summary><paramref name="source"/> with the edits for <paramref name="file"/>; throws when one does not match exactly once.</summary>
		public static string Apply(string file, string source)
		{
			bool windowsLines = source.Contains("\r\n");
			foreach (Edit edit in Edits)
			{
				if (edit.File != file)
				{
					continue;
				}
				string find = Lines(edit.Find, windowsLines);
				int at = source.IndexOf(find, StringComparison.Ordinal);
				if (at < 0 || source.IndexOf(find, at + 1, StringComparison.Ordinal) >= 0)
				{
					throw new InvalidOperationException($"The garbage collector's {file} is not the one ServerCollectorPatch was written for " +
						$"({(at < 0 ? "no match" : "several matches")} for \"{edit.Find.Trim().Split('\n')[0].Trim()}\"). Carry the edit over to this Unity version.");
				}
				source = source.Substring(0, at) + Lines(edit.Replace, windowsLines) + source.Substring(at + find.Length);
			}
			return source;
		}

		/// <summary>
		/// Writes the changed files under <paramref name="outputRoot"/> and returns the IL2CPP arguments that compile them in
		/// place of those in <paramref name="collectorFolder"/>. The folder is named after the contents, so a changed edit is a
		/// changed argument and the build compiles the collector again.
		/// </summary>
		public static string Prepare(string collectorFolder, string outputRoot)
		{
			collectorFolder = Path.GetFullPath(collectorFolder).Replace('\\', '/');
			var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
			foreach (Edit edit in Edits)
			{
				if (!files.ContainsKey(edit.File))
				{
					files[edit.File] = Apply(edit.File, File.ReadAllText(Path.Combine(collectorFolder, edit.File), Latin1));
				}
			}

			string folder = Path.Combine(Path.GetFullPath(outputRoot), Hash(files)).Replace('\\', '/');
			Directory.CreateDirectory(folder);
			var contents = new StringBuilder();
			foreach (KeyValuePair<string, string> file in files)
			{
				File.WriteAllText(Path.Combine(folder, file.Key), file.Value, Latin1);
				contents.Append(contents.Length == 0 ? "" : ",\n")
					.Append($"  {{ \"name\": \"{file.Key}\", \"type\": \"file\", \"external-contents\": \"{folder}/{file.Key}\" }}");
			}
			string overlay = folder + "/overlay.yaml";
			File.WriteAllText(overlay, "{ \"version\": 0, \"case-sensitive\": \"true\", \"roots\": [ { \"name\": \"" + collectorFolder +
				"\", \"type\": \"directory\", \"contents\": [\n" + contents + "\n] } ] }\n");
			if (overlay.IndexOf(' ') >= 0)
			{
				throw new InvalidOperationException($"The server's garbage collector cannot be built from a path with a space in it: {overlay}");
			}
			return $"--compiler-flags=\"-DPARALLEL_MARK -DMAX_PRIOR_ATTEMPTS={FinishAttempts} -ivfsoverlay{overlay}\"";
		}

		/// <summary>
		/// <paramref name="arguments"/> without what <see cref="Prepare"/> added. A build that was killed leaves it in the project
		/// settings, and no other build may compile with it.
		/// </summary>
		public static string Without(string arguments) =>
			System.Text.RegularExpressions.Regex.Replace(arguments ?? string.Empty, " ?--compiler-flags=\"-DPARALLEL_MARK [^\"]*\"", string.Empty);

		/// <summary>Reads and writes every byte as it is, whatever the file's encoding.</summary>
		private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

		private static string Lines(string text, bool windows)
		{
			text = text.Replace("\r\n", "\n");
			return windows ? text.Replace("\n", "\r\n") : text;
		}

		private static string Hash(SortedDictionary<string, string> files)
		{
			using (SHA256 sha = SHA256.Create())
			{
				var all = new StringBuilder();
				foreach (KeyValuePair<string, string> file in files)
				{
					all.Append(file.Key).Append('\0').Append(file.Value).Append('\0');
				}
				return BitConverter.ToString(sha.ComputeHash(Latin1.GetBytes(all.ToString()))).Replace("-", "").Substring(0, 16).ToLowerInvariant();
			}
		}
	}
}
#endif
