using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>Scene server registration entity representing an active scene server instance.</summary>
	public class SceneServerEntity : IVersionedEntity
	{
		/// <summary>Primary key.</summary>
		public long ID { get; set; }
		/// <summary>Concurrency version for optimistic locking.</summary>
		public long Version { get; set; }
		/// <summary>Scene server display name.</summary>
		public string Name { get; set; }
		/// <summary>Row creation timestamp (UTC).</summary>
		public DateTime TimeCreated { get; set; }
		/// <summary>Most recent heartbeat / pulse timestamp (UTC) for liveness detection.</summary>
		public DateTime LastPulse { get; set; }
		/// <summary>Network address of the scene server.</summary>
		public string Address { get; set; }
		/// <summary>Server port number. Must be in the valid port range 0-65535.</summary>
		[System.ComponentModel.DataAnnotations.Range(0, 65535)]
		public int Port { get; set; }
		/// <summary>Current number of characters hosted by this scene server.</summary>
		public int CharacterCount { get; set; }
		/// <summary>Whether the scene server is locked to new connections.</summary>
		public bool Locked { get; set; }
		/// <summary>
		/// Whether this scene server reports no room for new players because its measured load is too high (its overload
		/// brake). Written by the server's own heartbeat; unlike <see cref="Locked"/> it is not operator state, and a
		/// restarted server starts open.
		/// </summary>
		public bool AdmissionClosed { get; set; }
		/// <summary>
		/// When this scene server stops, or <c>null</c> when no shutdown is scheduled.
		/// Absolute UTC — see <see cref="FishMMO.Database.Data.ServerControlState.ShutdownAtUtc"/>.
		/// </summary>
		public DateTime? ShutdownAtUtc { get; set; }
	}
}