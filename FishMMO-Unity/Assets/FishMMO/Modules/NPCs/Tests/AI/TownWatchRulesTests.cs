using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The town watch's rules, pinned without a scene: who answers an alarm and how many, how long a character stays wanted
	/// and when hiding makes the watch forget it, who a guard rescues, where a hit townsperson runs, how far a guard may
	/// chase, and how a spawner's ward and loop reach the brain.
	/// </summary>
	public class TownWatchRulesTests
	{
		// ── Alarm: responders ────────────────────────────────────────────────────────

		[Test]
		public void TheFirstCry_SendsTwoGuards()
		{
			Assert.AreEqual(2, TownWatchRules.ResponderShortfall(0, 0));
		}

		[Test]
		public void GuardsOnTheirWay_DoNotCallMore()
		{
			Assert.AreEqual(0, TownWatchRules.ResponderShortfall(2, 0), "two sent, neither there yet: nobody else");
		}

		[Test]
		public void EachGuardThatArrives_CallsOneMore()
		{
			Assert.AreEqual(1, TownWatchRules.ResponderShortfall(2, 1));
			Assert.AreEqual(2, TownWatchRules.ResponderShortfall(2, 2));
			Assert.AreEqual(2, TownWatchRules.ResponderShortfall(4, 4));
		}

		[Test]
		public void OneAlarm_NeverDrawsMoreThanSix()
		{
			Assert.AreEqual(1, TownWatchRules.ResponderShortfall(5, 5));
			Assert.AreEqual(0, TownWatchRules.ResponderShortfall(6, 6));
			Assert.AreEqual(0, TownWatchRules.ResponderShortfall(9, 9), "over the cap (guards that engaged on their own) sends nobody");
			Assert.AreEqual(6, TownWatchRules.MaxResponders);
		}

		[Test]
		public void Shortfall_WithACapOfZero_SendsNobody()
		{
			Assert.AreEqual(0, TownWatchRules.ResponderShortfall(0, 0, 2, 1, 0));
		}

		[Test]
		public void TheAlarm_ReachesFortyMetresPastTheWardEdge()
		{
			Assert.AreEqual(100f, TownWatchRules.AlarmRadius(60f), 1e-4f);
			Assert.AreEqual(40f, TownWatchRules.AlarmRadius(-5f), 1e-4f, "a ward with no radius still has a reach");
		}

		[Test]
		public void WithinWard_IsMeasuredOnTheGround()
		{
			Vector3 centre = new Vector3(100f, 0f, 100f);
			Assert.IsTrue(TownWatchRules.WithinWard(centre, 50f, new Vector3(140f, 80f, 100f), 0f), "a tower top is in town");
			Assert.IsFalse(TownWatchRules.WithinWard(centre, 50f, new Vector3(170f, 0f, 100f), 0f));
			Assert.IsTrue(TownWatchRules.WithinWard(centre, 50f, new Vector3(170f, 0f, 100f), TownWatchRules.InvaderMargin));
			Assert.IsFalse(TownWatchRules.WithinWard(centre, 50f, new Vector3(190f, 0f, 100f), TownWatchRules.InvaderMargin));
		}

		[Test]
		public void SelectNearest_PicksTheNearestFreeGuardsInReach()
		{
			var positions = new List<Vector3> { new Vector3(30f, 0f, 0f), new Vector3(5f, 0f, 0f), new Vector3(10f, 0f, 0f), new Vector3(200f, 0f, 0f), new Vector3(2f, 0f, 0f) };
			var free = new List<bool> { true, true, true, true, false };
			var chosen = new List<int>();

			int count = TownWatchRules.SelectNearest(Vector3.zero, 100f, positions, free, 2, chosen);

			Assert.AreEqual(2, count);
			CollectionAssert.AreEqual(new[] { 1, 2 }, chosen, "nearest first; the busy guard at 2 m is skipped");
		}

		[Test]
		public void SelectNearest_NeverReachesPastTheAlarm()
		{
			var positions = new List<Vector3> { new Vector3(150f, 0f, 0f), new Vector3(20f, 0f, 0f) };
			var free = new List<bool> { true, true };
			var chosen = new List<int>();

			int count = TownWatchRules.SelectNearest(Vector3.zero, 100f, positions, free, 6, chosen);

			Assert.AreEqual(1, count);
			Assert.AreEqual(1, chosen[0]);
		}

		// ── Wanted: expiry, refresh, forgetting ──────────────────────────────────────

		[Test]
		public void Wanted_LastsFiveMinutesFromTheLastOffence()
		{
			var wanted = new WantedList();
			int index = wanted.Note(7L, null, 0d, true, Vector3.zero, out bool added);

			Assert.IsTrue(added);
			Assert.IsFalse(wanted.IsDone(index, 299d));
			Assert.IsTrue(wanted.IsDone(index, 300d));
		}

		[Test]
		public void ANewOffence_RestartsTheFiveMinutes()
		{
			var wanted = new WantedList();
			wanted.Note(7L, null, 0d, true, Vector3.zero, out _);
			int index = wanted.Note(7L, null, 200d, true, Vector3.zero, out bool added);

			Assert.IsFalse(added, "one record per character");
			Assert.AreEqual(1, wanted.Count);
			Assert.IsFalse(wanted.IsDone(index, 450d));
			Assert.IsTrue(wanted.IsDone(index, 500d));
		}

		[Test]
		public void ASighting_DoesNotRestartTheFiveMinutes()
		{
			var wanted = new WantedList();
			wanted.Note(7L, null, 0d, true, Vector3.zero, out _);
			int index = wanted.Note(7L, null, 200d, false, Vector3.zero, out _);

			Assert.IsTrue(wanted.IsDone(index, 300d));
		}

		[Test]
		public void AGuardsSighting_OfANewcomer_MakesItWanted()
		{
			var wanted = new WantedList();
			int index = wanted.Note(9L, null, 10d, false, Vector3.zero, out bool added);

			Assert.IsTrue(added);
			Assert.AreEqual(10d, wanted[index].LastOffence, 1e-9);
		}

		[Test]
		public void Hiding_ForAMinute_IsForgottenEarly()
		{
			var wanted = new WantedList();
			int index = wanted.Note(7L, null, 0d, true, Vector3.zero, out _);
			for (int second = 1; second <= 59; second++)
			{
				wanted.Observe(index, false, 1f, Vector3.zero);
				Assert.IsFalse(wanted.IsDone(index, second), $"still wanted at {second} s unseen");
			}
			wanted.Observe(index, false, 1f, Vector3.zero);
			Assert.IsTrue(wanted.IsDone(index, 60d), "a minute unseen");
		}

		[Test]
		public void BeingSeen_StartsTheHidingMinuteAgain()
		{
			var wanted = new WantedList();
			int index = wanted.Note(7L, null, 0d, true, Vector3.zero, out _);
			wanted.Observe(index, false, 50f, Vector3.zero);
			wanted.Observe(index, true, 1f, new Vector3(1f, 2f, 3f));

			Assert.AreEqual(0f, wanted[index].Unseen);
			Assert.AreEqual(new Vector3(1f, 2f, 3f), wanted[index].LastSeen);
			wanted.Observe(index, false, 50f, Vector3.zero);
			Assert.IsFalse(wanted.IsDone(index, 101d));
		}

		[Test]
		public void AnOffence_CountsAsBeingSeen()
		{
			var wanted = new WantedList();
			int index = wanted.Note(7L, null, 0d, true, Vector3.zero, out _);
			wanted.Observe(index, false, 55f, Vector3.zero);
			wanted.Note(7L, null, 55d, true, Vector3.zero, out _);

			Assert.AreEqual(0f, wanted[index].Unseen);
		}

		[Test]
		public void RemoveAt_KeepsTheOthers()
		{
			var wanted = new WantedList();
			wanted.Note(1L, null, 0d, true, Vector3.zero, out _);
			wanted.Note(2L, null, 0d, true, Vector3.zero, out _);
			wanted.Note(3L, null, 0d, true, Vector3.zero, out _);

			wanted.RemoveAt(wanted.IndexOf(1L));

			Assert.AreEqual(2, wanted.Count);
			Assert.AreEqual(-1, wanted.IndexOf(1L));
			Assert.GreaterOrEqual(wanted.IndexOf(2L), 0);
			Assert.GreaterOrEqual(wanted.IndexOf(3L), 0);
		}

		[Test]
		public void AGuard_SeesOnlyWhatIsInRangeInSightAndVisible()
		{
			float r = TownWatchRules.WatchSightRange;
			Assert.IsTrue(TownWatchRules.GuardSees(false, false, 10f * 10f, r, true));
			Assert.IsFalse(TownWatchRules.GuardSees(false, false, 10f * 10f, r, false), "behind a wall");
			Assert.IsFalse(TownWatchRules.GuardSees(false, false, (r + 1f) * (r + 1f), r, true), "too far");
			Assert.IsFalse(TownWatchRules.GuardSees(true, false, 1f, r, true), "invisible");
			Assert.IsTrue(TownWatchRules.GuardSees(true, true, 1f, r, true), "a guard that sees invisible still does");
		}

		[Test]
		public void AChasingGuard_GivesUpSoonerOnTheInvisible()
		{
			Assert.IsFalse(TownWatchRules.PursuitGivesUp(1f, true));
			Assert.IsTrue(TownWatchRules.PursuitGivesUp(TownWatchRules.InvisibleGiveUpSeconds, true));
			Assert.IsFalse(TownWatchRules.PursuitGivesUp(TownWatchRules.InvisibleGiveUpSeconds, false));
			Assert.IsTrue(TownWatchRules.PursuitGivesUp(TownWatchRules.LostSightGiveUpSeconds, false));
			Assert.Less(TownWatchRules.LostSightGiveUpSeconds, 30f, "sooner than the threat timeout and the leash");
		}

		[Test]
		public void AdvanceUnseen_ResetsOnASighting()
		{
			Assert.AreEqual(3f, TownWatchRules.AdvanceUnseen(2f, false, 1f), 1e-5f);
			Assert.AreEqual(0f, TownWatchRules.AdvanceUnseen(20f, true, 1f));
		}

		// ── Offences, invaders, rescues ──────────────────────────────────────────────

		[Test]
		public void AnyPlayerHarm_IsAnOffence_AndAnOutsiderNpcsToo()
		{
			Assert.IsTrue(TownWatchRules.IsOffence(true, false), "a player (or their pet)");
			Assert.IsTrue(TownWatchRules.IsOffence(false, false), "a monster: an invader");
			Assert.IsFalse(TownWatchRules.IsOffence(false, true), "a member of the same ward");
		}

		[Test]
		public void AGuardEngaging_RaisesTheAlarmForInvadersAndTheWanted()
		{
			Assert.IsTrue(TownWatchRules.AlarmOnEngage(true, true, false, false, false, false), "the wanted, anywhere");
			Assert.IsTrue(TownWatchRules.AlarmOnEngage(false, false, false, false, true, false), "a monster in town");
			Assert.IsTrue(TownWatchRules.AlarmOnEngage(false, true, false, false, true, true), "an enemy player in town");
			Assert.IsFalse(TownWatchRules.AlarmOnEngage(false, true, false, false, true, false), "a neutral player");
			Assert.IsFalse(TownWatchRules.AlarmOnEngage(false, false, false, false, false, false), "a monster outside town");
			Assert.IsFalse(TownWatchRules.AlarmOnEngage(false, false, true, false, true, false), "somebody's pet");
			Assert.IsFalse(TownWatchRules.AlarmOnEngage(false, false, false, true, true, false), "a ward member");
		}

		[Test]
		public void AGuard_RescuesWhoeverAMonsterChasesIntoTown()
		{
			Assert.IsTrue(TownWatchRules.IsRescue(true, true, false, true, false, false));
			Assert.IsFalse(TownWatchRules.IsRescue(false, true, false, true, false, false), "the chase is outside town");
			Assert.IsFalse(TownWatchRules.IsRescue(true, false, false, true, false, false), "the guard may not fight the chaser");
			Assert.IsFalse(TownWatchRules.IsRescue(true, true, true, true, false, false), "already after the guard");
			Assert.IsFalse(TownWatchRules.IsRescue(true, true, false, false, false, false), "the victim is another monster");
			Assert.IsFalse(TownWatchRules.IsRescue(true, true, false, true, true, false), "the victim is wanted here");
			Assert.IsFalse(TownWatchRules.IsRescue(true, true, false, true, false, true), "the victim is an enemy of the guard");
		}

		[Test]
		public void AGuard_LeadsWithProvoke_OnlyAgainstACreatureFightingSomeoneElse()
		{
			Assert.IsTrue(TownWatchRules.TauntWorthLeading(true, true));
			Assert.IsFalse(TownWatchRules.TauntWorthLeading(true, false), "it is already after the guard");
			Assert.IsFalse(TownWatchRules.TauntWorthLeading(false, false), "a player: a taunt does nothing to one");
		}

		// ── Townsfolk ───────────────────────────────────────────────────────────────

		[Test]
		public void AHitTownsperson_RunsToTheNearestGuard()
		{
			TownFleeGoal goal = TownWatchRules.ChooseFleeGoal(Vector3.zero, new Vector3(-5f, 0f, 0f), true, new Vector3(20f, 0f, 0f),
				true, new Vector3(0f, 0f, 50f), 4f, 14f, out Vector3 to);

			Assert.AreEqual(TownFleeGoal.Guard, goal);
			Assert.AreEqual(new Vector3(20f, 0f, 0f), to);
		}

		[Test]
		public void BesideAGuard_ItStaysPut()
		{
			TownFleeGoal goal = TownWatchRules.ChooseFleeGoal(Vector3.zero, new Vector3(-5f, 0f, 0f), true, new Vector3(3f, 0f, 0f),
				true, Vector3.zero, 4f, 14f, out Vector3 to);

			Assert.AreEqual(TownFleeGoal.Sheltered, goal);
			Assert.AreEqual(Vector3.zero, to);
		}

		[Test]
		public void WithNoGuard_ItRunsToTheMiddleOfTown_UnlessTheTroubleIsThere()
		{
			Vector3 centre = new Vector3(0f, 0f, 50f);
			TownFleeGoal inward = TownWatchRules.ChooseFleeGoal(Vector3.zero, new Vector3(0f, 0f, -5f), false, Vector3.zero,
				true, centre, 4f, 14f, out Vector3 toCentre);
			Assert.AreEqual(TownFleeGoal.WardCentre, inward);
			Assert.AreEqual(centre, toCentre);

			TownFleeGoal away = TownWatchRules.ChooseFleeGoal(Vector3.zero, new Vector3(0f, 0f, 5f), false, Vector3.zero,
				true, centre, 4f, 14f, out Vector3 awayTo);
			Assert.AreEqual(TownFleeGoal.Away, away, "the attacker stands between it and the middle of town");
			Assert.AreEqual(-14f, awayTo.z, 1e-4f);
		}

		[Test]
		public void WithNoWard_ItRunsStraightAway()
		{
			TownFleeGoal goal = TownWatchRules.ChooseFleeGoal(Vector3.zero, new Vector3(5f, 0f, 0f), false, Vector3.zero,
				false, Vector3.zero, 4f, 14f, out Vector3 to);

			Assert.AreEqual(TownFleeGoal.Away, goal);
			Assert.AreEqual(-14f, to.x, 1e-4f);
		}

		[Test]
		public void ATownsperson_CalmsWhenTheTroubleHasPassed()
		{
			float far = 50f * 50f, near = 5f * 5f;
			Assert.IsFalse(TownWatchRules.CivilianCalms(true, far, 35f, 1f, 4f, 30f), "not before the minimum: an archer's first arrow");
			Assert.IsTrue(TownWatchRules.CivilianCalms(true, far, 35f, 5f, 4f, 30f), "the attacker is far");
			Assert.IsTrue(TownWatchRules.CivilianCalms(false, 0f, 35f, 5f, 4f, 30f), "the attacker is gone");
			Assert.IsFalse(TownWatchRules.CivilianCalms(true, near, 35f, 10f, 4f, 30f), "still close");
			Assert.IsTrue(TownWatchRules.CivilianCalms(true, near, 35f, 30f, 4f, 30f), "never runs forever");
		}

		// ── Leash ───────────────────────────────────────────────────────────────────

		[Test]
		public void AFightingGuard_LeashesFromTheTown_NotItsPost()
		{
			Vector3 anchor = new Vector3(5f, 0f, 5f);
			float min = 50f, max = 100f;
			TownWatchRules.ResolveLeash(NPCWardDuty.Guard, true, true, new Vector3(100f, 0f, 100f), 80f, ref anchor, ref min, ref max);

			Assert.AreEqual(new Vector3(100f, 0f, 100f), anchor);
			Assert.AreEqual(80f + TownWatchRules.WardLeashMargin, min, 1e-4f);
			Assert.AreEqual(min + TownWatchRules.WardWarpMargin, max, 1e-4f);
		}

		[Test]
		public void ACalmPostedGuard_KeepsItsHomeLeash()
		{
			Vector3 anchor = new Vector3(5f, 0f, 5f);
			float min = 50f, max = 100f;
			TownWatchRules.ResolveLeash(NPCWardDuty.Guard, false, true, new Vector3(100f, 0f, 100f), 80f, ref anchor, ref min, ref max);

			Assert.AreEqual(new Vector3(5f, 0f, 5f), anchor);
			Assert.AreEqual(50f, min);
			Assert.AreEqual(100f, max);
		}

		[Test]
		public void APatrol_AlwaysLeashesFromTheTown()
		{
			Vector3 anchor = Vector3.zero;
			float min = 50f, max = 100f;
			TownWatchRules.ResolveLeash(NPCWardDuty.Patrol, false, true, new Vector3(10f, 0f, 10f), 120f, ref anchor, ref min, ref max);

			Assert.AreEqual(new Vector3(10f, 0f, 10f), anchor);
			Assert.AreEqual(180f, min, 1e-4f, "its loop rides just outside the edge, far from its spawn point");
		}

		[Test]
		public void TheWardLeash_NeverShortensAStatesOwnLeash()
		{
			Vector3 anchor = Vector3.zero;
			float min = 500f, max = 900f;
			TownWatchRules.ResolveLeash(NPCWardDuty.Guard, true, true, Vector3.zero, 10f, ref anchor, ref min, ref max);

			Assert.AreEqual(500f, min);
			Assert.AreEqual(900f, max);
		}

		[Test]
		public void TownsfolkAndOutsiders_KeepTheirLeash()
		{
			foreach (NPCWardDuty duty in new[] { NPCWardDuty.None, NPCWardDuty.Civilian })
			{
				Vector3 anchor = Vector3.one;
				float min = 50f, max = 100f;
				TownWatchRules.ResolveLeash(duty, true, true, Vector3.zero, 80f, ref anchor, ref min, ref max);
				Assert.AreEqual(Vector3.one, anchor, duty.ToString());
			}
			Vector3 noWard = Vector3.one;
			float m = 50f, x = 100f;
			TownWatchRules.ResolveLeash(NPCWardDuty.Guard, true, false, Vector3.zero, 80f, ref noWard, ref m, ref x);
			Assert.AreEqual(Vector3.one, noWard);
		}

		// ── Brains, routes, kits ────────────────────────────────────────────────────

		[Test]
		public void GuardsAndPatrols_RunTheTownGuardBrain_UnlessTheirEntryNamesOne()
		{
			AIArchetypeTemplate entryOverride = ScriptableObject.CreateInstance<AIArchetypeTemplate>();
			AIArchetypeTemplate townGuard = ScriptableObject.CreateInstance<AIArchetypeTemplate>();
			AIArchetypeTemplate catalogue = ScriptableObject.CreateInstance<AIArchetypeTemplate>();
			try
			{
				Assert.AreSame(townGuard, TownWatchRules.ChooseArchetype(null, NPCWardDuty.Guard, townGuard, catalogue));
				Assert.AreSame(townGuard, TownWatchRules.ChooseArchetype(null, NPCWardDuty.Patrol, townGuard, catalogue));
				Assert.AreSame(entryOverride, TownWatchRules.ChooseArchetype(entryOverride, NPCWardDuty.Guard, townGuard, catalogue));
				Assert.AreSame(catalogue, TownWatchRules.ChooseArchetype(null, NPCWardDuty.Civilian, townGuard, catalogue));
				Assert.AreSame(catalogue, TownWatchRules.ChooseArchetype(null, NPCWardDuty.None, townGuard, catalogue));
				Assert.AreSame(catalogue, TownWatchRules.ChooseArchetype(null, NPCWardDuty.Guard, null, catalogue), "no town guard brain set: the prefab's");
			}
			finally
			{
				Object.DestroyImmediate(entryOverride);
				Object.DestroyImmediate(townGuard);
				Object.DestroyImmediate(catalogue);
			}
		}

		[Test]
		public void APatrolLoop_BecomesTheBrainsWaypoints_InOrder()
		{
			var loop = new List<Vector3> { new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 10f), new Vector3(0f, 0f, 10f) };
			Vector3[] route = TownWatchRules.BuildRoute(loop);

			CollectionAssert.AreEqual(loop, route);
			loop[0] = Vector3.one;
			Assert.AreEqual(Vector3.zero, route[0], "a copy: the definition stays the spawner's");
		}

		[Test]
		public void NoLoop_NoWaypoints()
		{
			Assert.IsNull(TownWatchRules.BuildRoute(null));
			Assert.IsNull(TownWatchRules.BuildRoute(new List<Vector3>()));
			Assert.IsNull(TownWatchRules.BuildRoute(new List<Vector3> { Vector3.one }), "one point is a post, not a route");
		}

		[Test]
		public void OnlyAPatrolWithALoop_Patrols()
		{
			Assert.IsTrue(TownWatchRules.PrefersPatrol(NPCWardDuty.Patrol, 4, true));
			Assert.IsFalse(TownWatchRules.PrefersPatrol(NPCWardDuty.Patrol, 1, true), "no loop");
			Assert.IsFalse(TownWatchRules.PrefersPatrol(NPCWardDuty.Patrol, 4, false), "a brain with no patrol state");
			Assert.IsFalse(TownWatchRules.PrefersPatrol(NPCWardDuty.Guard, 4, true), "a posted guard");
		}

		[Test]
		public void APatrolFarFromItsLoop_WalksBackBeforeItRemounts()
		{
			float rejoin = TownWatchRules.PatrolRejoinMetres;
			Assert.IsTrue(TownWatchRules.PatrolReturnsFirst((rejoin + 1f) * (rejoin + 1f)));
			Assert.IsFalse(TownWatchRules.PatrolReturnsFirst((rejoin - 1f) * (rejoin - 1f)));
		}

		[Test]
		public void TheGuardKit_AddsProvokeOnce_AndKeepsToTheCap()
		{
			var made = new List<Object>();
			try
			{
				AbilityTemplate provoke = Make(made, "TownWatch_Provoke");
				var kit = new List<CachedScriptableObject> { Make(made, "TownWatch_Strike") };
				var add = new List<AbilityTemplate> { provoke };

				Assert.AreEqual(0, TownWatchRules.AddKitAbilities(kit, add, NpcStorageCaps.MaxAbilities));
				Assert.AreEqual(0, TownWatchRules.AddKitAbilities(kit, add, NpcStorageCaps.MaxAbilities));
				Assert.AreEqual(2, kit.Count, "added once");
				Assert.AreSame(provoke, kit[1], "after the authored kit");

				var full = new List<CachedScriptableObject>();
				for (int i = 0; i < 3; i++)
				{
					full.Add(Make(made, "TownWatch_Full" + i));
				}
				Assert.AreEqual(1, TownWatchRules.AddKitAbilities(full, add, 3), "no room: left out, not pushing out an authored one");
				Assert.AreEqual(3, full.Count);
				Assert.IsFalse(full.Contains(provoke));
			}
			finally
			{
				for (int i = 0; i < made.Count; i++)
				{
					Object.DestroyImmediate(made[i]);
				}
			}
		}

		private static AbilityTemplate Make(List<Object> made, string name)
		{
			AbilityTemplate template = ScriptableObject.CreateInstance<AbilityTemplate>();
			template.name = name;
			made.Add(template);
			return template;
		}
	}
}
