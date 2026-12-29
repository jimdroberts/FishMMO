using UnityEngine;
using UnityEngine.AI;

namespace FishMMO.Server.Core.World.SceneServer
{
	/// <summary>
	/// The one door between an NPC's brain and whatever moves it across the NavMesh.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Every state, pet routine and controller partial goes through this rather than touching a
	/// <c>NavMeshAgent</c>, so what moves the NPC can change without a call site changing: by default a slot in
	/// the batched NPC movement system (steering of our own over the low-level NavMesh API, stepped in jobs on the
	/// tick), with the agent kept as a fallback. A source-pin test keeps it that way.
	/// </para>
	/// <para>
	/// The surface is exactly what the call sites use, named for what each does. Members are thin: no
	/// guards are added, so a caller that relied on the agent throwing or doing nothing keeps that
	/// behaviour. The guarded movement API (TryMoveTo, Stop, Resume, WarpTo) stays on the controller.
	/// </para>
	/// </remarks>
	public interface INpcNavigator
	{
		/// <summary>
		/// False once the body behind the navigator has been destroyed with its GameObject. Answers the
		/// same question an <c>agent == null</c> test did, Unity's destroyed-object null included.
		/// </summary>
		bool Exists { get; }

		/// <summary>Whether the navigator takes part in the simulation at all. Off while a dormant NPC is parked.</summary>
		bool Enabled { get; set; }

		/// <summary>Enabled, and on an active GameObject.</summary>
		bool IsActiveAndEnabled { get; }

		/// <summary>Seated on a NavMesh.</summary>
		bool IsOnNavMesh { get; }

		/// <summary>
		/// <see cref="Exists"/>, <see cref="IsActiveAndEnabled"/> and <see cref="IsOnNavMesh"/> together:
		/// whether it can take path and stop commands. Never wakes a parked NPC; the controller does that.
		/// </summary>
		bool IsUsable { get; }

		/// <summary>Top speed along the path, in metres per second.</summary>
		float Speed { get; set; }

		/// <summary>Turn rate, in degrees per second, that the tick step turns the body at.</summary>
		float AngularSpeed { get; }

		/// <summary>The body's radius on the NavMesh.</summary>
		float Radius { get; set; }

		/// <summary>The body's height on the NavMesh.</summary>
		float Height { get; set; }

		/// <summary>How close to the destination counts as there, by the navigator's own measure.</summary>
		float StoppingDistance { get; }

		/// <summary>Held in place with the path kept. Set directly, without the controller's usability guard.</summary>
		bool IsStopped { get; set; }

		/// <summary>The NavMesh areas it may walk, as a bit mask.</summary>
		int AreaMask { get; set; }

		/// <summary>Prices one NavMesh area for path finding.</summary>
		void SetAreaCost(int area, float cost);

		/// <summary>Priority among other navigators for local avoidance (lower is more important).</summary>
		int AvoidancePriority { get; set; }

		/// <summary>
		/// Takes the navigator off the frame and puts it on the network tick: it keeps simulating but never
		/// writes the transform or its rotation, does no crowd avoidance, and leaves off-mesh links for the
		/// controller to walk. Called once when the brain is bound.
		/// </summary>
		void ConfigureForTickStepping();

		/// <summary>Asks for a path to a position, as given (no NavMesh sampling). False when the request was refused.</summary>
		bool SetDestination(Vector3 destination);

		/// <summary>Drops the current path without moving.</summary>
		void ResetPath();

		/// <summary>Re-seats it at a position, which must already be on the NavMesh. False when that failed.</summary>
		bool Warp(Vector3 position);

		/// <summary>A path request is still being computed.</summary>
		bool PathPending { get; }

		/// <summary>A path is held.</summary>
		bool HasPath { get; }

		/// <summary>Whether the held path reaches the destination, stops short of it, or is invalid.</summary>
		NavMeshPathStatus PathStatus { get; }

		/// <summary>A shut door stopped its last step: the path goes on behind it.</summary>
		bool HeldByDoor { get; }

		/// <summary>Distance left along the held path.</summary>
		float RemainingDistance { get; }

		/// <summary>The simulated velocity this frame.</summary>
		Vector3 Velocity { get; }

		/// <summary>The velocity it would like, before acceleration limits.</summary>
		Vector3 DesiredVelocity { get; }

		/// <summary>
		/// The simulated position. Writing it re-seats the simulation there, projected onto the NavMesh,
		/// so reading it back gives the point the mesh allowed.
		/// </summary>
		Vector3 NextPosition { get; set; }

		/// <summary>Standing on an off-mesh link (a ladder, a rope, a ledge).</summary>
		bool IsOnOffMeshLink { get; }

		/// <summary>The two ends of the off-mesh link it stands on.</summary>
		void GetCurrentOffMeshLink(out Vector3 start, out Vector3 end);

		/// <summary>Finishes the off-mesh link it stands on, seating it on the far end.</summary>
		void CompleteOffMeshLink();
	}
}
