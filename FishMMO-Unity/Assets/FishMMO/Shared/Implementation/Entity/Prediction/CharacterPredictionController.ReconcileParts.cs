using System;
using System.Threading;

namespace FishMMO.Shared
{
	/// <summary>How the reconcile's parts are gathered (<see cref="CharacterPredictionController.ReconcileParts"/>).</summary>
	public enum KeptReconcileParts
	{
		/// <summary>Every controller writes its part on every build.</summary>
		Off = 0,
		/// <summary>A controller that keeps its part (<see cref="IKeptReconcilePart"/>) is asked again only after it noted a change.</summary>
		On = 1,
		/// <summary>As <see cref="Off"/>, also building the reconcile as <see cref="On"/> would and counting every one that differs.</summary>
		Check = 2,
	}

	/// <summary>When the character asks for its reconcile's one-shot reports (<see cref="CharacterPredictionController.ReconcileReports"/>).</summary>
	public enum ReconcileReportAsking
	{
		/// <summary>On every server tick.</summary>
		EveryTick = 0,
		/// <summary>Only while one may be waiting: from the moment one is made until the report source says none rides.</summary>
		WhileOneMayRide = 1,
		/// <summary>As <see cref="EveryTick"/>, counting the asks <see cref="WhileOneMayRide"/> would have left out that found a report.</summary>
		Check = 2,
	}

	/// <summary>
	/// The reconcile built from what the character already holds: the parts of controllers that did not change since the
	/// last build are kept instead of asked for, and the one-shot reports are asked for only while one may ride.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Building a reconcile asked each of the character's controllers for its part through an interface call, every flush
	/// tick, for every player; and asked the report source on every tick to learn, nearly always, that nothing rides. Most of
	/// those parts (buffs, weather exposure, equipment, region volumes) change only now and then, and each controller already
	/// knew when (its snapshot's dirty flag): now it says so here, and the call is made only then.
	/// </para>
	/// <para>
	/// <b>The bytes do not change.</b> A kept part is the value the controller wrote last, its very arrays, which it would
	/// write again: it notes every change that could make it write something else (<see cref="IKeptReconcilePart"/>). Every
	/// other part is asked for as before, in the same order, so the struct handed to the writer is the one the full build
	/// makes. <see cref="KeptReconcileParts.Check"/> builds both and counts any difference.
	/// </para>
	/// </remarks>
	public partial class CharacterPredictionController : IReconcilePartSink
	{
		/// <summary>How the reconcile's parts are gathered; <see cref="KeptReconcileParts.Off"/> (every part every build) by default.</summary>
		public static KeptReconcileParts ReconcileParts = KeptReconcileParts.Off;

		/// <summary>Parts kept rather than asked for (<see cref="KeptReconcileParts.On"/>).</summary>
		public static long ReconcilePartsKept;

		/// <summary>With <see cref="KeptReconcileParts.Check"/>: reconciles built both ways, and those that differed. The second must stay 0.</summary>
		public static long ReconcilePartsChecked;
		/// <inheritdoc cref="ReconcilePartsChecked"/>
		public static long ReconcilePartsDisagreed;

		/// <summary>The reconcile as last built with kept parts: what a kept part is taken from.</summary>
		private CharacterReconcileData keptReconcile;

		/// <summary>True when <see cref="keptReconcile"/> holds a build of this life and the controllers are bound.</summary>
		private bool keptReconcileValid;

		/// <summary>Per controller (same order as <see cref="controllers"/>): true when it keeps its part.</summary>
		private bool[] keptPart = Array.Empty<bool>();

		/// <summary>Per controller: a change was noted since its part was last written. Bools, so writers on any thread never lose one.</summary>
		private bool[] keptPartChanged = Array.Empty<bool>();

		/// <inheritdoc/>
		void IReconcilePartSink.NoteReconcilePartChanged(int part)
		{
			bool[] changed = keptPartChanged;
			if ((uint)part < (uint)changed.Length)
			{
				changed[part] = true;
			}
		}

		/// <summary>
		/// Writes every controller's part of this tick's reconcile into <paramref name="data"/> (which starts empty), in
		/// controller order: by asking each (<see cref="KeptReconcileParts.Off"/>), or keeping the unchanged parts.
		/// </summary>
		private void BuildReconcileParts(ref CharacterReconcileData data)
		{
			KeptReconcileParts mode = ReconcileParts;
			if (mode == KeptReconcileParts.Off)
			{
				keptReconcileValid = false;
				AskEveryPart(ref data);
				return;
			}
			if (!keptReconcileValid)
			{
				// The first build of this life (or since the switch was off): every part asked, then each kept from here.
				BindKeptParts();
				AskEveryPart(ref data);
				keptReconcile = data;
				keptReconcileValid = true;
				return;
			}

			CharacterReconcileData kept = keptReconcile;
			int keptCount = WriteChangedParts(controllers, keptPart, keptPartChanged, ref kept);

			if (mode == KeptReconcileParts.Check)
			{
				// Today's build is the one sent: asking a part again only returns what it just gave (its snapshot is cached).
				AskEveryPart(ref data);
				Interlocked.Increment(ref ReconcilePartsChecked);
				string differs = ReconcileDataCompare.FirstDifference(in kept, in data);
				if (differs != null)
				{
					long n = Interlocked.Increment(ref ReconcilePartsDisagreed);
					if ((n & (n - 1)) == 0)
					{
						// No name: this may run on a worker, where an engine object's name may not be read.
						FishMMO.Logging.Log.Error("CharacterPredictionController",
							$"A reconcile built from kept parts differs from the full build in {differs} ({n} so far).");
					}
				}
				keptReconcile = data;
				return;
			}

			if (keptCount > 0)
			{
				Interlocked.Add(ref ReconcilePartsKept, keptCount);
			}
			data = kept;
			keptReconcile = kept;
		}

		/// <summary>
		/// Over the last build's reconcile <paramref name="kept"/>: every part that is not kept, and every kept part noted as
		/// changed, is written again, in controller order; the rest stay as they were. Returns the parts left as they were.
		/// </summary>
		internal static int WriteChangedParts(IPredictableController[] parts, bool[] keeps, bool[] changed, ref CharacterReconcileData kept)
		{
			int keptCount = 0;
			for (int i = 0; i < parts.Length; i++)
			{
				if (keeps[i])
				{
					if (!changed[i])
					{
						keptCount++;
						continue;
					}
					// Cleared before the part is written: a change noted while it writes is one for the next build.
					changed[i] = false;
				}
				parts[i].OnCreateReconcile(ref kept);
			}
			return keptCount;
		}

		/// <summary>Every controller writes its part, in order: the build as it always was.</summary>
		private void AskEveryPart(ref CharacterReconcileData data)
		{
			IPredictableController[] parts = controllers;
			for (int i = 0; i < parts.Length; i++)
			{
				parts[i].OnCreateReconcile(ref data);
			}
		}

		/// <summary>Binds the controllers that keep their parts to their places in <see cref="controllers"/>, with nothing noted yet.</summary>
		private void BindKeptParts()
		{
			IPredictableController[] parts = controllers;
			if (keptPart.Length != parts.Length)
			{
				keptPart = parts.Length == 0 ? Array.Empty<bool>() : new bool[parts.Length];
				keptPartChanged = parts.Length == 0 ? Array.Empty<bool>() : new bool[parts.Length];
			}
			for (int i = 0; i < parts.Length; i++)
			{
				keptPartChanged[i] = false;
				if (parts[i] is IKeptReconcilePart keeper)
				{
					keeper.BindReconcilePart(this, i);
					keptPart[i] = true;
				}
				else
				{
					keptPart[i] = false;
				}
			}
		}

		/// <summary>The kept reconcile belongs to one life of the object, and one owner: the next build asks every part again.</summary>
		private void ForgetKeptReconcile()
		{
			keptReconcileValid = false;
			keptReconcile = default;
			// A report made before is the next life's to ask about, if any controller still holds one.
			reconcileReportMayRide = true;
		}

		/// <summary>When the one-shot reports are asked for; <see cref="ReconcileReportAsking.EveryTick"/> by default.</summary>
		public static ReconcileReportAsking ReconcileReports = ReconcileReportAsking.EveryTick;

		/// <summary>
		/// With <see cref="ReconcileReportAsking.Check"/>: the asks <see cref="ReconcileReportAsking.WhileOneMayRide"/> would have
		/// left out, and those of them that found a report. The second must stay 0.
		/// </summary>
		public static long ReconcileReportsChecked;
		/// <inheritdoc cref="ReconcileReportsChecked"/>
		public static long ReconcileReportsMissed;

		/// <summary>
		/// False only while the report source has said that no report waits or rides (<see cref="SettleReconcileReports"/>) and
		/// none was made since (<see cref="NoteReconcileReport"/>). True to begin with: a source that never says so is always asked.
		/// </summary>
		private bool reconcileReportMayRide = true;

		/// <summary>The report source made a one-shot report (a denial, a spawn that made nothing). Any thread of the character's own work.</summary>
		public void NoteReconcileReport()
		{
			reconcileReportMayRide = true;
		}

		/// <summary>
		/// The report source has just advanced its reports for a tick (<see cref="IReconcileReportSource.AdvanceReconcileReports"/>,
		/// not a repeat within the tick): whether any still waits or rides.
		/// </summary>
		public void SettleReconcileReports(bool pending)
		{
			reconcileReportMayRide = pending;
		}

		/// <summary>
		/// The flags the reconcile's one-shot reports are read from (<see cref="ShouldSendReconcile"/> reads only Denied and
		/// NoSpawn): asked of the report source, or 0 while none can ride (<see cref="ReconcileReports"/>).
		/// </summary>
		/// <remarks>
		/// Not asking changes nothing: with no report waiting or riding, the source's bookkeeping for the tick only records that
		/// it ran, and the flags it answers carry neither bit. A later ask in the same tick (the build's own) answers the same,
		/// since nothing that makes a report runs between them.
		/// </remarks>
		private int ReconcileReportFlags()
		{
			ReconcileReportAsking asking = ReconcileReports;
			if (asking == ReconcileReportAsking.EveryTick || reconcileReportMayRide)
			{
				return AskReconcileReports();
			}
			if (asking == ReconcileReportAsking.WhileOneMayRide)
			{
				return 0;
			}
			int flags = AskReconcileReports();
			Interlocked.Increment(ref ReconcileReportsChecked);
			if (flags.IsFlagged(AbilityActivationFlags.Denied) || flags.IsFlagged(AbilityActivationFlags.NoSpawn))
			{
				Interlocked.Increment(ref ReconcileReportsMissed);
			}
			return flags;
		}
	}
}
