using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Structures
{
	/// <summary>How what lies behind an entrance is made.</summary>
	public enum EntranceForm : byte
	{
		Built,
		Cave,
		/// <summary>Under the sky.</summary>
		Open,
	}

	/// <summary>What an entrance stands against, in the order its Ground setting has them.</summary>
	public enum EntranceGround : byte
	{
		Hill,
		Cliff,
		/// <summary>Flat ground all round.</summary>
		None,
	}

	/// <summary>
	/// The room an entrance takes at one size, metres, measured from the middle of its threshold: that is where the way there
	/// ends, on the ground, +z leading away from the door. The way in begins at <see cref="Into"/> behind it.
	/// </summary>
	public struct EntranceFrame
	{
		/// <summary>Half its width, how far its forecourt reaches in front, how far its mass reaches behind.</summary>
		public float Half, Front, Rear;

		/// <summary>
		/// How much further than <see cref="Half"/> to each side and than <see cref="Rear"/> behind the bank or the crag round it
		/// reaches. The ground closes over most of that, so it needs no level ground, but nothing else may stand there.
		/// </summary>
		public float Bed;

		/// <summary>How far behind the threshold the way in begins, and how high its floor lies: below 0 at the foot of a stair.</summary>
		public float Into, Floor;

		/// <summary>The opening: half its width, where its arch starts and how far it rises over that.</summary>
		public float OpenHalf, Spring, Rise;

		/// <summary>The pit it is sunk in: half its width and how far behind the threshold it begins and ends. No width, no pit.</summary>
		public float PitHalf, PitFrom, PitTo;

		public bool Sunk => PitHalf > 0f;
	}

	/// <summary>One kind of entrance: what it leads into, where it can stand and how much room it needs.</summary>
	public sealed class EntranceFace
	{
		/// <summary>The structure type, "entrance.*". Stored in designs: never change it.</summary>
		public readonly string Type;

		public readonly string Name;
		public readonly EntranceForm Form;

		/// <summary>How often it is picked next to the others that fit.</summary>
		public int Weight = 10;

		/// <summary>
		/// Words of the walls' shape or of the land it belongs to. One with words is picked only where one of them is found, and
		/// then rather than a plain one; without any it suits everything.
		/// </summary>
		public string[] Words = Array.Empty<string>();

		private readonly EntranceGround[] grounds;

		/// <summary>How high it stands over the ground at the usual size, metres. The hill or crag round it may be higher.</summary>
		public float High { get; internal set; }

		/// <summary>Its room at the usual size.</summary>
		internal float Half, Front, Rear, Into, Raised;

		/// <summary>How much further the bank round it reaches at the usual size, in a hill and in a cliff.</summary>
		internal float HillBed, CliffBed;
		internal bool Sunk;

		internal EntranceFace(string type, string name, EntranceForm form, params EntranceGround[] grounds)
		{
			Type = type;
			Name = name;
			Form = form;
			this.grounds = grounds;
		}

		public bool Stands(EntranceGround ground) => Array.IndexOf(grounds, ground) >= 0;

		/// <summary>True when one of its words is among those of a kit and its land.</summary>
		public bool Belongs(string words)
		{
			foreach (string word in Words)
			{
				if ((words ?? string.Empty).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
			}
			return false;
		}

		/// <summary>The room it takes at a size: 1 for people, more for a place built for giants.</summary>
		/// <param name="ground">What it stands against.</param>
		public EntranceFrame Frame(float size, EntranceGround ground = EntranceGround.None)
		{
			var frame = new EntranceFrame
			{
				Half = Half * size,
				Front = Front * size,
				Rear = Rear * size,
				Bed = (ground == EntranceGround.Hill ? HillBed : ground == EntranceGround.Cliff ? CliffBed : 0f) * size,
				Into = Into * size,
				Floor = EntranceFaces.Risers(Raised * size),
				OpenHalf = EntranceFaces.OpenHalf * size,
				Spring = EntranceFaces.Spring * size,
				Rise = EntranceFaces.Rise * size,
			};
			if (Sunk)
			{
				// The stair keeps its people-sized steps at every size, so it grows by their number.
				float deep = EntranceFaces.PitDepth(size), foot = StructureBuild.StairRun(deep) + EntranceFaces.PitLanding * size;
				frame.Floor = -deep;
				frame.Into = foot + EntranceFaces.PitWall * size;
				frame.PitHalf = EntranceFaces.PitHalf * size;
				frame.PitTo = foot;
				frame.Rear = foot + Rear * size;
			}
			return frame;
		}
	}

	/// <summary>
	/// Every kind of dungeon entrance and what decides where it fits. The one list the types, whoever picks an entrance and
	/// whoever shapes the ground for one go by.
	/// </summary>
	public static class EntranceFaces
	{
		/// <summary>The way in at the usual size: three metres wide, 3.6 high under its arch, like every arch inside.</summary>
		public const float OpenHalf = 1.5f, Spring = 2.9f, Rise = 0.7f;

		/// <summary>In how many straight pieces the arch is laid, so that its edge meets the one inside corner for corner.</summary>
		public const int ArchSides = 8;

		/// <summary>The first stretch of the way in, which every entrance on level ground hides in its own mass: a square of five metres, five high.</summary>
		public const float WayLong = 5f, WayHalf = 2.5f, WayHigh = 5f;

		internal const float PitHalf = 2.6f, PitLanding = 3.2f, PitWall = 0.8f;

		/// <summary>A height in whole steps of a stair people can climb.</summary>
		public static float Risers(float height) => (float)Math.Round(height / StructureMeasures.Riser) * StructureMeasures.Riser;

		/// <summary>How deep a stair goes down: the way in at its foot has to pass under the ground.</summary>
		public static float PitDepth(float size) => (float)Math.Ceiling((WayHigh + 0.6f) * size / StructureMeasures.Riser - 0.001f) * StructureMeasures.Riser;

		private const EntranceGround Hill = EntranceGround.Hill, Cliff = EntranceGround.Cliff, Flat = EntranceGround.None;

		public static readonly EntranceFace[] All =
		{
			// Made by hands.
			new EntranceFace("entrance.porch", "Stone porch", EntranceForm.Built, Hill, Cliff, Flat) { Half = 5.5f, Front = 5f, Rear = 8.3f, HillBed = 1.35f, CliffBed = 1.45f, High = 9.5f, Into = 2.2f },
			new EntranceFace("entrance.temple", "Temple front", EntranceForm.Built, Hill, Cliff, Flat) { Half = 6.5f, Front = 6f, Rear = 9.6f, HillBed = 2.4f, CliffBed = 2.1f, High = 10.6f, Into = 3.4f, Raised = 0.6f, Weight = 8 },
			new EntranceFace("entrance.keep", "Keep door", EntranceForm.Built, Hill, Cliff, Flat) { Half = 7f, Front = 5.5f, Rear = 8.2f, HillBed = 1.25f, CliffBed = 1.4f, High = 7.8f, Into = 2f },
			new EntranceFace("entrance.crypt", "Crypt door", EntranceForm.Built, Hill, Cliff, Flat) { Half = 5.5f, Front = 5f, Rear = 8.1f, HillBed = 1.3f, CliffBed = 1.4f, High = 8.3f, Into = 1.8f, Weight = 8 },
			new EntranceFace("entrance.barrow", "Barrow", EntranceForm.Built, Hill, Flat) { Half = 8.5f, Front = 5.5f, Rear = 10.7f, High = 6.8f, Into = 2.4f, Weight = 7 },
			new EntranceFace("entrance.mine", "Mine head", EntranceForm.Built, Hill, Cliff, Flat) { Half = 6.8f, Front = 6f, Rear = 9.2f, CliffBed = 0.15f, High = 7.1f, Into = 1.8f, Weight = 24, Words = new[] { "Wood", "Mine", "Works", "Hill", "Farm", "Bog", "Badlands" } },
			new EntranceFace("entrance.canopy", "Stair under a canopy", EntranceForm.Built, Flat) { Half = 5f, Front = 4.5f, Rear = 3.4f, High = 5.5f, Sunk = true },
			new EntranceFace("entrance.court", "Sunken court", EntranceForm.Built, Flat) { Half = 6f, Front = 4.5f, Rear = 3.4f, High = 2.4f, Sunk = true },
			new EntranceFace("entrance.well", "Stepped well", EntranceForm.Built, Flat) { Half = 6f, Front = 4.5f, Rear = 3.4f, High = 3.8f, Sunk = true, Weight = 24, Words = new[] { "Desert", "Oasis", "Savanna", "Salt", "Steppe", "Scrub", "Jungle Temple", "Karst" } },
			new EntranceFace("entrance.tower", "Tower stump", EntranceForm.Built, Hill, Flat) { Half = 7f, Front = 5.5f, Rear = 10f, HillBed = 1.9f, High = 9.7f, Into = 2.2f, Weight = 8 },
			new EntranceFace("entrance.dwarven", "Dwarven gate", EntranceForm.Built, Hill, Cliff) { Half = 7f, Front = 6.5f, Rear = 9f, HillBed = 2.35f, CliffBed = 2.05f, High = 10.4f, Into = 3f, Raised = 0.4f, Weight = 24, Words = new[] { "Alpine", "Mountain", "Rocky", "Scree", "Basalt", "Volcanic", "Glacier", "Hills" } },
			new EntranceFace("entrance.bulkhead", "Iron bulkhead", EntranceForm.Built, Hill, Cliff, Flat) { Half = 5.5f, Front = 5f, Rear = 8f, HillBed = 1.45f, CliffBed = 1.55f, High = 7.1f, Into = 2f, Weight = 90, Words = new[] { "Metal", "Regolith" } },
			new EntranceFace("entrance.icegate", "Carved ice gate", EntranceForm.Built, Hill, Cliff, Flat) { Half = 6f, Front = 5f, Rear = 8.4f, HillBed = 1.45f, CliffBed = 1.55f, High = 8.6f, Into = 2.4f, Weight = 90, Words = new[] { "Ice", "Crystal" } },
			new EntranceFace("entrance.chapel", "Fallen chapel", EntranceForm.Built, Flat) { Half = 5.7f, Front = 4.5f, Rear = 3.4f, High = 8.6f, Sunk = true, Weight = 12 },
			new EntranceFace("entrance.face", "Stone face", EntranceForm.Built, Hill, Cliff) { Half = 7f, Front = 6f, Rear = 9f, HillBed = 2.35f, CliffBed = 2.05f, High = 10.9f, Into = 2.6f, Weight = 6 },

			// Made by water, frost, fire and roots.
			new EntranceFace("entrance.rock", "Rock mouth", EntranceForm.Cave, Hill, Cliff, Flat) { Half = 7f, Front = 5f, Rear = 9.2f, CliffBed = 3.5f, High = 8.6f, Into = 1.8f, Weight = 14 },
			new EntranceFace("entrance.sinkhole", "Sinkhole", EntranceForm.Cave, Flat) { Half = 7f, Front = 4.5f, Rear = 4.5f, High = 1.6f, Sunk = true, Weight = 10 },
			new EntranceFace("entrance.root", "Root mouth", EntranceForm.Cave, Hill, Flat) { Half = 7f, Front = 5.5f, Rear = 9.2f, High = 10.9f, Into = 1.8f, Weight = 60, Words = new[] { "Wood", "Forest", "Swamp", "Jungle", "Taiga", "Mangrove", "Bog" } },
			new EntranceFace("entrance.ice", "Ice cleft", EntranceForm.Cave, Hill, Cliff, Flat) { Half = 7f, Front = 5f, Rear = 9.2f, CliffBed = 3.5f, High = 8.2f, Into = 1.8f, Weight = 90, Words = new[] { "Ice", "Glacier" } },
			new EntranceFace("entrance.lava", "Lava tube", EntranceForm.Cave, Hill, Cliff, Flat) { Half = 7.7f, Front = 5f, Rear = 9.2f, CliffBed = 2.75f, High = 6.9f, Into = 1.8f, Weight = 90, Words = new[] { "LavaTube", "Basalt", "Volcanic", "Molten" } },
			new EntranceFace("entrance.sea", "Sea cave", EntranceForm.Cave, Hill, Cliff, Flat) { Half = 7f, Front = 5.5f, Rear = 9.2f, CliffBed = 3.5f, High = 7.5f, Into = 1.8f, Weight = 60, Words = new[] { "Coast", "Beach", "Ocean", "Coral", "Reef", "Seamount", "Lake", "Estuary", "Underwater" } },
			new EntranceFace("entrance.crystal", "Crystal split", EntranceForm.Cave, Hill, Cliff, Flat) { Half = 7f, Front = 5f, Rear = 9.2f, CliffBed = 3.5f, High = 7.6f, Into = 1.8f, Weight = 90, Words = new[] { "Crystal", "Salt" } },
			new EntranceFace("entrance.falls", "Cave between falls", EntranceForm.Cave, Hill, Cliff) { Half = 7f, Front = 5.5f, Rear = 9.2f, CliffBed = 3.5f, High = 8.4f, Into = 1.8f, Weight = 40, Words = new[] { "Wood", "Forest", "Jungle", "Karst", "Taiga", "Alpine", "Mountain", "Valley", "Hills", "Lake", "River", "Canyon", "Bamboo", "Meadow" } },

			// Under the sky.
			new EntranceFace("entrance.gorge", "Gorge", EntranceForm.Open, Hill, Cliff) { Half = 7.5f, Front = 5.5f, Rear = 9.2f, CliffBed = 3f, High = 8.9f, Into = 1.8f, Weight = 16 },
			new EntranceFace("entrance.stones", "Standing stones", EntranceForm.Open, Hill, Flat) { Half = 7.5f, Front = 6.5f, Rear = 8.4f, HillBed = 1.65f, High = 6.4f, Into = 2f },
			new EntranceFace("entrance.wall", "Broken wall", EntranceForm.Open, Hill, Cliff, Flat) { Half = 7.5f, Front = 5f, Rear = 9.2f, CliffBed = 3f, High = 7.1f, Into = 1.8f },
			new EntranceFace("entrance.thorn", "Thorn gate", EntranceForm.Open, Hill, Flat) { Half = 7f, Front = 5f, Rear = 9.2f, High = 6.9f, Into = 1.8f, Weight = 40, Words = new[] { "Wood", "Forest", "Swamp", "Jungle", "Bamboo", "Meadow", "Grass", "Wetland", "Mangrove", "Farm", "Valley", "Savanna", "Scrub", "Taiga" } },
		};

		/// <summary>The entrance of a structure type, or null.</summary>
		public static EntranceFace Find(string type)
		{
			foreach (EntranceFace face in All)
			{
				if (face.Type == type) return face;
			}
			return null;
		}

		/// <summary>Those that lead into a form of space in a land, the ones that belong there first.</summary>
		/// <param name="words">The walls' shape and the land's name.</param>
		/// <param name="ground">Only those that stand on it; null takes all.</param>
		public static List<EntranceFace> For(EntranceForm form, string words, EntranceGround? ground = null)
		{
			var own = new List<EntranceFace>();
			var plain = new List<EntranceFace>();
			foreach (EntranceFace face in All)
			{
				if (face.Form != form || ground.HasValue && !face.Stands(ground.Value)) continue;
				if (face.Words.Length == 0) plain.Add(face);
				else if (face.Belongs(words)) own.Add(face);
			}
			own.AddRange(plain);
			return own;
		}
	}
}
