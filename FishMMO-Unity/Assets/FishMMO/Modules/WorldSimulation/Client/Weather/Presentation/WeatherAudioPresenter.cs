using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>
	/// Plays the weather's loops on the Ambient channel, faded with the weather, and its one-shots when asked. A cue the
	/// profile gives no clip plays its recorded loop (<see cref="Recording"/>), or its synthesised one
	/// (<see cref="AmbientSounds"/>); a cue with none is silent.
	/// </summary>
	/// <remarks>
	/// Each loop plays at the place in it the shared clock says (<see cref="ClockedLoop"/>), so players in the same
	/// weather hear the same rain. The synthesised clips are made the first time their cue is wanted, off the main thread
	/// (<see cref="SoundLibrary"/>); until one is ready its cue waits silent. The wind has no synthesised loop here: it is
	/// heard gust by gust through <see cref="WindBedsPresenter"/>, and only a clip the profile gives it plays from this.
	/// </remarks>
	public sealed class WeatherAudioPresenter
	{
		private readonly Transform parent;
		private readonly Dictionary<WeatherAudioCue, (ChannelAudioSource channel, AudioSource source)> loops = new Dictionary<WeatherAudioCue, (ChannelAudioSource, AudioSource)>();
		private readonly Dictionary<WeatherAudioCue, float> levels = new Dictionary<WeatherAudioCue, float>();
		private WeatherAudioProfile boundProfile;
		private ChannelAudioSource oneShot;
		private bool bound;

		public WeatherAudioPresenter(Transform parent)
		{
			this.parent = parent;
		}

		/// <summary>The normalised wind (1 = 30 m/s) at which the wind is at its full level: 15 m/s, a near gale.</summary>
		public const float FullWind = 0.5f;

		/// <summary>How loud a loop should be for a frame, 0..1, before the cue's own volume.</summary>
		public static float TargetVolume(WeatherAudioCue cue, in WeatherFrame frame, float shelter)
		{
			float p = frame[WeatherChannel.Precipitation];
			Rain(frame, out float light, out float heavy);
			float wind = frame[WeatherChannel.WindSpeed];
			// Wind noise grows faster than the wind does: a 3 m/s breeze is a whisper, a 15 m/s gale fills the ear.
			float blowing = Mathf.Pow(Mathf.Clamp01(wind / FullWind), 1.3f) * (0.85f + 0.3f * frame[WeatherChannel.WindGust]);
			float strong = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.6f, wind));
			float outdoors = 1f - 0.7f * Mathf.Clamp01(shelter);
			switch (cue)
			{
				case WeatherAudioCue.RainLight: return light * outdoors;
				case WeatherAudioCue.RainHeavy: return heavy * outdoors;
				case WeatherAudioCue.RainOnRoof: return Mathf.Clamp01(light * RoofInLight + heavy) * Mathf.Clamp01(shelter);
				case WeatherAudioCue.Snow: return p * frame[WeatherChannel.SnowWeight] * 0.6f * outdoors;
				case WeatherAudioCue.Hail: return p * frame[WeatherChannel.HailWeight] * (1f - 0.3f * Mathf.Clamp01(shelter));
				case WeatherAudioCue.Wind: return blowing * (1f - strong) * outdoors;
				case WeatherAudioCue.WindStrong: return blowing * strong * outdoors;
				case WeatherAudioCue.Sand: return p * frame[WeatherChannel.SandWeight] * outdoors;
				case WeatherAudioCue.Ash: return p * frame[WeatherChannel.AshWeight] * 0.5f * outdoors;
				default: return 0f;
			}
		}

		/// <summary>The rates the light and the heavy rain loops were simulated at, mm/h (BuildTools/WorldSounds/rain.py).</summary>
		public const float LightRate = 3.5f, HeavyRate = 30f;

		/// <summary>How loud the roof's one loop, made for a steady rain, is against light rain's.</summary>
		private const float RoofInLight = 0.55f;

		/// <summary>
		/// How loud the light and the heavy rain loops are for the rain now falling, 0..1 each: the rain's own rate, mm/h, the
		/// one its drops are drawn at. A loop is played as it was made at its own rate and quieter or louder either side of
		/// it, and the two are blended by power between, since heavier rain is more and bigger drops, not the same ones louder.
		/// </summary>
		public static void Rain(in WeatherFrame frame, out float light, out float heavy)
		{
			float rate = SnowflakeSize.RateMillimetresPerHour(frame[WeatherChannel.Precipitation], frame[WeatherChannel.RainWeight]);
			// A trace of rain in the field is not rain to the ear: silent, then in over a light drizzle.
			float heard = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.3f, rate));
			float blend = heard > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Log(LightRate), Mathf.Log(HeavyRate), Mathf.Log(rate))) : 0f;
			light = heard * Mathf.Sqrt(1f - blend) * Mathf.Clamp01(Mathf.Pow(rate / LightRate, 0.4f));
			heavy = heard * Mathf.Sqrt(blend) * Mathf.Clamp01(Mathf.Pow(rate / HeavyRate, 0.4f));
		}

		/// <param name="snap">The weather snapped to another moment (<see cref="WeatherClient.Snaps"/>): every loop goes straight to its level.</param>
		/// <param name="shower">The rain's level about its mean now (<see cref="Shower"/>).</param>
		/// <param name="audible">0..1: how much of the weather outside reaches the listener at all (0 sealed deep in a cave).</param>
		public void Update(in WeatherFrame frame, float shelter, WeatherAudioProfile profile, float deltaTime, bool snap = false, float audible = 1f, float shower = 1f)
		{
			if (!bound || profile != boundProfile)
			{
				Bind(profile);
			}
			float fade = profile != null ? profile.FadeSeconds : 1.5f;
			float step = snap ? float.MaxValue : deltaTime / Mathf.Max(0.05f, fade);
			foreach (KeyValuePair<WeatherAudioCue, (ChannelAudioSource channel, AudioSource source)> pair in loops)
			{
				WeatherAudioCue cue = pair.Key;
				AudioSource source = pair.Value.source;
				WeatherAudioEntry entry = profile != null ? profile.Find(cue) : null;
				float volume = entry != null ? entry.Volume : 1f;
				float target = TargetVolume(cue, frame, shelter) * volume * Mathf.Clamp01(audible);
				if (Recording(cue) != null)
				{
					target = Mathf.Clamp01(target * shower);
				}
				levels.TryGetValue(cue, out float level);
				if (source.clip == null)
				{
					// Asked for only once it is wanted: a desert never makes the rain.
					if (target > 0.001f)
					{
						source.clip = ClipFor(cue, entry);
					}
					if (source.clip == null)
					{
						continue;
					}
				}
				level = Mathf.MoveTowards(level, target, step);
				levels[cue] = level;
				pair.Value.channel.AuthoredVolume = level;
				if (level > 0.001f && !source.isPlaying)
				{
					ClockedLoop.Start(source);
				}
				else if (level <= 0.001f && source.isPlaying)
				{
					source.Stop();
				}
				else
				{
					ClockedLoop.Keep(source);
				}
			}
		}

		/// <summary>The recorded loop a cue plays (<see cref="RecordedSounds"/>): the rain's; null for the rest.</summary>
		public static string Recording(WeatherAudioCue cue)
		{
			switch (cue)
			{
				case WeatherAudioCue.RainLight: return "Rain Light";
				case WeatherAudioCue.RainHeavy: return "Rain Heavy";
				case WeatherAudioCue.RainOnRoof: return "Rain Roof";
				default: return null;
			}
		}

		/// <summary>
		/// How the rain comes and goes about its level as its showers are blown over the listener, a factor about one. The
		/// loops are steady, so what a player hears rise and fall is this and never a loop coming round.
		/// </summary>
		public static float Shower(Vector2 at, Vector2 way, double carried, double seconds)
		{
			// Falling air stirs the rain a little even where there is no wind to carry it.
			return Mathf.Exp(0.16f * Mathf.Clamp(WindGusts.Eddies(at, way, carried + seconds * StillAirMetres), -2.5f, 2.5f));
		}

		/// <summary>Metres a second the showers move past in still air.</summary>
		private const double StillAirMetres = 2.0;

		/// <summary>The profile's clip for a cue, or its recorded or synthesised loop (null while that is on its way).</summary>
		private static AudioClip ClipFor(WeatherAudioCue cue, WeatherAudioEntry entry)
		{
			if (entry != null && entry.Clip != null)
			{
				return entry.Clip;
			}
			string recording = Recording(cue);
			if (recording != null)
			{
				return RecordedSounds.Loop(recording, true);
			}
			return AmbientSounds.Synthesised(cue) ? SoundLibrary.Get(AmbientSounds.Key(cue), () => AmbientSounds.Make(cue)) : null;
		}

		/// <summary>Plays a one-shot cue, if the profile gives it a clip. Thunder is made per strike instead (<see cref="ThunderPresenter"/>).</summary>
		public void Play(WeatherAudioCue cue, float volume = 1f)
		{
			WeatherAudioEntry entry = boundProfile != null ? boundProfile.Find(cue) : null;
			if (entry == null || entry.Clip == null || oneShot == null)
			{
				return;
			}
			oneShot.GetComponent<AudioSource>().PlayOneShot(entry.Clip, Mathf.Clamp01(volume) * entry.Volume);
		}

		public void Silence()
		{
			foreach (var pair in loops)
			{
				pair.Value.source.Stop();
				pair.Value.channel.AuthoredVolume = 0f;
			}
			levels.Clear();
		}

		private void Bind(WeatherAudioProfile profile)
		{
			Dispose();
			boundProfile = profile;
			bound = true;
			foreach (WeatherAudioCue cue in (WeatherAudioCue[])Enum.GetValues(typeof(WeatherAudioCue)))
			{
				if (!WeatherAudioProfile.IsLoop(cue))
				{
					continue;
				}
				var go = new GameObject("Weather " + cue);
				go.transform.SetParent(parent, false);
				var source = go.AddComponent<AudioSource>();
				WeatherAudioEntry entry = profile != null ? profile.Find(cue) : null;
				// The profile's own clip at once; a synthesised one when the cue is first wanted.
				source.clip = entry != null ? entry.Clip : null;
				source.loop = true;
				source.playOnAwake = false;
				source.spatialBlend = 0f;
				source.volume = 0f;
				var channel = go.AddComponent<ChannelAudioSource>();
				channel.SetChannel(AudioChannel.Ambient);
				channel.AuthoredVolume = 0f;
				loops[cue] = (channel, source);
			}
			var shotObject = new GameObject("Weather One-Shots");
			shotObject.transform.SetParent(parent, false);
			var shotSource = shotObject.AddComponent<AudioSource>();
			shotSource.playOnAwake = false;
			shotSource.spatialBlend = 0f;
			shotSource.volume = 1f;
			oneShot = shotObject.AddComponent<ChannelAudioSource>();
			oneShot.SetChannel(AudioChannel.Ambient);
			oneShot.AuthoredVolume = 1f;
		}

		public void Dispose()
		{
			foreach (var pair in loops)
			{
				if (pair.Value.channel != null)
				{
					UnityEngine.Object.Destroy(pair.Value.channel.gameObject);
				}
			}
			loops.Clear();
			levels.Clear();
			if (oneShot != null)
			{
				UnityEngine.Object.Destroy(oneShot.gameObject);
				oneShot = null;
			}
			boundProfile = null;
			bound = false;
		}
	}
}
