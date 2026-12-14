using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Wildlife stands outside the factions. The wildlife prefabs were cloned from "an orc", race included, so a deer took the
	/// orcs' standing: an Enemy to anyone hostile to orcs, out of reach of Dispel's cleanse, a target for guards, and a kill
	/// that cost standing with the orcs and their allies.
	/// </summary>
	[TestFixture]
	public class FactionWildlifeStandingTests
	{
		private readonly List<GameObject> temporaries = new List<GameObject>();
		private readonly List<Object> created = new List<Object>();
		private readonly List<ICachedObject> cached = new List<ICachedObject>();

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject temporary in temporaries)
			{
				if (temporary != null) Object.DestroyImmediate(temporary);
			}
			temporaries.Clear();
			foreach (ICachedObject entry in cached)
			{
				entry.RemoveFromCache();
			}
			cached.Clear();
			foreach (Object asset in created)
			{
				if (asset != null) Object.DestroyImmediate(asset);
			}
			created.Clear();
			FactionTemplate.InvalidateStartingRaces();
			FactionRelations.Invalidate();
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private T NewCharacter<T>(string name, long id) where T : BaseCharacter
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			GameObject host = new GameObject(name);
			host.SetActive(false);
			temporaries.Add(host);
			T character = host.AddComponent<T>();
			character.ID = id;
			return character;
		}

		private static FactionController FactionsOf(ICharacter character)
		{
			FactionController factions = ((Component)character).GetComponent<FactionController>();
			if (factions == null)
			{
				factions = ((Component)character).gameObject.AddComponent<FactionController>();
			}
			factions.InitializeOnce(character);
			return factions;
		}

		private T NewCached<T>(string name) where T : ScriptableObject, ICachedObject
		{
			T asset = ScriptableObject.CreateInstance<T>();
			asset.name = name;
			asset.AddToCache(name);
			created.Add(asset);
			cached.Add(asset);
			return asset;
		}

		[Test]
		public void AnOrcRaceAnimal_IsNeutral_NotTheOrcsEnemy()
		{
			RaceTemplate orc = NewCached<RaceTemplate>("WildlifeStanding_OrcRace");
			FactionTemplate orcs = ScriptableObject.CreateInstance<FactionTemplate>();
			orcs.name = "WildlifeStanding_Orcs";
			orcs.StartingRaces = new List<RaceTemplate> { orc };
			orcs.AddToCache(orcs.name);
			created.Add(orcs);
			cached.Add(orcs);
			FactionTemplate.InvalidateStartingRaces();
			Assert.AreSame(orcs, FactionTemplate.InitialFor(orc), "precondition: orcs fight for the orcs' faction");

			PlayerCharacter player = NewCharacter<PlayerCharacter>("WildlifeStandingPlayer", 9401);
			FactionController playerFactions = FactionsOf(player);
			const int Hostile = -8000;
			playerFactions.SetFaction(orcs.ID, Hostile, skipEvent: true);

			NPC animal = NewCharacter<NPC>("WildlifeStandingDeer", -9402);
			animal.SetRaceTemplateOnSpawn(orc);
			FactionController animalFactions = FactionsOf(animal);

			Assert.AreEqual(FactionAllianceLevel.Enemy, playerFactions.GetAllianceLevel(animalFactions),
				"precondition: an orc-race NPC is the enemy of a player hostile to the orcs");
			playerFactions.AdjustFaction(animalFactions, 0.1f, 0.1f);
			int afterOrcKill = playerFactions.GetStanding(orcs);
			Assert.Less(afterOrcKill, Hostile, "precondition: killing an orc costs standing with the orcs");

			WildlifeTemplate deer = ScriptableObject.CreateInstance<WildlifeTemplate>();
			deer.Role = WildlifeRole.Prey;
			created.Add(deer);
			animal.Wildlife = deer;

			Assert.AreEqual(FactionAllianceLevel.Neutral, playerFactions.GetStandingAllianceLevel(animalFactions),
				"wildlife stands outside the factions, whatever race it was cloned with");
			Assert.AreEqual(FactionAllianceLevel.Neutral, playerFactions.GetAllianceLevel(animalFactions),
				"and is not anyone's enemy until a toggle says so");

			TargetAllianceCondition cleanse = new TargetAllianceCondition
			{
				ApplyToSelf = true, ApplyToEnemy = false, ApplyToNeutral = true, NeutralPlayersOnly = false, ApplyToAllies = true,
			};
			Assert.IsTrue(cleanse.Passes(playerFactions.GetAllianceLevel(animalFactions), playerFactions.GetStandingAllianceLevel(animalFactions), false),
				"Dispel's cleanse reaches it");

			int rows = playerFactions.Factions.Count;
			playerFactions.AdjustFaction(animalFactions, 0.1f, 0.1f);
			Assert.AreEqual(afterOrcKill, playerFactions.GetStanding(orcs), "hunting it costs no standing with the orcs");
			Assert.AreEqual(rows, playerFactions.Factions.Count, "nor with anyone else");
		}
	}
}
