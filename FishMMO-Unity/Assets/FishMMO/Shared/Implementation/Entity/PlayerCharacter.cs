using KinematicCharacterController;
using FishMMO.Auth.Core;
using UnityEngine;
using System;
using Nucleus.Connections;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents a player-controlled character in the game world, with abilities and networked state.
	/// Implements IPlayerCharacter and extends BaseCharacter with player-specific logic, hotkeys, and event-driven behaviour.
	///
	/// <para><b>Composition:</b> the <see cref="RequireComponent"/> attributes below are the predicted core
	/// (attributes, targeting, cooldowns, abilities, buffs, damage, prediction) and its visuals, which stay
	/// in the core until prediction goes through Core components. Module
	/// features are not listed here: friends, party, guild, factions, waypoints, quests, archetypes, achievements and the
	/// item containers (inventory, bank and the predicted equipment; the Items module) are
	/// character parts their modules add at wake (<c>[assembly: CharacterPart]</c>), so a removed module leaves
	/// no component behind.</para>
	/// </summary>
	[RequireComponent(typeof(CharacterAttributeController))]
	[RequireComponent(typeof(TargetController))]
	[RequireComponent(typeof(CharacterPredictionController))]
	[RequireComponent(typeof(CharacterAnimationController))]
	public class PlayerCharacter : BaseCharacter, IPlayerCharacter
	{
		/// <inheritdoc />
		protected override string CoreArchetype => FishMMO.Core.Archetypes.Player;

		#region KCC
		/// <summary>
		/// The kinematic character motor for movement.
		/// </summary>
		public KinematicCharacterMotor Motor { get; private set; }
		/// <summary>
		/// The KCC controller for character movement logic.
		/// </summary>
		public KCCController CharacterController { get; private set; }
		/// <summary>
		/// The KCC player component for input and control.
		/// </summary>
		public KCCPlayer KCCPlayer { get; private set; }
		#endregion

		/// <summary>Name of the child GameObject carrying the equipment view camera.</summary>
		private const string EQUIPMENT_VIEW_CAMERA_NAME = "EquipmentViewCamera";

		/// <summary>
		/// The camera used for equipment view (e.g., inspecting gear).
		/// </summary>
		[SerializeField]
		private Camera equipmentViewCamera;
		/// <summary>
		/// Gets or sets the equipment view camera.
		/// </summary>
		/// <remarks>
		/// The getter falls back to a lookup when the serialized reference is missing, because a
		/// null here is invisible: the equipment panel checks it, finds nothing, and simply never
		/// shows a preview. The field has been serialized as null in all three playable prefabs
		/// for months — three separate re-serializations dropped it — and nothing reported it.
		/// Finding the camera by name costs one search the first time and is then cached in the
		/// field, so the wiring being correct and the wiring being lost both end in a working
		/// preview.
		/// </remarks>
		public Camera EquipmentViewCamera
		{
			get
			{
				if (this.equipmentViewCamera == null)
				{
					this.equipmentViewCamera = ResolveEquipmentViewCamera();
				}
				return this.equipmentViewCamera;
			}
			set { this.equipmentViewCamera = value; }
		}

		/// <summary>
		/// Searches this character's hierarchy for the equipment view camera.
		/// </summary>
		/// <returns>The camera, or null when the character has none.</returns>
		/// <remarks>
		/// The camera object is authored inactive, so the search has to include inactive children
		/// or it finds nothing. Matched by name first — a character prefab is free to carry other
		/// cameras — and the first camera found is the answer only when no name matches, which
		/// keeps a renamed object working rather than knocking the preview out again.
		/// </remarks>
		private Camera ResolveEquipmentViewCamera()
		{
			Camera[] cameras = GetComponentsInChildren<Camera>(true);
			if (cameras == null || cameras.Length == 0)
			{
				return null;
			}

			for (int i = 0; i < cameras.Length; ++i)
			{
				if (cameras[i] != null && cameras[i].gameObject.name == EQUIPMENT_VIEW_CAMERA_NAME)
				{
					return cameras[i];
				}
			}

			return cameras[0];
		}

		/// <summary>
		/// The character's real name. Use this for referencing by name.
		/// </summary>
		public string CharacterName { get; set; }
		/// <summary>
		/// The lowercase version of the character's name, for case-insensitive operations.
		/// </summary>
		public string CharacterNameLower { get; set; }
		/// <summary>
		/// The account name associated with this character.
		/// </summary>
		public string Account { get; set; }
		/// <summary>
		/// The current version of the character data, used for optimistic concurrency control when saving/loading from the database.
		/// </summary>
		public long Version { get; set; }
		/// <summary>
		/// The access level of the character (e.g., player, admin).
		/// </summary>
		/// <remarks>Owner-only spawn state: set on the server, it is written to <see cref="CharacterOwnerComponent.AccessLevel"/>.</remarks>
		public AccessLevel AccessLevel
		{
			get { return accessLevel; }
			set
			{
				accessLevel = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.AccessLevel.Value = (byte)value;
				}
			}
		}
		private AccessLevel accessLevel;
		/// <summary>
		/// The UTC time when the character was created.
		/// </summary>
		public DateTime TimeCreated { get; set; }
		/// <summary>
		/// The world server ID this character belongs to.
		/// </summary>
		public long WorldServerID { get; set; }
		/// <summary>
		/// The name of the teleporter the character is currently using.
		/// </summary>
		public string TeleporterName { get; set; }
		/// <summary>
		/// Whether the character is currently teleporting (true if TeleporterName is set).
		/// </summary>
		public override bool IsTeleporting { get { return !string.IsNullOrWhiteSpace(TeleporterName); } }
		/// <summary>
		/// The Race Template ID for the character object.
		/// </summary>
		/// <remarks>Spawn state: set on the server, it is written to <see cref="CharacterComponent.RaceID"/>.</remarks>
		public int RaceID
		{
			get { return raceID; }
			set
			{
				raceID = value;
				SizeBody();
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.RaceID.Value = value;
				}
			}
		}
		private int raceID;
		/// <inheritdoc />
		/// <remarks>
		/// Two dictionary lookups in the template cache, so it is not worth a cached field — and a
		/// cached field would have to be invalidated whenever <see cref="RaceID"/> moved, which is
		/// exactly the kind of second copy this property exists to avoid.
		/// </remarks>
		public RaceTemplate RaceTemplate
		{
			// Fully qualified: inside this accessor the bare name resolves to the property itself.
			get { return RaceID == 0 ? null : FishMMO.Shared.RaceTemplate.Get<FishMMO.Shared.RaceTemplate>(RaceID); }
		}
		/// <inheritdoc />
		public string RaceName { get { return RaceTemplate?.Name; } }
		/// <summary>
		/// The model index for the character's race.
		/// </summary>
		/// <remarks>Spawn state: set on the server, it is written to <see cref="CharacterComponent.ModelIndex"/>.</remarks>
		public int ModelIndex
		{
			get { return modelIndex; }
			set
			{
				modelIndex = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.ModelIndex.Value = value;
				}
			}
		}
		private int modelIndex;
		/// <summary>
		/// The character's gender, which picks the race's set of models.
		/// </summary>
		/// <remarks>Spawn state: set on the server, it is written to <see cref="CharacterComponent.Gender"/>.</remarks>
		public CharacterGender Gender
		{
			get { return gender; }
			set
			{
				gender = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.Gender.Value = (byte)value;
				}
			}
		}
		private CharacterGender gender;
		/// <summary>
		/// The character's body and face, as its player chose them at creation. Setting them sizes its body
		/// (<see cref="Build"/>), as setting its race does.
		/// </summary>
		/// <remarks>Spawn state: set on the server, it is written to <see cref="CharacterComponent.FeaturesLow"/> and <see cref="CharacterComponent.FeaturesHigh"/>.</remarks>
		public CharacterFeatures Features
		{
			get { return features; }
			set
			{
				features = value;
				SizeBody();
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.FeaturesLow.Value = value.Low;
					component.FeaturesHigh.Value = value.High;
				}
			}
		}
		private CharacterFeatures features;

		/// <summary>How much room the body takes: its movement capsule and its hitboxes are sized by it on every peer.</summary>
		public override CharacterBuild Build => new CharacterBuild(features, RaceTemplate);

		/// <inheritdoc />
		public override bool HasFemaleBody => Gender == CharacterGender.Female && RaceTemplate != null && RaceTemplate.HasModelsFor(Gender);

		/// <inheritdoc />
		public override float BodyScale => Build.Height;

		private void SizeBody()
		{
			if (CharacterController == null)
			{
				return;
			}
			CharacterBuild build = Build;
			CharacterController.SetBodySize(build.Height, build.Width);
			HangAt(build.Height);
		}
		/// <summary>
		/// The name of the bind scene for respawn.
		/// </summary>
		public string BindScene { get; set; }
		/// <summary>
		/// The position in the bind scene for respawn.
		/// </summary>
		public Vector3 BindPosition { get; set; }
		/// <summary>
		/// The name of the current scene.
		/// </summary>
		/// <remarks>Owner-only spawn state: set on the server, it is written to <see cref="CharacterOwnerComponent.SceneName"/>.</remarks>
		public string SceneName
		{
			get { return sceneName; }
			set
			{
				sceneName = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.SceneName.Value = value;
				}
			}
		}
		private string sceneName;
		/// <inheritdoc />
		public long SceneHandle { get; set; }
		/// <summary>
		/// The instance ID for instanced content.
		/// </summary>
		public long InstanceID { get; set; }
		/// <summary>
		/// The name of the instance scene.
		/// </summary>
		/// <remarks>Owner-only spawn state: set on the server, it is written to <see cref="CharacterOwnerComponent.InstanceSceneName"/> (empty for none).</remarks>
		public string InstanceSceneName
		{
			get { return instanceSceneName; }
			set
			{
				instanceSceneName = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.InstanceSceneName.Value = value ?? string.Empty;
				}
			}
		}
		private string instanceSceneName;
		/// <inheritdoc />
		public long InstanceSceneHandle { get; set; }
		/// <summary>
		/// The position in the instance scene.
		/// </summary>
		public Vector3 InstancePosition { get; set; }
		/// <summary>
		/// The rotation in the instance scene.
		/// </summary>
		public Quaternion InstanceRotation { get; set; }
		/// <inheritdoc />
		public Vector3 LastWorldPosition { get; set; }
		/// <inheritdoc />
		public Quaternion LastWorldRotation { get; set; } = Quaternion.identity;
		/// <summary>
		/// Returns true if the character is in an instance and the instance scene name is set.
		/// </summary>
		public bool IsInInstance() { return Flags.IsFlagged(CharacterFlags.IsInInstance) && !string.IsNullOrWhiteSpace(InstanceSceneName); }
		/// <inheritdoc />
		/// <remarks>
		/// The instance name is tested for content as well as the flag, so a character flagged into
		/// an instance whose name has not arrived yet answers with the world scene rather than with
		/// an empty string. Every caller uses the answer to look a scene up, and an empty key finds
		/// nothing — which presents as a refusal rather than as the missing value it is.
		/// </remarks>
		public string CurrentSceneName()
		{
			return IsInInstance() && !string.IsNullOrEmpty(InstanceSceneName)
				? InstanceSceneName
				: SceneName;
		}
		/// <summary>
		/// Returns true if the character is currently loaded in the scene and active.
		/// </summary>
		public bool IsLoaded() { return Flags.IsFlagged(CharacterFlags.IsLoaded); }
		/// <summary>
		/// Initializes the player character: finds its KCC movement components. Chat, interaction and hotkey state
		/// live on the character's Core entity, fresh each spawn (see <see cref="ChatState"/>).
		/// </summary>
		public override void OnAwake()
		{
			#region KCC
			Motor = gameObject.GetComponent<KinematicCharacterMotor>();
			CharacterController = gameObject.GetComponent<KCCController>();
			if (CharacterController != null)
			{
				// Link the KCC controller to this character instance.
				CharacterController.Character = this;
			}
			KCCPlayer = gameObject.GetComponent<KCCPlayer>();
			#endregion
		}

		/// <summary>
		/// Reads the character's spawn state (<see cref="CharacterComponent"/>) and updates core properties.
		/// Invokes OnReadPayload event and instantiates the race model on the client.
		/// </summary>
		public override void ReadPayload()
		{
			base.ReadPayload();
			CharacterComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			RaceID = component.RaceID.Value;
			ModelIndex = component.ModelIndex.Value;
			Gender = (CharacterGender)component.Gender.Value;
			Features = new CharacterFeatures(component.FeaturesLow.Value, component.FeaturesHigh.Value);

			/* Only the OWNER is told where it is standing and what it may do (the component's owner layer); an observer
			 * needs neither and used to receive both. */
			if (base.IsOwner)
			{
				SceneName = component.SceneName.Value;
				/* Written empty when not in an instance. The client map keys everything by the scene
				 * the character is standing in (CurrentSceneName), which inside an instance is this
				 * and not SceneName; without it the map drew the open-world scene from inside a dungeon
				 * and every fast-travel request from there was refused as NotInScene. */
				string instanceSceneName = component.InstanceSceneName.Value;
				InstanceSceneName = string.IsNullOrEmpty(instanceSceneName) ? null : instanceSceneName;
				AccessLevel = (AccessLevel)component.AccessLevel.Value;
			}

#if !UNITY_SERVER
			ClientCharacters[ID] = this;

			IPlayerCharacter.OnReadPayload?.Invoke(this);

			RaceTemplate raceTemplate = RaceTemplate.Get<RaceTemplate>(RaceID);
			if (raceTemplate != null)
			{
				InstantiateRaceModelFromIndex(raceTemplate, ModelIndex, Gender);
			}
#endif
		}

		/// <summary>
		/// Writes the character's spawn state to its component (<see cref="CharacterComponent"/>).
		/// </summary>
		/// <remarks>
		/// <para>
		/// Two layers of the component, chosen by audience. Everything an observer needs to DRAW a peer is
		/// in the layer every observer gets; the three fields that describe where that peer is and what it is allowed
		/// to do are in the owner's layer (<see cref="CharacterOwnerComponent"/>), the owner's alone.
		/// </para>
		/// <para>
		/// <c>SceneName</c> and <c>InstanceSceneName</c> are read only through
		/// <see cref="CurrentSceneName"/>, and the only client that calls it
		/// calls it on the LOCAL character (<c>ClientMapSystem</c>). Every observer of every peer
		/// was being sent two scene-name strings it had no reader for — and an observer is by
		/// definition already in that scene.
		/// </para>
		/// <para>
		/// <c>AccessLevel</c> has no client reader at all: the only thing that tests it is
		/// <c>ChatHelper.TryParseCommand</c>, whose sole caller is the server's chat system. Sending
		/// it told every observer which characters were game masters, for a byte nobody spent.
		/// </para>
		/// <para>
		/// <c>RaceName</c> used to travel here and is gone entirely. It was never assigned anywhere
		/// in the tree, so the wire value was always null, and a race name is derivable from
		/// <see cref="RaceID"/> through the template cache — which is exactly what the guild UI
		/// already does.
		/// </para>
		/// </remarks>
		public override void WritePayload()
		{
			base.WritePayload();
			CharacterComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			component.RaceID.Value = RaceID;
			component.ModelIndex.Value = ModelIndex;
			component.Gender.Value = (byte)Gender;
			component.FeaturesLow.Value = Features.Low;
			component.FeaturesHigh.Value = Features.High;

			component.SceneName.Value = SceneName;
			component.InstanceSceneName.Value = InstanceSceneName ?? string.Empty;
			component.AccessLevel.Value = (byte)AccessLevel;
		}

#if !UNITY_SERVER

		/// <inheritdoc />
		protected override void ShapeModel(CharacterModel model) => model.Shape(Features, RaceTemplate);

		/// <summary>True once local client initialization has completed (idempotent).</summary>
		private bool localClientInitialized;

		/// <summary>
		/// Called when the client starts or gains ownership. Idempotent — only
		/// fires OnStartLocalClient and behaviour start once, even if ownership
		/// is applied after OnStartClient (race condition on fast spawns).
		/// </summary>
		private void TryInitializeLocalClient()
		{
			if (localClientInitialized || !base.IsOwner) return;
			localClientInitialized = true;

			IPlayerCharacter.OnStartLocalClient?.Invoke(this);

			StartCharacterBehaviours();
		}

		/// <inheritdoc/>
		public override void OnStartClient()
		{
			base.OnStartClient();
			TryInitializeLocalClient();
		}

		/// <inheritdoc/>
		public override void OnOwnershipClient(Connection prevOwner)
		{
			base.OnOwnershipClient(prevOwner);
			TryInitializeLocalClient();
		}

		/// <summary>
		/// Called when the client stops. Invokes OnStopLocalClient and stops all character behaviours for the local player.
		/// </summary>
		public override void OnStopClient()
		{
			base.OnStopClient();
			if (base.IsOwner)
			{
				StopCharacterBehaviours();

				IPlayerCharacter.OnStopLocalClient?.Invoke(this);
			}
		}
#endif

		/// <summary>
		/// Resets the character's state, including teleportation, chat/interact timers, instance data, and hotkeys.
		/// This is called when the character is despawned or removed from the world.
		/// </summary>
		/// <param name="asServer">True if called on the server, false if on the client.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			/* Safe to clear, unlike an NPC's — see BaseCharacter.ResetState. A player's ID is a
			 * database key written fresh by the load path on every spawn, and the base has
			 * already used it to prune the client character dictionary. */
			ID = 0;

			// The next to wear this pooled body starts from the race's own size.
			features = default;
			SizeBody();

#if !UNITY_SERVER
			/* Unlatch local-client initialization.
			 *
			 * TryInitializeLocalClient is deliberately once-only, but "once" meant once per
			 * pooled INSTANCE rather than once per spawn: the latch is a plain field and nothing
			 * cleared it. A character object that came back out of the pool for a second spawn —
			 * an instance entry and its return are the common pair — therefore skipped
			 * OnStartCharacter entirely, so no behaviour re-registered its client broadcast
			 * handlers and the whole owner-side UI came up inert with no error anywhere. */
			localClientInitialized = false;
#endif

			TeleporterName = "";
			/* Chat (and its mute), the interaction cooldown and the hotkey bar are not reset here: they live
			 * on the character's Core entity, which the base releases with the rest of this spawn, so the next
			 * occupant of this pool slot starts from a fresh one. */
			InstanceSceneName = null;
			InstanceSceneHandle = 0;
			InstancePosition = Vector3.zero;
			InstanceRotation = Quaternion.identity;
			LastWorldPosition = Vector3.zero;
			LastWorldRotation = Quaternion.identity;
		}

		/// <summary>
		/// Teleports the character to the specified teleporter name and invokes the teleport event.
		/// </summary>
		/// <param name="teleporterName">The name of the teleporter to use.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Teleport(string teleporterName)
		{
			TeleporterName = teleporterName;

			IPlayerCharacter.OnTeleport?.Invoke(this);
		}
	}
}