using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Celestial;

namespace FishMMO.Client
{
	/// <summary>
	/// The thunder of every strike within earshot: a clap filtered for how far off it struck (<see cref="RecordedSounds"/>),
	/// played when its sound gets there.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>When.</b> A strike happens at a moment of the shared world clock, the same for every player
	/// (<c>SkySchedule.Lightning</c>), and its flash is seen then. Its sound sets off at the same moment and travels at
	/// 343 m/s, so the first of it — the nearest piece of channel — reaches a listener <c>d/c</c> later: three seconds a
	/// kilometre. The delay is worked out on the world's motion clock (<see cref="WorldMotion.Seconds"/>), which runs at
	/// real time for every player alike, and the clip is scheduled on the audio clock to the sample. A player who
	/// arrives, or hitches, partway through hears it from where it has got to, not from its start.
	/// </para>
	/// <para>
	/// <b>Which clap.</b> A strike near by cracks, one a few kilometres off rolls, and one on the horizon only rumbles: the
	/// air between takes the highs first. Each clap was worked out for its own distance (<see cref="HeardAt"/>): a
	/// strike is heard as one of those nearest its own, and its seed says which (<see cref="Recording"/>), so players together hear the same one.
	/// </para>
	/// <para>
	/// <b>How loud.</b> A clap a few hundred metres off is as loud as the game gets; from there it falls with distance,
	/// gentler than 1/r so a storm kilometres away still grumbles (the ear's loudness, not pressure), and goes silent
	/// past <see cref="AudibleMetres"/>, where the air's refraction bends thunder up over the listener's head.
	/// </para>
	/// <para>
	/// <b>Where from.</b> The clip is heard from the direction of the channel's nearest piece, spread wider the nearer
	/// the strike is: a bolt overhead fills the sky, one on the horizon is a point.
	/// </para>
	/// </remarks>
	public sealed class ThunderPresenter : IDisposable
	{
		/// <summary>Past this distance, metres, thunder is not heard: the warm air near the ground bends it upward.</summary>
		public const float AudibleMetres = 15000f;

		/// <summary>Seconds of strikes looked back over on arriving: their thunder may still be on its way.</summary>
		public const double LookbackSeconds = AudibleMetres / SoundSynth.SpeedOfSound + 1.0;

		/// <summary>At this distance and nearer, metres, thunder is at its loudest.</summary>
		public const float LoudestMetres = 400f;

		/// <summary>The most claps waiting for their sound to arrive; a busier storm drops its furthest. Claps already heard do not count.</summary>
		public const int MaxClaps = 8;

		/// <summary>A clap quieter than this (<see cref="Level"/>) is not played at all.</summary>
		public const float QuietestLevel = 0.03f;

		/// <summary>How many claps there are of each.</summary>
		public const int Cracks = 5, Rolls = 6, Rumbles = 6;

		/// <summary>The distance each clap was mixed at, metres, nearest first: the cracks, the rolls, the rumbles (BuildTools/WorldSounds/build_world_sounds.py).</summary>
		public static readonly float[] HeardAt =
		{
			170f, 300f, 430f, 640f, 950f,
			1600f, 2000f, 2400f, 2900f, 3500f, 4200f,
			5200f, 5700f, 6200f, 6800f, 7400f, 8000f,
		};

		/// <summary>Seconds a clap waits for its recording past the moment it should have been heard, before it is given up.</summary>
		private const double LateSeconds = 12.0;

		private sealed class Clap
		{
			public string Recording;
			/// <summary>When (motion clock) the strike happened.</summary>
			public double StruckAt;
			public Vector3 Listener;
			/// <summary>From the listener to the channel's nearest piece, and which way it lies.</summary>
			public float Metres;
			public Vector3 Toward;
			public float Intensity;
			public double EndsAt;
			public bool Played;
		}

		private readonly OneShotVoices voices;
		private readonly List<Clap> claps = new List<Clap>();
		private readonly List<Vector3> trunk = new List<Vector3>();
		private readonly List<List<Vector3>> branches = new List<List<Vector3>>();

		public ThunderPresenter(OneShotVoices voices)
		{
			this.voices = voices;
		}

		/// <summary>The clap a strike of this seed is heard as at this distance: one of the three made nearest it.</summary>
		public static string Recording(float metres, uint seed)
		{
			int first = 0;
			// By ratio, as distance is heard: from 300 m to 600 is as great a change as from 3 km to 6.
			while (first + 3 < HeardAt.Length && HeardAt[first] * HeardAt[first + 3] < metres * metres)
			{
				first++;
			}
			int clap = first + (int)(SoundSynth.Hash(seed, 0x7B0Du) % 3u);
			if (clap < Cracks)
			{
				return "Thunder Near " + clap;
			}
			return clap < Cracks + Rolls ? "Thunder Middle " + (clap - Cracks) : "Thunder Far " + (clap - Cracks - Rolls);
		}

		/// <summary>How loud a clap is from its nearest piece's distance, 0..1.</summary>
		public static float Level(float nearestMetres, float intensity)
		{
			float near = Mathf.Max(LoudestMetres, nearestMetres);
			// Eased from spreading's 1/r, which no speaker's range has room for: the ear squeezes loud sounds together, and
			// thunder five kilometres off must still be heard over the rain it comes with. The claps themselves are made
			// quieter the further off they were mixed, on top of this.
			float loud = Mathf.Pow(LoudestMetres / near, 0.25f);
			float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AudibleMetres * 0.7f, AudibleMetres, nearestMetres));
			return Mathf.Clamp01(loud * fade * Mathf.Lerp(0.7f, 1f, intensity));
		}

		/// <summary>The point of a line of points nearest to <paramref name="from"/>.</summary>
		public static Vector3 Nearest(IReadOnlyList<Vector3> line, Vector3 from)
		{
			Vector3 best = line.Count > 0 ? line[0] : from;
			for (int i = 1; i < line.Count; i++)
			{
				Vector3 along = line[i] - line[i - 1];
				float t = Mathf.Clamp01(Vector3.Dot(from - line[i - 1], along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
				Vector3 point = line[i - 1] + along * t;
				if ((point - from).sqrMagnitude < (best - from).sqrMagnitude)
				{
					best = point;
				}
			}
			return best;
		}

		/// <summary>
		/// A strike that has happened: its thunder is fetched and played when it arrives.
		/// </summary>
		/// <param name="ageSeconds">Real seconds since the strike (0 for one just seen).</param>
		public void Strike(in LightningStrike strike, float ageSeconds, Vector3 listener)
		{
			SkySchedule.BoltPath(strike, trunk, branches);
			Vector3 nearest = trunk.Count > 0 ? Nearest(trunk, listener) : strike.Ground;
			foreach (List<Vector3> branch in branches)
			{
				Vector3 point = branch.Count > 0 ? Nearest(branch, listener) : nearest;
				if ((point - listener).sqrMagnitude < (nearest - listener).sqrMagnitude)
				{
					nearest = point;
				}
			}
			float metres = Vector3.Distance(nearest, listener);
			if (metres > AudibleMetres || Level(metres, strike.Intensity) < QuietestLevel)
			{
				return;
			}
			if (Waiting() >= MaxClaps && !DropFurthest(metres))
			{
				return;
			}
			var clap = new Clap
			{
				Recording = Recording(metres, strike.Seed),
				StruckAt = WorldMotion.Seconds - ageSeconds,
				Listener = listener,
				Metres = metres,
				Toward = metres > 1f ? (nearest - listener) / metres : Vector3.up,
				Intensity = strike.Intensity,
			};
			// Fetched now: the flash runs ahead of the sound by three seconds a kilometre.
			RecordedSounds.Want(clap.Recording);
			claps.Add(clap);
		}

		/// <summary>Plays each clap at its moment, and lets go of those that are over.</summary>
		public void Update()
		{
			double dsp = AudioSettings.dspTime;
			double now = WorldMotion.Seconds;
			for (int i = claps.Count - 1; i >= 0; i--)
			{
				Clap clap = claps[i];
				if (clap.Played)
				{
					if (dsp > clap.EndsAt)
					{
						Drop(i);
					}
					continue;
				}
				// The first of it arrives the nearest piece's distance after the strike.
				double delay = clap.StruckAt + clap.Metres / SoundSynth.SpeedOfSound - now;
				AudioClip clip = RecordedSounds.Whole(clap.Recording);
				if (clip == null)
				{
					if (delay < -LateSeconds || RecordedSounds.Missing(clap.Recording))
					{
						Drop(i);
					}
					continue;
				}
				// From the direction of the strike: the sound has no distance curve, so the point need only lie that way.
				float spread = Mathf.Lerp(150f, 20f, Mathf.InverseLerp(300f, 5000f, clap.Metres));
				voices.Play(clip, clap.Listener + clap.Toward * 50f, Level(clap.Metres, clap.Intensity), 1f, delay, 0f, spread);
				clap.Played = true;
				clap.EndsAt = dsp + Math.Max(0.0, delay) + clip.length + 0.5;
			}
		}

		/// <summary>How many claps have not been heard yet (being fetched, or waiting for their sound to arrive).</summary>
		private int Waiting()
		{
			int waiting = 0;
			foreach (Clap clap in claps)
			{
				if (!clap.Played)
				{
					waiting++;
				}
			}
			return waiting;
		}

		/// <summary>Makes room for a nearer clap by dropping the furthest one not yet heard; false if this one is the furthest.</summary>
		private bool DropFurthest(float metres)
		{
			int furthest = -1;
			float most = metres;
			for (int i = 0; i < claps.Count; i++)
			{
				if (!claps[i].Played && claps[i].Metres > most)
				{
					most = claps[i].Metres;
					furthest = i;
				}
			}
			if (furthest < 0)
			{
				return false;
			}
			Drop(furthest);
			return true;
		}

		/// <summary>Forgets a clap, and its recording if no other clap is to be heard as the same one.</summary>
		private void Drop(int index)
		{
			string recording = claps[index].Recording;
			claps.RemoveAt(index);
			foreach (Clap clap in claps)
			{
				if (clap.Recording == recording)
				{
					return;
				}
			}
			RecordedSounds.Forget(recording);
		}

		/// <summary>Forgets every clap (a scene change, the clock set to another moment). Any being heard is stopped.</summary>
		public void Clear()
		{
			voices.StopAll();
			while (claps.Count > 0)
			{
				Drop(claps.Count - 1);
			}
		}

		public void Dispose()
		{
			Clear();
		}
	}
}
