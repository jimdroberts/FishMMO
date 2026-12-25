using System;
using System.IO;
using NUnit.Framework;
using FishMMO.Shared;
using UnityEditor;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server's changed garbage collector. Half of these edits would be worse than none: marking in parallel without the
	/// weak-table hook frees objects in use, so every edit must land in the installed Unity's source or the build must stop.
	/// </summary>
	public class ServerCollectorPatchTests
	{
		private static string Il2Cpp => Path.Combine(EditorApplication.applicationContentsPath, "il2cpp");

		private static string Collector => Path.Combine(Il2Cpp, ServerCollectorPatch.CollectorFolder);

		[Test]
		public void EveryEdit_LandsInTheInstalledCollector()
		{
			string output = Path.Combine(Path.GetTempPath(), "fishmmo-collector-" + Guid.NewGuid().ToString("N"));
			try
			{
				string arguments = ServerCollectorPatch.Prepare(Il2Cpp, output);
				string folder = Directory.GetDirectories(output)[0].Replace('\\', '/');

				StringAssert.Contains("-DPARALLEL_MARK ", arguments);
				StringAssert.Contains($"-DGC_STOP_GAP_MS={ServerCollectorPatch.StopGapMilliseconds} ", arguments);
				StringAssert.Contains("-ivfsoverlay" + folder + "/overlay.yaml", arguments);
				string overlay = File.ReadAllText(folder + "/overlay.yaml");
				foreach (ServerCollectorPatch.Edit edit in ServerCollectorPatch.Edits)
				{
					StringAssert.Contains(edit.Replace.Replace("\r\n", "\n"), File.ReadAllText(folder + "/" + edit.File).Replace("\r\n", "\n"));
					StringAssert.Contains(folder + "/" + edit.File, overlay);
				}
				StringAssert.Contains("\"name\": \"" + Collector.Replace('\\', '/') + "\"", overlay);
				StringAssert.Contains("\"name\": \"" + Il2Cpp.Replace('\\', '/') + "/" + ServerCollectorPatch.RuntimeFolder + "\"", overlay);
				foreach (ServerCollectorPatch.Edit edit in ServerCollectorPatch.RuntimeEdits)
				{
					StringAssert.Contains(edit.Replace.Replace("\r\n", "\n"), File.ReadAllText(folder + "/" + edit.File).Replace("\r\n", "\n"));
					StringAssert.Contains(folder + "/" + edit.File, overlay);
				}
				Assert.AreEqual(arguments, ServerCollectorPatch.Prepare(Il2Cpp, output), "the same source gives the same arguments, so nothing is compiled again");
			}
			finally
			{
				if (Directory.Exists(output))
				{
					Directory.Delete(output, true);
				}
			}
		}

		[Test]
		public void TheParallelMark_AsksForTheWeakTablesBeforeItEnds()
		{
			string source = ServerCollectorPatch.Apply("mark.c", File.ReadAllText(Path.Combine(Collector, "mark.c")));
			int parallel = source.IndexOf("if (GC_parallel && GC_mark_to_completion)", StringComparison.Ordinal);
			int hook = source.IndexOf("empty_proc(GC_mark_stack_top", parallel, StringComparison.Ordinal);
			int done = source.IndexOf("return(TRUE)", parallel, StringComparison.Ordinal);
			Assert.Greater(parallel, 0);
			Assert.Greater(hook, parallel);
			Assert.Greater(done, hook);
		}

		/// <summary>
		/// A thread that leaves takes its own stack off the collector's list instead of finishing the collection under way. Both ways
		/// out must do it before the thread is forgotten: a piece left on the list is read after the stack is gone, which crashes.
		/// </summary>
		[TestCase("GC_API int GC_CALL GC_unregister_my_thread(void)")]
		[TestCase("GC_INNER_PTHRSTART void GC_thread_exit_proc(void *arg)")]
		public void ALeavingThread_TakesItsStackOffTheListAndDoesNotWait(string way)
		{
			string source = ServerCollectorPatch.Apply("pthread_support.c", File.ReadAllText(Path.Combine(Collector, "pthread_support.c"))).Replace("\r\n", "\n");
			int start = source.IndexOf(way, StringComparison.Ordinal);
			Assert.Greater(start, 0);
			string body = source.Substring(start, source.IndexOf("\n}", start, StringComparison.Ordinal) - start);
			int forget = body.IndexOf("GC_forget_my_stack();", StringComparison.Ordinal);
			Assert.Greater(forget, 0);
			Assert.Greater(body.IndexOf("GC_unregister_my_thread_inner(", StringComparison.Ordinal), forget);
			StringAssert.DoesNotContain("    GC_wait_for_gc_completion(", body);
		}

		/// <summary>The collector's alloc.c with every edit, line ends as LF.</summary>
		private static string PatchedAlloc() =>
			ServerCollectorPatch.Apply("alloc.c", File.ReadAllText(Path.Combine(Collector, "alloc.c"))).Replace("\r\n", "\n");

		/// <summary>The body of the C function that starts with <paramref name="signature"/>.</summary>
		private static string Body(string source, string signature)
		{
			int start = source.IndexOf(signature + "\n{", StringComparison.Ordinal);
			Assert.Greater(start, 0, signature);
			return source.Substring(start, source.IndexOf("\n}", start, StringComparison.Ordinal) - start);
		}

		/// <summary>
		/// An attempt to finish and the last stop wait for the gap after a long stop; a mark done inside it is held as pending, and
		/// both kinds of stop are put off by the same test, ahead of either. A collection under way is never pending, or the stop
		/// after it would start marking from the wrong state.
		/// </summary>
		[Test]
		public void TheStopsThatEndACollection_WaitForTheGap()
		{
			string body = Body(PatchedAlloc(), "GC_INNER void GC_collect_a_little_inner(int n)");
			int clear = body.IndexOf("if (GC_collection_in_progress())\n      GC_finish_pending = FALSE;", StringComparison.Ordinal);
			int gate = body.IndexOf("if (GC_stop_too_soon()) {\n                  GC_finish_pending = TRUE;\n                  break;", StringComparison.Ordinal);
			int attempt = body.IndexOf("GC_stopped_mark(GC_timeout_stop_func)", StringComparison.Ordinal);
			int last = body.IndexOf("GC_stopped_mark(GC_never_stop_func)", StringComparison.Ordinal);
			Assert.Greater(clear, 0);
			Assert.Greater(gate, clear);
			Assert.Greater(attempt, gate);
			Assert.Greater(last, gate);
			StringAssert.Contains("if (GC_finish_pending || GC_mark_some((ptr_t)0)) {", body);
		}

		/// <summary>Held back, the start of a collection lets the heap grow instead: only the end is paced.</summary>
		[Test]
		public void TheStartOfACollection_IsNotHeldBack()
		{
			string body = Body(PatchedAlloc(), "GC_INNER void GC_collect_a_little_inner(int n)");
			StringAssert.Contains("} else if (!GC_dont_gc) {\n        GC_maybe_gc();", body);
		}

		/// <summary>
		/// Every stop that can end a collection is timed for the gap: an attempt given up, and the last stop with its finishing
		/// work, which also ends any wait. Only a long one starts a gap.
		/// </summary>
		[Test]
		public void EveryStopThatEndsACollection_StartsTheGapWhenLong()
		{
			string source = PatchedAlloc();
			string mark = Body(source, "STATIC GC_bool GC_stopped_mark(GC_stop_func stop_func)");
			int givenUp = mark.IndexOf("given\"\n                      \" up", StringComparison.Ordinal);
			Assert.Greater(givenUp, 0);
			Assert.Greater(mark.IndexOf("GC_last_stop_cost_ms = GC_last_stop_ms - stop_begun;", givenUp, StringComparison.Ordinal), givenUp);
			StringAssert.Contains("GC_last_stop_cost_ms = GC_real_ms() - stop_begun;", mark);

			string finish = Body(source, "STATIC void GC_finish_collection(void)");
			StringAssert.Contains("GC_last_stop_cost_ms += GC_last_stop_ms - finish_begun;", finish);
			StringAssert.Contains("GC_finish_pending = FALSE;", finish);

			string tooSoon = Body(source, "static GC_bool GC_stop_too_soon(void)");
			StringAssert.Contains("GC_last_stop_cost_ms >= GC_SLOW_STEP_MS", tooSoon);
			StringAssert.Contains("GC_real_ms() - GC_last_stop_ms < GC_STOP_GAP_MS", tooSoon);
		}

		/// <summary>
		/// Only what a volatile field costs is changed, and only where the processor orders loads and stores by itself; the full
		/// barrier behind Thread.MemoryBarrier and Interlocked is another function and stays as Unity wrote it.
		/// </summary>
		[Test]
		public void OnlyTheVolatileBarrier_IsWeakened()
		{
			string file = Path.Combine(Il2Cpp, ServerCollectorPatch.RuntimeFolder, "il2cpp-codegen.cpp");
			string source = File.ReadAllText(file).Replace("\r\n", "\n");
			string patched = ServerCollectorPatch.Apply(ServerCollectorPatch.RuntimeEdits, "il2cpp-codegen.cpp", source);
			string body = Body(patched, "void il2cpp_codegen_memory_barrier()");
			StringAssert.Contains("#if defined(__x86_64__)\n    __asm__ __volatile__ (\"\" : : : \"memory\");\n#else\n    il2cpp::vm::Thread::FullMemoryBarrier();\n#endif", body);
			Assert.AreEqual(Body(source, "void il2cpp_codegen_read_memory_barrier()"), Body(patched, "void il2cpp_codegen_read_memory_barrier()"));
			Assert.AreEqual(1, ServerCollectorPatch.RuntimeEdits.Count);
		}

		[Test]
		public void AnotherSource_StopsTheBuild()
		{
			Assert.Throws<InvalidOperationException>(() => ServerCollectorPatch.Apply("mark.c", "int changed;"));
			string twice = File.ReadAllText(Path.Combine(Collector, "mark.c"));
			Assert.Throws<InvalidOperationException>(() => ServerCollectorPatch.Apply("mark.c", twice + twice));
		}

		[TestCase(" --jobs=2 --bee-jobs=2")]
		[TestCase("")]
		public void WhatAKilledBuildLeft_IsTakenOutOfTheArguments(string arguments)
		{
			string left = arguments + " --compiler-flags=\"-DPARALLEL_MARK -DMAX_PRIOR_ATTEMPTS=8 -DGC_STOP_GAP_MS=34 -ivfsoverlay/project/overlay.yaml\"";
			Assert.AreEqual(arguments, ServerCollectorPatch.Without(left));
			Assert.AreEqual(arguments, ServerCollectorPatch.Without(arguments));
		}
	}
}
