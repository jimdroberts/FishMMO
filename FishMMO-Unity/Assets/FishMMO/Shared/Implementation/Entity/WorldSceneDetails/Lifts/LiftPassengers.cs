#if !UNITY_SERVER
using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Draws the other players aboard a lift where they stand on it. A lift is drawn at the moment this client's own character
	/// is, and everyone else as the server last told of them, a little earlier: on a rising lift they would sink into it and on
	/// a sinking one float over it. Their figures are moved by what the lift covered in between; nothing but the figure is.
	/// </summary>
	internal static class LiftPassengers
	{
		/// <summary>Who is drawn away from its own place, and where its figure belongs.</summary>
		private static readonly Dictionary<Transform, Vector3> moved = new Dictionary<Transform, Vector3>();
		private static readonly HashSet<Transform> aboard = new HashSet<Transform>();
		private static readonly List<Transform> ashore = new List<Transform>();
		private static int frame = -1;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh()
		{
			moved.Clear();
			aboard.Clear();
			frame = -1;
		}

		/// <summary>Once a frame, whichever lift asks first.</summary>
		/// <param name="drawn">The (fractional) server tick the lifts are drawn at.</param>
		public static void Draw(double drawn, double tickDelta)
		{
			if (frame == Time.frameCount)
			{
				return;
			}
			frame = Time.frameCount;
			aboard.Clear();
			if (TryGetViewTick(out double view) && drawn > view)
			{
				// The pose an observed character stands at is that of the tick its figure slides towards.
				uint stood = (uint)System.Math.Ceiling(view);
				foreach (ICharacter character in BaseCharacter.ClientCharacters.Values)
				{
					if (!(character is BaseCharacter body) || body == null || body.IsOwner || !(body is IPlayerCharacter) || body.MeshRoot == null ||
						!Lift.TryGetStoodOn(body.gameObject.scene, stood, tickDelta, body.transform.position, out Lift lift))
					{
						continue;
					}
					Vector3 ahead = lift.PlaceAt(drawn, tickDelta) - lift.PlaceAt(view, tickDelta);
					Transform figure = body.MeshRoot;
					if (!moved.TryGetValue(figure, out Vector3 rest))
					{
						moved.Add(figure, rest = figure.localPosition);
					}
					Transform parent = figure.parent;
					figure.localPosition = rest + (parent != null ? parent.InverseTransformVector(ahead) : ahead);
					aboard.Add(figure);
				}
			}
			PutBack();
		}

		private static void PutBack()
		{
			if (moved.Count == aboard.Count)
			{
				return;
			}
			ashore.Clear();
			foreach (KeyValuePair<Transform, Vector3> one in moved)
			{
				if (one.Key == null || !aboard.Contains(one.Key))
				{
					if (one.Key != null)
					{
						one.Key.localPosition = one.Value;
					}
					ashore.Add(one.Key);
				}
			}
			foreach (Transform one in ashore)
			{
				moved.Remove(one);
			}
		}

		/// <summary>The server tick other characters are drawn at (<see cref="KCCPlayer.ObservedSmoothingTicks"/> behind the last one told of).</summary>
		private static bool TryGetViewTick(out double tick)
		{
			tick = 0.0;
			foreach (ICharacter character in BaseCharacter.ClientCharacters.Values)
			{
				if (character is BaseCharacter body && body != null && body.IsOwner)
				{
					CharacterPredictionController controller = body.PredictionController;
					NetworkLoopManager loop = controller != null ? controller.CoreManager?.NetworkLoopManager : null;
					if (loop is null || controller.CurrentRemoteTick == NetworkLoopManager.UnsetTick)
					{
						return false;
					}
					tick = controller.CurrentRemoteTick - (double)KCCPlayer.ObservedSmoothingTicks + loop.SubtickPercentage;
					return true;
				}
			}
			return false;
		}
	}
}
#endif
