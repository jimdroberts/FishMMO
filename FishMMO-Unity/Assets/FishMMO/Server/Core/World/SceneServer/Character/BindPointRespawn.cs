using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Core.World.SceneServer
{
	/// <summary>
	/// Where a dead player who chose "respawn at bind point" goes instead of the bind point, and the line that tells them
	/// why (<see cref="BindPointRespawn.Redirector"/>).
	/// </summary>
	public struct RespawnRedirect
	{
		/// <summary>The scene to respawn in: the scene the player is in for a local move, any other for a hand-off.</summary>
		public string SceneName;

		/// <summary>Where in that scene.</summary>
		public Vector3 Position;

		/// <summary>Facing on arrival.</summary>
		public Quaternion Rotation;

		/// <summary>The system line the player is sent, or null for none.</summary>
		public string Message;
	}

	/// <summary>
	/// Decides whether a bind-point respawn goes somewhere else. False keeps the bind point.
	/// </summary>
	/// <param name="player">The revived player, still where it died.</param>
	/// <param name="scenes">The world's scene details (respawn points, starting locations); may be null.</param>
	/// <param name="redirect">Where to go instead, when the result is true.</param>
	public delegate bool BindPointRespawnRedirector(IPlayerCharacter player, WorldSceneDetailsCache scenes, out RespawnRedirect redirect);

	/// <summary>
	/// The seam a module uses to send a death respawn somewhere other than the player's bind point, without the
	/// character system knowing of the module.
	/// </summary>
	/// <remarks>
	/// The Settlements module installs one: a bind point in a town whose people now refuse the player sends them to the
	/// nearest town in the scene that will have them, else to their race's starting location. The bind point itself is not
	/// changed. Asked only by the death respawn (<see cref="ICharacterDeathHost.RespawnAtBindPoint"/>), on the main thread;
	/// a redirector that throws is logged and the bind point is used.
	/// </remarks>
	public static class BindPointRespawn
	{
		/// <summary>The installed redirector, or null (always the bind point).</summary>
		public static BindPointRespawnRedirector Redirector;

		/// <summary>
		/// Asked before <see cref="Redirector"/>: a module that keeps the player where they are for now, whatever their bind
		/// point is worth (the tutorial puts them back at its last checkpoint). Null when there is none.
		/// </summary>
		public static BindPointRespawnRedirector FirstRedirector;
	}
}
