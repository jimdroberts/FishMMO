using System;
using FishNet.Serializing;
using FishMMO.Logging;

namespace FishMMO.Shared
{
	/// <summary>
	/// A single non-resource character attribute entry for reconcile serialization.
	/// Mirrors <see cref="BuffReconcileEntry"/> / <see cref="CooldownReconcileEntry"/>
	/// index-delta compression so unchanged attributes contribute zero network bytes.
	/// <para>
	/// Resource attributes (HP/MP/Stamina) are NOT carried by this entry — they ride
	/// <see cref="CharacterAttributeResourceState"/> on the reconcile payload because they
	/// also need <c>CurrentValue</c> + <c>RegenTickAccum</c> state that base attributes do not have.
	/// </para>
	/// <para>
	/// Only <see cref="Value"/> (authoritative base) and <see cref="ExternalModifier"/>
	/// (sum of buff / equipment / region contributions) are reconciled.
	/// <c>FormulaModifier</c> is intentionally recomputed locally via the dependency graph
	/// (<c>CharacterAttribute.ApplyChildren</c>): replicating it would (a) cost bandwidth for a
	/// derived value and (b) potentially overwrite a more up-to-date local computation.
	/// </para>
	/// </summary>
	public struct AttributeReconcileEntry : IEquatable<AttributeReconcileEntry>
	{
		/// <summary>The attribute template ID.</summary>
		public int TemplateID;

		/// <summary>Authoritative base value (pre-modifier).</summary>
		public int Value;

		/// <summary>Authoritative external modifier (sum of buff / equip / region contributions).</summary>
		public int ExternalModifier;

		/// <inheritdoc/>
		public bool Equals(AttributeReconcileEntry other)
		{
			return TemplateID == other.TemplateID &&
				   Value == other.Value &&
				   ExternalModifier == other.ExternalModifier;
		}

		/// <inheritdoc/>
		public override bool Equals(object obj)
		{
			return obj is AttributeReconcileEntry other && Equals(other);
		}

		/// <inheritdoc/>
		public override int GetHashCode()
		{
			unchecked
			{
				int hash = TemplateID;
				hash = (hash * 397) ^ Value;
				hash = (hash * 397) ^ ExternalModifier;
				return hash;
			}
		}

		/// <summary>Writes a single entry's fields to the network writer.</summary>
		/// <remarks>
		/// The id goes UNPACKED and the two numbers packed, which is not an inconsistency. FishNet's
		/// packing is variable-length with a zig-zag sign bit, so it is a saving only for small
		/// magnitudes: an attribute value or a modifier is usually one byte, while a template id is
		/// a deterministic hash spread over the whole 32-bit range and costs FIVE. Every entry of
		/// every attribute push and every reconcile carried that extra byte. Same reason
		/// <see cref="ObservedBuffEntry"/> writes its id unpacked.
		/// </remarks>
		public void WriteTo(Writer writer)
		{
			writer.WriteInt32Unpacked(TemplateID);
			writer.WriteInt32(Value);
			writer.WriteInt32(ExternalModifier);
		}

		/// <summary>Reads a single entry's fields from the network reader.</summary>
		public static AttributeReconcileEntry ReadFrom(Reader reader)
		{
			return new AttributeReconcileEntry
			{
				TemplateID = reader.ReadInt32Unpacked(),
				Value = reader.ReadInt32(),
				ExternalModifier = reader.ReadInt32(),
			};
		}

		/// <summary>
		/// Maximum number of entries allowed in a single reconcile snapshot.
		/// Guards against corrupted or malicious packets allocating unbounded arrays.
		/// </summary>
		private const int MaxEntries = 4096;

		/// <summary>
		/// Compares and writes attribute arrays using index-delta compression.
		/// The wire header is a packed 16-bit value: high bit = delta mode, low 15 bits = entry count.
		/// </summary>
		/// <remarks>
		/// <para><b>Null / empty equivalence:</b> both <c>null</c> and empty arrays serialize as
		/// count == 0 on the wire, and <see cref="ReadArrayDelta"/> returns <c>null</c> for both.</para>
		/// <para><b>Stable ordering required:</b> producers MUST sort entries by <see cref="TemplateID"/>
		/// ascending so index-delta comparisons remain meaningful across ticks.</para>
		/// </remarks>
		public static bool WriteArrayDelta(
			Writer writer,
			AttributeReconcileEntry[] prev,
			AttributeReconcileEntry[] next,
			DeltaSerializerOption option)
		{
			if (prev == null && next == null)
				return false;

			/* Only a full serialize forces the whole array out. This writer's presence is signalled
			 * by a bit in the caller's flags word, so on a RootSerialize it can still take the
			 * index-delta path — or decline entirely — and let the caller leave the bit clear.
			 * Treating RootSerialize as a full serialize meant every reconcile that was not a
			 * periodic resend shipped every array in full. */
			bool fullSerialize = option.FastContains(DeltaSerializerOption.FullSerialize);

			if (!fullSerialize && ReferenceEquals(prev, next))
				return false;

			int prevCount = prev?.Length ?? 0;
			int nextCount = next?.Length ?? 0;
			if (nextCount > MaxEntries)
			{
				Log.Warning("AttributeReconcileEntry", $"WriteArrayDelta nextCount {nextCount} exceeds limit {MaxEntries}. Truncating to preserve stream integrity.");
				nextCount = MaxEntries;
			}

			// Index-delta path: same length, single pass.
			if (!fullSerialize && prevCount == nextCount)
			{
				int countPos = writer.Position;
				int startLength = writer.Length;
				writer.WriteUInt16(0); // placeholder for packed header

				int changedCount = 0;
				for (int i = 0; i < nextCount; i++)
				{
					if (!prev[i].Equals(next[i]))
					{
						writer.WriteUInt16((ushort)i);
						next[i].WriteTo(writer);
						changedCount++;
					}
				}

				if (changedCount == 0)
				{
					/* Rewind Length as well as Position. Writer.Length only ever grows — every write
					 * does Length = Max(Length, Position) — and GetArraySegment sends 0..Length, so
					 * restoring Position alone left this placeholder's two bytes inside the sent
					 * segment as trailing garbage whenever nothing was written after it. */
					writer.Position = countPos;
					writer.Length = startLength;
					return false;
				}

				/* Insert rather than seek-write-seek: InsertUInt16Unpacked is fixed at two bytes and
				 * cannot silently change width, whereas WriteUInt16 is only unpacked today because of
				 * a standing 'todo: should be using WritePackedWhole' in FishNet's Writer. If that todo
				 * is ever acted on, a packed backfill would overrun the placeholder and corrupt the
				 * first bytes of the entry that follows. */
				writer.InsertUInt16Unpacked(BuildHeader(changedCount, true), countPos);
				return true;
			}

			writer.WriteUInt16(BuildHeader(nextCount, false));
			for (int i = 0; i < nextCount; i++)
			{
				next[i].WriteTo(writer);
			}
			return true;
		}

		/// <summary><see cref="ReadFrom"/> as a delegate, built once (<see cref="ReconcileArrayReuse"/>).</summary>
		internal static readonly System.Func<Reader, AttributeReconcileEntry> ReadFromCached = ReadFrom;

		/// <summary>
		/// Reads an attribute array from the delta stream.
		/// High header bit = index-delta over prev, otherwise full array.
		/// </summary>
		public static AttributeReconcileEntry[] ReadArrayDelta(Reader reader, AttributeReconcileEntry[] prev, AttributeReconcileEntry[] match = null)
		{
			ushort header = reader.ReadUInt16();
			bool isDelta = (header & 0x8000) != 0;
			int count = header & 0x7FFF;

			if (isDelta)
			{
				int changedCount = count;
				if (changedCount == 0)
					return prev;
				if (changedCount > MaxEntries)
				{
					Log.Warning("AttributeReconcileEntry", $"Index-delta count {changedCount} exceeds limit {MaxEntries}. Draining entries and preserving previous state.");
					DrainIndexDeltaEntries(reader, changedCount);
					return prev;
				}

				// The server decoding its own write: the array it wrote, when the stream reproduces it (ReconcileArrayReuse).
				if (ReconcileArrayReuse.TryIndexDelta(reader, prev, match, changedCount, ReadFromCached))
					return match;

				int prevLength = prev?.Length ?? 0;
				AttributeReconcileEntry[] entries = new AttributeReconcileEntry[prevLength];
				if (prevLength > 0)
					Array.Copy(prev, entries, prevLength);

				for (int i = 0; i < changedCount; i++)
				{
					int index = reader.ReadUInt16();
					AttributeReconcileEntry entry = ReadFrom(reader);
					// index is read from a ushort (range 0–65535), so the >= 0 check is always true.
					if (index < prevLength)
					{
						entries[index] = entry;
					}
					else
					{
						if (!FishNet.Object.Prediction.ReconcileDeltas.ReadingWithoutBaseline)
							Log.Warning("AttributeReconcileEntry", $"Index-delta entry index {index} out of bounds [0, {prevLength}). Entry discarded.");
					}
				}
				return entries;
			}

			if (count == 0)
				return null;

			if (count > MaxEntries)
			{
				Log.Warning("AttributeReconcileEntry", $"Full-array count {count} exceeds limit {MaxEntries}. Draining entries and preserving previous state.");
				DrainFullArrayEntries(reader, count);
				return prev;
			}

			if (ReconcileArrayReuse.TryFull(reader, match, count, ReadFromCached))
				return match;

			AttributeReconcileEntry[] result = new AttributeReconcileEntry[count];
			for (int i = 0; i < count; i++)
			{
				result[i] = ReadFrom(reader);
			}
			return result;
		}

		/// <summary>Drains (reads and discards) index-delta entries from the reader to advance the stream position past a rejected overflow.</summary>
		private static void DrainIndexDeltaEntries(Reader reader, int changedCount)
		{
			for (int i = 0; i < changedCount; i++)
			{
				reader.ReadUInt16(); // index
				ReadFrom(reader);   // entry fields
			}
		}

		/// <summary>Drains (reads and discards) full-array entries from the reader to advance the stream position past a rejected overflow.</summary>
		private static void DrainFullArrayEntries(Reader reader, int count)
		{
			for (int i = 0; i < count; i++)
			{
				ReadFrom(reader);
			}
		}

		/// <summary>Packs a count and delta-mode flag into a 16-bit header. High bit (0x8000) indicates delta mode; low 15 bits hold the count.</summary>
		private static ushort BuildHeader(int count, bool isDelta)
		{
			return (ushort)((isDelta ? 0x8000 : 0) | (count & 0x7FFF));
		}
	}
}