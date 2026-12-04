using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Characters that wake NPCs as players do without being players: simulated players in a load test run with the
	/// <c>wake</c> option. Read by <see cref="ViewerFeedHost"/> alongside the real players, so slot parking wakes and parks
	/// NPCs around them and brains near them run in the tiers a player would put them in.
	/// </summary>
	/// <remarks>
	/// A single source, set by whoever owns such characters (the staff module's simulation) and asked once per feed
	/// refresh, rather than a list of characters to add and remove: the owner already tracks its characters through every
	/// way they can go (despawn, death, run end), so it hands over the live ones each time and nothing here can go stale.
	/// </remarks>
	public static class AddedViewers
	{
		/// <summary>One added viewer: where it is.</summary>
		public struct Viewer
		{
			/// <summary>The scene instance it stands in.</summary>
			public Scene Scene;

			/// <summary>Its position, in world space.</summary>
			public Vector3 Position;
		}

		/// <summary>Fills <paramref name="into"/> (already cleared) with the added viewers there are now.</summary>
		public delegate void Collector(List<Viewer> into);

		/// <summary>The source of added viewers, or null when nothing adds any.</summary>
		public static Collector Source;

		private static readonly List<Viewer> scratch = new List<Viewer>(64);

		/// <summary>The added viewers there are now; empty with no source. The list is reused: read it before the next call.</summary>
		public static List<Viewer> Collect()
		{
			scratch.Clear();
			Source?.Invoke(scratch);
			return scratch;
		}
	}
}
