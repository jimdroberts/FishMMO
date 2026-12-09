using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// The fog regions a character is inside, in the order it entered them, and which one's fog is shown: the one entered
	/// last that it is still inside, or the region's own leaving fog when it is inside none.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A fog region sets the fog on entering and (usually) clears it on leaving. With one region at a time, or one region
	/// inside another (the parent enters again when the child lets the character go), that is enough. Two regions that
	/// overlap without one holding the other were not: walking into A, then into B, then out of A cleared the fog, though
	/// the character was still inside B.
	/// </para>
	/// <para>
	/// The rule: entering a region puts its fog on top (a region entered again moves to the top). Leaving the region on
	/// top shows the one below it; leaving a region that is not on top changes nothing, as its fog was not the one shown;
	/// leaving the last one shows what its leaving action asks for, as before. A region that goes away while the
	/// character is inside it is taken out the same way, the scene's own fog shown when none is left.
	/// </para>
	/// <para>
	/// Keys are compared by reference (the regions themselves). Belongs to one character: a different character (a new
	/// login, another character's object) starts it empty, so nothing of the last one's regions carries over.
	/// </para>
	/// </remarks>
	public sealed class RegionFogStack
	{
		/// <summary>What is shown when the character is in no fog region and nothing asked for anything else: no region fog.</summary>
		public static readonly FogSettings NoRegionFog = new FogSettings { Enabled = false, ChangeRate = 0f };

		private readonly List<KeyValuePair<object, FogSettings>> entries = new List<KeyValuePair<object, FogSettings>>(4);
		private object owner;

		/// <summary>Regions held, for tests and diagnostics.</summary>
		public int Count => entries.Count;

		/// <summary>Forgets every region and the character.</summary>
		public void Clear()
		{
			entries.Clear();
			owner = null;
		}

		/// <summary>
		/// A fog action ran for <paramref name="character"/> in <paramref name="region"/> on <paramref name="phase"/>: the fog to
		/// show now, or null when what is shown does not change.
		/// </summary>
		/// <param name="character">The character the action ran for (any reference; compared by reference).</param>
		/// <param name="region">The region whose trigger ran it; null when not known.</param>
		/// <param name="phase">Which of the region's triggers ran it.</param>
		/// <param name="settings">The action's own fog.</param>
		public FogSettings Apply(object character, object region, RegionPhase phase, FogSettings settings)
		{
			if (!ReferenceEquals(character, owner))
			{
				entries.Clear();
				owner = character;
			}
			if (region == null || settings == null)
			{
				return settings;
			}
			switch (phase)
			{
				case RegionPhase.Enter:
					{
						int index = IndexOf(region);
						if (index >= 0)
						{
							entries.RemoveAt(index);
						}
						entries.Add(new KeyValuePair<object, FogSettings>(region, settings));
						return settings;
					}
				case RegionPhase.Exit:
					{
						int index = IndexOf(region);
						bool wasTop = index < 0 || index == entries.Count - 1;
						if (index >= 0)
						{
							entries.RemoveAt(index);
						}
						if (entries.Count == 0)
						{
							// Inside no other fog region: the leaving action's own fog, as before.
							return settings;
						}
						// Still inside another: its fog, if this one's was the one shown; otherwise nothing changes.
						return wasTop ? entries[entries.Count - 1].Value : null;
					}
				default:
					// Not an enter or a leave (a stay, or a caller that does not say): the action's fog, as before.
					return settings;
			}
		}

		/// <summary>
		/// <paramref name="region"/> went away: the fog to show now if its fog was the one shown (the region below it, or
		/// <see cref="NoRegionFog"/>), otherwise null.
		/// </summary>
		public FogSettings Forget(object region)
		{
			int index = region == null ? -1 : IndexOf(region);
			if (index < 0)
			{
				return null;
			}
			bool wasTop = index == entries.Count - 1;
			entries.RemoveAt(index);
			if (!wasTop)
			{
				return null;
			}
			return entries.Count > 0 ? entries[entries.Count - 1].Value : NoRegionFog;
		}

		private int IndexOf(object region)
		{
			for (int i = 0; i < entries.Count; i++)
			{
				if (ReferenceEquals(entries[i].Key, region))
				{
					return i;
				}
			}
			return -1;
		}
	}
}
