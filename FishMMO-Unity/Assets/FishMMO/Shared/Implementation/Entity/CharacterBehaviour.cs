using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Client;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Server;

namespace FishMMO.Shared
{
	/// <summary>
	/// Abstract base class for character-related behaviours attached to networked characters.
	/// Handles initialization, registration, and lifecycle events for character behaviours.
	/// </summary>
	/// <remarks>
	/// A <see cref="NucleusBehaviour"/> that adopts the character's first system (it declares no components). Its network
	/// lifecycle comes from the character, as a part's does (<see cref="CharacterParts.Forward"/>), under FishMMO's names:
	/// its own hooks may be raised before the character has initialised its behaviours, so they are not used for it.
	/// </remarks>
	public abstract class CharacterBehaviour : NucleusBehaviour, ICharacterBehaviour, ICharacterPart
	{
		/// <summary>
		/// Reference to the character this behaviour is attached to.
		/// </summary>
		public ICharacter Character { get; protected set; }
		/// <summary>
		/// Reference to the player character, if applicable.
		/// </summary>
		public IPlayerCharacter PlayerCharacter { get; protected set; }
		/// <summary>
		/// True if this behaviour has been initialized for its character.
		/// </summary>
		public bool Initialized { get; private set; }

		/// <summary>
		/// Initializes this behaviour for the specified character, registers it, and calls custom initialization.
		/// Only runs once per behaviour instance.
		/// </summary>
		/// <param name="character">The character to initialize for.</param>
		public void InitializeOnce(ICharacter character)
		{
			if (Initialized || character == null)
				return;

			Initialized = true;
			Character = character;
			PlayerCharacter = character as IPlayerCharacter;
			Host = character as BaseCharacter;
			Character.RegisterCharacterBehaviour(this);

			InitializeOnce();
		}

		/// <summary>
		/// Called after registration for custom initialization logic. Override in derived classes.
		/// </summary>
		public virtual void InitializeOnce() { }

		/// <summary>The character, whose network state the behaviour reads (as a part does).</summary>
		protected BaseCharacter Host { get; private set; }

		protected NetworkSystemObject NetworkObject => Host is not null ? Host.NetworkObject : null;
		protected bool IsOwner => Host is not null && Host.IsOwner;
		protected bool IsServerInitialized => Host is not null && Host.IsServerInitialized;
		protected bool IsServerStarted => Host is not null && Host.IsServerStarted;
		protected bool IsClientInitialized => Host is not null && Host.IsClientInitialized;
		protected bool IsClientStarted => Host is not null && Host.IsClientStarted;
		protected CoreManager NetworkManager => Host is not null ? Host.NetworkManager : null;
		protected bool IsSpawned => Host is not null && Host.IsSpawned;
		protected ClientManager ClientManager => Host is not null ? Host.ClientManager : null;
		protected ServerManager ServerManager => Host is not null ? Host.ServerManager : null;
		protected NetworkLoopManager NetworkLoopManager => Host is not null ? Host.NetworkLoopManager : null;

		/// <summary>The connection that controls the character (<see cref="ICharacter.Owner"/>).</summary>
		protected Connection Owner => Host is not null ? Host.Owner : null;

		/// <summary>
		/// Unity Awake callback. Called before InitializeOnce; character reference will not be set yet.
		/// Use for early setup logic.
		/// </summary>
		protected override void Awake()
		{
			base.Awake();
			OnAwake();
		}

		/// <summary>
		/// Called before InitializeOnce, character will not be set yet. Override for early setup.
		/// </summary>
		public virtual void OnAwake() { }

		/// <summary>
		/// Unity OnDestroy callback. Unregisters this behaviour from its character and calls custom cleanup.
		/// </summary>
		protected override void OnDestroy()
		{
			base.OnDestroy();
			OnDestroying();
			if (Character != null)
			{
				Character.UnregisterCharacterBehaviour(this);
			}
			Character = null;
			PlayerCharacter = null;
			Host = null;
		}

		/// <summary>
		/// Called during OnDestroy for custom cleanup logic. Override in derived classes.
		/// </summary>
		public virtual void OnDestroying() { }

		/// <summary>
		/// Called after Character.OnStartClient. Use this for local client initialization.
		/// </summary>
		public virtual void OnStartCharacter() { }

		/// <summary>
		/// Called right before Character.OnStopClient. Use this for local client cleanup.
		/// </summary>
		public virtual void OnStopCharacter() { }

		void ICharacterPart.NoteNetworkRole(bool serverStarted) { }

		/// <summary>Both peers: the character's network object started (forwarded by the character).</summary>
		public virtual void OnStartNetwork() { }

		/// <summary>Both peers: the character's network object is stopping (forwarded by the character).</summary>
		public virtual void OnStopNetwork() { }

		/// <summary>Client: the character started on this client (forwarded by the character, after its own start).</summary>
		public virtual void OnStartClient() { }

		/// <summary>Client: the character is stopping on this client (forwarded before the character's own stop).</summary>
		public virtual void OnStopClient() { }

		/// <summary>Client: the character's controller changed on a client that controls it now or did before.</summary>
		public virtual void OnOwnershipClient(Connection prevOwner) { }

		/// <summary>Server: the character started on the server (forwarded by the character).</summary>
		public virtual void OnStartServer() { }

		/// <summary>Server: the character is stopping on the server (forwarded by the character).</summary>
		public virtual void OnStopServer() { }

		/// <summary>The character's system unlinked: the behaviour is being reset for reuse from the pool.</summary>
		public virtual void ResetState(bool asServer) { }
	}
}