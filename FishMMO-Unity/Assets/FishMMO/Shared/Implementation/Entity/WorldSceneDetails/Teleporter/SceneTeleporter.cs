using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Logging;

namespace FishMMO.Shared
{
	/// <summary>
	/// MonoBehaviour for scene teleporters. Handles teleportation logic on the server and draws gizmos for visualization in the editor.
	/// </summary>
	public class SceneTeleporter : MonoBehaviour
	{
		/// <summary>
		/// The stable destination ID this teleporter connects to. Selected via editor dropdown from the TeleporterCache.
		/// </summary>
		[SerializeField, HideInInspector]
		public string DestinationID;

		/// <summary>
		/// True when the server does not step its scenes every tick (HostedScenePhysics): trigger callbacks come seconds late then, so
		/// the server calls <see cref="PollAll"/> once a tick instead and the trigger callback stands down.
		/// </summary>
		public static bool PollWithoutPhysics;

		/// <summary>Enabled teleporters, polled by <see cref="PollAll"/>.</summary>
		private static readonly List<SceneTeleporter> active = new List<SceneTeleporter>();

		/// <summary>
		/// The longest move between two polls that still counts as travel, in metres: a tick's travel at any speed a character
		/// runs, rides or flies, with room to spare (4 m a tick is 80 m/s at 20 ticks a second), the same reach as
		/// <see cref="LagCompensationRegistry.RecordedSlack"/>. A longer move is a teleport, a respawn or a scene move and never
		/// passes through a teleporter on the way. It is also how far round the volume the poll looks for characters to remember.
		/// </summary>
		internal const float MaxSweepStepMeters = LagCompensationRegistry.RecordedSlack;

		/// <summary>Overlap results, shared by every poll (main thread only); grows when a query fills it.</summary>
		private static Collider[] hits = new Collider[64];

		/// <summary>The most the overlap buffer grows to.</summary>
		private const int MaximumHits = 1024;

		/// <summary>Characters that entered on this poll (scratch, main thread only).</summary>
		private static readonly List<IPlayerCharacter> entered = new List<IPlayerCharacter>();

		/// <summary>The characters inside after the last poll and where the ones near it stood: a character fires on the poll it enters.</summary>
		private readonly SweptEntries<IPlayerCharacter> entries = new SweptEntries<IPlayerCharacter>();
		private Collider volume;

		void Awake()
		{
			volume = GetComponent<Collider>();
		}

		void OnEnable()
		{
			active.Add(this);
		}

		void OnDisable()
		{
			active.Remove(this);
			entries.Clear();
		}

		/// <summary>
		/// Fires every teleporter a player character has entered since the last poll. Server, once a tick, after colliders
		/// have been synced; only touches the physics world near teleporters a player stands close to.
		/// </summary>
		public static void PollAll()
		{
			for (int i = active.Count - 1; i >= 0; i--)
			{
				if (i < active.Count)
				{
					active[i].Poll();
				}
			}
		}

		private void Poll()
		{
			if (volume == null || !volume.enabled)
			{
				entries.Clear();
				return;
			}
			Bounds bounds = volume.bounds;
			if (!LagCompensationRegistry.AnyPlayerWithin(gameObject.scene, bounds, LagCompensationRegistry.RecordedSlack))
			{
				entries.Clear();
				return;
			}

			/* Looked for a step round the volume, not only inside it: a character moving faster than the volume is thick (plus
			 * its own width) in one tick stands on one side at one poll and on the other at the next, never inside. Each
			 * character near it is remembered, and one whose move since the last poll passed through the box enters as if it
			 * had been seen inside (SweptEntries). */
			PhysicsScene physics = gameObject.scene.GetPhysicsScene();
			Vector3 reach = bounds.extents + new Vector3(MaxSweepStepMeters, MaxSweepStepMeters, MaxSweepStepMeters);
			int count = physics.OverlapBox(bounds.center, reach, hits, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
			while (count >= hits.Length && hits.Length < MaximumHits)
			{
				hits = new Collider[hits.Length * 2];
				count = physics.OverlapBox(bounds.center, reach, hits, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
			}

			SweepBox box = SweepBox.Of(volume);
			Transform own = volume.transform;
			entries.Begin();
			for (int i = 0; i < count; i++)
			{
				Collider hit = hits[i];
				hits[i] = null;
				if (hit == null || hit == volume)
				{
					continue;
				}
				IPlayerCharacter character = hit.GetComponent<IPlayerCharacter>();
				if (character == null || entries.IsInsideNow(character))
				{
					continue;
				}
				// Inside when the shapes overlap, as the trigger's contact required (the bounds first: most found are only near).
				Transform other = hit.transform;
				Bounds shape = hit.bounds;
				bool overlapping = shape.Intersects(bounds) &&
					Physics.ComputePenetration(volume, own.position, own.rotation, hit, other.position, other.rotation, out _, out _);
				entries.Note(character, shape.center, shape.extents, overlapping, character.IsTeleporting, box);
			}

			entries.End(entered);
			for (int i = 0; i < entered.Count; i++)
			{
				TryTeleport(entered[i]);
			}
			entered.Clear();
		}

		/// <summary>
		/// Fills <paramref name="entered"/> with what is in <paramref name="now"/> but was not in <paramref name="before"/>, in
		/// <paramref name="now"/>'s order: the poll's stand-in for OnTriggerEnter, which fires once per entry, not per tick inside.
		/// </summary>
		internal static void Entered<T>(List<T> before, List<T> now, List<T> entered) where T : class
		{
			entered.Clear();
			for (int i = 0; i < now.Count; i++)
			{
				if (!before.Contains(now[i]))
				{
					entered.Add(now[i]);
				}
			}
		}

		/// <summary>A teleporter's volume as an oriented box: world centre, rotation and half extents.</summary>
		internal readonly struct SweepBox
		{
			public readonly Vector3 Center;
			public readonly Quaternion Rotation;
			public readonly Vector3 HalfExtents;

			public SweepBox(Vector3 center, Quaternion rotation, Vector3 halfExtents)
			{
				Center = center;
				Rotation = rotation;
				HalfExtents = halfExtents;
			}

			/// <summary>A box collider's own box (transform and size); any other collider's world bounds.</summary>
			public static SweepBox Of(Collider collider)
			{
				if (collider is BoxCollider boxCollider)
				{
					Transform transform = boxCollider.transform;
					Vector3 scale = transform.lossyScale;
					Vector3 half = Vector3.Scale(boxCollider.size * 0.5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
					return new SweepBox(transform.TransformPoint(boxCollider.center), transform.rotation, half);
				}
				Bounds bounds = collider.bounds;
				return new SweepBox(bounds.center, Quaternion.identity, bounds.extents);
			}
		}

		/// <summary>
		/// True when a character whose shape has world half extents <paramref name="moverExtents"/> moved from
		/// <paramref name="from"/> to <paramref name="to"/> (its shape's centre) by travel, not a jump (no longer than
		/// <paramref name="maxStep"/>), and the move passed into <paramref name="box"/> from outside it.
		/// </summary>
		internal static bool IsSweptEntry(Vector3 from, Vector3 to, Vector3 moverExtents, in SweepBox box, float maxStep)
		{
			return (to - from).sqrMagnitude <= maxStep * maxStep && SegmentEntersBox(from, to, box, moverExtents);
		}

		/// <summary>
		/// Segment against oriented box (slab test), the box grown on each of its axes by the mover's extents along that axis
		/// (the mover's width, as a box round it). False when the segment starts inside the grown box: leaving, or staying, is
		/// not entering.
		/// </summary>
		internal static bool SegmentEntersBox(Vector3 from, Vector3 to, in SweepBox box, Vector3 moverExtents)
		{
			Quaternion inverse = Quaternion.Inverse(box.Rotation);
			Vector3 a = inverse * (from - box.Center);
			Vector3 b = inverse * (to - box.Center);
			Vector3 half = box.HalfExtents + new Vector3(
				SupportAlong(box.Rotation * Vector3.right, moverExtents),
				SupportAlong(box.Rotation * Vector3.up, moverExtents),
				SupportAlong(box.Rotation * Vector3.forward, moverExtents));
			if (Mathf.Abs(a.x) <= half.x && Mathf.Abs(a.y) <= half.y && Mathf.Abs(a.z) <= half.z)
			{
				return false;
			}
			Vector3 d = b - a;
			float enter = 0f, exit = 1f;
			for (int axis = 0; axis < 3; axis++)
			{
				float start = a[axis], delta = d[axis], extent = half[axis];
				if (Mathf.Abs(delta) < 1e-6f)
				{
					if (Mathf.Abs(start) > extent)
					{
						return false;
					}
					continue;
				}
				float t1 = (-extent - start) / delta;
				float t2 = (extent - start) / delta;
				if (t1 > t2)
				{
					(t1, t2) = (t2, t1);
				}
				enter = Mathf.Max(enter, t1);
				exit = Mathf.Min(exit, t2);
				if (enter > exit)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>How far a box of half extents <paramref name="extents"/> (world axes) reaches along the unit <paramref name="axis"/>.</summary>
		private static float SupportAlong(Vector3 axis, Vector3 extents)
		{
			return Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;
		}

		/// <summary>
		/// One teleporter's entry bookkeeping between polls: who was inside and where each character near it stood. A character
		/// is inside on a poll when its shape overlaps the volume, or when its move since the last poll passed through the
		/// volume (<see cref="IsSweptEntry"/>); it enters on the poll it is first inside (<see cref="Entered"/>), so a pass
		/// fires once and the poll after it, inside or beyond, does not fire again. Positions are kept for one poll only (the
		/// characters seen on it), so a character that leaves, despawns or changes scene is forgotten by the next poll, and a
		/// teleporting character is never remembered, so its jump is never a segment.
		/// </summary>
		internal sealed class SweptEntries<T> where T : class
		{
			private List<T> inside = new List<T>();
			private List<T> insideNow = new List<T>();
			private Dictionary<T, Vector3> previous = new Dictionary<T, Vector3>(FishMMO.Core.KeyComparers.For<T>());
			private Dictionary<T, Vector3> current = new Dictionary<T, Vector3>(FishMMO.Core.KeyComparers.For<T>());

			/// <summary>Characters whose position is remembered from the last poll (tests).</summary>
			public int Remembered => previous.Count;

			/// <summary>True when <paramref name="who"/> already counts as inside on this poll.</summary>
			public bool IsInsideNow(T who) => insideNow.Contains(who);

			/// <summary>Starts a poll.</summary>
			public void Begin()
			{
				insideNow.Clear();
				current.Clear();
			}

			/// <summary>
			/// One character seen near the volume on this poll, in the poll's order: <paramref name="position"/> and
			/// <paramref name="extents"/> are its shape's world centre and half extents, <paramref name="overlapping"/> whether
			/// its shape overlaps the volume now.
			/// </summary>
			public void Note(T who, Vector3 position, Vector3 extents, bool overlapping, bool teleporting, in SweepBox box)
			{
				if (who == null || insideNow.Contains(who))
				{
					return;
				}
				if (!teleporting && !current.ContainsKey(who))
				{
					current.Add(who, position);
				}
				if (overlapping ||
					(!teleporting && previous.TryGetValue(who, out Vector3 from) && IsSweptEntry(from, position, extents, box, MaxSweepStepMeters)))
				{
					insideNow.Add(who);
				}
			}

			/// <summary>Ends a poll: fills <paramref name="entered"/> with who entered on it, in the poll's order.</summary>
			public void End(List<T> entered)
			{
				Entered(inside, insideNow, entered);
				(inside, insideNow) = (insideNow, inside);
				insideNow.Clear();
				(previous, current) = (current, previous);
				current.Clear();
			}

			/// <summary>Forgets everything (the volume is off, or no player is near it).</summary>
			public void Clear()
			{
				inside.Clear();
				insideNow.Clear();
				previous.Clear();
				current.Clear();
			}
		}

#if UNITY_EDITOR
		/// <summary>
		/// The color used to draw the teleporter gizmo in the editor.
		/// </summary>
		public Color GizmoColor = Color.magenta;

		/// <summary>
		/// Draws a gizmo at the teleporter position for visualization in the Unity editor.
		/// </summary>
		void OnDrawGizmos()
		{
			Collider collider = gameObject.GetComponent<Collider>();
			if (collider != null)
			{
				collider.DrawGizmo(GizmoColor);
			}
		}
#endif

		/// <summary>
		/// Called when another collider enters the teleporter's trigger. Teleports the player
		/// character if valid and not already teleporting.
		/// </summary>
		/// <remarks>
		/// Server-only by a runtime check, not <c>#if UNITY_SERVER</c>. That define is absent in
		/// the editor, where the scene server is developed and run, so the compile-time guard made
		/// every scene teleporter a dead volume during development while working in a server
		/// build. The check is the one <c>BaseAction.IsServer</c> uses: the character's network
		/// object is initialised as a server object on this peer.
		/// </remarks>
		/// <param name="other">The collider that entered the trigger.</param>
		void OnTriggerEnter(Collider other)
		{
			if (PollWithoutPhysics ||
				other == null ||
				other.gameObject == null)
			{
				return;
			}

			IPlayerCharacter character = other.gameObject.GetComponent<IPlayerCharacter>();
			if (character == null)
			{
				return;
			}
			TryTeleport(character);
		}

		/// <summary>Teleports <paramref name="character"/> if it is a server character free to go and the portal lets it.</summary>
		private void TryTeleport(IPlayerCharacter character)
		{
			if (character.NetworkSystem == null ||
				!character.NetworkSystem.IsServerStarted)
			{
				return;
			}

			if (character.IsTeleporting)
			{
				Log.Debug("SceneTeleporter", "Character is already teleporting!");
				return;
			}

			// A dormant portal (PortalActivation) refuses, or activates when the player qualifies; the gate toasts its own refusals.
			if (!PortalGate.TryPass(character, gameObject))
			{
				return;
			}

			// Teleport the character to the destination baked under this teleporter's key.
			character.Teleport(TeleporterKey.Normalize(gameObject.name));
		}
	}
}