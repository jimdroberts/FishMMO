using System;
using System.Runtime.InteropServices;
using FishMMO.Core;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs.LowLevel.Unsafe;

namespace FishMMO.Shared
{
	/// <summary>Whether Core systems with a native kernel (<see cref="INativeKernel"/>) may use it.</summary>
	public enum CoreBurstMode : byte
	{
		/// <summary>Native where it can run (Burst compiled, not inside a job, not the browser); managed elsewhere.</summary>
		Auto = 0,

		/// <summary>Every kernel declines: the systems run their own managed loops (a switch for A/B runs and tests).</summary>
		Managed = 1,
	}

	/// <summary>How a native kernel runs one loop now (<see cref="CoreBurst.Plan"/>).</summary>
	public enum NativeRunPlan : byte
	{
		/// <summary>Decline: the system runs its managed loop.</summary>
		Managed = 0,

		/// <summary>The Burst job runs on the calling thread (no job workers, or a single range).</summary>
		MainThread = 1,

		/// <summary>The Burst job is split across the job workers, the calling thread joining in, and completed before returning.</summary>
		Workers = 2,
	}

	/// <summary>
	/// The Burst bridge for Core systems: decides how a native kernel runs (<see cref="Plan"/>), and pins component stores
	/// for its job (<see cref="PinnedStore{T}"/>) without copying them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The pattern.</b> A kernel (<see cref="INativeKernel"/>, attached to its system by <see cref="CoreNativeKernels"/>)
	/// asks <see cref="Plan"/>; on <see cref="NativeRunPlan.Managed"/> it returns false and the system runs its own loop.
	/// Otherwise it pins the stores its loop reads, fills a <c>[BurstCompile]</c> job struct that calls the same pure Core
	/// rules per entity over the pinned views, runs it (<c>Run</c> or <c>Schedule(...).Complete()</c>, at the kernel's own
	/// concrete call site so the job's reflection data is generated for IL2CPP), and releases the pins, all before it
	/// returns. <see cref="NativeVitalsStageKernel"/> is the worked example.
	/// </para>
	/// <para>
	/// <b>Rules</b> (<see cref="StoreArrays{T}"/>): pin after the tick's structural changes are applied; nothing adds or
	/// removes a component of a pinned type until the pin is released (<see cref="PinnedStore{T}.Dispose"/> checks the
	/// store's <see cref="ComponentStore{T}.StructureVersion"/>); each job index writes only its own entities. A job struct
	/// holds no bool fields (Burst direct-call trap); use byte flags as the Core components do.
	/// </para>
	/// <para>
	/// <b>Fallback.</b> The browser has no Burst and no job workers: every kernel declines there, as it does inside a job, when
	/// Burst is off, and when <see cref="Mode"/> is <see cref="CoreBurstMode.Managed"/>. With Burst but no job workers
	/// (SceneServer.cfg JobWorkerCount 0) the job runs on the main thread, still Burst compiled.
	/// </para>
	/// </remarks>
	public static class CoreBurst
	{
		/// <summary>Whether kernels may run natively; <see cref="CoreBurstMode.Auto"/> unless a run or a test switches it.</summary>
		public static CoreBurstMode Mode = CoreBurstMode.Auto;

		/// <summary>Kernel runs split across the workers, run on the calling thread, and declined, since the process started.</summary>
		public static long WorkerRuns, MainThreadRuns, Declined;

		/// <summary>True when Burst compiled code runs on this platform and build (false in the browser).</summary>
		public static bool IsBurstAvailable
		{
			get
			{
#if UNITY_WEBGL && !UNITY_EDITOR
				return false;
#else
				return BurstCompiler.IsEnabled;
#endif
			}
		}

		/// <summary>The ranges a loop of <paramref name="count"/> rows splits into at <paramref name="batchSize"/> rows each.</summary>
		public static int Ranges(int count, int batchSize)
		{
			int batch = Math.Max(1, batchSize);
			return count <= 0 ? 0 : (count + batch - 1) / batch;
		}

		/// <summary>
		/// How a native kernel should run a loop of <paramref name="count"/> rows in ranges of <paramref name="batchSize"/>
		/// now. Main thread only. Counts the answer.
		/// </summary>
		public static NativeRunPlan Plan(int count, int batchSize)
		{
			// Inside a job (a nested call) is tested before the worker count, which Unity answers on the main thread only.
			if (Mode == CoreBurstMode.Managed || JobsUtility.IsExecutingJob || !IsBurstAvailable)
			{
				Declined++;
				return NativeRunPlan.Managed;
			}
			if (Ranges(count, batchSize) <= 1 || UnityJobRunner.AlwaysInline || JobsUtility.JobWorkerCount == 0)
			{
				MainThreadRuns++;
				return NativeRunPlan.MainThread;
			}
			WorkerRuns++;
			return NativeRunPlan.Workers;
		}
	}

	/// <summary>
	/// A pinned <see cref="ComponentStore{T}"/> as a Burst job reads it: the dense components and entities and the sparse
	/// index, by address. Only valid while the <see cref="PinnedStore{T}"/> that made it is held.
	/// </summary>
	/// <typeparam name="T">A blittable component type.</typeparam>
	public unsafe struct StoreView<T> where T : unmanaged
	{
		/// <summary>The components, <see cref="Count"/> of them.</summary>
		[NativeDisableUnsafePtrRestriction] public T* Components;

		/// <summary>The entity each component belongs to.</summary>
		[NativeDisableUnsafePtrRestriction] public Entity* Entities;

		/// <summary>Entity index to position plus one; 0 means none.</summary>
		[NativeDisableUnsafePtrRestriction] public int* Sparse;

		/// <summary>Entries in <see cref="Sparse"/>.</summary>
		public int SparseLength;

		/// <summary>Components in use.</summary>
		public int Count;

		/// <summary>The component at <paramref name="index"/>, by reference.</summary>
		public ref T At(int index) => ref Components[index];

		/// <summary>The entity at <paramref name="index"/>.</summary>
		public Entity EntityAt(int index) => Entities[index];

		/// <summary>The position of <paramref name="entity"/>'s component, or -1: <see cref="StoreArrays{T}.IndexOf"/> over the pinned arrays.</summary>
		public int IndexOf(Entity entity)
		{
			if (entity.Generation == 0 || (uint)entity.Index >= (uint)SparseLength)
			{
				return -1;
			}
			int slot = Sparse[entity.Index] - 1;
			if (slot < 0 || slot >= Count)
			{
				return -1;
			}
			Entity held = Entities[slot];
			return held.Index == entity.Index && held.Generation == entity.Generation ? slot : -1;
		}

		/// <summary>True with the position of <paramref name="entity"/>'s component when it has one.</summary>
		public bool TryGetIndex(Entity entity, out int index)
		{
			index = IndexOf(entity);
			return index >= 0;
		}
	}

	/// <summary>
	/// A <see cref="ComponentStore{T}"/>'s arrays pinned in place for a native job (<see cref="View"/>), released by
	/// <see cref="Dispose"/>. No copy and no managed allocation; pin, run the job to completion, release, all in one call.
	/// </summary>
	/// <remarks>
	/// The component must be blittable in the runtime's sense, not only unmanaged: plain numbers and structs of them, no
	/// <c>bool</c> or <c>char</c> fields (byte flags instead, as every Core component already uses), or pinning refuses it.
	/// </remarks>
	/// <typeparam name="T">A blittable component type.</typeparam>
	public unsafe struct PinnedStore<T> : IDisposable where T : unmanaged
	{
		private ComponentStore<T> store;
		private int version;
		private GCHandle componentsHandle, entitiesHandle, sparseHandle;
		private byte pinned;

		/// <summary>What the job reads.</summary>
		public StoreView<T> View;

		/// <summary>Pins <paramref name="store"/>'s arrays as they are now.</summary>
		/// <param name="store">The store; nothing may add or remove its components until the pin is released.</param>
		/// <returns>The pin.</returns>
		public static PinnedStore<T> Pin(ComponentStore<T> store)
		{
			if (store == null)
			{
				throw new ArgumentNullException(nameof(store));
			}
			StoreArrays<T> arrays = store.Arrays;
			var pin = new PinnedStore<T> { store = store, version = arrays.Version, pinned = 1 };
			// A pinned handle is a slot in the runtime's handle table, not a heap object: nothing for the collector per tick.
			pin.componentsHandle = GCHandle.Alloc(arrays.Components, GCHandleType.Pinned);
			pin.entitiesHandle = GCHandle.Alloc(arrays.Entities, GCHandleType.Pinned);
			pin.sparseHandle = GCHandle.Alloc(arrays.Sparse, GCHandleType.Pinned);
			pin.View.Components = (T*)pin.componentsHandle.AddrOfPinnedObject();
			pin.View.Entities = (Entity*)pin.entitiesHandle.AddrOfPinnedObject();
			pin.View.Sparse = (int*)pin.sparseHandle.AddrOfPinnedObject();
			pin.View.SparseLength = arrays.Sparse.Length;
			pin.View.Count = arrays.Count;
			return pin;
		}

		/// <summary>
		/// Releases the pins. Throws when the store changed shape while it was pinned: a job may have read or written
		/// positions that no longer belong to the entities it thought (a broken rule, never a race to ignore).
		/// </summary>
		public void Dispose()
		{
			if (pinned == 0)
			{
				return;
			}
			pinned = 0;
			componentsHandle.Free();
			entitiesHandle.Free();
			sparseHandle.Free();
			View = default;
			if (store.StructureVersion != version)
			{
				throw new InvalidOperationException($"The {typeof(T).Name} store changed shape while a native job held it.");
			}
		}
	}

	/// <summary>
	/// A <see cref="ComponentArena"/> pinned for its whole life, so Burst jobs read table columns in place: the arena's
	/// bytes never move or grow, so one pin serves every tick, and a column's address is the base plus
	/// <see cref="Table.ColumnByteOffset{T}(int)"/>, rows <see cref="ComponentLayout{T}.Size"/> bytes apart.
	/// </summary>
	/// <remarks>
	/// Addresses are valid while the table keeps its shape (<see cref="Table.ShapeVersion"/>): take them after the tick's
	/// structural changes are applied, run the job to completion, and take them again next time. Dispose when the world
	/// goes away.
	/// </remarks>
	public sealed unsafe class PinnedArena : IDisposable
	{
		private GCHandle handle;

		/// <summary>Pins <paramref name="arena"/>'s bytes until <see cref="Dispose"/>.</summary>
		public PinnedArena(ComponentArena arena)
		{
			Arena = arena ?? throw new ArgumentNullException(nameof(arena));
			handle = GCHandle.Alloc(arena.Backing, GCHandleType.Pinned);
			Base = (byte*)handle.AddrOfPinnedObject();
		}

		/// <summary>The arena pinned.</summary>
		public ComponentArena Arena { get; }

		/// <summary>The address of the arena's first byte; null once disposed.</summary>
		public byte* Base { get; private set; }

		/// <summary><paramref name="block"/>'s <typeparamref name="T"/> column in <paramref name="table"/>: as many rows as <see cref="Table.RowsIn"/>.</summary>
		public T* Column<T>(Table table, int block) where T : unmanaged => (T*)ColumnAddress<T>(table, block);

		/// <summary><paramref name="block"/>'s entity column in <paramref name="table"/>.</summary>
		public Entity* Entities(Table table, int block) => (Entity*)EntitiesAddress(table, block);

		/// <summary><see cref="Column{T}"/> as an address, for code without pointers.</summary>
		public IntPtr ColumnAddress<T>(Table table, int block) where T : unmanaged
		{
			RequireOwn(table);
			return (IntPtr)(Base + table.ColumnByteOffset<T>(block));
		}

		/// <summary><see cref="Entities"/> as an address, for code without pointers.</summary>
		public IntPtr EntitiesAddress(Table table, int block)
		{
			RequireOwn(table);
			return (IntPtr)(Base + table.EntitiesByteOffset(block));
		}

		/// <summary>Releases the pin.</summary>
		public void Dispose()
		{
			if (Base == null)
			{
				return;
			}
			Base = null;
			handle.Free();
		}

		private void RequireOwn(Table table)
		{
			if (table == null || !ReferenceEquals(table.Arena, Arena))
			{
				throw new ArgumentException("The table is not carved from this arena.", nameof(table));
			}
			if (Base == null)
			{
				throw new ObjectDisposedException(nameof(PinnedArena));
			}
		}
	}
}
