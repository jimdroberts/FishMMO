using System;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Serializers;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the character is steered with, held from tick to tick: a lost tick repeats it.
	/// </summary>
	public struct CharacterMoveInput
	{
		/// <summary><see cref="CharacterReplicateData.MoveAxisForward"/>, packed by <see cref="MoveAxisCompression"/>.</summary>
		public sbyte Forward;

		/// <summary><see cref="CharacterReplicateData.MoveAxisRight"/>, packed by <see cref="MoveAxisCompression"/>.</summary>
		public sbyte Right;

		/// <summary><see cref="CharacterReplicateData.Facing"/>: <see cref="FacingMode"/> plus one, 0 for none chosen.</summary>
		public byte Facing;

		/// <summary><see cref="CharacterReplicateData.MoveFlags"/> (a carried tick clears its one-shot flags, <see cref="KCCMoveFlagsHelper"/>).</summary>
		public int MoveFlags;
	}

	/// <summary>
	/// The tick the client was drawing its peers at. Apart from the rest because it moves on almost every tick of a fight.
	/// </summary>
	public struct CharacterViewInput
	{
		/// <summary><see cref="CharacterReplicateData.ViewTickOffset"/>.</summary>
		public ushort ViewTickOffset;

		/// <summary><see cref="CharacterReplicateData.ViewTickFraction"/>.</summary>
		public byte ViewTickFraction;

		/// <summary><see cref="CharacterReplicateData.ViewOffsetTicks"/>; zero, and a bit, whenever the exact tick is given.</summary>
		[SkipIfDefault]
		public byte ViewOffsetTicks;

		/// <summary><see cref="CharacterReplicateData.ViewOffsetFraction"/>; zero, and a bit, whenever the exact tick is given.</summary>
		[SkipIfDefault]
		public byte ViewOffsetFraction;
	}

	/// <summary>
	/// Where the character aims, and how far its body stands turned from that.
	/// </summary>
	public struct CharacterAimInput
	{
		/// <summary>
		/// <see cref="CharacterReplicateData.AimDirection"/>, packed by <see cref="AimDirectionCompression.EncodeOptional"/>: the
		/// four bytes the owner already rounded its aim to. Uncompressed, because a direction fills all 32 bits.
		/// </summary>
		[Compression(Nucleus.Serializers.CompressionLevel.Uncompressed)]
		public uint AimDirection;

		/// <summary><see cref="CharacterReplicateData.HeadingOffset"/>; near zero for a camera on the character's line.</summary>
		[SkipIfDefault]
		public short HeadingOffset;
	}

	/// <summary>
	/// What happens on one tick only: a press, a projectile's launch line, a hit claim, an equipment request. Default on almost
	/// every tick, when the whole of it costs one bit; on the others each field that is not used costs one.
	/// </summary>
	public struct CharacterPressInput
	{
		/// <summary><see cref="CharacterReplicateData.ActivationFlags"/>.</summary>
		[SkipIfDefault]
		public int ActivationFlags;

		/// <summary><see cref="CharacterReplicateData.QueuedAbilityID"/>.</summary>
		[SkipIfDefault]
		public long QueuedAbilityID;

		/// <summary><see cref="CharacterReplicateData.ConvergenceDistance"/>.</summary>
		[SkipIfDefault]
		public byte ConvergenceDistance;

		/// <summary><see cref="CharacterReplicateData.AimOriginRight"/>.</summary>
		[SkipIfDefault]
		public sbyte AimOriginRight;

		/// <summary><see cref="CharacterReplicateData.AimOriginUp"/>.</summary>
		[SkipIfDefault]
		public sbyte AimOriginUp;

		/// <summary><see cref="CharacterReplicateData.HitClaimVictim"/>.</summary>
		[SkipIfDefault]
		public int HitClaimVictim;

		/// <summary><see cref="CharacterReplicateData.HitClaimSpawnAge"/>.</summary>
		[SkipIfDefault]
		public ushort HitClaimSpawnAge;

		/// <summary><see cref="CharacterReplicateData.HitClaimObject"/>.</summary>
		[SkipIfDefault]
		public byte HitClaimObject;

		/// <summary><see cref="CharacterReplicateData.EquipmentRequest"/>.</summary>
		[SkipIfDefault]
		public byte EquipmentRequest;

		/// <summary><see cref="CharacterReplicateData.EquipmentIndex"/>.</summary>
		[SkipIfDefault]
		public short EquipmentIndex;
	}

	/// <summary>
	/// The tick's input (<see cref="CharacterReplicateData"/>) in four Predict members, grouped by what changes together: written
	/// by the controlling client on its live tick, sent to the server with the client's tick, and read back by every peer that
	/// simulates the tick (<see cref="CharacterPredictionController"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Four, not one a field.</b> The server reads, judges, keeps the history of and hands back every Predict member of every
	/// player on every tick, whether or not it changed, so what a member costs is mostly that it exists. A member that did not
	/// change is one bit on the wire, one that did is sent whole; the groups are drawn so that little is sent beside what changed.
	/// </para>
	/// <para>
	/// On a server tick whose input never arrived the controller carries the last input forward
	/// (<see cref="NetworkComponent.TryCarryForwardLastState(bool)"/>), except <see cref="Press"/>, declared
	/// <c>isCarriedForward: false</c>: an ability or equipment request, a projectile's launch line or a hit claim, happens on
	/// its own tick only. A projectile spawned on a lost tick then launches along the aim from the eye, the line both peers
	/// rebuild when no launch line is given.
	/// </para>
	/// <para>
	/// The only component a client writes. Every member is the controller's own input, so its writes are accepted; a facing the
	/// game does not define is refused. Axes and aim are packed, so no number a client sends decodes to one that is not finite.
	/// </para>
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class CharacterReplicateDataComponent : NetworkComponent,
		IMemberWriteValidator<CharacterMoveInput>, IMemberWriteValidator<CharacterViewInput>,
		IMemberWriteValidator<CharacterAimInput>, IMemberWriteValidator<CharacterPressInput>
	{
		/// <summary>The axes, the movement flags and the facing.</summary>
		public readonly NetworkMember<CharacterMoveInput> Move = new(role: PredictionRole.Predict);

		/// <summary>The tick the client was drawing its peers at.</summary>
		public readonly NetworkMember<CharacterViewInput> View = new(role: PredictionRole.Predict);

		/// <summary>The aim and the body's heading beside it.</summary>
		public readonly NetworkMember<CharacterAimInput> Aim = new(role: PredictionRole.Predict);

		/// <summary>The one-tick presses, claims and requests; never carried onto a tick whose input was lost.</summary>
		public readonly NetworkMember<CharacterPressInput> Press = new(role: PredictionRole.Predict, isCarriedForward: false);

		/// <summary>The largest <see cref="CharacterMoveInput.Facing"/> the game defines: the last <see cref="FacingMode"/> plus one.</summary>
		public const byte MaximumFacing = (byte)FacingMode.Movement + 1;

		/// <summary>
		/// Writes every member from <paramref name="input"/> (the controlling client's live tick). The caller simulates what
		/// <see cref="Read"/> gives back, which is what the server will.
		/// </summary>
		public void Write(in CharacterReplicateData input)
		{
			Move.Value = new CharacterMoveInput
			{
				Forward = MoveAxisCompression.Encode(input.MoveAxisForward),
				Right = MoveAxisCompression.Encode(input.MoveAxisRight),
				Facing = input.Facing,
				MoveFlags = input.MoveFlags,
			};
			View.Value = new CharacterViewInput
			{
				ViewTickOffset = input.ViewTickOffset,
				ViewTickFraction = input.ViewTickFraction,
				ViewOffsetTicks = input.ViewOffsetTicks,
				ViewOffsetFraction = input.ViewOffsetFraction,
			};
			Aim.Value = new CharacterAimInput
			{
				AimDirection = AimDirectionCompression.EncodeOptional(input.AimDirection),
				HeadingOffset = input.HeadingOffset,
			};
			Press.Value = new CharacterPressInput
			{
				ActivationFlags = input.ActivationFlags,
				QueuedAbilityID = input.QueuedAbilityID,
				ConvergenceDistance = input.ConvergenceDistance,
				AimOriginRight = input.AimOriginRight,
				AimOriginUp = input.AimOriginUp,
				HitClaimVictim = input.HitClaimVictim,
				HitClaimSpawnAge = input.HitClaimSpawnAge,
				HitClaimObject = input.HitClaimObject,
				EquipmentRequest = input.EquipmentRequest,
				EquipmentIndex = input.EquipmentIndex,
			};
		}

		/// <summary>Reads every member into <paramref name="input"/> (every simulated tick; the tick itself is the caller's).</summary>
		public void Read(ref CharacterReplicateData input)
		{
			CharacterMoveInput move = Move.Value;
			input.MoveAxisForward = MoveAxisCompression.Decode(move.Forward);
			input.MoveAxisRight = MoveAxisCompression.Decode(move.Right);
			input.Facing = move.Facing;
			input.MoveFlags = move.MoveFlags;

			CharacterViewInput view = View.Value;
			input.ViewTickOffset = view.ViewTickOffset;
			input.ViewTickFraction = view.ViewTickFraction;
			input.ViewOffsetTicks = view.ViewOffsetTicks;
			input.ViewOffsetFraction = view.ViewOffsetFraction;

			CharacterAimInput aim = Aim.Value;
			input.AimDirection = AimDirectionCompression.DecodeOptional(aim.AimDirection);
			input.HeadingOffset = aim.HeadingOffset;

			CharacterPressInput press = Press.Value;
			input.ActivationFlags = press.ActivationFlags;
			input.QueuedAbilityID = press.QueuedAbilityID;
			input.ConvergenceDistance = press.ConvergenceDistance;
			input.AimOriginRight = press.AimOriginRight;
			input.AimOriginUp = press.AimOriginUp;
			input.HitClaimVictim = press.HitClaimVictim;
			input.HitClaimSpawnAge = press.HitClaimSpawnAge;
			input.HitClaimObject = press.HitClaimObject;
			input.EquipmentRequest = press.EquipmentRequest;
			input.EquipmentIndex = press.EquipmentIndex;
		}

		/// <summary>Accepts the controller's own input; anything that is not a Predict member is the server's.</summary>
		private static MemberWriteAction AcceptInput(PredictionRole? role) =>
			role == PredictionRole.Predict ? MemberWriteAction.Accept : MemberWriteAction.Reject;

		/// <inheritdoc />
		/// <remarks>A facing the game does not define would reach the motor as an unhandled mode.</remarks>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<CharacterMoveInput> networkMember, CharacterMoveInput proposedValue, Connection writingClientConnection) =>
			proposedValue.Facing > MaximumFacing ? MemberWriteAction.Reject : AcceptInput(networkMember.Role);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<CharacterViewInput> networkMember, CharacterViewInput proposedValue, Connection writingClientConnection) =>
			AcceptInput(networkMember.Role);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<CharacterAimInput> networkMember, CharacterAimInput proposedValue, Connection writingClientConnection) =>
			AcceptInput(networkMember.Role);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<CharacterPressInput> networkMember, CharacterPressInput proposedValue, Connection writingClientConnection) =>
			AcceptInput(networkMember.Role);
	}

	/// <summary>
	/// The tick's ability and resource result (the scalar fields of <see cref="CharacterReconcileData"/>), one Validate member per
	/// field: recorded after every simulated tick by every peer that simulated it, compared by Nucleus for the same client tick, and
	/// handed back to the parts when a reconcile restores them.
	/// </summary>
	/// <remarks>Server-written: every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class CharacterReconcileDataComponent : NetworkComponent,
		IMemberWriteValidator<long>, IMemberWriteValidator<uint>, IMemberWriteValidator<int>, IMemberWriteValidator<float>
	{
		/// <summary><see cref="CharacterReconcileData.AbilityID"/>.</summary>
		public readonly NetworkMember<long> AbilityID = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.RemainingTicks"/>.</summary>
		public readonly NetworkMember<uint> RemainingTicks = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.ChargedHoldTicks"/>.</summary>
		public readonly NetworkMember<uint> ChargedHoldTicks = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.Seed"/>.</summary>
		public readonly NetworkMember<int> Seed = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.PackedFlagsAndSlot"/>.</summary>
		public readonly NetworkMember<int> PackedFlagsAndSlot = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.RngS0"/>.</summary>
		public readonly NetworkMember<uint> RngS0 = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.RngS1"/>.</summary>
		public readonly NetworkMember<uint> RngS1 = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.RngS2"/>.</summary>
		public readonly NetworkMember<uint> RngS2 = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterReconcileData.RngS3"/>.</summary>
		public readonly NetworkMember<uint> RngS3 = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.NextRegenTick"/>.</summary>
		public readonly NetworkMember<uint> NextRegenTick = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.Health"/>.</summary>
		public readonly NetworkMember<float> Health = new(role: PredictionRole.Validate, resultTolerance: ResourceResultTolerance);

		/// <summary><see cref="CharacterAttributeResourceState.MaxHealth"/>.</summary>
		public readonly NetworkMember<int> MaxHealth = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.Mana"/>.</summary>
		public readonly NetworkMember<float> Mana = new(role: PredictionRole.Validate, resultTolerance: ResourceResultTolerance);

		/// <summary><see cref="CharacterAttributeResourceState.MaxMana"/>.</summary>
		public readonly NetworkMember<int> MaxMana = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.Stamina"/>.</summary>
		public readonly NetworkMember<float> Stamina = new(role: PredictionRole.Validate, resultTolerance: ResourceResultTolerance);

		/// <summary><see cref="CharacterAttributeResourceState.MaxStamina"/>.</summary>
		public readonly NetworkMember<int> MaxStamina = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.Breath"/>.</summary>
		public readonly NetworkMember<float> Breath = new(role: PredictionRole.Validate, resultTolerance: ResourceResultTolerance);

		/// <summary><see cref="CharacterAttributeResourceState.HealthConsumedTick"/>.</summary>
		public readonly NetworkMember<uint> HealthConsumedTick = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.ManaConsumedTick"/>.</summary>
		public readonly NetworkMember<uint> ManaConsumedTick = new(role: PredictionRole.Validate);

		/// <summary><see cref="CharacterAttributeResourceState.StaminaConsumedTick"/>.</summary>
		public readonly NetworkMember<uint> StaminaConsumedTick = new(role: PredictionRole.Validate);

		/// <summary>
		/// How many ticks the server's clock is ahead of the input's own tick when it runs one, over
		/// <see cref="LeadKnown"/>; 0 before it has run any. Written by the server (<see cref="TellServerLead"/>); it changes only
		/// when the server comes to take the client's input sooner or later than before.
		/// </summary>
		public readonly NetworkMember<long> ServerLead = new();

		/// <summary>Added to a lead that is known: any lead is possible, none among them, as the two clocks began apart.</summary>
		private const long LeadKnown = 1L << 32;

		/// <summary>Server: the lead of the input it has just run.</summary>
		public void TellServerLead(uint lead)
		{
			long told = LeadKnown + lead;
			if (ServerLead.Value != told)
			{
				ServerLead.Value = told;
			}
		}

		/// <summary>
		/// The controlling client: the server tick its input of <paramref name="inputTick"/> is run at, and so where lifts, ships
		/// and doors stand for it, live and in a replay alike. False before the server has run any.
		/// </summary>
		public bool TryGetServerTick(uint inputTick, out uint serverTick)
		{
			long told = ServerLead.Value;
			serverTick = unchecked(inputTick + (uint)(told - LeadKnown));
			return told >= LeadKnown;
		}

		/// <summary>How far a predicted resource may be from the server's before it counts as a misprediction.</summary>
		public const float ResourceResultTolerance = 0.001f;

		/// <summary>Records the scalar fields of <paramref name="data"/> (every simulating peer, after the tick).</summary>
		public void Write(in CharacterReconcileData data)
		{
			AbilityID.Value = data.AbilityID;
			RemainingTicks.Value = data.RemainingTicks;
			ChargedHoldTicks.Value = data.ChargedHoldTicks;
			Seed.Value = data.Seed;
			PackedFlagsAndSlot.Value = data.PackedFlagsAndSlot;
			RngS0.Value = data.RngS0;
			RngS1.Value = data.RngS1;
			RngS2.Value = data.RngS2;
			RngS3.Value = data.RngS3;
			CharacterAttributeResourceState resources = data.ResourceState;
			NextRegenTick.Value = resources.NextRegenTick;
			Health.Value = resources.Health;
			MaxHealth.Value = resources.MaxHealth;
			Mana.Value = resources.Mana;
			MaxMana.Value = resources.MaxMana;
			Stamina.Value = resources.Stamina;
			MaxStamina.Value = resources.MaxStamina;
			Breath.Value = resources.Breath;
			HealthConsumedTick.Value = resources.HealthConsumedTick;
			ManaConsumedTick.Value = resources.ManaConsumedTick;
			StaminaConsumedTick.Value = resources.StaminaConsumedTick;
		}


		/// <summary>
		/// Records the fields of <paramref name="data"/> that differ from <paramref name="written"/>.
		/// </summary>
		/// <remarks>
		/// Assigning a member costs a history slot and a comparison when the tick is sent, even when the value is the same, and
		/// most of these hold still from tick to tick. Server only: a client's replay writes past ticks, which must each hold
		/// their own value. The comparison is exact (<see cref="Vector3.Equals(Vector3)"/>, not <c>==</c>).
		/// </remarks>
		/// <param name="data">The tick's values.</param>
		/// <param name="written">The values these members were last given.</param>
		public void WriteChanged(in CharacterReconcileData data, in CharacterReconcileData written)
		{
			if (data.AbilityID != written.AbilityID)
			{
				AbilityID.Value = data.AbilityID;
			}
			if (data.RemainingTicks != written.RemainingTicks)
			{
				RemainingTicks.Value = data.RemainingTicks;
			}
			if (data.ChargedHoldTicks != written.ChargedHoldTicks)
			{
				ChargedHoldTicks.Value = data.ChargedHoldTicks;
			}
			if (data.Seed != written.Seed)
			{
				Seed.Value = data.Seed;
			}
			if (data.PackedFlagsAndSlot != written.PackedFlagsAndSlot)
			{
				PackedFlagsAndSlot.Value = data.PackedFlagsAndSlot;
			}
			if (data.RngS0 != written.RngS0)
			{
				RngS0.Value = data.RngS0;
			}
			if (data.RngS1 != written.RngS1)
			{
				RngS1.Value = data.RngS1;
			}
			if (data.RngS2 != written.RngS2)
			{
				RngS2.Value = data.RngS2;
			}
			if (data.RngS3 != written.RngS3)
			{
				RngS3.Value = data.RngS3;
			}
			ref readonly CharacterAttributeResourceState resources = ref data.ResourceState;
			ref readonly CharacterAttributeResourceState writtenResources = ref written.ResourceState;
			if (resources.NextRegenTick != writtenResources.NextRegenTick)
			{
				NextRegenTick.Value = resources.NextRegenTick;
			}
			if (resources.Health != writtenResources.Health)
			{
				Health.Value = resources.Health;
			}
			if (resources.MaxHealth != writtenResources.MaxHealth)
			{
				MaxHealth.Value = resources.MaxHealth;
			}
			if (resources.Mana != writtenResources.Mana)
			{
				Mana.Value = resources.Mana;
			}
			if (resources.MaxMana != writtenResources.MaxMana)
			{
				MaxMana.Value = resources.MaxMana;
			}
			if (resources.Stamina != writtenResources.Stamina)
			{
				Stamina.Value = resources.Stamina;
			}
			if (resources.MaxStamina != writtenResources.MaxStamina)
			{
				MaxStamina.Value = resources.MaxStamina;
			}
			if (resources.Breath != writtenResources.Breath)
			{
				Breath.Value = resources.Breath;
			}
			if (resources.HealthConsumedTick != writtenResources.HealthConsumedTick)
			{
				HealthConsumedTick.Value = resources.HealthConsumedTick;
			}
			if (resources.ManaConsumedTick != writtenResources.ManaConsumedTick)
			{
				ManaConsumedTick.Value = resources.ManaConsumedTick;
			}
			if (resources.StaminaConsumedTick != writtenResources.StaminaConsumedTick)
			{
				StaminaConsumedTick.Value = resources.StaminaConsumedTick;
			}
		}
		/// <summary>Reads the scalar fields into <paramref name="data"/> (a restore: the server's values of the restored tick).</summary>
		public void Read(ref CharacterReconcileData data)
		{
			data.AbilityID = AbilityID.Value;
			data.RemainingTicks = RemainingTicks.Value;
			data.ChargedHoldTicks = ChargedHoldTicks.Value;
			data.Seed = Seed.Value;
			data.PackedFlagsAndSlot = PackedFlagsAndSlot.Value;
			data.RngS0 = RngS0.Value;
			data.RngS1 = RngS1.Value;
			data.RngS2 = RngS2.Value;
			data.RngS3 = RngS3.Value;
			CharacterAttributeResourceState resources = default;
			resources.NextRegenTick = NextRegenTick.Value;
			resources.Health = Health.Value;
			resources.MaxHealth = MaxHealth.Value;
			resources.Mana = Mana.Value;
			resources.MaxMana = MaxMana.Value;
			resources.Stamina = Stamina.Value;
			resources.MaxStamina = MaxStamina.Value;
			resources.Breath = Breath.Value;
			resources.HealthConsumedTick = HealthConsumedTick.Value;
			resources.ManaConsumedTick = ManaConsumedTick.Value;
			resources.StaminaConsumedTick = StaminaConsumedTick.Value;
			data.ResourceState = resources;
		}

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<float> networkMember, float proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// The motor's result (<see cref="CharacterReconcileData.MotorState"/>) apart from its pose, one Validate member per field,
	/// FishMMO's patched fields included (platform, swimming, climbing, flying, rush motion), the grounding report flattened.
	/// Lossless, as FishMMO's reconcile was: a restored motor carries on from exactly the server's numbers.
	/// </summary>
	/// <remarks>Server-written: every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class KinematicCharacterMotorStateComponent : NetworkComponent,
		IMemberWriteValidator<Vector3>, IMemberWriteValidator<long>, IMemberWriteValidator<bool>, IMemberWriteValidator<float>,
		IMemberWriteValidator<byte>, IMemberWriteValidator<ushort>
	{
		/// <summary>KinematicCharacterMotorState.BaseVelocity.</summary>
		public readonly NetworkMember<Vector3> BaseVelocity = new(role: PredictionRole.Validate, resultTolerance: VelocityResultTolerance);

		/// <summary>KinematicCharacterMotorState.CurrentPlatformID (FishMMO: the platform's scene-object ID, 0 for none).</summary>
		public readonly NetworkMember<long> CurrentPlatformID = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.MustUnground.</summary>
		public readonly NetworkMember<bool> MustUnground = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.MustUngroundTime.</summary>
		public readonly NetworkMember<float> MustUngroundTime = new(role: PredictionRole.Validate, resultTolerance: TimeResultTolerance);

		/// <summary>KinematicCharacterMotorState.LastMovementIterationFoundAnyGround.</summary>
		public readonly NetworkMember<bool> LastMovementIterationFoundAnyGround = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.GroundingStatus.FoundAnyGround.</summary>
		public readonly NetworkMember<bool> FoundAnyGround = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.GroundingStatus.IsStableOnGround.</summary>
		public readonly NetworkMember<bool> IsStableOnGround = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.GroundingStatus.SnappingPrevented.</summary>
		public readonly NetworkMember<bool> SnappingPrevented = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.GroundingStatus.GroundNormal.</summary>
		public readonly NetworkMember<Vector3> GroundNormal = new(role: PredictionRole.Validate, resultTolerance: NormalResultTolerance);

		/// <summary>KinematicCharacterMotorState.GroundingStatus.InnerGroundNormal.</summary>
		public readonly NetworkMember<Vector3> InnerGroundNormal = new(role: PredictionRole.Validate, resultTolerance: NormalResultTolerance);

		/// <summary>KinematicCharacterMotorState.GroundingStatus.OuterGroundNormal.</summary>
		public readonly NetworkMember<Vector3> OuterGroundNormal = new(role: PredictionRole.Validate, resultTolerance: NormalResultTolerance);

		/// <summary>KinematicCharacterMotorState.AttachedRigidbodyVelocity.</summary>
		public readonly NetworkMember<Vector3> AttachedRigidbodyVelocity = new(role: PredictionRole.Validate, resultTolerance: VelocityResultTolerance);

		/// <summary>KinematicCharacterMotorState.IsCrouching.</summary>
		public readonly NetworkMember<bool> IsCrouching = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.JumpRequested.</summary>
		public readonly NetworkMember<bool> JumpRequested = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.TimeSinceLastAbleToJump.</summary>
		public readonly NetworkMember<float> TimeSinceLastAbleToJump = new(role: PredictionRole.Validate, resultTolerance: TimeResultTolerance);

		/// <summary>KinematicCharacterMotorState.TimeSinceJumpRequested.</summary>
		public readonly NetworkMember<float> TimeSinceJumpRequested = new(role: PredictionRole.Validate, resultTolerance: TimeResultTolerance);

		/// <summary>KinematicCharacterMotorState.IsSwimming.</summary>
		public readonly NetworkMember<bool> IsSwimming = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.ClimbOutTicks.</summary>
		public readonly NetworkMember<byte> ClimbOutTicks = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.Climbable.</summary>
		public readonly NetworkMember<ushort> Climbable = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.ClimbPhase.</summary>
		public readonly NetworkMember<byte> ClimbPhase = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.ClimbTicks.</summary>
		public readonly NetworkMember<byte> ClimbTicks = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.IsFlying.</summary>
		public readonly NetworkMember<bool> IsFlying = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.MotionTicks.</summary>
		public readonly NetworkMember<byte> MotionTicks = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.MotionSpeed.</summary>
		public readonly NetworkMember<ushort> MotionSpeed = new(role: PredictionRole.Validate);

		/// <summary>KinematicCharacterMotorState.MotionYaw.</summary>
		public readonly NetworkMember<ushort> MotionYaw = new(role: PredictionRole.Validate);

		/// <summary>How far a predicted velocity may be from the server's (m/s) before it counts as a misprediction.</summary>
		public const float VelocityResultTolerance = 0.01f;

		/// <summary>How far a predicted ground normal may be from the server's before it counts as a misprediction.</summary>
		public const float NormalResultTolerance = 0.001f;

		/// <summary>How far a predicted motor timer may be from the server's (s) before it counts as a misprediction.</summary>
		public const float TimeResultTolerance = 0.001f;

		/// <summary>Records <paramref name="state"/> apart from its pose (every simulating peer, after the tick).</summary>
		public void Write(in KinematicCharacterController.KinematicCharacterMotorState state)
		{
			BaseVelocity.Value = state.BaseVelocity;
			CurrentPlatformID.Value = state.CurrentPlatformID;
			MustUnground.Value = state.MustUnground;
			MustUngroundTime.Value = state.MustUngroundTime;
			LastMovementIterationFoundAnyGround.Value = state.LastMovementIterationFoundAnyGround;
			FoundAnyGround.Value = state.GroundingStatus.FoundAnyGround;
			IsStableOnGround.Value = state.GroundingStatus.IsStableOnGround;
			SnappingPrevented.Value = state.GroundingStatus.SnappingPrevented;
			GroundNormal.Value = state.GroundingStatus.GroundNormal;
			InnerGroundNormal.Value = state.GroundingStatus.InnerGroundNormal;
			OuterGroundNormal.Value = state.GroundingStatus.OuterGroundNormal;
			AttachedRigidbodyVelocity.Value = state.AttachedRigidbodyVelocity;
			IsCrouching.Value = state.IsCrouching;
			JumpRequested.Value = state.JumpRequested;
			TimeSinceLastAbleToJump.Value = state.TimeSinceLastAbleToJump;
			TimeSinceJumpRequested.Value = state.TimeSinceJumpRequested;
			IsSwimming.Value = state.IsSwimming;
			ClimbOutTicks.Value = state.ClimbOutTicks;
			Climbable.Value = state.Climbable;
			ClimbPhase.Value = state.ClimbPhase;
			ClimbTicks.Value = state.ClimbTicks;
			IsFlying.Value = state.IsFlying;
			MotionTicks.Value = state.MotionTicks;
			MotionSpeed.Value = state.MotionSpeed;
			MotionYaw.Value = state.MotionYaw;
		}


		/// <summary>
		/// Records the fields of <paramref name="state"/> that differ from <paramref name="written"/>, apart from its pose.
		/// </summary>
		/// <remarks>
		/// Assigning a member costs a history slot and a comparison when the tick is sent, even when the value is the same, and
		/// most of these hold still from tick to tick. Server only: a client's replay writes past ticks, which must each hold
		/// their own value. The comparison is exact (<see cref="Vector3.Equals(Vector3)"/>, not <c>==</c>).
		/// </remarks>
		/// <param name="state">The tick's values.</param>
		/// <param name="written">The values these members were last given.</param>
		public void WriteChanged(in KinematicCharacterController.KinematicCharacterMotorState state, in KinematicCharacterController.KinematicCharacterMotorState written)
		{
			if (!state.BaseVelocity.Equals(written.BaseVelocity))
			{
				BaseVelocity.Value = state.BaseVelocity;
			}
			if (state.CurrentPlatformID != written.CurrentPlatformID)
			{
				CurrentPlatformID.Value = state.CurrentPlatformID;
			}
			if (state.MustUnground != written.MustUnground)
			{
				MustUnground.Value = state.MustUnground;
			}
			if (state.MustUngroundTime != written.MustUngroundTime)
			{
				MustUngroundTime.Value = state.MustUngroundTime;
			}
			if (state.LastMovementIterationFoundAnyGround != written.LastMovementIterationFoundAnyGround)
			{
				LastMovementIterationFoundAnyGround.Value = state.LastMovementIterationFoundAnyGround;
			}
			if (state.GroundingStatus.FoundAnyGround != written.GroundingStatus.FoundAnyGround)
			{
				FoundAnyGround.Value = state.GroundingStatus.FoundAnyGround;
			}
			if (state.GroundingStatus.IsStableOnGround != written.GroundingStatus.IsStableOnGround)
			{
				IsStableOnGround.Value = state.GroundingStatus.IsStableOnGround;
			}
			if (state.GroundingStatus.SnappingPrevented != written.GroundingStatus.SnappingPrevented)
			{
				SnappingPrevented.Value = state.GroundingStatus.SnappingPrevented;
			}
			if (!state.GroundingStatus.GroundNormal.Equals(written.GroundingStatus.GroundNormal))
			{
				GroundNormal.Value = state.GroundingStatus.GroundNormal;
			}
			if (!state.GroundingStatus.InnerGroundNormal.Equals(written.GroundingStatus.InnerGroundNormal))
			{
				InnerGroundNormal.Value = state.GroundingStatus.InnerGroundNormal;
			}
			if (!state.GroundingStatus.OuterGroundNormal.Equals(written.GroundingStatus.OuterGroundNormal))
			{
				OuterGroundNormal.Value = state.GroundingStatus.OuterGroundNormal;
			}
			if (!state.AttachedRigidbodyVelocity.Equals(written.AttachedRigidbodyVelocity))
			{
				AttachedRigidbodyVelocity.Value = state.AttachedRigidbodyVelocity;
			}
			if (state.IsCrouching != written.IsCrouching)
			{
				IsCrouching.Value = state.IsCrouching;
			}
			if (state.JumpRequested != written.JumpRequested)
			{
				JumpRequested.Value = state.JumpRequested;
			}
			if (state.TimeSinceLastAbleToJump != written.TimeSinceLastAbleToJump)
			{
				TimeSinceLastAbleToJump.Value = state.TimeSinceLastAbleToJump;
			}
			if (state.TimeSinceJumpRequested != written.TimeSinceJumpRequested)
			{
				TimeSinceJumpRequested.Value = state.TimeSinceJumpRequested;
			}
			if (state.IsSwimming != written.IsSwimming)
			{
				IsSwimming.Value = state.IsSwimming;
			}
			if (state.ClimbOutTicks != written.ClimbOutTicks)
			{
				ClimbOutTicks.Value = state.ClimbOutTicks;
			}
			if (state.Climbable != written.Climbable)
			{
				Climbable.Value = state.Climbable;
			}
			if (state.ClimbPhase != written.ClimbPhase)
			{
				ClimbPhase.Value = state.ClimbPhase;
			}
			if (state.ClimbTicks != written.ClimbTicks)
			{
				ClimbTicks.Value = state.ClimbTicks;
			}
			if (state.IsFlying != written.IsFlying)
			{
				IsFlying.Value = state.IsFlying;
			}
			if (state.MotionTicks != written.MotionTicks)
			{
				MotionTicks.Value = state.MotionTicks;
			}
			if (state.MotionSpeed != written.MotionSpeed)
			{
				MotionSpeed.Value = state.MotionSpeed;
			}
			if (state.MotionYaw != written.MotionYaw)
			{
				MotionYaw.Value = state.MotionYaw;
			}
		}
		/// <summary>Reads every field apart from the pose into <paramref name="state"/> (a restore).</summary>
		public void Read(ref KinematicCharacterController.KinematicCharacterMotorState state)
		{
			state.BaseVelocity = BaseVelocity.Value;
			state.CurrentPlatformID = CurrentPlatformID.Value;
			state.MustUnground = MustUnground.Value;
			state.MustUngroundTime = MustUngroundTime.Value;
			state.LastMovementIterationFoundAnyGround = LastMovementIterationFoundAnyGround.Value;
			state.GroundingStatus.FoundAnyGround = FoundAnyGround.Value;
			state.GroundingStatus.IsStableOnGround = IsStableOnGround.Value;
			state.GroundingStatus.SnappingPrevented = SnappingPrevented.Value;
			state.GroundingStatus.GroundNormal = GroundNormal.Value;
			state.GroundingStatus.InnerGroundNormal = InnerGroundNormal.Value;
			state.GroundingStatus.OuterGroundNormal = OuterGroundNormal.Value;
			state.AttachedRigidbodyVelocity = AttachedRigidbodyVelocity.Value;
			state.IsCrouching = IsCrouching.Value;
			state.JumpRequested = JumpRequested.Value;
			state.TimeSinceLastAbleToJump = TimeSinceLastAbleToJump.Value;
			state.TimeSinceJumpRequested = TimeSinceJumpRequested.Value;
			state.IsSwimming = IsSwimming.Value;
			state.ClimbOutTicks = ClimbOutTicks.Value;
			state.Climbable = Climbable.Value;
			state.ClimbPhase = ClimbPhase.Value;
			state.ClimbTicks = ClimbTicks.Value;
			state.IsFlying = IsFlying.Value;
			state.MotionTicks = MotionTicks.Value;
			state.MotionSpeed = MotionSpeed.Value;
			state.MotionYaw = MotionYaw.Value;
		}

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<Vector3> networkMember, Vector3 proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<float> networkMember, float proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<ushort> networkMember, ushort proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// What observers see of the character every tick: the motor's pose (Validate members, so the controlling client's
	/// prediction of it is checked too) and its movement mode (<see cref="MovementModeBits"/>, written by the server). NPCs
	/// write the pose alone, after each server step.
	/// </summary>
	/// <remarks>
	/// The one prediction component observers receive, which is why the pose is apart from the rest of the motor: an observer
	/// places the character at it on every tick it applies state, and a <c>GraphicalSmoother</c> child draws the glide between
	/// ticks. Server-written: every client write is rejected.
	/// </remarks>
	public partial class CharacterMotorPoseComponent : NetworkComponent,
		IMemberWriteValidator<Vector3>, IMemberWriteValidator<Quaternion>, IMemberWriteValidator<byte>
	{
		/// <summary>KinematicCharacterMotorState.Position.</summary>
		/// <remarks>
		/// Divine where the edition has it (Interval otherwise): a character walking a straight line or standing still costs
		/// observers nothing on the ticks its path is where they would project it.
		/// </remarks>
		public readonly NetworkMember<Vector3> Position = new(role: PredictionRole.Validate, resultTolerance: PositionResultTolerance,
			transmissionMode: TransmissionModeDefaults.Motion);

		/// <summary>KinematicCharacterMotorState.Rotation.</summary>
		/// <remarks>Divine where the edition has it, as <see cref="Position"/>.</remarks>
		public readonly NetworkMember<Quaternion> Rotation = new(role: PredictionRole.Validate, resultTolerance: RotationResultTolerance,
			transmissionMode: TransmissionModeDefaults.Motion);

		/// <summary>The movement mode observers draw (<see cref="MovementModeBits"/>); the server writes it, nobody predicts it.</summary>
		public readonly NetworkMember<byte> MovementMode = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>How far a predicted position may be from the server's (m) before it counts as a misprediction.</summary>
		public const float PositionResultTolerance = 0.01f;

		/// <summary>How far a predicted rotation may be from the server's before it counts as a misprediction.</summary>
		public const float RotationResultTolerance = 0.01f;

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for <see cref="KCCPlayer"/> (an observer's movement mode).</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<Vector3> networkMember, Vector3 proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<Quaternion> networkMember, Quaternion proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
