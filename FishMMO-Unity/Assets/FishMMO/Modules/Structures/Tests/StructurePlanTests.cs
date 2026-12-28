using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared.Structures;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The planner, the assembler and the furnisher over many seeds, judged by the check a player's eyes and feet would make:
	/// every room reached on foot from the street, no daylight through a wall, nothing hanging, inside the lot.
	/// </summary>
	[TestFixture]
	public class StructurePlanTests
	{
		private const int Seeds = 60;

		private static IEnumerable<string> PresetNames() => BuiltinPresets.All().Select(p => p.Name);

		private static List<StructurePiece> Build(StructureSpec spec, out StructurePlan plan)
		{
			plan = StructurePlanner.Plan(spec);
			List<StructurePiece> pieces = StructureAssembler.Assemble(plan);
			StructurePicker.Pick(pieces, BuiltinKit.Instance, spec.Seed, plan.Ground);
			return pieces;
		}

		private static StructureReport Check(StructurePlan plan, List<StructurePiece> pieces)
		{
			return StructureValidator.Check(plan, pieces, p => BuiltinKit.Instance.Model(p, 1));
		}

		[TestCaseSource(nameof(PresetNames))]
		public void EveryPreset_HoldsOverManySeeds(string name)
		{
			StructureSpec spec = BuiltinPresets.Find(name).Spec;
			for (int seed = 0; seed < Seeds; seed++)
			{
				spec.Seed = seed;
				List<StructurePiece> pieces = Build(spec, out StructurePlan plan);
				StructureReport report = Check(plan, pieces);
				Assert.IsTrue(report.Good, $"{name}, seed {seed}:\n{report}\n{plan}");
				Assert.AreEqual(report.Rooms, report.RoomsReached, $"{name}, seed {seed}");
			}
		}

		[Test]
		public void TheSameSeed_GivesTheSameHouse()
		{
			foreach (StructurePresetData preset in BuiltinPresets.All())
			{
				preset.Spec.Seed = 77;
				List<StructurePiece> a = Build(preset.Spec, out _), b = Build(preset.Spec, out _);
				CollectionAssert.AreEqual(a, b, preset.Name);
			}
		}

		[Test]
		public void EveryShapeRoofAndEntry_CanBeAskedFor()
		{
			foreach (StructureShape shape in Enum.GetValues(typeof(StructureShape)))
			{
				foreach (RoofForm roof in Enum.GetValues(typeof(RoofForm)))
				{
					foreach (EntryForm entry in Enum.GetValues(typeof(EntryForm)))
					{
						StructureSpec spec = BuiltinPresets.Find("Manor").Spec;
						spec.Shape = shape;
						spec.Roof = roof;
						spec.Entry = entry;
						spec.Seed = (int)shape * 100 + (int)roof * 10 + (int)entry;
						List<StructurePiece> pieces = Build(spec, out StructurePlan plan);
						StructureReport report = Check(plan, pieces);
						Assert.IsTrue(report.Good, $"{shape} {roof} {entry}:\n{report}\n{plan}");
					}
				}
			}
		}

		[TestCaseSource(nameof(PresetNames))]
		public void EveryPreset_HoldsInEveryStyle(string name)
		{
			string type = "house." + name.ToLowerInvariant().Replace(' ', '-');
			foreach (StructureStyleData style in StructureStyles.All)
			{
				for (int seed = 1; seed <= 4; seed++)
				{
					StructureBuilt built = StructureGenerator.Make(new StructureSpec { Type = type, Style = style.Id, Seed = seed });
					StructureReport report = StructureCheck.Run(built, p => BuiltinKit.Instance.Model(p, 0));
					Assert.IsTrue(report.Good, $"{name}, {style.Id}, seed {seed}:\n{report}");
				}
			}
		}

		[Test]
		public void InTheDesert_PlayersGetOntoTheRoof()
		{
			for (int seed = 1; seed <= 12; seed++)
			{
				foreach (string type in new[] { "house.village-cottage", "house.family-house" })
				{
					StructureBuilt built = StructureGenerator.Make(new StructureSpec { Type = type, Style = "desert", Seed = seed });
					Assert.IsFalse(built.Pieces.Exists(p => p.Role == PieceRole.RoofSlope), $"{type}, seed {seed}: the roof is flat");
					Assert.IsTrue(built.Goals.Exists(g => g.Name == "the roof"), $"{type}, seed {seed}: a stair or a door leads onto it");
				}
			}
		}

		[Test]
		public void InTheSwamp_HomesStandOnPoles_AndBarnsDoNot()
		{
			StructureBuilt home = StructureGenerator.Make(new StructureSpec { Type = "house.family-house", Style = "swamp", Seed = 3 });
			Assert.IsTrue(home.Pieces.Exists(p => p.Role == PieceRole.Stilt));
			Assert.IsFalse(home.Pieces.Exists(p => p.Role == PieceRole.ChimneyShaft), "no stone chimney on boards");
			StructureBuilt barn = StructureGenerator.Make(new StructureSpec { Type = "house.barn", Style = "swamp", Seed = 3 });
			Assert.IsFalse(barn.Pieces.Exists(p => p.Role == PieceRole.Stilt));
		}

		[Test]
		public void AHouseInAFencedYard_StillHasAWayIn()
		{
			for (int seed = 0; seed < 20; seed++)
			{
				StructureSpec spec = BuiltinPresets.Find("Family House").Spec;
				spec.Lot = new Vector2(24f, 24f);
				spec.Yard = true;
				spec.Seed = seed;
				List<StructurePiece> pieces = Build(spec, out StructurePlan plan);
				StructureReport report = Check(plan, pieces);
				Assert.IsTrue(report.Good, $"seed {seed}:\n{report}\n{plan}");
				Assert.IsTrue(pieces.Exists(p => p.Role == PieceRole.FenceGate), "the fence has a gate");
			}
		}

		[Test]
		public void TheCheck_SeesAMissingWall_AHangingTable_AndABlockedDoor()
		{
			StructureSpec spec = BuiltinPresets.Find("Family House").Spec;
			spec.Seed = 3;
			List<StructurePiece> pieces = Build(spec, out StructurePlan plan);
			Assert.IsTrue(Check(plan, pieces).Good, "the house is whole to begin with");

			var open = new List<StructurePiece>(pieces);
			open.RemoveAt(open.FindIndex(p => p.Role == PieceRole.RoofSlope));
			open.RemoveAll(p => p.Role == PieceRole.Ceiling);
			Assert.IsFalse(Check(plan, open).Good, "a hole in the roof with no ceiling under it");

			var hanging = new List<StructurePiece>(pieces) { new StructurePiece(PieceRole.Table, Facing.Any, new Vector3(30f, 5f, 0f), 0f, 1) };
			StringAssert.Contains("hangs in the air", Check(plan, hanging).ToString());

			var blocked = new List<StructurePiece>(pieces);
			Vector3 door = plan.EdgeCentre(plan.Entry.Cell, Side.Front);
			blocked.Add(new StructurePiece(PieceRole.Wardrobe, Facing.Any, new Vector3(door.x, plan.FloorHeight(plan.Ground), door.z - 0.3f), 0f, plan.Ground));
			if (plan.BackDoor == null) Assert.IsFalse(Check(plan, blocked).Good, "a wardrobe in the only doorway");
			else Assert.Pass("this house has a back door");
		}

		[Test]
		public void TheKitHasAPiece_ForEveryRoleAHouseUses()
		{
			var missing = new HashSet<PieceRole>();
			foreach (StructurePresetData preset in BuiltinPresets.All())
			{
				for (int seed = 0; seed < 10; seed++)
				{
					preset.Spec.Seed = seed;
					foreach (StructurePiece piece in Build(preset.Spec, out _))
					{
						if (BuiltinKit.Instance.Model(piece, 0) == null) missing.Add(piece.Role);
					}
				}
			}
			Assert.IsEmpty(missing);
		}
	}
}
