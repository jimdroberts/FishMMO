using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The plain comparison of two reconciles: it names any field that changed, and where it says whether two would be
	/// written as the same bytes, writing them says the same.
	/// </summary>
	[TestFixture]
	public class ReconcileDataCompareTests
	{
		private static CharacterReconcileData Sample()
		{
			CharacterReconcileData data = default;
			data.MotorState.Position = new Vector3(10.5f, 2.25f, -7.125f);
			data.MotorState.Rotation = new Quaternion(0f, 0.6f, 0f, 0.8f);
			data.MotorState.BaseVelocity = new Vector3(1f, 0f, 2f);
			data.MotorState.GroundingStatus.FoundAnyGround = true;
			data.MotorState.GroundingStatus.IsStableOnGround = true;
			data.MotorState.GroundingStatus.GroundNormal = new Vector3(0.1f, 0.99f, 0f).normalized;
			data.MotorState.GroundingStatus.InnerGroundNormal = Vector3.up;
			data.MotorState.GroundingStatus.OuterGroundNormal = Vector3.up;
			data.AbilityID = 4;
			data.RemainingTicks = 12;
			data.PackedFlagsAndSlot = CharacterReconcileData.Pack(0, -1);
			data.Cooldowns = new[] { new CooldownReconcileEntry { AbilityID = 4, StartTick = 100, DurationTicks = 30 } };
			data.Buffs = new[] { new BuffReconcileEntry { TemplateID = 3, ExpiryTick = 900, NextTickTick = 130, Stacks = 1 } };
			data.Equipment = new[] { new EquipmentReconcileEntry { TemplateID = 6, Slot = 2, Seed = 9 } };
			data.Attributes = new[]
			{
				new AttributeReconcileEntry { TemplateID = 1, Value = 10 },
				new AttributeReconcileEntry { TemplateID = 2, Value = 20, ExternalModifier = 3 },
			};
			data.Exposure = new[] { new ExposureReconcileEntry { TemplateID = 8, Level = 400 } };
			return data;
		}

		/// <summary>Every way to change one plain value of <paramref name="source"/>, by the path to it.</summary>
		private static IEnumerable<(string Path, object Changed)> EachChange(object source, string path)
		{
			foreach (FieldInfo field in source.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				object value = field.GetValue(source);
				string here = path + "." + field.Name;
				if (value is Array array)
				{
					for (int i = 0; i < array.Length; i++)
					{
						foreach ((string Path, object Changed) change in EachChange(array.GetValue(i), here + "[" + i + "]"))
						{
							Array copy = (Array)array.Clone();
							copy.SetValue(change.Changed, i);
							yield return (change.Path, With(source, field, copy));
						}
					}
					yield return (here + " to null", With(source, field, null));
					continue;
				}
				if (field.FieldType == typeof(bool))
				{
					yield return (here, With(source, field, !(bool)value));
				}
				else if (field.FieldType == typeof(float))
				{
					yield return (here, With(source, field, (float)value + 0.5f));
				}
				else if (field.FieldType.IsEnum)
				{
					yield return (here, With(source, field, Enum.ToObject(field.FieldType, Convert.ToInt64(value) + 1)));
				}
				else if (field.FieldType.IsPrimitive)
				{
					yield return (here, With(source, field, Convert.ChangeType(Convert.ToInt64(value) + 1, field.FieldType)));
				}
				else if (field.FieldType.IsValueType)
				{
					foreach ((string Path, object Changed) change in EachChange(value, here))
					{
						yield return (change.Path, With(source, field, change.Changed));
					}
				}
				else
				{
					// A reference the data should not hold: nothing here knows how to change or compare it.
					Assert.Fail(here + " is a " + field.FieldType.Name + ", which the comparison does not cover.");
				}
			}
		}

		private static object With(object source, FieldInfo field, object value)
		{
			// A struct in a box: copied by unboxing it into a new one.
			object copy = System.Runtime.CompilerServices.RuntimeHelpers.GetObjectValue(source);
			field.SetValue(copy, value);
			return copy;
		}

		[Test]
		public void AnyChangeThatReachesTheWireIsFoundAndJudgedAsTheBytesAre()
		{
			CharacterReconcileData sample = Sample();
			int changes = 0, onTheWire = 0;
			foreach ((string path, object changed) in EachChange(sample, "data"))
			{
				var other = (CharacterReconcileData)changed;
				changes++;
				// Not every value is written: the motor state's own tick never leaves the peer.
				bool differs = !CharacterPredictionController.SameBytes(in sample, in other);
				if (differs)
				{
					onTheWire++;
					Assert.IsNotNull(ReconcileDataCompare.FirstDifference(in sample, in other), path + " changed and was not found");
				}
				ReconcileDataCompare.Wire verdict = ReconcileDataCompare.CompareWire(in sample, in other);
				if (verdict != ReconcileDataCompare.Wire.Unknown)
				{
					Assert.AreEqual(differs, verdict == ReconcileDataCompare.Wire.Different, path);
				}
				Assert.AreEqual(!differs, CharacterPredictionController.SameOnTheWire(in sample, in other), path);
			}
			Assert.Greater(changes, 60, "the walk over the fields went wrong");
			Assert.Greater(onTheWire, 50, "the walk over the fields went wrong");
		}

		[Test]
		public void TheSameValuesAreTheSame()
		{
			CharacterReconcileData a = Sample(), b = Sample();
			Assert.IsNull(ReconcileDataCompare.FirstDifference(in a, in b), "arrays by their entries, not by reference");
			Assert.AreEqual(ReconcileDataCompare.Wire.Same, ReconcileDataCompare.CompareWire(in a, in b));
			Assert.IsTrue(CharacterPredictionController.SameBytes(in a, in b));
		}

		[Test]
		public void WhatTheValuesCannotSettleIsSettledByTheBytes()
		{
			CharacterReconcileData a = Sample(), b = Sample();
			a.Buffs = null;
			b.Buffs = Array.Empty<BuffReconcileEntry>();
			Assert.AreEqual(ReconcileDataCompare.Wire.Unknown, ReconcileDataCompare.CompareWire(in a, in b));
			Assert.AreEqual(CharacterPredictionController.SameBytes(in a, in b), CharacterPredictionController.SameOnTheWire(in a, in b));

			b = Sample();
			b.MotorState.GroundingStatus.GroundNormal += new Vector3(1e-7f, 0f, 0f);
			a = Sample();
			Assert.AreEqual(CharacterPredictionController.SameBytes(in a, in b), CharacterPredictionController.SameOnTheWire(in a, in b));
		}

		/// <summary>The old test of an idle owner's reconcile wrote each one and compared bytes: the same answers over a run of small changes.</summary>
		[Test]
		public void OverARandomRunTheAnswersAreThoseOfTheBytes()
		{
			var random = new System.Random(41);
			CharacterReconcileData previous = Sample();
			int same = 0, different = 0;
			for (int i = 0; i < 2000; i++)
			{
				CharacterReconcileData next = ReconcileDataCompare.DeepCopy(in previous);
				next.SetTick((uint)i);
				switch (random.Next(12))
				{
					case 0: next.MotorState.Position.x += 0.001f; break;
					case 1: next.MotorState.GroundingStatus.GroundNormal = (Vector3.up + 0.2f * new Vector3((float)random.NextDouble(), 0f, (float)random.NextDouble())).normalized; break;
					case 2: next.MotorState.GroundingStatus.FoundAnyGround = !next.MotorState.GroundingStatus.FoundAnyGround; break;
					case 3: next.ResourceState.Mana += 1f; break;
					case 4: next.Buffs = random.Next(2) == 0 ? null : Array.Empty<BuffReconcileEntry>(); break;
					case 5: next.Attributes[random.Next(2)].Value++; break;
					case 6: next.Exposure = new[] { new ExposureReconcileEntry { TemplateID = 8, Level = (ushort)random.Next(3) } }; break;
					case 7: next.MotorState.BaseVelocity.y = random.Next(2) == 0 ? 0f : -0f; break;
				}
				bool bytes = CharacterPredictionController.SameBytes(in previous, in next);
				Assert.AreEqual(bytes, CharacterPredictionController.SameOnTheWire(in previous, in next), "step " + i);
				if (bytes)
				{
					same++;
				}
				else
				{
					different++;
				}
				previous = next;
			}
			Assert.Greater(same, 100);
			Assert.Greater(different, 100);
		}

		/// <summary>The held reconcile's check: its copy stands still when an array of the original is written to.</summary>
		[Test]
		public void ACopySharesNoArray()
		{
			CharacterReconcileData data = Sample();
			CharacterReconcileData copy = ReconcileDataCompare.DeepCopy(in data);
			Assert.IsNull(ReconcileDataCompare.FirstDifference(in data, in copy));
			data.Attributes[1].Value++;
			Assert.AreEqual("Attributes", ReconcileDataCompare.FirstDifference(in data, in copy));
			data = Sample();
			data.Cooldowns[0].StartTick++;
			Assert.AreEqual("Cooldowns", ReconcileDataCompare.FirstDifference(in data, in copy));
			data = Sample();
			data.Buffs[0].Stacks++;
			Assert.AreEqual("Buffs", ReconcileDataCompare.FirstDifference(in data, in copy));
			data = Sample();
			data.Equipment[0].Seed++;
			Assert.AreEqual("Equipment", ReconcileDataCompare.FirstDifference(in data, in copy));
			data = Sample();
			data.Exposure[0].Level++;
			Assert.AreEqual("Exposure", ReconcileDataCompare.FirstDifference(in data, in copy));
		}
	}
}
