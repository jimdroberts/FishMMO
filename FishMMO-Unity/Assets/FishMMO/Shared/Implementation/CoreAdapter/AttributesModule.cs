using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.AttributesModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// Characters' attributes as Core data: gives every player and NPC a <see cref="CharacterAttributeSheet"/>, which the
	/// attribute controller fills with its flat graph (<see cref="CharacterAttributeGraph"/>) while it has one, so systems can
	/// read a character's attribute numbers by template slot (<see cref="AttributeLayout.TryGetSlot"/>) without the objects.
	/// </summary>
	/// <remarks>
	/// The sheet is a view: the controller owns the numbers and changes them on the main thread (every change propagates
	/// through <see cref="AttributeGraphRules.Propagate{TVisitor}"/>). An empty sheet (<see cref="CharacterAttributeSheet.IsValid"/>
	/// false) means the controller's attributes walk themselves (not yet wired, or a graph the flat form cannot hold).
	/// </remarks>
	public sealed class AttributesModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "attributes";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			// Empty until the controller publishes its graph.
			builder.Archetype(Archetypes.Player).Add(new CharacterAttributeSheet());
			builder.Archetype(Archetypes.Npc).Add(new CharacterAttributeSheet());
		}
	}
}
