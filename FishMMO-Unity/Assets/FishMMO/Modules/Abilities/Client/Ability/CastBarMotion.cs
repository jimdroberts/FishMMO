using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The time a cast bar shows between the cast's own reports. A cast counts in network ticks, some twenty a second, and a bar
	/// drawn only then moves in steps; this runs it down by the clock every frame, and lets each report ease it into place.
	/// </summary>
	public struct CastBarMotion
	{
		/// <summary>
		/// How far, in seconds, a report may put the cast back before the bar jumps there: past it the server really has set the
		/// cast back or another began, short of it the bar waits for the cast to catch up.
		/// </summary>
		public const float JumpBackSeconds = 0.3f;

		/// <summary>The share of the difference a report corrects. Reports land on frames, so each is off by up to a frame.</summary>
		private const float ReportWeight = 0.25f;

		private bool isRunning;
		private float endTime;
		private float shownRemaining;
		private float totalTime;

		/// <summary>Takes a report made at <paramref name="now"/>; the times are in seconds.</summary>
		public void Report(float remaining, float total, float now, bool isNewCast)
		{
			float reportedEnd = now + remaining;
			totalTime = total;
			if (!isRunning || isNewCast || remaining > shownRemaining + JumpBackSeconds)
			{
				isRunning = true;
				endTime = reportedEnd;
				shownRemaining = remaining;
				return;
			}
			endTime += (reportedEnd - endTime) * ReportWeight;
		}

		/// <summary>The share of the cast left to show at <paramref name="now"/>, 0 to 1. Within a cast it never grows.</summary>
		public float Advance(float now)
		{
			if (!isRunning || totalTime <= 0f)
			{
				return 0f;
			}
			shownRemaining = Mathf.Min(shownRemaining, Mathf.Max(0f, endTime - now));
			return Mathf.Clamp01(shownRemaining / totalTime);
		}
	}
}
