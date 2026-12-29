using System.Threading;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// What building one structure took out of a player: its price, or a kit from their bags.
	/// </summary>
	/// <remarks>
	/// Taken before the database is asked, and then either kept or given back, exactly once. The answer comes back over two
	/// threads, and several things can go wrong after the first of them has been dealt with. <see cref="TrySettle"/> is what
	/// keeps a second failure from paying the player twice.
	/// </remarks>
	public sealed class StructurePayment
	{
		/// <summary>Who paid.</summary>
		public readonly long CharacterID;

		/// <summary>The currency taken, or zero.</summary>
		public readonly long Currency;

		/// <summary>The kit taken, or null.</summary>
		public readonly StructureKitTemplate Kit;

		private int settled;

		public StructurePayment(long characterID, long currency, StructureKitTemplate kit)
		{
			CharacterID = characterID;
			Currency = currency;
			Kit = kit;
		}

		/// <summary>True for the one caller that decides what becomes of it, whether that is keeping it or giving it back.</summary>
		public bool TrySettle()
		{
			return Interlocked.Exchange(ref settled, 1) == 0;
		}

		/// <summary>
		/// What building a structure costs a player, or why they cannot pay it.
		/// </summary>
		/// <param name="template">The structure.</param>
		/// <param name="useKit">True to use a kit in place of the price.</param>
		/// <param name="quotedPrice">The price their window showed.</param>
		/// <param name="kitsHeld">How many of its kits they carry.</param>
		/// <param name="price">What to take; zero with a kit.</param>
		public static HousingResult Quote(PlotStructureTemplate template, bool useKit, long quotedPrice, int kitsHeld, out long price)
		{
			price = 0;
			if (template == null)
			{
				return HousingResult.BadRequest;
			}
			if (useKit)
			{
				return template.Kit != null && kitsHeld > 0 ? HousingResult.Success : HousingResult.NoKit;
			}

			long asked = template.Price > 0 ? template.Price : 0;
			if (quotedPrice != asked)
			{
				return HousingResult.PriceChanged;
			}
			price = asked;
			return HousingResult.Success;
		}
	}
}
