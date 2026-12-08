using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FishMMO.UnitTests
{
	/// <summary>The per-copy state, outbox and pass that let scene copies' work run side by side.</summary>
	public class SceneCopyTests
	{
		private readonly List<Scene> scenes = new List<Scene>();

		private sealed class Counter : IDisposable
		{
			public int Value;
			public bool Disposed;
			public void Dispose() => Disposed = true;
		}

		private List<SceneCopy> Copies(int howMany)
		{
			var copies = new List<SceneCopy>();
			for (int i = 0; i < howMany; i++)
			{
				Scene scene = EditorSceneManager.NewPreviewScene();
				scenes.Add(scene);
				copies.Add(SceneCopy.For(scene));
			}
			return copies;
		}

		[TearDown]
		public void Close()
		{
			foreach (Scene scene in scenes)
			{
				SceneCopy.Forget(scene);
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
		}

		[Test]
		public void ACopyIsMadeOnceAndKeepsItsOwnParts()
		{
			List<SceneCopy> copies = Copies(2);
			Assert.AreSame(copies[0], SceneCopy.For(scenes[0]));
			Counter first = copies[0].Part<Counter>();
			first.Value = 5;
			Assert.AreSame(first, copies[0].Part<Counter>());
			Assert.AreEqual(0, copies[1].Part<Counter>().Value);
			SceneCopy.Forget(scenes[0]);
			Assert.IsTrue(first.Disposed);
			Assert.IsFalse(SceneCopy.TryGet(scenes[0].handle, out _));
		}

		[Test]
		public void OutsideAPassAPostRunsAtOnce()
		{
			var ran = new List<int>();
			CopyOutbox.Post(state => state.Add(1), ran);
			Assert.AreEqual(new[] { 1 }, ran);
		}

		[Test]
		public void PostsRunAfterThePassInCopyOrderWhateverOrderTheCopiesRan([Values] CopyPassMode mode)
		{
			List<SceneCopy> copies = Copies(6);
			var reversed = new List<SceneCopy>(copies);
			reversed.Reverse();
			var ran = new List<string>();
			int working = 0;
			int main = Thread.CurrentThread.ManagedThreadId;
			CopyPass.Run(reversed, copy =>
			{
				Assert.AreSame(copy, SceneCopy.Current);
				Interlocked.Increment(ref working);
				for (int i = 0; i < 3; i++)
				{
					CopyOutbox.Post(state =>
					{
						Assert.AreEqual(main, Thread.CurrentThread.ManagedThreadId);
						Assert.IsNull(SceneCopy.Current);
						ran.Add(state);
					}, copies.IndexOf(copy) + "." + i);
				}
				Interlocked.Decrement(ref working);
			}, mode);
			Assert.AreEqual(0, working);
			var expected = new List<string>();
			for (int c = 0; c < 6; c++)
			{
				for (int i = 0; i < 3; i++)
				{
					expected.Add(c + "." + i);
				}
			}
			Assert.AreEqual(expected, ran);
		}

		[Test]
		public void AFaultInOneCopyCostsTheOthersNothing([Values] CopyPassMode mode)
		{
			List<SceneCopy> copies = Copies(3);
			var ran = new List<int>();
			LogAssert.Expect(LogType.Exception, new Regex("copy one"));
			CopyPass.Run(copies, copy =>
			{
				int index = copies.IndexOf(copy);
				CopyOutbox.Post(ran.Add, index);
				if (index == 1)
				{
					throw new InvalidOperationException("copy one");
				}
			}, mode);
			Assert.AreEqual(new[] { 0, 1, 2 }, ran);
		}

		[Test]
		public void AFaultInOnePostCostsTheOthersNothing()
		{
			List<SceneCopy> copies = Copies(1);
			var ran = new List<int>();
			LogAssert.Expect(LogType.Exception, new Regex("post two"));
			CopyPass.Run(copies, copy =>
			{
				CopyOutbox.Post(ran.Add, 1);
				CopyOutbox.Post<int>(_ => throw new InvalidOperationException("post two"), 2);
				CopyOutbox.Post(ran.Add, 3);
			}, CopyPassMode.Main);
			Assert.AreEqual(new[] { 1, 3 }, ran);
			Assert.AreEqual(0, copies[0].Outbox.Count);
		}
	}
}
