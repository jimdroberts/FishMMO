using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// One bird a scene directs itself: where it is this frame and how its wings are held. Whoever directs it shows it here;
	/// the ambient life draws it with its own crow (mesh, wingbeat, light and shadow), whatever else is about.
	/// </summary>
	public static class StagedBird
	{
		/// <summary>Whether there is one to draw.</summary>
		public static bool Shown { get; private set; }
		public static Vector3 Position { get; private set; }
		public static Quaternion Rotation { get; private set; }
		/// <summary>Bill to tail, metres.</summary>
		public static float Length { get; private set; }
		/// <summary>Wingbeats so far; only the fraction matters.</summary>
		public static float WingPhase { get; private set; }
		/// <summary>0 gliding on open wings to 1 beating them.</summary>
		public static float Beating { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics() => Shown = false;

		public static void Show(Vector3 position, Quaternion rotation, float length, float wingPhase, float beating)
		{
			Shown = true;
			Position = position;
			Rotation = rotation;
			Length = length;
			WingPhase = Mathf.Repeat(wingPhase, 1f);
			Beating = Mathf.Clamp01(beating);
		}

		public static void Hide() => Shown = false;
	}
}
