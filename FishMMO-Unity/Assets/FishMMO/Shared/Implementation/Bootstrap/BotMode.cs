namespace FishMMO.Shared
{
	/// <summary>
	/// Whether this client process is a headless load-test bot rather than a player's client.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Set once, before the first scene loads, by the bot client's bootstrap (the <c>FishMMO.Bot</c> assembly, which only
	/// a BotClient build or the editor compiles) when the process was started with <c>-bot</c>. Nothing else sets it, so
	/// in a player's client it is always false and every check of it is a no-op.
	/// </para>
	/// <para>
	/// What it changes is presentation only: the boot skips the launcher and the login screens, the post-boot scene
	/// list is not loaded, and the bot drives the character's input instead of the input controller. Networking, login,
	/// prediction and the character are the player's code, unchanged.
	/// </para>
	/// </remarks>
	public static class BotMode
	{
		/// <summary>True when this process is a bot client.</summary>
		public static bool IsActive { get; private set; }

		/// <summary>Marks this process as a bot client. Called by the bot bootstrap before the first scene loads.</summary>
		public static void Activate()
		{
			IsActive = true;
		}

		/// <summary>
		/// Clears the flag at the start of every play session, so an editor session that ran a bot does not leave the
		/// next one in bot mode when domain reload is off.
		/// </summary>
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStaticState()
		{
			IsActive = false;
		}
	}
}
