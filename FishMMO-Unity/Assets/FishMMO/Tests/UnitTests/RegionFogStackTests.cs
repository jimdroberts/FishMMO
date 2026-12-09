using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Which fog shows as the local player walks through fog regions: one region, one inside another, two that overlap, and a
	/// region that goes away while the player is in it.
	/// </summary>
	public class RegionFogStackTests
	{
		private static readonly object Player = new object();
		private static readonly object A = new object();
		private static readonly object B = new object();

		private static readonly FogSettings AFog = new FogSettings { Enabled = true, Density = 0.1f, ChangeRate = 1f };
		private static readonly FogSettings BFog = new FogSettings { Enabled = true, Density = 0.3f, ChangeRate = 1f };
		private static readonly FogSettings Clear = new FogSettings { Enabled = false, ChangeRate = 1.5f };

		[Test]
		public void OneRegion_EnterShowsItsFog_LeaveShowsItsLeavingFog()
		{
			var stack = new RegionFogStack();

			Assert.AreSame(AFog, stack.Apply(Player, A, RegionPhase.Enter, AFog));
			Assert.AreSame(Clear, stack.Apply(Player, A, RegionPhase.Exit, Clear), "as before: the leaving action's own fog");
			Assert.AreEqual(0, stack.Count);
		}

		[Test]
		public void Nested_ChildLeaves_ParentFogBack_ThenParentLeaves_Clear()
		{
			var stack = new RegionFogStack();

			Assert.AreSame(AFog, stack.Apply(Player, A, RegionPhase.Enter, AFog), "parent");
			Assert.AreSame(BFog, stack.Apply(Player, B, RegionPhase.Enter, BFog), "child");
			Assert.AreSame(AFog, stack.Apply(Player, B, RegionPhase.Exit, Clear), "child let go: the parent's fog");
			// The parent enters again when the child lets the character go: same fog, still one entry.
			Assert.AreSame(AFog, stack.Apply(Player, A, RegionPhase.Enter, AFog));
			Assert.AreEqual(1, stack.Count);
			Assert.AreSame(Clear, stack.Apply(Player, A, RegionPhase.Exit, Clear));
			Assert.AreEqual(0, stack.Count);
		}

		[Test]
		public void Overlapping_LeaveFirst_KeepsSecondFog_ThenLeaveSecond_Clear()
		{
			var stack = new RegionFogStack();

			Assert.AreSame(AFog, stack.Apply(Player, A, RegionPhase.Enter, AFog));
			Assert.AreSame(BFog, stack.Apply(Player, B, RegionPhase.Enter, BFog));
			Assert.IsNull(stack.Apply(Player, A, RegionPhase.Exit, Clear), "still inside B: B's fog stays shown");
			Assert.AreSame(Clear, stack.Apply(Player, B, RegionPhase.Exit, Clear), "inside none: the scene's fog");
			Assert.AreEqual(0, stack.Count);
		}

		[Test]
		public void Overlapping_LeaveSecond_ShowsFirstFog()
		{
			var stack = new RegionFogStack();

			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			stack.Apply(Player, B, RegionPhase.Enter, BFog);
			Assert.AreSame(AFog, stack.Apply(Player, B, RegionPhase.Exit, Clear), "still inside A: A's fog");
			Assert.AreSame(Clear, stack.Apply(Player, A, RegionPhase.Exit, Clear));
		}

		[Test]
		public void ReEnteringARegion_MovesItToTheTop()
		{
			var stack = new RegionFogStack();

			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			stack.Apply(Player, B, RegionPhase.Enter, BFog);
			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			Assert.AreEqual(2, stack.Count);
			Assert.AreSame(BFog, stack.Apply(Player, A, RegionPhase.Exit, Clear), "A was on top: B's fog under it");
		}

		[Test]
		public void LeavingARegionNotHeld_WithOthersHeld_ShowsTheTop()
		{
			var stack = new RegionFogStack();
			object leaveOnly = new object();

			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			Assert.AreSame(AFog, stack.Apply(Player, leaveOnly, RegionPhase.Exit, Clear),
				"a region with only a leaving fog does not clear A's fog while the player is inside A");
			Assert.AreSame(Clear, new RegionFogStack().Apply(Player, leaveOnly, RegionPhase.Exit, Clear), "alone: as before");
		}

		[Test]
		public void DestroyedRegion_OnTop_ShowsTheOneBelow_ThenNoRegionFog()
		{
			var stack = new RegionFogStack();

			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			stack.Apply(Player, B, RegionPhase.Enter, BFog);
			Assert.AreSame(AFog, stack.Forget(B));
			Assert.AreSame(RegionFogStack.NoRegionFog, stack.Forget(A));
			Assert.IsFalse(RegionFogStack.NoRegionFog.Enabled);
			Assert.AreEqual(0, stack.Count);
		}

		[Test]
		public void DestroyedRegion_NotOnTop_OrNotHeld_ChangesNothing()
		{
			var stack = new RegionFogStack();

			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			stack.Apply(Player, B, RegionPhase.Enter, BFog);
			Assert.IsNull(stack.Forget(A), "B's fog is the one shown");
			Assert.IsNull(stack.Forget(new object()));
			Assert.IsNull(stack.Forget(null));
			Assert.AreEqual(1, stack.Count);
			Assert.AreSame(Clear, stack.Apply(Player, B, RegionPhase.Exit, Clear), "A is gone: leaving B is leaving the last");
		}

		[Test]
		public void ADifferentCharacter_StartsEmpty()
		{
			var stack = new RegionFogStack();

			stack.Apply(Player, A, RegionPhase.Enter, AFog);
			Assert.AreSame(BFog, stack.Apply(new object(), B, RegionPhase.Enter, BFog));
			Assert.AreEqual(1, stack.Count, "the last character's region is gone");
		}

		[Test]
		public void StayUnknownAndNoRegion_PassThrough()
		{
			var stack = new RegionFogStack();

			Assert.AreSame(AFog, stack.Apply(Player, A, RegionPhase.Stay, AFog));
			Assert.AreSame(AFog, stack.Apply(Player, A, RegionPhase.Unknown, AFog));
			Assert.AreSame(BFog, stack.Apply(Player, null, RegionPhase.Exit, BFog));
			Assert.IsNull(stack.Apply(Player, A, RegionPhase.Enter, null));
			Assert.AreEqual(0, stack.Count);
		}

		[Test]
		public void RegionEventData_Phase_ResetByReuse()
		{
			var data = new RegionEventData(null, null, false, RegionPhase.Exit);
			Assert.AreEqual(RegionPhase.Exit, data.Phase);
			data.Reuse(null, null, false);
			Assert.AreEqual(RegionPhase.Unknown, data.Phase);
			data.Reuse(null, null, false, RegionPhase.Enter);
			Assert.AreEqual(RegionPhase.Enter, data.Phase);
			Assert.AreEqual(RegionPhase.Unknown, new RegionEventData(null, null, false).Phase);
		}

		[Test]
		public void Region_PhaseOf_NamesItsOwnLists()
		{
			var go = new GameObject("FogStackRegion");
			try
			{
				Region region = go.AddComponent<Region>();
				Assert.AreEqual(RegionPhase.Enter, region.PhaseOf(region.OnRegionEnter));
				Assert.AreEqual(RegionPhase.Stay, region.PhaseOf(region.OnRegionStay));
				Assert.AreEqual(RegionPhase.Exit, region.PhaseOf(region.OnRegionExit));
				Assert.AreEqual(RegionPhase.Unknown, region.PhaseOf(new List<Trigger>()));
				Assert.AreEqual(RegionPhase.Unknown, region.PhaseOf(null));
			}
			finally
			{
				Object.DestroyImmediate(go);
			}
		}

#if !UNITY_SERVER
		[Test]
		public void ChangeFogAction_OverlappingRegions_ThroughTheAction()
		{
			var shown = new List<FogSettings>();
			void Record(FogSettings s) => shown.Add(s);
			var goA = new GameObject("FogA");
			var goB = new GameObject("FogB");
			ChangeFogAction.Stack.Clear();
			ChangeFogAction.OnChangeFog += Record;
			try
			{
				Region a = goA.AddComponent<Region>();
				Region b = goB.AddComponent<Region>();
				var enterA = new ChangeFogAction { FogSettings = AFog };
				var enterB = new ChangeFogAction { FogSettings = BFog };
				var leave = new ChangeFogAction { FogSettings = Clear };

				enterA.Execute(null, new RegionEventData(null, a, false, RegionPhase.Enter));
				enterB.Execute(null, new RegionEventData(null, b, false, RegionPhase.Enter));
				leave.Execute(null, new RegionEventData(null, a, false, RegionPhase.Exit));
				leave.Execute(null, new RegionEventData(null, b, true, RegionPhase.Exit));
				CollectionAssert.AreEqual(new[] { AFog, BFog }, shown, "leaving A under B shows nothing new; a reconciling leave is skipped");

				leave.Execute(null, new RegionEventData(null, b, false, RegionPhase.Exit));
				CollectionAssert.AreEqual(new[] { AFog, BFog, Clear }, shown);

				enterA.Execute(null, new RegionEventData(null, a, false, RegionPhase.Enter));
				enterB.Execute(null, new RegionEventData(null, b, false, RegionPhase.Enter));
				ChangeFogAction.OnRegionGone(b);
				ChangeFogAction.OnRegionGone(a);
				CollectionAssert.AreEqual(new[] { AFog, BFog, Clear, AFog, BFog, AFog, RegionFogStack.NoRegionFog }, shown,
					"B destroyed while on top: A's fog; then A: no region fog");

				enterA.Execute(null, null);
				Assert.AreSame(AFog, shown[shown.Count - 1], "no region data: the action's fog, as before");
			}
			finally
			{
				ChangeFogAction.OnChangeFog -= Record;
				ChangeFogAction.Stack.Clear();
				Object.DestroyImmediate(goA);
				Object.DestroyImmediate(goB);
			}
		}
#endif
	}
}
