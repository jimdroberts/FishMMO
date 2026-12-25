using System;
using System.Collections.Generic;
using KinematicCharacterController;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the interest rules need to know about each connection, read once a tick and found by the connection's id: where its
	/// character stands and its place in the visibility ranking.
	/// </summary>
	/// <remarks>
	/// Every object asks about the same connections in a pass, tens of thousands of pairs a tick on a full server, and finding
	/// the connection in a dictionary was most of what an answer cost.
	/// <para>
	/// A server split into lanes resolves interest for all of them at once, where neither Unity nor the ranking's shared maps may
	/// be asked. Each lane then reads its own connections' records before it starts (<see cref="ReadLane"/>), which needs neither
	/// for a connection whose character is known. The main thread has read the others just before (<see cref="Prepare"/>), and the
	/// pass only finds the records. Each lane has its own, since each numbers its connections from 1.
	/// </para>
	/// </remarks>
	internal static class InterestViewers
	{
		/// <summary>One connection, as of <see cref="Tick"/>.</summary>
		internal struct Viewer
		{
			/// <summary>Whose record this is. Ids are used again and connections are pooled, so both are checked.</summary>
			public Connection Connection;
			public uint Tick;
			/// <summary>False while the connection controls nothing that stands anywhere (still loading in).</summary>
			public bool Found;
			/// <summary>Where its character stands.</summary>
			public Vector3 Position;
			/// <summary>Its visibility ranking.</summary>
			public ObserverStreamingRegistry.ViewerLookup Lookup;
			/// <summary>Whether its character is staff. Read by <see cref="Prepare"/> only, and only while somebody is hidden.</summary>
			public bool IsStaff;
			/// <summary>The first system the connection controls and the motor its character stands by, kept while it is the same one.</summary>
			internal NetworkSystem Controlled;
			internal uint ControlledId;
			internal KinematicCharacterMotor Motor;
		}

		/// <summary>The most records kept. Connections beyond it share them, which costs a reread and never a wrong answer.</summary>
		private const int MaximumRecords = 1 << 16;

		/// <summary>The records of each lane; the first lane's are the only ones while the server is not split.</summary>
		private static readonly Viewer[][] viewersByLane = MakeViewers();

		private static Viewer[][] MakeViewers()
		{
			Viewer[][] made = new Viewer[NetworkLanes.MaximumLanes][];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = new Viewer[256];
			}
			return made;
		}

		/// <summary>Scratch for a connection's controlled systems.</summary>
		private static readonly List<NetworkSystem> controlledScratch = new List<NetworkSystem>();

		/// <summary>The record <paramref name="connection"/> is kept in, which <see cref="ShownTo"/> is indexed by too.</summary>
		public static int SlotOf(Connection connection) => (int)(connection.Key() & (MaximumRecords - 1));

		/// <summary>The connection's record, read again on the first call of a tick.</summary>
		/// <param name="coreManager">The server.</param>
		/// <param name="connection">The connection.</param>
		/// <param name="tick">The server's tick.</param>
		/// <returns>The record. Do not keep it past the next call.</returns>
		public static ref Viewer Of(CoreManager coreManager, Connection connection, uint tick)
		{
			if (NetworkLanes.InParallelStep)
			{
				return ref Prepared(connection);
			}
			ref Viewer viewer = ref RecordOf(NetworkLanes.Current, connection);
			if (viewer.Tick != tick || !ReferenceEquals(viewer.Connection, connection))
			{
				viewer.Connection = connection;
				viewer.Tick = tick;
				viewer.Found = TryReadPosition(coreManager, connection, ref viewer);
				viewer.Lookup = ObserverStreamingRegistry.LookupFor(connection);
			}
			return ref viewer;
		}

		/// <summary>The connection's record as <see cref="Prepare"/> read it. A connection it did not meet is found nowhere.</summary>
		internal static ref Viewer Prepared(Connection connection)
		{
			ref Viewer viewer = ref RecordOf(NetworkLanes.Current, connection);
			if (!ReferenceEquals(viewer.Connection, connection))
			{
				viewer = new Viewer { Connection = connection };
			}
			return ref viewer;
		}

		private static ref Viewer RecordOf(int lane, Connection connection)
		{
			int slot = SlotOf(connection);
			if (slot >= viewersByLane[lane].Length)
			{
				Array.Resize(ref viewersByLane[lane], Mathf.NextPowerOfTwo(slot + 1));
			}
			return ref viewersByLane[lane][slot];
		}

		/// <summary>The connections of each lane that <see cref="ReadLane"/> could not read by itself, for the next <see cref="Prepare"/>.</summary>
		private static readonly List<Connection>[] unsettledByLane = MakeUnsettled();

		private static List<Connection>[] MakeUnsettled()
		{
			List<Connection>[] made = new List<Connection>[NetworkLanes.MaximumLanes];
			for (int i = 0; i < made.Length; i++)
			{
				made[i] = new List<Connection>();
			}
			return made;
		}

		/// <summary>
		/// Reads the connections the lanes could not at the last tick, and every connection while somebody is hidden, since who
		/// is staff is asked of Unity. On the main thread, before the lanes resolve interest at once.
		/// </summary>
		public static void Prepare()
		{
			if (!GameMasterInvisibility.IsEmpty)
			{
				PrepareEveryone();
				return;
			}
			for (int lane = 0; lane < NetworkLanes.All.Count; lane++)
			{
				List<Connection> unsettled = unsettledByLane[lane];
				if (unsettled.Count == 0)
				{
					continue;
				}
				CoreManager coreManager = NetworkLanes.All[lane].CoreManager;
				foreach (Connection connection in unsettled)
				{
					if (!connection.IsIdUnset)
					{
						Read(coreManager, lane, connection, false);
					}
				}
				unsettled.Clear();
			}
		}

		/// <summary>
		/// Reads every connection of a lane for the pass it is about to make, on its own thread. One whose character is not known,
		/// or no longer, keeps what it had for this pass and is read by the main thread before the next.
		/// </summary>
		public static void ReadLane(int lane)
		{
			CoreManager coreManager = NetworkLanes.All[lane].CoreManager;
			uint tick = coreManager.NetworkLoopManager.Tick;
			List<Connection> unsettled = unsettledByLane[lane];
			unsettled.Clear();
			foreach (Connection connection in coreManager.TransportManager.ActiveConnections)
			{
				if (connection is null || connection.IsIdUnset)
				{
					continue;
				}
				ref Viewer viewer = ref Prepared(connection);
				if (viewer.Tick == tick)
				{
					// The main thread has just read it.
					if (viewer.Controlled is null)
					{
						unsettled.Add(connection);
					}
					continue;
				}
				if (viewer.Lookup is null || !IsSettled(in viewer))
				{
					unsettled.Add(connection);
					continue;
				}
				viewer.Tick = tick;
				viewer.Position = viewer.Motor.TransientPosition;
				ObserverStreamingRegistry.Refresh(viewer.Lookup, connection);
			}
		}

		/// <summary>Whether the connection still controls the character its record stands by.</summary>
		private static bool IsSettled(in Viewer viewer)
		{
			NetworkSystem known = viewer.Controlled;
			return known is not null && known.IsStarted && known.Id == viewer.ControlledId && ReferenceEquals(known.ControllerConnection, viewer.Connection);
		}

		private static void Read(CoreManager coreManager, int lane, Connection connection, bool isAnyoneHidden)
		{
			ref Viewer viewer = ref RecordOf(lane, connection);
			if (!ReferenceEquals(viewer.Connection, connection))
			{
				viewer = new Viewer { Connection = connection };
			}
			viewer.Tick = coreManager.NetworkLoopManager.Tick;
			viewer.Found = TryReadPosition(coreManager, connection, ref viewer);
			viewer.Lookup = ObserverStreamingRegistry.LookupFor(connection);
			viewer.IsStaff = isAnyoneHidden && GameMasterInvisibility.IsStaff(connection);
		}

		/// <summary>Reads every connection of every lane.</summary>
		private static void PrepareEveryone()
		{
			for (int lane = 0; lane < NetworkLanes.All.Count; lane++)
			{
				CoreManager coreManager = NetworkLanes.All[lane].CoreManager;
				foreach (Connection connection in coreManager.TransportManager.ActiveConnections)
				{
					if (connection is not null && !connection.IsIdUnset)
					{
						Read(coreManager, lane, connection, true);
					}
				}
			}
		}

		/// <summary>
		/// Where the first object <paramref name="connection"/> controls (its character) stands: by its motor, which is where the
		/// server has it after a tick, or else by its Transform.
		/// </summary>
		private static bool TryReadPosition(CoreManager coreManager, Connection connection, ref Viewer viewer)
		{
			if (IsSettled(in viewer))
			{
				viewer.Position = viewer.Motor.TransientPosition;
				return true;
			}
			viewer.Controlled = null;
			viewer.Motor = null;
			viewer.Position = default;
			bool found = false;
			int count = coreManager.InterestManager.GetControlledSystems(connection, controlledScratch);
			for (int i = 0; i < count; ++i)
			{
				NetworkSystem system = controlledScratch[i];
				if (NetworkSystemObject.TryGetLinkedObject(system, out NetworkSystemObject controlled) && controlled != null)
				{
					viewer.Position = controlled.transform.position;
					found = true;
					if (system.IsStarted && controlled.TryGetComponent(out KCCPlayer player) && player.Motor != null)
					{
						viewer.Controlled = system;
						viewer.ControlledId = system.Id;
						viewer.Motor = player.Motor;
					}
					break;
				}
			}
			controlledScratch.Clear();
			return found;
		}

		/// <summary>Forgets every connection (domain reload disabled between play sessions).</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState()
		{
			for (int i = 0; i < viewersByLane.Length; i++)
			{
				viewersByLane[i] = new Viewer[256];
				unsettledByLane[i].Clear();
			}
		}
	}

	/// <summary>
	/// The connections a rule last answered yes for, one bit each. A rule that lets an object go farther out than it lets it in
	/// needs its own last answer, and asking the engine for it was a lookup for every pair.
	/// </summary>
	/// <remarks>
	/// Indexed by <see cref="InterestViewers.SlotOf"/>. An id used again by a newcomer may find its predecessor's answer, which
	/// only decides whether the newcomer is measured against the outer edge or the inner one the first time.
	/// </remarks>
	internal struct ShownTo
	{
		private ulong[] bits;

		/// <summary>Whether the last answer for the connection was yes. No before the first.</summary>
		public readonly bool this[int slot] => bits != null && slot >> 6 < bits.Length && (bits[slot >> 6] >> (slot & 63) & 1UL) != 0UL;

		/// <summary>Keeps an answer.</summary>
		public void Set(int slot, bool shown)
		{
			int word = slot >> 6;
			if (bits == null || word >= bits.Length)
			{
				if (!shown)
				{
					return;
				}
				Array.Resize(ref bits, Mathf.NextPowerOfTwo(word + 1));
			}
			if (shown)
			{
				bits[word] |= 1UL << (slot & 63);
			}
			else
			{
				bits[word] &= ~(1UL << (slot & 63));
			}
		}
	}
}
