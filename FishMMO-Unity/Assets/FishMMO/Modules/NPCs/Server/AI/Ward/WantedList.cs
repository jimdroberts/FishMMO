using System.Collections.Generic;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>One character a ward's watch is after.</summary>
	public struct WantedRecord
	{
		/// <summary>The character's id, kept apart from the reference: a pooled body can come back as somebody else.</summary>
		public long Id;

		/// <summary>The character (null in tests that only keep the books).</summary>
		public ICharacter Offender;

		/// <summary>When (watch clock, seconds) it last offended; it stays wanted for <see cref="TownWatchRules.WantedSeconds"/> after.</summary>
		public double LastOffence;

		/// <summary>Seconds since any guard of the ward last saw it.</summary>
		public float Unseen;

		/// <summary>Where it was last seen (or last offended).</summary>
		public Vector3 LastSeen;
	}

	/// <summary>
	/// A ward's wanted characters: who, since when, and how long unseen. Only the books; the ward decides what they mean.
	/// </summary>
	/// <remarks>
	/// A short list scanned by id. A town is after a handful of characters at a time (an army is a few dozen), and a scan
	/// over a few structs is cheaper than a dictionary's bookkeeping, allocates nothing, and keeps the order stable.
	/// </remarks>
	public sealed class WantedList
	{
		private readonly List<WantedRecord> records = new List<WantedRecord>(4);

		/// <summary>How many are wanted.</summary>
		public int Count => records.Count;

		/// <summary>The record at <paramref name="index"/>.</summary>
		public WantedRecord this[int index] => records[index];

		/// <summary>The index of <paramref name="id"/>'s record, or -1.</summary>
		public int IndexOf(long id)
		{
			for (int i = 0; i < records.Count; i++)
			{
				if (records[i].Id == id)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>
		/// Records a sighting or an offence. A newcomer is wanted from now whichever it is (a guard only reports an outsider
		/// it is about to fight). For one already on the list an offence restarts its wanted time; a sighting does not — the
		/// five minutes run from the last offence — but both mark it seen.
		/// </summary>
		/// <param name="id">The character's id.</param>
		/// <param name="offender">The character.</param>
		/// <param name="now">The watch clock.</param>
		/// <param name="offence">True for an offence, false for a sighting.</param>
		/// <param name="at">Where it is.</param>
		/// <param name="added">True when it was not on the list before.</param>
		/// <returns>Its index.</returns>
		public int Note(long id, ICharacter offender, double now, bool offence, Vector3 at, out bool added)
		{
			int index = IndexOf(id);
			if (index < 0)
			{
				records.Add(new WantedRecord { Id = id, Offender = offender, LastOffence = now, Unseen = 0f, LastSeen = at });
				added = true;
				return records.Count - 1;
			}
			added = false;
			WantedRecord record = records[index];
			if (offence)
			{
				record.LastOffence = now;
			}
			if (offender != null)
			{
				record.Offender = offender;
			}
			record.Unseen = 0f;
			record.LastSeen = at;
			records[index] = record;
			return index;
		}

		/// <summary>Records one look by the watch: seen resets the unseen time, unseen adds <paramref name="elapsed"/> to it.</summary>
		public void Observe(int index, bool seen, float elapsed, Vector3 at)
		{
			WantedRecord record = records[index];
			record.Unseen = TownWatchRules.AdvanceUnseen(record.Unseen, seen, elapsed);
			if (seen)
			{
				record.LastSeen = at;
			}
			records[index] = record;
		}

		/// <summary>Whether the record at <paramref name="index"/> is done: its time is up, or it has gone unseen long enough.</summary>
		public bool IsDone(int index, double now)
		{
			WantedRecord record = records[index];
			return TownWatchRules.WantedExpired(now, record.LastOffence) || TownWatchRules.ForgottenWhenUnseen(record.Unseen);
		}

		/// <summary>Removes the record at <paramref name="index"/>; the last record takes its place.</summary>
		public void RemoveAt(int index)
		{
			int last = records.Count - 1;
			if (index != last)
			{
				records[index] = records[last];
			}
			records.RemoveAt(last);
		}

		/// <summary>Forgets everyone.</summary>
		public void Clear()
		{
			records.Clear();
		}
	}
}
