using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// A town's people serve a customer by the customer's standing with the faction they fight for: an enemy is refused,
	/// a neutral pays a surcharge on what they buy, an ally is served in full (<see cref="SettlementAccess"/>). Installed
	/// into the core's <see cref="InteractionGates"/> in every process.
	/// </summary>
	/// <remarks>
	/// <para><b>Who is judged.</b> Any interactable on a non-player character that has a faction: the services a town's
	/// people run (merchant, smith, banker, crafter, stablemaster, auctioneer, mercenary recruiter) and anything else such a
	/// character offers, in a settlement or not. Not judged, so always served in full: objects that are not characters
	/// (chests, waypoints, bindstones, plots), a corpse (loot belongs to whoever earned it), and a character without a
	/// faction (no faction controller, or neither a race nor a sworn faction). The faction is the serving character's
	/// own: an occupied town's people respawn as the holder race, so they judge by the holder's faction with no lookup of
	/// the town.</para>
	/// <para><b>Both peers.</b> The server enforces it (<see cref="Interactable.CanInteract"/> asks the gates on the server
	/// only) and says the refusal; the client's merchant window asks <see cref="InteractionGates.BuyPrice"/> so the
	/// prices it shows are the ones charged. Both hold what is read: the player's standings (the owner's own roster) and
	/// the serving character's race and sworn faction (its spawn payload). That is why this lives in the runtime assembly
	/// rather than the server's: the client installs it too, for prices only.</para>
	/// </remarks>
	public sealed class SettlementAccessGate : IInteractionGate
	{
		/// <summary>The one gate the module installs.</summary>
		public static readonly SettlementAccessGate Instance = new SettlementAccessGate();

		/// <summary>Installs <see cref="Instance"/> at start-up, the way other modules install their process-wide seams.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void InstallSeam()
		{
			InteractionGates.Install(Instance);
		}

		/// <inheritdoc />
		public bool Allows(IPlayerCharacter character, IInteractable interactable)
		{
			return LevelFor(character, interactable) != SettlementAccessLevel.Refused;
		}

		/// <inheritdoc />
		/// <remarks>Surcharged customers pay <see cref="SettlementAccess.PriceFor"/>; everyone else the listed price.</remarks>
		public long BuyPrice(IPlayerCharacter character, IInteractable interactable, long listedPrice)
		{
			return SettlementAccess.PriceFor(LevelFor(character, interactable), listedPrice);
		}

		/// <inheritdoc />
		/// <remarks><see cref="SettlementNaming.RefusalLine"/>: "&lt;Town&gt;'s &lt;race plural&gt; will not deal with you."
		/// inside a settlement (its current name), "The &lt;race plural&gt; here will not deal with you." outside one.</remarks>
		public string RefusalMessage(IPlayerCharacter character, IInteractable interactable)
		{
			if (!TryGetServingFaction(interactable, out _, out IFactionController faction))
			{
				return null;
			}

			string town = null;
			GameObject gameObject = interactable.GameObject;
			Scene scene = gameObject != null ? gameObject.scene : default;
			if (scene.IsValid() &&
				interactable.Transform != null &&
				SettlementRegistry.TryFindContaining(SettlementRegistry.HandleOf(scene), interactable.Transform.position, out SettlementSite site))
			{
				town = SettlementStates.NameOf(scene.name, site);
			}
			return SettlementNaming.RefusalLine(town, faction.RaceTemplate);
		}

		/// <summary>
		/// The access <paramref name="character"/> has to what <paramref name="interactable"/> offers. Full when either side
		/// has no faction or the interactable is not judged (see the class remarks).
		/// </summary>
		public static SettlementAccessLevel LevelFor(IPlayerCharacter character, IInteractable interactable)
		{
			if (character == null ||
				!TryGetServingFaction(interactable, out _, out IFactionController theirs) ||
				!character.TryGet(out IFactionController mine))
			{
				return SettlementAccessLevel.Full;
			}
			return Judge(mine, theirs);
		}

		/// <summary>
		/// The access a customer has to a server of the given faction: by the customer's standing with the server's own
		/// faction (<see cref="IFactionController.StandingToward"/>). Full when the server has no faction or there is no
		/// customer controller.
		/// </summary>
		/// <param name="customer">The player's faction controller.</param>
		/// <param name="server">The serving character's faction controller.</param>
		public static SettlementAccessLevel Judge(IFactionController customer, IFactionController server)
		{
			if (customer == null || !HasFaction(server))
			{
				return SettlementAccessLevel.Full;
			}
			return SettlementAccess.ForStanding(customer.StandingToward(server));
		}

		/// <summary>Whether a faction controller fights for anything: a race or a sworn (non-race) faction.</summary>
		public static bool HasFaction(IFactionController faction)
		{
			return faction != null && (faction.RaceTemplate != null || faction.AllegianceTemplate != null);
		}

		/// <summary>
		/// The non-player character serving through <paramref name="interactable"/> and its faction, when the gate judges
		/// it (see the class remarks).
		/// </summary>
		/// <returns>False for anything the gate does not judge.</returns>
		public static bool TryGetServingFaction(IInteractable interactable, out ICharacter server, out IFactionController faction)
		{
			server = null;
			faction = null;
			if (interactable == null || interactable is ILootableCorpse)
			{
				return false;
			}
			GameObject gameObject = interactable.GameObject;
			if (gameObject == null)
			{
				return false;
			}
			server = gameObject.GetComponent<ICharacter>();
			if (server == null || server is IPlayerCharacter || !server.TryGet(out faction))
			{
				server = null;
				faction = null;
				return false;
			}
			if (!HasFaction(faction))
			{
				faction = null;
				return false;
			}
			return true;
		}
	}
}
