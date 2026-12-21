using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// One exposure state's level, as it rides the reconcile: an entry of
	/// <see cref="WeatherExposureControllerComponent.Exposure"/>, checked through
	/// <see cref="WeatherExposureControllerComponent.ExposureChecksum"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The level is quantised to sixteen bits rather than sent as a float. Two reasons, and the
	/// second is the important one. It is smaller on the wire; and because
	/// <see cref="Quantise"/> is applied on BOTH sides — the server quantises what it sends, the
	/// owner quantises what it restores — the two hold bit-identical levels immediately after every
	/// reconcile, instead of differing by the rounding and re-diverging from there. A state at
	/// 1/65535 resolution is far finer than any buff threshold cares about. Both fields are whole
	/// numbers, so the list member carries them exactly and the checksum agrees on both peers.
	/// </para>
	/// <para>
	/// Producers MUST emit entries sorted by <see cref="TemplateID"/> ascending: the list member is
	/// written entry by entry over what it holds (<see cref="ReconcileArrayReuse.Write{T}"/>), so an
	/// unstable order would send every entry on every change.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct ExposureReconcileEntry : IEquatable<ExposureReconcileEntry>
	{
		/// <summary>The <see cref="FishMMO.Shared.Weather.WeatherExposureTemplate"/>'s cached ID.</summary>
		public int TemplateID;

		/// <summary>The level, 0..65535 for 0..1. See the remarks on quantisation.</summary>
		public ushort Level;

		/// <summary>0..1 to the wire's sixteen bits.</summary>
		public static ushort Quantise(float level)
		{
			if (level <= 0f) return 0;
			if (level >= 1f) return ushort.MaxValue;
			return (ushort)(level * ushort.MaxValue + 0.5f);
		}

		/// <summary>The wire's sixteen bits back to 0..1.</summary>
		public static float Dequantise(ushort level) => level / (float)ushort.MaxValue;

		public bool Equals(ExposureReconcileEntry other)
		{
			return TemplateID == other.TemplateID && Level == other.Level;
		}

		public override bool Equals(object obj) => obj is ExposureReconcileEntry other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				return (TemplateID * 397) ^ Level;
			}
		}

		/// <summary>
		/// The checksum of an exposure array, the same on every peer (<see cref="ReconcileArrayReuse.Mix(uint, int)"/>):
		/// <see cref="ReconcileArrayReuse.EmptyChecksum"/> for none, else the count and every entry's fields in order.
		/// </summary>
		/// <param name="entries">The array, sorted by <see cref="TemplateID"/>; null is empty.</param>
		public static uint Checksum(ExposureReconcileEntry[] entries)
		{
			int count = entries != null ? entries.Length : 0;
			if (count == 0)
			{
				return ReconcileArrayReuse.EmptyChecksum;
			}
			uint checksum = ReconcileArrayReuse.Mix(ReconcileArrayReuse.ChecksumBasis, count);
			for (int i = 0; i < count; i++)
			{
				checksum = ReconcileArrayReuse.Mix(checksum, entries[i].TemplateID);
				checksum = ReconcileArrayReuse.Mix(checksum, (int)entries[i].Level);
			}
			return checksum;
		}

	}
}
