using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Carries a world scene's settlement overrides (<see cref="SettlementStates"/>) to every client in it
	/// (<see cref="SettlementSceneComponent"/>): who holds each town that is not held as it was cut.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One per loaded copy of a scene with settlements, spawned by the server's settlement system when the copy opens and gone
	/// with it. Every client in the copy receives it wherever it stands (the prefab has no interest object of its own: only
	/// the scene decides), and a client entering later reads the whole set its spawn carries. Only overrides travel: what a
	/// site is the client reads from the scene it loaded (<see cref="SettlementRegistry"/>).
	/// </para>
	/// <para>
	/// It replaces <c>SettlementStatesBroadcast</c>, which sent the scene's whole set to each arriving character and each
	/// changed site to everyone in the copies. The states are still kept per scene name: every copy's object carries the
	/// same set, and a client holds the set of the copy it is in.
	/// </para>
	/// </remarks>
	public class SettlementSceneState : NucleusBehaviour<SettlementSceneComponent>
	{
		/// <summary>The scene's overrides, gathered to write or read them; main thread only.</summary>
		private static readonly List<SettlementState> stateScratch = new List<SettlementState>();

		/// <summary>The sites the member holds that the scene no longer overrides.</summary>
		private static readonly List<int> siteScratch = new List<int>();

		/// <summary>
		/// Held while <see cref="PersistentPool.GetPooledInstantiated(NetworkSystemObject, UnityEngine.Vector3, UnityEngine.Quaternion)"/>
		/// rents the prefab, so the set written before <see cref="PersistentPool.Spawn"/> rides the spawn.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>Links this behaviour's own system, before its base <c>Awake</c>, so every peer chooses alike.</summary>
		protected override void Awake()
		{
			TrySetSystemLink(SystemLink.Self);
			base.Awake();
		}

		#region Server

		/// <summary>Server: writes a scene's whole set of overrides, the spawn's opening values.</summary>
		/// <param name="sceneName">The scene's name, the key its overrides are kept under.</param>
		public void Write(string sceneName)
		{
			SettlementSceneComponent component = base.Component;
			if (component == null || string.IsNullOrEmpty(sceneName) || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			stateScratch.Clear();
			SettlementStates.CopyTo(sceneName, stateScratch);
			for (int i = 0; i < stateScratch.Count; ++i)
			{
				component.States[stateScratch[i].SiteId] = stateScratch[i];
			}
			siteScratch.Clear();
			foreach (KeyValuePair<int, SettlementState> entry in component.States)
			{
				if (!SettlementStates.TryGetOverride(sceneName, entry.Key, out _))
				{
					siteScratch.Add(entry.Key);
				}
			}
			for (int i = 0; i < siteScratch.Count; ++i)
			{
				component.States.Remove(siteScratch[i]);
			}
			stateScratch.Clear();
			siteScratch.Clear();
		}

		/// <summary>Server: writes one site's override as the scene now holds it, or drops it when the site has none.</summary>
		/// <param name="sceneName">The scene's name.</param>
		/// <param name="siteId">The site that changed.</param>
		public void WriteSite(string sceneName, int siteId)
		{
			SettlementSceneComponent component = base.Component;
			if (component == null || string.IsNullOrEmpty(sceneName) || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			if (SettlementStates.TryGetOverride(sceneName, siteId, out SettlementState state))
			{
				component.States[siteId] = state;
			}
			else
			{
				component.States.Remove(siteId);
			}
		}

		#endregion

		#region Client

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the set the spawn carried at once: it arrives
		/// before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				Read();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reads what arrived from the wire (<see cref="MemberChangeDirection.Read"/>): the spawn's set or a change the
		/// server made. The server's own states are the states.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			Read();
		}

		/// <summary>
		/// Makes the scene's overrides exactly the set the component carries (<see cref="SettlementStates.ReplaceScene"/>, which
		/// tells of each site that changed). The set is small, so every change is read whole.
		/// </summary>
		private void Read()
		{
			SettlementSceneComponent component = base.Component;
			if (component == null || base.NetworkSystem == null || !NetworkScenes.TryGetScene(base.CoreManager, base.NetworkSystem.SceneHandle, out Scene scene))
			{
				return;
			}
			stateScratch.Clear();
			foreach (KeyValuePair<int, SettlementState> entry in component.States)
			{
				stateScratch.Add(entry.Value);
			}
			SettlementStates.ReplaceScene(scene.name, stateScratch);
			stateScratch.Clear();
		}

		#endregion
	}

	/// <summary>
	/// A scene's replicated settlement overrides (<see cref="SettlementSceneState"/>): every client in the scene receives
	/// them, and only the server writes them.
	/// </summary>
	public partial class SettlementSceneComponent : NetworkComponent, ICollectionWriteValidator<NetworkDictionaryMember<int, SettlementState>, Dictionary<int, SettlementState>>
	{
		/// <summary>The overrides by site id (<see cref="SettlementState.SiteId"/>); a site not listed is held as cut.</summary>
		public readonly NetworkDictionaryMember<int, SettlementState> States = new();

		/// <summary>Raised with <see cref="OnMembersChanged"/>'s arguments.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, SettlementState> networkMember, Dictionary<int, SettlementState> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
