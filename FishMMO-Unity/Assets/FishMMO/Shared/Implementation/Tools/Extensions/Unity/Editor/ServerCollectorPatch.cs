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
	/// write barrier, more passes before the world is stopped for good, threads that leave without
	/// finishing the collection under way (IL2CPP attaches and detaches a native thread for every call into managed code, so every
	/// packet received), steps that stop the world kept <see cref="StopGapMilliseconds"/> apart, and a line in the log
	/// (<c>[Collector]</c>) for every
	/// step that held the program up for <see cref="SlowStepMilliseconds"/> or longer. Unity's own files are not touched: the changed ones
	/// are written under Library and laid over the originals by a compiler flag. One edit is to IL2CPP's runtime rather than to
	/// its collector: what a volatile read or write costs (<see cref="RuntimeEdits"/>).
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

		/// <summary>Milliseconds a step of a collection may take before it is written to the log with what took the time.</summary>
		public const int SlowStepMilliseconds = 8;

		/// <summary>
		/// Least milliseconds between two steps that stop the world to end a collection: an attempt to finish, and the last stop
		/// (with the finishing work that must follow it at once). A little over one 30 Hz tick, so two of them never land in one
		/// frame, where an attempt given up, the last stop and the finishing work once made a single 67.7 ms frame. Marking goes on
		/// in between; a mark that is done inside the gap waits, with nothing left to mark, for the first step after it. The start
		/// of a collection is not held back: held, the heap grows instead of being collected. Only a stop of
		/// <see cref="SlowStepMilliseconds"/> or more is followed by a gap: a shorter one cannot make a long frame, and every gap
		/// is time in which the heap grows.
		/// </summary>
		public const int StopGapMilliseconds = 34;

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
          if (changed == 0 && GC_mark_state == MS_ROOTS_PUSHED)
            changed = GC_real_ms();
        }
        marked = GC_real_ms();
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
#endif"),
			new Edit("alloc.c",
@"#ifdef THREADS
  GC_INNER word GC_total_stacksize = 0; /* updated on every push_all_stacks */
#endif
",
@"#ifdef THREADS
  GC_INNER word GC_total_stacksize = 0; /* updated on every push_all_stacks */
#endif

/* FISHMMO EDIT: how often the thread stacks were pushed on the mark stack, */
/* and how often they had been when this thread was registered.             */
static word GC_stacks_pushed = 1;
static __thread word GC_stacks_pushed_at_registration = 0;

/* FISHMMO EDIT: steps that hold the program up for GC_SLOW_STEP_MS or      */
/* longer are written to stderr with what took the time.                    */
#ifndef GC_SLOW_STEP_MS
# define GC_SLOW_STEP_MS 10
#endif
#include <stdio.h>
#include <time.h>
static double GC_real_ms(void)
{
    struct timespec t;
    clock_gettime(CLOCK_MONOTONIC, &t);
    return (double)t.tv_sec * 1000.0 + (double)t.tv_nsec / 1000000.0;
}
"),
			new Edit("alloc.c",
@"            GC_promote_black_lists();
            (void)GC_reclaim_all((GC_stop_func)0, TRUE);
            GC_notify_full_gc();
            GC_clear_marks();
",
@"            {
              double begun = GC_real_ms(), swept;
              GC_promote_black_lists();
              (void)GC_reclaim_all((GC_stop_func)0, TRUE);
              swept = GC_real_ms();
              GC_notify_full_gc();
              GC_clear_marks();
              if (GC_real_ms() - begun >= GC_SLOW_STEP_MS)
                fprintf(stderr, ""[Collector] starting collection %lu: %.1f ms""
                        "" (sweep %.1f, clear marks %.1f)\n"",
                        (unsigned long)GC_gc_no + 1, GC_real_ms() - begun,
                        swept - begun, GC_real_ms() - swept);
            }
"),
			new Edit("alloc.c",
@"    GC_ASSERT(I_HOLD_LOCK());
#   if !defined(REDIRECT_MALLOC) && defined(USE_WINALLOC)
        GC_add_current_malloc_heap();
#   endif
",
@"    double stop_begun = GC_real_ms(), stopped, changed = 0, marked;

    GC_ASSERT(I_HOLD_LOCK());
#   if !defined(REDIRECT_MALLOC) && defined(USE_WINALLOC)
        GC_add_current_malloc_heap();
#   endif
"),
			new Edit("alloc.c",
@"    STOP_WORLD();
#   ifdef THREADS
      if (GC_on_collection_event)
        GC_on_collection_event(GC_EVENT_POST_STOP_WORLD);
#   endif
",
@"    STOP_WORLD();
    stopped = GC_real_ms();
#   ifdef THREADS
      if (GC_on_collection_event)
        GC_on_collection_event(GC_EVENT_POST_STOP_WORLD);
#   endif
"),
			new Edit("alloc.c",
@"            /* TODO: Notify GC_EVENT_MARK_ABANDON */
            return(FALSE);
          }
",
@"            if (GC_real_ms() - stop_begun >= GC_SLOW_STEP_MS)
              fprintf(stderr, ""[Collector] attempt %d at collection %lu given""
                      "" up: %.1f ms (stopping threads %.1f, %lu steps)\n"",
                      GC_n_attempts, (unsigned long)GC_gc_no + 1,
                      GC_real_ms() - stop_begun, stopped - stop_begun,
                      (unsigned long)i);
            /* FISHMMO EDIT: see GC_stop_too_soon. */
            GC_last_stop_ms = GC_real_ms();
            GC_last_stop_cost_ms = GC_last_stop_ms - stop_begun;
            /* TODO: Notify GC_EVENT_MARK_ABANDON */
            return(FALSE);
          }
"),
			new Edit("alloc.c",
@"      if (GC_on_collection_event)
        GC_on_collection_event(GC_EVENT_POST_START_WORLD);
#   endif

#   ifndef NO_CLOCK
      if (GC_PRINT_STATS_FLAG) {
        unsigned long time_diff;
",
@"      if (GC_on_collection_event)
        GC_on_collection_event(GC_EVENT_POST_START_WORLD);
#   endif
    if (GC_real_ms() - stop_begun >= GC_SLOW_STEP_MS)
      fprintf(stderr, ""[Collector] last stop of collection %lu after %d""
              "" attempts: %.1f ms (stopping threads %.1f, changed memory %.1f,""
              "" marking %.1f%s)\n"",
              (unsigned long)GC_gc_no, GC_n_attempts,
              GC_real_ms() - stop_begun, stopped - stop_begun,
              (changed == 0 ? marked : changed) - stopped,
              changed == 0 ? 0.0 : marked - changed,
              stop_func == GC_never_stop_func ? "", in parallel"" : """");
    GC_last_stop_cost_ms = GC_real_ms() - stop_begun; /* FISHMMO EDIT */

#   ifndef NO_CLOCK
      if (GC_PRINT_STATS_FLAG) {
        unsigned long time_diff;
"),
			new Edit("alloc.c",
@"      CLOCK_TYPE finalize_time = 0;
#   endif

    GC_ASSERT(I_HOLD_LOCK());
",
@"      CLOCK_TYPE finalize_time = 0;
#   endif
    double finish_begun = GC_real_ms(), finalized, swept, unmapped;
    GC_bool was_full = GC_is_full_gc;

    GC_ASSERT(I_HOLD_LOCK());
"),
			new Edit("alloc.c",
@"#   ifndef GC_NO_FINALIZATION
      GC_finalize();
#   endif
#   ifndef NO_CLOCK
      if (GC_print_stats)
        GET_TIME(finalize_time);
",
@"#   ifndef GC_NO_FINALIZATION
      GC_finalize();
#   endif
    finalized = GC_real_ms();
#   ifndef NO_CLOCK
      if (GC_print_stats)
        GET_TIME(finalize_time);
"),
			new Edit("alloc.c",
@"    GC_start_reclaim(FALSE);
    GC_DBGLOG",
@"    GC_start_reclaim(FALSE);
    swept = GC_real_ms();
    GC_DBGLOG"),
			new Edit("alloc.c",
@"    IF_USE_MUNMAP(GC_unmap_old());

",
@"    IF_USE_MUNMAP(GC_unmap_old());
    unmapped = GC_real_ms();
    if (unmapped - finish_begun >= GC_SLOW_STEP_MS)
      fprintf(stderr, ""[Collector] finishing collection %lu (%s): %.1f ms""
              "" (finalizers %.1f, sweep lists %.1f, giving memory back %.1f),""
              "" heap %lu MB\n"",
              (unsigned long)GC_gc_no, was_full ? ""full"" : ""partial"",
              unmapped - finish_begun, finalized - finish_begun,
              swept - finalized, unmapped - swept,
              (unsigned long)(GC_heapsize >> 20));
    /* FISHMMO EDIT: see GC_stop_too_soon. */
    GC_last_stop_ms = GC_real_ms();
    GC_last_stop_cost_ms += GC_last_stop_ms - finish_begun;
    GC_finish_pending = FALSE;

"),
			new Edit("alloc.c",
@"GC_INNER void GC_collect_a_little_inner(int n)
{
",
@"/* FISHMMO EDIT: the steps that stop the world to end a collection (an    */
/* attempt to finish, the last stop with the finishing work it needs at   */
/* once) are kept GC_STOP_GAP_MS apart from each other and from the last  */
/* stop, so two never land in one frame. The start of a collection is not */
/* held back: held, the heap grows instead. Marking goes on in between.   */
/* Only a long stop (GC_SLOW_STEP_MS or more, finishing work included)    */
/* is followed by a gap: a short one cannot make a long frame, and every  */
/* gap is time in which the heap grows rather than being collected. A     */
/* mark that is done inside the gap                                       */
/* waits for the first step after it (GC_finish_pending): the state is    */
/* the one the last stop always starts from, a finished incremental mark, */
/* and every other path that meets it (a full collection, a leaving       */
/* thread) treats it as no collection under way, as it would have.       */
#ifndef GC_STOP_GAP_MS
# define GC_STOP_GAP_MS 0
#endif
static double GC_last_stop_ms = 0, GC_last_stop_cost_ms = 0;
static GC_bool GC_finish_pending = FALSE;
static GC_bool GC_stop_too_soon(void)
{
    return GC_STOP_GAP_MS > 0 && GC_last_stop_cost_ms >= GC_SLOW_STEP_MS
           && GC_real_ms() - GC_last_stop_ms < GC_STOP_GAP_MS;
}

GC_INNER void GC_collect_a_little_inner(int n)
{
"),
			new Edit("alloc.c",
@"    DISABLE_CANCEL(cancel_state);
    if (GC_incremental && GC_collection_in_progress()) {
        int i;
        int max_deficit = GC_rate * n;

        for (i = GC_deficit; i < max_deficit; i++) {
            if (GC_mark_some((ptr_t)0)) {
                if (GC_dont_gc) break;
",
@"    DISABLE_CANCEL(cancel_state);
    /* FISHMMO EDIT: only a finished mark waits; see GC_stop_too_soon. */
    if (GC_collection_in_progress())
      GC_finish_pending = FALSE;
    if (GC_incremental && (GC_collection_in_progress() || GC_finish_pending)) {
        int i;
        int max_deficit = GC_rate * n;

        for (i = GC_deficit; i < max_deficit; i++) {
            if (GC_finish_pending || GC_mark_some((ptr_t)0)) {
                if (GC_dont_gc) break;
                if (GC_stop_too_soon()) {
                  GC_finish_pending = TRUE;
                  break;
                }
                GC_finish_pending = FALSE;
"),
			new Edit("pthread_stop_world.c",
@"    pthread_t self = pthread_self();
    word total_size = 0;

    if (!EXPECT(GC_thr_initialized, TRUE))
      GC_thr_init();
",
@"    pthread_t self = pthread_self();
    word total_size = 0;

    /* FISHMMO EDIT: see GC_forget_my_stack. */
    GC_stacks_pushed++;
    if (!EXPECT(GC_thr_initialized, TRUE))
      GC_thr_init();
"),
			new Edit("pthread_support.c",
@"STATIC void GC_unregister_my_thread_inner(GC_thread me)
{
",
@"/* FISHMMO EDIT: a thread that leaves used to finish the collection under   */
/* way, all of it, so that no part of its stack stays on the mark stack     */
/* after it is unmapped. Every packet the server receives attaches and      */
/* detaches a thread. The thread now takes its own stack off the mark stack */
/* instead: what only it referred to is garbage, and the stacks of the      */
/* threads that remain are pushed again before the collection ends.         */
/* We hold the GC lock, so nobody is marking.                               */
STATIC void GC_forget_my_stack(void)
{
    pthread_attr_t attr;
    void *lowest = NULL;
    size_t size = 0;
    mse *from, *to;

    GC_ASSERT(I_HOLD_LOCK());
    if (!GC_incremental || !GC_collection_in_progress()
        || GC_stacks_pushed_at_registration == GC_stacks_pushed)
      return; /* no stack was pushed while this thread was registered */
    if (pthread_getattr_np(pthread_self(), &attr) != 0) {
      GC_wait_for_gc_completion(FALSE);
      return;
    }
    if (pthread_attr_getstack(&attr, &lowest, &size) != 0)
      size = 0;
    (void)pthread_attr_destroy(&attr);
    if (size == 0) {
      GC_wait_for_gc_completion(FALSE);
      return;
    }
    for (from = to = GC_mark_stack;
         (word)from <= (word)GC_mark_stack_top; from++) {
      if ((word)(from -> mse_start) - (word)lowest >= (word)size)
        *to++ = *from;
    }
    GC_mark_stack_top = to - 1;
}

STATIC void GC_unregister_my_thread_inner(GC_thread me)
{
"),
			new Edit("pthread_support.c",
@"    /* Wait for any GC that may be marking from our stack to    */
    /* complete before we remove this thread.                   */
    GC_wait_for_gc_completion(FALSE);
",
@"    /* FISHMMO EDIT: was GC_wait_for_gc_completion(FALSE).      */
    GC_forget_my_stack();
"),
			new Edit("pthread_support.c",
@"    GC_wait_for_gc_completion(FALSE);
    GC_unregister_my_thread_inner((GC_thread)arg);
",
@"    GC_forget_my_stack(); /* FISHMMO EDIT: as above. */
    GC_unregister_my_thread_inner((GC_thread)arg);
"),
			new Edit("pthread_support.c",
@"        me = GC_register_my_thread_inner(sb, self);
        me -> flags |= DETACHED;
          /* Treat as detached",
@"        me = GC_register_my_thread_inner(sb, self);
        /* FISHMMO EDIT: see GC_forget_my_stack. */
        GC_stacks_pushed_at_registration = GC_stacks_pushed;
        me -> flags |= DETACHED;
          /* Treat as detached")
		};

		/// <summary>The changes to IL2CPP's own runtime, in <see cref="RuntimeFolder"/>.</summary>
		/// <remarks>
		/// IL2CPP puts a full barrier (a locked instruction or mfence, tens of cycles) on every read and write of a volatile field.
		/// .NET asks only for acquire and release, which an x86-64 processor gives every load and store by itself: there the
		/// compiler alone must be kept from moving them. It is paid on every lookup in a Dictionary or HashSet that was not given a
		/// comparer (the default comparer is a volatile static), so all the networking library's bookkeeping pays it. An explicit
		/// Thread.MemoryBarrier and the Interlocked calls take another path and stay full barriers.
		/// </remarks>
		public static readonly IReadOnlyList<Edit> RuntimeEdits = new[]
		{
			new Edit("il2cpp-codegen.cpp",
@"void il2cpp_codegen_memory_barrier()
{
    il2cpp::vm::Thread::FullMemoryBarrier();
}",
@"void il2cpp_codegen_memory_barrier()
{
    /* FISHMMO EDIT: volatile is acquire and release, which x86-64 gives every load and store. */
#if defined(__x86_64__)
    __asm__ __volatile__ ("""" : : : ""memory"");
#else
    il2cpp::vm::Thread::FullMemoryBarrier();
#endif
}"),
		};

		/// <summary>Where the collector's files are, under Unity's il2cpp folder.</summary>
		public const string CollectorFolder = "external/bdwgc";

		/// <summary>Where the files of <see cref="RuntimeEdits"/> are, under Unity's il2cpp folder.</summary>
		public const string RuntimeFolder = "libil2cpp/codegen";

		/// <summary><paramref name="source"/> with the edits for <paramref name="file"/>; throws when one does not match exactly once.</summary>
		public static string Apply(string file, string source) => Apply(Edits, file, source);

		/// <summary><paramref name="source"/> with those of <paramref name="edits"/> that are for <paramref name="file"/>.</summary>
		public static string Apply(IReadOnlyList<Edit> edits, string file, string source)
		{
			bool windowsLines = source.Contains("\r\n");
			foreach (Edit edit in edits)
			{
				if (edit.File != file)
				{
					continue;
				}
				string find = Lines(edit.Find, windowsLines);
				int at = source.IndexOf(find, StringComparison.Ordinal);
				if (at < 0 || source.IndexOf(find, at + 1, StringComparison.Ordinal) >= 0)
				{
					throw new InvalidOperationException($"IL2CPP's {file} is not the one ServerCollectorPatch was written for " +
						$"({(at < 0 ? "no match" : "several matches")} for \"{edit.Find.Trim().Split('\n')[0].Trim()}\"). Carry the edit over to this Unity version.");
				}
				source = source.Substring(0, at) + Lines(edit.Replace, windowsLines) + source.Substring(at + find.Length);
			}
			return source;
		}

		/// <summary>
		/// Writes the changed files under <paramref name="outputRoot"/> and returns the IL2CPP arguments that compile them in
		/// place of those in <paramref name="il2CppFolder"/> (Unity's own). The folder is named after the contents, so a changed
		/// edit is a changed argument and the build compiles the runtime again.
		/// </summary>
		public static string Prepare(string il2CppFolder, string outputRoot)
		{
			il2CppFolder = Path.GetFullPath(il2CppFolder).Replace('\\', '/');
			var changed = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal)
			{
				[CollectorFolder] = Changed(Edits, il2CppFolder + "/" + CollectorFolder),
				[RuntimeFolder] = Changed(RuntimeEdits, il2CppFolder + "/" + RuntimeFolder),
			};
			var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
			foreach (SortedDictionary<string, string> files in changed.Values)
			{
				foreach (KeyValuePair<string, string> file in files)
				{
					all.Add(file.Key, file.Value);
				}
			}

			string folder = Path.Combine(Path.GetFullPath(outputRoot), Hash(all)).Replace('\\', '/');
			Directory.CreateDirectory(folder);
			var roots = new StringBuilder();
			foreach (KeyValuePair<string, SortedDictionary<string, string>> root in changed)
			{
				var contents = new StringBuilder();
				foreach (KeyValuePair<string, string> file in root.Value)
				{
					File.WriteAllText(Path.Combine(folder, file.Key), file.Value, Latin1);
					contents.Append(contents.Length == 0 ? "" : ",\n")
						.Append($"  {{ \"name\": \"{file.Key}\", \"type\": \"file\", \"external-contents\": \"{folder}/{file.Key}\" }}");
				}
				roots.Append(roots.Length == 0 ? "" : ",\n")
					.Append("{ \"name\": \"").Append(il2CppFolder).Append('/').Append(root.Key)
					.Append("\", \"type\": \"directory\", \"contents\": [\n").Append(contents).Append("\n] }");
			}
			string overlay = folder + "/overlay.yaml";
			File.WriteAllText(overlay, "{ \"version\": 0, \"case-sensitive\": \"true\", \"roots\": [\n" + roots + "\n] }\n");
			if (overlay.IndexOf(' ') >= 0)
			{
				throw new InvalidOperationException($"The server's changed runtime cannot be built from a path with a space in it: {overlay}");
			}
			return $"--compiler-flags=\"-DPARALLEL_MARK -DMAX_PRIOR_ATTEMPTS={FinishAttempts} -DGC_SLOW_STEP_MS={SlowStepMilliseconds} -DGC_STOP_GAP_MS={StopGapMilliseconds} -ivfsoverlay{overlay}\"";
		}

		/// <summary>The files <paramref name="edits"/> change in <paramref name="folder"/>, by name, with their new contents.</summary>
		private static SortedDictionary<string, string> Changed(IReadOnlyList<Edit> edits, string folder)
		{
			var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
			foreach (Edit edit in edits)
			{
				if (!files.ContainsKey(edit.File))
				{
					files[edit.File] = Apply(edits, edit.File, File.ReadAllText(Path.Combine(folder, edit.File), Latin1));
				}
			}
			return files;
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
