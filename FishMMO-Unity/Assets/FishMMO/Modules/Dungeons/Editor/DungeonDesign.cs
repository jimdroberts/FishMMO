#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What is seen through a dungeon's broken walls.</summary>
	public enum DungeonExterior
	{
		/// <summary>The planet's own ground where the dungeon's entrance is: its biomes, plants, water and horizon.</summary>
		Planet,
		/// <summary>A deep canyon.</summary>
		Canyon,
		/// <summary>Mountain peaks all round.</summary>
		Peaks,
		/// <summary>A wide valley far below.</summary>
		Valley,
		/// <summary>Only what <see cref="DungeonDesign.ExteriorPrefabs"/> and the scene's own "Exterior (yours)" object hold.</summary>
		Custom,
		/// <summary>No views: the dungeon is sealed.</summary>
		None,
	}

	/// <summary>
	/// One dungeon as it was asked for: everything needed to generate it again exactly, which place on the planet it belongs
	/// to, and the assets made for it. The dashboard's Dungeons page edits these; the baker reads them.
	/// </summary>
	[CreateAssetMenu(fileName = "New Dungeon Design", menuName = "FishMMO/World/Dungeon Design", order = 2)]
	public sealed class DungeonDesign : ScriptableObject
	{
		[Tooltip("The dungeon's scene name. Unique across every world, as every scene name is.")]
		public string SceneName;
		[Tooltip("The name players see.")]
		public string DisplayName;
		[TextArea(2, 5)]
		[Tooltip("Shown to players at the entrance.")]
		public string Description;

		[Header("Layout")]
		public DungeonSettings Settings = new DungeonSettings();
		[Tooltip("The number everything random is drawn from: the same seed and settings always give the same dungeon.")]
		public long Seed = 1;
		[Tooltip("Seeds somebody liked and wants to come back to.")]
		public List<long> KeptSeeds = new List<long>();

		[Header("Look")]
		[Tooltip("A theme from DungeonThemes, or empty to take the one that suits the biome at the entrance.")]
		public string Theme;
		public DungeonExterior Exterior = DungeonExterior.Planet;
		[Tooltip("Terrains or meshes of your own, laid round the dungeon with every bake. Their own positions are kept, measured from the start room's floor.")]
		public List<GameObject> ExteriorPrefabs = new List<GameObject>();
		[Tooltip("Caves and open country are shaped from the plan as the scene loads, which keeps a dungeon a few kilobytes. On, their shapes are saved with it: it loads faster and is many megabytes larger to download.")]
		public bool SaveSkins;

		[Header("Place on the planet")]
		[Tooltip("The world scene its entrance is in; empty for a dungeon with no entrance yet.")]
		public string HostScene;
		[Tooltip("The entrance's site in that scene (ScenePointOfInterest id), so a re-cut of the scene links it again.")]
		public string HostSite;
		public WorldBody Body;
		public WorldAtlasLayer Layer;
		public double Latitude;
		public double Longitude;
		[Tooltip("Which way the dungeon's north faces, degrees clockwise from the planet's.")]
		public float HeadingDegrees;

		[Header("Who is inside")]
		[Tooltip("What wanders the halls. Empty spawners are left for a person to fill when there is none.")]
		public List<GameObject> Enemies = new List<GameObject>();
		public List<GameObject> StrongEnemies = new List<GameObject>();
		public GameObject Boss;
		[Tooltip("The races that live there; the game makes a creature as big as its race. Each creature chosen above comes as any of them, and with none chosen the game's usual ones of these races are taken. Empty: the prefabs' own races.")]
		public List<RaceTemplate> Races = new List<RaceTemplate>();
		[Tooltip("The boss's race. Empty: its prefab's own, and with no boss chosen the first of the races.")]
		public RaceTemplate BossRace;

		[Header("Its entrance")]
		[Tooltip("The kind of entrance that leads in. Empty: picked from the land, the first kit and the site.")]
		public string EntranceFace;
		[Tooltip("The number the entrance is made from. 0: picked from the site.")]
		public ulong EntranceSeed;

		[Header("Made by the baker")]
		public DungeonTemplate Template;
		public WorldAtlasScene Entry;
		public string ScenePath;
		/// <summary>What somebody changed by hand in its built dungeon. Every build makes the same changes again.</summary>
		[HideInInspector] public DungeonHandBook Hand = new DungeonHandBook();

		/// <summary>The plan this design describes.</summary>
		public DungeonPlan Generate()
		{
			DungeonSettings settings = Settings.Clone();
			if (Exterior == DungeonExterior.None)
			{
				settings.Vistas = 0;
			}
			return DungeonGenerator.Generate(settings, unchecked((ulong)Seed));
		}
	}
}
#endif
