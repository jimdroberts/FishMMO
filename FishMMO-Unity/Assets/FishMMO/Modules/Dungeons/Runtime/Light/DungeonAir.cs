using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The shape a mote is drawn in. Stored in kits by number: append, never renumber.</summary>
	public enum DungeonMoteShape : byte
	{
		/// <summary>A soft round speck: dust, spores, plankton, sparks.</summary>
		Dot = 0,
		/// <summary>A snowflake: a ragged soft star that turns as it falls.</summary>
		Flake = 1,
		/// <summary>A thin scrap that flutters, seen edge-on by turns: ash, bark, petals, leaves.</summary>
		Fleck = 2,
		/// <summary>An ice crystal or a flake of mica: dark until it catches the light, then a glint.</summary>
		Glint = 3,
		/// <summary>A bubble: a bright rim round nothing.</summary>
		Bubble = 4,
		/// <summary>A wide soft puff: fumes, blown snow, steam.</summary>
		Puff = 5,
		/// <summary>Drawn out along the way it moves: sand and powder snow in a strong draught, drizzle.</summary>
		Streak = 6,
	}

	/// <summary>Which part of a dungeon's air a kind of mote keeps to. Append, never renumber.</summary>
	public enum DungeonMoteWhere : byte
	{
		/// <summary>Everywhere there is air.</summary>
		Everywhere = 0,
		/// <summary>Under a ceiling only.</summary>
		Indoors = 1,
		/// <summary>Under the open sky, and a little way in at a broken wall.</summary>
		Open = 2,
		/// <summary>The lowest metre and a half over a floor.</summary>
		Floor = 3,
	}

	/// <summary>What burns in a kit's fire holders. Append, never renumber.</summary>
	public enum DungeonFlameLook : byte
	{
		/// <summary>An open flame with sparks.</summary>
		Flame = 0,
		/// <summary>A steady light with no flame: a lamp, a crystal, a glowing growth. For places with no air to burn, or no dry thing to light.</summary>
		Lamp = 1,
	}

	/// <summary>One kind of thing that floats, falls or flies in the air round the player.</summary>
	[Serializable]
	public struct DungeonMotes
	{
		public DungeonMoteShape Shape;
		public DungeonMoteWhere Where;
		[Tooltip("Its own colour. It is seen by the light that falls on it, unless it glows.")]
		[ColorUsage(false)] public Color Colour;
		[Tooltip("How many there are: 0 none, 0.2 a few, 1 as thick as a snowfall.")]
		[Range(0f, 1f)] public float Density;
		[Tooltip("How wide one is, in metres: dust 0.002, a snowflake 0.012, a puff 1.5.")]
		[Range(0.001f, 3f)] public float Size;
		[Tooltip("How fast it falls, metres a second. Below zero it rises.")]
		[Range(-4f, 8f)] public float Fall;
		[Tooltip("How fast the draught carries it along, metres a second.")]
		[Range(0f, 12f)] public float Drift;
		[Tooltip("How far it wanders from its way, metres.")]
		[Range(0f, 2f)] public float Swirl;
		[Tooltip("Light of its own: 0 none, 1 a spark, 4 a firefly.")]
		[Range(0f, 8f)] public float Glow;
		[Tooltip("0 shines steadily, 1 flashes on and off as a firefly does. Only for what glows.")]
		[Range(0f, 1f)] public float Blink;

		public DungeonMotes(DungeonMoteShape shape, DungeonMoteWhere where, Color colour, float density, float size, float fall, float drift, float swirl, float glow = 0f, float blink = 0f)
		{
			Shape = shape;
			Where = where;
			Colour = colour;
			Density = density;
			Size = size;
			Fall = fall;
			Drift = drift;
			Swirl = swirl;
			Glow = glow;
			Blink = blink;
		}

		// Ready kinds to start from; every number may be changed after.

		/// <summary>Dust seen in the light of a fire or a shaft of day.</summary>
		public static DungeonMotes Dust(float density = 0.3f) => new DungeonMotes(DungeonMoteShape.Dot, DungeonMoteWhere.Everywhere, new Color(0.85f, 0.78f, 0.68f), density, 0.0025f, 0.01f, 0.06f, 0.25f);
		public static DungeonMotes Snow(float density = 0.6f) => new DungeonMotes(DungeonMoteShape.Flake, DungeonMoteWhere.Open, new Color(0.95f, 0.97f, 1f), density, 0.012f, 0.9f, 0.5f, 0.35f);
		/// <summary>Powder snow off the drifts, along the ground.</summary>
		public static DungeonMotes BlownSnow(float density = 0.35f) => new DungeonMotes(DungeonMoteShape.Puff, DungeonMoteWhere.Floor, new Color(0.93f, 0.96f, 1f), density, 1.4f, 0.02f, 2.2f, 0.3f);
		public static DungeonMotes FrostGlitter(float density = 0.35f) => new DungeonMotes(DungeonMoteShape.Glint, DungeonMoteWhere.Everywhere, new Color(0.85f, 0.94f, 1f), density, 0.004f, 0.06f, 0.08f, 0.15f);
		public static DungeonMotes Ash(float density = 0.4f) => new DungeonMotes(DungeonMoteShape.Fleck, DungeonMoteWhere.Everywhere, new Color(0.32f, 0.3f, 0.3f), density, 0.011f, 0.22f, 0.25f, 0.4f);
		public static DungeonMotes Embers(float density = 0.2f) => new DungeonMotes(DungeonMoteShape.Dot, DungeonMoteWhere.Everywhere, new Color(1f, 0.42f, 0.1f), density, 0.006f, -0.55f, 0.15f, 0.35f, 2.5f, 0.3f);
		public static DungeonMotes Spores(float density = 0.35f) => new DungeonMotes(DungeonMoteShape.Dot, DungeonMoteWhere.Everywhere, new Color(0.62f, 0.95f, 0.55f), density, 0.006f, -0.03f, 0.05f, 0.5f, 0.6f, 0.25f);
		public static DungeonMotes SandDrift(float density = 0.4f) => new DungeonMotes(DungeonMoteShape.Streak, DungeonMoteWhere.Floor, new Color(0.86f, 0.68f, 0.44f), density, 0.003f, 0.05f, 3.2f, 0.12f);
		public static DungeonMotes Bubbles(float density = 0.2f) => new DungeonMotes(DungeonMoteShape.Bubble, DungeonMoteWhere.Everywhere, new Color(0.75f, 0.92f, 1f), density, 0.012f, -0.35f, 0.04f, 0.12f);
		/// <summary>The slow rain of specks through deep water.</summary>
		public static DungeonMotes MarineSnow(float density = 0.4f) => new DungeonMotes(DungeonMoteShape.Dot, DungeonMoteWhere.Everywhere, new Color(0.75f, 0.82f, 0.85f), density, 0.004f, 0.03f, 0.05f, 0.2f);
		/// <summary>Sulphur, steam or marsh gas along the floor: set the colour.</summary>
		public static DungeonMotes Fumes(Color colour, float density = 0.3f) => new DungeonMotes(DungeonMoteShape.Puff, DungeonMoteWhere.Floor, colour, density, 1.6f, -0.06f, 0.12f, 0.4f);
		public static DungeonMotes Fireflies(float density = 0.15f) => new DungeonMotes(DungeonMoteShape.Dot, DungeonMoteWhere.Everywhere, new Color(0.75f, 1f, 0.35f), density, 0.012f, 0f, 0.05f, 1.2f, 4f, 1f);
		/// <summary>Moon dust hanging where there is no air to settle it: hardly falls, never drifts, glints.</summary>
		public static DungeonMotes RegolithDust(float density = 0.25f) => new DungeonMotes(DungeonMoteShape.Glint, DungeonMoteWhere.Everywhere, new Color(0.7f, 0.69f, 0.67f), density, 0.0025f, 0.005f, 0f, 0.03f);
		public static DungeonMotes Leaves(Color colour, float density = 0.08f) => new DungeonMotes(DungeonMoteShape.Fleck, DungeonMoteWhere.Open, colour, density, 0.045f, 0.55f, 0.5f, 0.7f);
	}

	/// <summary>
	/// The air and the light of a kit's rooms: what floats in it, how far one sees through it, what drips, and what light there
	/// is where no fire reaches. All of it only for the eye, made on the client round the player.
	/// </summary>
	[Serializable]
	public struct DungeonAir
	{
		/// <summary>How many kinds of mote are drawn at once; more in <see cref="Motes"/> are left out.</summary>
		public const int MaxMotes = 4;

		[Tooltip("What floats, falls or flies: at most four kinds.")]
		public DungeonMotes[] Motes;

		[Header("Haze through the whole room")]
		[ColorUsage(false)] public Color Haze;
		[Tooltip("Metres off at which two thirds of the view is lost in the haze. 0 for clear air. Murky water 12, a smoky hall 60.")]
		[Range(0f, 200f)] public float HazeMetres;

		[Header("Mist along the floor")]
		[ColorUsage(false)] public Color Mist;
		[Tooltip("How thick it lies: 0 none, 1 hides the floor.")]
		[Range(0f, 1f)] public float MistAmount;
		[Tooltip("How high it stands, metres.")]
		[Range(0.1f, 3f)] public float MistHeight;

		[Header("Water")]
		[Tooltip("How much drips from the ceilings, with its splash, its rings and its sound: 0 a dry place, 1 a drop in every cell.")]
		[Range(0f, 1f)] public float Drips;

		[Header("Light")]
		[Tooltip("What light there is in the darkest corner. Bright enough to walk by: 0.13, 0.115, 0.11 is a crypt's.")]
		[ColorUsage(false)] public Color Ambient;
		[Tooltip("How much light the walls throw back: dark basalt 0.25, stone 0.42, ice and snow 0.8.")]
		[Range(0f, 1f)] public float Bounce;
		[Tooltip("What burns in the fire holders. Its colour is the kit's Fire.")]
		public DungeonFlameLook Flames;
		[Tooltip("How much the fires waver: 0 not at all, 1 as in a gale.")]
		[Range(0f, 1f)] public float Flicker;

		/// <summary>
		/// The air of one dungeon of this kit: thicker or thinner, warmer or colder, livelier or calmer than the kit says, drawn
		/// from the dungeon's seed, so that no two dungeons of a kind feel alike and every player in one sees the same. What the
		/// kit has none of stays away, what it is known for stays strong, and it is never too dark or too thick to play in.
		/// </summary>
		/// <param name="kit">Which of the dungeon's kits it is: each draws for itself.</param>
		public DungeonAir Varied(ulong seed, int kit)
		{
			var random = new DungeonRandom(DungeonRandom.Mix(seed, 7001UL + (ulong)kit));
			DungeonAir air = this;
			// One temper for all of it, so a thick haze comes with a high mist and a clear day with little of either.
			float heavy = random.Range(-1f, 1f);
			float By(float most) => Mathf.Pow(most, Mathf.Clamp(heavy * 0.65f + random.Range(-1f, 1f) * 0.5f, -1f, 1f));
			float tint = random.Range(-0.07f, 0.07f), bright = random.Range(-0.08f, 0.08f);
			air.Haze = Tinted(Haze, tint, bright);
			air.Mist = Tinted(Mist, tint, bright);
			if (HazeMetres > 0f)
			{
				// Fewer metres are more haze. What is murky as it is grows no murkier than two thirds of the kit's sight.
				air.HazeMetres = Mathf.Clamp(HazeMetres / By(1.5f), Mathf.Min(HazeMetres, 10f), 200f);
			}
			if (MistAmount > 0f)
			{
				air.MistAmount = Mathf.Clamp(MistAmount * By(1.55f), Mathf.Min(MistAmount, 0.04f), Mathf.Max(MistAmount, 0.85f));
				air.MistHeight = Mathf.Clamp(MistHeight * By(1.6f), 0.1f, Mathf.Max(MistHeight, 1.8f));
			}
			if (Drips > 0f)
			{
				air.Drips = Mathf.Clamp01(Drips * random.Range(0.6f, 1.5f));
			}
			air.Flicker = Mathf.Clamp01(Flicker * random.Range(0.75f, 1.3f));
			// Only ever a little brighter: the darkest corner of a kit is as dark as one can walk by.
			float light = random.Range(1f, 1.18f);
			air.Ambient = new Color(Ambient.r * light, Ambient.g * light, Ambient.b * light, Ambient.a);
			if (Motes == null || Motes.Length == 0)
			{
				return air;
			}
			// The array is the kit's own.
			air.Motes = (DungeonMotes[])Motes.Clone();
			float draught = Mathf.Pow(1.7f, random.Range(-1f, 1f));
			for (int i = 0; i < air.Motes.Length; i++)
			{
				DungeonMotes mote = air.Motes[i];
				mote.Density = Mathf.Clamp01(mote.Density * Mathf.Pow(1.6f, random.Range(-1f, 1f)));
				mote.Size = Mathf.Clamp(mote.Size * random.Range(0.85f, 1.2f), 0.001f, 3f);
				mote.Drift = Mathf.Clamp(mote.Drift * draught, 0f, 12f);
				mote.Swirl = Mathf.Clamp(mote.Swirl * random.Range(0.75f, 1.35f), 0f, 2f);
				if (mote.Fall > 0f && mote.Fall < 4f)
				{
					mote.Fall *= random.Range(0.85f, 1.2f);
				}
				air.Motes[i] = mote;
			}
			return air;
		}

		/// <summary>A colour moved a little towards warm or cold, and up or down.</summary>
		private static Color Tinted(Color colour, float warm, float bright) => new Color(
			Mathf.Clamp01(colour.r * (1f + bright + warm)), Mathf.Clamp01(colour.g * (1f + bright)), Mathf.Clamp01(colour.b * (1f + bright - warm)), colour.a);

		/// <summary>Plain still air in stone rooms: a little dust, torches.</summary>
		public static DungeonAir Still => new DungeonAir
		{
			Motes = new[] { DungeonMotes.Dust() },
			Haze = new Color(0.5f, 0.45f, 0.4f),
			Mist = new Color(0.6f, 0.62f, 0.65f),
			MistHeight = 0.6f,
			Ambient = new Color(0.13f, 0.115f, 0.11f),
			Bounce = 0.42f,
			Flicker = 0.35f,
		};
	}
}
