using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// Every loaded <see cref="HitboxTrackSet"/>, by the model it was baked from.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Filled as the sets load (they are cached templates in the shared static group, which the scene server and the client
	/// both load at boot), so neither side looks anything up by path. The server reads it when a character's hitboxes are
	/// bound; the client's debug view reads it every frame it draws.
	/// </para>
	/// <para>
	/// <b>The default humanoid.</b> A character whose model cannot be named on the server (a player's race model is a
	/// client-side load) falls back to the set flagged <see cref="HitboxTrackSet.DefaultHumanoid"/>: the races' placeholder
	/// model, which every humanoid wears today.
	/// </para>
	/// </remarks>
	public static class HitboxTrackLibrary
	{
		private static readonly Dictionary<string, HitboxTrackSet> byModel = new Dictionary<string, HitboxTrackSet>(FishMMO.Core.KeyComparers.For<string>());
		private static HitboxTrackSet defaultHumanoid;

		/// <summary>The set characters with an unnamed humanoid model use, or null.</summary>
		public static HitboxTrackSet Default => defaultHumanoid != null ? defaultHumanoid : null;

		/// <summary>Adds a loaded set. A later set for the same model replaces the earlier.</summary>
		public static void Register(HitboxTrackSet set)
		{
			if (set == null || !set.IsUsable)
			{
				return;
			}
			set.EnsureIndex();
			if (!string.IsNullOrEmpty(set.ModelKey))
			{
				byModel[set.ModelKey] = set;
			}
			if (set.DefaultHumanoid || defaultHumanoid == null)
			{
				defaultHumanoid = set;
			}
		}

		/// <summary>Removes an unloaded set.</summary>
		public static void Unregister(HitboxTrackSet set)
		{
			if (set == null)
			{
				return;
			}
			if (!string.IsNullOrEmpty(set.ModelKey) && byModel.TryGetValue(set.ModelKey, out HitboxTrackSet current) && ReferenceEquals(current, set))
			{
				byModel.Remove(set.ModelKey);
			}
			if (ReferenceEquals(defaultHumanoid, set))
			{
				defaultHumanoid = null;
				foreach (HitboxTrackSet other in byModel.Values)
				{
					if (other != null && (defaultHumanoid == null || other.DefaultHumanoid))
					{
						defaultHumanoid = other;
					}
				}
			}
		}

		/// <summary>The set baked from the model named <paramref name="modelKey"/> (its avatar's name).</summary>
		public static bool TryGet(string modelKey, out HitboxTrackSet set)
		{
			set = null;
			return !string.IsNullOrEmpty(modelKey) && byModel.TryGetValue(modelKey, out set) && set != null;
		}

		/// <summary>The shared male and female bodies' avatars: a prefab is bound to the male one, whoever wears it.</summary>
		public const string MaleBody = "HumanoidMaleAvatar", FemaleBody = "HumanoidFemaleAvatar";

		/// <summary>The set for <paramref name="modelKey"/>, else the default humanoid's, else null.</summary>
		public static HitboxTrackSet Resolve(string modelKey)
		{
			return TryGet(modelKey, out HitboxTrackSet set) ? set : Default;
		}

		/// <summary>Empties the library. For tests.</summary>
		internal static void Clear()
		{
			byModel.Clear();
			defaultHumanoid = null;
		}
	}
}
