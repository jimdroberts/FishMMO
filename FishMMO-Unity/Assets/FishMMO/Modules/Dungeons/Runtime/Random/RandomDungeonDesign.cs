using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One of the dungeons a random design can turn into: a layout and the kits it is built from.</summary>
	[Serializable]
	public sealed class RandomDungeonVariant
	{
		public string Name;
		[Tooltip("How often it is picked next to the others.")]
		[Min(0f)] public float Weight = 1f;
		public DungeonSettings Settings = new DungeonSettings();
		[Tooltip("The kits it is built from, in the order the settings' mix names them; one when there is no mix.")]
		public List<DungeonKit> Kits = new List<DungeonKit>();
		[Tooltip("Who lives in this one. Empty: the design's own.")]
		public List<RandomDungeonCreature> Creatures = new List<RandomDungeonCreature>();
		[Tooltip("Its champions. Empty: the design's own.")]
		public List<RandomDungeonCreature> Champions = new List<RandomDungeonCreature>();
		[Tooltip("Its bosses. Empty: the design's own.")]
		public List<RandomDungeonCreature> Bosses = new List<RandomDungeonCreature>();
		[Tooltip("The races that live in this one. Empty: the design's own.")]
		public List<RaceTemplate> Races = new List<RaceTemplate>();
		[Tooltip("Its boss's race. Empty: the design's own.")]
		public RaceTemplate BossRace;
		/// <summary>Who lives there in the end, each with the size it has. Written whenever the design is built: a server has no races to look through.</summary>
		[HideInInspector] public RandomDungeonDwellers Dwellers = new RandomDungeonDwellers();
	}

	/// <summary>Something that lives in a random dungeon.</summary>
	[Serializable]
	public sealed class RandomDungeonCreature
	{
		public GameObject Prefab;
		[Tooltip("How often it is picked next to the others.")]
		[Range(0f, 1f)] public float Weight = 1f;
		[Tooltip("The race it comes as, whatever the design's are. Empty: any of the design's, or its prefab's own.")]
		public RaceTemplate Race;
		/// <summary>How tall and how wide it is at its largest, metres; 0 when nobody knows. Only filled in among a variant's <see cref="RandomDungeonVariant.Dwellers"/>.</summary>
		[HideInInspector] public float Height, Width;
	}

	/// <summary>Everybody who can stand in a variant, by where: the design's choices worked out against its races.</summary>
	[Serializable]
	public sealed class RandomDungeonDwellers
	{
		public List<RandomDungeonCreature> Creatures = new List<RandomDungeonCreature>();
		public List<RandomDungeonCreature> Champions = new List<RandomDungeonCreature>();
		public List<RandomDungeonCreature> Bosses = new List<RandomDungeonCreature>();
	}

	/// <summary>
	/// A dungeon that is made when it is entered: what it may look like, who lives there and when it changes. The server picks
	/// a seed, and it and every client build the same dungeon from it.
	/// </summary>
	/// <remarks>
	/// It has a small scene of its own to happen in (<see cref="SceneName"/>), because everything that leads to a dungeon, the
	/// entrance, the finder, the run and its difficulties, knows one by its scene. The Dungeons page of the dashboard makes it.
	/// </remarks>
	[CreateAssetMenu(fileName = "New Random Dungeon", menuName = "FishMMO/World/Random Dungeon", order = 5)]
	public sealed class RandomDungeonDesign : ScriptableObject
	{
		[Tooltip("The name of its scene. Entrances lead to it by this name.")]
		public string SceneName;
		public string DisplayName;
		[TextArea(2, 5)] public string Description;

		[Header("What it looks like")]
		[Tooltip("The dungeons it can turn into. One is picked for each run.")]
		public List<RandomDungeonVariant> Variants = new List<RandomDungeonVariant> { new RandomDungeonVariant() };
		[Tooltip("The biome whose suite its variants are taken from, by the asset's name. Empty: they are its own. The page copies the suite's presets here again every time it builds the scene.")]
		public string SuiteBiome;
		[Tooltip("The world scene of its entrance, when it belongs to one: it is then the one dungeon that suits the place, in the kit its entrance wears. Empty: any of the suite's.")]
		public string HostScene;
		[Tooltip("The entrance's site in that scene.")]
		public string HostSite;

		[Header("When it changes")]
		public RandomDungeonSeedRule Changes = RandomDungeonSeedRule.EveryRun;
		[Tooltip("The dungeon's own number: another number, other dungeons.")]
		public ulong Seed = 1;

		[Header("Who lives there")]
		public List<RandomDungeonCreature> Creatures = new List<RandomDungeonCreature>();
		public List<RandomDungeonCreature> Champions = new List<RandomDungeonCreature>();
		public List<RandomDungeonCreature> Bosses = new List<RandomDungeonCreature>();
		[Tooltip("The races that live there; the game makes a creature as big as its race. Each creature chosen above comes as any of them, and with none chosen the game's usual ones of these races are taken.")]
		public List<RaceTemplate> Races = new List<RaceTemplate>();
		[Tooltip("The boss's race. Empty: its prefab's own, and with no boss chosen the first of the races.")]
		public RaceTemplate BossRace;
		[Tooltip("The chest in its treasure rooms.")]
		public GameObject Chest;
		[Tooltip("The doors, seals, levers and traps it is furnished with.")]
		public RandomDungeonFixtures Fixtures;
		[Tooltip("What happens when the boss dies.")]
		public Trigger Completed;

		/// <summary>The number server and client know it by.</summary>
		public uint Id => RandomDungeonSeed.Named(SceneName);

		/// <summary>The seed's own part: the design's number and its name.</summary>
		public ulong Own => DungeonRandom.Mix(Seed, Id);

		/// <summary>Which variant a seed turns into, or -1 when there is none to pick.</summary>
		public int VariantOf(ulong seed)
		{
			// Whole numbers, so that no machine rounds its way to another dungeon.
			ulong whole = 0;
			foreach (RandomDungeonVariant variant in Variants)
			{
				whole += Usable(variant) ? Thousandths(variant.Weight) : 0;
			}
			if (whole == 0)
			{
				return -1;
			}
			ulong left = RandomDungeonSeed.ForChoice(seed) % whole;
			for (int i = 0; i < Variants.Count; i++)
			{
				ulong own = Usable(Variants[i]) ? Thousandths(Variants[i].Weight) : 0;
				if (left < own)
				{
					return i;
				}
				left -= own;
			}
			return -1;
		}

		private static ulong Thousandths(float weight) => (ulong)Mathf.Clamp(Mathf.RoundToInt(weight * 1000f), 1, 1000000);

		private static bool Usable(RandomDungeonVariant variant)
		{
			return variant != null && variant.Weight > 0f && variant.Settings != null && variant.Kits != null && variant.Kits.Count > 0 && !variant.Kits.Contains(null);
		}
	}
}
