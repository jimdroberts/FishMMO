using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// The owner client's end of the Gate and Call to Arms spells (<see cref="GateController"/>), as the character's behaviour
	/// registry knows it.
	/// </summary>
	/// <remarks>
	/// A character's parts are looked up by interface only (<see cref="ICharacter.TryGet{T}"/>; a class throws), so every part
	/// carries one, like <see cref="IWaypointController"/> and <see cref="ITravelMarkController"/> beside it.
	/// </remarks>
	public interface IGateController : ICharacterBehaviour
	{
	}
}
