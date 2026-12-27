namespace FishMMO.Shared
{
	/// <summary>
	/// The owner's side of an equipment request that is on its way: what it asks, and the inputs that carry it. It is put on
	/// <see cref="TicksOffered"/> inputs in a row under one number (<see cref="EquipmentReplicateInput.PackIndex"/>), and every
	/// peer acts on a number once.
	/// </summary>
	/// <remarks>
	/// The reason is the ability press's (<c>AbilityPressOffer</c>): an input the server does not have when its tick comes is
	/// never run, so a request on one input was lost whenever that input was late, and the item jumped back out of its slot.
	/// </remarks>
	public struct EquipmentRequestOffer
	{
		/// <summary>The inputs in a row that carry a request.</summary>
		public const int TicksOffered = 6;

		/// <summary>
		/// The inputs a request is given before the next one may take its place: the server runs one of any four even at a few
		/// frames a second.
		/// </summary>
		public const int LeastInputs = 4;

		private byte request;
		private short index;
		private int carried;

		/// <summary>The last request's number; 0 before the first.</summary>
		public byte Number { get; private set; }

		/// <summary>True while the next request has to wait for this one.</summary>
		public readonly bool HoldsTheNext => Number != 0 && carried < LeastInputs;

		/// <summary>Takes a new request, which <see cref="TryPut"/> then puts on the inputs.</summary>
		/// <param name="packedRequest">From <see cref="EquipmentReplicateInput.TryPack"/>.</param>
		/// <param name="sourceIndex">The index the item comes from; -1 for an unequip.</param>
		/// <param name="lastTaken">The number of the last request acted on, which the new one must not have.</param>
		public void Begin(byte packedRequest, int sourceIndex, byte lastTaken)
		{
			byte number = EquipmentReplicateInput.NextNumber(Number);
			if (number == lastTaken)
			{
				number = EquipmentReplicateInput.NextNumber(number);
			}
			Number = number;
			request = packedRequest;
			index = EquipmentReplicateInput.PackIndex(sourceIndex, number);
			carried = 0;
		}

		/// <summary>Puts the request on <paramref name="input"/>, unless it has been on all of its inputs.</summary>
		public bool TryPut(ref CharacterReplicateData input)
		{
			if (Number == 0 || carried >= TicksOffered)
			{
				return false;
			}
			carried++;
			input.EquipmentRequest = request;
			input.EquipmentIndex = index;
			return true;
		}
	}
}
