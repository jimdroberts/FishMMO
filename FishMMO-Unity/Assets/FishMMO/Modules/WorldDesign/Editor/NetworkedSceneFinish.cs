#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Nucleus.Integrations.Unity.Editor;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// What a cut does for the networking once its scene is saved: checks the scene's networked objects, and brings the
	/// network content (the scene manifest and the networked prefab collection) up to date.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A placed networked object is a NetworkSystemObject with its networked behaviours on the same GameObject: an
	/// interactable and the state sibling it requires (a <see cref="SwitchState"/> beside a <see cref="Switch"/>, a plot's
	/// state beside its foundation, a <see cref="CapturePointState"/> beside a <see cref="CapturePoint"/>), each linking a
	/// system of its own. Its SceneObjectId names it within the scene; the cut writes a stable one, and saving the scene
	/// through the editor's scene save stamps any left unset.
	/// </para>
	/// <para>
	/// The network content is what <see cref="NetworkContentSetup.PrepareForContentBuild"/> makes before every content build:
	/// the scene manifest (Nucleus opens a scene by its id there) and the prefab collection (a cut can add generated NPC
	/// prefabs), both kept as Addressables at FishMMO's own paths. A batch-mode cut quits before the editor's own deferred
	/// rebuilds run, so the cut runs it itself.
	/// </para>
	/// </remarks>
	public static class NetworkedSceneFinish
	{
		/// <summary>
		/// While set, a cut rebuilds only the scene manifest and leaves the whole network content to its caller, which runs
		/// <see cref="PrepareNetworkContent"/> once after several cuts (<see cref="WorldRecutBatch"/>).
		/// </summary>
		public static bool DeferNetworkContent;

		/// <summary>
		/// Checks a saved scene's networked objects: each NetworkSystemObject has a SceneObjectId no other in the scene has,
		/// and each networked behaviour has the components it requires on its own GameObject (its NetworkSystemObject, its
		/// state sibling). Every problem is logged as an error and noted.
		/// </summary>
		/// <param name="scene">The scene, after it was saved.</param>
		/// <param name="notes">Where the summary and each problem are written.</param>
		/// <returns>The number of problems; 0 when the scene is ready.</returns>
		public static int Verify(Scene scene, List<string> notes)
		{
			int problems = 0;
			int objects = 0;
			var ids = new Dictionary<uint, NetworkSystemObject>();
			var required = new Dictionary<Type, List<Type>>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (NetworkSystemObject networkObject in root.GetComponentsInChildren<NetworkSystemObject>(true))
				{
					objects++;
					uint id = networkObject.SceneObjectId;
					if (id == 0)
					{
						problems++;
						Report(notes, $"{scene.name}: '{PathOf(networkObject.transform)}' has no SceneObjectId (the scene must be saved through the editor's scene save).");
					}
					else if (ids.TryGetValue(id, out NetworkSystemObject other))
					{
						problems++;
						Report(notes, $"{scene.name}: '{PathOf(networkObject.transform)}' and '{PathOf(other.transform)}' share SceneObjectId {id}.");
					}
					else
					{
						ids.Add(id, networkObject);
					}
				}
				foreach (NucleusBehaviourBase behaviour in root.GetComponentsInChildren<NucleusBehaviourBase>(true))
				{
					foreach (Type type in RequiredBy(behaviour.GetType(), required))
					{
						if (behaviour.GetComponent(type) == null)
						{
							problems++;
							Report(notes, $"{scene.name}: '{PathOf(behaviour.transform)}' has a {behaviour.GetType().Name} without the {type.Name} it requires.");
						}
					}
				}
			}
			notes?.Add(problems == 0
				? $"{scene.name}: {objects} networked object(s), each with its own SceneObjectId and the components its behaviours require."
				: $"ERROR: {scene.name}: {problems} problem(s) among {objects} networked object(s).");
			return problems;
		}

		/// <summary>
		/// The cut's network content step: the whole network content (<see cref="PrepareNetworkContent"/>), or the scene manifest
		/// alone while <see cref="DeferNetworkContent"/> is set.
		/// </summary>
		/// <returns>False when the network content is not ready; the cut itself is kept.</returns>
		public static bool FinishCut(List<string> notes)
		{
			if (!DeferNetworkContent)
			{
				return PrepareNetworkContent(notes);
			}
			try
			{
				NetworkSceneManifestBuilder.Rebuild();
				return true;
			}
			catch (Exception ex)
			{
				Report(notes, $"The network scene manifest could not be rebuilt: {ex.Message}");
				return false;
			}
		}

		/// <summary>
		/// Rebuilds the networked prefab collection and the network scene manifest and puts both in place as Addressables
		/// (<see cref="NetworkContentSetup.PrepareForContentBuild"/>). Never throws: what is not ready is logged and noted.
		/// </summary>
		/// <returns>True when the network content is ready for a build.</returns>
		public static bool PrepareNetworkContent(List<string> notes)
		{
			try
			{
				NetworkContentSetup.PrepareForContentBuild();
				notes?.Add("Network content prepared: prefab collection and scene manifest rebuilt.");
				return true;
			}
			catch (Exception ex)
			{
				Report(notes, $"The network content is not ready: {ex.Message}");
				return false;
			}
		}

		/// <summary>The component types <paramref name="type"/> requires, from its <see cref="RequireComponent"/> attributes and its bases'.</summary>
		private static List<Type> RequiredBy(Type type, Dictionary<Type, List<Type>> cache)
		{
			if (cache.TryGetValue(type, out List<Type> types))
			{
				return types;
			}
			types = new List<Type>();
			foreach (RequireComponent attribute in type.GetCustomAttributes(typeof(RequireComponent), true))
			{
				foreach (Type requiredType in new[] { attribute.m_Type0, attribute.m_Type1, attribute.m_Type2 })
				{
					if (requiredType != null && !types.Contains(requiredType))
					{
						types.Add(requiredType);
					}
				}
			}
			cache.Add(type, types);
			return types;
		}

		private static void Report(List<string> notes, string problem)
		{
			Debug.LogError($"[Networked scene] {problem}");
			notes?.Add($"ERROR: {problem}");
		}

		private static string PathOf(Transform transform)
		{
			string path = transform.name;
			for (Transform parent = transform.parent; parent != null; parent = parent.parent)
			{
				path = parent.name + "/" + path;
			}
			return path;
		}
	}
}
#endif
