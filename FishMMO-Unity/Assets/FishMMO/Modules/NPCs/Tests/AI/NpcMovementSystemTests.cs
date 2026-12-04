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

			system = new NpcMovementSystem(TickDelta, NpcNavigation.DefaultPathNodesPerTick);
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
	}
}
