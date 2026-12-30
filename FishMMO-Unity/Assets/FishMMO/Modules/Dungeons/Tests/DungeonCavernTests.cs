using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>One cavern in place of the great areas: as wide as was asked, whole, the same for everybody, and with room of its own on a server.</summary>
	[TestFixture]
	public class DungeonCavernTests
	{
		private static DungeonSettings Settings(int across, int design) => new DungeonSettings { MainRooms = 14, SideRooms = 8, Floors = 6, Areas = 1, AreaKinds = new List<int> { design }, Cavern = across };

		[Test, Timeout(600000)]
		public void ACavern_IsAsWideAsAsked_AndWhole([Values(300, 600, DungeonSettings.MostCavern)] int across)
		{
			DungeonPlan plan = DungeonGenerator.Generate(Settings(across, 87), 7);
			DungeonReport report = DungeonValidator.Check(plan);
			Assert.IsTrue(report.Ok, string.Join("; ", report.Errors));
			DungeonSpace cavern = plan.Spaces.Single(space => AreaDesign.OfPreset(space.Preset) != null);
			float wide = Mathf.Max(cavern.SizeX, cavern.SizeZ) * DungeonPlan.CellSize;
			Assert.That(wide, Is.InRange(across * 0.7f, across * 1.05f));
			Assert.IsNull(RandomDungeonSlots.TooLarge(plan));
			byte[] bytes = DungeonPlanCodec.Write(plan);
			DungeonPlan back = DungeonPlanCodec.Read(bytes);
			Assert.AreEqual(across, back.Settings.Cavern);
			CollectionAssert.AreEqual(bytes, DungeonPlanCodec.Write(back), "read back from its bytes it is another");
		}

		[Test, Timeout(600000)]
		public void TheSameSeed_GivesTheSameCavern()
		{
			ulong[] hashes = new ulong[3];
			Parallel.For(0, 3, i => hashes[i] = DungeonPlanCodec.Hash(DungeonGenerator.Generate(Settings(400, 24), i == 2 ? 6UL : 5UL)));
			Assert.AreEqual(hashes[0], hashes[1]);
			Assert.AreNotEqual(hashes[0], hashes[2]);
		}

		[Test]
		public void ACavern_IsOnlyMade_WhereItIsAskedFor()
		{
			byte[] without = DungeonPlanCodec.Write(DungeonGenerator.Generate(new DungeonSettings { Cavern = 500 }, 3));
			CollectionAssert.AreEqual(DungeonPlanCodec.Write(DungeonGenerator.Generate(new DungeonSettings(), 3)), without, "a dungeon of rooms and corridors has no cavern");
			DungeonSettings read = SuitePlans.Read("cavern 8 4 6, across 400");
			Assert.AreEqual(400, read.Cavern);
			Assert.AreEqual(1, read.Areas);
			Assert.IsFalse(RandomDungeonSlots.IsBroad(new DungeonSettings { Areas = 2 }));
			Assert.IsTrue(RandomDungeonSlots.IsBroad(read));
		}

		[Test]
		public void ABroadDungeon_HasThePlacesRoundItsOwn_AndGivesThemBack()
		{
			var slots = new RandomDungeonSlots();
			Assert.IsTrue(slots.TryTake(out int small));
			var broad = new List<int>();
			while (slots.TryTake(true, out int slot))
			{
				Assert.IsFalse(broad.Contains(slot));
				broad.Add(slot);
			}
			Assert.AreEqual(4, broad.Count);
			var others = new List<int> { small };
			while (slots.TryTake(out int slot))
			{
				others.Add(slot);
			}
			Assert.AreEqual(RandomDungeonSlots.Count, others.Count + broad.Count * RandomDungeonSlots.Broad * RandomDungeonSlots.Broad);
			foreach (int one in broad)
			{
				Vector3 middle = RandomDungeonSlots.Middle(one);
				bool Meets(int other, float half) => Mathf.Max(Mathf.Abs(middle.x - RandomDungeonSlots.Middle(other).x), Mathf.Abs(middle.z - RandomDungeonSlots.Middle(other).z)) < (RandomDungeonSlots.Broadest + half) * 0.5f;
				Assert.IsFalse(others.Exists(other => Meets(other, RandomDungeonSlots.Widest)), "it reaches into another's place");
				Assert.IsFalse(broad.Exists(other => other != one && Meets(other, RandomDungeonSlots.Broadest)), "two caverns meet");
			}
			broad.ForEach(slots.Give);
			others.ForEach(slots.Give);
			Assert.AreEqual(RandomDungeonSlots.Count, slots.Free);
		}

		/// <summary>The ground of a great area is made by several at once: whoever makes a part of it, it is the same.</summary>
		[Test, Timeout(300000)]
		public void SeveralAtWork_MakeTheSameGround()
		{
			var kit = ScriptableObject.CreateInstance<DungeonKit>();
			var layout = ScriptableObject.CreateInstance<DungeonLayout>();
			try
			{
				kit.Sculpt = SculptLook.Of(SculptStyle.Rock);
				layout.SetKits(new[] { kit });
				DungeonSettings settings = new DungeonSettings { MainRooms = 6, SideRooms = 2, Floors = 4, Areas = 1, AreaKinds = new List<int> { 1 } };
				settings.Mix.Kits.Add(new DungeonMixKit("A", 1f, MixPlace.Anywhere, SpaceForm.Cave));
				layout.PlanBytes = DungeonPlanCodec.Write(DungeonGenerator.Generate(settings, 2));
				ModularGrowth alone = layout.Growth(), first = layout.Sow();
				Assert.AreEqual(0, first.Count, "reading the design works nothing out");
				Task.Run(first.Ripen).Wait();
				Assert.AreEqual(alone.Count, first.Count);
				ModularGrowth[] all = { first, first.Twin(), first.Twin() };
				Assert.Greater(alone.Count, 24);
				var made = new (List<Vector3> Positions, List<int> Triangles)[alone.Count];
				Parallel.For(0, all.Length, hand =>
				{
					for (int i = hand; i < made.Length; i += all.Length)
					{
						made[i] = (new List<Vector3>(), new List<int>());
						all[hand].Solid(i, made[i].Positions, made[i].Triangles);
					}
				});
				int triangles = 0;
				for (int i = 0; i < made.Length; i++)
				{
					var positions = new List<Vector3>();
					var corners = new List<int>();
					alone.Solid(i, positions, corners);
					Assert.IsTrue(positions.SequenceEqual(made[i].Positions) && corners.SequenceEqual(made[i].Triangles), $"part {i} is another when several are at work");
					triangles += corners.Count / 3;
				}
				Assert.Greater(triangles, 1000);
			}
			finally
			{
				Object.DestroyImmediate(layout);
				Object.DestroyImmediate(kit);
			}
		}
	}
}
