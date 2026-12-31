using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>What belongs to one player is hidden from every other, and cannot touch or be touched by them.</summary>
	[TestFixture]
	public class PrivateObjectsTests
	{
		private readonly List<GameObject> made = new List<GameObject>();
		private Connection ann, ben;
		private NetworkSystemObject annsBody, annsScout, bensBody, shopkeeper;

		[SetUp]
		public void SetUp()
		{
			PrivateObjects.Clear();
			ann = new Connection();
			ben = new Connection();
			annsBody = Object("Ann");
			annsScout = Object("Ann's scout");
			bensBody = Object("Ben");
			shopkeeper = Object("Shopkeeper");
			PrivateObjects.SetOwner(annsBody, ann);
			PrivateObjects.SetOwner(annsScout, ann);
			PrivateObjects.SetOwner(bensBody, ben);
		}

		[TearDown]
		public void TearDown()
		{
			PrivateObjects.Clear();
			foreach (GameObject go in made)
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
			made.Clear();
		}

		private NetworkSystemObject Object(string name)
		{
			var go = new GameObject(name);
			made.Add(go);
			return go.AddComponent<NetworkSystemObject>();
		}

		[Test]
		public void OnlyItsOwnerSeesIt()
		{
			Assert.IsFalse(PrivateObjects.HidesFrom(annsScout, ann));
			Assert.IsTrue(PrivateObjects.HidesFrom(annsScout, ben));
			Assert.IsTrue(PrivateObjects.HidesFrom(annsBody, ben));
			Assert.IsFalse(PrivateObjects.HidesFrom(shopkeeper, ben), "Nobody's is everybody's.");
		}

		[Test]
		public void TwoPlayersThings_AreApart_AndTheShopkeeperServesBoth()
		{
			Assert.IsTrue(PrivateObjects.AreApart(annsScout, bensBody));
			Assert.IsFalse(PrivateObjects.AreApart(annsScout, annsBody));
			Assert.IsFalse(PrivateObjects.AreApart(shopkeeper, bensBody));
			Assert.IsFalse(PrivateObjects.AreApart(bensBody, shopkeeper));
		}

		[Test]
		public void GivenBack_ItIsEverybodysAgain()
		{
			PrivateObjects.SetOwner(annsScout, null);
			Assert.IsFalse(PrivateObjects.HidesFrom(annsScout, ben), "A pooled object used again must not arrive as somebody's.");
			PrivateObjects.SetOwner(annsBody, null);
			PrivateObjects.SetOwner(bensBody, null);
			Assert.IsTrue(PrivateObjects.IsEmpty);
		}

		[Test]
		public void NoHarm_AndNoEnmity_BetweenTwoPlayersThings()
		{
			var relation = new PrivateObjectHarmRelation();
			var scout = new StubCharacter { ID = 1, NetworkObject = annsScout };
			var annHerself = new StubCharacter { ID = 2, NetworkObject = annsBody };
			var stranger = new StubCharacter { ID = 3, NetworkObject = bensBody };

			Assert.AreEqual(HarmJudgement.Refuse, relation.Judge(scout, stranger));
			Assert.AreEqual(HarmJudgement.Refuse, relation.Judge(stranger, scout));
			Assert.AreEqual(HarmJudgement.Undecided, relation.Judge(scout, annHerself), "Her own scout fights her as ever.");
			Assert.IsTrue(relation.TryResolveAlliance(scout, stranger, out FactionAllianceLevel level));
			Assert.AreEqual(FactionAllianceLevel.Neutral, level);
			Assert.IsFalse(relation.TryResolveAlliance(scout, annHerself, out _));
		}

		[Test]
		public void TheRelation_IsInstalled_AheadOfTheOthers()
		{
			int at = -1, index = 0, earliest = int.MaxValue;
			foreach (IHarmRelation relation in HarmRule.Relations)
			{
				if (relation is PrivateObjectHarmRelation)
				{
					at = index;
				}
				earliest = Mathf.Min(earliest, relation.Order);
				++index;
			}
			Assert.AreEqual(0, at, "Asked first.");
			Assert.AreEqual(PrivateObjectHarmRelation.RelationOrder, earliest);
		}
	}
}
