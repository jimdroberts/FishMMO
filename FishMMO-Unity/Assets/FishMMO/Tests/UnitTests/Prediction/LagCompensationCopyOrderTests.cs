using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The order characters are recorded in, which is the order a copy's queries meet them in: each copy's own, whoever joins or
	/// leaves another.
	/// </summary>
	[TestFixture]
	public class LagCompensationCopyOrderTests
	{
		private readonly List<CharacterPositionHistory> made = new List<CharacterPositionHistory>();

		[TearDown]
		public void TearDown()
		{
			foreach (CharacterPositionHistory history in made)
			{
				Object.DestroyImmediate(history.gameObject);
			}
			made.Clear();
		}

		private CharacterPositionHistory Make(string name)
		{
			CharacterPositionHistory history = new GameObject(name).AddComponent<CharacterPositionHistory>();
			made.Add(history);
			return history;
		}

		/// <summary>Joins, leaves and changes of being watched at random, of one copy with or without another beside it.</summary>
		private List<string> Run(bool withOther)
		{
			var recorder = new LagCompensationRegistry.Recorder();
			var all = new List<CharacterPositionHistory>();
			var watched = new List<CharacterPositionHistory>();
			var orders = new List<string>();
			System.Random mine = new System.Random(11), other = new System.Random(12);
			void Change(System.Random random, string copy)
			{
				List<CharacterPositionHistory> own = all.FindAll(history => history.name.StartsWith(copy));
				switch (own.Count == 0 ? 0 : random.Next(4))
				{
					case 0:
					case 1 when own.Count < 10:
						CharacterPositionHistory joined = Make(copy + made.Count(history => history.name.StartsWith(copy)));
						recorder.Add(joined);
						recorder.Add(joined);
						all.Add(joined);
						recorder.SetRecorded(joined, true);
						watched.Add(joined);
						break;
					case 1:
					case 2:
						CharacterPositionHistory left = own[random.Next(own.Count)];
						recorder.Remove(left);
						recorder.Remove(left);
						all.Remove(left);
						watched.Remove(left);
						break;
					default:
						CharacterPositionHistory seen = own[random.Next(own.Count)];
						bool now = !watched.Contains(seen);
						recorder.SetRecorded(seen, now);
						if (now)
						{
							watched.Add(seen);
						}
						else
						{
							watched.Remove(seen);
						}
						break;
				}
			}
			for (int pass = 0; pass < 150; pass++)
			{
				for (int i = 0; i < 3; i++)
				{
					Change(mine, "A");
					if (withOther)
					{
						Change(other, "B");
					}
				}
				recorder.CloseGaps();
				CollectionAssert.AreEqual(all, recorder.All, $"pass {pass}: everybody, in the order they joined");
				CollectionAssert.AreEqual(watched, recorder.Recorded, $"pass {pass}: the watched, in the order they came to be");
				for (int i = 0; i < all.Count; i++)
				{
					Assert.AreEqual(i, all[i].RecorderAllIndex);
					Assert.AreEqual(watched.IndexOf(all[i]), all[i].RecorderRecordedIndex);
				}
				orders.Add(string.Join(" ", recorder.Recorded.Where(history => history.name[0] == 'A').Select(history => history.name)));
			}
			return orders;
		}

		[Test]
		public void ACopysOrder_IsTheSame_WhoeverLeavesAnother()
		{
			List<string> alone = Run(false);
			TearDown();
			CollectionAssert.AreEqual(alone, Run(true));
			Assert.IsTrue(alone.Any(order => order.Split(' ').Length > 4));
		}

		/// <summary>A character's place in its grid, found without a search, is the one the search finds.</summary>
		[Test]
		public void IndexOf_IsTheFirstPlaceASearchFinds()
		{
			var grids = new[] { new LagCompensationRegistry.RecordedGrid(), new LagCompensationRegistry.RecordedGrid() };
			for (int i = 0; i < 30; i++)
			{
				Make("H" + i);
			}
			var random = new System.Random(4);
			int found = 0;
			for (int pass = 0; pass < 200; pass++)
			{
				foreach (LagCompensationRegistry.RecordedGrid grid in grids)
				{
					// One is sometimes left as it was while the other is filled again, with some of the same characters.
					if (random.Next(3) != 0)
					{
						grid.Clear();
						foreach (CharacterPositionHistory history in made.OrderBy(_ => random.Next()).Take(random.Next(25)).ToList())
						{
							grid.Add(history, Vector3.zero, false);
						}
					}
				}
				found += Compare(grids[0]) + Compare(grids[1]);
			}
			// Noted more than once in a pass: the first place.
			for (int pass = 0; pass < 50; pass++)
			{
				grids[0].Clear();
				for (int i = 0; i < 40; i++)
				{
					grids[0].Add(made[random.Next(made.Count)], Vector3.zero, false);
				}
				Compare(grids[0]);
			}
			Assert.Greater(found, 1000);
		}

		private int Compare(LagCompensationRegistry.RecordedGrid grid)
		{
			int found = 0;
			foreach (CharacterPositionHistory history in made)
			{
				int expected = -1;
				for (int i = 0; i < grid.Count && expected < 0; i++)
				{
					expected = ReferenceEquals(grid.HistoryAt(i), history) ? i : -1;
				}
				Assert.AreEqual(expected, grid.IndexOf(history), history.name);
				found += expected >= 0 ? 1 : 0;
			}
			Assert.AreEqual(-1, grid.IndexOf(null));
			return found;
		}
	}
}
