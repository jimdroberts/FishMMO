using System.Collections.Generic;
using Nucleus.Managers.Core;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a dedicated server copies for an ability object: the prefab without its visuals, kept inactive.
	/// </summary>
	/// <remarks>
	/// A server draws nothing, yet every cast made the prefab's particle system, renderers and their objects, started them and
	/// shut them down again before the object was set up. The template keeps everything the simulation reads: the object
	/// itself, its scripts, its rigidbody and every collider that can be touched, at the poses they were authored with.
	/// Copying an inactive template also means nothing wakes until the object is ready, so there is nothing to switch off first.
	/// </remarks>
	internal static class AbilityServerTemplates
	{
		private static readonly Dictionary<GameObject, GameObject> byPrefab = new Dictionary<GameObject, GameObject>(FishMMO.Core.KeyComparers.For<GameObject>());
		private static GameObject holder;

		/// <summary>What to copy for <paramref name="prefab"/> on this peer: its template on a server without graphics, the prefab itself anywhere that draws.</summary>
		public static GameObject SourceFor(GameObject prefab, CoreManager networkManager)
		{
			return networkManager != null && networkManager.TransportManager.IsServerStarted && !networkManager.TransportManager.IsClientStarted &&
				SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null
				? TemplateOf(prefab)
				: prefab;
		}

		/// <summary>
		/// Makes a prefab's template ahead of its first cast where this peer copies templates, so no cast in the middle of a
		/// fight makes one. Main thread only.
		/// </summary>
		public static void Prepare(GameObject prefab, CoreManager networkManager)
		{
			if (prefab != null)
			{
				SourceFor(prefab, networkManager);
			}
		}

		/// <summary>The prefab's template, made the first time it is asked for.</summary>
		internal static GameObject TemplateOf(GameObject prefab)
		{
			if (byPrefab.TryGetValue(prefab, out GameObject template) && template != null)
			{
				return template;
			}
			if (holder == null)
			{
				holder = new GameObject("Ability Server Templates");
				holder.SetActive(false);
				if (Application.isPlaying)
				{
					Object.DontDestroyOnLoad(holder);
				}
			}
			// Under an inactive parent, so nothing on it wakes.
			template = Object.Instantiate(prefab, holder.transform);
			template.SetActive(false);
			template.name = prefab.name;
			// The shape the object sweeps with is the first collider found, active or not (AbilityObject.CacheComponents).
			Strip(template.transform, template.GetComponentInChildren<Collider>(true));
			byPrefab[prefab] = template;
			return template;
		}

		/// <summary>Drops every template (tests).</summary>
		internal static void Clear()
		{
			byPrefab.Clear();
			if (holder != null)
			{
				Object.DestroyImmediate(holder);
				holder = null;
			}
		}

		private static void Strip(Transform at, Collider sweepShape)
		{
			for (int i = at.childCount - 1; i >= 0; --i)
			{
				Transform child = at.GetChild(i);
				if (MattersToSimulation(child, true, sweepShape))
				{
					Strip(child, sweepShape);
				}
				else
				{
					Object.DestroyImmediate(child.gameObject);
				}
			}
			// A script may need what is beside it.
			foreach (MonoBehaviour script in at.GetComponents<MonoBehaviour>())
			{
				if (!(script is AbilityObject) && !(script is ParticleAdjuster))
				{
					return;
				}
			}
			// The particle system first: its renderer goes with it and cannot go before it.
			DestroyAll<ParticleSystem>(at);
			DestroyAll<Renderer>(at);
			DestroyAll<AudioSource>(at);
		}

		private static void DestroyAll<T>(Transform at) where T : Component
		{
			foreach (T component in at.GetComponents<T>())
			{
				if (component != null)
				{
					Object.DestroyImmediate(component);
				}
			}
		}

		/// <summary>Whether a child, or anything under it, is a script or a collider the simulation can meet.</summary>
		private static bool MattersToSimulation(Transform child, bool parentActive, Collider sweepShape)
		{
			bool active = parentActive && child.gameObject.activeSelf;
			foreach (Component component in child.GetComponents<Component>())
			{
				// A missing script reads as null.
				if (component is MonoBehaviour script && !(script is ParticleAdjuster))
				{
					return true;
				}
				if (component is Rigidbody || component is Joint ||
					(component is Collider collider && (active || ReferenceEquals(collider, sweepShape))))
				{
					return true;
				}
			}
			for (int i = 0; i < child.childCount; ++i)
			{
				if (MattersToSimulation(child.GetChild(i), active, sweepShape))
				{
					return true;
				}
			}
			return false;
		}
	}
}
