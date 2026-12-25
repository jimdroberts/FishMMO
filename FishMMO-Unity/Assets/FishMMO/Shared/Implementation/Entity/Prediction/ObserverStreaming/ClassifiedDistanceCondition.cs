using System;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A distance condition that also declares what kind of thing it is gating and how many of that kind one viewer may
	/// observe at a time: the settings asset a prefab's <see cref="AuthoredClassifiedDistanceCondition"/> names, which
	/// builds the <see cref="ClassifiedDistanceInterestCondition"/> Nucleus evaluates.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One asset per classification is the whole configuration surface.</b> Adding a kind of
	/// entity to the interest-management system is: create one of these under
	/// <c>Assets/Settings/ObserverConditions</c>, pick its <see cref="Classification"/>, set its
	/// distance and its budget, and name it from an <see cref="AuthoredClassifiedDistanceCondition"/> entry on the
	/// prefab's <c>NetworkInterestObject</c>. Nothing in code needs to learn the new kind — the condition hands the
	/// classification to the registry the first time it is evaluated (<see cref="ObserverStreamingRegistry.RegisterObject"/>).
	/// </para>
	/// <para>
	/// The serialized names (<c>_maximumDistance</c>, <c>_hideDistancePercent</c>) are the ones the assets were first
	/// authored with, so the existing assets keep their values.
	/// </para>
	/// <para>
	/// <b>Range and budget are different questions and both are needed.</b> The range answers "how
	/// far can this be seen from", and alone it bounds nothing: a hundred players can stand inside
	/// any radius you pick. The budget answers "how many of these may one client hold at once", and
	/// alone it says nothing about where they are. Keeping both on one asset is what makes the pair
	/// legible — a reviewer can see that Titans reach 1000 m and are never culled, while dropped
	/// items reach 40 m and are capped, without cross-referencing two files.
	/// </para>
	/// <para>
	/// <b>No other distance rule may share the object.</b> A world or prefab distance rule shorter than this asset's
	/// range is the range in effect, so a 100 m player range can silently
	/// become a much shorter one.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(menuName = "FishMMO/Observers/Classified Distance Condition", fileName = "NewClassifiedDistanceCondition")]
	public class ClassifiedDistanceCondition : ScriptableObject
	{
		[Tooltip("Maximum distance a client must be within this object to see it.")]
		[SerializeField]
		private float _maximumDistance = 100f;

		[Tooltip("Additional percent of distance client must be until this object is hidden. For example, if distance was 100f and percent was 0.5f the client must be 150f units away before this object is hidden again. This can be useful for keeping objects from regularly appearing and disappearing.")]
		[Range(0f, 1f)]
		[SerializeField]
		private float _hideDistancePercent = 0.1f;

		/// <summary>The range authored on this asset, before density scaling.</summary>
		public float GetMaximumDistance() => _maximumDistance;

		/// <summary>The hide margin: an observer is kept until it is this fraction beyond the range.</summary>
		public float GetHideDistancePercent() => _hideDistancePercent;

		[Header("Classification")]
		[Tooltip("What kind of entity this condition gates. Each kind is budgeted separately.")]
		[SerializeField]
		private ObserverClassification classification = ObserverClassification.Monster;

		/// <summary>What kind of entity this condition gates.</summary>
		public ObserverClassification Classification => classification;

		[Header("Visibility budget")]
		[Tooltip("How many objects of this classification one client may observe at once. " +
			"0 means unlimited — use it for kinds that must never be culled, such as Titans. " +
			"Overridden at runtime by the ObserverVisibilityBudgets server configuration key.")]
		[Min(0)]
		[SerializeField]
		private int visibilityBudget = 40;

		/// <summary>
		/// How many objects of this classification one client may observe at once, after any server
		/// configuration override. 0 means unlimited.
		/// </summary>
		/// <remarks>
		/// The authored value is the default and the server key is the override, in the same
		/// direction as every other tunable here: designers set what the game should be, operators
		/// adjust what a particular deployment can afford. Read through
		/// <see cref="ObserverStreamingPolicy.ResolveVisibilityBudget"/> so both paths agree.
		/// </remarks>
		public int VisibilityBudget =>
			ObserverStreamingPolicy.ResolveVisibilityBudget(classification, visibilityBudget);

		/// <summary>The budget exactly as authored on this asset, ignoring any server override.</summary>
		public int AuthoredVisibilityBudget => visibilityBudget;
	}

	/// <summary>
	/// The entry a prefab's <c>NetworkInterestObject</c> lists to gate the object by a <see cref="ClassifiedDistanceCondition"/>
	/// asset.
	/// </summary>
	[Serializable]
	public sealed class AuthoredClassifiedDistanceCondition : AuthoredInterestCondition
	{
		[Tooltip("The classified distance condition asset (Assets/Settings/ObserverConditions) this object is gated by.")]
		[SerializeField]
		private ClassifiedDistanceCondition condition;

		/// <summary>The asset this entry names, or null.</summary>
		public ClassifiedDistanceCondition Condition => condition;

		/// <summary>A per-object rule: a world list has no object to measure from.</summary>
		public override bool HasWorldScope => false;

		/// <inheritdoc/>
		public override IInterestCondition CreateCondition() => condition != null ? InterestBroadphase.Wrap(new ClassifiedDistanceInterestCondition(condition)) : null;
	}

	/// <summary>
	/// The rule of a <see cref="ClassifiedDistanceCondition"/>, built once per object system by the prefab's
	/// <c>NetworkInterestObject</c>. A viewer within the object's range spawns it when their visibility budget has room for it,
	/// one beyond the range plus the hide margin despawns it, and a pet's owner observes it at any distance (flying away
	/// despawned it).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The range is the object's <see cref="ObserverStreamingEntry.AppliedRange"/> (the registry scales it by local density)
	/// once the object is registered, and the asset's own range before that. The first evaluation hands the asset to the
	/// registry (<see cref="ObserverStreamingRegistry.RegisterObject"/>), which files a classified object nothing else
	/// registered and gives a registered character its classification.
	/// </para>
	/// <para>
	/// <b>Range first, then budget, in one rule.</b> The budget is the registry's ranking
	/// (<see cref="ObserverStreamingRegistry.IsWithinVisibilityBudget(ObserverStreamingRegistry.ViewerLookup, int, bool, out bool)"/>)
	/// and used to be asked by the world's <see cref="ObserverBudgetInterestCondition"/> alone, which found the same viewer and
	/// object again for every pair. That rule still answers for objects without this one. Only the system the object is filed
	/// under is budgeted; an object's other systems answer by range.
	/// </para>
	/// <para>
	/// <b>What a pair costs.</b> This is asked about every player near every object, so whatever is the same for all of them is
	/// read once a tick: the object here (<see cref="ReadObject"/>), the viewer in <see cref="InterestViewers"/>. Whether the
	/// viewer already has the object, which widens both the range and the budget, is this rule's own last answer
	/// (<see cref="ShownTo"/>).
	/// </para>
	/// <para>
	/// A viewer no pass has ranked yet has just arrived. It is shown everything in range, out to the wider edge, so the first
	/// seconds of a session are not spent in an empty world that pops in all at once. A viewer controlling nothing yet (still
	/// loading in) is outside every range; a connection's own character is exempt from every condition whatever this says.
	/// </para>
	/// </remarks>
	public sealed class ClassifiedDistanceInterestCondition : IBroadphaseRule
	{
		private readonly ClassifiedDistanceCondition settings;

		/// <summary>The object this condition's system belongs to, once resolved.</summary>
		private NetworkSystemObject networkObject;

		/// <summary>This object's companion check (its owner always observes it); see <see cref="CompanionVisibility"/>.</summary>
		private CompanionVisibility companion;

		/// <summary>This object's streaming entry, as of <see cref="ObserverStreamingRegistry.EntriesVersion"/> (looked up once, not per observer).</summary>
		private ObserverStreamingEntry entry;
		private uint entryVersion;

		/// <summary>Who the last answer was yes for.</summary>
		private ShownTo shownTo;

		/* The object as of objectTick, for every viewer asked about in that tick's pass. */
		private uint objectTick;
		private bool isObjectRead;
		private Vector3 position;
		private float showSqr;
		private float hideSqr;
		private int? budgetedId;
		private bool mayHaveOwner;

		public ClassifiedDistanceInterestCondition(ClassifiedDistanceCondition settings)
		{
			this.settings = settings;
		}

		/// <summary>The asset this condition was built from.</summary>
		public ClassifiedDistanceCondition Settings => settings;

		/// <inheritdoc/>
		public InterestEffect Effects => InterestEffect.Spawn;

		/// <inheritdoc/>
		public InterestResult Evaluate(NetworkSystem networkSystem, Connection connection)
		{
			if (networkSystem is null || connection is null || settings is null)
			{
				return InterestResult.None;
			}
			CoreManager coreManager = networkSystem.CoreManager;
			uint tick = coreManager.NetworkLoopManager.Tick;
			if ((!isObjectRead || objectTick != tick) && !ReadObject(networkSystem, tick))
			{
				// An object the lanes met before the registry did is shown to nobody until the main thread has filed it, a tick later.
				return unfiledSystem != null ? InterestResult.Spawn(false) : InterestResult.None;
			}

			if (mayHaveOwner && companion.OwnerSees(networkObject, connection))
			{
				return InterestResult.Spawn(true);
			}

			ref InterestViewers.Viewer viewer = ref InterestViewers.Of(coreManager, connection, tick);
			int slot = InterestViewers.SlotOf(connection);
			bool wasShown = shownTo[slot];
			bool isShown = viewer.Found && IsShown((viewer.Position - position).sqrMagnitude, showSqr, hideSqr, viewer.Lookup, budgetedId, wasShown);
			if (isShown != wasShown)
			{
				shownTo.Set(slot, isShown);
			}
			return InterestResult.Spawn(isShown);
		}

		/// <summary>The answer for one pair: in range, and within the viewer's budget when the object is budgeted.</summary>
		/// <param name="distanceSqr">From the viewer's character to the object, squared.</param>
		/// <param name="showSqr">The distance the object comes into view at, squared.</param>
		/// <param name="hideSqr">The distance it goes out of view at, squared.</param>
		/// <param name="lookup">The viewer's ranking.</param>
		/// <param name="budgetedId">The object's id in the ranking, or null when the budget has no say.</param>
		/// <param name="wasShown">The last answer for the pair.</param>
		/// <returns>True when the viewer is to have the object.</returns>
		internal static bool IsShown(float distanceSqr, float showSqr, float hideSqr, ObserverStreamingRegistry.ViewerLookup lookup, int? budgetedId, bool wasShown)
		{
			bool isRanked = lookup.Ranked;
			if (distanceSqr > (wasShown || !isRanked ? hideSqr : showSqr))
			{
				return false;
			}
			return !isRanked || !budgetedId.HasValue ||
				ObserverStreamingRegistry.IsWithinVisibilityBudget(lookup, budgetedId.Value, wasShown, out _);
		}

		/// <summary>Reads what every pair of this object needs, once a tick. False while the system has no object.</summary>
		private bool ReadObject(NetworkSystem networkSystem, uint tick)
		{
			isObjectRead = false;
			if (networkObject == null && !NetworkSystemObject.TryGetLinkedObject(networkSystem, out networkObject))
			{
				return false;
			}
			if (!TryResolveEntry(networkSystem))
			{
				return false;
			}

			float range = entry != null && entry.HasDistanceCondition ? entry.AppliedRange : settings.GetMaximumDistance();
			float hideRange = range * (1f + settings.GetHideDistancePercent());
			showSqr = range * range;
			hideSqr = hideRange * hideRange;
			position = StandsAt();
			budgetedId = entry != null && ReferenceEquals(networkObject.FirstSystem, networkSystem) ? entry.ObjectId : (int?)null;
			mayHaveOwner = companion.MayHaveOwner(networkObject);
			objectTick = tick;
			isObjectRead = true;
			return true;
		}

		/// <summary>The system whose object waits to be filed by the main thread, or null.</summary>
		private NetworkSystem unfiledSystem;

		/// <summary>Where the object stands. While the lanes are at it at once, as the registry has it (<see cref="ObserverStreamingEntry.PositionNow"/>).</summary>
		private Vector3 StandsAt() => NetworkLanes.InParallelStep ? entry.PositionNow : networkObject.transform.position;

		/// <summary>
		/// Finds the object's entry. While the lanes are at it at once nothing may be filed: one without an entry is left to
		/// the main thread (<see cref="FileNow"/>), and is not found.
		/// </summary>
		private bool TryResolveEntry(NetworkSystem networkSystem)
		{
			if (!NetworkLanes.InParallelStep)
			{
				ResolveEntry();
				return true;
			}
			if (entryVersion != ObserverStreamingRegistry.EntriesVersion)
			{
				entry = ObserverStreamingRegistry.Get(networkObject);
				entryVersion = ObserverStreamingRegistry.EntriesVersion;
				if (entry != null)
				{
					companion = entry.Companion;
				}
			}
			if (entry != null && entry.HasDistanceCondition)
			{
				return true;
			}
			if (unfiledSystem == null)
			{
				unfiledSystem = networkSystem;
				InterestBroadphase.FileLater(this);
			}
			return false;
		}

		/// <summary>Files an object the lanes met first, and has everyone looked at again. On the main thread, before a pass.</summary>
		internal void FileNow()
		{
			NetworkSystem networkSystem = unfiledSystem;
			unfiledSystem = null;
			if (networkSystem == null || !networkSystem.IsServerStarted ||
				!NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject linked) || !ReferenceEquals(linked, networkObject))
			{
				return;
			}
			entryVersion = 0u;
			ResolveEntry();
			if (entry != null)
			{
				companion = entry.Companion;
				entry.ReadPose();
			}
			networkSystem.CoreManager.InterestManager.RefreshInterest(networkSystem);
		}

		/// <summary>Files the object with the registry, or gives its entry the classification, when the entries changed since last asked.</summary>
		private void ResolveEntry()
		{
			if (entryVersion != ObserverStreamingRegistry.EntriesVersion)
			{
				entry = ObserverStreamingRegistry.RegisterObject(networkObject, settings);
				// Read after registering, which files the entry and moves the version.
				entryVersion = ObserverStreamingRegistry.EntriesVersion;
			}
		}

		/// <inheritdoc/>
		/// <remarks>The range is never scaled above the asset's own, so its hide edge is the farthest any viewer holds the object.</remarks>
		public float BroadphaseCutoff => settings.GetMaximumDistance() * (1f + settings.GetHideDistancePercent()) + InterestBroadphase.CutoffMargin;

		/// <inheritdoc/>
		/// <remarks>
		/// Files the object here as well as in <see cref="Evaluate"/>: with nobody near it the rule is never evaluated, and the
		/// ranking would carry it unclassified. A companion's owner observes it at any distance, so nobody is skipped for one.
		/// </remarks>
		public bool PrepareBroadphase(NetworkSystem networkSystem, NetworkSystemObject networkSystemObject, out Vector3 standsAt)
		{
			networkObject = networkSystemObject;
			if (!TryResolveEntry(networkSystem) || companion.HasOwner(networkSystemObject))
			{
				standsAt = default;
				return false;
			}
			standsAt = StandsAt();
			return true;
		}
	}
}
