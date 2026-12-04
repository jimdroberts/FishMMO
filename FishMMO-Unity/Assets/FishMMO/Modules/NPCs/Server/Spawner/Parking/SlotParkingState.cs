using System.Collections.Generic;
using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>The distances and timings slot parking runs on.</summary>
	public sealed class SlotParkingSettings
	{
		/// <summary>A moving NPC wakes when a player comes this close, in metres.</summary>
		public float WakeDistance = 130f;

		/// <summary>The most a moving NPC stays awake: it parks once no player has been this close for <see cref="ParkDelaySeconds"/>.</summary>
		public float ParkDistance = 150f;

		/// <summary>
		/// A static object (a gathering node) wakes when a player comes this close, in metres: past the 100 m at which
		/// observers first see objects, so it exists before anyone can see it.
		/// </summary>
		public float StaticWakeDistance = 110f;

		/// <summary>
		/// A static object parks once no player has been this close for <see cref="ParkDelaySeconds"/>: the 125 m at which
		/// observers stop seeing objects, so nobody watching ever sees it vanish.
		/// </summary>
		public float StaticParkDistance = 125f;

		/// <summary>How long nobody must have been within the park distance before a live slot parks.</summary>
		public float ParkDelaySeconds = 30f;

		/// <summary>Seconds between proximity passes.</summary>
		public float PassIntervalSeconds = 0.5f;

		/// <summary>Grid cell size, in metres.</summary>
		public float CellSize = 64f;
	}

	/// <summary>A parked slot to wake, with how close its nearest player is.</summary>
	public struct WakeRequest
	{
		/// <summary>The slot's entity.</summary>
		public Entity Entity;

		/// <summary>The squared distance to the nearest player, for nearest-first waking.</summary>
		public float DistanceSquared;
	}

	/// <summary>
	/// Everything slot parking shares between the engine side (which spawns and despawns the views) and
	/// <see cref="SlotProximitySystem"/> (which decides who wakes and who parks). A world resource.
	/// </summary>
	public sealed class SlotParkingState
	{
		/// <summary>The rules.</summary>
		public readonly SlotParkingSettings Settings;

		/// <summary>Parked moving slots, by slot id, layered by partition.</summary>
		public readonly SpatialGrid ParkedMoving;

		/// <summary>Parked static slots, by slot id, layered by partition.</summary>
		public readonly SpatialGrid ParkedStatic;

		/// <summary>
		/// The players: the server's shared <see cref="ViewerFeed"/>, refreshed by the engine side before each pass (the AI
		/// LOD pass reads the same one), or a feed of this state's own in tests.
		/// </summary>
		public readonly ViewerFeed Feed;

		/// <summary>This pass's players, by viewer index, layered by partition.</summary>
		public SpatialGrid Viewers => Feed.Grid;

		/// <summary>Live moving slots.</summary>
		public readonly Query LiveMoving;

		/// <summary>Live static slots.</summary>
		public readonly Query LiveStatic;

		/// <summary>This pass's players, index 0 to <see cref="ViewerCount"/>.</summary>
		public ViewerPoint[] ViewerPoints => Feed.Points;

		/// <summary>Players this pass.</summary>
		public int ViewerCount => Feed.Count;

		/// <summary>Slot id to its entity, for turning a grid hit back into a table row.</summary>
		public readonly Entity[] SlotEntities;

		/// <summary>Slots to wake, nearest first; filled by a pass, drained by the engine side.</summary>
		public readonly List<WakeRequest> WakeQueue = new List<WakeRequest>();

		/// <summary>Live slots nobody has been near for long enough; filled by a pass, drained by the engine side.</summary>
		public readonly List<Entity> ParkQueue = new List<Entity>();

		/// <summary>Set by the engine side when it has refreshed <see cref="Viewers"/> and the live positions; cleared by the pass.</summary>
		public bool PassDue;

		/// <summary>
		/// Whether the viewer list is an answer. False when nothing records player positions on this process: then nothing
		/// parks, because "no player here" was not measured.
		/// </summary>
		public bool ViewersKnown
		{
			get => Feed.Known;
			set => Feed.Known = value;
		}

		/// <summary>Seconds since the previous pass, set with <see cref="PassDue"/>.</summary>
		public float PassSeconds;

		/// <summary>Passes run.</summary>
		public long Passes;

		/// <summary>Scratch for grid hits.</summary>
		internal readonly List<int> Hits = new List<int>();

		/// <summary>Per slot id, the pass that last queued it, so a slot near two players is queued once.</summary>
		internal readonly long[] QueuedOnPass;

		/// <summary>Per slot id, its index in <see cref="WakeQueue"/> this pass.</summary>
		internal readonly int[] QueueIndex;

		/// <summary>Forgets last pass's players.</summary>
		public void ClearViewers() => Feed.Clear();

		/// <summary>Adds a player for this pass; refused once <see cref="ViewerPoints"/> is full.</summary>
		/// <param name="x">Position across.</param>
		/// <param name="z">Position along.</param>
		/// <param name="partition">The scene instance the player is in.</param>
		/// <returns>True when the player was added.</returns>
		public bool AddViewer(float x, float z, int partition) => Feed.Add(x, 0f, z, partition);

		/// <summary>Makes the state for <paramref name="slotCapacity"/> slots and <paramref name="viewerCapacity"/> players.</summary>
		/// <param name="settings">The rules.</param>
		/// <param name="tables">The world's tables, for the live queries.</param>
		/// <param name="slotCapacity">The most slots at once.</param>
		/// <param name="viewerCapacity">The most players at once, for a feed of the state's own.</param>
		/// <param name="feed">The shared players; null makes a feed of the state's own.</param>
		public SlotParkingState(SlotParkingSettings settings, TableStorage tables, int slotCapacity, int viewerCapacity, ViewerFeed feed = null)
		{
			Settings = settings;
			ParkedMoving = new SpatialGrid(settings.CellSize, slotCapacity);
			ParkedStatic = new SpatialGrid(settings.CellSize, slotCapacity);
			Feed = feed ?? new ViewerFeed(viewerCapacity, settings.CellSize);
			LiveMoving = new Query(tables).Require<SpawnSlot>().Require<LiveSlot>().Exclude<StaticSlot>();
			LiveStatic = new Query(tables).Require<SpawnSlot>().Require<LiveSlot>().Require<StaticSlot>();
			SlotEntities = new Entity[slotCapacity];
			QueuedOnPass = new long[slotCapacity];
			QueueIndex = new int[slotCapacity];
		}
	}
}
