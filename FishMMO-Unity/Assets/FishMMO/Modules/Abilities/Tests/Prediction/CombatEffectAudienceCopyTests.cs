using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Shared;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Combat messages through a scene copy's outbox: sent at once outside a pass; during one they wait, and then go to whom they
	/// would have gone to at the moment they were asked for, in the order they were asked for.
	/// </summary>
	/// <remarks>The network itself is left out: there is no running server in edit mode, so what is watched is the last call before it.</remarks>
	[TestFixture]
	public class CombatEffectAudienceCopyTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
		private const BindingFlags HiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;

		private static readonly MethodInfo Of = typeof(CombatEffectAudience).GetMethod("Of", HiddenStatic);
		private static readonly MethodInfo Send = typeof(CombatEffectAudience).GetMethod("SendToObservers", HiddenStatic).MakeGenericMethod(typeof(AbilityObjectDestroyedBroadcast));

		private readonly List<Scene> scenes = new List<Scene>();
		private readonly List<NetworkObject> casters = new List<NetworkObject>();
		private readonly List<string> sent = new List<string>();
		private float rangeWas;

		[SetUp]
		public void SetUp()
		{
			Assert.IsNotNull(Of);
			for (int c = 0; c < 2; c++)
			{
				scenes.Add(EditorSceneManager.NewPreviewScene());
				SceneCopy.For(scenes[c]);
				NetworkObject caster = InCopy(c, Vector3.zero);
				var owner = new NetworkConnection { ClientId = c * 10 };
				typeof(NetworkObject).GetField("_owner", Hidden).SetValue(caster, owner);
				caster.Observers.Add(owner);
				for (int i = 1; i < 5; i++)
				{
					var viewer = new NetworkConnection { ClientId = c * 10 + i };
					typeof(NetworkConnection).GetProperty("FirstObject").SetValue(viewer, InCopy(c, new Vector3(i * 10f, 0f, 0f)));
					caster.Observers.Add(viewer);
				}
				casters.Add(caster);
			}
			sent.Clear();
			rangeWas = ObserverStreamingPolicy.CombatEffectRange;
			ObserverStreamingPolicy.CombatEffectRange = 25f;
			CombatEffectAudience.SentInstead = (recipients, message) =>
				sent.Add($"{((AbilityObjectDestroyedBroadcast)message).ObjectID} to {string.Join(" ", recipients.Select(connection => connection.ClientId))}");
		}

		[TearDown]
		public void TearDown()
		{
			CombatEffectAudience.SentInstead = null;
			ObserverStreamingPolicy.CombatEffectRange = rangeWas;
			foreach (Scene scene in scenes)
			{
				SceneCopy.Forget(scene);
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
			casters.Clear();
		}

		private NetworkObject InCopy(int copy, Vector3 at)
		{
			var go = new GameObject("Networked");
			SceneManager.MoveGameObjectToScene(go, scenes[copy]);
			go.transform.position = at;
			return go.AddComponent<NetworkObject>();
		}

		private void Tell(int copy, int message, bool includeOwner, HashSet<NetworkConnection> remembered)
		{
			Send.Invoke(null, new object[]
			{
				Of.Invoke(null, new object[] { casters[copy] }), casters[copy], null,
				new AbilityObjectDestroyedBroadcast { ObjectID = message }, Channel.Reliable, includeOwner, remembered,
			});
		}

		/// <summary>Three messages of a copy, its viewers moving between them, and who hears each.</summary>
		private void Talk(int copy)
		{
			var near = new HashSet<NetworkConnection>();
			NetworkConnection third = casters[copy].Observers.First(connection => connection.ClientId == copy * 10 + 3);
			Tell(copy, copy * 100 + 1, false, near);
			third.FirstObject.transform.position = new Vector3(5f, 0f, 0f);
			Tell(copy, copy * 100 + 2, true, near);
			third.FirstObject.transform.position = new Vector3(90f, 0f, 0f);
			near.Add(third);
			Tell(copy, copy * 100 + 3, false, near);
			// Too late for the one just asked for.
			near.Clear();
			casters[copy].Observers.Remove(third);
			Tell(copy, copy * 100 + 4, false, null);
		}

		private static readonly string[] FirstCopy = { "1 to 1 2", "2 to 0 1 2 3", "3 to 1 2 3", "4 to 1 2 4" };
		private static readonly string[] SecondCopy = { "101 to 11 12", "102 to 10 11 12 13", "103 to 11 12 13", "104 to 11 12 14" };

		[Test]
		public void OutsideAPass_EachIsSentAtOnce()
		{
			Tell(0, 1, false, new HashSet<NetworkConnection>());
			Assert.AreEqual(1, sent.Count);
			sent.Clear();
			Talk(0);
			CollectionAssert.AreEqual(FirstCopy, sent);
		}

		[Test]
		public void InAPass_TheyWait_AndGoToWhomTheyWereMeantFor()
		{
			var copies = new List<SceneCopy> { SceneCopy.For(scenes[1]), SceneCopy.For(scenes[0]) };
			int during = 0;
			CopyPass.Run(copies, copy =>
			{
				Talk(copy.Handle == scenes[0].handle ? 0 : 1);
				during += sent.Count;
			}, CopyPassMode.Main);
			Assert.AreEqual(0, during, "nothing is sent while the copies work");
			CollectionAssert.AreEqual(FirstCopy.Concat(SecondCopy), sent);
		}

		[Test]
		public void FilteredMessages_AreCountedByCopy_AndKeptWhenOneUnloads()
		{
			long before = CombatEffectAudience.FilteredOut;
			Tell(0, 1, false, new HashSet<NetworkConnection>());
			Tell(1, 2, false, new HashSet<NetworkConnection>());
			Assert.AreEqual(4, CombatEffectAudience.FilteredOut - before, "two viewers beyond the range in each");
			SceneCopy.Forget(scenes[0]);
			Assert.AreEqual(4, CombatEffectAudience.FilteredOut - before);
		}
	}
}
