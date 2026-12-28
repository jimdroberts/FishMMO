#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// One biome's suite as it is written in the lists: its land and masonry once, its kits over them, its ready-made
	/// dungeons. <see cref="BiomeSuites"/> has one for every biome.
	/// </summary>
	public sealed class BiomeSuite
	{
		public readonly string Biome, About;
		public readonly List<KitRecipe> Recipes = new List<KitRecipe>();
		public readonly List<SuitePreset> Presets = new List<SuitePreset>();

		private readonly List<string> races;
		private readonly List<string> keys = new List<string>();
		private string rock, cliff, ground, under, path, wall, pave, trim, wood;

		/// <param name="races">Naming keys of who lives in this land's dungeons, the likeliest first.</param>
		public BiomeSuite(string biome, string about, string races)
		{
			Biome = biome;
			About = about;
			this.races = List(races);
		}

		// ── What it is made of ────────────────────────────────────────

		/// <param name="rock">What its caves are hollowed out of.</param>
		/// <param name="cliff">The walls round its open ground.</param>
		/// <param name="under">What lies on a cave's floor.</param>
		public BiomeSuite Land(string rock, string cliff, string ground, string under, string path)
		{
			this.rock = rock;
			this.cliff = cliff;
			this.ground = ground;
			this.under = under;
			this.path = path;
			return this;
		}

		public BiomeSuite Masonry(string wall, string pave, string trim, string wood = "Timber")
		{
			this.wall = wall;
			this.pave = pave;
			this.trim = trim;
			this.wood = wood;
			return this;
		}

		// ── Its kits ──────────────────────────────────────────────────

		public BiomeSuite Built(string name, string about, KitShape shape, DungeonAir air, float wear, string dressing, string uses, string finish = "None", string fire = null, string key = "built")
		{
			KitRecipe kit = Kit(key, SpaceForm.Built, name, about, shape, air, wear, dressing, uses, finish, fire);
			Dress(kit, pave, pave, wall, trim, wall, wall);
			Cut(kit);
			return this;
		}

		public BiomeSuite Cave(string name, string about, KitShape shape, DungeonAir air, float wear, string dressing, string uses = "Den", string finish = "None", string fire = null, string key = "cave")
		{
			KitRecipe kit = Kit(key, SpaceForm.Cave, name, about, shape, air, wear, dressing, uses, finish, fire);
			Dress(kit, under, rock, rock, rock, rock, rock);
			return this;
		}

		public BiomeSuite Open(string name, string about, KitShape shape, DungeonAir air, float wear, string dressing, string uses = "Den", string finish = "None", string fire = null, string key = "open")
		{
			KitRecipe kit = Kit(key, SpaceForm.Open, name, about, shape, air, wear, dressing, uses, finish, fire);
			Dress(kit, ground, path, cliff, rock, rock, rock);
			return this;
		}

		/// <summary>Another look for one surface of the kit just written.</summary>
		public BiomeSuite Face(DungeonSurface surface, string look)
		{
			KitRecipe kit = Recipes[Recipes.Count - 1];
			kit.Surfaces.RemoveAll(s => s.Surface == surface);
			kit.Surfaces.Add(SuiteLooks.Surface(surface, look));
			if (kit.Form == SpaceForm.Built)
			{
				Cut(kit);
			}
			return this;
		}

		/// <summary>Other shapes than its walls' for the kit just written.</summary>
		public BiomeSuite Shapes(KitShape ceilings, KitShape floors, KitShape pillars)
		{
			KitRecipe kit = Recipes[Recipes.Count - 1];
			kit.Ceilings = ceilings;
			kit.Floors = floors;
			kit.Pillars = pillars;
			return this;
		}

		private KitRecipe Kit(string key, SpaceForm form, string name, string about, KitShape shape, DungeonAir air, float wear, string dressing, string uses, string finish, string fire)
		{
			var kit = new KitRecipe
			{
				Id = Biome + " - " + char.ToUpperInvariant(key[0]) + key.Substring(1),
				Name = name,
				About = about,
				Form = form,
				// One set of textures for the whole biome: a dungeon that goes from its halls to its caves loads it once.
				Textures = Biome,
				Walls = shape,
				Ceilings = shape,
				Floors = shape,
				Pillars = shape,
				Wear = wear,
				Dressing = List(dressing),
				Uses = List(uses),
				Races = new List<string>(races),
				Lands = new List<string> { Biome },
				Finish = finish,
				Fire = fire == null ? Color.white : SuiteLooks.Colour(fire),
				Air = air,
			};
			keys.Add(key);
			Recipes.Add(kit);
			return kit;
		}

		/// <summary>Whatever a built kit cuts its own joints into is of one stone.</summary>
		private static void Cut(KitRecipe kit)
		{
			for (int i = 0; i < kit.Surfaces.Count; i++)
			{
				if (KitMasonry.Cut(kit.Surfaces[i].Surface))
				{
					kit.Surfaces[i] = KitMasonry.Dressed(kit.Surfaces[i]);
				}
			}
		}

		private void Dress(KitRecipe kit, string floor, string steps, string walls, string posts, string ceiling, string rubble)
		{
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Floor, floor));
			// A shade off the floor, so an edge is seen before it is stepped over.
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Steps, steps, 0.9f));
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Wall, walls));
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Trim, posts, 0.94f));
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Ceiling, ceiling, 0.8f));
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Wood, wood));
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Rubble, rubble, 0.92f));
			kit.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Rock, rock));
		}

		// ── Its ready-made dungeons ───────────────────────────────────

		/// <param name="plan">The layout: see <see cref="SuitePlans"/>.</param>
		/// <param name="mix">The kits by their keys, each with its share in hundredths and where it lies, and how often they change: <c>"built 50 start, cave 30, open 20 end; 4"</c>.</param>
		/// <param name="who">Who lives there and, behind a &gt;, who waits at the end; the suite's own races when nobody is named before it.</param>
		public BiomeSuite Preset(string name, string about, string plan, string mix, string who, string uses = null)
		{
			DungeonSettings settings = SuitePlans.Read(plan);
			settings.Mix = ReadMix(mix);
			string[] sides = who.Split('>');
			List<string> livers = List(sides[0]);
			Presets.Add(new SuitePreset
			{
				Name = name,
				About = about,
				Size = SuitePlans.SizeOf(settings),
				Settings = settings,
				Races = livers.Count > 0 ? livers : new List<string>(races),
				Boss = sides.Length > 1 ? sides[1].Trim() : null,
				Uses = List(uses),
			});
			return this;
		}

		private DungeonMix ReadMix(string text)
		{
			string[] halves = text.Split(';');
			string[] parts = halves[0].Split(',');
			// Never less often than it takes to go through them all.
			var mix = new DungeonMix { Changes = halves.Length > 1 ? SuitePlans.Whole(halves[1].Trim()) : parts.Length - 1 };
			foreach (string part in parts)
			{
				string[] words = SuitePlans.Words(part);
				int kit = keys.IndexOf(words[0]);
				if (kit < 0)
				{
					throw new FormatException($"{Biome} has no kit '{words[0]}'.");
				}
				MixPlace where = MixPlace.Anywhere;
				if (words.Length > 2 && !Enum.TryParse(words[2], true, out where))
				{
					throw new FormatException($"'{words[2]}' in {Biome} is no part of a dungeon.");
				}
				mix.Kits.Add(new DungeonMixKit(Recipes[kit].Address, SuitePlans.Whole(words[1]) / 100f, where, Recipes[kit].Form));
			}
			return mix;
		}

		// ── As the suite's asset has it ───────────────────────────────

		/// <summary>
		/// The kits as the suite lists them. How often, how much and where come from the presets: a kit that opens three of them
		/// opens the made-up ones as well. The kit there is most of may stand anywhere, since every dungeon needs one that does.
		/// </summary>
		public List<SuiteKit> Kits()
		{
			var kits = new List<SuiteKit>();
			int most = 0;
			var wholes = new int[Recipes.Count];
			for (int i = 0; i < Recipes.Count; i++)
			{
				KitRecipe recipe = Recipes[i];
				int uses = 0, share = 0;
				var places = new int[(int)MixPlace.Secret + 1];
				foreach (SuitePreset preset in Presets)
				{
					foreach (DungeonMixKit kit in preset.Settings.Mix.Kits)
					{
						if (kit.Kit == recipe.Address)
						{
							uses++;
							share += Mathf.RoundToInt(kit.Share * 100f);
							places[(int)kit.Where]++;
						}
					}
				}
				int where = 0;
				for (int p = 1; p < places.Length; p++)
				{
					where = places[p] > places[where] ? p : where;
				}
				wholes[i] = share;
				// Open ground alone makes no dungeon: something has to have a roof.
				if (recipe.Form != SpaceForm.Open && (wholes[i] > wholes[most] || Recipes[most].Form == SpaceForm.Open))
				{
					most = i;
				}
				kits.Add(new SuiteKit
				{
					Kit = recipe.Address,
					Name = recipe.Name,
					Form = recipe.Form,
					Weight = uses * 100 / Mathf.Max(1, Presets.Count) / 100f,
					Share = uses == 0 ? 0f : share / uses / 100f,
					Where = (MixPlace)where,
				});
			}
			kits[most].Where = MixPlace.Anywhere;
			return kits;
		}

		private static List<string> List(string text)
		{
			var list = new List<string>();
			foreach (string part in (text ?? string.Empty).Split(','))
			{
				if (part.Trim().Length > 0)
				{
					list.Add(part.Trim());
				}
			}
			return list;
		}
	}
}
#endif
