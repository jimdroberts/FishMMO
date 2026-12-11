using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using FishMMO.Logging;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// A report of what the managed heap holds and what keeps it there (<see cref="HeapCensus"/>), asked for by writing
	/// <see cref="HeapReportRequest"/> into the request file. Each is compared with the one before, so one before and one after a
	/// series of fights name what is never let go.
	/// </summary>
	/// <remarks>
	/// For testing, not for a server with players: everything stands still for a full collection and while the heap is copied,
	/// a few seconds with a gigabyte in use. The reading of it runs beside the game.
	/// </remarks>
	public partial class StaffSystem
	{
		/// <summary>What the request file holds to ask for a heap report.</summary>
		public const string HeapReportRequest = "heap";

		private static HeapTotals lastHeapTotals;
		private static int heapReports;
		private static volatile bool heapReportRunning;

		/// <summary>The name of heap report <paramref name="number"/>, written beside the server's executable.</summary>
		internal static string HeapReportFileName(int number) => $"heap-report-{number}.txt";

		private static void StartHeapReport()
		{
			if (heapReportRunning)
			{
				_ = Log.Warning("StaffSystem", "A heap report is already being made.");
				return;
			}
			string folder = Path.GetDirectoryName(SimulationRequestPath());
			long started = Stopwatch.GetTimestamp();
			// Twice, with the finalizers between: what they let go is counted as gone.
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
			long inUse = GC.GetTotalMemory(false);
			// Before the snapshot, which is a second copy of the heap.
			string engine = DescribeEngineMemory();
			HeapSnapshot snapshot = HeapSnapshot.TryCapture(folder, out string problem);
			if (snapshot == null)
			{
				_ = Log.Warning("StaffSystem", $"No heap report: {problem}");
				return;
			}
			double still = Seconds(started);
			int number = ++heapReports;
			heapReportRunning = true;
			_ = Task.Run(() =>
			{
				try
				{
					using (snapshot)
					using (var census = new HeapCensus(snapshot))
					{
						string path = Path.Combine(folder, FishMMO.Server.Core.ServerInstance.FileName(HeapReportFileName(number)));
						File.WriteAllText(path, engine + census.Describe(lastHeapTotals, inUse));
						lastHeapTotals = census.Totals();
						_ = Log.Info("StaffSystem", FormattableString.Invariant(
							$"Heap report written to {FishMMO.Server.Core.ServerInstance.FileName(HeapReportFileName(number))}: {census.Objects:N0} objects, {census.Bytes / 1048576.0:0.0} MB reached of {inUse / 1048576.0:0.0} MB in use; the server stood still for {still:0.0} s, the rest took {Seconds(started) - still:0.0} s."));
					}
				}
				catch (Exception ex)
				{
					_ = Log.Error("StaffSystem", $"The heap report failed: {ex}");
				}
				finally
				{
					heapReportRunning = false;
				}
			});
		}

		/// <summary>What is loaded that is not on the managed heap: an asset a closed scene left behind shows as a count that rises.</summary>
		private static readonly Type[] countedAssets =
		{
			typeof(UnityEngine.TerrainData), typeof(UnityEngine.Mesh), typeof(UnityEngine.Texture), typeof(UnityEngine.Material),
			typeof(UnityEngine.AI.NavMeshData), typeof(UnityEngine.PhysicsMaterial), typeof(UnityEngine.AnimationClip),
			typeof(UnityEngine.ScriptableObject), typeof(UnityEngine.GameObject),
		};

		private static Dictionary<Type, int> lastAssetCounts;

		/// <summary>The process's and the engine's memory, and how many of each kind of asset are loaded. Main thread.</summary>
		private static string DescribeEngineMemory()
		{
			var text = new StringBuilder();
			text.Append(FormattableString.Invariant(
				$"Engine: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0:0.0} MB in use of {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576.0:0.0} MB reserved."));
			try
			{
				foreach (string line in File.ReadLines("/proc/self/status"))
				{
					if (line.StartsWith("VmRSS", StringComparison.Ordinal) || line.StartsWith("VmHWM", StringComparison.Ordinal) ||
						line.StartsWith("VmSwap", StringComparison.Ordinal))
					{
						text.Append(' ').Append(line.Replace("\t", " ")).Append('.');
					}
				}
			}
			catch (IOException)
			{
				// Not Linux: the engine's figures stand alone.
			}
			text.Append("\nLoaded, and change since the report before:");
			var counts = new Dictionary<Type, int>();
			foreach (Type type in countedAssets)
			{
				int count = UnityEngine.Resources.FindObjectsOfTypeAll(type).Length;
				counts[type] = count;
				text.Append(FormattableString.Invariant($" {type.Name} {count:N0}"));
				if (lastAssetCounts != null)
				{
					text.Append(FormattableString.Invariant($" ({count - lastAssetCounts[type]:+0;-0;0})"));
				}
				text.Append(';');
			}
			lastAssetCounts = counts;
			return text.Append("\n\n").ToString();
		}

		private static double Seconds(long since) => (Stopwatch.GetTimestamp() - since) / (double)Stopwatch.Frequency;
	}
}
