#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>The Horse mount's model: a saddled brown horse, with stirrups and reins for its rider.</summary>
	/// <remarks>
	/// A static model made with Tripo; its skeleton, skinning, tack, levels of detail and clips are made by
	/// <c>BuildTools/HorseRig</c>, which writes the FBX and whose speeds and saddle these are.
	/// </remarks>
	internal static class HorseModel
	{
		public static readonly MountModelSpec Spec = new MountModelSpec
		{
			Name = "Horse",
			Gaits = MountModelSpec.Walks,
			SaddleHeight = 1.525f,
			WalkSpeed = 1.55f, TrotSpeed = 4f, GallopSpeed = 9.6f,
			ForeFeet = 0.55f, HindFeet = -0.75f,
			ShadowLift = 2.5f,
		};

		/// <summary>Imports the model and makes its prefab (<see cref="MountModelBuilder.Build"/>).</summary>
		public static string Build(List<string> notes) => MountModelBuilder.Build(Spec, notes);
	}
}
#endif
