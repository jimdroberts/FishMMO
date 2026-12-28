using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How the way to the boss lies on the ground.</summary>
	public enum FlowPath : byte
	{
		/// <summary>Wherever there is room, close to what is there.</summary>
		Free,
		/// <summary>Round one great room in the middle.</summary>
		Round,
		/// <summary>In from the edge, round and round, to the middle.</summary>
		Winding,
		/// <summary>On and on from one end to the other.</summary>
		Along,
		/// <summary>On and under one another.</summary>
		Stacked,
	}

	/// <summary>What an extra way in a stretch is.</summary>
	public enum FlowArcKind : byte
	{
		/// <summary>A second way between two rooms.</summary>
		Loop,
		/// <summary>A way back that opens from its far end.</summary>
		Home,
		/// <summary>A shorter way through a room somebody strong or something nasty holds.</summary>
		Guarded,
		/// <summary>A chest off the way, with a door of its own back to it: no walk back.</summary>
		Chest,
		/// <summary>A second way through one or two quiet rooms.</summary>
		Long,
	}

	/// <summary>An extra way in a stretch, from one of its rooms to another.</summary>
	public readonly struct FlowArc
	{
		public readonly FlowArcKind Kind;
		/// <summary>Which rooms, as hundredths of the stretch: 0 is the one it is entered from, 100 the one its key or the boss is in.</summary>
		public readonly int From, To;

		public FlowArc(FlowArcKind kind, int from, int to)
		{
			Kind = kind;
			From = from;
			To = to;
		}
	}

	/// <summary>One stretch of a dungeon, from a lock to the next key or to the boss, and the ways in it besides the one straight on.</summary>
	public sealed class FlowStretch
	{
		public readonly string Name;
		/// <summary>The fewest rooms it makes sense with, the one it is entered from left out.</summary>
		public readonly int Least;
		/// <summary>Two keys to be fetched in any order, each at the end of a branch of its own.</summary>
		public readonly bool Branches;
		public readonly FlowArc[] Arcs;

		public FlowStretch(string name, int least, bool branches, params FlowArc[] arcs)
		{
			Name = name;
			Least = least;
			Branches = branches;
			Arcs = arcs;
		}
	}

	/// <summary>
	/// How a dungeon hangs together: which stretches it is made of and how its way lies on the ground. Which rooms there are and
	/// how many comes from the settings, so one flow does for a small dungeon and for a large one.
	/// </summary>
	public sealed class DungeonFlow
	{
		public readonly string Name;
		public readonly DungeonStyle[] Styles;
		public readonly FlowPath Path;
		/// <summary>How many of a hundred rooms stand wall to wall with the one before, with only a doorway between.</summary>
		public readonly int Joined;
		/// <summary>The stretches it can be made of; which of them, the seed says.</summary>
		public readonly string[] Stretches;

		private DungeonFlow(string name, FlowPath path, int joined, DungeonStyle[] styles, params string[] stretches)
		{
			Name = name;
			Path = path;
			Joined = joined;
			Styles = styles;
			Stretches = stretches;
		}

		/// <summary>The ways a stretch can be laid. A stretch too short for all of them is a plain one.</summary>
		private static readonly FlowStretch[] stretches =
		{
			// The door is seen first; its key is further on, and the way back from the key comes out beside the door.
			new FlowStretch("round", 3, false, new FlowArc(FlowArcKind.Home, 100, 0)),
			new FlowStretch("ring", 3, false, new FlowArc(FlowArcKind.Loop, 100, 0)),
			// A door in the great room, and two keys to it in two directions.
			new FlowStretch("branches", 4, true, new FlowArc(FlowArcKind.Loop, 0, 50)),
			// Past somebody strong, or the long way round.
			new FlowStretch("choice", 3, false, new FlowArc(FlowArcKind.Guarded, 0, 70), new FlowArc(FlowArcKind.Home, 100, 0)),
			new FlowStretch("chest", 3, false, new FlowArc(FlowArcKind.Chest, 70, 20), new FlowArc(FlowArcKind.Loop, 100, 30)),
			// Two halves, with one way between them besides the one round the end.
			new FlowStretch("halves", 5, false, new FlowArc(FlowArcKind.Long, 20, 80), new FlowArc(FlowArcKind.Home, 100, 0)),
			new FlowStretch("plain", 1, false),
		};

		private static readonly DungeonFlow[] all =
		{
			new DungeonFlow("Cellars", FlowPath.Stacked, 85, new[] { DungeonStyle.Undercroft }, "ring", "round", "chest"),
			new DungeonFlow("Family vaults", FlowPath.Free, 80, new[] { DungeonStyle.Undercroft, DungeonStyle.Court }, "chest", "halves", "ring"),
			new DungeonFlow("Under the crypt", FlowPath.Round, 80, new[] { DungeonStyle.Undercroft, DungeonStyle.Vault }, "branches", "round"),
			new DungeonFlow("Procession", FlowPath.Winding, 80, new[] { DungeonStyle.Monument }, "round", "choice"),
			new DungeonFlow("Tomb of many doors", FlowPath.Winding, 85, new[] { DungeonStyle.Monument, DungeonStyle.Vault }, "branches", "chest", "round"),
			new DungeonFlow("Axis", FlowPath.Along, 85, new[] { DungeonStyle.Monument, DungeonStyle.Court }, "halves", "choice"),
			new DungeonFlow("Well", FlowPath.Round, 85, new[] { DungeonStyle.Shaft }, "branches", "round", "ring"),
			new DungeonFlow("Cliff town", FlowPath.Stacked, 80, new[] { DungeonStyle.Shaft, DungeonStyle.Fortress }, "round", "halves", "choice"),
			new DungeonFlow("Hollow hill", FlowPath.Free, 70, new[] { DungeonStyle.Cavern }, "ring", "chest", "halves"),
			new DungeonFlow("Deep cave", FlowPath.Along, 65, new[] { DungeonStyle.Cavern, DungeonStyle.Rift, DungeonStyle.Drowned }, "choice", "ring", "round"),
			new DungeonFlow("Long tube", FlowPath.Along, 60, new[] { DungeonStyle.Rift }, "choice", "chest"),
			new DungeonFlow("Down the shelf", FlowPath.Along, 75, new[] { DungeonStyle.Drowned }, "round", "halves"),
			new DungeonFlow("Sunk halls", FlowPath.Round, 80, new[] { DungeonStyle.Drowned }, "ring", "branches"),
			new DungeonFlow("Wards", FlowPath.Winding, 85, new[] { DungeonStyle.Fortress }, "round", "choice", "branches"),
			new DungeonFlow("Keep", FlowPath.Round, 85, new[] { DungeonStyle.Fortress, DungeonStyle.Court }, "ring", "round", "halves"),
			new DungeonFlow("Galleries", FlowPath.Along, 70, new[] { DungeonStyle.Works }, "choice", "ring", "round"),
			new DungeonFlow("Round the machine", FlowPath.Round, 75, new[] { DungeonStyle.Works }, "branches", "choice"),
			new DungeonFlow("Spokes", FlowPath.Round, 85, new[] { DungeonStyle.Vault }, "branches", "ring", "chest"),
		};

		/// <summary>Every flow there is, always in the same order.</summary>
		public static IReadOnlyList<DungeonFlow> All => all;

		/// <summary>The flows of a style; all of them for any style.</summary>
		public static List<DungeonFlow> For(DungeonStyle style)
		{
			var flows = new List<DungeonFlow>();
			foreach (DungeonFlow flow in all)
			{
				if (style == DungeonStyle.Any || System.Array.IndexOf(flow.Styles, style) >= 0)
				{
					flows.Add(flow);
				}
			}
			return flows;
		}

		/// <summary>The stretch of that name.</summary>
		public static FlowStretch Stretch(string name)
		{
			foreach (FlowStretch stretch in stretches)
			{
				if (stretch.Name == name)
				{
					return stretch;
				}
			}
			throw new System.ArgumentException($"There is no stretch named {name}.");
		}
	}
}
