namespace FishMMO.Shared
{
	/// <summary>Where a character has the light it wears: put away, or lit in one hand.</summary>
	/// <remarks>Sent to other players and stored in the player's settings as its number, so the values never move.</remarks>
	public enum LightHand : byte
	{
		/// <summary>Put away, out.</summary>
		Away = 0,
		/// <summary>Lit, in the right hand.</summary>
		Right = 1,
		/// <summary>Lit, in the left hand.</summary>
		Left = 2,
	}
}
