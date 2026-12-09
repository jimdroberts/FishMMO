using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server: which buffs each region's <see cref="ApplyRegionBuffAction"/> put on which character, so the region takes off
	/// exactly those when the character's membership ends.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Only what the region put on comes off.</b> A buff is credited to the region only when the character did not
	/// already hold it from somewhere else (an ability, an item, another region): leaving the region never strips a buff
	/// the region did not grant. The rule <see cref="BuffVolumeController"/> keeps for the predicted volumes.
	/// </para>
	/// <para>
	/// Ended on every path that ends membership (<see cref="Region.ServerMembershipEnded"/>: walking out, a deferred exit,
	/// a descendant region taking over, the region despawning). A character that dies or disconnects inside raises no
	/// exit; its credits are forgotten with the region (<see cref="Region.Gone"/>) or replaced when it next enters.
	/// </para>
	/// </remarks>
	public static class RegionBuffCredits
	{
		private static readonly Dictionary<Region, Dictionary<long, List<int>>> byRegion =
			new Dictionary<Region, Dictionary<long, List<int>>>(FishMMO.Core.KeyComparers.For<Region>());

		static RegionBuffCredits()
		{
			Region.ServerMembershipEnded += OnMembershipEnded;
			Region.Gone += Forget;
		}

		/// <summary>True when <paramref name="region"/> put the buff of <paramref name="buffID"/> on the character.</summary>
		public static bool IsCredited(Region region, long characterID, int buffID)
			=> region != null && byRegion.TryGetValue(region, out Dictionary<long, List<int>> byCharacter) &&
				byCharacter.TryGetValue(characterID, out List<int> buffs) && buffs.Contains(buffID);

		/// <summary>Notes that <paramref name="region"/> put the buff of <paramref name="buffID"/> on the character.</summary>
		public static void Credit(Region region, long characterID, int buffID)
		{
			if (region == null)
			{
				return;
			}
			if (!byRegion.TryGetValue(region, out Dictionary<long, List<int>> byCharacter))
			{
				byRegion[region] = byCharacter = new Dictionary<long, List<int>>(FishMMO.Core.KeyComparers.Long);
			}
			if (!byCharacter.TryGetValue(characterID, out List<int> buffs))
			{
				byCharacter[characterID] = buffs = new List<int>(2);
			}
			if (!buffs.Contains(buffID))
			{
				buffs.Add(buffID);
			}
		}

		/// <summary>The buffs credited to <paramref name="region"/> on the character; empty when none.</summary>
		public static int CountFor(Region region, long characterID)
			=> region != null && byRegion.TryGetValue(region, out Dictionary<long, List<int>> byCharacter) &&
				byCharacter.TryGetValue(characterID, out List<int> buffs) ? buffs.Count : 0;

		/// <summary>Takes off what the region put on the character, and forgets it.</summary>
		public static void OnMembershipEnded(Region region, IPlayerCharacter character)
		{
			if (character == null || !Take(region, character.ID, taken) || !character.TryGet(out IBuffController buffController))
			{
				taken.Clear();
				return;
			}
			for (int i = 0; i < taken.Count; i++)
			{
				buffController.Remove(taken[i]);
			}
			taken.Clear();
		}

		/// <summary>Reused by <see cref="OnMembershipEnded"/>.</summary>
		private static readonly List<int> taken = new List<int>(4);

		/// <summary>
		/// Moves the buffs credited to <paramref name="region"/> on the character into <paramref name="into"/> (cleared first)
		/// and forgets them. False when there were none.
		/// </summary>
		internal static bool Take(Region region, long characterID, List<int> into)
		{
			into.Clear();
			if (region is null || !byRegion.TryGetValue(region, out Dictionary<long, List<int>> byCharacter) ||
				!byCharacter.TryGetValue(characterID, out List<int> buffs))
			{
				return false;
			}
			into.AddRange(buffs);
			byCharacter.Remove(characterID);
			if (byCharacter.Count == 0)
			{
				byRegion.Remove(region);
			}
			return into.Count > 0;
		}

		/// <summary>
		/// Whether an apply by <paramref name="region"/> is the region's to take off later: it already is, or the character did
		/// not hold the buff before (from anything else).
		/// </summary>
		internal static bool CreditsApply(Region region, long characterID, int buffID, bool heldBefore)
			=> region is not null && (IsCredited(region, characterID, buffID) || !heldBefore);

		/// <summary>Forgets every credit of a region that is going away.</summary>
		public static void Forget(Region region)
		{
			if (region is not null)
			{
				byRegion.Remove(region);
			}
		}

		/// <summary>Forgets everything (tests, a server stopping).</summary>
		public static void Clear() => byRegion.Clear();
	}
}
