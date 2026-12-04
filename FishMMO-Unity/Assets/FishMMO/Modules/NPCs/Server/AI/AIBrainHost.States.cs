using System;
using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Logging;
using FishMMO.Server.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The brain host's half of states as data: the tier walk, the think phases as systems over the brain tables, and
	/// the flush that moves a row to the table of its new state.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One network tick.</b> The walk goes over every tier's tables block by block: each row's body steps (unless it
	/// rests with its agent parked) and its think is marked due or not (<see cref="BrainThink"/>, from
	/// <see cref="BrainSchedule"/>). Then the think runs as systems, one phase at a time over every due row of the tiers
	/// that phase runs at (<see cref="AIThinkPipeline"/>): the prelude, separation, sweep, leash, ward pursuit, shelter,
	/// behaviour tree, boss, the state update (kind by kind, over each kind's own tables), aggression. A brain's phases
	/// run in its pipeline's order, as they always did; what changed is that one phase runs for every brain before the
	/// next, instead of one brain running every phase before the next brain.
	/// </para>
	/// <para>
	/// <b>Transitions.</b> A state change is applied at once by the brain (its asset, its <see cref="BrainState"/>, Exit
	/// and Enter), and the row's move to its new kind's table is owed here (<see cref="NoteStateChanged"/>). The host makes
	/// the owed moves at its flush points: before the walk, after the prelude, after each phase and after the tick. No
	/// table changes shape inside a phase, so a phase's loop and every reference into a row stay valid while it runs.
	/// </para>
	/// </remarks>
	public sealed partial class AIBrainHost
	{
		/// <summary>Brain indices whose row owes a move to the table of its state.</summary>
		private readonly List<int> stateMoves = new List<int>(64);

		/// <summary>Moves the pool refused (no free block): the row stayed in its old state's table, still correct by its data.</summary>
		private int refusedStateMoves;

		/// <summary>True when the refusal was logged, once per host.</summary>
		private bool refusedMoveLogged;

		/// <summary>Moves made to a state's table, for tests and diagnostics.</summary>
		internal int StateMovesMade { get; private set; }

		/// <summary>The row of the brain at <paramref name="index"/>, while it has one.</summary>
		/// <param name="index">The brain's index.</param>
		/// <param name="table">Its table.</param>
		/// <param name="row">Its row.</param>
		/// <returns>True when the brain has a live row.</returns>
		internal bool TryGetRow(int index, out Table table, out int row)
		{
			if (lod == null || (uint)index >= (uint)entityByIndex.Length)
			{
				table = null;
				row = -1;
				return false;
			}
			return tables.TryGetLocation(entityByIndex[index], out table, out row);
		}

		/// <summary>
		/// A brain's state changed: its row owes a move to the table of its new kind, made at the next flush point. Called
		/// by <see cref="AIController.ChangeState"/>; a brain with no row has nothing to move.
		/// </summary>
		/// <param name="brain">The brain.</param>
		internal void NoteStateChanged(AIController brain)
		{
			if (lod == null || brain == null)
			{
				return;
			}
			int index = brain.BrainIndex;
			if (!TryGetRow(index, out Table table, out int row) || !ReferenceEquals(brainsByIndex[index], brain))
			{
				return;
			}
			ref BrainState state = ref table.Cell<BrainState>(row);
			if (state.MovePending != 0)
			{
				return;
			}
			state.MovePending = 1;
			stateMoves.Add(index);
		}

		/// <summary>
		/// Makes every owed move: each row to the table of its tier and its state's kind now. A row whose state changed and
		/// changed back is left where it is. Not while the Core world ticks (its tables must not change shape); the moves
		/// wait for the next flush.
		/// </summary>
		internal void FlushStateMoves()
		{
			if (lod == null || stateMoves.Count == 0 || world.IsTicking)
			{
				return;
			}
			BrainTableSet set = lod.Tables;
			for (int i = 0; i < stateMoves.Count; i++)
			{
				int index = stateMoves[i];
				if (!TryGetRow(index, out Table table, out int row))
				{
					continue;
				}
				ref BrainState state = ref table.Cell<BrainState>(row);
				state.MovePending = 0;
				AIStateKind kind = state.Kind;
				int tier = set.TierOf(table);
				if (tier < 0 || !AIStateTransitions.NeedsMove((AIStateKind)set.KindOf(table), kind))
				{
					continue;
				}
				if (tables.Move(entityByIndex[index], set.TableFor((BrainTier)tier, kind)))
				{
					StateMovesMade++;
				}
				else
				{
					NoteRefusedMove();
				}
			}
			stateMoves.Clear();
		}

		/// <summary>
		/// Counts a move the pool could not take a block for. The row stays in the table it was in: every system reads the
		/// state from <see cref="BrainState"/>, so the brain behaves the same, only its kind's loop reaches it from the old
		/// table. Logged once.
		/// </summary>
		private void NoteRefusedMove()
		{
			refusedStateMoves++;
			if (!refusedMoveLogged)
			{
				refusedMoveLogged = true;
				Log.Warning("AIBrainHost", $"The brain block pool is full ({lod.Tables.Pool}); a row stays in its old state's table until a block frees up.");
			}
		}

		/// <summary>
		/// One network tick of every brain with a row: the walk (bodies, and which rows think), then the think as phase
		/// systems. Rows are not made, moved or destroyed until it ends, except at the flush points between phases.
		/// </summary>
		private void WalkTiers()
		{
			deferRows = true;
			timings.AgentsParked = 0;
			try
			{
				int due = 0;
				for (int t = 0; t < BrainTables.TierCount; t++)
				{
					due += WalkTier((BrainTier)t);
				}
				if (due > 0)
				{
					RunThinkPhases();
				}
			}
			finally
			{
				deferRows = false;
				AfterDeferral();
				FlushStateMoves();
			}
		}

		/// <summary>
		/// Steps the body of every row of <paramref name="tier"/> that needs it, and marks which rows think this tick.
		/// </summary>
		/// <returns>Rows due to think.</returns>
		private int WalkTier(BrainTier tier)
		{
			Table[] tierTables = lod.Tables.TierTables(tier);
			float viewSqr = lod.Settings.ViewDistanceSqr;
			bool sample = AIBrainHostTimings.IsSampleTick(tickCount);
			int due = 0;
			for (int k = 0; k < tierTables.Length; k++)
			{
				Table table = tierTables[k];
				for (int b = 0; b < table.BlockCount; b++)
				{
					ReadOnlySpan<Entity> rows = table.EntitiesIn(b);
					Span<BrainRef> refs = table.Column<BrainRef>(b);
					Span<BrainCadence> cadence = table.Column<BrainCadence>(b);
					Span<BrainLod> measured = table.Column<BrainLod>(b);
					Span<BrainBody> bodies = table.Column<BrainBody>(b);
					Span<BrainThink> thinks = table.Column<BrainThink>(b);
					for (int i = 0; i < rows.Length; i++)
					{
						if (bodies[i].AgentParked != 0)
						{
							timings.AgentsParked++;
						}
						BrainSchedule.Step step = BrainSchedule.Plan(tier, tickCount, cadence[i], measured[i], bodies[i], viewSqr);
						thinks[i] = new BrainThink
						{
							Due = step.Think ? (byte)1 : (byte)0,
							Dt = step.Think ? tickDelta * Math.Max(1, step.Period) : 0f,
						};
						if (!step.Body && !step.Think)
						{
							continue;
						}

						AIController brain = BrainAt(refs[i].Index, rows[i]);
						if (ReferenceEquals(brain, null))
						{
							// Untracked earlier in this walk; its row goes once the walk ends.
							thinks[i].Due = 0;
							continue;
						}
						if (brain == null)
						{
							// Destroyed outright (scene unload) without a despawn.
							thinks[i].Due = 0;
							Untrack(brain);
							continue;
						}

						if (step.Think)
						{
							due++;
						}
						if (!step.Body)
						{
							continue;
						}
						try
						{
							long bodyStart = sample ? AIBrainHostTimings.Now : 0L;
							brain.StepBodyOnTick(step.Resting);
							timings.CountBody(sample, sample ? AIBrainHostTimings.Now - bodyStart : 0L);
						}
						catch (Exception ex)
						{
							// One broken brain must not stop every other NPC in the process; its think is skipped this tick.
							thinks[i].Faulted = 1;
							ReportFault(brain, ex);
						}
					}
				}
			}
			return due;
		}

		/// <summary>
		/// The think as systems: the prelude, then each phase of <see cref="AIThinkPipeline.Order"/> over the due rows whose
		/// tier runs it (<see cref="AIThinkPipeline.Runs"/>), flushing owed state moves between them. The state update goes
		/// kind by kind over each kind's tables (<see cref="AIThinkPipeline.StateOrder"/>).
		/// </summary>
		private void RunThinkPhases()
		{
			bool sample = AIBrainHostTimings.IsSampleTick(tickCount);
			long thinkStart = sample ? AIBrainHostTimings.Now : 0L;
			int runs = 0;

			for (int t = 0; t < BrainTables.TierCount; t++)
			{
				if ((BrainTier)t == BrainTier.Dormant)
				{
					continue;
				}
				Table[] tierTables = lod.Tables.TierTables((BrainTier)t);
				for (int k = 0; k < tierTables.Length; k++)
				{
					runs += RunPrelude(tierTables[k]);
				}
			}
			FlushStateMoves();

			AIThinkPhase[] order = AIThinkPipeline.Order;
			for (int p = 0; p < order.Length; p++)
			{
				AIThinkPhase phase = order[p];
				/* Over the awake tiers' tables, each due row gated by the tier its prelude recorded (BrainThink.Tier): the
				 * table's tier for every brain that was running when its row last moved. */
				if (phase == AIThinkPhase.StateUpdate)
				{
					AIStateKind[] kinds = AIThinkPipeline.StateOrder;
					for (int k = 0; k < kinds.Length; k++)
					{
						Table[] kindTables = lod.Tables.KindTables(kinds[k]);
						for (int t = 0; t < kindTables.Length; t++)
						{
							if ((BrainTier)t != BrainTier.Dormant)
							{
								RunPhase(kindTables[t], phase);
							}
						}
					}
				}
				else
				{
					for (int t = 0; t < BrainTables.TierCount; t++)
					{
						if ((BrainTier)t == BrainTier.Dormant)
						{
							continue;
						}
						Table[] tierTables = lod.Tables.TierTables((BrainTier)t);
						for (int k = 0; k < tierTables.Length; k++)
						{
							RunPhase(tierTables[k], phase);
						}
					}
				}
				FlushStateMoves();
			}

			if (faults.Count > 0)
			{
				ReportHealedRuns();
			}

			// Sampled as one figure for all runs: the phases interleave brains, so a brain's own time is no longer one span.
			timings.CountThinks(runs, sample, sample ? AIBrainHostTimings.Now - thinkStart : 0L);
		}

		/// <summary>The prelude for every due row of <paramref name="table"/>.</summary>
		/// <returns>Rows whose think counts as a run.</returns>
		private int RunPrelude(Table table)
		{
			int runs = 0;
			for (int b = 0; b < table.BlockCount; b++)
			{
				ReadOnlySpan<Entity> rows = table.EntitiesIn(b);
				Span<BrainRef> refs = table.Column<BrainRef>(b);
				Span<BrainThink> thinks = table.Column<BrainThink>(b);
				for (int i = 0; i < rows.Length; i++)
				{
					ref BrainThink think = ref thinks[i];
					if (think.Due == 0 || think.Faulted != 0)
					{
						continue;
					}
					AIController brain = BrainAt(refs[i].Index, rows[i]);
					if (brain == null || !brain.IsRunning)
					{
						// Gone, or a corpse or a quarantined brain: no think, as ThinkOnTick refused one.
						think.Done = 1;
						continue;
					}
					try
					{
						switch (brain.BeginThinkOnTick(think.Dt))
						{
							case AIThinkStart.Continue:
								think.Ran = 1;
								think.Tier = (byte)brain.CurrentLodTier;
								runs++;
								break;
							case AIThinkStart.Ended:
								think.Ran = 1;
								think.Done = 1;
								runs++;
								break;
							default:
								think.Done = 1;
								break;
						}
					}
					catch (Exception ex)
					{
						think.Faulted = 1;
						ReportFault(brain, ex);
					}
				}
			}
			return runs;
		}

		/// <summary>One phase for every due row of <paramref name="table"/> whose think is still going.</summary>
		private void RunPhase(Table table, AIThinkPhase phase)
		{
			for (int b = 0; b < table.BlockCount; b++)
			{
				ReadOnlySpan<Entity> rows = table.EntitiesIn(b);
				Span<BrainRef> refs = table.Column<BrainRef>(b);
				Span<BrainThink> thinks = table.Column<BrainThink>(b);
				for (int i = 0; i < rows.Length; i++)
				{
					ref BrainThink think = ref thinks[i];
					if (think.Due == 0 || think.Done != 0 || think.Faulted != 0 || !AIThinkPipeline.Runs(phase, (BrainTier)think.Tier))
					{
						continue;
					}
					AIController brain = BrainAt(refs[i].Index, rows[i]);
					if (brain == null || !brain.IsRunning)
					{
						// Despawned, killed or quarantined by an earlier phase: the rest of its think does not run.
						think.Done = 1;
						continue;
					}
					try
					{
						brain.RunThinkPhase(phase, think.Dt, ref think);
					}
					catch (Exception ex)
					{
						// A throw ends the brain's think this tick, as a throw inside its pipeline always did.
						think.Faulted = 1;
						ReportFault(brain, ex);
					}
				}
			}
		}

		/// <summary>
		/// Tells the fault log of every brain that completed a think this tick: only a completed run proves the brain healthy.
		/// </summary>
		private void ReportHealedRuns()
		{
			Table[] all = lod.Tables.All;
			for (int t = 0; t < all.Length; t++)
			{
				Table table = all[t];
				for (int b = 0; b < table.BlockCount; b++)
				{
					ReadOnlySpan<Entity> rows = table.EntitiesIn(b);
					Span<BrainRef> refs = table.Column<BrainRef>(b);
					Span<BrainThink> thinks = table.Column<BrainThink>(b);
					for (int i = 0; i < rows.Length; i++)
					{
						if (thinks[i].Ran == 0 || thinks[i].Faulted != 0)
						{
							continue;
						}
						AIController brain = BrainAt(refs[i].Index, rows[i]);
						if (!ReferenceEquals(brain, null) && faults.TryGetValue(brain, out RepeatingFaultLog healed))
						{
							healed.ReportSuccess();
						}
					}
				}
			}
		}
	}
}
