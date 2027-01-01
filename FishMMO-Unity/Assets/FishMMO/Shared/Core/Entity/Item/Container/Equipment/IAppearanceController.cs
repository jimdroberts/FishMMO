namespace FishMMO.Shared.Core
{
	/// <summary>
	/// The items a character is seen in instead of what it has equipped: one slot per <see cref="ItemSlot"/>, each taking what
	/// the equipment slot of that name takes. An item here is seen whether or not anything is equipped under it, and gives
	/// nothing else: no attributes, and no light.
	/// </summary>
	public interface IAppearanceController : ICharacterBehaviour, IItemContainer
	{
		/// <summary>True when <paramref name="item"/> can be worn for its looks in <paramref name="slot"/>.</summary>
		bool Fits(Item item, int slot);
	}
}
