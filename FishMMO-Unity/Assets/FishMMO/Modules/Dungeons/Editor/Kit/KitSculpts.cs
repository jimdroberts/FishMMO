#if UNITY_EDITOR
namespace FishMMO.Shared.Dungeons
{
	/// <summary>How the caves and open country of a recipe are sculpted: the same rock its wall pieces are cut from.</summary>
	public static class KitSculpts
	{
		/// <summary>The look of a recipe's rock; off for a kit that builds, and for one whose walls somebody made.</summary>
		public static SculptLook Of(KitRecipe recipe)
		{
			if (recipe.Form == SpaceForm.Built)
			{
				return default;
			}
			switch (recipe.Walls)
			{
				case KitShape.Usual: return SculptLook.Of(Loose(recipe) ? SculptStyle.Sand : SculptStyle.Rock);
				case KitShape.Rough: return SculptLook.Of(SculptStyle.Rock);
				case KitShape.Karst: return SculptLook.Of(SculptStyle.Karst);
				case KitShape.Basalt: return SculptLook.Of(SculptStyle.Basalt);
				case KitShape.Ice: return SculptLook.Of(SculptStyle.Ice);
				case KitShape.LavaTube: return SculptLook.Of(SculptStyle.LavaTube);
				case KitShape.Crystal: return SculptLook.Of(SculptStyle.Crystal);
				case KitShape.Coral: return SculptLook.Of(SculptStyle.Coral);
				case KitShape.Salt: return SculptLook.Of(SculptStyle.Salt);
				case KitShape.Regolith: return SculptLook.Of(SculptStyle.Regolith);
				// The skin is the earth between the roots.
				case KitShape.Wood: return SculptLook.Of(SculptStyle.Sand);
				default: return default;
			}
		}

		/// <summary>Whether its walls are earth, sand or snow and not rock.</summary>
		private static bool Loose(KitRecipe recipe)
		{
			foreach (KitSurface surface in recipe.Surfaces)
			{
				if (surface.Surface == DungeonSurface.Wall && surface.Look != null)
				{
					foreach (string word in new[] { "Sand_", "Dune", "Snow", "Dirt", "Mud", "Earth", "Peat", "Clay", "Soil" })
					{
						if (surface.Look.Contains(word))
						{
							return true;
						}
					}
				}
			}
			return false;
		}
	}
}
#endif
