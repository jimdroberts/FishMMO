using System;

namespace FishMMO.Core
{
	/// <summary>
	/// An exact set of component types: what one <see cref="Table"/> holds, or what a <see cref="Query"/> requires or
	/// excludes.
	/// </summary>
	/// <remarks>
	/// Immutable. <see cref="With{T}"/> and <see cref="Without{T}"/> return new signatures, so a state change written as
	/// "this entity gains <c>InCombat</c>" is one signature to another. Component ids are kept sorted and as a bit mask,
	/// which makes "does this table hold everything the query needs" a few word compares.
	/// </remarks>
	public sealed class TableSignature : IEquatable<TableSignature>
	{
		/// <summary>The signature with no components.</summary>
		public static readonly TableSignature Empty = new TableSignature(Array.Empty<int>());

		private readonly int[] ids;
		private readonly ulong[] mask;
		private readonly int hash;

		private TableSignature(int[] sortedIds)
		{
			ids = sortedIds;
			int words = sortedIds.Length == 0 ? 0 : sortedIds[sortedIds.Length - 1] / 64 + 1;
			mask = new ulong[words];
			int h = 17;
			for (int i = 0; i < sortedIds.Length; i++)
			{
				mask[sortedIds[i] / 64] |= 1UL << (sortedIds[i] % 64);
				h = h * 31 + sortedIds[i];
			}
			hash = h;
		}

		/// <summary>The component ids, ascending.</summary>
		public ReadOnlySpan<int> Ids => ids;

		/// <summary>How many component types the signature names.</summary>
		public int Count => ids.Length;

		/// <summary>This signature plus <typeparamref name="T"/>.</summary>
		/// <typeparam name="T">The component type to add.</typeparam>
		/// <returns>The new signature, or this one when it already holds the type.</returns>
		public TableSignature With<T>() where T : unmanaged => With(ComponentLayout<T>.Id, ComponentLayout<T>.Size);

		/// <summary>This signature without <typeparamref name="T"/>.</summary>
		/// <typeparam name="T">The component type to remove.</typeparam>
		/// <returns>The new signature, or this one when it does not hold the type.</returns>
		public TableSignature Without<T>() where T : unmanaged => Without(ComponentLayout<T>.Id);

		/// <summary>True when the signature holds the component with <paramref name="id"/>.</summary>
		/// <param name="id">A component id.</param>
		/// <returns>Whether it is in the set.</returns>
		public bool Has(int id) => id >= 0 && id / 64 < mask.Length && (mask[id / 64] & (1UL << (id % 64))) != 0;

		/// <summary>True when the signature holds <typeparamref name="T"/>.</summary>
		/// <typeparam name="T">The component type.</typeparam>
		/// <returns>Whether it is in the set.</returns>
		public bool Has<T>() where T : unmanaged => Has(ComponentLayout<T>.Id);

		/// <summary>True when every component of <paramref name="other"/> is in this signature.</summary>
		/// <param name="other">The components that must all be present.</param>
		/// <returns>Whether this is a superset of <paramref name="other"/>.</returns>
		public bool ContainsAll(TableSignature other)
		{
			if (other.mask.Length > mask.Length)
			{
				for (int w = mask.Length; w < other.mask.Length; w++)
				{
					if (other.mask[w] != 0)
					{
						return false;
					}
				}
			}
			int n = Math.Min(mask.Length, other.mask.Length);
			for (int w = 0; w < n; w++)
			{
				if ((mask[w] & other.mask[w]) != other.mask[w])
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>True when any component of <paramref name="other"/> is in this signature.</summary>
		/// <param name="other">The components to look for.</param>
		/// <returns>Whether the two sets meet.</returns>
		public bool ContainsAny(TableSignature other)
		{
			int n = Math.Min(mask.Length, other.mask.Length);
			for (int w = 0; w < n; w++)
			{
				if ((mask[w] & other.mask[w]) != 0)
				{
					return true;
				}
			}
			return false;
		}

		private TableSignature With(int id, int size)
		{
			if (size <= 0)
			{
				throw new InvalidOperationException($"Component id {id} has no registered size.");
			}
			if (Has(id))
			{
				return this;
			}
			int[] next = new int[ids.Length + 1];
			int at = 0;
			while (at < ids.Length && ids[at] < id)
			{
				next[at] = ids[at];
				at++;
			}
			next[at] = id;
			Array.Copy(ids, at, next, at + 1, ids.Length - at);
			return new TableSignature(next);
		}

		private TableSignature Without(int id)
		{
			if (!Has(id))
			{
				return this;
			}
			int[] next = new int[ids.Length - 1];
			int j = 0;
			for (int i = 0; i < ids.Length; i++)
			{
				if (ids[i] != id)
				{
					next[j++] = ids[i];
				}
			}
			return new TableSignature(next);
		}

		/// <inheritdoc />
		public bool Equals(TableSignature other)
		{
			if (ReferenceEquals(this, other))
			{
				return true;
			}
			if (other is null || other.hash != hash || other.ids.Length != ids.Length)
			{
				return false;
			}
			for (int i = 0; i < ids.Length; i++)
			{
				if (ids[i] != other.ids[i])
				{
					return false;
				}
			}
			return true;
		}

		/// <inheritdoc />
		public override bool Equals(object obj) => obj is TableSignature other && Equals(other);

		/// <inheritdoc />
		public override int GetHashCode() => hash;

		/// <inheritdoc />
		public override string ToString() => $"TableSignature[{string.Join(",", ids)}]";
	}
}
