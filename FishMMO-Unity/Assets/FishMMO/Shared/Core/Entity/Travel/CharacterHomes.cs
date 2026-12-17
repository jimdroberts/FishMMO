using System;
using UnityEngine;

namespace FishMMO.Shared.Core
{
	/// <summary>What looking for a character's home found.</summary>
	public enum HomeLookup : byte
	{
		/// <summary>The character owns no land on its world (or there is no housing here).</summary>
		None = 0,

		/// <summary>The character owns a plot.</summary>
		Found = 1,

		/// <summary>The question could not be answered (the database did not reply).</summary>
		Failed = 2,
	}

	/// <summary>The land a character calls home: a plot's scene and its key within the scene.</summary>
	public readonly struct CharacterHome
	{
		public readonly string SceneName;
		public readonly string PlotKey;

		public CharacterHome(string sceneName, string plotKey)
		{
			SceneName = sceneName;
			PlotKey = plotKey;
		}
	}

	/// <summary>
	/// The scene server's seam between owned land and the travel spells: the Housing module says where a character's home is, the
	/// Travel module says who may go back through the gate that leads to one. Neither names the other.
	/// </summary>
	/// <remarks>
	/// Without the Housing module nobody has a home; without the Travel module no gate leads to one. Main thread only; nothing is
	/// installed on a client.
	/// </remarks>
	public static class CharacterHomes
	{
		/// <summary>
		/// Looks a character's home up, and answers on the main thread, later or at once. It does not answer for a character that has
		/// left this server meanwhile. Installed by the Housing module.
		/// </summary>
		public static Action<IPlayerCharacter, Action<HomeLookup, CharacterHome>> Finder;

		/// <summary>
		/// Seconds a character may still go back through the gate that brought it to a plot (scene name, plot key); 0 for none.
		/// Installed by the Travel module.
		/// </summary>
		public static Func<IPlayerCharacter, string, string, float> GateReturnSeconds;

		/// <summary>
		/// Takes a character back through the gate that brought it to a plot (scene name, plot key); false when it holds no way back.
		/// Installed by the Travel module.
		/// </summary>
		public static Func<IPlayerCharacter, string, string, bool> GateReturn;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Finder = null;
			GateReturnSeconds = null;
			GateReturn = null;
		}

		/// <summary>Finds <paramref name="character"/>'s home: <see cref="HomeLookup.None"/> at once without the Housing module.</summary>
		public static void Find(IPlayerCharacter character, Action<HomeLookup, CharacterHome> onFound)
		{
			if (Finder == null)
			{
				onFound(HomeLookup.None, default);
				return;
			}
			Finder(character, onFound);
		}
	}
}
