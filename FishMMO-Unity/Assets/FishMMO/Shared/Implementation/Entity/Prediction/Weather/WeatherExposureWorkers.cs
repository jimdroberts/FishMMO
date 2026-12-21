using System;
using FishMMO.Core;
using FishMMO.Shared.Weather;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>How the server works out its players' weather exposure samples (<see cref="WeatherExposureWorkers.Mode"/>).</summary>
	public enum WeatherOnWorkersMode
	{
		/// <summary>Each exposure step samples the weather itself, on the main thread.</summary>
		Off = 0,
		/// <summary>
		/// The samples of the players due one are worked out on the job workers after the motors have stepped, and each step
		/// takes its own when it is still the answer.
		/// </summary>
		On = 1,
		/// <summary>
		/// As <see cref="On"/>, but every step still samples itself and answers with that: each worker sample it would have
		/// taken is compared with it (<see cref="WeatherExposureWorkers.Checked"/>, <see cref="WeatherExposureWorkers.Disagreed"/>).
		/// </summary>
		Check = 2,
	}

	/// <summary>
	/// The server's per-player weather exposure samples, worked out on the job workers. Off unless the server says otherwise.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> Every player's exposure step samples the weather where it stands about once a second, at some microseconds
	/// a sample: at two thousand players about a millisecond of every tick on the main thread, though each sample is a pure
	/// function of the scene, the place and the tick.
	/// </para>
	/// <para>
	/// <b>How.</b> After the players' motors have stepped (<see cref="AfterMotors"/>), the exposure controllers the wake
	/// schedule wakes on this tick are asked where their step will sample (<see cref="WeatherExposureController.TryPrefetchKey"/>);
	/// the scenes are made ready on the main thread (<see cref="IWeatherWorkerSampler.PrepareScene"/>) and the samples worked
	/// out on the workers, each into its own row. Each controller holds its sample; its step, in the same place and order as
	/// before, takes it only when it was taken for the very tick, scene and position (to the bit) the step would sample, and
	/// nothing the weather read has moved since (<see cref="IWeatherWorkerSampler.Unchanged"/>). Otherwise the step samples
	/// on the main thread as it always did. Either way the step gets the same reading, bit for bit, so the buffs, levels and
	/// everything after are what they were.
	/// </para>
	/// <para>
	/// <b>The client never uses it.</b> Only the server's tick schedule calls <see cref="AfterMotors"/>, and only a controller
	/// on the server answers its key; the owner's prediction samples as before.
	/// </para>
	/// </remarks>
	public static class WeatherExposureWorkers
	{
		/// <summary>Whether the samples are worked out on the workers (<see cref="WeatherOnWorkersMode"/>). Read once a tick.</summary>
		public static WeatherOnWorkersMode Mode = WeatherOnWorkersMode.Off;

		/// <summary>Rows per range handed to a worker.</summary>
		public static int BatchSize = 16;

		/// <summary>Passes run (ticks with a sample due and the weather able to answer off the main thread).</summary>
		public static long Passes;
		/// <summary>Samples worked out on the workers and held by their controllers.</summary>
		public static long Prefetched;
		/// <summary>Held samples a step answered with (<see cref="WeatherOnWorkersMode.On"/>).</summary>
		public static long Taken;
		/// <summary>Held samples a step could not take (another tick, scene or position, or the weather moved); it sampled itself.</summary>
		public static long Missed;
		/// <summary>Samples left to the main thread because their scene cannot be sampled off it.</summary>
		public static long Declined;
		/// <summary>Samples a worker gave up on (something not made ready); left to the main thread.</summary>
		public static long Failed;
		/// <summary>Passes that threw on the main thread while being made ready; their samples were left to the steps.</summary>
		public static long Faults;
		/// <summary><see cref="WeatherOnWorkersMode.Check"/>: held samples compared with the step's own, and those that differed.</summary>
		public static long Checked, Disagreed;

		/// <summary>The runner for the samples; null runs them on the engine's job workers. For tests.</summary>
		internal static IJobRunner Runner;

		private static WeatherExposureController[] due = new WeatherExposureController[64];
		private static WeatherExposureController[] rows = new WeatherExposureController[64];
		private static Scene[] scenes = new Scene[64];
		private static Vector3[] positions = new Vector3[64];
		private static int[] slots = new int[64];
		private static WeatherReading[] readings = new WeatherReading[64];
		private static bool[] answered = new bool[64];

		/// <summary>The sampler of the pass under way, while its prepared scenes are held.</summary>
		private static IWeatherWorkerSampler sampler;
		private static bool holding;
		/// <summary>Counts the passes, so a sample held from an older one is never taken.</summary>
		private static int pass;

		private static readonly RangeJob sampleJob = SampleRange;

		/// <summary>
		/// Main thread, in the server's player tick right after the motors have stepped: works out the samples of the
		/// exposure steps due this tick on the workers (see the class remarks). Nothing while <see cref="Mode"/> is off.
		/// </summary>
		internal static void AfterMotors(NetworkLoopManager networkLoopManager)
		{
			if (Mode == WeatherOnWorkersMode.Off || networkLoopManager is null)
			{
				Release();
				return;
			}
			WeatherExposureWakeSchedule schedule = WeatherExposureWakeSchedule.Existing(networkLoopManager);
			if (schedule is null)
			{
				Release();
				return;
			}
			Prefetch(schedule, networkLoopManager.Tick, Runner);
		}

		/// <summary>
		/// The pass for <paramref name="serverTick"/>: the due controllers' keys gathered, their scenes made ready, the samples
		/// worked out (on <paramref name="runner"/>, or the engine's workers when null) and handed to the controllers.
		/// </summary>
		internal static void Prefetch(WeatherExposureWakeSchedule schedule, uint serverTick, IJobRunner runner)
		{
			IWeatherWorkerSampler worker = WeatherQuery.WorkerSampler;
			if (worker is null || !worker.Answers(WeatherQuery.Sampler))
			{
				Release();
				return;
			}
			int dueCount = schedule.CollectDue(serverTick, ref due);
			if (dueCount == 0)
			{
				Release();
				return;
			}
			uint weatherTick = WeatherExposureRules.ServerWeatherTick(serverTick);
			int count = 0;
			try
			{
				pass++;
				Passes++;
				sampler = worker;
				holding = true;
				bool onWorkers = worker.BeginPass();
				Grow(dueCount);
				for (int i = 0; i < dueCount; i++)
				{
					WeatherExposureController controller = due[i];
					due[i] = null;
					if (controller is null || !controller.TryPrefetchKey(weatherTick, out Scene scene, out Vector3 position))
					{
						continue;
					}
					int slot = worker.PrepareScene(scene, weatherTick);
					if (slot < 0)
					{
						Declined++;
						continue;
					}
					rows[count] = controller;
					scenes[count] = scene;
					positions[count] = position;
					slots[count] = slot;
					count++;
				}
				if (count > 0)
				{
					IJobRunner jobs = !onWorkers ? InlineJobRunner.Instance : runner ?? UnityJobRunner.Instance;
					jobs.For(count, Math.Max(1, BatchSize), sampleJob);
				}
				worker.EndSampling();
				for (int i = 0; i < count; i++)
				{
					if (answered[i])
					{
						rows[i].HoldPrefetch(pass, slots[i], weatherTick, scenes[i], positions[i], readings[i]);
						Prefetched++;
					}
					else
					{
						Failed++;
					}
				}
			}
			catch (Exception)
			{
				// Made ready by the very lookups the steps make; what threw here throws there too, where it always did.
				Faults++;
				Release();
			}
			finally
			{
				Array.Clear(due, 0, dueCount);
				Array.Clear(rows, 0, count);
			}
		}

		/// <summary>Works out the samples of rows <paramref name="start"/> to <paramref name="end"/>: any thread, each row its own.</summary>
		private static void SampleRange(int start, int end)
		{
			IWeatherWorkerSampler worker = sampler;
			for (int i = start; i < end; i++)
			{
				answered[i] = worker.TrySample(slots[i], positions[i], out readings[i]);
			}
		}

		/// <summary>
		/// True while a sample held from <paramref name="fromPass"/> for prepared scene <paramref name="slot"/> is still the
		/// answer: it is the latest pass, the installed weather is still the one that worked it out, and nothing it read has moved.
		/// </summary>
		internal static bool Stands(int fromPass, int slot)
		{
			IWeatherWorkerSampler worker = sampler;
			return holding
				&& fromPass == pass
				&& worker is not null
				&& ReferenceEquals(worker, WeatherQuery.WorkerSampler)
				&& worker.Answers(WeatherQuery.Sampler)
				&& worker.Unchanged(slot);
		}

		/// <summary>Lets go of the last pass's scenes; a sample still held from it is not taken.</summary>
		internal static void Release()
		{
			if (!holding)
			{
				return;
			}
			holding = false;
			IWeatherWorkerSampler worker = sampler;
			sampler = null;
			worker?.Forget();
		}

		/// <summary>True when the two positions are the same to the bit.</summary>
		internal static bool SameBits(Vector3 a, Vector3 b)
		{
			return BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x)
				&& BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y)
				&& BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);
		}

		/// <summary>True when the two readings are the same to the bit (every field is a float, so the bytes are the reading).</summary>
		internal static unsafe bool SameBits(in WeatherReading a, in WeatherReading b)
		{
			WeatherReading x = a;
			WeatherReading y = b;
			int* px = (int*)&x;
			int* py = (int*)&y;
			int words = sizeof(WeatherReading) / sizeof(int);
			for (int i = 0; i < words; i++)
			{
				if (px[i] != py[i])
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Zeroes every counter.</summary>
		public static void ResetCounters()
		{
			Passes = Prefetched = Taken = Missed = Declined = Failed = Faults = Checked = Disagreed = 0;
		}

		private static void Grow(int count)
		{
			if (rows.Length >= count)
			{
				return;
			}
			int size = Math.Max(rows.Length * 2, count);
			Array.Resize(ref rows, size);
			Array.Resize(ref scenes, size);
			Array.Resize(ref positions, size);
			Array.Resize(ref slots, size);
			Array.Resize(ref readings, size);
			Array.Resize(ref answered, size);
		}
	}
}
