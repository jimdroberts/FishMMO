using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// One loaded scene copy as the tick's work sees it: what belongs to that copy alone, and the queue of what its work
	/// leaves for the main thread (<see cref="Outbox"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Players in one copy never meet those in another, so the copies' work can run side by side as long as nothing it
	/// writes is shared between them. Anything that lived in a static because "one thing runs at a time" belongs in a
	/// part (<see cref="Part{T}"/>) when it must last between calls, or in <see cref="CopyScratch{T}"/> when it is only
	/// scratch for the call under way.
	/// </para>
	/// <para>
	/// Copies are made and forgotten on the main thread. During a <see cref="CopyPass"/> each copy is worked by one thread,
	/// and <see cref="Current"/> names it there.
	/// </para>
	/// </remarks>
	public sealed class SceneCopy
	{
		private static readonly Dictionary<SceneHandle, SceneCopy> byHandle =
			new Dictionary<SceneHandle, SceneCopy>(FishMMO.Core.KeyComparers.For<SceneHandle>());
		private static int made;
		private static bool listening;
		private static int kinds;

		/// <summary>The copy whose work runs on this thread now.</summary>
		[ThreadStatic] private static SceneCopy current;

		private object[] parts = Array.Empty<object>();

		private SceneCopy(Scene scene)
		{
			Scene = scene;
			Handle = scene.handle;
			Physics = scene.GetPhysicsScene();
			Number = made++;
			Outbox = new CopyOutbox();
		}

		public Scene Scene { get; }
		public SceneHandle Handle { get; }
		public PhysicsScene Physics { get; }

		/// <summary>Rises with each copy made: the order the copies' outboxes are emptied in.</summary>
		public int Number { get; }

		/// <summary>What this copy's work leaves for the main thread.</summary>
		public CopyOutbox Outbox { get; }

		/// <summary>Copies known now.</summary>
		public static int Count => byHandle.Count;

		/// <summary>
		/// The copy whose work a <see cref="CopyPass"/> is running on this thread; null outside a pass, where work runs on the
		/// main thread one thing after another. Costs a thread-static read: take it once at the top of an operation.
		/// </summary>
		public static SceneCopy Current => current;

		/// <summary>The copy of a loaded scene, made on first use. Main thread only.</summary>
		public static SceneCopy For(Scene scene)
		{
			if (byHandle.TryGetValue(scene.handle, out SceneCopy copy))
			{
				return copy;
			}
			if (!scene.IsValid())
			{
				throw new ArgumentException("The scene is not loaded.", nameof(scene));
			}
			if (!listening)
			{
				listening = true;
				SceneManager.sceneUnloaded += Forget;
			}
			return byHandle[scene.handle] = new SceneCopy(scene);
		}

		/// <summary>The copy of a scene, when one has been made. Safe during a pass: copies are not made or forgotten then.</summary>
		public static bool TryGet(SceneHandle handle, out SceneCopy copy) => byHandle.TryGetValue(handle, out copy);

		/// <summary>Forgets a scene's copy, with everything it held.</summary>
		internal static void Forget(Scene scene)
		{
			if (byHandle.TryGetValue(scene.handle, out SceneCopy copy))
			{
				byHandle.Remove(scene.handle);
				copy.DropParts();
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		internal static void ForgetAll()
		{
			foreach (SceneCopy copy in byHandle.Values)
			{
				copy.DropParts();
			}
			byHandle.Clear();
			made = 0;
			current = null;
		}

		private void DropParts()
		{
			for (int i = 0; i < parts.Length; i++)
			{
				try
				{
					(parts[i] as IDisposable)?.Dispose();
				}
				catch (Exception ex)
				{
					Debug.LogException(ex);
				}
			}
			parts = Array.Empty<object>();
		}

		/// <summary>
		/// This copy's own <typeparamref name="T"/>, made on first use and kept until the copy unloads (disposed then, when it
		/// is disposable). Touched only by the thread working this copy, or by the main thread outside a pass.
		/// </summary>
		public T Part<T>() where T : class, new()
		{
			int kind = Kind<T>.Index;
			if (kind >= parts.Length)
			{
				Array.Resize(ref parts, Math.Max(kind + 1, kinds));
			}
			return (T)(parts[kind] ??= new T());
		}

		private static class Kind<T>
		{
			public static readonly int Index = Interlocked.Increment(ref kinds) - 1;
		}

		/// <summary>Names this copy as the one worked on this thread until the scope is disposed.</summary>
		internal Scope Enter() => new Scope(this);

		internal readonly struct Scope : IDisposable
		{
			private readonly SceneCopy previous;

			public Scope(SceneCopy copy)
			{
				previous = current;
				current = copy;
			}

			public void Dispose() => current = previous;
		}
	}

	/// <summary>
	/// Scratch for the call under way, one per thread: what a static buffer was while only the main thread ran the work.
	/// </summary>
	/// <remarks>
	/// A thread-static read under IL2CPP costs more than a static one, so take the scratch once at the top of an operation and
	/// pass it down; never read it inside a loop. Nothing may be kept in it after the operation returns, and an operation that
	/// can run inside itself (a hit that casts) needs its own rented scratch, not this.
	/// </remarks>
	public static class CopyScratch<T> where T : class, new()
	{
		[ThreadStatic] private static T value;

		public static T Value => value ??= new T();
	}
}
