using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A light a character wears in the <see cref="ItemSlot.LightSource"/> socket and holds up burning when it is lit
	/// (<see cref="HeldLight"/>): a torch.
	/// </summary>
	[CreateAssetMenu(fileName = "New Light Source", menuName = "FishMMO/Item/Light Source", order = 0)]
	public class LightSourceTemplate : EquippableItemTemplate
	{
		[Tooltip("How far the light reaches, metres.")]
		public float Range = 14f;

		[Tooltip("How bright it is. A wall torch is about 1.6; light falls off with the square of distance, so the strength is what carries.")]
		public float Intensity = 6f;

		[Tooltip("The colour of its light.")]
		public Color Colour = new Color(1f, 0.62f, 0.31f);

		[Tooltip("How much it flickers, 0 (steady) to 1 (an open flame).")]
		[Range(0f, 1f)]
		public float Flicker = 1f;

		[Tooltip("Where its flame stands on the model, metres from the middle of the grip.")]
		public Vector3 FlamePoint = new Vector3(0f, 0.33f, 0f);

		[Tooltip("Whether a flame is drawn on it. Off for a shuttered lantern or a glowing stone.")]
		public bool Flame = true;

		private void OnValidate()
		{
			Slot = ItemSlot.LightSource;
		}
	}
}
