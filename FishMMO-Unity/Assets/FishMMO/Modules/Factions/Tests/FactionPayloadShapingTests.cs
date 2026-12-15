using System.IO;
using System.Collections.Generic;
using System.Reflection;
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
	/// Pins the observer-payload shaping audit: what a non-owner is told about somebody else's
	/// character, and what has been taken off the wire entirely because nothing on the receiving
	/// side ever read it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Six of the eight fixes are here. The two that are not are the ones with no seam in this
	/// assembly: <c>FactionController</c>'s spawn-payload seeding of the owner and observer
	/// baselines, and its demand-driven tick subscription, both live behind <c>#if UNITY_SERVER</c>
	/// and the unit-test assembly is built <c>!UNITY_SERVER</c>. The rule those two paths consume —
	/// <see cref="FactionController.ObserverNeedsSignUpdate"/> — is pinned below, and the arm itself
	/// is type-checked by building <c>FishMMO.Shared</c> with <c>UNITY_SERVER</c> added to
	/// <c>DefineConstants</c>.
	/// </para>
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

		/// <summary>A character part on its own host, initialised for <paramref name="character"/> (no network: Host is null).</summary>
		private T NewPart<T>(string hostName, ICharacter character) where T : CharacterPart
		{
			GameObject host = new GameObject(hostName);
			temporaries.Add(host);
			T part = host.AddComponent<T>();
			part.InitializeOnce(character);
			return part;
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
			Assert.IsTrue(controller.Contains(": ObserverStandIn(DecodeStandingSign(reader.ReadUInt8Unpacked()));"),
				"the spawn payload installs the stand-in");
			Assert.IsTrue(controller.Contains("SetFaction(subMsg.TemplateID, ObserverStandIn(System.Math.Sign(subMsg.NewValue)), true);"),
				"and so does the observer update");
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
		/// The observer flush sends a row only when its sign differs from what observers hold: the sign last sent, else the
		/// sign of the baseline they work out themselves. A row earned inside the baseline's band is not news to them.
		/// </summary>
		/// <remarks>The flush is server-only (<c>#if UNITY_SERVER</c>), so the rule is pinned in its source.</remarks>
		[Test]
		public void ObserverFlush_ComparesAgainstTheBaselinesSign_WhenNothingWasSent()
		{
			string controller = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Runtime/FactionController.cs"));
			Assert.IsTrue(controller.Contains(": StandingSign(FactionRelations.BaselineStanding(BaselineFaction, faction.Template));"),
				"an observer never sent a row holds the baseline's sign");
			Assert.IsTrue(controller.Contains("if (previousSign != sign)"), "and is told only when the sign differs");
		}

		[Test]
		public void FactionPayload_NonOwnerReceivesSignsRatherThanStandings()
		{
			FactionTemplate allied = NewFaction("ObserverShaping_Allied");
			FactionTemplate neutral = NewFaction("ObserverShaping_Neutral");
			FactionTemplate hostile = NewFaction("ObserverShaping_Hostile");

			FactionController source = NewPart<FactionController>("FactionSource", new RecordingCharacter(1));
			source.SetFaction(allied.ID, 4321, skipEvent: true);
			source.SetFaction(neutral.ID, 0, skipEvent: true);
			source.SetFaction(hostile.ID, -8765, skipEvent: true);

			/* conn is null, so PayloadVisibility.IsOwner answers false — the filtered direction, and
			 * the shape every connection but the owner receives. */
			Writer writer = new Writer();
			source.WritePayload(null, writer);

			FactionController receiver = NewPart<FactionController>("FactionReceiver", new RecordingCharacter(2));
			receiver.ReadPayload(null, new Reader(writer.GetArraySegment(), null));

			Assert.AreEqual(3, receiver.Factions.Count);
			Assert.AreEqual(FactionController.ObserverStandIn(1), receiver.Factions[allied.ID].Value,
				"A non-owner holds a SIGN (as the stand-in past the neutral band). 4321 must not survive the trip; a bystander is not entitled to a peer's exact standing.");
			Assert.AreEqual(0, receiver.Factions[neutral.ID].Value);
			Assert.AreEqual(FactionController.ObserverStandIn(-1), receiver.Factions[hostile.ID].Value);

			// The levels — the only thing GetAllianceLevel consults — are unchanged by the reshaping.
			Assert.AreEqual(FactionAllianceLevel.Ally, FactionController.GetAllianceLevelForStanding(receiver.GetStanding(allied)));
			Assert.AreEqual(FactionAllianceLevel.Neutral, FactionController.GetAllianceLevelForStanding(receiver.GetStanding(neutral)));
			Assert.AreEqual(FactionAllianceLevel.Enemy, FactionController.GetAllianceLevelForStanding(receiver.GetStanding(hostile)));
		}

		[Test]
		public void FactionPayload_OwnerShapeStillCarriesExactStandings()
		{
			FactionTemplate faction = NewFaction("ObserverShaping_OwnerExact");

			FactionTemplate baseline = NewFaction("ObserverShaping_OwnerBaseline");

			/* Hand-written because PayloadVisibility.IsOwner cannot answer true without a spawned
			 * NetworkObject. This is the owner's shape, byte for byte: allegiance id, aggression,
			 * lock, "not derived", baseline id, shape 0, one entry. */
			Writer inner = new Writer();
			inner.WriteInt32Unpacked(0);      // allegiance id: none
			inner.WriteBoolean(false);        // aggression off
			inner.WriteUInt32Unpacked(0u);    // no lock
			inner.WriteBoolean(false);        // an owned roster, not a derived one
			inner.WriteInt32Unpacked(baseline.ID);
			inner.WriteUInt8Unpacked(0);      // FACTION_PAYLOAD_SHAPE_VALUES
			inner.WriteInt32(1);              // one entry
			inner.WriteInt32Unpacked(faction.ID);
			inner.WriteInt32(4321);

			Writer framed = new Writer();
			framed.WriteUInt8Unpacked(0);     // FACTION_PAYLOAD_FRAMED
			framed.WriteUInt32Unpacked((uint)inner.Length);
			framed.WriteArraySegment(inner.GetArraySegment());

			FactionController receiver = NewPart<FactionController>("FactionOwnerReceiver", new RecordingCharacter(3));
			receiver.ReadPayload(null, new Reader(framed.GetArraySegment(), null));

			Assert.AreEqual(1, receiver.Factions.Count);
			Assert.AreEqual(4321, receiver.Factions[faction.ID].Value,
				"The owner's own faction panel renders the numbers, so the owner's shape keeps full precision.");
			Assert.AreSame(baseline, receiver.BaselineFaction, "The baseline faction id is read before the roster.");
		}

		[Test]
		public void FactionPayload_AnOrdinaryNpcIsOneByte_AndASwornOneFive()
		{
			/* An NPC's standings never change and follow from its race, which the NPC's own block carries, so its faction block
			 * says only that: one byte, or the byte and the ID of the faction a spawner swore it to. */
			FactionTemplate brigands = NewFaction("ObserverShaping_OneByte");
			foreach (FactionTemplate sworn in new[] { null, brigands })
			{
				FactionController source = NewPart<FactionController>("FactionNpcSource", new RecordingCharacter(4));
				source.InitializeTemplateFactions();
				source.SetAllegiance(sworn);
				Writer writer = new Writer();
				source.WritePayload(null, writer);
				Assert.AreEqual(sworn == null ? 1 : 5, writer.Length);
				writer.WriteInt32Unpacked(0x5EC0ADDE);   // the NEXT behaviour's bytes

				FactionController receiver = NewPart<FactionController>("FactionNpcReceiver", new RecordingCharacter(8));
				receiver.SetFaction(brigands.ID, 5000, skipEvent: true);   // what a pooled copy might still hold
				Reader reader = new Reader(writer.GetArraySegment(), null);
				receiver.ReadPayload(null, reader);
				Assert.AreEqual(0x5EC0ADDE, reader.ReadInt32Unpacked(), "The behaviour after this one must still be aligned.");
				Assert.IsTrue(receiver.FactionsAreTemplateDerived);
				Assert.AreSame(sworn, receiver.Allegiance);
				Assert.AreEqual(0, receiver.Factions.Count);
			}
		}

		/// <summary>An ID is a hash over the whole signed range: "greater than zero" dropped half the factions' live updates.</summary>
		[Test]
		public void AFactionWithANegativeId_IsFlushedLikeAnyOther()
		{
			string controller = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Runtime/FactionController.cs"));
			Assert.IsFalse(controller.Contains("templateID > 0"));
			Assert.IsTrue(controller.Contains("if (templateID != 0)"));
		}

		[Test]
		public void FactionPayload_UnrecognisedShapeSeeksToTheFrameEndRatherThanGuessing()
		{
			Writer inner = new Writer();
			inner.WriteInt32Unpacked(0);
			inner.WriteBoolean(false);        // aggression off
			inner.WriteUInt32Unpacked(0u);    // no lock
			inner.WriteBoolean(false);
			inner.WriteInt32Unpacked(0);      // baseline: none
			inner.WriteUInt8Unpacked(200);    // a shape this build does not know
			inner.WriteInt32(1);
			inner.WriteInt32Unpacked(1234);
			inner.WriteInt32(4321);

			Writer framed = new Writer();
			framed.WriteUInt8Unpacked(0);     // FACTION_PAYLOAD_FRAMED
			framed.WriteUInt32Unpacked((uint)inner.Length);
			framed.WriteArraySegment(inner.GetArraySegment());
			int frameEnd = framed.Length;
			framed.WriteInt32Unpacked(0x0B00B1E5);

			FactionController receiver = NewPart<FactionController>("FactionBadShapeReceiver", new RecordingCharacter(5));
			Reader reader = new Reader(framed.GetArraySegment(), null);

			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			try
			{
				receiver.ReadPayload(null, reader);
			}
			finally
			{
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
			}

			Assert.AreEqual(0, receiver.Factions.Count);
			Assert.AreEqual(frameEnd, reader.Position, "The entry width follows from the shape, so an unknown shape must seek, not walk.");
			Assert.AreEqual(0x0B00B1E5, reader.ReadInt32Unpacked());
		}

		[Test]
		public void FactionPayload_AnOwnedRosterWithNoRoomForItsHeaderSeeksToTheFrameEnd()
		{
			Writer inner = new Writer();
			inner.WriteInt32Unpacked(0);
			inner.WriteBoolean(false);        // aggression off
			inner.WriteUInt32Unpacked(0u);    // no lock
			inner.WriteBoolean(false);        // owned, but the baseline, shape and count are missing

			Writer framed = new Writer();
			framed.WriteUInt8Unpacked(0);     // FACTION_PAYLOAD_FRAMED
			framed.WriteUInt32Unpacked((uint)inner.Length);
			framed.WriteArraySegment(inner.GetArraySegment());
			int frameEnd = framed.Length;
			framed.WriteInt32Unpacked(0x0DDBA11);

			FactionController receiver = NewPart<FactionController>("FactionShortOwnedReceiver", new RecordingCharacter(6));
			Reader reader = new Reader(framed.GetArraySegment(), null);

			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			try
			{
				receiver.ReadPayload(null, reader);
			}
			finally
			{
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
			}

			Assert.AreEqual(0, receiver.Factions.Count);
			Assert.AreEqual(frameEnd, reader.Position, "The header is bounded against the frame, not read from the next behaviour.");
			Assert.AreEqual(0x0DDBA11, reader.ReadInt32Unpacked());
		}

		[Test]
		public void FactionPayload_ADerivedRosterCarriesItsAllegiance()
		{
			FactionTemplate brigands = NewFaction("ObserverShaping_Brigands");

			FactionController source = NewPart<FactionController>("FactionSwornSource", new RecordingCharacter(7));
			source.InitializeTemplateFactions();
			source.SetAllegiance(brigands);

			Writer writer = new Writer();
			source.WritePayload(null, writer);

			FactionController receiver = NewPart<FactionController>("FactionSwornReceiver", new RecordingCharacter(9));
			Reader reader = new Reader(writer.GetArraySegment(), null);
			receiver.ReadPayload(null, reader);

			Assert.AreEqual(0, reader.Remaining, "The block is consumed exactly.");
			Assert.IsTrue(receiver.FactionsAreTemplateDerived);
			Assert.AreSame(brigands, receiver.Allegiance, "The allegiance is the one fact about an NPC's side that travels.");
			Assert.AreSame(brigands, receiver.OwnFaction);
			Assert.AreEqual(0, receiver.Factions.Count);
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
