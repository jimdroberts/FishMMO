using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FishMMO.Server
{
	/// <summary>
	/// A copy of the managed heap as IL2CPP hands it out (<c>il2cpp_capture_memory_snapshot</c>): the heap's sections, the types
	/// with their static fields, and the objects the engine holds by handle.
	/// </summary>
	/// <remarks>
	/// The copy holds everything the server had in memory, so it is never written anywhere: <see cref="HeapCensus"/> reads type
	/// and field names, sizes and references from it, and it is freed. Field order and sizes follow IL2CPP's
	/// <c>vm/MemoryInformation.h</c> on 64-bit systems.
	/// </remarks>
	public sealed unsafe class HeapSnapshot : IDisposable
	{
		internal const uint ValueTypeFlag = 1, ArrayFlag = 2;
		internal const uint NoType = uint.MaxValue;

		[StructLayout(LayoutKind.Sequential)]
		internal struct Field
		{
			public uint Offset;
			public uint Type;
			public byte* Name;
			public byte IsStatic;
		}

		[StructLayout(LayoutKind.Sequential)]
		internal struct TypeInfo
		{
			public uint Flags;
			public Field* Fields;
			public uint FieldCount;
			public uint StaticsSize;
			public byte* Statics;
			public uint BaseOrElement;
			public byte* Name;
			public byte* Assembly;
			public ulong Address;
			/// <summary>An object's size with its header; a value type's without one.</summary>
			public uint Size;
		}

		[StructLayout(LayoutKind.Sequential)]
		internal struct Section
		{
			public ulong Start;
			public uint Size;
			public byte* Bytes;
		}

		[StructLayout(LayoutKind.Sequential)]
		internal struct Native
		{
			public uint SectionCount;
			public Section* Sections;
			public uint StackCount;
			public Section* Stacks;
			public uint TypeCount;
			public TypeInfo* Types;
			public uint HandleCount;
			public ulong* Handles;
			public uint PointerSize;
			public uint ObjectHeader;
			public uint ArrayHeader;
			public uint ArrayBoundsOffset;
			public uint ArrayLengthOffset;
			public uint Granularity;
			public void* Extra;
		}

		private const int LoadNow = 2, OnlyIfLoaded = 4;

		[DllImport("libc.so.6", EntryPoint = "dlopen")]
		private static extern IntPtr Open(string file, int flags);

		[DllImport("libc.so.6", EntryPoint = "dlsym")]
		private static extern IntPtr Find(IntPtr library, string name);

		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		private delegate IntPtr CaptureCall();

		[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
		private delegate void FreeCall(IntPtr snapshot);

		private readonly FreeCall free;
		private Native* data;

		/// <summary>Reads a snapshot someone else made and frees (tests).</summary>
		internal HeapSnapshot(IntPtr snapshot)
		{
			data = (Native*)snapshot;
		}

		private HeapSnapshot(IntPtr snapshot, FreeCall free) : this(snapshot)
		{
			this.free = free;
		}

		internal Native* Data => data;

		/// <summary>
		/// Copies this process's managed heap. Every managed thread stands still while the heap is copied, about a second for a
		/// gigabyte, and the copy takes as much memory again until it is disposed. Null, with why, where the runtime has no such call.
		/// </summary>
		/// <param name="serverFolder">The folder holding the server's executable.</param>
		public static HeapSnapshot TryCapture(string serverFolder, out string problem)
		{
			problem = null;
			if (IntPtr.Size != 8)
			{
				problem = "The heap report reads 64-bit servers only.";
				return null;
			}
			try
			{
				// Loaded already: it is this code. Asked for by file, so nothing else is ever loaded in its place.
				IntPtr library = Open(Path.Combine(serverFolder, "GameAssembly.so"), LoadNow | OnlyIfLoaded);
				IntPtr capture = library == IntPtr.Zero ? IntPtr.Zero : Find(library, "il2cpp_capture_memory_snapshot");
				IntPtr release = library == IntPtr.Zero ? IntPtr.Zero : Find(library, "il2cpp_free_captured_memory_snapshot");
				if (capture == IntPtr.Zero || release == IntPtr.Zero)
				{
					problem = "The heap report needs an IL2CPP server build on Linux.";
					return null;
				}
				var free = Marshal.GetDelegateForFunctionPointer<FreeCall>(release);
				IntPtr snapshot = Marshal.GetDelegateForFunctionPointer<CaptureCall>(capture)();
				if (snapshot == IntPtr.Zero)
				{
					problem = "The runtime made no snapshot.";
					return null;
				}
				return new HeapSnapshot(snapshot, free);
			}
			catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is NotSupportedException)
			{
				problem = $"The heap report needs an IL2CPP server build on Linux: {ex.Message}";
				return null;
			}
		}

		public void Dispose()
		{
			Native* snapshot = data;
			data = null;
			if (snapshot != null)
			{
				free?.Invoke((IntPtr)snapshot);
			}
		}
	}
}
