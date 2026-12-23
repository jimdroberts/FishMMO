using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>Which recorded take a footfall is heard as (<see cref="RecordedSounds"/>): one strip of them for each ground.</summary>
	/// <remarks>
	/// The first half of a ground's strip are walking steps, the heel and then the ball of the foot; the second half
	/// running ones, the foot coming down whole. Each half is dealt between the two feet, so a left step and the right one
	/// after it are never the same take.
	/// </remarks>
	public static class FootstepSounds
	{
		/// <summary>How far apart the takes start in a ground's strip, the rungs' and the rustles', seconds.</summary>
		public const float SlotSeconds = 0.8f;

		/// <summary>How far apart they start in the swimming strip.</summary>
		public const float SwimSlotSeconds = 2f;

		/// <summary>Above this ground speed, m/s, a body 1.8 m tall is running: people change from a walk to a run at about two.</summary>
		public const float RunMetres = 2.2f;

		public const string Swimming = "Swimming", Rungs = "Rungs", Rustles = "Rustles";

		public static string Strip(SurfaceKind kind) => "Steps " + kind;

		/// <summary>Starts fetching every strip: the first step on a ground should not be the one that asks for it.</summary>
		public static void WantAll()
		{
			foreach (SurfaceKind kind in (SurfaceKind[])System.Enum.GetValues(typeof(SurfaceKind)))
			{
				RecordedSounds.Want(Strip(kind));
			}
			RecordedSounds.Want(Swimming);
			RecordedSounds.Want(Rungs);
			RecordedSounds.Want(Rustles);
		}

		public static bool Running(in Footfall footfall)
		{
			float body = footfall.Height > 0.1f ? footfall.Height / 1.8f : 1f;
			// Longer legs walk faster: the change comes at the same speed for a leg's length, which goes as its square root.
			return footfall.Kind == FootfallKind.Land || !footfall.Crouching && footfall.Speed > RunMetres * Mathf.Sqrt(Mathf.Clamp(body, 0.3f, 4f));
		}

		/// <summary>Which of a strip's <paramref name="count"/> takes: from the heavier or the lighter half, and of those one of this foot's.</summary>
		public static int Take(int count, bool heavier, int foot, uint hash)
		{
			int half = count / 2;
			if (half < 2)
			{
				return count > 0 ? (int)(hash % (uint)count) : 0;
			}
			int pairs = half / 2;
			return (heavier ? half : 0) + 2 * (int)(hash % (uint)pairs) + (foot & 1);
		}
	}
}
