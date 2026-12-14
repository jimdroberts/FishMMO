using System.Collections.Generic;
using FishNet.Broadcast;

namespace FishMMO.Shared
{
	/// <summary>
	/// Settlement overrides of one scene, server to client.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only overrides travel: what a site is (where, what kind, its original race and name) the client reads from the scene
	/// it loaded (<see cref="SettlementRegistry"/>). Most of a world's towns are held as cut, so the list is usually empty
	/// or short.
	/// </para>
	/// <para>
	/// With <see cref="Replace"/> the list is the scene's whole set, sent when the client joins a copy of the scene: sites
	/// it does not list are back to held. Without, it carries the sites that changed (a restored site as a
	/// <see cref="SettlementState.IsRestore"/> state), applied by revision.
	/// </para>
	/// </remarks>
	public struct SettlementStatesBroadcast : IBroadcast
	{
		/// <summary>The scene (by name: every copy reads the same) the states are for.</summary>
		public string SceneName;

		/// <summary>The overrides.</summary>
		public List<SettlementState> States;

		/// <summary>True when <see cref="States"/> is the scene's full set.</summary>
		public bool Replace;
	}
}
