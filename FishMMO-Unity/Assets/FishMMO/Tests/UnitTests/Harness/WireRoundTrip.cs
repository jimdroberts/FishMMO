using Nucleus.Serializers;

namespace FishMMO.UnitTests.Harness
{
	/// <summary>
	/// Writes a value and reads it back through the generated network serializers, so every module's wire test checks the
	/// bytes a peer would actually receive.
	/// </summary>
	public static class WireRoundTrip
	{
		/// <summary>
		/// Why the serializers could not be used, or null. The generated serializers register themselves when their assembly
		/// loads, so there is nothing to set up and this is always null; kept so the module tests can keep asserting it.
		/// </summary>
		public static string SerializerFailure => null;

		/// <summary>Nothing to do: the generated serializers are registered as their assembly loads.</summary>
		public static void EnsureSerializers()
		{
		}

		/// <summary>
		/// Writes <paramref name="value"/> whole and reads it back, failing when the reader does not consume exactly what the
		/// writer produced.
		/// </summary>
		public static T RoundTrip<T>(T value)
		{
			Writer writer = WriterPool.Rent(null);
			Reader reader = ReaderPool.Rent(null, null);
			try
			{
				writer.Write(value, CompressionLevel.Loose);
				reader.AddPackedBytes(writer.ToPackedBytes());
				T received = reader.Read<T>(CompressionLevel.Loose);
				if (reader.HasBitsRemaining)
				{
					throw new System.InvalidOperationException($"{typeof(T).Name} left unread bytes after its round trip: its writer and reader do not mirror.");
				}
				return received;
			}
			finally
			{
				ReaderPool.Return(reader);
				WriterPool.Return(writer);
			}
		}
	}
}
