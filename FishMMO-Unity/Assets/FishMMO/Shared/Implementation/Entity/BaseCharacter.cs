using UnityEngine;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Client;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Server;
using Nucleus.Systems;
using FishMMO.Shared.Weather;
using EntityLink = FishMMO.Core.EntityLink;
using SimulationSide = FishMMO.Core.SimulationSide;
using Archetypes = FishMMO.Core.Archetypes;
namespace FishMMO.Shared
{
	/// <summary>
	/// Abstract base class for all networked character entities in the game.
	/// Provides core properties, behaviour registration, flag management, and prefab/model instantiation.
	/// </summary>
	/// <remarks>
	/// <b>Why the distance LOD is required.</b> State forwarding is off on every character, so a
	/// <c>NetworkTransform</c> is the only thing that carries a character's position to anyone
	/// observing it — and an unfiltered <c>NetworkTransform</c> sends every observer every update at
	/// full tick rate regardless of distance. <see cref="NetworkTransformDistanceLod"/> is what
	/// installs the per-observer send filter that bands those updates by distance; without it a
	/// character is the single largest line in every observer's budget. It in turn requires the
	/// <c>NetworkTransform</c> itself, so this one attribute pins the whole interpolated transport
	/// onto every character that ships.
	/// <para>
	/// <b>Network lifecycle.</b> A <see cref="NucleusBehaviour{TComponent0}"/> whose main system carries the character's spawn
	/// state (<see cref="CharacterComponent"/>). Its hooks may be raised before the parts are attached; the character
	/// takes them only once it is assembled (the end of
	/// <see cref="Awake"/>, which replays the ones it held back), and hands them on under FishMMO's names
	/// (<see cref="OnStartNetwork"/>, <see cref="OnStartServer"/>, <see cref="OnStartClient"/>, <see cref="OnOwnershipClient"/>,
	/// the stops, and <see cref="ResetState"/> as the system unlinks) to its subclasses and, through
	/// <see cref="CharacterParts.Forward"/>, to every part and character behaviour.
	/// </para>
	/// </remarks>
	[RequireComponent(typeof(NetworkSystemObject))]
	[RequireComponent(typeof(NetworkTransformDistanceLod))]
	public abstract class BaseCharacter : NucleusBehaviour<CharacterComponent>, ICharacter, IEntityLinked
	{
#if !UNITY_SERVER
		/// <summary>
		/// Client-side dictionary mapping character IDs to their instances for quick lookup.
		/// This is populated when characters are read from the network payload and cleared when they are destroyed.
		/// Characters are also removed from this dictionary when their state is reset, such as during despawning or scene transitions.
		/// </summary>
		public static Dictionary<long, ICharacter> ClientCharacters = new Dictionary<long, ICharacter>(FishMMO.Core.KeyComparers.Long);
#endif
		private CharacterPredictionController predictionController;

		/// <summary>The controller that runs this character's predicted ticks, or null while it has none. Looked for until it is found, then kept.</summary>
		internal CharacterPredictionController PredictionController
		{
			get
			{
				if (predictionController is null && TryGetComponent(out CharacterPredictionController found))
				{
					predictionController = found;
				}
				return predictionController;
			}
		}

		/// <summary>
		/// Dictionary mapping behaviour interface types to their implementations for this character.
		/// </summary>
		protected Dictionary<Type, ICharacterBehaviour> Behaviours = new Dictionary<Type, ICharacterBehaviour>();

		/// <summary>
		/// Every behaviour registered with this character, each once, in registration order: what the lifecycle calls
		/// (<see cref="StartCharacterBehaviours"/>, <see cref="StopCharacterBehaviours"/>, <see cref="NotifyModelReady"/>) walk.
		/// </summary>
		/// <remarks>
		/// Not <see cref="Behaviours"/>: that maps each interface to its behaviour, so a behaviour with three registry
		/// interfaces appears in it three times (and was started three times), and one with none never appears (and was never
		/// started).
		/// </remarks>
		private readonly List<ICharacterBehaviour> registeredBehaviours = new List<ICharacterBehaviour>();

		/// <summary>
		/// The same entries as <see cref="Behaviours"/>, indexed by the slot each interface type is given once
		/// (<see cref="BehaviourSlot{T}"/>), so <see cref="TryGet{T}"/> is an array read.
		/// </summary>
		/// <remarks>
		/// Every character asks for its controllers many times a tick. The dictionary path ran a runtime
		/// <c>Type.IsInterface</c> call and a <c>Type</c>-keyed hash probe per lookup, and profiled live it was
		/// the scene server's largest single cost once thousands of NPCs were loaded.
		/// </remarks>
		private ICharacterBehaviour[] behaviourSlots = Array.Empty<ICharacterBehaviour>();

		/// <summary>
		/// How many <see cref="Behaviours"/> entries <see cref="RegisterCharacterBehaviour"/> also put in a slot.
		/// When the dictionary holds more, something seeded it directly (the editor render rigs do, by
		/// reflection), and a slot miss falls back to the dictionary.
		/// </summary>
		private int slottedBehaviourCount;

		private static readonly object behaviourSlotLock = new object();
		private static readonly Dictionary<Type, int> behaviourSlotByType = new Dictionary<Type, int>();

		/// <summary>The slot for an interface type, assigned on first use; -1 for anything that is not an interface.</summary>
		private static int BehaviourSlotFor(Type type)
		{
			if (type == null || !type.IsInterface)
			{
				return -1;
			}
			lock (behaviourSlotLock)
			{
				if (!behaviourSlotByType.TryGetValue(type, out int slot))
				{
					slot = behaviourSlotByType.Count;
					behaviourSlotByType.Add(type, slot);
				}
				return slot;
			}
		}

		/// <summary>The slot of <typeparamref name="T"/>, worked out once per type rather than on every lookup.</summary>
		private static class BehaviourSlot<T> where T : class, ICharacterBehaviour
		{
			public static readonly int Index = BehaviourSlotFor(typeof(T));
		}

		/// <summary>
		/// Unique network identifier for this character.
		/// </summary>
		/// <remarks>Spawn state: set on the server, it is written to <see cref="CharacterComponent.ID"/>.</remarks>
		public long ID
		{
			get { return id; }
			set
			{
				id = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.ID.Value = value;
				}
			}
		}
		private long id;
		/// <summary>
		/// The name of the character, mapped to the GameObject's name.
		/// </summary>
		public string Name { get { return gameObject.name; } }
		/// <summary>
		/// Cached reference to the character's Transform component.
		/// </summary>
		public Transform Transform { get; private set; }
		/// <summary>
		/// Cached reference to the character's GameObject.
		/// </summary>
		public GameObject GameObject { get; private set; }

		/// <summary>
		/// The current network loop tick for this character's context.
		/// Exposed as a convenience for callers that need the absolute tick.
		/// </summary>
		public uint LocalTick
		{
			get { return base.CoreManager != null ? base.CoreManager.NetworkLoopManager.Tick : 0u; }
		}
		/// <summary>
		/// Collider attached to the character, used for physics and interactions.
		/// </summary>
		public Collider Collider { get; set; }
		/// <summary>
		/// Indicates if the character is currently teleporting. Override in derived classes for custom logic.
		/// </summary>
		public virtual bool IsTeleporting => false;
		/// <summary>
		/// Bitwise flags representing character state and attributes.
		/// </summary>
		/// <remarks>
		/// Spawn state: set on the server, it is written to <see cref="CharacterComponent.Flags"/>, so an observer arriving later
		/// is spawned with the current flags (an NPC that is already a corpse poses as one). A client takes it once, as the
		/// character links, and keeps its own copy from there, as it did with the payload.
		/// </remarks>
		public int Flags
		{
			get { return flags; }
			set
			{
				flags = value;
				if (TryGetServerComponent(out CharacterComponent component))
				{
					component.Flags.Value = value;
				}
			}
		}
		private int flags;

		/// <summary>
		/// Enables the specified character flags using bitwise operations.
		/// </summary>
		/// <param name="flags">Flags to enable.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void EnableFlags(CharacterFlags flags)
		{
			int characterFlags = Flags;
			characterFlags.EnableBit(flags);
			if (characterFlags != Flags)
			{
				Flags = characterFlags;
				NoteFlagChanged(flags);
			}
		}
		/// <summary>
		/// Disables the specified character flags using bitwise operations.
		/// </summary>
		/// <param name="flags">Flags to disable.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void DisableFlags(CharacterFlags flags)
		{
			int characterFlags = Flags;
			characterFlags.DisableBit(flags);
			if (characterFlags != Flags)
			{
				Flags = characterFlags;
				NoteFlagChanged(flags);
			}
		}

		/// <summary>
		/// A flag moved. The loaded flag is the clamp a regeneration beat reads: a controller sleeping through the player-state
		/// stage hears it at once (<see cref="CharacterAttributeController.NoteLoadedChanged"/>) instead of at the end of the tick.
		/// </summary>
		private void NoteFlagChanged(CharacterFlags flag)
		{
			if (flag != CharacterFlags.IsLoaded)
			{
				return;
			}
			if (loadedFlagListener is null && !TryGetComponent(out loadedFlagListener))
			{
				loadedFlagListener = null;
			}
			if (loadedFlagListener is not null)
			{
				loadedFlagListener.NoteLoadedChanged();
			}
		}

		/// <summary>The attribute controller told of loaded-flag changes (<see cref="NoteFlagChanged"/>), found on first use.</summary>
		private CharacterAttributeController loadedFlagListener;

		/// <summary>
		/// Checks if the specified character flags are enabled.
		/// </summary>
		/// <param name="flags">Flags to check.</param>
		/// <returns>True if the flags are enabled; otherwise, false.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsFlagged(CharacterFlags flags)
		{
			return Flags.IsFlagged(flags);
		}

		[SerializeField]
		private Nameplate characterNameplate;
		/// <summary>
		/// The overhead nameplate: name, guild, and whatever else the client stacks on it.
		/// </summary>
		public Nameplate CharacterNameplate { get { return this.characterNameplate; } set { this.characterNameplate = value; } }

		[SerializeField]
		private Transform meshRoot;
		/// <summary>
		/// The root transform for the character's mesh/model hierarchy.
		/// </summary>
		public Transform MeshRoot { get { return this.meshRoot; } }

		/// <summary>
		/// Puts <paramref name="root"/> and everything beneath it on the layer character visuals
		/// are drawn on, so a camera that culls to that layer sees the character and nothing else.
		/// </summary>
		/// <param name="root">The root of the visual hierarchy to move. May be null.</param>
		/// <remarks>
		/// <para>This is the single source of the rule for visual hierarchies.
		/// <see cref="InstantiateRaceModelFromIndex"/> applies it to the model it instantiates and
		/// <see cref="EquipmentVisualController"/> to the meshes it builds, so the two cannot drift
		/// apart. <see cref="Awake"/> reads the same layer for the character's own GameObject, but
		/// assigns it to that one object only — the character root also carries the nameplate and
		/// the follow points, and those are not part of the preview's subject.</para>
		/// <para>It has to be applied per GameObject: <c>Instantiate</c> copies a prefab's own
		/// layers verbatim and never inherits the parent's, which is why a character whose root sat
		/// on the Player layer still had a body drawn on Default. That mismatch is what the
		/// equipment preview's authored camera — culling to Player — was rendering nothing
		/// through.</para>
		/// <para>Missing layers are skipped rather than assigned. <see cref="Constants.Layers.Index.Player"/>
		/// is -1 when the project's Tag Manager does not define "Player", and writing -1 to
		/// <c>GameObject.layer</c> throws; leaving the hierarchy where it is keeps the character
		/// visible to the main camera, which is the failure a player can live with.</para>
		/// </remarks>
		public static void ApplyVisualLayer(GameObject root)
		{
			if (root == null)
			{
				return;
			}

			int layer = Constants.Layers.Index.Player;
			if (layer < 0)
			{
				return;
			}

			ApplyVisualLayer(root.transform, layer);
		}

		/// <summary>
		/// Recursion behind <see cref="ApplyVisualLayer(GameObject)"/>.
		/// </summary>
		/// <param name="target">The transform to move, and whose children are moved in turn.</param>
		/// <param name="layer">The layer index to assign.</param>
		private static void ApplyVisualLayer(Transform target, int layer)
		{
			target.gameObject.layer = layer;

			for (int i = 0; i < target.childCount; ++i)
			{
				ApplyVisualLayer(target.GetChild(i), layer);
			}
		}

		/// <summary>
		/// True for a child of the mesh root that is not part of the model: labels, follow and spawn points, and the equipment
		/// root. A model swap (client) and the server strip both keep these and remove everything else.
		/// </summary>
		public static bool IsKeptMeshRootChild(string childName)
		{
			return childName != null &&
				(childName.Contains("Labels") ||
				 childName.Contains("FollowPoint") ||
				 childName.Contains("SpawnPoint") ||
				 childName == "EquipmentRoot");
		}

#if UNITY_SERVER
		/// <summary>
		/// The dedicated server draws nothing, so the placeholder model nested under the mesh root (a skinned mesh, an animator
		/// and its bones) is removed as the character is made. Clients replace it with the race model; the server never did,
		/// and kept every pooled character's skeleton, renderer and animator for nothing. The mesh root itself stays: hit
		/// reactions and the controller move it.
		/// </summary>
		private void StripServerModel()
		{
			if (meshRoot == null)
			{
				return;
			}
			for (int i = meshRoot.childCount - 1; i >= 0; i--)
			{
				Transform child = meshRoot.GetChild(i);
				if (!IsKeptMeshRootChild(child.gameObject.name))
				{
					child.gameObject.SetActive(false);
					Destroy(child.gameObject);
				}
			}
		}
#endif

		/// <summary>
		/// How many times the size it was authored at the character stands: its race's height, and a player's own. Its
		/// model, movement capsule and hitboxes all take it, on the server and on every client alike.
		/// </summary>
		public virtual float BodyScale => 1f;

		/// <summary>How much room its body takes, by the looks it was given; the shared body's own for one with none.</summary>
		public virtual CharacterBuild Build => new CharacterBuild(default, null);

		// What hangs at a height on the body (the camera's point, the hands spells leave from, the name), and the prefab's heights.
		private static readonly string[] HungNames = { "CameraFollowPoint", "AbilitySpawnPoint", "NameLabels" };
		private Transform[] hung;
		private float[] hungAt;

		/// <summary>Moves what hangs at a height on the body to where it is on one <paramref name="scale"/> times the prefab's size.</summary>
		protected void HangAt(float scale)
		{
			if (hung == null)
			{
				hung = System.Array.FindAll(GetComponentsInChildren<Transform>(true), child => System.Array.IndexOf(HungNames, child.name) >= 0);
				hungAt = System.Array.ConvertAll(hung, child => child.localPosition.y);
			}
			for (int i = 0; i < hung.Length; i++)
			{
				if (hung[i] != null)
				{
					Vector3 at = hung[i].localPosition;
					hung[i].localPosition = new Vector3(at.x, hungAt[i] * scale, at.z);
				}
			}
		}

		/// <summary>Whether the character wears its race's female body, and so has its hitboxes. Known on the server too.</summary>
		public virtual bool HasFemaleBody => false;

#if !UNITY_SERVER
		/// <summary>
		/// Whether the body a character wears is already the one asked for, so it is kept: by its look's, its mesh's and its
		/// avatar's names, because a body nested in an NPC's prefab comes from that prefab's bundle and is never the same
		/// object. Races share a body and differ in the head on it and its skin, which the look tells apart.
		/// </summary>
		private static bool IsSameModel(CharacterModel worn, CharacterModel wanted)
		{
			if (wanted == null || worn.Animations == null || wanted.Animations == null || worn.Animations.name != wanted.Animations.name ||
				(worn.Look ?? string.Empty) != (wanted.Look ?? string.Empty))
			{
				return false;
			}
			Animator wornAnimator = worn.GetComponent<Animator>();
			Animator wantedAnimator = wanted.GetComponent<Animator>();
			SkinnedMeshRenderer wornSkin = worn.GetComponentInChildren<SkinnedMeshRenderer>(true);
			SkinnedMeshRenderer wantedSkin = wanted.GetComponentInChildren<SkinnedMeshRenderer>(true);
			return wornAnimator != null && wantedAnimator != null && wornAnimator.avatar != null && wantedAnimator.avatar != null &&
				wornAnimator.avatar.name == wantedAnimator.avatar.name &&
				wornSkin != null && wantedSkin != null && wornSkin.sharedMesh != null && wantedSkin.sharedMesh != null &&
				wornSkin.sharedMesh.name == wantedSkin.sharedMesh.name;
		}

		/// <summary>
		/// Instantiates the character's race model prefab at the specified index and attaches it to the mesh root.
		/// Removes any previous child models except for labels and special points.
		/// </summary>
		/// <param name="raceTemplate">The race template containing model references.</param>
		/// <param name="modelIndex">The index of the model to instantiate.</param>
		public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex)
		{
			InstantiateRaceModelFromIndex(raceTemplate, modelIndex, CharacterGender.Unspecified);
		}

		/// <summary>
		/// Instantiates the character's race model prefab at the specified gender and index and attaches it to the mesh root.
		/// Removes any previous child models except for labels and special points.
		/// </summary>
		/// <param name="raceTemplate">The race template containing model references.</param>
		/// <param name="modelIndex">The index of the model to instantiate.</param>
		/// <param name="gender">The model gender to request.</param>
		public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender)
		{
			if (raceTemplate == null || MeshRoot == null)
			{
				return;
			}

			AddressableLoadProcessor.LoadPrefabAsync(raceTemplate.GetModelReference(gender, modelIndex), (go) =>
			{
				if (go == null)
				{
					// A failed load answers null: keep whatever body there is rather than throw in Instantiate.
					Log.Warning("BaseCharacter", $"{name}: the race model failed to load; keeping the current model.");
					return;
				}
				if (MeshRoot == null)
				{
					return;
				}
				// An NPC's prefab is authored with a body, at the size that kind of NPC is.
				float size = 1f;
				CharacterModel worn = CharacterAnimationController.FindLiveModel(MeshRoot);
				if (worn != null)
				{
					if (IsSameModel(worn, go.GetComponent<CharacterModel>()))
					{
						ShapeModel(worn);
						NotifyModelReady();
						return;
					}
					// Its own size, without what its last player chose.
					size = worn.transform.localScale.y / worn.Stature;
				}
				// Remove previous child models except for labels, special points and the equipment root (made once, in
				// EquipmentVisualController.OnStartClient, before a model that loads late arrives, and never remade).
				if (MeshRoot.childCount > 0)
				{
					foreach (Transform child in MeshRoot)
					{
						if (IsKeptMeshRootChild(child.gameObject.name))
						{
							continue;
						}
						child.gameObject.SetActive(false);
						Destroy(child.gameObject);
					}
				}
				// Instantiate and attach the new model prefab.
				GameObject modelInstance = Instantiate(go);
				modelInstance.transform.SetParent(MeshRoot);
				modelInstance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
				modelInstance.transform.localScale = Vector3.one * size;

				/* The instantiated model arrives on the layer its prefab was authored with —
				 * Default — because Instantiate copies the prefab's layers and never inherits the
				 * new parent's. Moving the whole hierarchy to the character visual layer is what
				 * lets the equipment preview's camera, which culls to that layer alone, see the
				 * body at all. Done after SetParent so the model is already in place if a
				 * behaviour below looks at it. */
				ApplyVisualLayer(modelInstance);

				// Before anybody measures it.
				CharacterModel shown = modelInstance.GetComponent<CharacterModel>();
				if (shown != null)
				{
					ShapeModel(shown);
				}
				// All of it, whatever the model is made of: what moves carries no snow of the ground's.
				CarriedSnow.DressAll(MeshRoot);
				NotifyModelReady();

				Log.Debug("BaseCharacter", $"Setting Child model to identity. {modelInstance.transform.position}");
			});
		}

		/// <summary>
		/// Gives a model just put on, or kept from the last character of this pool slot, the looks of this one's own.
		/// </summary>
		protected virtual void ShapeModel(CharacterModel model) => model.Shape(default, null);

		/// <summary>Tells the visual behaviours the model under the mesh root is ready (skeleton, body regions, animator).</summary>
		protected void NotifyModelReady()
		{
			for (int i = 0; i < registeredBehaviours.Count; ++i)
			{
				if (registeredBehaviours[i] is IModelReadyHandler handler)
				{
					try
					{
						handler.OnModelReady();
					}
					catch (Exception ex)
					{
						Log.Error("BaseCharacter", $"{name}: {handler.GetType().Name} threw in OnModelReady.", ex);
					}
				}
			}
		}
#endif

		/// <summary>
		/// Calls <see cref="ICharacterBehaviour.OnStartCharacter"/> once on every registered behaviour, in registration order.
		/// One that throws is logged and the rest still start.
		/// </summary>
		internal void StartCharacterBehaviours()
		{
			for (int i = 0; i < registeredBehaviours.Count; ++i)
			{
				ICharacterBehaviour behaviour = registeredBehaviours[i];
				try
				{
					behaviour.OnStartCharacter();
				}
				catch (Exception ex)
				{
					Log.Error("BaseCharacter", $"{name}: {behaviour.GetType().Name} threw in OnStartCharacter.", ex);
				}
			}
		}

		/// <summary>
		/// Calls <see cref="ICharacterBehaviour.OnStopCharacter"/> once on every registered behaviour, in registration order.
		/// One that throws is logged and the rest still stop.
		/// </summary>
		internal void StopCharacterBehaviours()
		{
			for (int i = 0; i < registeredBehaviours.Count; ++i)
			{
				ICharacterBehaviour behaviour = registeredBehaviours[i];
				try
				{
					behaviour.OnStopCharacter();
				}
				catch (Exception ex)
				{
					Log.Error("BaseCharacter", $"{name}: {behaviour.GetType().Name} threw in OnStopCharacter.", ex);
				}
			}
		}

		/// <summary>
		/// False while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, UnityEngine.Vector3, UnityEngine.Quaternion)"/>
		/// takes the character from the pool: its system is rented unstarted, so the server writes the opening values before
		/// <see cref="PersistentPool.Spawn"/> starts it.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>
		/// Unity Awake callback. Initializes core references, sets layer, and initializes all attached character behaviours.
		/// </summary>
		/// <remarks>
		/// The pool adds the parts before the character wakes (<see cref="PersistentPool"/>), so their components are on the
		/// main system <c>base.Awake</c> builds; the attach here only covers a character made any other way, whose parts then
		/// take systems of their own (<see cref="CharacterParts.Attach"/>). Hooks raised before the end of this method are held
		/// and replayed at its end, once the parts and behaviours they are forwarded to exist.
		/// </remarks>
		protected override void Awake()
		{
			Transform = transform;
			GameObject = this.gameObject;
			Collider = this.gameObject.GetComponent<Collider>();
			NetworkObject = this.gameObject.GetComponent<NetworkSystemObject>();

#if UNITY_SERVER
			StripServerModel();
#endif

			// Override default layer settings for player characters.
			// GameObject.layer takes a layer index, not the LayerMask bit mask that
			// Constants.Layers.Player holds — assigning the mask sets an invalid layer.
			if (Constants.Layers.Index.Player >= 0)
			{
				gameObject.layer = Constants.Layers.Index.Player;
			}

			base.Awake();

			// Modules' parts first (CharacterPart), so they initialise with the authored behaviours.
			CharacterParts.Attach(this);

			// Initialize all attached character behaviours.
			ICharacterBehaviour[] c = gameObject.GetComponents<ICharacterBehaviour>();
			if (c != null)
			{
				for (int i = 0; i < c.Length; ++i)
				{
					ICharacterBehaviour behaviour = c[i];
					if (behaviour == null)
					{
						continue;
					}
					behaviour.InitializeOnce(this);
				}
			}

			OnAwake();

			// Assembled: the hooks are taken from here on, and those raised so far are replayed in order.
			isAssembled = true;
			if (base.NetworkSystem != null)
			{
				StartNetwork();
				if (base.IsStarted(NetworkRole.Server))
				{
					StartServer();
				}
				if (base.IsStarted(NetworkRole.Client))
				{
					StartClient();
				}
			}
		}

		/// <summary>True once <see cref="Awake"/> has attached the parts and initialised the behaviours (see its remarks).</summary>
		private bool isAssembled;

		/// <summary>True from <see cref="OnStartNetwork"/> until <see cref="OnStopNetwork"/> has run.</summary>
		private bool networkStartRun;

		/// <summary>True from <see cref="OnStartServer"/> until <see cref="OnStopServer"/> has run: the spawn state is written meanwhile.</summary>
		private bool serverStartRun;

		/// <summary>True from <see cref="OnStartClient"/> until <see cref="OnStopClient"/> has run.</summary>
		private bool clientStartRun;

		/// <summary>Whether this life started on the server, for the <see cref="ResetState"/> its unlink makes.</summary>
		private bool resetAsServer;

		/// <summary>Whether this client controlled the character at the last start or controller change it took.</summary>
		private bool wasOwner;

		/// <inheritdoc />
		protected sealed override void OnSystemLinked()
		{
			if (isAssembled)
			{
				StartNetwork();
			}
		}

		/// <inheritdoc />
		protected sealed override void OnServerStarted()
		{
			if (isAssembled)
			{
				StartServer();
			}
		}

		/// <inheritdoc />
		protected sealed override void OnClientStarted()
		{
			if (isAssembled)
			{
				StartClient();
			}
		}

		/// <inheritdoc />
		protected sealed override void OnClientStopped()
		{
			if (!clientStartRun)
			{
				return;
			}
			OnStopClient();
			clientStartRun = false;
		}

		/// <inheritdoc />
		protected sealed override void OnServerStopped()
		{
			if (!serverStartRun)
			{
				return;
			}
			OnStopServer();
			serverStartRun = false;
			base.NetworkSystem.InterestChanged -= OnInterestChanged;
			serverCharacters.Remove(this);
			Observers.Clear();
		}

		/// <inheritdoc />
		protected sealed override void OnSystemUnlinked()
		{
			if (!networkStartRun)
			{
				return;
			}
			OnStopNetwork();
			networkStartRun = false;
			bool asServer = resetAsServer;
			resetAsServer = false;
			// The pool's reset: Nucleus unlinks the system as the object despawns (or is destroyed while spawned).
			ResetState(asServer);
		}

		/// <summary>
		/// Forwards a change of controller to <see cref="OnOwnershipClient"/> on a client this change concerns: one that controls
		/// the character now or did before.
		/// </summary>
		protected sealed override void OnControllerChanged(Connection previousControllerConnection, Connection currentControllerConnection)
		{
			if (!clientStartRun)
			{
				return;
			}
			bool isOwner = IsOwner;
			if (isOwner || wasOwner)
			{
				wasOwner = isOwner;
				OnOwnershipClient(previousControllerConnection);
			}
		}

		private void StartNetwork()
		{
			networkStartRun = true;
			// A receiving client takes the spawn state before anything starts, as it read the spawn payload.
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadPayload();
			}
			OnStartNetwork();
		}

		private void StartServer()
		{
			serverStartRun = true;
			resetAsServer = true;
			base.NetworkSystem.InterestChanged += OnInterestChanged;
			AddServerCharacter(this);
			OnStartServer();
			WritePayload();
		}

		private void StartClient()
		{
			clientStartRun = true;
			wasOwner = IsOwner;
			OnStartClient();
		}

		/// <summary>
		/// Server: writes this character's spawn state to its component (<see cref="CharacterComponent"/>), what the spawn
		/// payload carried. Runs at the server start, after <see cref="OnStartServer"/>; from then on each field's setter writes
		/// its own member. A subclass writes its own fields after the base's.
		/// </summary>
		public virtual void WritePayload()
		{
			CharacterComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			component.ID.Value = ID;
			component.Flags.Value = Flags;
		}

		/// <summary>
		/// Client: reads the spawn state the server wrote (<see cref="WritePayload"/>) into this character's fields. Runs as the
		/// character links on a client that is not the server, before <see cref="OnStartNetwork"/>, where the payload was read.
		/// A subclass reads its own fields after the base's.
		/// </summary>
		public virtual void ReadPayload()
		{
			CharacterComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			ID = component.ID.Value;
			Flags = component.Flags.Value;
		}

		/// <summary>
		/// The character's component while it is started on the server, when its spawn state is written to it; null (false)
		/// anywhere else, a client included, which never writes it.
		/// </summary>
		protected bool TryGetServerComponent(out CharacterComponent component)
		{
			component = serverStartRun ? base.Component : null;
			return component != null;
		}

		/// <summary>The marker of the networked object this character is.</summary>
		public NetworkSystemObject NetworkObject { get; private set; }

		/// <summary>The connection controlling the character (<see cref="ICharacter.Owner"/>), or null.</summary>
		public Connection Owner => base.NetworkSystem != null ? base.NetworkSystem.ControllerConnection : null;

		/// <summary>Whether the character's system is started: spawned.</summary>
		public bool IsSpawned => base.NetworkSystem != null && base.NetworkSystem.IsStarted;

		/// <summary>Whether this client controls the character.</summary>
		public bool IsOwner => base.IsController(ControllerType.Client);

		/// <summary>Whether this peer's server is started, with the character's system linked.</summary>
		public bool IsServerStarted => base.IsStarted(NetworkRole.Server);

		/// <summary>The same as <see cref="IsServerStarted"/>, under a second name.</summary>
		public bool IsServerInitialized => base.IsStarted(NetworkRole.Server);

		/// <summary>Whether this peer's client is started, with the character's system linked.</summary>
		public bool IsClientStarted => base.IsStarted(NetworkRole.Client);

		/// <summary>The same as <see cref="IsClientStarted"/>, under a second name.</summary>
		public bool IsClientInitialized => base.IsStarted(NetworkRole.Client);

		/// <summary>The CoreManager the character's system belongs to.</summary>
		public CoreManager NetworkManager => base.CoreManager;

		/// <summary>The server manager, or null before the CoreManager is resolved.</summary>
		public ServerManager ServerManager => base.CoreManager != null ? base.CoreManager.ServerManager : null;

		/// <summary>The client manager, or null before the CoreManager is resolved.</summary>
		public ClientManager ClientManager => base.CoreManager != null ? base.CoreManager.ClientManager : null;

		/// <summary>The network loop, or null before the CoreManager is resolved.</summary>
		public NetworkLoopManager NetworkLoopManager => base.CoreManager != null ? base.CoreManager.NetworkLoopManager : null;

		/// <summary>
		/// The connections this character is streamed to, kept on the server from its main system's
		/// <see cref="NetworkSystem.InterestChanged"/>.
		/// </summary>
		/// <remarks>
		/// A connection is added when its interest moves to <see cref="InterestMembership.Streamed"/> and removed when it moves
		/// anywhere else. Every connection the character reaches arrives as such a move. A connection that disconnects raises no
		/// move; it is removed on <see cref="ServerManager.ClientDisconnecting"/>, since connections are pooled. Cleared as the
		/// server stops the character. Send to it with
		/// <c>ServerManager.SendMessage(channel, message, character.Observers)</c>, or through <see cref="ObserverBroadcastScope"/>.
		/// </remarks>
		public HashSet<Connection> Observers { get; } = new HashSet<Connection>();

		/// <summary>Keeps <see cref="Observers"/> from the main system's interest moves.</summary>
		private void OnInterestChanged(Connection connection, InterestMembership previousInterestMembership, InterestMembership currentInterestMembership)
		{
			if (connection == null)
			{
				return;
			}
			if (currentInterestMembership == InterestMembership.Streamed)
			{
				Observers.Add(connection);
			}
			else
			{
				Observers.Remove(connection);
			}
		}

		/// <summary>The characters started on this server, whose observer sets drop a departing connection.</summary>
		private static readonly HashSet<BaseCharacter> serverCharacters = new HashSet<BaseCharacter>();

		/// <summary>The server managers <see cref="OnClientDisconnecting"/> is subscribed to: one for each lane that has had a character.</summary>
		private static readonly List<ServerManager> disconnectingServerManagers = new List<ServerManager>();

		private static void AddServerCharacter(BaseCharacter character)
		{
			serverCharacters.Add(character);
			ServerManager serverManager = character.ServerManager;
			if (serverManager == null || disconnectingServerManagers.Contains(serverManager))
			{
				return;
			}
			// A new server: what the last one left is dropped. The lanes of one server are kept side by side.
			for (int i = disconnectingServerManagers.Count - 1; i >= 0; --i)
			{
				if (!NetworkLanes.IsSplit || NetworkLanes.IndexOf(disconnectingServerManagers[i].CoreManager) < 0)
				{
					disconnectingServerManagers[i].ClientDisconnecting -= OnClientDisconnecting;
					disconnectingServerManagers.RemoveAt(i);
				}
			}
			disconnectingServerManagers.Add(serverManager);
			serverManager.ClientDisconnecting += OnClientDisconnecting;
		}

		private static void OnClientDisconnecting(Connection connection)
		{
			foreach (BaseCharacter character in serverCharacters)
			{
				character.Observers.Remove(connection);
			}
		}

		/// <summary>
		/// Called after all CharacterBehaviours have called InitializeOnce. Override for custom initialization logic.
		/// </summary>
		/// <remarks>
		/// Adds no animation sync: every client animates every character from what it sees
		/// (<see cref="CharacterAnimationController"/>).
		/// </remarks>
		public virtual void OnAwake()
		{
		}

		/// <summary>
		/// Unity OnDestroy callback. Calls OnDestroying for cleanup and removes the character from the client-side dictionary.
		/// </summary>
		/// <remarks><c>base.OnDestroy</c> first: a character destroyed while spawned is stopped (and reset) before it is torn down.</remarks>
		protected override void OnDestroy()
		{
			base.OnDestroy();
			OnDestroying();
			Region.Forget(Collider);
			ReleaseCoreLink();

#if !UNITY_SERVER
			ClientCharacters.Remove(ID);
#endif
		}

		/// <summary>
		/// Called when the object is being destroyed. Override for custom cleanup logic.
		/// </summary>
		public virtual void OnDestroying() { }

		/// <inheritdoc />
		public EntityLink CoreLink { get; private set; }

		/// <summary>The archetype this character's Core entity is made from.</summary>
		protected virtual string CoreArchetype => Archetypes.Npc;

		/// <summary>
		/// Gives this character an entity made before it spawned: the server's character load makes the entity
		/// first, so state loaded from the database has somewhere to go, and the spawned object then stands for it.
		/// </summary>
		public void AttachCoreLink(EntityLink link)
		{
			if (CoreLink.IsValid && !CoreLink.Equals(link))
			{
				CharacterLinks.Destroy(CoreLink);
			}
			CoreLink = link;
		}

		/// <summary>Makes this character's entity on <paramref name="side"/> unless it already has one.</summary>
		private void EnsureCoreLink(SimulationSide side)
		{
			if (CoreLink.IsValid)
			{
				return;
			}
			if (CharacterLinks.TryCreate(base.CoreManager, side, CoreArchetype, this, out EntityLink link))
			{
				CoreLink = link;
			}
		}

		/// <summary>Ends this character's entity, if it has one.</summary>
		private void ReleaseCoreLink()
		{
			CharacterLinks.Destroy(CoreLink);
			CoreLink = EntityLink.None;
		}

		/// <summary>Forwards the network start to the character's parts (both peers; before OnStartServer and OnStartClient).</summary>
		public virtual void OnStartNetwork()
		{
			CharacterParts.Forward(this, part => part.OnStartNetwork());
		}

		/// <summary>Forwards the network stop to the character's parts (both peers).</summary>
		public virtual void OnStopNetwork()
		{
			CharacterParts.Forward(this, part => part.OnStopNetwork());
		}

		/// <summary>
		/// On the server, every character keeps the scene's prop colliders (trees, rocks, boulders) streamed in round
		/// itself while it is spawned: players and NPCs alike, so none walks through a rock a client draws. It also
		/// gets its Core entity, unless its load already made one.
		/// </summary>

		public virtual void OnStartServer()
		{
			EnsureCoreLink(SimulationSide.Server);
			PropColliderStreamer.AddFocus(Transform != null ? Transform : transform, PropColliderStreamer.ServerRadius);
			CharacterParts.Forward(this, part => part.OnStartServer());
		}

		/// <summary>Stops streaming prop colliders round this character and ends its Core entity.</summary>
		public virtual void OnStopServer()
		{
			CharacterParts.Forward(this, part => part.OnStopServer());
			PropColliderStreamer.RemoveFocus(Transform != null ? Transform : transform);
			ReleaseCoreLink();
		}

		/// <summary>On a client (never the server's own copy), the character gets an entity in the client's Core world.</summary>
		public virtual void OnStartClient()
		{
			if (!IsServerStarted)
			{
				EnsureCoreLink(SimulationSide.Client);
				/* The owner predicts its own movement against the prop colliders round it, so it keeps the same ones the
				 * server keeps round it (ServerRadius), whatever the camera does. The camera's own focus (ClientRadius)
				 * follows Camera.main only: after a teleport or respawn, or with the camera away from the character or
				 * missing, the owner could walk through a rock the server collides with, and be corrected. */
				if (IsOwner)
				{
					PropColliderStreamer.AddFocus(Transform != null ? Transform : transform, PropColliderStreamer.ServerRadius);
					ownerPropFocus = true;
				}
			}
			// Ahead of the parts, which draw what it wears, rides and is.
			CarriedSnow.Begin(MeshRoot != null ? MeshRoot : transform);
			CharacterParts.Forward(this, part => part.OnStartClient());
		}

		/// <summary>
		/// Forwards a client-side ownership change to the character's parts: on a client that controls the character now or did
		/// before (<see cref="OnControllerChanged"/>).
		/// </summary>
		public virtual void OnOwnershipClient(Connection prevOwner)
		{
			CharacterParts.Forward(this, part => part.OnOwnershipClient(prevOwner));
		}

		/// <summary>True while this client keeps prop colliders round its own character (see OnStartClient).</summary>
		private bool ownerPropFocus;

		/// <summary>Ends the client's entity for this character.</summary>
		public virtual void OnStopClient()
		{
			CharacterParts.Forward(this, part => part.OnStopClient());
			if (!IsServerStarted)
			{
				ReleaseCoreLink();
				if (ownerPropFocus)
				{
					PropColliderStreamer.RemoveFocus(Transform != null ? Transform : transform);
					ownerPropFocus = false;
				}
			}
		}

		/// <summary>
		/// Drops the identity every character carries before the object returns to the pool.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why this lives on the base and not in each character.</b> <see cref="Flags"/> is
		/// per-spawn state — written by the load path, the spawn payload, and combat — and
		/// nothing rewrote it before the next occupant of a pool slot was already live. A
		/// recycled object that kept <see cref="CharacterFlags.IsDead"/> comes back dead, and one
		/// that lost <see cref="CharacterFlags.IsLoaded"/> is treated as still loading. <c>NPC</c>
		/// already cleared this for exactly that reason; players and pets did not, and the fix
		/// belongs where the field does.
		/// </para>
		/// <para>
		/// <b><see cref="ID"/> is deliberately left alone here.</b> For an <c>ISceneObject</c> —
		/// every NPC and pet — the ID is a <c>SceneObject</c> registry key that is meant to
		/// survive pool reuse: <c>SceneObject.Register</c> re-registering is a no-op precisely so
		/// a respawned NPC keeps the ID clients already hold, and the registry entry is only
		/// dropped on destroy. Zeroing it here would strand that entry and mint a second one on
		/// the next spawn. <c>PlayerCharacter</c>, whose ID is a database key issued per load and
		/// held in no such registry, clears its own.
		/// </para>
		/// <para>
		/// The client dictionary is keyed by <see cref="ID"/> and is pruned here for both — the
		/// same removal <c>OnDestroy</c> performs for the destroy path, and the reason subclasses
		/// no longer repeat it.
		/// </para>
		/// </remarks>
		/// <param name="asServer">True if called on the server, false if on the client.</param>
		public virtual void ResetState(bool asServer)
		{
#if !UNITY_SERVER
			ClientCharacters.Remove(ID);
#endif

			Flags = 0;
			CharacterParts.Forward(this, part => part.ResetState(asServer));
			// The next occupant of this pool slot gets a fresh entity, with fresh feature state.
			ReleaseCoreLink();
		}

		/// <summary>
		/// Registers a character behaviour implementation for all supported interfaces.
		/// Only interfaces derived from ICharacterBehaviour are registered.
		/// </summary>
		/// <param name="behaviour">The behaviour instance to register.</param>
		public void RegisterCharacterBehaviour(ICharacterBehaviour behaviour)
		{
			if (behaviour == null)
			{
				return;
			}

			// Once for the lifecycle calls, whatever interfaces it has (none, or several).
			if (!registeredBehaviours.Contains(behaviour))
			{
				registeredBehaviours.Add(behaviour);
			}

			// Iterate interfaces directly to avoid LINQ allocations.
			Type[] interfaces = behaviour.GetType().GetInterfaces();

			for (int i = 0; i < interfaces.Length; ++i)
			{
				Type iface = interfaces[i];
				if (iface == typeof(ICharacterBehaviour))
				{
					continue;
				}
				if (!typeof(ICharacterBehaviour).IsAssignableFrom(iface))
				{
					continue;
				}
				if (!Behaviours.ContainsKey(iface))
				{
					// Register the behaviour for this interface type.
					Behaviours.Add(iface, behaviour);

					int slot = BehaviourSlotFor(iface);
					if (slot >= behaviourSlots.Length)
					{
						Array.Resize(ref behaviourSlots, Math.Max(slot + 1, behaviourSlots.Length * 2));
					}
					behaviourSlots[slot] = behaviour;
					slottedBehaviourCount++;
				}
			}
		}

		/// <summary>
		/// Unregisters a character behaviour implementation for all supported interfaces.
		/// Removes the behaviour from the dictionary for each interface it implements.
		/// </summary>
		/// <param name="behaviour">The behaviour instance to unregister.</param>
		public void UnregisterCharacterBehaviour(ICharacterBehaviour behaviour)
		{
			if (behaviour == null)
			{
				return;
			}

			registeredBehaviours.Remove(behaviour);

			// Iterate interfaces directly to avoid LINQ allocations and only remove mappings
			// that still point to this behaviour (safer if mappings were overwritten).
			Type[] interfaces = behaviour.GetType().GetInterfaces();

			for (int i = 0; i < interfaces.Length; ++i)
			{
				Type iface = interfaces[i];
				if (iface == typeof(ICharacterBehaviour))
				{
					continue;
				}
				if (!typeof(ICharacterBehaviour).IsAssignableFrom(iface))
				{
					continue;
				}
				if (Behaviours.TryGetValue(iface, out ICharacterBehaviour existing) && existing == behaviour)
				{
					Behaviours.Remove(iface);

					int slot = BehaviourSlotFor(iface);
					if (slot < behaviourSlots.Length && ReferenceEquals(behaviourSlots[slot], behaviour))
					{
						behaviourSlots[slot] = null;
						slottedBehaviourCount--;
					}
				}
			}
		}

		/// <summary>
		/// Attempts to retrieve a registered character behaviour for the specified interface type, or a character part by its class.
		/// </summary>
		/// <typeparam name="T">The interface type to retrieve, or a character part's class (looked up on the GameObject).</typeparam>
		/// <param name="control">The behaviour instance if found, otherwise null.</param>
		/// <returns>True if the behaviour is found; otherwise, false.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour
		{
			control = Lookup<T>();
			return control != null;
		}

		/// <summary>
		/// Retrieves a registered character behaviour for the specified interface type, or null if not found.
		/// </summary>
		/// <typeparam name="T">The interface type to retrieve.</typeparam>
		/// <returns>The behaviour instance if found; otherwise, null.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public T Get<T>() where T : class, ICharacterBehaviour
		{
			return Lookup<T>();
		}

		/// <summary>
		/// The behaviour registered for <typeparamref name="T"/>, or null: the slot first, and the dictionary
		/// only when something seeded it outside <see cref="RegisterCharacterBehaviour"/>.
		/// </summary>
		/// <remarks>
		/// Behaviours are registered under their interfaces. A class (a character part such as a controller a module adds
		/// with AddComponent) has no slot and is looked up on the character's GameObject instead, which is slower: prefer
		/// the interface on hot paths.
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private T Lookup<T>() where T : class, ICharacterBehaviour
		{
			int slot = BehaviourSlot<T>.Index;
			if (slot < 0)
			{
				return GetComponent<T>();
			}

			ICharacterBehaviour[] slots = behaviourSlots;
			if (slot < slots.Length)
			{
				ICharacterBehaviour held = slots[slot];
				if (held != null)
				{
					return held as T;
				}
			}

			if (Behaviours.Count != slottedBehaviourCount && Behaviours.TryGetValue(typeof(T), out ICharacterBehaviour seeded))
			{
				return seeded as T;
			}
			return null;
		}
	}
}