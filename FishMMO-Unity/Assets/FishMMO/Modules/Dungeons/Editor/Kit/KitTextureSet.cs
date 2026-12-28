#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The textures some kits share (<see cref="KitTextures"/>).</summary>
	internal sealed class KitTextureSet
	{
		public Texture2DArray Colour, Normal, Mask;

		public bool Whole => Colour != null && Normal != null && Mask != null;
	}
}
#endif
