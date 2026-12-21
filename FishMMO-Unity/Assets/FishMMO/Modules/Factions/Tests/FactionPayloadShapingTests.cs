using System.IO;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Systems;
using Nucleus.Integrations.Unity.Systems;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the observer-payload shaping audit: what a non-owner is told about somebody else's
	/// character, and what has been taken off the wire entirely because nothing on the receiving
	/// side ever read it.
	/// </summary>
	/// <remarks>
	/// The server writes the faction state (<c>WriteStandings</c>, <c>WriteRow</c>, <c>WriteGroup</c>) only on a started
	/// server, which an edit-mode test does not have, so the shaping is pinned by the component's layers, the sign rules
	/// the two sides share, and the write in the controller's source.
	/// </remarks>
	[TestFixture]
	public class FactionPayloadShapingTests
	{
		private readonly List<Object> temporaries = new List<Object>();

		/// <summary>How many trigger dispatches each character initiated during the current test.</summary>
		private static readonly Dictionary<ICharacter, int> TriggerDispatches = new Dictionary<ICharacter, int>();

		[SetUp]
		public void CountTriggerDispatches()
		{
			// The dispatch hook (Trigger.DispatchObserved) is internal to the core tests; the faction tests do not count.
			TriggerDispatches.Clear();
		}

		[TearDown]
		public void TearDown()
		{
			TriggerDispatches.Clear();
			for (int i = 0; i < temporaries.Count; ++i)
			{
				if (temporaries[i] is ScriptableObject so && so is ICachedObject cached)
				{
					cached.RemoveFromCache();
				}
				if (temporaries[i] != null)
				{
					Object.DestroyImmediate(temporaries[i]);
				}
			}
			temporaries.Clear();
		}

		// ── Fixtures ─────────────────────────────────────────────────────────────

		/// <summary>Records ECA dispatches so a test can assert one did NOT happen.</summary>
		private sealed class RecordingCharacter : ICharacter
		{
			public RecordingCharacter(long id) => ID = id;
			public int InvokeCount => TriggerDispatches.TryGetValue(this, out int count) ? count : 0;
			public long ID { get; set; }
			public string Name => "RecordingCharacter";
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

		private FactionTemplate NewFaction(string name)
		{
			FactionTemplate template = ScriptableObject.CreateInstance<FactionTemplate>();
			template.name = name;
			template.AddToCache(name);
			temporaries.Add(template);
			return template;
		}

		private T NewBehaviour<T>(string hostName, ICharacter character) where T : CharacterBehaviour
		{
			GameObject host = new GameObject(hostName);
			temporaries.Add(host);
			T behaviour = host.AddComponent<T>();
			behaviour.InitializeOnce(character);
			return behaviour;
		}

		/// <summary>Declared-only lookup, so an inherited implementation does not count as one.</summary>
		private static MethodInfo DeclaredMethod(System.Type type, string name)
		{
			return type.GetMethod(name,
				BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
		}

		// ── Defect 3: observers act on a sign, so a sign is what they are sent ───

		[Test]
		public void StandingSign_IsThreeState()
		{
			const int band = FactionTemplate.NeutralBand;
			Assert.AreEqual(1, FactionController.StandingSign(band + 1));
			Assert.AreEqual(1, FactionController.StandingSign(FactionTemplate.Maximum));
			Assert.AreEqual(0, FactionController.StandingSign(band), "the band's edge is still neutral");
			Assert.AreEqual(0, FactionController.StandingSign(1));
			Assert.AreEqual(0, FactionController.StandingSign(0));
			Assert.AreEqual(0, FactionController.StandingSign(-1));
			Assert.AreEqual(0, FactionController.StandingSign(-band), "on both sides");
			Assert.AreEqual(-1, FactionController.StandingSign(-band - 1));
			Assert.AreEqual(-1, FactionController.StandingSign(FactionTemplate.Minimum));
		}

		[Test]
		public void StandingSign_SurvivesTheWireAndAnUnknownByteReadsNeutral()
		{
			Assert.AreEqual(1, FactionController.DecodeStandingSign(FactionController.EncodeStandingSign(4321)));
			Assert.AreEqual(0, FactionController.DecodeStandingSign(FactionController.EncodeStandingSign(0)));
			Assert.AreEqual(-1, FactionController.DecodeStandingSign(FactionController.EncodeStandingSign(-4321)));

			/* An out-of-range byte must read NEUTRAL, never allied. GetAllianceLevel turns "allied
			 * with my enemy" into Enemy, so a corrupt byte defaulting to +1 would paint a stranger
			 * red — the ambush that is not happening. */
			Assert.AreEqual(0, FactionController.DecodeStandingSign(3));
			Assert.AreEqual(0, FactionController.DecodeStandingSign(255));
		}

		/// <summary>
		/// An observer installs a stand-in for the sign it was sent. It used to install the sign itself (±1), which the
		/// neutral band now files as neutral: every observed ally and enemy would have read as neutral.
		/// </summary>
		[Test]
		public void ObserverStandIn_FilesIntoTheSignsTable()
		{
			for (int sign = -1; sign <= 1; ++sign)
			{
				int standIn = FactionController.ObserverStandIn(sign);
				Assert.AreEqual(sign, FactionController.StandingSign(standIn), $"the stand-in for {sign} reads back as {sign}");
				Assert.AreEqual(standIn, FactionController.ObserverStandIn(FactionController.DecodeStandingSign(
					FactionController.EncodeStandingSign(standIn))), "and survives the wire");
			}
			Assert.AreEqual(FactionController.ObserverStandIn(1), FactionController.ObserverStandIn(7), "clamped to its sign");

			string controller = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Runtime/FactionController.cs"));
			Assert.IsTrue(controller.Contains("ApplyFactionValue(row.Key, ObserverStandIn(DecodeStandingSign(row.Value)));"),
				"the spawn state installs the stand-in");
			Assert.IsTrue(controller.Contains("SetFaction(change.Key, ObserverStandIn(DecodeStandingSign(change.Value)), true);"),
				"and so does a change of sign");
		}

		[Test]
		public void ObserverNeedsSignUpdate_OnlyFiresOnACrossing()
		{
			// Never sent: observers hold nothing, so they are told whatever it is.
			Assert.IsTrue(FactionController.ObserverNeedsSignUpdate(false, 0, 0));
			Assert.IsTrue(FactionController.ObserverNeedsSignUpdate(false, 0, 5000));

			const int edge = FactionTemplate.NeutralBand + 1;

			// A reputation tick inside one band is not news to anybody but the owner.
			Assert.IsFalse(FactionController.ObserverNeedsSignUpdate(true, 1, edge));
			Assert.IsFalse(FactionController.ObserverNeedsSignUpdate(true, 1, 32000));
			Assert.IsFalse(FactionController.ObserverNeedsSignUpdate(true, -1, -32000));
			Assert.IsFalse(FactionController.ObserverNeedsSignUpdate(true, 0, 0));
			Assert.IsFalse(FactionController.ObserverNeedsSignUpdate(true, 0, 1), "a move inside the neutral band");
			Assert.IsFalse(FactionController.ObserverNeedsSignUpdate(true, 0, -FactionTemplate.NeutralBand));

			// Crossings, in both directions and through neutral.
			Assert.IsTrue(FactionController.ObserverNeedsSignUpdate(true, 1, 0));
			Assert.IsTrue(FactionController.ObserverNeedsSignUpdate(true, 1, -edge));
			Assert.IsTrue(FactionController.ObserverNeedsSignUpdate(true, 0, edge));
			Assert.IsTrue(FactionController.ObserverNeedsSignUpdate(true, -1, edge));
		}

		// ── The alliance level a standing belongs to, named once ─────────────────

		/// <summary>
		/// <c>GetAllianceLevelForStanding</c> is the side of the neutral band a standing is on, spelled as a level.
		/// </summary>
		/// <remarks>
		/// The reputation panel groups its rows by this, and the relations' levels
		/// (<c>FactionRelations.LevelForScore</c>) are built on the same boundary — so this is the one
		/// statement of the partition every reader shares. <c>StandingSign(value) + 1</c> is not it: sign +1 is
		/// Enemy, which is exactly the inversion that would file allies under the ENEMIES header.
		/// </remarks>
		[Test]
		public void GetAllianceLevelForStanding_IsTheStandingsSideOfTheNeutralBand()
		{
			const int band = FactionTemplate.NeutralBand;
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionController.GetAllianceLevelForStanding(band + 1));
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionController.GetAllianceLevelForStanding(FactionTemplate.Maximum));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionController.GetAllianceLevelForStanding(band));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionController.GetAllianceLevelForStanding(0));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionController.GetAllianceLevelForStanding(-band));
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionController.GetAllianceLevelForStanding(-band - 1));
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionController.GetAllianceLevelForStanding(FactionTemplate.Minimum));

			/* Every standing the templates allow, so no boundary is a special case. 20001 iterations
			 * of a three-way branch, which is cheaper than being wrong about one of them. */
			for (int value = FactionTemplate.Minimum; value <= FactionTemplate.Maximum; ++value)
			{
				FactionAllianceLevel expected =
					value > band ? FactionAllianceLevel.Ally :
					value < -band ? FactionAllianceLevel.Enemy :
					FactionAllianceLevel.Neutral;

				Assert.AreEqual(expected, FactionController.GetAllianceLevelForStanding(value),
					$"a standing of {value} belongs to {expected}");
			}

			/* The panel uses the enum's own numeric value as its section index, so the enum's
			 * declaration order IS the display order the issue asks for: allies first, neutrals in
			 * the middle, enemies last. Reordering the members would silently reorder the panel. */
			Assert.Less((byte)FactionAllianceLevel.Ally, (byte)FactionAllianceLevel.Neutral,
				"allies must sort before neutrals");
			Assert.Less((byte)FactionAllianceLevel.Neutral, (byte)FactionAllianceLevel.Enemy,
				"and neutrals before enemies");
		}

		/// <summary>
		/// Observers are sent the sign of a row, never the row: the server writes the sign to the observers' layer beside
		/// the exact row in the owner's, and a write of the sign observers already hold sends them nothing.
		/// </summary>
		[Test]
		public void ObserversAreWrittenTheSign_BesideTheOwnersExactRow()
		{
			string controller = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Runtime/FactionController.cs"));
			Assert.IsTrue(controller.Contains("component.Factions[templateID] = faction.Value;"), "the owner is written the exact row");
			Assert.IsTrue(controller.Contains("component.FactionSigns[templateID] = EncodeStandingSign(faction.Value);"),
				"and observers only its sign");
		}

		/// <summary>
		/// A non-owner's layer carries a sign per row, and only the controlling client receives the exact rows: a bystander
		/// is not entitled to a peer's exact standing.
		/// </summary>
		[Test]
		public void FactionState_NonOwnersReceiveSignsRatherThanStandings()
		{
			Assert.AreEqual(ComponentAudience.ControllerOnly,
				typeof(FactionControllerOwnerComponent).GetCustomAttribute<AudienceAttribute>(false).Audience,
				"the exact rows and group numbers reach the owner alone");
			Assert.AreEqual(ComponentAudience.ObserversExceptController,
				typeof(FactionControllerObserverComponent).GetCustomAttribute<AudienceAttribute>(false).Audience,
				"everyone else gets the signs and coarse group numbers");
			Assert.IsNull(typeof(FactionControllerComponent).GetCustomAttribute<AudienceAttribute>(false),
				"what every reader gets (allegiance, aggression, derived flag, baseline) is in the layer that reaches everyone");

			Assert.AreEqual(typeof(NetworkDictionaryMember<int, byte>), typeof(FactionControllerObserverComponent).GetField("FactionSigns").FieldType,
				"an observer's row is one byte: the sign");
			Assert.AreEqual(typeof(NetworkDictionaryMember<byte, sbyte>), typeof(FactionControllerObserverComponent).GetField("GroupSteps").FieldType,
				"and a group's number whole steps");

			// What an observer installs for each sign keeps the level, the only thing GetAllianceLevel consults.
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionController.GetAllianceLevelForStanding(
				FactionController.ObserverStandIn(FactionController.DecodeStandingSign(FactionController.EncodeStandingSign(4321)))));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionController.GetAllianceLevelForStanding(
				FactionController.ObserverStandIn(FactionController.DecodeStandingSign(FactionController.EncodeStandingSign(0)))));
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionController.GetAllianceLevelForStanding(
				FactionController.ObserverStandIn(FactionController.DecodeStandingSign(FactionController.EncodeStandingSign(-8765)))));
		}

		/// <summary>An ID is a hash over the whole signed range: "greater than zero" dropped half the factions' live updates.</summary>
		[Test]
		public void AFactionWithANegativeId_IsWrittenLikeAnyOther()
		{
			string controller = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Runtime/FactionController.cs"));
			Assert.IsFalse(controller.Contains("templateID > 0"));
			Assert.IsFalse(controller.Contains("faction.Key > 0"));
		}

		// ── Defect 4: an observed archetype announces nothing ────────────────────

		[Test]
		public void ObserverFanOut_GoesThroughTheSharedScope()
		{
			Assert.IsNull(DeclaredMethod(typeof(FactionController), "BroadcastToObserversOnly"),
				"The hand-rolled loop serialised the struct once per connection; ObserverBroadcastScope writes it once.");
			Assert.IsNotNull(DeclaredMethod(typeof(ObserverBroadcastScope), "BroadcastToObserversExceptOwner"));
		}

		// ── The instance readout names its leader from an ID, not from a string ──

	}
}
