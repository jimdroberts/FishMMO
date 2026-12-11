using System.Collections;
using FishMMO.TestHarness;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FishMMO.UnitTests.PlayMode
{
	/// <summary>
	/// Runs the zero-client combat simulation headlessly and asserts what a human watching the
	/// CombatSim scene would verify by eye: real NPC fighters cast the whole shipped ability roster through
	/// the production pipeline, damage/heals/buffs flow, and — with a 500 ms synthetic latency
	/// claim on every caster — the REAL lag-compensation resolver produces rewind targets.
	/// </summary>
	/// <remarks>
	/// This drives the exact same <c>CombatSimBootstrap</c> the visual scene wraps, so a green
	/// run here and a green PASS banner in the scene are the same fact. The prediction/rollback
	/// half of the model is covered by <c>PlatformSimPlayModeTests</c>; a single process cannot
	/// be both peers of a FishNet session.
	/// </remarks>
	public class CombatSimPlayModeTests
	{
		private GameObject host;

		/* Runs even when the runner ABANDONS a failed test's iterator (an unhandled error log
		 * fails a UnityTest at the next yield without unwinding it, so try/finally alone does
		 * not fire). A leaked harness keeps logging into every later test and its NetworkManager
		 * makes FishNet destroy the next sim's manager as a duplicate. */
		[UnityTearDown]
		public IEnumerator TearDownHost()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
				host = null;
			}
			yield return null;
		}

		[UnityTest]
		public IEnumerator ServerCombat_RunsTheAbilityRosterAndRewindsUnderTheLatencyCap()
		{
			host = new GameObject("CombatSimUnderTest");
			CombatSimBootstrap sim = host.AddComponent<CombatSimBootstrap>();
			sim.AutoSweep = false;
			/* The fight first runs with no claim at all, as NPCs fight in the game: a brain aims at live bodies, and under any
			 * claim (even 0 ms, which still rewinds by the interpolation ticks and the server's queue) a strafing target is
			 * missed by the rewound check, so whether damage flows would be luck. The cap's rewind is checked after. */
			sim.ClaimMs = CombatSimBootstrap.NoClaim;
			sim.TeamSize = 2;

			/* The finally matters: a failed assert must still tear the harness down, or its
			 * server leaks into every later test in the session — FishNet destroys duplicate
			 * NetworkManagers, so a leaked one breaks the NEXT sim's boot too. */
			try
			{
				// Template load + server start; generous because the first addressable load of the
				// full template set dominates.
				float readyDeadline = Time.realtimeSinceStartup + 180f;
				while (!sim.Ready && Time.realtimeSinceStartup < readyDeadline)
				{
					yield return null;
				}
				Assert.IsTrue(sim.Ready, "the sim never finished loading templates / starting its server");
				Assert.Greater(sim.AliveFighters, 0, "no fighters spawned");

				// Let the director cycle the roster for a while.
				yield return Fight(30f);
				Report(sim, "no claim");
				Assert.Greater(sim.CastsStarted, 0, "the director never cast anything");
				Assert.Greater(sim.DamageEvents, 0,
					"no damage flowed — the offensive abilities are not resolving hits server-side");
				Assert.Greater(sim.HealEvents, 0,
					"no heals flowed — the restorative abilities are not resolving server-side");
				Assert.Greater(sim.BuffAdds, 0,
					"no buffs applied — the buff/debuff abilities are not resolving server-side");

				// The cap: the deepest claim the live game accepts.
				sim.ClaimMs = 500;
				long claimsBefore = sim.ClaimsConsulted, rewindsBefore = sim.RewindsResolved, castsBefore = sim.CastsStarted;
				yield return Fight(10f);
				Report(sim, "500 ms claim");
				Assert.Greater(sim.ClaimsConsulted, claimsBefore,
					"the synthetic latency claim was never consulted — the rewind path is not engaging");
				Assert.Greater(sim.RewindsResolved, rewindsBefore,
					"no rewind target ever resolved at a 500ms claim — lag compensation is not " +
					"reconstructing past poses from the position history ring");
				Assert.Greater(sim.CastsStarted, castsBefore, "combat stalled under the 500ms claim");

				// Drop the claim to zero and make sure the sim keeps running consistently.
				sim.ClaimMs = 0;
				long castsAtZeroStart = sim.CastsStarted;
				yield return Fight(8f);
				Assert.Greater(sim.CastsStarted, castsAtZeroStart,
					"combat stalled after dropping the latency claim to 0ms");
			}
			finally
			{
				Object.DestroyImmediate(host);
			}
			yield return null;
		}

		private static IEnumerator Fight(float seconds)
		{
			float deadline = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
		}

		private static void Report(CombatSimBootstrap sim, string phase)
		{
			Debug.Log($"[CombatSim] {phase}: casts {sim.CastsStarted} | damage {sim.DamageEvents} | heals {sim.HealEvents} | buffs {sim.BuffAdds} " +
				$"| kills {sim.Kills} | claims {sim.ClaimsConsulted} | rewinds {sim.RewindsResolved}\n{sim.DescribeFighters()}");
		}
	}
}
