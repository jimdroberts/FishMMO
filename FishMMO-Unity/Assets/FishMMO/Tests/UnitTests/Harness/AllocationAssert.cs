using System;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace FishMMO.UnitTests.Harness
{
	/// <summary>
	/// Asserts that a warm call allocates nothing on the managed heap, wherever the tests run.
	/// </summary>
	/// <remarks>
	/// The thread's allocation counter (<see cref="GC.GetAllocatedBytesForCurrentThread"/>) is exact outside Unity but reads a
	/// flat zero under Unity's Mono, so a test that only reads it passes there whatever the code does. A control allocation
	/// decides which measure is live: the counter when it sees the control, else Unity's own GC.Alloc recorder. Same scheme
	/// as <c>ClientFrameGarbageTests</c>, shared here so module tests can pin their hot paths the same way.
	/// </remarks>
	public static class AllocationAssert
	{
		/// <summary>Calls <paramref name="action"/> twice to warm it, then asserts further calls allocate nothing.</summary>
		/// <param name="action">The call under test.</param>
		/// <param name="what">Names the call in the failure message.</param>
		public static void Nothing(Action action, string what)
		{
			action();
			action();
			if (!CounterWorks())
			{
				NothingInUnity(action, what);
				return;
			}
			const int Calls = 1000;
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < Calls; i++)
			{
				action();
			}
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
			LogAssert.IsTrue(bytes == 0, $"{what} allocated {bytes} bytes over {Calls} calls; it must allocate none");
		}

		/// <summary>Whether the thread's allocation counter sees a control allocation.</summary>
		private static bool CounterWorks()
		{
			long before = GC.GetAllocatedBytesForCurrentThread();
			object[] control = new object[32];
			GC.KeepAlive(control);
			return GC.GetAllocatedBytesForCurrentThread() - before > 0;
		}

		/// <summary>Unity's recorder, in its own method so a runner without the test framework never compiles it.</summary>
		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void NothingInUnity(Action action, string what)
		{
			Assert.That(() => action(), UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(NUnit.Framework.Is.Not), what);
		}
	}
}
