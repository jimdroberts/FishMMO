using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A piece of the players' tick that can be worked out copy by copy, between the player-state stage and the controllers
	/// that act (<see cref="PlayerCopyPasses"/>).
	/// </summary>
	public interface IPlayerCopyPass
	{
		/// <summary>Where it runs among the passes: lower first. The same for a pass's whole life.</summary>
		int Order { get; }

		/// <summary>
		/// Main thread, before any copy's work, once on every tick that has held players: read from the engine and the network
		/// what the work needs. False sits this tick out.
		/// </summary>
		bool Begin(List<PlayerCopy> copies);

		/// <summary>
		/// One copy's players, on one thread, possibly a job worker while other copies are worked on others. Under the rules of
		/// <see cref="CopyPass"/>: no engine calls, no network calls, no shared statics written; what needs those is posted to
		/// the copy's outbox.
		/// </summary>
		void StepCopy(PlayerCopy players);
	}

	/// <summary>
	/// The registered per-copy passes over the server's players. Each tick, after the player-state stage has stepped
	/// every held player's state and before the first player's <see cref="IPlayerStepped.ScheduledTickResume"/>, every
	/// copy runs every pass, in order, over its own players.
	/// </summary>
	/// <remarks>
	/// <para>
	/// What a pass finds: each held player has its motor stepped and its pose on its transform, and its controllers ordered
	/// below <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/> have run. <see cref="CharacterPredictionController.IsTickHeld"/>
	/// tells a held player from one whose whole tick already ran (a blank tick, a drained queue), and
	/// <see cref="CharacterPredictionController.HeldInput"/> is the input its remaining controllers are about to run with.
	/// </para>
	/// <para>
	/// What it may not assume: that the state it read still stands when its player resumes. Players resume one after another,
	/// and an earlier one of the same copy may change a later one. A pass that prepares an answer keeps with it what would
	/// show the answer is stale, or prepares only what nobody else can change.
	/// </para>
	/// <para>
	/// Passes run only while the motors are batched (<see cref="MotorStepBatch.Mode"/>): an inline tick has no point at which
	/// every player waits. With none registered the tick does nothing for them.
	/// </para>
	/// </remarks>
	public static class PlayerCopyPasses
	{
		/// <summary>How the copies' work runs: one after another on the main thread unless the server says otherwise.</summary>
		public static CopyPassMode Mode = CopyPassMode.Main;

		/// <summary>The fewest held-tick players for which <see cref="CopyPassMode.Parallel"/> goes to the workers at all.</summary>
		public static int ParallelMinimum = 32;

		private static readonly List<IPlayerCopyPass> passes = new List<IPlayerCopyPass>();
		/// <summary>The passes of the tick under way, read by the copies' work.</summary>
		private static readonly List<IPlayerCopyPass> running = new List<IPlayerCopyPass>();
		/// <summary>The copies of the tick under way, the one with most players first.</summary>
		private static readonly List<SceneCopy> largestFirst = new List<SceneCopy>(16);
		private static readonly Action<SceneCopy> stepCopy = StepCopy;

		/// <summary>This copy's players for the pass under way: set on the main thread, read by the thread working the copy.</summary>
		private sealed class Players
		{
			public PlayerCopy Value;
		}

		/// <summary>Passes registered.</summary>
		public static int Count => passes.Count;

		/// <summary>Adds a pass (main thread, not during a tick's passes); nothing when it is already in.</summary>
		public static void Register(IPlayerCopyPass pass)
		{
			if (pass == null)
			{
				throw new ArgumentNullException(nameof(pass));
			}
			if (passes.Contains(pass))
			{
				return;
			}
			int at = passes.Count;
			while (at > 0 && passes[at - 1].Order > pass.Order)
			{
				--at;
			}
			passes.Insert(at, pass);
		}

		/// <summary>Whether <paramref name="pass"/> is registered.</summary>
		public static bool IsRegistered(IPlayerCopyPass pass) => passes.Contains(pass);

		/// <summary>Takes a pass out (main thread, not during a tick's passes).</summary>
		public static void Unregister(IPlayerCopyPass pass) => passes.Remove(pass);

		/// <summary>Takes every pass out (tests; a play session that starts without a domain reload).</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		internal static void Clear()
		{
			passes.Clear();
			running.Clear();
			largestFirst.Clear();
			Mode = CopyPassMode.Main;
		}

		/// <summary>Runs every pass over every copy's players (main thread); returns when all is done and the outboxes are empty.</summary>
		internal static void Run(PlayerCopyGroups groups)
		{
			List<PlayerCopy> copies = groups.Copies;
			if (copies.Count == 0)
			{
				return;
			}
			for (int i = 0; i < passes.Count; ++i)
			{
				try
				{
					if (passes[i].Begin(copies))
					{
						running.Add(passes[i]);
					}
				}
				catch (Exception ex)
				{
					// It sits the tick out; the others and the players' tick go on.
					Debug.LogException(ex);
				}
			}
			if (running.Count == 0)
			{
				return;
			}
			try
			{
				int players = 0;
				for (int i = 0; i < copies.Count; ++i)
				{
					PlayerCopy group = copies[i];
					if (group.Copy == null)
					{
						// In no loaded scene, so in no copy: nothing to run beside, worked here.
						StepInNoCopy(group);
						continue;
					}
					players += group.Count;
					group.Copy.Part<Players>().Value = group;
					int at = largestFirst.Count;
					while (at > 0 && largestFirst[at - 1].Part<Players>().Value.Count < group.Count)
					{
						--at;
					}
					largestFirst.Insert(at, group.Copy);
				}
				if (largestFirst.Count > 0)
				{
					CopyPass.Run(largestFirst, stepCopy, players >= ParallelMinimum ? Mode : CopyPassMode.Main);
				}
			}
			finally
			{
				for (int i = 0; i < largestFirst.Count; ++i)
				{
					largestFirst[i].Part<Players>().Value = null;
				}
				largestFirst.Clear();
				running.Clear();
			}
		}

		private static void StepInNoCopy(PlayerCopy group)
		{
			try
			{
				StepPasses(group);
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
		}

		private static void StepCopy(SceneCopy copy) => StepPasses(copy.Part<Players>().Value);

		/// <summary>Every pass over one copy's players; one that throws does not keep the next from running, and is thrown on at the end.</summary>
		private static void StepPasses(PlayerCopy players)
		{
			ExceptionDispatchInfo fault = null;
			for (int i = 0; i < running.Count; ++i)
			{
				try
				{
					running[i].StepCopy(players);
				}
				catch (Exception ex)
				{
					fault ??= ExceptionDispatchInfo.Capture(ex);
				}
			}
			fault?.Throw();
		}
	}
}
