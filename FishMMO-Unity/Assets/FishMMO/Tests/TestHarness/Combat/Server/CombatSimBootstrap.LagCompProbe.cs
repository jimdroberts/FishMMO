using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Managing.Timing;
using UnityEngine;

namespace FishMMO.TestHarness
{
	/// <summary>One scripted shot of <see cref="CombatSimBootstrap.RunLagCompProbe"/>.</summary>
	public sealed class LagCompShot
	{
		public string Ability;
		public string Mode;
		public int ClaimMs;
		/// <summary>How far back the real resolver rewinds for this claim (claim + server queue), in ticks.</summary>
		public double RewindTicks;
		public bool ExpectHit;
		public bool Hit;
		/// <summary>Server tick of the decisive sweep (the hit's, or the one that crossed the victim's line).</summary>
		public uint SweepTick;
		/// <summary>Victim's sideways offset from the shot line at that sweep: live, and at the pose the sweep was rewound to.</summary>
		public float LiveOffset;
		public float RewoundOffset;
		public int SweepsRecorded;
		public string Note;
		public bool Passed => Hit == ExpectHit;
	}

	public sealed class LagCompProbeResult
	{
		public string Error;
		public float VictimSpeed;
		public readonly List<LagCompShot> Shots = new List<LagCompShot>();
	}

	/// <summary>
	/// Proves, on the real server, that lag compensation decides melee and projectile hits.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A victim strafes across the shot line at a known speed, written each server tick so the history ring records
	/// it exactly. Each ability is then fired three ways in the SAME scripted world:
	/// </para>
	/// <list type="number">
	/// <item>aimed where a lagged client saw the victim, with that client's claim: the rewind must put the victim in
	/// the attack and the hit must land, though the live body is metres clear;</item>
	/// <item>the identical shot and world with no claim: the attack meets only the live body's side, and must miss;</item>
	/// <item>aimed at the body with no claim: must hit (so a miss above is the rewind's absence, not a broken attack).
	/// With no claim the server still rewinds by its own replicate queue, so "the body" is the pose that depth
	/// resolves to.</item>
	/// </list>
	/// <para>
	/// Positions at the decisive sweep are read from the real resolver and the real ring on that very tick, so the
	/// offsets reported are the ones the sweep used.
	/// </para>
	/// <para>
	/// The schedule is counted in ticks, so every tick it is off by moves the victim a whole tick's travel (0.35 m at
	/// 20 Hz): rewind depths are measured inside the tick, as a sweep sees them, and an ability object's first sweep is
	/// counted on the tick after its cast.
	/// </para>
	/// </remarks>
	public sealed partial class CombatSimBootstrap
	{
		/// <summary>One line on what the probe is doing (capture caption).</summary>
		public string LagCompStatus { get; private set; } = "";

		private const float ProbeVictimSpeed = 7f;
		private const float PunchLineDistance = 1.4f;
		private const float ProjectileLineDistance = 9f;
		/// <summary>Ticks a projectile's flight outlasts the claim's rewind by (see where the projectile's line is placed).</summary>
		private const int ProjectileFlightMarginTicks = 4;
		/// <summary>An ability object first sweeps on the tick after the one its cast ran in.</summary>
		private const int FirstSweepTicksAfterCast = 1;

		public IEnumerator RunLagCompProbe(LagCompProbeResult result, AbilityTemplate punchTemplate, AbilityTemplate projectileTemplate,
			int claimMs)
		{
			DirectorPaused = true;
			result.VictimSpeed = ProbeVictimSpeed;
			Fighter shooter = null, victim = null;
			foreach (Fighter fighter in fighters)
			{
				if (!fighter.Alive || fighter.Npc == null) continue;
				if (shooter == null) shooter = fighter;
				else if (fighter.Team != shooter.Team) { victim = fighter; break; }
			}
			if (shooter == null || victim == null)
			{
				result.Error = "the probe needs a living fighter on each team";
				yield break;
			}
			if (punchTemplate == null || projectileTemplate == null)
			{
				result.Error = "Punch / projectile template missing";
				yield break;
			}

			TimeManager time = shooter.Npc.GetComponent<CharacterPredictionController>().TimeManager;
			Quiet(shooter, time);
			Quiet(victim, time);
			shooter.Abilities.Cancel();

			Ability punch = Teach(shooter.Abilities, punchTemplate);
			Ability projectile = Teach(shooter.Abilities, projectileTemplate, keep: punch);


			// Both stand on the arena; the shooter at the centre facing +x, the victim on a line across its fire.
			Vector3 origin = new Vector3(0f, shooter.Npc.Transform.position.y, 0f);
			shooter.Npc.Transform.SetPositionAndRotation(origin, Quaternion.LookRotation(Vector3.right));
			Vector3 aim = Vector3.right;

			// ── The victim's scripted motion and the per-tick trace, both driven from the server tick ──
			float dt = (float)time.TickDelta;
			float lineX = 0f;
			double zeroTick = 0d;             // the tick at which the victim crosses z = 0
			bool moving = false;
			Dictionary<uint, (float live, float rewound)> trace = new Dictionary<uint, (float, float)>();
			Dictionary<uint, (Vector3 from, Vector3 to)> sweeps = new Dictionary<uint, (Vector3, Vector3)>();
			AbilityObject tracked = null;
			Action<uint> fireAtTick = null;
			uint fireTick = 0;
			double tickDepth = double.NaN;    // the resolver's rewind depth as a sweep on this tick sees it
			int hits = 0;
			uint hitTick = 0;

			float ZAt(uint tick) => (float)(ProbeVictimSpeed * dt * (tick - zeroTick));

			void OnTick()
			{
				uint now = LagCompensationTick.ServerTickDomain(time);
				if (moving)
				{
					Vector3 p = victim.Npc.Transform.position;
					victim.Npc.Transform.position = new Vector3(origin.x + lineX, p.y, ZAt(now));
				}
				if (fireAtTick != null && now >= fireTick)
				{
					Action<uint> fire = fireAtTick;
					fireAtTick = null;
					fire(now);
				}
				// What a sweep on this tick is rewound to: the real resolver, the real ring.
				float rewound = float.NaN;
				if (LagCompensationTick.TryResolve(shooter.Character, time, out RewindTarget target)
					&& victim.History.TryResolve(target, out CharacterPositionHistory.Snapshot snap))
				{
					rewound = snap.Position.z;
				}
				tickDepth = LagCompensationTick.TryResolve(shooter.Character, time, out RewindTarget depthTarget)
					? now - depthTarget.AsFractionalTick
					: double.NaN;
				trace[now] = (victim.Npc.Transform.position.z, rewound);
			}

			/* Every sweep the shooter's probed ability records, as it is recorded: an instant (Punch) ends inside its own input
			 * and hands its sweep ring back before a tick callback could read it. */
			Ability probed = null;
			void OnSweep(AbilityObject sweeping, uint serverTick, Vector3 from, Vector3 to)
			{
				if (probed != null && sweeping.Ability == probed && sweeping.Caster == shooter.Character)
				{
					sweeps[serverTick] = (from, to);
				}
			}

			void OnHit(ICharacter attacker, ICharacter defender, int amount, DamageAttributeTemplate template)
			{
				if (attacker == shooter.Character && defender == victim.Character)
				{
					if (hits++ == 0) hitTick = LagCompensationTick.ServerTickDomain(time);
				}
			}

			/* A rewind needs history behind it: right after boot the server tick is smaller than the claim, the resolver
			 * declines, and every schedule below would be built on a depth of zero. Wait for the ring to hold the
			 * whole window first. */
			float ringDeadline = Time.realtimeSinceStartup + 10f;
			while ((LagCompensationTick.ServerTickDomain(time) < 60u || victim.History.RecordedTicks < 10) &&
				Time.realtimeSinceStartup < ringDeadline)
			{
				yield return null;
			}

			time.OnTick += OnTick;
			AbilityObject.SweepRecorded += OnSweep;
			ICharacterDamageController.OnDamaged += OnHit;
			uint inputTick = time.LocalTick + 3000000u;
			try
			{
				AbilityTemplate[] order = { punchTemplate, projectileTemplate };
				foreach (AbilityTemplate template in order)
				{
					bool isPunch = template == punchTemplate;
					Ability ability = isPunch ? punch : projectile;
					probed = ability;

					/* The rewind depths for the lagged claim and for none, measured once from the real resolver inside the
					 * tick: between ticks the server tick has already moved on and reads one deeper than any sweep sees. */
					ClaimMs = claimMs;
					RefreshClaims();
					yield return WaitTicks(time, 2);
					double lagTicks = tickDepth;
					ClaimMs = 0;
					RefreshClaims();
					yield return WaitTicks(time, 2);
					double zeroClaimTicks = tickDepth;
					if (double.IsNaN(lagTicks) || double.IsNaN(zeroClaimTicks) || lagTicks < 1d)
					{
						result.Error = $"the resolver gave no rewind for a {claimMs} ms claim (depth {lagTicks:F2} ticks)";
						yield break;
					}

					/* The projectile's schedule is refined at launch, from where it actually spawned; the pose a sweep is
					 * rewound to has to be recorded after that, so the flight has to outlast the rewind. At a deep claim
					 * (500 ms is 14 ticks at 20 Hz) a fixed line is reached before then, so the line moves out with it. */
					lineX = PunchLineDistance;
					if (!isPunch)
					{
						lineX = Mathf.Max(ProjectileLineDistance, ability.Speed * dt * (float)(lagTicks + ProjectileFlightMarginTicks) + PunchLineDistance);
						if (ability.LifeTime > 0f && lineX > ability.Speed * ability.LifeTime)
						{
							result.Error = $"'{ability.Name}' flies {ability.Speed * ability.LifeTime:F1} m, short of the {lineX:F1} m a {claimMs} ms claim needs";
							yield break;
						}
					}

					(string mode, int claim, bool aimedAtLive, bool expect)[] cases =
					{
						("aimed at the lagged view, claim " + claimMs + " ms", claimMs, false, true),
						("same shot and world, no claim", 0, false, false),
						("aimed at the body, no claim", 0, true, true),
					};
					foreach ((string mode, int claim, bool aimedAtLive, bool expect) in cases)
					{
						ClaimMs = claim;
						RefreshClaims();
						shooter.Abilities.Cancel();
						DestroyObjects(ability);
						hits = 0;
						hitTick = 0;
						tracked = null;
						sweeps.Clear();
						trace.Clear();
						LagCompShot shot = new LagCompShot
						{
							Ability = template.Name,
							Mode = mode,
							ClaimMs = claim,
							RewindTicks = claim > 0 ? lagTicks : zeroClaimTicks,
							ExpectHit = expect,
						};
						LagCompStatus = $"{template.Name}: {mode}";

						/* The decisive moment: the punch sweeps on the tick after it is cast; the projectile reaches the
						 * victim's line a flight time after that. The schedule puts the victim at z = 0 on the lagged
						 * claim's rewound tick for the first two cases (same world for both), on the no-claim rewound tick
						 * for the third. */
						uint now = LagCompensationTick.ServerTickDomain(time);
						fireTick = now + (uint)Math.Ceiling(lagTicks) + 10u;
						double contactTick = fireTick + FirstSweepTicksAfterCast; // refined at launch for the projectile
						double schedule = aimedAtLive ? zeroClaimTicks : lagTicks;
						zeroTick = contactTick - schedule;
						moving = true;
						Physics.SyncTransforms();

						bool launched = false;
						string launchError = null;
						HashSet<AbilityObject> before = new HashSet<AbilityObject>(
							FindObjectsByType<AbilityObject>(FindObjectsInactive.Include, FindObjectsSortMode.None));
						fireAtTick = tick =>
						{
							/* An instant (Punch: no cast time) completes and spawns inside its first input, so "not still
							 * activating" is not a refusal: what was spawned is the test. */
							uint castTick = inputTick;
							bool started = StartCast(shooter.Abilities, ability, ref inputTick, aim);
							if (started)
							{
								RunToFinish(shooter.Abilities, ref inputTick, aim, blankBeforeEach: false, ability, out _, out _, out _);
							}
							inputTick += 1000000u; // clear of the next cast's cooldown bookkeeping
							tracked = NewestRoot(ability);
							if (tracked == null)
							{
								// Ended inside its own input (an instant that hit at once): the server keeps an ended object a few
								// ticks for late claims, so it is still in the scene.
								foreach (AbilityObject candidate in FindObjectsByType<AbilityObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
								{
									if (candidate != null && !before.Contains(candidate)) { tracked = candidate; break; }
								}
							}
							launched = tracked != null || hits > 0;
							if (!launched)
							{
								launchError = $"'{ability.Name}' spawned nothing (cast {(started ? "started" : "refused: " + CastRefusal(shooter.Abilities, ability, castTick))})";
								return;
							}
							if (!isPunch && tracked != null)
							{
								// Contact when the projectile's leading face meets the body's side of the line.
								float bodyRadius = BodyRadius(victim);
								Vector3 half = AbilityPrefabColliderCache.ResolveShapeHalfExtents(tracked.GetComponentInChildren<Collider>(true));
								float distance = lineX + origin.x - bodyRadius - half.x - tracked.Transform.position.x;
								double flightTicks = distance / (tracked.Speed * dt);
								contactTick = tick + FirstSweepTicksAfterCast + flightTicks;
								zeroTick = contactTick - schedule;
							}
						};

						float deadline = Time.realtimeSinceStartup + 10f;
						while (fireAtTick != null && Time.realtimeSinceStartup < deadline) yield return null;
						if (launchError != null || !launched)
						{
							shot.Note = launchError ?? "nothing was launched";
							result.Shots.Add(shot);
							continue;
						}
						// Let it play out: the punch lives a tick or two, the projectile flies past the line.
						yield return WaitTicks(time, isPunch ? 12u : 40u);
						moving = false;

						shot.Hit = hits > 0;
						shot.SweepsRecorded = sweeps.Count;
						// The decisive sweep: the hit's, else the one that crossed the line (projectile) or the only one (punch).
						uint decisive = 0;
						if (shot.Hit && sweeps.ContainsKey(hitTick)) decisive = hitTick;
						else if (shot.Hit) decisive = hitTick;
						else
						{
							float best = float.MaxValue;
							foreach (KeyValuePair<uint, (Vector3 from, Vector3 to)> s in sweeps)
							{
								float cross = isPunch ? 0f : Mathf.Min(Mathf.Abs(s.Value.from.x - (origin.x + lineX)), Mathf.Abs(s.Value.to.x - (origin.x + lineX)));
								bool spans = isPunch || (s.Value.from.x <= origin.x + lineX + 0.6f && s.Value.to.x >= origin.x + lineX - 1.6f);
								if (spans && cross < best) { best = cross; decisive = s.Key; }
							}
						}
						shot.SweepTick = decisive;
						if (decisive != 0 && trace.TryGetValue(decisive, out (float live, float rewound) at))
						{
							shot.LiveOffset = at.live;
							shot.RewoundOffset = at.rewound;
						}
						result.Shots.Add(shot);
						LagCompStatus = $"{template.Name}: {mode} → {(shot.Hit ? "HIT" : "miss")} (expected {(expect ? "hit" : "miss")})";
						Debug.Log($"[LagCompProbe] {shot.Ability} | {shot.Mode} | rewind {shot.RewindTicks:F2} ticks | sweep tick {shot.SweepTick} " +
							$"| live z {shot.LiveOffset:F2} rewound z {shot.RewoundOffset:F2} | {(shot.Hit ? "HIT" : "miss")} expected {(expect ? "hit" : "miss")} " +
							$"| sweeps {shot.SweepsRecorded}");

						yield return WaitSeconds(isPunch ? 1.3f : 2.8f); // cooldowns
					}
				}
			}
			finally
			{
				time.OnTick -= OnTick;
				AbilityObject.SweepRecorded -= OnSweep;
				ICharacterDamageController.OnDamaged -= OnHit;
				moving = false;
				DirectorPaused = false;
			}
		}

		/// <summary>Which of AbilityController.CanActivate's gates turns a cast of <paramref name="ability"/> away (test diagnostics).</summary>
		private static string CastRefusal(AbilityController abilities, Ability ability, uint tick)
		{
			const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
			List<string> refused = new List<string>();
			if (!abilities.KnownAbilities.TryGetValue(ability.ID, out Ability known) || known != ability) refused.Add("not known");
			if (!abilities.CanManipulate()) refused.Add("cannot manipulate");
			if (typeof(AbilityController).GetField("cachedDamageController", Hidden)?.GetValue(abilities) is not ICharacterDamageController damage) refused.Add("no damage controller");
			else if (!damage.IsAlive) refused.Add("dead");
			if (typeof(AbilityController).GetField("cachedCooldownController", Hidden)?.GetValue(abilities) is ICooldownController cooldowns &&
				cooldowns.IsOnCooldown(ability.ID, tick)) refused.Add("on cooldown");
			if (typeof(AbilityController).GetMethod("PassesGroundingCheck", Hidden)?.Invoke(abilities, new object[] { ability.EffectiveType }) is bool grounded && !grounded)
				refused.Add("grounding");
			if (!ability.HasResource(abilities.Character, abilities.BloodResourceConversionTemplate)) refused.Add("resources");
			return refused.Count > 0 ? string.Join(", ", refused) : "every gate passes (activation conditions or a press override)";
		}

		/// <summary>
		/// Makes sure the caster knows <paramref name="template"/> and returns the ability to cast. An NPC may already know it
		/// under another id, and LearnAbility refuses an NPC holding NpcStorageCaps.MaxAbilities: then one kit ability the probe
		/// does not cast (never <paramref name="keep"/>) makes room.
		/// </summary>
		private static Ability Teach(AbilityController abilities, AbilityTemplate template, Ability keep = null)
		{
			long id = template.ID;
			if (abilities.KnownAbilities.TryGetValue(id, out Ability known))
			{
				return known;
			}
			foreach (Ability learned in abilities.KnownAbilities.Values)
			{
				if (learned != null && learned.Template == template)
				{
					return learned;
				}
			}
			Ability ability = new Ability(id, template);
			abilities.LearnAbility(ability);
			if (!abilities.KnownAbilities.ContainsKey(id))
			{
				long spare = AbilityController.NO_ABILITY;
				foreach (KeyValuePair<long, Ability> entry in abilities.KnownAbilities)
				{
					if (entry.Value != keep)
					{
						spare = entry.Key;
						break;
					}
				}
				if (spare != AbilityController.NO_ABILITY)
				{
					abilities.RemoveAbility(spare);
					abilities.LearnAbility(ability);
				}
			}
			return ability;
		}

		private static AbilityObject NewestRoot(Ability ability)
		{
			AbilityObject newest = null;
			if (ability.Objects == null) return null;
			foreach (Dictionary<int, AbilityObject> container in ability.Objects.Values)
			{
				if (container != null && container.TryGetValue(0, out AbilityObject root) && root != null && !root.IsDestroyed &&
					(newest == null || root.SpawnTick.Value > newest.SpawnTick.Value))
				{
					newest = root;
				}
			}
			return newest;
		}

		private static float BodyRadius(Fighter fighter)
		{
			Collider body = fighter.Character.Collider;
			if (body is CapsuleCollider capsule)
			{
				Vector3 scale = capsule.transform.lossyScale;
				return capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
			}
			return body != null ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : 0.4f;
		}

		private static IEnumerator WaitSeconds(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until) yield return null;
		}
	}
}
