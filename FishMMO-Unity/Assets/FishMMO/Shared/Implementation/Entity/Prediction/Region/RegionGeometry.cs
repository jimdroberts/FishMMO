using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Point-containment helpers for region colliders. Axis-aligned <c>Collider.bounds</c> is
	/// wrong for rotated boxes, so boxes are tested in their own local space; other convex
	/// colliders use <see cref="Collider.ClosestPoint"/>; anything else falls back to bounds.
	/// </summary>
	public static class RegionGeometry
	{
		/// <summary>
		/// Pure test: is <paramref name="localPoint"/> (already in the box's local space) inside a
		/// box with the given local <paramref name="center"/> and <paramref name="size"/>?
		/// </summary>
		public static bool BoxContainsLocalPoint(Vector3 localPoint, Vector3 center, Vector3 size)
		{
			Vector3 half = size * 0.5f;
			Vector3 d = localPoint - center;
			return Mathf.Abs(d.x) <= Mathf.Abs(half.x)
				&& Mathf.Abs(d.y) <= Mathf.Abs(half.y)
				&& Mathf.Abs(d.z) <= Mathf.Abs(half.z);
		}

		/// <summary>
		/// A region's volume as plain numbers, read from its collider once a pass so that testing a crowd against it asks
		/// physics nothing. The same volume a contact sensor's overlap query uses: a box turned with its transform, a sphere
		/// or a capsule, each at its transform's scale.
		/// </summary>
		public struct Volume
		{
			private enum Shape : byte { None, Box, Rounded }

			private Shape shape;
			/// <summary>The box: its middle, half its size, and the turn into its own axes.</summary>
			private Vector3 center, half;
			private Quaternion toLocal;
			/// <summary>The sphere or capsule: the ends of its middle line, and its radius.</summary>
			private Vector3 end0, end1;
			private float radius;

			/// <summary>The world box round the volume.</summary>
			public Vector3 Min { get; private set; }
			public Vector3 Max { get; private set; }

			/// <summary>Whether a collider of this kind can be read: a box, a sphere or a capsule.</summary>
			public static bool Supports(Collider collider) => collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider;

			/// <summary>Reads <paramref name="collider"/>'s volume as it stands. False for a kind <see cref="Supports"/> refuses.</summary>
			public static bool TryRead(Collider collider, out Volume volume)
			{
				volume = default;
				if (collider == null)
				{
					return false;
				}
				Transform at = collider.transform;
				Vector3 scale = at.lossyScale;
				scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
				if (collider is BoxCollider box)
				{
					Quaternion turn = at.rotation;
					volume.shape = Shape.Box;
					volume.center = at.TransformPoint(box.center);
					volume.half = Vector3.Scale(box.size, scale) * 0.5f;
					volume.half = new Vector3(Mathf.Abs(volume.half.x), Mathf.Abs(volume.half.y), Mathf.Abs(volume.half.z));
					volume.toLocal = Quaternion.Inverse(turn);
					Vector3 x = turn * new Vector3(volume.half.x, 0f, 0f), y = turn * new Vector3(0f, volume.half.y, 0f), z = turn * new Vector3(0f, 0f, volume.half.z);
					Vector3 extent = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
						Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
					volume.Min = volume.center - extent;
					volume.Max = volume.center + extent;
					return true;
				}
				if (collider is SphereCollider sphere)
				{
					volume.radius = sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
					volume.end0 = volume.end1 = at.TransformPoint(sphere.center);
				}
				else if (collider is CapsuleCollider capsule)
				{
					int along = capsule.direction;
					float across = along == 0 ? Mathf.Max(scale.y, scale.z) : along == 2 ? Mathf.Max(scale.x, scale.y) : Mathf.Max(scale.x, scale.z);
					Vector3 axis = along == 0 ? Vector3.right : along == 2 ? Vector3.forward : Vector3.up;
					volume.radius = capsule.radius * across;
					Vector3 offset = at.rotation * axis * Mathf.Max(0f, capsule.height * scale[along] * 0.5f - volume.radius);
					Vector3 middle = at.TransformPoint(capsule.center);
					volume.end0 = middle - offset;
					volume.end1 = middle + offset;
				}
				else
				{
					return false;
				}
				volume.shape = Shape.Rounded;
				Vector3 reach = new Vector3(volume.radius, volume.radius, volume.radius);
				volume.Min = Vector3.Min(volume.end0, volume.end1) - reach;
				volume.Max = Vector3.Max(volume.end0, volume.end1) + reach;
				return true;
			}

			/// <summary>True when everything within <paramref name="reach"/> of <paramref name="point"/> is inside the volume: no closer test is needed.</summary>
			public bool SurelyHolds(Vector3 point, float reach)
			{
				if (shape == Shape.Box)
				{
					Vector3 local = toLocal * (point - center);
					return Mathf.Abs(local.x) + reach <= half.x && Mathf.Abs(local.y) + reach <= half.y && Mathf.Abs(local.z) + reach <= half.z;
				}
				float room = radius - reach;
				return shape == Shape.Rounded && room >= 0f && SquaredDistance(point) <= room * room;
			}

			/// <summary>True when the capsule from <paramref name="a"/> to <paramref name="b"/>, <paramref name="bodyRadius"/> thick, touches the volume.</summary>
			public bool Touches(Vector3 a, Vector3 b, float bodyRadius)
			{
				if (shape == Shape.None)
				{
					return false;
				}
				float reach = shape == Shape.Box ? bodyRadius : bodyRadius + radius;
				float reachSquared = reach * reach;
				float atA = SquaredDistance(a), atB = SquaredDistance(b);
				if (atA <= reachSquared || atB <= reachSquared)
				{
					return true;
				}
				/* The distance from a convex volume to a point moving along a line is convex, so its least value is closed in on
				 * from both sides. Only a body whose ends are both outside gets this far, and one farther than its own length away
				 * cannot touch. */
				float length = Vector3.Distance(a, b);
				if (Mathf.Sqrt(Mathf.Min(atA, atB)) > reach + length)
				{
					return false;
				}
				float low = 0f, high = 1f;
				for (int i = 0; i < NarrowingSteps; i++)
				{
					float first = low + (high - low) / 3f, second = high - (high - low) / 3f;
					float atFirst = SquaredDistance(Vector3.LerpUnclamped(a, b, first)), atSecond = SquaredDistance(Vector3.LerpUnclamped(a, b, second));
					if (atFirst <= reachSquared || atSecond <= reachSquared)
					{
						return true;
					}
					if (atFirst < atSecond)
					{
						high = second;
					}
					else
					{
						low = first;
					}
				}
				return false;
			}

			/// <summary>Steps of <see cref="Touches"/>, each leaving two thirds of the line: under a tenth of a millimetre of a two metre body.</summary>
			private const int NarrowingSteps = 26;

			/// <summary>From <paramref name="point"/> to the box, or to the middle line of a sphere or capsule, squared.</summary>
			private float SquaredDistance(Vector3 point)
			{
				if (shape == Shape.Box)
				{
					Vector3 local = toLocal * (point - center);
					float x = Mathf.Max(0f, Mathf.Abs(local.x) - half.x), y = Mathf.Max(0f, Mathf.Abs(local.y) - half.y), z = Mathf.Max(0f, Mathf.Abs(local.z) - half.z);
					return x * x + y * y + z * z;
				}
				Vector3 line = end1 - end0;
				float squared = line.sqrMagnitude;
				float along = squared > 0f ? Mathf.Clamp01(Vector3.Dot(point - end0, line) / squared) : 0f;
				return (point - (end0 + line * along)).sqrMagnitude;
			}
		}

		/// <summary>
		/// Returns true when <paramref name="worldPoint"/> lies inside <paramref name="collider"/>.
		/// Null colliders never contain anything.
		/// </summary>
		public static bool ContainsPoint(Collider collider, Vector3 worldPoint)
		{
			if (collider == null)
			{
				return false;
			}
			if (collider is BoxCollider box)
			{
				Vector3 local = box.transform.InverseTransformPoint(worldPoint);
				return BoxContainsLocalPoint(local, box.center, box.size);
			}
			if (collider is SphereCollider || collider is CapsuleCollider ||
				(collider is MeshCollider mesh && mesh.convex))
			{
				Vector3 closest = collider.ClosestPoint(worldPoint);
				return (closest - worldPoint).sqrMagnitude <= 1e-6f;
			}
			return collider.bounds.Contains(worldPoint);
		}
	}
}
