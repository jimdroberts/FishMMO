using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>Local presentation signals. No network messages and no dependency on an audio device.</summary>
	public static class CombatAudioEvents
	{
		public static event Action<Vector3, string, float> Activated;
		public static event Action<Vector3, string, bool> Landed;
		public static event Action<Vector3> WingBeat;
		public static event Action<Vector3> Guarded;

		public static bool ListeningForHits => Landed != null;

		public static void Activate(Vector3 position, string ability, float windup) =>
			Activated?.Invoke(position, ability, Mathf.Max(0f, windup));

		public static void Hit(Vector3 position, string element, bool ranged) =>
			Landed?.Invoke(position, element, ranged);

		public static void Block(Vector3 position) => Guarded?.Invoke(position);

		public static void Flap(Vector3 position) => WingBeat?.Invoke(position);
	}
}
