#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>What happened in one <see cref="FightReplay"/>, per scene copy and per connection.</summary>
	public sealed class FightTranscript
	{
		public struct PlayerState
		{
			public Vector3 Position;
			public Quaternion Rotation;
			public float Health, Mana;
			public int Seed;

			/// <summary>Bit for bit, not nearly equal.</summary>
			public bool Same(in PlayerState other) =>
				Position.x.Equals(other.Position.x) && Position.y.Equals(other.Position.y) && Position.z.Equals(other.Position.z) &&
				Rotation.x.Equals(other.Rotation.x) && Rotation.y.Equals(other.Rotation.y) && Rotation.z.Equals(other.Rotation.z) && Rotation.w.Equals(other.Rotation.w) &&
				Health.Equals(other.Health) && Mana.Equals(other.Mana) && Seed == other.Seed;

			public override string ToString() => $"({Position.x:R}, {Position.y:R}, {Position.z:R}) turned ({Rotation.y:R}, {Rotation.w:R}), health {Health:R}, mana {Mana:R}, seed {Seed}";
		}

		/// <summary>Each copy's events in order, each starting with its tick.</summary>
		public readonly List<(uint Tick, string Text)>[] Events;
		/// <summary>[copy][player, then monster][tick since the fight began].</summary>
		public readonly List<PlayerState>[][] States;
		/// <summary>How often each kind of event happened, over all copies.</summary>
		public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
		private readonly int players;
		public readonly HashSet<string> AbilitiesAsked = new HashSet<string>();
		/// <summary>Motor steps the job workers took. Not part of the comparison.</summary>
		public long WorkerSteps;
		public List<List<RecordingTransport.TickBytes>> Sent;
		public List<(int Connection, byte Channel, byte[] Bytes)> Kept;

		public FightTranscript(int copies, int playersPerCopy, int npcsPerCopy = 0)
		{
			players = playersPerCopy;
			Events = new List<(uint, string)>[copies];
			States = new List<PlayerState>[copies][];
			for (int copy = 0; copy < copies; copy++)
			{
				Events[copy] = new List<(uint, string)>();
				States[copy] = new List<PlayerState>[playersPerCopy + npcsPerCopy];
				for (int player = 0; player < playersPerCopy + npcsPerCopy; player++)
				{
					States[copy][player] = new List<PlayerState>();
				}
			}
		}

		internal void Asked(int copy, uint tick, int player, string ability)
		{
			AbilitiesAsked.Add(ability);
			Event(copy, tick, "ask", $"{copy}.{player} {ability}");
		}

		internal void Event(int copy, uint tick, string kind, string text)
		{
			Counts.TryGetValue(kind, out int count);
			Counts[kind] = count + 1;
			Events[copy].Add((tick, $"{kind} {text}"));
		}

		internal void State(int copy, int player, in PlayerState state) => States[copy][player].Add(state);

		public int Count(string kind) => Counts.TryGetValue(kind, out int count) ? count : 0;

		/// <summary>The first difference from <paramref name="other"/>, with what happened round it; null when they are the same.</summary>
		/// <param name="onlyCopy">When set, that copy and its connections alone; the other fight may have had more copies.</param>
		/// <param name="bytes">False compares what happened and not what was sent.</param>
		public string FirstDifference(FightTranscript other, int onlyCopy = -1, bool bytes = true)
		{
			var text = new StringBuilder();
			for (int copy = 0; copy < Events.Length; copy++)
			{
				if (onlyCopy >= 0 && copy != onlyCopy)
				{
					continue;
				}
				List<(uint Tick, string Text)> mine = Events[copy], theirs = other.Events[copy];
				for (int i = 0; i < Math.Max(mine.Count, theirs.Count); i++)
				{
					string a = i < mine.Count ? $"[{mine[i].Tick}] {mine[i].Text}" : "nothing more", b = i < theirs.Count ? $"[{theirs[i].Tick}] {theirs[i].Text}" : "nothing more";
					if (a == b)
					{
						continue;
					}
					text.Append($"Copy {copy}, event {i}: {a} | {b}. Before it:");
					for (int before = Math.Max(0, i - 8); before < i; before++)
					{
						text.Append($"\n    [{mine[before].Tick}] {mine[before].Text}");
					}
					text.Append('\n');
					break;
				}
				int firstTick = int.MaxValue, firstPlayer = -1;
				for (int player = 0; player < States[copy].Length; player++)
				{
					List<PlayerState> a = States[copy][player], b = other.States[copy][player];
					for (int tick = 0; tick < Math.Min(Math.Min(a.Count, b.Count), firstTick); tick++)
					{
						if (!a[tick].Same(b[tick]))
						{
							firstTick = tick;
							firstPlayer = player;
							break;
						}
					}
				}
				if (firstPlayer >= 0)
				{
					text.Append($"Copy {copy}, player {firstPlayer}, step {firstTick}: {States[copy][firstPlayer][firstTick]} | {other.States[copy][firstPlayer][firstTick]}\n");
				}
			}
			int connectionsDiffering = 0;
			for (int connection = 0; bytes && connection < Math.Max(Sent.Count, other.Sent.Count); connection++)
			{
				if (onlyCopy >= 0 && connection / players != onlyCopy)
				{
					continue;
				}
				if (connection >= Sent.Count || connection >= other.Sent.Count)
				{
					text.Append($"Connections: {Sent.Count} | {other.Sent.Count}\n");
					break;
				}
				List<RecordingTransport.TickBytes> a = Sent[connection], b = other.Sent[connection];
				int differing = 0;
				for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
				{
					differing += a[i].Tick == b[i].Tick && a[i].Hash == b[i].Hash ? 0 : 1;
				}
				for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
				{
					if (i < a.Count && i < b.Count && a[i].Tick == b[i].Tick && a[i].Bytes == b[i].Bytes && a[i].Hash == b[i].Hash)
					{
						continue;
					}
					string Show(List<RecordingTransport.TickBytes> list) => i < list.Count ? $"tick {list[i].Tick}, {list[i].Bytes} B in {list[i].Segments}" : "nothing more";
					if (++connectionsDiffering > 5)
					{
						break;
					}
					text.Append($"Connection {connection}, send {i}: {Show(a)} | {Show(b)}; {differing} of {a.Count} sends differ\n");
					break;
				}
			}
			if (text.Length == 0)
			{
				return null;
			}
			if (connectionsDiffering > 5)
			{
				text.Append($"{connectionsDiffering} connections differ\n");
			}
			int shown = 0;
			for (int i = 0; i < Math.Max(Kept.Count, other.Kept.Count) && shown < 4 && onlyCopy < 0; i++)
			{
				string a = KeptSegment(i), b = other.KeptSegment(i);
				if (a != b)
				{
					shown++;
					text.Append($"Kept segment {i}:\n  {a}\n  {b}\n");
				}
			}
			return text.ToString();
		}

		private string KeptSegment(int i) =>
			i < Kept.Count ? $"connection {Kept[i].Connection}, channel {Kept[i].Channel}: {BitConverter.ToString(Kept[i].Bytes).Replace("-", "")}" : "nothing more";

		/// <summary>A copy's first events, one a line, without the buff ticks that would bury the rest.</summary>
		public string EventList(int copy, int most)
		{
			var text = new StringBuilder();
			foreach ((uint tick, string what) in Events[copy])
			{
				if (most > 0 && !what.StartsWith("bufftick", StringComparison.Ordinal))
				{
					most--;
					text.Append($"\n    [{tick}] {what}");
				}
			}
			return text.ToString();
		}

		public override string ToString()
		{
			long bytes = 0;
			foreach (List<RecordingTransport.TickBytes> connection in Sent)
			{
				foreach (RecordingTransport.TickBytes tick in connection)
				{
					bytes += tick.Bytes;
				}
			}
			var text = new StringBuilder($"{bytes} bytes to {Sent.Count} connections, {AbilitiesAsked.Count} abilities asked for");
			foreach (KeyValuePair<string, int> pair in Counts)
			{
				text.Append($", {pair.Key} {pair.Value}");
			}
			return text.ToString();
		}
	}
}
#endif
