using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Packs an owner's equipment request into the single byte
	/// <see cref="CharacterReplicateData.EquipmentRequest"/> carries.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Layout, low bits first: two bits of <see cref="EquipmentRequestKind"/>, two bits of
	/// <see cref="InventoryType"/>, four bits of <see cref="ItemSlot"/>. Every field is checked
	/// against its width on the way in, so a value that does not fit is refused rather than
	/// silently aliased onto another socket — a sword equipped to the wrong part of the body is
	/// the failure <see cref="ItemSlot"/>'s own remarks warn about.
	/// </para>
	/// <para>
	/// Zero is "no request", by construction: <see cref="EquipmentRequestKind.None"/> is zero and
	/// occupies the low bits, so a default replicate decodes to nothing asked whatever the other
	/// bits hold.
	/// </para>
	/// </remarks>
	public static class EquipmentReplicateInput
	{
		private const int KIND_BITS = 2;
		private const int CONTAINER_BITS = 2;
		private const int SOCKET_BITS = 4;

		private const byte KIND_MASK = (1 << KIND_BITS) - 1;
		private const byte CONTAINER_MASK = (1 << CONTAINER_BITS) - 1;
		private const byte SOCKET_MASK = (1 << SOCKET_BITS) - 1;

		/// <summary>The largest <see cref="ItemSlot"/> value the byte can carry.</summary>
		public const int MaxSocket = SOCKET_MASK;

		/// <summary>
		/// Packs a request. Returns false, and zero, when any field is outside its width.
		/// </summary>
		public static bool TryPack(EquipmentRequestKind kind, InventoryType container, ItemSlot socket, out byte packed)
		{
			packed = 0;
			if (kind == EquipmentRequestKind.None ||
				(byte)kind > KIND_MASK ||
				(container != InventoryType.Inventory && container != InventoryType.Bank) ||
				(byte)socket > SOCKET_MASK)
			{
				// Equipment-to-equipment is refused on the way in as well as on the way out.
				return false;
			}

			packed = (byte)((byte)kind | ((byte)container << KIND_BITS) | ((byte)socket << (KIND_BITS + CONTAINER_BITS)));
			return true;
		}

		/// <summary>
		/// Unpacks a request. Returns false for the no-request value and for any packed byte
		/// whose fields do not name a defined kind, container and socket.
		/// </summary>
		public static bool TryUnpack(byte packed, out EquipmentRequestKind kind, out InventoryType container, out ItemSlot socket)
		{
			kind = (EquipmentRequestKind)(packed & KIND_MASK);
			container = (InventoryType)((packed >> KIND_BITS) & CONTAINER_MASK);
			socket = (ItemSlot)((packed >> (KIND_BITS + CONTAINER_BITS)) & SOCKET_MASK);

			if (kind != EquipmentRequestKind.Equip && kind != EquipmentRequestKind.Unequip)
			{
				return false;
			}
			if (container != InventoryType.Inventory && container != InventoryType.Bank)
			{
				// Equipment-to-equipment is not a move the protocol has, and the two bits leave
				// one value undefined; neither may reach the containers.
				return false;
			}
			return System.Enum.IsDefined(typeof(ItemSlot), socket);
		}

		/* The request's number is in the source index: containers have a hundred slots or so, and the index is a signed short.
		 * Twelve bits of index, three of number, and the sign left alone, so that an index without a number (what the server
		 * writes for itself, and -1 for an unequip) reads as it always did. */
		private const int INDEX_BITS = 12;
		private const int INDEX_MASK = (1 << INDEX_BITS) - 1;

		/// <summary>The highest request number, and the bits it takes.</summary>
		public const int MaxNumber = 7;

		/// <summary>The number after <paramref name="number"/>: 1 to <see cref="MaxNumber"/> and round again, never 0.</summary>
		public static byte NextNumber(byte number) => (byte)(number >= MaxNumber ? 1 : number + 1);

		/// <summary>
		/// The index a request carries with its number, which tells an input that repeats a request from one with a second request
		/// (<see cref="EquipmentRequestOffer"/>).
		/// </summary>
		/// <param name="index">The source index of an equip; negative for an unequip.</param>
		/// <param name="number">1 to <see cref="MaxNumber"/>, or 0 for none.</param>
		public static short PackIndex(int index, byte number)
		{
			if (number == 0)
			{
				return (short)index;
			}

			/* The slot is worked out on its own line on purpose. With the choice inside the last expression, IL2CPP keeps the
			 * shifted number over the branch in a variable of the number's own type, a byte, and all of its bits are lost: a built
			 * client then sends every request without a number, and the server runs each repeat of it. The editor does not. */
			int slot = index < 0 ? INDEX_MASK : index & INDEX_MASK;
			return (short)((number << INDEX_BITS) | slot);
		}

		/// <summary>Reads what <see cref="PackIndex"/> wrote; an unequip's index is -1.</summary>
		public static void UnpackIndex(short packed, out int index, out byte number)
		{
			number = packed < 0 ? (byte)0 : (byte)(packed >> INDEX_BITS);
			index = packed;
			if (number != 0)
			{
				index &= INDEX_MASK;
				if (index == INDEX_MASK)
				{
					index = -1;
				}
			}
		}
	}
}
