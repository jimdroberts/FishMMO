using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Implementation.World.SceneServer;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The boundary between NETWORK INTEREST and everything else.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The observer set answers one question — who is this object currently being streamed to — and
	/// the visibility budget bounds the answer, so it is never a proximity set and never a gameplay
	/// scope. Four separate systems had borrowed it as one, and this fixture pins each of them to a
	/// primitive that means what it says.
	/// </para>
	/// <list type="bullet">
	/// <item><description>The engaged full-rate budget's overflow interval survives the engagement
	/// exemption, so the budget actually bounds the exemption instead of being cancelled by it.</description></item>
	/// <item><description>A connection's first packet after it becomes an observer is never shaped,
	/// so the receiver's one-tick premise holds on every spawn into observation.</description></item>
	/// <item><description>AI liveness comes from a measured distance, not from observer
	/// membership.</description></item>
	/// <item><description><c>/say</c> is scoped by a radius over the scene's connections, not by the
	/// sender's observer set.</description></item>
	/// </list>
	/// </remarks>
	[TestFixture]
	public partial class ObserverInterestBoundaryTests
	{
		private readonly List<GameObject> created = new List<GameObject>();

		[SetUp]
		public void SetUp()
		{
			ObserverStreamingRegistry.Clear();
		}

		[TearDown]
		public void TearDown()
		{
			ObserverStreamingRegistry.Clear();
			for (int i = 0; i < created.Count; ++i)
			{
				if (created[i] != null)
				{
					UnityEngine.Object.DestroyImmediate(created[i]);
				}
			}
			created.Clear();
		}

		// ── Defect 1: the engaged budget's overflow must survive the exemption ──

		/// <summary>
		/// The composition rule as a truth table. The row that used to be wrong is the last one: an
		/// engaged observer was exempt from EVERY cap interval, including the one the engaged budget
		/// had just assigned it, so the budget bounded nothing.
		/// </summary>
		[Test]
		public void ResolveEffectiveInterval_ExemptsTheRelevanceCapButNotTheEngagedOverflow()
		{
			LogAssert.AreEqual(1, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					1, ObserverStreamingEntry.IntervalOrigin.None, 1, engaged: false),
				"Nothing throttling: full rate.");

			LogAssert.AreEqual(3, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					3, ObserverStreamingEntry.IntervalOrigin.RelevanceCap, 2, engaged: false),
				"Not engaged: the two throttles compose by max, cap winning here.");

			LogAssert.AreEqual(2, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					1, ObserverStreamingEntry.IntervalOrigin.None, 2, engaged: false),
				"Not engaged: the two throttles compose by max, distance winning here.");

			LogAssert.AreEqual(1, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					3, ObserverStreamingEntry.IntervalOrigin.RelevanceCap, 2, engaged: true),
				"Engaged: the relevance cap is exempt — it scores by relevance and knows nothing " +
				"about whether this observer can reach the object.");

			LogAssert.AreEqual(2, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					2, ObserverStreamingEntry.IntervalOrigin.EngagedOverflow, 1, engaged: true),
				"Engaged: the engaged-overflow interval is NOT exempt. It is the bound on the " +
				"exemption, so exempting it cancels the budget that assigned it.");

			LogAssert.AreEqual(2, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					2, ObserverStreamingEntry.IntervalOrigin.EngagedOverflow, 1, engaged: false),
				"An overflow interval applies whether or not the LOD agrees the observer is engaged.");

			LogAssert.AreEqual(2, (int)ObserverStreamingEntry.ResolveEffectiveInterval(
					2, ObserverStreamingEntry.IntervalOrigin.ByteBudget, 1, engaged: true),
				"Within the engagement radius the byte budget's slowdown still applies: it only ever slows a " +
				"bystander (never someone the viewer fights or targets), and discarding it left a nearby crowd unbudgeted.");
		}

		// ── Defect 2: a new observer's first send ──

		/// <summary>
		/// The per-observer send rule. It lives in <c>ObserverStreamingPolicy</c> so every caller shares one copy: a new
		/// observer's first packet is never shaped, because the receiver reads its predecessor as the spawn baseline.
		/// </summary>
		[Test]
		public void ShouldSendToObserver_TruthTable()
		{
			// Reliable, owner and first-send all short circuit whatever the interval says.
			LogAssert.IsTrue(ObserverStreamingPolicy.ShouldSendToObserver(
				isReliable: true, isOwner: false, firstSendToObserver: false, interval: 8, tick: 1u, clientId: 0),
				"Reliable is never shaped.");
			LogAssert.IsTrue(ObserverStreamingPolicy.ShouldSendToObserver(
				isReliable: false, isOwner: true, firstSendToObserver: false, interval: 8, tick: 1u, clientId: 0),
				"The owner is never shaped.");
			LogAssert.IsTrue(ObserverStreamingPolicy.ShouldSendToObserver(
				isReliable: false, isOwner: false, firstSendToObserver: true, interval: 8, tick: 1u, clientId: 0),
				"A new observer's first packet is never shaped.");
			LogAssert.IsTrue(ObserverStreamingPolicy.ShouldSendToObserver(
				isReliable: false, isOwner: false, firstSendToObserver: false, interval: 1, tick: 1u, clientId: 0),
				"An interval of 1 is no throttle at all.");

			// Otherwise it is the phase-shifted modulo, and it must actually decline sometimes.
			int declined = 0;
			for (uint tick = 0; tick < 8; ++tick)
			{
				if (!ObserverStreamingPolicy.ShouldSendToObserver(
					isReliable: false, isOwner: false, firstSendToObserver: false, interval: 4, tick: tick, clientId: 0))
				{
					declined++;
				}
			}
			LogAssert.AreEqual(6, declined, "At interval 4 exactly two of eight ticks are sent.");
		}

		// ── Defect 4: AI liveness is a proximity question ──

		/// <summary>The tier rule. An unanswered proximity question is never permission to suspend a brain.</summary>
		[Test]
		public void ResolveLodTier_TruthTable()
		{
			AILodSettings settings = ScriptableObject.CreateInstance<AILodSettings>();
			try
			{
				LogAssert.AreEqual(AILodTier.Active,
					AIController.ResolveLodTier(null, hasProximityMeasurement: true, nearestPlayerSqrDistance: float.PositiveInfinity),
					"No authored LOD settings means no throttle.");

				LogAssert.AreEqual(AILodTier.Active,
					AIController.ResolveLodTier(settings, hasProximityMeasurement: false, nearestPlayerSqrDistance: float.PositiveInfinity),
					"No measurement yet: run the full pipeline until the question is answered, never suspend on it.");

				LogAssert.AreEqual(AILodTier.Active,
					AIController.ResolveLodTier(settings, true, settings.ActiveDistanceSqr - 1f),
					"Inside the Active band.");
				LogAssert.AreEqual(AILodTier.Nearby,
					AIController.ResolveLodTier(settings, true, settings.NearbyDistanceSqr - 1f),
					"Inside the Nearby band.");
				LogAssert.AreEqual(AILodTier.Far,
					AIController.ResolveLodTier(settings, true, settings.FarDistanceSqr - 1f),
					"Inside the Far band.");
				LogAssert.AreEqual(AILodTier.Dormant,
					AIController.ResolveLodTier(settings, true, settings.FarDistanceSqr + 1f),
					"Beyond every band, and only DISTANCE may put an NPC here.");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(settings);
			}
		}

		/// <summary>
		/// The leash reset restores health, drops the threat table and rewinds boss phases. It is
		/// authoritative simulation on the premise that nobody is close enough to notice, so it must
		/// verify that premise against a distance rather than inherit it from a network-interest tier.
		/// </summary>
		[Test]
		public void AllowsLeashReset_TruthTable()
		{
			const float leashSqr = 10000f; // 100 m

			LogAssert.IsFalse(AIController.AllowsLeashReset(
					AILodTier.Dormant, inAttackingState: false, hasProximityMeasurement: true,
					nearestPlayerSqrDistance: float.PositiveInfinity, leashResetSqrDistance: leashSqr),
				"Not fighting: there is no fight to end.");

			LogAssert.IsFalse(AIController.AllowsLeashReset(
					AILodTier.Nearby, true, true, float.PositiveInfinity, leashSqr),
				"Still simulated in full: the reset belongs to disengagement, not to a rate change.");

			LogAssert.IsFalse(AIController.AllowsLeashReset(
					AILodTier.Dormant, true, hasProximityMeasurement: false,
					nearestPlayerSqrDistance: float.PositiveInfinity, leashResetSqrDistance: leashSqr),
				"No measurement: never hand a monster its health back on an unanswered question.");

			LogAssert.IsFalse(AIController.AllowsLeashReset(
					AILodTier.Dormant, true, true, nearestPlayerSqrDistance: 400f, leashResetSqrDistance: leashSqr),
				"A player is standing twenty metres away. Whatever the network is streaming them, the fight is on.");

			LogAssert.IsTrue(AIController.AllowsLeashReset(
					AILodTier.Far, true, true, nearestPlayerSqrDistance: leashSqr + 1f, leashResetSqrDistance: leashSqr),
				"Genuinely alone and disengaged: reset.");
		}

		/// <summary>
		/// Source-level, because the alternative needs a NavMeshAgent, a spawned networked object and a
		/// live connection. The point is narrow: neither the tier evaluation nor the enemy sweep may
		/// consult <c>Observers</c> again.
		/// </summary>
		[Test]
		public void AiLiveness_IsNotDecidedFromTheObserverSet()
		{
			string ai = ReadSource("FishMMO/Modules/NPCs/Server/AI/AIController.cs");
			LogAssert.IsFalse(ai.Contains("Observers.Count", StringComparison.Ordinal),
				"An observer count is a bandwidth figure. Deciding liveness from it let a budget eviction " +
				"full-heal a monster with a player standing next to it.");
			LogAssert.IsTrue(ai.Contains("ObserverStreamingRegistry.TryGetNearestViewerDistance", StringComparison.Ordinal),
				"The tier must come from the registry's measured proximity.");

			string sweep = ReadSource("FishMMO/Modules/NPCs/Server/AI/BaseAIState.cs");
			LogAssert.IsFalse(sweep.Contains("controller.Observers", StringComparison.Ordinal),
				"A budget-evicted monster must still be able to aggro the player who pulled it.");
			LogAssert.IsTrue(sweep.Contains("controller.HasNearbyPlayer", StringComparison.Ordinal),
				"The sweep gate is a proximity gate.");
		}

		// ── Defect 3: /say is scoped by the observer set, deliberately ──

		/// <summary>
		/// Say chat is scoped by the sender's observer set, and that is the intended design.
		/// </summary>
		/// <remarks>
		/// This audit first replaced the observer scope with an explicit radius over the sender's
		/// scene, on the grounds that the observer set is a bandwidth budget rather than a proximity
		/// set. That was reverted deliberately: the player distance condition already limits who
		/// observes whom to 100 m, so an observer of the speaker is by construction near enough to
		/// hear them, and measuring earshot again here is a second copy of a radius the interest
		/// system already owns. Two copies drift the moment either is retuned.
		/// <para>
		/// The residual the radius version was written for is the visibility BUDGET, which admits only
		/// the top forty players per viewer and is asymmetric — so beyond that many players inside the
		/// radius, some adjacent players are not observers. That is a property of the interest system,
		/// and if it needs addressing it belongs there rather than in a chat handler that quietly
		/// disagrees with it.
		/// </para>
		/// </remarks>
		[Test]
		public void SayChat_IsScopedByTheObserverSet()
		{
			InstalledModules.Require("Chat");
			string source = ReadSource("FishMMO/Modules/Chat/Server/ChatChannelSystem.LocalChat.cs");
			string body = Between(source, "public bool OnSayChat(", "\n\t\t}");
			LogAssert.IsTrue(body.Length > 0, "OnSayChat must be locatable.");

			LogAssert.IsTrue(body.Contains("sender.Observers", StringComparison.Ordinal),
				"Say chat is scoped by the observer set, which the player distance condition already bounds.");
			LogAssert.IsFalse(body.Contains("sqrMagnitude", StringComparison.Ordinal),
				"It must not re-measure a radius the interest system already applies.");
			LogAssert.IsFalse(body.Contains("SceneConnections", StringComparison.Ordinal),
				"Nor widen to the whole scene, which is what region chat is for.");
		}

		// ── Defect 6: the prune must tear down like Unregister ──

		/// <summary>
		/// Pinning the de-duplication itself, not just its effect: the two paths must share one
		/// teardown, or the next divergence is a copy-paste away.
		/// </summary>
		[Test]
		public void RegistryTeardown_HasExactlyOnePath()
		{
			string source = ReadSource("FishMMO/Shared/Implementation/Entity/Prediction/ObserverStreaming/ObserverStreamingRegistry.cs");

			string unregister = Between(source, "public static void Unregister(", "\n\t\t}");
			LogAssert.IsTrue(unregister.Contains("Detach(", StringComparison.Ordinal),
				"Unregister delegates to the shared teardown.");

			string prune = Between(source, "private static void RefreshGroup(", "\n\t\t}");
			LogAssert.IsTrue(prune.Contains("Detach(entry);", StringComparison.Ordinal),
				"...and so does the prune, which is where the asymmetry lived.");
			string quietPrune = Between(source, "private static void StampNoViewer(", "\n\t\t}");
			LogAssert.IsTrue(quietPrune.Contains("Detach(entry);", StringComparison.Ordinal),
				"...including the prune of a scene with no player, the last time the pass looks at it.");
		}

		// ── Defect 5 and 7: hot-path logging and per-connection fan-outs ──

		/// <summary>
		/// <c>OnReplicate</c> runs on the live tick and on every tick of every reconcile replay, for
		/// every rider. <c>Log.Debug</c> is an async method with no call-site level gate, so an
		/// interpolated diagnostic there costs a string build, a Unity object-name marshal and a Task
		/// allocation per replayed tick.
		/// </summary>
		[Test]
		public void KccReplicate_DoesNotLogOnThePredictionHotPath()
		{
			string source = ReadSource("FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs");
			string replicate = Between(source, "public void OnReplicate(ref CharacterReplicateData", "\n\t\t}");
			LogAssert.IsTrue(replicate.Length > 0, "OnReplicate must be locatable.");
			LogAssert.IsFalse(replicate.Contains("Log.", StringComparison.Ordinal),
				"Nothing may log from inside the replicate body — it is re-entered for every tick of every replay.");

			string setPlatform = Between(source, "public void SetPlatform(KCCPlatform platform)", "\n\t\t}");
			LogAssert.IsFalse(setPlatform.Contains("if (currentPlatform != null)", StringComparison.Ordinal),
				"The empty conditional left behind by the removed diagnostic is gone.");
		}

		/// <summary>
		/// The connection-set send overload writes a message once for every recipient; a loop over
		/// connections writes it again for each one.
		/// </summary>
		[Test]
		public void ObserverFanOuts_SerialiseOnce()
		{
			string boss = ReadSource("FishMMO/Modules/NPCs/Server/AI/Boss/BossScriptState.cs");
			LogAssert.IsFalse(boss.Contains("foreach (Connection conn in controller.Character.Observers)", StringComparison.Ordinal),
				"A boss phase announcement must not be re-serialised once per raid member.");
			LogAssert.IsTrue(boss.Contains("ServerManager.SendMessage(", StringComparison.Ordinal) &&
				boss.Contains("}, controller.Character.Observers);", StringComparison.Ordinal),
				"The connection-set overload is exactly this call, written once.");

			string sceneServer = ReadSource("FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			string warn = Between(sceneServer, "private void BroadcastToInstance(", "\n\t\t}");
			LogAssert.IsTrue(warn.Length > 0, "BroadcastToInstance must be locatable.");
			LogAssert.IsFalse(warn.Contains("ConnectionCharacters", StringComparison.Ordinal),
				"Addressing one instance must not walk every character on the whole scene server, per instance, per pulse.");
			LogAssert.IsTrue(warn.Contains("TryGetSceneConnections(", StringComparison.Ordinal),
				"SceneConnections already holds the exact connection set for a loaded scene.");
			LogAssert.IsTrue(warn.Contains("ServerManager.SendMessage(", StringComparison.Ordinal) && warn.Contains("}, connections);", StringComparison.Ordinal),
				"...and the set overload writes the message once.");
		}

		// ── Helpers ──

		private static string ReadAsset(string relativePath)
		{
			string path = Path.Combine(Application.dataPath, relativePath);
			LogAssert.IsTrue(ProjectFiles.Exists(path), $"Expected a file at {path}.");
			return ProjectFiles.ReadAllText(path);
		}

		/// <summary>
		/// A source file with its comments removed, so a scan for a construct cannot be satisfied — or
		/// defeated — by prose that merely names it. Every comment in this tree explains the thing it
		/// replaced, so the removed construct is almost always still written down somewhere above the
		/// code that no longer does it.
		/// </summary>
		private static string ReadSource(string relativePath)
		{
			return StripComments(ReadAsset(relativePath));
		}

		/// <summary>Removes block comments and whole-line <c>//</c> comments.</summary>
		private static string StripComments(string source)
		{
			System.Text.StringBuilder builder = new System.Text.StringBuilder(source.Length);
			int at = 0;
			while (at < source.Length)
			{
				int block = source.IndexOf("/*", at, StringComparison.Ordinal);
				if (block < 0)
				{
					builder.Append(source, at, source.Length - at);
					break;
				}
				builder.Append(source, at, block - at);
				int close = source.IndexOf("*/", block + 2, StringComparison.Ordinal);
				at = close < 0 ? source.Length : close + 2;
			}

			string[] lines = builder.ToString().Split('\n');
			System.Text.StringBuilder kept = new System.Text.StringBuilder(source.Length);
			for (int i = 0; i < lines.Length; ++i)
			{
				if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal))
				{
					continue;
				}
				kept.Append(lines[i]).Append('\n');
			}
			return kept.ToString();
		}

		/// <summary>Text between the first occurrence of <paramref name="from"/> and the next <paramref name="to"/>.</summary>
		private static string Between(string source, string from, string to)
		{
			int start = source.IndexOf(from, StringComparison.Ordinal);
			if (start < 0)
			{
				return string.Empty;
			}
			int end = source.IndexOf(to, start, StringComparison.Ordinal);
			return end < 0 ? source.Substring(start) : source.Substring(start, end - start);
		}

		private static int CountOccurrences(string source, string needle)
		{
			int count = 0;
			for (int at = source.IndexOf(needle, StringComparison.Ordinal); at >= 0;
				at = source.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
			{
				count++;
			}
			return count;
		}

		private sealed class MockCharacter : ICharacter
		{
			public MockCharacter(long id) => ID = id;
			public long ID { get; set; }
			public string Name => "MockCharacter";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Nucleus.Connections.Connection Owner => null;
			public Nucleus.Integrations.Unity.Systems.NetworkSystemObject NetworkObject => null;
			public Nucleus.Systems.NetworkSystem NetworkSystem => null;
			public HashSet<Nucleus.Connections.Connection> Observers { get; } = new HashSet<Nucleus.Connections.Connection>();
			public bool IsTeleporting => false;
			public bool IsSpawned => true;
			public int Flags { get; set; }
			/// <inheritdoc/>
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
#if !UNITY_SERVER
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
#endif
			public void EnableFlags(CharacterFlags flags) => Flags |= (int)flags;
			public void DisableFlags(CharacterFlags flags) => Flags &= ~(int)flags;
			public bool IsFlagged(CharacterFlags flags) => (Flags & (int)flags) != 0;
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}
	}
}
