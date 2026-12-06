using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// A <see cref="SortedDictionary{TKey, TValue}"/>'s entries as plain lists, in key order, that can be walked every tick
	/// without allocating.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> Enumerating a <c>SortedDictionary</c> allocates: its enumerator builds a <c>Stack</c> of tree nodes each
	/// time (a live allocation sample under load showed it). The buff and cooldown controllers walk theirs on every step.
	/// </para>
	/// <para>
	/// <b>How it stays right</b> without hooking every place that mutates the dictionary: <see cref="Sync"/> checks that the
	/// dictionary still holds exactly the mirrored keys (same count, every key present; keys are unique, so that is the same
	/// set) and refreshes each value by lookup. Only when the set changed does it enumerate the dictionary again, which is
	/// when the entries were added or removed anyway. The same set means the same key order, so a walk over the mirror visits
	/// entries in exactly the order a walk over the dictionary would.
	/// </para>
	/// </remarks>
	public sealed class SortedDictionaryMirror<TKey, TValue>
	{
		private readonly List<TKey> keys = new List<TKey>();
		private readonly List<TValue> values = new List<TValue>();

		/// <summary>Times the mirror enumerated its dictionary again (for tests).</summary>
		public int Rebuilds { get; private set; }

		/// <summary>The keys, in order, as of the last <see cref="Sync"/>. Do not modify.</summary>
		public List<TKey> Keys => keys;

		/// <summary>The values, in key order, as of the last <see cref="Sync"/>. Do not modify.</summary>
		public List<TValue> Values => values;

		/// <summary>
		/// Brings the mirror up to date with <paramref name="source"/> and returns its values in key order. The list is the
		/// mirror's own: read it, copy it, never modify it, and do not hold it across a change to the dictionary.
		/// </summary>
		/// <param name="source">The dictionary mirrored.</param>
		/// <returns>The values, in key order.</returns>
		public List<TValue> Sync(SortedDictionary<TKey, TValue> source)
		{
			if (!Matches(source))
			{
				Rebuild(source);
			}
			return values;
		}

		/// <summary>Empties the mirror.</summary>
		public void Clear()
		{
			keys.Clear();
			values.Clear();
		}

		private bool Matches(SortedDictionary<TKey, TValue> source)
		{
			if (source == null || keys.Count != source.Count)
			{
				return false;
			}
			for (int i = 0; i < keys.Count; i++)
			{
				if (!source.TryGetValue(keys[i], out TValue value))
				{
					return false;
				}
				values[i] = value;
			}
			return true;
		}

		private void Rebuild(SortedDictionary<TKey, TValue> source)
		{
			keys.Clear();
			values.Clear();
			++Rebuilds;
			if (source == null || source.Count == 0)
			{
				return;
			}
			foreach (KeyValuePair<TKey, TValue> pair in source)
			{
				keys.Add(pair.Key);
				values.Add(pair.Value);
			}
		}
	}
}
