using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a player may choose about a character's body and face. The numbers are places in
	/// <see cref="CharacterFeatures"/>, which is stored: never move one.
	/// </summary>
	public enum CharacterFeature
	{
		/// <summary>Short to tall, within the race's range (<see cref="RaceTemplate.HeightRange"/>).</summary>
		Height = 0,
		/// <summary>Thin to heavy.</summary>
		Weight = 1,
		/// <summary>None to much; never less than none.</summary>
		Muscle = 2,
		/// <summary>Light to dark, along the race's own colours (<see cref="RaceTemplate.SkinTones"/>).</summary>
		Skin = 3,
		NoseLength = 4,
		NoseWidth = 5,
		NoseBridge = 6,
		Jaw = 7,
		Chin = 8,
		Cheekbones = 9,
		Cheeks = 10,
		Brow = 11,
		Lips = 12,
		Ears = 13,
		FaceLength = 14,
	}

	/// <summary>
	/// A character's body and face as its player chose them: one step from -100 to 100 for each
	/// <see cref="CharacterFeature"/>, 0 being the race's body as it is modelled. Chosen at creation: it is how the character is
	/// drawn (<see cref="CharacterModel.Shape"/>) and how much room it takes (<see cref="CharacterBuild"/>).
	/// </summary>
	/// <remarks>Kept in two whole numbers, a byte for each feature, because that is how it is sent and stored.</remarks>
	[Serializable]
	[NetworkType]
	public struct CharacterFeatures : IEquatable<CharacterFeatures>
	{
		/// <summary>How many features there are.</summary>
		public const int Count = 15;

		/// <summary>The furthest a feature goes either way.</summary>
		public const int Most = 100;

		/// <summary>Features 0 to 7, the first in the lowest byte.</summary>
		public long Low;

		/// <summary>Features 8 and up.</summary>
		public long High;

		public CharacterFeatures(long low, long high)
		{
			Low = low;
			High = high;
		}

		/// <summary>One feature's step.</summary>
		public int this[CharacterFeature feature]
		{
			readonly get => At((int)feature);
			set
			{
				int at = (int)feature;
				int shift = (at & 7) * 8;
				long bits = (long)(byte)(sbyte)Math.Clamp(value, Least(feature), Most) << shift;
				long keep = ~(0xFFL << shift);
				if (at < 8)
				{
					Low = (Low & keep) | bits;
				}
				else
				{
					High = (High & keep) | bits;
				}
			}
		}

		private readonly int At(int at) => (sbyte)(byte)((at < 8 ? Low : High) >> ((at & 7) * 8));

		/// <summary>The least step of <paramref name="feature"/>.</summary>
		public static int Least(CharacterFeature feature) => feature == CharacterFeature.Muscle ? 0 : -Most;

		/// <summary>Whether every step is one the creation screen can ask for, and nothing is written past the last.</summary>
		public readonly bool IsValid
		{
			get
			{
				for (int i = 0; i < 16; i++)
				{
					int step = At(i);
					if (i >= Count ? step != 0 : step < Least((CharacterFeature)i) || step > Most)
					{
						return false;
					}
				}
				return true;
			}
		}

		/// <summary>
		/// Somebody at random: anything is possible, and most features are near the middle, as most people's are.
		/// </summary>
		/// <param name="next">A random number from 0 up to 1, another at each call.</param>
		public static CharacterFeatures Random(Func<double> next)
		{
			var features = new CharacterFeatures();
			for (int i = 0; i < Count; i++)
			{
				var feature = (CharacterFeature)i;
				// Skin runs evenly over the race's colours: no one of them is the usual.
				double step = feature == CharacterFeature.Skin ? next() * 2.0 - 1.0 : next() - next();
				features[feature] = (int)Math.Round((Least(feature) == 0 ? Math.Abs(step) : step) * Most);
			}
			return features;
		}

		public readonly bool Equals(CharacterFeatures other) => Low == other.Low && High == other.High;

		public override readonly bool Equals(object other) => other is CharacterFeatures features && Equals(features);

		public override readonly int GetHashCode() => HashCode.Combine(Low, High);
	}
}
