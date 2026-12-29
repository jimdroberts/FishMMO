using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>The space a shut door fills: an upright box, turned about the vertical.</summary>
	public struct DoorLeaf
	{
		/// <summary>The scene copy it stands in.</summary>
		public PhysicsScene Scene;
		/// <summary>Its middle, in the world.</summary>
		public float3 Centre;
		/// <summary>Half its width, height and depth along its own axes.</summary>
		public float3 Half;
		/// <summary>The cosine and sine of its turn.</summary>
		public float Cos, Sin;
		/// <summary>Whether it is in the way of the eye too: not the gap a raised drawbridge leaves.</summary>
		public bool HidesView;

		/// <summary>The most a body is kept off it, metres: less than the NavMesh keeps from walls, so whoever walks past a door along its wall is not held by it.</summary>
		private const float MostRoom = 0.4f;

		/// <summary>How far off its face a body is stopped, metres.</summary>
		private const float Off = 0.01f;

		/// <summary>The box a collider fills when it stands at a pose, whatever its own turns and scale.</summary>
		public static DoorLeaf Of(Collider leaf, Vector3 position, Quaternion rotation, PhysicsScene scene, bool hidesView, float raised = 0f)
		{
			Vector3 middle, size;
			switch (leaf)
			{
				case BoxCollider box:
					middle = box.center;
					size = box.size;
					break;
				case MeshCollider mesh when mesh.sharedMesh != null:
					middle = mesh.sharedMesh.bounds.center;
					size = mesh.sharedMesh.bounds.size;
					break;
				default:
					Bounds bounds = leaf.bounds;
					middle = leaf.transform.InverseTransformPoint(bounds.center);
					size = leaf.transform.InverseTransformVector(bounds.size);
					break;
			}
			float yaw = rotation.eulerAngles.y;
			Quaternion upright = Quaternion.Euler(0f, yaw, 0f), lean = Quaternion.Inverse(upright) * rotation;
			Vector3 scale = leaf.transform.lossyScale;
			Vector3 half = Vector3.Scale(size, scale) * 0.5f;
			Vector3 x = lean * new Vector3(half.x, 0f, 0f), y = lean * new Vector3(0f, half.y, 0f), z = lean * new Vector3(0f, 0f, half.z);
			var reach = new float3(math.abs(x.x) + math.abs(y.x) + math.abs(z.x), math.abs(x.y) + math.abs(y.y) + math.abs(z.y), math.abs(x.z) + math.abs(y.z) + math.abs(z.z));
			float3 centre = position + rotation * Vector3.Scale(middle, scale);
			// The way over a lowered bridge is the space above it.
			reach.y += raised * 0.5f;
			centre.y += raised * 0.5f;
			return new DoorLeaf
			{
				Scene = scene,
				Centre = centre,
				Half = reach,
				Cos = math.cos(math.radians(yaw)),
				Sin = math.sin(math.radians(yaw)),
				HidesView = hidesView,
			};
		}

		private float2 Inward(float2 d) => new float2(d.x * Cos - d.y * Sin, d.x * Sin + d.y * Cos);

		private float2 Outward(float2 d) => new float2(d.x * Cos + d.y * Sin, -d.x * Sin + d.y * Cos);

		/// <summary>
		/// Stops a body's step at the door: it may slide along it, and step away from it, but not go into it or through it.
		/// Pure numbers, for a Burst job as well.
		/// </summary>
		/// <param name="from">Where its feet stand.</param>
		/// <param name="to">Where the step would take them; brought back when it is stopped.</param>
		/// <returns>True when the door was in the way.</returns>
		public bool Holds(float3 from, ref float3 to, float radius, float height)
		{
			float feet = math.min(from.y, to.y) - Centre.y;
			// Under the lintel of another storey, or over the door's top.
			if (feet > Half.y - 0.1f || feet + height < -Half.y)
			{
				return false;
			}
			float2 a = Inward(from.xz - Centre.xz), b = Inward(to.xz - Centre.xz);
			float2 h = Half.xz + math.clamp(radius, 0.05f, MostRoom);
			if (math.any(math.min(math.abs(a), math.abs(b)) >= h & math.sign(a) == math.sign(b)))
			{
				return false;
			}
			float2 gap = h - math.abs(a);
			int axis;
			if (math.all(gap > 0f))
			{
				// Against it already: along it or away from it only.
				axis = gap.x < gap.y ? 0 : 1;
				if (math.abs(b[axis]) >= math.abs(a[axis]) - 1e-4f && math.sign(b[axis]) == math.sign(a[axis]))
				{
					return false;
				}
				b[axis] = a[axis];
			}
			else
			{
				float2 d = b - a;
				float enter = 0f, leave = 1f;
				axis = -1;
				for (int i = 0; i < 2; i++)
				{
					if (math.abs(d[i]) < 1e-6f)
					{
						if (math.abs(a[i]) >= h[i])
						{
							return false;
						}
						continue;
					}
					float near = (-h[i] * math.sign(d[i]) - a[i]) / d[i], far = (h[i] * math.sign(d[i]) - a[i]) / d[i];
					if (near >= enter)
					{
						enter = near;
						axis = i;
					}
					leave = math.min(leave, far);
				}
				if (axis < 0 || enter > leave)
				{
					return false;
				}
				b[axis] = math.sign(a[axis]) * (h[axis] + Off);
			}
			float2 stopped = Centre.xz + Outward(b);
			to = new float3(stopped.x, to.y, stopped.y);
			return true;
		}

		/// <summary>Whether a straight line passes through it.</summary>
		public bool Cuts(float3 from, float3 to)
		{
			float2 a2 = Inward(from.xz - Centre.xz), b2 = Inward(to.xz - Centre.xz);
			float3 a = new float3(a2.x, from.y - Centre.y, a2.y), d = new float3(b2.x, to.y - Centre.y, b2.y) - a;
			float enter = 0f, leave = 1f;
			for (int i = 0; i < 3; i++)
			{
				if (math.abs(d[i]) < 1e-6f)
				{
					if (math.abs(a[i]) >= Half[i])
					{
						return false;
					}
					continue;
				}
				float near = (-Half[i] * math.sign(d[i]) - a[i]) / d[i], far = (Half[i] * math.sign(d[i]) - a[i]) / d[i];
				enter = math.max(enter, near);
				leave = math.min(leave, far);
			}
			return enter <= leave;
		}
	}

	/// <summary>
	/// The doors that stand shut now, in every scene copy of this process: what stops a creature and what it cannot see through.
	/// </summary>
	/// <remarks>
	/// A creature's way is found on a NavMesh every copy of a scene shares, and a door is open in one copy and shut in another:
	/// the mesh cannot say so, and creatures are moved without asking the colliders. Doors say it here instead, when they shut
	/// and when they open (<c>SwitchTargetMover</c>), which is seldom; whoever moves creatures asks every tick.
	/// </remarks>
	public static class ShutDoors
	{
		private static readonly Dictionary<Object, DoorLeaf[]> shut = new Dictionary<Object, DoorLeaf[]>();
		private static readonly List<DoorLeaf> leaves = new List<DoorLeaf>();
		private static readonly List<(PhysicsScene Scene, int Start, int Count)> scenes = new List<(PhysicsScene, int, int)>();
		private static readonly List<Object> gone = new List<Object>();
		private static bool stale;

		/// <summary>Goes up with every door that opens or shuts.</summary>
		public static int Version { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Clear()
		{
			shut.Clear();
			stale = true;
			Version++;
		}

		/// <summary>A door has shut.</summary>
		public static void Shut(Object door, DoorLeaf[] itsLeaves)
		{
			shut[door] = itsLeaves;
			stale = true;
			Version++;
		}

		/// <summary>A door is no longer shut, or no longer there.</summary>
		public static void Open(Object door)
		{
			if (shut.Remove(door))
			{
				stale = true;
				Version++;
			}
		}

		/// <summary>Every leaf that is shut, those of one scene copy side by side.</summary>
		public static IReadOnlyList<DoorLeaf> Leaves
		{
			get
			{
				Sort();
				return leaves;
			}
		}

		/// <summary>Which of <see cref="Leaves"/> stand in which scene copy.</summary>
		public static IReadOnlyList<(PhysicsScene Scene, int Start, int Count)> Scenes
		{
			get
			{
				Sort();
				return scenes;
			}
		}

		/// <summary>Whether a shut door stands between two points of a scene copy.</summary>
		public static bool Between(PhysicsScene scene, Vector3 from, Vector3 to)
		{
			Sort();
			for (int s = 0; s < scenes.Count; s++)
			{
				if (!scenes[s].Scene.Equals(scene))
				{
					continue;
				}
				for (int i = scenes[s].Start; i < scenes[s].Start + scenes[s].Count; i++)
				{
					if (leaves[i].HidesView && leaves[i].Cuts(from, to))
					{
						return true;
					}
				}
				return false;
			}
			return false;
		}

		private static void Sort()
		{
			if (!stale)
			{
				return;
			}
			stale = false;
			leaves.Clear();
			scenes.Clear();
			gone.Clear();
			foreach (KeyValuePair<Object, DoorLeaf[]> door in shut)
			{
				if (door.Key == null)
				{
					// Its scene went without it opening.
					gone.Add(door.Key);
					continue;
				}
				leaves.AddRange(door.Value);
			}
			foreach (Object door in gone)
			{
				shut.Remove(door);
			}
			leaves.Sort((a, b) => a.Scene.GetHashCode().CompareTo(b.Scene.GetHashCode()));
			for (int i = 0; i < leaves.Count; i++)
			{
				int last = scenes.Count - 1;
				if (last >= 0 && scenes[last].Scene.Equals(leaves[i].Scene))
				{
					scenes[last] = (scenes[last].Scene, scenes[last].Start, scenes[last].Count + 1);
				}
				else
				{
					scenes.Add((leaves[i].Scene, i, 1));
				}
			}
		}
	}
}
