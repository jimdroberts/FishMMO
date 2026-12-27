using System;
using FishMMO.Core;
using Unity.Collections;

namespace FishMMO.Shared
{
	/// <summary>
	/// Every server character's hit-pose state as rows of plain data in native arrays: its twin (<see cref="HitPoseTwin"/>),
	/// the twin's per-input numbers (<see cref="HitPoseLanes"/>), and its ring of recorded poses (a <see cref="HitPoseRing"/>
	/// header beside a tick and a key per entry). One slot per tracker (<see cref="CharacterHitboxTracker"/>), rented when it
	/// binds and given back when its character stops.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why native arrays.</b> The recording pass steps every twin on the job workers, and a compiled (Burst) job reads
	/// only native memory. The rows are the same shape a Core table holds (a fixed row per entity, a column per field), kept
	/// here because Core's arena is a managed array that a job could only reach through unsafe pinning, which neither Core
	/// nor Shared allow.
	/// </para>
	/// <para>
	/// <b>Who touches them when.</b> The main thread rents, sizes, configures, acts out and reads; the recording pass's
	/// step job (<see cref="HitPoseBatch"/>) writes the rows of the slots it was handed. Every main-thread way in first
	/// finishes that job (<see cref="HitPoseBatch.Complete"/>), so a row is never read half stepped and the arrays never
	/// grow under a running job.
	/// </para>
	/// <para>
	/// <b>Memory.</b> About 1.4 kB a slot at the default window (15 ticks): the twin ~200 bytes, its lanes 380, the ring
	/// 52 bytes an entry. Arrays double when full; a slot given back is reused.
	/// </para>
	/// </remarks>
	public static class HitPoseRows
	{
		/// <summary>Each slot's twin.</summary>
		public static NativeArray<HitPoseTwin> Twins;

		/// <summary>Each slot's lanes, <see cref="HitPoseLanes.Stride"/> floats a slot.</summary>
		public static NativeArray<float> Lanes;

		/// <summary>Each slot's ring header.</summary>
		public static NativeArray<HitPoseRing> Rings;

		/// <summary>Each slot's ring ticks, <see cref="RingStride"/> a slot.</summary>
		public static NativeArray<uint> RingTicks;

		/// <summary>Each slot's ring keys, <see cref="RingStride"/> a slot.</summary>
		public static NativeArray<HitPoseKey> RingKeys;

		/// <summary>Ring entries set aside per slot: the longest ring asked for so far (a 500 ms window at 30 Hz is 15).</summary>
		public static int RingStride { get; private set; } = 16;

		/// <summary>Slots the arrays have room for.</summary>
		public static int Capacity => Twins.IsCreated ? Twins.Length : 0;

		/// <summary>Slots rented now.</summary>
		public static int InUse => highWater - freeCount;

		private static int highWater;
		private static int[] free = new int[64];
		private static int freeCount;

		/// <summary>Rents a slot, its twin as a new model starts and its ring unsized. Main thread.</summary>
		public static int Rent()
		{
			HitPoseBatch.Complete();
			int slot;
			if (freeCount > 0)
			{
				slot = free[--freeCount];
			}
			else
			{
				EnsureCapacity(highWater + 1);
				slot = highWater++;
			}
			Twins[slot] = HitPoseTwin.Initial;
			int lane = slot * HitPoseLanes.Stride;
			for (int i = 0; i < HitPoseLanes.Stride; i++)
			{
				Lanes[lane + i] = 0f;
			}
			Rings[slot] = default;
			return slot;
		}

		/// <summary>Gives a slot back; the next <see cref="Rent"/> may hand it to another character. Main thread.</summary>
		public static void Release(int slot)
		{
			if (slot < 0 || slot >= highWater)
			{
				return;
			}
			HitPoseBatch.Complete();
			Rings[slot] = default;
			if (freeCount == free.Length)
			{
				Array.Resize(ref free, free.Length * 2);
			}
			free[freeCount++] = slot;
		}

		/// <summary>
		/// Sizes <paramref name="slot"/>'s ring for <paramref name="capacity"/> entries (at least two) and empties it,
		/// widening every slot's ring space first when it is longer than any before. Main thread.
		/// </summary>
		public static void SizeRing(int slot, int capacity)
		{
			HitPoseBatch.Complete();
			int length = HitPoseRingRules.CapacityFor(capacity);
			if (length > RingStride)
			{
				Restride(length);
			}
			HitPoseRing ring = Rings[slot];
			HitPoseRingRules.Size(ref ring, length);
			Rings[slot] = ring;
		}

		/// <summary>The lanes of <paramref name="slot"/>, to step its twin.</summary>
		public static HitPoseNativeLanes LanesOf(int slot) => new HitPoseNativeLanes { Values = Lanes, Base = slot * HitPoseLanes.Stride };

		/// <summary>The ticks of <paramref name="slot"/>'s ring, for <see cref="HitPoseRingRules.TryResolve"/>.</summary>
		public static RingTicksOf TicksOf(int slot) => new RingTicksOf { Ticks = RingTicks, Base = slot * RingStride };

		/// <summary>One slot's ring ticks inside <see cref="RingTicks"/>.</summary>
		public struct RingTicksOf : IHitPoseRingTicks
		{
			/// <summary>Every slot's ring ticks.</summary>
			public NativeArray<uint> Ticks;

			/// <summary>Where this slot's start.</summary>
			public int Base;

			/// <inheritdoc />
			public uint TickAt(int index) => Ticks[Base + index];
		}

		/// <summary>Configures <paramref name="slot"/>'s twin from <paramref name="set"/> (<see cref="HitPoseTwinRules.Configure"/>); true when usable.</summary>
		/// <param name="size">How big the body stands beside the baked one: a taller one's strides cover more ground (<see cref="CharacterBody"/>).</param>
		public static bool Configure(int slot, HitboxTrackSet set, float size = 1f)
		{
			HitPoseBatch.Complete();
			HitPoseTwin twin = Twins[slot];
			HitPoseNativeLanes lanes = LanesOf(slot);
			HitPoseTwinRules.Configure(ref twin, ref lanes, set);
			twin.WalkSpeed *= size;
			twin.RunSpeed *= size;
			twin.CrouchWalkSpeed *= size;
			Twins[slot] = twin;
			return twin.Configured != 0;
		}

		/// <summary>Stands <paramref name="slot"/>'s twin at rest, forgets its observed motion and empties its ring.</summary>
		public static void Reset(int slot)
		{
			HitPoseBatch.Complete();
			HitPoseTwin twin = Twins[slot];
			HitPoseNativeLanes lanes = LanesOf(slot);
			HitPoseTwinRules.Reset(ref twin, ref lanes);
			HitPoseTwinRules.ForgetMotion(ref twin);
			Twins[slot] = twin;
			HitPoseRing ring = Rings[slot];
			HitPoseRingRules.Clear(ref ring);
			Rings[slot] = ring;
		}

		/// <summary>Applies an acted-out cast to <paramref name="slot"/>'s twin (<see cref="HitPoseTwinRules.Act"/>).</summary>
		public static void Act(int slot, HitPoseAction action)
		{
			HitPoseBatch.Complete();
			HitPoseTwin twin = Twins[slot];
			HitPoseNativeLanes lanes = LanesOf(slot);
			HitPoseTwinRules.Act(ref twin, ref lanes, action);
			Twins[slot] = twin;
		}

		/// <summary>Makes room for <paramref name="slots"/> slots, keeping every row.</summary>
		private static void EnsureCapacity(int slots)
		{
			if (Twins.IsCreated && Twins.Length >= slots)
			{
				return;
			}
			int size = Twins.IsCreated ? Twins.Length : 256;
			while (size < slots)
			{
				size *= 2;
			}
			Grow(ref Twins, size, 1);
			Grow(ref Lanes, size, HitPoseLanes.Stride);
			Grow(ref Rings, size, 1);
			Grow(ref RingTicks, size, RingStride);
			Grow(ref RingKeys, size, RingStride);
		}

		private static void Grow<T>(ref NativeArray<T> array, int slots, int stride) where T : struct
		{
			var grown = new NativeArray<T>(slots * stride, Allocator.Persistent, NativeArrayOptions.ClearMemory);
			if (array.IsCreated)
			{
				NativeArray<T>.Copy(array, grown, array.Length);
				array.Dispose();
			}
			array = grown;
		}

		/// <summary>Widens every slot's ring space to <paramref name="stride"/> entries, moving each ring's entries along.</summary>
		private static void Restride(int stride)
		{
			int slots = Capacity;
			int old = RingStride;
			RingStride = stride;
			if (slots == 0)
			{
				return;
			}
			var ticks = new NativeArray<uint>(slots * stride, Allocator.Persistent, NativeArrayOptions.ClearMemory);
			var keys = new NativeArray<HitPoseKey>(slots * stride, Allocator.Persistent, NativeArrayOptions.ClearMemory);
			for (int slot = 0; slot < highWater; slot++)
			{
				NativeArray<uint>.Copy(RingTicks, slot * old, ticks, slot * stride, old);
				NativeArray<HitPoseKey>.Copy(RingKeys, slot * old, keys, slot * stride, old);
			}
			RingTicks.Dispose();
			RingKeys.Dispose();
			RingTicks = ticks;
			RingKeys = keys;
		}
	}
}
