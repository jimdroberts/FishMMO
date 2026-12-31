using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>A named place in a tutorial's scene. The transform's forward is the way a player faces there.</summary>
	[Serializable]
	public class TutorialMarker
	{
		public string Id;
		public Transform Place;
		[Tooltip("How close is there, metres.")]
		[Min(0.5f)] public float Radius = 3f;
	}

	/// <summary>
	/// The places of a tutorial's scene the steps speak of, on both sides. One in each tutorial scene, at its root.
	/// </summary>
	/// <remarks>
	/// Nothing here moves and nothing is anybody's: the scene is one copy for up to two hundred players. What belongs to one
	/// player (enemies, the sword on the ground) is made by the server's tutorial system and seen by that player alone; what
	/// only looks alive (the chasers of the first part, falling beams) is drawn by each player's own client.
	/// </remarks>
	public class TutorialStage : MonoBehaviour
	{
		/// <summary>The marker a new player starts at.</summary>
		public const string StartMarker = "Start";

		public List<TutorialMarker> Markers = new List<TutorialMarker>();

		[Tooltip("Where a player who fell in the first part is put back, in the order they are passed. Reached by standing on them.")]
		public List<TutorialMarker> Ledges = new List<TutorialMarker>();

		[Tooltip("How far below the last ledge counts as fallen, metres.")]
		[Min(0.5f)] public float FallMetres = 2.5f;

		[Tooltip("The way through the whole scene, from the start to the way out: the chasers of the first part run along it.")]
		public List<Transform> Way = new List<Transform>();

		[Header("Films")]
		[Tooltip("The opening film's camera, from first to last: each looks where its transform looks. The last is behind the player at the start.")]
		public List<Transform> OpeningShots = new List<Transform>();
		[Min(1f)] public float OpeningSeconds = 24f;

		[Tooltip("The crossing's camera, from first to last.")]
		public List<Transform> LeavingShots = new List<Transform>();
		[Min(1f)] public float LeavingSeconds = 12f;

		[Tooltip("What moves with the crossing on the player's own client (the ferry), and where to.")]
		public Transform LeavingVessel;
		public Transform LeavingVesselTo;
		[Tooltip("Where the player stands on it.")]
		public Transform LeavingSeat;

		private static readonly List<TutorialStage> stages = new List<TutorialStage>();

		private void OnEnable()
		{
			if (!stages.Contains(this))
			{
				stages.Add(this);
			}
		}

		private void OnDisable()
		{
			stages.Remove(this);
		}

		/// <summary>The stage of a loaded scene (of that copy of it), or null.</summary>
		public static TutorialStage In(Scene scene)
		{
			for (int i = 0; i < stages.Count; ++i)
			{
				if (stages[i] != null && stages[i].gameObject.scene == scene)
				{
					return stages[i];
				}
			}
			return null;
		}

		/// <summary>The marker called <paramref name="id"/>, or null.</summary>
		public TutorialMarker Find(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}
			for (int i = 0; i < Markers.Count; ++i)
			{
				if (Markers[i] != null && Markers[i].Place != null && string.Equals(Markers[i].Id, id, StringComparison.Ordinal))
				{
					return Markers[i];
				}
			}
			return null;
		}

		/// <summary>Whether <paramref name="position"/> is at <paramref name="marker"/>: within its radius on the ground, and about its height.</summary>
		public static bool IsAt(TutorialMarker marker, Vector3 position)
		{
			if (marker == null || marker.Place == null)
			{
				return false;
			}
			Vector3 to = position - marker.Place.position;
			return Mathf.Abs(to.y) <= 2.5f && to.x * to.x + to.z * to.z <= marker.Radius * marker.Radius;
		}

		/// <summary>
		/// The ledge a runner who had reached <paramref name="reached"/> (-1 for none) has reached now: only the next ones on
		/// from there count, so a fall never carries anybody forward.
		/// </summary>
		public int LedgeReached(int reached, Vector3 position)
		{
			for (int i = Mathf.Min(reached + 2, Ledges.Count - 1); i > reached; --i)
			{
				if (Ledges[i]?.Place != null && IsAt(Ledges[i], position) && position.y >= Ledges[i].Place.position.y - 0.4f)
				{
					return i;
				}
			}
			return reached;
		}

		/// <summary>The ledge a runner set down at <paramref name="position"/> goes on from: the last one they stand on, or -1.</summary>
		public int LedgeAt(Vector3 position)
		{
			for (int i = Ledges.Count - 1; i >= 0; --i)
			{
				if (IsAt(Ledges[i], position))
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>Whether a runner whose last ledge is <paramref name="reached"/> has fallen off the way.</summary>
		public bool HasFallen(int reached, Vector3 position)
		{
			return reached >= 0 && reached < Ledges.Count && Ledges[reached]?.Place != null &&
				position.y < LowestAround(reached) - FallMetres;
		}

		/// <summary>The lower of a ledge and the next one: the way may step down.</summary>
		private float LowestAround(int ledge)
		{
			float lowest = Ledges[ledge].Place.position.y;
			if (ledge + 1 < Ledges.Count && Ledges[ledge + 1]?.Place != null)
			{
				lowest = Mathf.Min(lowest, Ledges[ledge + 1].Place.position.y);
			}
			return lowest;
		}
	}
}
