using System;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.UnitTests.WorldDesign
{
	/// <summary>The ground of a dungeon entrance that brings its own architecture: it is kept with the plan and cut once and for all.</summary>
	[TestFixture]
	public class DungeonEntranceRoomTests
	{
		private static readonly DungeonEntranceRoom Porch = new DungeonEntranceRoom { Half = 5.5f, Front = 5f, Rear = 8f, Bed = 1.5f, Into = 2.2f, WayHalf = 2.5f, WayLong = 5f, Scale = 1f };
		private static readonly DungeonEntranceRoom Stair = new DungeonEntranceRoom { Half = 6f, Front = 4.5f, Rear = 14f, Into = 11f, WayHalf = 2.5f, WayLong = 5f, PitHalf = 2.6f, PitLong = 10.2f, PitDeep = 5.6f, Scale = 1f };

		private static DungeonEntranceShaper.Plan PlanOf(DungeonEntranceGround ground, DungeonEntranceRoom room, float yaw = 33f) => new DungeonEntranceShaper.Plan
		{
			Threshold = new Vector3(12f, 10f, -7f), Yaw = yaw, Floor = 10f, Rise = 6f, Scale = room.Scale, Ground = ground, Room = room,
		};

		private static (float U, float V) Local(in DungeonEntranceShaper.Plan plan, float x, float z)
		{
			Vector3 out3 = plan.Outward;
			Vector2 o = new Vector2(out3.x, out3.z), p = new Vector2(x - plan.Threshold.x, z - plan.Threshold.z);
			return (Vector2.Dot(p, o), Vector2.Dot(p, new Vector2(o.y, -o.x)));
		}

		[Test]
		public void APlanKeepsItsRoom()
		{
			foreach (DungeonEntranceRoom room in new[] { Porch, Stair })
			{
				DungeonEntranceShaper.Plan plan = PlanOf(DungeonEntranceGround.Level, room);
				Assert.That(DungeonEntranceShaper.Plan.TryFrom(plan.ToValues(), out DungeonEntranceShaper.Plan read), Is.True);
				Assert.That(read, Is.EqualTo(plan));
			}
		}

		[Test]
		public void APlanWithoutARoomIsKeptAsBefore()
		{
			DungeonEntranceShaper.Plan plan = PlanOf(DungeonEntranceGround.Hill, Porch);
			plan.Room = null;
			float[] values = plan.ToValues();
			Assert.That(values, Has.Length.EqualTo(8));
			Assert.That(DungeonEntranceShaper.Plan.TryFrom(values, out DungeonEntranceShaper.Plan read), Is.True);
			Assert.That(read.Room, Is.Null);
			Assert.That(DungeonEntranceShaper.Plan.TryFrom(new float[] { 1, 0, 0, 0, 0, 0, 0 }, out read), Is.True, "the first format, still in older scenes");
			Assert.That(read.Scale, Is.EqualTo(1f));
		}

		[TestCase(DungeonEntranceGround.Hill)]
		[TestCase(DungeonEntranceGround.Cliff)]
		[TestCase(DungeonEntranceGround.Level)]
		public void TheCutIsMadeOnce_AndLeavesTheEntranceItsRoom(DungeonEntranceGround ground)
		{
			DungeonEntranceShaper.Plan plan = PlanOf(ground, Porch);
			// A slope up behind the threshold, or a gentle one across level ground.
			Func<float, float, float> land = (x, z) =>
			{
				(float u, float v) = Local(plan, x, z);
				return ground == DungeonEntranceGround.Level ? 10f + 0.1f * v - 0.05f * u : u > 0f ? 10f - 0.04f * u : 10f - 0.8f * u;
			};
			Rect area = DungeonEntranceShaper.CutArea(plan);
			for (float x = area.xMin; x <= area.xMax; x += 0.7f)
			{
				for (float z = area.yMin; z <= area.yMax; z += 0.7f)
				{
					float height = land(x, z), once = DungeonEntranceShaper.CutHeight(plan, x, z, height);
					Assert.That(DungeonEntranceShaper.CutHeight(plan, x, z, once), Is.EqualTo(once), $"cut again at ({x:0.0}, {z:0.0})");
					(float u, float v) = Local(plan, x, z);
					v = Mathf.Abs(v);
					if (v <= Porch.Half && u <= Porch.Front && u >= (ground == DungeonEntranceGround.Level ? -Porch.Rear : -Porch.Into))
					{
						Assert.That(once, Is.EqualTo(plan.Floor).Within(1e-4f), $"level at u {u:0.0}, v {v:0.0}");
					}
					if (v <= Porch.WayHalf && u <= 0f && u >= -(Porch.Into + Porch.WayLong))
					{
						Assert.That(once, Is.LessThanOrEqualTo(plan.Floor + 1e-4f), $"the way in at u {u:0.0}, v {v:0.0}");
					}
				}
			}
			foreach (Vector2 edge in new[] { new Vector2(area.xMin, area.yMin), new Vector2(area.xMax, area.yMax), new Vector2(area.xMin, area.center.y), new Vector2(area.center.x, area.yMax) })
			{
				Assert.That(DungeonEntranceShaper.CutHeight(plan, edge.x, edge.y, land(edge.x, edge.y)), Is.EqualTo(land(edge.x, edge.y)).Within(1e-3f), "the cut ends inside its area");
			}
		}

		[TestCase(0.5f)]
		[TestCase(1f)]
		[TestCase(DungeonEntranceShaper.MaxPitSpacing)]
		public void ThePitIsOpenOverItsWholeStair_AndNoWiderThanItsRimHides(float spacing)
		{
			DungeonEntranceShaper.Plan plan = PlanOf(DungeonEntranceGround.Level, Stair);
			Rect area = DungeonEntranceShaper.CutArea(plan);
			int open = 0;
			for (float x = area.xMin; x <= area.xMax; x += 0.31f)
			{
				for (float z = area.yMin; z <= area.yMax; z += 0.31f)
				{
					(float u, float v) = Local(plan, x, z);
					bool inside = DungeonEntranceShaper.InPit(plan, x, z, spacing);
					open += inside ? 1 : 0;
					if (Mathf.Abs(v) <= Stair.PitHalf && u <= 0f && u >= -Stair.PitLong)
					{
						Assert.That(inside, Is.True, $"ground over the stair at u {u:0.0}, v {v:0.0}");
					}
					if (Mathf.Abs(v) > Stair.PitHalf + spacing || u > spacing || u < -Stair.PitLong - spacing)
					{
						Assert.That(inside, Is.False, $"a hole beside the pit at u {u:0.0}, v {v:0.0}");
					}
				}
			}
			Assert.That(open, Is.Positive);
			Assert.That(DungeonEntranceShaper.InPit(PlanOf(DungeonEntranceGround.Hill, Porch), 12f, -7f, spacing), Is.False, "one without a stair digs none");
		}

		[Test]
		public void ARoomHoldsWhatIsNoLarger()
		{
			DungeonEntranceRoom wide = Porch, pit = Porch;
			wide.Half += 1f;
			pit.PitDeep = 5f;
			Assert.That(Porch.Holds(Porch), Is.True);
			Assert.That(wide.Holds(Porch), Is.True);
			Assert.That(Porch.Holds(wide), Is.False);
			Assert.That(Porch.Holds(pit), Is.False);
			Assert.That(pit.Holds(Porch), Is.False);
		}

		[Test]
		public void LevelGroundThatFallsTooMuchTakesNoEntrance()
		{
			Assert.That(DungeonEntranceShaper.Seat((x, z) => 10f + 0.05f * x, new Vector3(0f, 10f, 0f), 45f, null, DungeonEntranceGround.Level, Porch, out DungeonEntranceShaper.Plan plan, out string problem), Is.True, problem);
			Assert.That(plan.Threshold.y, Is.EqualTo(plan.Floor));
			Assert.That(DungeonEntranceShaper.Seat((x, z) => 10f + 0.9f * x, new Vector3(0f, 10f, 0f), 45f, null, DungeonEntranceGround.Level, Porch, out _, out problem), Is.False);
			Assert.That(problem, Is.Not.Empty);
		}
	}
}
