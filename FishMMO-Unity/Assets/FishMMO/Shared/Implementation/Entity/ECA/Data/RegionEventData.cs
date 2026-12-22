using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA event data for region-related triggers. Carries the Region reference
	/// and whether the character's prediction is currently replaying a reconcile.
	/// </summary>
	public class RegionEventData : EventData
	{
		/// <summary>
		/// The region that was entered, stayed in, or exited.
		/// </summary>
		public Region Region { get; private set; }

		/// <summary>
		/// Whether the prediction system is currently reconciling. Client-only visual
		/// effects should be suppressed during reconciliation to prevent visual artifacts.
		/// </summary>
		public bool IsReconciling { get; private set; }

		/// <summary>
		/// Which of the region's trigger lists is running: <see cref="RegionPhase.Unknown"/> when the caller did not say.
		/// </summary>
		public RegionPhase Phase { get; private set; }

		/// <summary>
		/// Creates a new RegionEventData.
		/// </summary>
		/// <param name="initiator">The character triggering the region event.</param>
		/// <param name="region">The region involved.</param>
		/// <param name="isReconciling">Whether the prediction system is reconciling.</param>
		/// <param name="phase">Which of the region's trigger lists is running.</param>
		public RegionEventData(ICharacter initiator, Region region, bool isReconciling, RegionPhase phase = RegionPhase.Unknown)
			: base(initiator)
		{
			Region = region;
			IsReconciling = isReconciling;
			Phase = phase;
		}

		/// <summary>
		/// Makes this instance what <c>new RegionEventData(initiator, region, isReconciling)</c> would be, for a hot path
		/// that fires it again and again. See <see cref="EventData.ResetEventData"/> for why that is safe.
		/// </summary>
		public void Reuse(ICharacter initiator, Region region, bool isReconciling, RegionPhase phase = RegionPhase.Unknown)
		{
			ResetEventData(initiator);
			Region = region;
			IsReconciling = isReconciling;
			Phase = phase;
		}
	}

	/// <summary>Which of a region's trigger lists an event comes from.</summary>
	public enum RegionPhase : byte
	{
		/// <summary>Not said (an event not raised by a region's own lists).</summary>
		Unknown = 0,
		/// <summary><see cref="Region.OnRegionEnter"/>.</summary>
		Enter = 1,
		/// <summary><see cref="Region.OnRegionStay"/>.</summary>
		Stay = 2,
		/// <summary><see cref="Region.OnRegionExit"/>.</summary>
		Exit = 3,
	}
}