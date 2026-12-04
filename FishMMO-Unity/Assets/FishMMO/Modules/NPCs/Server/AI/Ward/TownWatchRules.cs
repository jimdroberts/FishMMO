using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>Where a fleeing townsperson heads (<see cref="TownWatchRules.ChooseFleeGoal"/>).</summary>
	public enum TownFleeGoal : byte
	{
		/// <summary>Running to the nearest guard of its ward.</summary>
		Guard = 0,

		/// <summary>Standing beside a guard: it got there.</summary>
		Sheltered = 1,

		/// <summary>No guard to run to: toward the middle of town, away from the edge the trouble usually comes from.</summary>
		WardCentre = 2,

		/// <summary>No ward, or the middle of town is where the trouble is: straight away from it.</summary>
		Away = 3,
	}

	/// <summary>
	/// The town watch's rules, every one pure so it can be pinned without a scene: who answers an alarm, how long a character
	/// stays wanted, when hiding works, who a guard rescues, where a townsperson runs, and how far a guard may chase.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The runtime (<see cref="TownWatch"/>, <see cref="TownWard"/>, <c>AIController.Ward</c>) gathers the facts — positions,
	/// flags, line of sight — and asks these. Keeping the decisions here is what lets the numbers be tested and tuned in one
	/// place, rather than read out of a brain mid-fight.
	/// </para>
	/// </remarks>
	public static class TownWatchRules
	{
		/// <summary>Seconds a character stays wanted after its last offence: each new offence starts the five minutes again.</summary>
		public const float WantedSeconds = 300f;

		/// <summary>
		/// Seconds a wanted character must go unseen by every guard of the ward before the watch forgets it early. Long
		/// enough that ducking behind a cart for a moment does not work; short enough that really hiding does.
		/// </summary>
		public const float ForgetUnseenSeconds = 60f;

		/// <summary>Metres past the ward's edge an alarm still reaches: guards within the ward radius plus this answer.</summary>
		public const float AlarmMargin = 40f;

		/// <summary>Metres past the ward's edge within which a monster counts as in town (an invader, or a chaser a guard rescues from).</summary>
		public const float InvaderMargin = 30f;

		/// <summary>The most guards one alarm (one wanted character) draws at once. An army is many alarms, so it meets the whole watch.</summary>
		public const int MaxResponders = 6;

		/// <summary>Guards the first cry sends: the nearest free ones.</summary>
		public const int InitialResponders = 2;

		/// <summary>More guards each responder that has reached the offender calls in, up to <see cref="MaxResponders"/>.</summary>
		public const int CallsPerArrival = 1;

		/// <summary>Metres from the offender at which a responder has arrived (engaged) and calls for more.</summary>
		public const float ArrivedRange = 15f;

		/// <summary>Metres within which a guard (with line of sight) keeps a wanted character seen.</summary>
		public const float WatchSightRange = 30f;

		/// <summary>Seconds between the watch's bookkeeping passes over its wanted lists.</summary>
		public const float WatchInterval = 1f;

		/// <summary>Seconds between a fighting guard's checks that it can still see its target.</summary>
		public const float PursuitCheckInterval = 1f;

		/// <summary>Metres within which a chasing guard (with line of sight) still sees its target.</summary>
		public const float PursuitSightRange = 40f;

		/// <summary>
		/// Seconds a guard keeps chasing a target it has lost sight of before it gives up and goes back to its post. Today's
		/// leash and threat timeout take 30 s or more; a guard that cannot see you any more stops sooner.
		/// </summary>
		public const float LostSightGiveUpSeconds = 8f;

		/// <summary>Seconds a guard chases a target that has turned invisible (and it cannot see invisible) before it gives up.</summary>
		public const float InvisibleGiveUpSeconds = 2f;

		/// <summary>Metres past the ward's edge a fighting guard (or any patrol) may go before the leash turns it back.</summary>
		public const float WardLeashMargin = 60f;

		/// <summary>Metres past the leash at which the guard is warped home instead of walking.</summary>
		public const float WardWarpMargin = 60f;

		/// <summary>Metres from the point a patrol left its loop beyond which it walks back on foot before it remounts.</summary>
		public const float PatrolRejoinMetres = 10f;

		/// <summary>Cosine of the widest angle between "to the middle of town" and "to the attacker" a townsperson still runs inward at.</summary>
		public const float CentreTowardThreatCos = 0.5f;

		/// <summary>True for the duties that guard: posted guards and perimeter patrols.</summary>
		public static bool IsGuardDuty(NPCWardDuty duty)
		{
			return duty == NPCWardDuty.Guard || duty == NPCWardDuty.Patrol;
		}

		/// <summary>How far an alarm reaches from the ward's centre: its radius plus <see cref="AlarmMargin"/>.</summary>
		public static float AlarmRadius(float wardRadius)
		{
			return Mathf.Max(0f, wardRadius) + AlarmMargin;
		}

		/// <summary>
		/// Whether <paramref name="point"/> is within the ward, widened by <paramref name="margin"/>. Measured on the ground
		/// plane, as a settlement is: a tower's top is in town.
		/// </summary>
		public static bool WithinWard(Vector3 centre, float radius, Vector3 point, float margin)
		{
			float reach = Mathf.Max(0f, radius) + Mathf.Max(0f, margin);
			float dx = point.x - centre.x;
			float dz = point.z - centre.z;
			return dx * dx + dz * dz <= reach * reach;
		}

		/// <summary>
		/// How many more guards an alarm sends now. The first cry sends <paramref name="initial"/>; each responder that has
		/// reached the offender calls <paramref name="perArrival"/> more; never more than <paramref name="cap"/> in all.
		/// </summary>
		/// <param name="responders">Guards already fighting the offender (on their way or there).</param>
		/// <param name="arrived">Of those, how many have reached it (<see cref="ArrivedRange"/>).</param>
		/// <param name="initial">Guards the first cry sends.</param>
		/// <param name="perArrival">Guards each arrived responder calls.</param>
		/// <param name="cap">The most guards one alarm draws.</param>
		/// <returns>Guards to send now; zero or more.</returns>
		public static int ResponderShortfall(int responders, int arrived, int initial, int perArrival, int cap)
		{
			if (cap <= 0)
			{
				return 0;
			}
			responders = Mathf.Max(0, responders);
			arrived = Mathf.Clamp(arrived, 0, responders);
			long wanted = (long)Mathf.Max(0, initial) + (long)Mathf.Max(0, perArrival) * arrived;
			int target = wanted > cap ? cap : (int)wanted;
			return Mathf.Max(0, target - responders);
		}

		/// <summary><see cref="ResponderShortfall(int, int, int, int, int)"/> with the watch's numbers.</summary>
		public static int ResponderShortfall(int responders, int arrived)
		{
			return ResponderShortfall(responders, arrived, InitialResponders, CallsPerArrival, MaxResponders);
		}

		/// <summary>Whether a wanted character's time is up: <paramref name="wantedSeconds"/> since its last offence.</summary>
		public static bool WantedExpired(double now, double lastOffence, float wantedSeconds = WantedSeconds)
		{
			return now - lastOffence >= wantedSeconds;
		}

		/// <summary>How long a character has gone unseen: reset by a sighting, grown by the time since the last look.</summary>
		public static float AdvanceUnseen(float unseen, bool seen, float elapsed)
		{
			return seen ? 0f : unseen + Mathf.Max(0f, elapsed);
		}

		/// <summary>Whether a wanted character has stayed out of sight long enough to be forgotten.</summary>
		public static bool ForgottenWhenUnseen(float unseen, float forgetSeconds = ForgetUnseenSeconds)
		{
			return unseen >= forgetSeconds;
		}

		/// <summary>
		/// Whether a guard sees a character: in range, in line of sight, and not invisible to it (a guard that sees invisible
		/// still does).
		/// </summary>
		public static bool GuardSees(bool targetInvisible, bool guardSeesInvisible, float sqrDistance, float range, bool lineOfSight)
		{
			if (targetInvisible && !guardSeesInvisible)
			{
				return false;
			}
			return sqrDistance <= range * range && lineOfSight;
		}

		/// <summary>
		/// Whether a guard that has not seen its target for <paramref name="lostSightSeconds"/> gives up the chase: sooner
		/// when the target is invisible to it than when it is merely out of sight.
		/// </summary>
		public static bool PursuitGivesUp(float lostSightSeconds, bool hiddenByInvisibility)
		{
			return lostSightSeconds >= (hiddenByInvisibility ? InvisibleGiveUpSeconds : LostSightGiveUpSeconds);
		}

		/// <summary>
		/// Picks up to <paramref name="count"/> eligible guards within <paramref name="radius"/> of <paramref name="at"/>,
		/// nearest first, into <paramref name="chosen"/> (indices into <paramref name="positions"/>). No allocation: a handful
		/// of guards, so repeated nearest picks are cheaper than a sort.
		/// </summary>
		/// <returns>How many were chosen.</returns>
		public static int SelectNearest(Vector3 at, float radius, List<Vector3> positions, List<bool> eligible, int count, List<int> chosen)
		{
			chosen.Clear();
			if (positions == null || eligible == null || count <= 0)
			{
				return 0;
			}
			float limit = radius * radius;
			int n = Mathf.Min(positions.Count, eligible.Count);
			while (chosen.Count < count)
			{
				int best = -1;
				float bestSqr = limit;
				for (int i = 0; i < n; i++)
				{
					if (!eligible[i] || chosen.Contains(i))
					{
						continue;
					}
					float sqr = (positions[i] - at).sqrMagnitude;
					if (sqr <= bestSqr)
					{
						bestSqr = sqr;
						best = i;
					}
				}
				if (best < 0)
				{
					break;
				}
				chosen.Add(best);
			}
			return chosen.Count;
		}

		/// <summary>
		/// Whether a harm to a ward member is an offence the watch answers. A player (or a player's pet: it answers as its
		/// owner) is always one — the harm rule only lets a player hurt a neutral townsperson with their aggression on, so any
		/// player harm here was an aggressive act. An NPC is one unless it belongs to the same ward (an invader).
		/// </summary>
		/// <param name="principalIsPlayer">True when the attacker, or a pet's owner, is a player.</param>
		/// <param name="attackerIsWardMember">True when the attacking NPC belongs to the same ward.</param>
		public static bool IsOffence(bool principalIsPlayer, bool attackerIsWardMember)
		{
			return principalIsPlayer || !attackerIsWardMember;
		}

		/// <summary>
		/// Whether a guard that has just engaged a target raises the alarm for it: a character already wanted, or one in town
		/// that is an outsider to the watch — a monster or hostile NPC (an invader), or a player of an enemy faction. Never a
		/// member of the ward, and never somebody's pet (its owner is who the watch answers).
		/// </summary>
		public static bool AlarmOnEngage(bool alreadyWanted, bool isPlayer, bool isCompanion, bool memberOfWard, bool insideWard, bool enemyOfGuard)
		{
			if (alreadyWanted)
			{
				return true;
			}
			if (isCompanion || memberOfWard || !insideWard)
			{
				return false;
			}
			return !isPlayer || enemyOfGuard;
		}

		/// <summary>
		/// Whether a guard steps in for a character a monster is chasing: the chaser is in town, the guard may fight it, it is
		/// not already after the guard, and its victim is a player or a ward member the guard is on good terms with (not an
		/// enemy, not wanted).
		/// </summary>
		public static bool IsRescue(bool chaserInsideWard, bool guardMayHarmChaser, bool chaserTargetsGuard, bool victimIsPlayerOrMember, bool victimWanted, bool victimIsEnemyOfGuard)
		{
			return chaserInsideWard && guardMayHarmChaser && !chaserTargetsGuard && victimIsPlayerOrMember && !victimWanted && !victimIsEnemyOfGuard;
		}

		/// <summary>Whether a guard leads with its taunt: its target is a creature fighting somebody else.</summary>
		public static bool TauntWorthLeading(bool targetHasBrain, bool targetFightsSomeoneElse)
		{
			return targetHasBrain && targetFightsSomeoneElse;
		}

		/// <summary>
		/// Where a hit townsperson runs: to the nearest guard of its ward (standing still once beside it); with no guard, to
		/// the middle of town unless that is toward the attacker; otherwise one leg straight away from the attacker.
		/// </summary>
		/// <param name="self">The townsperson.</param>
		/// <param name="threat">Its attacker.</param>
		/// <param name="hasGuard">Whether a guard of its ward is near enough to run to.</param>
		/// <param name="guard">That guard's position.</param>
		/// <param name="hasWard">Whether it belongs to a ward.</param>
		/// <param name="centre">The ward's centre.</param>
		/// <param name="shelterMetres">How close to a guard (or the centre) counts as there.</param>
		/// <param name="legMetres">How far one leg away from the attacker goes.</param>
		/// <param name="goal">Where to go.</param>
		public static TownFleeGoal ChooseFleeGoal(Vector3 self, Vector3 threat, bool hasGuard, Vector3 guard, bool hasWard, Vector3 centre, float shelterMetres, float legMetres, out Vector3 goal)
		{
			float shelterSqr = shelterMetres * shelterMetres;
			if (hasGuard)
			{
				if ((guard - self).sqrMagnitude <= shelterSqr)
				{
					goal = self;
					return TownFleeGoal.Sheltered;
				}
				goal = guard;
				return TownFleeGoal.Guard;
			}

			Vector3 away = self - threat;
			away.y = 0f;
			if (away.sqrMagnitude < 0.0001f)
			{
				away = Vector3.forward;
			}
			away.Normalize();

			if (hasWard)
			{
				Vector3 toCentre = centre - self;
				toCentre.y = 0f;
				if (toCentre.sqrMagnitude > shelterSqr &&
					Vector3.Dot(toCentre.normalized, -away) < CentreTowardThreatCos)
				{
					goal = centre;
					return TownFleeGoal.WardCentre;
				}
			}

			goal = self + away * Mathf.Max(1f, legMetres);
			return TownFleeGoal.Away;
		}

		/// <summary>
		/// Whether a fleeing townsperson calms down: it has run for <paramref name="maxSeconds"/>, or for at least
		/// <paramref name="minSeconds"/> and its attacker is gone or beyond <paramref name="safeMetres"/>. The minimum stops an
		/// archer's first arrow from range calming it on the spot.
		/// </summary>
		public static bool CivilianCalms(bool threatValid, float sqrDistanceToThreat, float safeMetres, float elapsed, float minSeconds, float maxSeconds)
		{
			if (elapsed >= maxSeconds)
			{
				return true;
			}
			if (elapsed < minSeconds)
			{
				return false;
			}
			return !threatValid || sqrDistanceToThreat > safeMetres * safeMetres;
		}

		/// <summary>
		/// The leash a ward guard answers to. A guard fighting for its town, and a patrol at any time, leashes from the ward's
		/// centre at the ward radius plus <see cref="WardLeashMargin"/>: a guard answering an alarm across town must not be
		/// turned back by the 50 m home leash, and a patrol's loop runs far from its spawn point. A posted guard that is not
		/// fighting keeps the ordinary home leash. Anyone else is left as it was.
		/// </summary>
		/// <param name="duty">The NPC's duty.</param>
		/// <param name="inCombat">True while it is fighting.</param>
		/// <param name="hasWard">True when it belongs to a ward.</param>
		/// <param name="centre">The ward's centre.</param>
		/// <param name="radius">The ward's radius.</param>
		/// <param name="anchor">In: home. Out: what the leash is measured from.</param>
		/// <param name="minLeash">In: the state's walk-home range. Out: the range in force.</param>
		/// <param name="maxLeash">In: the state's warp-home range. Out: the range in force.</param>
		public static void ResolveLeash(NPCWardDuty duty, bool inCombat, bool hasWard, Vector3 centre, float radius, ref Vector3 anchor, ref float minLeash, ref float maxLeash)
		{
			if (!hasWard || !IsGuardDuty(duty))
			{
				return;
			}
			if (duty != NPCWardDuty.Patrol && !inCombat)
			{
				return;
			}
			anchor = centre;
			minLeash = Mathf.Max(minLeash, Mathf.Max(0f, radius) + WardLeashMargin);
			maxLeash = Mathf.Max(maxLeash, minLeash + WardWarpMargin);
		}

		/// <summary>
		/// The brain a spawned NPC runs: the spawn entry's override first, then the town guard brain for a guard or patrol,
		/// then the prefab's catalogue entry.
		/// </summary>
		public static AIArchetypeTemplate ChooseArchetype(AIArchetypeTemplate archetypeOverride, NPCWardDuty duty, AIArchetypeTemplate townGuard, AIArchetypeTemplate catalogueEntry)
		{
			if (archetypeOverride != null)
			{
				return archetypeOverride;
			}
			if (IsGuardDuty(duty) && townGuard != null)
			{
				return townGuard;
			}
			return catalogueEntry;
		}

		/// <summary>
		/// A spawner's patrol loop as the waypoints a brain walks, or null when it has no loop (fewer than two points: one
		/// point is a post, not a route).
		/// </summary>
		public static Vector3[] BuildRoute(List<Vector3> route)
		{
			if (route == null || route.Count < 2)
			{
				return null;
			}
			return route.ToArray();
		}

		/// <summary>Whether an NPC's calm movement is its patrol: a perimeter patrol with a route and a patrol state.</summary>
		public static bool PrefersPatrol(NPCWardDuty duty, int waypointCount, bool hasPatrolState)
		{
			return duty == NPCWardDuty.Patrol && waypointCount >= 2 && hasPatrolState;
		}

		/// <summary>Whether a patrol is far enough from where it left its loop to walk back there before it remounts.</summary>
		public static bool PatrolReturnsFirst(float sqrDistanceToRejoinPoint)
		{
			return sqrDistanceToRejoinPoint > PatrolRejoinMetres * PatrolRejoinMetres;
		}

		/// <summary>
		/// Adds an archetype's kit abilities to an NPC's spawn kit, keeping to <paramref name="cap"/> usable abilities (the
		/// storage cap, <see cref="NpcStorageCaps.MaxAbilities"/>): an ability already in the kit is not added twice, and one
		/// that would take the kit past the cap is left out rather than pushing out an authored one.
		/// </summary>
		/// <param name="kit">The NPC's kit (its prefab list as the spawner rebuilt it).</param>
		/// <param name="add">The archetype's kit abilities.</param>
		/// <param name="cap">The most usable abilities an NPC keeps.</param>
		/// <returns>How many were left out for want of room.</returns>
		public static int AddKitAbilities(List<CachedScriptableObject> kit, List<AbilityTemplate> add, int cap)
		{
			if (kit == null || add == null)
			{
				return 0;
			}
			int skipped = 0;
			for (int i = 0; i < add.Count; i++)
			{
				AbilityTemplate template = add[i];
				if (template == null || kit.Contains(template))
				{
					continue;
				}
				if (AbilityGrantsInstaller.CountUsableAbilities(kit) >= cap)
				{
					skipped++;
					continue;
				}
				kit.Add(template);
			}
			return skipped;
		}
	}
}
