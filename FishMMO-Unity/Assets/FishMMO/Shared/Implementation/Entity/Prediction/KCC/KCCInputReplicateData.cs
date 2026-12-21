using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents a single frame of input data for KCC character replication and prediction.
	/// Used internally by <see cref="KCCController.SetInputs"/> and <see cref="PlayerInputController"/>.
	/// </summary>
	/// <remarks>A local frame only: what reaches the network is <see cref="CharacterReplicateData"/>.</remarks>
	public struct KCCInputReplicateData
	{
		/// <summary>
		/// Forward movement axis value (W/S or up/down).
		/// </summary>
		public float MoveAxisForward;

		/// <summary>
		/// Right movement axis value (A/D or left/right).
		/// </summary>
		public float MoveAxisRight;

		/// <summary>
		/// Bitmask of movement flags (jump, crouch, sprint, etc).
		/// Each flag is a bit position defined by <see cref="KCCMoveFlags"/>.
		/// </summary>
		public int MoveFlags;

		/// <summary>
		/// Camera position for this input frame.
		/// </summary>
		public Vector3 CameraPosition;

		/// <summary>
		/// Camera rotation for this input frame.
		/// </summary>
		public Quaternion CameraRotation;

		/// <summary>
		/// Constructs a new input replicate data frame with movement and camera info.
		/// </summary>
		/// <param name="moveAxisForward">Forward axis value.</param>
		/// <param name="moveAxisRight">Right axis value.</param>
		/// <param name="moveFlags">Movement flags bitmask.</param>
		/// <param name="cameraPosition">Camera position.</param>
		/// <param name="cameraRotation">Camera rotation.</param>
		public KCCInputReplicateData(float moveAxisForward, float moveAxisRight, int moveFlags, Vector3 cameraPosition, Quaternion cameraRotation) : this()
		{
			MoveAxisForward = moveAxisForward;
			MoveAxisRight = moveAxisRight;
			MoveFlags = moveFlags;
			CameraPosition = cameraPosition;
			CameraRotation = cameraRotation;
			tick = 0;
		}

		/// <summary>The tick the frame belongs to.</summary>
		private uint tick;

		/// <summary>Kept for callers that dispose frames; nothing to release.</summary>
		public void Dispose() { }

		/// <summary>The tick the frame belongs to.</summary>
		public uint GetTick() => tick;

		/// <summary>Sets the tick the frame belongs to.</summary>
		public void SetTick(uint value) => tick = value;
	}
}