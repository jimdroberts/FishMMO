using FishNet.Object;
using FishNet.Utility.Extension;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FishMMO.Logging;
using FishMMO.Shared.Core;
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
	/// </remarks>
	[RequireComponent(typeof(NetworkObject))]
	[RequireComponent(typeof(NetworkTransformDistanceLod))]
	public abstract class BaseCharacter : NetworkBehaviour, ICharacter, IEntityLinked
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
		/// This character's parts as <see cref="CharacterParts.WritePayload"/> last found them, kept between spawn writes
		/// (one per observer); valid while <see cref="PartsKept"/>. Owned by <see cref="CharacterParts"/>.
		/// </summary>
		internal readonly List<CharacterPart> KeptParts = new List<CharacterPart>();

		/// <summary>True while <see cref="KeptParts"/> is this character's parts; cleared whenever they may have changed.</summary>
		internal bool PartsKept;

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
		public long ID { get; set; }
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
		/// The current local TimeManager tick for this character's context.
		/// Exposed as a convenience for callers that need the absolute tick.
		/// </summary>
		public uint LocalTick
		{
			get { return base.TimeManager != null ? base.TimeManager.LocalTick : 0u; }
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
		public int Flags { get; set; }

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

#if !UNITY_SERVER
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
				// Remove previous child models except for labels, special points and the equipment root (made once, in
				// EquipmentVisualController.OnStartCharacter, before a model that loads late arrives, and never remade).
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
				modelInstance.transform.SetLocalPositionRotationAndScale(Vector3.zero, Quaternion.identity, Vector3.one);

				/* The instantiated model arrives on the layer its prefab was authored with —
				 * Default — because Instantiate copies the prefab's layers and never inherits the
				 * new parent's. Moving the whole hierarchy to the character visual layer is what
				 * lets the equipment preview's camera, which culls to that layer alone, see the
				 * body at all. Done after SetParent so the model is already in place if a
				 * behaviour below looks at it. */
				ApplyVisualLayer(modelInstance);

				NotifyModelReady();

				Log.Debug("BaseCharacter", $"Setting Child model to identity. {modelInstance.transform.position}");
			});
		}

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
		/// Unity Awake callback. Initializes core references, sets layer, and initializes all attached character behaviours.
		/// </summary>
		void Awake()
		{
			Transform = transform;
			GameObject = this.gameObject;
			Collider = this.gameObject.GetComponent<Collider>();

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
		}

		/// <summary>
		/// Called after all CharacterBehaviours have called InitializeOnce. Override for custom initialization logic.
		/// </summary>
		/// <remarks>
		/// It used to add a FishNet NetworkAnimator here for "animation sync". A NetworkBehaviour added at runtime is never
		/// registered with its NetworkObject, and its Animator (looked for on this root) was always null, so it synced
		/// nothing. Every client animates every character from what it sees instead (<see cref="CharacterAnimationController"/>).
		/// </remarks>
		public virtual void OnAwake()
		{
		}

		/// <summary>
		/// Unity OnDestroy callback. Calls OnDestroying for cleanup and removes the character from the client-side dictionary.
		/// </summary>
		void OnDestroy()
		{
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
			if (CharacterLinks.TryCreate(base.NetworkManager, side, CoreArchetype, this, out EntityLink link))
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
		public override void OnStartNetwork()
		{
			base.OnStartNetwork();
			CharacterParts.Forward(this, part => part.OnStartNetwork());
		}

		/// <summary>Forwards the network stop to the character's parts (both peers).</summary>
		public override void OnStopNetwork()
		{
			CharacterParts.Forward(this, part => part.OnStopNetwork());
			base.OnStopNetwork();
		}

		/// <summary>
		/// On the server, every character keeps the scene's prop colliders (trees, rocks, boulders) streamed in round
		/// itself while it is spawned: players and NPCs alike, so none walks through a rock a client draws. It also
		/// gets its Core entity, unless its load already made one.
		/// </summary>

		public override void OnStartServer()
		{
			base.OnStartServer();
			EnsureCoreLink(SimulationSide.Server);
			PropColliderStreamer.AddFocus(Transform != null ? Transform : transform, PropColliderStreamer.ServerRadius);
			CharacterParts.Forward(this, part => part.OnStartServer());
		}

		/// <summary>Stops streaming prop colliders round this character and ends its Core entity.</summary>
		public override void OnStopServer()
		{
			CharacterParts.Forward(this, part => part.OnStopServer());
			PropColliderStreamer.RemoveFocus(Transform != null ? Transform : transform);
			ReleaseCoreLink();
			base.OnStopServer();
		}

		/// <summary>On a client (never the server's own copy), the character gets an entity in the client's Core world.</summary>
		public override void OnStartClient()
		{
			base.OnStartClient();
			if (!base.IsServerStarted)
			{
				EnsureCoreLink(SimulationSide.Client);
				/* The owner predicts its own movement against the prop colliders round it, so it keeps the same ones the
				 * server keeps round it (ServerRadius), whatever the camera does. The camera's own focus (ClientRadius)
				 * follows Camera.main only: after a teleport or respawn, or with the camera away from the character or
				 * missing, the owner could walk through a rock the server collides with, and be corrected. */
				if (base.IsOwner)
				{
					PropColliderStreamer.AddFocus(Transform != null ? Transform : transform, PropColliderStreamer.ServerRadius);
					ownerPropFocus = true;
				}
			}
			CharacterParts.Forward(this, part => part.OnStartClient());
		}

		/// <summary>Forwards a client-side ownership change to the character's parts.</summary>
		public override void OnOwnershipClient(FishNet.Connection.NetworkConnection prevOwner)
		{
			base.OnOwnershipClient(prevOwner);
			CharacterParts.Forward(this, part => part.OnOwnershipClient(prevOwner));
		}

		/// <summary>True while this client keeps prop colliders round its own character (see OnStartClient).</summary>
		private bool ownerPropFocus;

		/// <summary>Ends the client's entity for this character.</summary>
		public override void OnStopClient()
		{
			CharacterParts.Forward(this, part => part.OnStopClient());
			if (!base.IsServerStarted)
			{
				ReleaseCoreLink();
				if (ownerPropFocus)
				{
					PropColliderStreamer.RemoveFocus(Transform != null ? Transform : transform);
					ownerPropFocus = false;
				}
			}
			base.OnStopClient();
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
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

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
		/// Attempts to retrieve a registered character behaviour for the specified interface type.
		/// </summary>
		/// <typeparam name="T">The interface type to retrieve.</typeparam>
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
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private T Lookup<T>() where T : class, ICharacterBehaviour
		{
			int slot = BehaviourSlot<T>.Index;
			if (slot < 0)
			{
				throw new UnityException($"{typeof(T).Name} must be an interface.");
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