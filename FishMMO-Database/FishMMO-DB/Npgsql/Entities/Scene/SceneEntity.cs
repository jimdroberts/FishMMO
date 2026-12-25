using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>Scene instance entity representing a currently loaded scene on a scene server.</summary>
	public class SceneEntity : IVersionedEntity
	{
		/// <summary>Primary key.</summary>
		public long ID { get; set; }
		/// <summary>Concurrency version for optimistic locking.</summary>
		public long Version { get; set; }
		/// <summary>
		/// Scene server that hosts this scene: the one that claimed it from the queue while it is
		/// Loading, and the one that made it Ready after. 0 while Pending.
		/// </summary>
		public long SceneServerID { get; set; }
		/// <summary>World server ID this scene belongs to.</summary>
		public long WorldServerID { get; set; }
		/// <summary>Scene name (e.g. the Unity scene asset name).</summary>
		public string SceneName { get; set; }
		/// <summary>
		/// The hosting scene server's own scene-manager handle for this instance.
		/// </summary>
		/// <remarks>
		/// Diagnostic only. A scene-manager handle is assigned by the process that loaded the scene,
		/// so it is meaningful solely inside that process — two scene servers running the same build
		/// routinely produce the same value for different scenes. Anything that needs to identify a
		/// scene instance from outside its host uses <see cref="ID"/>.
		/// <para>
		/// A Unity scene handle is 64 bits (<c>SceneHandle.GetRawData()</c>, an entity ID whose
		/// top bits are its version). It is stored bit for bit, so a real handle can read as a
		/// negative <c>bigint</c>.
		/// </para>
		/// <para>
		/// Before the row is Ready there is no handle, and the column has one other use: 0 while
		/// Pending, and while Loading the claim token of the dequeue that took the row, which is how
		/// a retried dequeue finds its own claim. <c>SetReadyAsync</c> replaces the token with the
		/// real handle. A token and a handle are told apart by the row's status, never by the
		/// value. See <c>ISceneService.DequeueAsync</c>.
		/// </para>
		/// </remarks>
		public long SceneHandle { get; set; }
		/// <summary>Current status of the scene (e.g. loading, running, unloading).</summary>
		public int SceneStatus { get; set; }
		/// <summary>Scene type (over-world vs instanced).</summary>
		public int SceneType { get; set; }
		/// <summary>
		/// Character ID of the player than opened this scene if it's instanced.
		/// </summary>
		public long CharacterID { get; set; }
		/// <summary>Number of characters currently in this scene.</summary>
		public int CharacterCount { get; set; }

		/// <summary>
		/// Party that owns this instance, or 0 when it was opened by an ungrouped character.
		/// </summary>
		/// <remarks>
		/// The durable answer to "whose dungeon is this". <see cref="CharacterID"/> records only
		/// who happened to open it, and that character can leave the party, log out, or be dropped
		/// from it — after which the remaining members could no longer resolve their own instance
		/// and would silently open a second one, splitting the group. Membership is looked up
		/// through this column so the instance survives any change to who created it.
		/// </remarks>
		public long PartyID { get; set; }

		/// <summary>
		/// Difficulty this instance was opened at, as an index into the dungeon's own difficulty
		/// list. 0 is the first entry a dungeon declares.
		/// </summary>
		/// <remarks>
		/// Stored per instance rather than per dungeon because the same dungeon runs at several
		/// difficulties at once, and the ruleset has to survive the round trip through the queue:
		/// the scene server that eventually loads this row is not the one that enqueued it and has
		/// nothing else to read the choice from. Every dungeon declares its own list, so this is
		/// meaningful only alongside <see cref="SceneName"/>.
		/// </remarks>
		public int Difficulty { get; set; }

		/// <summary>
		/// True when the owning party has hidden this instance from the dungeon finder's list.
		/// </summary>
		/// <remarks>
		/// A lock on the front door, not on the instance: a private instance is still enterable by
		/// the party that owns it, it simply stops being offered to everyone else. Public by
		/// default, because a finder whose list is empty by default is not a finder.
		/// </remarks>
		public bool IsPrivate { get; set; }

		/// <summary>
		/// Which of the hosting scene server's ports serves this scene, counted from the port the server registered.
		/// </summary>
		/// <remarks>
		/// A scene server may split its networking over several lanes, each with its own port and its own scenes. A player has
		/// to connect to the port of the lane that holds the scene. Written when the scene becomes ready, because only the
		/// server that loaded it knows where it went.
		/// </remarks>
		public int Lane { get; set; }

		/// <summary>Row creation timestamp (UTC).</summary>
		public DateTime TimeCreated { get; set; }

		/// <summary>
		/// The writer's once-per-request identity: a retry after a lost reply finds the row its first
		/// attempt wrote instead of writing a second one. Null for rows written without one.
		/// </summary>
		public Guid? RequestKey { get; set; }
	}
}