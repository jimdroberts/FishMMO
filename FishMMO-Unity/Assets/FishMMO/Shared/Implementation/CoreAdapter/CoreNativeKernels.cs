using System;
using System.Collections.Generic;
using FishMMO.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Which Core systems have a native (Burst) kernel on this engine, and attaching them (<see cref="GameSystem.Native"/>)
	/// to a world's systems once its modules are installed (<see cref="CoreWorldHost"/>).
	/// </summary>
	/// <remarks>
	/// A kernel only runs when its system asks for it (<see cref="GameSystem.TryRunNative"/>); attaching one to a system that
	/// never asks changes nothing. Registered at start-up, not per tick: the list is read once per world.
	/// </remarks>
	public static class CoreNativeKernels
	{
		private static readonly List<(Type System, Func<INativeKernel> Create)> kernels = new List<(Type System, Func<INativeKernel> Create)>
		{
			(typeof(VitalsStageSystem), () => new NativeVitalsStageKernel()),
		};

		/// <summary>Registers a native kernel for systems of type <typeparamref name="TSystem"/>; one made per system attached.</summary>
		/// <typeparam name="TSystem">The system type (exactly; not its subclasses).</typeparam>
		/// <param name="create">Makes a kernel.</param>
		public static void Register<TSystem>(Func<INativeKernel> create) where TSystem : GameSystem
		{
			if (create == null)
			{
				throw new ArgumentNullException(nameof(create));
			}
			lock (kernels)
			{
				for (int i = 0; i < kernels.Count; i++)
				{
					if (kernels[i].System == typeof(TSystem))
					{
						kernels[i] = (typeof(TSystem), create);
						return;
					}
				}
				kernels.Add((typeof(TSystem), create));
			}
		}

		/// <summary>Gives every system of <paramref name="scheduler"/> that has a registered kernel and none yet its own.</summary>
		/// <param name="scheduler">A world's systems.</param>
		/// <returns>How many kernels were attached.</returns>
		public static int Attach(SystemScheduler scheduler)
		{
			if (scheduler == null)
			{
				return 0;
			}
			int attached = 0;
			lock (kernels)
			{
				IReadOnlyList<GameSystem> systems = scheduler.Systems;
				for (int s = 0; s < systems.Count; s++)
				{
					GameSystem system = systems[s];
					if (system.Native != null)
					{
						continue;
					}
					Type type = system.GetType();
					for (int k = 0; k < kernels.Count; k++)
					{
						if (kernels[k].System == type)
						{
							system.Native = kernels[k].Create();
							attached++;
							break;
						}
					}
				}
			}
			return attached;
		}
	}
}
