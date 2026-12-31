using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The lights of a tutorial's scene whose lanterns are its own art, not a building's: given to the client's pool of
	/// real lights (SceneSiteEmitters) while the scene is loaded. Under a <see cref="ClientOnlyObject"/>: servers never hold it.
	/// </summary>
	public class TutorialLights : MonoBehaviour
	{
		[Tooltip("Where each light is, in the scene, and what kind it is.")]
		public List<SceneEmitter> Lights = new List<SceneEmitter>();

		private void OnEnable() => SceneSiteEmitters.AddLights(this, Lights);

		private void OnDisable() => SceneSiteEmitters.RemoveLights(this);
	}
}
