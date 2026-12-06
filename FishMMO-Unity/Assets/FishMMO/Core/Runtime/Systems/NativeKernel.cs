namespace FishMMO.Core
{
	/// <summary>
	/// A native version of one system's loop (<see cref="GameSystem.Native"/>): the same rules over the same stores, run by
	/// the engine (a Burst job over the pinned arrays, <see cref="StoreArrays{T}"/>) instead of the system's managed ranges.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Core never runs native code; an engine adapter attaches a kernel to a system it knows, and the system asks it first
	/// (<see cref="GameSystem.TryRunNative"/>). A kernel must leave the world exactly as the system's own loop would: it
	/// calls the same pure Core rules per entity, and only its counters may be summed differently.
	/// </para>
	/// <para>
	/// A kernel declines (returns false) whenever it cannot run natively right now: no native compiler on this platform, a
	/// call from inside a job, or a switch that turns it off. The system then runs its own loop, so declining is always
	/// safe. A kernel that accepts finishes all of the tick's work before it returns.
	/// </para>
	/// </remarks>
	public interface INativeKernel
	{
		/// <summary>Does <paramref name="system"/>'s work for this tick natively; false (having changed nothing) to decline.</summary>
		/// <param name="system">The system the kernel is attached to.</param>
		/// <param name="world">The world it runs in.</param>
		/// <param name="tick">The tick.</param>
		/// <returns>True when the tick's work is done.</returns>
		bool TryRun(GameSystem system, World world, in TickContext tick);
	}
}
