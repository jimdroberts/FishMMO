using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// Looks after whoever falls into the bottom of a great area (<see cref="DungeonPit"/>): puts them back where they last
	/// stood safely, or kills them. Remembers where that was, for players in scenes that have such a place and for nobody else.
	/// </summary>
	internal sealed class DungeonPitWatch
	{
		private sealed class Footing
		{
			public Scene Scene;
			public Vector3 Position;
			public Quaternion Rotation;
			public bool Stood;
			public int Seen;
		}

		/// <summary>How far one has to have come before another place is tried for its room, metres.</summary>
		private const float Apart = 1.5f;

		private readonly Dictionary<long, Footing> footings = new Dictionary<long, Footing>();
		private readonly List<long> gone = new List<long>();
		private int round;

		/// <summary>One look at everybody.</summary>
		/// <param name="deadly">Whether falling in is the end of them.</param>
		/// <returns>How many had fallen in.</returns>
		public int Look(IEnumerable<IPlayerCharacter> characters, bool deadly)
		{
			if (!DungeonPit.Any)
			{
				footings.Clear();
				return 0;
			}
			round++;
			int fallen = 0;
			foreach (IPlayerCharacter character in characters)
			{
				if (character is Object made && made == null || character.GameObject == null || character.Motor == null || character.IsTeleporting ||
					character.IsFlagged(CharacterFlags.IsDead) || !character.IsFlagged(CharacterFlags.IsLoaded))
				{
					continue;
				}
				Scene scene = character.GameObject.scene;
				if (!DungeonPit.In(scene))
				{
					continue;
				}
				if (!footings.TryGetValue(character.ID, out Footing footing))
				{
					footings.Add(character.ID, footing = new Footing());
				}
				footing.Seen = round;
				if (footing.Scene != scene)
				{
					footing.Scene = scene;
					footing.Stood = false;
				}
				Vector3 at = character.Transform.position;
				if (!DungeonPit.TryGet(scene, at, out DungeonPit pit))
				{
					// A lift will not be where it was.
					if ((!footing.Stood || (footing.Position - at).sqrMagnitude > Apart * Apart) && !Lift.IsUnder(scene, at) && StandingSpot.IsValid(character, 0f, out _))
					{
						footing.Position = at;
						footing.Rotation = character.Transform.rotation;
						footing.Stood = true;
					}
					continue;
				}
				fallen++;
				if (deadly && character.TryGet(out ICharacterDamageController body))
				{
					body.Kill(null);
					if (character.IsFlagged(CharacterFlags.IsDead))
					{
						continue;
					}
				}
				// Through the motor, never the transform: prediction reconciles against the motor.
				character.Motor.SetPositionAndRotationAndVelocity(footing.Stood ? footing.Position : pit.Shore(at),
					footing.Stood ? footing.Rotation : character.Transform.rotation, Vector3.zero);
			}
			Forget();
			return fallen;
		}

		private void Forget()
		{
			gone.Clear();
			foreach (KeyValuePair<long, Footing> one in footings)
			{
				if (one.Value.Seen != round)
				{
					gone.Add(one.Key);
				}
			}
			foreach (long id in gone)
			{
				footings.Remove(id);
			}
		}
	}
}
