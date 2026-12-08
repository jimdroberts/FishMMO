using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Weather;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// Copies of one scene file work their storms and ground out once between them
	/// (<see cref="WeatherTimeline.Copies"/>): each has exactly what it would have worked out alone, and what is done to one
	/// copy's weather never reaches another.
	/// </summary>
	public class WeatherCopiesTests
	{
		private static readonly Vector3[] Points =
		{
			new Vector3(0f, 0f, 0f),
			new Vector3(600f, 0f, -300f),
			new Vector3(-4000f, 0f, 3500f),
		};

		private double moment;

		/// <summary>A moment whose last six hours had storms, so that the ground below has something to show.</summary>
		[OneTimeSetUp]
		public void FindStorms()
		{
			var cells = new List<StormCell>();
			for (int day = 100; day < 400 && cells.Count < 3; day += 3)
			{
				cells.Clear();
				moment = day * 86400.0 + 1800.0;
				StormSchedule.CellsBetween(Alone(), null, default, moment - GroundCover.MemorySeconds, moment, cells);
			}
			Assert.GreaterOrEqual(cells.Count, 3, "no storms in any of the days tried: the tests below would show nothing");
		}

		private static WeatherTimeline Alone() => new WeatherTimeline
		{
			SceneName = "Copies",
			Seed = 1234,
			SceneMode = WeatherSceneMode.Own,
			Area = new Rect(-5000f, -5000f, 10000f, 10000f),
			Director = true,
			Driver = true,
			LatitudeDegrees = 10f,
		};

		private static WeatherTimeline[] Copies(int count)
		{
			var copies = new WeatherTimeline[count];
			for (int i = 0; i < count; i++)
			{
				copies[i] = Alone();
				copies[i].Copies = copies;
			}
			return copies;
		}

		private static CoverPoints Ground(WeatherTimeline timeline, double seconds)
		{
			var points = new CoverPoints();
			points.SetPoints(Points);
			points.Update(timeline, null, default, seconds);
			return points;
		}

		private static void SameWeather(WeatherTimeline expected, WeatherTimeline actual, double seconds, string what)
		{
			StormSchedule.Present(expected, null, default, seconds);
			StormSchedule.Present(actual, null, default, seconds);
			Assert.AreEqual(expected.Cells.Count, actual.Cells.Count, $"{what}: storms");
			for (int i = 0; i < expected.Cells.Count; i++)
			{
				Assert.AreEqual(expected.Cells[i], actual.Cells[i], $"{what}: storm {i}");
			}
			CoverPoints a = Ground(expected, seconds), b = Ground(actual, seconds);
			for (int i = 0; i < Points.Length; i++)
			{
				Assert.IsTrue(a.At(i, seconds).SameAs(b.At(i, seconds)), $"{what}: the ground at point {i}");
			}
		}

		[Test]
		public void AFurtherCopy_HasTheSameWeather_AndWorksNothingOut()
		{
			WeatherTimeline[] copies = Copies(3);
			SameWeather(Alone(), copies[0], moment, "the first copy");
			WeatherTimeline alone = Alone();
			StormSchedule.Present(alone, null, default, moment);
			Ground(alone, moment);
			long slots = StormSchedule.SlotsWorkedOut, steps = GroundCover.StepsWorkedOut;
			SameWeather(alone, copies[1], moment, "the second copy");
			SameWeather(alone, copies[2], moment, "the third copy");
			Assert.AreEqual(slots, StormSchedule.SlotsWorkedOut, "storm slots worked out again for a copy");
			Assert.AreEqual(steps, GroundCover.StepsWorkedOut, "ground steps worked out again for a copy");
		}

		[Test]
		public void TimeMovingOn_IsWorkedOutOnce_WhicheverCopyAsksFirst()
		{
			WeatherTimeline[] copies = Copies(2);
			Ground(copies[0], moment);
			Ground(copies[1], moment);
			WeatherTimeline alone = Alone();
			for (int i = 1; i <= 5; i++)
			{
				SameWeather(alone, copies[i & 1], moment + i * 70.0, $"{i} steps on, one copy");
				long steps = GroundCover.StepsWorkedOut;
				SameWeather(alone, copies[1 - (i & 1)], moment + i * 70.0, $"{i} steps on, the other");
				Assert.AreEqual(steps, GroundCover.StepsWorkedOut, $"{i} steps on");
			}
		}

		[Test]
		public void AirAddedToOneCopy_LeavesTheOthersAsTheyWere()
		{
			WeatherTimeline[] copies = Copies(3);
			Ground(copies[0], moment);
			Ground(copies[1], moment);
			var wet = new AirOffsets { Humidity = 0.6f, Instability = 0.5f, Temperature = -2f };
			var entry = new AirOffsetEntry { To = wet, StartSeconds = moment - 3600.0, EndSeconds = moment - 3000.0 };
			copies[0].ReplaceAir(entry);
			WeatherTimeline changedAlone = Alone();
			changedAlone.ReplaceAir(entry);

			SameWeather(changedAlone, copies[0], moment, "the changed copy");
			SameWeather(Alone(), copies[1], moment, "a copy that shared with it");
			SameWeather(Alone(), copies[2], moment, "a copy opened afterwards");
			SameWeather(changedAlone, copies[0], moment + 130.0, "the changed copy, later");
			SameWeather(Alone(), copies[1], moment + 130.0, "the other, later");
			Assert.IsFalse(Ground(copies[0], moment).At(0, moment).SameAs(Ground(copies[1], moment).At(0, moment)),
				"the added air changed nothing at all, so this shows nothing");
		}

		[Test]
		public void AStormStartedInOneCopy_WetsOnlyItsGround()
		{
			WeatherTimeline[] copies = Copies(3);
			Ground(copies[0], moment);
			Ground(copies[1], moment);
			StormCell storm = StormSchedule.NewCell(1, 99u, StormKind.Thunderstorm, Vector2.zero, 2500f, 0f, Vector2.zero, 7200f, moment - 3600.0);
			copies[0].Cells.Add(storm);
			WeatherTimeline stormyAlone = Alone();
			stormyAlone.Cells.Add(storm);

			SameWeather(stormyAlone, copies[0], moment, "the copy with the storm");
			SameWeather(Alone(), copies[1], moment, "a copy that shared with it");
			SameWeather(Alone(), copies[2], moment, "a copy opened afterwards");
			Assert.IsFalse(Ground(copies[0], moment).At(0, moment).SameAs(Ground(copies[1], moment).At(0, moment)),
				"the storm changed nothing at all, so this shows nothing");
		}

		[Test]
		public void TheDirectorSwitchedOffInOneCopy_TakesOnlyItsStorms()
		{
			WeatherTimeline[] copies = Copies(2);
			Ground(copies[0], moment);
			Ground(copies[1], moment);
			copies[0].Director = false;
			WeatherTimeline offAlone = Alone();
			offAlone.Director = false;
			SameWeather(offAlone, copies[0], moment, "the copy switched off");
			SameWeather(Alone(), copies[1], moment, "the other");
		}

		[Test]
		public void Prepared_InSmallSteps_NothingIsLeftToWorkOut_AndNothingDiffers()
		{
			WeatherTimeline prepared = Alone();
			IEnumerator<bool> work = GroundCover.Prepare(prepared, null, default, moment);
			int pieces = 0;
			while (work.MoveNext())
			{
				pieces++;
			}
			Assert.Greater(pieces, 500, "in many pieces");
			long slots = StormSchedule.SlotsWorkedOut, steps = GroundCover.StepsWorkedOut;
			// A frame or two later, as the pass that follows is.
			double then = moment + 20.0;
			StormSchedule.Present(prepared, null, default, then);
			Ground(prepared, then);
			Assert.AreEqual(slots, StormSchedule.SlotsWorkedOut, "storm slots left to the pass");
			Assert.AreEqual(steps, GroundCover.StepsWorkedOut, "ground steps left to the pass");
			SameWeather(Alone(), prepared, then, "prepared");
		}

		[Test]
		public void ManyDaysOn_OldStormsAreForgotten_AndTheWeatherIsTheSame()
		{
			WeatherTimeline timeline = Alone();
			// Well past the most slots kept, in strides that each leave some behind.
			for (double t = moment; t < moment + 12 * 86400.0; t += 6 * 3600.0)
			{
				StormSchedule.Present(timeline, null, default, t);
			}
			SameWeather(Alone(), timeline, moment + 12 * 86400.0, "after twelve days");
		}
	}
}
