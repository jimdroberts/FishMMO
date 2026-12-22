using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The brain host as the adapter of the AI LOD tier tables: a brain gets a row in the table of its tier once the Core
	/// world is attached, loses it when it leaves, falls back on its own scheduling past the capacity, follows the pass's
	/// tier changes through its own transition, and never changes the tables while the Core world ticks.
	/// </summary>
	/// <remarks>
	/// Edit-mode orcs prepared by a host with no network manager, as <see cref="NPCPackTests"/> does; the Core world is a
	/// bare one attached by hand. Nothing here steps a body or runs a pipeline: those need a NavMesh and a live server.
	/// </remarks>
	[TestFixture]
	public class AIBrainHostTierTests
	{
		private const string ORC = "Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc.prefab";

		private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

		[TearDown]
		public void DestroyCreated()
		{
			foreach (UnityEngine.Object o in created)
			{
				if (o != null)
				{
					UnityEngine.Object.DestroyImmediate(o);
				}
			}
			created.Clear();
			AggressionDispatcher.Clear();
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private static AIBrainHost NewHost()
		{
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogueYaml.CataloguePath));
			Assert.IsNotNull(catalogue, $"no brain catalogue at {BrainCatalogueYaml.CataloguePath}");
			catalogue.Invalidate();
			return new AIBrainHost(null, catalogue);
		}

		private AIController PrepareOrc(AIBrainHost host)
		{
			GameObject instance = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(ORC)));
			created.Add(instance);
			NPC npc = instance.GetComponent<NPC>();
			BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.GameObject), flags).SetValue(npc, instance);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.Transform), flags).SetValue(npc, instance.transform);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.NetworkObject), flags).SetValue(npc, instance.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>());
			AIController brain = host.Prepare(npc, Vector3.zero);
			Assert.IsNotNull(brain);
			Assert.IsNotNull(brain.LodSettings, "the orc's archetype has LOD settings (AILodAssignmentTests)");
			return brain;
		}

		private static bool TryRowOf(AIBrainHost host, AIController brain, out Table table, out int row)
		{
			table = null;
			row = -1;
			foreach (Table candidate in host.Lod.Tables.All)
			{
				for (int b = 0; b < candidate.BlockCount; b++)
				{
					Span<BrainRef> refs = candidate.Column<BrainRef>(b);
					for (int i = 0; i < refs.Length; i++)
					{
						if (refs[i].Index == brain.BrainIndex)
						{
							table = candidate;
							row = b * candidate.RowsPerBlock + i;
							return true;
						}
					}
				}
			}
			return false;
		}

		[Test]
		public void BrainsWithoutACoreWorld_ScheduleThemselves_AndGetRowsWhenOneIsAttached()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController a = PrepareOrc(host);
			AIController b = PrepareOrc(host);
			Assert.AreEqual(2, host.Count);
			Assert.IsFalse(host.Scheduled);
			Assert.AreEqual(2, host.LegacyCount, "no Core world: every brain ticks with its own counters");

			var world = new FishMMO.Core.World();
			Assert.IsTrue(host.AttachScheduler(world, new ViewerFeed(8), null, 8));
			Assert.AreEqual(2, host.ScheduledCount);
			Assert.AreEqual(0, host.LegacyCount, "attached: both brains are rows now, and nothing ticks them twice");
			Assert.IsTrue(world.TryGetResource(out AiLodState state) && ReferenceEquals(state, host.Lod));

			foreach (AIController brain in new[] { a, b })
			{
				Assert.That(brain.BrainIndex, Is.GreaterThanOrEqualTo(0));
				Assert.IsTrue(TryRowOf(host, brain, out Table table, out int row));
				Assert.AreEqual((int)brain.CurrentLodTier, host.Lod.TierOf(table), "the row is in its brain's tier table");
				BrainCadence cadence = table.Cell<BrainCadence>(row);
				Assert.AreEqual(brain.StaggerID, cadence.Stagger);
				Assert.AreEqual(brain.TicksPerAiUpdate * brain.LodSettings.GetTickInterval(AILodTier.Nearby), cadence.NearbyPeriod);
				BrainLodBands bands = table.Cell<BrainLodBands>(row);
				Assert.AreEqual(brain.LodSettings.FarDistanceSqr, bands.FarSqr);
				Assert.AreEqual(0, table.Cell<BrainLod>(row).Measured, "unmeasured until the first pass");
			}

			host.RetireBrain(a);
			Assert.AreEqual(1, host.Count);
			Assert.AreEqual(1, host.ScheduledCount, "a retired brain's row goes with it");
			Assert.AreEqual(-1, a.BrainIndex);
			Assert.AreEqual(1, world.EntityCount, "and its row entity is destroyed");
		}

		[Test]
		public void PastTheCapacity_ABrainSchedulesItself()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			PrepareOrc(host);
			PrepareOrc(host);
			Assert.IsTrue(host.AttachScheduler(new FishMMO.Core.World(), new ViewerFeed(8), null, 1));
			Assert.AreEqual(1, host.ScheduledCount);
			Assert.AreEqual(1, host.LegacyCount, "the brain with no room keeps its own scheduling rather than not ticking");
			PrepareOrc(host);
			Assert.AreEqual(2, host.LegacyCount);
			Assert.AreEqual(3, host.Count);
		}

		[Test]
		public void APassesTierChange_RunsTheBrainsOwnTransition()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareOrc(host);
			var world = new FishMMO.Core.World();
			var feed = new ViewerFeed(8) { Known = true };
			Assert.IsTrue(host.AttachScheduler(world, feed, null, 8));
			Assert.AreEqual(AILodTier.Active, brain.CurrentLodTier, "unmeasured at its spawn: Active");

			// Nobody in the scene: the pass moves the row to Dormant, and the host hands the brain that tier.
			AiLodSystem.RunPass(host.Lod, world.Tables);
			world.Tables.Playback();
			Assert.IsTrue(TryRowOf(host, brain, out Table table, out _));
			Assert.AreEqual((int)BrainTier.Dormant, host.Lod.TierOf(table));
			Assert.AreEqual(AILodTier.Active, brain.CurrentLodTier, "not yet: the transition runs on the host's tick");
			host.ApplyTierChanges();
			Assert.AreEqual(AILodTier.Dormant, brain.CurrentLodTier);
			Assert.AreEqual(0, host.Lod.Changes.Count, "drained");

			// A player beside it: back to Active.
			Vector3 at = brain.transform.position;
			feed.Add(at.x + 5f, at.y, at.z, 0);
			AiLodSystem.RunPass(host.Lod, world.Tables);
			world.Tables.Playback();
			host.ApplyTierChanges();
			Assert.AreEqual(AILodTier.Active, brain.CurrentLodTier);
		}

		[Test]
		public void InsideACoreTick_RowsAreQueued_NotChanged()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController a = PrepareOrc(host);
			var world = new FishMMO.Core.World();
			Assert.IsTrue(host.AttachScheduler(world, new ViewerFeed(8), null, 8));
			var scheduler = new SystemScheduler(world);
			AIController prepared = null;
			scheduler.Add(new Callback(() =>
			{
				// Immediate table changes throw while the world ticks; these must not.
				host.RetireBrain(a);
				prepared = PrepareOrc(host);
			}));

			Assert.DoesNotThrow(() => scheduler.Tick(new TickContext(1, 0d, 1f / 30f, true)));
			Assert.AreEqual(1, host.Count);
			Assert.AreEqual(0, host.ScheduledCount, "the retired row went at the phase end; the new one waits for the host");
			host.FlushPendingRows();
			Assert.AreEqual(1, host.ScheduledCount);
			Assert.IsTrue(TryRowOf(host, prepared, out _, out _));
			Assert.AreEqual(1, world.EntityCount);
		}

		private sealed class Callback : GameSystem
		{
			private readonly Action action;

			public Callback(Action action)
			{
				this.action = action;
			}

			public override SystemPhase Phase => SystemPhase.Death;

			public override void Update(FishMMO.Core.World world, in TickContext tick) => action();
		}
	}
}
