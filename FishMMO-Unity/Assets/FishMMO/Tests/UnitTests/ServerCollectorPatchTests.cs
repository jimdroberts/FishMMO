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
		private static string Collector => Path.Combine(EditorApplication.applicationContentsPath, "il2cpp/external/bdwgc");

		[Test]
		public void EveryEdit_LandsInTheInstalledCollector()
		{
			string output = Path.Combine(Path.GetTempPath(), "fishmmo-collector-" + Guid.NewGuid().ToString("N"));
			try
			{
				string arguments = ServerCollectorPatch.Prepare(Collector, output);
				string folder = Directory.GetDirectories(output)[0].Replace('\\', '/');

				StringAssert.Contains("-DPARALLEL_MARK ", arguments);
				StringAssert.Contains("-ivfsoverlay" + folder + "/overlay.yaml", arguments);
				string overlay = File.ReadAllText(folder + "/overlay.yaml");
				foreach (ServerCollectorPatch.Edit edit in ServerCollectorPatch.Edits)
				{
					StringAssert.Contains(edit.Replace.Replace("\r\n", "\n"), File.ReadAllText(folder + "/" + edit.File).Replace("\r\n", "\n"));
					StringAssert.Contains(folder + "/" + edit.File, overlay);
				}
				Assert.AreEqual(arguments, ServerCollectorPatch.Prepare(Collector, output), "the same source gives the same arguments, so nothing is compiled again");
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
			string left = arguments + " --compiler-flags=\"-DPARALLEL_MARK -DMAX_PRIOR_ATTEMPTS=8 -ivfsoverlay/project/overlay.yaml\"";
			Assert.AreEqual(arguments, ServerCollectorPatch.Without(left));
			Assert.AreEqual(arguments, ServerCollectorPatch.Without(arguments));
		}
	}
}
