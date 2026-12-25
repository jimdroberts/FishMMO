using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Serializers;
using Nucleus.Systems;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using AbilityControllerOwnerComponentFlags = FishMMO.Shared.AbilityControllerOwnerComponent.AbilityControllerOwnerComponentFlags;
using AbilityControllerObserverComponentFlags = FishMMO.Shared.AbilityControllerObserverComponent.AbilityControllerObserverComponentFlags;
using AbilityControllerComponentFlags = FishMMO.Shared.AbilityControllerComponent.AbilityControllerComponentFlags;
using CompressionLevel = Nucleus.Serializers.CompressionLevel;

namespace FishMMO.Shared
{
	/// <summary>
	/// Partial class for AbilityController handling its network state: the members of
	/// <see cref="AbilityControllerComponent"/> the server writes and a client reads, and the in-flight objects a spawn carries.
	/// </summary>
	public partial class AbilityController
	{
		/// <summary>
		/// Reusable buffer for the base abilities one member read learns (<see cref="ReadKnownBaseAbilities"/>).
		/// </summary>
		private readonly List<BaseAbilityTemplate> knownAbilityBuffer = new List<BaseAbilityTemplate>();

		/// <summary>
		/// Reusable buffer for the ability events one member read learns (<see cref="ReadKnownAbilityEvents"/>).
		/// </summary>
		private readonly List<AbilityEvent> knownAbilityEventBuffer = new List<AbilityEvent>();

		/// <summary>
		/// Reusable buffer for the event IDs of one ability being built from the members (<see cref="ReadAbilities"/>).
		/// </summary>
		private readonly List<int> readAbilityEvents = new List<int>();

		/// <summary>
		/// Reusable buffer for the abilities one member read removes, collected before any is removed (<see cref="ReadAbilities"/>).
		/// </summary>
		private readonly List<long> removedAbilityIDs = new List<long>();

		/// <summary>
		/// True once this client has installed the owner's opening RNG state (<see cref="ReadAbilitySeed"/>) in this life;
		/// cleared by <see cref="ResetNetworkState"/>.
		/// </summary>
		private bool hasReadAbilitySeed;

		/* A flag test below is not proof that its member changed: it can fire for a member of another layer. Every read it guards
		 * is a whole restatement when its member did not change, and the observed activation is told from the values this client
		 * last acted out (ReadCast), not from the bits. */

		/// <summary>The member holding the base abilities the owner knows.</summary>
		private const ulong KnownBaseAbilitiesFlags = (ulong)AbilityControllerOwnerComponentFlags.KnownBaseAbilities;

		/// <summary>The member holding the ability events the owner knows.</summary>
		private const ulong KnownAbilityEventsFlags = (ulong)AbilityControllerOwnerComponentFlags.KnownAbilityEvents;

		/// <summary>The members holding the opening state of the owner's deterministic ability RNG.</summary>
		private const ulong AbilitySeedFlags = (ulong)(AbilityControllerOwnerComponentFlags.AbilitySeed |
			AbilityControllerOwnerComponentFlags.CurrentSeed |
			AbilityControllerOwnerComponentFlags.RngS0 |
			AbilityControllerOwnerComponentFlags.RngS1 |
			AbilityControllerOwnerComponentFlags.RngS2 |
			AbilityControllerOwnerComponentFlags.RngS3);

		/// <summary>The members holding the known abilities and their crafted events.</summary>
		private const ulong AbilitiesFlags = (ulong)(AbilityControllerComponentFlags.Abilities |
			AbilityControllerComponentFlags.AbilityEvents);

		/// <summary>The members holding the activation an observer sees running.</summary>
		private const ulong ObservedCastFlags = (ulong)(AbilityControllerObserverComponentFlags.CastReferenceID |
			AbilityControllerObserverComponentFlags.CastIsConsumable |
			AbilityControllerObserverComponentFlags.CastServerTick |
			AbilityControllerObserverComponentFlags.CastStarted);

		/// <summary>The observed activation this client last acted out: its reference, its server tick, and whether it was running.</summary>
		private long observedCastReferenceID = NO_ABILITY;
		private uint observedCastServerTick;
		private bool observedCastStarted;

#if !UNITY_SERVER
		/// <summary>
		/// Reproduces the ability objects the spawn payload said were already in the air.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Here rather than in <see cref="OnStartCharacter"/>, because that hook is OWNER ONLY.</b>
		/// <c>PlayerCharacter.TryInitializeLocalClient</c> returns immediately unless
		/// <c>base.IsOwner</c>, and it is the only thing in the project that fans
		/// <c>OnStartCharacter</c> out over a character's behaviours — so the drain never ran on an
		/// observer at all. The payload block exists precisely for the observer case ("anyone who
		/// came into range a moment later saw an empty sky while the server had a fireball crossing
		/// it"), and the server writes up to
		/// <see cref="MAX_PAYLOAD_IN_FLIGHT_OBJECTS"/> entries to every receiver, so the bytes were
		/// being spent and then dropped on the floor by everyone except the caster itself.
		/// </para>
		/// <para>
		/// <c>OnStartClient</c> is the hook that actually means "a client finished spawning this
		/// character": the character reads its spawn payload (<c>ReadPayload</c>) as it links, before
		/// any start callback runs, so <see cref="KnownAbilities"/> — which
		/// <see cref="MaterializePendingInFlightObjects"/> resolves each entry through, and which
		/// every receiver gets, not just the owner — is populated by the time this runs. It fires
		/// once per client per spawn, for the owner and observers alike, which is exactly the
		/// audience the payload was written for.
		/// </para>
		/// <para>
		/// The drain clears the pending list, so a later <see cref="OnStartCharacter"/> on the owner
		/// finds nothing left to do whichever order the two callbacks happen to run in.
		/// </para>
		/// </remarks>
		public override void OnStartClient()
		{
			base.OnStartClient();

			/* Everyone who read a spawn payload gets the objects that were already in the air,
			 * owner included. A fresh connection has predicted nothing, so it needs the catch-up
			 * exactly as much as an observer does. The part's own link drains them first when the
			 * character's system was already linked (OnSystemLinked); this is for the other order. */
			MaterializePendingInFlightObjects();
		}

		/// <summary>
		/// Called when the character starts. On the owning client, fires <see cref="OnReset"/> and
		/// <see cref="OnAddAbility"/> for all known abilities (already read from <see cref="AbilityControllerComponent"/>).
		/// </summary>
		/// <remarks>
		/// <b>Owner only.</b> <c>PlayerCharacter.TryInitializeLocalClient</c> is the sole caller and
		/// it returns unless <c>base.IsOwner</c>, so nothing an observer needs may live here — see
		/// <see cref="OnStartClient"/>, which is where the in-flight drain moved for that reason.
		/// </remarks>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			/* No ownership branch, because there is no other branch to be in. The `!IsOwner` arm
			 * this used to carry — which disabled the component — could never run: the only caller
			 * refuses a non-owner before it gets here, so the test read as a guard while guarding
			 * nothing. Reading it as one is what put the in-flight drain above on a callback no
			 * observer ever reaches; it is gone so the next reader is not told the same thing. */

			// invoke client reset event
			OnReset?.Invoke();

			foreach (Ability ability in KnownAbilities.Values)
			{
				// update our client with abilities
				OnAddAbility?.Invoke(ability);
			}
		}

		/// <summary>
		/// Reproduces the ability objects that were already in flight when this client started
		/// observing the caster.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Each one is spawned at the pose the server launched it from and then fast-forwarded by
		/// the difference between this client's estimate of the server tick and the tick the
		/// object started on, less the interpolation this client renders its peers behind — the
		/// same arithmetic a live activation broadcast uses, so a streamed object and a witnessed
		/// one end up in the same place.
		/// </para>
		/// <para>
		/// An object whose remaining life has already run out during transit destroys itself
		/// inside <c>FastForward</c> without dispatching its OnDestroy events, which is correct:
		/// it no longer exists on the server and its effects have already played there.
		/// </para>
		/// </remarks>
		private void MaterializePendingInFlightObjects()
		{
			if (pendingInFlightObjects.Count == 0)
			{
				return;
			}

			/* AbilityObject.Spawn throws without the caster's network loop — deterministic
			 * simulation has no meaning without a fixed tick delta. The character's own system can
			 * link after this part's (each is a system of its own), so the objects wait for
			 * OnStartClient rather than being dropped. */
			BaseCharacter host = Host;
			NetworkSystem hostSystem = host != null ? host.NetworkSystem : null;
			CoreManager coreManager = hostSystem != null ? hostSystem.CoreManager : null;
			if (coreManager == null || coreManager.NetworkLoopManager == null)
			{
				return;
			}

			for (int i = 0; i < pendingInFlightObjects.Count; ++i)
			{
				InFlightAbilityObject entry = pendingInFlightObjects[i];

				if (!KnownAbilities.TryGetValue(entry.AbilityID, out Ability ability))
				{
					continue;
				}

				/* A cull/uncull cycle would otherwise DOUBLE this projectile: the earlier despawn
				 * detached the live copy as a visual phantom, and the spawn below is the same cast
				 * again, authoritatively placed. The phantom is unreachable by every later hit or
				 * destroy broadcast, so it is reclaimed quietly here — the container id is the
				 * same pure function of (seed, spawn tick) both sides already derive. */
				AbilityObject.ReclaimDetached(entry.AbilityID,
					AbilityContainerAllocator.ComputeContainerId(entry.Seed, new PredictionTick(entry.SpawnTick)));

				AbilityObject spawned = AbilityObject.Spawn(ability, Character, AbilitySpawner,
					new TargetInfo(null, entry.Position),
					entry.Position, entry.Rotation * Vector3.forward,
					entry.Seed, new PredictionTick(entry.SpawnTick),
					new AbilitySpawnPose(entry.Position, entry.Rotation));

				/* Legs flown before a redirect: lifetime only, never pose — the pose is fully
				 * described by the current leg the fast-forward reproduces. Charged first so an
				 * object with almost nothing left dies inside the catch-up instead of running its
				 * spawn chain and then expiring one tick later.
				 *
				 * The whole CONTAINER, not the returned root — see CatchUpSpawnedContainer. */
				// On the playback clock the leg's age comes from the clock; only the earlier legs' lifetime is charged here.
				bool onPlaybackClock = BeginObservedPlayback(ability, spawned, entry.ServerStartTick, lateJoin: true);
				CatchUpSpawnedContainer(ability, spawned,
					entry.LifeElapsedBeforeStartTicks,
					onPlaybackClock ? 0u : ComputeObserverCatchUpTicks(coreManager, entry.ServerStartTick));
			}

			pendingInFlightObjects.Clear();
		}
#endif

		/// <summary>
		/// Raised on a client as an observed caster's activation starts or ends, from the cast members of its observers' layer
		/// (<see cref="AbilityControllerObserverComponent"/>).
		/// </summary>
		/// <remarks>
		/// <para>
		/// Nucleus applies those members in step with the caster's observed pose, behind the same interpolation, so a cast row
		/// opens as the caster is drawn starting it. Never raised on the owner, which predicted its own cast and draws it from
		/// that; the owner is not sent that layer.
		/// </para>
		/// <para>
		/// An event rather than a direct call because the consumer (<c>ClientCastNameplateDisplay</c>) lives in the client
		/// assembly, which this one cannot reference. Static: one subscriber per client rather than one per character in the
		/// scene.
		/// </para>
		/// </remarks>
		public static event System.Action<CharacterCastBroadcast> OnObservedCast;

		/// <summary>
		/// Raised on a client for an activation that was ALREADY RUNNING when this client was served the caster whole (a spawn,
		/// or the caster coming back into view).
		/// </summary>
		/// <remarks>
		/// <para>
		/// The same <c>CharacterCastBroadcast</c> shape <see cref="OnObservedCast"/> hands on, so the receiver runs one code
		/// path for both, including the catch-up arithmetic that starts the row partway through a cast rather than restarting
		/// it. An event for the reason given on <see cref="OnObservedCast"/>.
		/// </para>
		/// <para>
		/// Static, for the same reason: one subscriber per client rather than one per character in the scene.
		/// </para>
		/// </remarks>
		public static event System.Action<CharacterCastBroadcast> OnObservedActivationCatchUp;

		/// <summary>
		/// Server: writes the opening state of the deterministic ability RNG to the owner's layer
		/// (<see cref="AbilityControllerOwnerComponent"/>), what the owner's spawn payload carried.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The generator's CURRENT state, not just the seed. The server's generator advances once per cast; an owner that
		/// re-derived it from the seed would start at the server's initial current seed, and the first reconcile would report a
		/// mismatch that was never a misprediction.
		/// </para>
		/// <para>
		/// Written once, at the start. The owner installs it on its first whole apply (<see cref="ReadAbilitySeed"/>) and runs
		/// it forward itself from there.
		/// </para>
		/// </remarks>
		public override void OnStartServer()
		{
			base.OnStartServer();

			// Ensure the seed generator exists (shared with ResetState and CreateReconcile).
			EnsureAbilitySeedGenerator();

			AbilityControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			component.AbilitySeed.Value = abilitySeed;
			component.CurrentSeed.Value = currentSeed;
			abilitySeedGenerator.CaptureState(out uint rngS0, out uint rngS1, out uint rngS2, out uint rngS3);
			component.RngS0.Value = rngS0;
			component.RngS1.Value = rngS1;
			component.RngS2.Value = rngS2;
			component.RngS3.Value = rngS3;
		}

		/// <summary>
		/// Subscribes to the component's changes. The server also hands the component its in-flight writer and watches who
		/// starts being streamed the caster; a receiving client installs the state the spawn carried at once: its values arrive
		/// before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			AbilityControllerComponent component = base.Component;
			component.MembersChanged += OnComponentMembersChanged;
			if (base.IsStarted(NetworkRole.Server))
			{
				component.InFlightWriter = WriteInFlightAbilityObjects;
				base.NetworkSystem.InterestChanged += OnInterestChanged;
			}
			else
			{
				ReadMembers(ulong.MaxValue);
			}
		}

		/// <summary>
		/// Unsubscribes from the component's changes and the system's interest moves, takes back the in-flight writer, and drops
		/// any in-flight objects the component still holds for the next character that rents it.
		/// </summary>
		protected override void OnSystemUnlinked()
		{
			AbilityControllerComponent component = base.Component;
			component.MembersChanged -= OnComponentMembersChanged;
			component.InFlightWriter = null;
			component.InFlightAbilityObjects.Clear();
			base.NetworkSystem.InterestChanged -= OnInterestChanged;
		}

		/// <summary>
		/// A client reacts to the ability state arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a
		/// change the server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the
		/// server's own writes are raised as <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			ReadMembers(memberFlags);
		}

		/// <summary>
		/// Client: applies the members <paramref name="memberFlags"/> names, every one of them for <see cref="ulong.MaxValue"/>
		/// (a spawn, or anything else that serves the whole component).
		/// </summary>
		/// <remarks>
		/// In the order each depends on the last: what the owner knows, its RNG, the abilities (which the cast and the in-flight
		/// objects resolve through), the running activation, then the in-flight objects a whole serialization carried.
		/// </remarks>
		/// <param name="memberFlags">The members that changed, one bit per member (<see cref="AbilityControllerComponentFlags"/>).</param>
		private void ReadMembers(ulong memberFlags)
		{
			AbilityControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			bool isFull = memberFlags == ulong.MaxValue;
			/* Asked of this part's own system, which has linked by now, rather than of the character's: the character's system can
			 * link after this part's, and until it does the character answers false on its owner too. */
			bool isOwner = base.IsController(ControllerType.Client);

			if ((memberFlags & KnownBaseAbilitiesFlags) != 0)
			{
				ReadKnownBaseAbilities(component, isFull);
			}
			if ((memberFlags & KnownAbilityEventsFlags) != 0)
			{
				ReadKnownAbilityEvents(component, isFull);
			}
			if (!hasReadAbilitySeed && isOwner && (memberFlags & AbilitySeedFlags) != 0)
			{
				ReadAbilitySeed(component);
			}
			if ((memberFlags & AbilitiesFlags) != 0)
			{
				ReadAbilities(component, isOwner);
			}
			if (!isOwner && (memberFlags & ObservedCastFlags) != 0)
			{
				ReadCast(component, isFull);
			}

			if (isFull)
			{
				// What the whole serialization said was in the air; it replaces anything an earlier one left waiting.
				pendingInFlightObjects.Clear();
				pendingInFlightObjects.AddRange(component.InFlightAbilityObjects);
				component.InFlightAbilityObjects.Clear();
			}
#if !UNITY_SERVER
			if (pendingInFlightObjects.Count > 0)
			{
				MaterializePendingInFlightObjects();
			}
#endif
		}

		/// <summary>
		/// Client: learns the base abilities the owner's layer holds: every one on a whole apply or a restatement (a flagged
		/// member with no changes), otherwise each one added.
		/// </summary>
		/// <param name="component">The component.</param>
		/// <param name="isFull">True when the whole component was applied.</param>
		private void ReadKnownBaseAbilities(AbilityControllerComponent component, bool isFull)
		{
			knownAbilityBuffer.Clear();
			IReadOnlyList<NetworkHashSetChange<int>> changes = component.KnownBaseAbilities.Changes;
			if (isFull || changes.Count == 0)
			{
				foreach (int templateID in component.KnownBaseAbilities)
				{
					BaseAbilityTemplate template = BaseAbilityTemplate.Get<BaseAbilityTemplate>(templateID);
					if (template != null)
					{
						knownAbilityBuffer.Add(template);
					}
				}
			}
			else
			{
				for (int i = 0; i < changes.Count; ++i)
				{
					NetworkHashSetChange<int> change = changes[i];
					if (change.Operation != NetworkHashSetOperation.Add)
					{
						continue;
					}
					BaseAbilityTemplate template = BaseAbilityTemplate.Get<BaseAbilityTemplate>(change.Item);
					if (template != null)
					{
						knownAbilityBuffer.Add(template);
					}
				}
			}
			LearnBaseAbilities(knownAbilityBuffer);
			knownAbilityBuffer.Clear();
		}

		/// <summary>
		/// Client: learns the ability events the owner's layer holds, as <see cref="ReadKnownBaseAbilities"/> learns the base
		/// abilities.
		/// </summary>
		/// <param name="component">The component.</param>
		/// <param name="isFull">True when the whole component was applied.</param>
		private void ReadKnownAbilityEvents(AbilityControllerComponent component, bool isFull)
		{
			knownAbilityEventBuffer.Clear();
			IReadOnlyList<NetworkHashSetChange<int>> changes = component.KnownAbilityEvents.Changes;
			if (isFull || changes.Count == 0)
			{
				foreach (int eventID in component.KnownAbilityEvents)
				{
					AbilityEvent abilityEvent = AbilityEvent.Get<AbilityEvent>(eventID);
					if (abilityEvent != null)
					{
						knownAbilityEventBuffer.Add(abilityEvent);
					}
				}
			}
			else
			{
				for (int i = 0; i < changes.Count; ++i)
				{
					NetworkHashSetChange<int> change = changes[i];
					if (change.Operation != NetworkHashSetOperation.Add)
					{
						continue;
					}
					AbilityEvent abilityEvent = AbilityEvent.Get<AbilityEvent>(change.Item);
					if (abilityEvent != null)
					{
						knownAbilityEventBuffer.Add(abilityEvent);
					}
				}
			}
			LearnAbilityEvents(knownAbilityEventBuffer);
			knownAbilityEventBuffer.Clear();
		}

		/// <summary>
		/// Owner: installs the opening state of the deterministic ability RNG the server wrote (<see cref="OnStartServer"/>).
		/// </summary>
		/// <remarks>
		/// Once per life. From then on the owner runs the generator forward as it predicts, so a later whole apply, which restates
		/// the opening state, would rewind it.
		/// </remarks>
		/// <param name="component">The component.</param>
		private void ReadAbilitySeed(AbilityControllerComponent component)
		{
			hasReadAbilitySeed = true;
			abilitySeed = component.AbilitySeed.Value;
			uint rngS0 = component.RngS0.Value;
			uint rngS1 = component.RngS1.Value;
			uint rngS2 = component.RngS2.Value;
			uint rngS3 = component.RngS3.Value;
			if (abilitySeedGenerator == null)
			{
				abilitySeedGenerator = new DeterministicRNG(rngS0, rngS1, rngS2, rngS3);
			}
			else
			{
				abilitySeedGenerator.RestoreState(rngS0, rngS1, rngS2, rngS3);
			}
			currentSeed = component.CurrentSeed.Value;
			// The seed was restated: the next batched step looks again.
			NoteActivationChanged();
		}

		/// <summary>
		/// Client: brings <see cref="KnownAbilities"/> to what <see cref="AbilityControllerComponent.Abilities"/> holds. An ability
		/// gone from the member is removed (a forget the server confirmed); one new to it is built from its template and its
		/// events in <see cref="AbilityControllerComponent.AbilityEvents"/>, learned on the owner and filed as observed anywhere
		/// else.
		/// </summary>
		/// <remarks>
		/// An ability already known keeps the events it was built with.
		/// </remarks>
		/// <param name="component">The component.</param>
		/// <param name="isOwner">True on the client that controls the character.</param>
		private void ReadAbilities(AbilityControllerComponent component, bool isOwner)
		{
			// Collected first: a removal rebuilds the list being walked.
			List<Ability> knownAbilities = KnownAbilityList;
			for (int i = 0; i < knownAbilities.Count; ++i)
			{
				long abilityID = knownAbilities[i].ID;
				if (!component.Abilities.ContainsKey(abilityID))
				{
					removedAbilityIDs.Add(abilityID);
				}
			}
			for (int i = 0; i < removedAbilityIDs.Count; ++i)
			{
				RemoveAbility(removedAbilityIDs[i]);
			}
			removedAbilityIDs.Clear();

			foreach (KeyValuePair<long, int> pair in component.Abilities)
			{
				long abilityID = pair.Key;
				if (KnownAbilities.ContainsKey(abilityID))
				{
					continue;
				}

				/* Validated before the Ability is built: Ability.Initialize throws on a null template, and an outdated or
				 * corrupted ID would otherwise take every ability after it down with it. */
				AbilityTemplate template = AbilityTemplate.Get<AbilityTemplate>(pair.Value);
				if (template == null)
				{
					Log.Error("AbilityController", $"ReadAbilities: invalid ability template ID {pair.Value} for abilityID {abilityID}. Skipping.");
					continue;
				}

				readAbilityEvents.Clear();
				for (int i = 0; i < component.AbilityEvents.Count; ++i)
				{
					AbilityEventEntry entry = component.AbilityEvents[i];
					if (entry.AbilityID == abilityID)
					{
						readAbilityEvents.Add(entry.EventID);
					}
				}

				if (isOwner)
				{
					Ability ability = new Ability(abilityID, template, readAbilityEvents);
					LearnAbility(ability);
					OnAddAbility?.Invoke(ability);
				}
				else
				{
					RegisterObservedAbility(abilityID, template, readAbilityEvents);
				}
			}
			readAbilityEvents.Clear();
		}

		/// <summary>
		/// Observer: acts out the caster's activation as the observers' layer reports it, raising <see cref="OnObservedCast"/>
		/// for a start or an end, or <see cref="OnObservedActivationCatchUp"/> for one a whole apply found already running.
		/// </summary>
		/// <remarks>
		/// A change of <see cref="AbilityControllerObserverComponent.CastServerTick"/> or
		/// <see cref="AbilityControllerObserverComponent.CastReferenceID"/> is a new activation. An end is
		/// <see cref="AbilityControllerObserverComponent.CastStarted"/> reading false, either changed to it or arriving with a new
		/// activation that began and ended within one tick. Told from the values last acted out rather than from the member
		/// bits, which the component's layers share (see <see cref="ObservedCastFlags"/>).
		/// </remarks>
		/// <param name="component">The component.</param>
		/// <param name="isFull">True when the whole component was applied.</param>
		private void ReadCast(AbilityControllerComponent component, bool isFull)
		{
			bool isStarted = component.CastStarted.Value;
			long referenceID = component.CastReferenceID.Value;
			uint serverTick = component.CastServerTick.Value;
			bool isNewCast = referenceID != observedCastReferenceID || serverTick != observedCastServerTick;
			bool wasStarted = observedCastStarted;
			observedCastReferenceID = referenceID;
			observedCastServerTick = serverTick;
			observedCastStarted = isStarted;
			if (isFull)
			{
				// Running before this client was handed the caster: the row opens part-way, and nothing is acted out from the start.
				if (isStarted && referenceID != NO_ABILITY)
				{
					CharacterCastBroadcast catchUp = CreateObservedCast(component, started: true);
					OnObservedActivationCatchUp?.Invoke(catchUp);
					AnimateObservedCast(catchUp, live: false);
				}
				return;
			}

			if (isNewCast)
			{
				CharacterCastBroadcast start = CreateObservedCast(component, started: true);
				OnObservedCast?.Invoke(start);
				AnimateObservedCast(start, live: true);
			}
			if (!isStarted && (isNewCast || wasStarted))
			{
				CharacterCastBroadcast end = CreateObservedCast(component, started: false);
				OnObservedCast?.Invoke(end);
				AnimateObservedCast(end, live: true);
			}
		}

		/// <summary>
		/// The activation the observers' layer holds, in the shape <see cref="OnObservedCast"/> and
		/// <see cref="OnObservedActivationCatchUp"/> hand on.
		/// </summary>
		/// <param name="component">The component.</param>
		/// <param name="started">True for the activation's start, false for its end.</param>
		private CharacterCastBroadcast CreateObservedCast(AbilityControllerObserverComponent component, bool started)
		{
			ICharacter character = Character;
			NetworkSystem characterSystem = character != null ? character.NetworkSystem : null;
			return new CharacterCastBroadcast
			{
				CasterObjectID = characterSystem != null ? characterSystem.Id : 0u,
				ReferenceID = component.CastReferenceID.Value,
				IsConsumable = component.CastIsConsumable.Value,
				ServerTick = component.CastServerTick.Value,
				Started = started,
			};
		}

		/// <summary>
		/// Server: a connection that starts being streamed the caster is served the whole component, the in-flight objects with
		/// it (<see cref="WriteInFlightAbilityObjects"/>), so it now holds those objects wherever they stand and must hear how
		/// each one ends.
		/// </summary>
		/// <remarks>
		/// Raised after the tick's state has been sent, so the objects gathered here are the ones that serialization carried.
		/// Every connection the caster reaches arrives as such a move, its spawn included.
		/// </remarks>
		private void OnInterestChanged(Connection connection, InterestMembership previousInterestMembership, InterestMembership currentInterestMembership)
		{
			if (connection == null || currentInterestMembership != InterestMembership.Streamed)
			{
				return;
			}

			CollectInFlightAbilityObjects(inFlightWriteBuffer);
			for (int i = 0; i < inFlightWriteBuffer.Count; ++i)
			{
				RememberInFlight(inFlightWriteBuffer[i], connection);
			}
			inFlightWriteBuffer.Clear();
		}

		/// <summary>Adds a connection to an in-flight object's audience, after the step when interest is resolved for several lanes at once.</summary>
		private void RememberInFlight(InFlightAbilityObject entry, Connection connection)
		{
			ICharacter caster = Character;
			if (!NetworkLanes.InParallelStep || !NetworkLanes.Defer(() => CombatEffectAudience.Remember(caster, entry.AbilityID, entry.SpawnTick, connection)))
			{
				CombatEffectAudience.Remember(caster, entry.AbilityID, entry.SpawnTick, connection);
			}
		}

		/// <summary>
		/// Server: writes the ability objects already in flight (<see cref="CollectInFlightAbilityObjects"/>) for
		/// <see cref="AbilityControllerComponent.InFlightWriter"/>; <see cref="ReadInFlightAbilityObjects"/> reads them back.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Everything else the component holds describes what the caster CAN do; this is what is happening right now. A
		/// projectile mid-flight reached observers only through the activation message that launched it, sent once to whoever
		/// was observing at that instant, so anyone who came into range a moment later saw an empty sky while the server had a
		/// fireball crossing it. Written beside every whole serialization, the owner's included: a fresh connection has
		/// predicted nothing.
		/// </para>
		/// <para>
		/// The pose travels for every spawn mode, unlike the activation message, which sends the aim for Camera spawns: a live
		/// object has long since discarded the aim and keeps only the pose it resolved. The seed is written uncompressed, since a
		/// per-cast seed is full entropy by construction.
		/// </para>
		/// </remarks>
		/// <param name="writer">The writer of the whole serialization.</param>
		private void WriteInFlightAbilityObjects(Writer writer)
		{
			CollectInFlightAbilityObjects(inFlightWriteBuffer);
			writer.WriteUInt8((byte)inFlightWriteBuffer.Count);
			for (int i = 0; i < inFlightWriteBuffer.Count; ++i)
			{
				InFlightAbilityObject entry = inFlightWriteBuffer[i];
				writer.WriteInt64(entry.AbilityID);
				writer.WriteInt32(entry.Seed, CompressionLevel.Uncompressed);
				writer.WriteUInt32(entry.SpawnTick);
				writer.WriteUInt32(entry.ServerStartTick);
				writer.WriteUInt32(entry.LifeElapsedBeforeStartTicks);
				writer.WriteSingle(entry.Position.x);
				writer.WriteSingle(entry.Position.y);
				writer.WriteSingle(entry.Position.z);
				writer.WriteQuaternion(entry.Rotation.x, entry.Rotation.y, entry.Rotation.z, entry.Rotation.w, CompressionLevel.Loose);
			}
			inFlightWriteBuffer.Clear();
		}

		/// <summary>
		/// Client: reads what <see cref="WriteInFlightAbilityObjects"/> wrote into <paramref name="into"/>, cleared first.
		/// </summary>
		/// <remarks>
		/// Static, because a spawn is read before the controller's system links: the component reads into its own list
		/// (<see cref="AbilityControllerComponent.InFlightAbilityObjects"/>) and the controller takes them as it reads the members.
		/// A count past <see cref="MAX_PAYLOAD_IN_FLIGHT_OBJECTS"/> means the two ends disagree about this payload. Nothing
		/// frames it, so the read cannot resynchronise: it logs the error and reads no further.
		/// </remarks>
		/// <param name="reader">The reader of the whole serialization.</param>
		/// <param name="into">Cleared, then filled with the objects read.</param>
		internal static void ReadInFlightAbilityObjects(Reader reader, List<InFlightAbilityObject> into)
		{
			into.Clear();

			int count = reader.ReadUInt8();
			if (count > MAX_PAYLOAD_IN_FLIGHT_OBJECTS)
			{
				Log.Error("AbilityController",
					$"ReadInFlightAbilityObjects: in-flight object count {count} exceeds limit {MAX_PAYLOAD_IN_FLIGHT_OBJECTS}. " +
					"Nothing frames the payload, so the stream cannot be resynchronised; reading no further.");
				return;
			}

			for (int i = 0; i < count; ++i)
			{
				// Read into locals: the order below is the wire order, and nothing about it should depend on an object initialiser.
				long abilityID = reader.ReadInt64();
				int seed = reader.ReadInt32(CompressionLevel.Uncompressed);
				uint spawnTick = reader.ReadUInt32();
				uint serverStartTick = reader.ReadUInt32();
				uint lifeElapsedBeforeStartTicks = reader.ReadUInt32();
				float positionX = reader.ReadSingle();
				float positionY = reader.ReadSingle();
				float positionZ = reader.ReadSingle();
				System.Numerics.Quaternion rotation = reader.ReadQuaternion(CompressionLevel.Loose);

				into.Add(new InFlightAbilityObject()
				{
					AbilityID = abilityID,
					Seed = seed,
					SpawnTick = spawnTick,
					ServerStartTick = serverStartTick,
					LifeElapsedBeforeStartTicks = lifeElapsedBeforeStartTicks,
					Position = new Vector3(positionX, positionY, positionZ),
					Rotation = new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W),
				});
			}
		}

		/// <summary>
		/// Clears this part's per-life network state, so a pooled character installs its next owner's RNG state afresh. Called
		/// from <see cref="ResetState"/>.
		/// </summary>
		private void ResetNetworkState()
		{
			hasReadAbilitySeed = false;
			observedCastReferenceID = NO_ABILITY;
			observedCastServerTick = 0u;
			observedCastStarted = false;
			// Objects still waiting for a network loop were the last caster's, not the next one's.
			pendingInFlightObjects.Clear();
		}

		/// <summary>
		/// Ability objects already in flight that one spawn payload will carry.
		/// </summary>
		/// <remarks>
		/// A cap rather than a complete list. This is a catch-up hint for someone who just came
		/// into range, not authoritative state — anything past a handful of simultaneous
		/// projectiles from one caster is visual noise that will have expired before it matters,
		/// and the cap is what stops a pathological caster from making every observer-add
		/// expensive.
		/// </remarks>
		private const int MAX_PAYLOAD_IN_FLIGHT_OBJECTS = 8;

		/// <summary>
		/// Ability objects with less than this much life left are left out of the spawn payload.
		/// </summary>
		/// <remarks>
		/// Reproducing one costs an Instantiate and its whole spawn-event chain for a visual that
		/// is about to vanish, and the fast-forward would very likely destroy it on arrival
		/// anyway.
		/// </remarks>
		private const float MIN_STREAMED_REMAINING_LIFE = 0.25f;

		/// <summary>
		/// One ability object that was already flying when this client started observing the caster.
		/// </summary>
		/// <remarks>
		/// Internal so the component can hold the objects a spawn carried (<see cref="AbilityControllerComponent.InFlightAbilityObjects"/>)
		/// until the controller links and takes them.
		/// </remarks>
		internal struct InFlightAbilityObject
		{
			/// <summary>Ability the object belongs to.</summary>
			public long AbilityID;
			/// <summary>Deterministic spawn seed.</summary>
			public int Seed;
			/// <summary>Replicate tick the object spawned on, in the caster's domain.</summary>
			public uint SpawnTick;
			/// <summary>Server tick the object's CURRENT leg started on, for the fast-forward.</summary>
			public uint ServerStartTick;
			/// <summary>
			/// Lifetime ticks the object consumed on legs before <see cref="ServerStartTick"/> —
			/// non-zero only after a redirect, whose leg reset makes the fast-forward blind to the
			/// flight before the turn. See <see cref="AbilityObject.PreRedirectElapsedTicks"/>.
			/// </summary>
			public uint LifeElapsedBeforeStartTicks;
			/// <summary>World position the object spawned at.</summary>
			public Vector3 Position;
			/// <summary>World rotation the object spawned with.</summary>
			public Quaternion Rotation;
		}

		/// <summary>
		/// In-flight objects a whole serialization carried, waiting to be reproduced.
		/// </summary>
		/// <remarks>
		/// Taken from the component (<see cref="AbilityControllerComponent.InFlightAbilityObjects"/>) as a whole apply is read, and
		/// reproduced by <see cref="MaterializePendingInFlightObjects"/>. They wait here while the caster's system has no network
		/// loop yet: <c>AbilityObject.Spawn</c> needs one.
		/// </remarks>
		private readonly List<InFlightAbilityObject> pendingInFlightObjects = new List<InFlightAbilityObject>();

		/// <summary>
		/// Scratch list used by <see cref="WriteInFlightAbilityObjects"/> and <see cref="OnInterestChanged"/> to gather in-flight
		/// objects.
		/// </summary>
		private readonly List<InFlightAbilityObject> inFlightWriteBuffer = new List<InFlightAbilityObject>();

		/// <summary>
		/// Gathers the caster's currently alive ability objects for the spawn payload.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Root objects only (<c>ID == 0</c>). Children are produced by the ability's own
		/// OnSpawn events — a multiply or split action — and those events run again when the
		/// receiver reproduces the root, so sending them would spawn each child twice.
		/// </para>
		/// <para>
		/// A <c>RequiresTarget</c> ability is included. Its target transform is needed only to
		/// BUILD the spawn pose, and this payload carries the pose the server resolved — so the
		/// object is reproducible without it, and <c>AbilityObject.Spawn</c> waives the
		/// requirement whenever a pose is supplied. Excluding them here meant a homing bolt in
		/// flight simply did not exist for anyone who walked into view behind it, and the destroy
		/// that ended it named an object that peer had never spawned.
		/// </para>
		/// </remarks>
		/// <param name="into">Cleared, then filled with at most <see cref="MAX_PAYLOAD_IN_FLIGHT_OBJECTS"/> entries.</param>
		private void CollectInFlightAbilityObjects(List<InFlightAbilityObject> into)
		{
			into.Clear();

			if (KnownAbilities == null || KnownAbilities.Count == 0)
			{
				return;
			}

			/* Resolved lazily, and 0 while the character has no network loop. Nothing reads it unless
			 * there is at least one object to describe. */
			uint serverTick = 0u;
			bool haveServerTick = false;

			foreach (Ability ability in KnownAbilityList)
			{
				if (ability.Objects == null || ability.Objects.Count == 0)
				{
					continue;
				}
				if (ability.Template == null)
				{
					continue;
				}

				foreach (Dictionary<int, AbilityObject> container in ability.Objects.Values)
				{
					if (container == null || !container.TryGetValue(0, out AbilityObject root))
					{
						continue;
					}
					if (root == null || root.IsDestroyed)
					{
						continue;
					}

					// Nearly over: not worth an Instantiate and a spawn-event chain.
					float totalLifeTime = root.TotalLifeTime;
					if (totalLifeTime > 0.0f && root.RemainingLifeTime < MIN_STREAMED_REMAINING_LIFE)
					{
						continue;
					}

					if (!haveServerTick)
					{
						serverTick = base.NetworkLoopManager != null ? base.NetworkLoopManager.Tick : 0u;
						haveServerTick = true;
					}

					into.Add(new InFlightAbilityObject()
					{
						AbilityID = ability.ID,
						Seed = root.SpawnSeed,
						SpawnTick = root.SpawnTick.Value,
						/* The server tick this object's CURRENT LEG started on, not the current
						 * tick. The receiver compares it against its own estimate of the server
						 * tick and fast-forwards by the difference, which is what places the
						 * object where the server holds it rather than at its launch point. After
						 * a redirect, ElapsedTicks counts only the leg — the pose is right, and
						 * the earlier legs' lifetime rides separately below. */
						ServerStartTick = unchecked(serverTick - root.ElapsedTicks),
						LifeElapsedBeforeStartTicks = root.PreRedirectElapsedTicks,
						Position = root.SpawnPosition,
						Rotation = root.SpawnRotation,
					});

					if (into.Count >= MAX_PAYLOAD_IN_FLIGHT_OBJECTS)
					{
						return;
					}
				}
			}
		}
	}

	/// <summary>
	/// The owner's layer of a character's ability state (<see cref="AbilityController"/>): what the owner's spawn payload and
	/// update messages carried and no one else is sent, the base abilities and ability events it knows and the opening state of
	/// its deterministic ability RNG. The server writes it; only the controlling client receives it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The RNG is the owner's alone. xoshiro128** is not a cryptographic generator: 128 bits of state are the whole generator,
	/// so a client holding a peer's state could compute every seed that peer will cast with, and anything rolled from those
	/// seeds (crit chance, proc rolls, spread). Only the opening state is written, at the server start; the owner runs it
	/// forward from there as it predicts.
	/// </para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class AbilityControllerOwnerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkHashSetMember<int>, HashSet<int>>,
		IMemberWriteValidator<int>,
		IMemberWriteValidator<uint>
	{
		/// <summary>The base ability template IDs the character knows (<see cref="AbilityController.KnownBaseAbilities"/>).</summary>
		public readonly NetworkHashSetMember<int> KnownBaseAbilities = new();

		/// <summary>The ability event template IDs the character knows (<see cref="AbilityController.KnownAbilityEvents"/>).</summary>
		public readonly NetworkHashSetMember<int> KnownAbilityEvents = new();

		/// <summary>The seed the ability RNG was created from.</summary>
		public readonly NetworkMember<int> AbilitySeed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The ability RNG's current seed when <see cref="RngS0"/> to <see cref="RngS3"/> were captured.</summary>
		public readonly NetworkMember<int> CurrentSeed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The first word of the ability RNG's state (<see cref="DeterministicRNG.CaptureState"/>).</summary>
		public readonly NetworkMember<uint> RngS0 = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The second word of the ability RNG's state.</summary>
		public readonly NetworkMember<uint> RngS1 = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The third word of the ability RNG's state.</summary>
		public readonly NetworkMember<uint> RngS2 = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The fourth word of the ability RNG's state.</summary>
		public readonly NetworkMember<uint> RngS3 = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkHashSetMember<int> networkMember, HashSet<int> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// The observers' layer of a character's ability state (<see cref="AbilityController"/>): the activation it is running, what
	/// the cast message and the spawn payload's activation block carried. The server writes it from the activation state
	/// machine; every observer but the owner receives it, and the controller raises <see cref="AbilityController.OnObservedCast"/>
	/// as it changes.
	/// </summary>
	/// <remarks>
	/// The owner predicted its own cast and draws it from that. A start writes all four members; an end writes only
	/// <see cref="CastStarted"/>, and an instant's end is not written at all, so <see cref="CastStarted"/> can stay true after
	/// an instant: the next start changes <see cref="CastServerTick"/> and <see cref="CastReferenceID"/> beside it.
	/// </remarks>
	[Audience(ComponentAudience.ObserversExceptController)]
	public partial class AbilityControllerObserverComponent : AbilityControllerOwnerComponent,
		IMemberWriteValidator<long>,
		IMemberWriteValidator<bool>
	{
		/// <summary>The running activation's ability instance ID, or the item template ID when <see cref="CastIsConsumable"/>.</summary>
		public readonly NetworkMember<long> CastReferenceID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>True when the activation is an item being used rather than an ability.</summary>
		public readonly NetworkMember<bool> CastIsConsumable = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server tick the activation started on.</summary>
		public readonly NetworkMember<uint> CastServerTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>True while the activation runs; false once it ended, however it ended.</summary>
		public readonly NetworkMember<bool> CastStarted = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// A character's ability state (<see cref="AbilityController"/>): what its spawn payload and the ability messages carried
	/// for every reader, the owner included. The abilities it knows (<see cref="Abilities"/>) and their crafted events
	/// (<see cref="AbilityEvents"/>), which an observer needs to reproduce a cast at all. The server writes it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Three layers.</b> The owner's knowledge and RNG are in the <c>ControllerOnly</c> base layer
	/// (<see cref="AbilityControllerOwnerComponent"/>), the running activation in the <c>ObserversExceptController</c> layer
	/// (<see cref="AbilityControllerObserverComponent"/>), and what every reader gets is here.
	/// </para>
	/// <para>
	/// <b>The in-flight objects ride a payload.</b> The ability objects already in the air are a snapshot of this moment rather
	/// than state, so they are written beside a whole serialization
	/// (<see cref="WritePayload(Writer, PayloadReason, NetworkRole, ulong)"/>) and nowhere else.
	/// </para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	public partial class AbilityControllerComponent : AbilityControllerObserverComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<long, int>, Dictionary<long, int>>,
		ICollectionWriteValidator<NetworkListMember<AbilityEventEntry>, List<AbilityEventEntry>>
	{
		/// <summary>The abilities the character knows, ability instance ID to template ID.</summary>
		public readonly NetworkDictionaryMember<long, int> Abilities = new();

		/// <summary>The crafted events of each known ability, its <c>TypeOverride</c> among them.</summary>
		public readonly NetworkListMember<AbilityEventEntry> AbilityEvents = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <summary>
		/// Server: writes the ability objects already in flight beside a whole serialization
		/// (<c>AbilityController.WriteInFlightAbilityObjects</c>). Set by the controller while its system is linked; with
		/// none set, a count of zero is written.
		/// </summary>
		internal Action<Writer> InFlightWriter;

		/// <summary>
		/// Client: the ability objects the latest whole serialization said were already in flight, read by
		/// <see cref="ReadPayload(Reader, PayloadReason, NetworkRole, ulong)"/> and taken by the controller as it reads the members.
		/// </summary>
		/// <remarks>
		/// Held here rather than handed to the controller, because a spawn is read before the controller's system links: there
		/// is no controller to hand them to yet.
		/// </remarks>
		internal readonly List<AbilityController.InFlightAbilityObject> InFlightAbilityObjects = new List<AbilityController.InFlightAbilityObject>();

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, int> networkMember, Dictionary<long, int> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<AbilityEventEntry> networkMember, List<AbilityEventEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <summary>
		/// Server: writes the ability objects already in flight beside a whole serialization (<see cref="PayloadReason.Full"/>: a
		/// spawn, an interest serve, a resync), so a peer that just started observing the caster reproduces them. Nothing for any
		/// other reason.
		/// </summary>
		/// <remarks>
		/// Nothing frames a payload, so <see cref="ReadPayload(Reader, PayloadReason, NetworkRole, ulong)"/> reads under exactly
		/// the same condition.
		/// </remarks>
		protected override void WritePayload(Writer writer, PayloadReason payloadReason, NetworkRole payloadAuthor, ulong serializedMemberFlags)
		{
			if (payloadReason != PayloadReason.Full)
			{
				return;
			}
			Action<Writer> inFlightWriter = InFlightWriter;
			if (inFlightWriter == null)
			{
				writer.WriteUInt8(0);
				return;
			}
			inFlightWriter(writer);
		}

		/// <summary>
		/// Client: reads what <see cref="WritePayload(Writer, PayloadReason, NetworkRole, ulong)"/> wrote into
		/// <see cref="InFlightAbilityObjects"/>, under the same condition.
		/// </summary>
		protected override void ReadPayload(Reader reader, PayloadReason payloadReason, NetworkRole payloadAuthor, ulong serializedMemberFlags)
		{
			if (payloadReason != PayloadReason.Full)
			{
				return;
			}
			AbilityController.ReadInFlightAbilityObjects(reader, InFlightAbilityObjects);
		}
	}
}