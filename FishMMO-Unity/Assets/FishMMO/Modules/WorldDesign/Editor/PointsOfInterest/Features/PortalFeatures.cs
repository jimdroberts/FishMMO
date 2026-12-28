#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishMMO.Shared.NameGeneration;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// A dormant portal at the site: a same-scene <see cref="Teleporter"/> or a cross-scene <see cref="SceneTeleporter"/>,
	/// with a <see cref="PortalActivation"/> whose scope is a seeded draw (both kinds; destinations empty
	/// and set by hand; inactive until activated; any-of conditions; the key designer-assigned and left empty; scope per
	/// portal, a seeded mix when generated).
	/// </summary>
	/// <remarks>
	/// <para>The portal's index is the site's unlock index, so a re-cut keeps every character's activation. With no
	/// conditions and no key it opens for the first player who uses it — a designer adds the requirements.</para>
	/// <para>A <see cref="Teleporter"/> is a networked interactable (NetworkSystemObject, collider, the shipped "Teleporter
	/// Interact" trigger) with an empty <c>Target</c>; a <see cref="SceneTeleporter"/> is a trigger volume with an empty
	/// <c>DestinationID</c>, keyed by its GameObject name, which is why the name carries the site id. The frame, if the
	/// structure kit has a "portal" piece for the site's style, is laid as a prop.</para>
	/// </remarks>
	[Serializable]
	[MovedFrom(false, sourceAssembly: "FishMMO.Shared.Tools.Editor")]
	public class PortalFeature : PointOfInterestFeature, IPointOfInterestUnlockFeature
	{

		[Tooltip("Chance the portal leads to another scene (a SceneTeleporter) rather than within this one (a Teleporter).")]
		[Range(0.0f, 1.0f)]
		public float CrossSceneChance = 0.5f;

		[Header("Scope mix (relative weights)")]
		[Min(0.0f)] public float PerCharacterWeight = 0.5f;
		[Min(0.0f)] public float WorldTimedWeight = 0.3f;
		[Min(0.0f)] public float WorldPermanentWeight = 0.2f;

		[Tooltip("Range a world-timed opening is drawn from, minutes; rounded to quarter hours.")]
		public Vector2 TimedMinutes = new Vector2(30.0f, 240.0f);

		[Tooltip("Where the portal stands in the site's frame, metres.")]
		public Vector2 Offset = Vector2.zero;

		/// <summary>A seeded scope draw from the weights.</summary>
		public static PortalActivationScope DrawScope(float perCharacter, float worldTimed, float worldPermanent, float roll01)
		{
			float a = Mathf.Max(0.0f, perCharacter), b = Mathf.Max(0.0f, worldTimed), c = Mathf.Max(0.0f, worldPermanent);
			float total = a + b + c;
			if (total <= 0.0f)
			{
				return PortalActivationScope.PerCharacter;
			}
			float roll = Mathf.Clamp01(roll01) * total;
			if (roll < a)
			{
				return PortalActivationScope.PerCharacter;
			}
			return roll < a + b ? PortalActivationScope.WorldTimed : PortalActivationScope.WorldPermanent;
		}

		public override void Build(PointOfInterestSiteContext context)
		{
			if (context.Root.GetComponentInChildren<PortalActivation>(true) != null)
			{
				PointOfInterestFeatureKit.Note(context, "already has a portal; a second portal feature was skipped (one unlock index per site).");
				return;
			}
			int index = PointOfInterestFeatureKit.UnlockIndex(context, "portal");
			if (index < 0)
			{
				return;
			}

			// Every draw in a fixed order, so changing a weight never shifts another site's draws.
			bool crossScene = context.Random.NextFloat() < CrossSceneChance;
			PortalActivationScope scope = DrawScope(PerCharacterWeight, WorldTimedWeight, WorldPermanentWeight, context.Random.NextFloat());
			float minutes = Mathf.Lerp(Mathf.Min(TimedMinutes.x, TimedMinutes.y), Mathf.Max(TimedMinutes.x, TimedMinutes.y), context.Random.NextFloat());
			minutes = Mathf.Max(15.0f, Mathf.Round(minutes / 15.0f) * 15.0f);

			GameObject portal = PointOfInterestFeatureKit.AddChildAt(context, PointOfInterestFeatureKit.UniqueName(context, "Portal"), Offset);
			// The frame the site's props already laid (a portal template's centrepiece): the portal stands in it, and no second
			// frame is laid over it at another turn and height (two frames, often an arch through a ring).
			bool framed = TryLaidFrame(context, out PointOfInterestSiteContext.PlacedProp laidFrame);
			if (framed)
			{
				portal.transform.SetPositionAndRotation(laidFrame.Position, laidFrame.Rotation);
			}
			if (crossScene)
			{
				BoxCollider volume = portal.AddComponent<BoxCollider>();
				volume.isTrigger = true;
				volume.size = new Vector3(3.0f, 4.0f, 1.5f);
				volume.center = new Vector3(0.0f, 2.0f, 0.0f);
				portal.AddComponent<SceneTeleporter>();
			}
			else
			{
				NetworkSystemObject networkObject = PointOfInterestFeatureKit.AddNetworkObject(portal);
				CapsuleCollider body = portal.AddComponent<CapsuleCollider>();
				body.radius = 1.0f;
				body.height = 4.0f;
				body.center = new Vector3(0.0f, 2.0f, 0.0f);
				Teleporter teleporter = portal.AddComponent<Teleporter>();
				PointOfInterestFeatureKit.SetInteractTriggers(teleporter, PointOfInterestFeatureKit.Load<Trigger>(context, PointOfInterestFeatureKit.TeleporterTriggerPath));
				PointOfInterestFeatureKit.AssignSceneId(networkObject, context, 0x7031);
				EditorUtility.SetDirty(teleporter);
			}

			PortalActivation activation = portal.AddComponent<PortalActivation>();
			activation.Configure(index, scope, minutes * 60.0f);
			EditorUtility.SetDirty(activation);

			GameObject frame = framed ? null : context.ResolvePiece("portal", context.Record.SiteSeed);
			if (frame != null)
			{
				context.AddProp(frame, portal.transform.position, portal.transform.rotation, Vector3.one);
			}
			PointOfInterestFeatureKit.Note(context, $"portal {index}: {(crossScene ? "cross-scene" : "same-scene")}, {scope}" +
				(scope == PortalActivationScope.WorldTimed ? $" {minutes:0} min" : string.Empty) + "; destination and requirements are left for a designer.");
		}


		/// <summary>The first portal frame laid at the site before this feature (the props' centrepiece), false for none.</summary>
		private static bool TryLaidFrame(PointOfInterestSiteContext context, out PointOfInterestSiteContext.PlacedProp frame)
		{
			frame = default;
			if (context.Laid == null)
			{
				return false;
			}
			foreach (PointOfInterestSiteContext.PlacedProp laid in context.Laid)
			{
				if (laid.Prefab != null && StructurePieces.TryParsePrefab(laid.Prefab.name, out StructurePiece piece, out _) && piece.HasTag("portal"))
				{
					frame = laid;
					return true;
				}
			}
			return false;
		}
	}

	/// <summary>
	/// A <see cref="DungeonEntrance"/> leading to the dungeon made for its site (<see cref="LinkFor"/>), with an EMPTY dungeon
	/// name where there is none yet, in the doorway of its door: at its own site the door the props laid (the
	/// DungeonPortal or DungeonBarrow centrepiece, at the threshold DungeonEntranceShaper cut into the face), in a large cave
	/// the gate this lays against its great cavern's wall (DungeonEntranceShaper.TryCavernGate; PointOfInterestChamberFeature
	/// gives it the chamber).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>In the doorway</b> ("boring and misaligned"; it was a bare 4 × 4 m box 7 m out in front of a solid
	/// slab): the interaction box fills the doorway's reveal, from the threshold to the passage, its clear width and height
	/// (<see cref="DoorwayBox"/>), turned and scaled with the door; the passage behind it is a dark room for the client
	/// (SceneRoom). The forecourt is dressed about the door's axis on this feature's own stream: braziers either side of the
	/// steps, a pair of guardians and banners, fallen stone and bones at its edges, never on water (context.IsWet).
	/// </para>
	/// <para>A site whose props laid no door (its art not generated) keeps the old box at <see cref="Offset"/>.</para>
	/// <para>
	/// <b>Marked as a dungeon</b> ("Every dungeon entrance or marker should be clearly marked as a dungeon
	/// entrance"): the site's own map entry is drawn as a dungeon entrance (<see cref="ScenePointOfInterest.HoldsDungeon"/>),
	/// or, in a cave, the gate gets an entry of its own in the cavern (<see cref="ScenePointOfInterest.Entrances"/>), the
	/// cave's mouths keeping theirs. Both are baked scene data, on both maps once discovered; the entrance's streamed marker
	/// is not drawn as well. A crypt or a barrow over its stair is one too (PointOfInterestEntrances), its forecourt only the
	/// lights either side of the door, the site's own props already filling the ground about it.</para>
	/// </remarks>
	[Serializable]
	[MovedFrom(false, sourceAssembly: "FishMMO.Shared.Tools.Editor")]
	public class DungeonEntranceFeature : PointOfInterestFeature
	{
		/// <summary>
		/// Which dungeon the entrance at a site leads to, answered by whoever makes the dungeons (scene name, the site's
		/// <see cref="PointOfInterestRecord.Id"/> as text), so a scene cut again keeps its entrances linked. Null, or null from
		/// it: the entrance is left without a dungeon.
		/// </summary>
		public static Func<string, string, (string dungeonName, DungeonTemplate template)?> LinkFor;

		/// <summary>Gives an entrance its dungeon: the scene name and the template it shows, written as the component stores them.</summary>
		public static void Link(Interactable entrance, string dungeonName, DungeonTemplate template)
		{
			var serialized = new SerializedObject(entrance);
			SerializedProperty name = serialized.FindProperty("DungeonName"), shown = serialized.FindProperty("Template");
			if (name != null)
			{
				name.stringValue = dungeonName ?? string.Empty;
			}
			if (shown != null)
			{
				shown.objectReferenceValue = template;
			}
			serialized.ApplyModifiedPropertiesWithoutUndo();
			EditorUtility.SetDirty(entrance);
		}

		/// <summary>The name of the spot in front of an entrance where whoever leaves its dungeon stands.</summary>
		public const string ArrivalName = "Dungeon Arrival";

		/// <summary>
		/// The <see cref="TeleporterDestination.DestinationID"/> of the spot in front of a site's dungeon entrance: worked out
		/// from the scene and the site, so a scene cut again keeps every way out of the dungeon pointing at it.
		/// </summary>
		public static string ArrivalId(string sceneName, string siteId)
		{
			using (var hash = System.Security.Cryptography.MD5.Create())
			{
				return new Guid(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes($"dungeon arrival/{sceneName}/{siteId}"))).ToString();
			}
		}

		/// <summary>
		/// Puts the way back before an entrance, or moves the one it has: a <see cref="TeleporterDestination"/> beside it, on the
		/// ground a few metres out and facing away from the door. <paramref name="groundAt"/> is the ground's height near a point,
		/// null where there is none.
		/// </summary>
		/// <param name="spot">Where it stands, for an entrance whose forecourt is not simply before its door (a stair leads down to it).</param>
		public static TeleporterDestination PlaceArrival(GameObject entrance, string sceneName, string siteId, Func<Vector3, float?> groundAt, Vector3? spot = null)
		{
			var box = entrance.GetComponent<BoxCollider>();
			float half = box != null ? box.size.y * 0.5f : 2f, sill = entrance.transform.position.y - half;
			// Past the steps and the braziers, before the statues; farther from a giant's gate.
			float ahead = Mathf.Clamp(half * 2.6f, 4.5f, 12f);
			Vector3 outward = -entrance.transform.forward;
			Vector3 at = entrance.transform.position + outward * ahead;
			if (spot.HasValue)
			{
				at = spot.Value;
				sill = at.y;
			}
			at.y = (groundAt?.Invoke(new Vector3(at.x, sill, at.z)) ?? sill) + 0.1f;

			Transform parent = entrance.transform.parent, old = null;
			string id = ArrivalId(sceneName, siteId);
			if (parent != null)
			{
				foreach (TeleporterDestination there in parent.GetComponentsInChildren<TeleporterDestination>(true))
				{
					old = there.DestinationID == id ? there.transform : old;
				}
			}
			GameObject arrival = old != null ? old.gameObject : new GameObject(ArrivalName);
			if (old == null)
			{
				if (parent != null)
				{
					arrival.transform.SetParent(parent, false);
				}
				else
				{
					UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(arrival, entrance.scene);
				}
			}
			arrival.transform.SetPositionAndRotation(at, Quaternion.LookRotation(outward, Vector3.up));
			if (!arrival.TryGetComponent(out TeleporterDestination destination))
			{
				destination = arrival.AddComponent<TeleporterDestination>();
				// Adding it registered it under an identity of its own.
				TeleporterCache.UnregisterDestination(destination.DestinationID);
				var serialized = new SerializedObject(destination);
				serialized.FindProperty("destinationID").stringValue = id;
				serialized.ApplyModifiedPropertiesWithoutUndo();
			}
			TeleporterCache.RegisterDestination(destination, sceneName);
			EditorUtility.SetDirty(destination);
			return destination;
		}

		/// <summary>The dungeon entrance component (the Matchmaking module's), or null without the module.</summary>
		private static Type DungeonEntranceComponentType
		{
			get
			{
				foreach (Type type in TypeCache.GetTypesDerivedFrom<IDungeonEntrance>())
				{
					if (!type.IsAbstract && typeof(Interactable).IsAssignableFrom(type))
					{
						return type;
					}
				}
				return null;
			}
		}

		[Tooltip("Where the entrance stands in the site's frame when no door stands at the site, metres.")]
		public Vector2 Offset = Vector2.zero;

		[Tooltip("The door this feature lays itself where the site's props laid none (a large cave's great cavern): a structure kit query.")]
		public string Architecture = "=DungeonGate";

		[Tooltip("Dress the forecourt: braziers, guardians and banners either side of the door, fallen stone and bones at its edges.")]
		public bool Dressing = true;

		/// <summary>How deep the interaction box reaches into a doorway with no reveal of its own, metres.</summary>
		public const float MinDepth = 0.6f;

		/// <summary>A point of a piece's own frame turned by <paramref name="yaw"/> degrees about +y (as Quaternion.Euler(0, yaw, 0) turns it).</summary>
		public static Vector3 Turn(float yaw, Vector3 v)
		{
			float r = yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
			return new Vector3(v.x * c + v.z * s, v.y, -v.x * s + v.z * c);
		}

		/// <summary>
		/// The interaction box in a door laid at <paramref name="position"/>, turned <paramref name="yaw"/> and scaled
		/// <paramref name="scale"/> (pure): its centre (world) and size in the door's frame — the doorway's clear width and height
		/// over its sill, from the threshold's face line through the wall's thickness to the passage.
		/// </summary>
		public static void DoorwayBox(Vector3 position, float yaw, float scale, in StructureDoorway door, out Vector3 centre, out Vector3 size)
		{
			float depth = Mathf.Max(MinDepth, door.PassageCentre.z - door.PassageHalfSize.z - door.Sill.z);
			var local = new Vector3(door.Sill.x, door.Sill.y + 0.5f * door.Height, door.Sill.z + 0.5f * depth);
			centre = position + Turn(yaw, local * scale);
			size = new Vector3(door.Width, door.Height, depth) * scale;
		}

		/// <summary>The door laid at the site: a laid piece that has a doorway (StructurePieces.TryDoorwayOf), its place and its doorway; false for none.</summary>
		public static bool TryLaidDoor(IReadOnlyList<PointOfInterestSiteContext.PlacedProp> laid, out PointOfInterestSiteContext.PlacedProp door, out StructureDoorway doorway)
		{
			door = default;
			doorway = default;
			if (laid == null)
			{
				return false;
			}
			foreach (PointOfInterestSiteContext.PlacedProp prop in laid)
			{
				if (prop.Prefab != null && StructurePieces.TryParsePrefab(prop.Prefab.name, out StructurePiece piece, out int variant) && StructurePieces.TryDoorwayOf(piece, variant, out doorway))
				{
					door = prop;
					return true;
				}
			}
			return false;
		}

		public override void Build(PointOfInterestSiteContext context)
		{
			// The door: the one the props laid, else the cavern's gate this lays, else none (the old bare box).
			Vector3 origin;
			float yaw, scale = 1f;
			bool hasDoor = false, rustic = false;
			StructureDoorway doorway = default;
			CaveSystem cave = null;
			bool own = TryOwnArt(context, out origin, out yaw, out doorway, out cave, out Vector3? spot);
			if (own)
			{
				hasDoor = true;
			}
			else if (TryLaidDoor(context.Laid, out PointOfInterestSiteContext.PlacedProp laid, out doorway))
			{
				origin = laid.Position;
				yaw = laid.Rotation.eulerAngles.y;
				scale = Mathf.Abs(laid.Scale.y);
				hasDoor = true;
				// Before a barrow or an old crypt door: torches and standing stones, not braziers and statues.
				StructurePieces.TryParsePrefab(laid.Prefab.name, out StructurePiece laidPiece, out _);
				rustic = laidPiece != null && (laidPiece.Id == "DungeonBarrow" || !laidPiece.HasTag("dungeon"));
			}
			else if (CaveShaper.TryForm(context.Record.Kind, out _) && (cave ??= CaveShaper.SystemOf(context.Points, context.Record.Id)) != null
				&& DungeonEntranceShaper.TryCavernGate(cave, context.Record.Id, out DungeonEntranceShaper.CavernGate gate))
			{
				origin = gate.Threshold;
				yaw = gate.PieceYaw;
				// A giant's dungeon has a giant's gate (RaceStature), on top of the cavern's own scale.
				scale = gate.Scale * Mathf.Max(1f, RaceStature.BuildingScale(context.Record.Race));
				GameObject prefab = context.ResolvePiece(Architecture, context.Record.SiteSeed);
				if (prefab != null && StructurePieces.TryParsePrefab(prefab.name, out StructurePiece piece, out int variant) && StructurePieces.TryDoorwayOf(piece, variant, out doorway))
				{
					context.AddProp(prefab, origin, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
					hasDoor = true;
				}
				else
				{
					PointOfInterestFeatureKit.Note(context, $"dungeon gate: no art for '{Architecture}' yet (Generate Biome Art), so its entrance stands bare at the cavern's wall.");
				}
			}
			else
			{
				origin = context.OnGround(Offset);
				yaw = context.Record.Yaw;
			}

			Vector3 position = origin + Vector3.up * 2f;
			Vector3 size = new Vector3(4f, 4f, 1f);
			if (hasDoor)
			{
				DoorwayBox(origin, yaw, scale, doorway, out position, out size);
				AddPassageRoom(context, origin, yaw, scale, doorway);
				// Architecture of its own brings its forecourt and its fires.
				if (Dressing && !own)
				{
					bool full = cave != null || context.Record.Kind == POIType.DungeonEntrance;
					Dress(context, origin, yaw, scale, doorway, cave, rustic, full);
				}
			}
			GameObject entrance = context.AddChild(PointOfInterestFeatureKit.UniqueName(context, "Dungeon Entrance"));
			entrance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
			NetworkSystemObject networkObject = PointOfInterestFeatureKit.AddNetworkObject(entrance);
			BoxCollider box = entrance.AddComponent<BoxCollider>();
			box.size = size;
			/* The entrance component is the Matchmaking module's, found through its core interface (second-wave
			 * moves): without the module the doorway is built and leads nowhere, as a door with no dungeon would. */
			Type entranceType = DungeonEntranceComponentType;
			if (entranceType == null)
			{
				PointOfInterestFeatureKit.Note(context, "no module provides dungeon entrances (Matchmaking), so its doorway has no entrance.");
				UnityEngine.Object.DestroyImmediate(entrance);
				return;
			}
			Interactable dungeon = (Interactable)entrance.AddComponent(entranceType);
			// Reached from the forecourt before a big door as from before a small one.
			dungeon.InteractionRange = Mathf.Max(6f, 0.5f * size.x + 4f);
			PointOfInterestFeatureKit.SetInteractTriggers(dungeon, PointOfInterestFeatureKit.Load<Trigger>(context, PointOfInterestFeatureKit.DungeonEntranceTriggerPath));

			// The baked entry is the map's mark, behind discovery, on both maps (MarkOnMap); the streamed marker would draw it twice.
			MapMarker marker = entrance.GetComponent<MapMarker>();
			if (marker != null)
			{
				marker.Type = MapMarkerType.DungeonEntrance;
				marker.Label = context.Record.Name;
				marker.ShowOnWorldMap = false;
				marker.ShowOnMinimap = false;
				EditorUtility.SetDirty(marker);
			}
			MarkOnMap(context, position);
			PointOfInterestFeatureKit.AssignSceneId(networkObject, context, 0xD06E);
			EditorUtility.SetDirty(dungeon);
			string sceneName = context.Points != null ? context.Points.SceneName : null;
			string siteId = context.Record.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
			if (!string.IsNullOrEmpty(sceneName))
			{
				PlaceArrival(entrance, sceneName, siteId, near =>
				{
					if (cave != null)
					{
						return DungeonEntranceShaper.CavernFloor(cave, near, out float floor) ? floor : (float?)null;
					}
					return context.GroundAt != null ? context.GroundAt(near.x, near.z) : (float?)null;
				}, spot);
			}
			(string dungeonName, DungeonTemplate template)? link = LinkFor?.Invoke(sceneName, siteId);
			if (link.HasValue && !string.IsNullOrEmpty(link.Value.dungeonName))
			{
				Link(dungeon, link.Value.dungeonName, link.Value.template);
				PointOfInterestFeatureKit.Note(context, $"dungeon entrance placed, leading to '{link.Value.dungeonName}'.");
			}
			else
			{
				PointOfInterestFeatureKit.Note(context, "dungeon entrance placed with an empty DungeonName: make a dungeon for it on the Dungeons page, or link one by hand.");
			}
		}

		/// <summary>
		/// Stands up the architecture whoever makes the dungeons has for this site (<see cref="DungeonEntranceArt"/>): where the
		/// ground was cut for it, over a door the props laid on level ground (a crypt, a barrow), or against a great cavern's
		/// wall. What the props had laid there is taken back. False, with nothing changed, where there is none or where the ground
		/// was cut for the structure kit's door: such a site gets one when its scene is cut again.
		/// </summary>
		private static bool TryOwnArt(PointOfInterestSiteContext context, out Vector3 origin, out float yaw, out StructureDoorway doorway, out CaveSystem cave, out Vector3? spot)
		{
			origin = default;
			yaw = 0f;
			doorway = default;
			cave = null;
			spot = null;
			if (DungeonEntranceArt.RoomFor == null || DungeonEntranceArt.Stand == null || context.Points == null || string.IsNullOrEmpty(context.Points.SceneName))
			{
				return false;
			}
			PointOfInterestRecord record = context.Record;
			DungeonEntranceAsk ask;
			DungeonEntranceRoom? room;
			float facing;
			if (DungeonEntranceShaper.TryPlan(context.Points.Shapes, record.Id, out DungeonEntranceShaper.Plan plan))
			{
				if (!plan.Room.HasValue)
				{
					return false;
				}
				ask = AskOf(context.Points.SceneName, record, plan);
				room = plan.Room;
				origin = plan.Threshold;
				facing = plan.Yaw;
			}
			else if (TryLaidDoor(context.Laid, out PointOfInterestSiteContext.PlacedProp laid, out _))
			{
				ask = AskOf(context.Points.SceneName, record);
				room = DungeonEntranceArt.RoomFor(ask);
				facing = Mathf.Repeat(laid.Rotation.eulerAngles.y + 180f, 360f);
				origin = laid.Position;
				if (room.HasValue && context.Terrains != null)
				{
					// Its way in lies on the ground, where the door before it went down inside itself.
					if (!DungeonEntranceShaper.Seat(context.GroundAt, origin, facing, null, DungeonEntranceGround.Level, room.Value, out DungeonEntranceShaper.Plan level, out _))
					{
						return false;
					}
					PointOfInterestTerrain.EditHeights(context.Terrains, context.Tiles, DungeonEntranceShaper.CutArea(level), (x, z, h) => DungeonEntranceShaper.CutHeight(level, x, z, h));
					origin = level.Threshold;
				}
			}
			else if (CaveShaper.TryForm(record.Kind, out _) && (cave = CaveShaper.SystemOf(context.Points, record.Id)) != null
				&& DungeonEntranceShaper.TryCavernGate(cave, record.Id, out DungeonEntranceShaper.CavernGate gate))
			{
				ask = AskOf(context.Points.SceneName, record, gate);
				room = DungeonEntranceArt.RoomFor(ask);
				facing = gate.Facing;
				// The gate's place is that of a flat front: one that lies back has its threshold as much farther out.
				origin = gate.Threshold + Turn(facing, Vector3.forward) * (room?.Into ?? 0f);
			}
			else
			{
				return false;
			}
			if (!room.HasValue)
			{
				return false;
			}
			GameObject root = context.AddChild(DungeonEntranceArt.RootName);
			StructureDoorway? stood = DungeonEntranceArt.Stand(ask, root.transform, origin, facing, context.TerrainFolder, context.Notes);
			if (!stood.HasValue)
			{
				UnityEngine.Object.DestroyImmediate(root);
				return false;
			}
			yaw = Mathf.Repeat(facing + 180f, 360f);
			doorway = stood.Value;
			DungeonEntranceRoom taken = room.Value;
			Vector3 at = origin, ahead = Turn(facing, Vector3.forward), side = Turn(facing, Vector3.right);
			int gone = context.TakeBack(prop =>
			{
				Vector3 d = prop.Position - at;
				float u = Vector3.Dot(d, ahead);
				// The bank's sides begin where the door stands back in the ground, not on the forecourt.
				return u > -taken.Rear - taken.Bed - 0.5f && u < taken.Front + 0.5f && Mathf.Abs(Vector3.Dot(d, side)) < taken.Half + (u < 0f ? taken.Bed : 0f) + 0.5f && Mathf.Abs(d.y) < 6f;
			});
			spot = origin + ahead * (taken.Front + 1f);
			PointOfInterestFeatureKit.Note(context, gone > 0 ? $"its entrance has its dungeon's own architecture; {gone} prop(s) gave way to it." : "its entrance has its dungeon's own architecture.");
			return true;
		}

		/// <summary>
		/// Stands an entrance's own architecture up again after the dungeon behind it changed, on the ground as it is cut. One
		/// with the structure kit's door keeps it, as its ground was cut for that.
		/// </summary>
		/// <param name="spot">Where who comes out of the dungeon has free ground before it now.</param>
		/// <returns>Whether anything in the scene changed.</returns>
		public static bool Restand(GameObject entrance, ScenePointsOfInterest points, string siteId, string folder, List<string> notes, out Vector3? spot)
		{
			spot = null;
			Transform site = entrance.transform.parent, old = site != null ? site.Find(DungeonEntranceArt.RootName) : null;
			DungeonEntranceAsk ask = old == null || DungeonEntranceArt.RoomFor == null || DungeonEntranceArt.Stand == null ? null : AskOf(points, siteId);
			if (ask == null || DungeonEntranceArt.IsCurrent != null && DungeonEntranceArt.IsCurrent(ask, folder))
			{
				return false;
			}
			DungeonEntranceRoom? room = DungeonEntranceArt.RoomFor(ask);
			DungeonEntranceRoom? cut = int.TryParse(siteId, out int id) && DungeonEntranceShaper.TryPlan(points.Shapes, id, out DungeonEntranceShaper.Plan plan) ? plan.Room : null;
			if (!room.HasValue || cut.HasValue && !cut.Value.Holds(room.Value))
			{
				notes?.Add($"The entrance in {points.SceneName} stays as it is: the one its dungeon has now needs other ground. Cut the scene again to get it.");
				return false;
			}
			Vector3 origin = old.position;
			float facing = old.eulerAngles.y, yaw = Mathf.Repeat(facing + 180f, 360f);
			var fresh = new GameObject(DungeonEntranceArt.RootName);
			fresh.transform.SetParent(site, false);
			StructureDoorway? stood = DungeonEntranceArt.Stand(ask, fresh.transform, origin, facing, folder, notes);
			if (!stood.HasValue)
			{
				UnityEngine.Object.DestroyImmediate(fresh);
				return false;
			}
			fresh.transform.SetSiblingIndex(old.GetSiblingIndex());
			UnityEngine.Object.DestroyImmediate(old.gameObject);
			spot = origin + Turn(facing, Vector3.forward) * (room.Value.Front + 1f);
			DoorwayBox(origin, yaw, 1f, stood.Value, out Vector3 position, out Vector3 size);
			entrance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
			if (entrance.TryGetComponent(out BoxCollider box))
			{
				box.size = size;
			}
			if (entrance.TryGetComponent(out Interactable interactable))
			{
				interactable.InteractionRange = Mathf.Max(6f, 0.5f * size.x + 4f);
				EditorUtility.SetDirty(interactable);
			}
			// The dark of the way in moves with it: the room whose middle was in the old one is replaced.
			SceneRoom way = PassageRoom(origin, yaw, 1f, stood.Value);
			if (points.Rooms != null)
			{
				int nearest = -1;
				float least = 12f;
				for (int i = 0; i < points.Rooms.Count; i++)
				{
					float away = Vector3.Distance(points.Rooms[i].Centre, way.Centre);
					if (away < least && Mathf.Abs(Mathf.DeltaAngle(points.Rooms[i].Yaw, yaw)) < 1f)
					{
						least = away;
						nearest = i;
					}
				}
				if (nearest >= 0)
				{
					points.Rooms[nearest] = way;
					EditorUtility.SetDirty(points);
				}
			}
			notes?.Add($"The entrance in {points.SceneName} was built again to match its dungeon. Rebuild the world scene details to take over its dark way in.");
			return true;
		}

		private static DungeonEntranceAsk AskOf(string sceneName, PointOfInterestRecord record, in DungeonEntranceShaper.Plan plan)
		{
			DungeonEntranceAsk ask = DungeonEntranceShaper.AskFor(sceneName, record, plan.Ground);
			ask.Pits = plan.Room.HasValue && plan.Room.Value.PitDeep > 0f;
			return ask;
		}

		/// <summary>For a door among graves or on a mound: there is no room for a pit, nor for more than the site's own ground.</summary>
		private static DungeonEntranceAsk AskOf(string sceneName, PointOfInterestRecord record)
		{
			DungeonEntranceAsk ask = DungeonEntranceShaper.AskFor(sceneName, record, DungeonEntranceGround.Level);
			ask.Pits = false;
			ask.MostHalf = Mathf.Max(StructurePieces.DungeonHalfWidth, 0.6f * record.Radius);
			return ask;
		}

		private static DungeonEntranceAsk AskOf(string sceneName, PointOfInterestRecord record, in DungeonEntranceShaper.CavernGate gate)
		{
			DungeonEntranceAsk ask = DungeonEntranceShaper.AskFor(sceneName, record, DungeonEntranceGround.Cliff);
			ask.Pits = false;
			ask.Shallow = true;
			ask.MostHalf = StructurePieces.DungeonHalfWidth * gate.Scale + 1f;
			ask.MostHigh = DungeonEntranceShaper.GateHeight * gate.Scale;
			return ask;
		}

		/// <summary>What a site of a scene that is already cut asks for, as when its entrance was stood up; null when the scene has no such site.</summary>
		public static DungeonEntranceAsk AskOf(ScenePointsOfInterest points, string siteId)
		{
			if (points == null || !int.TryParse(siteId, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int id))
			{
				return null;
			}
			foreach (PointOfInterestRecord record in points.Points)
			{
				if (record.Id != id)
				{
					continue;
				}
				if (DungeonEntranceShaper.TryPlan(points.Shapes, id, out DungeonEntranceShaper.Plan plan))
				{
					return AskOf(points.SceneName, record, plan);
				}
				CaveSystem cave = CaveShaper.TryForm(record.Kind, out _) ? CaveShaper.SystemOf(points, id) : null;
				return cave != null && DungeonEntranceShaper.TryCavernGate(cave, id, out DungeonEntranceShaper.CavernGate gate) ? AskOf(points.SceneName, record, gate) : AskOf(points.SceneName, record);
			}
			return null;
		}

		/// <summary>
		/// Marks the entrance on the map: a cave's gate as an entry of its own where it stands in the cavern (the cave's mouths keep
		/// the cave's), any other site's own entry as a dungeon entrance.
		/// </summary>
		private static void MarkOnMap(PointOfInterestSiteContext context, Vector3 doorway)
		{
			ScenePointOfInterest point = context.Root != null ? context.Root.GetComponentInParent<ScenePointOfInterest>() : null;
			if (point == null)
			{
				return;
			}
			if (CaveShaper.TryForm(context.Record.Kind, out _))
			{
				point.Entrances ??= new List<ScenePointOfInterestEntrance>();
				point.Entrances.Add(new ScenePointOfInterestEntrance
				{
					Position = doorway,
					Type = MapMarkerType.DungeonEntrance,
					Name = point.ResolvedName,
					Description = $"Dungeon entrance, deep inside {point.ResolvedName}: reached through the cave.",
				});
			}
			else
			{
				point.HoldsDungeon = true;
			}
			EditorUtility.SetDirty(point);
		}

		/// <summary>The passage behind the doorway as a dark room (SceneRoom): the client darkens what is drawn in it as indoors.</summary>
		private static void AddPassageRoom(PointOfInterestSiteContext context, Vector3 origin, float yaw, float scale, in StructureDoorway door)
		{
			if (context.Points == null)
			{
				return;
			}
			context.Points.Rooms ??= new List<SceneRoom>();
			context.Points.Rooms.Add(PassageRoom(origin, yaw, scale, door));
		}

		private static SceneRoom PassageRoom(Vector3 origin, float yaw, float scale, in StructureDoorway door) => new SceneRoom
		{
			Centre = origin + Turn(yaw, door.PassageCentre * scale),
			Yaw = yaw,
			HalfSize = Vector3.Max(Vector3.one * 0.2f, door.PassageHalfSize - Vector3.one * 0.1f) * scale,
		};

		/// <summary>
		/// The forecourt's dressing, in pairs about the door's axis (the door's frame: x across, −z out along the approach):
		/// braziers (torches before a barrow) either side of the steps' foot, a pair of guardian statues (standing stones before a
		/// barrow) and banners, then fallen stone on one side and a few bones. Every draw first, in a fixed order; nothing on water
		/// or, in a cavern, where its floor is not. Not <paramref name="full"/> (a crypt among its graves): the lights alone.
		/// </summary>
		private static void Dress(PointOfInterestSiteContext context, Vector3 origin, float yaw, float scale, in StructureDoorway door, CaveSystem cave, bool rustic, bool full)
		{
			DeterministicRNG random = context.Random;
			bool guardians = random.NextFloat() < 0.75f, banners = random.NextFloat() < 0.6f, rubble = random.NextFloat() < 0.8f;
			int rubbleSide = random.NextFloat() < 0.5f ? -1 : 1;
			bool column = random.NextFloat() < 0.5f;
			float rubbleTurn = random.NextFloat() * 360f;
			int bones = random.Next(3);
			var boneAt = new Vector3[bones];
			for (int i = 0; i < bones; i++)
			{
				boneAt[i] = new Vector3((random.NextFloat() < 0.5f ? -1f : 1f) * random.Range(2.6f, 4.0f), random.Range(-6.8f, -3.6f), random.NextFloat() * 360f);
			}
			float half = Mathf.Max(0.9f, 0.5f * door.Width);
			int laid = 0;
			void Lay(string tag, float x, float z, float turn, int salt)
			{
				Vector3 at = origin + Turn(yaw, new Vector3(x, 0f, z) * scale);
				float y;
				if (cave != null)
				{
					if (!DungeonEntranceShaper.CavernFloor(cave, at, out y))
					{
						return;
					}
				}
				else
				{
					if (context.IsWet(at.x, at.z, 0.3f))
					{
						return;
					}
					y = context.GroundAt != null ? context.GroundAt(at.x, at.z) : at.y;
				}
				GameObject prefab = context.ResolvePiece(tag, unchecked(context.Record.SiteSeed + salt * 7919));
				if (prefab == null)
				{
					return;
				}
				context.AddProp(prefab, new Vector3(at.x, y, at.z), Quaternion.Euler(0f, yaw + turn, 0f), Vector3.one * scale);
				laid++;
			}
			for (int s = -1; s <= 1; s += 2)
			{
				Lay(rustic ? "=TorchPost" : "=Brazier", s * (half + 1f), -3.2f, 0f, 1 + s);
				if (!full)
				{
					continue;
				}
				if (guardians)
				{
					Lay(rustic ? "=StandingStone" : "=Statue", s * (half + 2f), -5.6f, 0f, 5 + s);
				}
				if (banners && !rustic)
				{
					Lay("=BannerPole", s * 4.7f, -2.4f, 0f, 9 + s);
				}
			}
			if (rubble && full)
			{
				Lay(column && !rustic ? "=FallenColumn" : "=RubblePile", rubbleSide * 5.6f, -6.4f, rubbleTurn, 12);
			}
			for (int i = 0; i < (full ? bones : 0); i++)
			{
				Lay("=BonePile", boneAt[i].x, boneAt[i].y, boneAt[i].z, 20 + i);
			}
			PointOfInterestFeatureKit.Note(context, $"dungeon forecourt: {laid} piece(s) laid about the door.");
		}
	}
}
#endif
