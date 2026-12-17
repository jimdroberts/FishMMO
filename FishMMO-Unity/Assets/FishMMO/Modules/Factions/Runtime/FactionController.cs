using FishNet.Connection;
#if UNITY_SERVER
using FishNet.Broadcast;
#endif
using FishNet.Serializing;
using FishNet.Transporting;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls faction reputation, alliance grouping, and relationship queries for a character.
	/// Handles network synchronization of faction standings via FishNet broadcasts and payload serialization.
	/// </summary>
	public class FactionController : CharacterPart, IFactionStandings
	{
		/// <summary>This part's block in the character's spawn payload (<see cref="CharacterParts"/>).</summary>
		public override uint PayloadId => PayloadKey;

		/// <summary>The stable payload id: never change the name.</summary>
		public static readonly uint PayloadKey = CharacterParts.IdOf("factions.standings");

#if UNITY_SERVER
		/// <summary>
		/// Dirty faction template IDs pending a network flush.
		/// </summary>
		private readonly HashSet<int> dirtyFactionTemplateIDs = new HashSet<int>();

		/// <summary>
		/// Last exact faction values the OWNER has been given, by template ID.
		/// </summary>
		/// <remarks>
		/// Seeded by <see cref="WritePayload"/> with what the owner's spawn payload carried, so the
		/// first tick after a spawn does not re-send a roster the owner is already holding. See
		/// <see cref="FlushDirtyFactionUpdates"/>.
		/// </remarks>
		private readonly Dictionary<int, int> lastSentFactionValues = new Dictionary<int, int>();

		/// <summary>
		/// Last standing SIGN observers have been given, by template ID. See
		/// <see cref="SendObserverFactionUpdates"/> for why observers get a sign and not a value.
		/// </summary>
		private readonly Dictionary<int, int> lastSentObserverSigns = new Dictionary<int, int>();

		/// <summary>
		/// Whether this controller currently holds a <c>TimeManager.OnTick</c> subscription.
		/// </summary>
		/// <remarks>
		/// The subscription belongs to the dirty set, not to the lifetime: it is taken when
		/// something is marked dirty and dropped as soon as the set drains. A settled character —
		/// which is nearly every character, nearly all of the time — then costs no per-tick
		/// delegate at all, where before every server-side character invoked an
		/// immediately-returning flush thirty times a second.
		/// </remarks>
		private bool flushTickSubscribed;
#endif

		/// <summary>
		/// The standings this character has EARNED, keyed by template ID: every standing that differs from what its baseline
		/// faction's relations give it (<see cref="BaselineFaction"/>). Every other standing is that relation, worked out on
		/// demand (<see cref="GetStanding(FactionTemplate)"/>), so a character holds rows only for what it has done.
		/// </summary>
		private Dictionary<int, Faction> factions = new Dictionary<int, Faction>(FishMMO.Core.KeyComparers.Int);

		/// <summary>What kills have done to this character's name with each group of factions, by <see cref="FactionKinTemplate.ID"/>.</summary>
		private readonly Dictionary<int, FactionGroupStanding> groupStandings = new Dictionary<int, FactionGroupStanding>(FishMMO.Core.KeyComparers.Int);

		/// <summary>Groups whose number has moved since <see cref="AnnounceGroups"/> last ran, and those of them whose coarse number did.</summary>
		private readonly List<FactionKinTemplate> movedGroups = new List<FactionKinTemplate>();
		private readonly List<FactionKinTemplate> steppedGroups = new List<FactionKinTemplate>();

		/// <summary>True while kills wait for the fight to end (<see cref="SettleKills"/>).</summary>
		private bool killsHeld;

		/// <summary>The non-race faction an NPC fights for instead of its race's (see <see cref="SetAllegiance"/>); null for none.</summary>
		private FactionTemplate allegiance;

		/// <summary>The faction whose relations are this character's unearned standings; see <see cref="BaselineFaction"/>.</summary>
		private FactionTemplate baselineFaction;

		/// <summary>
		/// If true, this character is aggressive and will treat others as enemies regardless of faction standing.
		/// </summary>

		[Header("ECA - Faction")]
		[Tooltip("Triggers invoked when a faction standing changes for this character.")]
		[SerializeField]
		private List<Trigger> onFactionChangeTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnFactionChangeTriggers => onFactionChangeTriggers;

		/// <summary>
		/// Gets or sets whether the character is aggressive (treats others as enemies).
		/// </summary>
		public bool IsAggressive => Character is NPC npc && npc.IsAggressive;

		/// <summary>
		/// How long the aggression toggle stays locked on after the character, with aggression on, hits or kills anything, or
		/// is hit by anything. Every such hit starts the full time again.
		/// </summary>
		/// <remarks>
		/// Without it a player could strike a neutral, turn aggression off, and be beyond the reach of its retaliation (an
		/// NPC may only harm an enemy or a player whose aggression is on), or start a fight with aggression on and drop it the
		/// moment the fight turned.
		/// </remarks>
		public const float AggressionLockSeconds = 300f;

		/// <summary>Attack casts refused at one character (only aggression would have let them land) that turn aggression on.</summary>
		public const int AutoAggressionAttacks = 3;

		/// <summary>Seconds within which the <see cref="AutoAggressionAttacks"/> casts must fall.</summary>
		public const float AutoAggressionWindowSeconds = 10f;

		/// <summary>
		/// How far the server's lock may run ahead of what the owner was last sent before it is sent again: a lock refreshed by
		/// every hit of a long fight is sent at most this often, not per hit. The owner's countdown is at most this short.
		/// </summary>
		public const float AggressionLockSyncSlackSeconds = 5f;

		/// <summary>
		/// The player's aggression toggle: written only by the server, read by the owner and every observer (and by a player
		/// who arrives later), so every peer applies the same harm rule (<see cref="HarmRule"/>) and draws the same
		/// nameplate.
		/// </summary>
		/// <remarks>
		/// Was a SyncVar; a part has none. It rides the spawn payload (every observer, so a later arrival has it) and
		/// <see cref="FactionAggressionStateBroadcast"/> carries each change to the owner and every observer.
		/// </remarks>
		private bool aggressionEnabled;

		/// <summary>When, in <see cref="Time.time"/>, this character last refreshed its aggression lock (see <see cref="RefreshAggressionLock"/>).</summary>
		private float lastAggressiveHarm = float.NegativeInfinity;

		/// <summary>
		/// The server's lock end as a tick, for the owner's countdown: a hit TAKEN refreshes the lock too, and only the server
		/// sees those. Owner-only, and sent only when it moved by <see cref="AggressionLockSyncSlackSeconds"/> or more.
		/// </summary>
		/// <remarks>Was an owner-only SyncVar: now in the owner's spawn payload and <see cref="FactionAggressionLockBroadcast"/>.</remarks>
		private uint aggressionLockedUntilTick;

		/// <summary>Server: refused attack casts counting toward turning aggression on (see <see cref="NoteRefusedAttack"/>).</summary>
		private AggressionProvocation provocation;

		/// <inheritdoc />
		public bool AggressionEnabled => aggressionEnabled;

		/// <summary>Raised on every peer when the toggle changes: the character and its new state.</summary>
		public static event Action<ICharacter, bool> OnAggressionChanged;

		/// <summary>Seconds until the toggle may be turned off (0 when it may now).</summary>
		/// <remarks>
		/// The server's own clock on the server. On the owner, the later of its own prediction (its hits) and the server's
		/// last word (which also counts hits it took).
		/// </remarks>
		public float AggressionLockRemaining
		{
			get
			{
				float local = Mathf.Max(0f, lastAggressiveHarm + AggressionLockSeconds - Time.time);
				if (IsServerStarted || TimeManager == null)
				{
					return local;
				}
				uint until = aggressionLockedUntilTick;
				int left = until == 0u ? 0 : (int)(until - TimeManager.Tick);
				return left > 0 ? Mathf.Max(local, (float)TimeManager.TicksToTime((uint)left)) : local;
			}
		}

		/// <summary>
		/// Restarts the full <see cref="AggressionLockSeconds"/>: this character, with aggression on, hit or killed something
		/// or was hit (run where the hit is applied; see <see cref="HarmRule.Allows"/>).
		/// </summary>
		public void RefreshAggressionLock()
		{
			lastAggressiveHarm = Time.time;
			if (!IsServerStarted || TimeManager == null)
			{
				return;
			}
			uint until = TimeManager.Tick + TimeManager.TimeToTicks(AggressionLockSeconds, FishNet.Managing.Timing.TickRounding.RoundUp);
			uint synced = aggressionLockedUntilTick;
			uint slack = TimeManager.TimeToTicks(AggressionLockSyncSlackSeconds, FishNet.Managing.Timing.TickRounding.RoundUp);
			if (synced == 0u || (int)(until - synced) >= (int)slack)
			{
				aggressionLockedUntilTick = until;
				SendLockToOwner();
			}
		}

		/// <summary>
		/// Server: an attack cast of this player's was refused at <paramref name="target"/>, and only aggression would have
		/// let it land. <see cref="AutoAggressionAttacks"/> different casts at the same character within
		/// <see cref="AutoAggressionWindowSeconds"/> turn aggression on: attacking a neutral on purpose is choosing to fight it.
		/// </summary>
		/// <param name="target">The character the cast struck (its principal, for a pet).</param>
		/// <param name="castKey">Identifies the cast, so the projectiles or ticks of one cast count once.</param>
		public void NoteRefusedAttack(ICharacter target, long castKey)
		{
			if (!IsServerStarted || target == null || aggressionEnabled)
			{
				return;
			}
			if (provocation.Note(target.ID, castKey, Time.time, AutoAggressionAttacks, AutoAggressionWindowSeconds))
			{
				TrySetAggression(true, out _);
			}
		}

		/// <summary>
		/// Server: sets the toggle when the rules allow it. False, with the seconds left, when turning it off is still locked
		/// by a recent aggressive hit.
		/// </summary>
		public bool TrySetAggression(bool enabled, out float lockedSeconds)
		{
			lockedSeconds = 0f;
			if (!IsServerStarted || aggressionEnabled == enabled)
			{
				return IsServerStarted;
			}
			if (!enabled && AggressionLockRemaining > 0f)
			{
				lockedSeconds = AggressionLockRemaining;
				return false;
			}
			SetAggressionState(enabled);
			return true;
		}

		/// <summary>Applies a new toggle state, raises <see cref="OnAggressionChanged"/>, and on the server tells the owner and every observer.</summary>
		private void SetAggressionState(bool enabled)
		{
			if (aggressionEnabled == enabled)
			{
				return;
			}
			aggressionEnabled = enabled;
			OnAggressionChanged?.Invoke(Character, enabled);
			if (IsServerStarted && Character != null && NetworkObject != null)
			{
				var state = new FactionAggressionStateBroadcast { CharacterID = Character.ID, Enabled = enabled };
				NetworkConnection owner = Character.Owner;
				if (owner != null && owner.IsActive)
				{
					owner.Broadcast(state, true, Channel.Reliable);
				}
				ObserverBroadcastScope.BroadcastToObserversExceptOwner(NetworkObject, state, Channel.Reliable);
			}
		}

		/// <summary>Server: sends the owner the lock end (only the server sees a hit taken).</summary>
		private void SendLockToOwner()
		{
			NetworkConnection owner = Character?.Owner;
			if (IsServerStarted && owner != null && owner.IsActive)
			{
				owner.Broadcast(new FactionAggressionLockBroadcast { LockedUntilTick = aggressionLockedUntilTick }, true, Channel.Reliable);
			}
		}

#if !UNITY_SERVER
		/// <summary>Client: another character's (or this one's) toggle changed.</summary>
		private static void OnClientAggressionStateReceived(FactionAggressionStateBroadcast msg, Channel channel)
		{
			if (TryGetCachedFactionController(msg.CharacterID, out IFactionController controller) && controller is FactionController faction)
			{
				faction.SetAggressionState(msg.Enabled);
			}
		}

		/// <summary>Client (owner): the server's lock end moved.</summary>
		private void OnClientAggressionLockReceived(FactionAggressionLockBroadcast msg, Channel channel)
		{
			aggressionLockedUntilTick = msg.LockedUntilTick;
		}
#endif

		/// <summary>
		/// The standings this character has earned (see <see cref="factions"/>), keyed by template ID.
		/// </summary>
		public Dictionary<int, Faction> Factions { get { return factions; } }

		/// <inheritdoc />
		public Dictionary<int, FactionGroupStanding> GroupStandings => groupStandings;

		/// <summary>The character's race (a player's, or the NPC's own; see <see cref="FishMMO.Shared.RaceTemplate.Of"/>).</summary>
		public RaceTemplate RaceTemplate => RaceTemplate.Of(Character);

		/// <summary>The race's own faction (<see cref="FactionTemplate.InitialFor"/>), or null.</summary>
		public FactionTemplate RaceFaction => FactionTemplate.InitialFor(RaceTemplate);

		/// <summary>The non-race faction this NPC fights for instead of its race's, or null.</summary>
		public FactionTemplate Allegiance => allegiance;

		/// <inheritdoc />
		public CachedScriptableObject AllegianceTemplate => allegiance;

		/// <summary>
		/// The faction this character fights for and is judged as: its allegiance if it has one, else its race's own. Killing
		/// it costs standing with this faction (<see cref="AdjustFaction"/>); NPCs of one faction are one side.
		/// </summary>
		public FactionTemplate OwnFaction => allegiance != null ? allegiance : RaceFaction;

		/// <summary>The faction <see cref="factionName"/> was read from: reading an asset's name allocates, so it is read once.</summary>
		private FactionTemplate factionNameOf;
		private string factionName;

		/// <inheritdoc />
		public string FactionName
		{
			get
			{
				FactionTemplate own = OwnFaction;
				if (!ReferenceEquals(own, factionNameOf))
				{
					factionNameOf = own;
					factionName = own != null ? own.Name : null;
				}
				return factionName;
			}
		}

		/// <summary>
		/// The faction whose relations give this character every standing it has not earned: an NPC's own faction, a
		/// player's race faction, a pet's owner's (copied with the owner's standings).
		/// </summary>
		public FactionTemplate BaselineFaction => baselineFaction != null ? baselineFaction : OwnFaction;

		/// <summary>The side as last built; null when a standing has changed since (see <see cref="Side"/>).</summary>
		private volatile FactionSide side;

		/// <inheritdoc />
		public FactionSide Side
		{
			get
			{
				FactionSide current = side;
				if (current == null || !current.IsCurrent)
				{
					side = current = FactionSide.Of(BaselineFaction, factions, groupStandings);
				}
				return current;
			}
		}

		/// <summary>True when every standing is derived (an ordinary NPC): nothing is earned, stored or sent.</summary>
		public bool HasOwnStandings => !FactionsAreTemplateDerived;

		/// <inheritdoc />
		public int StandingToward(IFactionController other)
		{
			return other is IFactionStandings theirs ? GetStanding(theirs.OwnFaction) : 0;
		}

		/// <inheritdoc />
		public int StandingTowardRace(RaceTemplate race)
		{
			return race != null ? GetStanding(FactionTemplate.InitialFor(race)) : 0;
		}

		/// <summary>
		/// This character's standing with <paramref name="faction"/>: the earned row if it has one, else its baseline
		/// faction's relation (<see cref="FactionRelations.BaselineStanding"/>); and its number with the faction's group on top.
		/// </summary>
		public int GetStanding(FactionTemplate faction)
		{
			if (faction == null)
			{
				return 0;
			}
			int own = factions.TryGetValue(faction.ID, out Faction earned)
				? earned.Value
				: FactionRelations.BaselineStanding(BaselineFaction, faction);
			return (own + GroupValue(faction)).Clamp(FactionTemplate.Minimum, FactionTemplate.Maximum);
		}

		/// <summary>This character's number with the group <paramref name="faction"/> belongs to; 0 for none.</summary>
		private int GroupValue(FactionTemplate faction)
		{
			return groupStandings.Count > 0 && faction.Kin != null && groupStandings.TryGetValue(faction.Kin.ID, out FactionGroupStanding standing)
				? standing.Value
				: 0;
		}

		/// <summary>This character's standing with the faction <paramref name="templateID"/> names (0 for an unknown ID).</summary>
		public int GetStanding(int templateID)
		{
			return GetStanding(FactionTemplate.Get<FactionTemplate>(templateID));
		}

		/// <summary>
		/// Swears an NPC to a non-race faction (brigands, corsairs...) before it spawns: it fights for that faction instead of
		/// its race's, and a kill of it moves standing with that faction. The spawner sets it from the spawn entry; the
		/// payload carries it to clients. Null (or anything that is not a faction) clears it.
		/// </summary>
		public void SetAllegiance(CachedScriptableObject faction)
		{
			allegiance = faction as FactionTemplate;
			side = null;
			if (FactionsAreTemplateDerived)
			{
				baselineFaction = null;
			}
		}

		/// <summary>A spawner overrode the NPC's race before its spawn: its derived standings follow the new race.</summary>
		private void Npc_RaceChanged(NPC npc)
		{
			if (FactionsAreTemplateDerived)
			{
				InitializeTemplateFactions();
			}
		}

		/// <summary>
		/// True while this character's standings are all DERIVED (an ordinary NPC): it has earned nothing, so every standing
		/// is its own faction's relation and nothing about them is stored or sent.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is the difference between the two kinds of character in the faction system. A player earns standings that
		/// change during play and are persisted per character, so they are authored by the server and must travel. An NPC
		/// never changes faction — <see cref="SetFaction"/> and <see cref="Add"/> refuse to move an NPC's standing on
		/// purpose — so its standings are a pure function of immutable template data that every peer already holds.
		/// </para>
		/// <para>
		/// A pet is the exception: <see cref="CopyFrom"/> installs its owner's standings, which are not derivable from any
		/// template, so copying clears this flag and the rows travel like a player's.
		/// </para>
		/// </remarks>
		public bool FactionsAreTemplateDerived { get; private set; }

		/// <summary>
		/// Makes every standing derived from this character's own faction (an NPC's): no earned rows. Runs on every peer,
		/// from <see cref="InitializeOnce"/> on the server and from <see cref="ReadPayload"/> on a client.
		/// </summary>
		public void InitializeTemplateFactions()
		{
			factions.Clear();
			ClearGroups();
			side = null;
			baselineFaction = null;
			FactionsAreTemplateDerived = true;
		}

		/// <summary>Forgets every group number and any kills still held.</summary>
		private void ClearGroups()
		{
			groupStandings.Clear();
			movedGroups.Clear();
			steppedGroups.Clear();
			killsHeld = false;
			StopAwaitingDungeon();
		}

		/// <summary>
		/// Seeds an NPC's derived roster as soon as the character is assembled, before any network
		/// activity, so the server holds the same table a client will build for itself.
		/// </summary>
		public override void InitializeOnce()
		{
			base.InitializeOnce();

			if (Character is NPC npc)
			{
				npc.RaceChanged -= Npc_RaceChanged;
				npc.RaceChanged += Npc_RaceChanged;
				InitializeTemplateFactions();
			}
		}

#if UNITY_SERVER
		/// <summary>
		/// Marks the roster dirty so any genuine pre-spawn mutation is still flushed.
		/// </summary>
		/// <remarks>
		/// No tick subscription is taken here. <see cref="MarkAllFactionsDirty"/> takes one if it
		/// actually marks anything, and in the ordinary case it marks nothing that survives the
		/// first flush: the values were written into the spawn payload moments later and
		/// <see cref="WritePayload"/> records them as sent. See <see cref="flushTickSubscribed"/>.
		/// </remarks>
		public override void OnStartServer()
		{
			base.OnStartServer();
			MarkAllFactionsDirty();
			AwaitDungeon();
		}

		/// <summary>
		/// Unsubscribes from network tick updates.
		/// </summary>
		public override void OnStopServer()
		{
			base.OnStopServer();

			UnsubscribeFromFlushTick();
			StopAwaitingDungeon();
		}

		/// <summary>
		/// Takes the flush tick subscription if it is not already held.
		/// </summary>
		private void SubscribeToFlushTick()
		{
			if (flushTickSubscribed)
			{
				return;
			}

			/* Through the null-safe NetworkObject accessor: TimeManager dereferences
			 * _networkObjectCache, which is null on a controller that has never been spawned — a
			 * pooled instance before its first spawn, or a test. */
			if (NetworkObject == null || TimeManager == null)
			{
				return;
			}

			TimeManager.OnTick += TimeManager_OnTick;
			flushTickSubscribed = true;
		}

		/// <summary>
		/// Drops the flush tick subscription if it is held. Idempotent.
		/// </summary>
		private void UnsubscribeFromFlushTick()
		{
			if (!flushTickSubscribed)
			{
				return;
			}

			flushTickSubscribed = false;

			if (NetworkObject != null && TimeManager != null)
			{
				TimeManager.OnTick -= TimeManager_OnTick;
			}
		}

		/// <summary>
		/// Called on network tick to flush dirty faction updates, then hands the subscription back
		/// once there is nothing left to flush.
		/// </summary>
		private void TimeManager_OnTick()
		{
			if (killsHeld && !IsInFight)
			{
				SettleKills();
			}
			FlushDirtyFactionUpdates();

			/* Only when the set is genuinely empty. FlushDirtyFactionUpdates leaves it populated
			 * when it bails out on not being spawned yet, and dropping the subscription there would
			 * strand those entries until the next mutation. */
			if (dirtyFactionTemplateIDs.Count == 0 && !killsHeld)
			{
				UnsubscribeFromFlushTick();
			}
		}

		/// <summary>
		/// Marks all known faction entries as dirty for next flush.
		/// </summary>
		private void MarkAllFactionsDirty()
		{
			/* A derived roster is never sent: every peer builds it from the same template. Marking
			 * it dirty here would push the whole table to the owner and to every observer, reliably,
			 * on the first tick after each NPC spawns. */
			if (FactionsAreTemplateDerived)
			{
				return;
			}

			foreach (Faction faction in Factions.Values)
			{
				if (faction?.Template != null)
				{
					dirtyFactionTemplateIDs.Add(faction.Template.ID);
				}
			}

			if (dirtyFactionTemplateIDs.Count > 0)
			{
				SubscribeToFlushTick();
			}
		}

		/// <summary>
		/// Marks a faction template ID as dirty for the next server flush.
		/// </summary>
		private void MarkFactionDirty(int templateID)
		{
			if (FactionsAreTemplateDerived)
			{
				return;
			}

			// Not "greater than zero": an ID is a hash over the whole signed range, and half the factions' are negative.
			if (templateID != 0)
			{
				dirtyFactionTemplateIDs.Add(templateID);
				SubscribeToFlushTick();
			}
		}

		/// <summary>
		/// Flushes dirty faction state to the owner and to observers, on the two different terms the
		/// two audiences actually consume.
		/// </summary>
		/// <remarks>
		/// The owner is sent the EXACT value whenever the exact value moved; observers are sent the
		/// SIGN, and only when the sign crossed. The two therefore have their own baselines — a kill
		/// that nudges a standing from 4000 to 4100 is an owner message and no observer message at
		/// all. See <see cref="SendObserverFactionUpdates"/>.
		/// </remarks>
		private void FlushDirtyFactionUpdates()
		{
			if (!IsServerStarted || !IsSpawned || dirtyFactionTemplateIDs.Count == 0)
			{
				return;
			}

			List<FactionUpdateBroadcast> ownerUpdates = null;
			List<FactionUpdateBroadcast> observerUpdates = null;

			foreach (int templateID in dirtyFactionTemplateIDs)
			{
				if (!factions.TryGetValue(templateID, out Faction faction) || faction?.Template == null)
				{
					continue;
				}

				int current = faction.Value;

				// The owner's channel: full precision, on any movement.
				if (!lastSentFactionValues.TryGetValue(templateID, out int lastValue) || lastValue != current)
				{
					ownerUpdates ??= new List<FactionUpdateBroadcast>(dirtyFactionTemplateIDs.Count);
					ownerUpdates.Add(new FactionUpdateBroadcast()
					{
						TemplateID = templateID,
						NewValue = current,
					});

					lastSentFactionValues[templateID] = current;
				}

				/* The observers' channel: the sign, on a crossing. An observer that was never sent this row holds the
				 * baseline's sign (it works that out itself), so a row is news only when its sign differs from that. */
				int sign = StandingSign(current);
				int previousSign = lastSentObserverSigns.TryGetValue(templateID, out int lastSign)
					? lastSign
					: StandingSign(FactionRelations.BaselineStanding(BaselineFaction, faction.Template));
				if (previousSign != sign)
				{
					observerUpdates ??= new List<FactionUpdateBroadcast>(dirtyFactionTemplateIDs.Count);
					observerUpdates.Add(new FactionUpdateBroadcast()
					{
						TemplateID = templateID,
						// A SIGN, not a standing. See SendObserverFactionUpdates.
						NewValue = sign,
					});

					lastSentObserverSigns[templateID] = sign;
				}
			}

			dirtyFactionTemplateIDs.Clear();

			SendOwnerFactionUpdates(ownerUpdates);
			SendObserverFactionUpdates(observerUpdates);
		}

		/// <summary>
		/// Sends faction updates to owner connection.
		/// </summary>
		private void SendOwnerFactionUpdates(List<FactionUpdateBroadcast> updates)
		{
			if (updates == null || updates.Count == 0)
			{
				return;
			}

			if (updates.Count == 1)
			{
				BroadcastToOwnerOnly(Character, updates[0], Channel.Reliable);
			}
			else
			{
				BroadcastToOwnerOnly(Character, new FactionUpdateMultipleBroadcast()
				{
					Factions = updates.ToArray(),
				}, Channel.Reliable);
			}
		}

		/// <summary>
		/// Sends observers the sign transitions of this character's standings.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>A sign, not a value.</b> <c>NewValue</c> on this channel carries -1, 0 or +1 — the
		/// three-state standing and nothing more. That is the whole of what an observer consumes: the
		/// only observer-side reader of a peer's factions is <see cref="GetAllianceLevel"/>, which
		/// walks the VIEWER's own hostile set and asks whether the peer's standing with that faction
		/// is greater than zero. <c>UITKFactions</c> renders only the local character's rows, and
		/// refuses any other character's by identity.
		/// </para>
		/// <para>
		/// <b>Why that matters.</b> Every mob kill credits standing (<c>CharacterDamageController</c>
		/// → <c>AdjustFaction</c>), so the exact integer used to go out reliably to every observer on
		/// every reputation tick to be reduced to a boolean on arrival — and it handed a
		/// packet-inspecting client a peer's precise progression. Sending the sign means a message
		/// goes out only when a standing actually crosses zero, which is when the relationship it
		/// describes changes. Full precision stays on the owner-only
		/// <c>FactionUpdate</c>/<c>FactionUpdateMultipleBroadcast</c>.
		/// </para>
		/// <para>
		/// One serialisation for the whole set: the private per-connection loop this replaced wrote
		/// the struct again for every recipient, where <c>ServerManager.Broadcast(HashSet, ...)</c>
		/// writes it once and reuses the <c>ArraySegment</c>. <see cref="ObserverBroadcastScope"/>
		/// also owns the defensive copy that makes FishNet's set-mutating <c>BroadcastExcept</c> safe
		/// against <c>NetworkObject.Observers</c>.
		/// </para>
		/// </remarks>
		private void SendObserverFactionUpdates(List<FactionUpdateBroadcast> updates)
		{
			if (Character == null || updates == null || updates.Count == 0)
			{
				return;
			}

			CharacterObserverFactionUpdateBroadcast observerBroadcast = new CharacterObserverFactionUpdateBroadcast()
			{
				CharacterID = Character.ID,
				Factions = updates.ToArray(),
			};
			ObserverBroadcastScope.BroadcastToObserversExceptOwner(NetworkObject, observerBroadcast, Channel.Reliable);
		}

		/// <summary>
		/// Broadcasts payload to owner only.
		/// </summary>
		private static void BroadcastToOwnerOnly<T>(ICharacter character, T broadcast, Channel channel)
			where T : struct, IBroadcast
		{
			if (character == null)
			{
				return;
			}

			NetworkConnection owner = character.Owner;
			if (owner != null && owner.IsActive)
			{
				owner.Broadcast(broadcast, true, channel);
			}
		}
#endif

#if !UNITY_SERVER
		/// <summary>
		/// Called when the character is started on the client. Registers broadcast listeners for faction updates.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!IsOwner)
			{
				enabled = false;
				return;
			}

			ClientManager.RegisterBroadcast<FactionUpdateBroadcast>(OnClientFactionUpdateBroadcastReceived);
			ClientManager.RegisterBroadcast<FactionUpdateMultipleBroadcast>(OnClientFactionUpdateMultipleBroadcastReceived);
			ClientManager.RegisterBroadcast<FactionGroupStandingsBroadcast>(OnClientFactionGroupStandingsReceived);
			ClientManager.RegisterBroadcast<CharacterObserverFactionGroupBroadcast>(OnClientObserverFactionGroupsReceived);
			ClientManager.RegisterBroadcast<CharacterObserverFactionUpdateBroadcast>(OnClientCharacterObserverFactionUpdateBroadcastReceived);
			ClientManager.RegisterBroadcast<FactionAggressionStateBroadcast>(OnClientAggressionStateReceived);
			ClientManager.RegisterBroadcast<FactionAggressionLockBroadcast>(OnClientAggressionLockReceived);
		}

		/// <summary>
		/// Called when the character is stopped on the client. Unregisters faction update listeners.
		/// </summary>
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (IsOwner)
			{
				ClientManager.UnregisterBroadcast<FactionUpdateBroadcast>(OnClientFactionUpdateBroadcastReceived);
				ClientManager.UnregisterBroadcast<FactionUpdateMultipleBroadcast>(OnClientFactionUpdateMultipleBroadcastReceived);
				ClientManager.UnregisterBroadcast<FactionGroupStandingsBroadcast>(OnClientFactionGroupStandingsReceived);
				ClientManager.UnregisterBroadcast<CharacterObserverFactionGroupBroadcast>(OnClientObserverFactionGroupsReceived);
				ClientManager.UnregisterBroadcast<CharacterObserverFactionUpdateBroadcast>(OnClientCharacterObserverFactionUpdateBroadcastReceived);
				ClientManager.UnregisterBroadcast<FactionAggressionStateBroadcast>(OnClientAggressionStateReceived);
				ClientManager.UnregisterBroadcast<FactionAggressionLockBroadcast>(OnClientAggressionLockReceived);
			}
		}

		/// <summary>
		/// Resolves a target faction controller from the client character cache.
		/// </summary>
		private static bool TryGetCachedFactionController(long characterID, out IFactionController factionController)
		{
			factionController = null;
			if (characterID <= 0)
			{
				return false;
			}

			if (!BaseCharacter.ClientCharacters.TryGetValue(characterID, out ICharacter character) ||
				character == null)
			{
				return false;
			}

			return character.TryGet(out factionController);
		}

		/// <summary>
		/// Server sent an faction update broadcast.
		/// </summary>
		private void OnClientFactionUpdateBroadcastReceived(FactionUpdateBroadcast msg, Channel channel)
		{
			ReportChanges(new[] { msg }, null);
		}

		/// <summary>Installs one faction's number from a message.</summary>
		private void ApplyOwnerUpdate(FactionUpdateBroadcast msg)
		{
			FactionTemplate template = FactionTemplate.Get<FactionTemplate>(msg.TemplateID);
			if (template != null)
			{
				// The row as the server keeps it, without the group's number, which travels on its own.
				SetRow(template.ID, msg.NewValue);
			}
			else
			{
				Log.Debug("FactionController", $"Faction Template not found while Updating: {msg.TemplateID}");
			}
		}

		/// <summary>
		/// Server sent a multiple faction update broadcast.
		/// </summary>
		private void OnClientFactionUpdateMultipleBroadcastReceived(FactionUpdateMultipleBroadcast msg, Channel channel)
		{
			ReportChanges(msg.Factions, null);
		}

		/// <summary>Client (owner): this character's name with whole groups moved.</summary>
		private void OnClientFactionGroupStandingsReceived(FactionGroupStandingsBroadcast msg, Channel channel)
		{
			ReportChanges(null, msg.Groups);
		}

		/// <summary>
		/// Client (owner): installs the numbers of one message and raises <see cref="IFactionStandings.OnStandingsReported"/>
		/// with the difference they made.
		/// </summary>
		private void ReportChanges(FactionUpdateBroadcast[] rows, FactionGroupUpdate[] groups)
		{
			StandingsReport report = ApplyAndReport(rows, groups, out bool shifted);
			if (shifted)
			{
				IFactionStandings.OnStandingsShifted?.Invoke(Character);
			}
			if (!report.IsEmpty)
			{
				IFactionStandings.OnStandingsReported?.Invoke(Character, report);
			}
		}

		/// <summary>Installs numbers sent to the owner and works out what they changed: the standings before against after.</summary>
		/// <param name="rows">Single factions' numbers; may be null.</param>
		/// <param name="groups">Whole groups' numbers; may be null.</param>
		/// <param name="shifted">Whether a group's number was installed.</param>
		public StandingsReport ApplyAndReport(FactionUpdateBroadcast[] rows, FactionGroupUpdate[] groups, out bool shifted)
		{
			FactionRelations.Snapshot table = FactionRelations.Current();
			IReadOnlyList<FactionTemplate> all = table.All;
			var before = new int[all.Count];
			for (int i = 0; i < before.Length; i++)
			{
				before[i] = GetStanding(all[i]);
			}
			var groupBefore = new int[table.Groups.Length];
			for (int i = 0; i < groupBefore.Length; i++)
			{
				groupBefore[i] = groupStandings.TryGetValue(table.Groups[i].ID, out FactionGroupStanding held) ? held.Value : 0;
			}

			for (int i = 0; rows != null && i < rows.Length; i++)
			{
				ApplyOwnerUpdate(rows[i]);
			}
			shifted = ApplyGroupUpdates(groups, exact: true);

			var report = new StandingsReport();
			for (int i = 0; i < groupBefore.Length; i++)
			{
				int change = (groupStandings.TryGetValue(table.Groups[i].ID, out FactionGroupStanding held) ? held.Value : 0) - groupBefore[i];
				if (change != 0)
				{
					report.Shifts.Add(new StandingShift(table.Groups[i].Name, change));
				}
			}
			for (int i = 0; i < before.Length; i++)
			{
				int now = GetStanding(all[i]);
				if (now == before[i])
				{
					continue;
				}
				// A faction is named on its own only when the message did: its group says the rest.
				if (rows != null && System.Array.Exists(rows, row => row.TemplateID == all[i].ID))
				{
					report.Shifts.Add(new StandingShift(all[i].Name, now - before[i]));
				}
				FactionAllianceLevel level = FactionRelations.LevelForScore(now);
				if (level != FactionRelations.LevelForScore(before[i]))
				{
					report.Crossings.Add(new StandingCrossing(all[i], level));
				}
			}
			report.Sort();
			return report;
		}

		/// <summary>Client: another character's coarse group numbers changed.</summary>
		private static void OnClientObserverFactionGroupsReceived(CharacterObserverFactionGroupBroadcast msg, Channel channel)
		{
			if (TryGetCachedFactionController(msg.CharacterID, out IFactionController controller) && controller is FactionController faction)
			{
				faction.ApplyGroupUpdates(msg.Groups, exact: false);
			}
		}

		/// <summary>
		/// Server sent observer-targeted faction updates for a specific character.
		/// </summary>
		private void OnClientCharacterObserverFactionUpdateBroadcastReceived(CharacterObserverFactionUpdateBroadcast msg, Channel channel)
		{
			if (!TryGetCachedFactionController(msg.CharacterID, out IFactionController factionController) ||
				msg.Factions == null)
			{
				return;
			}

			foreach (FactionUpdateBroadcast subMsg in msg.Factions)
			{
				/* NewValue on the OBSERVER channel is a SIGN, not a standing — see
				 * SendObserverFactionUpdates. Passed through StandingSign rather than trusted: it is
				 * idempotent on a well-formed message and normalises a malformed one, so this peer
				 * can never end up holding a number that reads as somebody's real reputation. */
				factionController.SetFaction(subMsg.TemplateID, ObserverStandIn(System.Math.Sign(subMsg.NewValue)), true);
			}
		}
#endif

		/// <summary>
		/// Resets the faction state for this character, clearing all standing data.
		/// </summary>
		/// <param name="asServer">Whether the reset is being performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			Factions.Clear();
			ClearGroups();
			side = null;
			FactionsAreTemplateDerived = false;
			allegiance = null;
			baselineFaction = null;

			lastAggressiveHarm = float.NegativeInfinity;
			provocation = default;
			aggressionLockedUntilTick = 0u;
			aggressionEnabled = false;

#if UNITY_SERVER
			/* The subscription first: it is keyed off the dirty set, and clearing the set without
			 * dropping it would leave a pooled instance ticking a flush that can never do anything. */
			UnsubscribeFromFlushTick();

			dirtyFactionTemplateIDs.Clear();
			lastSentFactionValues.Clear();
			lastSentObserverSigns.Clear();
#endif
		}

		/// <summary>
		/// Reads the faction state from the network payload and applies each faction standing.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="reader">The network reader to read from.</param>
		/// <summary>
		/// Width of the byte count that frames this behaviour's spawn payload.
		/// </summary>
		private const int FACTION_PAYLOAD_LENGTH_BYTES = 4;

		/// <summary>
		/// Upper bound on factions accepted from a spawn payload. Far above any realistic
		/// faction roster; exists so a corrupt count cannot drive an unbounded read loop.
		/// </summary>
		private const int MAX_PAYLOAD_FACTIONS = 4096;

		/// <summary>First byte: a framed block follows (a player, a pet: standings of its own).</summary>
		private const byte FACTION_PAYLOAD_FRAMED = 0;

		/// <summary>First byte: an NPC that fights for its race. Nothing follows.</summary>
		private const byte FACTION_PAYLOAD_RACE_ONLY = 1;

		/// <summary>First byte: an NPC sworn to a non-race faction. The faction's ID follows.</summary>
		private const byte FACTION_PAYLOAD_SWORN = 2;

		/// <summary>Non-derived roster shape: exact standings. Written for the owner only.</summary>
		private const byte FACTION_PAYLOAD_SHAPE_VALUES = 0;

		/// <summary>Non-derived roster shape: one sign byte per entry. Written for everyone else.</summary>
		private const byte FACTION_PAYLOAD_SHAPE_SIGNS = 1;

		/// <summary>
		/// The three-state standing an observer acts on: +1 allied, 0 neutral, -1 hostile. Neutral is the band
		/// <see cref="FactionTemplate.NeutralBand"/> either side of zero, not zero alone.
		/// </summary>
		/// <remarks>
		/// The whole of what a non-owner consumes: two players are judged by which band each of their standings is in
		/// (<see cref="FactionSide"/>), so a copy holding nothing but the sign answers every observer-side
		/// question identically to one holding the real integer.
		/// </remarks>
		/// <param name="value">A standing.</param>
		/// <returns>-1, 0 or +1.</returns>
		public static int StandingSign(int value)
		{
			return value > FactionTemplate.NeutralBand ? 1 : (value < -FactionTemplate.NeutralBand ? -1 : 0);
		}

		/// <summary>
		/// The <see cref="FactionAllianceLevel"/> a standing expresses: above <see cref="FactionTemplate.NeutralBand"/> is
		/// <see cref="FactionAllianceLevel.Ally"/>, within the band either side of zero is <see cref="FactionAllianceLevel.Neutral"/>,
		/// below it is <see cref="FactionAllianceLevel.Enemy"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Spelled out rather than folded through <see cref="StandingSign"/>: that returns
		/// +1 for allied, so <c>StandingSign(value) + 1</c> is the INVERSE mapping — it would name
		/// every ally an enemy, and the enum's own numeric order (<c>Ally</c>, <c>Neutral</c>,
		/// <c>Enemy</c>) is the display order a caller can index an array by.
		/// </para>
		/// <para>
		/// Pure and static so a UI panel can group by it without a live controller.
		/// </para>
		/// </remarks>
		/// <param name="standing">A standing value.</param>
		/// <returns>The alliance level that standing expresses.</returns>
		public static FactionAllianceLevel GetAllianceLevelForStanding(int standing)
		{
			if (standing > FactionTemplate.NeutralBand)
			{
				return FactionAllianceLevel.Ally;
			}
			if (standing < -FactionTemplate.NeutralBand)
			{
				return FactionAllianceLevel.Enemy;
			}
			return FactionAllianceLevel.Neutral;
		}

		/// <summary>
		/// Encodes a standing's sign as the single unsigned byte the observer payload carries:
		/// 0 hostile, 1 neutral, 2 allied.
		/// </summary>
		/// <param name="value">A standing.</param>
		public static byte EncodeStandingSign(int value)
		{
			return (byte)(StandingSign(value) + 1);
		}

		/// <summary>
		/// Decodes an observer sign byte back to a stand-in standing of -1, 0 or +1.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Truth table: 0 → -1, 1 → 0, 2 → +1, anything else → 0.
		/// </para>
		/// <para>
		/// An out-of-range byte reads as NEUTRAL deliberately. The permissive-looking answer is the
		/// hostile one — <see cref="GetAllianceLevel"/> turns "allied with my enemy" into
		/// <c>Enemy</c> — and an unknown relationship must not flash a red marker on a stranger, the
		/// same rule <c>MapRelationshipTracker</c> documents for a character whose faction state has
		/// not arrived.
		/// </para>
		/// <para>
		/// The installed value is ±1 rather than ±<see cref="FactionTemplate.Maximum"/> on purpose: an
		/// observer holds a SIGN, and a number that looks like a real standing would invite somebody
		/// to read one out of it.
		/// </para>
		/// </remarks>
		/// <param name="encoded">The byte from the wire.</param>
		public static int DecodeStandingSign(byte encoded)
		{
			switch (encoded)
			{
				case 0: return -1;
				case 2: return 1;
				default: return 0;
			}
		}

		/// <summary>
		/// The standing an observer installs for a sign: just past the neutral band on the sign's side, zero for neutral.
		/// </summary>
		/// <remarks>
		/// An observer holds a sign, never the real number. It used to install the sign itself (±1), which read correctly
		/// while neutral was exactly zero; with the neutral band (<see cref="FactionTemplate.NeutralBand"/>) ±1 is neutral,
		/// so every observed ally and enemy would have read as neutral. The edge of the band is the smallest value that
		/// still files into the right table, and is plainly not anyone's real reputation.
		/// </remarks>
		/// <param name="sign">-1, 0 or +1 (anything else is clamped to its sign).</param>
		public static int ObserverStandIn(int sign)
		{
			return sign > 0 ? FactionTemplate.NeutralBand + 1 : (sign < 0 ? -(FactionTemplate.NeutralBand + 1) : 0);
		}

		/// <summary>
		/// Whether observers have to be told about a standing that has moved to
		/// <paramref name="currentValue"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Truth table:
		/// <list type="bullet">
		/// <item><description>never sent → true (observers hold nothing for this faction)</description></item>
		/// <item><description>sent, sign unchanged → false (a reputation tick inside one band)</description></item>
		/// <item><description>sent, sign crossed → true</description></item>
		/// </list>
		/// </para>
		/// <para>
		/// Pure so the rule can be tested without a NetworkManager. See
		/// <see cref="SendObserverFactionUpdates"/> for why the sign is the whole message.
		/// </para>
		/// </remarks>
		/// <param name="previouslySent">True when observers have already been given a sign for this faction.</param>
		/// <param name="previousSign">The sign they were given; meaningless when <paramref name="previouslySent"/> is false.</param>
		/// <param name="currentValue">The standing now.</param>
		public static bool ObserverNeedsSignUpdate(bool previouslySent, int previousSign, int currentValue)
		{
			return !previouslySent || previousSign != StandingSign(currentValue);
		}

		public override void ReadPayload(NetworkConnection conn, Reader reader)
		{
			Factions.Clear();
			ClearGroups();
			side = null;

			/* An ordinary NPC is one byte: it fights for its race, its standings never change, and this peer works all of
			 * it out from the race. See WritePayload. */
			byte kind = reader.ReadUInt8Unpacked();
			if (kind == FACTION_PAYLOAD_RACE_ONLY || kind == FACTION_PAYLOAD_SWORN)
			{
				int swornTo = kind == FACTION_PAYLOAD_SWORN ? reader.ReadInt32Unpacked() : 0;
				allegiance = swornTo != 0 ? FactionTemplate.Get<FactionTemplate>(swornTo) : null;
				aggressionEnabled = false;
				aggressionLockedUntilTick = 0u;
				InitializeTemplateFactions();
				IFactionStandings.OnStandingsReloaded?.Invoke(Character);
				return;
			}

			/* Where this behaviour's data ends. FishNet packs every NetworkBehaviour's spawn
			 * payload into one buffer with no per-behaviour framing, so an abort here would leave
			 * every behaviour after this one reading from the wrong offset — on an NPC prefab this
			 * controller is read immediately before NPC.ReadPayload, which carries the scene-object
			 * ID a client later names to loot the corpse. The length is validated against what the
			 * reader holds first; Reader.Position is a plain field with no bounds check. */
			uint declaredLength = reader.ReadUInt32Unpacked();
			int remainingBytes = reader.Remaining;
			if (declaredLength > (uint)remainingBytes)
			{
				Log.Error("FactionController",
					$"ReadPayload: framed length {declaredLength} exceeds the {remainingBytes} bytes remaining in " +
					"the spawn payload. The stream cannot be resynchronised; discarding the remainder.");
				reader.Position += remainingBytes;
				return;
			}
			int factionBlockLength = (int)declaredLength;
			int factionBlockEnd = reader.Position + factionBlockLength;

			/* The allegiance (4), the aggression toggle (1) and lock end (4), and the derived flag (1) are read
			 * unconditionally; a frame shorter than that would read them from the next behaviour's bytes. Exactly ten: a
			 * DERIVED roster — every ordinary NPC in the world — writes nothing after the flag. */
			if (factionBlockLength < 10)
			{
				Log.Error("FactionController",
					$"ReadPayload: framed block of {factionBlockLength} bytes is too short to hold a faction payload. Skipping the block.");
				reader.Position = factionBlockEnd;
				return;
			}

			/* The allegiance: a spawner may swear an NPC to a non-race faction (NPCSpawnableSettings.Allegiance), which
			 * lives on the server only, so it is the one fact about an NPC's side that has to travel. The race travels in
			 * the NPC's own block. An unknown ID reads as none. */
			int allegianceID = reader.ReadInt32Unpacked();
			allegiance = allegianceID != 0 ? FactionTemplate.Get<FactionTemplate>(allegianceID) : null;

			// The aggression toggle and (owner only, else 0) the lock end. No event: nothing has drawn this character yet.
			aggressionEnabled = reader.ReadBoolean();
			aggressionLockedUntilTick = reader.ReadUInt32Unpacked();

			bool derivedRoster = reader.ReadBoolean();
			if (derivedRoster)
			{
				/* Nothing else is on the wire: every standing is the NPC's own faction's relation, worked out from data
				 * this peer already holds. See FactionsAreTemplateDerived. */
				InitializeTemplateFactions();
			}
			else
			{
				FactionsAreTemplateDerived = false;

				/* Baseline faction (4), shape byte (1) and two counts (one byte each at least) come next. A character that has
				 * earned nothing writes exactly those seven bytes. Bounded against the end of the frame rather than assumed,
				 * for the same reason the prefix above is. */
				if (reader.Position + 7 > factionBlockEnd)
				{
					Log.Error("FactionController",
						$"ReadPayload: framed block of {factionBlockLength} bytes has no room for an owned roster's " +
						"baseline, shape and count. Skipping the block.");
					reader.Position = factionBlockEnd;
					return;
				}

				/* Whose relations the unearned standings are: the player's race faction, or (a pet) its owner's. */
				int baselineID = reader.ReadInt32Unpacked();
				baselineFaction = baselineID != 0 ? FactionTemplate.Get<FactionTemplate>(baselineID) : null;

				/* The shape is on the wire so the reader never has to guess which one it is holding,
				 * the way BuffController's payload does it. See WritePayload for the two shapes. */
				byte rosterShape = reader.ReadUInt8Unpacked();
				if (rosterShape != FACTION_PAYLOAD_SHAPE_VALUES &&
					rosterShape != FACTION_PAYLOAD_SHAPE_SIGNS)
				{
					Log.Error("FactionController",
						$"ReadPayload: unrecognised roster shape {rosterShape}. Skipping the block.");
					reader.Position = factionBlockEnd;
					return;
				}
				bool exactValues = rosterShape == FACTION_PAYLOAD_SHAPE_VALUES;

				int factionCount = reader.ReadInt32();
				if (factionCount > MAX_PAYLOAD_FACTIONS || factionCount < 0)
				{
					Log.Error("FactionController",
						$"ReadPayload: faction count {factionCount} exceeds limit {MAX_PAYLOAD_FACTIONS}. Aborting payload read.");
					reader.Position = factionBlockEnd;
					return;
				}

				for (int i = 0; i < factionCount; ++i)
				{
					int factionID = reader.ReadInt32Unpacked();

					/* The owner is handed its own earned standings; everyone else the sign, installed as a stand-in just
					 * past the neutral band. See WritePayload, DecodeStandingSign and ObserverStandIn. */
					int value = exactValues
						? reader.ReadInt32()
						: ObserverStandIn(DecodeStandingSign(reader.ReadUInt8Unpacked()));

					/* The restore path, not SetFaction: no NPC guard (a pet's copied rows must land) and no events (this runs
					 * for every character that comes into range). */
					ApplyFactionValue(factionID, value);
				}

				/* Then the number with each group: exact for the owner, whole steps for anyone else. */
				int groupCount = reader.ReadUInt8Unpacked();
				FactionRelations.Snapshot table = FactionRelations.Current();
				int groupBytes = exactValues ? 3 : 2;
				for (int i = 0; i < groupCount && reader.Position + groupBytes <= factionBlockEnd; ++i)
				{
					int place = reader.ReadUInt8Unpacked();
					int number = exactValues ? reader.ReadInt16Unpacked() : reader.ReadInt8Unpacked();
					if (place < table.Groups.Length)
					{
						GroupStandingFor(table.Groups[place]).Value = GroupValueFromWire(number, exactValues);
					}
				}
			}

			/* Belt and braces on the success path: the frame absorbs any shape disagreement here
			 * rather than corrupting the behaviour after this one. */
			if (reader.Position != factionBlockEnd)
			{
				Log.Error("FactionController",
					$"ReadPayload consumed {reader.Position - (factionBlockEnd - factionBlockLength)} of " +
					$"{factionBlockLength} framed bytes. Seeking to the end of the block; the faction " +
					"state read above may be incomplete.");
				reader.Position = factionBlockEnd;
			}

			/* The rows above went in without a per-row event (this runs for everyone who comes into range); one event says
			 * the whole set changed, so a window already showing this character re-reads it. */
			IFactionStandings.OnStandingsReloaded?.Invoke(Character);
		}

		/// <summary>
		/// Writes the current faction state to the network payload for synchronization.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="writer">The network writer to write to.</param>
		public override void WritePayload(NetworkConnection conn, Writer writer)
		{
			/* An NPC's standings are fixed: its race's faction, or the one a spawner swore it to. The race is in the NPC's own
			 * block, so an ordinary NPC writes one byte and a sworn one adds the faction's ID. */
			if (FactionsAreTemplateDerived && !aggressionEnabled)
			{
				writer.WriteUInt8Unpacked(allegiance != null ? FACTION_PAYLOAD_SWORN : FACTION_PAYLOAD_RACE_ONLY);
				if (allegiance != null)
				{
					writer.WriteInt32Unpacked(allegiance.ID);
				}
				return;
			}
			writer.WriteUInt8Unpacked(FACTION_PAYLOAD_FRAMED);

			/* Everything below is framed by a byte count so ReadPayload can resynchronise after
			 * rejecting an untrustworthy count. See FACTION_PAYLOAD_LENGTH_BYTES. */
			writer.Skip(FACTION_PAYLOAD_LENGTH_BYTES);
			int factionBlockStart = writer.Position;

			/* The allegiance a spawner may have sworn this NPC to (0 for none). Unpacked: template ids are a deterministic
			 * 32-bit hash spanning the whole range, so the packed form spends five bytes on one. */
			writer.WriteInt32Unpacked(allegiance != null ? allegiance.ID : 0);

			// The aggression toggle (every reader) and the owner's lock end (the owner only): they were SyncVars.
			writer.WriteBoolean(aggressionEnabled);
			writer.WriteUInt32Unpacked(PayloadVisibility.IsOwner(Host, conn) ? aggressionLockedUntilTick : 0u);

			/* Two shapes, chosen by where the standings came from rather than by what the reader is. A derived roster
			 * (every ordinary NPC) is worked out on the far side and costs nothing here; owned standings (a player's
			 * earned rows, a pet's copy of its owner's) are written out — only the earned rows: every other standing is
			 * the baseline faction's relation, which the far side works out itself. */
			bool derivedRoster = FactionsAreTemplateDerived;
			writer.WriteBoolean(derivedRoster);

			if (!derivedRoster)
			{
				FactionTemplate baseline = BaselineFaction;
				writer.WriteInt32Unpacked(baseline != null ? baseline.ID : 0);

				/* Shaped per RECEIVER, and the shape is written so the reader never has to guess. The OWNER gets its exact
				 * standings; EVERYONE ELSE gets one sign byte per entry, because the sign is the whole of what a non-owner
				 * consumes and a peer's precise reputation is not a bystander's business. Safe to vary by connection:
				 * FishNet builds the spawn message per receiving connection. */
				bool ownerShape = PayloadVisibility.IsOwner(Host, conn);
				writer.WriteUInt8Unpacked(ownerShape ? FACTION_PAYLOAD_SHAPE_VALUES : FACTION_PAYLOAD_SHAPE_SIGNS);

				writer.WriteInt32(Factions.Count);
				foreach (KeyValuePair<int, Faction> faction in Factions)
				{
					writer.WriteInt32Unpacked(faction.Key);

					int standing = faction.Value.Value;
					if (ownerShape)
					{
						writer.WriteInt32(standing);
					}
					else
					{
						writer.WriteUInt8Unpacked(EncodeStandingSign(standing));
					}

#if UNITY_SERVER
					/* Record what this receiver now holds, per channel, so the first flush after spawn does not resend the
					 * whole set (see MarkAllFactionsDirty). */
					if (ownerShape)
					{
						lastSentFactionValues[faction.Key] = standing;
					}
					else
					{
						lastSentObserverSigns[faction.Key] = StandingSign(standing);
					}
#endif
				}

				// The numbers in effect: a fight still under way is told when it ends (SettleKills).
				FactionRelations.Snapshot table = FactionRelations.Current();
				int groupCount = 0;
				foreach (FactionGroupStanding standing in groupStandings.Values)
				{
					groupCount += Travels(standing, ownerShape, table) ? 1 : 0;
				}
				writer.WriteUInt8Unpacked((byte)groupCount);
				foreach (FactionGroupStanding standing in groupStandings.Values)
				{
					if (!Travels(standing, ownerShape, table))
					{
						continue;
					}
					writer.WriteUInt8Unpacked((byte)table.GroupPlace(standing.Group));
					if (ownerShape)
					{
						writer.WriteInt16Unpacked((short)standing.Value);
					}
					else
					{
						writer.WriteInt8Unpacked((sbyte)standing.Step);
					}
				}
			}

			writer.InsertUInt32Unpacked((uint)(writer.Position - factionBlockStart),
				factionBlockStart - FACTION_PAYLOAD_LENGTH_BYTES);
		}

		/// <summary>Whether a group's number is anything to the receiver: one at zero is what they assume.</summary>
		private static bool Travels(FactionGroupStanding standing, bool exact, FactionRelations.Snapshot table)
		{
			return (exact ? standing.Value : standing.Step) != 0 && table.GroupPlace(standing.Group) >= 0;
		}

		/// <summary>
		/// Gives this character (a pet) its owner's standings: the owner's earned rows, and the owner's baseline faction for
		/// every other. Replaces whatever it held.
		/// </summary>
		/// <param name="factionController">The source faction controller to copy from.</param>
		public void CopyFrom(IFactionController factionController)
		{
			if (!(factionController is IFactionStandings source))
			{
				return;
			}
			Factions.Clear();
			ClearGroups();
			side = null;

			/* These standings are the owner's, not this character's race's, so nothing can rederive
			 * them — they have to travel in the spawn payload like a player's. */
			FactionsAreTemplateDerived = false;
			baselineFaction = source.BaselineFaction;

			// Keyed by the dictionary key: an entry whose template failed to resolve would NRE on faction.Template.ID.
			foreach (KeyValuePair<int, Faction> faction in source.Factions)
			{
				Factions.Add(faction.Key, faction.Value);
			}
			if (source.GroupStandings != null)
			{
				foreach (KeyValuePair<int, FactionGroupStanding> group in source.GroupStandings)
				{
					groupStandings.Add(group.Key, group.Value);
				}
			}
		}

		/// <summary>
		/// Sets the faction to value.
		/// </summary>
		/// <remarks>
		/// As a change, the standing becomes <paramref name="value"/> whatever the number with the faction's group is: the
		/// row makes up the difference. As a restore (<paramref name="skipEvent"/>), the value is the row itself.
		/// </remarks>
		/// <param name="templateID">The faction template ID to modify.</param>
		/// <param name="value">The new reputation or standing value.</param>
		/// <param name="skipEvent">If true, faction change events will not be invoked.</param>
		public void SetFaction(int templateID, int value, bool skipEvent = false)
		{
			// NPCs don't get faction adjustments. This would make them eventually attack each other.
			if (Character as NPC != null)
			{
				return;
			}

			/* skipEvent doubles as "this is a restore": the load path installs rows the database
			 * already holds and stamps their versions afterwards, and the observer update path on
			 * a client has nothing to persist. Anything else is a change the database has not seen. */
			if (skipEvent)
			{
				ApplyFactionValue(templateID, value);
				return;
			}
			FactionTemplate template = FactionTemplate.Get<FactionTemplate>(templateID);
			SetRow(templateID, value.Clamp(FactionTemplate.Minimum, FactionTemplate.Maximum) - (template != null ? GroupValue(template) : 0));
		}

		/// <summary>Changes a row (the standing before the group's number) and says so: saved, sent, and raised as an event.</summary>
		private void SetRow(int templateID, int value)
		{
			if (Character as NPC != null)
			{
				return;
			}
			Faction faction = ApplyFactionValue(templateID, value);
			if (faction == null)
			{
				return;
			}
			faction.MarkChanged();
			IFactionStandings.OnUpdateFaction?.Invoke(Character, faction);
			Trigger.InvokeAll(onFactionChangeTriggers, new FactionEventData(Character, faction.Template, GetStanding(faction.Template)));
		}

		/// <summary>
		/// Installs a standing without the NPC guard, without events, and without marking anything
		/// dirty. The restore path: the spawn payload, <see cref="CopyFrom"/> and the database load.
		/// </summary>
		/// <param name="templateID">The faction template ID.</param>
		/// <param name="value">The standing to install.</param>
		/// <returns>The faction entry, or null when the template ID is unknown.</returns>
		private Faction ApplyFactionValue(int templateID, int value)
		{
			side = null;
			if (factions.TryGetValue(templateID, out Faction faction))
			{
				faction.Value = value.Clamp(-Faction.RowLimit, Faction.RowLimit);
			}
			else
			{
				faction = new Faction(templateID, value);
				/* Faction resolves its template through the cache in its constructor. A miss is a faction that no longer
				 * exists (a stored row of a retired faction) or a wrong id: keeping it would put a null Template where
				 * everything reads one. Quietly dropped: retired factions' rows are expected after a roster change. */
				if (faction.Template == null)
				{
					Log.Debug("FactionController",
						$"ApplyFactionValue: no FactionTemplate is registered for id {templateID}; the standing was discarded.");
					return null;
				}
				factions.Add(templateID, faction);
			}

#if UNITY_SERVER
			MarkFactionDirty(templateID);
#endif
			return faction;
		}

		/// <summary>
		/// Adds amount to the faction value (from the current standing, earned or derived).
		/// </summary>
		/// <param name="template">The faction template to adjust.</param>
		/// <param name="amount">The amount to add to the faction standing (can be negative).</param>
		public void Add(FactionTemplate template, int amount = 1)
		{
			// NPCs don't get faction adjustments. This would make them eventually attack each other.
			if (Character as NPC != null)
			{
				return;
			}

			if (template == null || amount == 0)
			{
				return;
			}

			// The first change to an unearned standing starts from the derived one.
			int before = factions.TryGetValue(template.ID, out Faction faction)
				? faction.Value
				: FactionRelations.BaselineStanding(BaselineFaction, template);
			// The standing is held to the scale, so the row is held to what is left of it beside the group's number.
			int group = GroupValue(template);
			int from = (before + group).Clamp(FactionTemplate.Minimum, FactionTemplate.Maximum);
			int after = (int)Math.Max(FactionTemplate.Minimum, Math.Min(FactionTemplate.Maximum, (long)from + amount)) - group;
			if (faction != null)
			{
				faction.Value = after;
			}
			else
			{
				factions.Add(template.ID, faction = new Faction(template.ID, after));
				if (faction.Template == null)
				{
					factions.Remove(template.ID);
					return;
				}
			}
			faction.MarkChanged();
			// The side reads bands only, so most kills leave it as it was.
			if (StandingSign(before) != StandingSign(after))
			{
				side = null;
			}

#if UNITY_SERVER
			MarkFactionDirty(template.ID);
#endif

			IFactionStandings.OnUpdateFaction?.Invoke(Character, faction);
			Trigger.InvokeAll(onFactionChangeTriggers, new FactionEventData(Character, template, GetStanding(template)));
		}

		/// <summary>
		/// A kill's effect on standing. It moves groups (<see cref="FactionKinTemplate"/>), never single factions: the killer's
		/// name with the victim's group and every ally of it falls, with every enemy of it rises, each by its share of the
		/// relation (<see cref="FactionRelations.KillShift"/>). Who the killer is makes no difference: an orc who kills an orc
		/// rises with the elves as an elf would. A player killed counts as the side they are on now (<see cref="Side"/>), not
		/// as their race: the orc who went over to the elves costs the killer the elves' goodwill.
		/// </summary>
		/// <remarks>
		/// In a fight the kills are only added up; <see cref="SettleKills"/> puts them into effect when it ends, so nobody
		/// changes sides in the middle of one and any number of kills is one message. In a dungeon they count only for
		/// who is there when the run is completed (<see cref="DungeonKillLedger"/>). Arenas and duels move nothing (<see cref="IsSport"/>).
		/// </remarks>
		/// <param name="defenderFactionController">The defender's faction controller to reference.</param>
		/// <param name="alliedPercentToSubtract">Share of the maximum standing the victim's group loses.</param>
		/// <param name="hostilePercentToAdd">Share of the maximum standing a sworn enemy of it gains.</param>
		public void AdjustFaction(IFactionController defenderFactionController, float alliedPercentToSubtract, float hostilePercentToAdd)
		{
			// NPCs don't get faction adjustments. This would make them eventually attack each other.
			if (Character as NPC != null)
			{
				return;
			}
			if (defenderFactionController == null)
			{
				return;
			}
			// Wildlife stands outside the factions (see ResolveAllianceLevel): hunting a deer of an orc-built prefab is not a blow to the horde.
			if (WildlifeRules.RoleOf(defenderFactionController.Character) != WildlifeRole.None)
			{
				return;
			}
			if (IsSport(Character, defenderFactionController.Character))
			{
				return;
			}
			IFactionStandings defender = defenderFactionController as IFactionStandings;
			// Null for anyone judged by one faction: an NPC, and a pet, which has standings but is not a player.
			FactionSide victimSide = defender != null && defender.HasOwnStandings && defender.Character as NPC == null ? defender.Side : null;
			if (victimSide != null && victimSide.Members.Count == 0)
			{
				// An outcast: no side has lost anyone.
				return;
			}
			FactionTemplate victim = victimSide != null ? victimSide.Members[0]
				: defender != null ? defender.OwnFaction
				: FactionTemplate.InitialFor(defenderFactionController.RaceTemplate);
			if (victim == null)
			{
				return;
			}

			int lose = Mathf.RoundToInt(FactionTemplate.Maximum * alliedPercentToSubtract);
			int gain = Mathf.RoundToInt(FactionTemplate.Maximum * hostilePercentToAdd);
			FactionRelations.Snapshot table = FactionRelations.Current();
			int group = table.GroupPlace(victim.Kin);
			bool inDungeon = TryGetDungeonRun(out SceneHandle dungeon);
			if (group < 0 && (victimSide == null || victimSide.Members.Count == 1))
			{
				// A faction in no group (an unfinished asset): its own standing is all there is to move, and a dungeon's
				// tally, which is by group, has no place for it.
				if (!inDungeon)
				{
					Add(victim, -lose);
				}
				return;
			}
			for (int i = 0; i < table.Groups.Length; ++i)
			{
				int shift = victimSide != null
					? victimSide.KillShift(i, lose, gain)
					: FactionRelations.KillShift(table.GroupAt(group, i), lose, gain);
				if (shift == 0)
				{
					continue;
				}
				if (inDungeon)
				{
					DungeonKillLedger.Add(dungeon, Character.ID, table.Groups[i], shift);
				}
				else
				{
					Hold(table.Groups[i], shift);
				}
			}
			if (inDungeon)
			{
				AwaitDungeon();
				return;
			}
			SettleAfterFight();
		}

		/// <summary>Adds a kill's effect on a group to what waits for the end of the fight, and to what a save writes.</summary>
		private void Hold(FactionKinTemplate group, int shift)
		{
			FactionGroupStanding standing = GroupStandingFor(group);
			int before = standing.Settled;
			standing.Pending += shift;
			// Nothing to save at the end of the scale: a veteran's kills would otherwise write the same rows for ever.
			if (standing.Settled != before)
			{
				standing.MarkChanged();
			}
			killsHeld = true;
		}

		/// <summary>Puts the held kills into effect now, or when the fight under way is over.</summary>
		private void SettleAfterFight()
		{
			if (!IsInFight)
			{
				SettleKills();
				return;
			}
#if UNITY_SERVER
			// Watches for the end of the fight; dropped again once the kills are settled.
			SubscribeToFlushTick();
#endif
		}

		/// <summary>Whether this character is in combat, so that its kills wait.</summary>
		private bool IsInFight => Character != null && Character.IsFlagged(CharacterFlags.IsInCombat);

		/// <summary>Whether this character stands in a dungeon that is not completed yet, and in which scene.</summary>
		private bool TryGetDungeonRun(out SceneHandle sceneHandle)
		{
			GameObject body = Character?.GameObject;
			sceneHandle = body != null ? body.scene.handle : SceneHandle.None;
			return DungeonRunRegistry.IsUnderWay(sceneHandle);
		}

		/// <summary>True while this controller is subscribed to <see cref="DungeonRunRegistry.OnCompleted"/>.</summary>
		private bool awaitsDungeon;

		/// <summary>
		/// Listens for the completion of the dungeon this character stands in, if it stands in one. From the spawn and not
		/// only from the first kill: a player back after losing their connection may have made all of theirs before it.
		/// </summary>
		public void AwaitDungeon()
		{
			if (!awaitsDungeon && Character as NPC == null && TryGetDungeonRun(out _))
			{
				awaitsDungeon = true;
				DungeonRunRegistry.OnCompleted += DungeonRuns_OnCompleted;
			}
		}

		private void StopAwaitingDungeon()
		{
			if (awaitsDungeon)
			{
				awaitsDungeon = false;
				DungeonRunRegistry.OnCompleted -= DungeonRuns_OnCompleted;
			}
		}

		/// <summary>The dungeon is completed and this character is there: its kills count now, or once the last fight in it is over.</summary>
		private void DungeonRuns_OnCompleted(SceneHandle sceneHandle)
		{
			GameObject body = Character?.GameObject;
			if (body == null || body.scene.handle != sceneHandle)
			{
				return;
			}
			StopAwaitingDungeon();
			if (!DungeonKillLedger.TryTake(sceneHandle, Character.ID, out Dictionary<FactionKinTemplate, int> tally))
			{
				return;
			}
			foreach (KeyValuePair<FactionKinTemplate, int> entry in tally)
			{
				Hold(entry.Key, entry.Value);
			}
			SettleAfterFight();
		}

		/// <summary>
		/// Whether a kill between two characters is sport and no faction's business: anything in an arena, and the opponents of
		/// a duel (each side's owner, for a pet). Someone else killing a duellist is a kill like any other.
		/// </summary>
		private static bool IsSport(ICharacter killer, ICharacter victim)
		{
			GameObject where = victim?.GameObject;
			if (where != null && ArenaTeamRegistry.IsArena(where.scene.handle))
			{
				return true;
			}
			// A relation that decides a pair's alliance outright is a match between them; party, guild and faction never do.
			return HarmRule.TryResolveAlliance(killer, victim, out _);
		}

		/// <summary>
		/// Puts the kills of a finished fight, or a completed dungeon, into effect: each group's number moves once, by
		/// everything done to it, and the owner and observers are told once.
		/// </summary>
		public void SettleKills()
		{
			if (!killsHeld)
			{
				return;
			}
			killsHeld = false;
			foreach (FactionGroupStanding standing in groupStandings.Values)
			{
				if (standing.Pending == 0)
				{
					continue;
				}
				// Settled is what the save already counted, so this is no new change to the database.
				int value = standing.Settled;
				standing.Pending = 0;
				MoveGroup(standing, value);
			}
			AnnounceGroups();
		}

		/// <summary>The number kept for a group, made at zero the first time.</summary>
		private FactionGroupStanding GroupStandingFor(FactionKinTemplate group)
		{
			if (!groupStandings.TryGetValue(group.ID, out FactionGroupStanding standing))
			{
				groupStandings.Add(group.ID, standing = new FactionGroupStanding(group));
			}
			return standing;
		}

		/// <summary>Gives a group its new number and notes who has to hear of it; <see cref="AnnounceGroups"/> tells them.</summary>
		private void MoveGroup(FactionGroupStanding standing, int value)
		{
			if (standing.Value == value)
			{
				return;
			}
			int step = standing.Step;
			standing.Value = value;
			movedGroups.Add(standing.Group);
			// Two players are judged by the coarse number alone (FactionSide), as observers hold no other.
			if (standing.Step != step)
			{
				side = null;
				steppedGroups.Add(standing.Group);
			}
		}

		/// <summary>Tells the owner the new numbers and observers the new coarse ones, one message each, and raises the local event.</summary>
		private void AnnounceGroups()
		{
			if (movedGroups.Count == 0)
			{
				return;
			}
#if UNITY_SERVER
			// Before the spawn there is nobody to tell: the spawn payload carries the numbers as they are then.
			if (IsServerStarted && IsSpawned && Character != null)
			{
				BroadcastToOwnerOnly(Character, new FactionGroupStandingsBroadcast { Groups = GroupUpdates(movedGroups, exact: true) }, Channel.Reliable);
				if (steppedGroups.Count > 0)
				{
					ObserverBroadcastScope.BroadcastToObserversExceptOwner(NetworkObject,
						new CharacterObserverFactionGroupBroadcast { CharacterID = Character.ID, Groups = GroupUpdates(steppedGroups, exact: false) }, Channel.Reliable);
				}
			}
#endif
			movedGroups.Clear();
			steppedGroups.Clear();
			IFactionStandings.OnStandingsShifted?.Invoke(Character);
			if (onFactionChangeTriggers != null && onFactionChangeTriggers.Count > 0)
			{
				// Once for the fight, not once per faction: the trigger is told the standing with the character's own people.
				FactionTemplate own = BaselineFaction;
				Trigger.InvokeAll(onFactionChangeTriggers, new FactionEventData(Character, own, GetStanding(own)));
			}
		}

		private FactionGroupUpdate[] GroupUpdates(List<FactionKinTemplate> groups, bool exact)
		{
			FactionRelations.Snapshot table = FactionRelations.Current();
			var updates = new List<FactionGroupUpdate>(groups.Count);
			foreach (FactionKinTemplate group in groups)
			{
				int place = table.GroupPlace(group);
				if (place >= 0 && groupStandings.TryGetValue(group.ID, out FactionGroupStanding standing))
				{
					updates.Add(new FactionGroupUpdate { Place = (byte)place, Value = (short)(exact ? standing.Value : standing.Step) });
				}
			}
			return updates.ToArray();
		}

		/// <summary>Client: installs the numbers a message carries. False when none of them is a group this peer knows.</summary>
		public bool ApplyGroupUpdates(FactionGroupUpdate[] updates, bool exact)
		{
			if (updates == null)
			{
				return false;
			}
			bool any = false;
			FactionRelations.Snapshot table = FactionRelations.Current();
			foreach (FactionGroupUpdate update in updates)
			{
				if (update.Place < table.Groups.Length)
				{
					GroupStandingFor(table.Groups[update.Place]).Value = GroupValueFromWire(update.Value, exact);
					any = true;
				}
			}
			if (any)
			{
				side = null;
			}
			return any;
		}

		/// <summary>A group number from the wire: the owner's exact, an observer's the middle of its step.</summary>
		private static int GroupValueFromWire(int value, bool exact)
		{
			return (exact ? value : value * FactionGroupStanding.StepSize).Clamp(-FactionGroupStanding.Limit, FactionGroupStanding.Limit);
		}

		/// <inheritdoc />
		public void SetGroupStanding(FactionKinTemplate group, int value)
		{
			if (group == null || Character as NPC != null)
			{
				return;
			}
			FactionGroupStanding standing = GroupStandingFor(group);
			value = value.Clamp(-FactionGroupStanding.Limit, FactionGroupStanding.Limit);
			if (standing.Settled == value && standing.Pending == 0)
			{
				return;
			}
			standing.Pending = 0;
			standing.MarkChanged();
			MoveGroup(standing, value);
			AnnounceGroups();
		}

		/// <inheritdoc />
		public FactionGroupStanding RestoreGroupStanding(int groupID, int value)
		{
			if (Character as NPC != null || !FactionRelations.Current().GroupsByID.TryGetValue(groupID, out FactionKinTemplate group))
			{
				return null;
			}
			FactionGroupStanding standing = GroupStandingFor(group);
			standing.Value = value.Clamp(-FactionGroupStanding.Limit, FactionGroupStanding.Limit);
			standing.Pending = 0;
			side = null;
			return standing;
		}

		/// <summary>
		/// Gets the alliance level between this character and another faction controller.
		/// Checks party, guild, aggression, and faction standings to determine the relationship.
		/// </summary>
		/// <param name="otherFactionController">The other faction controller to evaluate against.</param>
		/// <returns>The <see cref="FactionAllianceLevel"/> between the two characters.</returns>
		public FactionAllianceLevel GetAllianceLevel(IFactionController otherFactionController)
		{
			return ResolveAllianceLevel(otherFactionController, includeAggression: true, out _);
		}

		/// <inheritdoc />
		public FactionAllianceLevel GetStandingAllianceLevel(IFactionController otherFactionController)
		{
			return ResolveAllianceLevel(otherFactionController, includeAggression: false, out _);
		}

		/// <summary>The alliance level; <paramref name="includeAggression"/> false leaves out the toggle's widening.
		/// <paramref name="cause"/> is the rule that decided it, named as it decides so the two never disagree.</summary>
		private FactionAllianceLevel ResolveAllianceLevel(IFactionController otherFactionController, bool includeAggression, out AllianceCause cause)
		{
			cause = AllianceCause.None;
			if (otherFactionController == null)
			{
				return FactionAllianceLevel.Neutral;
			}

			/* Arenas first. Inside an arena the side a character is on is the team the match
			 * seated them on, and nothing else: two guildmates on opposite teams are enemies, two
			 * strangers on one team are allies, and nobody is anybody's enemy until the match is
			 * live. Party, guild and faction are the open world's rules and are consulted only
			 * when no arena has a say. */
			if (ArenaTeamRegistry.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel arenaLevel))
			{
				cause = AllianceCause.Arena;
				return arenaLevel;
			}

			/* Then any relation that decides an alliance outright — a duel makes its two sides enemies while it is
			 * fought, partymates or not — so targeting agrees with who the harm rule lets them hit. */
			if (HarmRule.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel relationLevel))
			{
				cause = AllianceCause.Duel;
				return relationLevel;
			}

			/* A pet answers as its owner (HarmRule.Principal), as it does for who may harm whom.
			 * A pet and its owner share no party or guild of their own, so they used to read as
			 * neutral — or as enemies whenever the owner's aggression was on — and an ally-only
			 * heal cast by a pet bounced off the owner it was meant for. Its owner, and its owner's
			 * other pets, are its own side; the party and guild it belongs to are its owner's. */
			ICharacter side = HarmRule.Principal(Character);
			ICharacter otherSide = HarmRule.Principal(otherFactionController.Character);
			if (side != null && ReferenceEquals(side, otherSide))
			{
				cause = AllianceCause.Companion;
				return FactionAllianceLevel.Ally;
			}

			// Same party?
			if (side != null && otherSide != null &&
				side.TryGet(out IPartyController partyController) &&
				otherSide.TryGet(out IPartyController otherPartyController) &&
				partyController.ID != 0 &&
				partyController.ID == otherPartyController.ID)
			{
				cause = AllianceCause.Party;
				return FactionAllianceLevel.Ally;
			}

			// Same guild?
			if (side != null && otherSide != null &&
				side.TryGet(out IGuildController guildController) &&
				otherSide.TryGet(out IGuildController otherGuildController) &&
				guildController.ID != 0 &&
				guildController.ID == otherGuildController.ID)
			{
				cause = AllianceCause.Guild;
				return FactionAllianceLevel.Ally;
			}

			/* Two NPCs that answer to no player (a pet or a hireling answers as its owner, above). Between them the
			 * aggressive flag means less than it does against a player: see AggressionMakesEnemies. */
			bool npcPair = side is NPC && otherSide is NPC;

			// Is aggression toggled on either?
			/* Wildlife stands outside the factions (WildlifeRules decides who it may harm, and its nameplate its look). The
			 * builder cloned the wildlife prefabs from "an orc", race included, so without this a deer took the Orc Horde's
			 * standing: an Enemy to everyone hostile to orcs, out of reach of a cleanse (Dispel must free
			 * wildlife) and a target for guards. Neutral, widened to Enemy only by aggression against a player's side: an
			 * aggressive monster does not hunt deer (it fights back if one strikes it, through the threat path). */
			if (WildlifeRules.RoleOf(Character) != WildlifeRole.None || WildlifeRules.RoleOf(otherFactionController.Character) != WildlifeRole.None)
			{
				cause = AllianceCause.Wildlife;
				return includeAggression && !npcPair && (IsAggressive || otherFactionController.IsAggressive)
					? FactionAllianceLevel.Enemy
					: FactionAllianceLevel.Neutral;
			}

			/* Faction questions are asked of each side's PRINCIPAL (a pet or hireling answers as its owner, as for harm):
			 * the owner's standings are the side's. */
			IFactionStandings mine = StandingsOf(side) ?? this;
			IFactionStandings theirs = StandingsOf(otherSide) ?? otherFactionController as IFactionStandings;

			/* Two NPCs of one side are allies, aggressive or not (a camp's raiders are aggressive so they attack every
			 * player, and "aggressive" made every one of them an enemy of the others too). One side is one faction: the
			 * allegiance if sworn to one, else the race's own. */
			if (npcPair)
			{
				RaceTemplate otherRace = otherFactionController.RaceTemplate;
				if (AreOneNpcSide(mine?.OwnFaction, theirs?.OwnFaction, RaceTemplate, otherRace))
				{
					cause = AllianceCause.SameFaction;
					return FactionAllianceLevel.Ally;
				}
			}

			if (includeAggression && AggressionMakesEnemies(npcPair, IsAggressive, otherFactionController.IsAggressive))
			{
				cause = AllianceCause.AttacksOnSight;
				return FactionAllianceLevel.Enemy;
			}

			if (mine == null || theirs == null)
			{
				return FactionAllianceLevel.Neutral;
			}
			cause = AllianceCause.Standing;
			return StandingsMakeEnemies(mine, theirs) ? FactionAllianceLevel.Enemy : FactionAllianceLevel.Neutral;
		}

		/// <summary>The standings of a side's principal, or null.</summary>
		private static IFactionStandings StandingsOf(ICharacter principal)
		{
			return principal != null && principal.TryGet(out IFactionController controller) ? controller as IFactionStandings : null;
		}

		/// <summary>
		/// Whether two sides' standings make them enemies (<see cref="StandingBetween"/> below the neutral band), asked only
		/// after every relation that decides outright (arena, duel, party, guild, wildlife, one NPC side, aggression).
		/// </summary>
		public static bool StandingsMakeEnemies(IFactionStandings a, IFactionStandings b)
		{
			return StandingBetween(a, b) < -FactionTemplate.NeutralBand;
		}

		/// <summary>How two sides stand, as one standing; 0 when either is missing or has no faction. Symmetric.</summary>
		/// <remarks>
		/// <list type="bullet">
		/// <item><description>Two NPCs (their standings never change): their factions' relation (<see cref="FactionRelations"/>).</description></item>
		/// <item><description>A player and an NPC: the PLAYER's standing with the NPC's faction, whichever side asks. A player
		/// who has earned a faction's goodwill is left alone by its members even when the player's race is their enemy,
		/// and one who has made it an enemy is attacked whatever their race.</description></item>
		/// <item><description>Two players: the factions each stands with NOW (<see cref="FactionSide"/>), not the race either
		/// began as. A player who has turned on their own people is their enemy and can become their enemies' friend.</description></item>
		/// </list>
		/// </remarks>
		public static int StandingBetween(IFactionStandings a, IFactionStandings b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			if (a.HasOwnStandings)
			{
				return b.HasOwnStandings ? FactionSide.Relation(a.Side, b.Side) : a.GetStanding(b.OwnFaction);
			}
			return b.HasOwnStandings ? b.GetStanding(a.OwnFaction) : FactionRelations.Score(a.OwnFaction, b.OwnFaction);
		}

		/// <summary>
		/// Whether two NPCs (neither answering to a player) are one side: of one faction (allegiance, else race's own), or,
		/// when neither has a faction (a race the roster has not reached), of one race. One NPC with a faction and one
		/// without are not one side.
		/// </summary>
		public static bool AreOneNpcSide(FactionTemplate faction, FactionTemplate otherFaction, RaceTemplate race, RaceTemplate otherRace)
		{
			if (faction != null || otherFaction != null)
			{
				return faction == otherFaction;
			}
			return race != null && race == otherRace;
		}

		/// <summary>
		/// Whether the aggressive flag alone makes two characters enemies (the faction tables are asked after it).
		/// </summary>
		/// <remarks>
		/// Against a player's side (a player, or their pet or hireling), either side's aggression does: an aggressive monster
		/// attacks every player on sight. Between two NPCs it does only when exactly one is aggressive: a monster still
		/// goes for townsfolk and guards (the town watch's rescue and invader rules rely on that, and so do guards' blows
		/// landing on it), but two aggressive NPCs of different sides (two camps, a camp and a lair) leave each other alone
		/// unless their factions are hostile.
		/// </remarks>
		/// <param name="npcPair">Both characters are NPCs that answer to no player.</param>
		public static bool AggressionMakesEnemies(bool npcPair, bool aggressive, bool otherAggressive)
		{
			return npcPair ? aggressive != otherAggressive : aggressive || otherAggressive;
		}

		/// <inheritdoc />
		public FactionAllianceLevel GetDisplayedAllianceLevel(IFactionController otherFactionController)
		{
			return ResolveDisplayedAllianceLevel(otherFactionController, out _);
		}

		/// <inheritdoc />
		public AllianceReason GetAllianceReason(IFactionController otherFactionController)
		{
			if (otherFactionController == null || ReferenceEquals(otherFactionController, this))
			{
				return default;
			}
			FactionAllianceLevel level = ResolveDisplayedAllianceLevel(otherFactionController, out AllianceCause cause);
			if (cause != AllianceCause.Standing && cause != AllianceCause.AttacksOnSight)
			{
				return new AllianceReason(level, cause);
			}

			SidesOf(otherFactionController, out IFactionStandings mine, out IFactionStandings theirs);
			int standing = StandingBetween(mine, theirs);
			if (theirs != null && theirs.HasOwnStandings)
			{
				FactionSide theirSide = theirs.Side;
				return theirSide.Home == null && theirSide.Members.Count == 0
					? new AllianceReason(level, AllianceCause.None)
					: new AllianceReason(level, cause == AllianceCause.Standing ? AllianceCause.Side : cause, theirSide.Names, standing);
			}
			if (theirs?.OwnFaction == null)
			{
				return new AllianceReason(level, cause == AllianceCause.Standing ? AllianceCause.None : cause);
			}
			return new AllianceReason(level, cause, theirs.FactionName, standing);
		}

		/// <summary>Whose standings decide between this character and another: each side's principal's (a pet answers as its owner).</summary>
		private void SidesOf(IFactionController other, out IFactionStandings mine, out IFactionStandings theirs)
		{
			mine = StandingsOf(HarmRule.Principal(Character)) ?? this;
			theirs = StandingsOf(HarmRule.Principal(other.Character)) ?? other as IFactionStandings;
		}

		/// <summary>The displayed level (see <see cref="GetDisplayedAllianceLevel"/>) and the rule that decided it.</summary>
		private FactionAllianceLevel ResolveDisplayedAllianceLevel(IFactionController otherFactionController, out AllianceCause cause)
		{
			cause = AllianceCause.None;
			if (otherFactionController == null)
			{
				return FactionAllianceLevel.Neutral;
			}
			// Inside an arena the teams decide, whatever anyone's toggle says (as HarmRule).
			if (ArenaTeamRegistry.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel arenaLevel))
			{
				cause = AllianceCause.Arena;
				return arenaLevel;
			}
			// As are a duel's sides while it is fought (see ResolveAllianceLevel).
			if (HarmRule.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel relationLevel))
			{
				cause = AllianceCause.Duel;
				return relationLevel;
			}
			// A player whose aggression is on may be struck by anyone outside their party and guild (HarmRule), so
			// everyone but those companions sees them as hostile.
			if (IsAggressive || otherFactionController.IsAggressive ||
				(otherFactionController.AggressionEnabled && !ReferenceEquals(otherFactionController, this) &&
				 !HarmRule.AreCompanions(Character, otherFactionController.Character)))
			{
				cause = IsAggressive || otherFactionController.IsAggressive ? AllianceCause.AttacksOnSight : AllianceCause.AggressionOn;
				return FactionAllianceLevel.Enemy;
			}
			FactionAllianceLevel level = ResolveAllianceLevel(otherFactionController, includeAggression: true, out cause);
			/* Goodwill is shown and changes nothing about who may harm or help whom: the rules know companions, enemies and
			 * everyone else (see ResolveAllianceLevel). */
			if (level == FactionAllianceLevel.Neutral && cause == AllianceCause.Standing)
			{
				SidesOf(otherFactionController, out IFactionStandings mine, out IFactionStandings theirs);
				return GetAllianceLevelForStanding(StandingBetween(mine, theirs));
			}
			return level;
		}

		/// <summary>
		/// Gets the color representing the alliance level between this character and another faction controller.
		/// Green for Ally, Sky Blue for Neutral, Red for Enemy or Aggressive.
		/// </summary>
		/// <param name="otherFactionController">The other faction controller to evaluate against.</param>
		/// <returns>A <see cref="Color"/> representing the alliance level.</returns>
		public Color GetAllianceLevelColor(IFactionController otherFactionController)
		{
			/* Inside an arena a seated character is drawn in their team's colour, whichever side the
			 * viewer is on, so both teams read the same colours on nameplates, target frames and
			 * scoreboards. Whether they may be attacked is still the alliance's question, answered
			 * by GetAllianceLevel; this is only what they look like. */
			if (otherFactionController?.Character != null &&
				ArenaTeamRegistry.TryGetTeamColor(otherFactionController.Character, out Color teamColor))
			{
				return teamColor;
			}

			/* The colours follow the player's colour vision (ColorVision): red against green, the game's
			 * own pair, is exactly the pair red-green colour blindness cannot tell apart. */
			FactionAllianceLevel allianceLevel = GetDisplayedAllianceLevel(otherFactionController);

			switch (allianceLevel)
			{
				case FactionAllianceLevel.Ally:
					return ColorVision.Friendly;
				case FactionAllianceLevel.Neutral:
					return ColorVision.Neutral;
				case FactionAllianceLevel.Enemy:
					return ColorVision.Hostile;
				default: return Color.white;
			}
		}
	}
}