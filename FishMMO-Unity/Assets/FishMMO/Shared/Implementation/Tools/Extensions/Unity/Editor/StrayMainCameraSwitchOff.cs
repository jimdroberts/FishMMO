#if UNITY_EDITOR
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Switches off a world scene's own Main Camera in every build. It is there for the editor's Game view and stays on in
	/// the scene file; in the game the player's camera is ClientPreboot's (<see cref="KCCCamera"/>), and a second active one
	/// is drawn with and can be picked as <c>Camera.main</c>.
	/// </summary>
	/// <remarks>
	/// The client also switches one off as the scene loads, and warns, but the scene has been active by then. A client
	/// backdrop (<see cref="WorldSceneSettings.ClientBackdrop"/>) and the scenes that are not worlds keep theirs.
	/// </remarks>
	// Versioned so the content build's cache of processed scenes is dropped when this changes.
	[BuildCallbackVersion(1)]
	public sealed class StrayMainCameraSwitchOff : IProcessSceneWithReport
	{
		public int callbackOrder => 0;

		public void OnProcessScene(Scene scene, BuildReport report)
		{
			// Not report == null: the Addressables build, which packs every world scene, passes none (SceneBuildProcessing).
			if (!SceneBuildProcessing.IsBuilding(report))
			{
				return;
			}
			int switchedOff = SwitchOff(scene);
			if (switchedOff > 0)
			{
				Debug.Log($"[Stray cameras] Switched off {switchedOff} main camera(s) in '{scene.name}' for the build.");
			}
		}

		/// <summary>Switches off a world scene's active main cameras that are not the player's. Returns how many.</summary>
		public static int SwitchOff(Scene scene)
		{
			GameObject[] roots = scene.GetRootGameObjects();
			WorldSceneSettings settings = null;
			foreach (GameObject root in roots)
			{
				settings = root.GetComponentInChildren<WorldSceneSettings>(true);
				if (settings != null)
				{
					break;
				}
			}
			if (settings == null || settings.ClientBackdrop)
			{
				return 0;
			}
			int switchedOff = 0;
			foreach (GameObject root in roots)
			{
				foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
				{
					if (camera.CompareTag("MainCamera") && camera.gameObject.activeSelf && camera.GetComponent<KCCCamera>() == null)
					{
						camera.gameObject.SetActive(false);
						switchedOff++;
					}
				}
			}
			return switchedOff;
		}
	}
}
#endif
