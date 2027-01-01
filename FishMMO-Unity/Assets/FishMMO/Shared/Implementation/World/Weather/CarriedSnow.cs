using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// The snow something that moves carries on itself: a character with all it wears and rides, an animal, a ship under
	/// sail, a dropped item. The ground's own snow (the season's snow line, the blanket fallen before) lies on what stands
	/// there and never on these: they gather a cap only while snow falls on them, and lose it when it stops, when they leave
	/// the fall or when they come under a roof.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Drawing only: nothing on a server and nothing on the wire. The amount rides on each mesh renderer as its shader user
	/// value (<see cref="Value"/>), which FishCarriedSnow.hlsl reads: no property block and no material of its own, so a
	/// crowd stays in the SRP batcher. A renderer without the value is scenery and takes the ground's snow.
	/// </para>
	/// <para>
	/// The weather drives it (<see cref="Tick"/>). With none installed everything that moves stays bare. A renderer put on
	/// later is marked by whoever puts it on (<see cref="Dress"/>), and at the next visit at the latest.
	/// </para>
	/// </remarks>
	[AddComponentMenu("")]
	[DisallowMultipleComponent]
	public sealed class CarriedSnow : MonoBehaviour
	{
		/// <summary>What the upper bits of a mover's user value are. FISH_CARRIED_SNOW_KEY mirrors it.</summary>
		public const uint Key = 0x534E4F00u;

		/// <summary>The most the amount's bits hold: a whole cap. FISH_CARRIED_SNOW_WHOLE mirrors it.</summary>
		public const uint Whole = 63u;

		/// <summary>Seconds in the heaviest snowfall from bare to a whole cap.</summary>
		public const float GatherSeconds = 150f;

		/// <summary>Seconds a whole cap takes to go once no snow falls on it.</summary>
		public const float ShedSeconds = 60f;

		/// <summary>The snowfall, 0..1, from which a whole cap builds; a lighter one leaves a thinner cap.</summary>
		public const float WholeCapFall = 0.4f;

		/// <summary>Seconds between two visits to one bearer, at the shortest.</summary>
		public const float VisitSeconds = 1f;

		/// <summary>The most bearers visited in a frame.</summary>
		private const int MostVisits = 8;

		private static readonly List<CarriedSnow> bearers = new List<CarriedSnow>();
		private static readonly List<Renderer> scratch = new List<Renderer>();
		private static int next;
		private static float due;

		private bool listed;
		private float unvisited;

		/// <summary>How much snow it carries, 0..1.</summary>
		public float Amount { get; private set; }

		/// <summary>How many things that move are known.</summary>
		public static int Count => bearers.Count;

		/// <summary>The shader user value of a mover's renderer carrying <paramref name="amount"/> (0..1) of a whole cap.</summary>
		public static uint Value(float amount) => Key | (uint)Mathf.RoundToInt(Mathf.Clamp01(amount) * Whole);

		/// <summary>
		/// The snow carried <paramref name="seconds"/> later with <paramref name="fall"/> (0..1) of snow falling on it: up at the
		/// fall's pace to as much as such a fall leaves, down where there is more than that.
		/// </summary>
		public static float Advance(float amount, float fall, float seconds)
		{
			if (seconds <= 0f)
			{
				return amount;
			}
			fall = Mathf.Clamp01(fall);
			float leaves = Mathf.Clamp01(fall / WholeCapFall);
			return amount < leaves
				? Mathf.Min(leaves, amount + fall * seconds / GatherSeconds)
				: Mathf.Max(leaves, amount - seconds / ShedSeconds);
		}

		/// <summary>Makes <paramref name="root"/> and all that hangs from it something that moves, bare of snow. Nothing on a server.</summary>
		public static void Begin(Transform root)
		{
#if !UNITY_SERVER
			if (root == null)
			{
				return;
			}
			if (!root.TryGetComponent(out CarriedSnow bearer))
			{
				bearer = root.gameObject.AddComponent<CarriedSnow>();
			}
			if (bearer.isActiveAndEnabled)
			{
				bearer.List();
			}
			bearer.Amount = 0f;
			bearer.unvisited = 0f;
			bearer.Show();
#endif
		}

		/// <summary>Marks a renderer just put on something that moves, so it never shows the ground's snow. Scenery is left as it is.</summary>
		public static void Dress(Renderer renderer)
		{
#if !UNITY_SERVER
			CarriedSnow bearer = renderer != null ? renderer.GetComponentInParent<CarriedSnow>(true) : null;
			if (bearer != null)
			{
				Put(renderer, Value(bearer.Amount));
			}
#endif
		}

		/// <summary>Marks everything drawn under <paramref name="root"/> that hangs from something that moves (<see cref="Dress"/>).</summary>
		public static void DressAll(Transform root)
		{
#if !UNITY_SERVER
			CarriedSnow bearer = root != null ? root.GetComponentInParent<CarriedSnow>(true) : null;
			if (bearer != null)
			{
				bearer.Show();
			}
#endif
		}

		/// <summary>
		/// Goes round the bearers, a few a frame and each about once in <see cref="VisitSeconds"/>, giving each the snow that
		/// fell on it since its last visit. <paramref name="fallAt"/> answers how hard snow falls on somebody whose feet are at
		/// a place, 0..1: none under a roof.
		/// </summary>
		public static void Tick(float deltaTime, Func<Vector3, float> fallAt)
		{
			if (deltaTime <= 0f || bearers.Count == 0)
			{
				return;
			}
			for (int i = bearers.Count - 1; i >= 0; i--)
			{
				if (bearers[i] == null)
				{
					bearers.RemoveAt(i);
					continue;
				}
				bearers[i].unvisited += deltaTime;
			}
			due = Mathf.Min(due + bearers.Count * deltaTime / VisitSeconds, Mathf.Min(bearers.Count, MostVisits));
			for (; due >= 1f; due -= 1f)
			{
				next = next < bearers.Count ? next : 0;
				CarriedSnow bearer = bearers[next++];
				bearer.Amount = Advance(bearer.Amount, fallAt != null ? fallAt(bearer.transform.position) : 0f, bearer.unvisited);
				bearer.unvisited = 0f;
				bearer.Show();
			}
		}

		/// <summary>Writes what it carries on every mesh under it that does not say so already.</summary>
		private void Show()
		{
			uint value = Value(Amount);
			GetComponentsInChildren(true, scratch);
			for (int i = 0; i < scratch.Count; i++)
			{
				Put(scratch[i], value);
			}
			scratch.Clear();
		}

		private static void Put(Renderer renderer, uint value)
		{
			if (renderer is SkinnedMeshRenderer skin)
			{
				if (skin.GetShaderUserValue() != value)
				{
					skin.SetShaderUserValue(value);
				}
			}
			else if (renderer is MeshRenderer mesh && mesh.GetShaderUserValue() != value)
			{
				mesh.SetShaderUserValue(value);
			}
		}

		private void List()
		{
			if (!listed)
			{
				listed = true;
				bearers.Add(this);
			}
		}

		private void Unlist()
		{
			if (listed)
			{
				listed = false;
				bearers.Remove(this);
			}
		}

		/// <summary>Into the world again, bare: a ship come into sight, a character out of its pool.</summary>
		private void OnEnable()
		{
			List();
			Show();
		}

		private void OnDisable()
		{
			Unlist();
			Amount = 0f;
			unvisited = 0f;
		}

		private void OnDestroy() => Unlist();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Forget()
		{
			bearers.Clear();
			next = 0;
			due = 0f;
		}
	}
}
