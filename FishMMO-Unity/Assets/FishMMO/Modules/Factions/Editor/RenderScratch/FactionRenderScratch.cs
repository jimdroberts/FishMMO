using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.RenderScratch
{
	/// <summary>The Factions module's pieces of the render probes (ZZRenderScratch), registered through its hooks.</summary>
	internal static class FactionRenderScratch
	{
		[InitializeOnLoadMethod]
		private static void Install()
		{
			Rig.ExtraFakes -= AddFakes;
			Rig.ExtraFakes += AddFakes;
			Fixtures.ExtraFixtures -= Factions;
			Fixtures.ExtraFixtures += Factions;
			AllPanelsRender.ExtraPopulators["UIFactions"] = (h, d) => Panels.Character<UITKFactions>(h, d);
		}

		private static void AddFakes(ICharacter character, Dictionary<System.Type, ICharacterBehaviour> behaviours)
		{
			FakeFactions factions = new FakeFactions(character);
			Rig.Register<IFactionController>(behaviours, factions);
			Rig.Register<IFactionStandings>(behaviours, factions);
		}

		// ── Factions ────────────────────────────────────────────────

		private static void Factions(ICharacter character)
		{
			if (!character.TryGet(out IFactionStandings standings) || !(standings is FakeFactions fake)) { return; }

			// Every faction (kin, race and non-race folders alike): the window lists them all.
			List<FactionTemplate> templates = Fixtures.Load<FactionTemplate>("Assets/FishMMO/Modules/Factions/Templates");

			// The character is one of the humans when there are any, else of the first race faction found.
			FactionTemplate own = null;
			for (int i = 0; i < templates.Count && own == null; ++i)
			{
				if (templates[i].Kind == FactionKind.Race && templates[i].name.IndexOf("Human", System.StringComparison.OrdinalIgnoreCase) >= 0)
				{
					own = templates[i];
				}
			}
			for (int i = 0; i < templates.Count && own == null; ++i)
			{
				if (templates[i].Kind == FactionKind.Race)
				{
					own = templates[i];
				}
			}
			fake.Own = own;

			// A few earned standings on top of the derived ones, so the card's "earned" line renders too.
			int[] earned = { 8200, -4500, 1500, -9000, 3000 };
			int step = Mathf.Max(1, templates.Count / (earned.Length + 1));
			for (int i = 0, e = 0; i < templates.Count && e < earned.Length; i += step)
			{
				if (!ReferenceEquals(templates[i], own))
				{
					fake.SetFaction(templates[i].ID, earned[e++]);
				}
			}
		}

	}

	/// <summary>Faction standings fake: earned rows over the derived relations of one own faction, as the real controller keeps them.</summary>
	public sealed class FakeFactions : IFactionStandings
	{
		private readonly Dictionary<int, Faction> earned = new Dictionary<int, Faction>();

		public FakeFactions(ICharacter character) { Character = character; }

		public ICharacter Character { get; private set; }
		public bool Initialized => true;
		public void InitializeOnce(ICharacter character) { Character = character; }
		public void OnStartCharacter() { }
		public void OnStopCharacter() { }

		/// <summary>The faction the fake character is (its race's).</summary>
		public FactionTemplate Own { get; set; }

		public bool IsAggressive { get; set; }
		public Dictionary<int, Faction> Factions => earned;
		public FactionTemplate OwnFaction => Own;
		public FactionTemplate BaselineFaction => Own;
		public bool HasOwnStandings => true;
		public RaceTemplate RaceTemplate { get; set; }
		public List<Trigger> OnFactionChangeTriggers { get; } = new List<Trigger>();

		public void CopyFrom(IFactionController other) { }

		public int GetStanding(FactionTemplate faction)
		{
			if (faction == null) { return 0; }
			return earned.TryGetValue(faction.ID, out Faction row) ? row.Value : FactionRelations.BaselineStanding(Own, faction);
		}

		public void SetFaction(int templateID, int value, bool skipEvent = false)
		{
			Faction faction = new Faction(templateID, value);
			if (faction.Template != null) { earned[templateID] = faction; }
		}

		public void AdjustFaction(IFactionController defender, float alliedPercent, float hostilePercent) { }

		public void Add(FactionTemplate template, int amount = 1)
		{
			if (template != null) { SetFaction(template.ID, GetStanding(template) + amount); }
		}

		public FactionAllianceLevel GetAllianceLevel(IFactionController other) => FactionAllianceLevel.Neutral;
		public Color GetAllianceLevelColor(IFactionController other) => Color.white;
	}

}
