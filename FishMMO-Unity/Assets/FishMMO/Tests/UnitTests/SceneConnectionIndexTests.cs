using System;
using System.Collections.Generic;
using FishNet.Observing;
using NUnit.Framework;
using Random = System.Random;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The per-scene connection index the server's timed observer pass reads to test an object with a SceneCondition only
	/// against the connections in its scene. It must stay an exact mirror of every connection's scene set through any
	/// sequence of joins, leaves and resets, or the pass would skip a connection that can see the object (never added) or
	/// keep testing one that cannot.
	/// </summary>
	public class SceneConnectionIndexTests
	{
		/// <summary>
		/// Stands in for a FishNet connection: equality by id, and the id can be cleared the way a reset clears ClientId.
		/// </summary>
		private sealed class Conn
		{
			public int Id;

			public Conn(int id) => Id = id;

			public override bool Equals(object obj) => obj is Conn other && Id >= 0 && other.Id == Id;

			public override int GetHashCode() => Id;

			public override string ToString() => $"Conn {Id}";
		}

		private static void AssertMirrors(SceneConnectionIndex<int, Conn> index, Dictionary<Conn, HashSet<int>> model, int sceneCount)
		{
			int connectionsInAScene = 0;
			foreach (KeyValuePair<Conn, HashSet<int>> pair in model)
			{
				if (pair.Value.Count > 0)
					connectionsInAScene++;
			}
			Assert.That(index.ConnectionCount, Is.EqualTo(connectionsInAScene), "connections in at least one scene");

			int occupiedScenes = 0;
			for (int scene = 0; scene < sceneCount; scene++)
			{
				var expected = new HashSet<Conn>(ReferenceComparer.Instance);
				foreach (KeyValuePair<Conn, HashSet<int>> pair in model)
				{
					if (pair.Value.Contains(scene))
						expected.Add(pair.Key);
				}
				if (expected.Count > 0)
					occupiedScenes++;

				IReadOnlyList<Conn> listed = index.GetConnections(scene);
				var actual = new HashSet<Conn>(ReferenceComparer.Instance);
				for (int i = 0; i < listed.Count; i++)
					Assert.That(actual.Add(listed[i]), Is.True, $"{listed[i]} listed twice under scene {scene}");

				Assert.That(actual.SetEquals(expected), Is.True, $"scene {scene} lists the connections whose scene set holds it");
				Assert.That(index.CountIn(scene), Is.EqualTo(expected.Count), $"count in scene {scene}");

				var copied = new List<Conn>();
				Assert.That(index.CopyTo(scene, copied), Is.EqualTo(expected.Count));
				Assert.That(new HashSet<Conn>(copied, ReferenceComparer.Instance).SetEquals(expected), Is.True);

				foreach (Conn conn in model.Keys)
					Assert.That(index.Contains(scene, conn), Is.EqualTo(expected.Contains(conn)), $"{conn} in scene {scene}");
			}

			Assert.That(index.SceneCount, Is.EqualTo(occupiedScenes), "scenes with a connection");
		}

		private sealed class ReferenceComparer : IEqualityComparer<Conn>
		{
			public static readonly ReferenceComparer Instance = new ReferenceComparer();
			public bool Equals(Conn x, Conn y) => ReferenceEquals(x, y);
			public int GetHashCode(Conn obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
		}

		[Test]
		public void AddRemoveContains_TrackOneScene()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			var a = new Conn(1);
			var b = new Conn(2);

			Assert.That(index.Add(7, a), Is.True);
			Assert.That(index.Add(7, a), Is.False, "a second join of the same scene is not a new entry");
			Assert.That(index.Add(7, b), Is.True);
			Assert.That(index.CountIn(7), Is.EqualTo(2));
			Assert.That(index.Contains(7, a) && index.Contains(7, b), Is.True);
			Assert.That(index.Contains(8, a), Is.False);

			Assert.That(index.Remove(7, a), Is.True);
			Assert.That(index.Remove(7, a), Is.False);
			Assert.That(index.Contains(7, a), Is.False);
			Assert.That(index.CountIn(7), Is.EqualTo(1));
			Assert.That(index.GetConnections(7)[0], Is.SameAs(b));

			Assert.That(index.Remove(7, b), Is.True);
			Assert.That(index.SceneCount, Is.EqualTo(0), "an emptied scene leaves the index");
			Assert.That(index.ConnectionCount, Is.EqualTo(0));
			Assert.That(index.GetConnections(7).Count, Is.EqualTo(0), "a scene nobody is in lists nobody");
		}

		[Test]
		public void RemoveConnection_LeavesEveryScene()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			var a = new Conn(1);
			var b = new Conn(2);
			index.Add(1, a);
			index.Add(2, a);
			index.Add(3, a);
			index.Add(2, b);

			Assert.That(index.RemoveConnection(a), Is.EqualTo(3));
			Assert.That(index.RemoveConnection(a), Is.EqualTo(0));
			Assert.That(index.Contains(1, a) || index.Contains(2, a) || index.Contains(3, a), Is.False);
			Assert.That(index.Contains(2, b), Is.True, "other connections keep their scenes");
			Assert.That(index.SceneCount, Is.EqualTo(1));
			Assert.That(index.ConnectionCount, Is.EqualTo(1));
		}

		/// <summary>
		/// A FishNet connection's ClientId is cleared while it is reset, and its equality goes with it. The index matches by
		/// reference, so the reset still removes it from every scene instead of stranding it there.
		/// </summary>
		[Test]
		public void RemoveConnection_WorksAfterTheConnectionsIdIsCleared()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			var a = new Conn(5);
			index.Add(1, a);
			index.Add(2, a);

			a.Id = -1;
			Assert.That(index.Contains(1, a), Is.True, "still found by reference");
			Assert.That(index.RemoveConnection(a), Is.EqualTo(2));
			Assert.That(index.SceneCount, Is.EqualTo(0));
			Assert.That(index.ConnectionCount, Is.EqualTo(0));
		}

		/// <summary>
		/// Two connections that compare equal (a reused id) are still two entries: one leaving cannot remove the other.
		/// </summary>
		[Test]
		public void EqualButDistinctConnections_AreSeparateEntries()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			var first = new Conn(9);
			var second = new Conn(9);
			Assert.That(index.Add(1, first), Is.True);
			Assert.That(index.Add(1, second), Is.True);

			Assert.That(index.Remove(1, first), Is.True);
			Assert.That(index.Contains(1, second), Is.True);
			Assert.That(index.Contains(1, first), Is.False);
		}

		[Test]
		public void Clear_EmptiesAndTheIndexStaysUsable()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			var a = new Conn(1);
			index.Add(1, a);
			index.Add(2, new Conn(2));
			index.Clear();

			Assert.That(index.SceneCount, Is.EqualTo(0));
			Assert.That(index.ConnectionCount, Is.EqualTo(0));
			Assert.That(index.Contains(1, a), Is.False);
			Assert.That(index.Remove(1, a), Is.False, "a cleared connection leaving later is harmless");
			Assert.That(index.RemoveConnection(a), Is.EqualTo(0));

			Assert.That(index.Add(1, a), Is.True);
			Assert.That(index.CountIn(1), Is.EqualTo(1));
		}

		[Test]
		public void NullConnection_IsIgnored()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			Assert.That(index.Add(1, null), Is.False);
			Assert.That(index.Remove(1, null), Is.False);
			Assert.That(index.Contains(1, null), Is.False);
			Assert.That(index.RemoveConnection(null), Is.EqualTo(0));
			Assert.That(index.SceneCount, Is.EqualTo(0));
		}

		/// <summary>
		/// Random joins, leaves and resets against a plain per-connection scene set (what SceneCondition reads): after every
		/// step each scene lists exactly the connections whose set holds it, with nothing listed twice. The swap-remove
		/// bookkeeping is where this would break.
		/// </summary>
		[TestCase(1)]
		[TestCase(2)]
		[TestCase(3)]
		public void RandomChurn_MirrorsEveryConnectionsSceneSet(int seed)
		{
			const int sceneCount = 6;
			const int connectionCount = 40;
			var random = new Random(seed);
			var index = new SceneConnectionIndex<int, Conn>();
			var model = new Dictionary<Conn, HashSet<int>>(ReferenceComparer.Instance);
			var conns = new List<Conn>();
			for (int i = 0; i < connectionCount; i++)
			{
				var conn = new Conn(i);
				conns.Add(conn);
				model.Add(conn, new HashSet<int>());
			}

			for (int step = 0; step < 3000; step++)
			{
				Conn conn = conns[random.Next(conns.Count)];
				int scene = random.Next(sceneCount);
				int action = random.Next(10);
				if (action < 5)
				{
					Assert.That(index.Add(scene, conn), Is.EqualTo(model[conn].Add(scene)));
				}
				else if (action < 9)
				{
					Assert.That(index.Remove(scene, conn), Is.EqualTo(model[conn].Remove(scene)));
				}
				else
				{
					Assert.That(index.RemoveConnection(conn), Is.EqualTo(model[conn].Count));
					model[conn].Clear();
				}

				if (step % 50 == 0)
					AssertMirrors(index, model, sceneCount);
			}

			AssertMirrors(index, model, sceneCount);
		}

		/// <summary>
		/// The timed observer pass reads the index every ticked frame, and scenes are joined and left all session long:
		/// once its pools have grown, neither reading nor churn allocates.
		/// </summary>
		[Test]
		public void SteadyState_DoesNotAllocate()
		{
			var index = new SceneConnectionIndex<int, Conn>();
			var conns = new List<Conn>();
			for (int i = 0; i < 64; i++)
				conns.Add(new Conn(i));
			var copy = new List<Conn>(64);

			void Churn()
			{
				for (int i = 0; i < conns.Count; i++)
					index.Add(i % 4, conns[i]);
				for (int i = 0; i < conns.Count; i += 2)
					index.Add(4, conns[i]);
				for (int scene = 0; scene < 5; scene++)
				{
					copy.Clear();
					index.CopyTo(scene, copy);
					IReadOnlyList<Conn> listed = index.GetConnections(scene);
					for (int i = 0; i < listed.Count; i++)
						index.Contains(scene, listed[i]);
				}
				for (int i = 0; i < conns.Count; i += 3)
					index.Remove(i % 4, conns[i]);
				for (int i = 0; i < conns.Count; i++)
					index.RemoveConnection(conns[i]);
			}

			// Warm up past the runtime's own first-call work, which is not the index's.
			for (int i = 0; i < 50; i++)
				Churn();
			const int rounds = 1000;
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < rounds; i++)
				Churn();
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

			/* Any allocation inside a round would cost at least one object per round. A runtime can still spend a
			 * few bytes once inside the window (on-stack replacement of this loop), which is not the index's. */
			Assert.That(bytes, Is.LessThan(rounds), "bytes allocated by steady-state churn");
		}
	}
}
