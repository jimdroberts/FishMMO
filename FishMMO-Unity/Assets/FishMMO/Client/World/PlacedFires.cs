using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// Open fires placed by hand rather than laid by a site of the cut: their flames, sparks, smoke and firelight are the
	/// sites' own (SceneSiteEmitters), so they burn and flicker as a campfire in the world does.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class PlacedFires : MonoBehaviour
	{
		[Tooltip("Where each fire's flames rise from.")]
		public List<Transform> Flames = new List<Transform>();

		private void OnEnable()
		{
			var fires = new List<SceneEmitter>(Flames.Count);
			foreach (Transform flame in Flames)
			{
				if (flame != null)
				{
					// A seed of its own each, so no two flicker together.
					fires.Add(new SceneEmitter { Position = flame.position, Kind = SceneEmitterKind.Fire, Seed = (uint)(fires.Count + 1) * 2654435761u });
				}
			}
			SceneSiteEmitters.AddLights(this, fires);
		}

		private void OnDisable()
		{
			SceneSiteEmitters.RemoveLights(this);
		}
	}
}
