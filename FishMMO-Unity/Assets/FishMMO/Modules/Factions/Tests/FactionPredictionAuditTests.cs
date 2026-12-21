using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Systems;
using Nucleus.Integrations.Unity.Systems;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Regression guards for the defects found by the prediction-pipeline audit. Each
	/// test names the defect it pins and failed against the code as it was before the fix.
	/// </summary>
	[TestFixture]
	public class FactionPredictionAuditTests
	{
		private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

		// ── 10. NPC factions: derived from the race's faction, not sent; pet rosters were discarded ──

		/// <summary>
		/// A race with its own faction, and two other factions of the same kin: one close by in affinity space (allied), one
		/// at the far corner (hostile). Every template is cached; <see cref="Release"/> takes them out again.
		/// </summary>
		private static RaceTemplate MakeRace(string name, List<UnityEngine.Object> assets, out FactionTemplate own, out FactionTemplate alliedFaction, out FactionTemplate hostileFaction)
		{
			FactionKinTemplate kin = ScriptableObject.CreateInstance<FactionKinTemplate>();
			kin.name = name + "_Kin";
			assets.Add(kin);

			RaceTemplate race = ScriptableObject.CreateInstance<RaceTemplate>();
			race.name = name + "_Race";
			race.AddToCache(race.name); assets.Add(race);

			own = MakeFaction(name + "_Own", kin, Vector3Int.zero, assets);
			// The race's own faction is the faction's to name (it was RaceTemplate.InitialFaction).
			own.StartingRaces = new List<RaceTemplate> { race };
			alliedFaction = MakeFaction(name + "_Allied", kin, new Vector3Int(10, 0, 0), assets);
			hostileFaction = MakeFaction(name + "_Hostile", kin, new Vector3Int(-100, -100, -100), assets);
			FactionTemplate.InvalidateStartingRaces();
			FactionRelations.Invalidate();
			return race;
		}

		private static FactionTemplate MakeFaction(string name, FactionKinTemplate kin, Vector3Int affinity, List<UnityEngine.Object> assets)
		{
			FactionTemplate faction = ScriptableObject.CreateInstance<FactionTemplate>();
			faction.name = name;
			faction.Kin = kin;
			faction.Affinity = affinity;
			faction.AddToCache(faction.name);
			assets.Add(faction);
			return faction;
		}

		/// <summary>Takes the cached templates out of the cache, then destroys everything.</summary>
		private static void Release(List<UnityEngine.Object> assets)
		{
			foreach (UnityEngine.Object asset in assets)
			{
				if (asset is ICachedObject cached && asset != null) cached.RemoveFromCache();
			}
			foreach (UnityEngine.Object asset in assets) UnityEngine.Object.DestroyImmediate(asset);
			FactionTemplate.InvalidateStartingRaces();
			FactionRelations.Invalidate();
		}

		/// <summary>
		/// An NPC's standings are a pure function of immutable template data, so the race travels — which
		/// a spawner may have overridden server-side — and the receiver rebuilds the roster itself instead
		/// of being told it.
		/// </summary>
		[Test]
		public void NpcFactions_AreRebuiltFromTheRace_AndTheRaceOverrideTravels()
		{
			GameObject writerGo = new GameObject("FactionWriter");
			GameObject readerGo = new GameObject("FactionReader");
			List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
			try
			{
				RaceTemplate race = MakeRace("Audit_Npc", assets, out FactionTemplate own, out FactionTemplate allied, out FactionTemplate hostile);

				// Real NPCs: every character gets the faction part at wake, and the race is the NPC's own.
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
				NPC writerNpc = writerGo.AddComponent<NPC>();
				NPC readerNpc = readerGo.AddComponent<NPC>();
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
				// What BaseCharacter.Awake does in play (an edit-mode AddComponent runs no Awake).
				AttachParts(writerNpc);
				AttachParts(readerNpc);

				FactionController source = writerGo.GetComponent<FactionController>();
				LogAssert.IsTrue(source != null, "Every character carries the faction part.");
				writerNpc.SetRaceTemplateOnSpawn(race);   // what NPCSpawnableSettings.FactionOverride does

				LogAssert.IsTrue(source.FactionsAreTemplateDerived, "An NPC roster is derived.");
				LogAssert.AreEqual(0, source.Factions.Count, "An NPC holds no rows: every standing is its faction's relation.");
				LogAssert.AreSame(own, source.OwnFaction, "It fights for its race's faction once the race is set.");
				LogAssert.AreEqual(FactionAllianceLevel.Enemy, FactionController.GetAllianceLevelForStanding(source.GetStanding(hostile)),
					"Hostile relations follow the race.");
				LogAssert.AreEqual(FactionAllianceLevel.Ally, FactionController.GetAllianceLevelForStanding(source.GetStanding(allied)),
					"Allied relations follow the race.");

				// The reader's NPC has no race yet: no faction.
				FactionController target = readerGo.GetComponent<FactionController>();
				LogAssert.IsNull(target.OwnFaction, "The reader starts with nothing.");

				/* The race travels with the NPC itself; the faction state carries only the derived flag (and an allegiance,
				 * when a spawner swore one), so with the race in place the receiver builds the same roster on its own. */
				readerNpc.SetRaceTemplateOnSpawn(race);

				LogAssert.IsTrue(target.FactionsAreTemplateDerived, "The receiver rebuilds rather than being told.");
				LogAssert.AreEqual(race.ID, target.RaceTemplate.ID, "The faction part judges by the NPC's race.");
				LogAssert.AreSame(source.OwnFaction, target.OwnFaction, "Both peers judge it as one faction.");
				LogAssert.AreEqual(source.GetStanding(allied), target.GetStanding(allied), "Both peers derive the same standings...");
				LogAssert.AreEqual(source.GetStanding(hostile), target.GetStanding(hostile), "...including which factions are hostile.");
				LogAssert.AreEqual(0, target.Factions.Count, "And it holds no rows to be sent.");
			}
			finally
			{
				Release(assets);
				UnityEngine.Object.DestroyImmediate(writerGo);
				UnityEngine.Object.DestroyImmediate(readerGo);
			}
		}

		/// <summary>
		/// A pet's roster is copied from its owner and cannot be derived from any template, so it
		/// travels — and must survive arrival. Installing it through <c>SetFaction</c>, which refuses
		/// to move an NPC's standing, dropped every entry on the floor: a pet is an NPC, so the guard
		/// always fired. The copy and the read install through the restore path instead.
		/// </summary>
		[Test]
		public void PetFactionRoster_CopiedFromItsOwner_SurvivesArrivalOnAnNpc()
		{
			GameObject ownerGo = new GameObject("FactionOwner");
			GameObject serverPetGo = new GameObject("FactionPetServer");
			GameObject clientPetGo = new GameObject("FactionPetClient");
			List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
			try
			{
				RaceTemplate race = MakeRace("Audit_Pet", assets, out FactionTemplate own, out FactionTemplate allied, out FactionTemplate hostile);

				FactionController ownerFactions = ownerGo.AddComponent<FactionController>();
				ownerFactions.InitializeOnce(new MockCharacter());
				// A bare character has no race: sworn to the faction, it stands for a player of that race.
				ownerFactions.SetAllegiance(own);
				ownerFactions.SetFaction(allied.ID, FactionTemplate.Maximum);
				ownerFactions.SetFaction(hostile.ID, FactionTemplate.Minimum);

				// Both ends are real pets: a Pet is an NPC, which is why the old guard always fired.
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
				Pet serverPet = serverPetGo.AddComponent<Pet>();
				Pet clientPet = clientPetGo.AddComponent<Pet>();
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
				AttachParts(serverPet);
				AttachParts(clientPet);

				FactionController serverFactions = serverPetGo.GetComponent<FactionController>();
				// Not LogAssert.IsNotNull: that helper stringifies the object, which reads network
				// state an unspawned behaviour does not have.
				LogAssert.IsTrue(serverFactions != null, "A pet gets the faction part at wake.");
				serverPet.SetRaceTemplateOnSpawn(race);
				LogAssert.IsTrue(serverFactions.FactionsAreTemplateDerived,
					"An NPC seeds a derived roster from its race as soon as it is assembled.");

				serverFactions.CopyFrom(ownerFactions);          // what PetSystem does before the spawn
				LogAssert.IsFalse(serverFactions.FactionsAreTemplateDerived,
					"A copied roster is owned state and must travel.");
				LogAssert.AreSame(own, serverFactions.BaselineFaction, "A pet's unearned standings are its owner's baseline's.");

				LogAssert.AreEqual(2, serverFactions.Factions.Count,
					"A pet must hold the standings its owner handed it, or there is nothing for it to send.");
				LogAssert.AreEqual(FactionRelations.BaselineStanding(own, own), serverFactions.GetStanding(own),
					"An unearned standing is derived from that baseline.");

				/* What a receiving pet installs: the observers' layer carries each row's sign, and an observer installs it
				 * as the stand-in past the neutral band through the restore path, which skips the NPC guard. */
				FactionController clientFactions = clientPetGo.GetComponent<FactionController>();
				LogAssert.IsTrue(clientFactions.Character as NPC != null,
					"A pet is an NPC; SetFaction would refuse every entry.");

				// And the guard the restore path bypasses is still in force for gameplay adjustments.
				int held = serverFactions.Factions[hostile.ID].Value;
				serverFactions.SetFaction(hostile.ID, FactionTemplate.Maximum);
				LogAssert.AreEqual(held, serverFactions.Factions[hostile.ID].Value,
					"An NPC still refuses a gameplay faction adjustment.");
			}
			finally
			{
				Release(assets);
				UnityEngine.Object.DestroyImmediate(ownerGo);
				UnityEngine.Object.DestroyImmediate(serverPetGo);
				UnityEngine.Object.DestroyImmediate(clientPetGo);
			}
		}


		private sealed class MockCharacter : ICharacter
		{
			public long ID { get; set; } = 77;
			public string Name => "MockCharacter";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Connection Owner => null;
			public NetworkSystemObject NetworkObject => null;
			public NetworkSystem NetworkSystem => null;
			public HashSet<Connection> Observers { get; } = new HashSet<Connection>();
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

		/// <summary>Attaches and initialises a character's declared parts, as <c>BaseCharacter.Awake</c> does in play.</summary>
		private static void AttachParts(BaseCharacter character)
		{
			CharacterParts.Attach(character);
			foreach (ICharacterPart part in character.GetComponents<ICharacterPart>())
			{
				(part as ICharacterBehaviour)?.InitializeOnce(character);
			}
		}
	}
}
