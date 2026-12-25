using System;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.Staff
{
	/// <summary>
	/// The connected load harness (<c>/admin simulate &lt;count&gt; ... connected</c>): player characters on the players'
	/// step with no connection of their own, each fed input the server writes for it every tick, as a client's would arrive.
	/// </summary>
	[TestFixture]
	public class ConnectedSimulationTests
	{
		private const string StaffServer = "Assets/FishMMO/Modules/Staff/Server/";

		private static string Read(string file) => ProjectFiles.ReadAllText(StaffServer + file).Replace("\r\n", "\n");

		[Test]
		public void TheConnectedWord_IsParsed_AndNamedInTheReport()
		{
			Assert.IsTrue(StaffSystem.TryParseSimulationOptions("2500 300 connected".Split(' '), out int seconds, out StaffSystem.SimulatedSettings settings, out string problem), problem);
			Assert.AreEqual(300, seconds);
			Assert.IsTrue(settings.Connected);
			StringAssert.Contains("connected players", settings.Describe());
			Assert.IsTrue(StaffSystem.TryParseSimulationOptions("50".Split(' '), out _, out StaffSystem.SimulatedSettings plain, out _));
			Assert.IsFalse(plain.Connected, "off by default: walking NPC players");
		}

		[Test]
		public void APlayerItsInputNoLongerMoves_CountsAsStopped()
		{
			Assert.IsFalse(StaffSystem.IsStopped(1000u, 1003u), "the few ticks its queue holds");
			Assert.IsFalse(StaffSystem.IsStopped(1003u, 1000u));
			Assert.IsTrue(StaffSystem.IsStopped(1000u, 1100u));
			Assert.IsTrue(StaffSystem.IsStopped(KCCPlayer.NoTickAimOrigin, 1000u), "never stepped");
		}

		/// <summary>
		/// Harness characters must never reach the database: a negative id, and never in the online character maps the
		/// periodic save, the lease refresh and the session tokens read. They spawn with no controlling connection unless a simulated client (linked) has one for them, and the
		/// input writer is hooked up before the spawn, so the first tick already has input.
		/// </summary>
		[Test]
		public void HarnessCharacters_StayOutOfTheCharacterMaps()
		{
			string harness = Read("StaffSystem.ConnectedSimulation.cs");
			StringAssert.Contains("private const long HarnessCharacterIdBase = -1_000_000_000L;", harness);
			StringAssert.Contains("character.ID = HarnessCharacterIdBase - number;", harness);
			StringAssert.DoesNotContain("CharactersByID", harness);
			StringAssert.DoesNotContain("ConnectionCharacters", harness);
			StringAssert.DoesNotContain("SessionToken", harness);
			StringAssert.DoesNotContain("OnSpawnCharacter", harness);
			int spawn = harness.IndexOf("PersistentPool.Spawn(instance, client?.Connection, scene)", StringComparison.Ordinal);
			Assert.Greater(spawn, 0, "spawned with no controlling connection, or its own simulated client's (linked)");
			int writer = harness.IndexOf("prediction.ServerInput = player.Writer;", StringComparison.Ordinal);
			Assert.Greater(writer, 0, "the server writes its input");
			Assert.Less(writer, spawn, "the input writer is set before the spawn");
		}

		[Test]
		public void APlayerThatWalksIntoAGate_WalksOn()
		{
			string harness = Read("StaffSystem.ConnectedSimulation.cs");
			int tick = harness.IndexOf("private void Harness_OnPreTick()", StringComparison.Ordinal);
			Assert.Greater(tick, 0);
			int release = harness.IndexOf("player.Character.TeleporterName = string.Empty;", tick, StringComparison.Ordinal);
			Assert.Greater(release, tick);
			int input = harness.IndexOf("player.Input = data;", tick, StringComparison.Ordinal);
			Assert.Greater(input, 0, "the tick's input is written in the pre-tick");
			Assert.Less(release, input, "before its input for the tick");
		}

		[Test]
		public void TheSimulateRun_SpawnsAndReleasesConnectedPlayers()
		{
			string simulation = Read("StaffSystem.AdminCommands.Simulation.cs");
			StringAssert.Contains("? SpawnConnectedPlayer(batch.NetworkManager, target, batch.Origin, batch.Settings, number, batch.Run)", simulation);
			StringAssert.Contains("SendConnectedPlayersOff(run);", simulation, "a run's connected players go with it");
			StringAssert.Contains("int removed = ReleaseConnectedPlayers();", simulation, "simclear and shutdown remove them all");
		}

		/// <summary>
		/// A connected fighter casts by aiming only: an ability that launches a world object from its spawner along the camera
		/// rotation, needing no target to pick.
		/// </summary>
		[Test]
		public void AHarnessAttack_IsAnAimedProjectile_ThatNeedsNoTarget()
		{
			var prefab = new GameObject("harness attack object");
			var templates = new System.Collections.Generic.List<ScriptableObject>();
			try
			{
				AbilityTemplate Make(AbilitySpawnTarget spawnTarget, bool requiresTarget = false, bool withPrefab = true)
				{
					AbilityTemplate template = ScriptableObject.CreateInstance<AbilityTemplate>();
					templates.Add(template);
					template.AbilitySpawnTarget = spawnTarget;
					template.RequiresTarget = requiresTarget;
					template.AbilityObjectPrefab = withPrefab ? prefab : null;
					return template;
				}

				Assert.IsTrue(StaffSystem.IsHarnessAttack(Make(AbilitySpawnTarget.SpawnerWithCameraRotation)), "an aimed projectile");
				Assert.IsFalse(StaffSystem.IsHarnessAttack(Make(AbilitySpawnTarget.SpawnerWithCameraRotation, requiresTarget: true)), "one that needs a target picked");
				Assert.IsFalse(StaffSystem.IsHarnessAttack(Make(AbilitySpawnTarget.SpawnerWithCameraRotation, withPrefab: false)), "one that launches nothing");
				Assert.IsFalse(StaffSystem.IsHarnessAttack(Make(AbilitySpawnTarget.Self)), "one cast on the caster");
				Assert.IsFalse(StaffSystem.IsHarnessAttack(Make(AbilitySpawnTarget.Target)), "one placed at a target");
				Assert.IsFalse(StaffSystem.IsHarnessAttack(Make(AbilitySpawnTarget.Spawner)), "one not launched along the aim");

				PetAbilityTemplate pet = ScriptableObject.CreateInstance<PetAbilityTemplate>();
				templates.Add(pet);
				pet.AbilitySpawnTarget = AbilitySpawnTarget.SpawnerWithCameraRotation;
				pet.AbilityObjectPrefab = prefab;
				Assert.IsFalse(StaffSystem.IsHarnessAttack(pet), "a pet ability spawns no world object");
			}
			finally
			{
				foreach (ScriptableObject template in templates)
				{
					UnityEngine.Object.DestroyImmediate(template);
				}
				UnityEngine.Object.DestroyImmediate(prefab);
			}
		}
	}
}
