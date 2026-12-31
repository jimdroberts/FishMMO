using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FishMMO.Core;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Entity index bands: players take low indices kept for them, so a store only players use stays as small as the
	/// player count instead of growing to the highest NPC slot index.
	/// </summary>
	[TestFixture]
	public class CoreEntityBandTests
	{
		[Test]
		public void ABand_FillsFromItsStart_AndGeneralIndicesStartAfterIt()
		{
			var world = new World();
			int band = world.ReserveBand(4);
			LogAssert.AreEqual(1, band);
			LogAssert.AreEqual((0, 4), world.BandRange(band));
			LogAssert.AreEqual(0, world.Create(band).Index);
			LogAssert.AreEqual(1, world.Create(band).Index);
			LogAssert.AreEqual(4, world.Create().Index, "general indices begin past the band");
			LogAssert.AreEqual(3, world.EntityCount);
		}

		[Test]
		public void AFullBand_OverflowsToGeneralIndices_AndCountsIt()
		{
			var world = new World();
			int band = world.ReserveBand(2);
			world.Create(band);
			world.Create(band);
			Entity third = world.Create(band);
			LogAssert.AreEqual(2, third.Index);
			LogAssert.AreEqual(1L, world.BandOverflows);
		}

		[Test]
		public void ADestroyedBandIndex_GoesBackToItsBand_WithANewGeneration()
		{
			var world = new World();
			int band = world.ReserveBand(3);
			Entity a = world.Create(band);
			Entity general = world.Create();
			LogAssert.IsTrue(world.Destroy(a));
			LogAssert.IsFalse(world.IsAlive(a));
			Entity reused = world.Create(band);
			LogAssert.AreEqual(a.Index, reused.Index, "the band's own index comes back");
			LogAssert.AreNotEqual(a.Generation, reused.Generation, "the old handle stays dead");
			LogAssert.IsTrue(world.Destroy(general));
			LogAssert.AreEqual(general.Index, world.Create().Index, "a general index goes back to the general list, not the band");
			LogAssert.AreEqual(2, world.EntityCount);
		}

		[Test]
		public void BandZero_AndUnknownBands_AreGeneral()
		{
			var world = new World();
			world.ReserveBand(2);
			LogAssert.AreEqual(2, world.Create(0).Index);
			LogAssert.AreEqual(3, world.Create(7).Index);
			LogAssert.AreEqual(0L, world.BandOverflows);
		}

		[Test]
		public void TwoBands_KeepSeparateRuns()
		{
			var world = new World();
			int players = world.ReserveBand(2);
			int other = world.ReserveBand(2);
			LogAssert.AreEqual(2, world.Create(other).Index);
			LogAssert.AreEqual(0, world.Create(players).Index);
			LogAssert.AreEqual((2, 4), world.BandRange(other));
		}

		[Test]
		public void AStoreOnlyBandEntitiesUse_StaysSmall()
		{
			var world = new World();
			int band = world.ReserveBand(8);
			for (int i = 0; i < 5000; ++i)
			{
				world.Create();   // NPC slots made as a scene loads
			}
			Entity player = world.Create(band);
			world.Add(player, new BandProbe { Value = 3 });
			LogAssert.IsTrue(player.Index < 8);
			LogAssert.AreEqual(3, world.Get<BandProbe>(player).Value);
		}

		[Test]
		public void AnArchetypeWithABand_SpawnsFromIt()
		{
			var world = new World();
			Archetypes archetypes = world.Resource<Archetypes>();
			int band = archetypes.ReserveBand(world, Archetypes.Player, 4);
			LogAssert.AreEqual(band, archetypes.ReserveBand(world, Archetypes.Player, 99), "reserved once");
			archetypes.Define(Archetypes.Npc);
			Entity npc = world.Spawn(Archetypes.Npc);
			Entity player = world.Spawn(Archetypes.Player);
			LogAssert.AreEqual(4, npc.Index);
			LogAssert.AreEqual(0, player.Index);
			LogAssert.AreEqual(band, archetypes.BandOf(Archetypes.Player));
			LogAssert.AreEqual(0, archetypes.BandOf(Archetypes.Npc));
		}

		[Test]
		public void CoreReservesThePlayerBand_BeforeAnyOtherArchetype()
		{
			string source = SourceScanPins.ReadCode("Assets/FishMMO/Core/Runtime/Modules/GameModule.cs");
			int band = source.IndexOf("builder.ReserveIndexBand(Archetypes.Player, PlayerIndexBand, SimulationSide.Both);", System.StringComparison.Ordinal);
			int npc = source.IndexOf("builder.Archetype(Archetypes.Npc);", System.StringComparison.Ordinal);
			LogAssert.IsTrue(band > 0 && npc > band);
		}

		/// <summary>
		/// <c>CharacterLinks.Component&lt;T&gt;</c> no longer adds while the world ticks, so every component it is asked for
		/// on a player must come with the player archetype.
		/// </summary>
		[Test]
		public void EveryComponentAskedOfACharacter_ComesWithThePlayerArchetype()
		{
			var asked = new HashSet<string>();
			var given = new HashSet<string>();
			foreach (string file in Directory.GetFiles("Assets/FishMMO", "*.cs", SearchOption.AllDirectories))
			{
				string path = file.Replace('\\', '/');
				if (path.Contains("/Tests/"))
				{
					continue;
				}
				string text = File.ReadAllText(file);
				foreach (Match m in Regex.Matches(text, @"\.Component<(\w+)>\(\)"))
				{
					asked.Add(m.Groups[1].Value);
				}
				foreach (Match m in Regex.Matches(text, @"Archetype\(Archetypes\.Player\)\s*\.Add\((?:\(\)\s*=>\s*)?(?:new\s+)?(\w+)"))
				{
					given.Add(m.Groups[1].Value);
				}
			}
			LogAssert.IsTrue(asked.Count > 0, "the scan found the callers");
			foreach (string type in asked)
			{
				LogAssert.IsTrue(given.Contains(type), $"{type} is asked of characters but the player archetype does not give it");
			}
		}

		[Test]
		public void TheLazyAdd_RefusesWhileTheWorldTicks()
		{
			string body = SourceScanPins.Body(SourceScanPins.ReadCode("Assets/FishMMO/Shared/Implementation/CoreAdapter/CharacterLinks.cs"),
				"public static ref T Component<T>(this ICharacter character) where T : struct");
			int guard = body.IndexOf("if (link.World.IsTicking)", System.StringComparison.Ordinal);
			int add = body.IndexOf("store.Set(link.Entity, default);", System.StringComparison.Ordinal);
			LogAssert.IsTrue(guard > 0 && add > guard, "checked before the add");
		}

		private struct BandProbe
		{
			public int Value;
		}
	}
}
