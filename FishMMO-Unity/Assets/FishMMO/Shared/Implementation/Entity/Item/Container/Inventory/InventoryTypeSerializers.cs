using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// The serializers that carry an <see cref="InventoryType"/>, as its byte.
	/// </summary>
	/// <remarks>
	/// Public, so this assembly and every assembly that references it share one pair. Without them, an assembly this one grants
	/// InternalsVisibleTo (the Items module's <c>EquipmentUnequipItemBroadcast</c>) sees two pairs for the type and cannot choose
	/// between them (CS0121).
	/// </remarks>
	public static class InventoryTypeSerializers
	{
		/// <summary>Writes an inventory type whole.</summary>
		[FullWriter]
		public static void WriteInventoryType(this Writer writer, InventoryType value, CompressionLevel compressionLevel) => writer.WriteUInt8((byte)value, compressionLevel);

		/// <summary>Reads an inventory type written by <see cref="WriteInventoryType"/>.</summary>
		[FullReader]
		public static InventoryType ReadInventoryType(this Reader reader, CompressionLevel compressionLevel) => (InventoryType)reader.ReadUInt8(compressionLevel);

		/// <summary>Writes an inventory type when it changed, or when told to write regardless.</summary>
		[DeltaWriter]
		public static bool TryWriteDeltaInventoryType(this Writer writer, InventoryType previousValue, InventoryType nextValue, DeltaCheckMode deltaCheckMode, CompressionLevel compressionLevel = CompressionLevel.Tight) => writer.TryWriteDeltaUInt8((byte)previousValue, (byte)nextValue, deltaCheckMode, compressionLevel);

		/// <summary>Reads an inventory type written by <see cref="TryWriteDeltaInventoryType"/>.</summary>
		[DeltaReader]
		public static InventoryType ReadDeltaInventoryType(this Reader reader, InventoryType previousValue, CompressionLevel compressionLevel = CompressionLevel.Tight) => (InventoryType)reader.ReadDeltaUInt8((byte)previousValue, compressionLevel);
	}
}
