using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The game's own room presets, as text (<see cref="RoomPreset"/> says how to read it). Every style has a file of its own
	/// that adds its rooms; a style without one gets the rooms for any style.
	/// </summary>
	public static partial class RoomPresets
	{
		/// <summary>Every text, always in the same order.</summary>
		internal static List<string> Texts()
		{
			var texts = new List<string>();
			AddAny(texts);
			AddUndercroft(texts);
			AddMonument(texts);
			AddShaft(texts);
			AddCavern(texts);
			AddRift(texts);
			AddDrowned(texts);
			AddFortress(texts);
			AddCourt(texts);
			AddWorks(texts);
			AddVault(texts);
			AddOpen(texts);
			return texts;
		}

		static partial void AddAny(List<string> texts);
		static partial void AddUndercroft(List<string> texts);
		static partial void AddMonument(List<string> texts);
		static partial void AddShaft(List<string> texts);
		static partial void AddCavern(List<string> texts);
		static partial void AddRift(List<string> texts);
		static partial void AddDrowned(List<string> texts);
		static partial void AddFortress(List<string> texts);
		static partial void AddCourt(List<string> texts);
		static partial void AddWorks(List<string> texts);
		static partial void AddVault(List<string> texts);
		static partial void AddOpen(List<string> texts);
	}
}
