using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;

namespace FishMMO.Shared
{
	/// <summary>
	/// A scene's place in the world, as the world modules read it: its atlas entry, the body it stands on, where on it, and
	/// its time of day.
	/// </summary>
	/// <remarks>
	/// The world atlas's extension of the core's <see cref="WorldSceneSettings"/>:
	/// these were properties of the component, and are the same reads, so <c>settings.Body()</c> is what
	/// <c>settings.Body</c> was. The core itself sees only <see cref="WorldSceneSettings.Entry"/>.
	/// </remarks>
	public static class WorldSceneAtlas
	{
		/// <summary>This scene's world atlas entry, or null when it has not been added to the atlas.</summary>
		public static WorldAtlasScene AtlasEntry(this WorldSceneSettings settings)
		{
			if (settings == null)
			{
				return null;
			}
			return WorldAtlasScene.KeepEntries ? Kept(settings, settings.SceneName) : WorldAtlasScene.Find(settings.SceneName);
		}

		/// <summary>What one atlas lookup answered: for a scene of this name, while the registry stood at this version.</summary>
		private sealed class KeptEntry
		{
			public readonly string Name;
			public readonly int Version;
			public readonly WorldAtlasScene Entry;

			public KeptEntry(string name, int version, WorldAtlasScene entry)
			{
				Name = name;
				Version = version;
				Entry = entry;
			}
		}

		/// <summary>
		/// <see cref="WorldAtlasScene.Find"/> for <paramref name="sceneName"/>, answered from what the scene kept when nothing
		/// has been loaded or unloaded since (<see cref="WorldAtlasScene.RegistryVersion"/>). The same answer Find gives.
		/// </summary>
		/// <remarks>
		/// Kept as one object, written whole, so a reader on another thread sees an old answer or a new one, never half of each.
		/// An entry destroyed without being unloaded is looked up again, as Find would not answer with it.
		/// </remarks>
		internal static WorldAtlasScene Kept(WorldSceneSettings settings, string sceneName)
		{
			int version = WorldAtlasScene.RegistryVersion;
			if (settings.AtlasEntryMemo is KeptEntry kept && kept.Version == version && string.Equals(kept.Name, sceneName, System.StringComparison.Ordinal))
			{
				WorldAtlasScene entry = kept.Entry;
				if (entry is null || entry != null)
				{
					return entry;
				}
			}
			if (FishMMO.Shared.Weather.WeatherWorkerThread.Active)
			{
				// A weather worker pass's sample reads the answer the main thread kept when it made the scene ready.
				throw FishMMO.Shared.Weather.WeatherWorkerThread.NotPrepared("atlas entry");
			}
			WorldAtlasScene found = WorldAtlasScene.Find(sceneName);
			settings.AtlasEntryMemo = new KeptEntry(sceneName, version, found);
			return found;
		}

		/// <summary>
		/// The planet or moon this scene stands on. Null means the home world. Its rotation and sun
		/// give the scene its time of day; its distance from the star and its atmosphere shift the
		/// climate and decide whether weather exists at all.
		/// </summary>
		public static WorldBody Body(this WorldSceneSettings settings)
		{
			WorldAtlasScene entry = settings.AtlasEntry();
			return entry != null ? entry.Body : null;
		}

		/// <summary>Latitude the sun path and auroras use, in degrees.</summary>
		public static float Latitude(this WorldSceneSettings settings)
		{
			WorldAtlasScene entry = settings.AtlasEntry();
			return entry != null ? (float)entry.EffectiveSunLatitude : 0f;
		}

		/// <summary>
		/// The latitude the scene's CLIMATE is read at, degrees: its true place on the atlas. An entry may move the sun's
		/// path for a look (<see cref="WorldAtlasScene.OverrideSunLatitude"/>); that must not move how cold the place is.
		/// </summary>
		public static float ClimateLatitude(this WorldSceneSettings settings)
		{
			WorldAtlasScene entry = settings.AtlasEntry();
			return entry != null ? (float)entry.Latitude : 0f;
		}

		/// <summary>Longitude the whole scene takes its time of day at, in degrees.</summary>
		public static float Longitude(this WorldSceneSettings settings)
		{
			WorldAtlasScene entry = settings.AtlasEntry();
			return entry != null ? (float)entry.TimeLongitude : 0f;
		}

		/// <summary>World time, or a developer-authored fixed time. Nothing changes it at runtime.</summary>
		public static SceneTimeMode TimeMode(this WorldSceneSettings settings)
		{
			WorldAtlasScene entry = settings.AtlasEntry();
			return entry != null ? entry.TimeMode : SceneTimeMode.World;
		}

		/// <summary>The time shown when <see cref="TimeMode"/> is Fixed. 0.5 is noon.</summary>
		public static float FixedTimeOfDay01(this WorldSceneSettings settings)
		{
			WorldAtlasScene entry = settings.AtlasEntry();
			return entry != null ? entry.FixedTimeOfDay01 : 0.5f;
		}
	}
}
