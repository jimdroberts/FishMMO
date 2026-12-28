using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The numbers the generator compares to choose one thing before another: whole numbers of 2^-27, kept to 24 significant
	/// bits. A server and a client on another kind of machine have to choose alike, and the last bit of a sum of floats is
	/// not the same everywhere (some machines add and multiply in one step, some keep more digits in between).
	/// </summary>
	internal static class DungeonCost
	{
		private const int Bits = 27;
		public const long One = 1L << Bits;

		/// <summary>A number written in the code, a random one, or another that is exact as a float.</summary>
		public static long Of(float value) => (long)((double)value * One);

		public static long Add(long a, long b)
		{
			long sum = a + b;
			int extra = 0;
			while (sum >> extra >= 1L << 24)
			{
				extra++;
			}
			return extra == 0 ? sum : Round(sum, extra);
		}

		/// <summary>The square root of a whole number of quarters.</summary>
		public static long RootOfQuarters(int quarters) => Of((float)Math.Sqrt(quarters * 0.25));

		/// <summary><paramref name="a"/> / <paramref name="b"/>, for an answer from a half up to one, where one unit in 2^-24 is a float's last bit.</summary>
		public static long Share(long a, long b)
		{
			long whole = (a << 24) / b, left = (a << 24) - whole * b;
			if (left * 2 > b || left * 2 == b && (whole & 1) != 0)
			{
				whole++;
			}
			return whole << (Bits - 24);
		}

		/// <summary>A cost times a whole number.</summary>
		public static long Times(long a, int count) => Add(a * count, 0);

		private static long Round(long value, int extra)
		{
			long half = 1L << (extra - 1), whole = value >> extra, left = value - (whole << extra);
			if (left > half || left == half && (whole & 1) != 0)
			{
				whole++;
			}
			return whole << extra;
		}

		/// <summary>
		/// Sorts by a key. Written out here, and not left to the library, because what a sort does with equal keys is its own
		/// business: another library would lay another dungeon from the same seed.
		/// </summary>
		public static void Sort<T>(List<T> list, Func<T, long> key)
		{
			var items = new (long key, T item)[list.Count];
			for (int i = 0; i < items.Length; i++)
			{
				items[i] = (key(list[i]), list[i]);
			}
			Sort(items, 0, items.Length - 1);
			for (int i = 0; i < items.Length; i++)
			{
				list[i] = items[i].item;
			}
		}

		private static void Sort<T>((long key, T item)[] items, int low, int high)
		{
			while (high > low)
			{
				int count = high - low + 1;
				if (count <= 3)
				{
					Order(items, low, high - count / 3);
					Order(items, low, high);
					Order(items, high - 1, high);
					return;
				}
				if (count <= 16)
				{
					for (int i = low + 1; i <= high; i++)
					{
						(long key, T item) one = items[i];
						int at = i;
						for (; at > low && items[at - 1].key > one.key; at--)
						{
							items[at] = items[at - 1];
						}
						items[at] = one;
					}
					return;
				}
				int middle = low + (high - low) / 2;
				Order(items, low, middle);
				Order(items, low, high);
				Order(items, middle, high);
				long pivot = items[middle].key;
				int left = low, right = high - 1;
				(items[middle], items[right]) = (items[right], items[middle]);
				while (left < right)
				{
					while (items[++left].key < pivot)
					{
					}
					while (pivot < items[--right].key)
					{
					}
					if (left >= right)
					{
						break;
					}
					(items[left], items[right]) = (items[right], items[left]);
				}
				(items[left], items[high - 1]) = (items[high - 1], items[left]);
				Sort(items, left + 1, high);
				high = left - 1;
			}
		}

		private static void Order<T>((long key, T item)[] items, int first, int second)
		{
			if (items[first].key > items[second].key)
			{
				(items[first], items[second]) = (items[second], items[first]);
			}
		}
	}
}
