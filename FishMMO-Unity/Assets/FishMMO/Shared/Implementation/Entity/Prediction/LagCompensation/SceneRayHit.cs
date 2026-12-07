using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// One thing a ray met: <see cref="RaycastHit"/> with the collider as a value of its own, since a character met through its
	/// stand-in (<see cref="RewoundBodies"/>) is reported as itself.
	/// </summary>
	public struct SceneRayHit
	{
		public Collider Collider;
		public Vector3 Point;
		public Vector3 Normal;

		/// <summary>How far along the ray, metres.</summary>
		public float Distance;

		public SceneRayHit(Collider collider, in RaycastHit hit)
		{
			Collider = collider;
			Point = hit.point;
			Normal = hit.normal;
			Distance = hit.distance;
		}
	}
}
