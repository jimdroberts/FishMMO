using System.Collections.Generic;

namespace FishNet.Connection
{
    /* FISHMMO EDIT: key comparers to build a Dictionary with, beside IntKeyEqualityComparer and
     * NetworkConnectionEqualityComparer (NetworkConnection.cs). Unity's Dictionary keeps no comparer when built without one
     * and reads EqualityComparer.Default on every probe, a volatile static that IL2CPP turns into a full memory barrier; one
     * passed in is kept and called directly. They compare exactly as the default does. */

    /// <summary>FISHMMO EDIT: a uint key comparer (see <see cref="NetworkConnectionEqualityComparer"/>).</summary>
    public sealed class UIntKeyEqualityComparer : IEqualityComparer<uint>
    {
        public static readonly UIntKeyEqualityComparer Instance = new();

        public bool Equals(uint x, uint y) => x == y;

        public int GetHashCode(uint value) => (int)value;
    }

    /// <summary>FISHMMO EDIT: a ushort key comparer (see <see cref="NetworkConnectionEqualityComparer"/>).</summary>
    public sealed class UShortKeyEqualityComparer : IEqualityComparer<ushort>
    {
        public static readonly UShortKeyEqualityComparer Instance = new();

        public bool Equals(ushort x, ushort y) => x == y;

        public int GetHashCode(ushort value) => value;
    }

    /// <summary>FISHMMO EDIT: a ulong key comparer (see <see cref="NetworkConnectionEqualityComparer"/>).</summary>
    public sealed class ULongKeyEqualityComparer : IEqualityComparer<ulong>
    {
        public static readonly ULongKeyEqualityComparer Instance = new();

        public bool Equals(ulong x, ulong y) => x == y;

        public int GetHashCode(ulong value) => (int)value ^ (int)(value >> 32);
    }
}
