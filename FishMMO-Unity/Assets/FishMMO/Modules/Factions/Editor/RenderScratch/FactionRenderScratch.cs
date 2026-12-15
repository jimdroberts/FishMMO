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
			// The whole cloud, and zoomed in on the character's own people, where names show.
			AllPanelsRender.ExtraCaptures["UIFactions"] = new List<(string label, System.Action<GameObject, UIDocument> populate)>
			{
				("UIFactions", (h, d) => Panels.Character<UITKFactions>(h, d)),
				("UIFactions-Zoomed", ZoomedFactions),
			};
			AllPanelsRender.ExtraPopulators["UITarget"] = TargetFrame;
		}

		/// <summary>The target frame with both cards up: an enemy of one faction pinned, a character of another under the pointer.</summary>
		private static void TargetFrame(GameObject host, UIDocument document)
		{
			UITKTarget panel = Panels.Character<UITKTarget>(host, document);
			Frame(panel, host, "pinnedCard", "a thistlekin raider", 2001L, "Thistlekin", -9000);
			Frame(panel, host, "hoverCard", "Captain Aldous", 2002L, "Human", 6000);
		}

		private static void Frame(UITKTarget panel, GameObject host, string card, string name, long id, string faction, int standing)
		{
			GameObject body = new GameObject(name);
			body.transform.SetParent(host.transform);
			PlayerCharacter target = Rig.BuildOther(body, name, id);
			FactionTemplate own = Fixtures.Load<FactionTemplate>("Assets/FishMMO/Modules/Factions/Templates")
				.Find(f => f.name.IndexOf(faction, System.StringComparison.OrdinalIgnoreCase) >= 0);
			if (target.TryGet(out IFactionStandings theirs) && theirs is FakeFactions fake)
			{
				fake.Own = own;
			}
			if (own != null && Rig.Character.TryGet(out IFactionStandings mine))
			{
				mine.SetFaction(own.ID, standing);
			}

			const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
			object model = typeof(UITKTarget).GetField(card, Hidden).GetValue(panel);
			typeof(UITKTarget).GetMethod("ResolveCard", Hidden).Invoke(panel, new[] { model, body.transform });
			typeof(UITKTarget).GetMethod("ApplyCardState", Hidden).Invoke(panel, new[] { model });
		}

		private static void ZoomedFactions(GameObject host, UIDocument document)
		{
			Panels.Character<UITKFactions>(host, document);
			FactionCloudView cloud = document.rootVisualElement.Q<FactionCloudView>();
			/* From the editor's update until it holds: the harness starts the window again on its first frames, which clears
			 * the cloud and its zoom as another character would. */
			void Zoom()
			{
				if (document == null || cloud.panel == null)
				{
					EditorApplication.update -= Zoom;
					return;
				}
				for (int i = 0; i < cloud.Count && cloud.Zoom <= 1f && cloud.contentRect.width > 2f; ++i)
				{
					if (ReferenceEquals(cloud.FactionAt(i), cloud.Star))
					{
						cloud.ZoomAt(cloud.ScreenAt(i), 5f);
					}
				}
			}
			EditorApplication.update += Zoom;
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

		public string FactionName => Own != null ? Own.Name : null;

		public FactionAllianceLevel GetAllianceLevel(IFactionController other) =>
			other is IFactionStandings theirs ? FactionController.GetAllianceLevelForStanding(GetStanding(theirs.OwnFaction)) : FactionAllianceLevel.Neutral;
		public Color GetAllianceLevelColor(IFactionController other) => Color.white;
	}

}
