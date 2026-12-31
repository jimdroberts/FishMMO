using System;

namespace FishMMO.Shared
{
	/// <summary>What a tutorial hands out once. Stored as bits: only add at the end.</summary>
	[Flags]
	public enum TutorialGrants
	{
		None = 0,
		/// <summary>The weapon: picked up, or handed over with the choice.</summary>
		Weapon = 1 << 0,
		/// <summary>The starting ability.</summary>
		Ability = 1 << 1,
		/// <summary>What the last enemy carries. Beaten again (after coming back), it carries only what is still missing.</summary>
		Loot = 1 << 2,
		/// <summary>Coins lent for the potion, the effect and the crafter, a bit each: nobody is stuck for want of money, and nobody earns by it.</summary>
		PotionMoney = 1 << 3,
		EffectMoney = 1 << 4,
		CraftMoney = 1 << 5,
	}

	/// <summary>A resident character's tutorial progress on the scene server, loaded and saved with the character (<c>character_tutorial</c>).</summary>
	public struct TutorialProgress
	{
		public TutorialState State;
		public short Step;
		public TutorialGrants Granted;
		public long TipsSeen;

		/// <summary>Changed since it was last saved.</summary>
		public bool Dirty;

		public bool Has(TutorialGrants grant) => (Granted & grant) != 0;
	}
}
