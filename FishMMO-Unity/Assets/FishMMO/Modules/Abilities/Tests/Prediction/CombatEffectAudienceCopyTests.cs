using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Transports;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static FishMMO.UnitTests.CopyProbes;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Combat messages through a scene copy's outbox: sent at once outside a pass; during one they wait, and then go to whom they
	/// would have gone to at the moment they were asked for, in the order they were asked for.
	/// </summary>
	/// <remarks>
	/// The network itself is left out: there is no running server in edit mode, so what is watched is the last call before it.
	/// With no session no viewer has a character to measure, so every viewer counts as within range; the range filter itself
	/// needs a running server and is not covered here.
	/// </remarks>
	[TestFixture]
	public class CombatEffectAudienceCopyTests
	{
		private const BindingFlags HiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;

		private static readonly MethodInfo Of = typeof(CombatEffectAudience).GetMethod("Of", HiddenStatic);
		private static readonly MethodInfo Send = typeof(CombatEffectAudience).GetMethod("SendToObservers", HiddenStatic).MakeGenericMethod(typeof(AbilityObjectDestroyedBroadcast));

		private readonly List<Scene> scenes = new List<Scene>();
		private readonly List<CopyProbeCharacter> casters = new List<CopyProbeCharacter>();
		private readonly List<string> sent = new List<string>();

		private static Connection Peer(uint id)
		{
			Connection connection = new Connection();
			// Only a running session assigns ids; these fixtures need distinct, known ones to name who heard each message.
			typeof(Connection).GetProperty(nameof(Connection.Id)).SetValue(connection, id);
			return connection;
		}

		[SetUp]
		public void SetUp()
		{
			Assert.IsNotNull(Of);
			Assert.IsNotNull(Send);
			for (int c = 0; c < 2; c++)
			{
				scenes.Add(EditorSceneManager.NewPreviewScene());
				SceneCopy.For(scenes[c]);
				CopyProbeCharacter caster = InCopy(c, Vector3.zero);
				Connection owner = Peer((uint)(c * 10));
				caster.Owner = owner;
				caster.Observers.Add(owner);
				for (int i = 1; i < 5; i++)
				{
					caster.Observers.Add(Peer((uint)(c * 10 + i)));
				}
				casters.Add(caster);
			}
			sent.Clear();
			CombatEffectAudience.SentInstead = (recipients, message) =>
				sent.Add($"{((AbilityObjectDestroyedBroadcast)message).ObjectID} to {string.Join(" ", recipients.Select(connection => connection.Id))}");
		}

		[TearDown]
		public void TearDown()
		{
			CombatEffectAudience.SentInstead = null;
			foreach (CopyProbeCharacter caster in casters)
			{
				if (caster != null)
				{
					Object.DestroyImmediate(caster.gameObject);
				}
			}
			foreach (Scene scene in scenes)
			{
				SceneCopy.Forget(scene);
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
			casters.Clear();
		}

		private CopyProbeCharacter InCopy(int copy, Vector3 at)
		{
			var go = new GameObject("Caster");
			SceneManager.MoveGameObjectToScene(go, scenes[copy]);
			go.transform.position = at;
			return go.AddComponent<CopyProbeCharacter>();
		}

		private void Tell(int copy, int message, bool includeOwner, HashSet<Connection> remembered)
		{
			Send.Invoke(null, new object[]
			{
				Of.Invoke(null, new object[] { casters[copy] }), casters[copy], null,
				new AbilityObjectDestroyedBroadcast { ObjectID = message }, Channel.Reliable, includeOwner, remembered,
			});
		}

		/// <summary>Three messages of a copy, one viewer leaving between them, and who hears each.</summary>
		private void Talk(int copy)
		{
			HashSet<Connection> near = new HashSet<Connection>();
			Tell(copy, copy * 100 + 1, false, near);
			Tell(copy, copy * 100 + 2, true, near);
			// A viewer that stops observing hears nothing more, even of a message no start is remembered for.
			Connection third = casters[copy].Observers.First(connection => connection.Id == copy * 10 + 3);
			casters[copy].Observers.Remove(third);
			Tell(copy, copy * 100 + 3, false, null);
		}

		private static readonly string[] FirstCopy = { "1 to 1 2 3 4", "2 to 0 1 2 3 4", "3 to 1 2 4" };
		private static readonly string[] SecondCopy = { "101 to 11 12 13 14", "102 to 10 11 12 13 14", "103 to 11 12 14" };

		[Test]
		public void OutsideAPass_EachIsSentAtOnce()
		{
			Tell(0, 1, false, new HashSet<Connection>());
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
	}
}
