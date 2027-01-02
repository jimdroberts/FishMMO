using System;
using static FishMMO.Client.SoundSynth;

namespace FishMMO.Client
{
	/// <summary>The wind's beds: the open air's own, and the wind heard through what grows round the listener.</summary>
	public enum AmbientBed
	{
		/// <summary>Wind through standing grass: waves of hiss rolling across a field.</summary>
		GrassWind = 0,
		/// <summary>Wind through broadleaved crowns: the rustle of leaves knocking together.</summary>
		LeafWind = 1,
		/// <summary>Wind through conifers: the soughing of needles, lower and smoother than leaves.</summary>
		NeedleWind = 2,
		/// <summary>The open air: the low, broad body of the wind.</summary>
		OpenLow = 3,
		/// <summary>The open air's rush, higher up: what a stronger wind and the front of a gust add.</summary>
		OpenRush = 4,
		/// <summary>A gale's howl past edges.</summary>
		Howl = 5,
	}

	/// <summary>
	/// The looping beds that are synthesised: hail, snow, sand and ash (<see cref="WeatherAudioCue"/>), and the wind in the
	/// open, the grass and the trees (<see cref="AmbientBed"/>). Each is a seamless loop from a fixed seed, played at the
	/// place in it the shared clock says, so it is the same moment of sound for every player in the same weather.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Fitted to recordings.</b> Each bed is a <see cref="Bed"/> measured from field recordings (Wikimedia
	/// Commons): its octave spectrum; how much it swells with the gusts and how fast; how much it flutters within them;
	/// and its events — the hailstones, the leaves breaking — with a spread of loudness that gives the recording's
	/// peakiness.
	/// </para>
	/// <para>
	/// <b>Not the rain, nor the falls.</b> Noise shaped to their spectrum still sounded like noise; they are recordings
	/// (<see cref="RecordedSounds"/>).
	/// </para>
	/// <para>
	/// <b>The wind's beds are steady.</b> No gust is made into them: a six-second loop with a swell in it is heard as
	/// that swell coming round again. Their gusts are played live (<see cref="WindBedsPresenter"/>).
	/// </para>
	/// <para>
	/// <b>No measured reference</b> for wind in grass, blowing sand, falling ash or falling snow: those four are made the
	/// same way from their nearest measured kin, and are the least certain.
	/// </para>
	/// </remarks>
	public static class AmbientSounds
	{
		/// <summary>
		/// Every loop's length in samples: a power of two, as the frequency-domain synthesis needs (<see
		/// cref="SoundSynth.SpectralNoise"/>), so each loop is periodic and has no seam at all.
		/// </summary>
		public const int LoopSamples = 1 << 18;

		/// <summary>A loop's length at the full rate, seconds (about six; a bed at a lower <see cref="Bed.Rate"/> is longer).</summary>
		public const float LoopSeconds = (float)LoopSamples / Rate;

		/// <summary>The key a weather loop is kept under (<see cref="SoundLibrary"/>): bump the version when a recipe changes.</summary>
		public static string Key(WeatherAudioCue cue) => "Weather.v5." + cue;

		public static string Key(AmbientBed bed) => "Ambient.v6." + bed;

		/// <summary>
		/// Whether a weather cue has a synthesised loop: all that loop but the rain, which is recorded
		/// (<see cref="WeatherAudioPresenter.Recording"/>), and the wind, which has its own beds (<see cref="AmbientBed"/>).
		/// </summary>
		public static bool Synthesised(WeatherAudioCue cue) =>
			WeatherAudioProfile.IsLoop(cue) && WeatherAudioPresenter.Recording(cue) == null && cue != WeatherAudioCue.Wind && cue != WeatherAudioCue.WindStrong;

		/// <summary>What an event in a bed is.</summary>
		public enum Event
		{
			None,
			/// <summary>A hailstone: a hard click, a thud where it lands, and a lighter bounce after.</summary>
			Stone,
			/// <summary>Leaves or grains touching: a very short faint tick, thousands a second.</summary>
			Tick,
		}

		/// <summary>One bed, as measured.</summary>
		public sealed class Bed
		{
			/// <summary>The energy in each octave (<see cref="SoundSynth.Octaves"/>), dB against the whole.</summary>
			public float[] Spectrum;
			/// <summary>The loop's RMS level: how loud it is against the other beds at full volume.</summary>
			public float Rms = 0.15f;
			/// <summary>The slow swell of the gusts: the standard deviation of the log level, and its pace (Hz).</summary>
			public float Swell, SwellHz = 0.15f;
			/// <summary>The quicker flutter within the gusts: the standard deviation of the log level, and its pace (Hz).</summary>
			public float Flutter, FlutterHz = 3f;
			public Event Events;
			/// <summary>Events a second, on average.</summary>
			public float EventRate;
			/// <summary>The events' pitch range, Hz.</summary>
			public float EventLow, EventHigh;
			/// <summary>The loudest event against the bed's RMS.</summary>
			public float EventLevel;
			/// <summary>How the events' loudness is spread: u^spread, so a high spread is a few loud among many faint.</summary>
			public float EventSpread = 2f;
			/// <summary>Whether the events thicken and loudens with the gusts (leaves, sand), or fall regardless (hail).</summary>
			public bool EventsFollowSwell;
			/// <summary>Two narrow resonances (air past edges) in place of the spectrum.</summary>
			public bool Howl;
			/// <summary>Samples a second: a bed with nothing high in it is made at a lower rate, which makes its loop longer.</summary>
			public int Rate = SoundSynth.Rate;
			/// <summary>Band limits on the whole loop, Hz (0 for none).</summary>
			public float HighPass, LowPass;
		}

		public static Bed Of(WeatherAudioCue cue)
		{
			switch (cue)
			{
				case WeatherAudioCue.Hail:
					// Hail in Melbourne: stones thudding the ground (125–250 Hz) and ticking bright (8 kHz), coming in waves.
					return new Bed { Spectrum = new[] { -50.2f, -7.5f, -5.7f, -11.1f, -15.5f, -11.0f, -11.3f, -4.2f, -36.1f }, Rms = 0.17f,
						Swell = 0.6f, SwellHz = 0.08f, Flutter = 0.15f, Events = Event.Stone, EventRate = 60f, EventLow = 1400f, EventHigh = 7000f,
						EventLevel = 5f, EventSpread = 1.5f };
				case WeatherAudioCue.Snow:
					// No recording of snow falling, which is all but silent: a faint hush with the air's slow movement.
					return new Bed { Spectrum = new[] { -40f, -32f, -24f, -14f, -8f, -7f, -10f, -18f, -32f }, Rms = 0.04f,
						Swell = 0.25f, SwellHz = 0.1f, Flutter = 0.08f };
				case WeatherAudioCue.Sand:
					// No recording of blowing sand: the strong wind with grains hissing on everything, thickest in the gusts.
					return new Bed { Spectrum = new[] { -10f, -9f, -10f, -11f, -13f, -11f, -9f, -12f, -22f }, Rms = 0.16f,
						Swell = 0.4f, SwellHz = 0.15f, Flutter = 0.3f, Events = Event.Tick, EventRate = 2500f, EventLow = 2400f, EventHigh = 7800f,
						EventLevel = 1.2f, EventSpread = 1.5f, EventsFollowSwell = true };
				case WeatherAudioCue.Ash:
					// No recording of falling ash: the light wind, muffled, with the odd soft tick.
					return new Bed { Spectrum = new[] { -12f, -10f, -8f, -9f, -12f, -17f, -26f, -34f, -40f }, Rms = 0.06f,
						Swell = 0.3f, SwellHz = 0.1f, Flutter = 0.15f, Events = Event.Tick, EventRate = 30f, EventLow = 1500f, EventHigh = 4300f,
						EventLevel = 2f, EventSpread = 2f };
				default:
					return null;
			}
		}

		public static Bed Of(AmbientBed bed)
		{
			switch (bed)
			{
				case AmbientBed.GrassWind:
					// No recording of wind in grass: a softer kin of the leaves' — the hiss without the crackle, in waves.
					return new Bed { Spectrum = new[] { -45f, -36f, -24f, -15f, -10f, -8f, -7f, -9f, -21f }, Rms = 0.12f,
						Flutter = 0.06f, FlutterHz = 1.5f };
				case AmbientBed.LeafWind:
					// Bourne woods, windy: the crowns' rustle peaks at 4–8 kHz, with the leaves' knocking in it.
					return new Bed { Spectrum = new[] { -79.1f, -49.8f, -25.8f, -13.2f, -6.8f, -13.7f, -4.8f, -4.5f, -28.9f }, Rms = 0.12f,
						Flutter = 0.1f, FlutterHz = 2f, Events = Event.Tick, EventRate = 1500f, EventLow = 2000f,
						EventHigh = 9000f, EventLevel = 10f, EventSpread = 2f, EventsFollowSwell = true };
				case AmbientBed.NeedleWind:
					// A Swedish pine forest at 25 m/s: a smooth roar centred near 1.6 kHz.
					return new Bed { Spectrum = new[] { -37.3f, -24.5f, -10.4f, -7.4f, -4.2f, -5.1f, -11.3f, -16.2f, -30.0f }, Rms = 0.12f,
						Flutter = 0.03f, FlutterHz = 2f };
				case AmbientBed.OpenLow:
					// Recordings of wind in the open, their lower half: centred at 150–400 Hz.
					return new Bed { Spectrum = new[] { -10f, -6f, -3.5f, -6.5f, -12f, -18f, -30f, -36f, -42f }, Rms = 0.08f, Rate = 11025 };
				case AmbientBed.OpenRush:
					// Their upper half: broad, falling away above 2 kHz.
					return new Bed { Spectrum = new[] { -40f, -28f, -14f, -6f, -5f, -8f, -15f, -22f, -30f }, Rms = 0.06f, Rate = 22050 };
				case AmbientBed.Howl:
					return new Bed { Howl = true, Swell = 0.28f, SwellHz = 0.18f, Rms = 0.028f, Rate = 11025 };
				default:
					return null;
			}
		}

		public static float[] Make(WeatherAudioCue cue)
		{
			Bed bed = Of(cue);
			return bed != null ? Make(bed, Hash(0x3EA7u, (uint)cue)) : null;
		}

		public static float[] Make(AmbientBed which)
		{
			Bed bed = Of(which);
			return bed != null ? Make(bed, Hash(0xBEDu, (uint)which)) : null;
		}

		/// <summary>
		/// A loop of a bed, <see cref="LoopSamples"/> long at its <see cref="Bed.Rate"/> and periodic: the texture made in the
		/// frequency domain to the measured spectrum exactly (a filter bank's overlapping skirts rippled between its centres),
		/// its swell and flutter as periodic slow noise, and the events wrapped round the end.
		/// </summary>
		public static float[] Make(Bed bed, uint seed)
		{
			var noise = new Noise(seed);
			int n = LoopSamples;
			float[] spectrum = bed.Spectrum;
			float[] raw = bed.Howl
				? SpectralNoise(n, bed.Rate, hz => Peak(hz, 287f, 4.4f) + 0.43f * Peak(hz, 517f, 5.8f), ref noise)
				: SpectralNoise(n, bed.Rate, hz => OctaveAmplitude(hz, SoundSynth.Octaves, spectrum), ref noise);

			// The swell and the flutter: smooth random log-levels (log-normal, as gusts are), mean one in energy.
			float[] swell = bed.Swell > 0f ? Slow(n, bed.Rate, bed.SwellHz, ref noise) : null;
			float[] flutter = bed.Flutter > 0f ? Slow(n, bed.Rate, bed.FlutterHz, ref noise) : null;
			float norm = MathF.Sqrt(MathF.Exp(-(bed.Swell * bed.Swell + bed.Flutter * bed.Flutter)));
			var level = new float[n];
			for (int i = 0; i < n; i++)
			{
				float log = (swell != null ? bed.Swell * swell[i] : 0f) + (flutter != null ? bed.Flutter * flutter[i] : 0f);
				level[i] = MathF.Exp(log) * norm;
				raw[i] *= level[i];
			}

			if (bed.Events != Event.None && bed.EventRate > 0f)
			{
				Events(raw, bed, level, ref noise);
			}
			Band(raw, bed.HighPass, bed.LowPass, bed.Rate);
			Level(raw, bed.Rms);
			return raw;
		}

		/// <summary>
		/// Periodic slow noise of unit variance whose changes come at about <paramref name="hz"/>: a second-order low-pass
		/// spectrum (flat to <paramref name="hz"/>, falling 12 dB an octave above), made in the frequency domain so it
		/// loops with the sound.
		/// </summary>
		private static float[] Slow(int n, int rate, float hz, ref Noise noise)
		{
			float corner = Math.Max(0.02f, hz);
			return SpectralNoise(n, rate, f => 1f / (1f + (f / corner) * (f / corner)), ref noise);
		}

		/// <summary>
		/// Brings a loop to <paramref name="rms"/>, or lower where its peaks would not fit: never clipped or limited. A
		/// limiter on a gusting wind put its distortion at 4 kHz.
		/// </summary>
		private static void Level(float[] data, float rms)
		{
			double sum = 0.0;
			float peak = 1e-9f;
			for (int i = 0; i < data.Length; i++)
			{
				sum += data[i] * data[i];
				peak = Math.Max(peak, Math.Abs(data[i]));
			}
			float now = MathF.Sqrt((float)(sum / Math.Max(1, data.Length))) + 1e-12f;
			float gain = Math.Min(rms / now, 0.97f / peak);
			for (int i = 0; i < data.Length; i++)
			{
				data[i] *= gain;
			}
		}



		/// <summary>The bed's events, Poisson in time, their loudness spread as u^spread.</summary>
		private static void Events(float[] into, Bed bed, float[] level, ref Noise noise)
		{
			int hertz = bed.Rate;
			float seconds = (float)into.Length / hertz;
			// Made on a scratch twice the loop's length and folded back, so an event near the end carries on at the start.
			var scratch = new float[into.Length + hertz];
			float t = noise.Poisson(bed.EventRate);
			while (t < seconds)
			{
				int at = (int)(t * hertz);
				float gust = bed.EventsFollowSwell ? level[Math.Min(at, level.Length - 1)] : 1f;
				float amplitude = bed.EventLevel * MathF.Pow(noise.Next(), bed.EventSpread) * gust;
				float pitch = noise.LogRange(bed.EventLow, bed.EventHigh);
				switch (bed.Events)
				{
					case Event.Tick:
						AddBurst(scratch, at, ref noise, pitch, 2f, amplitude, noise.Range(0.0008f, 0.002f), hertz, 0.0001f);
						break;
					case Event.Stone:
						AddBurst(scratch, at, ref noise, pitch, 1.5f, amplitude, noise.Range(0.001f, 0.003f), hertz, 0.0001f);
						AddRing(scratch, at, noise.LogRange(150f, 400f), amplitude * 0.5f, 0.02f, hertz, noise.Next() * 6.28f);
						int bounce = at + (int)(noise.Range(0.04f, 0.12f) * hertz);
						AddBurst(scratch, bounce, ref noise, pitch * 1.1f, 1.5f, amplitude * 0.35f, 0.0015f, hertz, 0.0001f);
						break;
				}
				// Hail falls regardless of the gusts; leaves and sand come thickest in them.
				float rate = bed.EventsFollowSwell ? bed.EventRate * Math.Max(0.15f, gust) : bed.EventRate;
				t += noise.Poisson(rate);
			}
			for (int i = 0; i < scratch.Length; i++)
			{
				into[i % into.Length] += scratch[i];
			}
		}

		/// <summary>A resonance's amplitude response at <paramref name="hz"/>: a band-pass of centre <paramref name="centre"/> and quality <paramref name="q"/>.</summary>
		private static float Peak(float hz, float centre, float q)
		{
			float x = q * (hz / centre - centre / Math.Max(hz, 1e-3f));
			return 1f / MathF.Sqrt(1f + x * x);
		}

		/// <summary>
		/// Limits a periodic sound to a band, fourth order each side (0 for no limit on that side): filtered twice round,
		/// keeping the second pass, so the filters start the loop already settled and its end still meets its start.
		/// </summary>
		private static void Band(float[] data, float highPass, float lowPass, int rate)
		{
			if (highPass <= 0f && lowPass <= 0f)
			{
				return;
			}
			var h1 = Biquad.HighPass(Math.Max(highPass, 1f), 0.7f, rate);
			var h2 = Biquad.HighPass(Math.Max(highPass, 1f), 0.7f, rate);
			var l1 = Biquad.LowPass(lowPass > 0f ? lowPass : rate * 0.45f, 0.7f, rate);
			var l2 = Biquad.LowPass(lowPass > 0f ? lowPass : rate * 0.45f, 0.7f, rate);
			int n = data.Length;
			for (int pass = 0; pass < 2; pass++)
			{
				for (int i = 0; i < n; i++)
				{
					float x = data[i];
					if (highPass > 0f)
					{
						x = h2.Process(h1.Process(x));
					}
					if (lowPass > 0f)
					{
						x = l2.Process(l1.Process(x));
					}
					if (pass == 1)
					{
						data[i] = x;
					}
				}
			}
		}
	}
}
