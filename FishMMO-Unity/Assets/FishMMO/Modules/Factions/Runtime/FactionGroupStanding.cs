namespace FishMMO.Shared
{
	/// <summary>
	/// How a character's kills have moved their name with one group of factions (<see cref="FactionKinTemplate"/>): added to
	/// their standing with every faction in it. A kill moves groups and never single factions, so it costs a couple of dozen
	/// numbers at most however many factions there are.
	/// </summary>
	/// <remarks>
	/// Kills made in a fight are held in <see cref="Pending"/> and join <see cref="Value"/> when it ends
	/// (<c>FactionController.SettleKills</c>): nobody changes sides in the middle of one, and a fight is sent once however
	/// many it killed. What is saved is <see cref="Settled"/>, so a save taken mid-fight, or a crash after it, loses nothing.
	/// </remarks>
	public sealed class FactionGroupStanding
	{
		/// <summary>
		/// The furthest a group's number goes either way: enough to carry any derived standing
		/// (<see cref="FactionRelations.BaselineLimit"/>) to the opposite end of the scale.
		/// </summary>
		public const int Limit = FactionTemplate.Maximum + FactionRelations.BaselineLimit;

		/// <summary>
		/// What one step of the coarse number observers are given is worth. They are told again only when the step changes.
		/// </summary>
		public const int StepSize = FactionTemplate.NeutralBand;

		/// <summary>The group.</summary>
		public readonly FactionKinTemplate Group;

		/// <summary>Added to the standing with every faction of the group.</summary>
		public int Value;

		/// <summary>Moved by kills in the fight under way; not in effect yet.</summary>
		public int Pending;

		/// <summary>Persistence version; see <see cref="Faction.Version"/>.</summary>
		public long Version;

		/// <summary>Whether <see cref="Settled"/> has changed since the database last confirmed it.</summary>
		public bool PersistenceDirty { get; private set; }

		public FactionGroupStanding(FactionKinTemplate group)
		{
			Group = group;
		}

		/// <summary>The number once the fight's kills have joined it: what is saved.</summary>
		public int Settled => (Value + Pending).Clamp(-Limit, Limit);

		/// <summary>The coarse number observers hold; see <see cref="StepOf"/>.</summary>
		public int Step => StepOf(Value);

		/// <summary>A value in whole steps of <see cref="StepSize"/>, to the nearest.</summary>
		public static int StepOf(int value)
		{
			return value >= 0 ? (value + StepSize / 2) / StepSize : -((-value + StepSize / 2) / StepSize);
		}

		/// <summary>Records a mutation: dirty, and a new version so a stale confirmation cannot clear it.</summary>
		public void MarkChanged()
		{
			PersistenceDirty = true;
			++Version;
		}

		/// <summary>Clears the dirty mark if nothing has changed since the confirmed snapshot was taken.</summary>
		public void MarkPersisted(long persistedVersion)
		{
			if (Version == persistedVersion)
			{
				PersistenceDirty = false;
			}
		}
	}
}
