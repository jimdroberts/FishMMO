#if UNITY_EDITOR
namespace FishMMO.Shared.CustomBuildTool
{
	/// <summary>
	/// Enum for custom build types.
	/// </summary>
	public enum CustomBuildType : byte
	{
		/// <summary>Server build type.</summary>
		Server = 0,
		/// <summary>Client build type.</summary>
		Client,
		/// <summary>
		/// Headless load-test bot: a Linux client player with the FishMMO.Bot assembly compiled in
		/// (FISHMMO_BOT_CLIENT), the server's rendering and UI stripping, and no audio. Never shipped to players.
		/// </summary>
		BotClient,
	}
}
#endif