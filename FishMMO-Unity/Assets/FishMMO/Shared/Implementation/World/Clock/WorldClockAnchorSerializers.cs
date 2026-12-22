using Nucleus.Serializers;
using CompressionLevel = Nucleus.Serializers.CompressionLevel;

namespace FishMMO.Shared.Celestial
{
	/// <summary>
	/// Sends a <see cref="WorldClockAnchor"/> bit for bit: every client keeps world time from it, so its seconds and rate must
	/// arrive exactly as the server holds them (<see cref="ExactWire"/>).
	/// </summary>
	public static class WorldClockAnchorSerializers
	{
		[FullWriter]
		public static void WriteWorldClockAnchor(this Writer writer, WorldClockAnchor value, CompressionLevel compressionLevel)
		{
			writer.WriteUInt32(value.Tick, compressionLevel);
			writer.WriteExactDouble(value.WorldSeconds);
			writer.WriteBoolean(value.Verified, compressionLevel);
			writer.WriteExactDouble(value.Rate);
		}

		[FullReader]
		public static WorldClockAnchor ReadWorldClockAnchor(this Reader reader, CompressionLevel compressionLevel)
		{
			WorldClockAnchor value = default;
			value.Tick = reader.ReadUInt32(compressionLevel);
			value.WorldSeconds = reader.ReadExactDouble();
			value.Verified = reader.ReadBoolean(compressionLevel);
			value.Rate = reader.ReadExactDouble();
			return value;
		}

		[DeltaWriter]
		public static bool TryWriteDeltaWorldClockAnchor(this Writer writer, WorldClockAnchor previousValue, WorldClockAnchor nextValue, DeltaCheckMode deltaCheckMode, CompressionLevel compressionLevel = CompressionLevel.Tight)
		{
			if (deltaCheckMode == DeltaCheckMode.Checked && Same(previousValue, nextValue))
			{
				return false;
			}
			writer.WriteWorldClockAnchor(nextValue, compressionLevel);
			return true;
		}

		[DeltaReader]
		public static WorldClockAnchor ReadDeltaWorldClockAnchor(this Reader reader, WorldClockAnchor previousValue, CompressionLevel compressionLevel = CompressionLevel.Tight) =>
			reader.ReadWorldClockAnchor(compressionLevel);

		private static bool Same(in WorldClockAnchor a, in WorldClockAnchor b) =>
			a.Tick == b.Tick && a.Verified == b.Verified && ExactWire.SameBits(a.WorldSeconds, b.WorldSeconds) && ExactWire.SameBits(a.Rate, b.Rate);
	}
}
