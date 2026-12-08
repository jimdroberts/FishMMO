using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Dense observer slots: each player connection holds one small index in the table of the scene instance its character
	/// stands in, so state kept per (object, observer) pair lives in flat arrays indexed by that slot.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Per-pair state used to sit in dictionaries keyed by client id, one per object: every pair an object re-banded cost a
	/// lookup and a store, and every pair also read the observer's position and searched its components for its reach. A
	/// slot is an index instead, and a table keeps the observer's position and reach in columns refreshed once per tick
	/// (<see cref="Refresh"/>), so the per-pair work is arithmetic on arrays.
	/// </para>
	/// <para>
	/// Slots are per scene instance (stacked copies of one scene each have a table), so an object's arrays are as long as
	/// its own scene's crowd, not the whole process's. A freed slot is taken again by the next connection to arrive; state
	/// written for its earlier holder is recognised by its <see cref="NetworkConnection.ObserverSlotStamp"/> and reads as
	/// empty, so nothing has to visit every object to clear a column when a player leaves.
	/// </para>
	/// <para>
	/// A connection's table follows its character's scene, read once per tick. An object asked about a connection that holds
	/// no slot in the object's own table (still loading in, between scenes) treats it as untracked, which every reader
	/// answers with its unthrottled default.
	/// </para>
	/// </remarks>
	public static class ObserverSlots
	{
		/// <summary>One scene instance's slots and their per-tick columns.</summary>
		public sealed class Table
		{
			/// <summary>The scene instance.</summary>
			public SceneHandle Scene;

			/// <summary>The connection holding each slot; null for a free slot. Its length is the table's capacity.</summary>
			internal NetworkConnection[] Holders = new NetworkConnection[16];

			/// <summary>Slots ever used, the free ones included: every slot index is below this.</summary>
			public int Count { get; internal set; }

			/// <summary>Slots the columns have room for; per-slot arrays kept elsewhere size themselves to this.</summary>
			public int Capacity => Holders.Length;

			/// <summary>Freed slots, taken again before the table grows.</summary>
			internal readonly Stack<int> Free = new Stack<int>();

			/* Columns, by slot, refreshed once per tick by Refresh. */

			/// <summary>The holder's character position, as of <see cref="RefreshedTick"/>.</summary>
			public Vector3[] Positions = new Vector3[16];

			/// <summary>The holder's engagement range (<see cref="ObserverStreamingPolicy.ResolveEngagementRange"/>), squared.</summary>
			public float[] EngagementSqr = new float[16];

			/// <summary>True when the holder had a character on the last refresh, so its position and reach are real.</summary>
			public bool[] Present = new bool[16];

			/// <summary>The character the reach was resolved from, and its ability controller, so a component search runs only when the character changes.</summary>
			internal NetworkObject[] Bodies = new NetworkObject[16];
			internal IAbilityController[] Abilities = new IAbilityController[16];

			/// <summary>The tick the columns were last refreshed on.</summary>
			public uint RefreshedTick;

			/// <summary>Connections holding a slot here.</summary>
			public int Held { get; internal set; }

			/// <summary>The slot <paramref name="connection"/> holds in this table, or -1.</summary>
			public int SlotOf(NetworkConnection connection) =>
				connection is not null && ReferenceEquals(connection.ObserverSlotTable, this) ? connection.ObserverSlot : -1;

			internal void Grow(int needed)
			{
				int length = Holders.Length;
				while (length < needed)
				{
					length *= 2;
				}
				if (length == Holders.Length)
				{
					return;
				}
				System.Array.Resize(ref Holders, length);
				System.Array.Resize(ref Positions, length);
				System.Array.Resize(ref EngagementSqr, length);
				System.Array.Resize(ref Present, length);
				System.Array.Resize(ref Bodies, length);
				System.Array.Resize(ref Abilities, length);
			}
		}

		private static readonly Dictionary<SceneHandle, Table> tables = new Dictionary<SceneHandle, Table>(FishMMO.Core.KeyComparers.For<SceneHandle>());
		private static readonly List<Table> tableList = new List<Table>();
		private static uint lastStamp;
		private static uint refreshedTick = uint.MaxValue;
		private static bool releaseHooked;

		/// <summary>Tables, for diagnostics and tests.</summary>
		public static IReadOnlyList<Table> AllTables => tableList;

		/// <summary>The table of a scene instance, or null when no connection has held a slot in it.</summary>
		public static Table TableFor(SceneHandle scene) => tables.TryGetValue(scene, out Table table) ? table : null;

		/// <summary>
		/// Makes <paramref name="connection"/> hold a slot in the table of <paramref name="scene"/>, leaving any other table.
		/// A connection already holding a slot there keeps it, and its stamp.
		/// </summary>
		/// <returns>The table.</returns>
		public static Table Assign(NetworkConnection connection, SceneHandle scene)
		{
			if (!releaseHooked)
			{
				NetworkConnection.ObserverSlotReleased = Release;
				releaseHooked = true;
			}

			if (connection.ObserverSlotTable is Table current && current.Scene == scene && connection.ObserverSlot >= 0)
			{
				return current;
			}

			Release(connection);

			if (!tables.TryGetValue(scene, out Table table))
			{
				table = new Table { Scene = scene };
				tables.Add(scene, table);
				tableList.Add(table);
			}

			int slot;
			if (table.Free.Count > 0)
			{
				slot = table.Free.Pop();
			}
			else
			{
				slot = table.Count;
				table.Grow(slot + 1);
				table.Count = slot + 1;
			}

			table.Holders[slot] = connection;
			table.Present[slot] = false;
			table.Bodies[slot] = null;
			table.Abilities[slot] = null;
			table.Held++;

			// Never 0, which every per-slot record reads as "never written".
			if (++lastStamp == 0u)
			{
				lastStamp = 1u;
			}
			connection.ObserverSlotTable = table;
			connection.ObserverSlot = slot;
			connection.ObserverSlotStamp = lastStamp;
			return table;
		}

		/// <summary>Frees the slot <paramref name="connection"/> holds, if any.</summary>
		public static void Release(NetworkConnection connection)
		{
			if (connection == null)
			{
				return;
			}
			if (connection.ObserverSlotTable is Table table)
			{
				int slot = connection.ObserverSlot;
				if (slot >= 0 && slot < table.Count && ReferenceEquals(table.Holders[slot], connection))
				{
					table.Holders[slot] = null;
					table.Present[slot] = false;
					table.Bodies[slot] = null;
					table.Abilities[slot] = null;
					table.Free.Push(slot);
					table.Held--;
					if (table.Held == 0)
					{
						// The scene instance has nobody left: a later arrival starts a fresh table (a reloaded scene has a new handle anyway).
						tables.Remove(table.Scene);
						tableList.Remove(table);
					}
				}
			}
			connection.ObserverSlotTable = null;
			connection.ObserverSlot = -1;
			connection.ObserverSlotStamp = 0u;
		}

		/// <summary>
		/// Once per tick: files every connection with a character in the table of that character's scene and refreshes its
		/// position and reach. Later calls on the same tick do nothing.
		/// </summary>
		/// <param name="clients">The server's connections.</param>
		/// <param name="tick">The server's local tick.</param>
		public static void Refresh(Dictionary<int, NetworkConnection> clients, uint tick)
		{
			if (clients == null || tick == refreshedTick)
			{
				return;
			}
			refreshedTick = tick;

			foreach (NetworkConnection connection in clients.Values)
			{
				if (connection is null)
				{
					continue;
				}
				NetworkObject body = connection.FirstObject;
				if (body == null)
				{
					// Still loading in, or between characters: no slot until it has a body somewhere.
					if (connection.ObserverSlotTable is Table held && connection.ObserverSlot >= 0)
					{
						held.Present[connection.ObserverSlot] = false;
					}
					continue;
				}

				Table table = Assign(connection, body.SceneThisTick.handle);
				int slot = connection.ObserverSlot;
				if (!ReferenceEquals(table.Bodies[slot], body))
				{
					table.Bodies[slot] = body;
					table.Abilities[slot] = body.TryGetComponent(out IAbilityController abilities) ? abilities : null;
				}
				IAbilityController controller = table.Abilities[slot];
				float range = ObserverStreamingPolicy.ResolveEngagementRange(controller != null ? controller.LongestKnownAbilityRange : 0f);
				table.EngagementSqr[slot] = range * range;
				table.Positions[slot] = body.CachedTransform.position;
				table.Present[slot] = true;
			}

			for (int i = 0; i < tableList.Count; i++)
			{
				tableList[i].RefreshedTick = tick;
			}
		}

		/// <summary>
		/// Sets a slot's columns directly, for tests and probes that have no running server to refresh from.
		/// </summary>
		internal static void SetColumns(NetworkConnection connection, Vector3 position, float engagementRange)
		{
			if (connection.ObserverSlotTable is Table table && connection.ObserverSlot >= 0)
			{
				table.Positions[connection.ObserverSlot] = position;
				table.EngagementSqr[connection.ObserverSlot] = engagementRange * engagementRange;
				table.Present[connection.ObserverSlot] = true;
			}
		}

		/// <summary>Forgets every table (domain reload disabled between play sessions, tests).</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		internal static void ResetAll()
		{
			for (int t = 0; t < tableList.Count; t++)
			{
				Table table = tableList[t];
				for (int i = 0; i < table.Count; i++)
				{
					NetworkConnection holder = table.Holders[i];
					if (holder != null)
					{
						holder.ObserverSlotTable = null;
						holder.ObserverSlot = -1;
						holder.ObserverSlotStamp = 0u;
					}
				}
			}
			tables.Clear();
			tableList.Clear();
			refreshedTick = uint.MaxValue;
		}
	}
}
