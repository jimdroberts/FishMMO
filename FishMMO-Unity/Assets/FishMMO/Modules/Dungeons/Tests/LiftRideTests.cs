using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Riding what moves, over a network: whoever stands on a lift, walks about on it, leans on it or on the wall beside it, or
	/// jumps on and off is corrected no more than somebody on the bare floor, and is never in anything solid.
	/// </summary>
	[TestFixture]
	public class LiftRideTests
	{
		private const float High = 8f;
		/// <summary>As deep in something solid as anybody may be: what the motor's own steps leave of a corner or a landing.</summary>
		private const float Deepest = 0.015f, Corner = 0.06f;

		/// <summary>What a player does with a lift.</summary>
		public enum Act { Stand, WalkAbout, LeanOnIt, LeanOnTheWall, AtItsEdge, JumpOnIt, OnAndOff, InItsWay }

		private static GameObject Block(Scene scene, string name, Vector3 low, Vector3 high)
		{
			var host = new GameObject(name);
			SceneManager.MoveGameObjectToScene(host, scene);
			host.transform.position = (low + high) * 0.5f;
			host.AddComponent<BoxCollider>().size = high - low;
			return host;
		}

		/// <summary>A pillar as dungeons have them: out of the floor to a gallery to the north, with a wall close to the south and one to the east.</summary>
		private static void Pillar(Scene scene) => Pillar(scene, true);

		private static void Pillar(Scene scene, bool lift)
		{
			Block(scene, "Floor", new Vector3(-12f, -1f, -12f), new Vector3(12f, 0f, 12f));
			Block(scene, "Gallery", new Vector3(-12f, High - 0.4f, 1.68f), new Vector3(12f, High, 12f));
			Block(scene, "Wall South", new Vector3(-12f, 0f, -4f), new Vector3(12f, 14f, -3f));
			Block(scene, "Wall East", new Vector3(1.75f, 0f, -12f), new Vector3(3f, 14f, 1.6f));
			if (lift)
			{
				Lift(scene, new Vector3(0f, 0.03f, 0f), new Vector3(3.2f, High, 3.2f), new Vector3(0f, High, 0f), 2.5f, 4f);
			}
		}

		/// <summary>A platform that goes across from one floor to another, along a wall.</summary>
		private static void Ferry(Scene scene)
		{
			Block(scene, "Near", new Vector3(-12f, -2f, -6f), new Vector3(-1.8f, 0f, 6f));
			Block(scene, "Far", new Vector3(13.8f, -2f, -6f), new Vector3(24f, 0f, 6f));
			Block(scene, "Pit", new Vector3(-12f, -9f, -6f), new Vector3(24f, -8f, 6f));
			Block(scene, "Wall", new Vector3(-12f, -9f, 1.7f), new Vector3(24f, 6f, 3f));
			Lift(scene, new Vector3(0f, 0.03f, 0f), new Vector3(3.4f, 1.1f, 3.2f), new Vector3(12f, 0f, 0f), 2.6f, 3f);
		}

		private static void Flat(Scene scene) => Pillar(scene, false);

		private static void Lift(Scene scene, Vector3 rest, Vector3 size, Vector3 way, float speed, float wait)
		{
			var host = new GameObject("Lift");
			host.SetActive(false);
			SceneManager.MoveGameObjectToScene(host, scene);
			host.transform.position = rest;
			BoxCollider box = host.AddComponent<BoxCollider>();
			box.center = new Vector3(0f, -size.y * 0.5f, 0f);
			box.size = size;
			host.AddComponent<Lift>().Configure(way, speed, 0.8f, new Bounds(box.center, size), null, true, wait);
			host.SetActive(true);
		}

		/// <summary>The keys held for an act, by where one stands to the platform one sees.</summary>
		private static RideInput Keys(Act act, Vector3 way, PredictedRide.Peer me, uint tick)
		{
			Vector3 deck = me.Lifts.Count > 0 ? me.Lifts[0].transform.position : new Vector3(0f, 0.03f, 0f), off = me.Feet - deck;
			bool aboard = Mathf.Abs(off.y) < 0.4f && Mathf.Abs(off.x) < 1.6f && Mathf.Abs(off.z) < 1.6f;
			Vector3 To(Vector3 at)
			{
				Vector3 left = at - me.Feet;
				left.y = 0f;
				return left.magnitude > 0.25f ? left : Vector3.zero;
			}
			switch (act)
			{
				case Act.WalkAbout:
					float turn = tick * 0.11f;
					return RideInput.Go(aboard ? To(deck + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn))) : Vector3.zero);
				case Act.LeanOnIt:
					return RideInput.Go(way);
				case Act.LeanOnTheWall:
					return RideInput.Go(way);
				case Act.JumpOnIt:
					return new RideInput { Jump = tick % 40u == 0u };
				case Act.OnAndOff:
					bool on = tick / 60u % 2u == 0u;
					Vector3 to = To(on ? deck : new Vector3(0f, 0f, -2.4f));
					return new RideInput { Way = to, Jump = to != Vector3.zero && tick % 20u == 0u };
				case Act.InItsWay:
					return RideInput.Go(me.Lifts.Count > 0 && off.y < -2.2f ? To(deck + new Vector3(0.3f, 0f, 0.2f)) : Vector3.zero);
				default:
					return RideInput.Stand;
			}
		}

		private static (Vector3 start, Vector3 way) Begin(Act act)
		{
			switch (act)
			{
				case Act.LeanOnIt: return (new Vector3(0f, 0.05f, -2.4f), Vector3.forward);
				case Act.LeanOnTheWall: return (new Vector3(0.6f, 0.1f, 0f), Vector3.right);
				case Act.AtItsEdge: return (new Vector3(-1.72f, 0.1f, 1.5f), Vector3.zero);
				case Act.InItsWay:
				case Act.OnAndOff: return (new Vector3(0f, 0.05f, -2.4f), Vector3.zero);
				default: return (new Vector3(0.3f, 0.1f, 0.2f), Vector3.zero);
			}
		}

		/// <summary>A thin deck on nothing that comes down to a hand above the floor.</summary>
		private static void Hanging(Scene scene)
		{
			Block(scene, "Floor", new Vector3(-12f, -1f, -12f), new Vector3(12f, 0f, 12f));
			Lift(scene, new Vector3(0f, 0.4f, 0f), new Vector3(3.2f, 0.3f, 3.2f), new Vector3(0f, 5f, 0f), 2.5f, 4f);
		}

		/// <summary>A block that goes along the floor up to a wall.</summary>
		private static void Ram(Scene scene)
		{
			Block(scene, "Floor", new Vector3(-12f, -1f, -12f), new Vector3(12f, 0f, 12f));
			Block(scene, "Wall", new Vector3(7.66f, 0f, -12f), new Vector3(9f, 6f, 12f));
			Lift(scene, new Vector3(0f, 2.03f, 0f), new Vector3(3.2f, 2f, 3.2f), new Vector3(6f, 0f, 0f), 2.5f, 3f);
		}

		private static Action<Scene> Place(string name)
		{
			switch (name)
			{
				case "Pillar": return Pillar;
				case "Ferry": return Ferry;
				case "Hanging": return Hanging;
				case "Ram": return Ram;
				default: return Flat;
			}
		}

		private static PredictedRide Start(string place, Act act, int roundTrip, int jitter = 0, float loss = 0f, int seed = 7)
		{
			(Vector3 start, Vector3 way) = Begin(act);
			if (act == Act.InItsWay && place == "Ram")
			{
				start = new Vector3(4.5f, 0.05f, 0.1f);
			}
			else if (act != Act.InItsWay && act != Act.LeanOnIt && act != Act.OnAndOff)
			{
				start.y += place == "Ram" ? 2f : place == "Hanging" ? 0.4f : 0f;
			}
			return new PredictedRide(Place(place), start, roundTrip, jitter, loss, seed, true) { Play = (me, tick) => Keys(act, way, me, tick) };
		}

		/// <summary>
		/// Never predicted with a lift at another tick than the server had it, and never in anything solid: but for a single tick,
		/// a hand's width at most, which is what the motor does to somebody who sprints round any corner.
		/// </summary>
		private static bool Clean(PredictedRide ride) => ride.Astray() == 0 && Mathf.Max(ride.Client.Deepest, ride.Server.Deepest) < (ride.LongestIn <= 1 ? Corner : Deepest);

		private static void AssertUncorrected(PredictedRide ride)
		{
			TestContext.WriteLine(ride.Words);
			Assert.IsTrue(ride.Unseen && Clean(ride), ride.Words);
		}

		[Test]
		public void WhateverOneDoesWithALift_IsPredictedAsTheServerRunsIt([Values("Pillar", "Ferry", "Hanging", "Ram")] string place, [Values(50, 150, 300)] int roundTrip)
		{
			var wrong = new List<string>();
			foreach (Act act in Enum.GetValues(typeof(Act)))
			{
				using PredictedRide ride = Start(place, act, roundTrip, 30);
				ride.Run(30f);
				TestContext.WriteLine($"{act}: {ride.Words}");
				if (!ride.Unseen || !Clean(ride))
				{
					wrong.Add($"{act}: {ride.Words}");
				}
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		/// <summary>How somebody holds the keys against a pillar that stands in their way.</summary>
		public enum Hold { StraightIn, AlongItLeft, AlongItRight, Sprinting, SprintingAlongIt, Jumping, NeverLettingGo }

		/// <summary>A pillar alone on a floor, open on all four sides.</summary>
		private static void Bare(Scene scene)
		{
			Block(scene, "Floor", new Vector3(-40f, -1f, -40f), new Vector3(40f, 0f, 40f));
			Lift(scene, new Vector3(0f, 0.03f, 0f), new Vector3(3.2f, High, 3.2f), new Vector3(0f, High, 0f), 2.5f, 4f);
		}

		/// <summary>
		/// The keys of one who runs at a pillar wherever it stands higher than they are, and steps back as it comes down; on
		/// <paramref name="touching"/> goes every tick they stand against it.
		/// </summary>
		private static RideInput Against(Hold hold, Lift pillar, PredictedRide.Peer me, uint tick, Action touching)
		{
			Vector3 deck = pillar.transform.position, local = Quaternion.Inverse(pillar.transform.rotation) * (me.Feet - deck);
			bool raised = local.y < -1.8f;
			var beside = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - 1.6f), 0f, Mathf.Max(0f, Mathf.Abs(local.z) - 1.6f));
			if (local.y < -1f && beside.magnitude < PredictedRide.Radius + 0.03f)
			{
				touching();
			}
			Vector3 way = deck - me.Feet;
			way.y = 0f;
			if (hold != Hold.NeverLettingGo && !raised)
			{
				return RideInput.Go(way.magnitude < 3.2f ? way.magnitude > 0.05f ? -way : Vector3.back : Vector3.zero);
			}
			float slant = hold == Hold.AlongItLeft || hold == Hold.NeverLettingGo ? 55f : hold == Hold.AlongItRight ? -55f : hold == Hold.SprintingAlongIt ? 50f : 0f;
			return new RideInput
			{
				Way = way.magnitude > 0.2f ? Quaternion.Euler(0f, slant, 0f) * way : Vector3.zero,
				Jump = hold == Hold.Jumping && tick % 15u == 0u,
				Sprint = hold == Hold.Sprinting || hold == Hold.SprintingAlongIt,
			};
		}

		/// <summary>From all sides and at its corners, straight, along it, running and jumping: a pillar is a wall, whether it stands, rises or sinks.</summary>
		[Test]
		public void HeldAgainstAPillar_NobodyGetsIntoIt([Values] Hold hold, [Values(50, 150, 300)] int roundTrip)
		{
			var wrong = new List<string>();
			// Straight in, each side and corner is a way of its own; along it one goes round them all.
			int ways = hold == Hold.StraightIn || hold == Hold.Sprinting || hold == Hold.Jumping ? 8 : 2;
			for (int way = 0; way < ways; way++)
			{
				int touched = 0;
				Vector3 from = Quaternion.Euler(0f, way * 45f, 0f) * new Vector3(0.4f, 0.05f, -3.4f);
				using var ride = new PredictedRide(Bare, from, roundTrip, 30, 0f, 7 + way, true);
				ride.Play = (me, tick) => Against(hold, me.Lifts[0], me, tick, () => touched++);
				ride.Run(ways == 8 ? 18f : 50f);
				TestContext.WriteLine($"{hold} from {way * 45}: against it on {touched} ticks; {ride.Words}");
				if (!ride.Unseen || !Clean(ride) || touched < 60)
				{
					wrong.Add($"{hold} from {way * 45}: against it on {touched} ticks; {ride.Words}");
				}
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		[Test]
		public void LosingInputOnALift_MovesNobody([Values("Pillar", "Ferry", "Hanging")] string place)
		{
			using PredictedRide ride = Start(place, Act.Stand, 150, 30);
			for (int i = 0; i < 20; i++)
			{
				ride.LoseInput(1 + i % 4);
				ride.Run(1.5f);
			}
			AssertUncorrected(ride);
		}

		[Test]
		public void WithPacketsLost_ARideIsCorrectedLessThanAWalkOnTheFlat([Values(50, 150, 300)] int roundTrip)
		{
			(float share, float far) Lossy(Act act, params string[] places)
			{
				int corrections = 0, moving = 0;
				float far = 0f;
				foreach (string place in places)
				{
					for (int seed = 1; seed <= 4; seed++)
					{
						using PredictedRide ride = Start(place, act, roundTrip, 30, 0.02f, seed);
						ride.Run(30f);
						corrections += ride.Reconciles;
						moving += ride.Client.Moving;
						far = Mathf.Max(far, ride.Client.Farthest);
						Assert.IsTrue(Clean(ride), $"{place}: {ride.Words}");
					}
				}
				TestContext.WriteLine($"{string.Join(", ", places)} {act}: {corrections} corrections in {moving} ticks of moving, at most {far:0.000} m");
				return (corrections / (float)Mathf.Max(1, moving), far);
			}
			(float walked, float astray) = Lossy(Act.WalkAbout, "Flat");
			(float ridden, float off) = Lossy(Act.Stand, "Pillar", "Ferry", "Hanging");
			Assert.Less(ridden, walked);
			Assert.Less(off, astray);
		}

		[Test]
		public void EveryKindOfPlatform_CarriesWithoutACorrection([Values(MoverKinds.Ferry, MoverKinds.Riser, MoverKinds.Stones, MoverKinds.Slabs)] MoverKinds kind)
		{
			(DungeonPlan plan, DungeonMover mover) = DungeonMoverTests.Over(kind, 3, 4);
			using var ride = new PredictedRide(scene => DungeonMoverTests.Stand(plan, mover, scene), plan.Stand(mover.From) + Vector3.up * 0.05f, 150, 30, compiled: true);
			bool on = false;
			ride.Play = (me, tick) =>
			{
				Vector3 off = me.Lifts[0].transform.position - me.Feet;
				bool near = Mathf.Abs(off.y) < 0.15f && Mathf.Abs(off.x) < 5.2f;
				off.y = 0f;
				on |= off.magnitude < 0.4f && me.Body.Grounded;
				return RideInput.Go(on || near && off.magnitude > 0.2f ? off : Vector3.zero);
			};
			ride.Run(50f);
			AssertUncorrected(ride);
			Assert.IsTrue(on, "got on it");
		}

		private static DungeonPlan made;
		private static DungeonMesh stone;
		private static DungeonLift lift;

		/// <summary>Lays the dungeon once for all of the tests.</summary>
		private static void Make()
		{
			if (made != null)
			{
				return;
			}
			string theme = DungeonThemes.Themes[0].Name;
			for (ulong seed = 1; made == null; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { Lifts = 4, MainRooms = 7, SideRooms = 2, Floors = 3 }, seed);
				List<DungeonLift> lifts = DungeonLifts.Of(plan);
				if (lifts.Count > 0)
				{
					made = plan;
					lift = lifts[0];
				}
			}
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.Theme = theme;
			List<DungeonKit> kits = DungeonAssembler.Kits(design, made, new List<string>());
			stone = DungeonAssembler.Plain(DungeonPlacer.Place(made, DungeonKit.Snapshot(kits)), kits);
			Object.DestroyImmediate(design);
		}

		/// <summary>A dungeon as it is generated, with its walls and floors, and its lifts as its building stands them up where nobody looks at it.</summary>
		private static void Generated(Scene scene)
		{
			Make();
			var root = new GameObject("Dungeon");
			SceneManager.MoveGameObjectToScene(root, scene);
			foreach (DungeonCollision part in stone.Collision)
			{
				if (part.Triangles.Count > 0)
				{
					var solid = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
					solid.SetVertices(part.Positions);
					solid.SetTriangles(part.Triangles, 0);
					var host = new GameObject("Stone");
					host.transform.SetParent(root.transform, false);
					host.AddComponent<MeshCollider>().sharedMesh = solid;
				}
			}
			var building = new GameObject("Building");
			building.SetActive(false);
			building.transform.SetParent(root.transform, false);
			DungeonLayout layout = ScriptableObject.CreateInstance<DungeonLayout>();
			layout.PlanBytes = DungeonPlanCodec.Write(made);
			DungeonBuilding stood = building.AddComponent<DungeonBuilding>();
			stood.Design = layout;
			stood.Unseen = true;
			building.SetActive(true);
			stood.Raise(true);
			Assert.IsTrue(stood.enabled, "a building nobody looks at is still there");
			Assert.AreEqual(DungeonLifts.Of(made).Count, stood.GetComponentsInChildren<Lift>().Length, "its lifts");
		}

		/// <param name="leans">Holds the key towards the gallery's edge as the lift goes up past it.</param>
		[Test]
		public void ALiftOfAGeneratedDungeon_TakesAPlayerUp([Values(50, 150, 300)] int roundTrip, [Values(false, true)] bool leans)
		{
			Make();
			Vector3 head = DungeonPlan.World(lift.Head), foot = lift.Rest, against = Sides.Out(lift.Side);
			using var ride = new PredictedRide(Generated, foot - against * 2f + Vector3.up * 0.05f, roundTrip, 30, compiled: true);
			bool there = false, up = false;
			ride.Play = (me, tick) =>
			{
				Lift own = me.Lifts.OrderBy(one => (one.NearEnd - foot).sqrMagnitude).First();
				Vector3 deck = own.transform.position, at = me.Feet;
				bool aboard = Mathf.Abs(at.y - deck.y) < 0.3f && Mathf.Abs(at.x - deck.x) < 1.6f && Mathf.Abs(at.z - deck.z) < 1.6f;
				up |= aboard && deck.y > head.y - 0.05f;
				there |= Mathf.Abs(at.y - head.y) < 0.1f && !aboard;
				Vector3 to = there ? Vector3.zero : up ? head - at : deck.y < foot.y + 0.02f ? deck - at : leans && aboard && deck.y > head.y - 1.6f ? against : Vector3.zero;
				to.y = 0f;
				return RideInput.Go(to.magnitude > 0.2f ? to : Vector3.zero);
			};
			ride.Run(40f);
			AssertUncorrected(ride);
			Assert.IsTrue(there, $"up where it leads: {ride.Client.Feet} of {head}");
		}

		/// <summary>The same with a dungeon's own walls and galleries round the pillar, where one can be caught between them.</summary>
		[Test]
		public void HeldAgainstAPillarOfAGeneratedDungeon_NobodyGetsIntoItOrTheWalls([Values] Hold hold, [Values(150, 300)] int roundTrip)
		{
			Make();
			Vector3 foot = lift.Rest;
			int touched = 0;
			using var ride = new PredictedRide(Generated, foot - Sides.Out(lift.Side) * 2.2f + Vector3.up * 0.05f, roundTrip, 30, compiled: true);
			ride.Play = (me, tick) => Against(hold, me.Lifts.OrderBy(one => (one.NearEnd - foot).sqrMagnitude).First(), me, tick, () => touched++);
			ride.Run(40f);
			TestContext.WriteLine($"against it on {touched} ticks");
			AssertUncorrected(ride);
			Assert.Greater(touched, 60, "was against it");
		}

		/// <summary>Up and down with one key held all the way, in each direction: against the gallery, along the walls, or off the edge.</summary>
		[Test]
		public void RidingALiftOfAGeneratedDungeon_WithAKeyHeld_NobodyGetsIntoTheWalls([Values(0, 45, 90, 135, 180, 225, 270, 315)] int turn, [Values(150, 300)] int roundTrip)
		{
			Make();
			Vector3 foot = lift.Rest, way = Quaternion.Euler(0f, turn, 0f) * Sides.Out(lift.Side);
			int riding = 0;
			using var ride = new PredictedRide(Generated, foot + Vector3.up * 0.05f, roundTrip, 30, compiled: true);
			ride.Play = (me, tick) =>
			{
				Vector3 deck = me.Lifts.OrderBy(one => (one.NearEnd - foot).sqrMagnitude).First().transform.position, off = deck - me.Feet;
				bool aboard = Mathf.Abs(off.y) < 0.3f && Mathf.Abs(off.x) < 1.75f && Mathf.Abs(off.z) < 1.75f;
				bool under = deck.y > foot.y + 0.3f;
				riding += aboard && under ? 1 : 0;
				off.y = 0f;
				// Waits in the middle until it leaves, then leans.
				return RideInput.Go(aboard && !under ? off.magnitude > 0.2f ? off : Vector3.zero : aboard ? way : Vector3.zero);
			};
			ride.Run(40f);
			TestContext.WriteLine($"rode it on {riding} ticks");
			AssertUncorrected(ride);
			Assert.Greater(riding, 5, "rode it");
		}
	}
}
