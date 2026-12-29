using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>A camera's way through a dungeon: from the entrance to the boss, smooth, never too quick, and at rest at its end.</summary>
	public class DungeonFlightTests
	{
		private static readonly Vector3[] Corner = { Vector3.zero, new Vector3(0f, 0f, 30f), new Vector3(30f, 0f, 30f), new Vector3(30f, 5f, 60f) };

		private static List<(Vector3 at, Quaternion look)> Poses(CinematicWay way, float each = 1f / 60f)
		{
			var poses = new List<(Vector3, Quaternion)>();
			for (float t = 0f; t <= way.Seconds; t += each)
			{
				way.Pose(t, out Vector3 at, out Quaternion look);
				poses.Add((at, look));
			}
			return poses;
		}

		[Test]
		public void AWay_GoesFromItsStartToItsEnd_AndRestsThere()
		{
			var way = new CinematicWay(Corner, 4f);
			Assert.AreEqual(0f, way.Seconds - way.Arrives, 0.001f, "it was asked for no turn");
			way.Pose(-5f, out Vector3 before, out _);
			way.Pose(way.Seconds + 5f, out Vector3 after, out _);
			Assert.Less(Vector3.Distance(before, Corner[0]), 0.01f);
			Assert.Less(Vector3.Distance(after, Corner[3]), 0.01f);
			Assert.AreEqual(30f + 30f + Mathf.Sqrt(925f), way.Length, 0.2f);
		}

		[Test]
		public void AWay_NeverJumps_AndTurnsNoFasterThanOneCanFollow()
		{
			var way = new CinematicWay(CinematicWay.Smooth(new CinematicWayPoints(Corner).Fine, 15f), 4f, 1f, 0f, 200f);
			List<(Vector3 at, Quaternion look)> poses = Poses(way);
			for (int i = 1; i < poses.Count; i++)
			{
				Assert.Less(Vector3.Distance(poses[i - 1].at, poses[i].at) * 60f, 4.3f, $"too fast at {i / 60f:0.0} s");
				Assert.Less(Quaternion.Angle(poses[i - 1].look, poses[i].look) * 60f, 90f, $"it turns too fast at {i / 60f:0.0} s");
			}
		}

		[Test]
		public void AWay_KeepsToTheLongestItMayTake()
		{
			var free = new CinematicWay(Corner, 2f);
			var hurried = new CinematicWay(Corner, 2f, 1f, 20f);
			Assert.Greater(free.Arrives, 40f);
			// Setting off and coming to rest take what they take.
			Assert.That(hurried.Arrives, Is.InRange(17f, 25f));
		}

		[Test]
		public void InADungeonBuiltLarger_TheSameWayTakesAsLong()
		{
			var usual = new CinematicWay(Corner, 4f);
			var large = new CinematicWay(Corner.Select(p => p * 2f).ToArray(), 4f, 2f);
			Assert.AreEqual(usual.Arrives, large.Arrives, usual.Arrives * 0.05f);
		}

		[Test]
		public void AWay_SaysWhenItPassesAPlace()
		{
			var way = new CinematicWay(Corner, 4f);
			float when = way.Passes(new Vector3(1f, 1f, 15f), 1.9f, 2.6f);
			way.Pose(when, out Vector3 at, out _);
			Assert.That(at.z, Is.InRange(12.5f, 15f));
			Assert.AreEqual(-1f, way.Passes(new Vector3(1f, 9f, 15f), 1.9f, 2.6f), "that is another floor");
		}

		[Test]
		public void TheWayThroughADungeon_IsAWalk_FromTheEntranceToTheBoss([Values(1f, 1.6f, 3f)] float detour)
		{
			foreach (DungeonPreset preset in DungeonPresets.All)
			{
				for (ulong seed = 1; seed <= 4; seed++)
				{
					DungeonPlan plan = DungeonGenerator.Generate(preset.Make(), seed);
					List<Cell> cells = DungeonFlightPath.Cells(plan, detour), direct = DungeonFlightPath.Cells(plan, 1f);
					string where = $"{preset.Name} {seed}";
					Assert.AreEqual(plan.StartSpace, plan[cells[0]].Space, where);
					Assert.AreEqual(plan.BossSpace, plan[cells[cells.Count - 1]].Space, where);
					Assert.GreaterOrEqual(cells.Count, direct.Count, where);
					// Steps between flights are walked cell by cell; a little is added where stairs are.
					Assert.LessOrEqual(cells.Count, direct.Count * detour * 1.25f + 12f, where);
					for (int i = 1; i < cells.Count; i++)
					{
						int across = Mathf.Abs(cells[i].X - cells[i - 1].X) + Mathf.Abs(cells[i].Z - cells[i - 1].Z);
						Assert.IsTrue(across <= 4 && Mathf.Abs(cells[i].Y - cells[i - 1].Y) <= 1, $"{where}: from {cells[i - 1]} to {cells[i]}");
					}
				}
			}
		}

		[Test]
		public void TheFlightThroughADungeonOfGreatAreas_GoesThroughEach_AndEndsWithTheBoss([Values(2UL, 5UL, 9UL)] ulong seed)
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 10, SideRooms = 4, Floors = 6, Areas = 2 }, seed);
			List<DungeonFlightPath.TourHall> halls = DungeonFlightPath.Halls(plan);
			CollectionAssert.AreEquivalent(plan.Spaces.Where(space => AreaDesign.OfPreset(space.Preset) != null).Select(space => space.Id).Append(plan.BossSpace), halls.Select(hall => hall.Space.Id));
			Assert.AreEqual(plan.BossSpace, halls[halls.Count - 1].Space.Id);
			for (int i = 0; i < halls.Count; i++)
			{
				Assert.AreEqual(halls[i].Space.Id, plan[halls[i].In].Space);
				Assert.AreEqual(halls[i].Space.Id, plan[halls[i].Out].Space);
				Assert.AreEqual(halls[i].In, halls[i].Before[halls[i].Before.Count - 1]);
				if (i > 0)
				{
					Assert.AreEqual(halls[i - 1].Out, halls[i].Before[0], "it goes on from where it left the hall before");
				}
			}
		}

		[Test]
		public void AFilm_LeavesOutWhatLiesBetweenItsPieces_AndIsDarkWhereItCuts()
		{
			var pieces = new List<(float from, float to)> { (0f, 10f), (25f, 40f), (60f, 65f) };
			Assert.AreEqual(4f, DungeonFilmStage.OnTheWay(pieces, 4f, out float bright), 0.001f);
			Assert.AreEqual(1f, bright, 0.001f);
			Assert.AreEqual(10f, DungeonFilmStage.OnTheWay(pieces, 10f, out bright), 0.001f);
			Assert.AreEqual(0f, bright, 0.001f);
			Assert.AreEqual(30f, DungeonFilmStage.OnTheWay(pieces, 15f, out bright), 0.001f);
			Assert.AreEqual(1f, bright, 0.001f);
			Assert.AreEqual(65f, DungeonFilmStage.OnTheWay(pieces, 99f, out bright), 0.001f, "it rests at its end");
			Assert.AreEqual(1f, bright, 0.001f);
			float last = -1f;
			for (float second = 0f; second <= 30f; second += 0.1f)
			{
				float now = DungeonFilmStage.OnTheWay(pieces, second, out _);
				Assert.Greater(now, last - 0.001f);
				Assert.IsTrue(pieces.Any(piece => now >= piece.from - 0.001f && now <= piece.to + 0.001f), $"second {second} shows {now}");
				last = now;
			}
		}

		[Test]
		public void AFilm_StaysUnderItsSize()
		{
			foreach (float seconds in new[] { 5f, 60f, 300f })
			{
				Assert.Less(DungeonFilm.KilobitsFor(seconds, 50) * seconds / 8000f, 50f);
			}
			Assert.AreEqual("The Low Halls", DungeonFilmView.DungeonFilmName("The Low/Halls"));
			Assert.AreEqual("Dungeon", DungeonFilmView.DungeonFilmName("/"));
		}

		[Test]
		public void TheSplineInTheScene_KeepsTheEndsOfTheWay()
		{
			List<Vector3> fine = new CinematicWayPoints(Corner).Fine, knots = DungeonFilmView.Knots(fine, 1.5f);
			Assert.AreEqual(fine[0], knots[0]);
			Assert.AreEqual(fine[fine.Count - 1], knots[knots.Count - 1]);
			for (int i = 1; i < knots.Count; i++)
			{
				Assert.That(Vector3.Distance(knots[i - 1], knots[i]), Is.InRange(0.5f, 2.5f));
			}
		}

		/// <summary>A line's points a tenth of a metre apart.</summary>
		private sealed class CinematicWayPoints
		{
			public readonly List<Vector3> Fine = new List<Vector3>();

			public CinematicWayPoints(Vector3[] line)
			{
				for (int i = 0; i + 1 < line.Length; i++)
				{
					int steps = Mathf.RoundToInt(Vector3.Distance(line[i], line[i + 1]) / 0.1f);
					for (int k = 0; k < steps; k++)
					{
						Fine.Add(Vector3.Lerp(line[i], line[i + 1], k / (float)steps));
					}
				}
				Fine.Add(line[line.Length - 1]);
			}
		}
	}
}
