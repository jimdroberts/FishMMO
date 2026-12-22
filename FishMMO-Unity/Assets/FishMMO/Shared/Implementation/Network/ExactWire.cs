using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Writes floats and doubles bit for bit, for values a receiver extrapolates or keeps time by.
	/// </summary>
	/// <remarks>
	/// The ordinary writers round every float and double to the member's accuracy, whatever the compression level. That is
	/// right for a position sent every tick and wrong for a value a client builds on for minutes: a storm's velocity rounded
	/// by half a quantum moves the drawn storm away from the server's for the whole of its life, and a rounded clock anchor
	/// puts the sun in the wrong place. Custom serializers for such types write their fields through these instead.
	/// </remarks>
	public static class ExactWire
	{
		/// <summary>Writes a float as its 32 bits.</summary>
		public static void WriteExactSingle(this Writer writer, float value) =>
			writer.WriteUInt32(unchecked((uint)BitConverter.SingleToInt32Bits(value)), CompressionLevel.Uncompressed);

		/// <summary>Reads a float written by <see cref="WriteExactSingle"/>.</summary>
		public static float ReadExactSingle(this Reader reader) =>
			BitConverter.Int32BitsToSingle(unchecked((int)reader.ReadUInt32(CompressionLevel.Uncompressed)));

		/// <summary>Writes a double as its 64 bits.</summary>
		public static void WriteExactDouble(this Writer writer, double value) =>
			writer.WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(value)), CompressionLevel.Uncompressed);

		/// <summary>Reads a double written by <see cref="WriteExactDouble"/>.</summary>
		public static double ReadExactDouble(this Reader reader) =>
			BitConverter.Int64BitsToDouble(unchecked((long)reader.ReadUInt64(CompressionLevel.Uncompressed)));

		/// <summary>True when two floats have the same bits.</summary>
		public static bool SameBits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

		/// <summary>True when two doubles have the same bits.</summary>
		public static bool SameBits(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
	}
}
