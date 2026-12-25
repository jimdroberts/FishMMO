using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>How a server keeps the contact pairs of its characters' bodies (<see cref="CharacterContacts.Mode"/>).</summary>
	public enum CharacterContactMode : byte
	{
		/// <summary>Every character's body makes contact pairs with whatever it overlaps, as the project's physics settings say.</summary>
		Kept = 0,
		/// <summary>A character's body makes no contact pairs with anything; every query still finds it.</summary>
		Dropped = 1,
		/// <summary>As <see cref="Dropped"/>, and every tick a few characters are asked for by a query where they stand: one not found is counted.</summary>
		Check = 2,
	}

	/// <summary>
	/// Keeps a server's characters out of PhysX's contact pairs while leaving them in every query.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> A player character is a kinematic Rigidbody with a capsule, moved every tick, and the project's physics
	/// settings make contact pairs for kinematic bodies against static and kinematic ones (all contact pairs). Each pose the
	/// server writes into PhysX at its once-a-tick sync then walks every pair the body is in and refreshes its contact
	/// manager: the scenery it stands on and every character near it. At 2,000 fighting players that upkeep was about 0.55
	/// ms of a 50 ms tick, nearly half of the sync, for contacts nothing on the server reads.
	/// </para>
	/// <para>
	/// <b>Why it changes nothing.</b> Nothing on the server reads contacts: no OnCollision callback, contact event or contact
	/// read, and the only trigger callback (a scene teleporter's) stands down when the teleporters are polled
	/// (<see cref="SceneTeleporter.PollWithoutPhysics"/>, scenes not stepped every tick), the only time anything is dropped. No query
	/// answers differently either, not even in the order of its hits, which readers depend on (a region's callbacks run in
	/// overlap order, a scene teleporter's poll teleports in it, a closest hit between equal distances goes to whichever is met
	/// first): CharacterContactsTests.DroppingAndRestoringBodies_ChangesNoAnswer asks every kind of query and batch command in
	/// one world with the characters' bodies as made, dropped and put back, through full steps taken either way, and every
	/// answer is the same in order to the last bit. The fight replay's CharacterContactsDropped row compares every byte sent.
	/// </para>
	/// <para>
	/// <b>Whom.</b> Characters with a Rigidbody on their root (players): its excluded layers cover every collider attached to
	/// it. A character without one is a static collider and keeps what it has. The value the body had is put back when the
	/// character stops on the server or the mode goes back to <see cref="CharacterContactMode.Kept"/>, so a pooled character is
	/// reused as it was made.
	/// </para>
	/// <para>Main thread only. Touched when a character starts or stops on the server, never per tick (except the few a check asks for).</para>
	/// </remarks>
	public static class CharacterContacts
	{
		/// <summary>Every layer: the excluded layers of a body that makes no contact pairs.</summary>
		internal const int AllLayers = ~0;

		private static CharacterContactMode mode = CharacterContactMode.Kept;

		/// <summary>
		/// How characters' bodies keep contact pairs. Kept (the default) as the project's settings say. Setting it updates
		/// every character the server has now; a character that starts later takes it as it starts.
		/// </summary>
		public static CharacterContactMode Mode
		{
			get => mode;
			set
			{
				if (mode == value)
				{
					return;
				}
				mode = value;
				LagCompensationRegistry.ForEachRegistered(Apply);
			}
		}

		/// <summary>True when bodies are kept out of contact pairs now: a mode that drops them, on a server that reads no trigger callbacks.</summary>
		public static bool Dropping => mode != CharacterContactMode.Kept && SceneTeleporter.PollWithoutPhysics;

		/// <summary>Queries a check asked for a character where it stands (<see cref="CharacterContactMode.Check"/>).</summary>
		public static long Checked { get; private set; }

		/// <summary>Of <see cref="Checked"/>, those that did not find the character, or found its excluded layers changed by somebody else.</summary>
		public static long Missed { get; private set; }

		/// <summary>A body this class dropped, and what it had before.</summary>
		private struct DroppedBody
		{
			public Rigidbody Body;
			public Collider Shape;
			public int Original;
		}

		private static readonly List<DroppedBody> dropped = new List<DroppedBody>();

		/// <summary>Where each dropped body is in <see cref="dropped"/>.</summary>
		private static readonly Dictionary<Rigidbody, int> droppedAt = new Dictionary<Rigidbody, int>(SameBody.Instance);

		/// <summary>
		/// Bodies compared by reference: Unity's own equality calls two destroyed objects equal, and a body may be destroyed
		/// while it is still listed here (a scene closed under it).
		/// </summary>
		private sealed class SameBody : IEqualityComparer<Rigidbody>
		{
			public static readonly SameBody Instance = new SameBody();
			public bool Equals(Rigidbody a, Rigidbody b) => ReferenceEquals(a, b);
			public int GetHashCode(Rigidbody body) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(body);
		}

		/// <summary>Colliders of one character (scratch, main thread only).</summary>
		private static readonly List<Collider> shapes = new List<Collider>(4);

		/// <summary>A character the server started (<see cref="LagCompensationRegistry.Register"/>): dropped when the mode says so.</summary>
		internal static void Registered(CharacterPositionHistory history)
		{
			if (history != null && Dropping)
			{
				Apply(history);
			}
		}

		/// <summary>A character the server stopped or moved (<see cref="LagCompensationRegistry.Unregister"/>): its body is put back as it was.</summary>
		internal static void Unregistered(CharacterPositionHistory history)
		{
			if (dropped.Count > 0 && history != null && history.TryGetComponent(out Rigidbody body))
			{
				Restore(body);
			}
		}

		/// <summary>Drops or restores one character's body as the mode says.</summary>
		private static void Apply(CharacterPositionHistory history)
		{
			if (history == null || !history.TryGetComponent(out Rigidbody body))
			{
				return;
			}
			if (Dropping)
			{
				history.GetComponents(shapes);
				Collider shape = shapes.Count > 0 ? shapes[0] : null;
				shapes.Clear();
				Drop(body, shape);
			}
			else
			{
				Restore(body);
			}
		}

		/// <summary>Keeps <paramref name="body"/> out of every contact pair, remembering what it had. <paramref name="shape"/> is the collider a check asks for.</summary>
		internal static void Drop(Rigidbody body, Collider shape)
		{
			if (body == null || droppedAt.ContainsKey(body))
			{
				return;
			}
			int original = body.excludeLayers.value;
			droppedAt[body] = dropped.Count;
			dropped.Add(new DroppedBody { Body = body, Shape = shape, Original = original });
			if (original != AllLayers)
			{
				body.excludeLayers = AllLayers;
			}
		}

		/// <summary>Puts back what <paramref name="body"/> had before <see cref="Drop"/>; nothing when it was not dropped.</summary>
		internal static void Restore(Rigidbody body)
		{
			if (ReferenceEquals(body, null) || !droppedAt.TryGetValue(body, out int at))
			{
				return;
			}
			DroppedBody entry = dropped[at];
			int last = dropped.Count - 1;
			if (at != last)
			{
				DroppedBody moved = dropped[last];
				dropped[at] = moved;
				droppedAt[moved.Body] = at;
			}
			dropped.RemoveAt(last);
			droppedAt.Remove(body);
			if (body != null && body.excludeLayers.value != entry.Original)
			{
				body.excludeLayers = entry.Original;
			}
		}

		/// <summary>True when this class keeps <paramref name="body"/> out of contact pairs.</summary>
		internal static bool IsDropped(Rigidbody body) => !ReferenceEquals(body, null) && droppedAt.ContainsKey(body);

		/// <summary>Bodies kept out of contact pairs now.</summary>
		internal static int DroppedCount => dropped.Count;

		/// <summary>The next body a check asks for.</summary>
		private static int checkCursor;

		/// <summary>Overlap results of a check (main thread only); grows when one fills it.</summary>
		private static Collider[] checkHits = new Collider[64];

		/// <summary>Bodies a check asks for each tick.</summary>
		public const int ChecksPerTick = 16;

		/// <summary>
		/// In <see cref="CharacterContactMode.Check"/>, asks for a few dropped characters by a box overlap of their own bounds,
		/// on their layer, in their scene, and counts one the query does not return. After the tick's physics sync, main thread.
		/// </summary>
		public static void CheckSome()
		{
			if (mode != CharacterContactMode.Check || dropped.Count == 0)
			{
				return;
			}
			int asks = Mathf.Min(ChecksPerTick, dropped.Count);
			for (int i = 0; i < asks; i++)
			{
				if (checkCursor >= dropped.Count)
				{
					checkCursor = 0;
				}
				DroppedBody entry = dropped[checkCursor++];
				int found = Found(entry);
				if (found < 0)
				{
					continue;
				}
				Checked++;
				if (found == 0)
				{
					Missed++;
				}
			}
		}

		/// <summary>1 when a query finds the body's collider and its excluded layers are still all; 0 when not; -1 when it cannot be asked.</summary>
		private static int Found(DroppedBody entry)
		{
			Collider shape = entry.Shape;
			if (entry.Body == null || shape == null || !shape.enabled || !shape.gameObject.activeInHierarchy)
			{
				return -1;
			}
			if (entry.Body.excludeLayers.value != AllLayers)
			{
				return 0;
			}
			PhysicsScene physics = shape.gameObject.scene.GetPhysicsScene();
			Bounds bounds = shape.bounds;
			while (true)
			{
				int count = physics.OverlapBox(bounds.center, bounds.extents, checkHits, Quaternion.identity, 1 << shape.gameObject.layer, QueryTriggerInteraction.Collide);
				if (count == checkHits.Length)
				{
					if (checkHits.Length >= 4096)
					{
						return -1;
					}
					checkHits = new Collider[checkHits.Length * 2];
					continue;
				}
				for (int i = 0; i < count; i++)
				{
					if (ReferenceEquals(checkHits[i], shape))
					{
						System.Array.Clear(checkHits, 0, count);
						return 1;
					}
				}
				System.Array.Clear(checkHits, 0, count);
				return 0;
			}
		}

		/// <summary>Forgets every dropped body without touching it (tests; the registry's own clear).</summary>
		internal static void Clear()
		{
			dropped.Clear();
			droppedAt.Clear();
			checkCursor = 0;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetOnLoad()
		{
			Clear();
			mode = CharacterContactMode.Kept;
			Checked = 0;
			Missed = 0;
		}
	}
}
