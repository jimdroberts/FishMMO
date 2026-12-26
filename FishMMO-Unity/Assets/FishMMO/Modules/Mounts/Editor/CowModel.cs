#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>The Cow mount's model: a Highland cow.</summary>
	/// <remarks>
	/// A static model made with Tripo; its skeleton, skinning, tack, levels of detail and clips are made by
	/// <c>BuildTools/MountRig</c>, which writes the FBX and whose speeds and saddle these are.
	/// </remarks>
	internal static class CowModel
	{
		public static readonly MountModelSpec Spec = new MountModelSpec
		{
			Name = "Cow",
			Gaits = MountModelSpec.Walks,
			SaddleHeight = 1.467f,
			WalkSpeed = 1.3f, TrotSpeed = 3.4f, GallopSpeed = 7.6f,
			ForeFeet = 0.4f, HindFeet = -0.8f,
			ShadowLift = 2.5f,
		};

		/// <summary>Imports the model and makes its prefab (<see cref="MountModelBuilder.Build"/>).</summary>
		public static string Build(List<string> notes) => MountModelBuilder.Build(Spec, notes);
	}
}
#endif
