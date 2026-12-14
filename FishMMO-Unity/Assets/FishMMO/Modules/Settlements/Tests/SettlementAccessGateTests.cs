using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The town access gate: standing bands through the gate, a character without a faction served in full, the core's
	/// gate registry (refusal wins, prices chain and clamp), and the surcharged price's rounding.
	/// </summary>
	[TestFixture]
	public class SettlementAccessGateTests
	{
		private readonly List<Object> created = new List<Object>();

		[SetUp]
		public void SetUp()
		{
			InteractionGates.Reset();
		}

		[TearDown]
		public void TearDown()
		{
			InteractionGates.Reset();
			foreach (Object asset in created)
			{
				if (asset != null)
				{
					Object.DestroyImmediate(asset);
				}
			}
			created.Clear();
		}

		private RaceTemplate Race(string name)
		{
			RaceTemplate race = ScriptableObject.CreateInstance<RaceTemplate>();
			race.name = name;
			created.Add(race);
			return race;
		}

		[Test]
		public void StandingBands_RefuseSurchargeOrServe_ThroughTheGate()
		{
			FakeFactionController townsfolk = new FakeFactionController { RaceTemplate = Race("SettlementGate_Orc") };

			(int standing, SettlementAccessLevel expected)[] cases =
			{
				(-10000, SettlementAccessLevel.Refused),
				(-FactionStandingBands.NeutralBand - 1, SettlementAccessLevel.Refused),
				(-FactionStandingBands.NeutralBand, SettlementAccessLevel.Surcharged),
				(0, SettlementAccessLevel.Surcharged),
				(FactionStandingBands.NeutralBand, SettlementAccessLevel.Surcharged),
				(FactionStandingBands.NeutralBand + 1, SettlementAccessLevel.Full),
				(10000, SettlementAccessLevel.Full),
			};
			foreach ((int standing, SettlementAccessLevel expected) in cases)
			{
				FakeFactionController customer = new FakeFactionController { Standing = standing };
				SettlementAccessLevel level = SettlementAccessGate.Judge(customer, townsfolk);
				LogAssert.AreEqual(expected, level, $"standing {standing}");
				LogAssert.AreEqual(expected == SettlementAccessLevel.Surcharged ? 125L : 100L,
					SettlementAccess.PriceFor(level, 100), $"the price of a 100 item at standing {standing}");
			}
		}

		[Test]
		public void ACharacterWithoutAFaction_ServesEveryoneInFull()
		{
			FakeFactionController enemy = new FakeFactionController { Standing = -10000 };

			LogAssert.AreEqual(SettlementAccessLevel.Full, SettlementAccessGate.Judge(enemy, null),
				"no faction controller at all: nothing to judge by");
			LogAssert.AreEqual(SettlementAccessLevel.Full, SettlementAccessGate.Judge(enemy, new FakeFactionController()),
				"a controller with neither a race nor a sworn faction fights for nothing");
			LogAssert.IsFalse(SettlementAccessGate.HasFaction(new FakeFactionController()));
			LogAssert.IsTrue(SettlementAccessGate.HasFaction(new FakeFactionController { RaceTemplate = Race("SettlementGate_Elf") }),
				"a race is a faction");

			LogAssert.AreEqual(SettlementAccessLevel.Full, SettlementAccessGate.Judge(null, new FakeFactionController { RaceTemplate = Race("SettlementGate_Dwarf") }),
				"a customer without a controller (no Factions module) is not refused");
		}

		[Test]
		public void NothingToJudge_IsAllowedAtTheListedPrice()
		{
			LogAssert.AreEqual(SettlementAccessLevel.Full, SettlementAccessGate.LevelFor(null, null));
			LogAssert.IsTrue(SettlementAccessGate.Instance.Allows(null, null));
			LogAssert.AreEqual(40L, SettlementAccessGate.Instance.BuyPrice(null, null, 40), "the listed price");
			LogAssert.IsNull(SettlementAccessGate.Instance.RefusalMessage(null, null), "no refusal line for what is not judged");
		}

		[Test]
		public void TheCoreRegistry_RefusalWins_PricesChain_NoGateServesAll()
		{
			IInteractable seller = new StubSeller();
			LogAssert.IsTrue(InteractionGates.Allows(null, seller), "no gate installed: everything allowed");
			LogAssert.AreEqual(100, InteractionGates.BuyPrice(null, seller, 100), "at the listed price");
			LogAssert.IsFalse(InteractionGates.TryGetRefusal(null, seller, out _));

			StubGate surcharge = new StubGate { Allow = true, Surcharge = true };
			StubGate refuse = new StubGate { Allow = false, Message = "No." };

			InteractionGates.Install(surcharge);
			InteractionGates.Install(surcharge);
			LogAssert.AreEqual(1, InteractionGates.Count, "installing twice installs once");
			LogAssert.IsTrue(InteractionGates.Allows(null, seller));
			LogAssert.AreEqual(125, InteractionGates.BuyPrice(null, seller, 100), "the gate sets the price");
			LogAssert.AreEqual(100, InteractionGates.BuyPrice(null, null, 100), "no seller: the listed price");
			LogAssert.AreEqual(0, InteractionGates.BuyPrice(null, seller, 0), "free stays free");
			LogAssert.AreEqual(-1, InteractionGates.BuyPrice(null, seller, -1), "not for sale stays not for sale");
			LogAssert.AreEqual(int.MaxValue, InteractionGates.BuyPrice(null, seller, int.MaxValue - 1), "clamped, never wrapped");

			InteractionGates.Install(refuse);
			LogAssert.IsFalse(InteractionGates.Allows(null, seller), "any refusing gate refuses");
			LogAssert.IsTrue(InteractionGates.TryGetRefusal(null, seller, out string message));
			LogAssert.AreEqual("No.", message, "and its line is the one said");

			LogAssert.IsTrue(InteractionGates.Uninstall(refuse));
			LogAssert.IsFalse(InteractionGates.Uninstall(refuse), "a gate that is not installed is not removed");
			LogAssert.IsTrue(InteractionGates.Allows(null, seller));
		}

		[Test]
		public void TheSettlementGate_InstallsIntoTheCore()
		{
			SettlementAccessGate.InstallSeam();
			SettlementAccessGate.InstallSeam();
			LogAssert.AreEqual(1, InteractionGates.Count, "the start-up install is idempotent");
			LogAssert.IsTrue(InteractionGates.Allows(null, null), "and lets through what it does not judge");
		}

		[Test]
		public void SurchargedPrices_RoundUpToAWholeCoin_ThroughTheGate()
		{
			SettlementAccessGate.InstallSeam();
			StubSeller seller = new StubSeller();
			LogAssert.AreEqual(100, InteractionGates.BuyPrice(null, seller, 100), "a seller the gate does not judge: the listed price");

			(long listed, long surcharged)[] cases = { (100, 125), (4, 5), (1, 2), (3, 4), (10, 13), (0, 0), (-1, -1) };
			foreach ((long listed, long surcharged) in cases)
			{
				LogAssert.AreEqual(surcharged, SettlementAccess.PriceFor(SettlementAccessLevel.Surcharged, listed), $"{listed} surcharged, rounded up");
				LogAssert.AreEqual(listed, SettlementAccess.PriceFor(SettlementAccessLevel.Full, listed), $"{listed} in full");
			}
		}

		/// <summary>A gate that answers as told.</summary>
		private sealed class StubGate : IInteractionGate
		{
			public bool Allow;
			public bool Surcharge;
			public string Message;

			public bool Allows(IPlayerCharacter character, IInteractable interactable) => Allow;

			public long BuyPrice(IPlayerCharacter character, IInteractable interactable, long listedPrice) =>
				Surcharge ? SettlementAccess.SurchargedPrice(listedPrice) : listedPrice;

			public string RefusalMessage(IPlayerCharacter character, IInteractable interactable) => Message;
		}

		/// <summary>An interactable that is not a character (so the town gate does not judge it); only its identity is used.</summary>
		private sealed class StubSeller : IInteractable
		{
			public long ID { get; set; }
			public GameObject GameObject => null;
			public Transform Transform => null;
			public string Name => "Stub";
			public string Title => "";
			public Color TitleColor => Color.white;
			public double InteractRateLimit => 0;
			public List<Trigger> OnInteractTriggers { get; } = new List<Trigger>();
			public bool InRange(Transform transform) => true;
			public bool CanInteract(IPlayerCharacter character) => true;
			public bool TryConsumeInteractRateLimit(IPlayerCharacter character) => true;
			public bool ExecuteOnInteract(EventData eventData) => false;
		}

		/// <summary>A faction controller with a fixed standing toward everyone, and a race or sworn faction as set.</summary>
		private sealed class FakeFactionController : IFactionController
		{
			public int Standing;
			public RaceTemplate RaceTemplate { get; set; }
			public CachedScriptableObject AllegianceTemplate { get; set; }
			public int StandingToward(IFactionController other) => Standing;

			public bool IsAggressive => false;
			public List<Trigger> OnFactionChangeTriggers { get; } = new List<Trigger>();
			public ICharacter Character => null;
			public bool Initialized => true;
			public void InitializeOnce(ICharacter character) { }
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }
			public void CopyFrom(IFactionController factionController) { }
			public void SetFaction(int templateID, int value, bool skipEvent = false) { }
			public void AdjustFaction(IFactionController defenderFactionController, float alliedPercentToSubtract, float hostilePercentToAdd) { }
			public FactionAllianceLevel GetAllianceLevel(IFactionController otherFactionController) => FactionAllianceLevel.Neutral;
			public Color GetAllianceLevelColor(IFactionController otherFactionController) => Color.white;
		}
	}
}
