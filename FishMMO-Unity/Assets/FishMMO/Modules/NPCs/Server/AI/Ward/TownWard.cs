using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// One settlement's watch: its guards in the world, how many members it protects, and who it is after.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The alarm.</b> A harm to any member — townsperson, merchant, guard — by a player (or their pet) or by an outsider
	/// NPC makes the attacker wanted here for <see cref="TownWatchRules.WantedSeconds"/> and sends the nearest free guards
	/// (<see cref="TownWatchRules.ResponderShortfall(int, int)"/>): two at first, one more for each that reaches the
	/// offender, six at most per offender. Each invader is its own alarm, so an army meets the whole watch.
	/// </para>
	/// <para>
	/// <b>Hiding.</b> Once a second the ward looks for each wanted character through its guards' eyes (range, line of
	/// sight, invisibility). One nobody has seen for <see cref="TownWatchRules.ForgetUnseenSeconds"/> is forgotten early,
	/// and a guard still chasing a player it may no longer harm stands down.
	/// </para>
	/// </remarks>
	public sealed class TownWard
	{
		/// <summary>The watch this ward belongs to (its clock).</summary>
		internal readonly TownWatch Watch;

		/// <summary>The scene instance this ward is in (its raw handle).</summary>
		public readonly ulong SceneHandle;

		/// <summary>The ward's id within its scene.</summary>
		public readonly int Id;

		/// <summary>The settlement's name, for logs.</summary>
		public readonly string Name;

		/// <summary>The settlement's centre.</summary>
		public readonly Vector3 Centre;

		/// <summary>The settlement's radius, in metres.</summary>
		public readonly float Radius;

		/// <summary>The guards (and patrols) of this ward that are in the world.</summary>
		internal readonly List<AIController> Guards = new List<AIController>(8);

		/// <summary>Who this ward is after.</summary>
		internal readonly WantedList Wanted = new WantedList();

		/// <summary>Members in the world, guards included.</summary>
		internal int MemberCount { get; private set; }

		/// <summary>True while the watch's pass visits this ward.</summary>
		internal bool OnPass;

		// Scratch for one dispatch. Per ward, so a dispatch that sets off another ward's (a guard of two towns cannot) stays safe.
		private readonly List<Vector3> guardPositions = new List<Vector3>(8);
		private readonly List<bool> guardFree = new List<bool>(8);
		private readonly List<int> chosen = new List<int>(TownWatchRules.MaxResponders);

		/// <summary>
		/// True while this ward is sending guards. A guard that answers raises the alarm itself (it engaged); that nested
		/// raise only marks the offender seen, rather than sending again from inside the first send.
		/// </summary>
		private bool dispatching;

		internal TownWard(TownWatch watch, ulong sceneHandle, int id, string name, Vector3 centre, float radius)
		{
			Watch = watch;
			SceneHandle = sceneHandle;
			Id = id;
			Name = name;
			Centre = centre;
			Radius = radius;
		}

		/// <summary>Guards of this ward in the world.</summary>
		public int GuardCount => Guards.Count;

		/// <summary>Characters this ward is after.</summary>
		public int WantedCount => Wanted.Count;

		/// <summary>Whether this ward is after <paramref name="characterId"/>.</summary>
		public bool IsWanted(long characterId)
		{
			return Wanted.Count > 0 && Wanted.IndexOf(characterId) >= 0;
		}

		internal void Add(AIController brain, bool guard)
		{
			MemberCount++;
			if (guard && !Guards.Contains(brain))
			{
				Guards.Add(brain);
			}
		}

		internal void Remove(AIController brain)
		{
			MemberCount = Mathf.Max(0, MemberCount - 1);
			int index = Guards.IndexOf(brain);
			if (index >= 0)
			{
				int last = Guards.Count - 1;
				Guards[index] = Guards[last];
				Guards.RemoveAt(last);
			}
		}

		/// <summary>
		/// Raises the alarm for <paramref name="offender"/>: wanted from now (an offence restarts its time; a guard's sighting
		/// does not), seen here, and the nearest free guards sent if it has fewer responders than it calls for.
		/// </summary>
		/// <param name="offender">The attacker (a pet's owner, for a pet) or the outsider a guard engaged.</param>
		/// <param name="offence">True for a harm to a member, false for a guard reporting what it engaged.</param>
		internal void RaiseAlarm(ICharacter offender, bool offence)
		{
			if (offender == null || offender.Transform == null)
			{
				return;
			}
			Vector3 at = offender.Transform.position;
			int index = Wanted.Note(offender.ID, offender, Watch.Now, offence, at, out bool added);
			if (added)
			{
				TownWatch.LiveWanted++;
				Watch.Activate(this);
			}
			Dispatch(index, at);
		}

		/// <summary>Whether another guard may join the fight against <paramref name="characterId"/> (the cap is not reached).</summary>
		internal bool MayJoin(long characterId)
		{
			return CountResponders(characterId, Vector3.zero, out _) < TownWatchRules.MaxResponders;
		}

		/// <summary>
		/// The nearest guard to <paramref name="from"/> within <paramref name="maxDistance"/> that is up and about (a fleeing
		/// townsperson's refuge), or null.
		/// </summary>
		internal AIController NearestGuard(Vector3 from, float maxDistance)
		{
			AIController best = null;
			float bestSqr = maxDistance * maxDistance;
			for (int i = 0; i < Guards.Count; i++)
			{
				AIController guard = Guards[i];
				if (guard == null || !guard.IsRunning || guard.Character == null || guard.Character.Transform == null ||
					guard.Character.IsFlagged(CharacterFlags.IsDead))
				{
					continue;
				}
				float sqr = (guard.Character.Transform.position - from).sqrMagnitude;
				if (sqr <= bestSqr)
				{
					bestSqr = sqr;
					best = guard;
				}
			}
			return best;
		}

		/// <summary>
		/// One look by the watch at everyone it is after: drop who is gone or done, mark who a guard sees, and send more
		/// guards at whoever is seen and under-answered.
		/// </summary>
		/// <param name="elapsed">Seconds since the previous pass.</param>
		internal void Pass(float elapsed)
		{
			double now = Watch.Now;
			for (int i = Wanted.Count - 1; i >= 0; i--)
			{
				WantedRecord record = Wanted[i];
				ICharacter offender = record.Offender;

				/* Dead or gone (despawned, logged out, its pooled body reissued): the books close. A guard still fighting a
				 * corpse drops it through its own attacking state, which already refuses dead targets. */
				if (offender == null || offender.ID != record.Id || !AITargetSelection.IsValidTarget(offender))
				{
					Forget(i, standDown: false);
					continue;
				}

				bool seen = AnyGuardSees(offender);
				Vector3 at = offender.Transform.position;
				Wanted.Observe(i, seen, elapsed, at);
				if (Wanted.IsDone(i, now))
				{
					Forget(i, standDown: true);
					continue;
				}
				if (seen)
				{
					Dispatch(i, at);
				}
			}
		}

		/// <summary>Forgets everyone, without touching the guards (the ward or the watch is going away).</summary>
		internal void ForgetAll()
		{
			TownWatch.LiveWanted = Mathf.Max(0, TownWatch.LiveWanted - Wanted.Count);
			Wanted.Clear();
		}

		/// <summary>
		/// Takes a record off the books. With <paramref name="standDown"/>, a guard still on a player the harm rule no longer
		/// lets it hurt (the wanted status was the only thing that did) goes back to its post, instead of swinging at
		/// somebody every blow is refused on.
		/// </summary>
		private void Forget(int index, bool standDown)
		{
			WantedRecord record = Wanted[index];
			Wanted.RemoveAt(index);
			TownWatch.LiveWanted = Mathf.Max(0, TownWatch.LiveWanted - 1);
			if (!standDown || record.Offender == null)
			{
				return;
			}
			for (int g = 0; g < Guards.Count; g++)
			{
				AIController guard = Guards[g];
				if (guard != null && guard.IsEngagedWith(record.Id) &&
					!HarmRule.MayHarm(guard.Character, record.Offender, out _))
				{
					guard.StandDown();
				}
			}
		}

		/// <summary>Whether any guard of this ward sees <paramref name="offender"/> (<see cref="TownWatchRules.GuardSees"/>).</summary>
		private bool AnyGuardSees(ICharacter offender)
		{
			Vector3 at = offender.Transform.position;
			bool invisible = offender.IsFlagged(CharacterFlags.IsInvisible);
			for (int i = 0; i < Guards.Count; i++)
			{
				AIController guard = Guards[i];
				if (guard == null || !guard.IsRunning || guard.Character == null || guard.Character.Transform == null ||
					guard.Character.IsFlagged(CharacterFlags.IsDead))
				{
					continue;
				}
				float sqr = (guard.Character.Transform.position - at).sqrMagnitude;
				// The cheap tests first; the ray only for a guard that is near and not fooled by invisibility.
				if (!TownWatchRules.GuardSees(invisible, guard.Character.IsFlagged(CharacterFlags.SeesInvisible), sqr, TownWatchRules.WatchSightRange, true))
				{
					continue;
				}
				BaseAIState eyes = guard.AttackingState;
				if (eyes == null || eyes.HasLineOfSight(guard, offender))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Guards fighting <paramref name="characterId"/>, and how many of them are within reach of <paramref name="at"/>.</summary>
		private int CountResponders(long characterId, Vector3 at, out int arrived)
		{
			arrived = 0;
			int responders = 0;
			float arrivedSqr = TownWatchRules.ArrivedRange * TownWatchRules.ArrivedRange;
			for (int i = 0; i < Guards.Count; i++)
			{
				AIController guard = Guards[i];
				if (guard == null || !guard.IsEngagedWith(characterId))
				{
					continue;
				}
				responders++;
				if (guard.Character != null && guard.Character.Transform != null &&
					(guard.Character.Transform.position - at).sqrMagnitude <= arrivedSqr)
				{
					arrived++;
				}
			}
			return responders;
		}

		/// <summary>Sends the nearest free guards within the alarm's reach at the record at <paramref name="index"/>, up to its shortfall.</summary>
		private void Dispatch(int index, Vector3 at)
		{
			if (dispatching || Guards.Count == 0)
			{
				return;
			}
			WantedRecord record = Wanted[index];
			ICharacter offender = record.Offender;
			if (offender == null)
			{
				return;
			}

			int responders = CountResponders(record.Id, at, out int arrived);
			int shortfall = TownWatchRules.ResponderShortfall(responders, arrived);
			if (shortfall <= 0)
			{
				return;
			}

			dispatching = true;
			try
			{
				guardPositions.Clear();
				guardFree.Clear();
				for (int i = 0; i < Guards.Count; i++)
				{
					AIController guard = Guards[i];
					bool free = guard != null && guard.Character != null && guard.Character.Transform != null && guard.MayAnswerAlarm(offender);
					guardPositions.Add(free ? guard.Character.Transform.position : Vector3.zero);
					guardFree.Add(free);
				}

				// Measured from the offender: the guards near the trouble answer, wherever in town it is.
				int count = TownWatchRules.SelectNearest(at, TownWatchRules.AlarmRadius(Radius), guardPositions, guardFree, shortfall, chosen);
				for (int c = 0; c < count; c++)
				{
					Guards[chosen[c]].AnswerAlarm(offender);
				}
			}
			finally
			{
				chosen.Clear();
				dispatching = false;
			}
		}
	}
}
