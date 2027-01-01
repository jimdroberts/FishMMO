#if UNITY_EDITOR
namespace FishMMO.Shared
{
	/// <summary>What a part of a model is made of, which says how it takes the light (<see cref="ModelSurfaceMaker"/>).</summary>
	public enum ModelMatter
	{
		Skin,
		/// <summary>Eyes, teeth, tusks and gums: smooth and wet.</summary>
		Eye,
		/// <summary>A short coat, lying from the head to the tail.</summary>
		Fur,
		Scales,
		/// <summary>Bare and moist: a frog's.</summary>
		WetSkin,
		Cloth,
		Leather,
		Wood,
		/// <summary>Horns, hooves, claws, bone.</summary>
		Horn,
		/// <summary>The only kind that is metal to the light: grey without a sky or a flame to mirror.</summary>
		Metal,
	}

	/// <summary>How a <see cref="ModelMatter"/> takes the light.</summary>
	internal readonly struct ModelMatterLook
	{
		/// <summary>How smooth it is, 0 to 1, and how much smoother its raised parts are than its hollows: those are rubbed.</summary>
		public readonly float Smooth, Rubbed;
		/// <summary>How steep the relief its picture shows is made.</summary>
		public readonly float Relief;
		/// <summary>Its own grain, finer than the picture: how steep, and how large, metres.</summary>
		public readonly float Grain, GrainSize;
		/// <summary>How dark its hollows are to the sky's light, 0 to 1.</summary>
		public readonly float Hollows;

		private ModelMatterLook(float smooth, float rubbed, float relief, float grain, float grainSize, float hollows)
		{
			Smooth = smooth;
			Rubbed = rubbed;
			Relief = relief;
			Grain = grain;
			GrainSize = grainSize;
			Hollows = hollows;
		}

		private static readonly ModelMatterLook[] All =
		{
			new ModelMatterLook(0.25f, 0.05f, 0.7f, 0.08f, 0.0018f, 0.35f), // Skin
			new ModelMatterLook(0.82f, 0.00f, 0.0f, 0.00f, 0.0020f, 0.00f), // Eye
			new ModelMatterLook(0.17f, 0.06f, 0.9f, 0.22f, 0.0045f, 0.45f), // Fur
			new ModelMatterLook(0.33f, 0.12f, 1.5f, 0.05f, 0.0060f, 0.60f), // Scales
			new ModelMatterLook(0.48f, 0.08f, 1.0f, 0.12f, 0.0090f, 0.40f), // WetSkin
			new ModelMatterLook(0.10f, 0.05f, 1.5f, 0.10f, 0.0025f, 0.60f), // Cloth
			new ModelMatterLook(0.28f, 0.12f, 1.3f, 0.14f, 0.0040f, 0.55f), // Leather
			new ModelMatterLook(0.22f, 0.10f, 1.5f, 0.05f, 0.0040f, 0.60f), // Wood
			new ModelMatterLook(0.42f, 0.10f, 1.0f, 0.05f, 0.0040f, 0.40f), // Horn
			new ModelMatterLook(0.44f, 0.12f, 0.5f, 0.05f, 0.0040f, 0.50f), // Metal
		};

		/// <summary>This and a share of another.</summary>
		public ModelMatterLook Plus(in ModelMatterLook other, float share)
		{
			return new ModelMatterLook(Smooth + other.Smooth * share, Rubbed + other.Rubbed * share, Relief + other.Relief * share,
				Grain + other.Grain * share, GrainSize + other.GrainSize * share, Hollows + other.Hollows * share);
		}

		public static ModelMatterLook Of(ModelMatter kind) => All[(int)kind];
	}
}
#endif
