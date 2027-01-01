using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FishMMO.Client.Dungeons;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>A dungeon's map says what its plan says: floor where one walks, rock where there is nothing, and no word of a hidden room.</summary>
	[TestFixture]
	public class DungeonFloorMapTests
	{
		private static readonly Vector3 Origin = new Vector3(300f, -40f, 120f);

		private static DungeonPlan Drawn(ulong seed, int secrets = 2) => DungeonGenerator.Generate(new DungeonSettings { MainRooms = 8, SideRooms = 4, Floors = 3, LockedDoors = 2, SecretRooms = secrets }, seed);

		private static Color32[] Picture(DungeonFloorMap map, int floor)
		{
			var into = new Color32[map.Picture.x * map.Picture.y];
			for (IEnumerator painting = map.Paint(floor, into); painting.MoveNext();)
			{
			}
			return into;
		}

		/// <summary>The middle of a square, or the pixel beside it that no line across a flight runs over.</summary>
		private static Color32 Middle(DungeonFloorMap map, Color32[] picture, int x, int z) => picture[(z * map.Grain + map.Grain / 2) * map.Picture.x + x * map.Grain + map.Grain / 2];

		private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

		private static Vector3 Stand(DungeonFloorMap map, Cell cell) => Origin + new Vector3(cell.X + 0.5f, 0f, cell.Z + 0.5f) * DungeonPlan.CellSize + Vector3.up * (cell.Y * DungeonPlan.StoreyHeight + 0.1f);

		[Test]
		public void EveryRoomIsDrawn_AndRockIsRock_AndAHiddenRoomIsNotGivenAway()
		{
			int hidden = 0, drawn = 0;
			for (ulong seed = 1; seed <= 12; seed++)
			{
				DungeonPlan plan = Drawn(seed);
				var map = new DungeonFloorMap(plan, "Test", Origin, 1f, false);
				for (int floor = 0; floor < map.Floors; floor++)
				{
					Color32[] picture = Picture(map, floor);
					for (int z = 0; z < map.Along; z++)
					{
						for (int x = 0; x < map.Across; x++)
						{
							Vector3 at = new Vector3(map.Area.xMin + (x + 0.5f) * map.Square, Origin.y + floor * DungeonPlan.StoreyHeight + 0.1f, map.Area.yMin + (z + 0.5f) * map.Square);
							var cell = new Cell(Mathf.FloorToInt((at.x - Origin.x) / DungeonPlan.CellSize), floor, Mathf.FloorToInt((at.z - Origin.z) / DungeonPlan.CellSize));
							CellState state = plan[cell];
							bool secret = state.Space >= 0 && plan.Spaces[state.Space].Role == RoomRole.Secret, rock = Same(Middle(map, picture, x, z), DungeonFloorMap.Rock);
							if (state.Use == CellUse.Floor && state.Cut == CellCut.None)
							{
								Assert.AreEqual(secret, rock, $"seed {seed}, floor {floor}, square {x},{z} ({(secret ? "hidden" : "open")})");
								hidden += secret ? 1 : 0;
								drawn += secret ? 0 : 1;
							}
							else if (state.Use == CellUse.Empty && floor != plan.Spaces[plan.StartSpace].Level)
							{
								Assert.IsTrue(rock, $"seed {seed}, floor {floor}, square {x},{z} is rock");
							}
							Assert.AreEqual(state.Use != CellUse.Empty && state.Use != CellUse.Clipped, map.Used(floor, x, z));
						}
					}
				}
			}
			Assert.Greater(hidden, 0, "some of them had a hidden room");
			Assert.Greater(drawn, 1000);
		}

		[Test]
		public void AHiddenRoom_IsOnTheMap_OnceSomebodyHasBeenIn()
		{
			int seen = 0;
			for (ulong seed = 1; seed <= 12; seed++)
			{
				DungeonPlan plan = Drawn(seed);
				var map = new DungeonFloorMap(plan, "Test", Origin, 1f, false);
				var squares = new List<Vector2Int>();
				foreach (Cell cell in plan.AllCells())
				{
					CellState state = plan[cell];
					if (state.Use != CellUse.Floor || state.Cut != CellCut.None || plan.Spaces[state.Space].Role != RoomRole.Secret)
					{
						continue;
					}
					squares.Clear();
					Assert.IsTrue(map.See(Stand(map, cell), cell.Y, squares), "it is news");
					Assert.IsNotEmpty(squares);
					Assert.IsFalse(map.See(Stand(map, cell), cell.Y, squares), "once");
					Color32[] picture = Picture(map, cell.Y);
					Assert.IsFalse(Same(Middle(map, picture, squares[0].x, squares[0].y), DungeonFloorMap.Rock));
					seen++;
					break;
				}
			}
			Assert.Greater(seen, 0);
		}

		[Test]
		public void WhatIsSeen_IsTheRoomOneIsIn_AndNotWhatIsBehindTheWall()
		{
			DungeonPlan plan = Drawn(5);
			var map = new DungeonFloorMap(plan, "Test", Origin, 1f, false);
			var squares = new List<Vector2Int>();
			int stood = 0;
			foreach (Cell cell in plan.AllCells())
			{
				if (plan[cell].Use != CellUse.Floor)
				{
					continue;
				}
				squares.Clear();
				Vector3 here = Stand(map, cell);
				map.See(here, cell.Y, squares);
				Assert.IsTrue(map.Holds(here));
				Assert.AreEqual(cell.Y, map.FloorAt(here, -1), "the floor stood on");
				bool own = false;
				foreach (Vector2Int square in squares)
				{
					var there = new Cell(Mathf.RoundToInt((map.Area.xMin - Origin.x) / DungeonPlan.CellSize) + square.x, cell.Y, Mathf.RoundToInt((map.Area.yMin - Origin.z) / DungeonPlan.CellSize) + square.y);
					Assert.AreEqual(plan[cell].Space, plan[there].Space);
					own |= there.X == cell.X && there.Z == cell.Z;
				}
				Assert.IsTrue(own, "where one stands is seen");
				stood++;
			}
			Assert.Greater(stood, 100);
		}

		[Test]
		public void OnAFlightOfStairs_TheFloorChangesOnce()
		{
			var map = new DungeonFloorMap(Drawn(5), "Test", Origin, 1f, false);
			int floor = 0, changes = 0;
			for (float up = 0f; up <= DungeonPlan.StoreyHeight; up += 0.05f)
			{
				// A body goes up and down a little on every tread.
				for (int bob = -1; bob <= 1; bob++)
				{
					int now = map.FloorAt(Origin + Vector3.up * (up + bob * 0.2f), floor);
					changes += now != floor ? 1 : 0;
					floor = now;
				}
			}
			Assert.AreEqual(1, floor);
			Assert.AreEqual(1, changes);
			Assert.AreEqual("Entrance floor", map.FloorName(Drawn(5).Spaces[Drawn(5).StartSpace].Level));
		}

		/// <summary>The largest there are must not cost a frame, nor more memory than a picture is worth.</summary>
		[Test]
		public void APicture_IsNeverWiderThanAThousandPixels()
		{
			foreach (ulong seed in new ulong[] { 1, 2, 3 })
			{
				var map = new DungeonFloorMap(DungeonGenerator.Generate(new DungeonSettings { MainRooms = 24, SideRooms = 24, Floors = 8 }, seed), "Test", Origin, 1f, false);
				Assert.LessOrEqual(Mathf.Max(map.Picture.x, map.Picture.y), 1024);
				Assert.AreEqual(map.Area.width / map.Across, map.Area.height / map.Along, 0.001f, "squares are square");
			}
		}

		/// <summary>Draws the maps of one design into a folder, to be looked at: FISHMMO_FLOOR_MAPS names it.</summary>
		[Test]
		public void Pictures_ToLookAt()
		{
			string folder = Environment.GetEnvironmentVariable("FISHMMO_FLOOR_MAPS");
			if (string.IsNullOrEmpty(folder))
			{
				Assert.Ignore("FISHMMO_FLOOR_MAPS is not set");
			}
			Directory.CreateDirectory(folder);
			var designs = new Dictionary<string, DungeonPlan> { { "rooms", Drawn(5) } };
			var great = new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 5, MiniBosses = 1, LockedDoors = 1, Loops = 1, Areas = 2, RoomScale = 0.7f };
			designs.Add("great", DungeonGenerator.Generate(great, 1130));
			foreach (KeyValuePair<string, DungeonPlan> design in designs)
			{
				var map = new DungeonFloorMap(design.Value, design.Key, Origin, 1f, false);
				var clock = new System.Diagnostics.Stopwatch();
				for (int floor = 0; floor < map.Floors; floor++)
				{
					clock.Start();
					Color32[] picture = Picture(map, floor);
					clock.Stop();
					var image = new Texture2D(map.Picture.x, map.Picture.y, TextureFormat.RGBA32, false);
					image.SetPixels32(picture);
					File.WriteAllBytes(Path.Combine(folder, $"{design.Key}-{floor:00}.png"), image.EncodeToPNG());
					UnityEngine.Object.DestroyImmediate(image);
				}
				Debug.Log($"[floor maps] {design.Key}: {map.Floors} floors of {map.Picture.x} x {map.Picture.y}, {clock.Elapsed.TotalMilliseconds / map.Floors:0.0} ms a floor");
			}
		}
	}
}
