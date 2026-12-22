using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>The reach and timings scene object parking runs on.</summary>
	public sealed class SceneObjectParkingSettings
	{
		/// <summary>Configuration key: 1 (or missing) parks scene-placed objects nobody is near; 0 keeps every one in the world.</summary>
		public const string EnabledKey = "SceneObjectParking";

		/// <summary>
		/// The scene object interest grid's cell size, in metres (<see cref="FishMMO.Shared.SceneObjectInterest.CellSize"/>).
		/// Scene-placed objects start for players in the 3 x 3 cells around theirs, so this is what the reach counts in.
		/// </summary>
		public int GridCellSize = 125;

		/// <summary>A parked object wakes when a player is this many cells from it: one more than scene object interest starts it at, so it is awake a full cell before it starts for anyone.</summary>
		public int WakeCells = 2;

		/// <summary>A live object parks once no player has been within this many cells of it for <see cref="ParkDelaySeconds"/>.</summary>
		public int ParkCells = 2;

		/// <summary>How long nobody must have been within the park reach before a live object parks, in seconds.</summary>
		public float ParkDelaySeconds = 30f;

		/// <summary>Seconds between proximity passes.</summary>
		public float PassIntervalSeconds = 0.5f;
	}

	/// <summary>A parked object to wake, with how many cells its nearest player is from it.</summary>
	public struct SceneObjectWake
	{
		/// <summary>The object's row.</summary>
		public Entity Entity;

		/// <summary>Its slot id.</summary>
		public int Slot;

		/// <summary>The nearest player's distance from it, in cells, for nearest-first waking.</summary>
		public int CellDistance;
	}

	/// <summary>
	/// Everything scene object parking shares between the engine side (which despawns and spawns the objects) and
	/// <see cref="SceneObjectProximitySystem"/> (which decides who wakes and who parks). A world resource.
	/// </summary>
	/// <remarks>
	/// Fixed memory: the cell indexes, the per-slot arrays and both queues are sized once from the slot capacity. A queue
	/// holds at most one entry per slot, so it cannot overflow.
	/// </remarks>
	public sealed class SceneObjectParkingState
	{
		/// <summary>The rules.</summary>
		public readonly SceneObjectParkingSettings Settings;

		/// <summary>The players: the server's shared viewer feed, or a feed of this state's own in tests.</summary>
		public readonly ViewerFeed Feed;

		/// <summary>Parked objects by grid cell, layered by partition.</summary>
		public readonly SceneObjectCellIndex Parked;

		/// <summary>Live objects by grid cell, layered by partition.</summary>
		public readonly SceneObjectCellIndex Live;

		/// <summary>Slot id to its row.</summary>
		public readonly Entity[] SlotEntities;

		/// <summary>The live table, whose rows the pass walks for the park delay.</summary>
		public Table LiveTable;

		/// <summary>Objects to wake, nearest first, index 0 to <see cref="WakeCount"/>; filled by a pass, drained by the engine side.</summary>
		public readonly SceneObjectWake[] WakeQueue;

		/// <summary>Entries in <see cref="WakeQueue"/>.</summary>
		public int WakeCount;

		/// <summary>Live objects nobody has been near for long enough, index 0 to <see cref="ParkCount"/>.</summary>
		public readonly Entity[] ParkQueue;

		/// <summary>Entries in <see cref="ParkQueue"/>.</summary>
		public int ParkCount;

		/// <summary>Set by the engine side when it has refreshed the feed; cleared by the pass.</summary>
		public bool PassDue;

		/// <summary>Seconds since the previous pass, set with <see cref="PassDue"/>.</summary>
		public float PassSeconds;

		/// <summary>Passes run.</summary>
		public long Passes;

		/// <summary>
		/// Whether the viewer list is an answer. False when nothing records player positions on this process: then nothing
		/// parks, because "no player near" was not measured.
		/// </summary>
		public bool ViewersKnown
		{
			get => Feed.Known;
			set => Feed.Known = value;
		}

		/// <summary>Per slot id, the pass that last found a player within its park reach.</summary>
		internal readonly long[] NearOnPass;

		/// <summary>Per slot id, the pass that last queued it to wake.</summary>
		internal readonly long[] QueuedOnPass;

		/// <summary>Per slot id, its index in <see cref="Unsorted"/> this pass.</summary>
		internal readonly int[] QueueIndex;

		/// <summary>This pass's wakes before they are ordered nearest first.</summary>
		internal readonly SceneObjectWake[] Unsorted;

		/// <summary>Per cell distance, how many wakes (then where each distance starts), for the ordering.</summary>
		internal readonly int[] DistanceCounts;

		/// <summary>Makes the state for <paramref name="slotCapacity"/> objects.</summary>
		/// <param name="settings">The rules.</param>
		/// <param name="liveTable">The live table.</param>
		/// <param name="slotCapacity">The most objects at once.</param>
		/// <param name="viewerCapacity">The most players at once, for a feed of the state's own.</param>
		/// <param name="feed">The shared players; null makes a feed of the state's own.</param>
		public SceneObjectParkingState(SceneObjectParkingSettings settings, Table liveTable, int slotCapacity, int viewerCapacity, ViewerFeed feed = null)
		{
			Settings = settings ?? new SceneObjectParkingSettings();
			SceneObjectParkingRules.Sanitize(Settings);
			LiveTable = liveTable;
			Feed = feed ?? new ViewerFeed(viewerCapacity);
			Parked = new SceneObjectCellIndex(slotCapacity);
			Live = new SceneObjectCellIndex(slotCapacity);
			SlotEntities = new Entity[slotCapacity];
			WakeQueue = new SceneObjectWake[slotCapacity];
			ParkQueue = new Entity[slotCapacity];
			NearOnPass = new long[slotCapacity];
			QueuedOnPass = new long[slotCapacity];
			QueueIndex = new int[slotCapacity];
			Unsorted = new SceneObjectWake[slotCapacity];
			DistanceCounts = new int[Settings.WakeCells + 2];
		}

		/// <summary>The slot capacity.</summary>
		public int Capacity => SlotEntities.Length;
	}
}
