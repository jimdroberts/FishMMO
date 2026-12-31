using System;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Bot
{
	/// <summary>Something a bot does with its character in place of wandering about: a module's own, start to finish.</summary>
	public interface IBotErrand
	{
		/// <summary>The character is in the world, or in it again after a change of scene.</summary>
		void Begin(IPlayerCharacter character);

		/// <summary>Once a frame while the character is there.</summary>
		void Update(float now);

		/// <summary>The input of one tick.</summary>
		KCCInputReplicateData Input(float tickDelta);

		/// <summary>The exit code once it is over; null until then.</summary>
		int? Outcome { get; }

		/// <summary>Where it stands, for the log.</summary>
		string Describe();
	}

	/// <summary>Where a module offers its errand.</summary>
	public static class BotErrands
	{
		/// <summary>Makes the errand the options ask for; null when they ask for none.</summary>
		public static Func<BotOptions, IBotErrand> Make;
	}
}
