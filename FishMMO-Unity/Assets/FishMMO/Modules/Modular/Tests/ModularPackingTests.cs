using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Shared.Modular;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>The short list a building is stored and sent as.</summary>
	[TestFixture]
	public class ModularPackingTests
	{
		private static List<ModularPiece> Made(int seed, int count)
		{
			var random = new System.Random(seed);
			var pieces = new List<ModularPiece>(count);
			for (int i = 0; i < count; i++)
			{
				var piece = new ModularPiece(random.Next(60), random.Next(5), new Vector3(random.Next(-200, 200) * 2.5f, random.Next(-4, 8) * 2.5f, random.Next(-200, 200) * 2.5f), random.Next(4) * 90f, random.Next(-1, 40), random.Next(3));
				if (random.Next(4) == 0)
				{
					piece.Position += new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
					piece.Yaw = (float)(random.NextDouble() * 720.0 - 360.0);
				}
				if (random.Next(10) == 0)
				{
					piece.Scale = new Vector3(random.Next(2) == 0 ? -1f : 1f, 0.5f + (float)random.NextDouble(), 1f);
				}
				pieces.Add(piece);
			}
			return pieces;
		}

		[Test]
		public void AList_ComesBackAsItWas_ToAMillimetre()
		{
			for (int seed = 0; seed < 200; seed++)
			{
				List<ModularPiece> before = Made(seed, seed * 5);
				List<ModularPiece> after = ModularPacking.Read(ModularPacking.Write(before));
				Assert.AreEqual(before.Count, after.Count, $"seed {seed}");
				var left = after.GroupBy(p => (p.Slot, p.Variant, p.Group, p.Kit)).ToDictionary(g => g.Key, g => g.ToList());
				foreach (ModularPiece piece in before)
				{
					List<ModularPiece> alike = left[(piece.Slot, piece.Variant, piece.Group, piece.Kit)];
					int found = alike.FindIndex(p => (p.Position - piece.Position).magnitude < 0.002f && Mathf.Abs(Mathf.DeltaAngle(p.Yaw, piece.Yaw)) < 0.011f && (p.Scale - piece.Scale).magnitude < 0.002f);
					Assert.GreaterOrEqual(found, 0, $"seed {seed}: a piece of slot {piece.Slot} at {piece.Position} is lost");
					alike.RemoveAt(found);
				}
			}
		}

		[Test]
		public void TheBytes_DoNotDependOnTheOrderOfThePieces_AndPackingTwiceChangesNothing()
		{
			List<ModularPiece> pieces = Made(7, 800);
			byte[] bytes = ModularPacking.Write(pieces);
			var random = new System.Random(1);
			CollectionAssert.AreEqual(bytes, ModularPacking.Write(pieces.OrderBy(_ => random.Next()).ToList()));
			CollectionAssert.AreEqual(bytes, ModularPacking.Write(ModularPacking.Read(bytes)));
		}

		[Test]
		public void PiecesOnTheGrid_TakeFewBytes()
		{
			var pieces = new List<ModularPiece>();
			for (int x = 0; x < 40; x++)
			{
				for (int z = 0; z < 40; z++)
				{
					pieces.Add(new ModularPiece(x % 3, 0, new Vector3(x * 5f, 0f, z * 5f), 0f, 0));
				}
			}
			Assert.Less(ModularPacking.Write(pieces).Length, pieces.Count * 4);
		}

		[Test]
		public void AnEmptyList_IsEmpty_AndDamagedBytesAreRefused()
		{
			Assert.IsEmpty(ModularPacking.Read(null));
			Assert.IsEmpty(ModularPacking.Read(Array.Empty<byte>()));
			Assert.IsEmpty(ModularPacking.Read(ModularPacking.Write(new List<ModularPiece>())));
			byte[] bytes = ModularPacking.Write(Made(3, 50));
			Assert.Throws<InvalidDataException>(() => ModularPacking.Read(bytes.Take(bytes.Length / 2).ToArray()));
			bytes[0] = 99;
			Assert.Throws<InvalidDataException>(() => ModularPacking.Read(bytes));
		}

		[Test]
		public void BoxesInLine_BecomeOne_AndNothingSolidIsLostOrAdded()
		{
			var row = new List<ModularShape.Block>();
			for (int x = 0; x < 6; x++)
			{
				for (int z = 0; z < 4; z++)
				{
					row.Add(new ModularShape.Block { Low = new Vector3(x * 5f, -0.5f, z * 5f), High = new Vector3(x * 5f + 5f, 0f, z * 5f + 5f) });
				}
			}
			row.RemoveAt(9);
			float before = row.Sum(Volume);
			while (ModularBlocks.JoinAlong(row, 0) | ModularBlocks.JoinAlong(row, 2) | ModularBlocks.JoinAlong(row, 1)) { }
			Assert.AreEqual(before, row.Sum(Volume), 0.01f);
			Assert.LessOrEqual(row.Count, 5);

			static float Volume(ModularShape.Block b) => (b.High.x - b.Low.x) * (b.High.y - b.Low.y) * (b.High.z - b.Low.z);
		}
	}
}
