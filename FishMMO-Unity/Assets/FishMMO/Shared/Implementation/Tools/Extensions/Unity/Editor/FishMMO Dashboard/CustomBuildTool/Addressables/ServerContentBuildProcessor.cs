#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared.CustomBuildTool.Core;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace FishMMO.Shared.CustomBuildTool.Addressables
{
	/// <summary>
	/// SBP invokes these callbacks for Addressables as well as player builds. Never use
	/// UNITY_SERVER here: bundle building temporarily switches the Editor to Player.
	/// </summary>
	/* Versioned so a change to what OnProcessScene strips re-processes scenes the bundle cache already holds: without a bump
	 * the cache keeps the old scene output and the change never reaches a build. Raise it whenever what OnProcessScene
	 * strips changes. */
	[BuildCallbackVersion(2)]
	public sealed class ServerContentBuildProcessor : IPreprocessShaders, IPreprocessComputeShaders, IProcessSceneWithReport
	{
		public int callbackOrder => int.MaxValue - 1;

		public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> variants)
		{
			if (ServerContentBuildScope.ShouldStripRendering) variants.Clear();
		}

		public void OnProcessComputeShader(ComputeShader shader, string kernel, IList<ShaderCompilerData> variants)
		{
			if (ServerContentBuildScope.ShouldStripRendering) variants.Clear();
		}

		public void OnProcessScene(Scene scene, BuildReport report)
		{
			if (!ServerContentBuildScope.ShouldStripRendering) return;
			// These are build-scene instances. Do not edit shared prefab/material assets,
			// TerrainData, MeshFilter meshes or any collider or gameplay components.
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
					renderer.sharedMaterials = Array.Empty<Material>();
				foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
					terrain.materialTemplate = null;
				foreach (Light light in root.GetComponentsInChildren<Light>(true))
					light.cookie = null;
				StripUserInterface(root);
			}
		}

		/// <summary>
		/// Removes every UI Toolkit document (and the panels that require one) from a server scene instance.
		/// </summary>
		/// <remarks>
		/// A dedicated server draws nothing, but a UIDocument left in a scene still has UI Toolkit lay out, style and run the
		/// data bindings of its panel every frame: the world test bed's panel saved into the world scenes cost the live scene
		/// server about 4% of its main thread. A component that requires the document goes first, or Unity refuses to remove
		/// the document; panels that look the document up at run time already accept finding none.
		/// </remarks>
		/// <param name="root">A root object of the scene being processed.</param>
		public static void StripUserInterface(GameObject root)
		{
			foreach (UIDocument document in root.GetComponentsInChildren<UIDocument>(true))
			{
				if (document == null)
				{
					continue;
				}
				foreach (MonoBehaviour behaviour in document.GetComponents<MonoBehaviour>())
				{
					if (behaviour != null && behaviour != document && RequiresDocument(behaviour.GetType()))
					{
						UnityEngine.Object.DestroyImmediate(behaviour, true);
					}
				}
				UnityEngine.Object.DestroyImmediate(document, true);
			}
		}

		/// <summary>Whether <paramref name="type"/> (or a base class) declares [RequireComponent(typeof(UIDocument))].</summary>
		public static bool RequiresDocument(Type type)
		{
			for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
			{
				foreach (RequireComponent require in (RequireComponent[])t.GetCustomAttributes(typeof(RequireComponent), false))
				{
					if (require.m_Type0 == typeof(UIDocument) || require.m_Type1 == typeof(UIDocument) || require.m_Type2 == typeof(UIDocument))
					{
						return true;
					}
				}
			}
			return false;
		}
	}
}
#endif
