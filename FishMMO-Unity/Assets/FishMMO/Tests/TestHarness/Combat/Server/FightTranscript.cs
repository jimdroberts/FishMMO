#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>What happened in one <see cref="FightReplay"/>, per scene copy and per connection.</summary>
	public sealed class FightTranscript
	{
		/// <summary>One character after one tick: where it stands, what it has, and what it has in the air and on itself.</summary>
		public struct PlayerState
		{
			public uint Tick;
			public Vector3 Position;
			public Quaternion Rotation;
			public float Health, Mana, Stamina;
			public int Seed;
			/// <summary>The ability being cast; 0 for none.</summary>
			public long Cast;
			/// <summary>A hash over its buffs: stacks, timers, ticks and charges of each.</summary>
			public ulong Buffs;
			/// <summary>A hash over its ability objects: where each is, its hits and its life left.</summary>
			public ulong Objects;

			/// <summary>
			/// Bit for bit, not nearly equal. With <paramref name="within"/>, the pose may be off by that, and where its ability
			/// objects are is left to the events that tell of them: a hash is the same or it is not.
			/// </summary>
			public bool Same(in PlayerState other, float within = 0f) =>
				Tick == other.Tick && SameBody(other) && (within > 0f ? NearPlace(other, within) && Seed == other.Seed && Cast == other.Cast : SamePlace(other) && SameWork(other));

			private bool NearPlace(in PlayerState other, float within) =>
				(Position - other.Position).magnitude <= within &&
				new Vector4(Rotation.x - other.Rotation.x, Rotation.y - other.Rotation.y, Rotation.z - other.Rotation.z, Rotation.w - other.Rotation.w).magnitude <= NearTurn;

			/// <summary>About half a degree: a monster that turns in steps may take one a tick sooner for a difference in the last digit.</summary>
			private const float NearTurn = 0.005f;

			private bool SamePlace(in PlayerState other) =>
				Position.x.Equals(other.Position.x) && Position.y.Equals(other.Position.y) && Position.z.Equals(other.Position.z) &&
				Rotation.x.Equals(other.Rotation.x) && Rotation.y.Equals(other.Rotation.y) && Rotation.z.Equals(other.Rotation.z) && Rotation.w.Equals(other.Rotation.w);

			private bool SameBody(in PlayerState other) =>
				Health.Equals(other.Health) && Mana.Equals(other.Mana) && Stamina.Equals(other.Stamina) && Buffs == other.Buffs;

			private bool SameWork(in PlayerState other) => Seed == other.Seed && Cast == other.Cast && Objects == other.Objects;

			/// <summary>Which parts of it are not the same.</summary>
			internal string DifferingParts(in PlayerState other)
			{
				var parts = new List<string>();
				void Part(bool same, string name)
				{
					if (!same)
					{
						parts.Add(name);
					}
				}
				Part(Tick == other.Tick, "presence");
				Part(SamePlace(other), "pose");
				Part(Health.Equals(other.Health), "health");
				Part(Mana.Equals(other.Mana), "mana");
				Part(Stamina.Equals(other.Stamina), "stamina");
				Part(Seed == other.Seed, "random seed");
				Part(Cast == other.Cast, "cast");
				Part(Buffs == other.Buffs, "buffs");
				Part(Objects == other.Objects, "ability objects");
				return string.Join(", ", parts);
			}

			public override string ToString() =>
				$"({Position.x:R}, {Position.y:R}, {Position.z:R}) turned ({Rotation.y:R}, {Rotation.w:R}), health {Health:R}, mana {Mana:R}, stamina {Stamina:R}, seed {Seed}, cast {Cast}, buffs {Buffs:X}, objects {Objects:X}";
		}

		/// <summary>Something that happened: when, to whom (a place in <see cref="States"/>, -1 for nobody) and what.</summary>
		public struct Record
		{
			public uint Tick;
			public int Player;
			public string Kind;
			public string Text;

			/// <summary>The same to the letter; with <paramref name="within"/>, coordinates in it may be off by that.</summary>
			public bool Same(in Record other, float within = 0f) =>
				Tick == other.Tick && Player == other.Player && Kind == other.Kind && (Text == other.Text || (within > 0f && NearText(Text, other.Text, within)));

			private static readonly Regex Coordinate = new Regex(@"(?<=[(, ])-?\d+(\.\d+)?(E[+-]?\d+)?(?=[,)])");

			private static bool NearText(string mine, string theirs, float within)
			{
				MatchCollection a = Coordinate.Matches(mine), b = Coordinate.Matches(theirs);
				if (a.Count != b.Count || Coordinate.Replace(mine, "#") != Coordinate.Replace(theirs, "#"))
				{
					return false;
				}
				for (int i = 0; i < a.Count; i++)
				{
					if (Math.Abs(float.Parse(a[i].Value, CultureInfo.InvariantCulture) - float.Parse(b[i].Value, CultureInfo.InvariantCulture)) > within)
					{
						return false;
					}
				}
				return true;
			}

			public override string ToString() => $"[{Tick}] {Kind} {Text}";
		}

		/// <summary>Each copy's events in order.</summary>
		public readonly List<Record>[] Events;
		/// <summary>[copy][player, then monster, then who came later][tick since it came].</summary>
		public readonly List<PlayerState>[][] States;
		/// <summary>
		/// How often each kind of event happened, over all copies; and, within a drill, how often in that drill under
		/// "drill/kind" (<see cref="BeginScope"/>).
		/// </summary>
		public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
		public readonly HashSet<string> AbilitiesAsked = new HashSet<string>();
		/// <summary>Motor steps the job workers took. Not part of the comparison.</summary>
		public long WorkerSteps;
		/// <summary>Flushes whose packets were compressed on the job workers. Not part of the comparison.</summary>
		public long PreparedFlushes;
		public List<List<RecordingTransport.TickBytes>> Sent;
		public List<(int Connection, byte Channel, byte[] Bytes)> Kept;
		/// <summary>Whose each connection is: the copy it joined and its place there.</summary>
		public readonly List<(int Copy, int Player)> Connections = new List<(int, int)>();

		private readonly int players, npcs;
		private readonly string[] scopes;

		/// <param name="laterPerCopy">The most characters that can join a copy after the fight began, besides those that take an old place.</param>
		public FightTranscript(int copies, int playersPerCopy, int npcsPerCopy = 0, int laterPerCopy = 0)
		{
			players = playersPerCopy;
			npcs = npcsPerCopy;
			scopes = new string[copies];
			Events = new List<Record>[copies];
			States = new List<PlayerState>[copies][];
			for (int copy = 0; copy < copies; copy++)
			{
				Events[copy] = new List<Record>();
				States[copy] = new List<PlayerState>[playersPerCopy + npcsPerCopy + laterPerCopy];
				for (int player = 0; player < States[copy].Length; player++)
				{
					States[copy][player] = new List<PlayerState>();
				}
			}
		}

		/// <summary>From now on the copy's events are counted for this drill too; null for none.</summary>
		internal void BeginScope(int copy, string scope) => scopes[copy] = scope;

		internal void Asked(int copy, uint tick, int player, string ability)
		{
			AbilitiesAsked.Add(ability);
			Event(copy, tick, player, "ask", $"{copy}.{player} {ability}");
		}

		internal void Event(int copy, uint tick, int player, string kind, string text)
		{
			// Copies may be stepped side by side: each has its own list, and all share the counts.
			Amount(copy, player, kind, 1);
			Events[copy].Add(new Record { Tick = tick, Player = player, Kind = kind, Text = text });
		}

		/// <summary>Counts without an event of its own.</summary>
		internal void Amount(int copy, int player, string kind, int amount)
		{
			lock (Counts)
			{
				Add(kind, amount);
				// Of those who came later a drill knows nothing.
				if (scopes[copy] != null && player < players)
				{
					Add(scopes[copy] + "/" + kind, amount);
				}
			}
		}

		private void Add(string key, int amount)
		{
			Counts.TryGetValue(key, out int count);
			Counts[key] = count + amount;
		}

		internal void State(int copy, int player, in PlayerState state) => States[copy][player].Add(state);

		public int Count(string kind) => Counts.TryGetValue(kind, out int count) ? count : 0;

		private string Who(int player) =>
			player < 0 ? "nobody" : player < players ? $"player {player}" : player < players + npcs ? $"monster {player - players}" : $"player {player} (came later)";

		// ── The comparison ──────────────────────────────────────────────────────────

		private struct Difference
		{
			public uint Tick;
			/// <summary>What happened before what it left behind, and that before what was sent about it.</summary>
			public int Order;
			public int Copy, Player;
			public string Kind, Mine, Theirs;
		}

		private const int RecordsBefore = 8, RecordsAfter = 4, OtherDifferences = 8;

		/// <summary>
		/// The earliest difference from <paramref name="other"/> (tick, copy, player and kind of record), the records round it
		/// and the next few places that differ; null when the two are the same.
		/// </summary>
		/// <param name="onlyCopy">When set, that copy and its connections alone; the other fight may have had more copies.</param>
		/// <param name="bytes">False compares what happened and not what was sent.</param>
		/// <param name="within">How far off a place may be, metres, and a turn then by half a degree; 0 for not a bit.</param>
		public string FirstDifference(FightTranscript other, int onlyCopy = -1, bool bytes = true, float within = 0f)
		{
			if (onlyCopy < 0 && Events.Length != other.Events.Length)
			{
				return $"{Events.Length} copies | {other.Events.Length}";
			}
			var found = new List<Difference>();
			for (int copy = 0; copy < Events.Length; copy++)
			{
				if (onlyCopy >= 0 && copy != onlyCopy)
				{
					continue;
				}
				CompareEvents(other, copy, found, within);
				CompareStates(other, copy, found, within);
				if (bytes)
				{
					CompareBytes(other, copy, found);
				}
			}
			if (found.Count == 0)
			{
				return null;
			}
			found.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : a.Order != b.Order ? a.Order.CompareTo(b.Order) :
				a.Copy != b.Copy ? a.Copy.CompareTo(b.Copy) : a.Player.CompareTo(b.Player));
			var text = new StringBuilder("First difference: ");
			Describe(text, found[0]);
			Around(text, other, found[0], within);
			for (int i = 1; i < found.Count && i <= OtherDifferences; i++)
			{
				text.Append("Also: ");
				Describe(text, found[i]);
			}
			if (found.Count > OtherDifferences + 1)
			{
				text.Append($"{found.Count} lists of records differ in all.\n");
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

		private void Describe(StringBuilder text, in Difference difference) =>
			text.Append($"tick {difference.Tick}, copy {difference.Copy}, {Who(difference.Player)}, {difference.Kind}: {difference.Mine} | {difference.Theirs}\n");

		private void CompareEvents(FightTranscript other, int copy, List<Difference> found, float within)
		{
			List<Record> mine = Events[copy], theirs = other.Events[copy];
			for (int i = 0; i < Math.Max(mine.Count, theirs.Count); i++)
			{
				bool here = i < mine.Count, there = i < theirs.Count;
				if (here && there && mine[i].Same(theirs[i], within))
				{
					continue;
				}
				// Named after the earlier of the two: the other fight had not come to it, or never did.
				Record first = !there || (here && mine[i].Tick <= theirs[i].Tick) ? mine[i] : theirs[i];
				found.Add(new Difference
				{
					Tick = first.Tick,
					Order = 0,
					Copy = copy,
					Player = first.Player,
					Kind = first.Kind,
					Mine = here ? mine[i].ToString() : "nothing more",
					Theirs = there ? theirs[i].ToString() : "nothing more",
				});
				return;
			}
		}

		private void CompareStates(FightTranscript other, int copy, List<Difference> found, float within)
		{
			for (int player = 0; player < Math.Max(States[copy].Length, other.States[copy].Length); player++)
			{
				List<PlayerState> mine = player < States[copy].Length ? States[copy][player] : null;
				List<PlayerState> theirs = player < other.States[copy].Length ? other.States[copy][player] : null;
				int mineCount = mine?.Count ?? 0, theirsCount = theirs?.Count ?? 0;
				for (int i = 0; i < Math.Max(mineCount, theirsCount); i++)
				{
					bool here = i < mineCount, there = i < theirsCount;
					if (here && there && mine[i].Same(theirs[i], within))
					{
						continue;
					}
					found.Add(new Difference
					{
						Tick = here && there ? Math.Min(mine[i].Tick, theirs[i].Tick) : here ? mine[i].Tick : theirs[i].Tick,
						Order = 1,
						Copy = copy,
						Player = player,
						Kind = here && there ? mine[i].DifferingParts(theirs[i]) : "presence",
						Mine = here ? mine[i].ToString() : "not there",
						Theirs = there ? theirs[i].ToString() : "not there",
					});
					break;
				}
			}
		}

		/// <summary>The connections that joined a copy, in the order they did.</summary>
		private List<int> ConnectionsOf(int copy)
		{
			var found = new List<int>();
			for (int connection = 0; connection < Connections.Count; connection++)
			{
				if (Connections[connection].Copy == copy)
				{
					found.Add(connection);
				}
			}
			return found;
		}

		private void CompareBytes(FightTranscript other, int copy, List<Difference> found)
		{
			List<int> mine = ConnectionsOf(copy), theirs = other.ConnectionsOf(copy);
			for (int pair = 0; pair < Math.Min(mine.Count, theirs.Count); pair++)
			{
				List<RecordingTransport.TickBytes> a = Sent[mine[pair]], b = other.Sent[theirs[pair]];
				int differing = 0, first = -1;
				for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
				{
					if (i < a.Count && i < b.Count && a[i].Tick == b[i].Tick && a[i].Bytes == b[i].Bytes && a[i].Hash == b[i].Hash)
					{
						continue;
					}
					first = first < 0 ? i : first;
					differing++;
				}
				if (first < 0)
				{
					continue;
				}
				string Show(List<RecordingTransport.TickBytes> list) =>
					first < list.Count ? $"tick {list[first].Tick}, {list[first].Bytes} B in {list[first].Segments}, hash {list[first].Hash:X}" : "nothing more";
				found.Add(new Difference
				{
					Tick = Math.Min(first < a.Count ? a[first].Tick : uint.MaxValue, first < b.Count ? b[first].Tick : uint.MaxValue),
					Order = 2,
					Copy = copy,
					Player = Connections[mine[pair]].Player,
					Kind = $"bytes sent to it (connection {mine[pair]}, {differing} of {a.Count} sends differ)",
					Mine = Show(a),
					Theirs = Show(b),
				});
			}
			// A connection only one of them has shows as a player only one of them has.
		}

		/// <summary>The events of the copy round a difference: the last ones before it, and how each fight went on.</summary>
		private void Around(StringBuilder text, FightTranscript other, in Difference difference, float within)
		{
			List<Record> mine = Events[difference.Copy], theirs = other.Events[difference.Copy];
			int at = 0;
			while (at < mine.Count && at < theirs.Count && mine[at].Same(theirs[at], within) && mine[at].Tick <= difference.Tick)
			{
				at++;
			}
			text.Append("  Before it:");
			for (int i = Math.Max(0, at - RecordsBefore); i < at; i++)
			{
				text.Append($"\n    {mine[i]}");
			}
			void After(string name, List<Record> list)
			{
				text.Append($"\n  After it, {name}:");
				for (int i = at; i < Math.Min(list.Count, at + RecordsAfter); i++)
				{
					text.Append($"\n    {list[i]}");
				}
			}
			After("in the first fight", mine);
			After("in the second", theirs);
			text.Append('\n');
		}

		private string KeptSegment(int i) =>
			i < Kept.Count ? $"connection {Kept[i].Connection}, channel {Kept[i].Channel}: {BitConverter.ToString(Kept[i].Bytes).Replace("-", "")}" : "nothing more";

		/// <summary>A copy's first events, one a line, without the buff ticks that would bury the rest.</summary>
		public string EventList(int copy, int most)
		{
			var text = new StringBuilder();
			foreach (Record record in Events[copy])
			{
				if (most > 0 && record.Kind != "buff tick")
				{
					most--;
					text.Append($"\n    {record}");
				}
			}
			return text.ToString();
		}

		/// <summary>The events of one drill in one copy, one a line: what a drill that did not do its part is judged by.</summary>
		public string DrillList(int copy, string drill)
		{
			var text = new StringBuilder();
			bool inside = false;
			foreach (Record record in Events[copy])
			{
				if (record.Kind == "drill")
				{
					inside = record.Text == drill;
				}
				if (inside)
				{
					text.Append($"\n    {record}");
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
				if (pair.Key.IndexOf('/') < 0)
				{
					text.Append($", {pair.Key} {pair.Value}");
				}
			}
			return text.ToString();
		}
	}
}
#endif
