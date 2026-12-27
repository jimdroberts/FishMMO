namespace FishMMO.Abilities
{
	/// <summary>What the server's state after a tick says of the owner's last press (<see cref="AbilityPressOffer.Judge"/>).</summary>
	public enum AbilityPressVerdict : byte
	{
		/// <summary>Nothing: there is no press, or the tick is before it.</summary>
		None = 0,
		/// <summary>The server has not had it yet, and a later input still carries it.</summary>
		Waiting = 1,
		/// <summary>The server has had it, and started or refused it.</summary>
		Taken = 2,
		/// <summary>None of the inputs that carried it was run by the server.</summary>
		Lost = 3,
	}

	/// <summary>
	/// The owner's side of a press: the ability or item it asked for, and the inputs that carry it. A press is put on
	/// <see cref="TicksOffered"/> inputs in a row under one number, and every peer acts on a number once.
	/// </summary>
	/// <remarks>
	/// An input the server does not have when its tick comes is never run, and an owner whose frames are long (a slow machine, a
	/// hitch while something loads) sends its ticks in clumps, most of them too late. A press on one input was then lost as
	/// often as not: the owner began the cast, the server never did, and the correction took it away without a word.
	/// </remarks>
	public struct AbilityPressOffer
	{
		/// <summary>
		/// The inputs in a row that carry a press. Even at a few frames a second the server runs one of any four, so this leaves
		/// room; few enough that a press the server could not hear at all is not acted on long after the key.
		/// </summary>
		public const int TicksOffered = 6;

		/// <summary>The ability's instance id, or the item's template id.</summary>
		public long Id;

		/// <summary><see cref="Id"/> is an item's.</summary>
		public bool IsConsumable;

		/// <summary>The press's number; 0 for no press.</summary>
		public byte Number;

		/// <summary>The first tick that carried it: the one the owner acted on.</summary>
		public uint FirstTick;

		/// <summary>The last tick that has carried it so far.</summary>
		public uint LastTick;

		/// <summary>The inputs still to carry it.</summary>
		public int TicksLeft;

		/// <summary>A press put on the input of <paramref name="tick"/> for the first time.</summary>
		public static AbilityPressOffer Begin(long id, bool isConsumable, byte number, uint tick) => new AbilityPressOffer
		{
			Id = id,
			IsConsumable = isConsumable,
			Number = number,
			FirstTick = tick,
			LastTick = tick,
			TicksLeft = TicksOffered - 1,
		};

		/// <summary>True when the input of <paramref name="tick"/> carries the press again, which this counts.</summary>
		public bool TryRepeat(uint tick)
		{
			if (TicksLeft <= 0)
			{
				return false;
			}
			TicksLeft--;
			LastTick = tick;
			return true;
		}

		/// <summary>No further input carries it (the player cancelled).</summary>
		public void Withdraw() => TicksLeft = 0;

		/// <summary>
		/// What the server's state after <paramref name="tick"/> says of this press, <paramref name="taken"/> being the number of
		/// the last press it acted on.
		/// </summary>
		public readonly AbilityPressVerdict Judge(uint tick, byte taken)
		{
			if (Number == 0 || unchecked((int)(tick - FirstTick)) < 0)
			{
				return AbilityPressVerdict.None;
			}
			if (taken == Number)
			{
				return AbilityPressVerdict.Taken;
			}
			return TicksLeft > 0 || unchecked((int)(LastTick - tick)) > 0 ? AbilityPressVerdict.Waiting : AbilityPressVerdict.Lost;
		}
	}
}
