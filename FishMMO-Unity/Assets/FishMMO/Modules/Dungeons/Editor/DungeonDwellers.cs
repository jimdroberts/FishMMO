#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One kind of creature a dungeon can hold: a prefab, the race it comes as, and how large that makes it.</summary>
	internal sealed class DungeonDweller
	{
		public GameObject Prefab;
		/// <summary>The race it is spawned as, or null for the prefab's own.</summary>
		public RaceTemplate Race;
		public float Weight = 1f;
		/// <summary>The prefab is copied for the race before it is used, as the point of interest table's rows ask.</summary>
		public bool Copied;
		public DungeonGuest Body;
	}

	/// <summary>
	/// Who stands where in a dungeon: the creatures and races a design names, a few for each room by the plan's seed, and each
	/// only where its body fits (<see cref="DungeonBodies"/>).
	/// </summary>
	/// <remarks>
	/// The race is what makes an NPC as large as it is: one with the people's shared body is given its race's height, capsule,
	/// hitboxes and model when it is spawned (NPC.SizeBody). A beast has a body of its own, so it is given no race and
	/// keeps its size.
	/// </remarks>
	internal static class DungeonDwellers
	{
		/// <summary>The most kinds of one race in a pack.</summary>
		private const int KindsInAPack = 3;
		private const ulong Salt = 0x4477656C6C657273UL;

		/// <summary>
		/// Everybody a design has for a role: the prefabs it names, each as every one of its races, or with none named the
		/// table's own of each race. A design that names neither has the races its kits are the home of, or else the theme's. Nothing is made or copied here.
		/// </summary>
		public static List<DungeonDweller> Of(DungeonDesign design, PointOfInterestNpcRole role, PointOfInterestNpcTable table, List<string> notes = null)
		{
			bool boss = role == PointOfInterestNpcRole.Boss;
			var prefabs = new List<GameObject>();
			if (boss)
			{
				prefabs.Add(design.Boss);
			}
			else
			{
				prefabs.AddRange(role == PointOfInterestNpcRole.Elite ? design.StrongEnemies : design.Enemies);
			}
			prefabs.RemoveAll(prefab => prefab == null || !prefab.TryGetComponent(out Nucleus.Integrations.Unity.Systems.NetworkSystemObject _));
			var races = new List<RaceTemplate>();
			foreach (RaceTemplate race in design.Races)
			{
				if (race != null && !races.Contains(race))
				{
					races.Add(race);
				}
			}
			if (boss)
			{
				// A boss that was chosen is what it is; the races only say what the game's usual one comes as.
				RaceTemplate own = design.BossRace != null ? design.BossRace : prefabs.Count == 0 && races.Count > 0 ? races[0] : null;
				races.Clear();
				if (own != null)
				{
					races.Add(own);
				}
			}

			var found = new List<DungeonDweller>();
			foreach (GameObject prefab in prefabs)
			{
				if (races.Count == 0 || !TakesRace(prefab))
				{
					found.Add(new DungeonDweller { Prefab = prefab, Body = DungeonWho.Of(prefab) });
					continue;
				}
				foreach (RaceTemplate race in races)
				{
					found.Add(new DungeonDweller { Prefab = prefab, Race = race, Body = Named(DungeonWho.Of(prefab, race), race) });
				}
			}
			if (found.Count > 0)
			{
				return found;
			}
			if (races.Count == 0)
			{
				// Whoever its kits are the home of, as the page says, so far as the game has them in this role. One people has one boss.
				races.AddRange(DungeonWho.Suiting(design.Settings).FindAll(race => table.Find(race.NamingKey, race.Category, role) != null));
				if (boss && races.Count > 1)
				{
					races.RemoveRange(1, races.Count - 1);
				}
			}
			if (races.Count == 0)
			{
				RaceTemplate people = ThemeRace(DungeonThemes.Of(design), notes);
				if (people == null)
				{
					return found;
				}
				races.Add(people);
			}
			foreach (RaceTemplate race in races)
			{
				PointOfInterestNpcEntry row = table.Find(race.NamingKey, race.Category, role);
				if (row == null)
				{
					notes?.Add($"The game has no {role} of the {race.name} race yet.");
					continue;
				}
				foreach (PointOfInterestNpcChoice choice in row.Choices)
				{
					if (choice?.Prefab == null || choice.Weight <= 0f || !choice.Prefab.TryGetComponent(out Nucleus.Integrations.Unity.Systems.NetworkSystemObject _))
					{
						continue;
					}
					bool takes = TakesRace(choice.Prefab);
					found.Add(new DungeonDweller
					{
						Prefab = choice.Prefab,
						Race = takes ? race : null,
						Weight = choice.Weight,
						Copied = takes && row.CloneForRace,
						Body = takes ? Named(DungeonWho.Of(choice.Prefab, race), race) : DungeonWho.Of(choice.Prefab),
					});
				}
			}
			return found;
		}

		/// <summary>Whether a prefab becomes another people when it is given another race: a beast's body is its own.</summary>
		private static bool TakesRace(GameObject prefab)
		{
			return prefab.TryGetComponent(out CharacterPositionHistory history) && history.HitboxModelKey == HitboxTrackLibrary.MaleBody
				&& !(prefab.TryGetComponent(out NPC npc) && npc.Wildlife != null);
		}

		private static DungeonGuest Named(DungeonGuest body, RaceTemplate race) => new DungeonGuest(race.name, body.Height, body.Width);

		/// <summary>The first of a theme's races that the project has, or null and a note.</summary>
		private static RaceTemplate ThemeRace(DungeonTheme theme, List<string> notes)
		{
			foreach (string wanted in theme.Races)
			{
				RaceTemplate found = DungeonWho.Race(wanted);
				if (found != null)
				{
					return found;
				}
			}
			notes?.Add($"None of the races of the theme '{theme.Name}' is in the project; its spawners are left empty for you to fill.");
			return null;
		}

		// ── Whether they fit ─────────────────────────────────────────

		/// <summary>
		/// Why a design's creatures cannot live in its plan, naming each that fits nowhere it is meant to be, or null. One that
		/// fits its room and not the doors is no reason: it stays in there.
		/// </summary>
		public static string Refusal(DungeonDesign design, DungeonPlan plan)
		{
			PointOfInterestNpcTable table = PointOfInterestNpcTable.LoadOrDefaults();
			float scale = DungeonScale.Of(plan.Settings);
			var said = new HashSet<string>(StringComparer.Ordinal);
			var wrong = new List<string>();
			void Check(PointOfInterestNpcRole role, Predicate<DungeonSpace> stands, string where)
			{
				List<DungeonSpace> spaces = plan.Spaces.FindAll(space => space.IsRoom && stands(space));
				if (spaces.Count == 0)
				{
					return;
				}
				float highest = 0f;
				foreach (DungeonSpace space in spaces)
				{
					foreach (Cell c in space.Floors)
					{
						highest = Mathf.Max(highest, DungeonBodies.Ceiling(plan, c, scale));
					}
				}
				string room = float.IsPositiveInfinity(highest) ? "which is open to the sky but too narrow" : $"which is {DungeonSizes.Metres(highest)} m high{(spaces.Count > 1 ? " at its highest" : string.Empty)}";
				foreach (DungeonDweller one in Of(design, role, table))
				{
					DungeonGuest body = one.Body;
					if (body.Known && !spaces.Exists(space => DungeonBodies.Fits(plan, space, body.Height, body.Width, scale, out _)) && said.Add(body.Name + role))
					{
						wrong.Add($"{body.Name} ({DungeonSizes.Metres(body.Height)} m tall, {DungeonSizes.Metres(body.Width)} m wide) does not fit {where}, {room}.");
					}
				}
			}
			Check(PointOfInterestNpcRole.MonsterPack, space => space.Role == RoomRole.Normal || space.Role == RoomRole.MiniBoss, "any room");
			Check(PointOfInterestNpcRole.Elite, space => space.Role == RoomRole.MiniBoss, "the room of any champion");
			Check(PointOfInterestNpcRole.Boss, space => space.Id == plan.BossSpace, "the boss's room");
			return wrong.Count == 0 ? null : "This dungeon is too small for those who are to live in it, so it is not built. " + string.Join(" ", wrong)
				+ " Make the dungeon for their size, or choose others.";
		}

		// ── Who stands in one room ───────────────────────────────────

		/// <summary>
		/// Those for one spawner: of one race, so a room holds one people, a few kinds of it for a pack and one for anybody who
		/// stands alone. The same for the same plan. Empty when none of them fits the room.
		/// </summary>
		/// <param name="number">Which of the dungeon's spawners it is.</param>
		public static List<DungeonDweller> Pick(DungeonPlan plan, DungeonSpace space, List<DungeonDweller> from, bool pack, int number)
		{
			float scale = DungeonScale.Of(plan.Settings);
			List<DungeonDweller> fit = from.FindAll(one => !one.Body.Known || DungeonBodies.Fits(plan, space, one.Body.Height, one.Body.Width, scale, out _));
			var picked = new List<DungeonDweller>();
			if (fit.Count == 0)
			{
				return picked;
			}
			var random = new DungeonRandom(DungeonRandom.Mix(DungeonRandom.Mix(plan.Seed, Salt), (ulong)number + 1UL));
			// Races first, each as likely as the next, however many kinds there are of it.
			var races = new List<RaceTemplate>();
			foreach (DungeonDweller one in fit)
			{
				if (!races.Contains(one.Race))
				{
					races.Add(one.Race);
				}
			}
			// Drawn from the room, so all the packs and watchers in it are one people.
			RaceTemplate race = new DungeonRandom(DungeonRandom.Mix(DungeonRandom.Mix(plan.Seed, Salt), ulong.MaxValue - (ulong)space.Id)).Pick(races);
			fit.RemoveAll(one => one.Race != race);
			for (int most = pack ? KindsInAPack : 1; most > 0 && fit.Count > 0; most--)
			{
				float whole = 0f;
				fit.ForEach(one => whole += one.Weight);
				float left = random.Value() * whole;
				int at = 0;
				while (at < fit.Count - 1 && (left -= fit[at].Weight) >= 0f)
				{
					at++;
				}
				picked.Add(fit[at]);
				fit.RemoveAt(at);
			}
			return picked;
		}

		/// <summary>
		/// The spawner entries for those picked, copying prefabs for their race where that is asked. One too large for the doors
		/// is kept in the room.
		/// </summary>
		public static List<SpawnableSettings> Entries(DungeonOutlook outlook, DungeonSpace space, List<DungeonDweller> picked, List<string> notes)
		{
			float heaviest = 0f;
			picked.ForEach(one => heaviest = Mathf.Max(heaviest, one.Weight));
			var entries = new List<SpawnableSettings>();
			foreach (DungeonDweller one in picked)
			{
				GameObject prefab = one.Copied ? PointOfInterestNpcTable.CloneForRace(one.Prefab, one.Race, notes) : one.Prefab;
				var entry = new NPCSpawnableSettings
				{
					NetworkObject = prefab.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>(),
					SpawnChance = Mathf.Clamp01(one.Weight / heaviest),
					FactionOverride = one.Race,
				};
				if (one.Body.Known && DungeonBodies.Check(outlook.Plan, space, one.Body.Height, one.Body.Width, outlook.Scale) == DungeonStay.KeptIn)
				{
					entry.StaysIn = Inside(outlook, space, one.Body.Width * 0.5f);
				}
				entries.Add(entry);
			}
			return entries;
		}

		/// <summary>A room's cells as a box in the world, short of the walls by a body's half width.</summary>
		private static Bounds Inside(DungeonOutlook outlook, DungeonSpace space, float shy)
		{
			var box = new Bounds();
			bool any = false;
			foreach (Cell c in space.Floors)
			{
				var cell = new Bounds(outlook.World(c) + Vector3.up * (outlook.StoreyMetres * 0.5f), new Vector3(outlook.CellMetres, outlook.StoreyMetres, outlook.CellMetres));
				if (any)
				{
					box.Encapsulate(cell);
				}
				else
				{
					box = cell;
					any = true;
				}
			}
			// Down to the ground under its feet too, which lies on the box's own edge.
			Vector3 size = box.size - new Vector3(shy, 0f, shy) * 2f;
			box.size = new Vector3(Mathf.Max(0.1f, size.x), size.y + 1f, Mathf.Max(0.1f, size.z));
			return box;
		}
	}
}
#endif
