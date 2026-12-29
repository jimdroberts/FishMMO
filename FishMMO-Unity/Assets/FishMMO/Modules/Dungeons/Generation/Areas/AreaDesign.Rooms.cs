using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The rooms of bosses and champions look like a great area of their land: the same landmark behind the one who waits there,
	// the same things on the walls and under the roof, the same light and air. Only what one would stumble over in a fight is
	// left out, and there is always a floor.
	public sealed partial class AreaDesign
	{
		private AreaDesign room;

		/// <summary>Whether it is what a room of a boss or a champion looks like, not a great area.</summary>
		public bool IsRoom { get; private set; }

		private AreaBelow? after;

		/// <summary>What the land has under it: of a room, whose own floor is ground, what lies at the bottom of the area it is after.</summary>
		public AreaBelow Under => after ?? Below;

		/// <summary>The look of a room after this design.</summary>
		public AreaDesign Room => IsRoom ? this : room ??= OfRoom();

		/// <summary>What a space of a plan looks like: its own design for a great area, one of its land for the room of a boss or a champion, or null.</summary>
		public static AreaDesign Of(DungeonPlan plan, DungeonSpace space)
		{
			AreaDesign great = OfPreset(space.Preset);
			if (great == null && DungeonAddOn.Look(plan, space) is AreaDesign own)
			{
				return own;
			}
			LinkKind link = great == null ? LinkWish.KindOf(space.Preset) : 0;
			if (link != 0)
			{
				return OfLink(plan, space, link);
			}
			if (great != null || !IsFight(space))
			{
				return great;
			}
			List<AreaDesign> from = InLand(plan, space);
			int order = 0;
			foreach (DungeonSpace each in plan.Spaces)
			{
				order += each.Id < space.Id && each.Kit == space.Kit && IsFight(each) ? 1 : 0;
			}
			return from.Count == 0 ? null : from[(int)((DungeonRandom.Mix(plan.Seed, 0xD2E5) % (ulong)from.Count + (ulong)order) % (ulong)from.Count)].Room;
		}

		/// <summary>The great areas of the land a space lies in, by their numbers.</summary>
		private static List<AreaDesign> InLand(DungeonPlan plan, DungeonSpace space)
		{
			List<string> names = plan.Settings?.Mix?.Names();
			string kit = names != null && space.Kit >= 0 && space.Kit < names.Count ? names[space.Kit] : null;
			// None that the dungeon has a whole area of, where the land has others; and no two rooms alike before each was there once.
			var others = new List<AreaDesign>();
			var used = new List<AreaDesign>();
			var here = new List<AreaDesign>();
			foreach (DungeonSpace each in plan.Spaces)
			{
				AreaDesign design = OfPreset(each.Preset);
				if (design != null)
				{
					here.Add(design);
				}
			}
			foreach (AreaDesign design in AreaDesigns.All)
			{
				if (design.Suits(kit))
				{
					(here.Contains(design) ? used : others).Add(design);
				}
			}
			List<AreaDesign> from = others.Count > 0 ? others : used.Count > 0 ? used : here;
			from.Sort((a, b) => a.Number.CompareTo(b.Number));
			return from;
		}

		private static bool IsFight(DungeonSpace space) => space.IsRoom && space.Form != SpaceForm.Open && (space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss);

		/// <summary>A room that looks like this design in all it has: nothing is left out so that one can fight there, and the mist lies on its floor.</summary>
		public AreaDesign Chamber()
		{
			AreaDesign made = OfRoom();
			made.Mark = Mark;
			made.Works = Works;
			made.Air.Thick = Air.Thick;
			made.Air.See = Air.See;
			return made;
		}

		private AreaDesign OfRoom()
		{
			var works = new List<AreaWork>();
			bool lit = false, fires = false;
			foreach (AreaWork work in Works)
			{
				if (!InRoom(work))
				{
					continue;
				}
				// What grows over whole cliffs would hide all the walls of a room.
				bool covers = work.Kind == WorkKind.Piece && work.Piece.Place == PiecePlace.Wall && work.Piece.Groves;
				works.Add(new AreaWork(work, covers ? Mathf.Min(0.7f, work.Much * 0.45f) : Mathf.Min(2.6f, work.Much * 1.25f)));
				lit |= work.Kind == WorkKind.Lamps && work.Much >= 0.6f || work.Kind == WorkKind.Beams;
				fires |= work.Kind == WorkKind.Bowls && work.Much >= 0.8f;
			}
			if (!lit)
			{
				works.Add(new AreaWork(WorkKind.Lamps, 1.8f));
			}
			if (!fires)
			{
				works.Add(new AreaWork(WorkKind.Bowls, 1.6f));
			}
			return new AreaDesign(Number, Name, About)
			{
				IsRoom = true, after = Below, Below = AreaBelow.Ground, Form = Form, Middle = -1, Places = 0, Works = works.ToArray(),
				Mark = Mark == AreaMark.None && Landmark == null ? AreaMark.Colossus : Mark, Landmark = Landmark,
				Fall = AreaWorks.FallOf(this), Glow = Glow.maxColorComponent > 0f ? Glow : Air.Under, Rubble = Rubble * 0.6f,
				Leaf = Leaf, Cloth = Cloth, Stone = Stone, Cover = Cover, Covered = Covered, Lands = Lands,
				Air = new AreaAir
				{
					Under = Air.Under, Over = Air.Over, Ambient = Air.Ambient, Haze = Air.Haze, See = Mathf.Max(70f, Air.See * 0.8f),
					Mist = Air.Mist, Thick = 0f, High = Air.High, Heat = Mathf.Min(0.35f, Air.Heat), Motes = Air.Motes,
				},
			};
		}

		/// <summary>Whether a thing can be in a room one fights in: on its walls, in its corners or over one's head.</summary>
		private static bool InRoom(in AreaWork work)
		{
			switch (work.Kind)
			{
				case WorkKind.Spires:
				case WorkKind.Adrift:
				case WorkKind.Giants:
				case WorkKind.Kings:
				case WorkKind.Ribs:
				case WorkKind.Hoops:
				case WorkKind.Falls:
				case WorkKind.Stubs:
					return false;
				case WorkKind.Piece:
					return work.Piece.Place != PiecePlace.Middle && work.Piece.Place != PiecePlace.Open && (work.Piece.Place != PiecePlace.Air || work.Piece.From >= 0.3f);
				default:
					return true;
			}
		}
	}
}
