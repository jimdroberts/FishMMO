using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishNet.Connection;
using FishNet.Managing.Predicting;
using FishNet.Object;
using FishNet.Serializing;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The relation rules (<see cref="FactionRelations"/>) and the standings a character derives from them
	/// (<see cref="FactionController"/>): built on synthetic templates, so they pin the rules and not the roster's data.
	/// </summary>
	/// <remarks>
	/// Relations are standings (-10000..10000). Expected values are worked out by a mirror of the formula over the
	/// constants (<see cref="FactionRelations.FalloffPerUnit"/>, <see cref="FactionRelations.Knee"/>,
	/// <see cref="FactionRelations.SoftSpan"/>, <see cref="FactionRelations.BaselineLimit"/>), never typed in, so retuning
	/// them does not break the rules' tests. Factions that must be found through the cache (standings, strongest allies)
	/// are cached under a unique name and removed again in the tear-down.
	/// </remarks>
	[TestFixture]
	public class FactionRelationsTests
	{
		private readonly List<Object> created = new List<Object>();
		private readonly List<ICachedObject> cached = new List<ICachedObject>();
		private readonly List<GameObject> hosts = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject host in hosts)
			{
				if (host != null) Object.DestroyImmediate(host);
			}
			hosts.Clear();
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

		// ── Fixtures ─────────────────────────────────────────────────────────────

		private sealed class MockCharacter : ICharacter
		{
			public MockCharacter(long id) => ID = id;
			public long ID { get; set; }
			public string Name => "MockCharacter";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public NetworkConnection Owner => null;
			public NetworkObject NetworkObject => null;
			public PredictionManager PredictionManager => null;
			public HashSet<NetworkConnection> Observers { get; } = new HashSet<NetworkConnection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= 1 << (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(1 << (int)flags);
			public bool IsFlagged(CharacterFlags flags) => (Flags & (1 << (int)flags)) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour b) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour b) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
		}

		private FactionKinTemplate NewKin(string name, int disposition = 0, bool neutralToOthers = false)
		{
			FactionKinTemplate kin = ScriptableObject.CreateInstance<FactionKinTemplate>();
			kin.name = "RelationsTest_" + name;
			kin.Disposition = disposition;
			kin.NeutralToOthers = neutralToOthers;
			created.Add(kin);
			return kin;
		}

		/// <summary>A faction at (x, y, z) in affinity space; cached (findable by ID, in the relation table) when asked.</summary>
		private FactionTemplate NewFaction(string name, FactionKinTemplate kin, int x, int y = 0, int z = 0,
			bool cache = false, RaceTemplate race = null, FactionKind kind = FactionKind.Race)
		{
			FactionTemplate faction = ScriptableObject.CreateInstance<FactionTemplate>();
			faction.name = "RelationsTest_" + name;
			faction.Kind = kind;
			faction.Kin = kin;
			faction.Affinity = new Vector3Int(x, y, z);
			if (race != null)
			{
				faction.StartingRaces = new List<RaceTemplate> { race };
			}
			created.Add(faction);
			if (cache)
			{
				faction.AddToCache(faction.name);
				cached.Add(faction);
				FactionTemplate.InvalidateStartingRaces();
			}
			return faction;
		}

		private RaceTemplate NewRace(string name)
		{
			RaceTemplate race = ScriptableObject.CreateInstance<RaceTemplate>();
			race.name = "RelationsTest_" + name + "Race";
			race.AddToCache(race.name);
			created.Add(race);
			cached.Add(race);
			return race;
		}

		private T NewCharacter<T>(string name, long id) where T : BaseCharacter
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			GameObject host = new GameObject(name);
			host.SetActive(false);
			hosts.Add(host);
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

		/// <summary>A faction part on a bare character (no race, not an NPC): holds its own standings, baseline none.</summary>
		private FactionController Standalone(string name, long id)
		{
			GameObject host = new GameObject(name);
			hosts.Add(host);
			FactionController factions = host.AddComponent<FactionController>();
			factions.InitializeOnce(new MockCharacter(id));
			return factions;
		}

		/// <summary>A bare character standing for an NPC: every standing derived from <paramref name="faction"/>.</summary>
		private FactionController DerivedMember(string name, long id, FactionTemplate faction)
		{
			FactionController factions = Standalone(name, id);
			factions.InitializeTemplateFactions();
			factions.SetAllegiance(faction);
			return factions;
		}

		/// <summary>
		/// A bare character standing for a player of <paramref name="faction"/>: it holds its own standings, and its
		/// unearned ones are that faction's relations (a bare character has no race, so the faction is sworn instead).
		/// </summary>
		private FactionController PlayerOf(string name, long id, FactionTemplate faction)
		{
			FactionController factions = Standalone(name, id);
			factions.SetAllegiance(faction);
			return factions;
		}

		// ── The formula, mirrored from the constants ─────────────────────────────

		/// <summary>The floor of the square root of <paramref name="value"/>, exactly.</summary>
		private static long Isqrt(long value)
		{
			long root = (long)System.Math.Sqrt(value);
			while (root * root > value) --root;
			while ((root + 1) * (root + 1) <= value) ++root;
			return root;
		}

		/// <summary>The affinity distance between two points, in hundredths of a unit.</summary>
		private static int Distance100(Vector3Int a, Vector3Int b)
		{
			long dx = a.x - b.x;
			long dy = a.y - b.y;
			long dz = a.z - b.z;
			return (int)Isqrt((dx * dx + dy * dy + dz * dz) * 10000L);
		}

		/// <summary>The soft limit: unchanged up to the knee, compressed above it, capped at the baseline limit; sign kept.</summary>
		private static int Soften(int raw)
		{
			long magnitude = System.Math.Abs((long)raw);
			if (magnitude > FactionRelations.Knee)
			{
				magnitude = FactionRelations.Knee + (magnitude - FactionRelations.Knee) * (FactionRelations.BaselineLimit - FactionRelations.Knee) /
					(FactionRelations.SoftSpan - FactionRelations.Knee);
				magnitude = System.Math.Min(magnitude, FactionRelations.BaselineLimit);
			}
			return raw < 0 ? (int)-magnitude : (int)magnitude;
		}

		/// <summary>A neutral-to-others kin's scaling into the neutral band.</summary>
		private static int Neutralise(int score) => score * (FactionTemplate.NeutralBand - 100) / FactionRelations.BaselineLimit;

		/// <summary>The relation of two distinct factions <paramref name="distance100"/> apart, with every bond and disposition summed in <paramref name="extra"/>.</summary>
		private static int Expected(int distance100, int extra = 0, bool neutralToOthers = false)
		{
			int raw = FactionTemplate.Maximum - distance100 * FactionRelations.FalloffPerUnit / 100 + extra;
			int score = Soften(raw);
			return neutralToOthers ? Neutralise(score) : score;
		}

		private static int Expected(FactionTemplate a, FactionTemplate b, int extra = 0, bool neutralToOthers = false) =>
			Expected(Distance100(a.Affinity, b.Affinity), extra, neutralToOthers);

		// ── The score ────────────────────────────────────────────────────────────

		[Test]
		public void TheScoreIsSymmetric()
		{
			FactionKinTemplate realm = NewKin("Realm");
			FactionKinTemplate horde = NewKin("Horde", disposition: -1500);
			FactionKinTemplate lawless = NewKin("Lawless", disposition: -4000);
			FactionKinTemplate sanctuary = NewKin("Sanctuary", neutralToOthers: true);
			realm.Bonds.Add(new FactionKinBond(horde, -6000));
			FactionTemplate[] factions =
			{
				NewFaction("Men", realm, 10, 20, 30),
				NewFaction("Elves", realm, 30, -10, 50),
				NewFaction("Orcs", horde, -60, -40, -50),
				NewFaction("Goblins", horde, -70, -20, -30),
				NewFaction("Brigands", lawless, -40, 30, -40),
				NewFaction("Cult", lawless, -20, 10, -90),
				NewFaction("Golems", sanctuary, 5, 5, 5),
			};
			factions[1].Disposition = 1000;
			factions[3].Disposition = -500;
			factions[0].Bonds.Add(new FactionBond(factions[3], -3000));
			factions[5].Bonds.Add(new FactionBond(horde, 7000));
			factions[4].Bonds.Add(new FactionBond(factions[1], -2000));

			foreach (FactionTemplate a in factions)
			{
				foreach (FactionTemplate b in factions)
				{
					Assert.AreEqual(FactionRelations.Compute(a, b), FactionRelations.Compute(b, a), $"{a.name} / {b.name}");
					Assert.AreEqual(FactionRelations.Level(a, b), FactionRelations.Level(b, a), $"{a.name} / {b.name} level");
				}
			}
		}

		[Test]
		public void AFactionWithItselfIsTheBaselineLimit()
		{
			FactionKinTemplate lawless = NewKin("Lawless", disposition: -4000, neutralToOthers: true);
			FactionTemplate brigands = NewFaction("Brigands", lawless, -100, -100, -100);
			brigands.Disposition = -6000;
			brigands.Bonds.Add(new FactionBond(brigands, -20000));
			brigands.Bonds.Add(new FactionBond(lawless, -20000));

			Assert.AreEqual(FactionRelations.BaselineLimit, FactionRelations.Compute(brigands, brigands), "whatever its dispositions and bonds");
			Assert.AreEqual(FactionRelations.BaselineLimit, FactionRelations.Score(brigands, brigands));
			Assert.AreEqual(FactionRelations.BaselineLimit, FactionRelations.BaselineStanding(brigands, brigands));
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionRelations.Level(brigands, brigands));
			Assert.Less(FactionRelations.BaselineLimit, FactionTemplate.Maximum, "a baseline leaves room to earn more");
		}

		[Test]
		public void TheScoreFallsOffWithDistance()
		{
			FactionKinTemplate folk = NewKin("Folk");
			FactionTemplate origin = NewFaction("Origin", folk, 0);
			int previous = int.MaxValue;
			foreach (int distance in new[] { 0, 1, 10, 20, 50, 60, 95, 100, 150, 200 })
			{
				FactionTemplate other = NewFaction("At" + distance, folk, distance);
				int score = FactionRelations.Compute(origin, other);
				Assert.AreEqual(Expected(distance * 100), score, $"at {distance}");
				Assert.LessOrEqual(score, previous, "never rising with distance");
				previous = score;
			}
			Assert.AreEqual(Soften(FactionTemplate.Maximum), FactionRelations.Compute(origin, NewFaction("SameSpot", folk, 0)),
				"two factions at one spot: the full standing, softened");
			Assert.AreEqual(-FactionRelations.BaselineLimit,
				FactionRelations.Compute(NewFaction("LowCorner", folk, -100, -100, -100), NewFaction("HighCorner", folk, 100, 100, 100)),
				"opposite corners of affinity space reach the limit");
		}

		[Test]
		public void DistanceIsMeasuredInAllThreeAxes_InHundredths()
		{
			FactionKinTemplate folk = NewKin("Folk");
			FactionTemplate origin = NewFaction("Origin", folk, 0);
			Assert.AreEqual(FactionRelations.Compute(origin, NewFaction("Fifty", folk, 50)),
				FactionRelations.Compute(origin, NewFaction("Diagonal", folk, 30, 40, 0)), "a 3-4-5 triangle is 50 away");
			Assert.AreEqual(Expected(141), FactionRelations.Compute(origin, NewFaction("Root2", folk, 1, 1, 0)), "sqrt(2) is 1.41, not 1");
			Assert.AreEqual(Expected(17320), FactionRelations.Compute(origin, NewFaction("Corner", folk, 100, 100, 100)), "sqrt(30000) is 173.20");
			Assert.AreEqual(Expected(17320), FactionRelations.Compute(origin, NewFaction("OtherCorner", folk, -100, -100, -100)), "in any direction");
		}

		[Test]
		public void TheSoftLimit_LeavesTheMiddleAlone_AndCompressesTheEnds()
		{
			FactionKinTemplate realm = NewKin("Realm");
			FactionKinTemplate wild = NewKin("Wild");
			FactionTemplate a = NewFaction("A", realm, 0);

			// Inside the knee the raw relation is the score.
			FactionTemplate near = NewFaction("Near", realm, 60);
			int raw = FactionTemplate.Maximum - 6000 * FactionRelations.FalloffPerUnit / 100;
			Assert.LessOrEqual(System.Math.Abs(raw), FactionRelations.Knee, "precondition: inside the knee");
			Assert.AreEqual(raw, FactionRelations.Compute(a, near), "unchanged inside the knee");

			// Two factions at one spot of different kins, pushed by a bond to a raw of +7000 and -7000: mirror images.
			FactionTemplate friend = NewFaction("Friend", wild, 0);
			friend.Bonds.Add(new FactionBond(a, 7000 - FactionTemplate.Maximum));
			FactionTemplate foe = NewFaction("Foe", wild, 0);
			foe.Bonds.Add(new FactionBond(a, -7000 - FactionTemplate.Maximum));
			int up = FactionRelations.Compute(a, friend);
			int down = FactionRelations.Compute(a, foe);
			Assert.AreEqual(Soften(7000), up);
			Assert.Less(up, 7000, "compressed above the knee");
			Assert.Greater(up, FactionRelations.Knee, "but still above it");
			Assert.AreEqual(-up, down, "the sign is kept and the curve is the same both ways");

			// Far past the soft span: capped.
			FactionTemplate sworn = NewFaction("Sworn", wild, 0);
			sworn.Bonds.Add(new FactionBond(a, 20000));
			Assert.AreEqual(FactionRelations.BaselineLimit, FactionRelations.Compute(a, sworn), "capped at the baseline limit");
			FactionTemplate hated = NewFaction("Hated", wild, 0);
			hated.Bonds.Add(new FactionBond(a, -40000));
			Assert.AreEqual(-FactionRelations.BaselineLimit, FactionRelations.Compute(a, hated));

			// Monotone across the whole range.
			int previous = int.MinValue;
			for (int shift = -30000; shift <= 10000; shift += 250)
			{
				FactionTemplate step = NewFaction("Step" + shift, wild, 0);
				step.Bonds.Add(new FactionBond(a, shift));
				int score = FactionRelations.Compute(a, step);
				Assert.AreEqual(Expected(0, shift), score, $"shift {shift}");
				Assert.GreaterOrEqual(score, previous, "never falling as the raw relation rises");
				previous = score;
			}
		}

		[Test]
		public void AKinBondCountsWhicheverKinDeclaresIt()
		{
			FactionKinTemplate north = NewKin("North");
			FactionKinTemplate south = NewKin("South");
			FactionTemplate a = NewFaction("NorthFolk", north, 0);
			FactionTemplate b = NewFaction("SouthFolk", south, 60);
			Assert.AreEqual(Expected(a, b), FactionRelations.Compute(a, b), "precondition: no bond, no dispositions");

			north.Bonds.Add(new FactionKinBond(south, -5000));
			Assert.AreEqual(Expected(a, b, -5000), FactionRelations.Compute(a, b), "declared by the first faction's kin");
			Assert.AreEqual(Expected(a, b, -5000), FactionRelations.Compute(b, a), "and read from the other side");
			Assert.AreEqual(-5000, FactionRelations.KinBond(north, south));
			Assert.AreEqual(-5000, FactionRelations.KinBond(south, north));

			north.Bonds.Clear();
			south.Bonds.Add(new FactionKinBond(north, -5000));
			Assert.AreEqual(Expected(a, b, -5000), FactionRelations.Compute(a, b), "declared by the second faction's kin");
			Assert.AreEqual(Expected(a, b, -5000), FactionRelations.Compute(b, a));
		}

		[Test]
		public void AKinBondDoesNotApplyWithinTheKin()
		{
			FactionKinTemplate realm = NewKin("Realm");
			realm.Bonds.Add(new FactionKinBond(realm, -8000));
			FactionTemplate a = NewFaction("A", realm, 0);
			FactionTemplate b = NewFaction("B", realm, 20);
			Assert.AreEqual(Expected(a, b), FactionRelations.Compute(a, b), "one kin: distance only");
		}

		[Test]
		public void AFactionBondCountsEitherSide_AndBeatsABondWithTheWholeKin()
		{
			FactionKinTemplate home = NewKin("Home");
			FactionKinTemplate wild = NewKin("Wild");
			FactionTemplate lord = NewFaction("Lord", home, 0);
			FactionTemplate friend = NewFaction("FriendTribe", wild, 60);
			FactionTemplate other = NewFaction("OtherTribe", wild, 60);
			Assert.AreEqual(FactionRelations.Compute(lord, other), FactionRelations.Compute(lord, friend), "precondition: both tribes sit at one spot");

			// The kin-wide bond first in the list, so the faction's own bond wins by kind, not by order.
			lord.Bonds.Add(new FactionBond(wild, -4000));
			lord.Bonds.Add(new FactionBond(friend, 3000));

			Assert.AreEqual(Expected(lord, other, -4000), FactionRelations.Compute(lord, other), "the kin-wide bond reaches every faction of the kin");
			Assert.AreEqual(Expected(lord, friend, 3000), FactionRelations.Compute(lord, friend), "a bond naming the faction wins over its kin's");
			Assert.AreEqual(Expected(lord, friend, 3000), FactionRelations.Compute(friend, lord), "read from either side");
			Assert.AreEqual(-4000, FactionRelations.FactionBond(other, lord));
			Assert.AreEqual(3000, FactionRelations.FactionBond(friend, lord));

			// Declared by the other faction instead.
			FactionTemplate stranger = NewFaction("Stranger", home, 0);
			FactionTemplate ally = NewFaction("AllyTribe", wild, 60);
			ally.Bonds.Add(new FactionBond(stranger, 2500));
			Assert.AreEqual(Expected(stranger, ally, 2500), FactionRelations.Compute(stranger, ally), "the second faction's bond counts too");
		}

		[Test]
		public void AFactionBondAppliesWithinTheKinToo()
		{
			FactionKinTemplate realm = NewKin("Realm");
			FactionTemplate a = NewFaction("A", realm, 0);
			FactionTemplate b = NewFaction("B", realm, 20);
			a.Bonds.Add(new FactionBond(b, -9000));
			Assert.AreEqual(Expected(a, b, -9000), FactionRelations.Compute(a, b), "a feud between neighbours");
		}

		[Test]
		public void CrossKinDispositionsApply_AndSameKinOnesDoNot()
		{
			FactionKinTemplate lawless = NewKin("Lawless", disposition: -4000);
			FactionKinTemplate realm = NewKin("Realm");
			FactionTemplate bandits = NewFaction("Bandits", lawless, 0);
			bandits.Disposition = -1000;
			FactionTemplate pirates = NewFaction("Pirates", lawless, 0);
			FactionTemplate town = NewFaction("Town", realm, 0);
			town.Disposition = 500;

			Assert.AreEqual(Expected(0, -4000 - 1000 + 500), FactionRelations.Compute(bandits, town), "both kins' and both factions' dispositions");
			Assert.AreEqual(Expected(0, -4000 + 500), FactionRelations.Compute(pirates, town));
			Assert.AreEqual(Expected(0), FactionRelations.Compute(bandits, pirates), "one kin: no dispositions at all");
			Assert.Less(FactionRelations.Compute(bandits, town), FactionRelations.Compute(bandits, pirates));
		}

		[Test]
		public void AKinNeutralToOthersScalesEveryOutsideRelationIntoTheNeutralBand_KeepingTheOrder()
		{
			FactionKinTemplate sanctuary = NewKin("Sanctuary", neutralToOthers: true);
			FactionKinTemplate realm = NewKin("Realm");
			FactionTemplate golem = NewFaction("Golem", sanctuary, 0);
			FactionTemplate twin = NewFaction("Twin", realm, 0);
			FactionTemplate middle = NewFaction("Middle", realm, 100);
			FactionTemplate far = NewFaction("Far", realm, 100, 100, 100);
			FactionTemplate hater = NewFaction("Hater", realm, 0);
			hater.Bonds.Add(new FactionBond(golem, -20000));
			FactionTemplate kinsman = NewFaction("Kinsman", sanctuary, 100, 100, 100);

			Assert.AreEqual(Expected(golem, twin, 0, neutralToOthers: true), FactionRelations.Compute(golem, twin));
			Assert.AreEqual(Expected(golem, twin, 0, neutralToOthers: true), FactionRelations.Compute(twin, golem), "whichever side is neutral");
			Assert.AreEqual(Expected(golem, middle, 0, neutralToOthers: true), FactionRelations.Compute(golem, middle));
			Assert.AreEqual(Expected(golem, far, 0, neutralToOthers: true), FactionRelations.Compute(golem, far));
			Assert.AreEqual(Expected(0, -20000, neutralToOthers: true), FactionRelations.Compute(golem, hater), "a bond cannot push past it");
			Assert.Greater(FactionRelations.Compute(golem, twin), FactionRelations.Compute(golem, middle), "the order is kept");
			Assert.Greater(FactionRelations.Compute(golem, middle), FactionRelations.Compute(golem, far));
			foreach (FactionTemplate outsider in new[] { twin, middle, far, hater })
			{
				int score = FactionRelations.Compute(golem, outsider);
				Assert.LessOrEqual(System.Math.Abs(score), FactionTemplate.NeutralBand - 100, $"{outsider.name} inside the band");
				Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.Level(golem, outsider), outsider.name);
			}
			Assert.AreEqual(Expected(golem, kinsman), FactionRelations.Compute(golem, kinsman), "within the kin the scaling does not apply");
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.Level(golem, kinsman));
		}

		[Test]
		public void LevelForScore_IsTheNeutralBand_AndAgreesWithTheStandingLevels()
		{
			const int band = FactionTemplate.NeutralBand;
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionRelations.LevelForScore(FactionRelations.BaselineLimit));
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionRelations.LevelForScore(band + 1));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.LevelForScore(band), "the band's edge is neutral");
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.LevelForScore(0));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.LevelForScore(-band));
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.LevelForScore(-band - 1));
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.LevelForScore(-FactionRelations.BaselineLimit));

			// Relations and standings share one band: a relation is the standing it gives.
			for (int score = FactionTemplate.Minimum; score <= FactionTemplate.Maximum; ++score)
			{
				if (FactionRelations.LevelForScore(score) != FactionController.GetAllianceLevelForStanding(score))
				{
					Assert.Fail($"{score} is {FactionRelations.LevelForScore(score)} as a relation and {FactionController.GetAllianceLevelForStanding(score)} as a standing");
				}
			}
		}

		[Test]
		public void TheBaselineStandingIsTheScore_AndMissingFactionsScoreNothing()
		{
			FactionKinTemplate folk = NewKin("Folk");
			FactionTemplate a = NewFaction("A", folk, 0);
			FactionTemplate b = NewFaction("B", folk, 20);
			Assert.AreEqual(FactionRelations.Compute(a, b), FactionRelations.Score(a, b), "an uncached pair is worked out directly");
			Assert.AreEqual(FactionRelations.Score(a, b), FactionRelations.BaselineStanding(a, b));
			Assert.AreEqual(0, FactionRelations.Score(null, b));
			Assert.AreEqual(0, FactionRelations.Score(a, null));
			Assert.AreEqual(0, FactionRelations.BaselineStanding(null, b), "no baseline faction: every unearned standing is neutral");
		}

		[Test]
		public void TheCachedTableAgreesWithTheDirectComputation()
		{
			FactionKinTemplate realm = NewKin("Realm");
			FactionKinTemplate horde = NewKin("Horde", disposition: -2000);
			realm.Bonds.Add(new FactionKinBond(horde, -3000));
			FactionTemplate men = NewFaction("Men", realm, 10, 0, 0, cache: true);
			FactionTemplate elves = NewFaction("Elves", realm, 30, 10, 0, cache: true);
			FactionTemplate orcs = NewFaction("Orcs", horde, -50, -50, -50, cache: true);
			elves.Bonds.Add(new FactionBond(orcs, -1000));
			FactionRelations.Invalidate();

			foreach (FactionTemplate a in new[] { men, elves, orcs })
			{
				foreach (FactionTemplate b in new[] { men, elves, orcs })
				{
					Assert.AreEqual(FactionRelations.Compute(a, b), FactionRelations.Score(a, b), $"{a.name} / {b.name}");
				}
			}
		}

		[Test]
		public void AFactionOutsideTheCacheHasNoStrongestAlliesOrEnemies()
		{
			FactionTemplate loose = NewFaction("Loose", NewKin("Folk"), 0);
			Assert.AreEqual(0, FactionRelations.StrongestAllies(loose).Count);
			Assert.AreEqual(0, FactionRelations.StrongestEnemies(loose).Count);
			Assert.AreEqual(0, FactionRelations.StrongestAllies(null).Count);
		}

		// ── Standings ────────────────────────────────────────────────────────────

		/// <summary>A player holds only what it has earned; every other standing is its race faction's relation.</summary>
		[Test]
		public void GetStanding_IsTheEarnedRow_ElseTheBaselineFactionsRelation()
		{
			FactionKinTemplate folk = NewKin("Folk");
			RaceTemplate race = NewRace("Settler");
			FactionTemplate own = NewFaction("Settlers", folk, 0, cache: true, race: race);
			FactionTemplate neighbours = NewFaction("Neighbours", folk, 20, cache: true);
			FactionTemplate rivals = NewFaction("Rivals", folk, 150, cache: true);

			PlayerCharacter player = NewCharacter<PlayerCharacter>("RelationsPlayer", 9701);
			player.RaceID = race.ID;
			FactionController standings = FactionsOf(player);

			Assert.AreSame(own, standings.RaceFaction, "the race's own faction");
			Assert.AreSame(own, standings.OwnFaction, "is what the player fights for");
			Assert.AreSame(own, standings.BaselineFaction, "and whose relations its unearned standings are");
			Assert.IsTrue(standings.HasOwnStandings, "a player's standings are its own");
			Assert.AreEqual(0, standings.Factions.Count, "a new character has earned nothing, so holds no rows");

			Assert.AreEqual(FactionRelations.BaselineLimit, standings.GetStanding(own), "its own faction: the baseline limit");
			Assert.AreEqual(Expected(own, neighbours), standings.GetStanding(neighbours), "derived: the race faction's relation");
			Assert.AreEqual(FactionRelations.BaselineStanding(own, neighbours), standings.GetStanding(neighbours));
			Assert.AreEqual(Expected(own, rivals), standings.GetStanding(rivals));
			Assert.AreEqual(Expected(own, rivals), standings.GetStanding(rivals.ID), "by ID too");
			Assert.AreEqual(0, standings.GetStanding((FactionTemplate)null));

			standings.SetFaction(rivals.ID, 1234, skipEvent: true);
			Assert.AreEqual(1234, standings.GetStanding(rivals), "an earned row wins");
			Assert.AreEqual(1234, standings.GetStanding(rivals.ID));
			Assert.AreEqual(Expected(own, neighbours), standings.GetStanding(neighbours), "the rest stay derived");
			Assert.AreEqual(1, standings.Factions.Count);
		}

		[Test]
		public void AddingToAnUnearnedStanding_StartsFromTheBaseline()
		{
			FactionKinTemplate folk = NewKin("Folk");
			RaceTemplate race = NewRace("Settler");
			FactionTemplate own = NewFaction("Settlers", folk, 0, cache: true, race: race);
			FactionTemplate neighbours = NewFaction("Neighbours", folk, 20, cache: true);

			PlayerCharacter player = NewCharacter<PlayerCharacter>("RelationsAddPlayer", 9702);
			player.RaceID = race.ID;
			FactionController standings = FactionsOf(player);
			int baseline = standings.GetStanding(neighbours);
			Assert.AreEqual(Expected(own, neighbours), baseline, "precondition");

			standings.Add(neighbours, 500);
			Assert.IsTrue(standings.Factions.TryGetValue(neighbours.ID, out Faction row), "the first change earns a row");
			Assert.AreEqual(baseline + 500, row.Value, "starting from the derived standing, not from zero");
			Assert.IsTrue(row.PersistenceDirty, "and it is a change the database has not seen");

			standings.Add(neighbours, 500);
			Assert.AreEqual(baseline + 1000, row.Value, "later changes add to the row");

			standings.Add(own, 500);
			Assert.AreEqual(FactionRelations.BaselineLimit + 500, standings.GetStanding(own), "a baseline leaves room to earn more");
			standings.Add(own, FactionTemplate.Maximum);
			Assert.AreEqual(FactionTemplate.Maximum, standings.GetStanding(own), "up to the maximum");

			NPC npc = NewCharacter<NPC>("RelationsAddNpc", -9703);
			npc.SetRaceTemplateOnSpawn(race);
			FactionController npcStandings = FactionsOf(npc);
			npcStandings.Add(neighbours, 500);
			Assert.AreEqual(0, npcStandings.Factions.Count, "an NPC never earns standing");
			Assert.AreEqual(Expected(own, neighbours), npcStandings.GetStanding(neighbours));
		}

		/// <summary>
		/// A kill: the victim's own faction loses, its strongest allies lose in proportion to their relation, its strongest
		/// enemies gain in proportion. The test kin is neutral to others, so nothing else cached in the editor can be among
		/// its allies or enemies.
		/// </summary>
		[Test]
		public void AdjustFaction_MovesTheVictimAndItsAlliesDown_AndItsEnemiesUp()
		{
			const float Percent = 0.1f;
			FactionKinTemplate isolated = NewKin("Isolated", neutralToOthers: true);
			FactionTemplate victim = NewFaction("Victim", isolated, 0, cache: true);
			FactionTemplate closeAlly = NewFaction("CloseAlly", isolated, 10, cache: true);
			FactionTemplate farAlly = NewFaction("FarAlly", isolated, 40, cache: true);
			FactionTemplate neutral = NewFaction("Neutral", isolated, 95, cache: true);
			FactionTemplate swornEnemy = NewFaction("SwornEnemy", isolated, -100, -100, -100, cache: true);
			FactionTemplate enemy = NewFaction("Enemy", isolated, 100, 100, 100, cache: true);
			victim.Bonds.Add(new FactionBond(swornEnemy, -12000)); // -4722 by distance, so past SoftSpan: the limit
			FactionTemplate outsider = NewFaction("Outsider", NewKin("Elsewhere"), 0, cache: true);
			FactionRelations.Invalidate();

			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.Level(victim, neutral), "precondition: a neutral of the kin");
			Assert.AreEqual(-FactionRelations.BaselineLimit, FactionRelations.Score(victim, swornEnemy), "precondition: a sworn enemy");
			Assert.AreEqual(new[] { closeAlly, farAlly }, ToArray(FactionRelations.StrongestAllies(victim)), "allies, closest first");
			Assert.AreEqual(new[] { swornEnemy, enemy }, ToArray(FactionRelations.StrongestEnemies(victim)), "enemies, worst first");

			FactionController killer = Standalone("Killer", 9711);
			FactionController defender = Standalone("Defender", 9712);
			defender.SetAllegiance(victim);
			Assert.AreSame(victim, defender.OwnFaction, "precondition");

			killer.AdjustFaction(defender, Percent, Percent);

			Assert.AreEqual(-FactionTemplate.Maximum * Percent, killer.GetStanding(victim), 1, "the victim's faction loses the full share");
			foreach (FactionTemplate ally in new[] { closeAlly, farAlly })
			{
				float expected = -FactionTemplate.Maximum * (FactionRelations.Score(victim, ally) / (float)FactionRelations.BaselineLimit) * Percent;
				Assert.AreEqual(expected, killer.GetStanding(ally), 1, $"{ally.name} loses in proportion to its relation");
				Assert.Less(killer.GetStanding(ally), 0);
			}
			Assert.Less(killer.GetStanding(closeAlly), killer.GetStanding(farAlly), "a closer ally loses more");
			foreach (FactionTemplate foe in new[] { swornEnemy, enemy })
			{
				float expected = FactionTemplate.Maximum * (-FactionRelations.Score(victim, foe) / (float)FactionRelations.BaselineLimit) * Percent;
				Assert.AreEqual(expected, killer.GetStanding(foe), 1, $"{foe.name} gains in proportion to its enmity");
				Assert.Greater(killer.GetStanding(foe), 0);
			}
			Assert.AreEqual(FactionTemplate.Maximum * Percent, killer.GetStanding(swornEnemy), 1, "a sworn enemy gains the full share");
			Assert.IsFalse(killer.Factions.ContainsKey(neutral.ID), "a neutral faction is untouched");
			Assert.IsFalse(killer.Factions.ContainsKey(outsider.ID), "and so is every other kin's");
			Assert.AreEqual(5, killer.Factions.Count, "one row per faction moved");
		}

		private static FactionTemplate[] ToArray(IReadOnlyList<FactionTemplate> list)
		{
			var array = new FactionTemplate[list.Count];
			for (int i = 0; i < list.Count; ++i)
			{
				array[i] = list[i];
			}
			return array;
		}

		// ── Allegiance ───────────────────────────────────────────────────────────

		[Test]
		public void AnAllegianceOverridesTheRace_AndTravelsInTheSpawnPayload()
		{
			FactionKinTemplate folk = NewKin("Folk");
			FactionKinTemplate lawless = NewKin("Lawless", disposition: -4000);
			RaceTemplate race = NewRace("Hillfolk");
			FactionTemplate own = NewFaction("Hillfolk", folk, 0, cache: true, race: race);
			FactionTemplate brigands = NewFaction("Brigands", lawless, -60, 0, -60, cache: true, kind: FactionKind.NonRace);

			NPC npc = NewCharacter<NPC>("AllegianceNpc", -9721);
			npc.SetRaceTemplateOnSpawn(race);
			FactionController source = FactionsOf(npc);
			Assert.AreSame(own, source.OwnFaction, "an NPC fights for its race's faction");
			Assert.AreEqual(own.name, source.FactionName, "which is what a target frame names");
			Assert.AreSame(source.FactionName, source.FactionName, "read once: the frame polls it");
			Assert.IsNull(source.Allegiance);
			Assert.IsTrue(source.FactionsAreTemplateDerived);
			Assert.IsFalse(source.HasOwnStandings, "an ordinary NPC holds nothing of its own");

			source.SetAllegiance(brigands);
			Assert.AreSame(brigands, source.OwnFaction, "sworn to the brigands, it fights for them");
			Assert.AreEqual(brigands.name, source.FactionName);
			Assert.AreSame(brigands, source.Allegiance);
			Assert.AreSame(brigands, source.AllegianceTemplate);
			Assert.AreSame(brigands, source.BaselineFaction, "and its standings are theirs");
			Assert.AreSame(own, source.RaceFaction, "its race is unchanged");
			Assert.AreEqual(FactionRelations.BaselineStanding(brigands, own), source.GetStanding(own));

			Writer payload = new Writer();
			source.WritePayload(null, payload);

			NPC readerNpc = NewCharacter<NPC>("AllegianceReader", -9722);
			readerNpc.SetRaceTemplateOnSpawn(race);
			FactionController target = FactionsOf(readerNpc);
			Assert.AreSame(own, target.OwnFaction, "precondition: the receiver knows only the race");
			Reader reader = new Reader(payload.GetArraySegment(), null);
			target.ReadPayload(null, reader);
			Assert.AreEqual(0, reader.Remaining, "the block is consumed exactly");
			Assert.AreSame(brigands, target.Allegiance, "the allegiance id travels");
			Assert.AreSame(brigands, target.OwnFaction);
			Assert.AreEqual(brigands.name, target.FactionName, "so a client can name the faction it fights for");
			Assert.IsTrue(target.FactionsAreTemplateDerived, "and nothing else does");

			source.SetAllegiance(null);
			Assert.AreSame(own, source.OwnFaction, "cleared: back to its race");
			Assert.AreEqual(own.name, source.FactionName);
			source.SetAllegiance(race);
			Assert.IsNull(source.Allegiance, "anything that is not a faction clears it");
		}

		[Test]
		public void APlayersPayload_CarriesItsBaselineFaction_SoObserversDeriveTheRest()
		{
			FactionKinTemplate folk = NewKin("Folk");
			RaceTemplate race = NewRace("Settler");
			FactionTemplate own = NewFaction("Settlers", folk, 0, cache: true, race: race);
			FactionTemplate neighbours = NewFaction("Neighbours", folk, 20, cache: true);
			FactionTemplate rivals = NewFaction("Rivals", folk, 150, cache: true);

			PlayerCharacter player = NewCharacter<PlayerCharacter>("BaselinePlayer", 9731);
			player.RaceID = race.ID;
			FactionController source = FactionsOf(player);
			source.SetFaction(rivals.ID, 4000, skipEvent: true);

			Writer payload = new Writer();
			source.WritePayload(null, payload);

			FactionController observed = Standalone("BaselineObserver", 9732);
			Reader reader = new Reader(payload.GetArraySegment(), null);
			observed.ReadPayload(null, reader);
			Assert.AreEqual(0, reader.Remaining, "the block is consumed exactly");

			Assert.IsFalse(observed.FactionsAreTemplateDerived);
			Assert.AreSame(own, observed.BaselineFaction, "the baseline faction id travels");
			Assert.AreEqual(1, observed.Factions.Count, "only the earned row is on the wire");
			Assert.AreEqual(FactionController.ObserverStandIn(1), observed.GetStanding(rivals), "an observer holds its sign");
			Assert.AreEqual(source.GetStanding(neighbours), observed.GetStanding(neighbours), "and derives every unearned standing itself");
		}

		[Test]
		public void APayloadWithNothingEarned_StillCarriesItsBaselineFaction()
		{
			/* A new player's pet: no earned rows, and a baseline (its owner's) that its own race does not give it. The
			 * roster is then the baseline id, the shape and a one-byte count, the shortest an owned roster can be. */
			FactionKinTemplate folk = NewKin("Folk");
			RaceTemplate race = NewRace("Settler");
			FactionTemplate own = NewFaction("Settlers", folk, 0, cache: true, race: race);
			FactionTemplate neighbours = NewFaction("Neighbours", folk, 20, cache: true);

			PlayerCharacter owner = NewCharacter<PlayerCharacter>("UnearnedOwner", 9741);
			owner.RaceID = race.ID;
			FactionController pet = Standalone("UnearnedPet", 9742);
			pet.CopyFrom(FactionsOf(owner));
			Assert.AreEqual(0, pet.Factions.Count, "nothing is earned");

			Writer payload = new Writer();
			pet.WritePayload(null, payload);

			FactionController observed = Standalone("UnearnedObserver", 9743);
			Reader reader = new Reader(payload.GetArraySegment(), null);
			observed.ReadPayload(null, reader);

			Assert.AreEqual(0, reader.Remaining, "the block is consumed exactly");
			Assert.IsFalse(observed.FactionsAreTemplateDerived);
			Assert.AreSame(own, observed.BaselineFaction, "the owner's faction travels with no earned rows beside it");
			Assert.AreEqual(pet.GetStanding(neighbours), observed.GetStanding(neighbours));
		}

		// ── Who is whose enemy ───────────────────────────────────────────────────

		private struct Roster
		{
			public FactionTemplate Men;
			public FactionTemplate Elves;
			public FactionTemplate Orcs;
			public FactionTemplate Traders;
		}

		/// <summary>Men and elves allied, orcs hostile to both, traders neutral to men.</summary>
		private Roster NewRoster()
		{
			FactionKinTemplate realm = NewKin("Realm");
			FactionKinTemplate horde = NewKin("Horde");
			Roster roster = new Roster
			{
				Men = NewFaction("Men", realm, 40, 40, 40, cache: true),
				Elves = NewFaction("Elves", realm, 55, 40, 40, cache: true),
				Orcs = NewFaction("Orcs", horde, -100, -100, -100, cache: true),
				// 110 from the men: inside the neutral band either side of zero.
				Traders = NewFaction("Traders", realm, 40, 40, -70, cache: true),
			};
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionRelations.Level(roster.Men, roster.Elves), "precondition: men and elves");
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.Level(roster.Men, roster.Orcs), "precondition: men and orcs");
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.Level(roster.Elves, roster.Orcs), "precondition: elves and orcs");
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.Level(roster.Men, roster.Traders), "precondition: men and traders");
			return roster;
		}

		[Test]
		public void TwoNpcs_AreEnemiesWhenTheirFactionsAre()
		{
			Roster r = NewRoster();
			FactionController man = DerivedMember("NpcMan", 9741, r.Men);
			FactionController elf = DerivedMember("NpcElf", 9742, r.Elves);
			FactionController orc = DerivedMember("NpcOrc", 9743, r.Orcs);
			FactionController trader = DerivedMember("NpcTrader", 9744, r.Traders);

			Assert.IsTrue(FactionController.StandingsMakeEnemies(man, orc));
			Assert.IsTrue(FactionController.StandingsMakeEnemies(orc, man));
			Assert.IsFalse(FactionController.StandingsMakeEnemies(man, elf), "allies");
			Assert.IsFalse(FactionController.StandingsMakeEnemies(man, trader), "neutrals");
			Assert.IsFalse(FactionController.StandingsMakeEnemies(man, null));
			Assert.IsFalse(FactionController.StandingsMakeEnemies(null, orc));
		}

		[Test]
		public void APlayerAndAnNpc_AreJudgedByThePlayersStandingWithTheNpcsFaction()
		{
			Roster r = NewRoster();
			FactionController orc = DerivedMember("NpcOrc", 9751, r.Orcs);
			FactionController elf = DerivedMember("NpcElf", 9752, r.Elves);
			FactionController trader = DerivedMember("NpcTrader", 9753, r.Traders);
			FactionController player = PlayerOf("PlayerMan", 9754, r.Men);

			Assert.IsTrue(FactionController.StandingsMakeEnemies(player, orc), "a man's baseline is hostile to orcs");
			Assert.IsTrue(FactionController.StandingsMakeEnemies(orc, player), "whichever side asks");
			Assert.IsFalse(FactionController.StandingsMakeEnemies(player, elf));

			player.SetFaction(r.Orcs.ID, 5000, skipEvent: true);
			Assert.IsFalse(FactionController.StandingsMakeEnemies(player, orc), "earned goodwill outweighs the race's enmity");
			Assert.IsFalse(FactionController.StandingsMakeEnemies(orc, player), "the orcs' own relation with men is not asked");

			player.SetFaction(r.Elves.ID, -5000, skipEvent: true);
			Assert.IsTrue(FactionController.StandingsMakeEnemies(player, elf), "and earned enmity outweighs the race's friendship");
			Assert.IsTrue(FactionController.StandingsMakeEnemies(elf, player));

			player.SetFaction(r.Traders.ID, -FactionTemplate.NeutralBand, skipEvent: true);
			Assert.IsFalse(FactionController.StandingsMakeEnemies(player, trader), "the band's edge is still neutral");
			player.SetFaction(r.Traders.ID, -FactionTemplate.NeutralBand - 1, skipEvent: true);
			Assert.IsTrue(FactionController.StandingsMakeEnemies(player, trader), "one past it is hostile");
		}

		[Test]
		public void TwoPlayers_AreEnemiesWhenEitherIsHostileToTheOthersFaction()
		{
			Roster r = NewRoster();
			FactionController man = PlayerOf("PlayerMan", 9761, r.Men);
			FactionController orc = PlayerOf("PlayerOrc", 9762, r.Orcs);
			FactionController elf = PlayerOf("PlayerElf", 9763, r.Elves);

			Assert.IsTrue(FactionController.StandingsMakeEnemies(man, orc));
			Assert.IsFalse(FactionController.StandingsMakeEnemies(man, elf));

			man.SetFaction(r.Orcs.ID, 5000, skipEvent: true);
			Assert.IsTrue(FactionController.StandingsMakeEnemies(man, orc), "the orc is still hostile to men");
			Assert.IsTrue(FactionController.StandingsMakeEnemies(orc, man), "whichever side asks");

			orc.SetFaction(r.Men.ID, 5000, skipEvent: true);
			Assert.IsFalse(FactionController.StandingsMakeEnemies(man, orc), "goodwill both ways is peace");
			Assert.IsFalse(FactionController.StandingsMakeEnemies(orc, man));

			elf.SetFaction(r.Men.ID, -5000, skipEvent: true);
			Assert.IsTrue(FactionController.StandingsMakeEnemies(man, elf), "hostility from either side is war");
		}

		/// <summary>An NPC sworn to a faction hostile to its race leaves its race's side.</summary>
		[Test]
		public void AnNpcSwornToAnEnemyFaction_IsNoLongerItsRacesSide()
		{
			FactionKinTemplate folk = NewKin("Folk");
			FactionKinTemplate lawless = NewKin("Lawless", disposition: -4000);
			RaceTemplate race = NewRace("Villager");
			NewFaction("Villagers", folk, 0, cache: true, race: race);
			FactionTemplate brigands = NewFaction("Brigands", lawless, -100, -100, -100, cache: true, kind: FactionKind.NonRace);

			NPC villager = NewCharacter<NPC>("SwornVillager", -9771);
			villager.SetRaceTemplateOnSpawn(race);
			NPC neighbour = NewCharacter<NPC>("SwornNeighbour", -9772);
			neighbour.SetRaceTemplateOnSpawn(race);
			FactionController villagerFactions = FactionsOf(villager);
			FactionController neighbourFactions = FactionsOf(neighbour);

			Assert.AreEqual(FactionAllianceLevel.Ally, villagerFactions.GetAllianceLevel(neighbourFactions), "one race, one side");

			neighbourFactions.SetAllegiance(brigands);
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.Level(brigands, villagerFactions.OwnFaction), "precondition");
			Assert.AreEqual(FactionAllianceLevel.Enemy, villagerFactions.GetAllianceLevel(neighbourFactions), "a sworn brigand is a villager's enemy");
			Assert.AreEqual(FactionAllianceLevel.Enemy, neighbourFactions.GetAllianceLevel(villagerFactions), "and the other way");
		}
	}
}
