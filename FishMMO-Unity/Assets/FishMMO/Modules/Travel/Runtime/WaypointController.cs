using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using WaypointControllerComponentFlags = FishMMO.Shared.WaypointControllerComponent.WaypointControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// Holds the waypoints a character has discovered, per scene, and moves them between the
	/// server and the owner client.
	/// </summary>
	/// <remarks>
	/// <para><b>Server.</b> <see cref="Unlock"/> is called by <see cref="UnlockWaypointAction"/> and
	/// <see cref="GrantWaypointAction"/>; it raises <see cref="IWaypointController.OnWaypointUnlocked"/>,
	/// which the interactable system answers by persisting the page. The
	/// load path installs rows through <see cref="Restore"/>; the save path drains
	/// <see cref="CollectDirtyPages"/> and confirms with <see cref="MarkPersisted"/>.</para>
	/// <para><b>Owner client.</b> The owner-only members of <see cref="WaypointControllerComponent"/> carry the server's
	/// <see cref="WaypointTravelPolicy"/> and the whole record (an observer receives none of it, since which towns a
	/// stranger has visited is nobody's business); every unlock the server makes is written to them. The three
	/// travel messages are turned into the static events the map listens to.</para>
	/// </remarks>
	public class WaypointController : CharacterPart<WaypointControllerComponent>, IWaypointController
	{
		private readonly Dictionary<string, WaypointUnlockMask> scenes = new Dictionary<string, WaypointUnlockMask>();

		/// <summary>The server's origin rule as received in the owner's members. Unused on the server.</summary>
		private WaypointTravelPolicy receivedTravelPolicy = WaypointTravelPolicy.Default;

		/// <inheritdoc />
		public WaypointTravelPolicy TravelPolicy => IsServerInitialized ? WaypointTravelPolicy.Server : receivedTravelPolicy;

		/// <inheritdoc />
		public IReadOnlyCollection<string> UnlockedScenes => scenes.Keys;

		/// <summary>
		/// Clears the record. The object is pooled; a respawned character must not inherit the
		/// previous occupant's discoveries.
		/// </summary>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			scenes.Clear();
			receivedTravelPolicy = WaypointTravelPolicy.Default;
		}

		/// <inheritdoc />
		/// <inheritdoc />
		public void RequestTravel(string sceneName, int waypointIndex)
		{
#if !UNITY_SERVER
			if (NucleusUnity.CoreManager == null || !NucleusUnity.CoreManager.TransportManager.IsClientStarted)
			{
				return;
			}
			if (NucleusUnity.CoreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				serverConnection.SendMessage(Channel.Reliable, new WaypointTravelRequestBroadcast()
				{
					SceneName = sceneName,
					WaypointIndex = waypointIndex,
				});
			}
#endif
		}

		public bool IsUnlocked(string sceneName, int waypointIndex)
		{
			return !string.IsNullOrEmpty(sceneName) &&
				scenes.TryGetValue(sceneName, out WaypointUnlockMask mask) &&
				mask.Contains(waypointIndex);
		}

		/// <inheritdoc />
		public bool Unlock(string sceneName, int waypointIndex)
		{
			if (string.IsNullOrEmpty(sceneName) || !WaypointUnlockMask.IsValidIndex(waypointIndex))
			{
				return false;
			}

			if (!scenes.TryGetValue(sceneName, out WaypointUnlockMask mask))
			{
				mask = new WaypointUnlockMask();
				scenes[sceneName] = mask;
			}

			if (!mask.Add(waypointIndex))
			{
				return false;
			}

			int page = WaypointUnlockMask.PageOf(waypointIndex);
			WritePage(sceneName, page, mask.GetPage(page));
			IWaypointController.OnWaypointUnlocked?.Invoke(Character, sceneName, waypointIndex);
			return true;
		}

		/// <inheritdoc />
		public void Restore(string sceneName, int page, ulong mask)
		{
			if (string.IsNullOrEmpty(sceneName) || mask == 0 || page < 0 || page >= WaypointUnlockMask.MaxPages)
			{
				return;
			}

			if (!scenes.TryGetValue(sceneName, out WaypointUnlockMask set))
			{
				set = new WaypointUnlockMask();
				scenes[sceneName] = set;
			}
			set.Restore(page, mask);
			WritePage(sceneName, page, set.GetPage(page));
		}

		/// <inheritdoc />
		public void CollectDirtyPages(List<WaypointPageSnapshot> results)
		{
			if (results == null)
			{
				return;
			}
			foreach (KeyValuePair<string, WaypointUnlockMask> scene in scenes)
			{
				scene.Value.CollectDirtyPages(scene.Key, results);
			}
		}

		/// <inheritdoc />
		public void MarkPersisted(string sceneName, int page, ulong writtenMask)
		{
			if (!string.IsNullOrEmpty(sceneName) && scenes.TryGetValue(sceneName, out WaypointUnlockMask mask))
			{
				mask.MarkPersisted(page, writtenMask);
			}
		}

		/// <summary>
		/// Number of unlocked waypoints across every scene. Diagnostics and tests.
		/// </summary>
		public int CountUnlocked()
		{
			int count = 0;
			foreach (WaypointUnlockMask mask in scenes.Values)
			{
				for (int page = 0; page < mask.PageCount; ++page)
				{
					ulong bits = mask.GetPage(page);
					while (bits != 0)
					{
						bits &= bits - 1;
						++count;
					}
				}
			}
			return count;
		}

		#region State

		/// <summary>
		/// Server: the opening values of the owner's members, which the spawn payload carried: the rule the map should show
		/// and every page restored before the start. The character forwards its server start, after this part's own system
		/// has started.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();
			WriteTravelPolicy(WaypointTravelPolicy.Server);
			foreach (KeyValuePair<string, WaypointUnlockMask> scene in scenes)
			{
				for (int page = 0; page < scene.Value.PageCount; ++page)
				{
					WritePage(scene.Key, page, scene.Value.GetPage(page));
				}
			}
		}

		/// <summary>
		/// Server: writes the rule the owner's map should show. Owner only: it is about travel, which only the owner does.
		/// </summary>
		private void WriteTravelPolicy(in WaypointTravelPolicy policy)
		{
			WaypointControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.RequireNearbyWaypoint.Value = policy.RequireNearbyWaypoint;
			component.NearbyRange.Value = policy.NearbyRange;
		}

		/// <summary>
		/// Server: writes one page of a scene's record. A scene gets its index in <see cref="WaypointControllerComponent.Scenes"/>
		/// at its first non-empty page; empty pages are bytes carrying nothing and are not written.
		/// </summary>
		private void WritePage(string sceneName, int page, ulong mask)
		{
			WaypointControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || mask == 0)
			{
				return;
			}
			int sceneIndex = component.Scenes.IndexOf(sceneName);
			if (sceneIndex < 0)
			{
				sceneIndex = component.Scenes.Count;
				component.Scenes.Add(sceneName);
			}
			component.Pages[WaypointControllerComponent.GetPageKey(sceneIndex, page)] = mask;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also installs the record at once: its values arrive
		/// before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadRecord();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The owner's client takes the record as it arrives: the whole record on a spawn (<see cref="ulong.MaxValue"/>),
		/// installed without events as the payload was, or the pages the server changed, whose new waypoints are unlocked
		/// here as the unlock message did. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is
		/// taken; a host's server record is the record.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			WaypointControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			if (memberFlags == ulong.MaxValue)
			{
				ReadRecord();
				return;
			}
			if ((memberFlags & (ulong)(WaypointControllerComponentFlags.RequireNearbyWaypoint | WaypointControllerComponentFlags.NearbyRange)) != 0)
			{
				ReadTravelPolicy(component);
			}
			if ((memberFlags & (ulong)WaypointControllerComponentFlags.Pages) != 0)
			{
				foreach (NetworkDictionaryChange<int, ulong> change in component.Pages.Changes)
				{
					if (change.Operation == NetworkDictionaryOperation.Set)
					{
						UnlockPage(component, change.Key, change.Value);
					}
				}
			}
		}

		/// <summary>Takes the rule the map should show. The radius is re-clamped.</summary>
		private void ReadTravelPolicy(WaypointControllerComponent component)
		{
			receivedTravelPolicy = new WaypointTravelPolicy(component.RequireNearbyWaypoint.Value, component.NearbyRange.Value);
		}

		/// <summary>
		/// Installs the whole record the component carries.
		/// </summary>
		private void ReadRecord()
		{
			WaypointControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			ReadTravelPolicy(component);
			scenes.Clear();
			foreach (KeyValuePair<int, ulong> entry in component.Pages)
			{
				if (!TryGetSceneName(component, entry.Key, out string sceneName))
				{
					continue;
				}
				/* The restore path, not Unlock: this runs on spawn and must not raise
				 * OnWaypointUnlocked once per waypoint the character already knew. The map
				 * rebuilds from the record when the character is set. */
				Restore(sceneName, WaypointControllerComponent.GetPage(entry.Key), entry.Value);
			}
		}

		/// <summary>
		/// Unlocks each waypoint of a changed page this client did not know yet. <see cref="Unlock"/> raises
		/// <see cref="IWaypointController.OnWaypointUnlocked"/> for each, which is what the map wants.
		/// </summary>
		private void UnlockPage(WaypointControllerComponent component, int pageKey, ulong mask)
		{
			if (!TryGetSceneName(component, pageKey, out string sceneName))
			{
				return;
			}
			int page = WaypointControllerComponent.GetPage(pageKey);
			ulong known = scenes.TryGetValue(sceneName, out WaypointUnlockMask set) ? set.GetPage(page) : 0UL;
			ulong added = mask & ~known;
			for (int bit = 0; added != 0 && bit < WaypointUnlockMask.BitsPerPage; ++bit)
			{
				ulong bitMask = 1UL << bit;
				if ((added & bitMask) != 0)
				{
					added &= ~bitMask;
					Unlock(sceneName, page * WaypointUnlockMask.BitsPerPage + bit);
				}
			}
		}

		/// <summary>The scene a page key belongs to, from the component's scene names.</summary>
		private static bool TryGetSceneName(WaypointControllerComponent component, int pageKey, out string sceneName)
		{
			int sceneIndex = WaypointControllerComponent.GetSceneIndex(pageKey);
			if (sceneIndex < 0 || sceneIndex >= component.Scenes.Count || string.IsNullOrEmpty(component.Scenes[sceneIndex]))
			{
				Log.Error("WaypointController", $"Page key {pageKey} names scene index {sceneIndex}, which the record does not hold. Skipping the page.");
				sceneName = null;
				return false;
			}
			sceneName = component.Scenes[sceneIndex];
			return true;
		}

		#endregion

#if !UNITY_SERVER
		/// <summary>
		/// Registers the owner-only messages that surface the travel results.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!IsOwner)
			{
				enabled = false;
				return;
			}

			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<WaypointTravelledBroadcast>(OnClientWaypointTravelledBroadcastReceived);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<WaypointTravelRefusedBroadcast>(OnClientWaypointTravelRefusedBroadcastReceived);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<WaypointOpenMapBroadcast>(OnClientWaypointOpenMapBroadcastReceived);
		}

		/// <summary>
		/// Unregisters the broadcasts. Symmetric with <see cref="OnStartCharacter"/> — a pooled
		/// respawn re-runs it, and an unmatched register would stack handlers per respawn.
		/// </summary>
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (IsOwner)
			{
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<WaypointTravelledBroadcast>(OnClientWaypointTravelledBroadcastReceived);
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<WaypointTravelRefusedBroadcast>(OnClientWaypointTravelRefusedBroadcastReceived);
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<WaypointOpenMapBroadcast>(OnClientWaypointOpenMapBroadcastReceived);
			}
		}

		/// <summary>
		/// The scene the owner is standing in, which the three travel broadcasts no longer name.
		/// </summary>
		/// <remarks>
		/// Travel, refusal and open-map are all about a waypoint in the character's own scene —
		/// cross-scene travel is deliberately not expressible — so the scene name was the same
		/// string on every one of them, sent to a client that already knows where it is.
		/// <c>CurrentSceneName</c> is instance-aware, which is what the map keys its pages by.
		/// <para>
		/// The record (<see cref="WaypointControllerComponent"/>) is the exception and still names its scenes:
		/// <c>GrantWaypointAction</c> can reveal a waypoint in a scene the character has never
		/// been to.
		/// </para>
		/// </remarks>
		private string OwnerSceneName()
		{
			return Character is IPlayerCharacter player ? player.CurrentSceneName() : null;
		}

		private void OnClientWaypointTravelledBroadcastReceived(in MessageContext context, WaypointTravelledBroadcast msg)
		{
			IWaypointController.OnWaypointTravelled?.Invoke(Character, OwnerSceneName(), msg.WaypointIndex);
		}

		private void OnClientWaypointTravelRefusedBroadcastReceived(in MessageContext context, WaypointTravelRefusedBroadcast msg)
		{
			IWaypointController.OnWaypointTravelRefused?.Invoke(Character, OwnerSceneName(), msg.WaypointIndex, msg.Reason);
		}

		private void OnClientWaypointOpenMapBroadcastReceived(in MessageContext context, WaypointOpenMapBroadcast msg)
		{
			IWaypointController.OnWaypointMapRequested?.Invoke(Character, OwnerSceneName(), msg.WaypointIndex);
		}
#endif
	}

	/// <summary>
	/// A character's discovered waypoints (<see cref="WaypointController"/>): what the owner's spawn payload carried and the
	/// unlock message added to. The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>
	/// A collection cannot hold a scene's pages, so each page is one entry of <see cref="Pages"/>, keyed by the scene's index
	/// in <see cref="Scenes"/> and the page (<see cref="GetPageKey"/>). The controlling client could otherwise write a member
	/// of a system it controls, so every client write is rejected.
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class WaypointControllerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkListMember<string>, List<string>>,
		ICollectionWriteValidator<NetworkDictionaryMember<int, ulong>, Dictionary<int, ulong>>,
		IMemberWriteValidator<bool>,
		IMemberWriteValidator<float>
	{
		/// <summary>The scenes the record holds pages for, in the order their first page was written.</summary>
		public readonly NetworkListMember<string> Scenes = new();

		/// <summary>The unlocked bits of each non-empty page (<see cref="WaypointUnlockMask.GetPage"/>), keyed by <see cref="GetPageKey"/>.</summary>
		public readonly NetworkDictionaryMember<int, ulong> Pages = new();

		/// <summary>The server's <see cref="WaypointTravelPolicy.RequireNearbyWaypoint"/>.</summary>
		public readonly NetworkMember<bool> RequireNearbyWaypoint = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server's <see cref="WaypointTravelPolicy.NearbyRange"/>.</summary>
		public readonly NetworkMember<float> NearbyRange = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <summary>The <see cref="Pages"/> key of a scene's page.</summary>
		/// <param name="sceneIndex">The scene's index in <see cref="Scenes"/>.</param>
		/// <param name="page">The page (<see cref="WaypointUnlockMask.PageOf"/>).</param>
		public static int GetPageKey(int sceneIndex, int page) => sceneIndex * WaypointUnlockMask.MaxPages + page;

		/// <summary>The scene index a <see cref="Pages"/> key names.</summary>
		public static int GetSceneIndex(int pageKey) => pageKey / WaypointUnlockMask.MaxPages;

		/// <summary>The page a <see cref="Pages"/> key names.</summary>
		public static int GetPage(int pageKey) => pageKey % WaypointUnlockMask.MaxPages;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<string> networkMember, List<string> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, ulong> networkMember, Dictionary<int, ulong> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<float> networkMember, float proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
