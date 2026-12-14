using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using FishMMO.Server.Implementation.World.SceneServer;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The respawn choice for a bind point in a town that changes hands (<see cref="SettlementRespawn.Choose"/>): kept in a
	/// friendly or sacked town or a scene this server does not hold, else the nearest accepting town in the current scene,
	/// else the race's starting location. Plus the respawn point name parse and the lines the player is sent.
	/// </summary>
	[TestFixture]
	public class SettlementRespawnTests
	{
		private const string World = "Respawn World";
		private const string Elsewhere = "Respawn Elsewhere";

		// Three towns along the x axis, 1000 m apart; the player died near Bree.
		private static readonly SettlementSite Ashford = new SettlementSite(0x0000a001, POIType.Town, "orc", "Ashford", new Vector3(0f, 0f, 0f), 80f);
		private static readonly SettlementSite Bree = new SettlementSite(0x0000b002, POIType.Village, "human", "Bree", new Vector3(1000f, 0f, 0f), 60f);
		private static readonly SettlementSite Carrow = new SettlementSite(unchecked((int)0xc0000003u), POIType.City, "elf", "Carrow", new Vector3(2000f, 0f, 0f), 120f);

		private static readonly Vector3 DiedAt = new Vector3(1100f, 0f, 0f);

		private static SettlementRespawnPoint PointOf(SettlementSite site)
		{
			return new SettlementRespawnPoint(site.SiteId, $"{site.OriginalName} Respawn [{(uint)site.SiteId:x8}]",
				site.Centre + new Vector3(5f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
		}

		/// <summary>A query in <see cref="World"/>, bound in Ashford, with the given access per town name; every town held.</summary>
		private static SettlementRespawnQuery Query(Dictionary<string, SettlementAccessLevel> access, Dictionary<string, SettlementCondition> conditions = null)
		{
			List<SettlementSite> sites = new List<SettlementSite> { Ashford, Bree, Carrow };
			return new SettlementRespawnQuery
			{
				BindSceneName = World,
				BindPosition = Ashford.Centre + new Vector3(10f, 25f, -10f),
				BindSceneSites = sites,
				CurrentSceneName = World,
				PlayerPosition = DiedAt,
				CurrentSceneSites = sites,
				ConditionOf = (scene, site) => conditions != null && conditions.TryGetValue(site.OriginalName, out SettlementCondition c) ? c : SettlementCondition.Held,
				AccessOf = (scene, site) => access.TryGetValue(site.OriginalName, out SettlementAccessLevel a) ? a : SettlementAccessLevel.Full,
				RespawnPoints = new List<SettlementRespawnPoint> { PointOf(Ashford), PointOf(Bree), PointOf(Carrow) },
				StartPoints = new List<SettlementStartPoint>
				{
					new SettlementStartPoint("Zed Scene", "Orc Start Z", new Vector3(1f, 2f, 3f), Quaternion.identity, new[] { "Orc" }),
					new SettlementStartPoint("Alpha Scene", "Orc Start A", new Vector3(4f, 5f, 6f), Quaternion.identity, new[] { "Orc", "Goblin" }),
					new SettlementStartPoint("Alpha Scene", "Human Start", new Vector3(7f, 8f, 9f), Quaternion.identity, new[] { "Human" }),
				},
				PlayerRaceName = "Orc",
			};
		}

		private static Dictionary<string, SettlementAccessLevel> Access(SettlementAccessLevel ashford, SettlementAccessLevel bree, SettlementAccessLevel carrow)
		{
			return new Dictionary<string, SettlementAccessLevel> { ["Ashford"] = ashford, ["Bree"] = bree, ["Carrow"] = carrow };
		}

		[Test]
		public void BindInAFriendlyTown_KeepsTheBindPoint()
		{
			foreach (SettlementAccessLevel level in new[] { SettlementAccessLevel.Full, SettlementAccessLevel.Surcharged })
			{
				SettlementRespawnChoice choice = SettlementRespawn.Choose(Query(Access(level, SettlementAccessLevel.Full, SettlementAccessLevel.Full)));
				LogAssert.AreEqual(SettlementRespawnReason.BindTownAccepts, choice.Reason, $"{level} serves, so it takes the player back");
				LogAssert.IsFalse(choice.Redirected);
			}
		}

		[Test]
		public void BindInAHostileTown_GoesToTheNearestAcceptingTown()
		{
			SettlementRespawnChoice choice = SettlementRespawn.Choose(Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Surcharged, SettlementAccessLevel.Full)));
			LogAssert.AreEqual(SettlementRespawnReason.NearestAcceptingTown, choice.Reason);
			LogAssert.IsTrue(choice.Redirected);
			LogAssert.AreSame(Ashford, choice.RefusingSite, "the refusing town is the bind point's");
			LogAssert.AreSame(Bree, choice.ChosenSite, "Bree is nearest the body, and a surcharge still accepts");
			LogAssert.AreEqual(World, choice.SceneName);
			LogAssert.AreEqual(PointOf(Bree).Position, choice.Position, "at the town's respawn point");
			LogAssert.AreEqual(PointOf(Bree).Rotation, choice.Rotation);
		}

		[Test]
		public void TheNearestTown_SkipsRefusingAndSackedTowns()
		{
			SettlementRespawnChoice refused = SettlementRespawn.Choose(Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Refused, SettlementAccessLevel.Full)));
			LogAssert.AreSame(Carrow, refused.ChosenSite, "Bree refuses too, so Carrow");

			SettlementRespawnChoice sacked = SettlementRespawn.Choose(Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Full, SettlementAccessLevel.Full),
				new Dictionary<string, SettlementCondition> { ["Bree"] = SettlementCondition.Sacked }));
			LogAssert.AreSame(Carrow, sacked.ChosenSite, "a sacked town has nobody to take the player in");
		}

		[Test]
		public void ATownWithoutARespawnPoint_IsNotChosen()
		{
			SettlementRespawnQuery query = Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Full, SettlementAccessLevel.Full));
			query.RespawnPoints = new List<SettlementRespawnPoint> { PointOf(Ashford), PointOf(Carrow) };
			LogAssert.AreSame(Carrow, SettlementRespawn.Choose(query).ChosenSite);
		}

		[Test]
		public void NoTownAccepts_GoesToTheRaceStartingLocation()
		{
			SettlementRespawnQuery query = Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Refused, SettlementAccessLevel.Refused));
			SettlementRespawnChoice choice = SettlementRespawn.Choose(query);
			LogAssert.AreEqual(SettlementRespawnReason.RaceStartingLocation, choice.Reason);
			LogAssert.IsTrue(choice.Redirected);
			LogAssert.AreEqual("Alpha Scene", choice.SceneName, "none in this scene: the first by scene name, then spawner name");
			LogAssert.AreEqual("Orc Start A", choice.StartName);
			LogAssert.AreEqual(new Vector3(4f, 5f, 6f), choice.Position);

			// A start in the current scene wins over every other scene, nearest first.
			List<SettlementStartPoint> starts = new List<SettlementStartPoint>(query.StartPoints)
			{
				new SettlementStartPoint(World, "Orc Start Far", new Vector3(5000f, 0f, 0f), Quaternion.identity, new[] { "Orc" }),
				new SettlementStartPoint(World, "Orc Start Near", new Vector3(1200f, 0f, 0f), Quaternion.identity, new[] { "Orc" }),
				new SettlementStartPoint(World, "Human Start Here", new Vector3(1100f, 0f, 0f), Quaternion.identity, new[] { "Human" }),
			};
			query.StartPoints = starts;
			choice = SettlementRespawn.Choose(query);
			LogAssert.AreEqual(World, choice.SceneName);
			LogAssert.AreEqual("Orc Start Near", choice.StartName, "only starts that allow the player's race");
		}

		[Test]
		public void NoTownAndNoStart_KeepsTheBindPoint()
		{
			SettlementRespawnQuery query = Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Refused, SettlementAccessLevel.Refused));
			query.PlayerRaceName = "Kobold";
			SettlementRespawnChoice choice = SettlementRespawn.Choose(query);
			LogAssert.AreEqual(SettlementRespawnReason.NowhereElse, choice.Reason);
			LogAssert.IsFalse(choice.Redirected);
			LogAssert.AreSame(Ashford, choice.RefusingSite);
		}

		[Test]
		public void BindInASackedTown_KeepsTheBindPoint()
		{
			SettlementRespawnChoice choice = SettlementRespawn.Choose(Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Full, SettlementAccessLevel.Full),
				new Dictionary<string, SettlementCondition> { ["Ashford"] = SettlementCondition.Sacked }));
			LogAssert.AreEqual(SettlementRespawnReason.BindTownSacked, choice.Reason, "nobody is there to refuse the player");
			LogAssert.IsFalse(choice.Redirected);
		}

		[Test]
		public void BindInAnotherSceneNotLoadedHere_KeepsTheBindPoint()
		{
			SettlementRespawnQuery query = Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Full, SettlementAccessLevel.Full));
			query.BindSceneName = Elsewhere;
			query.BindSceneSites = null;
			SettlementRespawnChoice choice = SettlementRespawn.Choose(query);
			LogAssert.AreEqual(SettlementRespawnReason.BindSceneNotHere, choice.Reason);
			LogAssert.IsFalse(choice.Redirected);
		}

		[Test]
		public void BindInAnotherLoadedScene_IsJudged_AndTheCurrentSceneOffersTheTowns()
		{
			SettlementSite faraway = new SettlementSite(0x0000f00f, POIType.Town, "orc", "Faraway", new Vector3(-9000f, 0f, -9000f), 50f);
			SettlementRespawnQuery query = Query(new Dictionary<string, SettlementAccessLevel> { ["Faraway"] = SettlementAccessLevel.Refused, ["Ashford"] = SettlementAccessLevel.Full });
			query.BindSceneName = Elsewhere;
			query.BindSceneSites = new List<SettlementSite> { faraway };
			query.BindPosition = faraway.Centre;
			SettlementRespawnChoice choice = SettlementRespawn.Choose(query);
			LogAssert.AreEqual(SettlementRespawnReason.NearestAcceptingTown, choice.Reason);
			LogAssert.AreSame(faraway, choice.RefusingSite);
			LogAssert.AreSame(Bree, choice.ChosenSite, "the nearest accepting town where the player is");
			LogAssert.AreEqual(World, choice.SceneName);
		}

		[Test]
		public void ABindPointOutsideEveryTown_IsKept()
		{
			SettlementRespawnQuery query = Query(Access(SettlementAccessLevel.Refused, SettlementAccessLevel.Refused, SettlementAccessLevel.Refused));
			query.BindPosition = new Vector3(500f, 0f, 0f);
			LogAssert.AreEqual(SettlementRespawnReason.BindPointNotInTown, SettlementRespawn.Choose(query).Reason);
		}

		[Test]
		public void RespawnPointNames_CarryTheSiteId()
		{
			LogAssert.IsTrue(SettlementRespawn.TryParseRespawnSiteId("Ashford Respawn [0000a001]", out int id));
			LogAssert.AreEqual(0x0000a001, id);
			LogAssert.IsTrue(SettlementRespawn.TryParseRespawnSiteId("Port of the Grey Respawn Men Respawn [c0000003]", out id),
				"the last marker counts, whatever the site is called");
			LogAssert.AreEqual(unchecked((int)0xc0000003u), id, "the id is the record id as an unsigned hex number");

			LogAssert.IsFalse(SettlementRespawn.TryParseRespawnSiteId("Ashford Waypoint [0000a001]", out _), "not a respawn point");
			LogAssert.IsFalse(SettlementRespawn.TryParseRespawnSiteId("Respawn Point", out _), "an authored point without a site");
			LogAssert.IsFalse(SettlementRespawn.TryParseRespawnSiteId("Ashford Respawn [zz]", out _));
			LogAssert.IsFalse(SettlementRespawn.TryParseRespawnSiteId("Ashford Respawn []", out _));
			LogAssert.IsFalse(SettlementRespawn.TryParseRespawnSiteId(null, out _));
		}

		[Test]
		public void TheLines_SayWhyAndWhere()
		{
			LogAssert.AreEqual("Ashford will not take you back. You wake in Bree.",
				SettlementRespawn.MessageFor(SettlementRespawnReason.NearestAcceptingTown, "Ashford", "Bree"));
			LogAssert.AreEqual("Ashford will not take you back, and no town near will take you in. You wake where your people begin.",
				SettlementRespawn.MessageFor(SettlementRespawnReason.RaceStartingLocation, "Ashford", null));
			LogAssert.IsNull(SettlementRespawn.MessageFor(SettlementRespawnReason.BindTownAccepts, "Ashford", null), "nothing to say when nothing moved");
		}
	}
}
