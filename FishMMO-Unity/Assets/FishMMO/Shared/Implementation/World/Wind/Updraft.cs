using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// A column of wind that carries whoever steps off the ground into it up to its top, and holds them there until they walk
	/// out of it. Crouching, one falls through it.
	/// </summary>
	/// <remarks>
	/// It never moves, and has no state: the server, the owner and every replayed tick find the same wind at the same place, so
	/// there is nothing to send. Its place is worked out once, when it is enabled, because a player's step may ask from a worker
	/// thread, where no transform can be read.
	/// </remarks>
	[DisallowMultipleComponent]
	public sealed class Updraft : MonoBehaviour
	{
		/// <summary>How hard the wind pushes toward its own speed, a second, and the most it can, metres per second squared.</summary>
		private const float Grip = 5f, Most = 22f;

		/// <summary>How quickly it dies down toward its top: metres a second for each metre that is left.</summary>
		private const float Fades = 1.8f;

		/// <summary>
		/// Farther than this from its middle it draws one in, so that nobody is carried up against the edge of the floor they want
		/// to get to: metres, metres a second for each metre more, and at the most. Not near its top, where one walks out of it.
		/// </summary>
		private const float Core = 1.2f, Draws = 3f, MostDrawn = 3f, Free = 2f;

		[Tooltip("Metres from the foot of the wind, where this stands, to where it holds one's feet.")]
		[Min(1f)]
		[SerializeField]
		private float high = 15f;

		[Tooltip("How far it reaches from its middle, metres.")]
		[Min(0.5f)]
		[SerializeField]
		private float radius = 2.3f;

		[Tooltip("How fast it carries one up, metres a second.")]
		[Min(0.5f)]
		[SerializeField]
		private float speed = 7f;

		private struct Column
		{
			public Updraft Owner;
			public SceneHandle Scene;
			public Vector3 Foot;
			public float High, Reach, Speed;
		}

		/// <summary>Every one there is. Never changed, only replaced: steps on other threads read it meanwhile.</summary>
		private static volatile Column[] columns = Array.Empty<Column>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => columns = Array.Empty<Column>();

		/// <summary>Metres from its foot to where it holds one's feet, in its own space.</summary>
		public float High => high;

		/// <summary>Sets one up in code, before it is enabled.</summary>
		public void Configure(float high, float radius, float speed)
		{
			this.high = Mathf.Max(1f, high);
			this.radius = Mathf.Max(0.5f, radius);
			this.speed = Mathf.Max(0.5f, speed);
		}

		private void OnEnable()
		{
			OnDisable();
			float scale = Mathf.Max(0.001f, transform.lossyScale.y);
			Column[] old = columns;
			var next = new Column[old.Length + 1];
			Array.Copy(old, next, old.Length);
			next[old.Length] = new Column { Owner = this, Scene = gameObject.scene.handle, Foot = transform.position, High = high * scale, Reach = radius * scale, Speed = speed * Mathf.Sqrt(scale) };
			columns = next;
		}

		private void OnDisable()
		{
			Column[] old = columns;
			int at = Array.FindIndex(old, column => ReferenceEquals(column.Owner, this));
			if (at < 0)
			{
				return;
			}
			var next = new Column[old.Length - 1];
			Array.Copy(old, next, at);
			Array.Copy(old, at + 1, next, at, next.Length - at);
			columns = next;
		}

		/// <summary>
		/// What the wind does to a body in the air whose feet are at a place: its acceleration, its weight included.
		/// False outside any. Any thread.
		/// </summary>
		/// <param name="moving">How fast it moves already, metres a second.</param>
		public static bool TryGet(Scene scene, Vector3 feet, Vector3 moving, out Vector3 acceleration)
		{
			Column[] all = columns;
			for (int i = 0; i < all.Length; i++)
			{
				ref readonly Column column = ref all[i];
				float x = feet.x - column.Foot.x, z = feet.z - column.Foot.z, up = feet.y - column.Foot.y;
				if (up < 0f || up > column.High + 2f || x * x + z * z > column.Reach * column.Reach || column.Scene != scene.handle)
				{
					continue;
				}
				float wanted = Mathf.Min(column.Speed, (column.High - up) * Fades);
				acceleration = new Vector3(0f, Mathf.Clamp((wanted - moving.y) * Grip, -Most, Most), 0f);
				float off = Mathf.Sqrt(x * x + z * z);
				if (off > Core && column.High - up > Free)
				{
					var inward = new Vector3(-x / off, 0f, -z / off);
					float drawn = Mathf.Min(MostDrawn, (off - Core) * Draws) - (moving.x * inward.x + moving.z * inward.z);
					acceleration += inward * Mathf.Clamp(drawn * Grip, 0f, Most * 0.5f);
				}
				return true;
			}
			acceleration = Vector3.zero;
			return false;
		}

		/// <summary>Whether a body is in a wind, or could get into one within a tick or two. Any thread.</summary>
		public static bool Near(Scene scene, Vector3 feet)
		{
			const float margin = 3f;
			Column[] all = columns;
			for (int i = 0; i < all.Length; i++)
			{
				ref readonly Column column = ref all[i];
				float x = feet.x - column.Foot.x, z = feet.z - column.Foot.z, up = feet.y - column.Foot.y, reach = column.Reach + margin;
				if (up >= -margin && up <= column.High + 2f + margin && x * x + z * z <= reach * reach && column.Scene == scene.handle)
				{
					return true;
				}
			}
			return false;
		}

#if UNITY_EDITOR
		private void OnDrawGizmosSelected()
		{
			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.color = Color.cyan;
			Gizmos.DrawWireCube(Vector3.up * (high * 0.5f), new Vector3(radius * 2f, high, radius * 2f));
		}
#endif
	}
}
