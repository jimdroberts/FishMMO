using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server writes an NPC's pose for its observers on the ticks it changes and a few after, from one pass
	/// (<see cref="ServerPosePass"/>), instead of every tick from a simulated system of its own.
	/// </summary>
	[TestFixture]
	public class ServerPosePassTests
	{
		private static readonly Quaternion Facing = Quaternion.Euler(0f, 30f, 0f);

		[Test]
		public void AMovingPose_IsWrittenEveryTick()
		{
			PoseWriteGate gate = default;
			for (int i = 0; i < 20; i++)
			{
				Assert.IsTrue(gate.Take(new Vector3(i, 0f, 0f), Facing));
			}
		}

		[Test]
		public void APoseAtRest_IsWrittenAFewTicksMore_ThenNotAtAll()
		{
			PoseWriteGate gate = default;
			Assert.IsTrue(gate.Take(Vector3.one, Facing), "the first pose always");
			for (int i = 0; i < PoseWriteGate.SettleTicks; i++)
			{
				Assert.IsTrue(gate.Take(Vector3.one, Facing), "the stop is met by whoever watches it");
			}
			for (int i = 0; i < 50; i++)
			{
				Assert.IsFalse(gate.Take(Vector3.one, Facing));
			}
			Assert.IsTrue(gate.Take(Vector3.one, Quaternion.Euler(0f, 31f, 0f)), "a turn on the spot is a change");
			Assert.IsTrue(gate.Take(Vector3.one + new Vector3(0f, 0.0001f, 0f), Quaternion.Euler(0f, 31f, 0f)), "however small");
		}

		[Test]
		public void ANewLife_WritesItsFirstPose_ThoughItIsTheLastOnes()
		{
			PoseWriteGate gate = default;
			for (int i = 0; i <= PoseWriteGate.SettleTicks; i++)
			{
				gate.Take(Vector3.one, Facing);
			}
			Assert.IsFalse(gate.Take(Vector3.one, Facing));
			gate.Forget();
			Assert.IsTrue(gate.Take(Vector3.one, Facing));
		}

		[Test]
		public void MembersLeaveInAnyOrder_AndTheRestKeepTheirPlaces()
		{
			var pass = new ServerPosePass();
			var hosts = new GameObject[4];
			var members = new CharacterPredictionController[4];
			try
			{
				for (int i = 0; i < members.Length; i++)
				{
					hosts[i] = new GameObject("npc " + i);
					hosts[i].SetActive(false);
					members[i] = hosts[i].AddComponent<CharacterPredictionController>();
					pass.Add(members[i]);
				}
				pass.Add(members[2]);
				Assert.AreEqual(4, pass.Count, "joined once");
				pass.Remove(members[1]);
				pass.Remove(members[1]);
				Assert.AreEqual(3, pass.Count);
				Assert.AreEqual(ServerPosePass.Outside, members[1].PosePassIndex);
				pass.Remove(members[3]);
				pass.Remove(members[0]);
				Assert.AreEqual(1, pass.Count);
				Assert.AreEqual(0, members[2].PosePassIndex);
				pass.Remove(members[2]);
				Assert.AreEqual(0, pass.Count);
			}
			finally
			{
				foreach (GameObject host in hosts)
				{
					Object.DestroyImmediate(host);
				}
			}
		}
	}
}
