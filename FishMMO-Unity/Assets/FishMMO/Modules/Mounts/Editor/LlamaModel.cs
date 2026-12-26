#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>The Llama mount's model.</summary>
	/// <remarks>
	/// A static model made with Tripo; its skeleton, skinning, tack, levels of detail and clips are made by
	/// <c>BuildTools/MountRig</c>, which writes the FBX and whose speeds and saddle these are.
	/// </remarks>
	internal static class LlamaModel
	{
		public static readonly MountModelSpec Spec = new MountModelSpec
		{
			Name = "Llama",
			Gaits = MountModelSpec.Walks,
			SaddleHeight = 1.437f,
			WalkSpeed = 1.35f, TrotSpeed = 3.6f, GallopSpeed = 8.2f,
			ForeFeet = 0.35f, HindFeet = -0.6f,
			ShadowLift = 2.5f,
		};

		/// <summary>Imports the model and makes its prefab (<see cref="MountModelBuilder.Build"/>).</summary>
		public static string Build(List<string> notes) => MountModelBuilder.Build(Spec, notes);
	}
}
#endif
