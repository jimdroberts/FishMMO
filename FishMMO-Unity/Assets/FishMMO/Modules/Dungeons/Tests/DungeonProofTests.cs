using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;

namespace FishMMO.UnitTests
{
	/// <summary>Kits as numbers only: two variants of everything, and furniture of every size.</summary>
	internal sealed class PlainPieces : IDungeonPieceSet
	{
		private static readonly string[] Rooms = { "Tomb", "Library", "Store" };

		public int Variants(int kit, DungeonRole role) => 2;
		public float Weight(int kit, DungeonRole role, int variant) => 1f;
		public bool Flat(int kit, DungeonRole role, int variant) => variant == 0;
		public SpaceForm Form(int kit) => (SpaceForm)(kit % 3);
		public int FurnishingVariant(int kit, string piece, int variant) => variant;
		public IReadOnlyList<string> Uses(int kit) => Rooms;
		public Color Fire(int kit) => Color.white;

		public DungeonDressing.Measure? Furnishing(int kit, string piece)
		{
			var random = new DungeonRandom((ulong)piece.Length * 7 + (ulong)piece[0] * 31 + (ulong)piece[1]);
			return piece == "StatuePlinth"
				? new DungeonDressing.Measure { Width = 1.1f, Depth = 1.1f, Height = 1f, Collides = true, Variants = 2 }
				: new DungeonDressing.Measure { Width = random.Range(0.4f, 3f), Depth = random.Range(0.4f, 2.6f), Height = random.Range(0.5f, 3.5f), Collides = true, Variants = 2 };
		}
	}

	/// <summary>That every dungeon can be finished: each lock has its seal where a player comes to it first.</summary>
	public class DungeonProofTests
	{
		/// <summary>Any settings a person could choose, the champions counting from none to four in turn.</summary>
		internal static DungeonSettings Settings(int i, bool mixed)
		{
			var random = new DungeonRandom((ulong)i * 77 + 5);
			var settings = new DungeonSettings
			{
				MainRooms = random.Range(4, 24), SideRooms = random.Range(0, 24), Floors = random.Range(1, 6), Direction = (DungeonDirection)random.Range(0, 2), LockedDoors = random.Range(0, 5),
				SecretRooms = random.Range(0, 8), Loops = random.Range(0, 8), Shortcuts = random.Range(0, 5), Holes = random.Range(0, 8), MiniBosses = i % 5, Vistas = random.Range(0, 16),
				Traps = random.Value(), RoomScale = random.Range(0.7f, 1.5f),
			};
			if (mixed)
			{
				settings.Mix = new DungeonMix { Changes = random.Range(0, 6) };
				settings.Mix.Kits.Add(new DungeonMixKit("A", 0.5f, MixPlace.Anywhere, SpaceForm.Built));
				settings.Mix.Kits.Add(new DungeonMixKit("B", 0.4f, MixPlace.Anywhere, SpaceForm.Cave));
				if (i % 2 == 0)
				{
					settings.Mix.Kits.Add(new DungeonMixKit("C", 0.3f, MixPlace.Anywhere, SpaceForm.Open));
				}
			}
			return settings;
		}

		[Test]
		public void EveryLockHasItsSealBeforeTheDoor([Values(0, 1000)] int first)
		{
			var problems = new ConcurrentBag<string>();
			int champions = 0;
			Parallel.For(first, first + 1000, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
			{
				DungeonBuild build = DungeonPlacer.Place(DungeonGenerator.Generate(Settings(i, i % 4 == 3), (ulong)i), new PlainPieces());
				foreach (string problem in DungeonProof.Check(build))
				{
					problems.Add($"{i}: {problem}");
				}
				foreach (DungeonSpace space in build.Plan.Spaces)
				{
					if (space.Key >= 0 && space.Role == RoomRole.MiniBoss)
					{
						System.Threading.Interlocked.Increment(ref champions);
					}
				}
				foreach (DungeonMark seal in build.Marks.FindAll(m => m.Kind == DungeonMarkKind.Key))
				{
					foreach (DungeonMark other in build.Marks)
					{
						Vector3 apart = other.Position - seal.Position;
						bool beside = Mathf.Abs(apart.y) < 4f && apart.x * apart.x + apart.z * apart.z < 1.44f;
						if (beside && (other.Kind == DungeonMarkKind.StrongEnemy || other.Kind == DungeonMarkKind.Chest || other.Kind == DungeonMarkKind.WayOut))
						{
							problems.Add($"{i}: seal {seal.Index + 1} stands on the {other.Kind}.");
						}
					}
				}
			});
			CollectionAssert.IsEmpty(problems);
			Assert.Greater(champions, 0, "None of the dungeons put a seal in a champion's room: the test proves nothing.");
		}

		[Test]
		public void AMissingSealIsNamed()
		{
			DungeonBuild build = null;
			for (int i = 0; build == null; i++)
			{
				DungeonBuild made = DungeonPlacer.Place(DungeonGenerator.Generate(new DungeonSettings(), (ulong)i), new PlainPieces());
				build = made.Marks.Exists(m => m.Kind == DungeonMarkKind.Key) ? made : null;
			}
			int at = build.Marks.FindIndex(m => m.Kind == DungeonMarkKind.Key);
			int index = build.Marks[at].Index;
			build.Marks.RemoveAt(at);
			Assert.That(DungeonProof.Check(build), Has.Some.StartsWith($"Lock {index + 1} at").And.Some.Contains("0 seals"));
		}

		[Test]
		public void PlacingOnSeveralThreadsGivesTheSamePieces()
		{
			const int count = 40;
			var set = new PlainPieces();
			var alone = new string[count];
			for (int i = 0; i < count; i++)
			{
				alone[i] = Print(i, set);
			}
			var differ = new ConcurrentBag<int>();
			Parallel.For(0, count * 4, new ParallelOptions { MaxDegreeOfParallelism = 6 }, k =>
			{
				if (Print(k % count, set) != alone[k % count])
				{
					differ.Add(k % count);
				}
			});
			CollectionAssert.IsEmpty(differ);
		}

		private static string Print(int i, IDungeonPieceSet set)
		{
			var text = new System.Text.StringBuilder();
			foreach (ModularPiece piece in DungeonPlacer.Place(DungeonGenerator.Generate(Settings(i, true), (ulong)i), set).Pieces)
			{
				text.Append(piece.Slot).Append(' ').Append(piece.Variant).Append(' ').Append(piece.Kit).Append(' ').Append(piece.Group).Append(' ').Append(piece.Yaw)
					.Append(' ').Append(piece.Position.x).Append(' ').Append(piece.Position.y).Append(' ').Append(piece.Position.z).Append('\n');
			}
			return text.ToString();
		}
	}
}
