using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace FishMMO.Server
{
	/// <summary>
	/// What a managed heap is full of and what keeps it there: every object that can be reached from a static field or an engine
	/// handle, by type and by what holds it, with the change since the census before.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Objects are found breadth first, so each is listed under its shortest chain of references. An object's words are read
	/// as the collector reads them: one that points at the start of an object is a reference. Thread statics and stacks are not in
	/// a snapshot; what only they hold is the difference between the heap in use and what was reached.
	/// </para>
	/// <para>The report holds names, counts and sizes, never what is in an object.</para>
	/// </remarks>
	public sealed unsafe class HeapCensus : IDisposable
	{
		[StructLayout(LayoutKind.Sequential)]
		private struct Found
		{
			/// <summary>Where the object's copy is.</summary>
			public byte* Copy;
			/// <summary>Its own size, then that of everything found through it.</summary>
			public long Size;
			/// <summary>The object it was found through, or the root's index as <c>-1 - index</c>.</summary>
			public int Parent;
			/// <summary>Where in that object or that type's static fields the reference is.</summary>
			public uint Slot;
			public int Type;
			public int Own;
		}

		private readonly struct Root
		{
			public readonly int Type;
			/// <summary>Where in the type's static fields; <see cref="Handle"/> for an object the engine holds.</summary>
			public readonly uint Slot;

			public Root(int type, uint slot)
			{
				Type = type;
				Slot = slot;
			}
		}

		private const uint Handle = uint.MaxValue;
		private const int PathSamples = 2000;
		private const int PathDepth = 14;

		/// <summary>One line of a table: how many and how many bytes.</summary>
		public readonly struct Amount
		{
			public readonly long Count, Bytes;

			public Amount(long count, long bytes)
			{
				Count = count;
				Bytes = bytes;
			}

			public Amount Plus(long count, long bytes) => new Amount(Count + count, Bytes + bytes);
		}

		private readonly HeapSnapshot.Native* data;
		private readonly HeapSnapshot.Section* sections;
		private readonly int sectionCount;
		private readonly ulong lowest, highest;
		/// <summary>A bit per 16 bytes of each section: an object found there.</summary>
		private readonly ulong*[] seen;
		private int lastSection;

		/// <summary>Type addresses to indices, open addressing.</summary>
		private readonly ulong[] typeKeys;
		private readonly int[] typeValues;
		private readonly int typeMask;
		private readonly bool[] withoutReferences;
		private readonly string[] typeNames;
		private readonly int stringType = -1;
		/// <summary>Where an engine object keeps its native half, or 0: zero there means it was destroyed.</summary>
		private readonly uint nativeHalf;
		private readonly bool[] isEngineObject;

		private Found* found;
		private long capacity;
		private int count;
		private readonly List<Root> roots = new List<Root>();

		/// <summary>Objects and bytes reached.</summary>
		public int Objects => count;
		public long Bytes { get; private set; }

		/// <summary>Reached objects by type, engine objects that were destroyed but are still held, and what was found through each root.</summary>
		public Dictionary<string, Amount> ByType { get; } = new Dictionary<string, Amount>(StringComparer.Ordinal);
		/// <inheritdoc cref="ByType"/>
		public Dictionary<string, Amount> Destroyed { get; } = new Dictionary<string, Amount>(StringComparer.Ordinal);
		/// <inheritdoc cref="ByType"/>
		public Dictionary<string, Amount> ByRoot { get; } = new Dictionary<string, Amount>(StringComparer.Ordinal);

		public HeapCensus(HeapSnapshot snapshot)
		{
			data = snapshot.Data;
			sectionCount = (int)data->SectionCount;
			sections = data->Sections;
			SortSections(sections, sectionCount);
			lowest = sectionCount > 0 ? sections[0].Start : 0;
			highest = sectionCount > 0 ? sections[sectionCount - 1].Start + sections[sectionCount - 1].Size : 0;
			seen = new ulong*[sectionCount];

			int types = (int)data->TypeCount;
			int size = 16;
			while (size < types * 2)
			{
				size *= 2;
			}
			typeMask = size - 1;
			typeKeys = new ulong[size];
			typeValues = new int[size];
			withoutReferences = new bool[types];
			typeNames = new string[types];
			isEngineObject = new bool[types];
			int engineObject = -1;
			for (int i = 0; i < types; ++i)
			{
				HeapSnapshot.TypeInfo* type = &data->Types[i];
				int at = Slot(type->Address);
				while (typeKeys[at] != 0)
				{
					at = (at + 1) & typeMask;
				}
				typeKeys[at] = type->Address;
				typeValues[at] = i;
				switch (TypeName(i))
				{
					case "System.String":
						stringType = i;
						withoutReferences[i] = true;
						break;
					case "UnityEngine.Object":
						engineObject = i;
						for (uint f = 0; f < type->FieldCount; ++f)
						{
							if (type->Fields[f].IsStatic == 0 && Text(type->Fields[f].Name) == "m_CachedPtr")
							{
								nativeHalf = type->Fields[f].Offset;
							}
						}
						break;
				}
			}
			for (int i = 0; i < types; ++i)
			{
				HeapSnapshot.TypeInfo* type = &data->Types[i];
				if ((type->Flags & HeapSnapshot.ArrayFlag) != 0)
				{
					withoutReferences[i] = type->BaseOrElement < types && IsPlain((int)type->BaseOrElement);
					continue;
				}
				uint up = (uint)i;
				for (int depth = 0; engineObject >= 0 && up < types && depth < 64; ++depth)
				{
					if (up == engineObject)
					{
						isEngineObject[i] = true;
						break;
					}
					up = data->Types[up].BaseOrElement;
				}
			}
			try
			{
				for (int i = 0; i < sectionCount; ++i)
				{
					long bytes = ((long)sections[i].Size / 16 / 64 + 1) * 8;
					seen[i] = (ulong*)Marshal.AllocHGlobal((IntPtr)bytes);
					Clear((byte*)seen[i], bytes);
				}
				Walk();
				Sum();
			}
			catch
			{
				Dispose();
				throw;
			}
		}

		private static void Clear(byte* at, long bytes)
		{
			for (long i = 0; i + 8 <= bytes; i += 8)
			{
				*(ulong*)(at + i) = 0;
			}
		}

		private static void SortSections(HeapSnapshot.Section* at, int length)
		{
			var order = new ulong[length];
			var copies = new HeapSnapshot.Section[length];
			for (int i = 0; i < length; ++i)
			{
				order[i] = at[i].Start;
				copies[i] = at[i];
			}
			Array.Sort(order, copies);
			for (int i = 0; i < length; ++i)
			{
				at[i] = copies[i];
			}
		}

		private int Slot(ulong address) => (int)((address * 0x9E3779B97F4A7C15UL) >> 32) & typeMask;

		private int TypeAt(ulong address)
		{
			if (address == 0)
			{
				return -1;
			}
			int at = Slot(address);
			while (typeKeys[at] != 0)
			{
				if (typeKeys[at] == address)
				{
					return typeValues[at];
				}
				at = (at + 1) & typeMask;
			}
			return -1;
		}

		/// <summary>A number, a character, a truth value or an enum: no references in an array of it.</summary>
		private bool IsPlain(int type)
		{
			if ((data->Types[type].Flags & HeapSnapshot.ValueTypeFlag) == 0)
			{
				return false;
			}
			switch (TypeName(type))
			{
				case "System.Boolean":
				case "System.Byte":
				case "System.SByte":
				case "System.Char":
				case "System.Int16":
				case "System.UInt16":
				case "System.Int32":
				case "System.UInt32":
				case "System.Int64":
				case "System.UInt64":
				case "System.Single":
				case "System.Double":
					return true;
			}
			uint up = data->Types[type].BaseOrElement;
			return up < data->TypeCount && TypeName((int)up) == "System.Enum";
		}

		private static string Text(byte* text) => text == null ? "?" : Marshal.PtrToStringAnsi((IntPtr)text) ?? "?";

		private string TypeName(int type) => typeNames[type] ??= Text(data->Types[type].Name);

		/// <summary>Where the copy of what is at <paramref name="address"/> is, or null outside the heap.</summary>
		private byte* CopyOf(ulong address, out int section)
		{
			section = lastSection;
			if (address < lowest || address >= highest)
			{
				return null;
			}
			HeapSnapshot.Section* at = &sections[section];
			if (address < at->Start || address >= at->Start + at->Size)
			{
				int low = 0, high = sectionCount - 1;
				while (low < high)
				{
					int middle = (low + high + 1) / 2;
					if (sections[middle].Start <= address)
					{
						low = middle;
					}
					else
					{
						high = middle - 1;
					}
				}
				at = &sections[low];
				if (address < at->Start || address >= at->Start + at->Size)
				{
					return null;
				}
				section = lastSection = low;
			}
			return at->Bytes + (address - at->Start);
		}

		/// <summary>Takes the object at <paramref name="address"/> in, when there is one and it is new.</summary>
		private bool Take(ulong address, int parent, uint slot)
		{
			if ((address & 15) != 0)
			{
				return false;
			}
			byte* copy = CopyOf(address, out int section);
			if (copy == null)
			{
				return false;
			}
			ulong left = sections[section].Start + sections[section].Size - address;
			if (left < 16)
			{
				return false;
			}
			ulong granule = (address - sections[section].Start) / 16;
			ulong* word = seen[section] + granule / 64;
			ulong bit = 1UL << (int)(granule % 64);
			if ((*word & bit) != 0)
			{
				return false;
			}
			int type = TypeAt(*(ulong*)copy);
			if (type < 0)
			{
				return false;
			}
			long size = SizeOf(copy, type, left);
			if (size < 0)
			{
				return false;
			}
			*word |= bit;
			if (count == capacity)
			{
				capacity = capacity == 0 ? 1 << 20 : capacity * 2;
				found = (Found*)(found == null
					? Marshal.AllocHGlobal((IntPtr)(capacity * sizeof(Found)))
					: Marshal.ReAllocHGlobal((IntPtr)found, (IntPtr)(capacity * sizeof(Found))));
			}
			found[count++] = new Found { Copy = copy, Size = size, Own = (int)Math.Min(size, int.MaxValue), Parent = parent, Slot = slot, Type = type };
			return true;
		}

		/// <summary>The object's size in the heap's steps of 16, or -1 for something that cannot be an object of that type.</summary>
		private long SizeOf(byte* copy, int type, ulong left)
		{
			HeapSnapshot.TypeInfo* info = &data->Types[type];
			long size;
			if ((info->Flags & HeapSnapshot.ArrayFlag) != 0)
			{
				if (left < data->ArrayHeader)
				{
					return -1;
				}
				ulong length = *(ulong*)(copy + data->ArrayLengthOffset);
				if (length > left)
				{
					return -1;
				}
				size = data->ArrayHeader + (long)length * ElementSize(info);
			}
			else if (type == stringType)
			{
				if (left < data->ObjectHeader + 4)
				{
					return -1;
				}
				int length = *(int*)(copy + data->ObjectHeader);
				if (length < 0)
				{
					return -1;
				}
				size = data->ObjectHeader + 4 + (length + 1L) * 2;
			}
			else
			{
				size = info->Size + ((info->Flags & HeapSnapshot.ValueTypeFlag) != 0 ? data->ObjectHeader : 0);
			}
			size = (size + 15) & ~15L;
			return size > (long)left ? -1 : Math.Max(16, size);
		}

		private long ElementSize(HeapSnapshot.TypeInfo* array)
		{
			if (array->BaseOrElement >= data->TypeCount)
			{
				return 8;
			}
			HeapSnapshot.TypeInfo* element = &data->Types[array->BaseOrElement];
			return (element->Flags & HeapSnapshot.ValueTypeFlag) != 0 ? Math.Max(1, element->Size) : 8;
		}

		private void Walk()
		{
			for (int t = 0; t < data->TypeCount; ++t)
			{
				HeapSnapshot.TypeInfo* type = &data->Types[t];
				if ((type->Flags & HeapSnapshot.ArrayFlag) != 0 || type->Statics == null)
				{
					continue;
				}
				for (uint slot = 0; slot + 8 <= type->StaticsSize; slot += 8)
				{
					if (Take(*(ulong*)(type->Statics + slot), -1 - roots.Count, slot))
					{
						roots.Add(new Root(t, slot));
					}
				}
			}
			for (uint h = 0; h < data->HandleCount; ++h)
			{
				if (Take(data->Handles[h], -1 - roots.Count, 0))
				{
					roots.Add(new Root(found[count - 1].Type, Handle));
				}
			}
			for (int i = 0; i < count; ++i)
			{
				int type = found[i].Type;
				if (withoutReferences[type])
				{
					continue;
				}
				byte* copy = found[i].Copy;
				// Read once: taking an object in may move the list.
				long size = found[i].Size;
				for (long slot = data->ObjectHeader; slot + 8 <= size; slot += 8)
				{
					ulong word = *(ulong*)(copy + slot);
					if (word >= lowest && word < highest)
					{
						Take(word, i, (uint)slot);
					}
				}
			}
		}

		private void Sum()
		{
			var types = new Amount[data->TypeCount];
			var destroyed = new Amount[data->TypeCount];
			for (int i = 0; i < count; ++i)
			{
				Found* one = &found[i];
				Bytes += one->Size;
				types[one->Type] = types[one->Type].Plus(1, one->Size);
				if (IsDestroyed(one))
				{
					destroyed[one->Type] = destroyed[one->Type].Plus(1, one->Size);
				}
			}
			for (int t = 0; t < types.Length; ++t)
			{
				Add(ByType, types[t], t);
				Add(Destroyed, destroyed[t], t);
			}
			// Found after its parent, always: from the last to the first, each hands its sum up.
			for (int i = count - 1; i >= 0; --i)
			{
				Found* one = &found[i];
				if (one->Parent >= 0)
				{
					found[one->Parent].Size += one->Size;
				}
			}
			for (int i = 0; i < count && found[i].Parent < 0; ++i)
			{
				string name = RootName(found[i].Parent);
				ByRoot.TryGetValue(name, out Amount sum);
				ByRoot[name] = sum.Plus(1, found[i].Size);
			}
		}

		private void Add(Dictionary<string, Amount> table, Amount amount, int type)
		{
			if (amount.Count > 0)
			{
				table.TryGetValue(TypeName(type), out Amount sum);
				table[TypeName(type)] = sum.Plus(amount.Count, amount.Bytes);
			}
		}

		private bool IsDestroyed(Found* one) => nativeHalf != 0 && isEngineObject[one->Type] && *(ulong*)(one->Copy + nativeHalf) == 0;

		private string RootName(int parent)
		{
			Root root = roots[-1 - parent];
			return root.Slot == Handle ? $"engine handle to {TypeName(root.Type)}" : $"static {TypeName(root.Type)}.{FieldName(root.Type, root.Slot, true)}";
		}

		/// <summary>The field at or before <paramref name="slot"/>, of the type or one it derives from.</summary>
		private string FieldName(int type, uint slot, bool isStatic)
		{
			HeapSnapshot.Field* best = null;
			uint up = (uint)type;
			for (int depth = 0; up < data->TypeCount && depth < 64; ++depth)
			{
				HeapSnapshot.TypeInfo* info = &data->Types[up];
				if ((info->Flags & HeapSnapshot.ArrayFlag) != 0)
				{
					break;
				}
				for (uint f = 0; f < info->FieldCount; ++f)
				{
					HeapSnapshot.Field* field = &info->Fields[f];
					if (field->IsStatic != 0 == isStatic && field->Offset <= slot && (best == null || field->Offset > best->Offset))
					{
						best = field;
					}
				}
				if (isStatic)
				{
					break;
				}
				up = info->BaseOrElement;
			}
			return best == null ? "+" + slot.ToString(CultureInfo.InvariantCulture) : Text(best->Name);
		}

		/// <summary>A type and the field of it, or of its elements, that is at <paramref name="slot"/>.</summary>
		private string StepName(int type, uint slot)
		{
			HeapSnapshot.TypeInfo* info = &data->Types[type];
			if ((info->Flags & HeapSnapshot.ArrayFlag) == 0)
			{
				return $"{TypeName(type)}.{FieldName(type, slot, false)}";
			}
			if (info->BaseOrElement < data->TypeCount && (data->Types[info->BaseOrElement].Flags & HeapSnapshot.ValueTypeFlag) != 0)
			{
				// A value type's fields are listed as if it had an object's header.
				return $"{TypeName(type)}.{FieldName((int)info->BaseOrElement, InElement(info, slot) + data->ObjectHeader, false)}";
			}
			return TypeName(type);
		}

		/// <summary>Where in its element of an array a slot is.</summary>
		private uint InElement(HeapSnapshot.TypeInfo* array, uint slot) => (uint)((slot - data->ArrayHeader) % ElementSize(array));

		/// <summary>The slot with an array's elements taken as one, so every element counts as the same holder.</summary>
		private uint SameForEveryElement(int type, uint slot)
		{
			HeapSnapshot.TypeInfo* info = &data->Types[type];
			return (info->Flags & HeapSnapshot.ArrayFlag) == 0 ? slot : InElement(info, slot);
		}

		/// <summary>One kind of reference to a type: the field it is in, and the fields its holder and its holder's holder were found through.</summary>
		private readonly struct HolderKey : IEquatable<HolderKey>
		{
			private readonly int target, type, upType, topType;
			private readonly uint slot, upSlot, topSlot;

			public HolderKey(int target, int type, uint slot, int upType, uint upSlot, int topType, uint topSlot)
			{
				this.target = target;
				this.type = type;
				this.slot = slot;
				this.upType = upType;
				this.upSlot = upSlot;
				this.topType = topType;
				this.topSlot = topSlot;
			}

			public bool Equals(HolderKey other) => target == other.target && type == other.type && slot == other.slot &&
				upType == other.upType && upSlot == other.upSlot && topType == other.topType && topSlot == other.topSlot;
			public override bool Equals(object obj) => obj is HolderKey other && Equals(other);

			public override int GetHashCode()
			{
				unchecked
				{
					int hash = target * 397 ^ type;
					hash = hash * 397 ^ (int)slot;
					hash = hash * 397 ^ upType;
					hash = hash * 397 ^ (int)upSlot;
					hash = hash * 397 ^ topType;
					return hash * 397 ^ (int)topSlot;
				}
			}
		}

		/// <summary>The type and field an object was found through; a root's as a type below zero.</summary>
		private void FoundThrough(int index, out int type, out uint slot)
		{
			int parent = found[index].Parent;
			if (parent < 0)
			{
				Root root = roots[-1 - parent];
				type = -2 - root.Type;
				slot = root.Slot;
				return;
			}
			type = found[parent].Type;
			slot = SameForEveryElement(type, found[index].Slot);
		}

		/// <summary>
		/// Every kind of reference to the objects of some types, not only the first met: an object two things hold stays until
		/// both let go, and its shortest chain names one.
		/// </summary>
		private void AppendEveryHolder(StringBuilder text, List<KeyValuePair<string, Amount>> types, int most)
		{
			var wanted = new int[data->TypeCount];
			for (int t = 0; t < wanted.Length; ++t)
			{
				wanted[t] = types.FindIndex(one => one.Key == TypeName(t));
			}
			var holders = new Dictionary<HolderKey, KeyValuePair<long, int>>();
			for (int i = 0; i < count; ++i)
			{
				int type = found[i].Type;
				if (withoutReferences[type])
				{
					continue;
				}
				byte* copy = found[i].Copy;
				// Its size alone: the sum holds what was found through it too.
				long size = found[i].Own;
				for (long slot = data->ObjectHeader; slot + 8 <= size; slot += 8)
				{
					int target = WantedAt(*(ulong*)(copy + slot), wanted);
					if (target < 0)
					{
						continue;
					}
					int upType, topType = -1;
					uint upSlot, topSlot = 0;
					FoundThrough(i, out upType, out upSlot);
					if (found[i].Parent >= 0)
					{
						FoundThrough(found[i].Parent, out topType, out topSlot);
					}
					var key = new HolderKey(target, type, SameForEveryElement(type, (uint)slot), upType, upSlot, topType, topSlot);
					holders.TryGetValue(key, out KeyValuePair<long, int> sum);
					holders[key] = new KeyValuePair<long, int>(sum.Key + 1, sum.Key == 0 ? Remember(i, (uint)slot, target) : sum.Value);
				}
			}
			var order = new List<KeyValuePair<long, int>>(holders.Values);
			order.Sort((a, b) => b.Key != a.Key ? b.Key.CompareTo(a.Key) : a.Value.CompareTo(b.Value));
			for (int t = 0; t < types.Count; ++t)
			{
				text.Append(FormattableString.Invariant($"   {types[t].Key} ({types[t].Value.Count:N0})\n"));
				int told = 0;
				foreach (KeyValuePair<long, int> one in order)
				{
					(int holder, uint slot, int target) = examples[one.Value];
					if (target == t && told++ < most)
					{
						text.Append(FormattableString.Invariant($"   {one.Key,10:N0}  {PathTo(holder)} > {StepName(found[holder].Type, slot)}\n"));
					}
				}
			}
			examples.Clear();
		}

		/// <summary>One holder of each kind, to name it by.</summary>
		private readonly List<(int Holder, uint Slot, int Target)> examples = new List<(int, uint, int)>();

		private int Remember(int holder, uint slot, int target)
		{
			examples.Add((holder, slot, target));
			return examples.Count - 1;
		}

		/// <summary>Which of the wanted types the object at <paramref name="address"/> is of, or -1: none, or not an object that was reached.</summary>
		private int WantedAt(ulong address, int[] wanted)
		{
			if ((address & 15) != 0)
			{
				return -1;
			}
			byte* copy = CopyOf(address, out int section);
			if (copy == null)
			{
				return -1;
			}
			ulong granule = (address - sections[section].Start) / 16;
			if ((seen[section][granule / 64] & 1UL << (int)(granule % 64)) == 0)
			{
				return -1;
			}
			int type = TypeAt(*(ulong*)copy);
			return type < 0 ? -1 : wanted[type];
		}

		/// <summary>What holds object <paramref name="index"/>, from the root down to it.</summary>
		private string PathTo(int index)
		{
			var steps = new List<string>(PathDepth);
			int at = index;
			while (found[at].Parent >= 0 && steps.Count < PathDepth)
			{
				int parent = found[at].Parent;
				steps.Add(StepName(found[parent].Type, found[at].Slot));
				at = parent;
			}
			steps.Add(found[at].Parent < 0 ? RootName(found[at].Parent) : "...");
			steps.Reverse();
			return string.Join(" > ", steps);
		}

		/// <summary>The commonest chains that hold a type's objects, with their share of them; a sample of evenly spread ones.</summary>
		private void AppendPaths(StringBuilder text, string typeName, bool onlyDestroyed, long of, int most)
		{
			var paths = new Dictionary<string, int>(StringComparer.Ordinal);
			long every = Math.Max(1, of / PathSamples), met = 0;
			// By name: the same type name may stand for several types.
			var wanted = new bool[data->TypeCount];
			for (int t = 0; t < wanted.Length; ++t)
			{
				wanted[t] = TypeName(t) == typeName;
			}
			int sampled = 0;
			for (int i = 0; i < count; ++i)
			{
				Found* one = &found[i];
				if (!wanted[one->Type] || onlyDestroyed && !IsDestroyed(one) || met++ % every != 0)
				{
					continue;
				}
				string path = PathTo(i);
				paths.TryGetValue(path, out int n);
				paths[path] = n + 1;
				++sampled;
			}
			var order = new List<KeyValuePair<string, int>>(paths);
			order.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
			for (int i = 0; i < order.Count && i < most; ++i)
			{
				text.Append(FormattableString.Invariant($"      {100.0 * order[i].Value / sampled,5:0.0}%  {order[i].Key}\n"));
			}
		}

		/// <summary>The whole report, with what changed since <paramref name="before"/> when there is one.</summary>
		public string Describe(HeapTotals before, long heapInUse)
		{
			const double MB = 1024.0 * 1024.0;
			var text = new StringBuilder(64 * 1024);
			long sectionBytes = 0;
			for (int i = 0; i < sectionCount; ++i)
			{
				sectionBytes += sections[i].Size;
			}
			text.Append(FormattableString.Invariant($"Managed heap: {sectionBytes / MB:0.0} MB in {sectionCount} sections, {heapInUse / MB:0.0} MB in use after a full collection.\n"));
			text.Append(FormattableString.Invariant($"Reached from statics and engine handles: {count:N0} objects, {Bytes / MB:0.0} MB. The rest is held by threads or native code, or lost to rounding.\n"));
			if (before != null)
			{
				text.Append(FormattableString.Invariant($"Since the report before: {count - before.Objects:+#,0;-#,0;0} objects, {(Bytes - before.Bytes) / MB:+0.0;-0.0;0.0} MB.\n"));
			}
			AppendTable(text, "Types that grew most", ByType, before?.ByType, 40, true);
			AppendTable(text, "Types, largest first", ByType, before?.ByType, 60, false);
			AppendTable(text, "Destroyed engine objects something still holds", Destroyed, before?.Destroyed, 40, false);
			AppendTable(text, "Held through (each object under its shortest chain), grown most", ByRoot, before?.ByRoot, 40, true);
			AppendTable(text, "Held through, largest first", ByRoot, before?.ByRoot, 60, false);

			text.Append("\n== What holds the destroyed objects\n");
			foreach (KeyValuePair<string, Amount> one in Order(Destroyed, before?.Destroyed, false, 15))
			{
				text.Append(FormattableString.Invariant($"   {one.Key} ({one.Value.Count:N0})\n"));
				AppendPaths(text, one.Key, true, one.Value.Count, 5);
			}
			text.Append(before != null ? "\n== What holds the types that grew most\n" : "\n== What holds the largest types\n");
			List<KeyValuePair<string, Amount>> held = Order(ByType, before?.ByType, before != null, 25);
			foreach (KeyValuePair<string, Amount> one in held)
			{
				text.Append(FormattableString.Invariant($"   {one.Key} ({one.Value.Count:N0})\n"));
				AppendPaths(text, one.Key, false, one.Value.Count, 6);
			}
			text.Append("\n== Every reference to them, by what it is in (one object may have many)\n");
			AppendEveryHolder(text, held, 12);
			AppendLargest(text, 40);
			return text.ToString();
		}

		private void AppendLargest(StringBuilder text, int most)
		{
			var largest = new List<int>(most + 1);
			for (int i = 0; i < count; ++i)
			{
				if (largest.Count == most && found[i].Own <= found[largest[most - 1]].Own)
				{
					continue;
				}
				int at = largest.Count;
				while (at > 0 && found[largest[at - 1]].Own < found[i].Own)
				{
					--at;
				}
				largest.Insert(at, i);
				if (largest.Count > most)
				{
					largest.RemoveAt(most);
				}
			}
			text.Append("\n== Largest single objects\n");
			foreach (int i in largest)
			{
				text.Append(FormattableString.Invariant($"  {found[i].Own / 1024.0,10:N0} KB  {TypeName(found[i].Type)}  <  {PathTo(i)}\n"));
			}
		}

		private static List<KeyValuePair<string, Amount>> Order(Dictionary<string, Amount> now, Dictionary<string, Amount> before, bool byGrowth, int most)
		{
			long Key(KeyValuePair<string, Amount> one)
			{
				if (!byGrowth || before == null)
				{
					return one.Value.Bytes;
				}
				before.TryGetValue(one.Key, out Amount was);
				return one.Value.Bytes - was.Bytes;
			}
			var order = new List<KeyValuePair<string, Amount>>(now);
			order.Sort((a, b) =>
			{
				int by = Key(b).CompareTo(Key(a));
				return by != 0 ? by : string.CompareOrdinal(a.Key, b.Key);
			});
			if (byGrowth && before != null)
			{
				order.RemoveAll(one => Key(one) <= 0);
			}
			if (order.Count > most)
			{
				order.RemoveRange(most, order.Count - most);
			}
			return order;
		}

		private static void AppendTable(StringBuilder text, string title, Dictionary<string, Amount> now, Dictionary<string, Amount> before, int most, bool byGrowth)
		{
			if (byGrowth && before == null)
			{
				return;
			}
			text.Append("\n== ").Append(title).Append("\n       count         KB   count +/-     KB +/-\n");
			foreach (KeyValuePair<string, Amount> one in Order(now, before, byGrowth, most))
			{
				Amount was = default;
				before?.TryGetValue(one.Key, out was);
				string change = before == null ? "          -          -" : string.Format(CultureInfo.InvariantCulture, "{0,11:+#,0;-#,0;0}{1,11:+#,0;-#,0;0}",
					one.Value.Count - was.Count, (one.Value.Bytes - was.Bytes) / 1024);
				text.Append(FormattableString.Invariant($"{one.Value.Count,12:N0}{one.Value.Bytes / 1024,11:N0} {change}  {one.Key}\n"));
			}
		}

		/// <summary>What the next census is compared with.</summary>
		public HeapTotals Totals() => new HeapTotals(count, Bytes, ByType, Destroyed, ByRoot);

		public void Dispose()
		{
			for (int i = 0; i < seen.Length; ++i)
			{
				Marshal.FreeHGlobal((IntPtr)seen[i]);
				seen[i] = null;
			}
			Marshal.FreeHGlobal((IntPtr)found);
			found = null;
			count = 0;
			capacity = 0;
		}
	}

	/// <summary>The tables of a finished census, kept to compare the next with.</summary>
	public sealed class HeapTotals
	{
		public readonly int Objects;
		public readonly long Bytes;
		public readonly Dictionary<string, HeapCensus.Amount> ByType, Destroyed, ByRoot;

		internal HeapTotals(int objects, long bytes, Dictionary<string, HeapCensus.Amount> byType, Dictionary<string, HeapCensus.Amount> destroyed, Dictionary<string, HeapCensus.Amount> byRoot)
		{
			Objects = objects;
			Bytes = bytes;
			ByType = byType;
			Destroyed = destroyed;
			ByRoot = byRoot;
		}
	}
}
