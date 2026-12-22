using Nucleus.Serializers;
using CompressionLevel = Nucleus.Serializers.CompressionLevel;

namespace FishMMO.Shared.Weather
{
	/// <summary>
	/// Sends storm cells and air offsets bit for bit (<see cref="ExactWire"/>). A client extrapolates a storm's centre from
	/// its origin and velocity and eases the air between two entries for as long as they last, so a value rounded on the wire
	/// would carry the drawn weather away from the server's.
	/// </summary>
	public static class WeatherWireSerializers
	{
		#region StormCell

		[FullWriter]
		public static void WriteStormCell(this Writer writer, StormCell value, CompressionLevel compressionLevel)
		{
			writer.WriteUInt16(value.ID, compressionLevel);
			writer.WriteUInt8((byte)value.Kind, compressionLevel);
			writer.WriteUInt32(value.Seed, CompressionLevel.Uncompressed);
			writer.WriteExactSingle(value.OriginX);
			writer.WriteExactSingle(value.OriginZ);
			writer.WriteExactSingle(value.VelocityX);
			writer.WriteExactSingle(value.VelocityZ);
			writer.WriteExactSingle(value.RadiusMeters);
			writer.WriteExactSingle(value.ExtentMeters);
			writer.WriteUInt8((byte)value.Shape, compressionLevel);
			writer.WriteExactSingle(value.PeakIntensity);
			writer.WriteExactSingle(value.MeanderMeters);
			writer.WriteExactDouble(value.MotionSeconds);
			writer.WriteExactDouble(value.BirthSeconds);
			writer.WriteExactDouble(value.MatureSeconds);
			writer.WriteExactDouble(value.DecaySeconds);
			writer.WriteExactDouble(value.DeathSeconds);
		}

		[FullReader]
		public static StormCell ReadStormCell(this Reader reader, CompressionLevel compressionLevel)
		{
			StormCell value = default;
			value.ID = reader.ReadUInt16(compressionLevel);
			value.Kind = (StormKind)reader.ReadUInt8(compressionLevel);
			value.Seed = reader.ReadUInt32(CompressionLevel.Uncompressed);
			value.OriginX = reader.ReadExactSingle();
			value.OriginZ = reader.ReadExactSingle();
			value.VelocityX = reader.ReadExactSingle();
			value.VelocityZ = reader.ReadExactSingle();
			value.RadiusMeters = reader.ReadExactSingle();
			value.ExtentMeters = reader.ReadExactSingle();
			value.Shape = (StormCellShape)reader.ReadUInt8(compressionLevel);
			value.PeakIntensity = reader.ReadExactSingle();
			value.MeanderMeters = reader.ReadExactSingle();
			value.MotionSeconds = reader.ReadExactDouble();
			value.BirthSeconds = reader.ReadExactDouble();
			value.MatureSeconds = reader.ReadExactDouble();
			value.DecaySeconds = reader.ReadExactDouble();
			value.DeathSeconds = reader.ReadExactDouble();
			return value;
		}

		[DeltaWriter]
		public static bool TryWriteDeltaStormCell(this Writer writer, StormCell previousValue, StormCell nextValue, DeltaCheckMode deltaCheckMode, CompressionLevel compressionLevel = CompressionLevel.Tight)
		{
			if (deltaCheckMode == DeltaCheckMode.Checked && Same(previousValue, nextValue))
			{
				return false;
			}
			writer.WriteStormCell(nextValue, compressionLevel);
			return true;
		}

		[DeltaReader]
		public static StormCell ReadDeltaStormCell(this Reader reader, StormCell previousValue, CompressionLevel compressionLevel = CompressionLevel.Tight) =>
			reader.ReadStormCell(compressionLevel);

		private static bool Same(in StormCell a, in StormCell b) =>
			a.ID == b.ID && a.Kind == b.Kind && a.Seed == b.Seed && a.Shape == b.Shape &&
			ExactWire.SameBits(a.OriginX, b.OriginX) && ExactWire.SameBits(a.OriginZ, b.OriginZ) &&
			ExactWire.SameBits(a.VelocityX, b.VelocityX) && ExactWire.SameBits(a.VelocityZ, b.VelocityZ) &&
			ExactWire.SameBits(a.RadiusMeters, b.RadiusMeters) && ExactWire.SameBits(a.ExtentMeters, b.ExtentMeters) &&
			ExactWire.SameBits(a.PeakIntensity, b.PeakIntensity) && ExactWire.SameBits(a.MeanderMeters, b.MeanderMeters) &&
			ExactWire.SameBits(a.MotionSeconds, b.MotionSeconds) && ExactWire.SameBits(a.BirthSeconds, b.BirthSeconds) &&
			ExactWire.SameBits(a.MatureSeconds, b.MatureSeconds) && ExactWire.SameBits(a.DecaySeconds, b.DecaySeconds) &&
			ExactWire.SameBits(a.DeathSeconds, b.DeathSeconds);

		#endregion

		#region AirOffsets

		[FullWriter]
		public static void WriteAirOffsets(this Writer writer, AirOffsets value, CompressionLevel compressionLevel)
		{
			writer.WriteExactSingle(value.Temperature);
			writer.WriteExactSingle(value.Humidity);
			writer.WriteExactSingle(value.Pressure);
			writer.WriteExactSingle(value.Instability);
			writer.WriteExactSingle(value.Wind);
			writer.WriteExactSingle(value.Gravity);
		}

		[FullReader]
		public static AirOffsets ReadAirOffsets(this Reader reader, CompressionLevel compressionLevel)
		{
			AirOffsets value = default;
			value.Temperature = reader.ReadExactSingle();
			value.Humidity = reader.ReadExactSingle();
			value.Pressure = reader.ReadExactSingle();
			value.Instability = reader.ReadExactSingle();
			value.Wind = reader.ReadExactSingle();
			value.Gravity = reader.ReadExactSingle();
			return value;
		}

		[DeltaWriter]
		public static bool TryWriteDeltaAirOffsets(this Writer writer, AirOffsets previousValue, AirOffsets nextValue, DeltaCheckMode deltaCheckMode, CompressionLevel compressionLevel = CompressionLevel.Tight)
		{
			if (deltaCheckMode == DeltaCheckMode.Checked && Same(previousValue, nextValue))
			{
				return false;
			}
			writer.WriteAirOffsets(nextValue, compressionLevel);
			return true;
		}

		[DeltaReader]
		public static AirOffsets ReadDeltaAirOffsets(this Reader reader, AirOffsets previousValue, CompressionLevel compressionLevel = CompressionLevel.Tight) =>
			reader.ReadAirOffsets(compressionLevel);

		private static bool Same(in AirOffsets a, in AirOffsets b) =>
			ExactWire.SameBits(a.Temperature, b.Temperature) && ExactWire.SameBits(a.Humidity, b.Humidity) &&
			ExactWire.SameBits(a.Pressure, b.Pressure) && ExactWire.SameBits(a.Instability, b.Instability) &&
			ExactWire.SameBits(a.Wind, b.Wind) && ExactWire.SameBits(a.Gravity, b.Gravity);

		#endregion

		#region AirOffsetEntry

		[FullWriter]
		public static void WriteAirOffsetEntry(this Writer writer, AirOffsetEntry value, CompressionLevel compressionLevel)
		{
			writer.WriteAirOffsets(value.From, compressionLevel);
			writer.WriteAirOffsets(value.To, compressionLevel);
			writer.WriteExactDouble(value.StartSeconds);
			writer.WriteExactDouble(value.EndSeconds);
			writer.WriteExactDouble(value.Carried);
			writer.WriteExactDouble(value.CarriedStir);
			writer.WriteExactDouble(value.CarriedSails);
		}

		[FullReader]
		public static AirOffsetEntry ReadAirOffsetEntry(this Reader reader, CompressionLevel compressionLevel)
		{
			AirOffsetEntry value = default;
			value.From = reader.ReadAirOffsets(compressionLevel);
			value.To = reader.ReadAirOffsets(compressionLevel);
			value.StartSeconds = reader.ReadExactDouble();
			value.EndSeconds = reader.ReadExactDouble();
			value.Carried = reader.ReadExactDouble();
			value.CarriedStir = reader.ReadExactDouble();
			value.CarriedSails = reader.ReadExactDouble();
			return value;
		}

		[DeltaWriter]
		public static bool TryWriteDeltaAirOffsetEntry(this Writer writer, AirOffsetEntry previousValue, AirOffsetEntry nextValue, DeltaCheckMode deltaCheckMode, CompressionLevel compressionLevel = CompressionLevel.Tight)
		{
			if (deltaCheckMode == DeltaCheckMode.Checked && Same(previousValue, nextValue))
			{
				return false;
			}
			writer.WriteAirOffsetEntry(nextValue, compressionLevel);
			return true;
		}

		[DeltaReader]
		public static AirOffsetEntry ReadDeltaAirOffsetEntry(this Reader reader, AirOffsetEntry previousValue, CompressionLevel compressionLevel = CompressionLevel.Tight) =>
			reader.ReadAirOffsetEntry(compressionLevel);

		private static bool Same(in AirOffsetEntry a, in AirOffsetEntry b) =>
			Same(a.From, b.From) && Same(a.To, b.To) &&
			ExactWire.SameBits(a.StartSeconds, b.StartSeconds) && ExactWire.SameBits(a.EndSeconds, b.EndSeconds) &&
			ExactWire.SameBits(a.Carried, b.Carried) && ExactWire.SameBits(a.CarriedStir, b.CarriedStir) &&
			ExactWire.SameBits(a.CarriedSails, b.CarriedSails);

		#endregion
	}
}
