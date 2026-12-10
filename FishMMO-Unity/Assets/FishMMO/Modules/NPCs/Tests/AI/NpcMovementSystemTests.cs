using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The batched NPC movement system on a real NavMesh, baked in memory: a path request is pending until its search ends,
	/// the body walks it out on the tick and arrives, a warp re-seats it, a goal on unconnected ground gives a partial path,
	/// an off-mesh link is surfaced for the brain to walk and continued from its far end, and a warm tick allocates nothing.
	/// </summary>
	/// <remarks>
	/// Two 20 m floors 10 m apart, far from where any other test bakes, with matching colliders for the ground probe. The
	/// navigator is driven as the brain's body step drives it: inputs submitted, then the system's tick.
	/// </remarks>
	[TestFixture]
	public class NpcMovementSystemTests
	{
		private const float TickDelta = 1f / 30f;

		/// <summary>Where the test's ground lies: nowhere another test's NavMesh is.</summary>
		private static readonly Vector3 Origin = new Vector3(-4000f, 0f, 4000f);

		/// <summary>The floors' walkable top: their boxes are a metre thick, centred on the origin's height.</summary>
		private const float Top = 0.5f;

		private readonly List<Object> created = new List<Object>();
		private readonly List<NavMeshDataInstance> navMeshes = new List<NavMeshDataInstance>();
		private readonly List<NavMeshLinkInstance> links = new List<NavMeshLinkInstance>();
		private NpcMovementSystem system;
		private GameObject body;
		private NavWorldNavigator navigator;

		[SetUp]
		public void SetUp()
		{
			AddFloor(new Vector3(-15f, 0f, 0f));
			AddFloor(new Vector3(15f, 0f, 0f));
			Physics.SyncTransforms();

			system = new NpcMovementSystem(TickDelta, NpcNavigation.PathNodesPerTickFor(NpcNavigation.DefaultPathNodesPerSecond, TickDelta));
			body = new GameObject("NpcMovementSystemTests.Body");
			created.Add(body);
			navigator = new NavWorldNavigator(system, null, body.transform);
			navigator.Speed = 4f;
			Assert.That(navigator.Acquire(Physics.defaultPhysicsScene), Is.True);
		}

		[TearDown]
		public void TearDown()
		{
			system?.Dispose();
			system = null;
			foreach (NavMeshLinkInstance link in links)
			{
				NavMesh.RemoveLink(link);
			}
			links.Clear();
			foreach (NavMeshDataInstance instance in navMeshes)
			{
				NavMesh.RemoveNavMeshData(instance);
			}
			navMeshes.Clear();
			foreach (Object o in created)
			{
				if (o != null)
				{
					Object.DestroyImmediate(o);
				}
			}
			created.Clear();
		}

		/// <summary>A 20 m floor centred at <paramref name="centre"/> (from the test origin): NavMesh and collider.</summary>
		private void AddFloor(Vector3 centre)
		{
			var sources = new List<NavMeshBuildSource>
			{
				new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(20f, 1f, 20f), transform = Matrix4x4.identity, area = 0 },
			};
			NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
				new Bounds(Vector3.zero, new Vector3(30f, 10f, 30f)), Vector3.zero, Quaternion.identity);
			created.Add(data);
			navMeshes.Add(NavMesh.AddNavMeshData(data, Origin + centre, Quaternion.identity));

			GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
			floor.layer = 0;
			floor.transform.position = Origin + centre;
			floor.transform.localScale = new Vector3(20f, 1f, 20f);
			created.Add(floor);
		}

		private static Vector3 At(float x, float z) => Origin + new Vector3(x, Top, z);

		/// <summary>
		/// The default path budget is per second, spread over the ticks of a second: 4096 nodes a tick at 30 ticks a second
		/// (the budget it always was) and 6144 at 20, the same 122,880 a second.
		/// </summary>
		[Test]
		public void ThePathBudget_IsPerSecond_AtAnyTickRate()
		{
			Assert.AreEqual(4096, NpcNavigation.PathNodesPerTickFor(NpcNavigation.DefaultPathNodesPerSecond, 1f / 30f));
			Assert.AreEqual(6144, NpcNavigation.PathNodesPerTickFor(NpcNavigation.DefaultPathNodesPerSecond, 1f / 20f));
			Assert.AreEqual(4096, NpcNavigation.PathNodesPerTickFor(0, 0f), "no budget and no clock: the default at 30 ticks a second");
			Assert.AreEqual(1, NpcNavigation.PathNodesPerTickFor(1, 1f / 30f), "never below a node a tick");
			Assert.AreEqual(4096, system.NodesPerTick, "the server's own budget at 30 ticks a second");

			using (var at20 = new NpcMovementSystem(1f / 20f, 0))
			{
				Assert.AreEqual(6144, at20.NodesPerTick, "no budget given: the default per second at the system's tick rate");
			}
		}

		/// <summary>
		/// A configured per-second budget is spread over the ticks of a second; the older per-tick key, when it is set and the
		/// per-second one is not, stays a fixed budget per tick, as it always was.
		/// </summary>
		[Test]
		public void AConfiguredPathBudget_PerSecondOrTheOlderPerTick()
		{
			int perSecond = NpcNavigation.PathNodesPerSecond;
			int perTick = NpcNavigation.PathNodesPerTick;
			try
			{
				NpcNavigation.PathNodesPerSecond = 60000;
				NpcNavigation.PathNodesPerTick = 0;
				Assert.AreEqual(2000, NpcNavigation.ResolvePathNodesPerTick(1f / 30f));
				Assert.AreEqual(3000, NpcNavigation.ResolvePathNodesPerTick(1f / 20f));

				NpcNavigation.PathNodesPerTick = 4096;
				Assert.AreEqual(4096, NpcNavigation.ResolvePathNodesPerTick(1f / 30f), "the per-tick key is honoured per tick");
				Assert.AreEqual(4096, NpcNavigation.ResolvePathNodesPerTick(1f / 20f), "whatever the tick rate");
			}
			finally
			{
				NpcNavigation.PathNodesPerSecond = perSecond;
				NpcNavigation.PathNodesPerTick = perTick;
			}
		}

		/// <summary>An agent's automatic re-search waits half a second at any tick rate: 15 ticks at 30 a second, 10 at 20.</summary>
		[Test]
		public void TheReplanInterval_IsHalfASecond_AtAnyTickRate()
		{
			Assert.AreEqual(15, NpcMovementSystem.ReplanIntervalTicksAt(1f / 30f));
			Assert.AreEqual(10, NpcMovementSystem.ReplanIntervalTicksAt(1f / 20f));
			Assert.AreEqual(15, system.ReplanIntervalTicks, "the system's own interval at 30 ticks a second");

			using (var at20 = new NpcMovementSystem(1f / 20f, 0))
			{
				Assert.AreEqual(10, at20.ReplanIntervalTicks);
			}
		}

		/// <summary>One tick as the brain's body step drives it.</summary>
		private void Step()
		{
			navigator.Submit(body.transform.position, Vector3.zero, holdOwn: false, mayTurn: true, float.NegativeInfinity);
			system.Tick();
		}

		private static float Across(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

		[Test]
		public void AWarp_SeatsTheAgentOnTheMesh_AndDropsItsPath()
		{
			Assert.That(navigator.Warp(At(-15f, 0f)), Is.True);
			Assert.That(navigator.IsOnNavMesh, Is.True);
			Assert.That(navigator.IsUsable, Is.True);
			Assert.That(Across(navigator.NextPosition, At(-15f, 0f)), Is.LessThan(0.05f));

			Assert.That(navigator.SetDestination(At(-10f, 0f)), Is.True);
			Assert.That(navigator.Warp(At(-20f, 5f)), Is.True);
			Assert.That(navigator.PathPending, Is.False, "a warp drops the request");
			Assert.That(navigator.HasPath, Is.False);
			Assert.That(Across(navigator.NextPosition, At(-20f, 5f)), Is.LessThan(0.05f));

			Assert.That(navigator.Warp(Origin + new Vector3(0f, Top, 0f)), Is.False, "the gap between the floors has no NavMesh");
			Assert.That(navigator.IsOnNavMesh, Is.False);
			Assert.That(navigator.SetDestination(At(-10f, 0f)), Is.False, "off the mesh it takes no path");
		}

		[Test]
		public void ARequest_IsPendingUntilItsSearchEnds_ThenTheBodyWalksAndArrives()
		{
			Assert.That(navigator.Warp(At(-22f, -5f)), Is.True);
			body.transform.position = navigator.NextPosition;
			Vector3 goal = At(-8f, 6f);
			float distance = Across(body.transform.position, goal);

			Assert.That(navigator.SetDestination(goal), Is.True);
			Assert.That(navigator.PathPending, Is.True, "the search runs on the tick, as the agent's did");
			Assert.That(navigator.HasPath, Is.False);

			Step();
			Assert.That(navigator.PathPending, Is.False);
			Assert.That(navigator.HasPath, Is.True);
			Assert.That(navigator.PathStatus, Is.EqualTo(NavMeshPathStatus.PathComplete));

			/* Until it stands, not merely until it is close: it brakes at its acceleration limit, so 0.1 m short of the goal it
			 * is still walking at about sqrt(2 * acceleration * 0.1) and comes to rest a few ticks later, on the goal. */
			int ticks = 1;
			while (ticks < 600 && (Across(body.transform.position, goal) > 0.1f || navigator.Velocity.sqrMagnitude > 0f))
			{
				Step();
				ticks++;
			}

			Assert.That(Across(body.transform.position, goal), Is.LessThan(0.1f), $"arrived after {ticks} ticks");
			Assert.That(body.transform.position.y, Is.EqualTo(Origin.y + Top).Within(0.05f), "standing on the ground the probe found");
			Assert.That(navigator.RemainingDistance, Is.LessThan(AIController.ARRIVAL_TOLERANCE));
			Assert.That(navigator.HasPath, Is.True, "the path is kept at the goal until it is reset, as the agent kept it");
			// Never faster than its top speed: at least the straight line's time at 4 m/s, plus the speed-up and the braking.
			Assert.That(ticks, Is.GreaterThanOrEqualTo(Mathf.FloorToInt(distance / navigator.Speed / TickDelta)));

			Step();
			Assert.That(navigator.Velocity.sqrMagnitude, Is.EqualTo(0f), "it stands at the goal");
			Assert.That(navigator.MeasuredTickSpeedSqr, Is.EqualTo(0f));
		}

		[Test]
		public void TheBody_TurnsTowardItsWalk_AtItsAngularSpeed()
		{
			Assert.That(navigator.Warp(At(-20f, 0f)), Is.True);
			body.transform.position = navigator.NextPosition;
			body.transform.rotation = Quaternion.LookRotation(Vector3.back);
			navigator.SetDestination(At(-10f, 0f));

			Step();
			Step();
			float turned = Quaternion.Angle(body.transform.rotation, Quaternion.LookRotation(Vector3.back));
			Assert.That(turned, Is.GreaterThan(0f));
			Assert.That(turned, Is.LessThanOrEqualTo(navigator.AngularSpeed * TickDelta * 2f + 0.01f), "never faster than its turn rate");

			for (int i = 0; i < 120; i++)
			{
				Step();
			}
			Vector3 facing = body.transform.forward;
			Assert.That(Vector3.Angle(new Vector3(facing.x, 0f, facing.z), Vector3.right), Is.LessThan(5f), "facing the way it walks");
		}

		[Test]
		public void HeldInPlace_TheWalkWaits_AndAPushStillMovesIt()
		{
			Assert.That(navigator.Warp(At(-20f, 0f)), Is.True);
			body.transform.position = navigator.NextPosition;
			navigator.SetDestination(At(-10f, 0f));
			Step();

			Vector3 before = body.transform.position;
			for (int i = 0; i < 10; i++)
			{
				navigator.Submit(body.transform.position, Vector3.zero, holdOwn: true, mayTurn: true, float.NegativeInfinity);
				system.Tick();
			}
			Assert.That(Across(body.transform.position, before), Is.LessThan(1e-3f), "rooted: it does not walk");
			Assert.That(navigator.HasPath, Is.True, "the path is kept for when the hold ends");

			navigator.Submit(body.transform.position, new Vector3(0f, 0f, 3f), holdOwn: true, mayTurn: true, float.NegativeInfinity);
			system.Tick();
			Assert.That(body.transform.position.z - before.z, Is.EqualTo(3f * TickDelta).Within(1e-3f), "a shove moves a held body");
		}

		[Test]
		public void AGoalOnUnconnectedGround_GivesAPartialPath_ThatEndsAtTheNearEdge()
		{
			Assert.That(navigator.Warp(At(-20f, 0f)), Is.True);
			body.transform.position = navigator.NextPosition;

			Assert.That(navigator.SetDestination(At(15f, 0f)), Is.True);
			Step();

			Assert.That(navigator.HasPath, Is.True);
			Assert.That(navigator.PathStatus, Is.EqualTo(NavMeshPathStatus.PathPartial));

			for (int i = 0; i < 600; i++)
			{
				Step();
			}
			Vector3 at = body.transform.position - Origin;
			Assert.That(at.x, Is.GreaterThan(-6.5f), "walked to the edge nearest the goal");
			Assert.That(at.x, Is.LessThan(-5f), "and no further: the gap has no mesh");
			Assert.That(navigator.RemainingDistance, Is.LessThan(AIController.ARRIVAL_TOLERANCE), "stranded at its partial end, as the stuck detector reads it");
		}

		[Test]
		public void AnOffMeshLink_IsSurfacedForTheBrain_AndTheWayGoesOnFromItsFarEnd()
		{
			NavMeshLinkData data = new NavMeshLinkData
			{
				startPosition = At(-6.5f, 0f),
				endPosition = At(6.5f, 0f),
				width = 0f,
				costModifier = -1f,
				bidirectional = true,
				area = 0,
				agentTypeID = 0,
			};
			NavMeshLinkInstance link = NavMesh.AddLink(data);
			Assert.That(link.valid, Is.True);
			links.Add(link);

			// The premise, from Unity's own path query: the link joins the floors now, without a NavMesh update in between.
			NavMeshPath unityPath = new NavMeshPath();
			Assume.That(NavMesh.CalculatePath(At(-15f, 0f), At(15f, 0f), NavMesh.AllAreas, unityPath) &&
				unityPath.status == NavMeshPathStatus.PathComplete, Is.True, "this editor connects a new link only on a later NavMesh update");

			Assert.That(navigator.Warp(At(-15f, 0f)), Is.True);
			body.transform.position = navigator.NextPosition;
			Vector3 goal = At(15f, 0f);
			Assert.That(navigator.SetDestination(goal), Is.True);
			Step();
			Assert.That(navigator.PathStatus, Is.EqualTo(NavMeshPathStatus.PathComplete), "the link joins the floors");
			Assert.That(navigator.RemainingDistance, Is.EqualTo(float.PositiveInfinity), "the corners stop at the link: no false arrival before it");

			int ticks = 0;
			while (ticks < 600 && !navigator.IsOnOffMeshLink)
			{
				Step();
				ticks++;
			}
			Assert.That(navigator.IsOnOffMeshLink, Is.True, "the body reached the link");
			navigator.GetCurrentOffMeshLink(out Vector3 start, out Vector3 end);
			Assert.That(Across(start, data.startPosition), Is.LessThan(0.6f));
			Assert.That(Across(end, data.endPosition), Is.LessThan(0.6f));
			Assert.That(Across(body.transform.position, start), Is.LessThan(0.05f), "placed on the link's start, where the walk of it begins");

			// While on the link the system leaves the body to the brain.
			Vector3 onLink = body.transform.position;
			Step();
			Assert.That(body.transform.position, Is.EqualTo(onLink));

			// The brain's walk ends by completing the link and placing the body at its far end.
			navigator.CompleteOffMeshLink();
			Assert.That(navigator.IsOnOffMeshLink, Is.False);
			Assert.That(Across(navigator.NextPosition, end), Is.LessThan(0.6f));
			body.transform.position = navigator.NextPosition;

			ticks = 0;
			while (ticks < 600 && Across(body.transform.position, goal) > 0.1f)
			{
				Step();
				ticks++;
			}
			Assert.That(Across(body.transform.position, goal), Is.LessThan(0.1f), "went on to the goal from the link's far end");
		}

		[Test]
		public void ParkedAgents_AreNotStepped_AndWakeOnTheBody()
		{
			Assert.That(navigator.Warp(At(-15f, 0f)), Is.True);
			body.transform.position = navigator.NextPosition;
			navigator.Enabled = false;
			Assert.That(navigator.IsUsable, Is.False);
			Assert.That(navigator.IsActiveAndEnabled, Is.False);

			Step();
			Assert.That(system.LastSteppedCount, Is.EqualTo(0), "a parked agent costs the tick nothing");

			body.transform.position = At(-18f, 3f);
			navigator.Enabled = true;
			Assert.That(navigator.IsUsable, Is.True);
			Assert.That(Across(navigator.NextPosition, At(-18f, 3f)), Is.LessThan(0.05f), "re-seated where the body stands, as enabling an agent does");
		}

		[Test]
		public void ReleasingTheSlot_LeavesTheNavigatorUnusable_AndKeepsItsSettings()
		{
			navigator.Speed = 2.5f;
			Assert.That(navigator.Warp(At(-15f, 0f)), Is.True);
			navigator.Release();

			Assert.That(navigator.HasSlot, Is.False);
			Assert.That(navigator.IsUsable, Is.False);
			Assert.That(navigator.SetDestination(At(-10f, 0f)), Is.False);
			Assert.That(navigator.Speed, Is.EqualTo(2.5f));
			Assert.That(system.Count, Is.EqualTo(0));

			Assert.That(navigator.Acquire(Physics.defaultPhysicsScene), Is.True);
			Assert.That(system.Count, Is.EqualTo(1));
			Assert.That(navigator.Warp(At(-15f, 0f)), Is.True);
		}

		[Test]
		public void ManyAgents_ReleasedOutOfOrder_KeepTheirOwnBodies()
		{
			var others = new List<NavWorldNavigator>();
			var bodies = new List<GameObject>();
			for (int i = 0; i < 5; i++)
			{
				GameObject other = new GameObject($"NpcMovementSystemTests.Other{i}");
				created.Add(other);
				bodies.Add(other);
				NavWorldNavigator n = new NavWorldNavigator(system, null, other.transform);
				Assert.That(n.Acquire(Physics.defaultPhysicsScene), Is.True);
				Assert.That(n.Warp(At(-24f + i * 2f, -8f)), Is.True);
				other.transform.position = n.NextPosition;
				n.SetDestination(At(-24f + i * 2f, 8f));
				others.Add(n);
			}
			others[1].Release();
			others[3].Release();

			for (int t = 0; t < 30; t++)
			{
				for (int i = 0; i < others.Count; i++)
				{
					others[i].Submit(bodies[i].transform.position, Vector3.zero, false, true, float.NegativeInfinity);
				}
				system.Tick();
			}

			for (int i = 0; i < others.Count; i++)
			{
				Vector3 at = bodies[i].transform.position - Origin;
				if (i == 1 || i == 3)
				{
					Assert.That(at.z, Is.EqualTo(-8f).Within(0.05f), $"body {i} gave its slot back and stands");
				}
				else
				{
					Assert.That(at.z, Is.GreaterThan(-7f), $"body {i} walks its own way");
					Assert.That(at.x, Is.EqualTo(-24f + i * 2f).Within(0.05f), $"body {i} stays on its own line");
				}
			}
		}

		[Test]
		public void AWarmTick_AllocatesNothing()
		{
			Assert.That(navigator.Warp(At(-22f, -5f)), Is.True);
			body.transform.position = navigator.NextPosition;
			navigator.SetDestination(At(-8f, 6f));
			for (int i = 0; i < 10; i++)
			{
				Step();
			}

			// A new search and a walk inside the measured ticks: path, steering, move, probe and write all run.
			navigator.SetDestination(At(-10f, -6f));
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 20; i++)
			{
				Step();
			}
			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.That(system.LastMovedCount, Is.EqualTo(1), "the measured ticks moved the body");
			Assert.That(allocated, Is.EqualTo(0), "the per-tick pipeline allocates no managed memory");
		}

		/// <summary>
		/// Long searches run in jobs find exactly the paths the same searches run in turn on the main thread find, and none of
		/// them ends later: over a wide floor full of pillars, from requests for many agents at once, with a budget that
		/// covers a search only over many ticks, one that covers about one, and the server's own.
		/// </summary>
		[TestCase(48)]
		[TestCase(1200)]
		[TestCase(NpcNavigation.DefaultPathNodesPerSecond / 30)]
		public void SearchesInJobs_FindTheSamePaths_AndNoneEndsLater(int nodesPerTick)
		{
			const float Side = 150f;
			Vector3 field = new Vector3(0f, 0f, 600f);
			AddPillaredField(field, Side);

			const int Agents = 24;
			using var inTurn = new NpcMovementSystem(TickDelta, nodesPerTick) { ParallelSearches = false };
			using var inJobs = new NpcMovementSystem(TickDelta, nodesPerTick);
			var random = new System.Random(nodesPerTick);
			var turnAgents = new NavWorldNavigator[Agents];
			var jobAgents = new NavWorldNavigator[Agents];
			Vector3 Anywhere() => At(0f, 0f) + field + new Vector3((float)(random.NextDouble() - 0.5) * (Side - 8f), 0f, (float)(random.NextDouble() - 0.5) * (Side - 8f));
			for (int i = 0; i < Agents; i++)
			{
				Vector3 from = Anywhere();
				turnAgents[i] = AgentAt(inTurn, from);
				jobAgents[i] = AgentAt(inJobs, from);
			}

			int compared = 0, sooner = 0, longest = 0;
			for (int round = 0; round < 4; round++)
			{
				for (int i = 0; i < Agents; i++)
				{
					Vector3 goal = Anywhere();
					Assert.That(turnAgents[i].SetDestination(goal), Is.True);
					Assert.That(jobAgents[i].SetDestination(goal), Is.True);
				}
				// The bodies are never submitted, so both stand where they were put and only the searches run.
				var turnEnded = new int[Agents];
				var jobEnded = new int[Agents];
				int left = Agents;
				for (int tick = 1; tick <= 20000 && left > 0; tick++)
				{
					inTurn.Tick();
					inJobs.Tick();
					left = 0;
					for (int i = 0; i < Agents; i++)
					{
						if (turnEnded[i] == 0 && !turnAgents[i].PathPending)
						{
							turnEnded[i] = tick;
						}
						if (jobEnded[i] == 0 && !jobAgents[i].PathPending)
						{
							jobEnded[i] = tick;
						}
						left += turnEnded[i] == 0 || jobEnded[i] == 0 ? 1 : 0;
					}
				}
				Assert.That(left, Is.Zero, "every search ended");
				for (int i = 0; i < Agents; i++)
				{
					Assert.That(jobEnded[i], Is.LessThanOrEqualTo(turnEnded[i]), $"agent {i}, round {round}: never later");
					sooner += jobEnded[i] < turnEnded[i] ? 1 : 0;
					longest = Math.Max(longest, AssertSamePath(inTurn, turnAgents[i], inJobs, jobAgents[i], $"agent {i}, round {round}"));
					compared++;
				}
			}
			TestContext.WriteLine($"{nodesPerTick} nodes a tick: {compared} paths compared, {sooner} ended sooner, longest corridor {longest}; " +
				$"{inJobs.SideBySideSearches} searches side by side, {inJobs.BetweenTickSlices} slices between ticks");
			Assert.That(inTurn.SideBySideSearches + inTurn.BetweenTickSlices, Is.Zero, "switched off, no job runs");
			Assert.That(inJobs.SideBySideSearches + inJobs.BetweenTickSlices, Is.GreaterThan(0), "the jobs were used");
			Assert.That(longest, Is.GreaterThan(10), "the field makes for long ways");
		}

		/// <summary>
		/// A NavMesh that goes while a search runs between two ticks: the engine waits for the job, and the request then ends
		/// one way or the other. The system can be thrown away with searches running.
		/// </summary>
		[Test]
		public void ASearchBetweenTicks_OutlivesNeitherItsNavMeshNorItsSystem()
		{
			Vector3 field = new Vector3(0f, 0f, 600f);
			AddPillaredField(field, 150f);
			NavMeshDataInstance instance = navMeshes[navMeshes.Count - 1];
			Vector3 from = At(-70f, -70f) + field, to = At(70f, 70f) + field;

			using (var doomed = new NpcMovementSystem(TickDelta, 16))
			{
				Assert.That(AgentAt(doomed, from).SetDestination(to), Is.True);
				doomed.Tick();
				Assert.That(doomed.BetweenTickSlices, Is.EqualTo(1), "a search is out when the system goes");
			}

			using var searching = new NpcMovementSystem(TickDelta, 16);
			NavWorldNavigator agent = AgentAt(searching, from);
			Assert.That(agent.SetDestination(to), Is.True);
			searching.Tick();
			Assert.That(searching.BetweenTickSlices, Is.EqualTo(1));
			navMeshes.RemoveAt(navMeshes.Count - 1);
			NavMesh.RemoveNavMeshData(instance);
			for (int i = 0; i < 4 && agent.PathPending; i++)
			{
				searching.Tick();
			}
			Assert.That(agent.PathPending, Is.False, "the request ended");
			Assert.That(agent.SetDestination(to) && TickedOnce(searching) && agent.HasPath, Is.False, "there is nothing left to walk on");
		}

		private static bool TickedOnce(NpcMovementSystem ticked)
		{
			ticked.Tick();
			return true;
		}

		private NavWorldNavigator AgentAt(NpcMovementSystem owner, Vector3 position)
		{
			var agentBody = new GameObject("NpcMovementSystemTests.Agent");
			created.Add(agentBody);
			var agent = new NavWorldNavigator(owner, null, agentBody.transform);
			Assert.That(agent.Acquire(Physics.defaultPhysicsScene), Is.True);
			// Inside a pillar there is no NavMesh within reach now and then: a few metres on there is.
			for (int i = 0; i < 8 && !agent.Warp(position + new Vector3(i * 0.7f, 0f, 0f)); i++)
			{
			}
			Assert.That(agent.IsOnNavMesh, Is.True);
			agentBody.transform.position = agent.NextPosition;
			return agent;
		}

		/// <summary>Compares two agents' paths node for node; the corridor's length.</summary>
		private static int AssertSamePath(NpcMovementSystem a, NavWorldNavigator agentA, NpcMovementSystem b, NavWorldNavigator agentB, string which)
		{
			Assert.That(agentB.HasPath, Is.EqualTo(agentA.HasPath), which);
			Assert.That(agentB.PathStatus, Is.EqualTo(agentA.PathStatus), which);
			Assert.That(agentB.RemainingDistance, Is.EqualTo(agentA.RemainingDistance), which);
			int count = agentA.State.CorridorCount;
			Assert.That(agentB.State.CorridorCount, Is.EqualTo(count), which);
			Assert.That((Vector3)agentB.State.PathEnd, Is.EqualTo((Vector3)agentA.State.PathEnd), which);
			for (int n = 0; n < count; n++)
			{
				Assert.That(b.GetCorridorNode(agentB.Dense, n) == a.GetCorridorNode(agentA.Dense, n), Is.True, $"{which}: node {n} of {count}");
			}
			return count;
		}

		/// <summary>A wide floor with a grid of unevenly turned pillars: thousands of polygons, and no straight ways.</summary>
		private void AddPillaredField(Vector3 centre, float side)
		{
			var sources = new List<NavMeshBuildSource>
			{
				new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(side, 1f, side), transform = Matrix4x4.identity, area = 0 },
			};
			for (float x = -side / 2f + 3f; x < side / 2f - 2f; x += 5f)
			{
				for (float z = -side / 2f + 3f; z < side / 2f - 2f; z += 5f)
				{
					sources.Add(new NavMeshBuildSource
					{
						shape = NavMeshBuildSourceShape.Box,
						size = new Vector3(2.2f, 4f, 1.4f),
						transform = Matrix4x4.TRS(new Vector3(x, 1.5f, z), Quaternion.Euler(0f, x * 37f + z * 53f, 0f), Vector3.one),
						area = 1,
					});
				}
			}
			NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
				new Bounds(Vector3.zero, new Vector3(side + 10f, 10f, side + 10f)), Vector3.zero, Quaternion.identity);
			created.Add(data);
			navMeshes.Add(NavMesh.AddNavMeshData(data, Origin + centre, Quaternion.identity));
		}
	}
}
