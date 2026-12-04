using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>
	/// Equality comparers to hand a <c>Dictionary</c> on construction, for lookups on hot paths under IL2CPP.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Unity's class library keeps no comparer for a dictionary built without one, and then reads
	/// <c>EqualityComparer&lt;TKey&gt;.Default</c> on every lookup: once per probe of the bucket chain for a struct key, once
	/// per lookup for a reference key. That property is backed by a <c>volatile</c> static field, and IL2CPP turns each read
	/// into a full memory barrier. On a scene server at 350 players the barrier alone was 5.5% of the main thread, nearly all
	/// of it under <c>Dictionary.FindEntry</c>.
	/// </para>
	/// <para>
	/// A dictionary keeps any comparer other than <c>Default</c> and calls it directly, so passing one of these removes the
	/// barrier without changing what counts as equal. (<c>HashSet</c> stores its comparer either way and needs none.)
	/// </para>
	/// </remarks>
	public static class KeyComparers
	{
		/// <summary>For <see cref="int"/> keys.</summary>
		public static readonly IEqualityComparer<int> Int = new IntComparer();

		/// <summary>For <see cref="uint"/> keys.</summary>
		public static readonly IEqualityComparer<uint> UInt = new UIntComparer();

		/// <summary>For <see cref="long"/> keys.</summary>
		public static readonly IEqualityComparer<long> Long = new LongComparer();

		/// <summary>For <see cref="ulong"/> keys.</summary>
		public static readonly IEqualityComparer<ulong> ULong = new ULongComparer();

		/// <summary>
		/// For any other key type: the default comparison, looked up once here instead of on every lookup.
		/// </summary>
		public static IEqualityComparer<T> For<T>() => Cached<T>.Instance;

		private sealed class IntComparer : IEqualityComparer<int>
		{
			public bool Equals(int x, int y) => x == y;
			public int GetHashCode(int value) => value;
		}

		private sealed class UIntComparer : IEqualityComparer<uint>
		{
			public bool Equals(uint x, uint y) => x == y;
			public int GetHashCode(uint value) => (int)value;
		}

		private sealed class LongComparer : IEqualityComparer<long>
		{
			public bool Equals(long x, long y) => x == y;
			public int GetHashCode(long value) => (int)value ^ (int)(value >> 32);
		}

		private sealed class ULongComparer : IEqualityComparer<ulong>
		{
			public bool Equals(ulong x, ulong y) => x == y;
			public int GetHashCode(ulong value) => (int)value ^ (int)(value >> 32);
		}

		/// <summary>The default comparison for <typeparamref name="T"/>, behind a comparer that is not <c>Default</c> itself.</summary>
		private sealed class Cached<T> : IEqualityComparer<T>
		{
			public static readonly Cached<T> Instance = new Cached<T>();

			private readonly EqualityComparer<T> inner = EqualityComparer<T>.Default;

			public bool Equals(T x, T y) => inner.Equals(x, y);
			public int GetHashCode(T value) => inner.GetHashCode(value);
		}
	}
}
