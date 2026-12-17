using System;

namespace FishMMO.Shared
{
	/// <summary>Serializable dictionary of a scene's housing plots, keyed by canonical plot key.</summary>
	[Serializable]
	public class ScenePlotDictionary : SerializableDictionary<string, ScenePlotDetails> { }
}
