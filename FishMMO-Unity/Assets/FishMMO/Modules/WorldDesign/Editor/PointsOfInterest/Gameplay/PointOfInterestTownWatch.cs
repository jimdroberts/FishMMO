#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared.NameGeneration;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// The town watch's half in the cut: every settlement's NPC spawners carry their ward (the settlement they belong to and
	/// their duty in its watch), and every settlement gets a mounted perimeter patrol riding a loop just outside its edge.
	/// </summary>
	/// <remarks>
	/// <para><b>When.</b> On <see cref="PointOfInterestGenerator.Placed"/>, after every site of the scene is built (its template
	/// features, its builders and its seated service NPCs): a cut, a repaint and Regenerate POIs alike. The maintenance tool
	/// (<see cref="TownWatchPlacementTool"/>) runs the same <see cref="Apply"/> on scenes already cut.</para>
	/// <para><b>Which sites.</b> Those that keep service NPCs (<see cref="PointOfInterestServiceNpcs.Keeps"/>): every place
	/// people live and every keep, castle and fortress; never a hostile one.</para>
	/// <para><b>Wards.</b> Each spawner under the site is given its duty by <see cref="DutyOf"/>: the guards' spawner Guard, the
	/// townsfolk's and every service NPC's (merchants, bankers, smiths, the stablemaster, a module's) Civilian, the patrol
	/// Patrol; anything else (a gathering node, wildlife) is left alone. One settlement's spawners share its id
	/// (<see cref="WardIdOf"/>, its unlock index), name, centre and radius.</para>
	/// <para><b>The patrol.</b> One spawner of the site's guards (its guard spawner's own entries, else the NPC table's guard
	/// row for the site's race), <see cref="PatrolCount"/> of them by the settlement's size, each riding its race's mount
	/// (<see cref="TownWatchMounts"/>), round the loop <see cref="PerimeterPatrolRoute"/> draws on the ground the scene's
	/// probe allows (<see cref="TownWatchGround"/>). No loop, no patrol, and a note.</para>
	/// <para><b>Idempotent.</b> Every write compares first: a second run over the same scene changes nothing, and an existing
	/// patrol is brought up to date in place rather than made again.</para>
	/// </remarks>
	[InitializeOnLoad]
	public static class PointOfInterestTownWatch
	{
		/// <summary>What the patrol's spawner is called after the site's name ("&lt;site&gt; Perimeter Patrol Spawner [id]").</summary>
		public const string PatrolWhat = "Perimeter Patrol Spawner";

		/// <summary>Half the width of the box the patrol spawns in round the loop's first point, metres.</summary>
		public const float PatrolSpawnAreaMetres = 3.0f;

		/// <summary>The most riders a patrol has (a capital's).</summary>
		public const int MaxPatrolCount = 4;

		static PointOfInterestTownWatch()
		{
			PointOfInterestGenerator.Placed += OnPlaced;
		}

		private static void OnPlaced(Scene scene, ScenePointsOfInterest points, List<string> notes)
		{
			Apply(scene, points, notes);
		}

		// ── Rules ─────────────────────────────────────────────────

		/// <summary>Whether a site has a ward (a town watch): it keeps service NPCs, so it is lived in and not hostile.</summary>
		public static bool HasWard(PointOfInterestRecord record) => PointOfInterestServiceNpcs.Keeps(record);

		/// <summary>
		/// A settlement's ward id, unique within its scene and stable across re-cuts: its unlock index, which every templated
		/// site is given and a re-cut keeps. A site without one (never a templated settlement) takes an id from its site id
		/// above every unlock index, so it can never meet one.
		/// </summary>
		public static int WardIdOf(PointOfInterestRecord record)
		{
			if (record == null)
			{
				return -1;
			}
			if (WaypointUnlockMask.IsValidIndex(record.UnlockIndex))
			{
				return record.UnlockIndex;
			}
			return WaypointUnlockMask.MaxIndex + 1 + (int)((uint)record.Id % 0x3FFFFFFFu);
		}

		/// <summary>
		/// A spawner's duty in its settlement's watch, from the name the cut gave it and what it spawns: the patrol Patrol, the
		/// guards Guard, a hostile pack, elite or boss None, anything else that spawns people (townsfolk, every service NPC)
		/// Civilian, and anything else (nodes, beasts) None.
		/// </summary>
		/// <param name="spawnerName">The spawner's object name ("&lt;site&gt; &lt;what&gt; Spawner [id]").</param>
		/// <param name="spawnsPeople">Whether every NPC it spawns is a person (an NPC that is not wildlife).</param>
		public static NPCWardDuty DutyOf(string spawnerName, bool spawnsPeople)
		{
			string name = spawnerName ?? string.Empty;
			if (name.Contains(PatrolWhat))
			{
				return NPCWardDuty.Patrol;
			}
			if (name.Contains(RoleToken(PointOfInterestNpcRole.Guard)))
			{
				return NPCWardDuty.Guard;
			}
			if (name.Contains(RoleToken(PointOfInterestNpcRole.MonsterPack)) || name.Contains(RoleToken(PointOfInterestNpcRole.Elite)) || name.Contains(" Boss Spawner"))
			{
				return NPCWardDuty.None;
			}
			return spawnsPeople ? NPCWardDuty.Civilian : NPCWardDuty.None;
		}

		/// <summary>How a role's spawner is named after its site (NpcSpawnerFeature): " Guard Spawner".</summary>
		private static string RoleToken(PointOfInterestNpcRole role) => $" {role} Spawner";

		/// <summary>
		/// How many ride a settlement's perimeter patrol: one at the smallest, one more for each size class, one more for a
		/// capital, never more than <see cref="MaxPatrolCount"/>.
		/// </summary>
		public static int PatrolCount(POIType kind, int sizeClass)
		{
			int tier = Mathf.Clamp(sizeClass, 0, 2) + (kind == POIType.Capital ? 1 : 0);
			return Mathf.Clamp(1 + tier, 1, MaxPatrolCount);
		}

		/// <summary>The ward a settlement's spawners of one duty carry.</summary>
		public static NPCWardSettings WardFor(PointOfInterestRecord record, NPCWardDuty duty)
		{
			return new NPCWardSettings
			{
				Enabled = duty != NPCWardDuty.None,
				WardId = WardIdOf(record),
				WardName = SiteName(record),
				Centre = record != null ? record.Position : Vector3.zero,
				Radius = record != null ? record.Radius : 0.0f,
				Duty = duty,
			};
		}

		/// <summary>Whether two wards say the same (to a millimetre), so an unchanged one is not written again.</summary>
		public static bool SameWard(NPCWardSettings a, NPCWardSettings b)
		{
			if (a == null || b == null)
			{
				return a == b;
			}
			return a.Enabled == b.Enabled && a.WardId == b.WardId && a.Duty == b.Duty
				&& string.Equals(a.WardName ?? string.Empty, b.WardName ?? string.Empty, StringComparison.Ordinal)
				&& (a.Centre - b.Centre).sqrMagnitude < 1e-6f && Mathf.Abs(a.Radius - b.Radius) < 1e-3f;
		}

		/// <summary>Whether two routes are the same points in the same order, to <paramref name="tolerance"/> metres.</summary>
		public static bool SameRoute(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b, float tolerance = 0.01f)
		{
			int na = a != null ? a.Count : 0, nb = b != null ? b.Count : 0;
			if (na != nb)
			{
				return false;
			}
			for (int i = 0; i < na; i++)
			{
				if ((a[i] - b[i]).sqrMagnitude > tolerance * tolerance)
				{
					return false;
				}
			}
			return true;
		}

		private static string SiteName(PointOfInterestRecord record)
		{
			if (record == null)
			{
				return string.Empty;
			}
			return string.IsNullOrWhiteSpace(record.Name) ? PointOfInterestKinds.Info(record.Kind).DisplayName : record.Name;
		}

		// ── The scene ─────────────────────────────────────────────

		/// <summary>What one run did.</summary>
		public sealed class Outcome
		{
			public int Settlements;
			public int WardsWritten;
			public int PatrolsAdded;
			public int PatrolsUpdated;
			public int PatrolsRefused;
			public int PatrolsRemoved;

			/// <summary>Whether anything in the scene was changed.</summary>
			public bool Changed => WardsWritten + PatrolsAdded + PatrolsUpdated + PatrolsRemoved > 0;

			public void Add(Outcome other)
			{
				Settlements += other.Settlements;
				WardsWritten += other.WardsWritten;
				PatrolsAdded += other.PatrolsAdded;
				PatrolsUpdated += other.PatrolsUpdated;
				PatrolsRefused += other.PatrolsRefused;
				PatrolsRemoved += other.PatrolsRemoved;
			}

			public override string ToString()
				=> $"{Settlements} settlement(s): {WardsWritten} ward(s) written, {PatrolsAdded} patrol(s) added, {PatrolsUpdated} updated, {PatrolsRemoved} removed, {PatrolsRefused} refused (no loop)";
		}

		/// <summary>
		/// Writes every settlement's wards and patrol in an open scene (see remarks). <paramref name="points"/> may be null: the
		/// scene's own POI asset is used. The scene is marked dirty when anything changed, never saved.
		/// </summary>
		public static Outcome Apply(Scene scene, ScenePointsOfInterest points, List<string> notes)
		{
			var outcome = new Outcome();
			// A login backdrop is drawn, never served: no scene server runs its spawners.
			if (ClientBackdropScenes.IsBackdropScene(scene.path))
			{
				return outcome;
			}
			var sites = new Dictionary<int, ScenePointOfInterest>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (points == null)
				{
					ScenePointOfInterestSettings settings = root.GetComponentInChildren<ScenePointOfInterestSettings>(true);
					if (settings != null)
					{
						points = settings.Points;
					}
				}
				foreach (ScenePointOfInterest site in root.GetComponentsInChildren<ScenePointOfInterest>(true))
				{
					sites[site.Id] = site;
				}
			}
			if (points == null || points.Points == null)
			{
				notes?.Add($"Town watch: '{scene.name}' has no points-of-interest asset (not cut by the generator); nothing done.");
				return outcome;
			}

			TownWatchGround ground = null;
			foreach (PointOfInterestRecord record in points.Points)
			{
				if (!HasWard(record))
				{
					continue;
				}
				if (!sites.TryGetValue(record.Id, out ScenePointOfInterest site) || site == null)
				{
					notes?.Add($"Town watch: {scene.name}: {SiteName(record)} ({record.Kind}) has no site object; skipped.");
					continue;
				}
				ground ??= TownWatchGround.Of(scene, points, notes);
				var siteNotes = new List<string>();
				var context = new PointOfInterestSiteContext
				{
					Scene = scene,
					Root = site.transform,
					Record = record,
					Points = points,
					GroundAt = (x, z) =>
					{
						float y = ground.GroundAt(x, z);
						return float.IsNaN(y) ? record.Position.y : y;
					},
					Notes = siteNotes,
				};
				PointOfInterestRecord self = record;
				outcome.Add(ApplyToSite(context, (x, z) => ground.Stand(self, x, z)));
				foreach (string note in siteNotes)
				{
					notes?.Add($"Town watch: {scene.name}: {note}");
				}
			}
			if (outcome.Changed)
			{
				UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
			}
			notes?.Add($"Town watch: {scene.name}: {outcome}.");
			return outcome;
		}

		/// <summary>
		/// Writes one settlement's wards and patrol: the site is <paramref name="context"/>'s root, the loop stands where
		/// <paramref name="stand"/> allows (x, z → a standing point, or null). For a site with no ward, nothing.
		/// </summary>
		public static Outcome ApplyToSite(PointOfInterestSiteContext context, Func<float, float, Vector3?> stand)
		{
			var outcome = new Outcome();
			PointOfInterestRecord record = context?.Record;
			if (record == null || context.Root == null || !HasWard(record))
			{
				return outcome;
			}
			outcome.Settlements = 1;

			string patrolName = PointOfInterestFeatureKit.UniqueName(context, PatrolWhat);
			ObjectSpawner patrol = null;
			ObjectSpawner guards = null;
			foreach (ObjectSpawner spawner in context.Root.GetComponentsInChildren<ObjectSpawner>(true))
			{
				NPCWardDuty duty = DutyOf(spawner.gameObject.name, SpawnsPeople(spawner));
				if (duty == NPCWardDuty.Patrol)
				{
					// One patrol to a settlement: a stray second (a hand copy) is left for a designer, unwarded by this pass.
					if (patrol == null && spawner.gameObject.name == patrolName)
					{
						patrol = spawner;
					}
					continue;
				}
				if (duty == NPCWardDuty.None)
				{
					continue;
				}
				if (duty == NPCWardDuty.Guard && guards == null)
				{
					guards = spawner;
				}
				if (WriteWard(spawner, WardFor(record, duty)))
				{
					outcome.WardsWritten++;
				}
			}

			List<Vector3> route = PerimeterPatrolRoute.Build(new Vector2(record.Position.x, record.Position.z), record.Outline, record.Radius, stand, out int dropped);
			if (route.Count == 0)
			{
				outcome.PatrolsRefused = 1;
				PointOfInterestFeatureKit.Note(context, $"no perimeter patrol: fewer than {PerimeterPatrolRoute.MinUsablePoints} points of its loop stand on dry, level, open ground ({dropped} dropped).");
				if (patrol != null)
				{
					UnityEngine.Object.DestroyImmediate(patrol.gameObject);
					outcome.PatrolsRemoved = 1;
				}
				return outcome;
			}
			if (dropped > 0)
			{
				PointOfInterestFeatureKit.Note(context, $"its perimeter loop skips {dropped} point(s) with no standing spot.");
			}

			RaceTemplate race = PointOfInterestFeatureKit.SiteRace(context);
			int count = PatrolCount(record.Kind, record.SizeClass);
			bool added = false;
			if (patrol == null)
			{
				List<SpawnableSettings> spawnables = PatrolSpawnables(guards, race, context);
				if (spawnables.Count == 0)
				{
					outcome.PatrolsRefused = 1;
					PointOfInterestFeatureKit.Note(context, "no perimeter patrol: no guard NPC answers its race (assign a Guard row in the NPC table).");
					return outcome;
				}
				patrol = PointOfInterestFeatureKit.AddSpawner(context, patrolName, Vector2.zero, spawnables, count, PatrolSpawnAreaMetres);
				added = true;
			}

			bool changed = false;
			if ((patrol.transform.position - route[0]).sqrMagnitude > 1e-4f)
			{
				patrol.transform.position = route[0];
				changed = true;
			}
			if (patrol.MaxSpawnCount != count || patrol.InitialSpawnCount != count)
			{
				patrol.MaxSpawnCount = count;
				patrol.InitialSpawnCount = count;
				changed = true;
			}
			if (!SameRoute(patrol.PatrolRoute, route))
			{
				patrol.PatrolRoute = route;
				changed = true;
			}
			changed |= WriteWard(patrol, WardFor(record, NPCWardDuty.Patrol));
			changed |= WriteMounts(patrol, race, context.Notes);
			if (changed)
			{
				EditorUtility.SetDirty(patrol);
			}
			if (added)
			{
				outcome.PatrolsAdded = 1;
			}
			else if (changed)
			{
				outcome.PatrolsUpdated = 1;
			}
			return outcome;
		}

		/// <summary>Whether a spawner spawns only people: at least one NPC, and every NPC it lists is one that is not wildlife.</summary>
		public static bool SpawnsPeople(ObjectSpawner spawner)
		{
			if (spawner?.Spawnables == null)
			{
				return false;
			}
			int people = 0;
			foreach (SpawnableSettings spawnable in spawner.Spawnables)
			{
				if (spawnable?.NetworkObject == null)
				{
					continue;
				}
				if (!spawnable.NetworkObject.TryGetComponent(out NPC npc) || npc.WildlifeSpecies != null)
				{
					return false;
				}
				people++;
			}
			return people > 0;
		}

		/// <summary>Writes a spawner's ward when it differs; whether it did.</summary>
		private static bool WriteWard(ObjectSpawner spawner, NPCWardSettings ward)
		{
			if (SameWard(spawner.Ward, ward))
			{
				return false;
			}
			spawner.Ward = ward;
			EditorUtility.SetDirty(spawner);
			return true;
		}

		/// <summary>
		/// The patrol's entries: copies of the guard spawner's (so a designer's choice of guards rides too), else the NPC table's
		/// guard row for the site's race, as the guard feature would fill it.
		/// </summary>
		private static List<SpawnableSettings> PatrolSpawnables(ObjectSpawner guards, RaceTemplate race, PointOfInterestSiteContext context)
		{
			var spawnables = new List<SpawnableSettings>();
			if (guards?.Spawnables != null)
			{
				foreach (SpawnableSettings entry in guards.Spawnables)
				{
					if (entry is NPCSpawnableSettings npc && npc.NetworkObject != null)
					{
						spawnables.Add(Copy(npc));
					}
				}
			}
			if (spawnables.Count == 0)
			{
				List<PointOfInterestNpcChoice> choices = PointOfInterestNpcTable.LoadOrDefaults().Resolve(race, PointOfInterestNpcRole.Guard, context.Notes);
				spawnables.AddRange(PointOfInterestFeatureKit.NpcSpawnables(choices, race));
			}
			return spawnables;
		}

		/// <summary>A deep copy of an entry, keeping its concrete type and its asset references: a managed reference belongs to one object.</summary>
		private static SpawnableSettings Copy(SpawnableSettings source)
		{
			var copy = (SpawnableSettings)Activator.CreateInstance(source.GetType());
			EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), copy);
			return copy;
		}

		/// <summary>
		/// Gives each of the patrol's NPC entries its race's mount (the entry's own race, else the site's; the default for none);
		/// whether any changed. Written through the serialized property, so World Design needs no reference to the buff types.
		/// </summary>
		private static bool WriteMounts(ObjectSpawner spawner, RaceTemplate siteRace, List<string> notes)
		{
			if (spawner.Spawnables == null || spawner.Spawnables.Count == 0)
			{
				return false;
			}
			var serialized = new SerializedObject(spawner);
			SerializedProperty list = serialized.FindProperty(nameof(ObjectSpawner.Spawnables));
			if (list == null || !list.isArray)
			{
				return false;
			}
			var loaded = new Dictionary<string, ScriptableObject>();
			bool changed = false;
			for (int i = 0; i < spawner.Spawnables.Count && i < list.arraySize; i++)
			{
				if (!(spawner.Spawnables[i] is NPCSpawnableSettings entry))
				{
					continue;
				}
				SerializedProperty field = list.GetArrayElementAtIndex(i).FindPropertyRelative("Mount");
				if (field == null)
				{
					notes?.Add("the spawner's NPC entries have no Mount field; the patrol rides on foot.");
					return false;
				}
				// Not the prefab's own race: an NPC reads it from the runtime cache, which the editor fills or not, and the same
				// scene must always get the same mounts.
				RaceTemplate race = entry.FactionOverride != null ? entry.FactionOverride : siteRace;
				string mount = TownWatchMounts.MountFor(race);
				if (!loaded.TryGetValue(mount, out ScriptableObject asset))
				{
					asset = TownWatchMounts.Load(mount, notes);
					loaded[mount] = asset;
				}
				if (field.objectReferenceValue != asset)
				{
					field.objectReferenceValue = asset;
					changed = true;
				}
			}
			if (changed)
			{
				serialized.ApplyModifiedPropertiesWithoutUndo();
			}
			return changed;
		}
	}
}
#endif
