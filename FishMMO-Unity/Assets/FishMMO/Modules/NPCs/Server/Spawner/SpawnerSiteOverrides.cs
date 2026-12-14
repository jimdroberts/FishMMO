using System;
using FishMMO.Shared;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// What a settlement's current holder changes about one of its town-people spawners: nothing, another race, another
	/// side, only its garrison, or nobody at all. The default value changes nothing.
	/// </summary>
	public struct SiteSpawnOverride
	{
		/// <summary>The spawner spawns nothing (the settlement was sacked and nobody holds the ruin).</summary>
		public bool Suppressed;

		/// <summary>The race its NPCs spawn as instead of the one baked into the entries (the occupier); null keeps theirs.</summary>
		public RaceTemplate Race;

		/// <summary>
		/// The faction every NPC it spawns fights for (<c>IFactionController.SetAllegiance</c>), instead of the entry's own: a
		/// ruin's squatters of an outlaw faction (Brigands). Null keeps the entry's. Typed as the core
		/// <see cref="CachedScriptableObject"/>, as <see cref="NPCSpawnableSettings.Allegiance"/> is, so the spawner names no
		/// Factions type.
		/// </summary>
		public CachedScriptableObject Allegiance;

		/// <summary>
		/// Only the settlement's garrison spawns: a spawner whose ward duty is Guard or Patrol spawns (with
		/// <see cref="Race"/> and <see cref="Allegiance"/> applied); a Civilian one (townsfolk and every service NPC) spawns
		/// nothing. A ruin held by squatters.
		/// </summary>
		public bool GarrisonOnly;

		/// <summary>True when the override changes nothing.</summary>
		public bool IsNone => !Suppressed && Race == null && Allegiance == null && !GarrisonOnly;
	}

	/// <summary>
	/// The seam between the spawners and whatever decides who holds a settlement (the Settlements module). The NPCs module
	/// names nothing of settlements: a module that changes towns installs <see cref="Resolver"/>, and a spawner asks it, by
	/// its scene instance and site id, before it spawns.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Which spawners ask.</b> Only a settlement's own people: a spawner whose baked ward (<see cref="NPCWardSettings"/>)
	/// is enabled with a duty (Civilian, Guard, Patrol). The cut writes a ward on exactly those spawners of a lived-in,
	/// non-hostile site (the town watch pass: townsfolk and every service NPC Civilian, the guards Guard, the perimeter
	/// riders Patrol), and leaves a hostile camp's pack, elite and boss, wildlife and gathering nodes without one. Nothing
	/// new has to be baked to tell them apart.
	/// </para>
	/// <para>
	/// <b>Which site.</b> The site id is read from the spawner's baked name, which the cut forms as
	/// <c>"&lt;site&gt; &lt;what&gt; [&lt;id as 8 hex digits&gt;]"</c> (the site record's id, the id the scene's
	/// <c>ScenePointOfInterest</c> carries). Parsed once per spawner, when its runtime is made.
	/// </para>
	/// <para>
	/// <b>Cheap.</b> A spawner caches its answer and asks again only when <see cref="Version"/> has moved, which happens
	/// when a settlement changes hands (<see cref="Invalidate"/>, <see cref="SpawnerHost.RefreshSite"/>) or the resolver is
	/// replaced: a spawn reads two ints in the steady state.
	/// </para>
	/// </remarks>
	public static class SpawnerSiteOverrides
	{
		private static Func<Scene, int, SiteSpawnOverride> resolver;

		/// <summary>
		/// The installed resolver: the override for site <c>siteId</c> of a scene instance. Null (nothing installed) changes
		/// nothing. Setting it invalidates every cached answer.
		/// </summary>
		public static Func<Scene, int, SiteSpawnOverride> Resolver
		{
			get => resolver;
			set
			{
				resolver = value;
				Invalidate();
			}
		}

		/// <summary>Moves on whenever an answer may have changed; spawners compare it with the one they cached at.</summary>
		public static int Version { get; private set; }

		/// <summary>Tells every spawner its cached answer may be stale. Main thread.</summary>
		public static void Invalidate()
		{
			unchecked
			{
				Version++;
			}
		}

		/// <summary>The override for <paramref name="siteId"/> in <paramref name="scene"/>; nothing when no resolver is installed or it throws.</summary>
		public static SiteSpawnOverride Resolve(Scene scene, int siteId)
		{
			Func<Scene, int, SiteSpawnOverride> current = resolver;
			if (current == null)
			{
				return default;
			}
			try
			{
				return current(scene, siteId);
			}
			catch (Exception ex)
			{
				FishMMO.Logging.Log.Error("SpawnerSiteOverrides", $"The settlement resolver threw for site {siteId}; the spawner keeps its own race.", ex);
				return default;
			}
		}

		/// <summary>
		/// Whether a spawner spawns a settlement's own people: its ward is enabled with a duty. Camps' packs, elites and bosses,
		/// wildlife and nodes carry no ward.
		/// </summary>
		public static bool IsTownPeople(SpawnerDefinition definition)
		{
			NPCWardSettings ward = definition?.Ward;
			return ward != null && ward.Enabled && ward.Duty != NPCWardDuty.None;
		}

		/// <summary>
		/// Whether a town-people spawner with ward duty <paramref name="duty"/> spawns nothing under <paramref name="value"/>:
		/// suppressed (nobody holds the site), or garrison only and the spawner is not a guard's or a patrol's. Pure.
		/// </summary>
		/// <param name="value">The site's override.</param>
		/// <param name="duty">The spawner's ward duty.</param>
		/// <returns>True when nothing spawns.</returns>
		public static bool SpawnsNothing(in SiteSpawnOverride value, NPCWardDuty duty)
		{
			if (value.Suppressed)
			{
				return true;
			}
			return value.GarrisonOnly && duty != NPCWardDuty.Guard && duty != NPCWardDuty.Patrol;
		}

		/// <summary>
		/// The faction an NPC from an entry fights for: the site's <see cref="SiteSpawnOverride.Allegiance"/> when it names
		/// one, else the entry's own (which may be null: its race's). Pure.
		/// </summary>
		/// <param name="siteAllegiance">The override's allegiance, or null.</param>
		/// <param name="entryAllegiance">The entry's allegiance, or null.</param>
		/// <returns>The faction to set.</returns>
		public static CachedScriptableObject AllegianceFor(CachedScriptableObject siteAllegiance, CachedScriptableObject entryAllegiance)
		{
			return siteAllegiance != null ? siteAllegiance : entryAllegiance;
		}

		/// <summary>
		/// The settlement site a town-people spawner belongs to, or -1 for any other spawner (or one whose name carries no id).
		/// </summary>
		public static int SiteIdOf(SpawnerDefinition definition)
		{
			if (!IsTownPeople(definition) || !TryParseSiteId(definition.Name, out int siteId))
			{
				return -1;
			}
			return siteId;
		}

		/// <summary>
		/// Reads the site id from a name the cut gave a site's object: the hex digits between the last <c>[</c> and a closing
		/// <c>]</c> at the end ("Ashford Guard Spawner [0000002a]" is 42; "[ffffffd6]" is -42, the id written as unsigned).
		/// Allocation-free.
		/// </summary>
		/// <param name="name">The object's name.</param>
		/// <param name="siteId">The site id when found.</param>
		/// <returns>False when the name does not end in a bracketed hex id of 1 to 8 digits.</returns>
		public static bool TryParseSiteId(string name, out int siteId)
		{
			siteId = -1;
			if (string.IsNullOrEmpty(name))
			{
				return false;
			}
			int end = name.Length - 1;
			while (end >= 0 && char.IsWhiteSpace(name[end]))
			{
				end--;
			}
			if (end < 2 || name[end] != ']')
			{
				return false;
			}
			int open = name.LastIndexOf('[', end);
			int digits = end - open - 1;
			if (open < 0 || digits < 1 || digits > 8)
			{
				return false;
			}
			uint value = 0;
			for (int i = open + 1; i < end; i++)
			{
				int nibble = HexValue(name[i]);
				if (nibble < 0)
				{
					return false;
				}
				value = (value << 4) | (uint)nibble;
			}
			siteId = unchecked((int)value);
			return true;
		}

		private static int HexValue(char c)
		{
			if (c >= '0' && c <= '9')
			{
				return c - '0';
			}
			if (c >= 'a' && c <= 'f')
			{
				return c - 'a' + 10;
			}
			if (c >= 'A' && c <= 'F')
			{
				return c - 'A' + 10;
			}
			return -1;
		}
	}
}
