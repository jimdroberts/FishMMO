using System.Collections.Generic;
using KinematicCharacterController;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace FishMMO.Collision
{
	/// <summary>
	/// A scene copy's worlds as the compiled motor step reads them (<see cref="MotorKernel"/>): the worlds of this tick, and
	/// every body's id and rigidbody flags as <see cref="UnityPhysicsMotorCollision"/> hands them to the motor, outside the
	/// managed heap. Written on the main thread before the step (<see cref="SceneMotorWorlds.RefreshKernel"/>), only read by it.
	/// </summary>
	internal unsafe struct KernelWorlds
	{
		public MotorWorldsData Worlds;
		/// <summary>The asset world's body keys (<see cref="SceneAssetCollisionWorld.Keys"/>).</summary>
		public int* AssetKeys;
		public int AssetCount, AssetCapacity;
		/// <summary>The copy's settled and moving bodies' slots and flags (<see cref="SceneCopyCollisionWorld.SettledSlots"/> and the rest).</summary>
		public int* SettledSlots;
		public MotorBodyFlags* SettledFlags;
		public int SettledCount, SettledCapacity;
		public int* MovingSlots;
		public MotorBodyFlags* MovingFlags;
		public int MovingCount, MovingCapacity;
		/// <summary>The versions the near bodies are checked against (<see cref="MotorRegion"/>), as the managed queries pass them.</summary>
		public int AssetVersion, CopyVersion;
		/// <summary>
		/// 1 when every body's id leads back to that same body (the asset's key to its index, the copy's slot to its world and
		/// index), so a body the step found is the one a penetration query by its id asks; 0 keeps every motor of the copy managed.
		/// </summary>
		public int Valid;

		/// <summary>The id <see cref="UnityPhysicsMotorCollision"/> gives a body of <paramref name="world"/>, with its flags; 0 for none.</summary>
		public ulong BodyOf(int world, int body, out MotorBodyFlags flags)
		{
			flags = MotorBodyFlags.None;
			if (world == 0)
			{
				return body >= 0 && body < AssetCount ? MotorBodyIds.Asset(AssetKeys[body]) : 0UL;
			}
			int count = world == 1 ? SettledCount : MovingCount;
			if (body < 0 || body >= count)
			{
				return 0UL;
			}
			flags = world == 1 ? SettledFlags[body] : MovingFlags[body];
			return MotorBodyIds.Copy(world == 1 ? SettledSlots[body] : MovingSlots[body]);
		}
	}

	/// <summary>
	/// The ids <see cref="UnityPhysicsMotorCollision"/> gives the bodies of its worlds: the asset world's by key, the copy's by
	/// slot, tagged in the top bits so the two never meet. Constants only, so compiled code may use them.
	/// </summary>
	internal static class MotorBodyIds
	{
		public const ulong AssetTag = 1UL << 62;
		public const ulong CopyTag = 2UL << 62;
		public const ulong TagMask = 3UL << 62;

		public static ulong Asset(int key) => AssetTag | (uint)(key + 1);

		public static ulong Copy(int slot) => CopyTag | (uint)(slot + 1);
	}

	public sealed partial class SceneMotorWorlds
	{
		private unsafe KernelWorlds* kernel;
		private int kernelDataVersion = int.MinValue, kernelAssetVersion = int.MinValue, kernelWorldsVersion = int.MinValue;
		private long kernelSettledBuilds = long.MinValue;
		private bool assetValid, settledValid, movingValid;

		/// <summary>The worlds for the compiled motor step, or null before <see cref="RefreshKernel"/>.</summary>
		internal unsafe KernelWorlds* Kernel => kernel;

		/// <summary>
		/// Brings <see cref="Kernel"/> up to date with this tick's worlds (main thread, after <see cref="Current"/>). Copies only
		/// what changed: the asset's ids when it was built again, the settled bodies' when that world was, the moving bodies'
		/// when that one was; so the copies' motors prepared after the first find it as it is and nothing is written while
		/// another's step reads it.
		/// </summary>
		internal unsafe void RefreshKernel()
		{
			if (kernel == null)
			{
				kernel = (KernelWorlds*)UnsafeUtility.Malloc(sizeof(KernelWorlds), 16, Allocator.Persistent);
				UnsafeUtility.MemClear(kernel, sizeof(KernelWorlds));
			}
			if (kernelDataVersion != dataVersion)
			{
				kernelDataVersion = dataVersion;
				kernel->Worlds = data;
			}
			if (kernelAssetVersion != Asset.Version)
			{
				kernelAssetVersion = Asset.Version;
				List<int> keys = Asset.Keys;
				Grow(ref kernel->AssetKeys, ref kernel->AssetCapacity, keys.Count);
				assetValid = true;
				for (int i = 0; i < keys.Count; ++i)
				{
					int key = keys[i];
					kernel->AssetKeys[i] = key;
					assetValid &= key >= 0 && key < int.MaxValue && Asset.TryIndexOf(key, out int index) && index == i;
				}
				kernel->AssetCount = keys.Count;
				kernel->AssetVersion = Asset.Version;
			}
			if (kernelSettledBuilds != Copy.SettledBuilds)
			{
				kernelSettledBuilds = Copy.SettledBuilds;
				settledValid = Mirror(Copy.SettledSlots, Copy.SettledFlags, 1, ref kernel->SettledSlots, ref kernel->SettledFlags,
					ref kernel->SettledCount, ref kernel->SettledCapacity);
			}
			if (kernelWorldsVersion != Copy.WorldsVersion)
			{
				kernelWorldsVersion = Copy.WorldsVersion;
				movingValid = Mirror(Copy.MovingSlots, Copy.MovingFlags, 2, ref kernel->MovingSlots, ref kernel->MovingFlags,
					ref kernel->MovingCount, ref kernel->MovingCapacity);
				kernel->CopyVersion = Copy.WorldsVersion;
			}
			kernel->Valid = assetValid && settledValid && movingValid && Copy.Built ? 1 : 0;
		}

		/// <summary>One of the copy's body lists into <paramref name="slots"/> and <paramref name="flags"/>; true when each slot locates its own body.</summary>
		private unsafe bool Mirror(List<int> source, List<MotorBodyFlags> sourceFlags, int world, ref int* slots, ref MotorBodyFlags* flags,
			ref int count, ref int capacity)
		{
			int needed = source.Count;
			if (capacity < needed)
			{
				int grown = System.Math.Max(needed, System.Math.Max(16, capacity * 2));
				Free(ref slots);
				FreeFlags(ref flags);
				slots = (int*)UnsafeUtility.Malloc(sizeof(int) * grown, 4, Allocator.Persistent);
				flags = (MotorBodyFlags*)UnsafeUtility.Malloc(sizeof(MotorBodyFlags) * grown, 4, Allocator.Persistent);
				capacity = grown;
			}
			bool valid = sourceFlags.Count == needed;
			for (int i = 0; i < needed; ++i)
			{
				int slot = source[i];
				slots[i] = slot;
				flags[i] = i < sourceFlags.Count ? sourceFlags[i] : MotorBodyFlags.None;
				valid &= slot >= 0 && slot < int.MaxValue && Copy.TryLocateSlot(slot, out int foundWorld, out int index) && foundWorld == world && index == i;
			}
			count = needed;
			return valid;
		}

		private static unsafe void Grow(ref int* buffer, ref int capacity, int needed)
		{
			if (capacity >= needed)
			{
				return;
			}
			int grown = System.Math.Max(needed, System.Math.Max(16, capacity * 2));
			Free(ref buffer);
			buffer = (int*)UnsafeUtility.Malloc(sizeof(int) * grown, 4, Allocator.Persistent);
			capacity = grown;
		}

		private static unsafe void Free(ref int* buffer)
		{
			if (buffer != null)
			{
				UnsafeUtility.Free(buffer, Allocator.Persistent);
				buffer = null;
			}
		}

		private static unsafe void FreeFlags(ref MotorBodyFlags* buffer)
		{
			if (buffer != null)
			{
				UnsafeUtility.Free(buffer, Allocator.Persistent);
				buffer = null;
			}
		}

		/// <summary>Frees <see cref="Kernel"/> (the copy is going; main thread, no step running).</summary>
		internal unsafe void DisposeKernel()
		{
			if (kernel == null)
			{
				return;
			}
			Free(ref kernel->AssetKeys);
			Free(ref kernel->SettledSlots);
			FreeFlags(ref kernel->SettledFlags);
			Free(ref kernel->MovingSlots);
			FreeFlags(ref kernel->MovingFlags);
			UnsafeUtility.Free(kernel, Allocator.Persistent);
			kernel = null;
			kernelDataVersion = kernelAssetVersion = kernelWorldsVersion = int.MinValue;
			kernelSettledBuilds = long.MinValue;
		}

		~SceneMotorWorlds()
		{
			DisposeKernel();
		}
	}
}
