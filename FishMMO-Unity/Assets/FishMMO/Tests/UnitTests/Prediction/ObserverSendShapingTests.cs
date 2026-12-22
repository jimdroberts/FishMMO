using System.Collections.Generic;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Covers the per-observer interval an observer would be sent a character's movement at: the
	/// viewer-cap interval and the distance-LOD interval compose by <b>max</b> rather than stacking.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Nucleus sends a member at one rate to every observer, so nothing applies these intervals at
	/// run time; the entry keeps computing them for when a per-observer rate exists.
	/// </para>
	/// <para>
	/// <b>Composition.</b> <c>NetworkTransformDistanceLod</c> used to set the transform's own
	/// interval while <c>ObserverStreamingEntry</c> gated per observer, so an observer beyond the
	/// cap only heard from an object when both modulo gates coincided — for intervals 3 and 4 that
	/// is once in twelve ticks, and for an unlucky phase never. Now both are per observer and the
	/// entry takes the larger, so the observer hears exactly once per max(N, M) ticks.
	/// </para>
	/// </remarks>
	[TestFixture]
	[NucleusStandInSession]
	public class ObserverSendShapingTests
	{
		private static Connection Viewer(uint id) => NucleusStandIns.Peer(id);

		[Test]
		public void Entry_ComposesCapAndDistanceIntervals_ByMax_NeverByStacking()
		{
			GameObject go = new GameObject("ComposeProbe");
			try
			{
				NetworkSystemObject nob = go.AddComponent<NetworkSystemObject>();
				NetworkTransformDistanceLod lod = go.AddComponent<NetworkTransformDistanceLod>();
				ObserverStreamingEntry entry = new ObserverStreamingEntry(nob, new MockCharacter(1), lod);
				LogAssert.IsTrue(entry.HasDistanceLod, "The entry must see the LOD on its own object.");

				Connection viewer = Viewer(7);

				/* Both directions, because the composition is a max and a max has to be proved from
				 * either side. The coarsest band is 2, so the cap has to be set BELOW it to let the
				 * distance side win. */
				lod.BandObserver(viewer, 100f * 100f); // coarsest band
				byte distanceInterval = lod.GetInterval(viewer);
				LogAssert.IsTrue(distanceInterval > 1, "The 100 m observer must be throttled by distance at all.");

				// Cap unlimited, distance throttled: distance wins.
				entry.SetInterval(viewer, 1);
				LogAssert.AreEqual(distanceInterval, entry.GetEffectiveInterval(viewer),
					"With no cap in force the distance interval must decide.");

				// Cap coarser than distance: the cap wins, and the two must not multiply.
				entry.SetInterval(viewer, 8);
				LogAssert.AreEqual(8, entry.GetEffectiveInterval(viewer), "The larger interval wins in the other direction too.");
				LogAssert.IsTrue(entry.GetEffectiveInterval(viewer) < 8 * distanceInterval,
					"Composing by multiplication is the failure this test exists to catch.");

				// Under the old design (NT interval N × per-observer gate M) an observer heard once
				// in N×M ticks at best. Count what it hears now over a long window.
				const int window = 240;
				int heard = 0;
				byte effective = entry.GetEffectiveInterval(viewer);
				for (uint tick = 0; tick < window; tick++)
				{
					if (ObserverStreamingPolicy.ShouldSendThisTick(tick, effective, (int)viewer.Id))
					{
						heard++;
					}
				}
				TestContext.WriteLine($"MEASURE composed interval {effective}: {heard} sends in {window} ticks " +
					$"(stacked 8×6 would have been {window / 48})");
				LogAssert.AreEqual(window / effective, heard,
					"An observer limited by both policies must hear exactly once per max(N, M) ticks.");

				// A near, in-cap observer is untouched by either.
				Connection near = Viewer(8);
				lod.BandObserver(near, 3f * 3f);
				LogAssert.AreEqual(1, entry.GetEffectiveInterval(near), "An in-cap, near observer stays at full rate.");
				LogAssert.IsTrue(entry.ShouldSendFramed(near, false, 1u), "Full rate means every send.");
			}
			finally
			{
				ObserverStreamingRegistry.Clear();
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void Entry_WithoutADistanceLod_UsesTheCapIntervalAlone()
		{
			GameObject go = new GameObject("NoLodProbe");
			try
			{
				NetworkSystemObject nob = go.AddComponent<NetworkSystemObject>();
				ObserverStreamingEntry entry = new ObserverStreamingEntry(nob, new MockCharacter(2), null);
				LogAssert.IsFalse(entry.HasDistanceLod, "No LOD was attached.");

				Connection viewer = Viewer(9);
				LogAssert.AreEqual(1, entry.GetEffectiveInterval(viewer), "Nothing limits an unlisted observer.");
				entry.SetInterval(viewer, 4);
				LogAssert.AreEqual(4, entry.GetEffectiveInterval(viewer), "The cap interval applies on its own.");
				entry.SetInterval(viewer, 1);
				LogAssert.AreEqual(1, entry.GetEffectiveInterval(viewer), "An interval of 1 removes the limit.");
			}
			finally
			{
				ObserverStreamingRegistry.Clear();
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		private sealed class MockCharacter : ICharacter
		{
			public MockCharacter(long id) => ID = id;
			public long ID { get; set; }
			public string Name => "MockCharacter";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Nucleus.Connections.Connection Owner => null;
			public Nucleus.Integrations.Unity.Systems.NetworkSystemObject NetworkObject => null;
			public Nucleus.Systems.NetworkSystem NetworkSystem => null;
			public HashSet<Nucleus.Connections.Connection> Observers { get; } = new HashSet<Nucleus.Connections.Connection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			/// <inheritdoc/>
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}
	}
}
