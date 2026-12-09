using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using FishMMO.Server;
using FishMMO.Server.Implementation.World.SceneServer;
using NUnit.Framework;

namespace FishMMO.UnitTests.Staff
{
	/// <summary>
	/// The heap report, read from a small heap laid out by hand the way the runtime hands one over: what is reached and counted,
	/// what is not, what holds it, and what changed since the report before.
	/// </summary>
	[TestFixture]
	public class HeapCensusTests
	{
		private const ulong Heap = 0x7f0000000000, TypeBase = 0x560000000000;
		private const int HeapBytes = 64 * 1024;

		private readonly List<IntPtr> allocated = new List<IntPtr>();

		[TearDown]
		public void TearDown()
		{
			foreach (IntPtr one in allocated)
			{
				Marshal.FreeHGlobal(one);
			}
			allocated.Clear();
		}

		private IntPtr Allocate(int bytes)
		{
			IntPtr at = Marshal.AllocHGlobal(bytes);
			Marshal.Copy(new byte[bytes], 0, at, bytes);
			allocated.Add(at);
			return at;
		}

		private IntPtr Text(string text)
		{
			byte[] bytes = Encoding.ASCII.GetBytes(text + "\0");
			IntPtr at = Allocate(bytes.Length);
			Marshal.Copy(bytes, 0, at, bytes.Length);
			return at;
		}

		private enum T { String, Int, IntArray, Node, EngineObject, Thing, ThingArray, Pair, PairArray, Holder, Count }

		/// <summary>The heap under construction: objects are put one after another, 16 bytes apart at least.</summary>
		private sealed class Memory
		{
			public IntPtr Bytes, Statics;
			public int Used = 32;
			public readonly List<ulong> Handles = new List<ulong>();

			public ulong Put(T type, int size)
			{
				ulong address = Heap + (ulong)Used;
				Marshal.WriteInt64(Bytes, Used, (long)TypeAddress(type));
				Used += (size + 15) & ~15;
				return address;
			}

			public ulong PutArray(T type, int length, int element)
			{
				ulong address = Put(type, 32 + length * element);
				Set(address, 24, (ulong)length);
				return address;
			}

			public void Set(ulong address, int offset, ulong value) => Marshal.WriteInt64(Bytes, (int)(address - Heap) + offset, (long)value);
		}

		private static ulong TypeAddress(T type) => TypeBase + (ulong)type * 256;

		private void WriteType(IntPtr types, T type, string name, uint flags, T? up, uint size, IntPtr statics, int staticsSize, params (string name, uint offset, T type, bool isStatic)[] fields)
		{
			IntPtr list = Allocate(Math.Max(1, fields.Length) * 24);
			for (int i = 0; i < fields.Length; ++i)
			{
				Marshal.WriteInt32(list, i * 24, (int)fields[i].offset);
				Marshal.WriteInt32(list, i * 24 + 4, (int)fields[i].type);
				Marshal.WriteIntPtr(list, i * 24 + 8, Text(fields[i].name));
				Marshal.WriteByte(list, i * 24 + 16, fields[i].isStatic ? (byte)1 : (byte)0);
			}
			int at = (int)type * 72;
			Marshal.WriteInt32(types, at, (int)flags);
			Marshal.WriteIntPtr(types, at + 8, list);
			Marshal.WriteInt32(types, at + 16, fields.Length);
			Marshal.WriteInt32(types, at + 20, staticsSize);
			Marshal.WriteIntPtr(types, at + 24, statics);
			Marshal.WriteInt32(types, at + 32, up.HasValue ? (int)up.Value : -1);
			Marshal.WriteIntPtr(types, at + 40, Text(name));
			Marshal.WriteIntPtr(types, at + 48, Text("Test"));
			Marshal.WriteInt64(types, at + 56, (long)TypeAddress(type));
			Marshal.WriteInt32(types, at + 64, (int)size);
		}

		private HeapSnapshot Snapshot(Action<Memory> fill)
		{
			var memory = new Memory { Bytes = Allocate(HeapBytes), Statics = Allocate(32) };
			fill(memory);

			IntPtr types = Allocate((int)T.Count * 72);
			const uint value = 1, array = 2 | 1 << 16;
			WriteType(types, T.String, "System.String", 0, null, 24, IntPtr.Zero, 0);
			WriteType(types, T.Int, "System.Int32", value, null, 4, IntPtr.Zero, 0);
			WriteType(types, T.IntArray, "System.Int32[]", array, T.Int, 0, IntPtr.Zero, 0);
			WriteType(types, T.Node, "Node", 0, null, 32, IntPtr.Zero, 0, ("next", 16, T.Node, false), ("values", 24, T.IntArray, false));
			WriteType(types, T.EngineObject, "UnityEngine.Object", 0, null, 24, IntPtr.Zero, 0, ("m_CachedPtr", 16, T.Int, false));
			WriteType(types, T.Thing, "Thing", 0, T.EngineObject, 32, IntPtr.Zero, 0, ("owned", 24, T.Node, false));
			WriteType(types, T.ThingArray, "Thing[]", array, T.Thing, 0, IntPtr.Zero, 0);
			WriteType(types, T.Pair, "Pair", value, null, 16, IntPtr.Zero, 0, ("key", 16, T.Int, false), ("item", 24, T.Thing, false));
			WriteType(types, T.PairArray, "Pair[]", array, T.Pair, 0, IntPtr.Zero, 0);
			WriteType(types, T.Holder, "Holder", 0, null, 16, memory.Statics, 32, ("number", 0, T.Int, true), ("first", 8, T.Node, true), ("things", 16, T.ThingArray, true), ("pairs", 24, T.PairArray, true));

			IntPtr section = Allocate(24);
			Marshal.WriteInt64(section, 0, (long)Heap);
			Marshal.WriteInt32(section, 8, HeapBytes);
			Marshal.WriteIntPtr(section, 16, memory.Bytes);
			IntPtr handles = Allocate(8 * Math.Max(1, memory.Handles.Count));
			for (int i = 0; i < memory.Handles.Count; ++i)
			{
				Marshal.WriteInt64(handles, i * 8, (long)memory.Handles[i]);
			}

			IntPtr snapshot = Allocate(96);
			Marshal.WriteInt32(snapshot, 0, 1);
			Marshal.WriteIntPtr(snapshot, 8, section);
			Marshal.WriteInt32(snapshot, 32, (int)T.Count);
			Marshal.WriteIntPtr(snapshot, 40, types);
			Marshal.WriteInt32(snapshot, 48, memory.Handles.Count);
			Marshal.WriteIntPtr(snapshot, 56, handles);
			int[] runtime = { 8, 16, 32, 16, 24, 16 };
			Marshal.Copy(runtime, 0, snapshot + 64, runtime.Length);
			return new HeapSnapshot(snapshot);
		}

		/// <summary>A chain of nodes from a static, the last with an array.</summary>
		private static void Chain(Memory memory, int nodes)
		{
			ulong next = 0;
			for (int i = 0; i < nodes; ++i)
			{
				ulong node = memory.Put(T.Node, 32);
				memory.Set(node, 16, next);
				if (i == 0)
				{
					ulong numbers = memory.PutArray(T.IntArray, 100, 4);
					// A number that looks like a reference is not one.
					memory.Set(numbers, 32, Heap + 32);
					memory.Set(node, 24, numbers);
				}
				next = node;
			}
			Marshal.WriteInt64(memory.Statics, 8, (long)next);
		}

		[Test]
		public void WhatAStaticHolds_IsCounted_AndNothingElse()
		{
			using HeapSnapshot snapshot = Snapshot(memory =>
			{
				ulong garbage = memory.Put(T.Node, 32);
				memory.Set(garbage, 16, memory.Put(T.Node, 32));
				Chain(memory, 3);
			});
			using var census = new HeapCensus(snapshot);
			Assert.AreEqual(4, census.Objects);
			Assert.AreEqual(3, census.ByType["Node"].Count);
			Assert.AreEqual(96, census.ByType["Node"].Bytes);
			Assert.AreEqual(432, census.ByType["System.Int32[]"].Bytes);
			Assert.AreEqual(528, census.Bytes);
			Assert.AreEqual(528, census.ByRoot["static Holder.first"].Bytes, "all of it through the one field");
			StringAssert.Contains("static Holder.first > Node.next > Node.next > Node.values", census.Describe(null, 1000));
		}

		[Test]
		public void ADestroyedObjectStillHeld_IsTold_WithWhatHoldsIt()
		{
			using HeapSnapshot snapshot = Snapshot(memory =>
			{
				ulong things = memory.PutArray(T.ThingArray, 4, 8);
				for (int i = 0; i < 3; ++i)
				{
					ulong thing = memory.Put(T.Thing, 32);
					memory.Set(thing, 16, i == 0 ? 0x1234UL : 0UL);
					memory.Set(things, 32 + i * 8, thing);
				}
				Marshal.WriteInt64(memory.Statics, 16, (long)things);
				ulong paired = memory.Put(T.Thing, 32);
				ulong pairs = memory.PutArray(T.PairArray, 2, 16);
				memory.Set(pairs, 32 + 16 + 8, paired);
				Marshal.WriteInt64(memory.Statics, 24, (long)pairs);
			});
			using var census = new HeapCensus(snapshot);
			Assert.AreEqual(4, census.ByType["Thing"].Count);
			Assert.AreEqual(3, census.Destroyed["Thing"].Count, "the one with a native half is alive");
			Assert.IsFalse(census.Destroyed.ContainsKey("Thing[]"));
			string report = census.Describe(null, 0);
			StringAssert.Contains("66.7%  static Holder.things > Thing[]", report);
			StringAssert.Contains("33.3%  static Holder.pairs > Pair[].item", report);
		}

		[Test]
		public void AnObjectTwoThingsHold_IsTold_WithBoth()
		{
			using HeapSnapshot snapshot = Snapshot(memory =>
			{
				ulong things = memory.PutArray(T.ThingArray, 3, 8), pairs = memory.PutArray(T.PairArray, 3, 16);
				for (int i = 0; i < 3; ++i)
				{
					ulong thing = memory.Put(T.Thing, 32);
					memory.Set(thing, 16, 1);
					memory.Set(things, 32 + i * 8, thing);
					if (i < 2)
					{
						memory.Set(pairs, 32 + i * 16 + 8, thing);
					}
				}
				Marshal.WriteInt64(memory.Statics, 16, (long)things);
				Marshal.WriteInt64(memory.Statics, 24, (long)pairs);
				// What nothing holds is no holder.
				memory.Set(memory.PutArray(T.ThingArray, 1, 8), 32, things);
			});
			using var census = new HeapCensus(snapshot);
			string report = census.Describe(null, 0);
			int every = report.IndexOf("== Every reference", StringComparison.Ordinal), shortest = report.IndexOf("== What holds the largest", StringComparison.Ordinal);
			StringAssert.DoesNotContain("Pair[].item", report.Substring(shortest, every - shortest), "the shortest chain names one");
			string all = report.Substring(every);
			StringAssert.Contains("         3  static Holder.things > Thing[]", all, "every element as one line");
			StringAssert.Contains("         2  static Holder.pairs > Pair[].item", all);
		}

		[Test]
		public void WhatTheEngineHolds_IsReachedByItsHandle_OnceOnly()
		{
			using HeapSnapshot snapshot = Snapshot(memory =>
			{
				ulong thing = memory.Put(T.Thing, 32);
				memory.Set(thing, 16, 1);
				ulong node = memory.Put(T.Node, 32);
				// A ring: found once, and the walk ends.
				memory.Set(node, 16, node);
				memory.Set(thing, 24, node);
				memory.Handles.Add(thing);
				memory.Handles.Add(thing);
				memory.Handles.Add(Heap + 8);
				memory.Handles.Add(0);
			});
			using var census = new HeapCensus(snapshot);
			Assert.AreEqual(2, census.Objects);
			Assert.AreEqual(64, census.ByRoot["engine handle to Thing"].Bytes);
		}

		[Test]
		public void SomethingThatCannotBeAnObject_IsPassedOver()
		{
			using HeapSnapshot snapshot = Snapshot(memory =>
			{
				ulong things = memory.PutArray(T.ThingArray, 2, 8);
				Marshal.WriteInt64(memory.Statics, 16, (long)things);
				ulong endless = memory.PutArray(T.ThingArray, 1, 8);
				memory.Set(endless, 24, ulong.MaxValue);
				memory.Set(things, 32, endless);
				memory.Set(things, 40, Heap + HeapBytes - 16);
			});
			using var census = new HeapCensus(snapshot);
			Assert.AreEqual(1, census.Objects);
		}

		[Test]
		public void TheNextReport_TellsWhatGrew()
		{
			HeapTotals before;
			using (HeapSnapshot snapshot = Snapshot(memory => Chain(memory, 3)))
			using (var census = new HeapCensus(snapshot))
			{
				before = census.Totals();
			}
			using HeapSnapshot later = Snapshot(memory => Chain(memory, 103));
			using var after = new HeapCensus(later);
			string report = after.Describe(before, 0);
			StringAssert.Contains("Since the report before: +100 objects", report);
			int grown = report.IndexOf("== Types that grew most", StringComparison.Ordinal), all = report.IndexOf("== Types, largest first", StringComparison.Ordinal);
			string table = report.Substring(grown, all - grown);
			StringAssert.Contains("+100", table);
			StringAssert.Contains("Node", table);
			StringAssert.DoesNotContain("System.Int32[]", table, "what stayed the same did not grow");
		}

		[Test]
		public void WithoutTheRuntimesCall_ItSaysWhy()
		{
			Assert.IsNull(HeapSnapshot.TryCapture(System.IO.Path.GetTempPath(), out string problem));
			StringAssert.Contains("IL2CPP", problem);
		}

		[Test]
		public void TheRequestFile_AsksForIt()
		{
			string request = System.IO.File.ReadAllText("Assets/FishMMO/Modules/Staff/Server/StaffSystem.SimulationRequest.cs");
			int heap = request.IndexOf("StartHeapReport();", StringComparison.Ordinal), scene = request.IndexOf("TryGetBusiestScene(out Scene scene", StringComparison.Ordinal);
			Assert.Greater(heap, 0);
			Assert.Less(heap, scene, "with nobody in the world too");
			Assert.AreEqual("heap-report-2.txt", StaffSystem.HeapReportFileName(2));
		}
	}
}
