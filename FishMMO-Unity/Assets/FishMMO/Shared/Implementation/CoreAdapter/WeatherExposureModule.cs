using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.WeatherExposureModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// Characters' weather exposure as a module: gives every player and NPC its <see cref="WeatherExposureState"/> (the
	/// exposure levels and holds the <see cref="WeatherExposureController"/> is a view onto).
	/// </summary>
	/// <remarks>
	/// No system: a step reads the scene's weather and applies buffs, so it stays in the controller on the main thread, and
	/// the server's batched step only skips the controller between sample ticks (<see cref="WeatherExposureWakeSchedule"/>).
	/// </remarks>
	public sealed class WeatherExposureModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "weather-exposure";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			// Empty (no arrays): the controller lays its own out on first use, sized to its states, so nothing is shared.
			builder.Archetype(Archetypes.Player).Add(new WeatherExposureState());
			builder.Archetype(Archetypes.Npc).Add(new WeatherExposureState());
		}
	}
}
