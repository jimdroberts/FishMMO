using System;
using UnityEngine;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>
	/// The wind's sound: the open air's own (a low body, the rush a stronger wind adds, a gale's howl) and what grows
	/// round the listener — a hiss over standing grass, the rustle of broadleaved crowns, the sigh of pines. Each is a
	/// steady loop (<see cref="AmbientSounds"/>) on the Ambient channel, made louder and quieter every frame by the wind
	/// of the moment at the listener, gusts and lulls and all (<see cref="WindGusts"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The loops carry no gust of their own, so there is nothing in them to be heard coming round again; the gusts are the
	/// weather's, met where the listener stands. Each bed answers the wind differently — the body first, the rush from a
	/// fresh breeze, the howl only near a gale — so a gust brightens as it rises, as a real one does.
	/// </para>
	/// <para>
	/// The grass is read off the procedural grass round the listener (<see cref="GroundCoverQuery.CoverAt"/>), the trees
	/// off the crowns (<see cref="LeafCanopyMap.Woodland"/>); both every quarter second, which is as fast as anyone walks
	/// out of a wood. Under a roof or in a cave the beds fall away with the shelter.
	/// </para>
	/// </remarks>
	public sealed class WindBedsPresenter : IDisposable
	{
		/// <summary>What the wind channel's 1 is, m/s.</summary>
		public const float ChannelMetres = 30f;

		/// <summary>The wind, m/s, at which the beds are at their loudest: a storm.</summary>
		public const float FullWindMetres = 25f;

		/// <summary>Metres round the listener the trees are counted over.</summary>
		public const float WoodReachMetres = 40f;

		/// <summary>Grass this tall, metres, and thick, is at its loudest.</summary>
		public const float FullGrassMetres = 0.5f;

		/// <summary>Seconds the surroundings take to change in full: out of a wood, under a roof.</summary>
		private const float FadeSeconds = 1.5f;
		private const float SampleSeconds = 0.25f;
		/// <summary>A bed starts above this level in the mean wind, and stops below half of it.</summary>
		private const float Silent = 0.001f;

		private static readonly AmbientBed[] beds = (AmbientBed[])Enum.GetValues(typeof(AmbientBed));
		private readonly Transform parent;
		private readonly AudioSource[] sources = new AudioSource[beds.Length];
		private readonly ChannelAudioSource[] channels = new ChannelAudioSource[beds.Length];
		private float grass, wood, deciduous;
		private float grassNow, woodNow, deciduousNow, outdoorsNow;
		private float sinceSample = float.MaxValue;

		public WindBedsPresenter(Transform parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// How much a wind, m/s, drives the sound, 0..1. Air's noise grows about as the square of its speed: a breeze is a
		/// whisper under everything else, and only a gale fills the ear.
		/// </summary>
		public static float Drive(float wind)
		{
			return Mathf.Pow(Mathf.Clamp01(wind / FullWindMetres), 1.8f);
		}

		/// <summary>How loud each bed should be, 0..1, in a wind of <paramref name="wind"/> m/s.</summary>
		public static float Target(AmbientBed bed, float wind, float grassMetres, float woodland, float deciduousShare, float outdoors)
		{
			float drive = Drive(wind) * outdoors;
			switch (bed)
			{
				case AmbientBed.OpenLow: return drive;
				case AmbientBed.OpenRush: return drive * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 16f, wind));
				case AmbientBed.Howl: return drive * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 26f, wind));
				case AmbientBed.GrassWind: return drive * 0.6f * Mathf.Clamp01(grassMetres / FullGrassMetres);
				case AmbientBed.LeafWind: return drive * woodland * deciduousShare;
				case AmbientBed.NeedleWind: return drive * woodland * (1f - deciduousShare);
				default: return 0f;
			}
		}

		public void Update(Vector3 listener, float outdoors, float deltaTime)
		{
			WeatherPresentation presentation = WeatherPresentation.Instance;
			WeatherFrame frame = presentation != null ? presentation.Shown : WeatherFrame.Clear;
			float mean = frame[WeatherChannel.WindSpeed] * ChannelMetres;
			float now = WindGusts.Speed(mean, frame[WeatherChannel.WindGust], new Vector2(listener.x, listener.z),
				WeatherShaderGlobals.SceneWindWay, WeatherShaderGlobals.SceneWindCarried);

			sinceSample += deltaTime;
			if (sinceSample >= SampleSeconds)
			{
				sinceSample = 0f;
				grass = GrassAround(listener);
				wood = LeafCanopyMap.Woodland(listener, WoodReachMetres, out deciduous);
			}

			// What is round the listener is eased; the wind is not, or its gusts would be smoothed away.
			float step = deltaTime / FadeSeconds;
			grassNow = Mathf.MoveTowards(grassNow, grass, step * FullGrassMetres);
			woodNow = Mathf.MoveTowards(woodNow, wood, step);
			deciduousNow = Mathf.MoveTowards(deciduousNow, deciduous, step);
			outdoorsNow = Mathf.MoveTowards(outdoorsNow, outdoors, step);

			for (int i = 0; i < beds.Length; i++)
			{
				float usual = Target(beds[i], mean, grassNow, woodNow, deciduousNow, outdoorsNow);
				float level = Target(beds[i], now, grassNow, woodNow, deciduousNow, outdoorsNow);
				// Played or not by the mean wind too, so a lull does not stop a bed the next gust would start again.
				float most = Mathf.Max(usual, level);
				if (sources[i] == null)
				{
					if (most <= Silent)
					{
						continue;
					}
					Make(i);
				}
				AudioSource source = sources[i];
				if (source.clip == null)
				{
					source.clip = most > Silent ? ClipFor(beds[i]) : null;
					if (source.clip == null)
					{
						continue;
					}
				}
				channels[i].AuthoredVolume = level;
				if (!source.isPlaying)
				{
					if (most > Silent)
					{
						ClockedLoop.Start(source);
					}
				}
				else if (most < 0.5f * Silent)
				{
					source.Stop();
				}
				else
				{
					ClockedLoop.Keep(source);
				}
			}
		}

		/// <summary>A bed's loop (null while it is being made): the open air's all round the listener, in stereo.</summary>
		private static AudioClip ClipFor(AmbientBed bed)
		{
			bool wide = bed == AmbientBed.OpenLow || bed == AmbientBed.OpenRush;
			return SoundLibrary.Get(AmbientSounds.Key(bed), () => AmbientSounds.Make(bed), AmbientSounds.Of(bed).Rate, wide);
		}

		/// <summary>The standing grass round the listener, metres: the mean of five points over about ten metres.</summary>
		private static float GrassAround(Vector3 at)
		{
			float sum = GroundCoverQuery.CoverAt(at.x, at.z);
			sum += GroundCoverQuery.CoverAt(at.x + 6f, at.z);
			sum += GroundCoverQuery.CoverAt(at.x - 6f, at.z);
			sum += GroundCoverQuery.CoverAt(at.x, at.z + 6f);
			sum += GroundCoverQuery.CoverAt(at.x, at.z - 6f);
			return sum / 5f;
		}

		private void Make(int i)
		{
			var go = new GameObject("Wind " + beds[i]);
			go.transform.SetParent(parent, false);
			AudioSource source = go.AddComponent<AudioSource>();
			source.loop = true;
			source.playOnAwake = false;
			source.spatialBlend = 0f;
			source.volume = 0f;
			ChannelAudioSource channel = go.AddComponent<ChannelAudioSource>();
			channel.SetChannel(AudioChannel.Ambient);
			channel.AuthoredVolume = 0f;
			sources[i] = source;
			channels[i] = channel;
		}

		public void Dispose()
		{
			for (int i = 0; i < sources.Length; i++)
			{
				if (sources[i] != null)
				{
					UnityEngine.Object.Destroy(sources[i].gameObject);
				}
				sources[i] = null;
				channels[i] = null;
			}
		}
	}
}
