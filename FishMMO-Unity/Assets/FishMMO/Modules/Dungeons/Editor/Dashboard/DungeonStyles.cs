#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How the rooms of a dungeon are laid out, as the page says it: a name, a line about it and a small drawn plan for each style.</summary>
	public static class DungeonStyles
	{
		/// <summary>Every style in the order the page shows them, without <see cref="DungeonStyle.Any"/>.</summary>
		public static readonly IReadOnlyList<DungeonStyle> All = new[]
		{
			DungeonStyle.Undercroft, DungeonStyle.Monument, DungeonStyle.Shaft, DungeonStyle.Cavern, DungeonStyle.Rift,
			DungeonStyle.Drowned, DungeonStyle.Fortress, DungeonStyle.Court, DungeonStyle.Works, DungeonStyle.Vault,
		};

		public static string Name(DungeonStyle style) => style == DungeonStyle.Any ? "Any kind" : style.ToString();

		/// <summary>What it is like, short enough for a tile.</summary>
		public static string Words(DungeonStyle style)
		{
			switch (style)
			{
				case DungeonStyle.Undercroft: return "Crypts and cellars, close together";
				case DungeonStyle.Monument: return "Steps and chambers on an axis";
				case DungeonStyle.Shaft: return "All round one deep room";
				case DungeonStyle.Cavern: return "Hollows, ledges, chasms";
				case DungeonStyle.Rift: return "Long and bent, bridges across";
				case DungeonStyle.Drowned: return "Tiers down to a deep pool";
				case DungeonStyle.Fortress: return "Wards within wards, wall walks";
				case DungeonStyle.Court: return "Courtyards and colonnades";
				case DungeonStyle.Works: return "Galleries and bridges over pits";
				case DungeonStyle.Vault: return "Round rooms on spokes";
				default: return "Every kind of room that suits";
			}
		}

		/// <summary>The same in a full sentence, for whoever points at it.</summary>
		public static string About(DungeonStyle style)
		{
			switch (style)
			{
				case DungeonStyle.Undercroft: return "Small chambers close together, on and under one another: ribs, niches and low vaults that open on one tall crypt.";
				case DungeonStyle.Monument: return "An axis, symmetry and steps, chambers one inside another. The way winds round what it seems to lead to.";
				case DungeonStyle.Shaft: return "One deep room everything opens onto, crossed again at every level.";
				case DungeonStyle.Cavern: return "Hollows, ledges, squeezes and chasms. No right angles, and landmarks to find the way by.";
				case DungeonStyle.Rift: return "Long, bent and narrow, then suddenly wide, with bridges across and a floor far below.";
				case DungeonStyle.Drowned: return "Tiers down to a deep floor, pools, domes and wrecked halls.";
				case DungeonStyle.Fortress: return "Wards within wards, gates, murder holes, and wall walks above the way in.";
				case DungeonStyle.Court: return "Courtyards, colonnades and broken corners open to the sky.";
				case DungeonStyle.Works: return "Galleries over pits, bridges and sluices, and one great machine hall.";
				case DungeonStyle.Vault: return "Round rooms on spokes behind heavy doors, with a ring corridor round the core.";
				default: return "Whatever suits the place: rooms of every style may come.";
			}
		}

		private static readonly Dictionary<DungeonStyle, RoomDraft> plans = new Dictionary<DungeonStyle, RoomDraft>();

		/// <summary>A small plan of what it is like, to be drawn as a room is.</summary>
		public static RoomDraft Plan(DungeonStyle style)
		{
			if (!plans.TryGetValue(style, out RoomDraft plan))
			{
				plans.Add(style, plan = RoomDraft.Read("level 0\n" + Drawn(style)));
			}
			return plan;
		}

		private static string Drawn(DungeonStyle style)
		{
			switch (style)
			{
				case DungeonStyle.Undercroft:
					return "...  ... ...\n........ ...\n...  ... .\n .  /1111\\..\n... 122221\n....122221 .\n... \\1111/..\n .   .    ..\npier 6,4 8,4 6,6 8,6";
				case DungeonStyle.Monument:
					return "   /111\\\n   12221\n/...n.n...\\\n..11111111.\n..1222221..\n..11111111.\n\\....n..../\n    ...\n    ...\npier 4,7 7,7";
				case DungeonStyle.Shaft:
					return "...  2  ...\n..xoo2oox..\n  o:::::o\n  o:::::o\n111:_____333\n  o:::::o\n  o:::::o\n..xoo.oox..\n...  .  ...";
				case DungeonStyle.Cavern:
					return " oo..oo\n o....o   oo\n...1111..oo\no.11222....\nx..122 ...\n  ... :: ..o\n oo....:..ox\n o...oo ...\n  ooo";
				case DungeonStyle.Rift:
					return "...\n/:.\\\n ::..\n  ::_..\n   ::..\\\n   /::...../\n   ..:::::..\n    \\..:::::\n        ...\\";
				case DungeonStyle.Drowned:
					return "222222222222\n2111111111 2\n21........12\n21.~~~~~~.12\n21.~~~~~~.12\n21.~~~~~~.1\n21........12\n211111 11112\n22222   2222";
				case DungeonStyle.Fortress:
					return "111111111111\n1..........1\n1. /1111\\ .1\n1. 1....1 .1\n1. 1.22.n..1\n1. 1....1 .1\n1. \\1111/ .1\n1..........1\n11111..11111";
				case DungeonStyle.Court:
					return "...........\n.1111111111.\n.1........1.\n.1..~~~~..1.\n.s..~~~~..1.\n.1..~~~~...\n.1........\n.1111111  .\n...........\npier 3,3 5,3 7,3 9,3 3,6 5,6 7,6 9,6";
				case DungeonStyle.Works:
					return "............\n.::::..::::.\n.::::..::::.\n............\n.::::..::::.\n.::::..::::.\n............\n    ....\n    .!!.";
				case DungeonStyle.Vault:
					return "oo  ....  oo\noo...  ...oo\n  . xoox .\n... o22o ...\n. ..222n.. .\n... o22o ...\n  . xoox .\noo...  ...oo\noo  ....  oo";
				default:
					return "....  oooo\n....  o..o\n.... .o..o\n..... oooo\n  .\n/...\\  1111\n......n1221\n\\.../  1111";
			}
		}
	}
}
#endif
