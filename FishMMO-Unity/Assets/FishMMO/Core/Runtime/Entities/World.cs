using System;
using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>
	/// Every entity and component of one simulation: one per server process, one on the client. Systems
	/// (<see cref="GameSystem"/>) read and change it each tick through the <see cref="SystemScheduler"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Creating an entity is safe at any time, including while a system walks a store: a new entity has no
	/// components until something gives it one. Adding or removing components and destroying entities while
	/// stores are being walked is not: systems do those through <see cref="Commands"/>, which the scheduler
	/// applies at the end of each phase.
	/// </para>
	/// <para>
	/// Not thread-safe. The world belongs to the thread that ticks it.
	/// </para>
	/// </remarks>
	public sealed class World
	{
		private int[] generations = new int[64];
		private bool[] alive = new bool[64];
		private int[] free = new int[64];
		private int freeCount;
		private int nextIndex;
		private int aliveCount;

		private IComponentStore[] stores = new IComponentStore[32];
		private readonly List<IComponentStore> storeList = new List<IComponentStore>();
		private IEventStream[] streams = new IEventStream[16];
		private readonly List<IEventStream> streamList = new List<IEventStream>();

		/// <summary>Creates an empty world.</summary>
		public World()
		{
			Commands = new CommandBuffer(this);
		}

		/// <summary>Structural changes deferred to the end of the current phase.</summary>
		public CommandBuffer Commands { get; }

		/// <summary>
		/// The world's fixed-capacity component tables, or null until <see cref="CreateTables"/> makes them. Hot data a
		/// system loops over every tick lives here; the sparse stores keep everything else.
		/// </summary>
		public TableStorage Tables { get; private set; }

		/// <summary>How systems run their loops; inline unless the host installs a runner that spreads them over workers.</summary>
		public IJobRunner Jobs { get; set; } = InlineJobRunner.Instance;

		/// <summary>
		/// Makes the world's tables over one arena of <paramref name="arenaBytes"/> bytes, sized from baked numbers with
		/// <see cref="TableStorage.BytesFor"/>. Once per world.
		/// </summary>
		/// <param name="arenaBytes">The arena's fixed size.</param>
		/// <param name="entityCapacity">Entity indices to reserve locations for up front.</param>
		/// <returns>The new storage.</returns>
		/// <exception cref="InvalidOperationException">The world already has tables.</exception>
		public TableStorage CreateTables(int arenaBytes, int entityCapacity)
		{
			if (Tables != null)
			{
				throw new InvalidOperationException("This world already has its tables.");
			}
			Tables = new TableStorage(this, new ComponentArena(arenaBytes), entityCapacity);
			return Tables;
		}

		/// <summary>
		/// True while a <see cref="SystemScheduler"/> is ticking this world: structural changes then go through
		/// <see cref="Commands"/>, since a system may be walking a store.
		/// </summary>
		public bool IsTicking { get; internal set; }

		/// <summary>How many entities are alive.</summary>
		public int EntityCount => aliveCount;

		/// <summary>Every store that exists so far, in creation order.</summary>
		public IReadOnlyList<IComponentStore> Stores => storeList;

		/// <summary>A new entity with no components.</summary>
		public Entity Create()
		{
			int index;
			if (freeCount > 0)
			{
				index = free[--freeCount];
			}
			else
			{
				index = nextIndex++;
				EnsureIndexCapacity(nextIndex);
			}
			return Activate(index);
		}

		#region Index bands
		/// <summary>
		/// A run of entity indices kept for one kind of entity, with its own free list.
		/// </summary>
		/// <remarks>
		/// A sparse store's table is as long as the highest entity index that ever had its component. A world that makes
		/// tens of thousands of NPC slot entities as its scenes load hands a player who joins later an index above all of
		/// them, so every store only players use (chat state, hotkey bars) held a table that size for a few thousand
		/// players. A band reserved before those entities exist keeps players' indices low and together.
		/// </remarks>
		private struct Band
		{
			public int Start;
			public int End;
			public int[] Free;
			public int FreeCount;
		}

		private Band[] bands = new Band[2];
		private int bandCount;

		/// <summary>Entities asked of a full band, made from the general indices instead (<see cref="Create(int)"/>).</summary>
		public long BandOverflows { get; private set; }

		/// <summary>
		/// Keeps the next <paramref name="capacity"/> entity indices for <see cref="Create(int)"/> with the returned band.
		/// Reserve before the world makes many entities, so the band's indices are low.
		/// </summary>
		/// <param name="capacity">Indices in the band.</param>
		/// <returns>The band, 1 or more; 0 is never a band (<see cref="Create(int)"/> with 0 is <see cref="Create()"/>).</returns>
		public int ReserveBand(int capacity)
		{
			if (capacity <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(capacity), "A band needs at least one index.");
			}
			if (bandCount == bands.Length)
			{
				Array.Resize(ref bands, bands.Length * 2);
			}
			int start = nextIndex;
			nextIndex += capacity;
			EnsureIndexCapacity(nextIndex);
			var band = new Band { Start = start, End = start + capacity, Free = new int[capacity], FreeCount = capacity };
			// Lowest index on top: the band fills from its start.
			for (int i = 0; i < capacity; ++i)
			{
				band.Free[i] = band.End - 1 - i;
			}
			bands[bandCount++] = band;
			return bandCount;
		}

		/// <summary>The indices band <paramref name="band"/> keeps: [start, end).</summary>
		public (int Start, int End) BandRange(int band) =>
			band >= 1 && band <= bandCount ? (bands[band - 1].Start, bands[band - 1].End) : (0, 0);

		/// <summary>
		/// A new entity with no components, from <paramref name="band"/>'s indices (<see cref="ReserveBand"/>). A full band,
		/// or band 0, gives one from the general indices (counted in <see cref="BandOverflows"/> when the band was full).
		/// </summary>
		public Entity Create(int band)
		{
			if (band < 1 || band > bandCount)
			{
				return Create();
			}
			ref Band b = ref bands[band - 1];
			if (b.FreeCount == 0)
			{
				BandOverflows++;
				return Create();
			}
			return Activate(b.Free[--b.FreeCount]);
		}

		/// <summary>Gives a destroyed index back to its band; false when no band keeps it.</summary>
		private bool ReturnToBand(int index)
		{
			for (int i = 0; i < bandCount; ++i)
			{
				ref Band b = ref bands[i];
				if (index >= b.Start && index < b.End)
				{
					b.Free[b.FreeCount++] = index;
					return true;
				}
			}
			return false;
		}
		#endregion

		private void EnsureIndexCapacity(int count)
		{
			if (count <= generations.Length)
			{
				return;
			}
			int size = generations.Length;
			while (size < count)
			{
				size *= 2;
			}
			Array.Resize(ref generations, size);
			Array.Resize(ref alive, size);
		}

		private Entity Activate(int index)
		{
			int generation = generations[index] + 1;
			if (generation <= 0)
			{
				generation = 1;   // wrapped after two billion uses of one slot
			}
			generations[index] = generation;
			alive[index] = true;
			aliveCount++;
			return new Entity(index, generation);
		}

		/// <summary>Whether <paramref name="entity"/> still exists.</summary>
		public bool IsAlive(Entity entity) =>
			!entity.IsNull && entity.Index < nextIndex && alive[entity.Index] && generations[entity.Index] == entity.Generation;

		/// <summary>
		/// Destroys <paramref name="entity"/> and every component it has, at once. Inside a system, use
		/// <see cref="CommandBuffer.Destroy"/> instead.
		/// </summary>
		public bool Destroy(Entity entity)
		{
			if (!IsAlive(entity))
			{
				return false;
			}
			for (int i = 0; i < storeList.Count; i++)
			{
				storeList[i].Remove(entity);
			}
			Tables?.OnDestroyed(entity);
			alive[entity.Index] = false;
			aliveCount--;
			if (ReturnToBand(entity.Index))
			{
				return true;
			}
			if (freeCount == free.Length)
			{
				Array.Resize(ref free, free.Length * 2);
			}
			free[freeCount++] = entity.Index;
			return true;
		}

		/// <summary>The store of component type <typeparamref name="T"/>, created on first use.</summary>
		public ComponentStore<T> Store<T>() where T : struct
		{
			int id = ComponentType<T>.Id;
			if (id >= stores.Length)
			{
				Array.Resize(ref stores, Math.Max(stores.Length * 2, id + 1));
			}
			IComponentStore store = stores[id];
			if (store == null)
			{
				store = new ComponentStore<T>();
				stores[id] = store;
				storeList.Add(store);
			}
			return (ComponentStore<T>)store;
		}

		/// <summary>Gives <paramref name="entity"/> a component at once, replacing one it has. Inside a system, use <see cref="CommandBuffer.Add{T}"/>.</summary>
		public void Add<T>(Entity entity, in T component) where T : struct
		{
			if (!IsAlive(entity))
			{
				throw new InvalidOperationException($"{entity} is not alive.");
			}
			Store<T>().Set(entity, component);
		}

		/// <summary>Whether <paramref name="entity"/> has a <typeparamref name="T"/>.</summary>
		public bool Has<T>(Entity entity) where T : struct => Store<T>().Has(entity);

		/// <summary><paramref name="entity"/>'s <typeparamref name="T"/>, by reference. Throws when it has none.</summary>
		public ref T Get<T>(Entity entity) where T : struct => ref Store<T>().Get(entity);

		/// <summary>Removes <paramref name="entity"/>'s <typeparamref name="T"/> at once. Inside a system, use <see cref="CommandBuffer.Remove{T}"/>.</summary>
		public bool Remove<T>(Entity entity) where T : struct => Store<T>().Remove(entity);

		/// <summary>The stream of events of type <typeparamref name="T"/>, created on first use.</summary>
		public EventStream<T> Events<T>() where T : struct
		{
			int id = EventType<T>.Id;
			if (id >= streams.Length)
			{
				Array.Resize(ref streams, Math.Max(streams.Length * 2, id + 1));
			}
			IEventStream stream = streams[id];
			if (stream == null)
			{
				stream = new EventStream<T>();
				streams[id] = stream;
				streamList.Add(stream);
			}
			return (EventStream<T>)stream;
		}

		private readonly Dictionary<Type, object> resources = new Dictionary<Type, object>(FishMMO.Core.KeyComparers.For<Type>());

		/// <summary>
		/// The world's single <typeparamref name="T"/>, created on first use: state that belongs to the whole
		/// simulation rather than to an entity (an effect queue, a registry of handlers).
		/// </summary>
		public T Resource<T>() where T : class, new()
		{
			if (!resources.TryGetValue(typeof(T), out object value))
			{
				value = new T();
				resources[typeof(T)] = value;
			}
			return (T)value;
		}

		/// <summary>Makes <paramref name="value"/> the world's single <typeparamref name="T"/>, replacing any before it.</summary>
		public void SetResource<T>(T value) where T : class
		{
			resources[typeof(T)] = value ?? throw new ArgumentNullException(nameof(value));
		}

		/// <summary>The world's <typeparamref name="T"/>, or false when it has none (none is created).</summary>
		public bool TryGetResource<T>(out T value) where T : class
		{
			if (resources.TryGetValue(typeof(T), out object found))
			{
				value = (T)found;
				return true;
			}
			value = null;
			return false;
		}

		/// <summary>Empties every event stream: the end of a tick.</summary>
		public void ClearEvents()
		{
			for (int i = 0; i < streamList.Count; i++)
			{
				streamList[i].Clear();
			}
		}
	}
}
