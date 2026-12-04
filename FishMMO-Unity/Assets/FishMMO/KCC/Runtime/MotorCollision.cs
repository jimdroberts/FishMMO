using System;
using UnityEngine;

namespace KinematicCharacterController
{
	/* FISHMMO EDIT: the motor's collision seam.
	 *
	 * Every query the motor makes, and every fact it needs about what a query found, goes through IMotorCollision,
	 * and what a query found is a MotorBody, not a Collider. A Collider can only be touched on the main thread and
	 * only PhysX can answer one; a body id is plain data any backend can hand out and any thread can carry. The
	 * PhysX backend (PhysXMotorCollision) answers exactly as the motor's own PhysicsScene calls did. */

	/// <summary>
	/// A body a motor query found, the same from one query and one tick to the next. For PhysX it is the collider's
	/// entity id; other backends hand out their own stable ids. <see cref="None"/> is no body.
	/// </summary>
	public readonly struct MotorBody : IEquatable<MotorBody>
	{
		public readonly ulong Id;

		public MotorBody(ulong id)
		{
			Id = id;
		}

		public static readonly MotorBody None = default;

		public bool IsNone => Id == 0;

		public static MotorBody Of(Collider collider) =>
			ReferenceEquals(collider, null) ? None : new MotorBody(EntityId.ToULong(collider.GetEntityId()));

		public bool Equals(MotorBody other) => Id == other.Id;
		public override bool Equals(object obj) => obj is MotorBody other && Id == other.Id;
		public override int GetHashCode() => Id.GetHashCode();
		public static bool operator ==(MotorBody a, MotorBody b) => a.Id == b.Id;
		public static bool operator !=(MotorBody a, MotorBody b) => a.Id != b.Id;
		public override string ToString() => IsNone ? "none" : $"body {Id}";
	}

	/// <summary>What the motor needs to know about a body beyond its shape: its rigidbody, if any.</summary>
	[Flags]
	public enum MotorBodyFlags : byte
	{
		None = 0,
		/// <summary>The collider has an attached rigidbody.</summary>
		Rigidbody = 1,
		/// <summary>That rigidbody is kinematic.</summary>
		Kinematic = 2,
		/// <summary>That rigidbody carries a <see cref="PhysicsMover"/> (worked out where the flags are made, so the motor step
		/// never asks the rigidbody's GameObject itself).</summary>
		Mover = 4,
	}

	/// <summary>
	/// Counts the network ticks the players were stepped on, so a backend whose world mirrors moving colliders can bring it
	/// up to date once a tick (the tick loop bumps it before stepping the players).
	/// </summary>
	public static class MotorCollisionTick
	{
		public static uint Current;
	}

	/// <summary>One hit of a sweep or a raycast.</summary>
	public struct MotorHit
	{
		public MotorBody Body;
		public MotorBodyFlags Flags;
		public Vector3 Point;
		public Vector3 Normal;
		public float Distance;
	}

	/// <summary>One body an overlap found.</summary>
	public struct MotorOverlap
	{
		public MotorBody Body;
		public MotorBodyFlags Flags;
	}

	/// <summary>The character's capsule as a query shape: its collider (for PhysX) and its local geometry.</summary>
	public struct MotorCapsule
	{
		public CapsuleCollider Collider;
		public float Radius;
		public float Height;
		public Vector3 Center;
	}

	/// <summary>
	/// The queries a character motor makes, answered by one collision backend for one scene (or one stacked copy).
	/// Results are unsorted, as PhysX returns them; the motor filters and picks.
	/// </summary>
	public interface IMotorCollision
	{
		int OverlapCapsule(Vector3 bottom, Vector3 top, float radius, int layers, QueryTriggerInteraction triggers, MotorOverlap[] results);

		int CapsuleCast(Vector3 bottom, Vector3 top, float radius, Vector3 direction, float distance, int layers, QueryTriggerInteraction triggers, MotorHit[] results);

		int Raycast(Vector3 origin, Vector3 direction, float distance, int layers, QueryTriggerInteraction triggers, MotorHit[] results);

		/// <summary>The direction and distance that take the capsule at this pose out of the body; false when they do not touch.</summary>
		bool ComputePenetration(in MotorCapsule capsule, Vector3 position, Quaternion rotation, MotorBody body, out Vector3 direction, out float distance);

		/// <summary>The body's attached rigidbody, or null (always null for a backend without rigidbodies). Main thread only.</summary>
		Rigidbody AttachedRigidbody(MotorBody body);

		/// <summary>The collider a body stands for, or null when the backend has none. Main thread only.</summary>
		Collider ColliderOf(MotorBody body);

		/* FISHMMO EDIT: motor steps on worker threads. */
		/// <summary>
		/// True when this motor's queries may run on a worker thread, alongside other motors' (each motor has its own
		/// instance), once <see cref="PrepareForStep"/> ran on the main thread this tick.
		/// </summary>
		bool ThreadSafe { get; }

		/// <summary>Brings what the queries read up to date, on the main thread, before a step that may run off it.</summary>
		void PrepareForStep();
	}

	/// <summary>The motor's queries answered by a PhysX scene, exactly as the motor's own PhysicsScene calls answered them.</summary>
	public sealed class PhysXMotorCollision : IMotorCollision
	{
		public readonly PhysicsScene Scene;

		// Raw PhysX results, kept from the last query of each kind so the bodies they name resolve without a lookup.
		private Collider[] overlapped = new Collider[KinematicCharacterMotor.MaxCollisionBudget];
		private int overlappedCount;
		private RaycastHit[] hits = new RaycastHit[KinematicCharacterMotor.MaxHitsBudget];
		private int hitCount;

		/// <summary>PhysX scene queries belong to the main thread.</summary>
		public bool ThreadSafe => false;

		public void PrepareForStep()
		{
		}

		public PhysXMotorCollision(PhysicsScene scene)
		{
			Scene = scene;
		}

		private static MotorBodyFlags FlagsOf(Collider collider) => FlagsOf(collider.attachedRigidbody);

		/// <summary>The motor's flags for a body with <paramref name="rigidbody"/> attached (main thread: it reads the rigidbody).</summary>
		public static MotorBodyFlags FlagsOf(Rigidbody rigidbody)
		{
			if (rigidbody == null)
			{
				return MotorBodyFlags.None;
			}
			MotorBodyFlags flags = rigidbody.isKinematic ? MotorBodyFlags.Rigidbody | MotorBodyFlags.Kinematic : MotorBodyFlags.Rigidbody;
			if (rigidbody.TryGetComponent(out PhysicsMover _))
			{
				flags |= MotorBodyFlags.Mover;
			}
			return flags;
		}

		public int OverlapCapsule(Vector3 bottom, Vector3 top, float radius, int layers, QueryTriggerInteraction triggers, MotorOverlap[] results)
		{
			if (overlapped.Length < results.Length)
			{
				overlapped = new Collider[results.Length];
			}
			int count = Scene.OverlapCapsule(bottom, top, radius, overlapped, layers, triggers);
			count = Math.Min(count, results.Length);
			if (MotorQueryShadow.Recording)
			{
				MotorQueryShadow.RecordOverlap(Scene, bottom, top, radius, layers, triggers, overlapped, count);
			}
			overlappedCount = count;
			for (int i = 0; i < count; ++i)
			{
				Collider collider = overlapped[i];
				results[i] = new MotorOverlap { Body = MotorBody.Of(collider), Flags = FlagsOf(collider) };
			}
			return count;
		}

		public int CapsuleCast(Vector3 bottom, Vector3 top, float radius, Vector3 direction, float distance, int layers, QueryTriggerInteraction triggers, MotorHit[] results)
		{
			EnsureHits(results.Length);
			int count = Math.Min(Scene.CapsuleCast(bottom, top, radius, direction, hits, distance, layers, triggers), results.Length);
			if (MotorQueryShadow.Recording)
			{
				MotorQueryShadow.RecordCapsulecast(Scene, bottom, top, radius, direction, distance, layers, triggers, hits, count);
			}
			return CopyHits(count, results);
		}

		public int Raycast(Vector3 origin, Vector3 direction, float distance, int layers, QueryTriggerInteraction triggers, MotorHit[] results)
		{
			EnsureHits(results.Length);
			int count = Math.Min(Scene.Raycast(origin, direction, hits, distance, layers, triggers), results.Length);
			if (MotorQueryShadow.Recording)
			{
				MotorQueryShadow.RecordRaycast(Scene, origin, direction, distance, layers, triggers, hits, count);
			}
			return CopyHits(count, results);
		}

		private void EnsureHits(int length)
		{
			if (hits.Length < length)
			{
				hits = new RaycastHit[length];
			}
		}

		private int CopyHits(int count, MotorHit[] results)
		{
			hitCount = count;
			for (int i = 0; i < count; ++i)
			{
				RaycastHit hit = hits[i];
				Collider collider = hit.collider;
				results[i] = new MotorHit
				{
					Body = MotorBody.Of(collider),
					Flags = FlagsOf(collider),
					Point = hit.point,
					Normal = hit.normal,
					Distance = hit.distance,
				};
			}
			return count;
		}

		public bool ComputePenetration(in MotorCapsule capsule, Vector3 position, Quaternion rotation, MotorBody body, out Vector3 direction, out float distance)
		{
			Collider collider = ColliderOf(body);
			if (collider == null)
			{
				direction = default;
				distance = 0f;
				return false;
			}
			Transform transform = collider.transform;
			return Physics.ComputePenetration(capsule.Collider, position, rotation, collider, transform.position, transform.rotation, out direction, out distance);
		}

		public Rigidbody AttachedRigidbody(MotorBody body)
		{
			Collider collider = ColliderOf(body);
			return collider != null ? collider.attachedRigidbody : null;
		}

		public Collider ColliderOf(MotorBody body)
		{
			if (body.IsNone)
			{
				return null;
			}
			// The bodies the motor asks about are nearly always from its last query of that kind.
			for (int i = 0; i < overlappedCount; ++i)
			{
				Collider collider = overlapped[i];
				if (collider != null && MotorBody.Of(collider) == body)
				{
					return collider;
				}
			}
			for (int i = 0; i < hitCount; ++i)
			{
				Collider collider = hits[i].collider;
				if (collider != null && MotorBody.Of(collider) == body)
				{
					return collider;
				}
			}
			return Resources.EntityIdToObject(EntityId.FromULong(body.Id)) as Collider;
		}
	}
}
