using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace FishMMO.Core
{
	/// <summary>
	/// The id and byte size of an unmanaged component type, as tables store it.
	/// </summary>
	/// <remarks>
	/// The id is the same <see cref="ComponentType{T}.Id"/> the sparse stores use, so one component type has one id in a
	/// world whichever storage holds it. Only unmanaged types (no references) go in tables: a column is raw bytes in the
	/// <see cref="ComponentArena"/>. A field-less tag struct is one byte wide.
	/// </remarks>
	/// <typeparam name="T">The component type.</typeparam>
	public static class ComponentLayout<T> where T : unmanaged
	{
		/// <summary>The component's id.</summary>
		public static readonly int Id = ComponentType<T>.Id;

		/// <summary>The component's size in bytes.</summary>
		public static readonly int Size = ComponentSizes.Register(Id, MemoryMarshal.AsBytes(new ReadOnlySpan<T>(new T[1])).Length);
	}

	/// <summary>
	/// Every table component's size, by id, for building tables from a <see cref="TableSignature"/>.
	/// </summary>
	public static class ComponentSizes
	{
		private static int[] sizes = new int[64];
		private static readonly object gate = new object();

		/// <summary>Records a component's size; called once per type by <see cref="ComponentLayout{T}"/>.</summary>
		internal static int Register(int id, int size)
		{
			lock (gate)
			{
				if (id >= sizes.Length)
				{
					int[] grown = new int[Math.Max(sizes.Length * 2, id + 1)];
					Array.Copy(sizes, grown, sizes.Length);
					Volatile.Write(ref sizes, grown);
				}
				sizes[id] = size;
			}
			return size;
		}

		/// <summary>The size of the component with <paramref name="id"/>, or 0 when no table component has that id.</summary>
		/// <param name="id">A component id.</param>
		/// <returns>Its size in bytes.</returns>
		public static int Of(int id)
		{
			int[] current = Volatile.Read(ref sizes);
			return id >= 0 && id < current.Length ? current[id] : 0;
		}
	}
}
