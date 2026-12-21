using System.Collections.Generic;
using Nucleus.Integrations.Unity.Components;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Cuts a character's drawn graphic straight to its true pose after a teleport (a portal, recall, gate, respawn, admin
	/// move, blink or warp), instead of letting its <see cref="GraphicalSmoother"/> slide it across the gap.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A smoother slides the child graphic from where the last tick left it to where the new tick put it, over one tick for a
	/// player and 0.1 s for an NPC, whatever the distance: a teleport would be drawn as a streak across the map, and the camera
	/// that follows the graphic would sweep with it. FishNet's tick smoother cut instead past a teleport distance (8 m on the
	/// player prefabs). <see cref="GraphicalSmoother"/> has no such setting, so <see cref="CharacterPredictionController"/>
	/// watches each tick's move itself and asks here for a cut when it is longer than <see cref="Distance"/>.
	/// </para>
	/// <para>
	/// The cut restarts the smoother: disabling it settles its child graphic at its authored pose under the object, which is
	/// the true pose, and enabling it starts the next slide from there. It is done once the frame's ticks are over (this runs
	/// after the network loop's <c>LateUpdate</c>, and before the default-order <c>LateUpdate</c> where the camera follows),
	/// because a smoother joins and leaves the network loop when it is enabled and disabled. Every FishMMO smoother draws a
	/// child graphic; one smoothing its own object would keep its drawn pose through a restart, so it is never cut.
	/// </para>
	/// </remarks>
	[DefaultExecutionOrder(-9000)]
	public sealed class GraphicalSmootherSnap : MonoBehaviour
	{
		/// <summary>A move longer than this in one tick (m) is drawn as a cut, not a slide.</summary>
		/// <remarks>Over 160 m/s at 20 ticks a second, far beyond any mover, mount or charge.</remarks>
		public const float Distance = 8f;

		/// <summary><see cref="Distance"/> squared, for the per-tick test.</summary>
		public const float DistanceSquared = Distance * Distance;

		/// <summary>The smoothers to cut after this frame's ticks.</summary>
		private static readonly List<GraphicalSmoother> pending = new List<GraphicalSmoother>();

		/// <summary>The object that cuts them, made on the first request.</summary>
		private static GraphicalSmootherSnap runner;

		/// <summary>
		/// Asks for <paramref name="smoother"/>'s graphic to be cut to its true pose after this frame's ticks. Safe to call from a
		/// tick; asking twice in a frame cuts once.
		/// </summary>
		/// <param name="smoother">The smoother; null is ignored.</param>
		public static void Request(GraphicalSmoother smoother)
		{
			if (smoother == null || !Application.isPlaying)
			{
				return;
			}
			if (runner == null)
			{
				GameObject host = new GameObject(nameof(GraphicalSmootherSnap));
				host.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
				DontDestroyOnLoad(host);
				runner = host.AddComponent<GraphicalSmootherSnap>();
			}
			if (!pending.Contains(smoother))
			{
				pending.Add(smoother);
			}
		}

		/// <summary>Cuts every smoother asked for this frame.</summary>
		private void LateUpdate()
		{
			if (pending.Count == 0)
			{
				return;
			}
			for (int i = 0; i < pending.Count; i++)
			{
				GraphicalSmoother smoother = pending[i];
				// A character despawned or pooled since the request has no slide left to cut.
				if (smoother == null || !smoother.isActiveAndEnabled)
				{
					continue;
				}
				smoother.enabled = false;
				smoother.enabled = true;
			}
			pending.Clear();
		}

		/// <summary>Drops the requests with the runner (a play session ending).</summary>
		private void OnDestroy()
		{
			if (runner == this)
			{
				runner = null;
				pending.Clear();
			}
		}
	}
}
