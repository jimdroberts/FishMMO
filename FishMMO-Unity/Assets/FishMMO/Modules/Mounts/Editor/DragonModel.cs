#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>The Dragon mount's model.</summary>
	/// <remarks>
	/// The mesh is Ungh's, a static model; its skeleton, skinning, membranes' second wall, levels of detail and clips are made by
	/// <c>BuildTools/DragonRig</c>, which writes the FBX.
	/// </remarks>
	internal static class DragonModel
	{
		public static readonly MountModelSpec Spec = new MountModelSpec
		{
			Name = "Dragon",
			Surface = ModelMatter.Scales,
			Gaits = MountModelSpec.Flies,
			SaddleHeight = 1.71f,
			WalkSpeed = 2.1f, TrotSpeed = 5.6f, GallopSpeed = 8.4f,
			ForeFeet = 2.6f, HindFeet = 0.5f,
			ShadowLift = 4f,
		};

		/// <summary>Imports the model and makes its prefab (<see cref="MountModelBuilder.Build"/>).</summary>
		public static string Build(List<string> notes) => MountModelBuilder.Build(Spec, notes);
	}
}
#endif
