using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// One registered character in <see cref="ObserverStreamingRegistry"/>: the per-observer send
	/// intervals the scheduler assigned it, the range it is currently visible from, and the
	/// cached relevance inputs (combat, party, guild) used to rank it for each viewer.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The intervals are recorded and read back
	/// (<see cref="GetEffectiveInterval"/>, <see cref="ShouldSendFramed"/>) but nothing applies them; see
	/// <see cref="ObserverStreamingPolicy"/>. The range (<see cref="AppliedRange"/>) is applied: the object's
	/// <see cref="ClassifiedDistanceInterestCondition"/> measures against it.
	/// </para>
	/// <para>
	/// Two things can slow an observer down: the viewer's full-rate cap (this entry's own
	/// intervals, assigned by <see cref="ObserverStreamingRegistry"/>) and the observer's distance
	/// from the object (<see cref="NetworkTransformDistanceLod"/> on the same GameObject). They
	/// are combined by taking the <b>larger</b> interval, never by gating one behind the other:
	/// two independent modulo gates only coincide once in N×M ticks and would starve the observer.
	/// An engaged observer is exempt from both — except from the engaged-overflow interval, which is
	/// the bound on that exemption; see <see cref="ResolveEffectiveInterval"/>.
	/// </para>
	/// </remarks>
	public sealed class ObserverStreamingEntry
	{
		/// <summary>The character's network object.</summary>
		public NetworkSystemObject NetworkObject { get; }

		/// <summary>
		/// The object's first system when the entry was filed: the key <see cref="ObserverStreamingRegistry.TryGetEntry"/>
		/// finds it by, and the system whose interest the budget condition answers for. Null for a probe.
		/// </summary>
		internal NetworkSystem NetworkSystem { get; }

		/// <summary>
		/// The object's id (its first system's when filed; 0 for a probe), the key the per-viewer pairs and resource wants are kept
		/// by. Kept rather than read, so the ranking threads never touch the object. An object has no id until it starts
		/// (<see cref="ReadStarted"/>).
		/// </summary>
		public int ObjectId { get; private set; }

		/// <summary>
		/// This object's companion check (its owner always observes it), for the world budget condition, which keeps
		/// nothing per object; see <see cref="CompanionVisibility"/>. A field, so the check's cache is written in place.
		/// </summary>
		internal CompanionVisibility Companion;

		/// <summary>The object's GameObject and Transform, cached: each pass over an occupied scene reads its scene and position.</summary>
		internal GameObject GameObject { get; }
		internal Transform Transform { get; }

		/// <summary>
		/// The scene the registry files this entry under, read once when the entry is built and again by every pass over
		/// an occupied scene. A pass over a scene with no viewer reads nothing from its entries, so this is what keeps them
		/// grouped while they are not looked at.
		/// </summary>
		/// <remarks>
		/// Read at construction because every spawn path places the object first: spawners, pets, mercenaries and boss adds
		/// move the pooled instance into its scene before <c>ServerManager.Spawn</c>, which itself moves the object into the
		/// scene it is given before any start callback runs. Pooled objects go to <c>DontDestroyOnLoad</c> only once
		/// despawned, which unregisters them first.
		/// </remarks>
		internal SceneHandle SceneHandle { get; set; }

		/// <summary>The registry's scene group this entry is filed in, and its index there; null while not filed.</summary>
		internal ObserverStreamingRegistry.SceneGroup Group;
		internal int GroupSlot;

		/// <summary>The registry pass that last refreshed this entry, so a pass refreshes each entry once.</summary>
		internal uint RefreshedOnPass;

		/// <summary>
		/// True for an entry built by the test constructor: it has no object behind it, and reports the probe fields below
		/// in place of the object's spawn state, scene and transform.
		/// </summary>
		private readonly bool isProbe;
		internal bool ProbeLive = true;
		internal bool ProbeStarted = true;
		internal SceneHandle ProbeScene;
		internal Vector3 ProbePosition;

		/// <summary>True while the object is still spawned; a pass over an occupied scene drops entries that are not.</summary>
		internal bool IsLive => isProbe ? ProbeLive && ProbeStarted : NetworkSystem != null && NetworkSystem.IsStarted && NetworkObject != null;

		/// <summary>
		/// True once the object has started on the network. A character can be registered before that: one taken from the pool
		/// links, and runs its server start, while it is still held for its spawn, which for a player is when its client has
		/// loaded the scene. Until then it has no id, stands in the pool's scene, and reads as not live.
		/// </summary>
		internal bool HasStarted => isProbe ? ProbeStarted : NetworkSystem != null && NetworkSystem.IsStarted;

		/// <summary>True when an object still waiting to start was destroyed instead.</summary>
		internal bool IsDestroyed => isProbe ? !ProbeLive : NetworkSystem == null || NetworkObject == null;

		/// <summary>Reads again what an object only has once it has started: its id, and the scene and place it was spawned in.</summary>
		internal void ReadStarted()
		{
			SceneHandle = ReadLiveScene();
			if (!isProbe)
			{
				ObjectId = (int)NetworkSystem.Id;
				ReadPose();
			}
		}

		/// <summary>The scene the object is in now (a native read), for a pass over an occupied scene to notice a move.</summary>
		internal SceneHandle ReadLiveScene() => isProbe ? ProbeScene : GameObject.scene.handle;

		/// <summary>The character.</summary>
		public ICharacter Character { get; }

		/// <summary>True for player characters, which are the only viewers the cap is computed for.</summary>
		public bool IsPlayer { get; }

		/// <summary>
		/// What kind of entity this is, read from its <see cref="ClassifiedDistanceCondition"/>.
		/// </summary>
		/// <remarks>
		/// Objects with no classified distance condition (or whose condition has not been evaluated yet,
		/// <see cref="AdoptClassification"/>) report <see cref="ObserverClassification.Monster"/> and fall back to the shared
		/// <c>ObserverStreamingPolicy.VisibilityBudget</c> — the behaviour of the whole system before
		/// classifications existed.
		/// </remarks>
		public ObserverClassification Classification =>
			classifiedCondition != null ? classifiedCondition.Classification : ObserverClassification.Monster;

		/// <summary>
		/// The bucket this object is ranked in: its classification, or
		/// <see cref="UnclassifiedRankBucket"/> when it has none.
		/// </summary>
		/// <remarks>
		/// Distinct from <see cref="Classification"/> on purpose. An unclassified object is measured
		/// against the shared <c>ObserverStreamingPolicy.VisibilityBudget</c>, so counting it in the
		/// Monster bucket would push every real monster's rank up against the Monster budget while
		/// judging the unclassified object itself against a different number.
		/// </remarks>
		public int RankBucket => classifiedCondition != null ? (int)classifiedCondition.Classification : UnclassifiedRankBucket;

		/// <summary>Rank bucket for objects with no classification; never a valid enum value.</summary>
		public const int UnclassifiedRankBucket = -1;

		/// <summary>
		/// True when this object declares its own classification, and so is ranked and budgeted
		/// against its own kind rather than against the shared pool.
		/// </summary>
		public bool HasClassification => classifiedCondition != null;

		/// <summary>
		/// How many objects of this kind one viewer may observe. 0 means unlimited.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Per classification, which is what stops one crowd squeezing out another. Under a single
		/// shared budget the failures were not hypothetical: forty players in a town square evicted the
		/// banker they were queueing for, because a stationary service NPC scored below every living
		/// thing near it and nothing distinguished the two costs.
		/// </para>
		/// <para>
		/// A Titan is authored at 0 — unlimited — which is what "always visible when in the scene"
		/// means here: its range is the only thing that ever hides it.
		/// </para>
		/// </remarks>
		public int VisibilityBudget =>
			classifiedCondition != null
				? classifiedCondition.VisibilityBudget
				: ObserverStreamingPolicy.VisibilityBudget;

		/// <summary>The configured range from the prefab's distance condition, before density scaling.</summary>
		public float BaseRange { get; private set; }

		/// <summary>The range most recently applied: what the object's distance condition measures against.</summary>
		public float AppliedRange { get; private set; }

		/// <summary>
		/// Longest range among this character's known abilities, cached for the pass. Drives how far
		/// out its own view must be tick-exact; see <c>ObserverStreamingPolicy.ResolveEngagementRange</c>.
		/// </summary>
		public float LongestAbilityRange { get; private set; }

		/// <summary>
		/// Object id of the character this one currently targets, or 0. Pinned into its visibility
		/// budget so a fight cannot despawn its own target.
		/// </summary>
		public long CurrentTargetObjectId { get; private set; }

		/// <summary>Party id cached for the current scheduling pass; 0 when none.</summary>
		public long PartyID { get; private set; }

		/// <summary>Guild id cached for the current scheduling pass; 0 when none.</summary>
		public long GuildID { get; private set; }

		/// <summary>Combat state cached for the current scheduling pass.</summary>
		public bool InCombat { get; private set; }

		/// <summary>
		/// True when <paramref name="otherCharacterID"/> has contributed to this character's current
		/// combat — that is, when the two are actually fighting each other.
		/// </summary>
		/// <remarks>
		/// Read live rather than cached with the rest of the pass state: it is a question about a
		/// PAIR, so there is nothing to cache on one entry, and the underlying lookup is a
		/// dictionary probe on a set holding a handful of attackers.
		/// </remarks>
		/// <param name="otherCharacterID">The other character's id.</param>
		public bool IsFoughtBy(long otherCharacterID)
		{
			return damageController != null && damageController.HasCombatContributor(otherCharacterID);
		}

		/// <summary>World position cached for the current scheduling pass.</summary>
		public Vector3 Position { get; private set; }

		/// <summary>
		/// Moved more than a few centimetres since the previous pass. A still transform sends nothing after it settles, so the
		/// byte budget charges it only a share of a moving one (ObserverStreamingPolicy.IdleCostShare).
		/// </summary>
		public bool MovedSinceLastPass { get; private set; } = true;

		/// <summary>
		/// Distance to the nearest PLAYER in this object's scene as of the last scheduling pass, or
		/// <see cref="NoViewerDistance"/> when there is none.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A real proximity number, not an observer-membership one: the registry measures it before
		/// the range filter, so a character the visibility budget has evicted from every viewer still
		/// reports how far away the nearest player actually is. That distinction is what
		/// <c>AIController</c> needs — observer membership is a bandwidth decision, and using it as
		/// "is anybody near" let a budget eviction full-heal a monster with a player standing next
		/// to it.
		/// </para>
		/// <para>
		/// Only valid when <see cref="HasViewerMeasurement"/> is true. An object registered between
		/// two passes has never been measured, and "no measurement" must never be read as "nobody
		/// is near" — unless it registers in a scene a pass has already found without a viewer, where
		/// it is stamped <see cref="NoViewerDistance"/> at once (<see cref="MarkNoViewer"/>).
		/// </para>
		/// </remarks>
		public float NearestViewerDistance { get; private set; } = NoViewerDistance;

		/// <summary>Value of <see cref="NearestViewerDistance"/> when no player was in the scene.</summary>
		public const float NoViewerDistance = float.PositiveInfinity;

		/// <summary>True once a scheduling pass has measured <see cref="NearestViewerDistance"/>.</summary>
		public bool HasViewerMeasurement { get; private set; }

		/// <summary>
		/// Offers one viewer's distance to this object; the smallest offered in a pass is kept.
		/// </summary>
		/// <remarks>
		/// Called for every (viewer, object) pair the registry considers, BEFORE the range filter,
		/// which is what makes the result a proximity measurement rather than a restatement of who
		/// can currently see whom.
		/// </remarks>
		/// <param name="distance">Distance from a player viewer to this object.</param>
		internal void NoteViewerDistance(float distance)
		{
			// Viewers ranked at once on the job workers offer distances to one entry together: a lock-free minimum.
			float seen = System.Threading.Volatile.Read(ref pendingNearestViewerDistance);
			while (distance < seen)
			{
				float was = System.Threading.Interlocked.CompareExchange(ref pendingNearestViewerDistance, distance, seen);
				if (was == seen)
				{
					return;
				}
				seen = was;
			}
		}

		/// <summary>
		/// The nearest viewer distance offered so far in the pass under way. A pass may rank its viewers over several ticks
		/// (ObserverStreamingPolicy.SpreadPass), so what readers see stays the last whole pass's answer until the pass ends
		/// and publishes this (<see cref="PublishViewerMeasurement"/>): a reader never sees "nobody near" just because the
		/// viewer standing beside it has not been ranked yet.
		/// </summary>
		private float pendingNearestViewerDistance = NoViewerDistance;

		/// <summary>The pass that refreshed this entry has ranked every viewer: its nearest viewer distance becomes the answer.</summary>
		internal void PublishViewerMeasurement()
		{
			NearestViewerDistance = pendingNearestViewerDistance;
			HasViewerMeasurement = true;
		}

		/// <summary>
		/// Records "no player in this scene" as a measurement and drops what only viewers needed, for an entry in a scene
		/// with no viewer. The registry calls it once when the scene empties, and on filing an entry into a scene already
		/// empty; nothing else writes the measurement while the scene stays empty (only a pass over an occupied scene does),
		/// so it holds until a viewer arrives and the next pass measures the scene again.
		/// </summary>
		/// <remarks>
		/// The first-send records are forgotten wholesale rather than checked against the observers: a connection observing
		/// an object in a scene with no registered player has no character there yet (it is still loading in), and the
		/// worst a forgotten record costs is one unshaped send to it.
		/// </remarks>
		internal void MarkNoViewer()
		{
			pendingNearestViewerDistance = NoViewerDistance;
			NearestViewerDistance = NoViewerDistance;
			HasViewerMeasurement = true;
			ClearIntervals();
		}

		/// <summary>Number of viewers this entry is currently rate limited for.</summary>
		public int LimitedObserverCount => limitedCount;

		/// <summary>Squared distance (5 cm) a character must move between passes to count as moving.</summary>
		private const float MovedThresholdSqr = 0.05f * 0.05f;

		/// <summary>Cosine of the smallest turn between passes that counts as moving (1 degree).</summary>
		private const float TurnedThresholdDot = 0.99985f;

		/// <summary>Facing as of the last pass, for <see cref="MovedSinceLastPass"/>.</summary>
		private Vector3 forward = Vector3.forward;

		/// <summary>
		/// Why a per-observer interval was assigned. The engagement exemption honours one of these
		/// and not the other, which is the whole reason the origin is recorded.
		/// </summary>
		public enum IntervalOrigin : byte
		{
			/// <summary>No interval assigned; the observer is at full rate as far as the cap is concerned.</summary>
			None = 0,

			/// <summary>
			/// Assigned by the viewer's relevance cap. Scored by combat, party, guild and proximity,
			/// knowing nothing about whether the observer can reach the object, so an engaged observer
			/// is exempt from it.
			/// </summary>
			RelevanceCap = 1,

			/// <summary>
			/// Assigned because the viewer is already streaming
			/// <c>ObserverStreamingPolicy.EngagedFullRateBudget</c> engaged characters at full rate.
			/// This IS the bound on the engagement exemption, so the exemption must not cancel it.
			/// </summary>
			EngagedOverflow = 2,

			/// <summary>
			/// Slowed by the viewer's byte budget (ObserverStreamingPolicy.FitByteBudget). Never assigned to an engaged
			/// character, which the budget keeps at its desired interval; like the relevance cap, an engaged observer is exempt.
			/// </summary>
			ByteBudget = 3,
		}

		/// <summary>One observer's assigned interval and which policy assigned it.</summary>
		private struct CapInterval
		{
			/// <summary>The observer's <see cref="ObserverSlots.Holder.ObserverSlotStamp"/> when assigned; 0 for none.</summary>
			public uint Stamp;
			public byte Interval;
			public IntervalOrigin Origin;
		}

		/// <summary>The object's classified distance condition asset, once its condition was evaluated (<see cref="AdoptClassification"/>).</summary>
		private ClassifiedDistanceCondition classifiedCondition;

		/// <summary>
		/// The object's classified distance condition asset, or null while it has none: what staff tools read for the
		/// object's interest conditions.
		/// </summary>
		public ClassifiedDistanceCondition ClassifiedCondition => classifiedCondition;
		private readonly NetworkTransformDistanceLod distanceLod;

		/// <summary>
		/// Assigned intervals by the observer's slot in <see cref="intervalTable"/> (see <see cref="ObserverSlots"/>): every
		/// update to every observer reads one, which a dictionary keyed by client id made a lookup each.
		/// </summary>
		private CapInterval[] intervalsBySlot = System.Array.Empty<CapInterval>();

		/// <summary>The slot table <see cref="intervalsBySlot"/> is indexed by, or null.</summary>
		private ObserverSlots.Table intervalTable;

		/// <summary>Records in <see cref="intervalsBySlot"/> with a stamp: the observers limited.</summary>
		private int limitedCount;
		private IPartyController partyController;
		private IGuildController guildController;
		private ICharacterDamageController damageController;
		private IAbilityController abilityController;
		private ITargetController targetController;
		private bool behavioursResolved;

		public ObserverStreamingEntry(NetworkSystemObject networkObject, ICharacter character)
		{
			NetworkObject = networkObject;
			NetworkSystem = networkObject.FirstSystem;
			ObjectId = NetworkSystem != null ? (int)NetworkSystem.Id : 0;
			GameObject = networkObject.gameObject;
			Transform = networkObject.transform;
			Character = character;
			IsPlayer = character is IPlayerCharacter;
			networkObject.TryGetComponent(out poseSource);
			Companion = new CompanionVisibility(character as NPC);
			ReadPose();
			SceneHandle = GameObject.scene.handle;
			distanceLod = networkObject.GetComponent<NetworkTransformDistanceLod>();
		}

		/// <summary>The character's own networking, when the object is one.</summary>
		private readonly CharacterPredictionController poseSource;

		/// <summary>The rotation and scale read with <see cref="Position"/>.</summary>
		private Quaternion rotation = Quaternion.identity;
		private Vector3 scale = Vector3.one;

		/// <summary>Reads where the object stands. Main thread.</summary>
		internal void ReadPose()
		{
			if (Transform != null)
			{
				Transform.GetPositionAndRotation(out Vector3 position, out rotation);
				Position = position;
				scale = Transform.localScale;
			}
		}

		/// <summary>
		/// Where the object stands, without asking Unity: a character's pose of this tick, and for anything else (which stays
		/// where it was put) the last one read.
		/// </summary>
		internal Vector3 PositionNow
		{
			get
			{
				CharacterMotorPoseComponent pose = poseSource is null ? null : poseSource.Pose;
				return pose is null ? Position : pose.Position.Value;
			}
		}

		/// <summary>As <see cref="PositionNow"/>, with the rotation and the local scale.</summary>
		internal void GetPoseNow(out Vector3 position, out Quaternion rotation, out Vector3 scale)
		{
			CharacterMotorPoseComponent pose = poseSource is null ? null : poseSource.Pose;
			position = pose is null ? Position : pose.Position.Value;
			rotation = pose is null ? this.rotation : pose.Rotation.Value;
			scale = this.scale;
		}

		/// <summary>
		/// Gives this entry the object's classified distance condition, which carries its classification, budget and range.
		/// </summary>
		/// <remarks>
		/// The entry does not look up the object's conditions; the
		/// condition hands its asset over the
		/// first time it is evaluated (<see cref="ObserverStreamingRegistry.RegisterObject"/>), before the object reaches any
		/// viewer. Until then the entry ranks unclassified, at the shared budget.
		/// </remarks>
		/// <returns>True when the entry took the asset (it had none).</returns>
		internal bool AdoptClassification(ClassifiedDistanceCondition condition)
		{
			if (condition == null || classifiedCondition != null)
			{
				return false;
			}
			classifiedCondition = condition;
			BaseRange = condition.GetMaximumDistance();
			AppliedRange = BaseRange;
			return true;
		}

		/// <summary>
		/// Test seam: an entry with no object behind it, filed under <paramref name="scene"/>. It has no distance condition
		/// and no character, counts as a viewer when <paramref name="isPlayer"/>, and reports <see cref="ProbeLive"/>,
		/// <see cref="ProbeScene"/> and <see cref="ProbePosition"/> where a real entry reads its object.
		/// </summary>
		internal ObserverStreamingEntry(SceneHandle scene, bool isPlayer)
		{
			isProbe = true;
			IsPlayer = isPlayer;
			SceneHandle = scene;
			ProbeScene = scene;
		}

		/// <summary>Test seam: builds an entry with an explicit distance LOD (or none).</summary>
		internal ObserverStreamingEntry(NetworkSystemObject networkObject, ICharacter character, NetworkTransformDistanceLod distanceLod)
			: this(networkObject, character)
		{
			this.distanceLod = distanceLod;
		}

		/// <summary>
		/// Whether <paramref name="connection"/> is streamed this object now: the character's
		/// <see cref="ICharacter.Observers"/>, otherwise the first system's interest. Touches no Unity object, so the ranking
		/// threads may ask while the main thread waits on them.
		/// </summary>
		/// <remarks>
		/// A system answers <see cref="Nucleus.Managers.Interest.InterestMembership.Streamed"/> for a connection it has never
		/// resolved, so for an object without a character this also reads true for a connection nothing has decided about.
		/// </remarks>
		internal bool IsObservedBy(Connection connection)
		{
			if (connection is null)
			{
				return false;
			}
			if (Character != null && Character.Observers != null)
			{
				return Character.Observers.Contains(connection);
			}
			return NetworkSystem != null &&
				NetworkSystem.GetInterestMembership(connection) == Nucleus.Managers.Interest.InterestMembership.Streamed;
		}

		/// <summary>True when a <see cref="NetworkTransformDistanceLod"/> also shapes this object's sends.</summary>
		public bool HasDistanceLod => distanceLod != null;

		/// <summary>True when this character's visibility range can be changed at runtime: it has a classified distance condition.</summary>
		public bool HasDistanceCondition => classifiedCondition != null;

		/// <summary>
		/// Refreshes the cached relevance inputs. Called once per entry per scheduling pass so
		/// the O(viewers × entries) ranking below reads fields, not behaviours.
		/// </summary>
		public void RefreshForPass()
		{
			if (!behavioursResolved)
			{
				/* Character is null for entries the budget tracks but nobody plays — a dropped
				 * sword, a waypoint. They have a position and a classification and nothing else,
				 * so every relevance input below stays at its zero value and they rank purely by
				 * proximity, which is the only thing that distinguishes one from another. */
				if (Character != null)
				{
					Character.TryGet(out partyController);
					Character.TryGet(out guildController);
					Character.TryGet(out damageController);
					Character.TryGet(out abilityController);
					Character.TryGet(out targetController);
				}
				behavioursResolved = true;
			}

			PartyID = partyController != null ? partyController.ID : 0;
			GuildID = guildController != null ? guildController.ID : 0;
			InCombat = damageController != null && damageController.IsInCombat;
			LongestAbilityRange = abilityController != null ? abilityController.LongestKnownAbilityRange : 0f;

			CurrentTargetObjectId = 0;
			if (targetController != null)
			{
				/* The client-reported frame first — it is the only thing that knows what the
				 * player is LOOKING at. The server's own Current is cast-scoped (written on
				 * ability acquisition, cleared by a miss), so before this the target pin did not
				 * exist for an opponent the player had selected but not yet landed a cast on, and
				 * the budget could evict them at the exact moment of engagement. The fallback
				 * keeps NPCs (no reporting client) pinning their acquisition targets as before.
				 * The report is server-verified on receipt and the pin is range-bounded at use,
				 * so a forged id buys nothing — see TargetSelectionBroadcast. */
				if (targetController.HasClientSelectedTarget)
				{
					CurrentTargetObjectId = targetController.ClientSelectedTargetObjectId;
				}
				else
				{
					Transform target = targetController.Current.Target;
					if (target != null && target.TryGetComponent(out NetworkSystemObject targetObject))
					{
						CurrentTargetObjectId = ObserverStreamingRegistry.ObjectIdOf(targetObject);
					}
				}
			}

			Vector3 previous = Position;
			Vector3 previousForward = forward;
			Vector3 position;
			if (isProbe)
			{
				position = ProbePosition;
				rotation = Quaternion.identity;
			}
			else
			{
				Transform.GetPositionAndRotation(out position, out rotation);
			}
			Position = position;
			forward = rotation * Vector3.forward;
			/* Turning counts. A fighter standing still while it turns to face its target sends a rotation every few ticks, and
			 * charging it as idle let a crowd fighting in place run its viewers' NetworkTransform traffic well past the byte
			 * budget (2.5-2.8 kB/s against 2 kB/s, 100 simulated fighters). */
			MovedSinceLastPass = (Position - previous).sqrMagnitude > MovedThresholdSqr ||
				Vector3.Dot(previousForward, forward) < TurnedThresholdDot;

			/* Reset before the pass ranks anything. The pass publishes it when its last viewer is ranked
			 * (PublishViewerMeasurement), even if no viewer measured this entry: that is a measurement —
			 * "nobody is near" — not a missing one. */
			pendingNearestViewerDistance = NoViewerDistance;
		}

		/// <summary>
		/// Applies a density-scaled range when it differs from the applied one by at least
		/// <see cref="ObserverStreamingPolicy.RangeChangeThreshold"/>. The object's distance condition reads it, so Nucleus
		/// picks the new distance up on the object's next evaluation (every <c>InterestManager.EvaluationIntervalTicks</c>).
		/// </summary>
		/// <returns>True when the range was changed.</returns>
		public bool ApplyRange(float range)
		{
			if (classifiedCondition == null)
			{
				return false;
			}
			if (Mathf.Abs(range - AppliedRange) < ObserverStreamingPolicy.RangeChangeThreshold)
			{
				return false;
			}
			AppliedRange = range;
			return true;
		}

		/// <summary>Forgets every per-observer interval; every observer is back at full rate.</summary>
		public void ClearIntervals()
		{
			System.Array.Clear(intervalsBySlot, 0, intervalsBySlot.Length);
			limitedCount = 0;
		}

		/// <summary>
		/// Forgets the interval set for the holding of <paramref name="slot"/> stamped <paramref name="stamp"/>, if that is
		/// still what the slot holds: that observer is back at full rate for this entry. A record since written for a later
		/// holder of the slot is left alone.
		/// </summary>
		internal void ClearInterval(int slot, uint stamp)
		{
			CapInterval[] records = intervalsBySlot;
			if (stamp != 0u && (uint)slot < (uint)records.Length && records[slot].Stamp == stamp)
			{
				records[slot] = default;
				limitedCount--;
			}
		}

		/// <summary>
		/// True when <see cref="SetIntervalAt"/> sets an interval for the holder of <paramref name="slot"/> in
		/// <paramref name="table"/> exactly as <see cref="SetInterval(Connection, byte, IntervalOrigin)"/> would for it:
		/// this entry is in the table's scene, its records are indexed by that table and have room for the slot. Otherwise
		/// <see cref="SetInterval(Connection, byte, IntervalOrigin)"/> would give the observer a slot, index the records
		/// anew or grow them, which only the main thread may do.
		/// </summary>
		internal bool TakesIntervalAt(ObserverSlots.Table table, int slot) =>
			SceneHandle == table.Scene && ReferenceEquals(intervalTable, table) && (uint)slot < (uint)intervalsBySlot.Length;

		/// <summary>True when this entry's records are indexed by <paramref name="table"/>.</summary>
		internal bool IsIndexedBy(ObserverSlots.Table table) => ReferenceEquals(intervalTable, table);

		/// <summary>
		/// <see cref="SetInterval(Connection, byte, IntervalOrigin)"/> for an observer that holds <paramref name="slot"/>
		/// (stamped <paramref name="stamp"/>) in the table this entry is indexed by, when <see cref="TakesIntervalAt"/> said so.
		/// Safe on a job worker while other workers set other slots of this entry: it writes only its own slot's record, and
		/// counts with interlocked steps.
		/// </summary>
		internal void SetIntervalAt(int slot, uint stamp, byte interval, IntervalOrigin origin)
		{
			ref CapInterval record = ref intervalsBySlot[slot];
			if (interval <= 1 || origin == IntervalOrigin.None)
			{
				if (record.Stamp != 0u)
				{
					record = default;
					System.Threading.Interlocked.Decrement(ref limitedCount);
				}
				return;
			}
			if (record.Stamp == 0u)
			{
				System.Threading.Interlocked.Increment(ref limitedCount);
			}
			record = new CapInterval { Stamp = stamp, Interval = interval, Origin = origin };
		}

		/// <summary><see cref="ClearInterval"/> with an interlocked count, for a job worker (see <see cref="SetIntervalAt"/>).</summary>
		internal void ClearIntervalAt(int slot, uint stamp)
		{
			CapInterval[] records = intervalsBySlot;
			if (stamp != 0u && (uint)slot < (uint)records.Length && records[slot].Stamp == stamp)
			{
				records[slot] = default;
				System.Threading.Interlocked.Decrement(ref limitedCount);
			}
		}

		/// <summary>
		/// Sets the send interval for one observer as a RELEVANCE CAP interval. An interval of 1
		/// removes the limit.
		/// </summary>
		public void SetInterval(Connection connection, byte interval)
		{
			SetInterval(connection, interval, IntervalOrigin.RelevanceCap);
		}

		/// <summary>
		/// Sets the send interval for one observer and records which policy assigned it. An interval
		/// of 1, or an origin of <see cref="IntervalOrigin.None"/>, removes the limit.
		/// </summary>
		/// <remarks>
		/// The observer is given a slot in this entry's scene instance if it holds none there: the registry limits only
		/// viewers ranked in the entry's own scene, whose characters stand in it.
		/// </remarks>
		public void SetInterval(Connection connection, byte interval, IntervalOrigin origin)
		{
			// A connection compares equal to null only when it is null: the plain test, once per limited pair.
			if (connection is null)
			{
				return;
			}
			bool clear = interval <= 1 || origin == IntervalOrigin.None;
			ObserverSlots.TryGetHolder(connection, out ObserverSlots.Holder holder);
			ObserverSlots.Table table = holder?.ObserverSlotTable;
			if (table == null || table.Scene != SceneHandle || holder.ObserverSlot < 0)
			{
				if (clear)
				{
					// Holds no slot here, so holds no interval here.
					return;
				}
				table = ObserverSlots.Assign(connection, SceneHandle);
				holder = ObserverSlots.HolderOf(connection);
			}
			if (!ReferenceEquals(table, intervalTable))
			{
				ClearIntervals();
				intervalTable = table;
			}
			int slot = holder.ObserverSlot;
			if (slot >= intervalsBySlot.Length)
			{
				System.Array.Resize(ref intervalsBySlot, table.Capacity > slot ? table.Capacity : slot + 1);
			}

			// A record stamped for anyone else is an earlier holder's, which this one replaces.
			ref CapInterval record = ref intervalsBySlot[slot];
			if (clear)
			{
				if (record.Stamp != 0u)
				{
					record = default;
					limitedCount--;
				}
				return;
			}
			if (record.Stamp == 0u)
			{
				limitedCount++;
			}
			record = new CapInterval { Stamp = holder.ObserverSlotStamp, Interval = interval, Origin = origin };
		}

		/// <summary>
		/// This entry's assigned interval for <paramref name="connection"/>, when it has one.
		/// </summary>
		/// <remarks>Reads only.</remarks>
		private bool TryGetCap(Connection connection, out CapInterval assigned)
		{
			if (intervalTable != null && ObserverSlots.TryGetHolder(connection, out ObserverSlots.Holder holder) &&
				ReferenceEquals(holder.ObserverSlotTable, intervalTable))
			{
				int slot = holder.ObserverSlot;
				CapInterval[] records = intervalsBySlot;
				if ((uint)slot < (uint)records.Length)
				{
					assigned = records[slot];
					if (assigned.Stamp != 0u && assigned.Stamp == holder.ObserverSlotStamp)
					{
						return true;
					}
				}
			}
			assigned = default;
			return false;
		}

		/// <summary>Send interval assigned to an observer by the viewer cap; 1 when unlimited.</summary>
		public byte GetInterval(Connection connection)
		{
			return TryGetCap(connection, out CapInterval assigned) ? assigned.Interval : (byte)1;
		}

		/// <summary>Which policy assigned this observer's interval; <see cref="IntervalOrigin.None"/> when none did.</summary>
		public IntervalOrigin GetIntervalOrigin(Connection connection)
		{
			return TryGetCap(connection, out CapInterval assigned) ? assigned.Origin : IntervalOrigin.None;
		}

		/// <summary>
		/// Send interval an observer would receive, composing the cap interval, the distance LOD
		/// interval and the engagement exemption. Nothing applies it (see <see cref="ObserverStreamingPolicy"/>).
		/// </summary>
		public byte GetEffectiveInterval(Connection connection)
		{
			// One lookup per table: every update to every observer comes through here.
			byte capInterval = 1;
			IntervalOrigin capOrigin = IntervalOrigin.None;
			if (TryGetCap(connection, out CapInterval assigned))
			{
				capInterval = assigned.Interval;
				capOrigin = assigned.Origin;
			}
			byte lodInterval = 1;
			bool engaged = false;
			if (distanceLod != null)
			{
				distanceLod.GetBanding(connection, out lodInterval, out engaged);
			}
			return ResolveEffectiveInterval(capInterval, capOrigin, lodInterval, engaged);
		}

		/// <summary>
		/// The composition rule, as a pure function so it is testable without a NetworkManager.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Truth table:
		/// <list type="table">
		/// <item><description>not engaged, any origin → <c>max(cap, lod)</c>. The two policies
		/// compose by taking the LARGER interval, never by gating one behind the other: two
		/// independent modulo gates coincide once in N×M ticks and would starve the
		/// observer.</description></item>
		/// <item><description>engaged, origin <see cref="IntervalOrigin.None"/> or
		/// <see cref="IntervalOrigin.RelevanceCap"/> → 1. This is the exemption: the cap is scored by
		/// relevance and knows nothing about distance, so without it a character standing next to its
		/// attacker could be throttled to every 2nd tick and lag compensation would rewind to a pose
		/// that was never rendered.</description></item>
		/// <item><description>engaged, origin <see cref="IntervalOrigin.ByteBudget"/> → the cap interval.
		/// The byte budget never slows a character the viewer is fighting or targeting, so whatever it did slow
		/// is a bystander, near or not.</description></item>
		/// <item><description>engaged, origin <see cref="IntervalOrigin.EngagedOverflow"/> → the cap
		/// interval. That interval IS the bound on the exemption — assigned precisely because the
		/// viewer already has <c>EngagedFullRateBudget</c> engaged characters at full rate — so
		/// exempting it cancelled the budget that assigned it. While the origin was not recorded,
		/// <c>EngagedFullRateBudget</c> and <c>EngagedOverflowInterval</c> had no runtime effect at
		/// all: the registry assigned the overflow interval and this method discarded it on the same
		/// engagement test the registry had just used, so thirty players inside 40 m were still thirty
		/// full-rate streams and <c>LastPassLimitedPairs</c> counted throttles that never
		/// happened.</description></item>
		/// </list>
		/// </para>
		/// <para>
		/// The LOD interval is not composed into the engaged rows because the LOD exempts engaged
		/// observers itself (<c>NetworkTransformDistanceLod.BandObserver</c> writes an interval of 1
		/// for them), so it is already 1 in both of them.
		/// </para>
		/// </remarks>
		/// <param name="capInterval">Interval the viewer cap assigned; 1 for none.</param>
		/// <param name="capOrigin">Which policy assigned <paramref name="capInterval"/>.</param>
		/// <param name="lodInterval">Interval the distance LOD assigned; 1 for none.</param>
		/// <param name="engaged">True when the observer is inside its own engagement radius of this object.</param>
		public static byte ResolveEffectiveInterval(byte capInterval, IntervalOrigin capOrigin, byte lodInterval, bool engaged)
		{
			if (engaged)
			{
				/* The byte budget's interval is not exempt either: it is only ever assigned to a character the viewer
				 * is NOT fighting or targeting (those are never slowed by it), so being inside the engagement radius is
				 * no reason to discard it. Exempting it left a nearby crowd unbudgeted. */
				return (capOrigin == IntervalOrigin.EngagedOverflow || capOrigin == IntervalOrigin.ByteBudget) && capInterval > 1
					? capInterval
					: (byte)1;
			}
			return capInterval > lodInterval ? capInterval : lodInterval;
		}

		/// <summary>
		/// The per-observer send decision for an unreliable update to <paramref name="connection"/>:
		/// the caller tracks the first send per connection and passes the tick the update goes out on.
		/// Nothing asks it now; kept as the rule one would apply.
		/// </summary>
		public bool ShouldSendFramed(Connection connection, bool firstSend, uint tick)
		{
			if (connection is null)
			{
				return true;
			}
			return ObserverStreamingPolicy.ShouldSendToObserver(
				false,
				ReferenceEquals(connection, ObserverStreamingRegistry.OwnerOf(NetworkObject)),
				firstSend,
				GetEffectiveInterval(connection),
				tick,
				(int)connection.Key());
		}
	}
}
