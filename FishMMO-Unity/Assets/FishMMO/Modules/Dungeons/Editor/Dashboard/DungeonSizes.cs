#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Somebody a dungeon has to have room for.</summary>
	public readonly struct DungeonGuest
	{
		public readonly string Name;
		/// <summary>Metres: the tallest of its kind, and how wide that one is.</summary>
		public readonly float Height, Width;

		public DungeonGuest(string name, float height, float width = 0f)
		{
			Name = name;
			Height = height;
			Width = DungeonScale.WidthOf(height, width);
		}

		public bool Known => Height > 0f;

		public string Words => $"{Name}, {DungeonSizes.Metres(Height)} m";
	}

	/// <summary>For whom a dungeon is made: its size, what that means in plain words, and who does not fit.</summary>
	public static class DungeonSizes
	{
		/// <summary>How tall the figure is that stands for a player, metres.</summary>
		public const float Player = 1.8f;
		/// <summary>A run to the boss of so many minutes is long, before any fight.</summary>
		public const float LongWalk = 4f;
		/// <summary>What "Shorten the walk" aims for, minutes.</summary>
		public const float GoodWalk = 3f;

		/// <summary>Everybody up to this tall walks through a dungeon of the usual size, metres.</summary>
		public static readonly float Usual = Mathf.Floor(DungeonScale.Tallest(1f) * 10f) / 10f;

		public static string Metres(float metres) => metres.ToString("0.#", CultureInfo.InvariantCulture);

		/// <summary>
		/// One of a race, by its height at its tallest. People are a little under half as wide as they are tall; a dragon is as
		/// wide as it is tall.
		/// </summary>
		public static DungeonGuest Of(string name, string category, float bodyHeight, float tallest)
		{
			float height = bodyHeight * Mathf.Max(1f, tallest);
			bool dragon = string.Equals(category, "Draconic", StringComparison.OrdinalIgnoreCase) || (name ?? string.Empty).EndsWith("Wyrm", StringComparison.OrdinalIgnoreCase);
			return new DungeonGuest(name, height, dragon ? height : 0f);
		}

		/// <summary>The one that needs the most room; not <see cref="DungeonGuest.Known"/> when there is none.</summary>
		public static DungeonGuest Biggest(IEnumerable<DungeonGuest> guests)
		{
			var biggest = default(DungeonGuest);
			foreach (DungeonGuest guest in guests)
			{
				if (!biggest.Known || Needs(guest) > Needs(biggest) || Needs(guest) == Needs(biggest) && guest.Height > biggest.Height)
				{
					biggest = guest;
				}
			}
			return biggest;
		}

		private static float Needs(DungeonGuest guest) => DungeonScale.For(guest.Height, guest.Width);

		/// <summary>Makes a dungeon so that somebody can walk everywhere in it; somebody of no size brings the usual one back.</summary>
		public static void Fit(DungeonSettings settings, DungeonGuest guest)
		{
			bool big = guest.Known && Needs(guest) > DungeonScale.Least;
			settings.Fits = big ? Up(guest.Height, DungeonScale.TallestFit) : 0f;
			// Said only when it is the width that counts: the height says the rest.
			settings.FitsWide = big && Needs(guest) > DungeonScale.For(settings.Fits) ? Up(guest.Width, DungeonScale.WidestFit) : 0f;
		}

		/// <summary>Makes the boss's room large enough for it, when it is larger than the doors are.</summary>
		public static void FitBoss(DungeonSettings settings, DungeonGuest boss)
		{
			// Its room is worked out from a height alone, so a wide one counts as one as tall as is usual for that width.
			float height = Mathf.Max(boss.Height, boss.Width / DungeonScale.WidthOf(1f));
			settings.BossFits = boss.Known && Needs(boss) > DungeonScale.Of(settings) ? Up(height, DungeonScale.TallestBoss) : 0f;
		}

		/// <summary>Whether a dungeon is made for somebody of this size: it has room wherever it goes. One it is not made for may still find a room that holds it.</summary>
		public static bool IsFor(DungeonSettings settings, DungeonGuest guest) => !guest.Known || Needs(guest) <= DungeonScale.Of(settings);

		/// <summary>The same for a boss, which only has to have its own room.</summary>
		public static bool IsForBoss(DungeonSettings settings, DungeonGuest boss)
			=> IsFor(settings, boss) || Mathf.Max(boss.Height, boss.Width / DungeonScale.WidthOf(1f)) <= settings.BossFits;

		/// <summary>"Made for everybody up to 5 m. The boss's room holds one of 12 m."</summary>
		public static string ForWhom(DungeonSettings settings)
			=> $"Made for everybody up to {Metres(Mathf.Max(Usual, settings.Fits))} m" + (settings.FitsWide > 0f ? $" and {Metres(settings.FitsWide)} m wide." : ".")
				+ (settings.BossFits > 0f ? $" The boss's room holds one of {Metres(settings.BossFits)} m." : string.Empty);

		/// <summary>Makes it for those who live there.</summary>
		public static void FitAll(DungeonSettings settings, IEnumerable<DungeonGuest> living, DungeonGuest boss)
		{
			Fit(settings, Biggest(living));
			FitBoss(settings, boss);
		}

		private static float Up(float metres, float most) => Mathf.Min(most, Mathf.Ceil(metres * 10f - 0.01f) / 10f);

		/// <summary>Whether it is made for anybody but those of the usual size.</summary>
		public static bool IsResized(DungeonSettings settings) => settings.Fits > 0f || settings.FitsWide > 0f || settings.BossFits > 0f;

		// ── In words ──────────────────────────────────────────────────

		/// <summary>"Doors 7.2 m high. Built 2.4 times the usual size. About 6 minutes from the entrance to the boss."</summary>
		/// <param name="pace">Of the dungeon as it is laid now; of no length when there is none.</param>
		public static string Words(DungeonSettings settings, DungeonPace pace)
		{
			float scale = DungeonScale.Of(settings);
			string doors = $"Doors {Metres((DungeonMesher.DoorSpring + DungeonMesher.DoorRise) * scale)} m high. ";
			string built = scale > DungeonScale.Least ? $"Built {scale.ToString("0.##", CultureInfo.InvariantCulture)} times the usual size." : "Built at the usual size.";
			return doors + built + (pace.Metres > 0f ? $" About {MinutesWords(pace.Minutes)} from the entrance to the boss, running." : string.Empty);
		}

		private static string MinutesWords(float minutes)
		{
			int whole = Mathf.RoundToInt(minutes);
			return whole <= 1 ? minutes < 0.75f ? "half a minute" : "a minute" : whole + " minutes";
		}

		public static bool IsLong(DungeonPace pace) => pace.Minutes >= LongWalk;

		/// <summary>Who cannot go where it should in a dungeon as it is laid, a sentence each.</summary>
		/// <param name="wrong">Whether the sentence is about somebody who has no room at all.</param>
		public static List<(string words, bool wrong)> Problems(DungeonPlan plan, IEnumerable<DungeonGuest> living, DungeonGuest boss)
		{
			var words = new List<(string, bool)>();
			float scale = DungeonScale.Of(plan.Settings);
			var said = new List<string>();
			foreach (DungeonGuest guest in living)
			{
				if (!guest.Known || said.Contains(guest.Name) || Needs(guest) <= scale)
				{
					continue;
				}
				said.Add(guest.Name);
				int rooms = 0, holds = 0;
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.IsRoom && (space.Role == RoomRole.Normal || space.Role == RoomRole.MiniBoss))
					{
						rooms++;
						holds += DungeonBodies.Fits(plan, space, guest.Height, guest.Width, scale, out _) ? 1 : 0;
					}
				}
				words.Add(holds == 0 ? ($"{guest.Words}: does not fit. No room here is high and wide enough for one.", true)
					: holds < rooms ? ($"{guest.Words}: stays in its room, the doors are too small for it, and only {holds} of the {rooms} rooms can hold one.", false)
					: ($"{guest.Words}: stays in its room, the doors are too small for it.", false));
			}
			if (boss.Known && plan.BossSpace >= 0)
			{
				switch (DungeonBodies.Check(plan, plan.Spaces[plan.BossSpace], boss.Height, boss.Width, scale))
				{
					case DungeonStay.TooBig:
						words.Add(($"{boss.Words}: does not fit the boss's room.", true));
						break;
					case DungeonStay.KeptIn:
						words.Add(($"{boss.Words}: stays in the boss's room, the doors are too small for it.", false));
						break;
				}
			}
			return words;
		}
	}
}
#endif
