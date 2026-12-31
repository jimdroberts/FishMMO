using System;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The character system's part of a death: what the Combat module's combat system, which owns the death,
	/// asks of the world (<see cref="ICharacterDeathHost"/>).
	/// </summary>
	public partial class CharacterSystem
	{
		/// <inheritdoc />
		void ICharacterDeathHost.ApplyInstanceDeathRules(IPlayerCharacter player) => ApplyInstanceDeathRules(player);

		/// <inheritdoc />
		bool ICharacterDeathHost.IsResurrectionAllowed(IPlayerCharacter player) => player != null && IsResurrectionAllowed(player);

		/// <inheritdoc />
		bool ICharacterDeathHost.TryFinalizeCombatLinger(long characterID, string reason)
		{
			if (!lingeringCharacters.ContainsKey(characterID))
			{
				return false;
			}
			FinalizeCombatLinger(characterID, reason);
			return true;
		}

		/// <inheritdoc />
		void ICharacterDeathHost.NotifyPetKilled(Connection ownerConnection, IPlayerCharacter owner, ICharacter pet)
		{
			OnPetKilled?.Invoke(ownerConnection, owner, pet);
		}

		/// <inheritdoc />
		void ICharacterDeathHost.SendSystemMessage(Connection connection, string text) => SendSystemMessage(connection, text);

		/// <inheritdoc />
		void ICharacterDeathHost.RespawnAtBindPoint(Connection conn, IPlayerCharacter player)
		{
			if (conn == null || player == null || player.Motor == null)
			{
				return;
			}

			// A module may send the respawn elsewhere (a bind point in a town that now refuses the player).
			if (TryRedirectBindPointRespawn(conn, player))
			{
				return;
			}

			// The same move a Portal to Bind makes: local in the bind scene, a hand-off from any other.
			SendToBindPoint(conn, player);
		}

		/// <summary>
		/// Asks the installed <see cref="BindPointRespawn"/> redirectors where the respawn goes instead of the bind point,
		/// and moves the player there: locally when it names the scene the player is in, by a hand-off otherwise.
		/// </summary>
		/// <returns>True when the player was redirected; false to use the bind point.</returns>
		private bool TryRedirectBindPointRespawn(Connection conn, IPlayerCharacter player)
		{
			return TryRedirectBindPointRespawn(conn, player, BindPointRespawn.FirstRedirector) ||
				TryRedirectBindPointRespawn(conn, player, BindPointRespawn.Redirector);
		}

		private bool TryRedirectBindPointRespawn(Connection conn, IPlayerCharacter player, BindPointRespawnRedirector redirector)
		{
			if (redirector == null)
			{
				return false;
			}

			WorldSceneDetailsCache scenes = Server != null &&
				Server.BehaviourRegistry.TryGet(out ISceneServerSystem<Connection> sceneServerSystem)
					? sceneServerSystem.WorldSceneDetailsCache
					: null;

			RespawnRedirect redirect;
			try
			{
				if (!redirector(player, scenes, out redirect) || string.IsNullOrEmpty(redirect.SceneName))
				{
					return false;
				}
			}
			catch (Exception ex)
			{
				Log.Error("CharacterSystem", $"The bind-point respawn redirector threw for {player.CharacterName}; using the bind point: {ex}");
				return false;
			}

			bool local = string.Equals(player.CurrentSceneName(), redirect.SceneName, StringComparison.Ordinal);
			if (!local && !IsKnownScene(redirect.SceneName))
			{
				Log.Warning("CharacterSystem", $"Respawn redirect for {player.CharacterName} names unknown scene '{redirect.SceneName}'; using the bind point.");
				return false;
			}

			// Said before the move: a hand-off drops the connection once the line is queued.
			if (!string.IsNullOrEmpty(redirect.Message))
			{
				SendSystemMessage(conn, redirect.Message);
			}

			if (local)
			{
				// Through the motor, never the transform: prediction reconciles against the motor.
				player.Motor.SetPositionAndRotationAndVelocity(redirect.Position, redirect.Rotation, Vector3.zero);
				return true;
			}

			HandOffToScene(conn, player, new TransferDestination(redirect.SceneName, 0, redirect.Position, redirect.Rotation));
			return true;
		}
	}
}
