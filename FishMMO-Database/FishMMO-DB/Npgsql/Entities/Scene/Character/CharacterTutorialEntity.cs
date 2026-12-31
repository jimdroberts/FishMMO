using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// How far a character is in its race's tutorial. See <see cref="Data.CharacterTutorialData"/> for the shape and its reasons.
	/// </summary>
	public class CharacterTutorialEntity
	{
		/// <summary>Owning character; the primary key.</summary>
		public long CharacterID { get; set; }
		public CharacterEntity Character { get; set; }

		/// <summary>In the tutorial, still owed the starting choice, or done.</summary>
		public short State { get; set; }

		/// <summary>The step last reached.</summary>
		public short Step { get; set; }

		/// <summary>What has been handed out once, a bit each.</summary>
		public int Granted { get; set; }

		/// <summary>The first-meeting tips already shown, a bit each.</summary>
		public long TipsSeen { get; set; }

		public DateTime TimeUpdated { get; set; }
	}
}
