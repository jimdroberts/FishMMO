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
		/// True when the server does not step physics (PhysicsTicker in SyncOnly mode): trigger callbacks never fire then, so
		/// the server calls <see cref="PollAll"/> once a tick instead and the trigger callback stands down.
		/// </summary>
		public static bool PollWithoutPhysics;

		/// <summary>Enabled teleporters, polled by <see cref="PollAll"/>.</summary>
		private static readonly List<SceneTeleporter> active = new List<SceneTeleporter>();

		/// <summary>Overlap results, shared by every poll (main thread only).</summary>
		private static readonly Collider[] hits = new Collider[32];

		/// <summary>Characters that entered on this poll (scratch, main thread only).</summary>
		private static readonly List<IPlayerCharacter> entered = new List<IPlayerCharacter>();

		/// <summary>The characters inside after the last poll: a character fires on the poll it enters, as OnTriggerEnter would.</summary>
		private readonly List<IPlayerCharacter> inside = new List<IPlayerCharacter>();
		private readonly List<IPlayerCharacter> insideNow = new List<IPlayerCharacter>();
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
			inside.Clear();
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
				inside.Clear();
				return;
			}
			Bounds bounds = volume.bounds;
			if (!LagCompensationRegistry.AnyPlayerWithin(gameObject.scene, bounds, LagCompensationRegistry.RecordedSlack))
			{
				inside.Clear();
				return;
			}

			insideNow.Clear();
			int count = gameObject.scene.GetPhysicsScene().OverlapBox(bounds.center, bounds.extents, hits, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
			Transform own = volume.transform;
			for (int i = 0; i < count; i++)
			{
				Collider hit = hits[i];
				hits[i] = null;
				if (hit == null || hit == volume)
				{
					continue;
				}
				IPlayerCharacter character = hit.GetComponent<IPlayerCharacter>();
				if (character == null || insideNow.Contains(character))
				{
					continue;
				}
				// The bounds overlap; the shapes must too, as the trigger's contact required.
				Transform other = hit.transform;
				if (!Physics.ComputePenetration(volume, own.position, own.rotation, hit, other.position, other.rotation, out _, out _))
				{
					continue;
				}
				insideNow.Add(character);
			}

			Entered(inside, insideNow, entered);
			inside.Clear();
			inside.AddRange(insideNow);
			insideNow.Clear();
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
			if (character.NetworkObject == null ||
				!character.NetworkObject.IsServerInitialized)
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