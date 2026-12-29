using UnityEngine;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// A box collider full of water, to be placed in a scene: whoever is in it swims. A region can be water itself
	/// (<see cref="Region.Area"/>), and a dungeon is flooded by its settings.
	/// </summary>
	[ExecuteAlways]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(BoxCollider))]
	public sealed class WaterVolume : MonoBehaviour
	{
		[SerializeField]
		private WaterFill fill = new WaterFill { Colour = new Color(0.05f, 0.28f, 0.36f), SeeMetres = 22f };

		[SerializeField, Tooltip("What its surface is drawn with. Empty: its surface is not seen, as for a place filled to its roof.")]
		private Material look;

		private WaterBox box;

		/// <summary>The water while it stands, or null.</summary>
		public WaterBox Box => box;

		/// <summary>What fills it. <see cref="Stand"/> shows a change.</summary>
		public WaterFill Fill { get => fill; set => fill = value; }

		/// <summary>What its surface is drawn with. <see cref="Stand"/> shows a change.</summary>
		public Material Look { get => look; set => look = value; }

		private void OnEnable() => Stand();

		private void OnDisable() => Drain();

		/// <summary>Fills it where its collider is now.</summary>
		public void Stand()
		{
			Drain();
			BoxCollider shape = GetComponent<BoxCollider>();
			// Swum through, never bumped into.
			shape.isTrigger = true;
			box = WaterBox.Of(shape, fill, look);
			box.Stand(gameObject.scene);
		}

		/// <summary>Empties it.</summary>
		public void Drain()
		{
			box?.Drain();
			box = null;
		}

#if UNITY_EDITOR
		private void Update()
		{
			// Moved or changed by hand: the water follows.
			if (!Application.isPlaying && transform.hasChanged)
			{
				transform.hasChanged = false;
				Stand();
			}
		}

		private void OnValidate() => transform.hasChanged = true;
#endif
	}
}
