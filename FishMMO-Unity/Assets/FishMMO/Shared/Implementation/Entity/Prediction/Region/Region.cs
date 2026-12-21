using System.Collections.Generic;
using UnityEngine;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Physics;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Physics;
using System;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents a region in the game world. Handles region hierarchy, collider setup, and triggers region actions on player entry, stay, and exit.
	/// <para>
	/// Membership is tracked locally in a <see cref="RegionMembership{T}"/> rather than trusting the
	/// contact sensor's callbacks one-for-one: the sensor checks its colliders again during prediction reconcile
	/// replay (and we deliberately fire nothing while a character teleports), so callbacks that arrive
	/// while suppressed are recorded only and the resulting Enter/Exit is raised exactly once on the
	/// next non-reconciling post-tick via a raw-vs-effective diff. Stay never fires during replay.
	/// </para>
	/// <para>
	/// Hierarchy: a child region takes ownership of a character standing inside it. Every ancestor
	/// receives a paired Exit only if it had raised an Enter, and a parent re-Enters when the last
	/// child releases the character while it is still physically inside the parent. Parent Stay is
	/// suppressed while any descendant owns the character.
	/// </para>
	/// <para>
	/// Nothing here is networked: each peer finds its own contacts through the <see cref="PredictedContactSensor"/>, which
	/// replaced FishNet's <c>NetworkTrigger</c>, and runs its post tick on the network loop. The sensor must be authored
	/// with <see cref="ContactKind.Trigger"/>, its contact layers set to the Player layer, and stay on enter off (the
	/// region raises the entry tick's stay itself).
	/// </para>
	/// </summary>
	[RequireComponent(typeof(PredictedContactSensor))]
	public class Region : MonoBehaviour, INetworkLoopStepCallback
	{
		/// <summary>
		/// The parent region in the hierarchy. Used for nested region logic.
		/// </summary>
		public Region Parent;

		/// <summary>
		/// The child regions nested under this region. Managed at runtime.
		/// </summary>
		[NonSerialized]
		public List<Region> Children = new List<Region>();

		/// <summary>
		/// The name of the region, taken from the GameObject's name.
		/// </summary>
		public string Name { get { return gameObject.name; } }

		/// <summary>
		/// The region's instance id (FishNet's <c>NetworkObject.ObjectId</c> before the region stopped being networked): stable
		/// for the region's life and unique in the process, so the attribute contributions a region adds
		/// (<c>ApplyRegionAttributeAction</c>) and releases (<see cref="ReleaseAttributeContributions"/>) are keyed by it.
		/// </summary>
		public long InstanceID => unchecked((long)GetEntityId().GetRawData());

		/// <summary>
		/// The collider that defines the region's bounds.
		/// </summary>
		public Collider Collider;

		/// <summary>
		/// Optional terrain reference. If set, overrides collider bounds to match terrain size (requires BoxCollider).
		/// </summary>
		[Tooltip("Add a terrain if you would like the region to span the entire map. (Requires BoxCollider)")]
		public Terrain Terrain;

		/// <summary>
		/// Triggers to invoke when a player enters the region.
		/// </summary>
		public List<Trigger> OnRegionEnter = new List<Trigger>();

		/// <summary>
		/// Triggers to invoke while a player stays in the region.
		/// </summary>
		public List<Trigger> OnRegionStay = new List<Trigger>();

		/// <summary>
		/// Triggers to invoke when a player exits the region.
		/// </summary>
		public List<Trigger> OnRegionExit = new List<Trigger>();

		/// <summary>
		/// The <see cref="PredictedContactSensor"/> component used to detect player entry, stay, and exit events.
		/// </summary>
		private PredictedContactSensor networkTrigger;

		/// <summary>The CoreManager whose loop runs <see cref="OnNetworkLoopStep"/>, while this region is enabled.</summary>
		private CoreManager coreManager;

		/// <summary>
		/// Raw-vs-effective membership bookkeeping for this region. See the class remarks.
		/// </summary>
		private readonly RegionMembership<IPlayerCharacter> membership = new RegionMembership<IPlayerCharacter>();

		private readonly List<IPlayerCharacter> flushEnters = new List<IPlayerCharacter>();
		private readonly List<IPlayerCharacter> flushExits = new List<IPlayerCharacter>();

		/// <summary>
		/// Cached predicates for <see cref="RegionMembership{T}.Flush"/> so the per-tick flush allocates nothing.
		/// </summary>
		private Func<IPlayerCharacter, bool> isTeleportingPredicate;
		private Func<IPlayerCharacter, bool> isDestroyedPredicate;
		private Func<IPlayerCharacter, bool> canEnterPredicate;

		/// <summary>
		/// True when an Enter has been raised for <paramref name="character"/> and no Exit yet.
		/// </summary>
		public bool Contains(IPlayerCharacter character) => membership.IsInside(character);

		/// <summary>
		/// Initializes the region, sets up collider, terrain bounds, and event handlers for network triggers.
		/// </summary>
		void Awake()
		{
			isTeleportingPredicate = c => c.IsTeleporting;
			isDestroyedPredicate = IsDestroyed;
			canEnterPredicate = c => !DescendantContains(c);

			// Set the region's layer to ignore raycasts.
			// GameObject.layer takes a layer index, not the LayerMask bit mask that
			// Constants.Layers.IgnoreRaycast holds — assigning the mask sets an invalid layer.
			if (Constants.Layers.Index.IgnoreRaycast >= 0)
			{
				gameObject.layer = Constants.Layers.Index.IgnoreRaycast;
			}

			// Get and configure the collider for this region.
			Collider = gameObject.GetComponent<Collider>();
			if (Collider == null)
			{
				// Not registered as a child: a region with no collider can never own a character,
				// so it must not block its parent's entry logic either.
				Log.Debug("Region", Name + " collider is null and will not function properly.");
				return;
			}
			// Ensure the collider is set as a trigger.
			Collider.isTrigger = true;

			// If terrain is assigned, override collider bounds to match terrain size (BoxCollider only).
			if (Terrain != null)
			{
				BoxCollider box = Collider as BoxCollider;
				if (box != null)
				{
					box.size = Terrain.terrainData.size;
				}
			}

			// Register this region as a child of its parent only once its collider is valid, so a
			// parent iterating Children never sees a child whose Collider is unassigned.
			if (Parent != null)
			{
				Parent.Children.Add(this);
			}

			// Set up contact sensor event handlers for region entry, stay, and exit.
			/* A region answers to players alone, and every character's body is on the Player layer (BaseCharacter.Awake): the
			 * sensor's contact layers are authored to Player (FishNet's trigger was narrowed here at runtime). Authored with
			 * Default as well, the overlap tested every prop in the region, every tick. */
			networkTrigger = gameObject.GetComponent<PredictedContactSensor>();
			if (networkTrigger != null)
			{
				networkTrigger.ContactEntered += NetworkCollider_OnEnter;
				networkTrigger.ContactStayed += NetworkCollider_OnStay;
				networkTrigger.ContactExited += NetworkCollider_OnExit;
			}
		}

		/// <summary>Joins the network loop's post tick (FishNet's <c>OnPostTick</c>) while enabled.</summary>
		private void OnEnable()
		{
			boundsReads = 0;
			boundsKept = 0;
			/* Its own registration, in enable order like every other post-tick callback: a region's enters and exits feed
			 * prediction, so it is not moved to a shared list. */
			coreManager = NucleusUnity.CoreManager ?? CoreManager.Instance;
			if (coreManager != null && coreManager.NetworkLoopManager != null)
			{
				coreManager.NetworkLoopManager.RegisterNetworkLoopStepCallbacks(this);
			}
			serverScene = gameObject.scene;
		}

		/// <inheritdoc />
		NetworkLoopSteps INetworkLoopStepCallback.GetNetworkLoopSteps() => NetworkLoopSteps.LateSerialize;

		/// <inheritdoc />
		void INetworkLoopStepCallback.OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			SkipEmptyServerCheck();
			TimeManager_OnPostTick();
		}

		/// <summary>True on the server (FishNet's <c>IsServerStarted</c>).</summary>
		private bool IsServerStarted => coreManager != null && coreManager.TransportManager != null && coreManager.TransportManager.IsServerStarted;

		/// <summary>The network loop, or null while the region is not on one.</summary>
		private NetworkLoopManager NetworkLoopManager => coreManager != null ? coreManager.NetworkLoopManager : null;

		/// <summary>The scene this region polls in, cached for <see cref="NoPlayerNear"/>.</summary>
		private UnityEngine.SceneManagement.Scene serverScene;

		/// <summary>
		/// The server's skip of an empty check (FishNet's <c>NetworkTrigger.SkipEmptyServerCheck</c>): the sensor is switched off while
		/// no player could be inside and nothing is, and on again as one comes within reach.
		/// </summary>
		/// <remarks>
		/// The trigger's physics overlap ran every tick for every region in a loaded scene, box against terrain and meshes,
		/// with no player anywhere near most of them. Regions only answer to players, so while none stood within reach of
		/// this one at the last recording pass and nothing is inside, the overlap is skipped: an empty sensor raises nothing as
		/// it is switched off or on, so the region sees exactly what it did. The region switches the component.
		/// </remarks>
		private void SkipEmptyServerCheck()
		{
			if (networkTrigger == null || Collider == null || !IsServerStarted)
			{
				return;
			}
			bool idle = membership.RawCount == 0 && membership.EffectiveCount == 0 && NoPlayerNear();
			if (networkTrigger.enabled == idle)
			{
				networkTrigger.enabled = !idle;
			}
		}

		/// <summary>True while no player could be inside the region: none within it, plus a tick's travel, at the last recording pass.</summary>
		private bool NoPlayerNear()
			=> !LagCompensationRegistry.AnyPlayerIn(serverScene) ||
				Collider == null || !LagCompensationRegistry.AnyPlayerWithin(serverScene, PolledBounds(), LagCompensationRegistry.RecordedSlack);

		/// <summary>Reads of the collider's bounds before they are trusted to stay, and then how many ticks they are used for.</summary>
		private const int BoundsSettleReads = 32;
		private const int BoundsKeptFor = 16;

		private Bounds polledBounds;
		private int boundsReads;
		private int boundsKept;
		private bool boundsCanMove;

		/// <summary>The collider's world bounds, asked of physics now and then rather than every tick for a region that stands still.</summary>
		private Bounds PolledBounds()
		{
			if (boundsKept > 0)
			{
				boundsKept--;
				return polledBounds;
			}
			polledBounds = Collider.bounds;
			if (boundsReads < BoundsSettleReads)
			{
				// Just started or switched on: physics may not have its pose yet.
				if (boundsReads++ == 0)
				{
					boundsCanMove = GetComponentInParent<Rigidbody>(true) != null || GetComponentInParent<ITickPosed>(true) != null ||
						GetComponentInParent<NetworkSystemObject>(true) != null ||
						GetComponentInParent<FloatingBoats>(true) != null || GetComponentInParent<Animator>(true) != null;
				}
			}
			else if (!boundsCanMove)
			{
				boundsKept = BoundsKeptFor;
			}
			return polledBounds;
		}

		/// <summary>
		/// A disabled region can no longer poll its collider, so every effective member receives its
		/// paired Exit now rather than being stranded "inside" forever. Leaves the network loop.
		/// </summary>
		void OnDisable()
		{
			// While the CoreManager is still known: releasing an attribute contribution asks whether this is the server.
			ClearMembersWithExit();
			if (coreManager != null && coreManager.NetworkLoopManager != null)
			{
				coreManager.NetworkLoopManager.UnregisterNetworkLoopStepCallbacks(this);
			}
			coreManager = null;
		}

		/// <summary>
		/// Cleans up event handler subscriptions and removes this region from its parent's children list.
		/// </summary>
		void OnDestroy()
		{
			ClearMembersWithExit();
			Gone?.Invoke(this);

			if (networkTrigger != null)
			{
				networkTrigger.ContactEntered -= NetworkCollider_OnEnter;
				networkTrigger.ContactStayed -= NetworkCollider_OnStay;
				networkTrigger.ContactExited -= NetworkCollider_OnExit;
				networkTrigger = null;
			}

			if (Parent != null)
			{
				Parent.Children.Remove(this);
			}
		}

#if UNITY_EDITOR
		/// <summary>
		/// The color used to draw the region's gizmo in the editor.
		/// </summary>
		public Color GizmoColor = Color.cyan;

		/// <summary>
		/// Draws the region's collider gizmo in the editor for visualization.
		/// </summary>
		void OnDrawGizmos()
		{
			Collider collider = gameObject.GetComponent<Collider>();
			if (collider != null)
			{
				collider.DrawGizmo(GizmoColor);
			}
		}
#endif

		#region Collider callbacks

		/// <summary>
		/// Handles a collider Enter. Recorded while reconciling/teleporting; otherwise raises Enter
		/// unless a child region owns the character, and pairs an Exit on every ancestor that had entered.
		/// </summary>
		/// <remarks>
		/// Every raise is fed in, repeats and corrections included: the membership is what decides what was already raised, as
		/// it did for FishNet's trigger, which re-polled on every pass alike.
		/// </remarks>
		private void NetworkCollider_OnEnter(ContactEventArgs<Collider> contactEventArgs)
		{
			Collider other = contactEventArgs.Other;
			IPlayerCharacter character = Resolve(other);
			if (character == null)
			{
				return;
			}
			bool suppressed = IsSuppressed(character);
			if (membership.RecordEnter(character, suppressed, !DescendantContains(character)))
			{
				Parent?.OnDescendantTookOwnership(character);
				Fire(OnRegionEnter, character);
			}

			/* The sensor raises no stay on the tick a collider enters (unless its stay on enter is
			 * set, which no region authors), as FishNet 4.7's trigger did not; 4.6 always did, and
			 * region Stay triggers were written against that. Raise it here so the first Stay
			 * still lands on the entry tick. ShouldStay applies the same effective-member and
			 * suppression gate as a polled Stay. */
			NetworkCollider_OnStay(contactEventArgs);
		}

		/// <summary>
		/// Handles a collider Stay. Only forwarded for effective members and never during replay/teleport.
		/// </summary>
		private void NetworkCollider_OnStay(ContactEventArgs<Collider> contactEventArgs)
		{
			// Most regions do nothing while someone stays: nothing to look the character up for.
			if (OnRegionStay == null || OnRegionStay.Count == 0)
			{
				return;
			}
			IPlayerCharacter character = Resolve(contactEventArgs.Other);
			if (character == null)
			{
				return;
			}
			if (membership.ShouldStay(character, IsSuppressed(character)))
			{
				Fire(OnRegionStay, character);
			}
		}

		/// <summary>
		/// Handles a collider Exit. Recorded while reconciling/teleporting; otherwise raises Exit only
		/// when an Enter was raised earlier, then offers the character back to the parent.
		/// </summary>
		private void NetworkCollider_OnExit(ContactEventArgs<Collider> contactEventArgs)
		{
			IPlayerCharacter character = Resolve(contactEventArgs.Other);
			if (character == null)
			{
				return;
			}
			bool suppressed = IsSuppressed(character);
			if (membership.RecordExit(character, suppressed))
			{
				ReleaseAttributeContributions(character);
				Fire(OnRegionExit, character);
				Parent?.OnDescendantReleased(character);
			}
		}

		#endregion

		#region Hierarchy

		/// <summary>
		/// A descendant raised Enter for <paramref name="character"/>: this region (and every ancestor)
		/// exits it, but only if it had actually entered — no unpaired Exit is ever produced.
		/// </summary>
		private void OnDescendantTookOwnership(IPlayerCharacter character)
		{
			if (membership.ForceExit(character))
			{
				ReleaseAttributeContributions(character);
				Fire(OnRegionExit, character);
			}
			Parent?.OnDescendantTookOwnership(character);
		}

		/// <summary>
		/// A descendant raised Exit for <paramref name="character"/>: re-enter if the character is still
		/// physically inside this region and no other descendant owns it; otherwise let the next ancestor try.
		/// </summary>
		private void OnDescendantReleased(IPlayerCharacter character)
		{
			if (membership.TryEnter(character, IsSuppressed(character), !DescendantContains(character)))
			{
				Fire(OnRegionEnter, character);
				return;
			}
			if (!membership.IsRawInside(character))
			{
				Parent?.OnDescendantReleased(character);
			}
		}

		/// <summary>
		/// True when any child (recursively) physically contains the character — by its own collider
		/// report, or geometrically when its collider has not polled yet this tick. Children without a
		/// collider are skipped.
		/// </summary>
		private bool DescendantContains(IPlayerCharacter character)
		{
			if (Children == null || character == null)
			{
				return false;
			}
			for (int i = 0; i < Children.Count; ++i)
			{
				Region child = Children[i];
				if (child == null)
				{
					continue;
				}
				if (child.membership.IsRawInside(character))
				{
					return true;
				}
				if (child.Collider != null && RegionGeometry.ContainsPoint(child.Collider, CharacterPoint(character)))
				{
					return true;
				}
				if (child.DescendantContains(character))
				{
					return true;
				}
			}
			return false;
		}

		#endregion

		#region Flush

		/// <summary>
		/// Runs after every tick, once reconcile replay has finished (the loop's late serialize step is outside the
		/// reconcile window, so <c>IsReconciling</c> is false here). Diffs raw presence against
		/// effective membership and raises whatever Enter/Exit was deferred during replay or teleport.
		/// </summary>
		private void TimeManager_OnPostTick()
		{
			// Nobody in it and nobody owed an Exit: most regions, most ticks.
			if (membership.RawCount == 0 && membership.EffectiveCount == 0)
			{
				return;
			}
			if (IsReconciling)
			{
				return;
			}
			flushEnters.Clear();
			flushExits.Clear();
			membership.Flush(isTeleportingPredicate, isDestroyedPredicate, canEnterPredicate, flushEnters, flushExits);

			for (int i = 0; i < flushExits.Count; ++i)
			{
				ReleaseAttributeContributions(flushExits[i]);
				Fire(OnRegionExit, flushExits[i]);
				Parent?.OnDescendantReleased(flushExits[i]);
			}
			for (int i = 0; i < flushEnters.Count; ++i)
			{
				Parent?.OnDescendantTookOwnership(flushEnters[i]);
				Fire(OnRegionEnter, flushEnters[i]);
			}
			flushEnters.Clear();
			flushExits.Clear();
		}

		/// <summary>
		/// Raises a final Exit for every live effective member and forgets everyone.
		/// </summary>
		private void ClearMembersWithExit()
		{
			if (membership.EffectiveCount == 0 && membership.RawCount == 0)
			{
				return;
			}
			flushExits.Clear();
			membership.Clear(isDestroyedPredicate, flushExits);
			for (int i = 0; i < flushExits.Count; ++i)
			{
				ReleaseAttributeContributions(flushExits[i]);
				Fire(OnRegionExit, flushExits[i]);
				Parent?.OnDescendantReleased(flushExits[i]);
			}
			flushExits.Clear();
		}

		#endregion

		#region Helpers

		/// <summary>True while the loop simulates a past tick again (FishNet's <c>PredictionManager.IsReconciling</c>).</summary>
		private bool IsReconciling
		{
			get
			{
				NetworkLoopManager networkLoopManager = NetworkLoopManager;
				return networkLoopManager != null && networkLoopManager.SimulationType == SimulationType.Replayed;
			}
		}

		/// <summary>
		/// Events for a character are deferred while the prediction system replays or the character teleports.
		/// </summary>
		private bool IsSuppressed(IPlayerCharacter character)
		{
			return IsReconciling || character.IsTeleporting;
		}

		private static bool IsDestroyed(IPlayerCharacter character)
		{
			if (character == null)
			{
				return true;
			}
			// Unity's overloaded == reports a destroyed native object as null.
			return character is UnityEngine.Object uo && uo == null;
		}

		/// <summary>
		/// What each collider seen by a region resolved to: its player, or null for anything else (an NPC, scenery).
		/// </summary>
		/// <remarks>
		/// Every region raises Stay for every collider inside it on every tick, and each one searched the collider's
		/// components for an interface: with two large scenes loaded that was a native component search per NPC per
		/// region per tick, all of them answering "not a player". A collider's character never changes (a pooled player
		/// keeps its collider and its component), so it is resolved once. Cleared wholesale when it grows large, which
		/// also drops destroyed colliders.
		/// </remarks>
		private static readonly Dictionary<Collider, IPlayerCharacter> resolvedColliders = new Dictionary<Collider, IPlayerCharacter>(FishMMO.Core.KeyComparers.For<Collider>());

		/// <summary>Entries past which <see cref="resolvedColliders"/> is cleared.</summary>
		private const int ResolvedColliderLimit = 16384;

		/// <summary>
		/// Forgets the collider of a character being destroyed: kept, the entry would hold the whole character in memory until
		/// the limit is reached.
		/// </summary>
		internal static void Forget(Collider collider)
		{
			if (!ReferenceEquals(collider, null))
			{
				resolvedColliders.Remove(collider);
			}
		}

		internal static IPlayerCharacter Resolve(Collider other)
		{
			if (ReferenceEquals(other, null))
			{
				return null;
			}
			if (resolvedColliders.TryGetValue(other, out IPlayerCharacter cached))
			{
				if (cached == null || !IsDestroyed(cached))
				{
					return cached;
				}
			}
			if (other == null)
			{
				return null;
			}
			if (resolvedColliders.Count >= ResolvedColliderLimit)
			{
				resolvedColliders.Clear();
			}
			IPlayerCharacter character = other.GetComponent<IPlayerCharacter>();
			resolvedColliders[other] = character;
			return character;
		}

		private static Vector3 CharacterPoint(IPlayerCharacter character)
		{
			if (character.Collider != null)
			{
				return character.Collider.bounds.center;
			}
			return character.Transform != null ? character.Transform.position : Vector3.zero;
		}

		/// <summary>
		/// Executes a trigger list for a character. Region events are never executed while reconciling,
		/// so <see cref="RegionEventData.IsReconciling"/> is always false here; the action-side guards
		/// remain as belt-and-braces.
		/// </summary>
		/// <summary>
		/// Drops every attribute contribution this region owns on <paramref name="character"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The paired half of <c>ApplyRegionAttributeAction</c>, and it lives here rather than in an
		/// authored OnExit trigger on purpose: an author who wires the apply and forgets the release
		/// would leave a permanent bonus, which is precisely the failure that had the action cut down
		/// to resources in the first place. Membership is what owns the pairing, so membership ends it.
		/// </para>
		/// <para>
		/// Called from every path that ends membership — a normal exit, an exit deferred through the
		/// post-tick flush after a reconcile or teleport, a descendant region taking ownership, and
		/// this region despawning. A character that DIES or disconnects inside the region raises no
		/// exit and is not reached here; its whole ledger is cleared by
		/// <c>CharacterAttributeController.ResetState</c> on despawn instead.
		/// </para>
		/// <para>
		/// Server only. The contribution is only ever applied on the server
		/// (<c>RegionActionGate.ShouldExecuteGameplay</c>), so releasing it anywhere else would
		/// subtract something that peer never added — which the ledger makes a harmless no-op, but
		/// asking at all is cheaper than relying on that.
		/// </para>
		/// </remarks>
		/// <param name="character">The character leaving this region.</param>
		private void ReleaseAttributeContributions(IPlayerCharacter character)
		{
			if (character == null || !IsServerStarted)
			{
				return;
			}
			if (character.TryGet(out ICharacterAttributeController attributeController))
			{
				// Keyed by the region's instance id (its NetworkObject.ObjectId under FishNet): only ever applied on the server.
				attributeController.ClearModifierSource(ModifierSource.Region(InstanceID));
			}
			// What modules keyed to this region (a buff its action put on) end with the membership, on the same paths.
			ServerMembershipEnded?.Invoke(this, character);
		}

		/// <summary>
		/// Server: <paramref name="character"/> stopped being a member of the region, on any path that ends membership (the
		/// paths <see cref="ReleaseAttributeContributions"/> covers). For module state keyed to a region, which this assembly
		/// cannot see: the buffs <c>ApplyRegionBuffAction</c> put on.
		/// </summary>
		public static event System.Action<Region, IPlayerCharacter> ServerMembershipEnded;

		/// <summary>A region is going away: module state keyed to it can be forgotten (members that raised no exit included).</summary>
		public static event System.Action<Region> Gone;

		/// <summary>Reused by <see cref="Fire"/>: a stay trigger fires for every member every tick. See <see cref="EventData.ResetEventData"/>.</summary>
		private RegionEventData fireEvent;

		/// <summary>The tick payload <see cref="fireEvent"/> carries.</summary>
		private TickEventData fireTick;

		/// <summary>True while <see cref="fireEvent"/> is out; a nested fire on this region gets new instances.</summary>
		private bool fireEventInUse;

		/// <summary>Which of this region's lists <paramref name="triggers"/> is.</summary>
		internal RegionPhase PhaseOf(List<Trigger> triggers)
		{
			if (triggers == null)
			{
				return RegionPhase.Unknown;
			}
			if (ReferenceEquals(triggers, OnRegionEnter))
			{
				return RegionPhase.Enter;
			}
			if (ReferenceEquals(triggers, OnRegionExit))
			{
				return RegionPhase.Exit;
			}
			return ReferenceEquals(triggers, OnRegionStay) ? RegionPhase.Stay : RegionPhase.Unknown;
		}

		private void Fire(List<Trigger> triggers, IPlayerCharacter character)
		{
			if (triggers == null || triggers.Count == 0 || IsDestroyed(character))
			{
				return;
			}
			/* What a trigger does may move, spawn or remove something another region's overlap would find. FishNet's batched
			 * server queries were told to ask physics again; nothing needs telling now. */
			bool reused = !fireEventInUse;
			RegionPhase phase = PhaseOf(triggers);
			RegionEventData eventData;
			if (reused)
			{
				eventData = fireEvent ??= new RegionEventData(character, this, false, phase);
				eventData.Reuse(character, this, false, phase);
			}
			else
			{
				eventData = new RegionEventData(character, this, false, phase);
			}
			// Attach the local tick for callers that need timing context. On the server this is the
			// authoritative tick; on a client it is the client's own local (predicted) tick. Either way
			// it is NOT a replicate-domain tick, hence the non-replicate TickEventData constructor.
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (networkLoopManager != null)
			{
				uint tick = networkLoopManager.Tick;
				TickEventData tickData;
				if (reused)
				{
					tickData = fireTick ??= new TickEventData(character, tick);
					tickData.ReuseServerTick(character, tick);
				}
				else
				{
					tickData = new TickEventData(character, tick);
				}
				eventData.Add(tickData);
			}
			fireEventInUse |= reused;
			try
			{
				for (int i = 0; i < triggers.Count; ++i)
				{
					triggers[i]?.Execute(eventData);
				}
			}
			finally
			{
				if (reused)
				{
					fireEventInUse = false;
				}
			}
		}

		#endregion
	}
}
