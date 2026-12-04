using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using FishMMO.Shared;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The town watch's shipped wiring: the Town Guard brain (valid, rescuing, with Provoke in its kit), the townsfolk brain
	/// fleeing instead of standing there, the catalogue handing guards the Town Guard brain, and the watch's place in the
	/// harm rule. EditMode only: it reads the assets through <see cref="AssetDatabase"/>.
	/// </summary>
	public class TownWatchAssetTests
	{
		private const string ArchetypeFolder = "Assets/FishMMO/Modules/NPCs/Templates/AI/Archetypes/";
		private const string TownGuardPath = ArchetypeFolder + "Town Guard.asset";
		private const string TownsfolkPath = ArchetypeFolder + "Civilian - Townsfolk.asset";
		private const string ProvokePath = "Assets/FishMMO/Modules/Abilities/Templates/Types/Utility/Provoke.asset";
		private const string CataloguePath = "Assets/Prefabs/Server/SceneServer/AIBrainCatalogue.asset";

		[Test]
		public void TheTownGuardBrain_IsValid_RescuesAndKnowsProvoke()
		{
			AIArchetypeTemplate guard = AssetDatabase.LoadAssetAtPath<AIArchetypeTemplate>(TownGuardPath);
			Assert.IsNotNull(guard, TownGuardPath);

			var problems = new List<string>();
			Assert.IsTrue(guard.Validate(problems), string.Join("\n", problems));
			Assert.IsInstanceOf<TownGuardAttackingState>(guard.AttackingState, "the rescuing attacking state");
			Assert.IsNotNull(guard.PatrolState, "a perimeter patrol needs a patrol state");
			Assert.IsNotNull(guard.ReturnHomeState, "giving up a chase walks it back to its post");

			AbilityTemplate provoke = AssetDatabase.LoadAssetAtPath<AbilityTemplate>(ProvokePath);
			Assert.IsNotNull(provoke, ProvokePath);
			CollectionAssert.Contains(guard.KitAbilities, provoke, "the taunt a rescue leads with");
		}

		[Test]
		public void TheTownsfolkBrain_FleesWhenHit()
		{
			AIArchetypeTemplate townsfolk = AssetDatabase.LoadAssetAtPath<AIArchetypeTemplate>(TownsfolkPath);
			Assert.IsNotNull(townsfolk, TownsfolkPath);

			var problems = new List<string>();
			Assert.IsTrue(townsfolk.Validate(problems), string.Join("\n", problems));
			Assert.IsInstanceOf<TownsfolkFleeState>(townsfolk.AttackingState, "a hit sends it running, not standing there");
			Assert.IsNotNull(townsfolk.ReturnHomeState, "it walks home once calm");
			Assert.LessOrEqual(townsfolk.AttackingState.LeashUpdateRate, 0f, "the flight ends itself; no leash evade mid-run");
		}

		[Test]
		public void TheCatalogue_GivesGuardsTheTownGuardBrain()
		{
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(CataloguePath);
			Assert.IsNotNull(catalogue, CataloguePath);
			Assert.AreSame(AssetDatabase.LoadAssetAtPath<AIArchetypeTemplate>(TownGuardPath), catalogue.TownGuardArchetype);
		}

		[Test]
		public void TheWatch_IsAskedAfterCompanions_AndBeforeFactions()
		{
			var order = new List<System.Type>();
			foreach (IHarmRelation relation in HarmRule.Relations)
			{
				order.Add(relation.GetType());
			}
			int watch = order.IndexOf(typeof(TownWatchHarmRelation));
			int companions = order.IndexOf(typeof(CompanionHarmRelation));
			int factions = order.FindIndex(t => t.Name == "FactionHarmRelation");

			Assert.GreaterOrEqual(watch, 0, "installed from its assembly attribute");
			Assert.Greater(watch, companions, "a guard is nobody's companion");
			if (factions >= 0)
			{
				Assert.Less(watch, factions, "the wanted status overrides the faction refusal");
			}
		}

		[Test]
		public void WithNobodyWanted_TheWatchHasNoSay()
		{
			int saved = TownWatch.LiveWanted;
			try
			{
				TownWatch.LiveWanted = 0;
				Assert.AreEqual(HarmJudgement.Undecided, new TownWatchHarmRelation().Judge(null, null), "the fast path touches neither side");
			}
			finally
			{
				TownWatch.LiveWanted = saved;
			}
		}

		[Test]
		public void AQuietWatch_JustKeepsTime()
		{
			var watch = new TownWatch();
			for (int i = 0; i < 90; i++)
			{
				watch.Tick(1f / 30f);
			}
			Assert.AreEqual(3d, watch.Now, 1e-4);
			Assert.AreEqual(0, watch.WardCount);
		}
	}
}
