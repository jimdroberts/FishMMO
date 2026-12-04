using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>One player's position for a pass.</summary>
	public struct ViewerPoint
	{
		/// <summary>Position across.</summary>
		public float X;

		/// <summary>Height.</summary>
		public float Y;

		/// <summary>Position along.</summary>
		public float Z;

		/// <summary>The scene instance the player is in.</summary>
		public int Partition;
	}

	/// <summary>
	/// Where every player stood at the last refresh, per scene instance (partition): the one player list the server's
	/// proximity systems share, so slot parking and the AI LOD pass read the same answer and it is gathered once.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Engine-free Core data, a world resource. The engine side (<see cref="ViewerFeedHost"/>) refills it from the
	/// lag-compensation recording, which records every player every tick; the systems only read it. Fixed memory: the
	/// point array and the grid are sized once from the viewer capacity, and a player past it is refused.
	/// </para>
	/// <para>
	/// <see cref="Known"/> is the honesty flag: false when nothing records player positions on this process, so an empty
	/// list is not an answer, and no reader may take "no player near" from it.
	/// </para>
	/// </remarks>
	public sealed class ViewerFeed
	{
		/// <summary>The most players a refresh holds, by default.</summary>
		public const int DefaultCapacity = 8192;

		/// <summary>The grid's default cell size, in metres.</summary>
		public const float DefaultCellSize = 64f;

		/// <summary>This refresh's players, by viewer index, on the ground plane, layered by partition.</summary>
		public readonly SpatialGrid Grid;

		/// <summary>This refresh's players, index 0 to <see cref="Count"/>.</summary>
		public readonly ViewerPoint[] Points;

		/// <summary>Players this refresh.</summary>
		public int Count { get; private set; }

		/// <summary>Whether the list is an answer; false when nothing records player positions.</summary>
		public bool Known;

		/// <summary>Refreshes so far.</summary>
		public long Refreshes;

		/// <summary>Players refused because <see cref="Points"/> was full.</summary>
		public long Refused { get; private set; }

		/// <summary>Makes a feed for <paramref name="capacity"/> players.</summary>
		/// <param name="capacity">The most players at once.</param>
		/// <param name="cellSize">The grid's cell size, in metres.</param>
		public ViewerFeed(int capacity = DefaultCapacity, float cellSize = DefaultCellSize)
		{
			Grid = new SpatialGrid(cellSize, capacity);
			Points = new ViewerPoint[capacity];
		}

		/// <summary>Forgets the last refresh's players.</summary>
		public void Clear()
		{
			Grid.Clear();
			Count = 0;
		}

		/// <summary>Adds a player for this refresh; refused once <see cref="Points"/> is full.</summary>
		/// <param name="x">Position across.</param>
		/// <param name="y">Height.</param>
		/// <param name="z">Position along.</param>
		/// <param name="partition">The scene instance the player is in.</param>
		/// <returns>True when the player was added.</returns>
		public bool Add(float x, float y, float z, int partition)
		{
			if (Count >= Points.Length)
			{
				Refused++;
				return false;
			}
			Points[Count] = new ViewerPoint { X = x, Y = y, Z = z, Partition = partition };
			Grid.Set(Count, x, z, partition);
			Count++;
			return true;
		}
	}
}
