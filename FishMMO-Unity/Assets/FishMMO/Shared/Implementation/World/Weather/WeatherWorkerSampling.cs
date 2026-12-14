using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// The installed weather's way of working samples out on the job workers: the same answer
	/// <see cref="WeatherQuery.Sampler"/> gives, for a scene made ready on the main thread first. What the server's
	/// per-player exposure sampling uses when it runs off the main thread (<see cref="WeatherExposureWorkers"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// A pass is <see cref="BeginPass"/>, then <see cref="PrepareScene"/> for each scene sampled, all on the main thread; then
	/// <see cref="TrySample"/> on any thread, many at once, with the main thread waiting on (and helping with) them; then
	/// <see cref="EndSampling"/> on the main thread. Nothing the weather reads may change while the samples run. A sample is
	/// taken later on the main thread only while <see cref="Unchanged"/> says what it read still stands.
	/// </para>
	/// <para>
	/// A scene the sampler cannot answer for off the main thread is refused (-1) and its samples stay where they were; a sample
	/// that meets anything not made ready answers false and is taken on the main thread instead. Neither changes an answer.
	/// </para>
	/// </remarks>
	public interface IWeatherWorkerSampler
	{
		/// <summary>True when this is the worker side of <paramref name="sampler"/>: only then are its answers that sampler's.</summary>
		bool Answers(Func<Scene, Vector3, uint, WeatherReading> sampler);

		/// <summary>Main thread: starts a pass, letting go of the last. True when its samples may run on other threads (false: on this one only).</summary>
		bool BeginPass();

		/// <summary>
		/// Main thread: resolves <paramref name="scene"/>'s weather at <paramref name="tick"/> and settles everything a sample of
		/// it would otherwise work out lazily; its index for <see cref="TrySample"/> and <see cref="Unchanged"/>, or -1 when its
		/// samples must stay on the main thread.
		/// </summary>
		int PrepareScene(Scene scene, uint tick);

		/// <summary>
		/// Any thread, between <see cref="PrepareScene"/> and <see cref="EndSampling"/>: the weather at <paramref name="position"/>
		/// of a prepared scene at the tick it was prepared for, exactly <see cref="WeatherQuery.Sample(Scene, Vector3, uint)"/>'s
		/// answer; false when it must be asked on the main thread instead.
		/// </summary>
		bool TrySample(int scene, Vector3 position, out WeatherReading reading);

		/// <summary>Main thread, once the samples are done: lets go of what only they needed.</summary>
		void EndSampling();

		/// <summary>
		/// Main thread, until the next pass: true while nothing a sample of the prepared scene read has moved since it was
		/// prepared (the weather's registries, the scene's timeline, the world clock), so a sample taken then is still the answer.
		/// </summary>
		bool Unchanged(int scene);

		/// <summary>Main thread: lets go of everything the last pass held.</summary>
		void Forget();
	}

	/// <summary>
	/// Marks the thread working out a weather sample for a worker pass (<see cref="IWeatherWorkerSampler"/>), so what the
	/// weather reads lazily or from the engine is answered from what the main thread made ready instead.
	/// </summary>
	/// <remarks>
	/// Set only around one sample of a pass, on whichever thread runs it (the main thread too, when it helps). Everywhere else
	/// <see cref="Active"/> is false and every reader behaves exactly as it did, which is all the client ever sees.
	/// </remarks>
	public static class WeatherWorkerThread
	{
		[ThreadStatic] private static bool active;

		/// <summary><see cref="Application.isPlaying"/> as the main thread read it when the pass began.</summary>
		private static bool playing;

		/// <summary>True on the thread while it works out a sample of a worker pass.</summary>
		public static bool Active => active;

		/// <summary>
		/// <see cref="Application.isPlaying"/>, which only the main thread may ask: during a sample of a worker pass, the
		/// answer the main thread read when the pass began.
		/// </summary>
		public static bool IsPlaying => active ? playing : Application.isPlaying;

		/// <summary>Main thread, before a pass: reads what the samples will be told.</summary>
		public static void Snapshot()
		{
			playing = Application.isPlaying;
		}

		/// <summary>Marks this thread as working out a pass's sample.</summary>
		public static void Enter()
		{
			active = true;
		}

		/// <summary>Clears the mark.</summary>
		public static void Exit()
		{
			active = false;
		}

		/// <summary>
		/// Thrown by a lazy reader that finds, during a pass's sample, something the main thread did not make ready: the sample
		/// is then taken on the main thread instead.
		/// </summary>
		public static Exception NotPrepared(string what)
		{
			return new InvalidOperationException("A weather worker sample needs '" + what + "', which the main thread did not make ready.");
		}
	}
}
