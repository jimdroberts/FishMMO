using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Client;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Server;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a character forwards its network lifecycle to (<see cref="CharacterParts.Forward"/>): every
	/// <see cref="CharacterPart"/>, every <see cref="CharacterPart{TComponent}"/> and every <see cref="CharacterBehaviour"/>.
	/// </summary>
	public interface ICharacterPart
	{
		/// <summary>Records the character's <c>IsServerStarted</c> for the part's per-tick reads; called before each lifecycle call.</summary>
		void NoteNetworkRole(bool serverStarted);

		/// <summary>Both peers: the character's network object started.</summary>
		void OnStartNetwork();

		/// <summary>Both peers: the character's network object is stopping.</summary>
		void OnStopNetwork();

		/// <summary>Client: the character started on this client.</summary>
		void OnStartClient();

		/// <summary>Client: the character is stopping on this client.</summary>
		void OnStopClient();

		/// <summary>Client: the character's controller changed on a client that controls it now or did before.</summary>
		void OnOwnershipClient(Connection prevOwner);

		/// <summary>Server: the character started on the server.</summary>
		void OnStartServer();

		/// <summary>Server: the character is stopping on the server.</summary>
		void OnStopServer();

		/// <summary>The character's system unlinked: it is being reset for reuse from the pool.</summary>
		void ResetState(bool asServer);
	}

	/// <summary>
	/// A module's piece of a character, added when the character wakes rather than authored on its prefab, so removing the
	/// module removes the piece and leaves every prefab whole (no missing script, no gap in the object's behaviour list).
	/// </summary>
	/// <remarks>
	/// <para>Declared with <c>[assembly: CharacterPart(typeof(MyPart), typeof(IPlayerCharacter))]</c>: every character that is
	/// (or derives from, or implements) the second type gets one, on every peer, in <c>BaseCharacter.Awake</c> before the
	/// character's behaviours are initialised, so it is found by <see cref="ICharacter.TryGet{T}"/> like any behaviour.</para>
	/// <para>It is not networked itself: it talks over messages, and a part with replicated state is a
	/// <see cref="CharacterPart{TComponent}"/> instead. The character forwards its lifecycle: <see cref="OnStartServer"/>,
	/// <see cref="OnStopServer"/>, <see cref="ResetState"/> (pooling), and <see cref="OnStartCharacter"/>/<see cref="OnStopCharacter"/>
	/// on the client as for every behaviour.</para>
	/// </remarks>
	public abstract class CharacterPart : MonoBehaviour, ICharacterBehaviour, ICharacterPart
	{
		/// <summary>The character this part belongs to.</summary>
		public ICharacter Character { get; private set; }

		/// <summary>The character as a player, or null.</summary>
		public IPlayerCharacter PlayerCharacter { get; private set; }

		/// <summary>The character's network behaviour, whose network state the part reads.</summary>
		/// <remarks>
		/// The getters below check it by reference, not with Unity's destroyed-object check: a part lives on its character's
		/// GameObject, so the two are destroyed together, and the engine check cost a call on every read (the server's
		/// controllers read <see cref="IsServerStarted"/> every tick).
		/// </remarks>
		protected BaseCharacter Host { get; private set; }

		public bool Initialized { get; private set; }

		protected NetworkSystemObject NetworkObject => NetworkObjectOverride is not null ? NetworkObjectOverride : (Host is not null ? Host.NetworkObject : null);

		/// <summary>
		/// Tests only: the network object a part with no spawned character answers with (an owner-shaped payload written by
		/// a part built outside a live session).
		/// </summary>
		internal NetworkSystemObject NetworkObjectOverride { get; set; }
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

		/// <summary>
		/// <see cref="IsServerStarted"/> as it stood at the character's latest network lifecycle call: for the per-tick paths
		/// (a replicate), which read it every tick, not for lifecycle code.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The live answer walks the character, its network object and its network manager on every read; a server's
		/// controllers read it several times a tick for every character. This one is a field.
		/// </para>
		/// <para>
		/// It is the live answer wherever a tick can run. The character notes it on every lifecycle call it forwards
		/// (<see cref="CharacterParts.Forward"/>: network, server and client start and stop, ownership, and the pool's reset),
		/// before the part hears the call. The live answer changes only when this peer's server starts or stops, and a stop
		/// despawns every object the server holds, which forwards <see cref="OnStopServer"/> (noted with the server already
		/// stopped) before any tick can run again; a start reaches a character only through its spawn, which forwards
		/// <see cref="OnStartNetwork"/>. A host's own characters are noted on both halves, and a pooled character again on
		/// its next spawn. Lifecycle code itself keeps the live <see cref="IsServerStarted"/>: inside a server's shutdown,
		/// a character not yet stopped still holds the noted answer while the live one has already turned.
		/// </para>
		/// <para>
		/// Until a first note (a part that never heard a lifecycle call, such as one built by a test), it is the live answer.
		/// </para>
		/// </remarks>
		protected bool IsServerStartedOnTick => notedServerRole == 0 ? IsServerStarted : notedServerRole == NotedServer && Host is not null;

		/// <summary>The role <see cref="NoteNetworkRole"/> recorded: 0 when none was, else <see cref="NotedServer"/> or <see cref="NotedNotServer"/>.</summary>
		private byte notedServerRole;
		private const byte NotedServer = 1;
		private const byte NotedNotServer = 2;

		/// <summary>
		/// Records the character's <c>IsServerStarted</c> for <see cref="IsServerStartedOnTick"/>; called by
		/// <see cref="CharacterParts.Forward"/> before each lifecycle call.
		/// </summary>
		/// <param name="serverStarted">The character's live answer, read once for all of its parts.</param>
		internal void NoteNetworkRole(bool serverStarted)
		{
			// The character's answer as given; a part with no host yet answers false when read, as IsServerStarted does.
			notedServerRole = serverStarted ? NotedServer : NotedNotServer;
		}

		void ICharacterPart.NoteNetworkRole(bool serverStarted) => NoteNetworkRole(serverStarted);

		/// <summary>Unity Awake: runs as the character adds the part (in its own Awake), before InitializeOnce.</summary>
		protected void Awake()
		{
			OnAwake();
		}

		/// <summary>Early setup, before InitializeOnce: the character is not set yet.</summary>
		public virtual void OnAwake() { }

		/// <summary>The connection that controls the character (<see cref="ICharacter.Owner"/>).</summary>
		protected Connection Owner => Host is not null ? Host.Owner : null;

		public void InitializeOnce(ICharacter character)
		{
			if (Initialized || character == null)
			{
				return;
			}
			Initialized = true;
			Character = character;
			PlayerCharacter = character as IPlayerCharacter;
			Host = character as BaseCharacter;
			Character.RegisterCharacterBehaviour(this);
			InitializeOnce();
		}

		/// <summary>Called once, when the character initialises its behaviours.</summary>
		public virtual void InitializeOnce() { }

		private void OnDestroy()
		{
			OnDestroying();
			Character?.UnregisterCharacterBehaviour(this);
			Character = null;
			PlayerCharacter = null;
			Host = null;
			notedServerRole = 0;
		}

		public virtual void OnDestroying() { }

		/// <summary>Client: the character started (players: after the payload; see <c>PlayerCharacter</c>).</summary>
		public virtual void OnStartCharacter() { }

		/// <summary>Client: the character is stopping.</summary>
		public virtual void OnStopCharacter() { }

		/// <summary>Both peers: the character's network object started (a NetworkBehaviour's OnStartNetwork).</summary>
		public virtual void OnStartNetwork() { }

		/// <summary>Both peers: the character's network object is stopping (a NetworkBehaviour's OnStopNetwork).</summary>
		public virtual void OnStopNetwork() { }

		/// <summary>Client: the character started on this client (forwarded by the character, after its own start).</summary>
		public virtual void OnStartClient() { }

		/// <summary>Client: the character is stopping on this client (forwarded before the character's own stop).</summary>
		public virtual void OnStopClient() { }

		/// <summary>Client: the character's owner changed on this client (forwarded by the character).</summary>
		public virtual void OnOwnershipClient(Connection prevOwner) { }

		/// <summary>Server: the character started on the server.</summary>
		public virtual void OnStartServer() { }

		/// <summary>Server: the character is stopping on the server.</summary>
		public virtual void OnStopServer() { }

		/// <summary>The character is being reset for reuse from the pool.</summary>
		public virtual void ResetState(bool asServer) { }
	}

	/// <summary>
	/// A <see cref="CharacterPart"/> with replicated state: a module's piece of a character whose state lives in its own
	/// component, <typeparamref name="TComponent"/>, on a system of its own in the character's group.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Added at wake like every part (<see cref="CharacterParts.Attach"/>), after the character's own system exists, so it links
	/// <see cref="SystemLink.Self"/> (set before its base <c>Awake</c>, so every peer chooses alike). The character forwards it the
	/// same lifecycle as a <see cref="CharacterPart"/>, and it has the same proxies onto the character.
	/// </para>
	/// <para>
	/// <b>State.</b> The server writes the component's members; a client reacts to its own component's
	/// <see cref="NetworkComponent.OnMembersChanged"/> (a spawn reports <see cref="ulong.MaxValue"/>, every member), never to the
	/// character's <see cref="OnStartClient"/>, since its system may link after the character's. Owner-only state goes in an
	/// <c>[Audience(ComponentAudience.ControllerOnly)]</c> layer of the component, observer state in an <c>Observers</c> (or
	/// <c>ObserversExceptController</c>) layer, and the component rejects client writes (<see cref="IMemberWriteValidator{T0}"/>).
	/// </para>
	/// </remarks>
	/// <typeparam name="TComponent">The part's component.</typeparam>
	public abstract class CharacterPart<TComponent> : NucleusBehaviour<TComponent>, ICharacterBehaviour, ICharacterPart where TComponent : NetworkComponent, new()
	{
		/// <summary>The character this part belongs to.</summary>
		public ICharacter Character { get; private set; }

		/// <summary>The character as a player, or null.</summary>
		public IPlayerCharacter PlayerCharacter { get; private set; }

		/// <summary>The character, whose network state the part reads (see <see cref="CharacterPart"/>).</summary>
		protected BaseCharacter Host { get; private set; }

		public bool Initialized { get; private set; }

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

		/// <summary><see cref="CharacterPart.IsServerStartedOnTick"/>: the character's server role as of its latest lifecycle call.</summary>
		protected bool IsServerStartedOnTick => notedServerRole == 0 ? IsServerStarted : notedServerRole == NotedServer && Host is not null;

		private byte notedServerRole;
		private const byte NotedServer = 1;
		private const byte NotedNotServer = 2;

		void ICharacterPart.NoteNetworkRole(bool serverStarted)
		{
			notedServerRole = serverStarted ? NotedServer : NotedNotServer;
		}

		/// <summary>
		/// False while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/> takes the
		/// character from the pool, so the part's own system waits unstarted for <see cref="PersistentPool.Spawn"/> with the
		/// character's.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>
		/// Unity Awake: runs as the character adds the part (in its own Awake), before InitializeOnce. Chooses a system of the
		/// part's own before its base declares it.
		/// </summary>
		protected override void Awake()
		{
			TrySetSystemLink(SystemLink.Self);
			base.Awake();
			OnAwake();
		}

		/// <summary>Early setup, before InitializeOnce: the character is not set yet.</summary>
		public virtual void OnAwake() { }

		/// <summary>The connection that controls the character (<see cref="ICharacter.Owner"/>).</summary>
		protected Connection Owner => Host is not null ? Host.Owner : null;

		public void InitializeOnce(ICharacter character)
		{
			if (Initialized || character == null)
			{
				return;
			}
			Initialized = true;
			Character = character;
			PlayerCharacter = character as IPlayerCharacter;
			Host = character as BaseCharacter;
			Character.RegisterCharacterBehaviour(this);
			InitializeOnce();
		}

		/// <summary>Called once, when the character initialises its behaviours.</summary>
		public virtual void InitializeOnce() { }

		protected override void OnDestroy()
		{
			base.OnDestroy();
			OnDestroying();
			Character?.UnregisterCharacterBehaviour(this);
			Character = null;
			PlayerCharacter = null;
			Host = null;
			notedServerRole = 0;
		}

		public virtual void OnDestroying() { }

		/// <summary>Client: the character started (players: after its spawn state is read; see <c>PlayerCharacter</c>).</summary>
		public virtual void OnStartCharacter() { }

		/// <summary>Client: the character is stopping.</summary>
		public virtual void OnStopCharacter() { }

		/// <summary>Both peers: the character's network object started.</summary>
		public virtual void OnStartNetwork() { }

		/// <summary>Both peers: the character's network object is stopping.</summary>
		public virtual void OnStopNetwork() { }

		/// <summary>Client: the character started on this client (forwarded by the character, after its own start).</summary>
		public virtual void OnStartClient() { }

		/// <summary>Client: the character is stopping on this client (forwarded before the character's own stop).</summary>
		public virtual void OnStopClient() { }

		/// <summary>Client: the character's owner changed on this client (forwarded by the character).</summary>
		public virtual void OnOwnershipClient(Connection prevOwner) { }

		/// <summary>Server: the character started on the server.</summary>
		public virtual void OnStartServer() { }

		/// <summary>Server: the character is stopping on the server.</summary>
		public virtual void OnStopServer() { }

		/// <summary>The character is being reset for reuse from the pool.</summary>
		public virtual void ResetState(bool asServer) { }
	}

	/// <summary>Declares a <see cref="CharacterPart"/> and which characters get it.</summary>
	[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
	public sealed class CharacterPartAttribute : Attribute
	{
		/// <summary>The part's type (a <see cref="CharacterPart"/>).</summary>
		public Type PartType { get; }

		/// <summary>Characters that are this type (class or interface) get the part, for example <c>IPlayerCharacter</c>.</summary>
		public Type AppliesTo { get; }

		public CharacterPartAttribute(Type partType, Type appliesTo)
		{
			PartType = partType;
			AppliesTo = appliesTo;
		}
	}

	/// <summary>The declared <see cref="CharacterPart"/>s, found in the loaded assemblies, and the character's use of them.</summary>
	public static class CharacterParts
	{
		private struct Declaration
		{
			public Type Part;
			public Type AppliesTo;
		}

		private static List<Declaration> declarations;
		private static readonly object gate = new object();

		/// <summary>A stable payload id for a part, from a name that never changes (FNV-1a; never 0).</summary>
		public static uint IdOf(string name)
		{
			uint hash = 2166136261u;
			foreach (char c in name ?? string.Empty)
			{
				hash = (hash ^ c) * 16777619u;
			}
			return hash == 0u ? 1u : hash;
		}

		/// <summary>The part types a character of <paramref name="characterType"/> gets, in a fixed order.</summary>
		public static IEnumerable<Type> PartsFor(Type characterType)
		{
			foreach (Declaration declaration in Declarations())
			{
				if (declaration.AppliesTo == null || declaration.AppliesTo.IsAssignableFrom(characterType))
				{
					yield return declaration.Part;
				}
			}
		}

		/// <summary>Adds the parts <paramref name="character"/> should have and does not (called from its Awake).</summary>
		public static void Attach(BaseCharacter character)
		{
			if (character == null)
			{
				return;
			}
			foreach (Type part in PartsFor(character.GetType()))
			{
				if (character.GetComponent(part) == null)
				{
					character.gameObject.AddComponent(part);
				}
			}
		}

		/// <summary>The character's parts, in the order they were added.</summary>
		public static void Collect(BaseCharacter character, List<CharacterPart> results)
		{
			results.Clear();
			if (character != null)
			{
				character.GetComponents(results);
			}
		}

		/// <summary>
		/// Forwards a lifecycle call to every part of the character (and every <see cref="CharacterBehaviour"/>: every
		/// <see cref="ICharacterPart"/> on it), after noting the character's server role on each
		/// (<see cref="CharacterPart.IsServerStartedOnTick"/>).
		/// </summary>
		public static void Forward(BaseCharacter character, Action<ICharacterPart> call)
		{
			List<ICharacterPart> parts = Scratch();
			if (character != null)
			{
				character.GetComponents(parts);
			}
			// Read once for every part. A character with no network object yet (one stood up outside a session) has no live
			// answer to give; nothing ticks it either, and false is what a part with no host answers.
			bool serverStarted = character is not null && character.NetworkObject is not null && character.IsServerStarted;
			foreach (ICharacterPart part in parts)
			{
				part.NoteNetworkRole(serverStarted);
				try
				{
					call(part);
				}
				catch (Exception ex)
				{
					Log.Error("CharacterParts", $"{part.GetType().Name} threw during a lifecycle call.", ex);
				}
			}
			Release(parts);
		}

		private static List<ICharacterPart> Scratch()
		{
			// Lifecycle calls can nest (a part spawning something); each level gets its own list.
			return scratchLists.Count > 0 ? scratchLists.Pop() : new List<ICharacterPart>(16);
		}

		/// <summary>Lists handed back by <see cref="Release"/>, as many as calls have nested. Main thread only, as every caller is.</summary>
		private static readonly Stack<List<ICharacterPart>> scratchLists = new Stack<List<ICharacterPart>>();

		/// <summary>Hands back a list from <see cref="Scratch"/>. One a throwing part kept is simply collected.</summary>
		private static void Release(List<ICharacterPart> parts)
		{
			parts.Clear();
			scratchLists.Push(parts);
		}

		private static List<Declaration> Declarations()
		{
			List<Declaration> current = declarations;
			if (current != null)
			{
				return current;
			}
			lock (gate)
			{
				declarations ??= Discover();
				return declarations;
			}
		}

		private static List<Declaration> Discover()
		{
			var found = new List<Declaration>();
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				object[] attributes;
				try
				{
					attributes = assembly.GetCustomAttributes(typeof(CharacterPartAttribute), false);
				}
				catch
				{
					continue;
				}
				foreach (CharacterPartAttribute attribute in attributes)
				{
					if (attribute.PartType == null || !typeof(ICharacterPart).IsAssignableFrom(attribute.PartType) || !typeof(Component).IsAssignableFrom(attribute.PartType) || attribute.PartType.IsAbstract)
					{
						continue;
					}
					found.Add(new Declaration { Part = attribute.PartType, AppliesTo = attribute.AppliesTo });
				}
			}
			// A fixed order on every peer: component order (and so each part's system) must agree.
			found.Sort((a, b) => string.CompareOrdinal(a.Part.FullName, b.Part.FullName));
			return found;
		}
	}
}
