using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// A module's say over whether a player may use an interactable, and at what price: installed into
	/// <see cref="InteractionGates"/>, asked by every interactable's <see cref="Interactable.CanInteract"/> on the server.
	/// </summary>
	/// <remarks>
	/// The Settlements module installs one: a town's people refuse, surcharge or fully serve a customer by the customer's
	/// standing with the faction they fight for. A gate decides for itself which interactables it judges; anything it
	/// does not judge it allows at the full price. Pure, like <see cref="IInteractable.CanInteract"/>: no side effects.
	/// </remarks>
	public interface IInteractionGate
	{
		/// <summary>Whether <paramref name="character"/> may use <paramref name="interactable"/>; false refuses them.</summary>
		bool Allows(IPlayerCharacter character, IInteractable interactable);

		/// <summary>
		/// What <paramref name="character"/> pays when buying something listed at <paramref name="listedPrice"/> from
		/// <paramref name="interactable"/>: the listed price when the gate has no opinion. A zero or negative listed price
		/// (free, not for sale) should come back unchanged.
		/// </summary>
		long BuyPrice(IPlayerCharacter character, IInteractable interactable, long listedPrice);

		/// <summary>The line the player is shown when <see cref="Allows"/> refused them, or null for none.</summary>
		string RefusalMessage(IPlayerCharacter character, IInteractable interactable);
	}

	/// <summary>
	/// The interaction gates modules install (<see cref="IInteractionGate"/>): one place every interactable asks before it
	/// serves a player, so a module can refuse or surcharge services without the services knowing of the module.
	/// </summary>
	/// <remarks>
	/// <para><b>Where it is asked.</b> <see cref="Interactable.CanInteract"/> asks <see cref="Allows"/> on the server, and
	/// every service's request handler (shop purchase and sale, bank, crafting, auction, hiring) already re-checks
	/// <c>CanInteract</c>, so a refused player is refused by all of them and not only when opening the window. The scene
	/// server's interaction system asks <see cref="TryGetRefusal"/> to tell the player why. Prices: the merchant's buy
	/// handler and the merchant window both ask <see cref="BuyPrice"/>, so the window shows what the server charges.</para>
	/// <para>Main thread only. With no gate installed everything is allowed at the listed price.</para>
	/// </remarks>
	public static class InteractionGates
	{
		private static readonly List<IInteractionGate> gates = new List<IInteractionGate>(1);

		/// <summary>The number of installed gates.</summary>
		public static int Count => gates.Count;

		/// <summary>Installs <paramref name="gate"/> (once; a second install of the same gate is ignored).</summary>
		public static void Install(IInteractionGate gate)
		{
			if (gate != null && !gates.Contains(gate))
			{
				gates.Add(gate);
			}
		}

		/// <summary>Removes what <see cref="Install"/> installed; false when it was not installed.</summary>
		public static bool Uninstall(IInteractionGate gate)
		{
			return gate != null && gates.Remove(gate);
		}

		/// <summary>Whether every installed gate allows <paramref name="character"/> to use <paramref name="interactable"/>.</summary>
		public static bool Allows(IPlayerCharacter character, IInteractable interactable)
		{
			for (int i = 0; i < gates.Count; ++i)
			{
				if (!gates[i].Allows(character, interactable))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// The first installed gate that refuses <paramref name="character"/>, and its line for them (null when it has none).
		/// </summary>
		/// <returns>True when a gate refuses.</returns>
		public static bool TryGetRefusal(IPlayerCharacter character, IInteractable interactable, out string message)
		{
			for (int i = 0; i < gates.Count; ++i)
			{
				IInteractionGate gate = gates[i];
				if (!gate.Allows(character, interactable))
				{
					message = gate.RefusalMessage(character, interactable);
					return true;
				}
			}
			message = null;
			return false;
		}

		/// <summary>
		/// What <paramref name="character"/> pays for something listed at <paramref name="listedPrice"/> when buying from
		/// <paramref name="interactable"/>: each installed gate's price applied in turn (the listed price with none),
		/// clamped to <see cref="int.MaxValue"/>. A zero or negative listed price is returned unchanged.
		/// </summary>
		public static int BuyPrice(IPlayerCharacter character, IInteractable interactable, int listedPrice)
		{
			if (listedPrice <= 0 || interactable == null || gates.Count == 0)
			{
				return listedPrice;
			}
			long price = listedPrice;
			for (int i = 0; i < gates.Count && price > 0; ++i)
			{
				price = gates[i].BuyPrice(character, interactable, price);
			}
			return price > int.MaxValue ? int.MaxValue : (int)price;
		}

		/// <summary>Clears every gate (tests).</summary>
		public static void Reset()
		{
			gates.Clear();
		}
	}
}
