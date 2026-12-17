using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishNet.Connection;
using FishNet.Managing.Predicting;
using FishNet.Object;
using FishNet.Serializing;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UITKTarget = FishMMO.Client.UITKTarget;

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
			/// <summary>Null unless a test stands the character in a scene.</summary>
			public GameObject GameObject { get; set; }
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

		/// <summary>Groups for a kill: the victim's, one allied with it, one hostile, one neutral, each of two factions.</summary>
		private struct KillGroups
		{
			public FactionTemplate Victim, Cousin, Ally, Enemy, EnemyCousin, Bystander;
		}

		/// <summary>
		/// The groups stand apart from anything else cached in the editor only as far as their own cells go, so the tests
		/// read those and no others.
		/// </summary>
		private KillGroups NewKillGroups()
		{
			FactionKinTemplate horde = NewKin("KillHorde");
			FactionKinTemplate goblins = NewKin("KillGoblins");
			FactionKinTemplate elves = NewKin("KillElves");
			FactionKinTemplate traders = NewKin("KillTraders");
			horde.Bonds.Add(new FactionKinBond(goblins, 4000));
			var groups = new KillGroups
			{
				Victim = NewFaction("KillOrc", horde, -60, -60, -60, cache: true),
				Cousin = NewFaction("KillOgre", horde, -70, -60, -60, cache: true),
				Ally = NewFaction("KillGoblin", goblins, -60, 0, -60, cache: true),
				Enemy = NewFaction("KillElf", elves, 60, 60, 60, cache: true),
				EnemyCousin = NewFaction("KillDryad", elves, 70, 60, 60, cache: true),
				Bystander = NewFaction("KillTrader", traders, 40, 0, 0, cache: true),
			};
			FactionRelations.Invalidate();
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionRelations.LevelForScore(FactionRelations.GroupScore(horde, goblins)), "precondition");
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionRelations.LevelForScore(FactionRelations.GroupScore(horde, elves)), "precondition");
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionRelations.LevelForScore(FactionRelations.GroupScore(horde, traders)), "precondition");
			return groups;
		}

		/// <summary>How two groups stand is the average relation of their factions, whichever is asked first.</summary>
		[Test]
		public void AGroupsScore_IsTheAverageOfItsFactionsRelations()
		{
			KillGroups g = NewKillGroups();
			int sum = FactionRelations.Score(g.Victim, g.Enemy) + FactionRelations.Score(g.Victim, g.EnemyCousin) +
				FactionRelations.Score(g.Cousin, g.Enemy) + FactionRelations.Score(g.Cousin, g.EnemyCousin);
			Assert.AreEqual(sum / 4, FactionRelations.GroupScore(g.Victim.Kin, g.Enemy.Kin));
			Assert.AreEqual(sum / 4, FactionRelations.GroupScore(g.Enemy.Kin, g.Victim.Kin));
			Assert.AreEqual(FactionRelations.BaselineLimit, FactionRelations.GroupScore(g.Victim.Kin, g.Victim.Kin));
			Assert.AreEqual(0, FactionRelations.GroupScore(null, g.Victim.Kin));
		}

		/// <summary>A kill moves whole groups: the victim's and its allies down, its enemies up, neutrals not at all, and no single rows.</summary>
		[Test]
		public void AKill_MovesTheVictimsGroupAndItsAlliesDown_AndItsEnemiesUp()
		{
			KillGroups g = NewKillGroups();
			FactionController killer = PlayerOf("GroupKiller", 9711, g.Victim);
			FactionController defender = DerivedMember("GroupVictim", 9712, g.Victim);
			int Moved(FactionTemplate faction) => killer.GetStanding(faction) - FactionRelations.BaselineStanding(g.Victim, faction);

			killer.AdjustFaction(defender, 0.01f, 0.01f);

			Assert.AreEqual(-100, Moved(g.Victim), "an orc who kills an orc falls with the orcs");
			Assert.AreEqual(-100, Moved(g.Cousin), "and with the rest of their group");
			int toAllies = FactionRelations.KillShift(FactionRelations.GroupScore(g.Victim.Kin, g.Ally.Kin), 100, 100);
			Assert.Less(toAllies, 0);
			Assert.AreEqual(toAllies, Moved(g.Ally), "its allies lose their share");
			int toEnemies = FactionRelations.KillShift(FactionRelations.GroupScore(g.Victim.Kin, g.Enemy.Kin), 100, 100);
			Assert.Greater(toEnemies, 0);
			Assert.AreEqual(toEnemies, Moved(g.Enemy), "and rises with the elves from the first kill");
			Assert.AreEqual(toEnemies, Moved(g.EnemyCousin));
			Assert.AreEqual(0, Moved(g.Bystander), "a neutral group is untouched");
			Assert.AreEqual(0, killer.Factions.Count, "no row per faction");
			Assert.LessOrEqual(killer.GroupStandings.Count, FactionRelations.Groups.Count);
		}

		/// <summary>In a fight nothing moves; when it ends everything does, once, and to what the same kills one by one come to.</summary>
		[Test]
		public void KillsInAFight_WaitForItsEnd_AndCountOnce()
		{
			KillGroups g = NewKillGroups();
			FactionController fighter = PlayerOf("HeldKiller", 9721, g.Victim);
			FactionController steady = PlayerOf("SteadyKiller", 9722, g.Victim);
			FactionController defender = DerivedMember("HeldVictim", 9723, g.Victim);
			int shifted = 0;
			void Count(ICharacter character) => shifted += ReferenceEquals(character, fighter.Character) ? 1 : 0;
			IFactionStandings.OnStandingsShifted += Count;
			try
			{
				int orcs = fighter.GetStanding(g.Victim);
				int elves = fighter.GetStanding(g.Enemy);
				fighter.Character.EnableFlags(CharacterFlags.IsInCombat);
				Kill(fighter, defender, 30);
				Assert.AreEqual(orcs, fighter.GetStanding(g.Victim), "nobody changes sides in the middle of a fight");
				Assert.AreEqual(elves, fighter.GetStanding(g.Enemy));
				Assert.AreEqual(0, shifted, "and nobody is told anything");
				FactionGroupStanding held = fighter.GroupStandings[g.Victim.Kin.ID];
				Assert.AreEqual(-3000, held.Settled, "but a save taken now has the kills");
				Assert.IsTrue(held.PersistenceDirty);
				held.MarkPersisted(held.Version);

				fighter.Character.DisableFlags(CharacterFlags.IsInCombat);
				fighter.SettleKills();
				Assert.AreEqual(1, shifted, "once for the fight");
				Assert.AreEqual(orcs - 3000, fighter.GetStanding(g.Victim));
				Assert.IsFalse(held.PersistenceDirty, "already saved: the end of the fight writes nothing again");

				Kill(steady, defender, 30);
				foreach (FactionTemplate faction in new[] { g.Victim, g.Cousin, g.Ally, g.Enemy, g.Bystander })
				{
					Assert.AreEqual(steady.GetStanding(faction), fighter.GetStanding(faction), faction.name);
				}
				fighter.SettleKills();
				Assert.AreEqual(1, shifted, "nothing left to settle");
			}
			finally
			{
				IFactionStandings.OnStandingsShifted -= Count;
			}
		}

		/// <summary>A traitor can go all the way: the widest derived standing can be carried to the other end, and no further.</summary>
		[Test]
		public void EnoughKills_TakeAStandingFromOneEndToTheOther_AndThenWriteNothing()
		{
			KillGroups g = NewKillGroups();
			FactionController traitor = PlayerOf("Traitor", 9731, g.Victim);
			FactionController defender = DerivedMember("TraitorVictim", 9732, g.Victim);
			Assert.AreEqual(FactionRelations.BaselineLimit, traitor.GetStanding(g.Victim));
			Kill(traitor, defender, 180);
			Assert.AreEqual(FactionTemplate.Minimum, traitor.GetStanding(g.Victim));
			FactionGroupStanding group = traitor.GroupStandings[g.Victim.Kin.ID];
			group.MarkPersisted(group.Version);
			Kill(traitor, defender, 10);
			Assert.AreEqual(-FactionGroupStanding.Limit, group.Value);
			Assert.IsFalse(group.PersistenceDirty, "at the end of the scale there is nothing to save");
		}

		/// <summary>Setting and adding to one faction's standing mean the standing, whatever its group's number is.</summary>
		[Test]
		public void SettingOneStanding_AllowsForItsGroup()
		{
			KillGroups g = NewKillGroups();
			FactionController player = PlayerOf("SetPlayer", 9741, g.Victim);
			player.SetGroupStanding(g.Enemy.Kin, -9000);
			player.SetFaction(g.Enemy.ID, 4000);
			Assert.AreEqual(4000, player.GetStanding(g.Enemy));
			player.Add(g.Enemy, 500);
			Assert.AreEqual(4500, player.GetStanding(g.Enemy));
			player.Add(g.Enemy, FactionTemplate.Maximum * 2);
			Assert.AreEqual(FactionTemplate.Maximum, player.GetStanding(g.Enemy));
			player.Add(g.Enemy, -100);
			Assert.AreEqual(FactionTemplate.Maximum - 100, player.GetStanding(g.Enemy), "no hidden surplus past the end");
			player.SetGroupStanding(g.Enemy.Kin, 0);
			Assert.AreEqual(FactionTemplate.Maximum, player.GetStanding(g.Enemy), "the row made up the difference");
		}

		/// <summary>The owner's client holds the exact numbers, from the spawn payload and from a fight's one message.</summary>
		[Test]
		public void AGroupUpdate_GivesTheOwnerTheServersStandings()
		{
			KillGroups g = NewKillGroups();
			FactionController server = PlayerOf("UpdateServer", 9751, g.Victim);
			FactionController client = PlayerOf("UpdateClient", 9752, g.Victim);
			Kill(server, DerivedMember("UpdateVictim", 9753, g.Victim), 37);

			var updates = new List<FactionGroupUpdate>();
			for (int i = 0; i < FactionRelations.Groups.Count; ++i)
			{
				if (server.GroupStandings.TryGetValue(FactionRelations.Groups[i].ID, out FactionGroupStanding standing))
				{
					updates.Add(new FactionGroupUpdate { Place = (byte)i, Value = (short)standing.Value });
				}
			}
			Assert.IsTrue(client.ApplyGroupUpdates(updates.ToArray(), exact: true));
			foreach (FactionTemplate faction in FactionRelations.All)
			{
				Assert.AreEqual(server.GetStanding(faction), client.GetStanding(faction), faction.name);
			}
			Assert.IsFalse(client.ApplyGroupUpdates(new[] { new FactionGroupUpdate { Place = byte.MaxValue, Value = 5 } }, exact: true), "an unknown place is ignored");
		}

#if !UNITY_SERVER
		/// <summary>After a fight the player is told what moved, the furthest first, and which factions changed sides.</summary>
		[Test]
		public void AFightsMessage_ReportsWhatMoved_AndWhoChangedSides()
		{
			KillGroups g = NewKillGroups();
			FactionController client = PlayerOf("ReportClient", 9761, g.Victim);
			int place = -1;
			for (int i = 0; i < FactionRelations.Groups.Count; ++i)
			{
				place = ReferenceEquals(FactionRelations.Groups[i], g.Enemy.Kin) ? i : place;
			}
			Assert.GreaterOrEqual(place, 0);
			int before = client.GetStanding(g.Enemy);
			var message = new[] { new FactionGroupUpdate { Place = (byte)place, Value = FactionTemplate.Maximum } };

			StandingsReport report = client.ApplyAndReport(null, message, out bool shifted);

			Assert.IsTrue(shifted);
			Assert.AreEqual(1, report.Shifts.Count, "the group, not each faction in it");
			Assert.AreEqual(g.Enemy.Kin.Name, report.Shifts[0].Name);
			Assert.AreEqual(FactionTemplate.Maximum, report.Shifts[0].Change);
			FactionAllianceLevel now = FactionRelations.LevelForScore(client.GetStanding(g.Enemy));
			Assert.AreEqual(now != FactionRelations.LevelForScore(before),
				report.Crossings.Exists(c => ReferenceEquals(c.Faction, g.Enemy) && c.Level == now), "a faction that changed sides is named");

			Assert.IsTrue(client.ApplyAndReport(null, message, out _).IsEmpty, "the same numbers again are no news");
		}

		/// <summary>A quest's payment names the faction it was with.</summary>
		[Test]
		public void AQuestsMessage_ReportsTheFactionItNamed()
		{
			KillGroups g = NewKillGroups();
			FactionController client = PlayerOf("ReportQuest", 9762, g.Victim);
			int before = client.GetStanding(g.Enemy);
			StandingsReport report = client.ApplyAndReport(new[] { new FactionUpdateBroadcast { TemplateID = g.Enemy.ID, NewValue = before + 150 } }, null, out bool shifted);
			Assert.IsFalse(shifted);
			Assert.AreEqual(1, report.Shifts.Count);
			Assert.AreEqual(g.Enemy.Name, report.Shifts[0].Name);
			Assert.AreEqual(150, report.Shifts[0].Change);
		}
#endif

		/// <summary>The line names the furthest moves and counts the rest, in characters the browser's font has.</summary>
		[Test]
		public void TheStandingsLine_NamesTheFurthest_AndCountsTheRest()
		{
			var report = new StandingsReport();
			Assert.IsNull(FishMMO.Client.StandingsNotice.ShiftLine(report, 3));
			report.Shifts.Add(new StandingShift("Beasts", 2));
			report.Shifts.Add(new StandingShift("Realms of Men", 25));
			report.Shifts.Add(new StandingShift("Goblin Warrens", -40));
			report.Sort();
			Assert.AreEqual("Standing changed: Goblin Warrens -40, Realms of Men +25, and 1 more.", FishMMO.Client.StandingsNotice.ShiftLine(report, 2));
			Assert.AreEqual("Standing changed: Goblin Warrens -40, Realms of Men +25, Beasts +2.", FishMMO.Client.StandingsNotice.ShiftLine(report, 3));
			Assert.IsNull(FishMMO.Client.StandingsNotice.CrossingLine(report, FactionAllianceLevel.Enemy));
		}

		/// <summary>The editor's matrix shows the numbers the game uses, and its edits are the bonds the game reads.</summary>
		[Test]
		public void TheGroupMatrix_ShowsWhatTheGameUses_AndEditsIt()
		{
			KillGroups g = NewKillGroups();
			var kins = new[] { g.Victim.Kin, g.Ally.Kin, g.Enemy.Kin, g.Bystander.Kin };
			var factions = new[] { g.Victim, g.Cousin, g.Ally, g.Enemy, g.EnemyCousin, g.Bystander };
			var matrix = new FactionGroupMatrix(kins, factions);
			for (int a = 0; a < matrix.Groups.Count; ++a)
			{
				for (int b = 0; b < matrix.Groups.Count; ++b)
				{
					Assert.AreEqual(FactionRelations.GroupScore(matrix.Groups[a], matrix.Groups[b]), matrix[a, b].Score, $"{matrix.Groups[a].name} and {matrix.Groups[b].name}");
				}
			}

			int before = FactionRelations.GroupScore(g.Victim.Kin, g.Bystander.Kin);
			FactionGroupMatrix.SetBond(g.Bystander.Kin, g.Victim.Kin, -5000);
			FactionRelations.Invalidate();
			Assert.Less(FactionRelations.GroupScore(g.Victim.Kin, g.Bystander.Kin), before - 3000, "a new bond turns them hostile");
			FactionGroupMatrix.SetBond(g.Victim.Kin, g.Bystander.Kin, 0);
			Assert.AreEqual(0, FactionGroupMatrix.Bond(g.Victim.Kin, g.Bystander.Kin), "cleared from whichever group held it");

			FactionGroupMatrix.SetBond(g.Victim.Kin, g.Ally.Kin, 100);
			Assert.AreEqual(1, g.Victim.Kin.Bonds.Count, "an existing bond is changed, not repeated");
			Assert.AreEqual(100, FactionGroupMatrix.Bond(g.Ally.Kin, g.Victim.Kin));

			FactionGroupMatrix.MoveFaction(g.Cousin, g.Enemy.Kin);
			Assert.AreSame(g.Enemy.Kin, g.Cousin.Kin);
			Assert.AreEqual(FactionRosterBuilder.RaceAffinity(g.Enemy.Kin.Centre, g.Cousin.name), g.Cousin.Affinity, "it takes a place in its new group");
		}

		/// <summary>The groups are authored in the Dashboard, with the module's other tools; none of them is in the menu bar.</summary>
		[Test]
		public void TheFactionTools_AreADashboardPage_AndNotInTheMenu()
		{
			Assert.IsTrue(DashboardCategoryProviders.All.Exists(p => p.GetType().Name == "FactionDashboardCategories"), "the module's provider is found");
			foreach (System.Reflection.MethodInfo method in UnityEditor.TypeCache.GetMethodsWithAttribute<UnityEditor.MenuItem>())
			{
				Assert.AreNotSame(typeof(FactionGroupsPage).Assembly, method.DeclaringType.Assembly, $"{method.DeclaringType.Name}.{method.Name} is in the menu");
			}
			Assert.IsNotNull(new FactionGroupsPage(), "it opens on the project's own assets");
		}

		/// <summary>A saved group number comes back by the group's ID, and is not a change to save again.</summary>
		[Test]
		public void ASavedGroupNumber_IsRestoredByTheGroupsID()
		{
			KillGroups g = NewKillGroups();
			FactionController player = PlayerOf("RestorePlayer", 9761, g.Victim);
			FactionGroupStanding restored = player.RestoreGroupStanding(g.Enemy.Kin.ID, 1234);
			Assert.IsNotNull(restored);
			Assert.IsFalse(restored.PersistenceDirty);
			Assert.AreEqual(FactionRelations.BaselineStanding(g.Victim, g.Enemy) + 1234, player.GetStanding(g.Enemy));
			Assert.IsNull(player.RestoreGroupStanding(g.Enemy.ID, 1234), "a faction's row is not a group's");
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
			Assert.AreEqual(own.name, source.FactionName, "which is what a target frame's reason names");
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

		// ── Two players: the side each has come to stand with ────────────────────

		/// <summary>Kills members of <paramref name="victim"/> as play does, <paramref name="times"/> over.</summary>
		private static void Kill(FactionController killer, FactionController victim, int times)
		{
			for (int i = 0; i < times; ++i)
			{
				killer.AdjustFaction(victim, 0.01f, 0.01f);
			}
		}

		/// <summary>Two players who have earned nothing stand exactly as their races do, whichever asks.</summary>
		[Test]
		public void PlayersWhoHaveEarnedNothing_StandAsTheirRacesDo()
		{
			Roster r = NewRoster();
			FactionTemplate[] all = { r.Men, r.Elves, r.Orcs, r.Traders };
			long id = 9800;
			foreach (FactionTemplate a in all)
			{
				foreach (FactionTemplate b in all)
				{
					FactionController one = PlayerOf("SideOne", ++id, a);
					FactionController two = PlayerOf("SideTwo", ++id, b);
					Assert.AreEqual(FactionRelations.Score(a, b), FactionController.StandingBetween(one, two), $"{a.name} and {b.name}");
					Assert.AreEqual(new[] { a }, one.Side.Members);
				}
			}
		}

		/// <summary>An orc who turns on the horde stops being one of it, then joins the side of those they have won over.</summary>
		[Test]
		public void AnOrcWhoTurnsOnTheHorde_BecomesTheFriendOfItsEnemies()
		{
			Roster r = NewRoster();
			FactionController orc = PlayerOf("ReformedOrc", 9901, r.Orcs);
			FactionController horde = PlayerOf("LoyalOrc", 9902, r.Orcs);
			FactionController man = PlayerOf("LoyalMan", 9903, r.Men);
			FactionController victim = DerivedMember("HordeRaider", 9904, r.Orcs);

			Assert.AreEqual(FactionAllianceLevel.Enemy, orc.GetDisplayedAllianceLevel(man));
			Assert.AreEqual(FactionAllianceLevel.Ally, orc.GetDisplayedAllianceLevel(horde));

			// Out of the horde before anyone else has taken them in.
			orc.SetFaction(r.Orcs.ID, 0, skipEvent: true);
			Assert.AreEqual(0, orc.Side.Members.Count, "an outcast stands with no one");
			Assert.AreEqual(FactionAllianceLevel.Neutral, orc.GetAllianceLevel(man));

			Kill(orc, victim, 200);
			CollectionAssert.DoesNotContain(orc.Side.Members, r.Orcs);
			CollectionAssert.Contains(orc.Side.Members, r.Men, "the horde's enemies have taken them in");
			Assert.AreEqual(FactionAllianceLevel.Ally, orc.GetDisplayedAllianceLevel(man));
			Assert.AreEqual(FactionAllianceLevel.Ally, man.GetDisplayedAllianceLevel(orc), "both see it");
			Assert.AreEqual(FactionAllianceLevel.Enemy, orc.GetAllianceLevel(horde), "and the horde is their enemy");
			Assert.AreEqual(FactionAllianceLevel.Enemy, horde.GetAllianceLevel(orc));
			Assert.AreEqual(FactionAllianceLevel.Neutral, man.GetAllianceLevel(orc), "goodwill is shown; the rules know only enemies and companions");
		}

		/// <summary>Fighting for your own people does not cost you them.</summary>
		[Test]
		public void AManWhoFightsTheHorde_StaysOnTheSideOfMen()
		{
			Roster r = NewRoster();
			FactionController soldier = PlayerOf("Soldier", 9911, r.Men);
			FactionController man = PlayerOf("Farmer", 9912, r.Men);
			FactionController orc = PlayerOf("OrcPlayer", 9913, r.Orcs);
			FactionController victim = DerivedMember("HordeVictim", 9914, r.Orcs);
			for (int i = 0; i < 40; ++i)
			{
				Kill(soldier, victim, 25);
				Assert.AreEqual(FactionAllianceLevel.Ally, soldier.GetDisplayedAllianceLevel(man));
				Assert.AreEqual(FactionAllianceLevel.Enemy, soldier.GetAllianceLevel(orc));
			}
			Assert.AreSame(r.Men, soldier.Side.Members[0]);
		}

		/// <summary>Someone who has made an enemy of a people is their enemy, whatever side they are otherwise on.</summary>
		[Test]
		public void AKillerOfElves_IsTheElvesEnemy_ThoughMenStandWithThem()
		{
			Roster r = NewRoster();
			FactionController man = PlayerOf("ElfSlayer", 9921, r.Men);
			FactionController elf = PlayerOf("ElfPlayer", 9922, r.Elves);
			man.SetFaction(r.Elves.ID, -9000, skipEvent: true);
			Assert.AreSame(r.Men, man.Side.Members[0], "precondition: still on the side of men");
			Assert.AreEqual(FactionAllianceLevel.Enemy, elf.GetAllianceLevel(man));
			Assert.AreEqual(FactionAllianceLevel.Enemy, man.GetAllianceLevel(elf), "whichever side asks");
		}

		/// <summary>
		/// A client holds only the band of another player's standings. It must reach the server's answer all the same, at
		/// every step of a change of side, or the target card and the harm rule disagree.
		/// </summary>
		[Test]
		public void AnObserver_ReachesTheServersAnswer_AtEveryStep()
		{
			Roster r = NewRoster();
			FactionController server = PlayerOf("SideServer", 9931, r.Orcs);
			FactionController man = PlayerOf("SideViewer", 9932, r.Men);
			FactionController victim = DerivedMember("SideVictim", 9933, r.Orcs);
			FactionController observer = Standalone("SideObserver", 9934);
			var seen = new HashSet<FactionAllianceLevel>();
			for (int step = 0; step < 60; ++step)
			{
				Writer payload = new Writer();
				server.WritePayload(null, payload);
				Reader reader = new Reader(payload.GetArraySegment(), null);
				observer.ReadPayload(null, reader);
				Assert.AreEqual(0, reader.Remaining);

				Assert.AreEqual(FactionController.StandingBetween(server, man), FactionController.StandingBetween(observer, man), $"step {step}");
				Assert.AreEqual(man.GetAllianceLevel(server), man.GetAllianceLevel(observer), $"step {step}");
				seen.Add(man.GetDisplayedAllianceLevel(observer));
				Kill(server, victim, 4);
			}
			Assert.AreEqual(3, seen.Count, "from enemy, through neutral, to ally");
		}

		// ── What a kill counts against, and when ─────────────────────────────────

		private static int[] GroupNumbers(FactionController factions)
		{
			var numbers = new int[FactionRelations.Groups.Count];
			for (int i = 0; i < numbers.Length; ++i)
			{
				numbers[i] = factions.GroupStandings.TryGetValue(FactionRelations.Groups[i].ID, out FactionGroupStanding standing) ? standing.Value : 0;
			}
			return numbers;
		}

		/// <summary>A player who has earned nothing, and a soldier of their own side, count as one of their race.</summary>
		[Test]
		public void KillingAPlayer_CountsAsTheirRace_WhileTheyAreOfIt()
		{
			KillGroups g = NewKillGroups();
			FactionController ofNpc = PlayerOf("NpcKiller", 9771, g.Bystander);
			FactionController ofPlayer = PlayerOf("PlayerKiller", 9772, g.Bystander);
			Kill(ofNpc, DerivedMember("NpcOrcVictim", 9773, g.Victim), 1);
			Kill(ofPlayer, PlayerOf("PlayerOrcVictim", 9774, g.Victim), 1);
			CollectionAssert.AreEqual(GroupNumbers(ofNpc), GroupNumbers(ofPlayer));
		}

		/// <summary>An orc who has gone over to the elves is a loss to the elves, and no loss to the horde.</summary>
		[Test]
		public void KillingAPlayer_CountsAgainstTheSideTheyAreOnNow()
		{
			KillGroups g = NewKillGroups();
			FactionController turncoat = PlayerOf("Turncoat", 9781, g.Victim);
			Kill(turncoat, DerivedMember("TurncoatsVictim", 9782, g.Victim), 180);
			CollectionAssert.DoesNotContain(turncoat.Side.Members, g.Victim, "precondition: out of the horde");
			CollectionAssert.Contains(turncoat.Side.Members, g.Enemy, "precondition: in with the elves");

			FactionController killer = PlayerOf("TurncoatKiller", 9783, g.Bystander);
			Kill(killer, turncoat, 1);
			Assert.Less(killer.GroupStandings[g.Enemy.Kin.ID].Value, 0, "the elves have lost one of theirs");
			Assert.Greater(killer.GroupStandings[g.Victim.Kin.ID].Value, 0, "the horde is glad of it");
			foreach (int number in GroupNumbers(killer))
			{
				Assert.LessOrEqual(Mathf.Abs(number), 100, "a side of many is still one kill");
			}
		}

		/// <summary>An outcast belongs to no side, so nobody minds.</summary>
		[Test]
		public void KillingAnOutcast_MovesNothing()
		{
			KillGroups g = NewKillGroups();
			FactionController outcast = PlayerOf("Outcast", 9791, g.Victim);
			outcast.SetFaction(g.Victim.ID, 0, skipEvent: true);
			Assert.AreEqual(0, outcast.Side.Members.Count, "precondition");
			FactionController killer = PlayerOf("OutcastKiller", 9792, g.Bystander);
			Kill(killer, outcast, 5);
			Assert.AreEqual(0, killer.GroupStandings.Count);
			Assert.AreEqual(0, killer.Factions.Count);
		}

		/// <summary>Stands characters in a scene of their own.</summary>
		private void StandIn(Scene scene, params FactionController[] characters)
		{
			foreach (FactionController factions in characters)
			{
				SceneManager.MoveGameObjectToScene(factions.gameObject, scene);
				((MockCharacter)factions.Character).GameObject = factions.gameObject;
			}
		}

		/// <summary>Nothing done in an arena reaches the factions, and the same kill outside one does.</summary>
		[Test]
		public void AKillInAnArena_MovesNothing()
		{
			KillGroups g = NewKillGroups();
			FactionController killer = PlayerOf("ArenaKiller", 9801, g.Enemy);
			FactionController player = PlayerOf("ArenaPlayer", 9802, g.Victim);
			FactionController npc = DerivedMember("ArenaNpc", 9803, g.Victim);
			Scene arena = EditorSceneManager.NewPreviewScene();
			try
			{
				StandIn(arena, killer, player, npc);
				ArenaTeamRegistry.Publish(arena.handle, new Dictionary<long, int> { { 9801, 0 }, { 9802, 1 } }, live: true);
				Kill(killer, player, 3);
				Kill(killer, npc, 3);
				Assert.AreEqual(0, killer.GroupStandings.Count);

				ArenaTeamRegistry.Unpublish(arena.handle);
				Kill(killer, player, 1);
				Assert.AreEqual(-100, killer.GroupStandings[g.Victim.Kin.ID].Value);
			}
			finally
			{
				ArenaTeamRegistry.Unpublish(arena.handle);
				EditorSceneManager.ClosePreviewScene(arena);
			}
		}

		/// <summary>A match between two characters, as a duel is: it decides their alliance and no one else's.</summary>
		private sealed class MatchRelation : IHarmRelation
		{
			public ICharacter First, Second;
			public int Order => 0;
			public HarmJudgement Judge(ICharacter attackerSide, ICharacter defenderSide) => HarmJudgement.Undecided;
			public void OnAllowed(ICharacter attackerSide, ICharacter defenderSide) { }
			public void OnRefusedAttack(ICharacter attackerSide, ICharacter defenderSide, long castKey, IHarmRelation refusedBy) { }
			public bool TryResolveAlliance(ICharacter a, ICharacter b, out FactionAllianceLevel level)
			{
				level = FactionAllianceLevel.Enemy;
				return (ReferenceEquals(a, First) && ReferenceEquals(b, Second)) || (ReferenceEquals(a, Second) && ReferenceEquals(b, First));
			}
		}

		/// <summary>A duel's opponents owe the factions nothing for each other; an outsider who kills one does.</summary>
		[Test]
		public void AKillInADuel_MovesNothing_ForTheDuellists()
		{
			KillGroups g = NewKillGroups();
			FactionController first = PlayerOf("DuelFirst", 9811, g.Enemy);
			FactionController second = PlayerOf("DuelSecond", 9812, g.Victim);
			FactionController outsider = PlayerOf("DuelOutsider", 9813, g.Enemy);
			HarmRule.Rediscover();
			((List<IHarmRelation>)HarmRule.Relations).Insert(0, new MatchRelation { First = first.Character, Second = second.Character });
			try
			{
				Kill(first, second, 1);
				Kill(second, first, 1);
				Assert.AreEqual(0, first.GroupStandings.Count);
				Assert.AreEqual(0, second.GroupStandings.Count);
				Kill(outsider, second, 1);
				Assert.AreEqual(-100, outsider.GroupStandings[g.Victim.Kin.ID].Value);
			}
			finally
			{
				HarmRule.Rediscover();
			}
		}

		/// <summary>
		/// A dungeon's kills wait through every fight in it and count once, when it is completed: at once for whoever is out of
		/// combat, at the end of the last fight for whoever is still in one. A run elsewhere is no business of theirs.
		/// </summary>
		[Test]
		public void KillsInADungeon_WaitForItsCompletion_AndCountOnce()
		{
			KillGroups g = NewKillGroups();
			FactionController rested = PlayerOf("DungeonRested", 9821, g.Bystander);
			FactionController fighting = PlayerOf("DungeonFighting", 9822, g.Bystander);
			FactionController elsewhere = PlayerOf("DungeonElsewhere", 9823, g.Bystander);
			FactionController monster = DerivedMember("DungeonMonster", 9824, g.Victim);
			var told = new Dictionary<ICharacter, int>();
			void Count(ICharacter character) => told[character] = told.TryGetValue(character, out int times) ? times + 1 : 1;
			Scene dungeon = EditorSceneManager.NewPreviewScene();
			Scene other = EditorSceneManager.NewPreviewScene();
			IFactionStandings.OnStandingsShifted += Count;
			try
			{
				StandIn(dungeon, rested, fighting, monster);
				StandIn(other, elsewhere);
				DungeonRunRegistry.Begin(dungeon.handle);
				DungeonRunRegistry.Begin(other.handle);
				Kill(elsewhere, monster, 1);
				for (int fight = 0; fight < 3; ++fight)
				{
					foreach (FactionController member in new[] { rested, fighting })
					{
						member.Character.EnableFlags(CharacterFlags.IsInCombat);
						Kill(member, monster, 4);
						member.Character.DisableFlags(CharacterFlags.IsInCombat);
						Kill(member, monster, 1);
					}
				}
				Assert.AreEqual(0, rested.GroupStandings.Count, "nothing counts before the end, and a save taken now has none of it");
				Assert.AreEqual(0, told.Count, "and nobody is told anything");

				fighting.Character.EnableFlags(CharacterFlags.IsInCombat);
				new CompleteDungeonAction().Execute(monster.Character, null);
				Assert.IsFalse(DungeonRunRegistry.IsUnderWay(dungeon.handle));
				FactionGroupStanding held = rested.GroupStandings[g.Victim.Kin.ID];
				Assert.AreEqual(-1500, held.Value);
				Assert.IsTrue(held.PersistenceDirty, "and now it is saved");
				Assert.AreEqual(1, told[rested.Character], "once for the whole run");
				Assert.AreEqual(0, fighting.GroupStandings[g.Victim.Kin.ID].Value, "not in the middle of a fight");
				fighting.Character.DisableFlags(CharacterFlags.IsInCombat);
				fighting.SettleKills();
				Assert.AreEqual(-1500, fighting.GroupStandings[g.Victim.Kin.ID].Value);
				Assert.AreEqual(0, elsewhere.GroupStandings.Count, "the other dungeon is still being fought");

				Assert.IsFalse(DungeonRunRegistry.Complete(dungeon.handle), "a run is completed once");
				Kill(rested, monster, 1);
				Assert.AreEqual(-1600, held.Value, "after it, a kill is a kill like any other");
			}
			finally
			{
				IFactionStandings.OnStandingsShifted -= Count;
				DungeonRunRegistry.End(dungeon.handle);
				DungeonRunRegistry.End(other.handle);
				foreach (FactionController member in new[] { rested, fighting, elsewhere })
				{
					member.ResetState(true);
				}
				EditorSceneManager.ClosePreviewScene(dungeon);
				EditorSceneManager.ClosePreviewScene(other);
			}
		}

		/// <summary>
		/// Only who is there at the end is rewarded: whoever walked out, and everyone in a run that never ends well, has
		/// nothing. A player spawned afresh into the same run (a lost connection) still has what they did in it.
		/// </summary>
		[Test]
		public void LeavingADungeonEarly_IsRewardedNothing_AndComingBackToItIsNotLeaving()
		{
			KillGroups g = NewKillGroups();
			FactionController quitter = PlayerOf("DungeonQuitter", 9831, g.Bystander);
			FactionController dropped = PlayerOf("DungeonDropped", 9832, g.Bystander);
			FactionController returned = PlayerOf("DungeonReturned", 9832, g.Bystander);
			FactionController monster = DerivedMember("DungeonMonster", 9833, g.Victim);
			Scene dungeon = EditorSceneManager.NewPreviewScene();
			Scene outside = EditorSceneManager.NewPreviewScene();
			try
			{
				StandIn(dungeon, quitter, dropped, monster);
				DungeonRunRegistry.Begin(dungeon.handle);
				Kill(quitter, monster, 5);
				Kill(dropped, monster, 5);

				StandIn(outside, quitter);
				dropped.ResetState(true);
				StandIn(outside, dropped);
				StandIn(dungeon, returned);
				returned.AwaitDungeon();

				Assert.IsTrue(DungeonRunRegistry.Complete(dungeon.handle));
				Assert.AreEqual(0, quitter.GroupStandings.Count, "left early: nothing");
				Assert.AreEqual(-500, returned.GroupStandings[g.Victim.Kin.ID].Value, "back for the end: all of it");

				// The same scene handle again, as a later run would have it.
				StandIn(dungeon, quitter);
				DungeonRunRegistry.Begin(dungeon.handle);
				quitter.AwaitDungeon();
				DungeonRunRegistry.Complete(dungeon.handle);
				Assert.AreEqual(0, quitter.GroupStandings.Count, "a finished run keeps nothing for the next one");

				DungeonRunRegistry.Begin(dungeon.handle);
				Kill(quitter, monster, 5);
				DungeonRunRegistry.End(dungeon.handle);
				Assert.IsFalse(DungeonKillLedger.TryTake(dungeon.handle, quitter.Character.ID, out _), "nor does one that closed unfinished");
				Assert.AreEqual(0, quitter.GroupStandings.Count);
			}
			finally
			{
				DungeonRunRegistry.End(dungeon.handle);
				foreach (FactionController member in new[] { quitter, dropped, returned })
				{
					member.ResetState(true);
				}
				EditorSceneManager.ClosePreviewScene(dungeon);
				EditorSceneManager.ClosePreviewScene(outside);
			}
		}

		/// <summary>The target frame's reason names the standing that decided the level, for players and NPCs alike.</summary>
		[Test]
		public void TheReason_NamesTheStandingThatDecided()
		{
			Roster r = NewRoster();
			FactionController man = PlayerOf("ReasonMan", 9781, r.Men);
			FactionController orc = PlayerOf("ReasonOrc", 9782, r.Orcs);
			FactionController npc = DerivedMember("ReasonNpc", 9783, r.Elves);

			AllianceReason reason = man.GetAllianceReason(npc);
			Assert.AreEqual(new AllianceReason(FactionAllianceLevel.Ally, AllianceCause.Standing, r.Elves.name, man.GetStanding(r.Elves)), reason,
				"goodwill is shown as an ally");
			Assert.AreEqual(FactionAllianceLevel.Neutral, man.GetAllianceLevel(npc), "and changes no rule");

			man.SetFaction(r.Elves.ID, -4200, skipEvent: true);
			reason = man.GetAllianceReason(npc);
			Assert.AreEqual(new AllianceReason(FactionAllianceLevel.Enemy, AllianceCause.Standing, r.Elves.name, -4200), reason);
			Assert.AreEqual($"Your standing with {r.Elves.name}: -4,200", UITKTarget.ReasonText(reason));

			Assert.AreEqual(new AllianceReason(FactionAllianceLevel.Enemy, AllianceCause.Side, r.Orcs.name, FactionRelations.Score(r.Men, r.Orcs)),
				man.GetAllianceReason(orc), "a player who has earned nothing stands with their race");

			// Won over the orcs' enemies, and the orc won over men: friends, whatever race either is.
			orc.SetFaction(r.Orcs.ID, -5000, skipEvent: true);
			orc.SetFaction(r.Men.ID, 5000, skipEvent: true);
			reason = man.GetAllianceReason(orc);
			Assert.AreEqual(new AllianceReason(FactionAllianceLevel.Ally, AllianceCause.Side, r.Men.name, FactionSide.Relation(man.Side, orc.Side)), reason);
			StringAssert.StartsWith($"Sides with {r.Men.name} (+", UITKTarget.ReasonText(reason));

			// The same level as the badge and the nameplate, whatever the reason.
			foreach (FactionController other in new[] { orc, npc })
			{
				Assert.AreEqual(man.GetDisplayedAllianceLevel(other), man.GetAllianceReason(other).Level);
			}
			Assert.AreEqual(default(AllianceReason), man.GetAllianceReason(man), "no reason toward oneself");
			Assert.AreEqual(default(AllianceReason), man.GetAllianceReason(null));
		}

		/// <summary>An aggressive NPC is an enemy whatever the standing: the reason says so, and still names its faction.</summary>
		[Test]
		public void TheReason_ForAnAggressiveNpc_IsThatItAttacksOnSight()
		{
			FactionKinTemplate folk = NewKin("Folk");
			RaceTemplate race = NewRace("ReasonRaiders");
			FactionTemplate raiders = NewFaction("ReasonRaiders", folk, 0, cache: true, race: race);
			FactionController man = PlayerOf("ReasonVictim", 9784, raiders);

			NPC npc = NewCharacter<NPC>("ReasonRaider", -9785);
			npc.SetRaceTemplateOnSpawn(race);
			FactionController raider = FactionsOf(npc);
			Assert.AreEqual(AllianceCause.Standing, man.GetAllianceReason(raider).Cause, "precondition: peaceful");

			typeof(NPC).GetField("isAggressive", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(npc, true);
			Assert.IsTrue(raider.IsAggressive, "precondition");
			AllianceReason reason = man.GetAllianceReason(raider);
			Assert.AreEqual(new AllianceReason(FactionAllianceLevel.Enemy, AllianceCause.AttacksOnSight, raiders.name, man.GetStanding(raiders)), reason);

			// The card never prints goodwill beside "Enemy"; a hostile standing is a second reason and is shown.
			foreach (int goodwill in new[] { 0, 1, 6071 })
			{
				man.SetFaction(raiders.ID, goodwill, skipEvent: true);
				Assert.AreEqual("Attacks on sight", UITKTarget.ReasonText(man.GetAllianceReason(raider)), goodwill.ToString());
			}
			man.SetFaction(raiders.ID, -4200, skipEvent: true);
			Assert.AreEqual($"Attacks on sight. Your standing with {raiders.name}: -4,200", UITKTarget.ReasonText(man.GetAllianceReason(raider)));
		}

		/// <summary>Goodwill reads "Friendly"; "Ally" is kept for a side the rules know (party, guild, companion, arena team).</summary>
		[Test]
		public void TheBadge_TellsGoodwillFromAnAlly()
		{
			foreach (AllianceCause cause in System.Enum.GetValues(typeof(AllianceCause)))
			{
				bool goodwill = cause == AllianceCause.Standing || cause == AllianceCause.Side;
				Assert.AreEqual(goodwill ? "Friendly" : "Ally", UITKTarget.BadgeText(new AllianceReason(FactionAllianceLevel.Ally, cause)), cause.ToString());
				Assert.AreEqual("Neutral", UITKTarget.BadgeText(new AllianceReason(FactionAllianceLevel.Neutral, cause)));
				Assert.AreEqual("Enemy", UITKTarget.BadgeText(new AllianceReason(FactionAllianceLevel.Enemy, cause)));
			}
		}

		/// <summary>Every cause a player can be shown has words, except those with nothing to add to the badge.</summary>
		[Test]
		public void EveryReason_HasWords()
		{
			foreach (AllianceCause cause in System.Enum.GetValues(typeof(AllianceCause)))
			{
				bool silent = cause == AllianceCause.None || cause == AllianceCause.Wildlife || cause == AllianceCause.SameFaction;
				string text = UITKTarget.ReasonText(new AllianceReason(FactionAllianceLevel.Enemy, cause, "Elves", -3000));
				Assert.AreEqual(silent, string.IsNullOrEmpty(text), cause.ToString());
			}
			Assert.IsEmpty(UITKTarget.ReasonText(new AllianceReason(FactionAllianceLevel.Neutral, AllianceCause.Standing)), "a side with no faction");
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
