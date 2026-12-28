using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// A door leaf that swings away from whoever walks up to it and shuts behind them.
	/// </summary>
	/// <remarks>
	/// Only something to look at: the leaf has no collider, so a doorway is always open to the movement code on the client and
	/// on the server alike and a door can never cause a correction. A door that has to keep people out belongs to the world's
	/// switches, which are networked. <see cref="StructureLife"/> runs the doors near the camera; the others stand still and
	/// cost nothing.
	/// </remarks>
	[DisallowMultipleComponent]
	public sealed class StructureDoor : MonoBehaviour
	{
		[Tooltip("How far it swings, degrees.")]
		public float Swing = 95f;

		[Tooltip("How near somebody has to be, metres.")]
		public float Reach = 1.9f;

		[Tooltip("The middle of the doorway in this leaf's own space.")]
		public Vector3 Doorway = new Vector3(0.65f, 1f, 0f);

		private const float LookEvery = 0.2f;
		private static readonly Collider[] found = new Collider[8];

		private Quaternion shut;
		private Vector3 facing;
		private float wanted;
		private float angle;
		private float nextLook;

		/// <summary>The middle of the doorway in the world.</summary>
		internal Vector3 Middle { get; private set; }

		private void OnEnable()
		{
			// Nobody watches a door on a server.
			if (!Application.isPlaying || Application.isBatchMode) return;
			shut = transform.localRotation;
			Middle = transform.TransformPoint(Doorway);
			facing = transform.forward;
			angle = wanted = 0f;
			// A street of houses does not look all at once.
			nextLook = Time.time + Random.value * LookEvery;
			StructureLife.Add(this);
		}

		private void OnDisable() => StructureLife.Remove(this);

		/// <summary>One frame of a door the player can see.</summary>
		internal void Run(float now, float seconds)
		{
			if (now >= nextLook)
			{
				nextLook = now + LookEvery;
				Look();
			}
			if (Mathf.Approximately(angle, wanted)) return;
			angle = Mathf.MoveTowards(angle, wanted, Swing * 3.2f * seconds);
			transform.localRotation = shut * Quaternion.Euler(0f, angle, 0f);
		}

		private void Look()
		{
			int layer = Constants.Layers.Index.Player;
			int count = gameObject.scene.GetPhysicsScene().OverlapSphere(Middle, Reach, found, layer >= 0 ? 1 << layer : ~0, QueryTriggerInteraction.Ignore);
			if (count == 0)
			{
				wanted = 0f;
				return;
			}
			if (!Mathf.Approximately(wanted, 0f)) return;
			// Away from the first who comes; it stays that way until everybody has left. A leaf hung the other way round turns the
			// other way round.
			bool front = Vector3.Dot(found[0].transform.position - Middle, facing) >= 0f, mirrored = Doorway.x * transform.localScale.x < 0f;
			wanted = front != mirrored ? Swing : -Swing;
		}
	}
}
