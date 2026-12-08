using System;
using KinematicCharacterController;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Compares two character reconciles bit for bit, on plain data: for telling whether two would be written as the same
	/// bytes without writing them, and for checking that a held reconcile is still the one that was built.
	/// </summary>
	internal static class ReconcileDataCompare
	{
		/// <summary>What two reconciles' values say about their full serializations.</summary>
		internal enum Wire
		{
			/// <summary>Every value is the same, so the bytes are.</summary>
			Same,
			/// <summary>A value that is written exactly differs, so the bytes do.</summary>
			Different,
			/// <summary>Only values that are rounded or capped on the wire differ: the bytes have to be compared.</summary>
			Unknown,
		}

		/// <summary>
		/// Whether the two would be written as the same bytes (CharacterReconcileDataDeltaSerializer.WriteCharacterReconcileData).
		/// </summary>
		/// <remarks>
		/// Every number in that form is written whole (a packed integer included: two different ones never make the same
		/// bytes), except the three ground normals, which are packed as directions and left out in the air. An array is written
		/// as its length and its entries, capped, with null and empty the same.
		/// </remarks>
		public static Wire CompareWire(in CharacterReconcileData a, in CharacterReconcileData b)
		{
			if (FirstExactDifference(in a, in b) != null)
			{
				return Wire.Different;
			}
			return SameNormals(in a.MotorState.GroundingStatus, in b.MotorState.GroundingStatus) && FirstArrayDifference(in a, in b) == null
				? Wire.Same
				: Wire.Unknown;
		}

		/// <summary>The name of the first field in which the two differ, by its bits (arrays by their entries); null when none does.</summary>
		public static string FirstDifference(in CharacterReconcileData a, in CharacterReconcileData b)
		{
			if (a.GetTick() != b.GetTick())
			{
				return "Tick";
			}
			string exact = FirstExactDifference(in a, in b);
			if (exact != null)
			{
				return exact;
			}
			return SameNormals(in a.MotorState.GroundingStatus, in b.MotorState.GroundingStatus)
				? FirstArrayDifference(in a, in b)
				: "MotorState.GroundingStatus normals";
		}

		/// <summary>The fields written whole, those that change most often first.</summary>
		private static string FirstExactDifference(in CharacterReconcileData a, in CharacterReconcileData b)
		{
			ref readonly KinematicCharacterMotorState m = ref a.MotorState;
			ref readonly KinematicCharacterMotorState n = ref b.MotorState;
			if (!Same(in m.Position, in n.Position)) { return "MotorState.Position"; }
			if (!Same(m.Rotation.x, n.Rotation.x) || !Same(m.Rotation.y, n.Rotation.y) ||
				!Same(m.Rotation.z, n.Rotation.z) || !Same(m.Rotation.w, n.Rotation.w)) { return "MotorState.Rotation"; }
			if (a.RemainingTicks != b.RemainingTicks) { return "RemainingTicks"; }
			if (a.AbilityID != b.AbilityID) { return "AbilityID"; }
			if (a.PackedFlagsAndSlot != b.PackedFlagsAndSlot) { return "PackedFlagsAndSlot"; }

			ref readonly CharacterAttributeResourceState r = ref a.ResourceState;
			ref readonly CharacterAttributeResourceState s = ref b.ResourceState;
			if (!Same(r.Health, s.Health)) { return "ResourceState.Health"; }
			if (!Same(r.Mana, s.Mana)) { return "ResourceState.Mana"; }
			if (!Same(r.Stamina, s.Stamina)) { return "ResourceState.Stamina"; }
			if (r.NextRegenTick != s.NextRegenTick) { return "ResourceState.NextRegenTick"; }
			if (r.MaxHealth != s.MaxHealth) { return "ResourceState.MaxHealth"; }
			if (r.MaxMana != s.MaxMana) { return "ResourceState.MaxMana"; }
			if (r.MaxStamina != s.MaxStamina) { return "ResourceState.MaxStamina"; }
			if (!Same(r.Breath, s.Breath)) { return "ResourceState.Breath"; }
			if (r.HealthConsumedTick != s.HealthConsumedTick) { return "ResourceState.HealthConsumedTick"; }
			if (r.ManaConsumedTick != s.ManaConsumedTick) { return "ResourceState.ManaConsumedTick"; }
			if (r.StaminaConsumedTick != s.StaminaConsumedTick) { return "ResourceState.StaminaConsumedTick"; }

			if (a.Seed != b.Seed) { return "Seed"; }
			if (a.ChargedHoldTicks != b.ChargedHoldTicks) { return "ChargedHoldTicks"; }
			if (a.RngS0 != b.RngS0) { return "RngS0"; }
			if (a.RngS1 != b.RngS1) { return "RngS1"; }
			if (a.RngS2 != b.RngS2) { return "RngS2"; }
			if (a.RngS3 != b.RngS3) { return "RngS3"; }

			if (!Same(in m.BaseVelocity, in n.BaseVelocity)) { return "MotorState.BaseVelocity"; }
			if (!Same(in m.AttachedRigidbodyVelocity, in n.AttachedRigidbodyVelocity)) { return "MotorState.AttachedRigidbodyVelocity"; }
			if (m.CurrentPlatformID != n.CurrentPlatformID) { return "MotorState.CurrentPlatformID"; }
			if (m.MustUnground != n.MustUnground) { return "MotorState.MustUnground"; }
			if (!Same(m.MustUngroundTime, n.MustUngroundTime)) { return "MotorState.MustUngroundTime"; }
			if (m.LastMovementIterationFoundAnyGround != n.LastMovementIterationFoundAnyGround) { return "MotorState.LastMovementIterationFoundAnyGround"; }
			if (m.GroundingStatus.FoundAnyGround != n.GroundingStatus.FoundAnyGround) { return "MotorState.GroundingStatus.FoundAnyGround"; }
			if (m.GroundingStatus.IsStableOnGround != n.GroundingStatus.IsStableOnGround) { return "MotorState.GroundingStatus.IsStableOnGround"; }
			if (m.GroundingStatus.SnappingPrevented != n.GroundingStatus.SnappingPrevented) { return "MotorState.GroundingStatus.SnappingPrevented"; }
			if (m.IsCrouching != n.IsCrouching) { return "MotorState.IsCrouching"; }
			if (m.JumpRequested != n.JumpRequested) { return "MotorState.JumpRequested"; }
			if (!Same(m.TimeSinceLastAbleToJump, n.TimeSinceLastAbleToJump)) { return "MotorState.TimeSinceLastAbleToJump"; }
			if (!Same(m.TimeSinceJumpRequested, n.TimeSinceJumpRequested)) { return "MotorState.TimeSinceJumpRequested"; }
			if (m.IsSwimming != n.IsSwimming) { return "MotorState.IsSwimming"; }
			if (m.ClimbOutTicks != n.ClimbOutTicks) { return "MotorState.ClimbOutTicks"; }
			if (m.Climbable != n.Climbable) { return "MotorState.Climbable"; }
			if (m.ClimbPhase != n.ClimbPhase) { return "MotorState.ClimbPhase"; }
			if (m.ClimbTicks != n.ClimbTicks) { return "MotorState.ClimbTicks"; }
			if (m.IsFlying != n.IsFlying) { return "MotorState.IsFlying"; }
			if (m.MotionTicks != n.MotionTicks) { return "MotorState.MotionTicks"; }
			if (m.MotionSpeed != n.MotionSpeed) { return "MotorState.MotionSpeed"; }
			if (m.MotionYaw != n.MotionYaw) { return "MotorState.MotionYaw"; }
			return null;
		}

		private static bool SameNormals(in CharacterTransientGroundingReport a, in CharacterTransientGroundingReport b) =>
			Same(in a.GroundNormal, in b.GroundNormal) && Same(in a.InnerGroundNormal, in b.InnerGroundNormal) &&
			Same(in a.OuterGroundNormal, in b.OuterGroundNormal);

		private static string FirstArrayDifference(in CharacterReconcileData a, in CharacterReconcileData b)
		{
			if (!Same(a.Cooldowns, b.Cooldowns)) { return "Cooldowns"; }
			if (!Same(a.Buffs, b.Buffs)) { return "Buffs"; }
			if (!Same(a.Equipment, b.Equipment)) { return "Equipment"; }
			if (!Same(a.Attributes, b.Attributes)) { return "Attributes"; }
			if (!Same(a.Exposure, b.Exposure)) { return "Exposure"; }
			return null;
		}

		private static bool Same(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

		private static bool Same(in Vector3 a, in Vector3 b) => Same(a.x, b.x) && Same(a.y, b.y) && Same(a.z, b.z);

		/// <summary>The same entries in the same order; null is not the same as empty here. The entries hold whole numbers only.</summary>
		private static bool Same<T>(T[] a, T[] b) where T : struct, IEquatable<T>
		{
			if (ReferenceEquals(a, b))
			{
				return true;
			}
			if (a is null || b is null || a.Length != b.Length)
			{
				return false;
			}
			for (int i = 0; i < a.Length; ++i)
			{
				if (!a[i].Equals(b[i]))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>A copy that shares no array with <paramref name="data"/> (the held reconcile's check).</summary>
		public static CharacterReconcileData DeepCopy(in CharacterReconcileData data)
		{
			CharacterReconcileData copy = data;
			copy.Cooldowns = (CooldownReconcileEntry[])data.Cooldowns?.Clone();
			copy.Buffs = (BuffReconcileEntry[])data.Buffs?.Clone();
			copy.Equipment = (EquipmentReconcileEntry[])data.Equipment?.Clone();
			copy.Attributes = (AttributeReconcileEntry[])data.Attributes?.Clone();
			copy.Exposure = (ExposureReconcileEntry[])data.Exposure?.Clone();
			return copy;
		}
	}
}
