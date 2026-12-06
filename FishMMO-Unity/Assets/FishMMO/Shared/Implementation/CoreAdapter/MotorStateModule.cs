using FishMMO.Core;
using FishMMO.Shared.Core;
using KinematicCharacterController;
using UnityEngine;

[assembly: GameModule(typeof(FishMMO.Shared.MotorStateModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// Characters' motor poses as a module: gives every player its <see cref="MotorState"/>, which the movement controller
	/// writes after every motor step (<see cref="MotorStatePublisher"/>) so other systems can read a player's position,
	/// facing, velocity and grounding without a transform read.
	/// </summary>
	/// <remarks>
	/// Players only: they are the characters stepped by the KCC motor. NPCs move through their own movement system and keep
	/// their pose there.
	/// </remarks>
	public sealed class MotorStateModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "motor-state";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			// Plain numbers, nothing shared between entities: one default value serves every entity.
			builder.Archetype(Archetypes.Player).Add(new MotorState());
		}
	}

	/// <summary>
	/// Writes one character's motor pose into its <see cref="MotorState"/> (main thread). Held by the movement controller as
	/// a field: the character's entity, world and store are looked up once and kept while they stay the same, so a tick's
	/// write is a store index and a copy of plain floats.
	/// </summary>
	public struct MotorStatePublisher
	{
		private ICharacter source;
		private IEntityLinked linked;
		private World world;
		private ComponentStore<MotorState> store;

		/// <summary>Writes this tick's pose; does nothing when the character has no entity or the entity has no <see cref="MotorState"/>.</summary>
		/// <param name="character">The character the motor moves.</param>
		/// <param name="motor">The motor, after its step.</param>
		/// <param name="flags">The movement mode and grounding to record.</param>
		/// <param name="tick">The input tick of the step.</param>
		public void Publish(ICharacter character, KinematicCharacterMotor motor, MotorStateFlags flags, uint tick)
		{
			if (!ReferenceEquals(character, source))
			{
				source = character;
				linked = character as IEntityLinked;
				world = null;
				store = null;
			}
			if (linked is null || motor is null)
			{
				return;
			}
			EntityLink link = linked.CoreLink;
			if (!link.IsValid)
			{
				return;
			}
			if (!ReferenceEquals(link.World, world))
			{
				world = link.World;
				store = world.Store<MotorState>();
			}
			if (!store.TryGetIndex(link.Entity, out int index))
			{
				return;
			}
			Vector3 position = motor.TransientPosition;
			Quaternion rotation = motor.TransientRotation;
			Vector3 velocity = motor.Velocity;
			MotorStateRules.Write(ref store.At(index),
				position.x, position.y, position.z,
				rotation.x, rotation.y, rotation.z, rotation.w,
				velocity.x, velocity.y, velocity.z,
				flags, tick);
		}

		/// <summary>Forgets the cached entity (a pooled character's next spawn looks it up again).</summary>
		public void Reset()
		{
			source = null;
			linked = null;
			world = null;
			store = null;
		}
	}
}
