using System;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>
	/// The rain striking what is round the listener: taps on leaves, plinks in water, a patter on boards, next to nothing
	/// on sand. It is played over the rain's wash (<see cref="WeatherAudioPresenter"/>), which is the same everywhere.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>As much as is falling.</b> Every ground has a light and a heavy loop, simulated drop by drop at a known rate, and
	/// they are blended by the weather's own rate (<see cref="WeatherAudioPresenter.Rain"/>), so what is heard thickens with
	/// what is seen. Showers blown over the listener raise and lower it with the wash.
	/// </para>
	/// <para>
	/// <b>On what is there.</b> Five spots round the listener are looked at in turn, one ray each time and only while it
	/// rains, and read as a footfall there would be (<see cref="GroundSurface.Read"/>): snow lying on the grass, a puddle or
	/// the sea over the sand. The two grounds there is most of are heard, and the crowns overhead as leaves.
	/// </para>
	/// <para>
	/// <b>What it costs.</b> Finished loops, a few at once, and their volumes. A ground's loops are fetched the first time it
	/// is rained on and let go once it has been left a while.
	/// </para>
	/// </remarks>
	public sealed class GroundRainPresenter : IDisposable
	{
		/// <summary>Seconds between looks at the ground: one spot each time.</summary>
		public const float LookSeconds = 0.2f;

		/// <summary>The most grounds heard at once, besides the leaves overhead.</summary>
		public const int MostGrounds = 2;

		/// <summary>How far from the listener the spots round it are, and how far down they are looked for, metres.</summary>
		private const float SpotMetres = 3.5f, DownMetres = 30f;

		/// <summary>Crowns this near, metres, are heard dripping.</summary>
		private const float CrownMetres = 10f;

		/// <summary>Seconds one ground takes to give way to another, and seconds a loop is kept once it has fallen silent.</summary>
		private const float FadeSeconds = 1.2f, KeepSeconds = 30f;

		private const float Silent = 0.001f;

		private static readonly int kinds = Enum.GetValues(typeof(SurfaceKind)).Length;

		private static readonly Vector2[] spots =
		{
			Vector2.zero, new Vector2(SpotMetres, 0f), new Vector2(0f, SpotMetres), new Vector2(-SpotMetres, 0f), new Vector2(0f, -SpotMetres),
		};

		private sealed class Voice
		{
			public string Recording;
			public ChannelAudioSource Channel;
			public AudioSource Source;
			public float Idle;
		}

		private readonly Transform parent;
		private readonly int mask;
		private readonly SurfaceReading[] readings = new SurfaceReading[spots.Length];
		private readonly bool[] found = new bool[spots.Length];
		private readonly float[] shares = new float[kinds];
		private readonly float[] target = new float[kinds];
		private readonly float[] now = new float[kinds];
		/// <summary>Each ground's light loop, then its heavy one.</summary>
		private readonly Voice[] voices = new Voice[2 * kinds];
		private int spot;
		private float sinceLook = float.MaxValue;
		private bool raining;
		private Vector3 lookedFrom;

		public GroundRainPresenter(Transform parent)
		{
			this.parent = parent;
			mask = AcousticEnvironment.SolidMask();
		}

		/// <summary>The loop of rain on a ground.</summary>
		public static string Recording(SurfaceKind kind, bool heavy) => "Rain On " + kind + (heavy ? " Heavy" : " Light");

		/// <summary>How hard the drops strike for their size, about 1: a storm's fat drops are heard over its hiss, a drizzle's are not.</summary>
		public static float Strike(float dropSize) => Mathf.Lerp(0.7f, 1.1f, Mathf.Clamp01(dropSize));

		/// <summary>
		/// How much each ground is heard, 0..1, of the shares of ground there are round the listener: the
		/// <see cref="MostGrounds"/> there is most of, by power, and the leaves of the crowns overhead, which keep some of the
		/// rain off what is under them.
		/// </summary>
		public static void Heard(float[] shares, float crowns, float[] heard)
		{
			Array.Clear(heard, 0, heard.Length);
			float total = 0f;
			for (int n = 0; n < MostGrounds; n++)
			{
				int most = -1;
				for (int k = 0; k < shares.Length; k++)
				{
					if (heard[k] <= 0f && shares[k] > 0.08f && (most < 0 || shares[k] > shares[most]))
					{
						most = k;
					}
				}
				if (most < 0)
				{
					break;
				}
				heard[most] = shares[most];
				total += shares[most];
			}
			crowns = Mathf.Clamp01(crowns);
			for (int k = 0; k < heard.Length; k++)
			{
				float share = total > 0f ? heard[k] / total * (1f - 0.6f * crowns) : 0f;
				if (k == (int)SurfaceKind.Leaves)
				{
					share += 0.8f * crowns;
				}
				heard[k] = Mathf.Sqrt(Mathf.Clamp01(share));
			}
		}

		public void Update(Vector3 listener, PhysicsScene physics, float outdoors, float deltaTime)
		{
			WeatherPresentation presentation = WeatherPresentation.Instance;
			float light = 0f, heavy = 0f;
			if (presentation != null && presentation.HasContext && outdoors > 0f)
			{
				WeatherFrame frame = presentation.Shown;
				WeatherAudioPresenter.Rain(frame, out light, out heavy);
				float level = outdoors * presentation.Shower * Strike(frame[WeatherChannel.DropSize]);
				light *= level;
				heavy *= level;
			}
			bool falling = light + heavy > Silent;
			if (falling)
			{
				// Come in out of the dry, or put down somewhere else: all of it is looked at afresh.
				bool jumped = !raining || (listener - lookedFrom).sqrMagnitude > 20f * 20f;
				sinceLook += deltaTime;
				if (jumped || sinceLook >= LookSeconds)
				{
					sinceLook = 0f;
					Look(listener, physics, jumped);
				}
			}
			raining = falling;

			float step = deltaTime / FadeSeconds;
			for (int k = 0; k < kinds; k++)
			{
				now[k] = Mathf.MoveTowards(now[k], falling ? target[k] : 0f, step);
				Play(k, false, now[k] * light, deltaTime);
				Play(k, true, now[k] * heavy, deltaTime);
			}
		}

		/// <summary>Looks at the next spot of ground (or all of them) and works out what is heard.</summary>
		private void Look(Vector3 listener, PhysicsScene physics, bool all)
		{
			lookedFrom = listener;
			for (int i = 0; i < (all ? spots.Length : 1); i++)
			{
				spot = (spot + 1) % spots.Length;
				found[spot] = TryRead(listener + new Vector3(spots[spot].x, 0f, spots[spot].y), physics, out readings[spot]);
			}
			Array.Clear(shares, 0, shares.Length);
			for (int i = 0; i < spots.Length; i++)
			{
				if (found[i])
				{
					shares[(int)readings[i].Primary] += (1f - readings[i].SecondaryShare) / spots.Length;
					shares[(int)readings[i].Secondary] += readings[i].SecondaryShare / spots.Length;
				}
			}
			float crowns = LeafCanopyMap.Woodland(listener, CrownMetres, out float deciduous);
			// Needles split a drop and let it through: they are heard, but nothing like broad leaves are.
			Heard(shares, crowns * Mathf.Lerp(0.35f, 1f, deciduous), target);
		}

		private bool TryRead(Vector3 from, PhysicsScene physics, out SurfaceReading reading)
		{
			var fall = new Footfall { Point = from + Vector3.down * DownMetres, Normal = Vector3.up };
			bool struck = physics.Raycast(from, Vector3.down, out RaycastHit hit, DownMetres, mask, QueryTriggerInteraction.Ignore);
			if (struck)
			{
				fall.Point = hit.point;
				fall.Normal = hit.normal;
				fall.Ground = hit.collider;
				fall.Body = hit.transform;
			}
			else
			{
				fall.Body = parent;
			}
			reading = GroundSurface.Read(fall);
			// Nothing below but the air, or water too deep to see the bed of.
			return struck || reading.Primary == SurfaceKind.Water;
		}

		private void Play(int kind, bool heavy, float level, float deltaTime)
		{
			int i = 2 * kind + (heavy ? 1 : 0);
			Voice voice = voices[i];
			if (level <= Silent)
			{
				if (voice == null || voice.Source.clip == null)
				{
					return;
				}
				if (voice.Source.isPlaying)
				{
					voice.Channel.AuthoredVolume = 0f;
					voice.Source.Stop();
				}
				voice.Idle += deltaTime;
				if (voice.Idle > KeepSeconds)
				{
					voice.Source.clip = null;
					RecordedSounds.Forget(voice.Recording);
				}
				return;
			}
			voice = voice ?? (voices[i] = Make((SurfaceKind)kind, heavy));
			voice.Idle = 0f;
			if (voice.Source.clip == null)
			{
				voice.Source.clip = RecordedSounds.Loop(voice.Recording, true);
				if (voice.Source.clip == null)
				{
					return;
				}
			}
			voice.Channel.AuthoredVolume = Mathf.Clamp01(level);
			if (voice.Source.isPlaying)
			{
				ClockedLoop.Keep(voice.Source);
			}
			else
			{
				ClockedLoop.Start(voice.Source);
			}
		}

		private Voice Make(SurfaceKind kind, bool heavy)
		{
			var voice = new Voice { Recording = Recording(kind, heavy) };
			var go = new GameObject(voice.Recording);
			go.transform.SetParent(parent, false);
			voice.Source = go.AddComponent<AudioSource>();
			voice.Source.loop = true;
			voice.Source.playOnAwake = false;
			voice.Source.spatialBlend = 0f;
			voice.Source.volume = 0f;
			voice.Channel = go.AddComponent<ChannelAudioSource>();
			voice.Channel.SetChannel(AudioChannel.Ambient);
			voice.Channel.AuthoredVolume = 0f;
			return voice;
		}

		public void Dispose()
		{
			for (int i = 0; i < voices.Length; i++)
			{
				if (voices[i] != null && voices[i].Source != null)
				{
					UnityEngine.Object.Destroy(voices[i].Source.gameObject);
				}
				voices[i] = null;
			}
		}
	}
}
