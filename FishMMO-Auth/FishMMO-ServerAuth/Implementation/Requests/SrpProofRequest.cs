namespace FishMMO.Auth.Implementation
{
	/// <summary>
	/// Immutable request data for async SRP proof processing.
	/// Contains encrypted proof and pre-validated account data to avoid blocking the network thread.
	/// Generic over connection type to maintain engine independence.
	/// </summary>
	/// <typeparam name="TConnection">The transport's connection representation.</typeparam>
	public readonly struct SrpProofRequest<TConnection>
	{
		/// <summary>
		/// The network connection that submitted the SRP proof.
		/// </summary>
		public readonly TConnection Connection;

		/// <summary>
		/// The client ID <see cref="Connection"/> had when the request arrived. A host that pools its
		/// connection objects may hand the object to a later client, under a new client ID, while the
		/// request waits.
		/// </summary>
		public readonly int ConnectionId;

		/// <summary>
		/// Encrypted client proof bytes (AES). Decryption deferred to worker thread.
		/// </summary>
		public readonly byte[] EncryptedClientProof;

		/// <summary>
		/// Explicit client-sent sequence number for this proof message.
		/// </summary>
		public readonly uint Seq;

		/// <summary>
		/// Per-connection encryption state holding the symmetric key, session prefix, and counters
		/// for deriving unique GCM nonces on the worker thread.
		/// </summary>
		public readonly ConnectionEncryptionData EncryptionData;

		/// <summary>
		/// Creates a new SRP proof request with encrypted data for deferred processing.
		/// </summary>
		/// <param name="connection">The originating network connection.</param>
		/// <param name="connectionId">The client ID of <paramref name="connection"/> when the request arrived.</param>
		/// <param name="encryptedClientProof">Encrypted client proof bytes.</param>
		/// <param name="encryptionData">Per-connection encryption state for nonce derivation.</param>
		/// <param name="seq">Broadcast sequence number for replay protection and nonce derivation.</param>
		public SrpProofRequest(TConnection connection, int connectionId, byte[] encryptedClientProof,
			ConnectionEncryptionData encryptionData, uint seq)
		{
			Connection = connection;
			ConnectionId = connectionId;
			EncryptedClientProof = encryptedClientProof;
			EncryptionData = encryptionData;
			Seq = seq;
		}
	}
}