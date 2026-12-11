using System.Threading;
using FishNet.Object;

namespace FishMMO.Shared
{
	/// <summary>How a resource interest scan that can find nothing is run (<see cref="CharacterAttributeController.ResourceScanQuickOut"/>).</summary>
	public enum ResourceScanQuickOutMode
	{
		/// <summary>Every scan runs in full.</summary>
		Off = 0,
		/// <summary>A scan whose records are known empty only counts itself towards the next walk.</summary>
		On = 1,
		/// <summary>As <see cref="Off"/>, counting the scans <see cref="On"/> would have cut short and any that did more than count itself.</summary>
		Check = 2,
	}

	/// <summary>
	/// The resource interest scan (<see cref="ScanResourceInterest"/>), cut short when its records are known to hold nothing:
	/// every character with observers ran one every few ticks, and nearly all of them found nothing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A scan between walks looks only at what was recorded since the last one: the observers added to the object, the
	/// viewers that came to want its resources, and the viewers that dropped back to unranked. Each record now carries a
	/// count (<c>NetworkObject.ObserverAdditionsLogged</c>, <see cref="ObserverStreamingRegistry.ResourceWantsRecorded"/>,
	/// <see cref="ObserverStreamingRegistry.UnrankedSequence"/>), so "nothing new" is read from three numbers instead of
	/// from the lists and the registry's lookup, and the scan is not posted at all outside a pass.
	/// </para>
	/// <para>
	/// <b>What is sent, and when, is unchanged.</b> The scan is cut short only when, run in full, it would prune no one, start
	/// no recording, take no candidate, need no walk and not be the walk: then all it does is count itself towards the walk,
	/// and that is what the short scan does. <see cref="ResourceScanQuickOutMode.Check"/> runs it in full and counts any scan
	/// that did more.
	/// </para>
	/// </remarks>
	public partial class CharacterAttributeController
	{
		/// <summary>How a scan that can find nothing is run; <see cref="ResourceScanQuickOutMode.Off"/> by default.</summary>
		public static ResourceScanQuickOutMode ResourceScanQuickOut = ResourceScanQuickOutMode.Off;

		/// <summary>
		/// With <see cref="ResourceScanQuickOutMode.Check"/>: the scans <see cref="ResourceScanQuickOutMode.On"/> would have cut
		/// short, and those of them that did more than count themselves when run in full. The second must stay 0.
		/// </summary>
		public static long ResourceScanQuickOutsChecked;
		/// <inheritdoc cref="ResourceScanQuickOutsChecked"/>
		public static long ResourceScanQuickOutDisagreements;

		/// <summary><c>NetworkObject.ObserverAdditionsLogged</c> when the object's addition record was last emptied by a scan.</summary>
		private uint resourceAdditionsSeen;

		/// <summary><see cref="ObserverStreamingRegistry.ResourceWantsRecorded"/> when this character's want record was last emptied by a scan.</summary>
		private uint resourceWantsSeen;

		/// <summary>True once a scan emptied both records while recording, until recording stops.</summary>
		private bool resourceRecordsSeen;

		/// <summary>
		/// True when a scan on a spawned <paramref name="nob"/> would only count itself towards the next walk: something was
		/// sent, the records are kept and emptied, no observer left, no walk is due or needed, and nothing was recorded since.
		/// </summary>
		private bool ResourceScanFindsNothing(NetworkObject nob, bool hasSent)
		{
			return hasSent && resourceRecordsSeen &&
				resourceInterestRecording && nob.LogObserverAdditions && resourceWantListenID == nob.ObjectId && resourceWantListenID >= 0 &&
				resourceObserversPruned && nob.ObserverRemovals == resourceObserversPrunedAt &&
				!resourceWalkNeeded && resourceScansSinceWalk + 1 < ResourceInterestScansPerWalk &&
				resourceWantGenerationSeen == ObserverStreamingRegistry.ResourceWantGeneration &&
				resourceUnrankedSequenceSeen == ObserverStreamingRegistry.UnrankedSequence &&
				nob.ObserverAdditionsLogged == resourceAdditionsSeen &&
				ObserverStreamingRegistry.ResourceWantsRecorded(resourceWantListenID) == resourceWantsSeen;
		}

		/// <summary>
		/// <see cref="ResourceScanQuickOutMode.Check"/>: runs a scan <see cref="ResourceScanFindsNothing"/> would have cut short
		/// in full, and counts it when it did more than count itself.
		/// </summary>
		private void CheckResourceScanQuickOut(NetworkObject nob, bool hasSent, CharacterResourcesBroadcast lastSent)
		{
			int scans = resourceScansSinceWalk;
			int synced = resourceSyncedObservers.Count;
			int stale = resourceStaleObservers.Count;
			uint prunedAt = resourceObserversPrunedAt;
			int listenID = resourceWantListenID;
			uint unranked = resourceUnrankedSequenceSeen;
			uint generation = resourceWantGenerationSeen;

			ScanResourceObservers(nob, hasSent, lastSent);

			Interlocked.Increment(ref ResourceScanQuickOutsChecked);
			bool same = resourceScansSinceWalk == scans + 1 && !resourceWalkNeeded &&
				resourceSyncedObservers.Count == synced && resourceStaleObservers.Count == stale &&
				resourceObserversPruned && resourceObserversPrunedAt == prunedAt &&
				resourceInterestRecording && resourceWantListenID == listenID &&
				resourceUnrankedSequenceSeen == unranked && resourceWantGenerationSeen == generation;
			if (!same)
			{
				long n = Interlocked.Increment(ref ResourceScanQuickOutDisagreements);
				if ((n & (n - 1)) == 0)
				{
					FishMMO.Logging.Log.Error("CharacterAttributeController",
						$"A resource scan judged to find nothing did more when run in full ({n} so far).");
				}
			}
		}
	}
}
