using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
#if !UNITY_EDITOR
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

namespace FishMMO.Client
{
	/// <summary>
	/// The world's sounds that are kept as files: footsteps, rain, waterfalls and thunder, made by
	/// <c>BuildTools/WorldSounds/build_world_sounds.py</c>. The thunder and the rain are simulated there, drop by drop and
	/// shock by shock; the rest are FishMMO's own mixes of free recordings, whose sources and licences it lists beside it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Loaded when wanted.</b> Nothing here is part of the client's start: a sound is fetched the first time it is asked
	/// for (<see cref="Want"/>), and asking again returns null until it has come. A caller stays silent meanwhile.
	/// </para>
	/// <para>
	/// <b>Three shapes of file.</b> A strip holds many short takes in slots of one length (<see cref="Takes"/>). A loop is
	/// exactly periodic over a whole number of seconds and is written with some of itself again at each end
	/// (<see cref="Loop"/>). A whole sound is played as it is (<see cref="Whole"/>).
	/// </para>
	/// <para>
	/// <b>Why loops are cut here.</b> The browser build's encoder pads what it encodes, so a loop's file played round has a
	/// gap in it. Any window of the loop's length out of a periodic sound joins up, wherever the padding put its start; so the
	/// window is copied out and that is what loops. Its length in seconds is the same for every client, whatever rate their
	/// browser decodes at, which is what keeps players on the same moment of it (<see cref="ClockedLoop"/>).
	/// </para>
	/// </remarks>
	public static class RecordedSounds
	{
		/// <summary>Every sound's address starts with this.</summary>
		public const string AddressPrefix = "World Sound/";

		/// <summary>Where the files are in the project.</summary>
		public const string Folder = "Assets/FishMMO/Modules/WorldSimulation/Sounds/";

		// The files' layout, as build_world_sounds.py writes it.

		/// <summary>How far into its slot a take starts, seconds.</summary>
		public const float LeadSeconds = 0.05f;

		/// <summary>How much of a loop is written again at its start; twice this at its end.</summary>
		public const float MarginSeconds = 0.25f;

		/// <summary>A cut loop's last join, seconds: long enough to hide the encoder's difference between the two copies.</summary>
		private const float JoinSeconds = 0.02f;

		/// <summary>A take has started, or not yet ended, above this level.</summary>
		private const float Heard = 0.02f, Silent = 0.0005f;

		/// <summary>Far outside any sample: marks room nothing was read into.</summary>
		internal const float Unwritten = 1e30f;

		private sealed class Entry
		{
			public AudioClip Source;
			public AudioClip Loop;
			public AudioClip[] Takes;
			/// <summary>A loop on its way from its file to its clip, a step a call.</summary>
			public float[] Samples;
			public int Rate;
			public bool Failed;
#if !UNITY_EDITOR
			public AsyncOperationHandle<AudioClip> Handle;
#endif
		}

		private static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();

		/// <summary>Starts fetching a sound, if it is not here or on its way.</summary>
		public static void Want(string name) => Find(name);

		/// <summary>Whether a sound could not be had, and never will be this run.</summary>
		public static bool Missing(string name) => entries.TryGetValue(name, out Entry entry) && entry.Failed;

		/// <summary>A sound as it was written, or null until it is here.</summary>
		public static AudioClip Whole(string name)
		{
			Entry entry = Find(name);
			return Ready(name, entry) ? entry.Source : null;
		}

		/// <summary>The takes of a strip, or null until it is here.</summary>
		/// <param name="slotSeconds">How far apart the takes start.</param>
		public static AudioClip[] Takes(string name, float slotSeconds)
		{
			Entry entry = Find(name);
			if (entry.Takes == null && Ready(name, entry))
			{
				if (Read(name, entry, out float[] data))
				{
					entry.Takes = Cut(name, data, entry.Source.frequency, slotSeconds);
					Release(entry);
				}
			}
			return entry.Takes;
		}

		/// <summary>
		/// A loop, or null until it is here. Reading, cutting and making it are done on three calls, a frame each, so that no
		/// one frame has it all to do. <paramref name="wide"/> makes it stereo, the right ear half a loop on from the
		/// left (<see cref="SoundSynth.ToWideClip"/>): for a sound that is all round the listener, not at a point.
		/// </summary>
		public static AudioClip Loop(string name, bool wide)
		{
			Entry entry = Find(name);
			if (entry.Loop != null)
			{
				return entry.Loop;
			}
			if (entry.Samples == null)
			{
				if (Ready(name, entry) && Read(name, entry, out float[] data))
				{
					entry.Samples = data;
					entry.Rate = entry.Source.frequency;
				}
			}
			else if (entry.Source != null)
			{
				entry.Samples = Window(entry.Samples, entry.Rate);
				Release(entry);
			}
			else
			{
				entry.Loop = wide ? SoundSynth.ToWideClip(name, entry.Samples, entry.Rate) : SoundSynth.ToClip(name, entry.Samples, entry.Rate);
				entry.Samples = null;
			}
			return entry.Loop;
		}

		/// <summary>Lets a whole sound or a loop go; asked for again, it is fetched again. The caller must have stopped playing it.</summary>
		public static void Forget(string name)
		{
			if (entries.TryGetValue(name, out Entry entry) && !entry.Failed)
			{
				if (entry.Loop != null)
				{
					UnityEngine.Object.Destroy(entry.Loop);
				}
				Release(entry);
				entries.Remove(name);
			}
		}

		/// <summary>
		/// One period of a loop out of its file's samples: the whole seconds in it once the margins are taken off, from
		/// where the margin ends, its first moment blended with the one that follows its last.
		/// </summary>
		internal static float[] Window(float[] data, int rate)
		{
			float seconds = Mathf.Round((float)data.Length / rate - 3f * MarginSeconds);
			int length = Mathf.Min(data.Length, Mathf.Max(1, Mathf.RoundToInt(seconds * rate)));
			int from = Mathf.Min(Mathf.RoundToInt(MarginSeconds * rate), data.Length - length);
			var loop = new float[length];
			Array.Copy(data, from, loop, 0, length);
			int join = Mathf.Min(Mathf.RoundToInt(JoinSeconds * rate), Mathf.Min(length, data.Length - from - length));
			for (int i = 0; i < join; i++)
			{
				loop[i] = Mathf.Lerp(data[from + length + i], loop[i], (float)i / join);
			}
			return loop;
		}

		/// <summary>
		/// Where each take of a strip is in its samples: from just before it is heard to where it has died away. The first
		/// take's start says how far the encoder's padding has moved them all.
		/// </summary>
		internal static List<(int From, int Length)> Slots(float[] data, int rate, float slotSeconds)
		{
			var found = new List<(int, int)>();
			int slot = Mathf.RoundToInt(slotSeconds * rate), lead = Mathf.RoundToInt(LeadSeconds * rate), pad = 0;
			for (int i = 0; i < Mathf.Min(data.Length, 5 * lead); i++)
			{
				if (Mathf.Abs(data[i]) > Heard)
				{
					pad = Mathf.Max(0, i - lead);
					break;
				}
			}
			int count = Mathf.RoundToInt((float)data.Length / slot);
			int early = rate / 500;
			for (int i = 0; i < count; i++)
			{
				int from = Mathf.Max(0, pad + i * slot + lead - early);
				int end = Mathf.Min(data.Length, pad + (i + 1) * slot);
				while (end > from + 1 && Mathf.Abs(data[end - 1]) < Silent)
				{
					end--;
				}
				found.Add((from, Mathf.Max(0, end - from)));
			}
			return found;
		}

		private static AudioClip[] Cut(string name, float[] data, int rate, float slotSeconds)
		{
			List<(int From, int Length)> slots = Slots(data, rate, slotSeconds);
			var takes = new AudioClip[slots.Count];
			for (int i = 0; i < takes.Length; i++)
			{
				var take = new float[Mathf.Max(1, slots[i].Length)];
				Array.Copy(data, slots[i].From, take, 0, slots[i].Length);
				takes[i] = SoundSynth.ToClip(name + " " + i, take, rate);
			}
			return takes;
		}

		private static bool Read(string name, Entry entry, out float[] data)
		{
			AudioClip source = entry.Source;
			if (source.channels == 1 && source.samples > 0 && Samples(source, out data))
			{
				return true;
			}
			data = null;
			Fail(name, entry, "its samples could not be read");
			return false;
		}

		/// <summary>
		/// A mono clip's samples, read into memory with room for twice as many.
		/// </summary>
		/// <remarks>
		/// Unity's web player sometimes takes a mono clip for a stereo one (seen when a recording is fetched a second time).
		/// It then writes two values for every sample it was asked for: into a plain array, as many zeros again go over
		/// whatever the array's end is next to, and the game fails somewhere else entirely. <see cref="AudioClip.channels"/>
		/// still says one when it happens, so it can only be seen in what was written.
		/// </remarks>
		internal static bool Samples(AudioClip source, out float[] data)
		{
			int count = source.samples;
			data = null;
			var room = new NativeArray<float>(2 * count, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			try
			{
				Span<float> all = room.AsSpan();
				all.Slice(count).Fill(Unwritten);
				if (!source.GetData(all.Slice(0, count), 0))
				{
					return false;
				}
				data = Unwoven(all, count);
				return true;
			}
			finally
			{
				room.Dispose();
			}
		}

		/// <summary>
		/// The first <paramref name="count"/> samples of what was read. When the room after them was written to as well,
		/// they were taken for two channels, the recording's first half for the left and its second for the right, and are
		/// put back one after the other.
		/// </summary>
		internal static float[] Unwoven(ReadOnlySpan<float> read, int count)
		{
			if (read[count] == Unwritten)
			{
				return read.Slice(0, count).ToArray();
			}
			var data = new float[count];
			int half = count / 2;
			for (int i = 0; i < half; i++)
			{
				data[i] = read[2 * i];
				data[half + i] = read[2 * i + 1];
			}
			return data;
		}

		private static bool Ready(string name, Entry entry)
		{
			if (entry.Failed || entry.Source == null)
			{
				return false;
			}
			switch (entry.Source.loadState)
			{
				case AudioDataLoadState.Loaded:
					return true;
				case AudioDataLoadState.Unloaded:
					entry.Source.LoadAudioData();
					return entry.Source.loadState == AudioDataLoadState.Loaded;
				case AudioDataLoadState.Failed:
					Fail(name, entry, "it would not decode");
					return false;
				default:
					return false;
			}
		}

		private static void Fail(string name, Entry entry, string why)
		{
			Debug.LogWarning($"[World Sound] '{name}' is silent: {why}.");
			entry.Failed = true;
			Release(entry);
		}

		private static Entry Find(string name)
		{
			if (entries.TryGetValue(name, out Entry entry))
			{
				return entry;
			}
			entry = new Entry();
			entries[name] = entry;
#if UNITY_EDITOR
			// Straight off disk: the catalogue is only built for a player.
			entry.Source = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + name + ".ogg");
			if (entry.Source == null)
			{
				Fail(name, entry, "it is not in " + Folder);
			}
#else
			entry.Handle = Addressables.LoadAssetAsync<AudioClip>(AddressPrefix + name);
			entry.Handle.Completed += done =>
			{
				if (done.Status == AsyncOperationStatus.Succeeded && done.Result != null)
				{
					entry.Source = done.Result;
				}
				else
				{
					Fail(name, entry, "it could not be fetched");
				}
			};
#endif
			return entry;
		}

		/// <summary>Lets the file go: what was cut from it is a clip of its own.</summary>
		private static void Release(Entry entry)
		{
			entry.Source = null;
#if !UNITY_EDITOR
			if (entry.Handle.IsValid())
			{
				Addressables.Release(entry.Handle);
			}
			entry.Handle = default;
#endif
		}

		/// <summary>Forgets everything when play starts again without a domain reload.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnPlay()
		{
			foreach (Entry entry in entries.Values)
			{
				if (entry.Loop != null)
				{
					UnityEngine.Object.DestroyImmediate(entry.Loop);
				}
				if (entry.Takes != null)
				{
					foreach (AudioClip take in entry.Takes)
					{
						UnityEngine.Object.DestroyImmediate(take);
					}
				}
				Release(entry);
			}
			entries.Clear();
		}
	}
}
