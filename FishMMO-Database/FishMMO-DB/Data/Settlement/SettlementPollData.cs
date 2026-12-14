using System;
using System.Collections.Generic;

namespace FishMMO.Database.Data
{
	/// <summary>
	/// One poll of <c>world_settlements</c>: the rows changed since a watermark, and the database
	/// time the poll was taken at.
	/// </summary>
	/// <remarks>
	/// The time is the database's, read before the rows were, because the rows are stamped by the
	/// database clock and the next poll's window has to be measured on the same clock. A poller that
	/// measured it on its own clock would lose every change stamped inside however far that clock ran
	/// ahead of the database's.
	/// </remarks>
	public struct SettlementPollData
	{
		/// <summary>The rows changed at or after the watermark, restored (Held) rows included.</summary>
		public readonly IReadOnlyList<SettlementData> Settlements;

		/// <summary>
		/// The database clock (UTC) just before the rows were read. Every row stamped at or after
		/// this is certain to be found again by a poll starting from it.
		/// </summary>
		public readonly DateTime AsOfUtc;

		public SettlementPollData(IReadOnlyList<SettlementData> settlements, DateTime asOfUtc)
		{
			Settlements = settlements;
			AsOfUtc = asOfUtc;
		}
	}
}
