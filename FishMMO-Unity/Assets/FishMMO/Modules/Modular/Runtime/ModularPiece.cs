using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FishMMO.Shared.Modular
{
	/// <summary>One piece of a building: which prefab of the kit, and where it stands in the building's own space.</summary>
	[Serializable]
	public struct ModularPiece
	{
		public int Slot;
		public int Variant;
		public Vector3 Position;
		/// <summary>Turn about the vertical axis, degrees.</summary>
		public float Yaw;
		public Vector3 Scale;
		/// <summary>What it is drawn with and hidden with: a room, a storey.</summary>
		public int Group;
		/// <summary>Which of the building's kits it is from (<see cref="ModularDesign.Kits"/>).</summary>
		public int Kit;

		public ModularPiece(int slot, int variant, Vector3 position, float yaw, int group, int kit = 0)
		{
			Slot = slot;
			Variant = variant;
			Position = position;
			Yaw = yaw;
			Scale = Vector3.one;
			Group = group;
			Kit = kit;
		}

		public Matrix4x4 Place => Matrix4x4.TRS(Position, Quaternion.Euler(0f, Yaw, 0f), Scale);
	}

	/// <summary>
	/// Writes a building's pieces as bytes: grouped by slot, each place as steps from the one before. A place is exact to a
	/// millimetre and a turn to a hundredth of a degree; a piece on the grid takes about three bytes, however many variants
	/// its slot has.
	/// </summary>
	public static class ModularPacking
	{
		private const byte Version = 2;
		// What the first byte of a piece says: its quarter turn, its variant if that is a small one, and what else follows.
		private const int VariantShift = 2, VariantLong = 7, RisesFlag = 32, MovesFlag = 64, OddFlag = 128;
		// In place of the quarter turn, for a piece with a turn or a scale of its own.
		private const int ScaledFlag = 1;
		private const float PlaceSteps = 1000f, TurnSteps = 100f, ScaleSteps = 1000f;

		/// <summary>The bytes of a list. The order of pieces is not kept: <see cref="Read"/> returns them by group and slot.</summary>
		public static byte[] Write(IReadOnlyList<ModularPiece> pieces)
		{
			var sorted = new List<Whole>(pieces.Count);
			foreach (ModularPiece piece in pieces)
			{
				sorted.Add(new Whole(piece));
			}
			sorted.Sort();
			using (var stream = new MemoryStream())
			{
				stream.WriteByte(Version);
				Unsigned(stream, sorted.Count);
				int group = 0, x = 0, y = 0, z = 0;
				for (int i = 0; i < sorted.Count;)
				{
					int end = i + 1;
					while (end < sorted.Count && sorted[end].SameRun(sorted[i]))
					{
						end++;
					}
					Whole head = sorted[i];
					Unsigned(stream, end - i);
					Signed(stream, head.Group - group);
					Unsigned(stream, head.Kit);
					Unsigned(stream, head.Slot);
					group = head.Group;
					for (; i < end; i++)
					{
						Whole at = sorted[i];
						bool scaled = at.ScaleX != 1000 || at.ScaleY != 1000 || at.ScaleZ != 1000, odd = scaled || at.Turn % Quarter != 0;
						int first = Math.Min(at.Variant, VariantLong) << VariantShift | (at.Y != y ? RisesFlag : 0) | (at.Z != z ? MovesFlag : 0);
						stream.WriteByte((byte)(first | (odd ? OddFlag | (scaled ? ScaledFlag : 0) : at.Turn / Quarter)));
						if (at.Variant >= VariantLong)
						{
							Unsigned(stream, at.Variant - VariantLong);
						}
						if (odd)
						{
							Unsigned(stream, at.Turn);
						}
						if (scaled)
						{
							Signed(stream, at.ScaleX);
							Signed(stream, at.ScaleY);
							Signed(stream, at.ScaleZ);
						}
						Step(stream, at.X - x);
						if (at.Y != y)
						{
							Step(stream, at.Y - y);
						}
						if (at.Z != z)
						{
							Step(stream, at.Z - z);
						}
						x = at.X;
						y = at.Y;
						z = at.Z;
					}
				}
				return stream.ToArray();
			}
		}

		/// <summary>The pieces of a list written by <see cref="Write"/>; empty for no bytes.</summary>
		/// <exception cref="InvalidDataException">The bytes are cut short or of another version.</exception>
		public static List<ModularPiece> Read(byte[] bytes)
		{
			var pieces = new List<ModularPiece>();
			if (bytes == null || bytes.Length == 0)
			{
				return pieces;
			}
			var reader = new Reader { Bytes = bytes };
			int version = reader.Byte();
			if (version != Version)
			{
				throw new InvalidDataException($"A list of pieces has version {version}; {Version} was expected. Build it again.");
			}
			int count = reader.Unsigned();
			int group = 0, x = 0, y = 0, z = 0;
			while (pieces.Count < count)
			{
				int run = reader.Unsigned();
				group += reader.Signed();
				int kit = reader.Unsigned(), slot = reader.Unsigned();
				if (run <= 0 || run > count - pieces.Count)
				{
					throw new InvalidDataException("A list of pieces is damaged. Build it again.");
				}
				for (int i = 0; i < run; i++)
				{
					int first = reader.Byte(), variant = first >> VariantShift & VariantLong;
					variant += variant == VariantLong ? reader.Unsigned() : 0;
					bool odd = (first & OddFlag) != 0;
					int turn = odd ? reader.Unsigned() : (first & 3) * Quarter;
					Vector3 scale = Vector3.one;
					if (odd && (first & ScaledFlag) != 0)
					{
						float sx = reader.Signed() / ScaleSteps, sy = reader.Signed() / ScaleSteps, sz = reader.Signed() / ScaleSteps;
						scale = new Vector3(sx, sy, sz);
					}
					x += reader.Step();
					y += (first & RisesFlag) != 0 ? reader.Step() : 0;
					z += (first & MovesFlag) != 0 ? reader.Step() : 0;
					pieces.Add(new ModularPiece(slot, variant, new Vector3(x / PlaceSteps, y / PlaceSteps, z / PlaceSteps), turn / TurnSteps, group, kit) { Scale = scale });
				}
			}
			return pieces;
		}

		/// <summary>A piece in whole steps, ordered so that equal slots and neighbouring places come together.</summary>
		private readonly struct Whole : IComparable<Whole>
		{
			public readonly int Group, Kit, Slot, Variant, Turn, ScaleX, ScaleY, ScaleZ, X, Y, Z;

			public Whole(in ModularPiece piece)
			{
				Group = piece.Group;
				Kit = piece.Kit;
				Slot = piece.Slot;
				Variant = piece.Variant;
				int turn = (int)Math.Round(piece.Yaw * TurnSteps) % 36000;
				Turn = turn < 0 ? turn + 36000 : turn;
				ScaleX = (int)Math.Round(piece.Scale.x * ScaleSteps);
				ScaleY = (int)Math.Round(piece.Scale.y * ScaleSteps);
				ScaleZ = (int)Math.Round(piece.Scale.z * ScaleSteps);
				X = (int)Math.Round(piece.Position.x * PlaceSteps);
				Y = (int)Math.Round(piece.Position.y * PlaceSteps);
				Z = (int)Math.Round(piece.Position.z * PlaceSteps);
			}

			public bool SameRun(in Whole other)
			{
				return Group == other.Group && Kit == other.Kit && Slot == other.Slot;
			}

			public int CompareTo(Whole other)
			{
				int by = Group.CompareTo(other.Group);
				by = by != 0 ? by : Kit.CompareTo(other.Kit);
				by = by != 0 ? by : Slot.CompareTo(other.Slot);
				by = by != 0 ? by : Y.CompareTo(other.Y);
				by = by != 0 ? by : Z.CompareTo(other.Z);
				by = by != 0 ? by : X.CompareTo(other.X);
				by = by != 0 ? by : Variant.CompareTo(other.Variant);
				by = by != 0 ? by : Turn.CompareTo(other.Turn);
				by = by != 0 ? by : ScaleX.CompareTo(other.ScaleX);
				by = by != 0 ? by : ScaleY.CompareTo(other.ScaleY);
				return by != 0 ? by : ScaleZ.CompareTo(other.ScaleZ);
			}
		}

		// Most steps are a whole number of half metres; those take one byte.
		private const int Module = 500;
		private const int Quarter = 9000;

		private static void Step(Stream stream, int step)
		{
			if (step % Module == 0)
			{
				Unsigned(stream, Zig(step / Module) << 1);
			}
			else
			{
				Unsigned(stream, (Zig(step) << 1) | 1);
			}
		}

		private static int Zig(int value) => (value << 1) ^ (value >> 31);
		private static int Zag(int value) => (int)((uint)value >> 1) ^ -(value & 1);

		private static void Signed(Stream stream, int value) => Unsigned(stream, Zig(value));

		private static void Unsigned(Stream stream, int value)
		{
			uint left = (uint)value;
			while (left >= 0x80)
			{
				stream.WriteByte((byte)(left | 0x80));
				left >>= 7;
			}
			stream.WriteByte((byte)left);
		}

		private struct Reader
		{
			public byte[] Bytes;
			private int at;

			public int Byte()
			{
				if (at >= Bytes.Length)
				{
					throw new InvalidDataException("A list of pieces is cut short. Build it again.");
				}
				return Bytes[at++];
			}

			public int Unsigned()
			{
				uint value = 0;
				for (int shift = 0; shift < 35; shift += 7)
				{
					int next = Byte();
					value |= (uint)(next & 0x7F) << shift;
					if (next < 0x80)
					{
						break;
					}
				}
				return (int)value;
			}

			public int Signed() => Zag(Unsigned());

			public int Step()
			{
				int value = Unsigned();
				return (value & 1) == 0 ? Zag((int)((uint)value >> 1)) * Module : Zag((int)((uint)value >> 1));
			}
		}
	}
}
