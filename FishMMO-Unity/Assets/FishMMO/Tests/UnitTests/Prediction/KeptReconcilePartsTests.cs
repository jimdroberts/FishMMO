using System;
using System.Text.RegularExpressions;
using FishMMO.Shared;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The reconcile built from kept parts (CharacterPredictionController.ReconcileParts): a controller that keeps its part is
	/// asked again only after it noted a change, and the reconcile is the one the full build makes.
	/// </summary>
	[TestFixture]
	public class KeptReconcilePartsTests
	{
		/// <summary>Collects the changes noted, as the character does.</summary>
		private sealed class Sink : IReconcilePartSink
		{
			public bool[] Changed;

			public void NoteReconcilePartChanged(int part)
			{
				if ((uint)part < (uint)Changed.Length)
				{
					Changed[part] = true;
				}
			}
		}

		private abstract class FakePart : IPredictableController
		{
			public int Calls;
			public int Order => 0;
			public void PopulateInput(ref CharacterReplicateData input) { }
			public void OnReplicate(ref CharacterReplicateData input, ReplicateState state, Channel channel) { }
			public void OnServerTick() { }
			public void OnReconcile(CharacterReconcileData rd, Channel channel) { }

			public void OnCreateReconcile(ref CharacterReconcileData data)
			{
				Calls++;
				Write(ref data);
			}

			protected abstract void Write(ref CharacterReconcileData data);
		}

		/// <summary>Like the motor: not kept, a new value nearly every tick.</summary>
		private sealed class Motor : FakePart
		{
			public Vector3 Position;
			protected override void Write(ref CharacterReconcileData data) => data.MotorState.Position = Position;
		}

		/// <summary>Like the abilities: not kept.</summary>
		private sealed class Seeds : FakePart
		{
			public int Seed;
			protected override void Write(ref CharacterReconcileData data) => data.Seed = Seed;
		}

		/// <summary>Like the buffs: a cached array, made anew on a change, and the change noted (unless told to forget).</summary>
		private sealed class Buffs : FakePart, IKeptReconcilePart
		{
			private ReconcilePartMark mark;
			private BuffReconcileEntry[] snapshot;
			public bool ForgetsToNote;

			public void BindReconcilePart(IReconcilePartSink sink, int part) => mark.Bind(sink, part);

			public void Change(System.Random random)
			{
				int count = random.Next(0, 4);
				snapshot = count == 0 ? null : new BuffReconcileEntry[count];
				for (int i = 0; i < count; i++)
				{
					snapshot[i] = new BuffReconcileEntry { TemplateID = random.Next(1, 50), Stacks = random.Next(1, 5) };
				}
				if (!ForgetsToNote)
				{
					mark.Note();
				}
			}

			protected override void Write(ref CharacterReconcileData data) => data.Buffs = snapshot;
		}

		/// <summary>Like the weather exposure: kept, changes now and then.</summary>
		private sealed class Exposure : FakePart, IKeptReconcilePart
		{
			private ReconcilePartMark mark;
			private ExposureReconcileEntry[] snapshot = Array.Empty<ExposureReconcileEntry>();

			public void BindReconcilePart(IReconcilePartSink sink, int part) => mark.Bind(sink, part);

			public void Change(System.Random random)
			{
				snapshot = new[] { new ExposureReconcileEntry { TemplateID = 3, Level = (byte)random.Next(0, 255) } };
				mark.Note();
			}

			protected override void Write(ref CharacterReconcileData data) => data.Exposure = snapshot;
		}

		/// <summary>Like the region volumes: kept, writes nothing.</summary>
		private sealed class Nothing : FakePart, IKeptReconcilePart
		{
			public void BindReconcilePart(IReconcilePartSink sink, int part) { }
			protected override void Write(ref CharacterReconcileData data) { }
		}

		private sealed class Character
		{
			public readonly Motor Motor = new Motor();
			public readonly Buffs Buffs = new Buffs();
			public readonly Seeds Seeds = new Seeds();
			public readonly Exposure Exposure = new Exposure();
			public readonly Nothing Nothing = new Nothing();
			public readonly IPredictableController[] Parts;
			public readonly bool[] Keeps;
			public readonly Sink Sink;

			public Character()
			{
				Parts = new IPredictableController[] { Motor, Buffs, Seeds, Exposure, Nothing };
				Keeps = new bool[Parts.Length];
				Sink = new Sink { Changed = new bool[Parts.Length] };
				for (int i = 0; i < Parts.Length; i++)
				{
					if (Parts[i] is IKeptReconcilePart keeper)
					{
						keeper.BindReconcilePart(Sink, i);
						Keeps[i] = true;
					}
				}
			}

			public CharacterReconcileData Full()
			{
				CharacterReconcileData data = default;
				for (int i = 0; i < Parts.Length; i++)
				{
					Parts[i].OnCreateReconcile(ref data);
				}
				return data;
			}
		}

		private static void Shake(Character c, System.Random random)
		{
			c.Motor.Position = new Vector3(random.Next(-5, 5), 0f, random.Next(-5, 5));
			c.Seeds.Seed = random.Next();
			if (random.Next(0, 5) == 0)
			{
				c.Buffs.Change(random);
			}
			if (random.Next(0, 9) == 0)
			{
				c.Exposure.Change(random);
			}
		}

		[TestCase(1)]
		[TestCase(7)]
		[TestCase(1234)]
		public void KeptParts_BuildTheFullReconcile_ThroughRandomChanges(int seed)
		{
			var random = new System.Random(seed);
			var c = new Character();
			Shake(c, random);
			CharacterReconcileData kept = c.Full();
			int skipped = 0;
			for (int tick = 0; tick < 2000; tick++)
			{
				Shake(c, random);
				// Changes pile up over ticks that build nothing (the send interval).
				if (random.Next(0, 2) == 0)
				{
					continue;
				}
				skipped += CharacterPredictionController.WriteChangedParts(c.Parts, c.Keeps, c.Sink.Changed, ref kept);
				CharacterReconcileData full = c.Full();
				string difference = ReconcileDataCompare.FirstDifference(in kept, in full);
				Assert.IsNull(difference, $"tick {tick}: {difference}");
				Assert.IsTrue(ReferenceEquals(kept.Buffs, full.Buffs) && ReferenceEquals(kept.Exposure, full.Exposure),
					$"tick {tick}: the very arrays the controllers hold");
			}
			Assert.Greater(skipped, 1000, "kept parts were left as they were");
		}

		[Test]
		public void AKeptPart_IsNotAskedUntilItNotesAChange()
		{
			var random = new System.Random(3);
			var c = new Character();
			CharacterReconcileData kept = c.Full();
			int buffCalls = c.Buffs.Calls, motorCalls = c.Motor.Calls;
			CharacterPredictionController.WriteChangedParts(c.Parts, c.Keeps, c.Sink.Changed, ref kept);
			Assert.AreEqual(buffCalls, c.Buffs.Calls, "not asked");
			Assert.AreEqual(motorCalls + 1, c.Motor.Calls, "a part that is not kept is asked every build");

			c.Buffs.Change(random);
			CharacterPredictionController.WriteChangedParts(c.Parts, c.Keeps, c.Sink.Changed, ref kept);
			Assert.AreEqual(buffCalls + 1, c.Buffs.Calls, "asked once after the change");
			CharacterPredictionController.WriteChangedParts(c.Parts, c.Keeps, c.Sink.Changed, ref kept);
			Assert.AreEqual(buffCalls + 1, c.Buffs.Calls, "and not again");
		}

		/// <summary>What the check (KeptReconcileParts.Check) exists for: a change nobody noted shows up as a difference.</summary>
		[Test]
		public void AChangeNotNoted_IsFoundByTheComparison()
		{
			var random = new System.Random(5);
			var c = new Character();
			CharacterReconcileData kept = c.Full();
			c.Buffs.ForgetsToNote = true;
			do
			{
				c.Buffs.Change(random);
			}
			while (ReconcileDataCompare.FirstDifference(kept, c.Full()) == null);
			CharacterPredictionController.WriteChangedParts(c.Parts, c.Keeps, c.Sink.Changed, ref kept);
			Assert.AreEqual("Buffs", ReconcileDataCompare.FirstDifference(kept, c.Full()), "the kept list is the one before the change");
		}

		[Test]
		public void AnUnboundMark_NotesNothing()
		{
			ReconcilePartMark mark = default;
			Assert.DoesNotThrow(() => mark.Note());
			var sink = new Sink { Changed = new bool[2] };
			mark.Bind(sink, 1);
			mark.Note();
			CollectionAssert.AreEqual(new[] { false, true }, sink.Changed);
		}

		// ── Every change is noted (source pins) ─────────────────────────────────────

		private const string BuffsPath = "Assets/FishMMO/Modules/Buffs/Runtime/Buff/BuffController.cs";
		private const string BuffsDuePath = "Assets/FishMMO/Modules/Buffs/Runtime/Buff/BuffController.Due.cs";
		private const string BuffsPartPath = "Assets/FishMMO/Modules/Buffs/Runtime/Buff/BuffController.ReconcilePart.cs";
		private const string WeatherPath = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/Weather/WeatherExposureController.cs";
		private const string EquipmentPath = "Assets/FishMMO/Modules/Items/Runtime/EquipmentController.cs";
		private const string AbilitiesPath = "Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.cs";
		private const string ActivationPath = "Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.Activation.cs";
		private const string StepSplitPath = "Assets/FishMMO/Modules/Abilities/Runtime/Ability/AbilityController.StepSplit.cs";

		private static int Count(string code, string pattern) => Regex.Matches(code, pattern).Count;

		[Test]
		public void TheBuffSnapshot_IsMarkedDirtyOnlyWhereTheChangeIsNoted()
		{
			string code = SourceScanPins.ReadCode(BuffsPath);
			LogAssert.AreEqual(0, Count(code, @"(?m)^\s*snapshotDirty\s*=\s*true;"), "every dirty mark goes through MarkSnapshotDirty");
			string mark = SourceScanPins.Body(SourceScanPins.ReadCode(BuffsPartPath), "private void MarkSnapshotDirty()");
			LogAssert.IsTrue(mark.Contains("snapshotDirty = true;") && mark.Contains("reconcilePart.Note();"), "which notes the change");
			string setChanged = SourceScanPins.Body(SourceScanPins.ReadCode(BuffsDuePath), "private void NoteSetChanged()");
			LogAssert.IsTrue(setChanged.Contains("reconcilePart.Note();"), "and so does every change to the set (an empty set answers no list)");
		}

		[Test]
		public void TheExposureAndEquipmentSnapshots_AreMarkedDirtyOnlyWhereTheChangeIsNoted()
		{
			string weather = SourceScanPins.ReadCode(WeatherPath);
			LogAssert.AreEqual(1, Count(weather, @"(?m)^\s*snapshotDirty\s*=\s*true;"), "only inside MarkSnapshotDirty");
			LogAssert.IsTrue(SourceScanPins.Body(weather, "private void MarkSnapshotDirty()").Contains("reconcilePart.Note();"), "which notes it");

			string equipment = SourceScanPins.ReadCode(EquipmentPath);
			LogAssert.AreEqual(1, Count(equipment, @"(?m)^\s*equipmentSnapshotDirty\s*=\s*true;"), "only inside MarkEquipmentSnapshotDirty");
			LogAssert.IsTrue(SourceScanPins.Body(equipment, "private void MarkEquipmentSnapshotDirty()").Contains("reconcilePart.Note();"), "which notes it");
		}

		[Test]
		public void EveryOneShotReport_IsNotedWhereItIsMade()
		{
			string abilities = SourceScanPins.ReadCode(AbilitiesPath);
			LogAssert.AreEqual(1, Count(abilities, @"wasDenied\s*=\s*true;\s*NoteReconcileReport\(\);"), "a denial");
			LogAssert.AreEqual(1, Count(abilities, @"wasDenied\s*=\s*true"), "the only denial");
			string activation = SourceScanPins.ReadCode(ActivationPath);
			LogAssert.AreEqual(1, Count(activation, @"serverSpawnedNothingTick\s*=\s*activationData\.GetPredictionTick\(\)\.Value;\s*NoteReconcileReport\(\);"), "a spawn that made nothing");
			LogAssert.AreEqual(0, Count(abilities + activation, @"serverSpawnedNothingTick\s*=(?![=>])(?>\s*)(?!TimeManager\.UNSET_TICK)(?!activationData)"), "the only one");
			string split = SourceScanPins.ReadCode(StepSplitPath);
			LogAssert.IsTrue(Regex.IsMatch(split, @"activation\s*=\s*next;\s*castCount\s*=\s*nextCount;\s*if\s*\(AbilityActivationRules\.HasPendingReport\(in next\)\)\s*\{\s*NoteReconcileReport\(\);"),
				"a counted step that carries one");
			string advance = SourceScanPins.Body(abilities, "public int AdvanceReconcileReports()");
			LogAssert.IsTrue(advance.Contains("SettleReconcileReports(") && advance.IndexOf("SettleReconcileReports(", StringComparison.Ordinal) > advance.IndexOf("reportsAdvancedTick = now;", StringComparison.Ordinal),
				"a fresh advance (not a repeat within the tick) says whether one still rides");
		}
	}
}
