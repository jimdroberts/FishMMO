#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>The Giant Frog mount's model: it crawls, hops and bounds, and its jump is a leap.</summary>
	/// <remarks>
	/// A static model made with Tripo; its skeleton, hind legs, skinning, tack, levels of detail and clips are made by
	/// <c>BuildTools/MountRig</c>, which writes the FBX and whose speeds and saddle these are.
	/// </remarks>
	internal static class GiantFrogModel
	{
		public static readonly MountModelSpec Spec = new MountModelSpec
		{
			Name = "Giant Frog",
			Surface = ModelMatter.WetSkin,
			Gaits = MountModelSpec.Leaps,
			SaddleHeight = 1.123f,
			WalkSpeed = 1.7f, TrotSpeed = 4.6f, GallopSpeed = 7.2f,
			// The jump's own speed under the mount template's 2.5 times the height.
			TakeOffSpeed = Constants.Character.JumpUpSpeed * 1.581f,
			ForeFeet = 0.42f, HindFeet = -0.49f,
			ShadowLift = 2.5f,
		};

		/// <summary>Imports the model and makes its prefab (<see cref="MountModelBuilder.Build"/>).</summary>
		public static string Build(List<string> notes) => MountModelBuilder.Build(Spec, notes);
	}
}
#endif
