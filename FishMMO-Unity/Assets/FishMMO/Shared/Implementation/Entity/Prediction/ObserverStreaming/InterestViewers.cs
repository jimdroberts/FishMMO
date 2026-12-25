using System;
using System.Collections.Generic;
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
	/// the connection in a dictionary was most of what an answer cost. Interest resolves on the loop thread only.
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
		}

		/// <summary>The most records kept. Connections beyond it share them, which costs a reread and never a wrong answer.</summary>
		private const int MaximumRecords = 1 << 16;

		private static Viewer[] viewers = new Viewer[256];

		/// <summary>Scratch for a connection's controlled systems.</summary>
		private static readonly List<NetworkSystem> controlledScratch = new List<NetworkSystem>();

		/// <summary>The record <paramref name="connection"/> is kept in, which <see cref="ShownTo"/> is indexed by too.</summary>
		public static int SlotOf(Connection connection) => (int)(connection.Id & (MaximumRecords - 1));

		/// <summary>The connection's record, read again on the first call of a tick.</summary>
		/// <param name="coreManager">The server.</param>
		/// <param name="connection">The connection.</param>
		/// <param name="tick">The server's tick.</param>
		/// <returns>The record. Do not keep it past the next call.</returns>
		public static ref Viewer Of(CoreManager coreManager, Connection connection, uint tick)
		{
			int slot = SlotOf(connection);
			if (slot >= viewers.Length)
			{
				Array.Resize(ref viewers, Mathf.NextPowerOfTwo(slot + 1));
			}
			ref Viewer viewer = ref viewers[slot];
			if (viewer.Tick != tick || !ReferenceEquals(viewer.Connection, connection))
			{
				viewer.Connection = connection;
				viewer.Tick = tick;
				viewer.Found = TryReadPosition(coreManager, connection, out viewer.Position);
				viewer.Lookup = ObserverStreamingRegistry.LookupFor(connection);
			}
			return ref viewer;
		}

		/// <summary>Where the first object <paramref name="connection"/> controls (its character) stands.</summary>
		private static bool TryReadPosition(CoreManager coreManager, Connection connection, out Vector3 position)
		{
			position = default;
			bool found = false;
			int count = coreManager.InterestManager.GetControlledSystems(connection, controlledScratch);
			for (int i = 0; i < count; ++i)
			{
				if (NetworkSystemObject.TryGetLinkedObject(controlledScratch[i], out NetworkSystemObject controlled) && controlled != null)
				{
					position = controlled.transform.position;
					found = true;
					break;
				}
			}
			controlledScratch.Clear();
			return found;
		}

		/// <summary>Forgets every connection (domain reload disabled between play sessions).</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState() => viewers = new Viewer[256];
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
