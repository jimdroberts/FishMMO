#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.NameGeneration;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>What a dungeon entrance stands against.</summary>
	public enum DungeonEntranceGround : byte
	{
		/// <summary>The foot of a slope it is let into.</summary>
		Hill,
		/// <summary>The foot of a rock face.</summary>
		Cliff,
		/// <summary>Nothing: level ground all round.</summary>
		Level,
	}

	/// <summary>
	/// The room an entrance needs, metres from its threshold; the way out of it is +z. Pure numbers: the ground is cut to them
	/// (<see cref="DungeonEntranceShaper"/>) and they are kept with the plan.
	/// </summary>
	public struct DungeonEntranceRoom
	{
		/// <summary>To each side, out before it, and back into what it stands against.</summary>
		public float Half, Front, Rear;
		/// <summary>How much further to each side and back the bank round it reaches, under the ground for the most part: that is not levelled, only kept clear.</summary>
		public float Bed;
		/// <summary>How far behind the threshold its opening is.</summary>
		public float Into;
		/// <summary>The first stretch behind the opening, hidden in its own mass: half its width and its length.</summary>
		public float WayHalf, WayLong;
		/// <summary>A pit with a stair, from the threshold back: half its width, its length and its depth. A depth of 0 is none.</summary>
		public float PitHalf, PitLong, PitDeep;
		/// <summary>How many times the usual size it is.</summary>
		public float Scale;

		/// <summary>Whether ground cut for this one takes another: no wider, no longer, and a pit only where there is that very pit.</summary>
		public bool Holds(in DungeonEntranceRoom other)
		{
			const float slack = 0.05f;
			return other.Half <= Half + slack && other.Front <= Front + slack && other.Rear <= Rear + slack && Mathf.Abs(other.PitDeep - PitDeep) < slack && Mathf.Abs(other.PitHalf - PitHalf) < slack
				&& Mathf.Abs(other.PitLong - PitLong) < slack;
		}

		/// <summary>The values a plan stores, in this order.</summary>
		public const int ValueCount = 11;

		public void Write(float[] values, int at)
		{
			values[at] = Half;
			values[at + 1] = Front;
			values[at + 2] = Rear;
			values[at + 3] = Into;
			values[at + 4] = WayHalf;
			values[at + 5] = WayLong;
			values[at + 6] = PitHalf;
			values[at + 7] = PitLong;
			values[at + 8] = PitDeep;
			values[at + 9] = Scale;
			values[at + 10] = Bed;
		}

		public static DungeonEntranceRoom Read(float[] values, int at) => new DungeonEntranceRoom
		{
			Half = values[at], Front = values[at + 1], Rear = values[at + 2], Into = values[at + 3], WayHalf = values[at + 4], WayLong = values[at + 5],
			PitHalf = values[at + 6], PitLong = values[at + 7], PitDeep = values[at + 8], Scale = values[at + 9], Bed = values[at + 10],
		};
	}

	/// <summary>A site that asks for a dungeon entrance.</summary>
	public sealed class DungeonEntranceAsk
	{
		public string SceneName;
		/// <summary><see cref="PointOfInterestRecord.Id"/> as text.</summary>
		public string SiteId;
		public POIType Kind;
		/// <summary>The biome's asset name at the site; empty when nobody knows.</summary>
		public string Biome;
		public DungeonEntranceGround Ground;
		/// <summary>The most room there is to each side and upwards, metres; 0 is as much as it wants.</summary>
		public float MostHalf, MostHigh;
		/// <summary>False where the terrain is too coarse for the hole a pit needs, or has no ground to dig.</summary>
		public bool Pits = true;
		/// <summary>There is rock right behind the opening and no room for the way in: it ends in the dark at once.</summary>
		public bool Shallow;
	}

	/// <summary>
	/// Who builds the architecture of dungeon entrances. Whoever makes the dungeons fills it in, so that an entrance looks like
	/// what is behind it; left empty, or answering null, the structure kit's own doors stand there as before.
	/// </summary>
	public static class DungeonEntranceArt
	{
		/// <summary>The object an entrance's architecture is under, beside the entrance itself.</summary>
		public const string RootName = "Dungeon Entrance Face";

		/// <summary>The room the entrance at a site takes, or null when there is none for it. The same ask has the same answer, before and after the ground is cut.</summary>
		public static Func<DungeonEntranceAsk, DungeonEntranceRoom?> RoomFor;

		/// <summary>
		/// Stands the entrance's architecture up under a parent. It is given the ask, the parent, the threshold in the world, the
		/// heading out of it in degrees, the folder for assets and a list for notes, and answers with its doorway as
		/// <see cref="StructureDoorway"/> has it (+z into the rock), in metres, or null when it could not.
		/// </summary>
		public static Func<DungeonEntranceAsk, Transform, Vector3, float, string, List<string>, StructureDoorway?> Stand;

		/// <summary>Whether what was last stood up for an ask, with its assets in a folder, is what would be stood up now.</summary>
		public static Func<DungeonEntranceAsk, string, bool> IsCurrent;

		/// <summary>The doorway of a room, for whoever stands one up.</summary>
		public static StructureDoorway DoorwayOf(in DungeonEntranceRoom room, float floor, float width, float height) => new StructureDoorway
		{
			Sill = new Vector3(0f, floor, room.Into),
			Width = width,
			Height = height,
			PassageCentre = new Vector3(0f, floor + 0.5f * height, room.Into + 0.5f * room.WayLong),
			PassageHalfSize = new Vector3(room.WayHalf, 0.5f * height, 0.5f * room.WayLong),
		};
	}
}
#endif
