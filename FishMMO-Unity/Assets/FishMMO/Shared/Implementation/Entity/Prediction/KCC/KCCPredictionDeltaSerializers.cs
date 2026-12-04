using FishNet.CodeGenerating;
using FishNet.Serializing;
using KinematicCharacterController;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Custom delta serializers for <see cref="CharacterReplicateData"/>.
	/// <para>
	/// <b>Delta serializer</b>: Writes a 1-byte bitmask followed by delta-encoded values for only
	/// the changed fields. All eight bits are in use — bit 3 opens a second byte for the rare one-shot
	/// fields (equipment request, convergence distance, hit claim), see the constants.
	/// <para>
	/// An idle tick costs the bitmask alone. For real figures rather than an estimate, run
	/// <c>PredictionBandwidthBenchmarkTests</c>, which measures this type against the production
	/// serializers; byte counts written into a comment go stale the first time a field is added.
	/// </para>
	/// </para>
	/// </summary>
	public static class CharacterReplicateDataDeltaSerializer
	{
		/// <summary>Bit flag for a change to either move axis; both are written (two bytes).</summary>
		/* One bit for the pair, where each axis used to have its own. The second bit was worth more as the heading
		 * offset's: that changes on many ticks of a turning camera, where an axis changes on a key press, and a key
		 * press now costs one byte more (the axis that did not change) where a turning tick costs one less. */
		private const byte MOVE_AXES_BIT = 1 << 0;
		/// <summary>Bit flag for a change to the heading offset (zig-zag packed quarter degrees).</summary>
		private const byte HEADING_OFFSET_BIT = 1 << 1;
		/// <summary>Bit flag for move flags changes.</summary>
		private const byte MOVE_FLAGS_BIT = 1 << 2;
		/// <summary>
		/// Bit flag for the rare fields: a second flags byte follows (<see cref="RARE_EQUIPMENT_BIT"/> and the rest), then
		/// each field it names.
		/// </summary>
		/* Bit 3 carried CameraPosition until the aim origin was derived from the motor (see
		 * CharacterAimOrigin), then the equipment request pair alone. It now opens a second byte, because three fields
		 * share its nature: present on perhaps one tick in a hundred, and absent (not "unchanged") on all the others.
		 * Widening the first byte would have cost every replicate a byte for them; this costs a byte only on the tick
		 * one of them is there. Both peers ship together, so no build in the field reads this bit the old way. */
		private const byte RARE_BIT = 1 << 3;
		/// <summary>Rare field: the equipment request pair (packed request + source index), three bytes.</summary>
		private const byte RARE_EQUIPMENT_BIT = 1 << 0;
		/// <summary>Rare field: the launch line (convergence distance and the two origin offsets), three bytes.</summary>
		private const byte RARE_CONVERGENCE_BIT = 1 << 1;
		/// <summary>Rare field: a hit claim (victim, cast age, object index).</summary>
		private const byte RARE_HIT_CLAIM_BIT = 1 << 2;

		/// <summary>The rare fields an input carries, as the second flags byte names them. Zero for almost every input.</summary>
		private static byte RareFields(in CharacterReplicateData value)
		{
			byte rare = 0;
			if (value.EquipmentRequest != 0 || value.EquipmentIndex != 0)
			{
				rare |= RARE_EQUIPMENT_BIT;
			}
			if (value.ConvergenceDistance != 0)
			{
				rare |= RARE_CONVERGENCE_BIT;
			}
			if (value.HitClaimVictim != 0)
			{
				rare |= RARE_HIT_CLAIM_BIT;
			}
			return rare;
		}

		/// <summary>
		/// Writes the rare fields <paramref name="rare"/> names. The reader takes every field it does not name as ZERO:
		/// these are one-shot values, present on the tick they mean something and gone on the next, so "absent" never
		/// means "as before".
		/// </summary>
		private static void WriteRareFields(Writer writer, in CharacterReplicateData value, byte rare)
		{
			writer.WriteUInt8Unpacked(rare);
			if ((rare & RARE_EQUIPMENT_BIT) != 0)
			{
				writer.WriteUInt8Unpacked(value.EquipmentRequest);
				writer.WriteInt16(value.EquipmentIndex);
			}
			if ((rare & RARE_CONVERGENCE_BIT) != 0)
			{
				writer.WriteUInt8Unpacked(value.ConvergenceDistance);
				writer.WriteInt8Unpacked(value.AimOriginRight);
				writer.WriteInt8Unpacked(value.AimOriginUp);
			}
			if ((rare & RARE_HIT_CLAIM_BIT) != 0)
			{
				writer.WriteUnsignedPackedWhole((uint)value.HitClaimVictim);
				writer.WriteUnsignedPackedWhole(value.HitClaimSpawnAge);
				writer.WriteUInt8Unpacked(value.HitClaimObject);
			}
		}

		/// <summary>Reads what <see cref="WriteRareFields"/> wrote into <paramref name="value"/>; fields not named are zeroed.</summary>
		private static void ReadRareFields(Reader reader, ref CharacterReplicateData value)
		{
			ClearRareFields(ref value);
			byte rare = reader.ReadUInt8Unpacked();
			if ((rare & RARE_EQUIPMENT_BIT) != 0)
			{
				value.EquipmentRequest = reader.ReadUInt8Unpacked();
				value.EquipmentIndex = reader.ReadInt16();
			}
			if ((rare & RARE_CONVERGENCE_BIT) != 0)
			{
				value.ConvergenceDistance = reader.ReadUInt8Unpacked();
				value.AimOriginRight = reader.ReadInt8Unpacked();
				value.AimOriginUp = reader.ReadInt8Unpacked();
			}
			if ((rare & RARE_HIT_CLAIM_BIT) != 0)
			{
				value.HitClaimVictim = (int)(uint)reader.ReadUnsignedPackedWhole();
				value.HitClaimSpawnAge = (ushort)reader.ReadUnsignedPackedWhole();
				value.HitClaimObject = reader.ReadUInt8Unpacked();
			}
		}

		/// <summary>The rare fields as an input without any carries them.</summary>
		private static void ClearRareFields(ref CharacterReplicateData value)
		{
			value.EquipmentRequest = 0;
			value.EquipmentIndex = 0;
			value.ConvergenceDistance = 0;
			value.AimOriginRight = 0;
			value.AimOriginUp = 0;
			value.HitClaimVictim = 0;
			value.HitClaimSpawnAge = 0;
			value.HitClaimObject = 0;
		}
		/// <summary>Bit flag for aim direction changes.</summary>
		private const byte AIM_DIRECTION_BIT = 1 << 4;
		/// <summary>Bit flag for activation flags changes.</summary>
		private const byte ACTIVATION_FLAGS_BIT = 1 << 5;
		/// <summary>Bit flag for queued ability ID changes.</summary>
		private const byte QUEUED_ABILITY_BIT = 1 << 6;
		/// <summary>Bit flag for the client's view-offset changes.</summary>
		private const byte VIEW_OFFSET_BIT = 1 << 7;

		/// <summary>
		/// Custom full serializer: writes all fields of <see cref="CharacterReplicateData"/>.
		/// Extension method discovered by FishNet codegen via naming convention.
		/// </summary>
		public static void WriteCharacterReplicateData(this Writer writer, CharacterReplicateData value)
		{
			// One byte each — see MoveAxisCompression. These are input axes in [-1,1], and the pair
			// is ClampMagnitude'd on read, so 1/127 is finer than anything downstream can use.
			writer.WriteInt8Unpacked(MoveAxisCompression.Encode(value.MoveAxisForward));
			writer.WriteInt8Unpacked(MoveAxisCompression.Encode(value.MoveAxisRight));
			writer.WriteInt32(value.MoveFlags);
			// Two bytes: how far behind present this client renders its peers, whole ticks plus a
			// 1/256 remainder, for lag compensation.
			writer.WriteUInt8Unpacked(value.ViewOffsetTicks);
			writer.WriteUInt8Unpacked(value.ViewOffsetFraction);
			// The exact view tick (offset from this input's tick) that supersedes the round-trip claim when present.
			writer.WriteUInt16Unpacked(value.ViewTickOffset);
			writer.WriteUInt8Unpacked(value.ViewTickFraction);
			// Packed yaw/pitch rather than a quaternion — see AimDirectionCompression for why the
			// wire format has to be one the producer can commit to exactly.
			writer.WriteUInt32Unpacked(AimDirectionCompression.Encode(value.AimDirection));
			// Zig-zag packed: one byte for the zero every camera on the character's line sends.
			writer.WriteSignedPackedWhole(value.HeadingOffset);
			writer.WriteInt32(value.ActivationFlags);
			writer.WriteInt64(value.QueuedAbilityID);
			/* The rare fields behind one byte that says which are here: the equipment request, the convergence distance
			 * and a hit claim. This form opens every packet, and the equipment pair alone used to cost it three bytes
			 * that were zero on all but one packet in thousands. */
			WriteRareFields(writer, in value, RareFields(in value));
		}

		/// <summary>
		/// Custom full deserializer: reads all fields of <see cref="CharacterReplicateData"/>.
		/// </summary>
		public static CharacterReplicateData ReadCharacterReplicateData(this Reader reader)
		{
			CharacterReplicateData value = new CharacterReplicateData
			{
				MoveAxisForward = MoveAxisCompression.Decode(reader.ReadInt8Unpacked()),
				MoveAxisRight = MoveAxisCompression.Decode(reader.ReadInt8Unpacked()),
				MoveFlags = reader.ReadInt32(),
				ViewOffsetTicks = reader.ReadUInt8Unpacked(),
				ViewOffsetFraction = reader.ReadUInt8Unpacked(),
				ViewTickOffset = reader.ReadUInt16Unpacked(),
				ViewTickFraction = reader.ReadUInt8Unpacked(),
				AimDirection = AimDirectionCompression.Decode(reader.ReadUInt32Unpacked()),
				HeadingOffset = (short)reader.ReadSignedPackedWhole(),
				ActivationFlags = reader.ReadInt32(),
				QueuedAbilityID = reader.ReadInt64(),
			};
			ReadRareFields(reader, ref value);
			return value;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void RegisterSerializers()
		{
			GenericWriter<CharacterReplicateData>.SetWrite(WriteCharacterReplicateData);
			GenericReader<CharacterReplicateData>.SetRead(ReadCharacterReplicateData);
			GenericDeltaWriter<CharacterReplicateData>.SetWrite(WriteDelta);
			GenericDeltaReader<CharacterReplicateData>.SetRead(ReadDelta);
		}

		/// <summary>
		/// Delta writer for <see cref="CharacterReplicateData"/>. Writes a 1-byte bitmask
		/// followed by delta-encoded values for only the changed fields.
		/// </summary>
		/// <param name="writer">Writer to serialize to.</param>
		/// <param name="prev">Previous replicate data.</param>
		/// <param name="next">Current replicate data.</param>
		/// <param name="option">Delta serializer option (Unset = auto).</param>
		/// <returns>True if any data was written.</returns>
		[DefaultDeltaWriter]
		internal static bool WriteDelta(
			Writer writer,
			CharacterReplicateData prev,
			CharacterReplicateData next,
			DeltaSerializerOption option)
		{
			byte flags = 0;
			/* Two distinct questions, which this used to conflate into one `forceWrite`.
			 *
			 * `mustEmit` — any option other than Unset — means the caller needs this writer to emit
			 * SOMETHING and return true, so the reader stays aligned. It does not mean "send every
			 * field": the flags word already tells the reader which fields are present, so unchanged
			 * fields can still be skipped. This is exactly how FishNet's own composite writers behave
			 * (see Writer.WriteDeltaVector3, which emits an all-unset flags byte and returns true).
			 *
			 * `fullSerialize` means every field goes out regardless of whether it changed — still as
			 * a delta against prev, since FishNet's primitives are difference-based. FishNet itself
			 * never asks for it: the first replicate entry of a packet (and a full reconcile) uses the
			 * regular serializer instead.
			 *
			 * Treating RootSerialize as "write everything" cost most of the compression: FishNet passes
			 * RootSerialize for every replicate entry after the first in a packet, and for every delta
			 * reconcile, so the common case was writing a full snapshot plus a flags word. Nested
			 * primitives are handed Unset unless this is a full serialize, for the same reason —
			 * FishNet's scalar delta writers always emit when handed a non-Unset option. */
			bool fullSerialize = option.FastContains(DeltaSerializerOption.FullSerialize);
			bool mustEmit = option != DeltaSerializerOption.Unset;
			DeltaSerializerOption fieldOption = fullSerialize ? option : DeltaSerializerOption.Unset;

			int flagPos = writer.Position;
			int startLength = writer.Length;
			writer.WriteUInt8Unpacked(0);

			/* Written whole rather than delta'd: the packed axis is already a single byte, so a
			 * varint difference could only ever match it and would cost a branch to decide. Both axes on a change to
			 * either: see MOVE_AXES_BIT for what the shared bit bought. */
			if (fullSerialize || prev.MoveAxisForward != next.MoveAxisForward || prev.MoveAxisRight != next.MoveAxisRight)
			{
				writer.WriteInt8Unpacked(MoveAxisCompression.Encode(next.MoveAxisForward));
				writer.WriteInt8Unpacked(MoveAxisCompression.Encode(next.MoveAxisRight));
				flags |= MOVE_AXES_BIT;
			}

			if (writer.WriteDeltaInt32(prev.MoveFlags, next.MoveFlags, fieldOption))
				flags |= MOVE_FLAGS_BIT;

			/* Written explicitly rather than through a delta primitive: it is one byte, and the
			 * broken WriteDeltaBoolean/ReadDeltaBoolean pair is a standing reminder that a
			 * primitive whose reader consumes a different number of bytes than its writer emits is
			 * indistinguishable from a working one until the stream is already misaligned. */
			/* Both view claims ride one bit (the flags byte is full). Only one of them changes at a time: the client holds the
			 * round-trip claim at zero once it sends the exact view tick, and the exact tick is resent only when it moves by
			 * more than a sixteenth of a tick. */
			if (fullSerialize ||
				prev.ViewOffsetTicks != next.ViewOffsetTicks ||
				prev.ViewOffsetFraction != next.ViewOffsetFraction ||
				prev.ViewTickOffset != next.ViewTickOffset ||
				prev.ViewTickFraction != next.ViewTickFraction)
			{
				writer.WriteUInt8Unpacked(next.ViewOffsetTicks);
				writer.WriteUInt8Unpacked(next.ViewOffsetFraction);
				writer.WriteUInt16Unpacked(next.ViewTickOffset);
				writer.WriteUInt8Unpacked(next.ViewTickFraction);
				flags |= VIEW_OFFSET_BIT;
			}

			/* Delta the PACKED aim rather than the decoded vector. Yaw and pitch move in small
			 * steps while a player turns, so the packed difference varint-packs to a byte or two
			 * where three floats could not. Decoding is exact on both sides because the producer
			 * already quantised the value. */
			if (writer.WriteDeltaUInt32(AimDirectionCompression.Encode(prev.AimDirection),
					AimDirectionCompression.Encode(next.AimDirection), fieldOption))
				flags |= AIM_DIRECTION_BIT;

			/* The heading offset, whole, on a tick it changes. Its own bit, so a camera on the character's line (where
			 * it stays zero) and a steady aim cost nothing for it. */
			if (fullSerialize || prev.HeadingOffset != next.HeadingOffset)
			{
				writer.WriteSignedPackedWhole(next.HeadingOffset);
				flags |= HEADING_OFFSET_BIT;
			}

			if (writer.WriteDeltaInt32(prev.ActivationFlags, next.ActivationFlags, fieldOption))
				flags |= ACTIVATION_FLAGS_BIT;

			if (writer.WriteDeltaInt64(prev.QueuedAbilityID, next.QueuedAbilityID, fieldOption))
				flags |= QUEUED_ABILITY_BIT;

			/* The rare fields (equipment request, convergence distance, hit claim): one-shot, so they are written when
			 * this input HAS one, not when one changed, and the reader zeroes them whenever the bit is clear. An input
			 * that follows one carrying them therefore has to reach the reader even if nothing else changed, or the
			 * reader would keep the previous input's request and run it twice. */
			byte rare = RareFields(in next);
			if (fullSerialize || rare != 0)
			{
				WriteRareFields(writer, in next, rare);
				flags |= RARE_BIT;
			}
			bool clearsRareFields = rare == 0 && RareFields(in prev) != 0;

			if (flags != 0 || mustEmit || clearsRareFields)
			{
				/* Insert rather than seek-write-seek: the Insert* helpers are fixed width and
				 * cannot silently change size. The placeholder here is a single byte written by
				 * WriteUInt8Unpacked and backfilled by InsertUInt8Unpacked; a packed backfill of a
				 * wider placeholder could overrun it and corrupt the first field written after it,
				 * which is why the fixed-width Insert helpers are used throughout. */
				writer.InsertUInt8Unpacked(flags, flagPos);
				return true;
			}

			/* Rewind Length as well as Position. Writer.Length only ever grows — every write
			 * does Length = Max(Length, Position) — and GetArraySegment sends 0..Length, so
			 * restoring Position alone left this placeholder's bytes inside the sent segment
			 * as trailing garbage whenever nothing was written after it. */
			writer.Position = flagPos;
			writer.Length = startLength;
			return false;
		}

		/// <summary>
		/// Delta reader for <see cref="CharacterReplicateData"/>. Reads the bitmask and
		/// reconstructs only the changed fields from their deltas.
		/// </summary>
		/// <param name="reader">Reader to deserialize from.</param>
		/// <param name="prev">Previous replicate data.</param>
		/// <returns>Reconstructed replicate data.</returns>
		[DefaultDeltaReader]
		internal static CharacterReplicateData ReadDelta(
			Reader reader,
			CharacterReplicateData prev)
		{
			byte flags = reader.ReadUInt8Unpacked();
			CharacterReplicateData result = prev;

			if ((flags & MOVE_AXES_BIT) != 0)
			{
				result.MoveAxisForward = MoveAxisCompression.Decode(reader.ReadInt8Unpacked());
				result.MoveAxisRight = MoveAxisCompression.Decode(reader.ReadInt8Unpacked());
			}

			if ((flags & MOVE_FLAGS_BIT) != 0)
				result.MoveFlags = reader.ReadDeltaInt32(prev.MoveFlags);

			if ((flags & VIEW_OFFSET_BIT) != 0)
			{
				result.ViewOffsetTicks = reader.ReadUInt8Unpacked();
				result.ViewOffsetFraction = reader.ReadUInt8Unpacked();
				result.ViewTickOffset = reader.ReadUInt16Unpacked();
				result.ViewTickFraction = reader.ReadUInt8Unpacked();
			}

			if ((flags & AIM_DIRECTION_BIT) != 0)
				result.AimDirection = AimDirectionCompression.Decode(
					reader.ReadDeltaUInt32(AimDirectionCompression.Encode(prev.AimDirection)));

			if ((flags & HEADING_OFFSET_BIT) != 0)
				result.HeadingOffset = (short)reader.ReadSignedPackedWhole();

			if ((flags & ACTIVATION_FLAGS_BIT) != 0)
				result.ActivationFlags = reader.ReadDeltaInt32(prev.ActivationFlags);

			if ((flags & QUEUED_ABILITY_BIT) != 0)
				result.QueuedAbilityID = reader.ReadDeltaInt64(prev.QueuedAbilityID);

			// One-shot fields: absent means none, never "as the previous input".
			if ((flags & RARE_BIT) != 0)
				ReadRareFields(reader, ref result);
			else
				ClearRareFields(ref result);

			return result;
		}
	}

	/// <summary>
	/// Custom delta serializers for <see cref="CharacterTransientGroundingReport"/>.
	/// <para>
	/// <b>Delta serializer</b>: Writes a 1-byte bitmask (6 bits for 6 fields)
	/// followed by delta-encoded values for only the changed fields.
	/// When the grounding status is stable and unchanged this writer declines entirely and sends
	/// NOTHING — the parent's flags word records its absence. It only emits a bitmask when something
	/// changed, or when a caller forces it, and nothing forces it today: FishNet writes a full
	/// reconcile with the regular serializer and hands the delta writers only RootSerialize, which
	/// the root reconcile turns into Unset for its fields.
	/// </para>
	/// </summary>
	public static class CharacterTransientGroundingReportDeltaSerializer
	{
		/// <summary>Bit flag for FoundAnyGround changes.</summary>
		private const byte FOUND_GROUND_BIT = 1 << 0;
		/// <summary>Bit flag for IsStableOnGround changes.</summary>
		private const byte STABLE_BIT = 1 << 1;
		/// <summary>Bit flag for SnappingPrevented changes.</summary>
		private const byte SNAPPING_BIT = 1 << 2;
		/// <summary>Bit flag for GroundNormal changes.</summary>
		private const byte GROUND_NORMAL_BIT = 1 << 3;
		/// <summary>Bit flag for InnerGroundNormal changes.</summary>
		private const byte INNER_NORMAL_BIT = 1 << 4;
		/// <summary>Bit flag for OuterGroundNormal changes.</summary>
		private const byte OUTER_NORMAL_BIT = 1 << 5;

		/// <summary>
		/// Custom full serializer: writes all fields of <see cref="CharacterTransientGroundingReport"/>.
		/// Called from <see cref="WriteKinematicCharacterMotorState"/> for its nested GroundingStatus.
		/// </summary>
		internal static void WriteCharacterTransientGroundingReport(this Writer writer, CharacterTransientGroundingReport value)
		{
			writer.WriteBoolean(value.FoundAnyGround);
			writer.WriteBoolean(value.IsStableOnGround);
			writer.WriteBoolean(value.SnappingPrevented);
			/* Normals are only written while grounded.
			 *
			 * An ungrounded status carries three zero normals — but NOT by construction. The motor
			 * assigns a fresh report on every ground probe and immediately seeds its GroundNormal
			 * with the character's up vector, so an airborne motor holds (0,1,0) there; it is
			 * KCCController.GetState that zeroes all three when FoundAnyGround is false, precisely
			 * so the value this writer diffs against is the value the reader reconstructs. Do not
			 * remove that without changing this. Skipping them also removes the one case where delta-encoding
			 * this struct cost more than writing it whole: leaving the ground used to change all
			 * three normals at once, which is the worst input a per-field delta can be handed.
			 *
			 * Packed as directions, not Vector3s. All three are unit normals, so two thirds of a
			 * Vector3's twelve bytes encode a magnitude that is always one. The packed form is
			 * four bytes at ~0.0055 degrees, which is finer than the Vector3 DELTA path managed
			 * anyway — FishNet quantises those components to 0.001, about 0.1 degrees on a unit
			 * vector — so this is more precise than what it replaces, not less.
			 *
			 * Precision here feeds slope classification against MaxStableSlopeAngle (60 degrees on
			 * the player prefab); a hundredth of a degree cannot move a character across that line.
			 * These normals are also re-derived by the motor on its next ground probe, so any error
			 * is transient rather than accumulating. */
			if (value.FoundAnyGround)
			{
				writer.WriteUInt32Unpacked(AimDirectionCompression.Encode(value.GroundNormal));
				writer.WriteUInt32Unpacked(AimDirectionCompression.Encode(value.InnerGroundNormal));
				writer.WriteUInt32Unpacked(AimDirectionCompression.Encode(value.OuterGroundNormal));
			}
		}

		/// <summary>
		/// Custom full deserializer: reads all fields of <see cref="CharacterTransientGroundingReport"/>.
		/// </summary>
		internal static CharacterTransientGroundingReport ReadCharacterTransientGroundingReport(this Reader reader)
		{
			CharacterTransientGroundingReport result = new CharacterTransientGroundingReport
			{
				FoundAnyGround = reader.ReadBoolean(),
				IsStableOnGround = reader.ReadBoolean(),
				SnappingPrevented = reader.ReadBoolean(),
			};

			// Mirrors the writer: normals are on the wire only while grounded, and an ungrounded
			// snapshot is all-zero normals — see the note in the writer, and KCCController.GetState,
			// which is what makes that true.
			if (result.FoundAnyGround)
			{
				result.GroundNormal = AimDirectionCompression.Decode(reader.ReadUInt32Unpacked());
				result.InnerGroundNormal = AimDirectionCompression.Decode(reader.ReadUInt32Unpacked());
				result.OuterGroundNormal = AimDirectionCompression.Decode(reader.ReadUInt32Unpacked());
			}

			return result;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void RegisterSerializers()
		{
			GenericWriter<CharacterTransientGroundingReport>.SetWrite(CharacterTransientGroundingReportDeltaSerializer.WriteCharacterTransientGroundingReport);
			GenericReader<CharacterTransientGroundingReport>.SetRead(CharacterTransientGroundingReportDeltaSerializer.ReadCharacterTransientGroundingReport);
			GenericDeltaWriter<CharacterTransientGroundingReport>.SetWrite(WriteDelta);
			GenericDeltaReader<CharacterTransientGroundingReport>.SetRead(ReadDelta);
		}

		/// <summary>
		/// Delta writer for <see cref="CharacterTransientGroundingReport"/>.
		/// Writes a 1-byte bitmask indicating which of the 6 fields changed,
		/// followed by delta-encoded values for only those fields.
		/// </summary>
		[DefaultDeltaWriter]
		internal static bool WriteDelta(
			Writer writer,
			CharacterTransientGroundingReport prev,
			CharacterTransientGroundingReport next,
			DeltaSerializerOption option)
		{
			byte flags = 0;
			// See CharacterReplicateDataDeltaSerializer.WriteDelta for why these are three separate
			// values rather than one forceWrite.
			bool fullSerialize = option.FastContains(DeltaSerializerOption.FullSerialize);
			bool mustEmit = option != DeltaSerializerOption.Unset;
			DeltaSerializerOption fieldOption = fullSerialize ? option : DeltaSerializerOption.Unset;

			int flagPos = writer.Position;
			int startLength = writer.Length;
			writer.WriteUInt8Unpacked(0);

			/* Booleans are written and read explicitly rather than through FishNet's
			 * Writer.WriteDeltaBoolean / Reader.ReadDeltaBoolean pair, which is not symmetric:
			 * WriteDeltaBoolean calls WriteBoolean and so emits a byte, while ReadDeltaBoolean is
			 * `return !valueA;` and consumes nothing. Every boolean routed through that pair
			 * therefore left a stray byte in the stream and, on a forced serialize where the
			 * writer emits a value equal to the previous one, handed back the inverse of the
			 * correct answer. Both faults are in the vendored FishNet, so they are avoided here
			 * rather than patched there — a plugin fix would be lost on the next upgrade. */
			if (fullSerialize || prev.FoundAnyGround != next.FoundAnyGround)
			{
				writer.WriteBoolean(next.FoundAnyGround);
				flags |= FOUND_GROUND_BIT;
			}

			if (fullSerialize || prev.IsStableOnGround != next.IsStableOnGround)
			{
				writer.WriteBoolean(next.IsStableOnGround);
				flags |= STABLE_BIT;
			}

			if (fullSerialize || prev.SnappingPrevented != next.SnappingPrevented)
			{
				writer.WriteBoolean(next.SnappingPrevented);
				flags |= SNAPPING_BIT;
			}

			/* Delta the PACKED normals, and only while grounded.
			 *
			 * Yaw and pitch creep in small steps as a character walks across a slope, so the packed
			 * difference varint-packs to a byte or two where three float components could not. An
			 * ungrounded snapshot has three zero normals because KCCController.GetState zeroes them
			 * (the motor itself seeds GroundNormal with the character's up vector), so skipping them
			 * there costs nothing and removes the worst input a per-field delta can be handed — all
			 * three changing at once as the character leaves the ground. The reader zeroes them from
			 * the FoundAnyGround flag instead, which matches the baseline the writer diffed against
			 * only because the producer normalised it. */
			if (next.FoundAnyGround)
			{
				if (writer.WriteDeltaUInt32(AimDirectionCompression.Encode(prev.GroundNormal),
						AimDirectionCompression.Encode(next.GroundNormal), fieldOption))
					flags |= GROUND_NORMAL_BIT;

				if (writer.WriteDeltaUInt32(AimDirectionCompression.Encode(prev.InnerGroundNormal),
						AimDirectionCompression.Encode(next.InnerGroundNormal), fieldOption))
					flags |= INNER_NORMAL_BIT;

				if (writer.WriteDeltaUInt32(AimDirectionCompression.Encode(prev.OuterGroundNormal),
						AimDirectionCompression.Encode(next.OuterGroundNormal), fieldOption))
					flags |= OUTER_NORMAL_BIT;
			}

			if (flags != 0 || mustEmit)
			{
				/* Insert rather than seek-write-seek: the Insert* helpers are fixed width and
				 * cannot silently change size. The placeholder here is a single byte written by
				 * WriteUInt8Unpacked and backfilled by InsertUInt8Unpacked; a packed backfill of a
				 * wider placeholder could overrun it and corrupt the first field written after it,
				 * which is why the fixed-width Insert helpers are used throughout. */
				writer.InsertUInt8Unpacked(flags, flagPos);
				return true;
			}

			/* Rewind Length as well as Position. Writer.Length only ever grows — every write
			 * does Length = Max(Length, Position) — and GetArraySegment sends 0..Length, so
			 * restoring Position alone left this placeholder's bytes inside the sent segment
			 * as trailing garbage whenever nothing was written after it. */
			writer.Position = flagPos;
			writer.Length = startLength;
			return false;
		}

		/// <summary>
		/// Delta reader for <see cref="CharacterTransientGroundingReport"/>.
		/// Reads the bitmask and reconstructs only the changed fields.
		/// </summary>
		[DefaultDeltaReader]
		internal static CharacterTransientGroundingReport ReadDelta(
			Reader reader,
			CharacterTransientGroundingReport prev)
		{
			byte flags = reader.ReadUInt8Unpacked();
			CharacterTransientGroundingReport result = prev;

			if ((flags & FOUND_GROUND_BIT) != 0)
				result.FoundAnyGround = reader.ReadBoolean();

			if ((flags & STABLE_BIT) != 0)
				result.IsStableOnGround = reader.ReadBoolean();

			if ((flags & SNAPPING_BIT) != 0)
				result.SnappingPrevented = reader.ReadBoolean();

			if ((flags & GROUND_NORMAL_BIT) != 0)
				result.GroundNormal = AimDirectionCompression.Decode(
					reader.ReadDeltaUInt32(AimDirectionCompression.Encode(prev.GroundNormal)));

			if ((flags & INNER_NORMAL_BIT) != 0)
				result.InnerGroundNormal = AimDirectionCompression.Decode(
					reader.ReadDeltaUInt32(AimDirectionCompression.Encode(prev.InnerGroundNormal)));

			if ((flags & OUTER_NORMAL_BIT) != 0)
				result.OuterGroundNormal = AimDirectionCompression.Decode(
					reader.ReadDeltaUInt32(AimDirectionCompression.Encode(prev.OuterGroundNormal)));

			/* Zero rather than carry forward. `result` starts as `prev`, so a character that was
			 * grounded last tick and is airborne now would otherwise keep the previous tick's
			 * normals — the writer deliberately sent none. This matches the writer's own baseline
			 * because KCCController.GetState zeroes an ungrounded snapshot's normals; the motor
			 * does not (it seeds GroundNormal with the character's up vector). */
			if (!result.FoundAnyGround)
			{
				result.GroundNormal = Vector3.zero;
				result.InnerGroundNormal = Vector3.zero;
				result.OuterGroundNormal = Vector3.zero;
			}

			return result;
		}
	}

	/// <summary>
	/// Custom delta serializers for <see cref="KinematicCharacterMotorState"/>.
	/// <para>
	/// <b>Delta serializer</b>: Writes a 2-byte bitmask over 16 bit positions carrying 15 fields
	/// and an extension (bit 4, once a retired gap — see the constants below: a further byte of
	/// flags for the climbing fields, sent only on a tick one of them changes)
	/// followed by delta-encoded values for only the changed fields.
	/// On a typical grounded walking tick, only Position, Rotation, BaseVelocity, and
	/// GroundingStatus change. On an idle tick where the character stands still this writer declines
	/// and sends nothing at all. Measured figures live in <c>PredictionBandwidthBenchmarkTests</c>
	/// rather than here, where they cannot go stale silently.
	/// </para>
	/// <para>
	/// The nested <see cref="CharacterTransientGroundingReport"/> uses its own
	/// delta serializer, so savings compound for unchanged grounding normals.
	/// </para>
	/// </summary>
	public static class KinematicCharacterMotorStateDeltaSerializer
	{
		/// <summary>Bit flag for Position changes.</summary>
		private const ushort POSITION_BIT = 1 << 0;
		/// <summary>Bit flag for Rotation changes.</summary>
		private const ushort ROTATION_BIT = 1 << 1;
		/// <summary>Bit flag for BaseVelocity changes.</summary>
		private const ushort VELOCITY_BIT = 1 << 2;
		/// <summary>Bit flag for CurrentPlatformID changes.</summary>
		private const ushort PLATFORM_ID_BIT = 1 << 3;
		/* Bit 4 carried LastPlatformPosition, a field nothing ever read (platform velocity comes from
		 * KCCPlatform.LastCompletedTickVelocity), and was retired as a gap rather than renumbered. It
		 * now marks the EXTENSION: when set, a second byte of flags follows (EXT_* below) and then
		 * the fields it names. The sixteen bits were all spoken for, and widening the mask would put
		 * a byte on every reconcile; the extension costs one only on a tick its fields change. No
		 * later field moved, and a build never talks to another built from different source. */
		/// <summary>Bit flag: an extension byte of further flags follows (<see cref="EXT_CLIMBABLE_BIT"/> and on).</summary>
		private const ushort EXTENSION_BIT = 1 << 4;
		/// <summary>Bit flag for MustUnground changes.</summary>
		private const ushort MUST_UNGROUND_BIT = 1 << 5;
		/// <summary>Bit flag for MustUngroundTime changes.</summary>
		private const ushort MUST_UNGROUND_TIME_BIT = 1 << 6;
		/// <summary>Bit flag for LastMovementIterationFoundAnyGround changes.</summary>
		private const ushort LAST_FOUND_GROUND_BIT = 1 << 7;
		/// <summary>Bit flag for GroundingStatus changes.</summary>
		private const ushort GROUNDING_BIT = 1 << 8;
		/// <summary>Bit flag for AttachedRigidbodyVelocity changes.</summary>
		private const ushort ATTACHED_RB_VEL_BIT = 1 << 9;
		/// <summary>Bit flag for IsCrouching changes.</summary>
		private const ushort IS_CROUCHING_BIT = 1 << 10;
		/// <summary>Bit flag for JumpRequested changes.</summary>
		private const ushort JUMP_REQUESTED_BIT = 1 << 11;
		/// <summary>Bit flag for TimeSinceLastAbleToJump changes.</summary>
		private const ushort TIME_SINCE_JUMP_BIT = 1 << 12;
		/// <summary>Bit flag for TimeSinceJumpRequested changes.</summary>
		private const ushort TIME_SINCE_JUMP_REQ_BIT = 1 << 13;
		/// <summary>Bit flag for IsSwimming changes.</summary>
		private const ushort IS_SWIMMING_BIT = 1 << 14;
		/// <summary>Bit flag for ClimbOutTicks changes.</summary>
		private const ushort CLIMB_OUT_TICKS_BIT = 1 << 15;

		/// <summary>Extension flag for Climbable changes.</summary>
		private const byte EXT_CLIMBABLE_BIT = 1 << 0;
		/// <summary>Extension flag for ClimbPhase changes.</summary>
		private const byte EXT_CLIMB_PHASE_BIT = 1 << 1;
		/// <summary>Extension flag for ClimbTicks changes.</summary>
		private const byte EXT_CLIMB_TICKS_BIT = 1 << 2;
		/// <summary>Extension flag for IsFlying changes.</summary>
		private const byte EXT_IS_FLYING_BIT = 1 << 3;
		/// <summary>Extension flag for MotionTicks changes (an ability rush).</summary>
		private const byte EXT_MOTION_TICKS_BIT = 1 << 4;
		/// <summary>Extension flag for MotionSpeed changes.</summary>
		private const byte EXT_MOTION_SPEED_BIT = 1 << 5;
		/// <summary>Extension flag for MotionYaw changes.</summary>
		private const byte EXT_MOTION_YAW_BIT = 1 << 6;

		/// <summary>
		/// Custom full serializer: writes all fields of <see cref="KinematicCharacterMotorState"/>.
		/// Nested <see cref="CharacterTransientGroundingReport"/> uses its full serializer.
		/// Extension method discovered by FishNet codegen via naming convention.
		/// </summary>
		public static void WriteKinematicCharacterMotorState(this Writer writer, KinematicCharacterMotorState value)
		{
			writer.WriteVector3(value.Position);
			/* 64-bit packing. This is the full reconcile every following delta is written against
			 * (FishNet writes one at least once a second), and the owner REPLAYS from it: KCCController.UpdateRotation slerps from
			 * Motor.TransientRotation, so an error injected here decays over several ticks rather
			 * than being overwritten, and Motor.CharacterUp — derived from this rotation — is the
			 * basis the movement input is projected onto. The 32-bit form measured 0.43 degrees
			 * mean and 1.24 degrees worst, which is the same class of owner-versus-server drift the
			 * aim quantisation was introduced to remove. Four bytes once a second per player. */
			// Exact, like every other field of the full form: a reconcile must restore the server's state bit for bit
			// (see LosslessFloatDelta). Sixteen bytes once a second per player.
			LosslessFloatDelta.WriteQuaternion(writer, value.Rotation);
			writer.WriteVector3(value.BaseVelocity);
			writer.WriteInt64(value.CurrentPlatformID);
			writer.WriteBoolean(value.MustUnground);
			writer.WriteSingle(value.MustUngroundTime);
			writer.WriteBoolean(value.LastMovementIterationFoundAnyGround);
			CharacterTransientGroundingReportDeltaSerializer.WriteCharacterTransientGroundingReport(writer, value.GroundingStatus);
			writer.WriteVector3(value.AttachedRigidbodyVelocity);
			writer.WriteBoolean(value.IsCrouching);
			writer.WriteBoolean(value.JumpRequested);
			writer.WriteSingle(value.TimeSinceLastAbleToJump);
			writer.WriteSingle(value.TimeSinceJumpRequested);
			writer.WriteBoolean(value.IsSwimming);
			writer.WriteUInt8Unpacked(value.ClimbOutTicks);
			writer.WriteUInt16Unpacked(value.Climbable);
			writer.WriteUInt8Unpacked(value.ClimbPhase);
			writer.WriteUInt8Unpacked(value.ClimbTicks);
			writer.WriteBoolean(value.IsFlying);
			writer.WriteUInt8Unpacked(value.MotionTicks);
			writer.WriteUInt16Unpacked(value.MotionSpeed);
			writer.WriteUInt16Unpacked(value.MotionYaw);
		}

		/// <summary>
		/// Custom full deserializer: reads all fields of <see cref="KinematicCharacterMotorState"/>.
		/// </summary>
		public static KinematicCharacterMotorState ReadKinematicCharacterMotorState(this Reader reader)
		{
			return new KinematicCharacterMotorState
			{
				Position = reader.ReadVector3(),
				Rotation = LosslessFloatDelta.ReadQuaternion(reader),
				BaseVelocity = reader.ReadVector3(),
				CurrentPlatformID = reader.ReadInt64(),
				MustUnground = reader.ReadBoolean(),
				MustUngroundTime = reader.ReadSingle(),
				LastMovementIterationFoundAnyGround = reader.ReadBoolean(),
				GroundingStatus = CharacterTransientGroundingReportDeltaSerializer.ReadCharacterTransientGroundingReport(reader),
				AttachedRigidbodyVelocity = reader.ReadVector3(),
				IsCrouching = reader.ReadBoolean(),
				JumpRequested = reader.ReadBoolean(),
				TimeSinceLastAbleToJump = reader.ReadSingle(),
				TimeSinceJumpRequested = reader.ReadSingle(),
				IsSwimming = reader.ReadBoolean(),
				ClimbOutTicks = reader.ReadUInt8Unpacked(),
				Climbable = reader.ReadUInt16Unpacked(),
				ClimbPhase = reader.ReadUInt8Unpacked(),
				ClimbTicks = reader.ReadUInt8Unpacked(),
				IsFlying = reader.ReadBoolean(),
				MotionTicks = reader.ReadUInt8Unpacked(),
				MotionSpeed = reader.ReadUInt16Unpacked(),
				MotionYaw = reader.ReadUInt16Unpacked(),
			};
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void RegisterSerializers()
		{
			GenericWriter<KinematicCharacterMotorState>.SetWrite(WriteKinematicCharacterMotorState);
			GenericReader<KinematicCharacterMotorState>.SetRead(ReadKinematicCharacterMotorState);
			GenericDeltaWriter<KinematicCharacterMotorState>.SetWrite(WriteDelta);
			GenericDeltaReader<KinematicCharacterMotorState>.SetRead(ReadDelta);
		}

		/// <summary>
		/// Delta writer for <see cref="KinematicCharacterMotorState"/>.
		/// Writes a 2-byte bitmask indicating which of the 15 fields (and whether any of the
		/// extension's) changed, followed by delta-encoded values for only those fields.
		/// </summary>
		/// <param name="writer">Writer to serialize to.</param>
		/// <param name="prev">Previous replicate data.</param>
		/// <param name="next">Current replicate data.</param>
		/// <param name="option">Delta serializer option (Unset = auto).</param>
		/// <returns>True if any data was written.</returns>
		[DefaultDeltaWriter]
		internal static bool WriteDelta(
			Writer writer,
			KinematicCharacterMotorState prev,
			KinematicCharacterMotorState next,
			DeltaSerializerOption option)
		{
			ushort flags = 0;
			// See CharacterReplicateDataDeltaSerializer.WriteDelta for why these are three separate
			// values rather than one forceWrite.
			bool fullSerialize = option.FastContains(DeltaSerializerOption.FullSerialize);
			bool mustEmit = option != DeltaSerializerOption.Unset;
			DeltaSerializerOption fieldOption = fullSerialize ? option : DeltaSerializerOption.Unset;

			/* No mode byte. The fork led with one and wrote an absolute snapshot on FullSerialize, so
			 * that promoting this type to a ROOT reconcile could not ship a "full" payload that still
			 * needed the reader's baseline. FishNet now owns that case for every root: a full
			 * reconcile goes through the REGULAR serializer (WriteKinematicCharacterMotorState) behind
			 * its own header, and the delta writer is only handed RootSerialize. FullSerialize here
			 * means every field present, still relative to prev, exactly as FishNet's own composite
			 * delta writers treat it. Nested inside CharacterReconcileData it is only ever handed
			 * Unset. One byte saved on every reconcile whose motor moved. */
			int flagPos = writer.Position;
			int startLength = writer.Length;
			writer.WriteUInt16(0);

			/* Lossless: the bit-pattern difference of each changed float (LosslessFloatDelta). FishNet's own vector and
			 * quaternion deltas round to 1 mm / 1e-4 and drop smaller changes, so a reconcile restored the owner a
			 * millimetre or two from the server and every threshold the motor decides on (the 5 mm ground probe on a steep
			 * slope, a climb's arrival checks) could come out differently on the replay. */
			if (LosslessFloatDelta.WriteVector3(writer, prev.Position, next.Position, fullSerialize))
				flags |= POSITION_BIT;

			if (LosslessFloatDelta.WriteQuaternion(writer, prev.Rotation, next.Rotation, fullSerialize))
				flags |= ROTATION_BIT;

			if (LosslessFloatDelta.WriteVector3(writer, prev.BaseVelocity, next.BaseVelocity, fullSerialize))
				flags |= VELOCITY_BIT;

			if (writer.WriteDeltaInt64(prev.CurrentPlatformID, next.CurrentPlatformID, fieldOption))
				flags |= PLATFORM_ID_BIT;

			// Booleans written explicitly — see the note in
			// CharacterTransientGroundingReportDeltaSerializer.WriteDelta.
			if (fullSerialize || prev.MustUnground != next.MustUnground)
			{
				writer.WriteBoolean(next.MustUnground);
				flags |= MUST_UNGROUND_BIT;
			}

			if (fullSerialize || prev.MustUngroundTime != next.MustUngroundTime)
			{
				writer.WriteSingle(next.MustUngroundTime);
				flags |= MUST_UNGROUND_TIME_BIT;
			}

			if (fullSerialize || prev.LastMovementIterationFoundAnyGround != next.LastMovementIterationFoundAnyGround)
			{
				writer.WriteBoolean(next.LastMovementIterationFoundAnyGround);
				flags |= LAST_FOUND_GROUND_BIT;
			}

			if (CharacterTransientGroundingReportDeltaSerializer.WriteDelta(writer, prev.GroundingStatus, next.GroundingStatus, fieldOption))
				flags |= GROUNDING_BIT;

			if (LosslessFloatDelta.WriteVector3(writer, prev.AttachedRigidbodyVelocity, next.AttachedRigidbodyVelocity, fullSerialize))
				flags |= ATTACHED_RB_VEL_BIT;

			if (fullSerialize || prev.IsCrouching != next.IsCrouching)
			{
				writer.WriteBoolean(next.IsCrouching);
				flags |= IS_CROUCHING_BIT;
			}

			if (fullSerialize || prev.JumpRequested != next.JumpRequested)
			{
				writer.WriteBoolean(next.JumpRequested);
				flags |= JUMP_REQUESTED_BIT;
			}

			if (fullSerialize || prev.TimeSinceLastAbleToJump != next.TimeSinceLastAbleToJump)
			{
				writer.WriteSingle(next.TimeSinceLastAbleToJump);
				flags |= TIME_SINCE_JUMP_BIT;
			}

			if (fullSerialize || prev.TimeSinceJumpRequested != next.TimeSinceJumpRequested)
			{
				writer.WriteSingle(next.TimeSinceJumpRequested);
				flags |= TIME_SINCE_JUMP_REQ_BIT;
			}

			if (fullSerialize || prev.IsSwimming != next.IsSwimming)
			{
				writer.WriteBoolean(next.IsSwimming);
				flags |= IS_SWIMMING_BIT;
			}

			if (fullSerialize || prev.ClimbOutTicks != next.ClimbOutTicks)
			{
				writer.WriteUInt8Unpacked(next.ClimbOutTicks);
				flags |= CLIMB_OUT_TICKS_BIT;
			}

			// The extension: its own byte of flags, then the fields it names. Written last, so every field above keeps its place.
			byte extension = 0;
			if (fullSerialize || prev.Climbable != next.Climbable)
			{
				extension |= EXT_CLIMBABLE_BIT;
			}
			if (fullSerialize || prev.ClimbPhase != next.ClimbPhase)
			{
				extension |= EXT_CLIMB_PHASE_BIT;
			}
			if (fullSerialize || prev.ClimbTicks != next.ClimbTicks)
			{
				extension |= EXT_CLIMB_TICKS_BIT;
			}
			if (fullSerialize || prev.IsFlying != next.IsFlying)
			{
				extension |= EXT_IS_FLYING_BIT;
			}
			if (fullSerialize || prev.MotionTicks != next.MotionTicks)
			{
				extension |= EXT_MOTION_TICKS_BIT;
			}
			if (fullSerialize || prev.MotionSpeed != next.MotionSpeed)
			{
				extension |= EXT_MOTION_SPEED_BIT;
			}
			if (fullSerialize || prev.MotionYaw != next.MotionYaw)
			{
				extension |= EXT_MOTION_YAW_BIT;
			}
			if (extension != 0)
			{
				writer.WriteUInt8Unpacked(extension);
				if ((extension & EXT_CLIMBABLE_BIT) != 0)
				{
					writer.WriteUInt16Unpacked(next.Climbable);
				}
				if ((extension & EXT_CLIMB_PHASE_BIT) != 0)
				{
					writer.WriteUInt8Unpacked(next.ClimbPhase);
				}
				if ((extension & EXT_CLIMB_TICKS_BIT) != 0)
				{
					writer.WriteUInt8Unpacked(next.ClimbTicks);
				}
				if ((extension & EXT_IS_FLYING_BIT) != 0)
				{
					writer.WriteBoolean(next.IsFlying);
				}
				if ((extension & EXT_MOTION_TICKS_BIT) != 0)
				{
					writer.WriteUInt8Unpacked(next.MotionTicks);
				}
				if ((extension & EXT_MOTION_SPEED_BIT) != 0)
				{
					writer.WriteUInt16Unpacked(next.MotionSpeed);
				}
				if ((extension & EXT_MOTION_YAW_BIT) != 0)
				{
					writer.WriteUInt16Unpacked(next.MotionYaw);
				}
				flags |= EXTENSION_BIT;
			}

			if (flags != 0 || mustEmit)
			{
				/* Insert rather than seek-write-seek: the Insert* helpers are fixed width and
				 * cannot silently change size, whereas WriteUInt16 is only unpacked today
				 * because of a standing 'todo: should be using WritePackedWhole' in FishNet's
				 * Writer. A packed backfill would overrun the placeholder and corrupt the
				 * first field written after it. */
				writer.InsertUInt16Unpacked(flags, flagPos);
				return true;
			}

			/* Rewind Length as well as Position. Writer.Length only ever grows — every write
			 * does Length = Max(Length, Position) — and GetArraySegment sends 0..Length, so
			 * restoring Position alone left this placeholder's bytes inside the sent segment
			 * as trailing garbage whenever nothing was written after it. */
			writer.Position = flagPos;
			writer.Length = startLength;
			return false;
		}

		/// <summary>
		/// Delta reader for <see cref="KinematicCharacterMotorState"/>.
		/// Reads the bitmask and reconstructs only the changed fields from their deltas,
		/// carrying forward unchanged fields from the previous value.
		/// </summary>
		/// <param name="reader">Reader to deserialize from.</param>
		/// <param name="prev">Previous motor state.</param>
		/// <returns>Reconstructed motor state.</returns>
		[DefaultDeltaReader]
		internal static KinematicCharacterMotorState ReadDelta(
			Reader reader,
			KinematicCharacterMotorState prev)
		{
			ushort flags = reader.ReadUInt16();
			KinematicCharacterMotorState result = prev;

			if ((flags & POSITION_BIT) != 0)
				result.Position = LosslessFloatDelta.ReadVector3(reader, prev.Position);

			if ((flags & ROTATION_BIT) != 0)
				result.Rotation = LosslessFloatDelta.ReadQuaternion(reader, prev.Rotation);

			if ((flags & VELOCITY_BIT) != 0)
				result.BaseVelocity = LosslessFloatDelta.ReadVector3(reader, prev.BaseVelocity);

			if ((flags & PLATFORM_ID_BIT) != 0)
				result.CurrentPlatformID = reader.ReadDeltaInt64(prev.CurrentPlatformID);

			if ((flags & MUST_UNGROUND_BIT) != 0)
				result.MustUnground = reader.ReadBoolean();

			if ((flags & MUST_UNGROUND_TIME_BIT) != 0)
				result.MustUngroundTime = reader.ReadSingle();

			if ((flags & LAST_FOUND_GROUND_BIT) != 0)
				result.LastMovementIterationFoundAnyGround = reader.ReadBoolean();

			if ((flags & GROUNDING_BIT) != 0)
				result.GroundingStatus = CharacterTransientGroundingReportDeltaSerializer.ReadDelta(reader, prev.GroundingStatus);

			if ((flags & ATTACHED_RB_VEL_BIT) != 0)
				result.AttachedRigidbodyVelocity = LosslessFloatDelta.ReadVector3(reader, prev.AttachedRigidbodyVelocity);

			if ((flags & IS_CROUCHING_BIT) != 0)
				result.IsCrouching = reader.ReadBoolean();

			if ((flags & JUMP_REQUESTED_BIT) != 0)
				result.JumpRequested = reader.ReadBoolean();

			if ((flags & TIME_SINCE_JUMP_BIT) != 0)
				result.TimeSinceLastAbleToJump = reader.ReadSingle();

			if ((flags & TIME_SINCE_JUMP_REQ_BIT) != 0)
				result.TimeSinceJumpRequested = reader.ReadSingle();

			if ((flags & IS_SWIMMING_BIT) != 0)
				result.IsSwimming = reader.ReadBoolean();

			if ((flags & CLIMB_OUT_TICKS_BIT) != 0)
				result.ClimbOutTicks = reader.ReadUInt8Unpacked();

			if ((flags & EXTENSION_BIT) != 0)
			{
				byte extension = reader.ReadUInt8Unpacked();
				if ((extension & EXT_CLIMBABLE_BIT) != 0)
					result.Climbable = reader.ReadUInt16Unpacked();
				if ((extension & EXT_CLIMB_PHASE_BIT) != 0)
					result.ClimbPhase = reader.ReadUInt8Unpacked();
				if ((extension & EXT_CLIMB_TICKS_BIT) != 0)
					result.ClimbTicks = reader.ReadUInt8Unpacked();
				if ((extension & EXT_IS_FLYING_BIT) != 0)
					result.IsFlying = reader.ReadBoolean();
				if ((extension & EXT_MOTION_TICKS_BIT) != 0)
					result.MotionTicks = reader.ReadUInt8Unpacked();
				if ((extension & EXT_MOTION_SPEED_BIT) != 0)
					result.MotionSpeed = reader.ReadUInt16Unpacked();
				if ((extension & EXT_MOTION_YAW_BIT) != 0)
					result.MotionYaw = reader.ReadUInt16Unpacked();
			}

			return result;
		}
	}
}