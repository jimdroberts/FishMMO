using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Transports;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls targeting logic for a character, including raycasting, target selection, and target events.
	/// </summary>
	public class TargetController : CharacterBehaviour, ITargetController
	{
		/// <summary>
		/// The maximum distance allowed for targeting.
		/// </summary>
		public const float MAX_TARGET_DISTANCE = 50.0f;

		/// <summary>
		/// The update rate (in seconds) for target checks.
		/// </summary>
		public const float TARGET_UPDATE_RATE = 0.05f;

		/// <summary>
		/// The layer mask used for target raycasts.
		/// </summary>
		public LayerMask LayerMask;

		/// <summary>
		/// The previous target information.
		/// </summary>
		public TargetInfo Last;

		/// <summary>
		/// The current target information.
		/// </summary>
		public TargetInfo Current { get; private set; }

		/// <summary>
		/// Event triggered when the target changes.
		/// </summary>
		public event Action<Transform> OnChangeTarget;

		/// <summary>
		/// Event triggered when the target is updated (but not changed).
		/// </summary>
		public event Action<Transform> OnUpdateTarget;

		/// <summary>
		/// Event triggered when the target is cleared (e.g., deselected).
		/// </summary>
		public event Action<Transform> OnClearTarget;

		/// <inheritdoc />
		public event Action<Transform> OnPinTarget;

		/// <inheritdoc />
		public event Action<Transform> OnUnpinTarget;

		[Header("ECA - Target")]
		[Tooltip("Triggers invoked when the character acquires a new target.")]
		[SerializeField]
		private List<Trigger> onTargetChangeTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when the character's target is cleared.")]
		[SerializeField]
		private List<Trigger> onTargetClearTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnTargetChangeTriggers => onTargetChangeTriggers;
		/// <inheritdoc />
		public List<Trigger> OnTargetClearTriggers => onTargetClearTriggers;

		/// <summary>
		/// The character's damage controller, resolved once so the immortal check below is a
		/// field read per trace rather than a registry lookup.
		/// </summary>
		private ICharacterDamageController cachedDamageController;

		/// <inheritdoc />
		public override void InitializeOnce()
		{
			base.InitializeOnce();
			if (Character != null)
			{
				Character.TryGet(out cachedDamageController);
			}
		}

		/// <summary>
		/// True when this is an NPC that cannot be hurt, and so has no reason to target anything.
		/// </summary>
		/// <remarks>
		/// <para>
		/// NPCs only. A player is immortal for the few ticks of a teleport, and its hover
		/// targeting has no reason to blink out for that. An NPC is immortal because it was
		/// authored that way — a training dummy, an invulnerable quest giver — or because it is a
		/// corpse, and neither of those ever has a reason to acquire a target: nothing it does can
		/// be answered, so nothing it aims at is worth the trace.
		/// </para>
		/// <para>
		/// The component is on every NPC regardless, because <see cref="NPC"/> requires it (see
		/// issue #232). This is what makes it inert where it should be, without a prefab needing to
		/// be authored without one.
		/// </para>
		/// </remarks>
		private bool IsImmortalNpc
		{
			get
			{
				if (PlayerCharacter != null)
				{
					return false;
				}
				ICharacterDamageController damageController = DamageController;
				return damageController != null && damageController.Immortal;
			}
		}

		/// <summary>
		/// The character's own damage controller, resolved on first use and cached.
		/// </summary>
		/// <remarks>
		/// A property rather than a field read because resolution can legitimately have failed in
		/// <see cref="InitializeOnce"/> — the component may not exist yet at that point — and the
		/// callers below run per trace tick. Asking again is a registry lookup on a miss and a
		/// field read once it succeeds.
		/// </remarks>
		private ICharacterDamageController DamageController
		{
			get
			{
				if (cachedDamageController == null && Character != null)
				{
					Character.TryGet(out cachedDamageController);
				}
				return cachedDamageController;
			}
		}

		/// <summary>
		/// True while the player holding the pin can still be watching a card — false once they
		/// are dead.
		/// </summary>
		/// <remarks>
		/// Health, deliberately not <see cref="ICharacterDamageController.Immortal"/>. A player is
		/// briefly immortal across a teleport (see <see cref="IsImmortalNpc"/>), and a pin must
		/// ride through that rather than blink out and back. Only a health value of zero is dead.
		/// A character with no damage controller at all has nothing to lose, so it reads alive —
		/// the same convention <see cref="PinnedTargetRules"/> uses for the target.
		/// </remarks>
		private bool IsOwnerAlive
		{
			get
			{
				ICharacterDamageController damageController = DamageController;
				return damageController == null || damageController.IsAlive;
			}
		}

		/// <inheritdoc />
		/// <remarks>
		/// The target character's main system's <c>NetworkSystem.Id</c>, its bits as an int (<c>unchecked((int)id)</c>), as
		/// <see cref="TargetSelectionBroadcast.TargetObjectID"/> carries it; read it back with <c>unchecked((uint)id)</c>.
		/// </remarks>
		public int ClientSelectedTargetObjectId { get; private set; }

		/// <inheritdoc />
		public bool HasClientSelectedTarget { get; private set; }

		/// <inheritdoc />
		public void ServerSetClientSelectedTarget(int targetObjectId)
		{
			if (!base.IsServerStarted)
			{
				return;
			}
			ClientSelectedTargetObjectId = targetObjectId;
			HasClientSelectedTarget = true;
		}

		#region Pinned target

		/// <summary>
		/// The pinned transform, held as a plain reference so a destroyed target is still
		/// distinguishable from "nothing pinned" — see <see cref="lastReportedTarget"/> for why
		/// Unity's overloaded <c>==</c> cannot make that distinction.
		/// </summary>
		private Transform pinnedTarget;

		/// <summary>The pinned target's character, resolved once at pin time.</summary>
		private ICharacter pinnedCharacter;

		/// <summary>The pinned target's damage controller, or null when it has no health to lose.</summary>
		private ICharacterDamageController pinnedDamageController;

		/// <inheritdoc />
		public Transform PinnedTarget => pinnedTarget != null ? pinnedTarget : null;

		/// <inheritdoc />
		public bool TogglePinnedTarget()
		{
			if (!base.IsOwner)
			{
				return false;
			}

			/* One press does what the pointer says (pressing the key with a pin held must pin the new target at
			 * once, not release and wait for a second press):
			 *   - on another character that can be pinned: the pin MOVES there;
			 *   - on the pinned character itself, on nothing, or on scenery: the pin is RELEASED.
			 * It replaced the strict toggle (#286), where a held pin was always released first, so moving a pin took two
			 * presses. Letting go mid-fight is aiming at the pinned character, or away from everyone, and pressing. */
			Transform hovered = Current.Target != null ? Current.Target : null;

			if (!ReferenceEquals(pinnedTarget, null))
			{
				/* Reference identity, not Unity's overloaded ==. A target destroyed since the last
				 * validation tick is still a live reference here, and it must take this branch —
				 * the release (or the move) is exactly what clears it and takes the card down.
				 * TryPinTarget refuses a non-character without touching the held pin, and replaces
				 * the held pin itself when it accepts. */
				if (hovered != null && !ReferenceEquals(hovered, pinnedTarget) && TryPinTarget(hovered))
				{
					return true;
				}
				ClearPinnedTarget();
				return false;
			}

			if (hovered == null)
			{
				return false;
			}

			return TryPinTarget(hovered);
		}

		/// <inheritdoc />
		public bool TryPinTarget(Transform target)
		{
			if (!base.IsOwner || target == null)
			{
				return false;
			}

			/* Characters only. A signpost or a portal is worth hovering and naming, but a pin
			 * exists to follow something through a fight, and the pinned card has nothing to
			 * count down for scenery. The interact key keeps reading the hover target, so
			 * pinning never gets between the player and a door. */
			ICharacter character = target.GetComponent<ICharacter>();
			if (character == null ||
				character.NetworkSystem == null ||
				!character.NetworkSystem.IsStarted)
			{
				return false;
			}

			// The hover trace already pushes through the caster; a pin on oneself would be a
			// health bar the player already has, at the top of the screen.
			if (Character != null && character.ID == Character.ID)
			{
				return false;
			}

			if (ReferenceEquals(target, pinnedTarget))
			{
				return true;
			}

			ClearPinnedTarget();

			pinnedTarget = target;
			pinnedCharacter = character;
			character.TryGet(out pinnedDamageController);

			OnPinTarget?.Invoke(target);
			return true;
		}

		/// <inheritdoc />
		public void ClearPinnedTarget()
		{
			if (ReferenceEquals(pinnedTarget, null))
			{
				return;
			}

			/* Normalised through Unity's overloaded == so a subscriber is never handed a destroyed
			 * transform whose members would throw; the release still fires, with null, because
			 * the card must come down either way. */
			Transform released = pinnedTarget != null ? pinnedTarget : null;

			pinnedTarget = null;
			pinnedCharacter = null;
			pinnedDamageController = null;

			OnUnpinTarget?.Invoke(released);
		}

		/// <summary>
		/// Drops the pin without raising the release event. For teardown paths where the
		/// subscribers are being cleared as well — see <see cref="OnDestroying"/>, which nulls
		/// both pin events immediately before calling this.
		/// </summary>
		private void ForgetPinnedTarget()
		{
			pinnedTarget = null;
			pinnedCharacter = null;
			pinnedDamageController = null;
		}

		#endregion

		/// <summary>
		/// Clears client-reported target state on despawn/pool reuse: the next occupant of a
		/// pooled object must not inherit the previous player's target frame.
		/// </summary>
		/// <remarks>
		/// The pin goes through <see cref="ClearPinnedTarget"/> rather than
		/// <see cref="ForgetPinnedTarget"/> so the release is RAISED. Despawn is how a player
		/// leaves a scene, and the target frame outlives that on the login path — a silent drop
		/// left a pinned card on screen with nothing behind it and no event coming to take it
		/// down. Raising costs nothing when the panel has already unsubscribed, which is the
		/// other half of this teardown. The server never reaches the body of the call: a pin
		/// exists only on the owning client, so <c>pinnedTarget</c> is null there.
		/// </remarks>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			ClientSelectedTargetObjectId = 0;
			HasClientSelectedTarget = false;
			ClearPinnedTarget();
#if !UNITY_SERVER
			hasSentTargetSelection = false;
			lastSentTargetObjectId = 0;
			nextTargetSendAllowed = 0f;
#endif
		}

#if !UNITY_SERVER
		/// <summary>
		/// Internal timer for controlling target update rate.
		/// </summary>
		private float nextTick = 0.0f;

		/// <summary>Minimum seconds between target selection reports to the server.</summary>
		/// <remarks>
		/// The hover trace runs every <see cref="TARGET_UPDATE_RATE"/> and a mouse sweeping a
		/// crowd changes targets far faster than the server has any use for. Five reports a
		/// second bounds the traffic; the change-dedupe below means a stable frame sends nothing
		/// at all, and a change swallowed by the rate limit is retried on the next trace tick.
		/// </remarks>
		private const float TARGET_SELECTION_SEND_INTERVAL = 0.2f;

		/// <summary>
		/// The last target id reported to the server (a <c>NetworkSystem.Id</c>'s bits, see <see cref="ClientSelectedTargetObjectId"/>),
		/// valid once <see cref="hasSentTargetSelection"/>.
		/// </summary>
		private int lastSentTargetObjectId;

		/// <summary>True once any report has been sent this spawn.</summary>
		private bool hasSentTargetSelection;

		/// <summary>Unscaled time before which no further report may be sent.</summary>
		private float nextTargetSendAllowed;

		/// <summary>
		/// The transform this controller last told its subscribers was the target.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This exists because <c>Current.Target != Last.Target</c> cannot detect a target that
		/// was destroyed. <see cref="Transform"/> derives from <see cref="UnityEngine.Object"/>,
		/// whose <c>==</c> is overloaded to report a destroyed native object as equal to
		/// <c>null</c>. When the target dies and despawns, <c>Last.Target</c> holds a live C#
		/// reference to a destroyed object ("fake null") and <c>Current.Target</c> is a real
		/// <c>null</c> — so the overloaded <c>!=</c> compares two things that both answer "I am
		/// null" and returns <b>false</b>. Neither the change branch nor the update branch fired:
		/// the frame stayed on the corpse, <c>onTargetClearTriggers</c> never ran, and the
		/// overhead label was never released.
		/// </para>
		/// <para>
		/// Keeping the last-reported transform in a plain field and comparing it with
		/// <see cref="object.ReferenceEquals"/> restores the distinction the overload erases:
		/// reference identity does not care whether the native object behind it is still alive,
		/// so "was a transform, now nothing" is visible as the reference change it actually is.
		/// The Unity-semantics test is still used — deliberately — to normalise a destroyed
		/// target into a real null before it is stored, so the destruction is reported exactly
		/// once instead of on every tick thereafter.
		/// </para>
		/// </remarks>
		private Transform lastReportedTarget;

		/// <summary>
		/// Called when the object is being destroyed. Clears target events and resets state.
		/// </summary>
		public override void OnDestroying()
		{
			cachedDamageController = null;
			OnChangeTarget = null;
			OnUpdateTarget = null;
			OnClearTarget = null;
			OnPinTarget = null;
			OnUnpinTarget = null;
			Last = default;
			Current = default;
			lastReportedTarget = null;
			ForgetPinnedTarget();
		}

		/// <summary>
		/// Updates the target selection each frame, performing raycasts and invoking target events as needed.
		/// </summary>
		void Update()
		{
			/* Mouse targeting belongs to the player holding the mouse.
			 *
			 * This component sits on every playable character, so without this guard every copy of
			 * every character runs it: on a client watching fifty other players, fifty instances
			 * each read the local mouse, build the same ray from the same camera, and trace it.
			 * They necessarily agree — there is one mouse — so forty-nine of those traces exist
			 * only to arrive at the answer the fiftieth already had, and each is a physics raycast
			 * (two, where the first ray starts inside the caster and has to be pushed through).
			 *
			 * The events are the more serious half. A non-owner instance that resolves a target
			 * raises OnChangeTarget and fires the character's target triggers, so ECA logic hung on
			 * "this character acquired a target" runs on other people's characters, driven by where
			 * the local player happens to be pointing.
			 *
			 * A dedicated server never reaches any of it — this method is inside #if !UNITY_SERVER.
			 * The editor is the exception that matters: UNITY_SERVER is undefined there, so an
			 * in-editor scene server runs this for every character against the developer's mouse.
			 *
			 * Deliberately not a guard on the whole component. UpdateTarget is still called
			 * directly, on the server, by the ability and pet systems with their own aim origins,
			 * and that path — including its lag compensation — is untouched by this. */
			if (!base.IsOwner)
			{
				return;
			}

			if (Camera.main == null)
			{
				return;
			}

			// Update target label for the client at the specified tick rate.
			if (nextTick < 0.0f)
			{
				nextTick = TARGET_UPDATE_RATE;

				/* With the cursor captured, the crosshair aims, and what it highlights is what the shot would hit: the
				 * same line the cast traces, from the eye to the point under the crosshair (KCCPlayer.ResolveOwnerAim).
				 * Taken along the camera's own ray instead, the highlight could sit on a target the eye cannot see (over
				 * the shoulder the camera looks past corners), the owner would start the cast on it, and the server's
				 * trace from the eye would refuse it. With the cursor free the player points at things with the mouse,
				 * and the mouse's ray is the right one. */
				Vector3 origin;
				Vector3 direction;
				KCCPlayer kccPlayer = Character is IPlayerCharacter player ? player.KCCPlayer : null;
				if (Cursor.lockState == CursorLockMode.Locked &&
					kccPlayer != null && kccPlayer.Motor != null &&
					kccPlayer.CharacterCamera != null && kccPlayer.CharacterCamera.CameraTransform != null)
				{
					Transform cameraTransform = kccPlayer.CharacterCamera.CameraTransform;
					kccPlayer.ResolveOwnerAim(cameraTransform.position, cameraTransform.rotation, out origin, out direction, out _, out _);
				}
				else
				{
					Mouse mouse = Mouse.current;
					Vector2 mousePosition = mouse != null ? mouse.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
					Ray ray = Camera.main.ScreenPointToRay(mousePosition);
					origin = ray.origin;
					direction = ray.direction;
				}

				UpdateTarget(origin, direction, MAX_TARGET_DISTANCE);

				/* Normalised through Unity's overloaded == on purpose: a destroyed transform
				 * answers "I am null" here, which is exactly the collapse we want on the way IN.
				 * The comparison below then uses reference identity, which is the only test that
				 * can tell a destroyed previous target apart from never having had one. */
				Transform resolvedTarget = Current.Target != null ? Current.Target : null;
				Transform previousTarget = lastReportedTarget;

				// If the target has changed, invoke change/clear events.
				if (!ReferenceEquals(resolvedTarget, previousTarget))
				{
					lastReportedTarget = resolvedTarget;

					// Disable the previous outline and target label.
					if (previousTarget != null)
					{
						/* Unity semantics again: a target that was destroyed rather than
						 * deselected fails this test, so subscribers are not handed a reference
						 * whose GetComponent / gameObject access would throw
						 * MissingReferenceException. The clear still fires — with no argument —
						 * because the frame must come down either way. */
						OnClearTarget?.Invoke(previousTarget);
						Trigger.InvokeAll(onTargetClearTriggers, new EventData(Character, previousTarget.gameObject));
					}
					else if (!ReferenceEquals(previousTarget, null))
					{
						// The previous target was destroyed out from under us.
						OnClearTarget?.Invoke(null);
						Trigger.InvokeAll(onTargetClearTriggers, new EventData(Character, null));
					}

					// Invoke change target event.
					OnChangeTarget?.Invoke(resolvedTarget);
					Trigger.InvokeAll(onTargetChangeTriggers, new EventData(Character, resolvedTarget != null ? resolvedTarget.gameObject : null));
				}
				else
				{
					// Invoke update event if the target remains the same.
					if (resolvedTarget != null)
					{
						OnUpdateTarget?.Invoke(resolvedTarget);
					}
				}

				ValidatePinnedTarget();

				/* Every trace tick, not only on change: a change swallowed by the rate limit
				 * below is naturally retried here until it goes through.
				 *
				 * The pinned target takes precedence over the hovered one. The report exists so
				 * the streaming budget never evicts the opponent the player is engaged with, and
				 * a pin is the most explicit statement of engagement the player can make — the
				 * pointer will sweep across a dozen other characters while they fight it. */
				MaybeReportTargetSelection(!ReferenceEquals(pinnedTarget, null) ? pinnedTarget : resolvedTarget);
			}
			nextTick -= Time.deltaTime;
		}

		/// <summary>
		/// Releases the pin when it can no longer be honoured — the target gone, dead or out of
		/// range, or the player holding it dead. See <see cref="PinnedTargetRules"/> for the rule.
		/// </summary>
		/// <remarks>
		/// Runs on the trace tick rather than every frame: the facts it reads move no faster than
		/// that, and the release it may raise is a UI change that nobody can see sooner. That
		/// includes the holder's own death, which is read here rather than subscribed to — the
		/// tick is already running and a subscription would be one more thing to unwind on
		/// teardown.
		/// </remarks>
		private void ValidatePinnedTarget()
		{
			if (ReferenceEquals(pinnedTarget, null))
			{
				return;
			}

			bool isDestroyed = pinnedTarget == null;
			bool isSpawned = !isDestroyed &&
				pinnedCharacter != null &&
				pinnedCharacter.NetworkSystem != null &&
				pinnedCharacter.NetworkSystem.IsStarted;
			bool isAlive = pinnedDamageController == null || pinnedDamageController.IsAlive;
			float sqrDistance = isDestroyed
				? float.PositiveInfinity
				: (pinnedTarget.position - transform.position).sqrMagnitude;

			if (PinnedTargetRules.ShouldRelease(isDestroyed, isSpawned, isAlive, sqrDistance, PinnedTargetRules.RELEASE_DISTANCE, IsOwnerAlive))
			{
				ClearPinnedTarget();
			}
		}

		/// <summary>
		/// Reports the owner's target frame to the server when it changed — see
		/// <see cref="TargetSelectionBroadcast"/> for why the server wants it and how it verifies
		/// the claim. Characters only: hovering scenery or nothing reports 0.
		/// </summary>
		/// <param name="resolvedTarget">The transform the frame currently follows — the pinned target when one is held, else the hovered one — or null.</param>
		private void MaybeReportTargetSelection(Transform resolvedTarget)
		{
			if (base.NetworkManager == null || base.ClientManager == null || !base.IsClientStarted)
			{
				return;
			}

			// The target character's main system's NetworkSystem.Id, its bits in TargetSelectionBroadcast's int.
			int targetObjectId = 0;
			if (resolvedTarget != null &&
				resolvedTarget.TryGetComponent(out ICharacter targetCharacter) &&
				targetCharacter.NetworkSystem != null &&
				targetCharacter.NetworkSystem.IsStarted)
			{
				targetObjectId = unchecked((int)targetCharacter.NetworkSystem.Id);
			}

			if (hasSentTargetSelection && targetObjectId == lastSentTargetObjectId)
			{
				return;
			}
			if (Time.unscaledTime < nextTargetSendAllowed)
			{
				return;
			}

			hasSentTargetSelection = true;
			lastSentTargetObjectId = targetObjectId;
			nextTargetSendAllowed = Time.unscaledTime + TARGET_SELECTION_SEND_INTERVAL;

			if (NucleusUnity.CoreManager != null && NucleusUnity.CoreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new TargetSelectionBroadcast()
				{
					TargetObjectID = targetObjectId,
				});
			}
		}
#endif

		/// <summary>
		/// Updates and returns the <see cref="TargetInfo"/> for the current target, tracing from the
		/// given origin and direction.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Lag compensated on the server.</b> This is the acquisition step for every targeted
		/// ability: <c>AbilityController.ResolveTargetAndSpawn</c> calls it from the replicated aim,
		/// and <see cref="TargetedEntitySelector"/> then resolves the ability onto whatever it
		/// decided. A ray is infinitely thin, so it has no width to absorb the gap between where a
		/// client renders its peers and where the server holds them — measured at 0.64&#160;m for a
		/// 40&#160;ms connection and 2.2&#160;m at 300&#160;ms, against character capsules 0.6&#160;m
		/// across. Uncompensated, a laggy player's ray simply misses the character they aimed at.
		/// Rewinding the scene for the caster's view puts the ray back where it was pointed.
		/// </para>
		/// <para>
		/// <b>One physics scene, both peers.</b> The server branch used to be behind
		/// <c>#if UNITY_SERVER</c>, which is undefined in the editor the scene server is developed
		/// in — so in that configuration the server took the client branch and traced the
		/// <i>default</i> physics scene, which for a multi-scene server holds none of the colliders
		/// around the character. Asking the character which scene it is in answers correctly on
		/// every peer and in every build, and it is what makes the owner and the server trace the
		/// same geometry. The aim itself already matches: <c>KCCPlayer</c> quantises the direction
		/// through <c>AimDirectionCompression</c> before it enters the replicate, so the owner
		/// simulates with the value the server will receive rather than with its raw camera.
		/// </para>
		/// </remarks>
		/// <param name="origin">The origin of the ray.</param>
		/// <param name="direction">The direction of the ray.</param>
		/// <param name="maxDistance">The maximum distance for the raycast.</param>
		/// <returns>The updated TargetInfo.</returns>
		public TargetInfo UpdateTarget(Vector3 origin, Vector3 direction, float maxDistance)
		{
			Last = Current;

			float distance = maxDistance.Clamp(0.0f, MAX_TARGET_DISTANCE);

			/* An immortal NPC has no reason to target anything. Short-circuit before the physics
			 * scene is even resolved, and report a miss so a stale acquisition cannot linger. */
			if (IsImmortalNpc)
			{
				Current = new TargetInfo(null, new Ray(origin, direction).GetPoint(distance));
				return Current;
			}
			PhysicsScene physicsScene = ResolvePhysicsScene();

			/* Compensation is a server-side query against authoritative history and is deliberately
			 * not part of the deterministic simulation — a client has no history to rewind and must
			 * not try. TryResolve also declines for server-driven characters (an NPC brain aims at
			 * live positions, so rewinding its targets would move them away from where it aimed) and
			 * for connections whose tick bookkeeping is not established yet. */
			if (HasLength(direction, distance) && base.IsServerInitialized &&
				LagCompensationTick.TryResolve(Character, base.NetworkLoopManager, out RewindTarget rewindTarget))
			{
				/* The caster is excluded: it aims from where it is now, not where it was. A nested
				 * scope is refused rather than stacked by the registry, so an acquisition made from
				 * inside another rewind runs against that one instead of stranding characters in the
				 * past. Disposal restores every displaced character, including if the trace throws. */
				if (RewoundBodies.TryPlaceAlongRay(gameObject.scene, rewindTarget, Character, origin, direction, distance))
				{
					// The same world, read from stand-ins where the characters were: nobody is moved, nothing synced.
					return Trace(physicsScene, origin, direction, distance, rewoundBodies: true);
				}
				using (LagCompensationRegistry.Rewind(gameObject.scene, rewindTarget, Character))
				{
					return Trace(physicsScene, origin, direction, distance);
				}
			}

			return Trace(physicsScene, origin, direction, distance);
		}

		/// <summary>
		/// Whether a ray can meet anything at all. One of no length (an ability with no range, cast on oneself) meets nobody in
		/// the past or the present, so there is no past to look at for it.
		/// </summary>
		internal static bool HasLength(Vector3 direction, float distance) => distance > 0f && direction != Vector3.zero;

		/// <summary>
		/// Performs the acquisition trace and writes <see cref="Current"/>.
		/// </summary>
		/// <remarks>
		/// <b>A miss clears the target.</b> Every path that does not end on a collider writes an
		/// empty <see cref="TargetInfo"/> — including the second trace, the one fired through the
		/// caster's own capsule, whose result used to be dropped on the floor. Leaving the previous
		/// acquisition in place on a miss is how a cast that hit nothing lands on whoever the
		/// <i>previous</i> cast was aimed at, which is both wrong and unattributable.
		/// </remarks>
		private TargetInfo Trace(PhysicsScene physicsScene, Vector3 origin, Vector3 direction, float distance, bool rewoundBodies = false)
		{
			Ray ray = new Ray(origin, direction);

			if (!TraceOnce(physicsScene, origin, direction, distance, rewoundBodies, out Transform hitTransform, out Vector3 hitPoint, out float hitDistance))
			{
				Current = new TargetInfo(null, ray.GetPoint(distance));
				return Current;
			}

			// A ray that starts inside the caster hits the caster. Push through it and take whatever
			// is behind, rather than reporting that a character targeted itself. Any caster: an NPC
			// aims from a fixed eye height inside its own capsule and sits on the same targetable
			// layer as a player, so testing for a player here let an NPC acquire itself.
			ICharacter hitCharacter = hitTransform.GetComponent<ICharacter>();
			if (hitCharacter != null &&
				Character != null &&
				hitCharacter.ID == Character.ID)
			{
				Vector3 newRayOrigin = hitPoint + direction.normalized * 0.1f;
				float remaining = (distance - hitDistance).Max(0.0f);
				if (!TraceOnce(physicsScene, newRayOrigin, direction, remaining, rewoundBodies, out hitTransform, out hitPoint, out _))
				{
					Current = new TargetInfo(null, ray.GetPoint(distance));
					return Current;
				}
			}

			Current = new TargetInfo(hitTransform, hitPoint);
			return Current;
		}

		/// <summary>The first thing on the ray: in the live physics, or in the past the stand-ins were placed in (<see cref="RewoundBodies"/>).</summary>
		private bool TraceOnce(PhysicsScene physicsScene, Vector3 origin, Vector3 direction, float distance, bool rewoundBodies,
			out Transform hitTransform, out Vector3 point, out float along)
		{
			if (rewoundBodies)
			{
				bool met = RewoundBodies.Raycast(physicsScene, origin, direction, distance, LayerMask, out Collider collider, out point, out along);
				// As RaycastHit.transform answers: the rigidbody's transform where there is one.
				Rigidbody body = met ? collider.attachedRigidbody : null;
				hitTransform = body != null ? body.transform : met ? collider.transform : null;
				return met;
			}
			bool hitSomething = physicsScene.Raycast(origin, direction, out RaycastHit hit, distance, LayerMask);
			hitTransform = hitSomething ? hit.transform : null;
			point = hit.point;
			along = hit.distance;
			return hitSomething;
		}

		/// <summary>
		/// The physics scene this character lives in: the KCC motor's for players, the owning
		/// Unity scene's for everything else.
		/// </summary>
		/// <remarks>
		/// Resolved at runtime rather than compiled per build target, so an editor-hosted scene
		/// server traces the same colliders a headless one does.
		/// </remarks>
		private PhysicsScene ResolvePhysicsScene()
		{
			if (PlayerCharacter != null && PlayerCharacter.Motor != null)
			{
				// Validity checked because the motor's scene is only populated once it has
				// initialised; tracing a default PhysicsScene hits nothing at all, which would read
				// as "you are aiming at empty air" rather than as the not-ready-yet that it is.
				PhysicsScene motorScene = PlayerCharacter.Motor.PhysicsScene;
				if (motorScene.IsValid())
				{
					return motorScene;
				}
			}
			return gameObject.scene.IsValid() ? gameObject.scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
		}
	}
}
