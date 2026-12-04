using System;
using System.Collections.Generic;
using System.IO;
using FishNet.Component.Transforming;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The shared post-tick list that runs a server's observed NetworkTransforms from one OnPostTick subscription.
	/// </summary>
	/// <remarks>
	/// The list is plain managed code, so it is driven here with fake members. What matters: constant-time removal keeps
	/// every slot right, a walk calls each member exactly once even while members leave or join from inside it, and the
	/// rule for which transforms use the list keeps every other transform on its own subscription.
	/// </remarks>
	[TestFixture]
	public class NetworkTransformPostTickListTests
	{
		private sealed class Member : NetworkTransformPostTickList.IMember
		{
			public readonly string Name;
			public readonly List<string> Log;
			public Action OnInvoke;
			public int PostTickListSlot { get; set; } = -1;

			public Member(string name, List<string> log)
			{
				Name = name;
				Log = log;
			}

			public void InvokeListPostTick()
			{
				Log.Add(Name);
				OnInvoke?.Invoke();
			}
		}

		private List<string> log;
		private NetworkTransformPostTickList list;

		[SetUp]
		public void SetUp()
		{
			log = new List<string>();
			list = new NetworkTransformPostTickList();
		}

		private Member[] AddMembers(int count)
		{
			Member[] members = new Member[count];
			for (int i = 0; i < count; i++)
			{
				members[i] = new Member(((char)('a' + i)).ToString(), log);
				Assert.That(list.Add(members[i]), Is.True);
			}
			return members;
		}

		private string Walk()
		{
			log.Clear();
			list.Invoke();
			return string.Join(",", log);
		}

		private void AssertSlotsConsistent(params Member[] members)
		{
			foreach (Member m in members)
			{
				if (list.Contains(m))
				{
					Assert.That(m.PostTickListSlot, Is.InRange(0, list.Count - 1), m.Name);
				}
				else
				{
					Assert.That(m.PostTickListSlot, Is.EqualTo(-1), m.Name);
				}
			}
		}

		[Test]
		public void AddRunsMembersInJoinOrderOncePerWalk()
		{
			Member[] m = AddMembers(3);

			Assert.That(list.Count, Is.EqualTo(3));
			Assert.That(Walk(), Is.EqualTo("a,b,c"));
			Assert.That(Walk(), Is.EqualTo("a,b,c"));
			Assert.That(m[0].PostTickListSlot, Is.EqualTo(0));
			Assert.That(m[2].PostTickListSlot, Is.EqualTo(2));
		}

		[Test]
		public void AddingTwiceIsRefused()
		{
			Member[] m = AddMembers(1);

			Assert.That(list.Add(m[0]), Is.False);
			Assert.That(list.Count, Is.EqualTo(1));
			Assert.That(Walk(), Is.EqualTo("a"));
		}

		[Test]
		public void RemoveMovesTheLastMemberIntoTheFreedSlot()
		{
			Member[] m = AddMembers(4);

			Assert.That(list.Remove(m[1]), Is.True);

			Assert.That(list.Count, Is.EqualTo(3));
			Assert.That(list.Contains(m[1]), Is.False);
			Assert.That(m[1].PostTickListSlot, Is.EqualTo(-1));
			Assert.That(m[3].PostTickListSlot, Is.EqualTo(1));
			Assert.That(Walk(), Is.EqualTo("a,d,c"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void RemovingTheLastMemberMovesNothing()
		{
			Member[] m = AddMembers(3);

			Assert.That(list.Remove(m[2]), Is.True);

			Assert.That(Walk(), Is.EqualTo("a,b"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void RemovingANonMemberIsRefusedAndChangesNothing()
		{
			Member[] m = AddMembers(2);
			Member stranger = new Member("x", log);
			NetworkTransformPostTickList other = new NetworkTransformPostTickList();
			Member elsewhere = new Member("y", log);
			other.Add(elsewhere);

			Assert.That(list.Remove(stranger), Is.False);
			// Same slot number as a member here, but on another list.
			Assert.That(list.Remove(elsewhere), Is.False);
			Assert.That(list.Remove(null), Is.False);
			Assert.That(other.Contains(elsewhere), Is.True);
			Assert.That(list.Count, Is.EqualTo(2));
			Assert.That(Walk(), Is.EqualTo("a,b"));

			Assert.That(list.Remove(m[0]), Is.True);
			Assert.That(list.Remove(m[0]), Is.False);
		}

		[Test]
		public void RemoveThenAddRejoinsAtTheEnd()
		{
			Member[] m = AddMembers(3);

			list.Remove(m[0]);
			list.Add(m[0]);

			Assert.That(Walk(), Is.EqualTo("c,b,a"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void RemovingEveryMemberLeavesAnEmptyListThatStillWorks()
		{
			Member[] m = AddMembers(3);
			foreach (Member member in m)
			{
				list.Remove(member);
			}

			Assert.That(list.Count, Is.EqualTo(0));
			Assert.That(Walk(), Is.EqualTo(""));
			Assert.That(list.IsSubscribed, Is.False, "a list made without a TimeManager is never subscribed");

			list.Add(m[1]);
			Assert.That(Walk(), Is.EqualTo("b"));
		}

		[Test]
		public void AMemberRemovedLaterInTheWalkIsNotCalled()
		{
			Member[] m = AddMembers(4);
			m[0].OnInvoke = () => list.Remove(m[2]);

			Assert.That(Walk(), Is.EqualTo("a,b,d"));
			Assert.That(list.Count, Is.EqualTo(3));
			// Compacted in order once the walk ended.
			Assert.That(Walk(), Is.EqualTo("a,b,d"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void AMemberRemovingItselfDuringTheWalkDoesNotDisturbTheOthers()
		{
			Member[] m = AddMembers(4);
			m[1].OnInvoke = () => list.Remove(m[1]);

			Assert.That(Walk(), Is.EqualTo("a,b,c,d"));
			Assert.That(Walk(), Is.EqualTo("a,c,d"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void RemovingAnAlreadyCalledMemberDuringTheWalkCallsNobodyTwice()
		{
			Member[] m = AddMembers(4);
			// A swap-remove here would move d into a's slot, behind the walk, and d would be skipped.
			m[2].OnInvoke = () => list.Remove(m[0]);

			Assert.That(Walk(), Is.EqualTo("a,b,c,d"));
			Assert.That(Walk(), Is.EqualTo("b,c,d"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void AMemberAddedDuringTheWalkWaitsForTheNextWalk()
		{
			Member[] m = AddMembers(2);
			Member late = new Member("z", log);
			m[0].OnInvoke = () =>
			{
				list.Add(late);
				m[0].OnInvoke = null;
			};

			Assert.That(Walk(), Is.EqualTo("a,b"));
			Assert.That(list.Contains(late), Is.True);
			Assert.That(Walk(), Is.EqualTo("a,b,z"));
		}

		[Test]
		public void LeavingAndRejoiningDuringTheWalkRunsOnceNowAndOnceNext()
		{
			Member[] m = AddMembers(3);
			m[1].OnInvoke = () =>
			{
				list.Remove(m[1]);
				list.Add(m[1]);
				m[1].OnInvoke = null;
			};

			Assert.That(Walk(), Is.EqualTo("a,b,c"));
			Assert.That(list.Count, Is.EqualTo(3));
			Assert.That(Walk(), Is.EqualTo("a,c,b"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void GrowingTheListDuringTheWalkStillCallsEveryOriginalMemberOnce()
		{
			Member[] m = AddMembers(16);
			List<Member> late = new List<Member>();
			m[0].OnInvoke = () =>
			{
				for (int i = 0; i < 40; i++)
				{
					Member member = new Member("late" + i, log);
					late.Add(member);
					list.Add(member);
				}
				m[0].OnInvoke = null;
			};

			log.Clear();
			list.Invoke();

			Assert.That(log.Count, Is.EqualTo(16));
			Assert.That(list.Count, Is.EqualTo(56));
			log.Clear();
			list.Invoke();
			Assert.That(log.Count, Is.EqualTo(56));
			AssertSlotsConsistent(late.ToArray());
		}

		[Test]
		public void EmptyingTheListDuringTheWalkFinishesTheWalkAndLeavesItEmpty()
		{
			Member[] m = AddMembers(3);
			m[0].OnInvoke = () =>
			{
				foreach (Member member in m)
				{
					list.Remove(member);
				}
			};

			Assert.That(Walk(), Is.EqualTo("a"));
			Assert.That(list.Count, Is.EqualTo(0));
			Assert.That(Walk(), Is.EqualTo(""));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void AThrowingMemberStillLeavesTheListConsistent()
		{
			Member[] m = AddMembers(4);
			m[1].OnInvoke = () =>
			{
				list.Remove(m[3]);
				throw new InvalidOperationException("member failed");
			};

			log.Clear();
			Assert.Throws<InvalidOperationException>(() => list.Invoke());

			m[1].OnInvoke = null;
			// The walk ended (finally): d's empty slot is compacted and a removal moves slots again.
			Assert.That(Walk(), Is.EqualTo("a,b,c"));
			list.Remove(m[0]);
			Assert.That(Walk(), Is.EqualTo("c,b"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void ANestedWalkCompactsOnlyWhenTheOuterWalkEnds()
		{
			Member[] m = AddMembers(3);
			bool nested = false;
			m[0].OnInvoke = () =>
			{
				if (nested)
				{
					return;
				}
				nested = true;
				list.Remove(m[1]);
				list.Invoke();
			};

			Assert.That(Walk(), Is.EqualTo("a,a,c,c"));
			Assert.That(Walk(), Is.EqualTo("a,c"));
			AssertSlotsConsistent(m);
		}

		[Test]
		public void OnlyAServerOnlyRootServerAuthoritativeTransformUsesTheSharedList()
		{
			Assert.That(NetworkTransformPostTickList.AppliesTo(serverStarted: true, clientStarted: false, onObjectRoot: true, clientAuthoritative: false), Is.True);

			Assert.That(NetworkTransformPostTickList.AppliesTo(serverStarted: true, clientStarted: true, onObjectRoot: true, clientAuthoritative: false), Is.False, "host");
			Assert.That(NetworkTransformPostTickList.AppliesTo(serverStarted: false, clientStarted: true, onObjectRoot: true, clientAuthoritative: false), Is.False, "client");
			Assert.That(NetworkTransformPostTickList.AppliesTo(serverStarted: true, clientStarted: false, onObjectRoot: false, clientAuthoritative: false), Is.False, "child transform");
			Assert.That(NetworkTransformPostTickList.AppliesTo(serverStarted: true, clientStarted: false, onObjectRoot: true, clientAuthoritative: true), Is.False, "client authoritative");
			Assert.That(NetworkTransformPostTickList.AppliesTo(serverStarted: false, clientStarted: false, onObjectRoot: true, clientAuthoritative: false), Is.False, "offline");
		}

		[Test]
		public void ATransformIsOnTheListOnlyWhileObserved()
		{
			Assert.That(NetworkTransformPostTickList.ShouldBeMember(0), Is.False);
			Assert.That(NetworkTransformPostTickList.ShouldBeMember(1), Is.True);
			Assert.That(NetworkTransformPostTickList.ShouldBeMember(250), Is.True);
		}

		/// <summary>
		/// The lifecycle hooks that keep membership right need a running NetworkManager to exercise, so their presence
		/// is pinned in the source: decided on start, observers watched, left on stop and destroy, a later client start
		/// returns to the transform's own subscription.
		/// </summary>
		[Test]
		public void NetworkTransformLifecycleKeepsMembershipRight()
		{
			string path = Path.Combine("Assets", "Plugins", "FishNet", "Runtime", "Generated", "Component", "NetworkTransform", "NetworkTransform.cs");
			Assume.That(File.Exists(path), "run from the project root");
			string source = File.ReadAllText(path);

			string Body(string signature)
			{
				int start = source.IndexOf(signature, StringComparison.Ordinal);
				Assert.That(start, Is.GreaterThanOrEqualTo(0), signature);
				int open = source.IndexOf('{', start);
				int depth = 0;
				for (int i = open; i < source.Length; i++)
				{
					if (source[i] == '{')
					{
						depth++;
					}
					else if (source[i] == '}' && --depth == 0)
					{
						return source.Substring(open, i - open + 1);
					}
				}
				Assert.Fail("unbalanced " + signature);
				return null;
			}

			string startNetwork = Body("public override void OnStartNetwork()");
			Assert.That(startNetwork, Does.Contain("NetworkTransformPostTickList.AppliesTo("));
			Assert.That(startNetwork, Does.Contain("StartSharedPostTick();"));
			Assert.That(startNetwork, Does.Contain("ChangeTickSubscription(true);"));

			string startShared = Body("private void StartSharedPostTick()");
			Assert.That(startShared, Does.Contain("OnObserversActive +="));
			Assert.That(startShared, Does.Contain("UpdateSharedPostTickMembership();"), "an object that already has observers joins at once");

			Assert.That(Body("private void UpdateSharedPostTickMembership()"), Does.Contain("NetworkTransformPostTickList.ShouldBeMember(nob.Observers.Count)"));
			Assert.That(Body("private void StopSharedPostTick()"), Does.Contain("OnObserversActive -="));
			Assert.That(Body("private void ResetState()"), Does.Contain("StopSharedPostTick();"), "despawn and pooling leave the list");
			Assert.That(Body("private void OnDestroy()"), Does.Contain("StopSharedPostTick();"), "destroy leaves the list");

			string startClient = Body("public override void OnStartClient()");
			Assert.That(startClient, Does.Contain("StopSharedPostTick();"));
			Assert.That(startClient, Does.Contain("ChangeTickSubscription(true);"));
		}
	}
}
