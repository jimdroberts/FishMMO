using System;

namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>Why a scene-placed network object is or is not parked.</summary>
	public enum SceneObjectVerdict : byte
	{
		/// <summary>Parked while no player is near.</summary>
		Parkable = 0,

		/// <summary>Not placed in a scene (spawned from a prefab): spawners and pools own those.</summary>
		NotSceneObject,

		/// <summary>Not spawned on the server when its scene loaded (left inactive by design, or not networked).</summary>
		NotSpawned,

		/// <summary>Global: every client observes it wherever it stands.</summary>
		Global,

		/// <summary>Nested under another network object, which owns its spawning.</summary>
		Nested,

		/// <summary>Holds network objects of its own beneath it.</summary>
		HoldsNetworkObjects,

		/// <summary>
		/// Its observer ignores the manager's conditions, so it is not seen through the hash grid and the grid reach says
		/// nothing about who can see it (a Titan seen across the world).
		/// </summary>
		OwnObserverRules,

		/// <summary>
		/// Something on it has not agreed to parking (no <c>IParkableSceneBehaviour</c>): state in sync types, read from
		/// afar, or per-tick work that must go on. A region, a plot, a waypoint, a dungeon entrance.
		/// </summary>
		NotOptedIn,

		/// <summary>More parkable behaviours than a slot keeps; counted, and the object stays in the world.</summary>
		TooManyBehaviours,
	}

	/// <summary>What the parking host found on a scene-placed network object, for <see cref="SceneObjectParkingRules.Classify"/>.</summary>
	public struct SceneObjectTraits
	{
		/// <summary>Placed in a scene rather than instantiated.</summary>
		public bool IsSceneObject;

		/// <summary>Spawned on the server.</summary>
		public bool IsSpawned;

		/// <summary>Observed by every client wherever it is.</summary>
		public bool IsGlobal;

		/// <summary>Nested under another network object.</summary>
		public bool IsNested;

		/// <summary>Holds other network objects beneath it.</summary>
		public bool HoldsNetworkObjects;

		/// <summary>Its observer is set to ignore the manager's conditions.</summary>
		public bool IgnoresManagerConditions;

		/// <summary>Behaviours in its hierarchy, its NetworkSystemObject marker and NetworkInterestObject aside.</summary>
		public int Behaviours;

		/// <summary>How many of <see cref="Behaviours"/> agree to parking.</summary>
		public int Parkable;
	}

	/// <summary>
	/// The pure rules of scene object parking: which objects park, and the observer grid cells the wake and park reach are
	/// counted in.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why cells and not metres.</b> Spawner occupants carry a distance condition (100 m, hidden past 125 m), so they wake
	/// at 110 m and park beyond 125 m. Scene-placed objects carry none: the scene server's default observer conditions are
	/// the scene, the hash grid and the visibility budget (which admits anything unclassified). They are therefore seen by
	/// every player whose grid cell is next to theirs: FishNet's <c>HashGrid</c> with accuracy 250 makes 125 m cells and
	/// admits the 3 x 3 block around a player, from 125 m to 250 m away along each axis (375 m beside an axis, where the
	/// cell either side of zero is twice as wide). Waking at 110 m would leave doors missing from screens that show them
	/// today, so the reach is counted in those same cells, worked out the same way.
	/// </para>
	/// <para>
	/// An object wakes when a player is within <see cref="SceneObjectParkingSettings.WakeCells"/> cells of it (2: a full
	/// cell of lead, at least 125 m, before the grid admits the player), and parks after
	/// <see cref="SceneObjectParkingSettings.ParkDelaySeconds"/> with no player within
	/// <see cref="SceneObjectParkingSettings.ParkCells"/> cells, by which time no observer holds it. FishNet refreshes a
	/// player's cell at most once a second; a cell of lead is far more than a second of any travel.
	/// </para>
	/// </remarks>
	public static class SceneObjectParkingRules
	{
		/// <summary>The cell FishNet's hash grid puts a coordinate in: truncated to whole metres, then divided, toward zero.</summary>
		/// <param name="value">A world coordinate on one ground axis.</param>
		/// <param name="cellSize">Half the hash grid's accuracy, rounded up.</param>
		/// <returns>The cell index on that axis.</returns>
		public static int GridCell(float value, int cellSize) => (int)value / cellSize;

		/// <summary>How many cells apart two cells are, the larger of the two axes (what the grid's 3 x 3 block counts).</summary>
		/// <param name="ax">First cell across.</param>
		/// <param name="az">First cell along.</param>
		/// <param name="bx">Second cell across.</param>
		/// <param name="bz">Second cell along.</param>
		/// <returns>The cell distance.</returns>
		public static int CellDistance(int ax, int az, int bx, int bz) => Math.Max(Math.Abs(ax - bx), Math.Abs(az - bz));

		/// <summary>The hash grid's cell size from its accuracy, as FishNet works it out.</summary>
		/// <param name="accuracy">The <c>HashGrid</c> accuracy, in metres.</param>
		/// <returns>The cell size, in metres.</returns>
		public static int CellSizeForAccuracy(int accuracy) => Math.Max(1, (accuracy + 1) / 2);

		/// <summary>Whether a parked object a player is <paramref name="cellDistance"/> cells from wakes.</summary>
		/// <param name="cellDistance">The player's distance from the object, in cells.</param>
		/// <param name="settings">The rules.</param>
		/// <returns>True when it wakes.</returns>
		public static bool Wakes(int cellDistance, SceneObjectParkingSettings settings) => cellDistance <= settings.WakeCells;

		/// <summary>Whether a player <paramref name="cellDistance"/> cells away keeps a live object from parking.</summary>
		/// <param name="cellDistance">The player's distance from the object, in cells.</param>
		/// <param name="settings">The rules.</param>
		/// <returns>True when the player counts as near.</returns>
		public static bool KeepsAwake(int cellDistance, SceneObjectParkingSettings settings) => cellDistance <= settings.ParkCells;

		/// <summary>Which scene-placed objects park.</summary>
		/// <param name="traits">What was found on the object.</param>
		/// <param name="maxBehaviours">The most parkable behaviours a slot keeps.</param>
		/// <returns>The verdict; only <see cref="SceneObjectVerdict.Parkable"/> parks.</returns>
		public static SceneObjectVerdict Classify(in SceneObjectTraits traits, int maxBehaviours)
		{
			if (!traits.IsSceneObject)
			{
				return SceneObjectVerdict.NotSceneObject;
			}
			if (!traits.IsSpawned)
			{
				return SceneObjectVerdict.NotSpawned;
			}
			if (traits.IsGlobal)
			{
				return SceneObjectVerdict.Global;
			}
			if (traits.IsNested)
			{
				return SceneObjectVerdict.Nested;
			}
			if (traits.HoldsNetworkObjects)
			{
				return SceneObjectVerdict.HoldsNetworkObjects;
			}
			if (traits.IgnoresManagerConditions)
			{
				return SceneObjectVerdict.OwnObserverRules;
			}
			// Nothing on it at all has vouched for it either: an empty network object is kept, not assumed safe.
			if (traits.Behaviours <= 0 || traits.Parkable < traits.Behaviours)
			{
				return SceneObjectVerdict.NotOptedIn;
			}
			if (traits.Parkable > maxBehaviours)
			{
				return SceneObjectVerdict.TooManyBehaviours;
			}
			return SceneObjectVerdict.Parkable;
		}

		/// <summary>Keeps the settings usable: at least one cell of lead before the grid admits a player, and a park reach no shorter than the wake reach.</summary>
		/// <param name="settings">The settings, changed in place.</param>
		public static void Sanitize(SceneObjectParkingSettings settings)
		{
			settings.GridCellSize = Math.Max(1, settings.GridCellSize);
			settings.WakeCells = Math.Max(2, settings.WakeCells);
			settings.ParkCells = Math.Max(settings.WakeCells, settings.ParkCells);
			if (!(settings.ParkDelaySeconds >= 0f))
			{
				settings.ParkDelaySeconds = 0f;
			}
			if (!(settings.PassIntervalSeconds > 0f))
			{
				settings.PassIntervalSeconds = 0.5f;
			}
		}
	}
}
