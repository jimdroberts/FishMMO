using System;
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// Reusable objects for operations that can run inside themselves: a stack of spares for each thread.
	/// </summary>
	/// <remarks>
	/// <para>
	/// An effect's chain can start another (a hit that casts, a condition that runs a selection of its own), so one buffer for
	/// each thread is not enough: the inner run would overwrite the outer's, and the outer would go on with the wrong
	/// targets. Each run takes a spare, or makes one when there is none, and puts it back when it ends, so nested runs never
	/// share. Nothing is shared between threads, so two scene copies can use one asset at the same time.
	/// </para>
	/// <para>
	/// Take <see cref="Here"/> once at the top of the operation, and give the spare back to that same stack in a
	/// <c>finally</c>, emptied of whatever it referred to. A thread-static read costs more than a static one.
	/// </para>
	/// </remarks>
	/// <typeparam name="T">What is reused.</typeparam>
	public static class ThreadSpares<T> where T : class
	{
		[ThreadStatic] private static Stack<T> spares;

		/// <summary>The calling thread's spares.</summary>
		public static Stack<T> Here => spares ??= new Stack<T>();
	}
}
