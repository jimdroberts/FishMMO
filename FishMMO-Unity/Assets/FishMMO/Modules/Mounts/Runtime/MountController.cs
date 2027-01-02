using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's mount (issue #109): a part every player and every NPC gets (<see cref="MountsModule"/>). It answers the
	/// core's <see cref="ICharacterMount"/> for the motor from the mount buff, gets its rider off when the rules say so, and on
	/// every client draws the mount under the rider.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One source of truth: the buff.</b> Riding is a <see cref="MountBuffTemplate"/> buff; this part holds nothing the buff
	/// set does not already say. The motor reads <see cref="TryGetMotion"/> each tick on the owner and the server (buffs are
	/// reconciled), and every client draws whatever mount buff it holds (observers materialise the server's buff list).
	/// </para>
	/// <para>
	/// <b>Getting off</b>. Predicted, inside the replicate on both peers: casting anything (the buff's
	/// BreaksOnAction, ended by the ability controller), pressing Mount again (<see cref="MountPressOverride"/>), deep water
	/// and ladders (the motor calls <see cref="Dismount"/>), the saddle coming off (the equipment's own predicted events). By
	/// the server, which the owner hears through the buff reconcile: a damaging hit, a roof or a cave overhead
	/// (<see cref="MountShelter"/>), a mount whose saddle is no longer worn. A death clears every buff anyway.
	/// </para>
	/// <para>
	/// <b>NPC riders</b> (a town guard on patrol) have no motor, no saddle and no tick of their own here: the server brain
	/// mounts them by applying the mount buff (<see cref="IMountRider"/> is its side of the seam). The part looks after an NPC
	/// only while it rides: <see cref="MountsModule"/>'s buff hooks arm <see cref="OnRideChanged"/>, which hooks the tick then
	/// and unhooks it on the way off, so the hundreds of NPCs on foot cost the server nothing. While riding it is checked
	/// every <see cref="NpcServerCheckTicks"/>: off when its brain says it swims or climbs, and off under a roof, asked only
	/// once it has moved <see cref="NpcShelterRecheckMetres"/> since the last look (a guard standing at its post asks
	/// nothing). Hits, casting and death get it off through the same paths as a player.
	/// </para>
	/// </remarks>
	public class MountController : CharacterPart, ICharacterMount
	{
		/// <summary>How often the server looks for a roof over a rider (and for a saddle under it), network ticks.</summary>
		public const int ServerCheckTicks = 8;

		/// <summary>Ticks after spawning before the server first looks (see <see cref="OnStartServer"/>).</summary>
		public const int ServerStartGraceTicks = 30;

		/// <summary>How often the server checks an NPC rider, network ticks (a second at 30 Hz).</summary>
		public const int NpcServerCheckTicks = 30;

		/// <summary>How far an NPC rider moves before the server looks for a roof over it again, metres.</summary>
		public const float NpcShelterRecheckMetres = 4f;

		private IEquipmentController equipment;
		private Vector3 npcShelterCheckedAt;
		private bool serverTickHooked;
		/// <summary>The loop <see cref="serverTickStep"/> is registered with while <see cref="serverTickHooked"/>.</summary>
		private NetworkLoopManager serverTickLoop;
		/// <summary>An NPC rider's tick registration, made once.</summary>
		private ServerTickStep serverTickStep;
		private int serverCheckCountdown;
		/// <summary>A player's place in the server's shared check list; null for an NPC and on a client.</summary>
		private PlayerMountChecks.Entry playerCheck;

		// ── ICharacterMount ───────────────────────────────────────────────────

		/// <inheritdoc />
		public bool IsMounted => ActiveMount() != null;

		/// <inheritdoc />
		public bool TryGetMotion(out MountMotion motion)
		{
			MountBuffTemplate mount = ActiveMount();
			motion = mount != null ? mount.Motion : default;
			return mount != null;
		}

		/// <summary>The character's buff controller, found once per character (<see cref="ActiveMount"/>).</summary>
		private IBuffController buffController;
		/// <summary>The character <see cref="buffController"/> was found for.</summary>
		private ICharacter buffControllerOf;

		/// <summary>
		/// <see cref="MountRules.ActiveMount(ICharacter)"/> with the buff controller kept: the motor asks every tick for every
		/// player, and finding the controller by type each time was a type search per ask. Asked again while none is found.
		/// </summary>
		/// <remarks>
		/// The set of buffs seldom changes, so the answer is kept until the controller says it did
		/// (<see cref="BuffController.BuffSetChanged"/>, raised exactly when its change count rises): while it stands still the
		/// answer is read from this part alone, without a look at the buff controller each ask (that look, one per ask for every
		/// player, showed in the server's tick). A controller that raises no such event (a test double) is read every time.
		/// </remarks>
		private MountBuffTemplate ActiveMount()
		{
			ICharacter character = Character;
			if (character == null)
			{
				return null;
			}
			if (!ReferenceEquals(buffControllerOf, character) || buffController == null)
			{
				buffControllerOf = character;
				if (!character.TryGet(out buffController))
				{
					buffController = null;
				}
				WatchBuffSet(buffController as BuffController);
				mountKnown = false;
			}
			if (buffController == null)
			{
				return null;
			}
			if (watchedBuffs != null)
			{
				if (!mountKnown)
				{
					knownMount = MountRules.ActiveMount(BuffController.ReadBuffs(buffController));
					mountKnown = true;
				}
				return knownMount;
			}
			return MountRules.ActiveMount(BuffController.ReadBuffs(buffController));
		}

		/// <summary>The mount found since the buff set last changed (<see cref="ActiveMount"/>); valid while <see cref="mountKnown"/>.</summary>
		private MountBuffTemplate knownMount;
		private bool mountKnown;

		/// <summary>The buff controller whose <see cref="BuffController.BuffSetChanged"/> this part listens to; null for none.</summary>
		private BuffController watchedBuffs;

		/// <summary><see cref="OnBuffSetChanged"/> as a delegate, made once.</summary>
		private System.Action onBuffSetChanged;

		/// <summary>Listens to <paramref name="buffs"/>' set changes instead of the controller listened to before (null: none).</summary>
		private void WatchBuffSet(BuffController buffs)
		{
			if (ReferenceEquals(watchedBuffs, buffs))
			{
				return;
			}
			onBuffSetChanged ??= OnBuffSetChanged;
			if (watchedBuffs is not null)
			{
				watchedBuffs.BuffSetChanged -= onBuffSetChanged;
			}
			watchedBuffs = buffs;
			if (buffs is not null)
			{
				buffs.BuffSetChanged += onBuffSetChanged;
			}
		}

		/// <summary>The buff set changed: the kept mount is asked for again at the next ask.</summary>
		private void OnBuffSetChanged()
		{
			mountKnown = false;
		}

		/// <inheritdoc />
		public bool IsSheltered()
		{
			return MountShelter.IsSheltered(Character);
		}

		/// <inheritdoc />
		/// <remarks>
		/// Only where buffs are simulated (the server and the owner): an observer's copy of the buff list is the server's to
		/// change, so a dismount there would only be put back by the next message.
		/// </remarks>
		public void Dismount()
		{
			if (Character == null || !Character.TryGet(out IBuffController buffs) || !buffs.SimulatesBuffEffects ||
				BuffController.ReadBuffs(buffs) == null || BuffController.ReadBuffs(buffs).Count == 0)
			{
				return;
			}
			List<int> mounts = null;
			foreach (KeyValuePair<int, Buff> pair in BuffController.ReadBuffs(buffs))
			{
				if (pair.Value?.Template is MountBuffTemplate)
				{
					(mounts ??= new List<int>(1)).Add(pair.Key);
				}
			}
			if (mounts == null)
			{
				return;
			}
			for (int i = 0; i < mounts.Count; i++)
			{
				buffs.Remove(mounts[i]);
			}
		}

		// ── Lifecycle ─────────────────────────────────────────────────────────

		/// <inheritdoc />
		public override void OnStartNetwork()
		{
			base.OnStartNetwork();
			MountsModule.EnsureHooks();
			if (Character != null && Character.TryGet(out equipment))
			{
				equipment.OnItemEquipped += Equipment_OnSaddleChanged;
				equipment.OnItemUnequipped += Equipment_OnSaddleChanged;
			}
		}

		/// <inheritdoc />
		public override void OnStopNetwork()
		{
			base.OnStopNetwork();
			if (equipment != null)
			{
				equipment.OnItemEquipped -= Equipment_OnSaddleChanged;
				equipment.OnItemUnequipped -= Equipment_OnSaddleChanged;
				equipment = null;
			}
			buffController = null;
			buffControllerOf = null;
			WatchBuffSet(null);
			knownMount = null;
			mountKnown = false;
			UnhookServerTick();
		}

		/// <inheritdoc />
		public override void OnStartServer()
		{
			base.OnStartServer();
			if (PlayerCharacter == null)
			{
				// An NPC is looked after only while it rides (see the remarks): one already mounted is armed now.
				OnRideChanged();
				return;
			}
			// A second's grace after spawning before the first look: a rider logging back in mounted is not got off by a
			// check that ran before its saddle was in its socket.
			if (NetworkLoopManager != null && playerCheck == null)
			{
				playerCheck = PlayerMountChecks.Join(NetworkLoopManager, ServerCheckPlayer);
			}
		}

		/// <summary>
		/// Server, NPCs: its mount came or went (<see cref="MountsModule"/>'s buff hooks). Riding, the periodic check is
		/// hooked; on foot, unhooked. Players are checked always and ignore this.
		/// </summary>
		internal void OnRideChanged()
		{
			if (PlayerCharacter != null || !IsServerStarted)
			{
				return;
			}
			if (!IsMounted)
			{
				UnhookServerTick();
				return;
			}
			if (!serverTickHooked)
			{
				HookServerTick();
				serverCheckCountdown = NpcServerCheckTicks;
				// It was let on here (the brain asked for a roof as it mounted): the first look waits until it has moved.
				npcShelterCheckedAt = Character.Transform != null ? Character.Transform.position : Vector3.zero;
			}
		}

		/// <summary>Whether an NPC rider has moved far enough since the last roof check to look again.</summary>
		internal static bool NpcShelterCheckDue(Vector3 lastChecked, Vector3 now)
		{
			return (now - lastChecked).sqrMagnitude >= NpcShelterRecheckMetres * NpcShelterRecheckMetres;
		}

		private void HookServerTick()
		{
			if (NetworkLoopManager != null && !serverTickHooked)
			{
				serverTickStep ??= new ServerTickStep { Controller = this };
				serverTickLoop = NetworkLoopManager;
				NetworkLanes.Register(serverTickLoop, serverTickStep);
				serverTickHooked = true;
			}
		}

		/// <summary>Calls <see cref="Server_OnTick"/> on each tick (<see cref="NetworkLoopSteps.EarlyFixedUpdate"/>).</summary>
		private sealed class ServerTickStep : INetworkLoopStepCallback
		{
			public MountController Controller;

			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Controller.Server_OnTick();
		}

		/// <inheritdoc />
		public override void OnStopServer()
		{
			base.OnStopServer();
			UnhookServerTick();
		}

		/// <inheritdoc />
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			serverCheckCountdown = 0;
#if !UNITY_SERVER
			HideMount();
			fetched = null;
#endif
		}

		/// <inheritdoc />
		public override void OnDestroying()
		{
			base.OnDestroying();
			UnhookServerTick();
			WatchBuffSet(null);
		}

		private void UnhookServerTick()
		{
			if (serverTickHooked && serverTickLoop != null)
			{
				NetworkLanes.Unregister(serverTickLoop, serverTickStep);
			}
			serverTickLoop = null;
			serverTickHooked = false;
			PlayerMountChecks.Leave(playerCheck);
			playerCheck = null;
		}

		/// <summary>The saddle socket changed: a mount its saddle no longer names is got off (both peers, predicted).</summary>
		private void Equipment_OnSaddleChanged(Item item, ItemSlot slot)
		{
			if (slot != ItemSlot.MountSaddle)
			{
				return;
			}
			MountBuffTemplate riding = MountRules.ActiveMount(Character);
			if (riding != null && riding != MountRules.SaddleMount(equipment))
			{
				Dismount();
			}
		}

		/// <summary>An NPC rider's tick (players: <see cref="PlayerMountChecks"/>).</summary>
		private void Server_OnTick()
		{
			if (--serverCheckCountdown > 0)
			{
				return;
			}
			Server_CheckNpcRider();
		}

		/// <summary>The server's own reasons to get a player off: a roof or a cave overhead, or a mount with no saddle for it.</summary>
		internal void ServerCheckPlayer()
		{
			MountBuffTemplate riding = ActiveMount();
			if (riding == null)
			{
				return;
			}
			if (riding != MountRules.SaddleMount(Character) || MountShelter.IsSheltered(Character))
			{
				Dismount();
			}
		}

		/// <summary>
		/// An NPC rider's server check: off when its brain says it swims or climbs (the motor's rule for a player), off under
		/// a roof or in a cave once it has moved since the last look. No saddle rule: an NPC wears none.
		/// </summary>
		private void Server_CheckNpcRider()
		{
			serverCheckCountdown = NpcServerCheckTicks;
			if (!IsMounted)
			{
				UnhookServerTick();
				return;
			}
			if (Character.TryGet(out IMountRider rider) && rider.RidingBlocked)
			{
				Dismount();
				return;
			}
			Transform body = Character.Transform;
			if (body == null || !NpcShelterCheckDue(npcShelterCheckedAt, body.position))
			{
				return;
			}
			npcShelterCheckedAt = body.position;
			if (MountShelter.IsSheltered(Character))
			{
				Dismount();
			}
		}

#if !UNITY_SERVER
		// ── Drawing (every client) ───────────────────────────────────────────

		private static readonly int GaitId = Shader.PropertyToID("_WildGait");
		private static readonly int PoseId = Shader.PropertyToID("_WildPose");
		private static readonly int FlightId = Shader.PropertyToID("_WildFlight");
		private static readonly Dictionary<MountBuffTemplate, Mesh> meshes = new Dictionary<MountBuffTemplate, Mesh>();

		private MountBuffTemplate shown;
		private GameObject body;
		private MeshRenderer bodyRenderer;
		/// <summary>The modelled mount drawn (<see cref="MountBuffTemplate.Model"/>); null while the procedural body is.</summary>
		private MountFigure figure;
		/// <summary>The model of <see cref="shown"/> is on its way: nothing is drawn and the rider stays on foot until it comes.</summary>
		private bool awaitingModel;
		/// <summary>The mount of the saddle this client's own player wears, its model asked for already (<see cref="FetchSaddledModel"/>).</summary>
		private MountBuffTemplate fetched;
		private MaterialPropertyBlock block;
		private CharacterAnimationController riderAnimation;
		private Transform labels;
		private Vector3 labelsRest;
		private Vector3 lastPosition;
		private bool hasLastPosition;
		private float speed;
		private float phase;
		private float wingPhase;
		private float nextWingSound;
		private float airborne;
		private static int groundMask;

		/// <summary>The mount the rider is drawn on now (null on foot): for tests and probes.</summary>
		internal MountBuffTemplate ShownMount => shown;

		/// <summary>The drawn body (null on foot).</summary>
		internal GameObject ShownBody => body;

		private void LateUpdate()
		{
			if (!IsClientStarted)
			{
				return;
			}
			if (IsOwner)
			{
				FetchSaddledModel();
			}
			ShowMount(MountRules.ActiveMount(Character));
			if (body != null)
			{
				Animate(Time.deltaTime);
			}
		}

		/// <summary>Loads the model of the mount the player's own saddle calls, so that it is there when the mount is.</summary>
		private void FetchSaddledModel()
		{
			MountBuffTemplate saddled = MountRules.SaddleMount(equipment);
			if (saddled == fetched)
			{
				return;
			}
			fetched = saddled;
			if (saddled != null && saddled.HasModel)
			{
				AddressableLoadProcessor.LoadPrefabAsync(saddled.Model, null);
			}
		}

		/// <summary>
		/// Draws <paramref name="mount"/> under the rider (or nothing), the rider astride it. A modelled mount appears, and its
		/// rider sits, once its model is loaded; its procedural body is drawn only when the model cannot be.
		/// </summary>
		internal void ShowMount(MountBuffTemplate mount)
		{
			// A body under a mesh root that a new race model cleared is gone: drawn again.
			if (mount == shown && (mount == null || body != null || awaitingModel))
			{
				return;
			}
			HideMount();
			if (mount == null || Character == null || Character.MeshRoot == null)
			{
				return;
			}
			shown = mount;
			if (mount.HasModel)
			{
				awaitingModel = true;
				// Answered at once when it is loaded already.
				AddressableLoadProcessor.LoadPrefabAsync(mount.Model, prefab => ShowModel(mount, prefab));
				return;
			}
			ShowBody(mount);
		}

		/// <summary>The model of <paramref name="mount"/> has loaded, or failed to (null): drawn, if it is still ridden.</summary>
		private void ShowModel(MountBuffTemplate mount, GameObject prefab)
		{
			if (this == null || !awaitingModel || shown != mount)
			{
				return;
			}
			awaitingModel = false;
			if (Character == null || Character.MeshRoot == null)
			{
				// Nothing to draw it under yet: asked for again next frame.
				shown = null;
				return;
			}
			figure = prefab != null ? MountFigure.Create(prefab, Character.MeshRoot) : null;
			if (figure == null)
			{
				ShowBody(mount);
				return;
			}
			body = figure.GameObject;
			BaseCharacter.ApplyVisualLayer(body);
			SeatRider(mount);
		}

		/// <summary>Draws the procedural body of <paramref name="mount"/>.</summary>
		private void ShowBody(MountBuffTemplate mount)
		{
			Mesh mesh = MeshFor(mount);
			if (mesh != null && mount.Material != null)
			{
				body = new GameObject("MountBody");
				body.transform.SetParent(Character.MeshRoot, false);
				body.transform.localPosition = new Vector3(0f, 0f, mount.SaddleBack);
				body.AddComponent<MeshFilter>().sharedMesh = mesh;
				bodyRenderer = body.AddComponent<MeshRenderer>();
				bodyRenderer.sharedMaterial = mount.Material;
				bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
				BaseCharacter.ApplyVisualLayer(body);
				block ??= new MaterialPropertyBlock();
			}
			SeatRider(mount);
		}

		/// <summary>Puts the rider astride the mount just drawn, its name plate raised with it.</summary>
		private void SeatRider(MountBuffTemplate mount)
		{
			if (Character.TryGet(out ICharacterAnimationController controller))
			{
				riderAnimation = controller as CharacterAnimationController;
			}
			riderAnimation?.SetRiding(true, mount.SaddleHeight);
			labels = FindLabels();
			if (labels != null)
			{
				labelsRest = labels.localPosition;
			}
			hasLastPosition = false;
			seenVertical = 0f;
		}

		/// <summary>Takes the mount away and stands the rider back on its feet.</summary>
		private void HideMount()
		{
			if (figure != null)
			{
				figure.Dispose();
				figure = null;
			}
			else if (body != null)
			{
				Destroy(body);
			}
			body = null;
			bodyRenderer = null;
			if (shown != null)
			{
				riderAnimation?.SetRiding(false, 0f);
				if (labels != null)
				{
					labels.localPosition = labelsRest;
				}
			}
			labels = null;
			shown = null;
			awaitingModel = false;
		}

		/// <summary>The character's name plate anchor (raised with the rider so the plate stays over its head).</summary>
		private Transform FindLabels()
		{
			if (Character?.MeshRoot == null)
			{
				return null;
			}
			foreach (Transform child in Character.MeshRoot)
			{
				if (child.name.Contains("Labels"))
				{
					return child;
				}
			}
			return null;
		}

		/// <summary>The mount's body mesh, built once per mount and shared.</summary>
		private static Mesh MeshFor(MountBuffTemplate mount)
		{
			if (meshes.TryGetValue(mount, out Mesh mesh) && mesh != null)
			{
				return mesh;
			}
			mesh = WildlifeBodyMesh.Build(mount.Body, mount.name);
			// Shared by every rider of the mount and never edited: the CPU copy can go.
			mesh.UploadMeshData(true);
			meshes[mount] = mesh;
			return mesh;
		}

		/// <summary>The mount's legs (and wings) for this frame, from how fast its rider really moves.</summary>
		private void Animate(float deltaTime)
		{
			if (deltaTime <= 0f || (bodyRenderer == null && figure == null))
			{
				return;
			}
			Vector3 position = LegSpeedSource(Character).position;
			float vertical = 0f;
			if (hasLastPosition)
			{
				vertical = (position.y - lastPosition.y) / deltaTime;
				speed = MountRules.SeenGroundSpeed(lastPosition, position, deltaTime, speed);
			}
			lastPosition = position;
			hasLastPosition = true;

			if (labels != null && riderAnimation != null)
			{
				labels.localPosition = labelsRest + Vector3.up * Mathf.Max(0f, riderAnimation.FigureLift);
			}

			WildlifeBodySpec spec = shown.Body;
			bool flying = shown.Flies && IsAirborne(position, vertical);
			if (flying && Time.time >= nextWingSound)
			{
				float beats = spec.WingSpan > 0f
					? WildlifeFlight.Evaluate(spec, shown.FlySpeed, Mathf.Max(speed, 6f), wingPhase, 0f, 0f).BeatsPerSecond
					: 0.8f;
				nextWingSound = Time.time + 1f / Mathf.Clamp(beats, 0.6f, 1.6f);
				CombatAudioEvents.Flap(position);
			}
			if (figure != null)
			{
				AnimateFigure(vertical, flying, deltaTime);
				return;
			}
			airborne = Mathf.MoveTowards(airborne, flying ? 1f : 0f, deltaTime * 3f);
			WildlifeGait gait = WildlifeGait.Evaluate(spec, shown.GaitRunSpeed, flying ? 0f : speed, 1f);
			phase = Mathf.Repeat(phase + gait.StepsPerSecond * Mathf.PI * 2f * deltaTime, Mathf.PI * 2f);
			float wag = Mathf.Sin(Time.time * (speed > 0.2f ? 9f : 3f)) * (speed > 0.2f ? 0.1f : 0.2f);
			// Wings: folded on the ground, beating in the air (WildlifeFlight's beat, drawn at the rider's own height).
			WildlifeFlight flight = WildlifeFlight.Evaluate(spec, shown.FlySpeed, Mathf.Max(speed, 6f), wingPhase, 0f, 0f);
			wingPhase = Mathf.Repeat(wingPhase + flight.BeatsPerSecond * Mathf.PI * 2f * deltaTime * airborne, Mathf.PI * 2f);
			float wingAngle = Mathf.Lerp(-0.35f, flight.WingAngle, airborne);
			if (!bodyRenderer.isVisible)
			{
				return;
			}
			float legSwing = spec.WingSpan > 0f ? gait.LegSwing * Mathf.Lerp(0.6f, 0.1f, airborne) : gait.LegSwing;
			block.SetVector(GaitId, new Vector4(phase, legSwing, gait.Gallop, gait.Bob));
			block.SetVector(PoseId, new Vector4(0f, 0f, wag, spec.Width * 0.5f));
			block.SetVector(FlightId, new Vector4(wingAngle, 0f, 0f, 0f));
			bodyRenderer.SetPropertyBlock(block);
		}

		/// <summary>A modelled mount's frame: its gait, its stand on the ground, and the rider moved with its saddle.</summary>
		private void AnimateFigure(float vertical, bool flying, float deltaTime)
		{
			seenVertical = Mathf.Lerp(seenVertical, vertical, 1f - Mathf.Exp(-MountRules.GaitEaseRate * deltaTime));
			figure.Watch(gameObject.scene.GetPhysicsScene(), GroundMask, vertical, deltaTime);
			figure.Animate(speed, seenVertical, flying, deltaTime);
			if (!figure.Visible)
			{
				return;
			}
			figure.Stand(gameObject.scene.GetPhysicsScene(), GroundMask, flying, deltaTime);
			riderAnimation?.SetRiding(true, shown.SaddleHeight, Mathf.Clamp(figure.SaddleHeight - shown.SaddleHeight, -1f, 1f));
			riderAnimation?.SetSeat(figure.Seat());
		}

		/// <summary>How fast the figure is seen to rise, eased as its ground speed is, metres per second.</summary>
		private float seenVertical;

		/// <summary>The layers a mount stands on.</summary>
		private static int GroundMask
		{
			get
			{
				if (groundMask == 0)
				{
					int solid = LayerMask.GetMask("Default", "Ground");
					groundMask = solid != 0 ? solid : Physics.DefaultRaycastLayers;
				}
				return groundMask;
			}
		}

		/// <summary>
		/// What the legs are paced from: the drawn figure's root (<see cref="ICharacter.MeshRoot"/>), which is what the eye
		/// follows, or the character's transform when it has none. An NPC or another player is moved there by its network
		/// transform, the owner by its motor's smoothing; either way the measured motion is the seen motion.
		/// </summary>
		internal static Transform LegSpeedSource(ICharacter character)
		{
			return character.MeshRoot != null ? character.MeshRoot : character.Transform;
		}

		/// <summary>Whether a flying mount is off the ground: its owner's motor says so, anyone else's is seen.</summary>
		private bool IsAirborne(Vector3 feet, float verticalSpeed)
		{
			if (PlayerCharacter != null && PlayerCharacter.CharacterController != null && IsOwner)
			{
				return PlayerCharacter.CharacterController.IsMountFlying;
			}
			if (Mathf.Abs(verticalSpeed) > 1f)
			{
				return true;
			}
			PhysicsScene physics = gameObject.scene.GetPhysicsScene();
			return !physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, 0.6f, GroundMask, QueryTriggerInteraction.Ignore);
		}
#endif
	}
}
