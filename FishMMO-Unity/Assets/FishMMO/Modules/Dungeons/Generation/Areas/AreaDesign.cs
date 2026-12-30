using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The shape of a great area's hollow.</summary>
	public enum AreaHollow : byte
	{
		/// <summary>A cavern: widest below the middle, closing overhead.</summary>
		Cavern,
		/// <summary>As wide above as below.</summary>
		Shaft,
		/// <summary>A pit that steps outward as it rises.</summary>
		Bowl,
		/// <summary>Widest on its floor.</summary>
		Dome,
		/// <summary>Long, narrow and winding.</summary>
		Rift,
		/// <summary>Round a body of rock that stands in its middle.</summary>
		Ring,
		/// <summary>Built: straight walls.</summary>
		Hall,
	}

	/// <summary>What a great area looks like on a map.</summary>
	public enum AreaPlan : byte
	{
		/// <summary>As its hollow has it: round, or square, or a rift.</summary>
		Own,
		/// <summary>Four arms from a crossing.</summary>
		Cross,
		/// <summary>Many arms that narrow outward.</summary>
		Star,
		/// <summary>Round three sides of a body of rock.</summary>
		Horseshoe,
		/// <summary>Two hollows and a neck between them.</summary>
		Twins,
		/// <summary>Three bays.</summary>
		Trefoil,
		/// <summary>Two halls that meet at a corner.</summary>
		Ell,
		/// <summary>A long hall with chapels to both sides and a round end.</summary>
		Nave,
		/// <summary>Narrow at one end and as wide as it gets at the other.</summary>
		Fan,
		/// <summary>A canyon of a few great bends.</summary>
		Snake,
		/// <summary>One cave after another, each of its own size.</summary>
		Beads,
		/// <summary>Eight straight walls.</summary>
		Eight,
		/// <summary>A canyon that winds inward round itself.</summary>
		Coil,
		/// <summary>Round a great block that stands in it.</summary>
		Court,
		/// <summary>Bodies of rock stand in it from its floor to its roof.</summary>
		Columns,
		/// <summary>A sickle.</summary>
		Crescent,
		/// <summary>A long approach, and a round hall at the end of it.</summary>
		Keyhole,
		/// <summary>Wide at both ends and narrow between.</summary>
		Hourglass,
		/// <summary>One canyon that becomes two.</summary>
		Fork,
		/// <summary>Long, pointed at both ends.</summary>
		Eye,
	}

	/// <summary>How a great area changes from its bottom to its roof, besides what its hollow says.</summary>
	public enum AreaRise : byte
	{
		Own,
		/// <summary>Its floor goes down in a few great stairs from one end to the other.</summary>
		Cascade,
		/// <summary>Wide above, a well below.</summary>
		Funnel,
		/// <summary>A narrow shaft above that opens into the hall under it.</summary>
		Chimney,
		/// <summary>It leans over to one side.</summary>
		Leaning,
		/// <summary>Narrowest half way down.</summary>
		Waist,
	}

	/// <summary>What the great ways through an area are; smaller ones lead from them to all the rest.</summary>
	public enum AreaWalk : byte
	{
		/// <summary>None: places all over it, and ways from one to the next.</summary>
		Strewn,
		/// <summary>A road that goes down round its middle.</summary>
		Spiral,
		/// <summary>A wide level road straight through it, and another under that.</summary>
		Causeway,
		/// <summary>One great stair, straight down.</summary>
		Stair,
		/// <summary>Rings in the open, one under another, and spokes out from them.</summary>
		Rings,
		/// <summary>Walks round its walls, storey over storey.</summary>
		Galleries,
		/// <summary>It goes down in a few very large steps, from one end to the other.</summary>
		Terraces,
		/// <summary>Flights to and fro down a wall.</summary>
		Switchback,
		/// <summary>A few towers of floors, and bridges between them.</summary>
		Towers,
		/// <summary>Straight bridges from wall to wall that cross over one another.</summary>
		Lattice,
		/// <summary>Straight bridges side by side, each lower than the last.</summary>
		Ribs,
		/// <summary>One long row of isles that winds down.</summary>
		Chain,
		/// <summary>A few floors through all of it, with great holes in them.</summary>
		Floors,
		/// <summary>Passages between high walls on its floor, with open places among them, and walks above from which one sees how they go.</summary>
		Labyrinth,
		/// <summary>None of its own: a building stands in it that is walked into, through and up onto (<see cref="AreaDesign.Monument"/>).</summary>
		Monument,
	}

	/// <summary>What lies at the bottom of a great area.</summary>
	public enum AreaBelow : byte
	{
		/// <summary>Ground to walk on.</summary>
		Ground,
		/// <summary>Molten rock. Nobody lives in it.</summary>
		Lava,
		/// <summary>Nothing: mist, and no bottom.</summary>
		Abyss,
		/// <summary>Water to swim in, with a floor under it one can walk out over.</summary>
		Water,
		/// <summary>Poison, rot. Nobody lives in it.</summary>
		Blight,
		/// <summary>Raw magic, or the light of souls. Nobody lives in it.</summary>
		Spirit,
	}

	/// <summary>What there is to walk on in a great area.</summary>
	[Flags]
	public enum AreaWays : ushort
	{
		None = 0,
		/// <summary>Ledges along its walls, on the rock they are cut from.</summary>
		Shelves = 1,
		/// <summary>Places in the open that stand on the bottom.</summary>
		Pillars = 2,
		/// <summary>Places in the open that stand on nothing.</summary>
		Isles = 4,
		/// <summary>Ways through the open from one of these to another.</summary>
		Bridges = 8,
		/// <summary>Bridges rest on piers.</summary>
		Piers = 16,
		/// <summary>Drops have railings.</summary>
		Rails = 32,
	}

	/// <summary>What is in the air of a great area, besides its haze and its mist.</summary>
	[Flags]
	public enum AreaMotes : ushort
	{
		/// <summary>What its kit's air has.</summary>
		Own = 0,
		Dust = 1,
		Embers = 2,
		Ash = 4,
		Fumes = 8,
		Spores = 16,
		Fireflies = 32,
		Snow = 64,
		Glitter = 128,
		Bubbles = 256,
		Leaves = 512,
		Sand = 1024,
		/// <summary>Slow sparks of the colour of its light.</summary>
		Sparks = 2048,
	}

	/// <summary>
	/// The light and the air of a great area. Colours are light, not paint: linear, and over 1 where something is bright.
	/// </summary>
	public sealed class AreaAir
	{
		/// <summary>The light of what lies below, where that glows, and of the day that falls in where the roof is broken (<see cref="WorkKind.Beams"/>).</summary>
		public Color Under, Over;
		/// <summary>How far the light from below reaches, metres.</summary>
		public float UnderReach = 23f;
		/// <summary>The light where neither these nor any fire reach; black for the kit's.</summary>
		public Color Ambient;
		/// <summary>What the distance fades into, as a painted colour, and how many metres off two thirds are lost in it; 0 for the kit's.</summary>
		public Color Haze;
		public float See = 130f;
		/// <summary>The mist that lies over what is below: its colour as it is seen, how thick (0 none, 1 hides what is under it), and over how many metres it thins out upward.</summary>
		public Color Mist;
		public float Thick, High = 5f;
		/// <summary>How much the air trembles with heat, 0..1.</summary>
		public float Heat;
		public AreaMotes Motes = AreaMotes.Own;
	}

	/// <summary>
	/// One kind of great area: its hollow, what lies below, what there is to walk on, what stands in it and how its air is.
	/// Only numbers and names: one planner (<see cref="AreaPlanner"/>) lays them all.
	/// </summary>
	public sealed partial class AreaDesign
	{
		/// <summary>Its lasting number: plans name it. Never another's, even when it is gone.</summary>
		public readonly int Number;
		public readonly string Name;
		/// <summary>What it is like to come into it, in a sentence.</summary>
		public readonly string About;

		public AreaHollow Hollow = AreaHollow.Cavern;
		public AreaPlan Plan = AreaPlan.Own;
		public AreaRise Rise = AreaRise.Own;
		public AreaWalk Walk = AreaWalk.Strewn;
		/// <summary>The building in it, for <see cref="AreaWalk.Monument"/>.</summary>
		public MonumentKind Monument;
		/// <summary>What that building is made of.</summary>
		public MonumentStone Masonry;
		public AreaBelow Below = AreaBelow.Ground;
		public AreaWays Ways = AreaWays.Shelves | AreaWays.Bridges;
		public SpaceForm Form = SpaceForm.Cave;
		/// <summary>How many places stand in the open, to a hundred cells of its floor plan, and how many cells wide they are to each side of their middle.</summary>
		public int Places = 3, PlaceLeast = 0, PlaceMost = 1;
		/// <summary>How wide the place of its landmark is, to each side of its middle; -1 for none.</summary>
		public int Middle = 2;
		/// <summary>How high that place lies, in hundredths of the way from the bottom to the highest gate.</summary>
		public int MiddleHigh = 40;
		/// <summary>How uneven its walls are on the plan: 0 even, 100 wild.</summary>
		public int Wild = 45;
		/// <summary>More ways between places that are joined already, to a hundred cells.</summary>
		public int Loops = 1;
		/// <summary>How many in a hundred of the cells where a bridge could be broken are.</summary>
		public int Broken = 7;
		private MoverKinds? moves;
		/// <summary>What moves by itself in it, from one walk to another. Its own, or what suits what lies below.</summary>
		public MoverKinds Moves
		{
			get => moves ?? (Walk == AreaWalk.Monument || Walk == AreaWalk.Labyrinth ? MoverKinds.None
				: Below == AreaBelow.Ground ? MoverKinds.Riser
				: Below == AreaBelow.Water ? MoverKinds.Stones | MoverKinds.Riser
				: Has(AreaWays.Isles) ? MoverKinds.Ferry | MoverKinds.Riser | MoverKinds.Stones : MoverKinds.Riser | MoverKinds.Stones);
			set => moves = value;
		}

		/// <summary>What it is filled with, and what stands in its middle.</summary>
		public AreaWork[] Works = Array.Empty<AreaWork>();
		public AreaMark Mark = AreaMark.None;
		/// <summary>What stands there instead, when it is one that is described by itself.</summary>
		public AreaPiece Landmark;
		/// <summary>What its falls are of, and the light of its crystals, signs and wonders: linear, black for that of what lies below.</summary>
		public FallKind Fall = FallKind.Own;
		public Color Glow;
		/// <summary>The colour of the liquid at its bottom, where that is darker than the light it gives; linear, black for the light's own.</summary>
		public Color Deep;
		/// <summary>How many loose stones lie on its walks, 1 as many as look right.</summary>
		public float Rubble = 1f;
		/// <summary>What its growth and its cloths are painted: paint, not light.</summary>
		public Color Leaf = new Color(0.16f, 0.24f, 0.07f), Cloth = new Color(0.42f, 0.05f, 0.05f);

		/// <summary>What its rock's own colour is multiplied by, 0..1 each, linear: white leaves it as its kit has it.</summary>
		public Color Stone = Color.white;
		/// <summary>What lies on its rock where that faces up, moss, ash or frost: linear paint, and how much of it, 0 none.</summary>
		public Color Cover;
		public float Covered;

		/// <summary>
		/// Its rock's colour and cover as one number a renderer carries, 0 when there is nothing to change. Five bits for each of the
		/// colour's three, four for the root of each of the cover's, five for how much of that there is.
		/// </summary>
		public uint Painted
		{
			get
			{
				if (Stone == Color.white && Covered <= 0f)
				{
					return 0u;
				}
				uint Of(float value, uint most) => (uint)Mathf.RoundToInt(Mathf.Clamp01(value) * most);
				return Of(Stone.r, 31u) | Of(Stone.g, 31u) << 5 | Of(Stone.b, 31u) << 10
					| Of(Mathf.Sqrt(Cover.r), 15u) << 15 | Of(Mathf.Sqrt(Cover.g), 15u) << 19 | Of(Mathf.Sqrt(Cover.b), 15u) << 23 | Of(Covered, 31u) << 27;
			}
		}

		/// <summary>The lands it looks at home in, best first, by the names of their suites. It can be laid in any other.</summary>
		public string[] Lands = Array.Empty<string>();

		/// <summary>Whether it belongs in the land a kit was made for.</summary>
		public bool Suits(string kit)
		{
			string land = LandOf(kit);
			return land != null && Array.Exists(Lands, one => string.Equals(one, land, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>The land a kit was made for, by its name, or null for no kit.</summary>
		public static string LandOf(string kit)
		{
			if (string.IsNullOrEmpty(kit))
			{
				return null;
			}
			string name = kit.Substring(kit.LastIndexOf('/') + 1);
			int end = name.IndexOf(" - ", StringComparison.Ordinal);
			return end > 0 ? name.Substring(0, end) : name;
		}

		/// <summary>Whether there are faces in the mist below.</summary>
		public bool Faces;
		/// <summary>Whether what lies below is seen to shine: molten rock, magic, rot, and a mist with souls in it.</summary>
		public bool BelowShines => Below == AreaBelow.Lava || Below == AreaBelow.Spirit || Below == AreaBelow.Blight || Below == AreaBelow.Abyss && Faces;
		/// <summary>Its light and its air.</summary>
		public AreaAir Air = new AreaAir();

		/// <summary>How high the surface of what lies below stands over the area's lowest storey, metres; 0 where there is only ground.</summary>
		public float Surface => Below switch
		{
			AreaBelow.Lava => 1.5f,
			AreaBelow.Spirit => 1.5f,
			AreaBelow.Blight => 1.3f,
			AreaBelow.Abyss => 1.8f,
			AreaBelow.Water => 1.1f,
			_ => 0f,
		};

		public AreaDesign(int number, string name, string about)
		{
			Number = number;
			Name = name;
			About = about;
		}

		public bool Has(AreaWays way) => (Ways & way) != 0;

		/// <summary>Whether falling into what lies below is the end of whoever falls.</summary>
		public bool Deadly => Below == AreaBelow.Lava || Below == AreaBelow.Abyss || Below == AreaBelow.Blight || Below == AreaBelow.Spirit;

		private const string Preset = "Great area ";

		/// <summary>What a space of this design has for the name of its preset.</summary>
		public string PresetName => Preset + Number;

		/// <summary>The design a preset's name stands for, or null when it is a room's.</summary>
		public static AreaDesign OfPreset(string preset)
		{
			return preset != null && preset.StartsWith(Preset, StringComparison.Ordinal) && int.TryParse(preset.Substring(Preset.Length), out int number) ? AreaDesigns.Get(number) : null;
		}
	}
}
