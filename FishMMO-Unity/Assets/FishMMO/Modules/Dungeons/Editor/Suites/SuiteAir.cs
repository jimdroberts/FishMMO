#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The airs the suites choose from. A biome takes the one nearest to its weather and changes what is its own about it with
	/// <see cref="Hazy"/>, <see cref="Misty"/>, <see cref="Lit"/> and <see cref="And"/>.
	/// </summary>
	public static class SuiteAir
	{
		// ── Under a roof ──────────────────────────────────────────────

		/// <summary>Still, dry and dusty.</summary>
		public static DungeonAir Dry(float dust = 0.35f)
		{
			DungeonAir air = DungeonAir.Still;
			air.Motes = new[] { DungeonMotes.Dust(dust) };
			return air;
		}

		/// <summary>Wet stone: drips, a little mist along the floor.</summary>
		public static DungeonAir Damp(float drips = 0.45f)
		{
			DungeonAir air = Make("1C2022", 0.38f, 0.35f, DungeonMotes.Dust(0.12f));
			air.Drips = drips;
			return air.Misty("8A979A", 0.18f, 0.5f);
		}

		/// <summary>Indoor cold: breath-still, glittering.</summary>
		public static DungeonAir Frost(float glitter = 0.4f) => Make("1E262E", 0.7f, 0.2f, DungeonMotes.FrostGlitter(glitter)).Misty("C4D6E2", 0.12f, 0.4f);

		/// <summary>Inside ice: what daylight comes through it is blue.</summary>
		public static DungeonAir BlueIce(float drips = 0.15f)
		{
			DungeonAir air = Make("1D3344", 0.8f, 0.15f, DungeonMotes.FrostGlitter(0.45f)).Hazy("5E93B8", 70f);
			air.Drips = drips;
			return air;
		}

		/// <summary>Burnt air: ash falling, sparks rising.</summary>
		public static DungeonAir Embers(float sparks = 0.25f) => Make("2A1712", 0.26f, 0.55f, DungeonMotes.Embers(sparks), DungeonMotes.Ash(0.25f)).Hazy("5A3426", 75f);

		/// <summary>Warm, green and alive.</summary>
		public static DungeonAir Growing(float spores = 0.3f)
		{
			DungeonAir air = Make("18211A", 0.36f, 0.3f, DungeonMotes.Spores(spores), DungeonMotes.Dust(0.12f));
			air.Drips = 0.35f;
			return air.Misty("7E9A80", 0.22f, 0.6f);
		}

		/// <summary>Lit by what grows or shines in it; the lamps are that same glow.</summary>
		public static DungeonAir Glow(string light, float specks = 0.4f)
		{
			Color colour = SuiteLooks.Colour(light);
			DungeonAir air = Make("15181E", 0.4f, 0.08f, DungeonMotes.Spores(specks));
			air.Ambient = new Color(0.05f + colour.r * 0.09f, 0.05f + colour.g * 0.09f, 0.055f + colour.b * 0.09f);
			air.Flames = DungeonFlameLook.Lamp;
			return air;
		}

		/// <summary>Gas along the floor, of that colour.</summary>
		public static DungeonAir Fumes(string gas, float amount = 0.35f)
		{
			Color colour = SuiteLooks.Colour(gas);
			return Make("221E18", 0.32f, 0.45f, DungeonMotes.Fumes(colour, amount), DungeonMotes.Dust(0.15f)).Hazy(gas, 65f).Misty(gas, 0.35f, 0.8f);
		}

		/// <summary>Hot wet air off boiling water.</summary>
		public static DungeonAir Steam(float amount = 0.4f)
		{
			DungeonAir air = Make("22242A", 0.5f, 0.3f, DungeonMotes.Fumes(new Color(0.85f, 0.88f, 0.9f), amount)).Hazy("A8B2B8", 50f).Misty("C8D0D4", 0.45f, 1.1f);
			air.Drips = 0.4f;
			return air;
		}

		// ── Under the sky ─────────────────────────────────────────────

		/// <summary>Clear air and a few leaves, or whatever falls there.</summary>
		public static DungeonAir Leaves(string colour, float amount = 0.1f) => Make("20221E", 0.42f, 0.5f, DungeonMotes.Leaves(SuiteLooks.Colour(colour), amount));

		/// <summary>An evening meadow.</summary>
		public static DungeonAir Dusk() => Make("1E221E", 0.4f, 0.4f, DungeonMotes.Fireflies(0.18f)).Misty("8E9C90", 0.2f, 0.5f);

		public static DungeonAir Snowfall(float amount = 0.45f) => Make("262C34", 0.8f, 0.55f, DungeonMotes.Snow(amount), DungeonMotes.FrostGlitter(0.15f)).Hazy("B4C2CE", 110f);

		/// <summary>Wind along the drifts and no far side to be seen.</summary>
		public static DungeonAir Blizzard(float amount = 0.6f) => Make("262C34", 0.8f, 0.9f, DungeonMotes.Snow(amount), DungeonMotes.BlownSnow(amount)).Hazy("C0CCD6", 45f);

		/// <summary>Sand off the dunes.</summary>
		public static DungeonAir Sand(float drift = 0.4f) => Make("2A231A", 0.48f, 0.5f, DungeonMotes.SandDrift(drift), DungeonMotes.Dust(0.25f)).Hazy("C4A274", 120f);

		public static DungeonAir AshFall(float amount = 0.45f) => Make("201C1A", 0.26f, 0.45f, DungeonMotes.Ash(amount), DungeonMotes.Embers(0.08f)).Hazy("4E4642", 80f);

		/// <summary>Bog and marsh.</summary>
		public static DungeonAir Mire(string mist = "7C8A72", float thick = 0.45f)
		{
			DungeonAir air = Make("1C2019", 0.33f, 0.35f, DungeonMotes.Fumes(SuiteLooks.Colour(mist), 0.2f), DungeonMotes.Fireflies(0.06f)).Hazy(mist, 70f).Misty(mist, thick, 1f);
			air.Drips = 0.2f;
			return air;
		}

		// ── Water, and none at all ────────────────────────────────────

		/// <summary>Halls the sea is held out of: air below, water beading through every joint.</summary>
		public static DungeonAir Sunken(string sea, float drips = 0.7f)
		{
			DungeonAir air = Make("14242C", 0.36f, 0.1f, DungeonMotes.Dust(0.1f)).Hazy(sea, 60f).Misty(sea, 0.3f, 0.5f);
			air.Drips = drips;
			air.Flames = DungeonFlameLook.Lamp;
			return air;
		}

		/// <summary>On the sea's own floor, with the water standing round it: how far one sees is the water's.</summary>
		public static DungeonAir Undersea(string sea, float metres, float bubbles = 0.2f)
		{
			DungeonAir air = Make("10222C", 0.35f, 0.05f, DungeonMotes.MarineSnow(0.4f), DungeonMotes.Bubbles(bubbles)).Hazy(sea, metres);
			air.Flames = DungeonFlameLook.Lamp;
			return air;
		}

		/// <summary>No air: hard shadows, no flame, and dust that hangs where a boot left it.</summary>
		public static DungeonAir Airless(float dust = 0.25f)
		{
			DungeonAir air = Make("1B1B1E", 0.4f, 0f, DungeonMotes.RegolithDust(dust));
			air.Flames = DungeonFlameLook.Lamp;
			return air;
		}

		// ── What is a place's own ─────────────────────────────────────

		public static DungeonAir Hazy(this DungeonAir air, string colour, float metres)
		{
			air.Haze = SuiteLooks.Colour(colour);
			air.HazeMetres = metres;
			return air;
		}

		public static DungeonAir Misty(this DungeonAir air, string colour, float amount, float height)
		{
			air.Mist = SuiteLooks.Colour(colour);
			air.MistAmount = amount;
			air.MistHeight = height;
			return air;
		}

		/// <summary>The light in the darkest corner.</summary>
		public static DungeonAir Lit(this DungeonAir air, string ambient)
		{
			air.Ambient = SuiteLooks.Colour(ambient);
			return air;
		}

		/// <summary>Steady lamps in place of flames, for air that feeds none or must not meet one.</summary>
		public static DungeonAir Lamps(this DungeonAir air)
		{
			air.Flames = DungeonFlameLook.Lamp;
			air.Flicker = 0.1f;
			return air;
		}

		public static DungeonAir And(this DungeonAir air, DungeonMotes motes)
		{
			var all = new DungeonMotes[(air.Motes?.Length ?? 0) + 1];
			air.Motes?.CopyTo(all, 0);
			all[all.Length - 1] = motes;
			air.Motes = all;
			return air;
		}

		private static DungeonAir Make(string ambient, float bounce, float flicker, params DungeonMotes[] motes)
		{
			DungeonAir air = DungeonAir.Still;
			air.Motes = motes ?? Array.Empty<DungeonMotes>();
			air.Ambient = SuiteLooks.Colour(ambient);
			air.Bounce = bounce;
			air.Flicker = flicker;
			return air;
		}
	}
}
#endif
