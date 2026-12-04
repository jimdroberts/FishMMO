using System;
using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>
	/// The tables a system runs over: every table that holds all the required components and none of the excluded ones.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A system declares its query once and loops over <see cref="Tables"/> every tick:
	/// </para>
	/// <code>
	/// foreach (Table table in query.Tables)
	/// {
	///     Span&lt;Placement&gt; placement = table.Column&lt;Placement&gt;();
	///     Span&lt;Timer&gt; timer = table.Column&lt;Timer&gt;();
	///     for (int i = 0; i &lt; timer.Length; i++) { ... }
	/// }
	/// </code>
	/// <para>
	/// An entity missing any required component is in a table the query does not match, so the loop never checks for it.
	/// The matching tables are found again only when the storage makes a new table (<see cref="TableStorage.Version"/>);
	/// otherwise reading <see cref="Tables"/> costs one integer compare. A query can be limited to one partition (one scene
	/// instance) with <see cref="InPartition"/>.
	/// </para>
	/// </remarks>
	public sealed class Query
	{
		private readonly TableStorage storage;
		private readonly List<Table> matching = new List<Table>();
		private TableSignature required = TableSignature.Empty;
		private TableSignature excluded = TableSignature.Empty;
		private int partition;
		private bool partitioned;
		private int seenVersion = -1;

		/// <summary>Makes a query over <paramref name="storage"/> that, until narrowed, matches every table.</summary>
		/// <param name="storage">The tables to match.</param>
		public Query(TableStorage storage)
		{
			this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
		}

		/// <summary>Requires <typeparamref name="T"/>.</summary>
		/// <typeparam name="T">A component every matched table must hold.</typeparam>
		/// <returns>This query.</returns>
		public Query Require<T>() where T : unmanaged
		{
			required = required.With<T>();
			seenVersion = -1;
			return this;
		}

		/// <summary>Excludes <typeparamref name="T"/>.</summary>
		/// <typeparam name="T">A component no matched table may hold.</typeparam>
		/// <returns>This query.</returns>
		public Query Exclude<T>() where T : unmanaged
		{
			excluded = excluded.With<T>();
			seenVersion = -1;
			return this;
		}

		/// <summary>Limits the query to one partition.</summary>
		/// <param name="value">The partition, such as a scene instance.</param>
		/// <returns>This query.</returns>
		public Query InPartition(int value)
		{
			partition = value;
			partitioned = true;
			seenVersion = -1;
			return this;
		}

		/// <summary>The matching tables, found again only when the storage has made a table since the last look.</summary>
		public IReadOnlyList<Table> Tables
		{
			get
			{
				if (seenVersion != storage.Version)
				{
					Refresh();
				}
				return matching;
			}
		}

		/// <summary>Rows across every matching table.</summary>
		public int Count
		{
			get
			{
				IReadOnlyList<Table> tables = Tables;
				int count = 0;
				for (int i = 0; i < tables.Count; i++)
				{
					count += tables[i].Count;
				}
				return count;
			}
		}

		/// <summary>True when <paramref name="table"/> matches this query.</summary>
		/// <param name="table">A table.</param>
		/// <returns>Whether it is one the query runs over.</returns>
		public bool Matches(Table table) =>
			table != null &&
			(!partitioned || table.Partition == partition) &&
			table.Signature.ContainsAll(required) &&
			!table.Signature.ContainsAny(excluded);

		private void Refresh()
		{
			matching.Clear();
			IReadOnlyList<Table> all = storage.Tables;
			for (int i = 0; i < all.Count; i++)
			{
				if (Matches(all[i]))
				{
					matching.Add(all[i]);
				}
			}
			seenVersion = storage.Version;
		}
	}
}
