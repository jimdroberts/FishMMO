using System;
using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>How the server runs its characters' combat ticks (<see cref="CharacterDamageController.CombatTickRun"/>).</summary>
	public enum CombatTickRun
	{
		/// <summary>One scene copy after another, each report sent as it is made.</summary>
		Direct = 0,
		/// <summary>As a <see cref="CopyPass"/> on the main thread: the copies' sends go out once every copy is done.</summary>
		CopiesOnMain = 1,
		/// <summary>As a <see cref="CopyPass"/> on the job workers, each copy on one thread.</summary>
		CopiesOnWorkers = 2,
	}

	/// <summary>The server's combat ticks: who has one, kept per scene copy.</summary>
	public partial class CharacterDamageController
	{
		/// <summary>
		/// How the combat ticks run. Every choice gives each copy the same ticks in the same order and sends the same messages
		/// in the same order within a copy.
		/// </summary>
		public static CombatTickRun CombatTickRun = CombatTickRun.Direct;

		/// <summary>The list this character is on (<see cref="CombatTickList"/>), or null.</summary>
		private CombatTickList combatTickList;

		/// <summary>Where it stands on <see cref="combatTickList"/>.</summary>
		private int combatTickIndex;

		/// <summary>
		/// One tick of combat work: reports queued events, then runs the combat timer. Returns whether there is still
		/// work for the next tick.
		/// </summary>
		private bool RunCombatTick()
		{
			CombatTick();
			return combatEvents.Count > 0 || combatTimerActive;
		}

		/// <summary>
		/// True when a combat tick on <paramref name="tick"/> would change nothing and stay on the list: nothing to report, and
		/// a combat window that has neither run out nor seen the clock go back (<see cref="EvaluateCombatTimer"/> answers
		/// <see cref="CombatTimerStep.Continue"/>).
		/// </summary>
		/// <remarks>
		/// Nearly every fighter, nearly every tick. Finding it out by running the tick walked the character, its network object
		/// and its manager for the clock, once per fighter; the walk reads the clock once.
		/// </remarks>
		internal static bool IsIdleCombatTick(int queuedEvents, bool timerActive, uint tick, uint lastCombatTick, uint combatDurationTicks)
		{
			return queuedEvents < 1 && timerActive && tick >= lastCombatTick && tick - lastCombatTick < combatDurationTicks;
		}

		/// <summary>
		/// One scene copy's characters with combat work to do on a tick: events to report or a combat timer running.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Every character used to hold its own tick subscription for this, on both peers, and nearly all of them found
		/// nothing to do on nearly every tick: with two world scenes loaded and empty, the empty flush was the scene
		/// server's single largest cost. A character joins when an event is queued or it enters combat, and leaves on the
		/// first tick it has neither. Server only: a client never queues an event or starts the timer.
		/// </para>
		/// <para>
		/// Members run in the order they joined: one that leaves leaves a gap, closed before the next tick without moving
		/// anyone past anyone else. One list per copy, so a fight in one copy touches nothing another copy's does, and each can
		/// be run by its own thread. <see cref="CombatTickDriver"/> runs them.
		/// </para>
		/// </remarks>
		private sealed class CombatTickList
		{
			/// <summary>In the order they joined; null where one left since the last tick began.</summary>
			private readonly List<CharacterDamageController> members = new List<CharacterDamageController>();
			private bool gaps;

			/// <summary>The copy these characters joined in; null for those in no loaded scene.</summary>
			public readonly SceneCopy Copy;

			public CombatTickList(SceneCopy copy)
			{
				Copy = copy;
			}

			/// <summary>Where this list runs among the others: the order the copies were made in.</summary>
			public int Order => Copy == null ? -1 : Copy.Number;

			/// <summary>True when nobody is on it (a gap not yet closed counts as somebody).</summary>
			public bool IsEmpty => members.Count == 0;

			/// <summary>Adds <paramref name="controller"/> to its copy's list if it is not on one.</summary>
			public static void Join(CharacterDamageController controller)
			{
				if (controller.combatTickList != null || !controller.IsServerStarted)
				{
					return;
				}
				NetworkLoopManager networkLoopManager = controller.NetworkLoopManager;
				if (networkLoopManager is null)
				{
					return;
				}
				CombatTickList list = CombatTickDriver.ListFor(networkLoopManager, controller);
				controller.combatTickList = list;
				controller.combatTickIndex = list.members.Count;
				list.members.Add(controller);
			}

			/// <summary>Takes <paramref name="controller"/> off its list, if it is on one.</summary>
			public static void Leave(CharacterDamageController controller)
			{
				CombatTickList list = controller.combatTickList;
				if (list == null)
				{
					return;
				}
				controller.combatTickList = null;
				list.members[controller.combatTickIndex] = null;
				list.gaps = true;
			}

			private void CloseGaps()
			{
				if (!gaps)
				{
					return;
				}
				gaps = false;
				int to = 0;
				for (int from = 0; from < members.Count; from++)
				{
					CharacterDamageController member = members[from];
					if (member is null)
					{
						continue;
					}
					members[to] = member;
					member.combatTickIndex = to++;
				}
				members.RemoveRange(to, members.Count - to);
			}

			/// <summary>Runs the members' combat ticks. <paramref name="tick"/> is the server's tick, the same for all of them.</summary>
			public void Tick(uint tick)
			{
				CloseGaps();
				for (int i = 0; i < members.Count; i++)
				{
					CharacterDamageController member = members[i];
					if (member is null ||
						IsIdleCombatTick(member.combatEvents.Count, member.combatTimerActive, tick, member.lastCombatTick, member.combatDurationTicks))
					{
						continue;
					}
					bool stay;
					try
					{
						stay = member.RunCombatTick();
					}
					catch (Exception ex)
					{
						// One character's failure stays its own, as the per-character subscriptions kept it.
						CopyOutbox.Post(LogFailure, new Failure { Member = member, Exception = ex });
						stay = false;
					}
					// One that left during its own tick, and perhaps joined again further on, has nothing here to take off.
					if (!stay && ReferenceEquals(members[i], member))
					{
						Leave(member);
					}
				}
			}

			private struct Failure
			{
				public CharacterDamageController Member;
				public Exception Exception;
			}

			/// <summary>On the main thread: an object's name is the engine's to give.</summary>
			private static readonly Action<Failure> LogFailure = failure =>
				Log.Error("CharacterDamageController", $"{(failure.Member != null ? failure.Member.name : "<destroyed>")}: combat tick failed.", failure.Exception);
		}

		/// <summary>Runs every copy's <see cref="CombatTickList"/> from one server tick subscription.</summary>
		/// <remarks>
		/// Subscribed once, when the server's first character joins a list, so its place among the tick's subscribers does not
		/// depend on how many copies are loaded or when each one's first fight starts. The tick is the network loop's
		/// <see cref="NetworkLoopSteps.EarlyFixedUpdate"/> step, the server's tick work.
		/// </remarks>
		private sealed class CombatTickDriver : INetworkLoopStepCallback
		{
			/// <summary>One per server: nearly always one. Guarded by itself, as are the drivers' own lists.</summary>
			private static readonly List<CombatTickDriver> drivers = new List<CombatTickDriver>();

			private readonly NetworkLoopManager networkLoopManager;

			/// <summary>In copy order; touched under the lock.</summary>
			private readonly List<CombatTickList> lists = new List<CombatTickList>();

			/// <summary>The lists of the tick under way: one made during it starts on the next.</summary>
			private readonly List<CombatTickList> running = new List<CombatTickList>();

			private readonly List<SceneCopy> passCopies = new List<SceneCopy>();
			private readonly Action<SceneCopy> runCopy;

			private static readonly Action<CombatTickDriver> subscribe = driver => NetworkLanes.Register(driver.networkLoopManager, driver);

			private CombatTickDriver(NetworkLoopManager networkLoopManager)
			{
				this.networkLoopManager = networkLoopManager;
				runCopy = RunCopy;
			}

			/// <inheritdoc />
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

			/// <inheritdoc />
			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Tick();

			/// <summary>
			/// The list a character joins: its copy's, made on the copy's first fight. Joining is rare (a fight starting), so one
			/// lock for all copies costs nothing.
			/// </summary>
			public static CombatTickList ListFor(NetworkLoopManager networkLoopManager, CharacterDamageController controller)
			{
				networkLoopManager = NetworkLanes.Clock(networkLoopManager);
				SceneCopy copy = SceneCopy.Current;
				if (copy == null)
				{
					UnityEngine.SceneManagement.Scene scene = controller.gameObject.scene;
					copy = scene.IsValid() ? SceneCopy.For(scene) : null;
				}
				CombatTickDriver driver = null;
				CombatTickList list = null;
				bool made = false;
				lock (drivers)
				{
					for (int i = 0; i < drivers.Count && driver == null; i++)
					{
						if (ReferenceEquals(drivers[i].networkLoopManager, networkLoopManager))
						{
							driver = drivers[i];
						}
					}
					if (driver == null)
					{
						driver = new CombatTickDriver(networkLoopManager);
						drivers.Add(driver);
						made = true;
					}
					list = driver.Find(copy);
					if (list == null)
					{
						list = new CombatTickList(copy);
						int at = driver.lists.Count;
						while (at > 0 && driver.lists[at - 1].Order > list.Order)
						{
							at--;
						}
						driver.lists.Insert(at, list);
					}
				}
				if (made)
				{
					CopyOutbox.Post(subscribe, driver);
				}
				return list;
			}

			private CombatTickList Find(SceneCopy copy)
			{
				for (int i = 0; i < lists.Count; i++)
				{
					if (ReferenceEquals(lists[i].Copy, copy))
					{
						return lists[i];
					}
				}
				return null;
			}

			/// <summary>One server tick: every list, in copy order.</summary>
			private void Tick()
			{
				uint tick = networkLoopManager.Tick;
				running.Clear();
				lock (drivers)
				{
					for (int i = lists.Count - 1; i >= 0; i--)
					{
						// An unloaded copy's list goes once the last of those that joined there has left.
						if (lists[i].IsEmpty && !IsLoaded(lists[i].Copy))
						{
							lists.RemoveAt(i);
						}
					}
					for (int i = 0; i < lists.Count; i++)
					{
						running.Add(lists[i]);
					}
				}

				CombatTickRun run = CombatTickRun;
				passCopies.Clear();
				for (int i = 0; i < running.Count; i++)
				{
					CombatTickList list = running[i];
					if (list.IsEmpty)
					{
						continue;
					}
					if (run != CombatTickRun.Direct && IsLoaded(list.Copy))
					{
						passCopies.Add(list.Copy);
						continue;
					}
					list.Tick(tick);
				}
				if (passCopies.Count > 0)
				{
					CopyPass.Run(passCopies, runCopy, run == CombatTickRun.CopiesOnWorkers ? CopyPassMode.Parallel : CopyPassMode.Main);
				}
			}

			/// <summary>One copy's list, by the thread working the copy. <see cref="running"/> is not written during a pass.</summary>
			private void RunCopy(SceneCopy copy)
			{
				for (int i = 0; i < running.Count; i++)
				{
					if (ReferenceEquals(running[i].Copy, copy))
					{
						running[i].Tick(networkLoopManager.Tick);
						return;
					}
				}
			}

			private static bool IsLoaded(SceneCopy copy) =>
				copy != null && SceneCopy.TryGet(copy.Handle, out SceneCopy known) && ReferenceEquals(known, copy);
		}
	}
}
