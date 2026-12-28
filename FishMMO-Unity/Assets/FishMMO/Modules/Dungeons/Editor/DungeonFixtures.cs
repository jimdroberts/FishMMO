#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared.Core;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Puts in what the game runs: doors and what opens them, traps, creatures, chests, where players arrive, and the ways
	/// out.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Locks.</b> A locked door is opened by its seal: a switch of the door's colour in the room that holds it, thrown once for
	/// everybody. A door that opens from one side has its lever on that side. The door carries a switch of its own that nothing
	/// throws: it names the door to whoever looks at it, and carries its state to players near the door but not near the seal.
	/// </para>
	/// <para>
	/// <b>Sizes.</b> All of it stands under the dungeon's root, which is as many times larger than usual as the dungeon. What
	/// players use keeps to at most <see cref="MostHandy"/> times its size and within their reach; the ranges and boxes the game
	/// counts in the world's metres are made larger here.
	/// </para>
	/// </remarks>
	internal sealed class DungeonFixtures
	{
		public const string TemplatesFolder = "Assets/FishMMO/Modules/Dungeons/Templates";
		/// <summary>How far a dungeon's door swings, degrees.</summary>
		private const float SwingDegrees = 86f;
		private const float ChestRespawnSeconds = 7200f;
		/// <summary>How much larger than usual a lever or a seal is made at most, however large the dungeon.</summary>
		private const float MostHandy = 1.4f;

		private readonly Transform root;
		private readonly DungeonDesign design;
		private readonly DungeonOutlook outlook;
		private readonly DungeonBuild build;
		private readonly DungeonLayout layout;
		private readonly string folder;
		private readonly List<string> notes;
		private readonly SwitchTargetMover[] movers;
		private readonly Dictionary<PointOfInterestNpcRole, List<DungeonDweller>> dwellers = new Dictionary<PointOfInterestNpcRole, List<DungeonDweller>>();
		private PointOfInterestNpcTable npcs;

		public DungeonFixtures(Transform root, DungeonDesign design, DungeonOutlook outlook, DungeonBuild build, DungeonLayout layout, string folder, List<string> notes)
		{
			this.root = root;
			this.design = design;
			this.outlook = outlook;
			this.build = build;
			this.layout = layout;
			this.folder = folder;
			this.notes = notes;
			movers = new SwitchTargetMover[build.Plan.Doors.Count];
		}

		/// <summary>The size of what hands use, in the root's metres.</summary>
		private float Handy => Mathf.Min(MostHandy, outlook.Scale) / outlook.Scale;

		/// <summary>How far off something is used, in the world's metres: a giant's altar is wide and high.</summary>
		private float Range => 1.5f + 1.5f * outlook.Scale;

		public void Build()
		{
			Doors();
			int arrivals = 0, packs = 0, strong = 0, chests = 0, lookouts = 0;
			foreach (DungeonMark mark in build.Marks)
			{
				switch (mark.Kind)
				{
					case DungeonMarkKind.Arrive:
						GameObject arrive = Child($"Arrival {++arrivals}", mark.Position + Vector3.up * 0.05f, mark.Facing);
						arrive.AddComponent<CharacterRespawnPosition>();
						break;
					case DungeonMarkKind.WayOut:
						WayOut(mark);
						break;
					case DungeonMarkKind.Key:
						Seal(mark);
						break;
					case DungeonMarkKind.Lever:
						Lever(mark);
						break;
					case DungeonMarkKind.Chest:
						Chest(mark, ++chests);
						break;
					case DungeonMarkKind.Enemies:
						Creatures(mark, $"Creatures {++packs}", PointOfInterestNpcRole.MonsterPack, packs);
						break;
					case DungeonMarkKind.Lookout:
						Creatures(mark, $"Lookout {++lookouts}", PointOfInterestNpcRole.MonsterPack, 3000 + lookouts);
						break;
					case DungeonMarkKind.StrongEnemy:
						Creatures(mark, $"Champion {++strong}", PointOfInterestNpcRole.Elite, 1000 + strong);
						break;
					case DungeonMarkKind.Boss:
						Creatures(mark, "Dungeon Boss", PointOfInterestNpcRole.Boss, 2000);
						break;
				}
			}
			Traps();
			Fires();
		}

		private static Vector3 Flat(Vector3 facing)
		{
			facing.y = 0f;
			return facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.back;
		}

		private GameObject Child(string name, Vector3 at, Vector3 facing)
		{
			var made = new GameObject(name);
			made.transform.SetParent(root, false);
			made.transform.localPosition = at;
			made.transform.localRotation = Quaternion.LookRotation(Flat(facing), Vector3.up);
			return made;
		}

		// ── Doors ────────────────────────────────────────────────────

		private void Doors()
		{
			foreach (DungeonLeaf leaf in build.Leaves)
			{
				int index = build.Plan.Doors.IndexOf(leaf.Door);
				bool secret = leaf.Door.Kind == EdgeKind.Secret, locked = leaf.Door.Kind == EdgeKind.Locked;
				string what = secret ? "Loose Wall" : locked ? $"{DungeonThemes.Seal(leaf.Door.Lock).Name} Door" : "Barred Door";
				GameObject door = Child($"{what} {index + 1}", leaf.Hinge, leaf.Outward);
				var swing = new GameObject("Leaf");
				swing.transform.SetParent(door.transform, false);
				var panel = new GameObject("Panel") { layer = DungeonAssembler.SolidLayer };
				panel.transform.SetParent(swing.transform, false);
				// The root faces outward, so the leaf runs along its own right.
				panel.transform.localPosition = new Vector3(leaf.Width * 0.5f, leaf.Height * 0.5f, 0f);
				NetworkSystemObject networkObject = PointOfInterestFeatureKit.AddNetworkObject(panel);
				BoxCollider box = panel.AddComponent<BoxCollider>();
				box.size = new Vector3(leaf.Width, leaf.Height, Mathf.Max(0.12f, leaf.Thickness));

				Show(secret ? DungeonRole.LeafSecret : locked ? DungeonRole.LeafLocked : DungeonRole.LeafBarred, leaf.Kit, Mathf.Max(0, leaf.Door.Lock), panel.transform);
				// Lets the light and the sight of the next room through as it opens.
				panel.AddComponent<DungeonDoorLight>();

				// Opened away from whoever comes from the side it is entered by.
				movers[index] = Mover(swing, Vector3.zero, new Vector3(0f, -SwingDegrees, 0f), secret ? 2.2f : 1.4f, box);
				string title = secret ? "Loose stones" : locked ? $"{DungeonThemes.Seal(leaf.Door.Lock).Name} door (sealed)" : "Barred from the other side";
				Switch(panel, swing, title, secret, (secret ? 2.6f : 3f) * outlook.Scale);
				PointOfInterestFeatureKit.AssignSceneId(networkObject, IdOf("door", index));
			}
		}

		/// <summary>
		/// Stands what is seen of a fixture: a copy of its kit's prefab in the kit's own materials, for clients only. What stops
		/// a body and what is used is the fixture's own.
		/// </summary>
		private void Show(DungeonRole role, int number, int variant, Transform parent)
		{
			DungeonKit kit = layout.DungeonKits[number];
			int count = kit.Variants((int)role);
			GameObject prefab = count > 0 ? kit.Prefab((int)role, variant % count) : null;
			if (prefab == null)
			{
				notes?.Add($"The kit '{kit.name}' has nothing to show for {role}.");
				return;
			}
			GameObject visual = UnityEngine.Object.Instantiate(prefab, parent, false);
			visual.name = "Visual";
			visual.transform.localPosition = Vector3.zero;
			visual.transform.localRotation = Quaternion.identity;
			foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
			{
				UnityEngine.Object.DestroyImmediate(collider);
			}
			foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
			{
				renderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, material => material != null ? layout.Dress(kit, material) : null);
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			visual.AddComponent<ClientOnlyObject>();
		}

		private static SwitchTargetMover Mover(GameObject moved, Vector3 slide, Vector3 turn, float seconds, Collider solid)
		{
			SwitchTargetMover mover = moved.AddComponent<SwitchTargetMover>();
			var serialized = new SerializedObject(mover);
			serialized.FindProperty("movedTransform").objectReferenceValue = moved.transform;
			serialized.FindProperty("openPositionOffset").vector3Value = slide;
			serialized.FindProperty("openRotationOffset").vector3Value = turn;
			serialized.FindProperty("travelSeconds").floatValue = seconds;
			SerializedProperty list = serialized.FindProperty("solidWhenClosed");
			list.arraySize = 1;
			list.GetArrayElementAtIndex(0).objectReferenceValue = solid;
			serialized.ApplyModifiedPropertiesWithoutUndo();
			return mover;
		}

		/// <summary>A switch on a network object. One that nobody throws (<paramref name="works"/> false) names what it is on and carries its state.</summary>
		private static Switch Switch(GameObject on, GameObject target, string title, bool works, float range)
		{
			Switch made = on.AddComponent<Switch>();
			PointOfInterestFeatureKit.EnsureComponent<SwitchState>(on);
			made.IsToggle = false;
			made.InteractionRange = range;
			var serialized = new SerializedObject(made);
			serialized.FindProperty("target").objectReferenceValue = target;
			serialized.FindProperty("title").stringValue = title;
			serialized.ApplyModifiedPropertiesWithoutUndo();
			SceneObjectNamer namer = on.GetComponent<SceneObjectNamer>();
			if (namer != null)
			{
				var naming = new SerializedObject(namer);
				SerializedProperty mode = naming.FindProperty("settings.Mode");
				if (mode != null)
				{
					mode.enumValueIndex = Array.IndexOf(Enum.GetValues(typeof(SceneObjectNamingMode)), SceneObjectNamingMode.Authored);
					naming.ApplyModifiedPropertiesWithoutUndo();
				}
			}
			if (works)
			{
				PointOfInterestFeatureKit.SetInteractTriggers(made, PointOfInterestDoors.EnsureTrigger());
			}
			EditorUtility.SetDirty(made);
			return made;
		}

		/// <summary>A lock's seal: a cut stone of its colour, over the altar in the room that holds it.</summary>
		private void Seal(DungeonMark mark)
		{
			int door = build.Plan.Doors.FindIndex(d => d.Kind == EdgeKind.Locked && d.Lock == mark.Index);
			string name = DungeonThemes.Seal(mark.Index).Name;
			if (door < 0 || movers[door] == null)
			{
				notes?.Add($"The {name} seal has no door to open.");
				return;
			}
			GameObject seal = Child($"{name} Seal {mark.Index + 1}", mark.Position + Vector3.up * (0.38f * Handy), mark.Facing);
			seal.transform.localScale = Vector3.one * Handy;
			NetworkSystemObject networkObject = PointOfInterestFeatureKit.AddNetworkObject(seal);
			BoxCollider reach = seal.AddComponent<BoxCollider>();
			reach.isTrigger = true;
			reach.size = new Vector3(0.7f, 0.9f, 0.7f);
			Show(DungeonRole.Seal, build.Plan.Spaces[mark.Space].Kit, mark.Index, seal.transform);
			Switch(seal, movers[door].gameObject, $"{name} seal (opens the {name.ToLowerInvariant()} door)", true, Range);
			PointOfInterestFeatureKit.AssignSceneId(networkObject, IdOf("seal", mark.Index));
		}

		/// <summary>The lever that lifts a barred door's bar, on the wall beside it, no higher than a person reaches.</summary>
		private void Lever(DungeonMark mark)
		{
			if (mark.Index < 0 || mark.Index >= movers.Length || movers[mark.Index] == null)
			{
				return;
			}
			Vector3 at = mark.Position;
			float floor = Mathf.Floor((at.y + 0.1f) / DungeonPlan.StoreyHeight) * DungeonPlan.StoreyHeight;
			at.y = floor + (at.y - floor) * Handy;
			GameObject lever = Child($"Lever {mark.Index + 1}", at, mark.Facing);
			lever.transform.localScale = Vector3.one * Handy;
			NetworkSystemObject networkObject = PointOfInterestFeatureKit.AddNetworkObject(lever);
			BoxCollider reach = lever.AddComponent<BoxCollider>();
			reach.isTrigger = true;
			reach.center = new Vector3(0f, 0f, 0.15f);
			reach.size = new Vector3(0.45f, 0.8f, 0.4f);
			Show(DungeonRole.Lever, build.Plan.KitAt(CellOf(mark)), 0, lever.transform);
			Switch(lever, movers[mark.Index].gameObject, "Lever (opens the barred door)", true, Range);
			PointOfInterestFeatureKit.AssignSceneId(networkObject, IdOf("lever", mark.Index));
		}

		/// <summary>The cell a mark is in.</summary>
		private static Cell CellOf(DungeonMark mark)
		{
			Vector3 at = mark.Position + Flat(mark.Facing) * 0.5f;
			return new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt((at.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
		}

		/// <summary>The same fixture of the same dungeon keeps its number however often it is baked.</summary>
		private uint IdOf(string kind, int index)
		{
			uint hash = 2166136261u;
			foreach (char c in $"{design.SceneName}/{kind}/{index}")
			{
				hash = unchecked((hash ^ c) * 16777619u);
			}
			return hash == 0u ? 1u : hash;
		}

		// ── Creatures and what they guard ────────────────────────────

		private void Creatures(DungeonMark mark, string name, PointOfInterestNpcRole role, int number)
		{
			npcs = npcs != null ? npcs : PointOfInterestNpcTable.LoadOrDefaults();
			if (!dwellers.TryGetValue(role, out List<DungeonDweller> all))
			{
				dwellers.Add(role, all = DungeonDwellers.Of(design, role, npcs, notes));
			}
			bool boss = role == PointOfInterestNpcRole.Boss, pack = role == PointOfInterestNpcRole.MonsterPack && mark.Kind != DungeonMarkKind.Lookout;
			DungeonSpace space = build.Plan.Spaces[mark.Space];
			List<DungeonDweller> picked = DungeonDwellers.Pick(build.Plan, space, all, pack, number);
			if (picked.Count == 0 && all.Count > 0)
			{
				notes?.Add($"{name}: none of those who live here fits {DungeonAssembler.NameOf(build.Plan, mark.Space)}, so its spawner is left empty.");
			}
			List<SpawnableSettings> spawnables = DungeonDwellers.Entries(outlook, space, picked, notes);
			foreach (SpawnableSettings settings in spawnables)
			{
				var npc = (NPCSpawnableSettings)settings;
				if (role != PointOfInterestNpcRole.MonsterPack)
				{
					// Once a run.
					npc.MinimumRespawnTime = npc.MaximumRespawnTime = ChestRespawnSeconds;
				}
				if (boss)
				{
					npc.OnKilledTriggers.Add(CompletionTrigger());
				}
			}
			Vector3 at = mark.Position;
			float wide = 0f;
			foreach (DungeonDweller one in picked)
			{
				wide = Mathf.Max(wide, one.Body.Width);
				var stand = new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt((at.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
				if (one.Body.Known && !DungeonBodies.Stands(build.Plan, stand, one.Body.Height, one.Body.Width, outlook.Scale)
					&& DungeonBodies.Fits(build.Plan, space, one.Body.Height, one.Body.Width, outlook.Scale, out Cell roomier))
				{
					// Too close to a wall for one so large.
					at = build.Plan.Stand(roomier);
				}
			}
			ObjectSpawner spawner = Spawner(name, at, mark.Facing, spawnables, pack ? Mathf.Max(1, mark.Count) : 1);
			if (pack)
			{
				spawner.RandomSpawnPosition = true;
				// Crosses the floor and stays under the ceiling, so the spot is never on the storey above; and off the walls by half
				// a body, which the spots of the usual one are already.
				float shy = Mathf.Max(0f, wide - 1f);
				spawner.BoundingBoxSize = new Vector3(Mathf.Max(1f, mark.Area.x * outlook.Scale - shy), 4f * outlook.Scale, Mathf.Max(1f, mark.Area.y * outlook.Scale - shy));
			}
			EditorUtility.SetDirty(spawner);
		}

		private void Chest(DungeonMark mark, int number)
		{
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatheringContentGenerator.BasePrefabPath);
			NetworkSystemObject networkObject = prefab != null ? prefab.GetComponent<NetworkSystemObject>() : null;
			var spawnables = new List<SpawnableSettings>();
			if (networkObject != null)
			{
				spawnables.Add(new SpawnableSettings { NetworkObject = networkObject, SpawnChance = 1f, MinimumRespawnTime = ChestRespawnSeconds, MaximumRespawnTime = ChestRespawnSeconds });
			}
			Spawner($"Treasure {number}", mark.Position, mark.Facing, spawnables, 1);
		}

		private ObjectSpawner Spawner(string name, Vector3 at, Vector3 facing, List<SpawnableSettings> spawnables, int count)
		{
			GameObject host = Child(name, at, facing);
			host.tag = ObjectSpawner.EditorOnlyTag;
			ObjectSpawner spawner = host.AddComponent<ObjectSpawner>();
			spawner.Spawnables = spawnables;
			spawner.MaxSpawnCount = count;
			spawner.InitialSpawnCount = count;
			spawner.SpawnType = spawnables.Count > 1 ? ObjectSpawnType.Weighted : ObjectSpawnType.Linear;
			spawner.RandomSpawnPosition = false;
			spawner.BoundingBoxSize = new Vector3(1f, 4f, 1f);
			if (spawnables.Count == 0)
			{
				host.AddComponent<PendingSpawnerContent>().Reason = $"Left empty for {design.SceneName}: assign what it spawns, then remove this.";
			}
			return spawner;
		}

		// ── In and out ───────────────────────────────────────────────

		private void WayOut(DungeonMark mark)
		{
			GameObject way = Child(mark.Index == 0 ? DungeonAssembler.WayOutName : DungeonAssembler.WayOutName + " Beyond", mark.Position, mark.Facing);
			BoxCollider box = way.AddComponent<BoxCollider>();
			box.isTrigger = true;
			// Where it leads is written by DungeonPlaces, which knows the entrance.
			way.AddComponent<SceneTeleporter>();
			if (mark.Index == 0 && DungeonGate.Of(build.Plan) != null)
			{
				// Out through the entrance itself: at the far end of its passage, towards the day.
				box.center = new Vector3(0f, 1.7f, -DungeonPlan.CellSize + 0.8f);
				box.size = new Vector3(3.6f, 3.4f, 1f);
				return;
			}
			box.center = new Vector3(0f, 1.2f, 0f);
			box.size = new Vector3(1.3f, 2.4f, 0.7f);
			Show(DungeonRole.WayOut, build.Plan.Spaces[mark.Space].Kit, 0, way.transform);
		}

		// ── Traps ────────────────────────────────────────────────────

		private void Traps()
		{
			for (int i = 0; i < build.Plan.Traps.Count; i++)
			{
				DungeonTrap trap = build.Plan.Traps[i];
				Bounds zone = DungeonTraps.Zone(trap, build.Plan.Stand(trap.Cell));
				GameObject host = Child($"{TrapName(trap.Kind)} {i + 1}", zone.center, Vector3.forward);
				BoxCollider box = host.AddComponent<BoxCollider>();
				box.isTrigger = true;
				box.size = zone.size;
				Region region = host.AddComponent<Region>();
				region.Collider = box;
				RegionFeature.ConfigureSensor(region);
				region.OnRegionStay.Add(TrapTrigger(trap.Kind));
				EditorUtility.SetDirty(region);
			}
		}

		private static string TrapName(TrapKind kind) => kind switch { TrapKind.Spikes => "Spikes", TrapKind.Darts => "Dart Trap", TrapKind.Fire => "Fire Grate", _ => "Falling Stones" };

		private static (int damage, float seconds) TrapHurt(TrapKind kind) => kind switch { TrapKind.Spikes => (12, 1f), TrapKind.Darts => (8, 0.6f), TrapKind.Fire => (10, 0.5f), _ => (15, 1.5f) };

		private static Trigger TrapTrigger(TrapKind kind)
		{
			return Shared($"Dungeon {TrapName(kind)}", trigger =>
			{
				(int damage, float seconds) = TrapHurt(kind);
				trigger.Conditions.Add(new TickIntervalCondition { IntervalSeconds = seconds });
				trigger.OnConditionsMetActions.Add(new ApplyRegionDamageAction { Amount = damage });
			});
		}

		/// <summary>What a dungeon's last creature does when it dies: the run is done.</summary>
		private static Trigger CompletionTrigger() => Shared("Dungeon Completed", trigger => trigger.OnConditionsMetActions.Add(new CompleteDungeonAction()));

		/// <summary>One of the module's shared triggers, made the first time; what a person changes in it is kept.</summary>
		private static Trigger Shared(string name, Action<Trigger> fill)
		{
			string path = $"{TemplatesFolder}/Triggers/{name}.asset";
			var trigger = AssetDatabase.LoadAssetAtPath<Trigger>(path);
			if (trigger == null)
			{
				WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
				trigger = ScriptableObject.CreateInstance<Trigger>();
				fill(trigger);
				AssetDatabase.CreateAsset(trigger, path);
			}
			WorldEditorAssets.RegisterAddressable(trigger);
			return trigger;
		}

		// ── Fires ────────────────────────────────────────────────────

		/// <summary>
		/// The dungeon draws its fires and lights itself with them (DungeonLamps). Any that an earlier bake wrote for the
		/// site lights are taken out, or every torch would burn twice.
		/// </summary>
		private void Fires()
		{
			var sites = AssetDatabase.LoadAssetAtPath<ScenePointsOfInterest>(ScenePointsOfInterest.AssetPath(folder, WorldEditorAssets.Sanitize(design.SceneName)));
			if (sites != null && sites.Emitters != null && sites.Emitters.Count > 0)
			{
				sites.Emitters.Clear();
				EditorUtility.SetDirty(sites);
			}
		}
	}
}
#endif
