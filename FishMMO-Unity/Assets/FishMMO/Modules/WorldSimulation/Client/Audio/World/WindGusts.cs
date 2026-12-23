using System;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The wind of this moment at a place: the weather's wind with its gusts and lulls, as eddies of every size carried
	/// past on it. What the wind's sound follows (<see cref="WindBedsPresenter"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Carried, not timed.</b> The eddies lie still in the air and the air moves (Taylor's frozen turbulence), so what
	/// a listener meets is a function of where they stand and how far the scene's wind has carried its air
	/// (<see cref="FishMMO.Shared.Weather.AirDrift.GroundCarried"/>, summed exactly from the shared clock). The same gust
	/// therefore reaches two players side by side together, one downwind a moment later, and comes quicker in a stronger
	/// wind; walking into the wind meets them sooner.
	/// </para>
	/// <para>
	/// <b>It never repeats.</b> The eddies are hashed from their place in the air, not read from a loop.
	/// </para>
	/// </remarks>
	public static class WindGusts
	{
		/// <summary>The gusts' standard deviation as a share of the wind, in the steadiest air and in the most unstable.</summary>
		public const float SteadyIntensity = 0.14f, UnstableIntensity = 0.42f;

		/// <summary>The eddies' lengths along the wind, metres: from the slow heave of a passing gust to its flutter.</summary>
		private static readonly float[] lengths = { 170f, 60f, 21f, 7f };

		/// <summary>How much each size of eddy adds: the energy falls with size as turbulence's does (length to the third).</summary>
		private static readonly float[] weights = Weights();

		private static float[] Weights()
		{
			var made = new float[lengths.Length];
			float sum = 0f;
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = Mathf.Pow(lengths[i], 1f / 3f);
				sum += made[i] * made[i];
			}
			for (int i = 0; i < made.Length; i++)
			{
				made[i] /= Mathf.Sqrt(sum);
			}
			return made;
		}

		/// <summary>The wind now at a place, in the units <paramref name="speed"/> is in: never negative.</summary>
		/// <param name="speed">The weather's wind there.</param>
		/// <param name="gustiness">0..1: the weather's gust channel.</param>
		/// <param name="at">The place, world x and z.</param>
		/// <param name="way">The way the scene's air blows, unit.</param>
		/// <param name="carried">How far that air has been carried by now, metres.</param>
		public static float Speed(float speed, float gustiness, Vector2 at, Vector2 way, double carried)
		{
			float intensity = Mathf.Lerp(SteadyIntensity, UnstableIntensity, Mathf.Clamp01(gustiness));
			return Mathf.Max(0f, speed * (1f + intensity * Eddies(at, way, carried)));
		}

		/// <summary>The eddies at a place: mean nought, standard deviation about one.</summary>
		public static float Eddies(Vector2 at, Vector2 way, double carried)
		{
			double along = (double)at.x * way.x + (double)at.y * way.y - carried;
			double across = (double)at.y * way.x - (double)at.x * way.y;
			float sum = 0f;
			for (int i = 0; i < lengths.Length; i++)
			{
				// Drawn out along the wind, twice as long as wide.
				sum += weights[i] * Noise(along / lengths[i], across * 2.0 / lengths[i], (uint)i);
			}
			return sum;
		}

		/// <summary>Smooth noise over the plane, a value hashed at each whole point: mean nought, deviation about one.</summary>
		private static float Noise(double x, double y, uint layer)
		{
			double x0 = Math.Floor(x), y0 = Math.Floor(y);
			float fx = Smooth((float)(x - x0)), fy = Smooth((float)(y - y0));
			long ix = (long)x0, iy = (long)y0;
			float low = Mathf.Lerp(Value(ix, iy, layer), Value(ix + 1, iy, layer), fx);
			float high = Mathf.Lerp(Value(ix, iy + 1, layer), Value(ix + 1, iy + 1, layer), fx);
			// A uniform -1..1 has a deviation of 0.577, and the blend across four of them 0.743 of that on average.
			return Mathf.Lerp(low, high, fy) * 2.33f;
		}

		private static float Smooth(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

		private static float Value(long x, long y, uint layer)
		{
			uint hash = SoundSynth.Hash(unchecked((uint)x), SoundSynth.Hash(unchecked((uint)y), 0x6057u + layer));
			return hash / (float)uint.MaxValue * 2f - 1f;
		}
	}
}
