using System;
using System.Collections.Concurrent;
using FishMMO.Server.Core;

namespace FishMMO.Server.Implementation.LoginServer
{
	/// <summary>
	/// Runtime data container for CharacterCreateSystem mutable state.
	/// </summary>
	public class CharacterCreateSystemRuntimeData : RuntimeDataContainer
	{
		/// <summary>
		/// Per-connection in-flight gate for character create requests.
		/// </summary>
		public ConcurrentDictionary<uint,byte> InFlightRequests { get; private set; }

		/// <summary>
		/// Per-connection time-based cooldown to prevent sequential create spam after in-flight
		/// release, as <see cref="MonotonicClock"/> seconds: a local duration.
		/// </summary>
		public ConcurrentDictionary<uint,double> NextAllowedCreateSecondsByClientId { get; private set; }

		/// <inheritdoc/>
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			InFlightRequests = new ConcurrentDictionary<uint,byte>();
			NextAllowedCreateSecondsByClientId = new ConcurrentDictionary<uint,double>();
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <inheritdoc/>
		public override void Clear()
		{
			InFlightRequests?.Clear();
			NextAllowedCreateSecondsByClientId?.Clear();
		}

		/// <inheritdoc/>
		protected override void OnDeinitialize()
		{
			Clear();
			InFlightRequests = null;
			NextAllowedCreateSecondsByClientId = null;
		}
	}
}