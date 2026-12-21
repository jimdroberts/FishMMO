using System.Collections.Generic;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// Resource wants: the moments a viewer may begin to want an object's live resources (<see cref="ObserverStreamingRegistry.WantsLiveResources"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// A character sends its full resources once to each observer that wants them and has not had them yet. Finding those
	/// observers used to mean asking about every observer every few ticks: in a crowd, every character walked its couple of
	/// hundred observers, almost all of whom wanted nothing, and the walk was the largest cost of the server tick hooks.
	/// </para>
	/// <para>
	/// The answer to "wants" only turns to yes when something here changes: the viewer's pins or engaged set gains the object
	/// on a ranking pass, its target becomes the object, a blow lands between them, or the viewer drops back to unranked
	/// (which wants everything). Each is recorded as it happens; a new observer is the object's own record
	/// (its interest moving to streamed, <c>NetworkSystem.InterestChanged</c>). The character looks only at those, and still walks every observer now and
	/// then as a backstop.
	/// </para>
	/// </remarks>
	public static partial class ObserverStreamingRegistry
	{
		/// <summary>Objects whose wants are recorded: the characters that send observed resources.</summary>
		private static readonly HashSet<int> resourceWantListeners = new HashSet<int>();

		/// <summary>Viewers that may have begun to want each listening object's resources since it last looked.</summary>
		private static readonly Dictionary<int, List<Connection>> resourceWantAdditions =
			new Dictionary<int, List<Connection>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>Each ranked viewer's pins and engaged objects at its last ranking, to find what a ranking added.</summary>
		private static readonly Dictionary<int, HashSet<int>> lastResourceWantsByClientId =
			new Dictionary<int, HashSet<int>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>The connection of each viewer in <see cref="lastResourceWantsByClientId"/>.</summary>
		private static readonly Dictionary<int, Connection> resourceWantViewers =
			new Dictionary<int, Connection>(FishMMO.Core.KeyComparers.Int);

				private static readonly Stack<List<Connection>> spareWantLists = new Stack<List<Connection>>();
		private static readonly Stack<HashSet<int>> spareWantSets = new Stack<HashSet<int>>();

		/// <summary>Viewers that dropped back to unranked, with the sequence each was given, oldest first.</summary>
		private static readonly List<(Connection Viewer, uint Sequence)> unrankedViewers = new List<(Connection, uint)>();

		/// <summary>Unranked viewers kept for readers; one that falls further behind walks its observers instead.</summary>
		private const int UnrankedViewersKept = 256;

		/// <summary>The sequence of the last viewer that dropped back to unranked.</summary>
		public static uint UnrankedSequence { get; private set; }

		/// <summary>The oldest sequence still in the unranked list: a reader that last looked before it may have missed some.</summary>
		public static uint OldestUnrankedSequence => unrankedViewers.Count > 0 ? unrankedViewers[0].Sequence : UnrankedSequence + 1u;

		/// <summary>Bumped by <see cref="Clear"/>, which leaves every viewer unranked: readers then walk their observers.</summary>
		public static uint ResourceWantGeneration { get; private set; }

		/// <summary>Starts recording the viewers that may come to want <paramref name="objectId"/>'s resources.</summary>
		public static void ListenForResourceWants(int objectId)
		{
			resourceWantListeners.Add(objectId);
		}

		/// <summary>Stops recording for <paramref name="objectId"/> and drops what was recorded.</summary>
		public static void StopListeningForResourceWants(int objectId)
		{
			resourceWantListeners.Remove(objectId);
			if (resourceWantAdditions.Remove(objectId, out List<Connection> list))
			{
				list.Clear();
				spareWantLists.Push(list);
			}
		}

		/// <summary>
		/// The viewers recorded for <paramref name="objectId"/> since the caller last cleared the list, or null when none.
		/// The caller clears it after reading. May repeat a viewer, and name one that no longer wants or observes.
		/// </summary>
		public static List<Connection> ResourceWantAdditions(int objectId) =>
			resourceWantAdditions.TryGetValue(objectId, out List<Connection> list) ? list : null;

		/// <summary>Adds the viewers that dropped back to unranked after <paramref name="sinceSequence"/> to <paramref name="into"/>.</summary>
		public static void UnrankedViewersSince(uint sinceSequence, List<Connection> into)
		{
			for (int i = unrankedViewers.Count - 1; i >= 0; --i)
			{
				if ((int)(unrankedViewers[i].Sequence - sinceSequence) <= 0)
				{
					break;
				}
				into.Add(unrankedViewers[i].Viewer);
			}
		}

		/// <summary>Records that <paramref name="viewer"/> may now want <paramref name="objectId"/>'s resources. Main thread.</summary>
		internal static void NoteResourceWant(Connection viewer, int objectId)
		{
			if (viewer is null || !ObserverStreamingPolicy.ResourceInterest || !resourceWantListeners.Contains(objectId))
			{
				return;
			}
			if (!resourceWantAdditions.TryGetValue(objectId, out List<Connection> list))
			{
				list = spareWantLists.Count > 0 ? spareWantLists.Pop() : new List<Connection>();
				resourceWantAdditions[objectId] = list;
			}
			list.Add(viewer);
			CountResourceWant(objectId);
		}

		/// <summary>Wants recorded per object id (<see cref="ResourceWantsRecorded"/>), by id; grown as ids appear.</summary>
		private static uint[] resourceWantsRecorded = new uint[256];

		/// <summary>
		/// How many wants have been recorded for <paramref name="objectId"/> since the process started. Unchanged since a reader
		/// emptied its list (<see cref="ResourceWantAdditions"/>), nothing was recorded since: the list is still empty, which is
		/// known from one array read instead of a lookup.
		/// </summary>
		public static uint ResourceWantsRecorded(int objectId)
		{
			uint[] counts = resourceWantsRecorded;
			return (uint)objectId < (uint)counts.Length ? counts[objectId] : 0u;
		}

		private static void CountResourceWant(int objectId)
		{
			if (objectId < 0)
			{
				return;
			}
			if (objectId >= resourceWantsRecorded.Length)
			{
				int size = resourceWantsRecorded.Length;
				while (size <= objectId)
				{
					size *= 2;
				}
				System.Array.Resize(ref resourceWantsRecorded, size);
			}
			unchecked { resourceWantsRecorded[objectId]++; }
		}

		/// <summary>
		/// The set holding <paramref name="viewer"/>'s pins and engaged objects as of its last ranking, made on first use; null
		/// while resource interest is off. Main thread, as the viewer is taken into a ranking batch.
		/// </summary>
		private static HashSet<int> ResourceWantsLastFor(Connection viewer)
		{
			if (!ObserverStreamingPolicy.ResourceInterest || viewer is null)
			{
				return null;
			}
			int clientId = ClientIdOf(viewer);
			if (!lastResourceWantsByClientId.TryGetValue(clientId, out HashSet<int> last))
			{
				last = spareWantSets.Count > 0 ? spareWantSets.Pop() : new HashSet<int>();
				lastResourceWantsByClientId[clientId] = last;
			}
			resourceWantViewers[clientId] = viewer;
			return last;
		}

		/// <summary>
		/// Finds what a viewer's ranking added to its pins and engaged objects since its last ranking
		/// (<see cref="ViewerRanking.AddedWants"/>) and remembers the new ones. Runs on the ranking's thread, job worker or
		/// main: it touches only this viewer's sets. The remembered set is rebuilt only when it changed.
		/// </summary>
		private static void DiffResourceWants(ViewerRanking ranking)
		{
			HashSet<int> last = ranking.LastWants;
			List<int> added = ranking.AddedWants;
			added.Clear();
			if (last == null)
			{
				return;
			}
			List<int> pins = ranking.PinnedIds;
			List<int> engaged = ranking.EngagedIds;
			FishMMO.Core.CellMap<FishMMO.Core.VisibilityPair> cells = ranking.Pairs.Cells;
			int union = 0;
			for (int i = 0; i < pins.Count; i++)
			{
				int objectId = pins[i];
				union++;
				if (!last.Contains(objectId))
				{
					added.Add(objectId);
				}
			}
			for (int i = 0; i < engaged.Count; i++)
			{
				int objectId = engaged[i];
				int cell = cells.IndexOf(objectId);
				if (cell >= 0 && FishMMO.Core.VisibilityPairRules.Has(cells.At(cell), ranking.Gen, FishMMO.Core.VisibilityPairRules.Pinned))
				{
					continue;
				}
				union++;
				if (!last.Contains(objectId))
				{
					added.Add(objectId);
				}
			}
			// Nothing new and the same size: the union is the remembered set already.
			if (added.Count == 0 && union == last.Count)
			{
				return;
			}
			last.Clear();
			for (int i = 0; i < pins.Count; i++)
			{
				last.Add(pins[i]);
			}
			for (int i = 0; i < engaged.Count; i++)
			{
				last.Add(engaged[i]);
			}
		}

		/// <summary>Records the wants a viewer's ranking added (<see cref="DiffResourceWants"/>). Main thread, as the ranking is applied.</summary>
		private static void NoteRankedResourceWants(ViewerRanking ranking)
		{
			List<int> added = ranking.AddedWants;
			for (int i = 0; i < added.Count; i++)
			{
				NoteResourceWant(ranking.Connection, added[i]);
			}
		}

		/// <summary>Records that a viewer dropped back to unranked, so it wants every object's resources again. Main thread.</summary>
		private static void NoteViewerUnranked(int clientId)
		{
			if (lastResourceWantsByClientId.Remove(clientId, out HashSet<int> last))
			{
				last.Clear();
				spareWantSets.Push(last);
			}
			resourceWantViewers.Remove(clientId, out Connection viewer);
			// Gone, or its connection already handed to a newer client under another id.
			if (!IsValid(viewer) || ClientIdOf(viewer) != clientId)
			{
				return;
			}
			unchecked { UnrankedSequence++; }
			unrankedViewers.Add((viewer, UnrankedSequence));
			if (unrankedViewers.Count > UnrankedViewersKept)
			{
				unrankedViewers.RemoveRange(0, unrankedViewers.Count - UnrankedViewersKept);
			}
		}

		/// <summary>Forgets every recorded want; readers walk their observers next time (<see cref="ResourceWantGeneration"/>).</summary>
		private static void ClearResourceWants()
		{
			unchecked { ResourceWantGeneration++; }
			foreach (List<Connection> list in resourceWantAdditions.Values)
			{
				list.Clear();
			}
			foreach (HashSet<int> set in lastResourceWantsByClientId.Values)
			{
				set.Clear();
				spareWantSets.Push(set);
			}
			lastResourceWantsByClientId.Clear();
			resourceWantViewers.Clear();
			unrankedViewers.Clear();
		}
	}
}
