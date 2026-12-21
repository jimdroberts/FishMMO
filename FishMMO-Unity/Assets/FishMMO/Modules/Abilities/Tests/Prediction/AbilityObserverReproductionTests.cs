using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;
using Nucleus.Serializers;
using Nucleus.Components;
using FishMMO.UnitTests.Harness;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Covers everything an observer needs in order to draw a cast it did not predict: the
	/// activation wire format, the deterministic container id both peers must agree on, the
	/// owner/observer split of the ability state, and the in-flight catch-up a late joiner receives.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The ability simulation is deterministic and entirely client-local, so none of this is
	/// covered by state: if a message is malformed, addressed to the wrong peer, or dropped, the
	/// result is not a visible desync that corrects itself a tick later — it is a projectile that
	/// one client never sees, or sees forever.
	/// </para>
	/// <para>
	/// The activation message is written and read back through its generated serializer
	/// (<see cref="WireRoundTrip"/>), which is exactly the code that ships.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class AbilityObserverReproductionTests
	{
		private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

		/// <summary>Accuracy the activation message quantises its positions to, with headroom.</summary>
		private const float PositionTolerance = 0.0001f;

		private static AbilityActivatedBroadcast SampleActivation(AbilitySpawnTarget mode, uint targetObjectID = 77u)
		{
			return new AbilityActivatedBroadcast()
			{
				CasterObjectID = 40u,
				AbilityID = 8_842_001_337L,
				Seed = -1_713_468_379,
				SpawnTick = 123_450u,
				ServerTick = 123_456u,
				SpawnMode = (byte)mode,
				TargetObjectID = targetObjectID,
				AimOrigin = new Vector3(112.5f, 32.6f, -47.2f),
				PackedAimDirection = AimDirectionCompression.Encode(new Vector3(0.3f, -0.1f, 0.95f)),
				SpawnPosition = new Vector3(113.0f, 33.1f, -46.0f),
				SpawnRotation = Quaternion.Euler(12f, 200f, 0f),
			};
		}

		private static void AssertNear(Vector3 expected, Vector3 actual, string message)
		{
			LogAssert.IsTrue(Vector3.Distance(expected, actual) <= PositionTolerance,
				$"{message} Expected {expected}, got {actual}.");
		}

		[Test]
		public void ActivationBroadcast_RoundTripsEverySpawnMode()
		{
			foreach (AbilitySpawnTarget mode in Enum.GetValues(typeof(AbilitySpawnTarget)))
			{
				AbilityActivatedBroadcast src = SampleActivation(mode);
				AbilityActivatedBroadcast dst = WireRoundTrip.RoundTrip(src);

				// Fields every mode carries.
				LogAssert.AreEqual(src.CasterObjectID, dst.CasterObjectID, $"[{mode}] CasterObjectID must round-trip.");
				LogAssert.AreEqual(src.AbilityID, dst.AbilityID, $"[{mode}] AbilityID must round-trip.");
				LogAssert.AreEqual(src.Seed, dst.Seed, $"[{mode}] Seed must round-trip — the whole reproduction hangs off it.");
				LogAssert.AreEqual(src.SpawnTick, dst.SpawnTick, $"[{mode}] SpawnTick must round-trip.");
				LogAssert.AreEqual(src.ServerTick, dst.ServerTick, $"[{mode}] ServerTick must round-trip through its offset from SpawnTick.");
				LogAssert.AreEqual(src.SpawnMode, dst.SpawnMode, $"[{mode}] SpawnMode selects the shape and must round-trip.");
				LogAssert.AreEqual(src.TargetObjectID, dst.TargetObjectID, $"[{mode}] TargetObjectID must round-trip.");

				if (mode == AbilitySpawnTarget.Camera)
				{
					// Camera re-derives its pose, so the aim is what has to survive.
					AssertNear(src.AimOrigin, dst.AimOrigin, "[Camera] AimOrigin must round-trip.");
					LogAssert.AreEqual(src.PackedAimDirection, dst.PackedAimDirection, "[Camera] PackedAimDirection must round-trip.");
					LogAssert.IsTrue(dst.SpawnPosition == Vector3.zero,
						"[Camera] The pose is not sent; it must come back at its default so the receiver cannot use it by accident.");
					LogAssert.IsTrue(dst.SpawnRotation.Equals(default(Quaternion)),
						"[Camera] The rotation is not sent and must come back at its default.");
				}
				else
				{
					AssertNear(src.SpawnPosition, dst.SpawnPosition, $"[{mode}] SpawnPosition must round-trip.");
					LogAssert.IsTrue(Quaternion.Angle(src.SpawnRotation, dst.SpawnRotation) < 0.01f,
						$"[{mode}] SpawnRotation must survive to within a hundredth of a degree.");
					LogAssert.IsTrue(dst.AimOrigin == Vector3.zero,
						$"[{mode}] The aim is not sent for this mode and must come back at its default.");
					LogAssert.AreEqual(0u, dst.PackedAimDirection,
						$"[{mode}] The packed aim is not sent for this mode and must come back at its default.");
				}
			}
		}

		[Test]
		public void ActivationBroadcast_AbsentTarget_AndFarApartTicks_StillRoundTrip()
		{
			// No target: the id is the unset system id, 0, and must come back as 0.
			AbilityActivatedBroadcast noTarget = SampleActivation(AbilitySpawnTarget.Forward, targetObjectID: 0u);
			AbilityActivatedBroadcast d1 = WireRoundTrip.RoundTrip(noTarget);
			LogAssert.AreEqual(0u, d1.TargetObjectID, "An absent target must come back as 0.");
			LogAssert.AreEqual(noTarget.Seed, d1.Seed, "The rest of the message must survive the skipped target.");

			/* The two tick domains far apart — a client that has just resynchronised, or an unset
			 * tick. The server tick travels as its difference from the spawn tick, which must be
			 * exact at any distance, in either direction. */
			AbilityActivatedBroadcast farApart = SampleActivation(AbilitySpawnTarget.PointBlank);
			farApart.SpawnTick = 5u;
			farApart.ServerTick = 4_000_000u;
			AbilityActivatedBroadcast d2 = WireRoundTrip.RoundTrip(farApart);
			LogAssert.AreEqual(farApart.SpawnTick, d2.SpawnTick, "A spawn tick far from the server tick must round-trip exactly.");
			LogAssert.AreEqual(farApart.ServerTick, d2.ServerTick, "ServerTick must round-trip at any distance from SpawnTick.");

			AbilityActivatedBroadcast reversed = SampleActivation(AbilitySpawnTarget.PointBlank);
			reversed.SpawnTick = 4_000_000u;
			reversed.ServerTick = 5u;
			AbilityActivatedBroadcast d3 = WireRoundTrip.RoundTrip(reversed);
			LogAssert.AreEqual(reversed.SpawnTick, d3.SpawnTick, "A spawn tick ahead of the server tick must round-trip exactly.");
			LogAssert.AreEqual(reversed.ServerTick, d3.ServerTick, "ServerTick behind SpawnTick must round-trip too.");
		}

		[Test]
		public void ObserverBroadcasts_NeverIncludeTheOwner_AndLeaveTheObserverSetIntact()
		{
			Connection owner = new Connection();
			Connection a = new Connection();
			Connection b = new Connection();

			HashSet<Connection> observers = new HashSet<Connection> { owner, a, b, null };
			HashSet<Connection> recipients = new HashSet<Connection>();

			int count = ObserverBroadcastScope.CollectRecipients(observers, owner, recipients);

			LogAssert.AreEqual(2, count, "Both non-owner observers must be recipients.");
			LogAssert.IsFalse(recipients.Contains(owner),
				"The owner predicted the cast and holds the authoritative copy; it must not be sent the observer message.");
			LogAssert.IsTrue(recipients.Contains(a) && recipients.Contains(b), "Every other observer must be a recipient.");

			/* The reason the copy exists at all. The character's observer set is its record of
			 * who observes it, so leaving the owner out of one message must not touch that set:
			 * removing the owner from it would silently stop every later observer message. */
			LogAssert.IsTrue(observers.Contains(owner),
				"Collecting recipients must not mutate the source observer set.");
			LogAssert.AreEqual(4, observers.Count, "The source observer set must be untouched, nulls included.");
		}

		/// <summary>
		/// The reconcile truth table for objects spawned exactly ON the reconcile tick.
		/// </summary>
		/// <remarks>
		/// Every row of <c>AbilityController.ShouldDestroySpawnsAtReconcileTick</c>. The two that
		/// matter most pull in opposite directions: a denied instant cast leaves a ghost unless
		/// tick T is cleaned, and a confirmed spawn at T is lost forever if it is cleaned, because
		/// the replay runs from T+1 and never re-creates it.
		/// </remarks>
		[Test]
		public void DeniedAtTick_TruthTable_DestroysOnlyWhatTheServerDidNotSpawn()
		{
			const int before = 1000;   // the client's seed going into tick T
			const int clientAfter = 2000;  // the client's seed after T (it spawned)
			const int serverOther = 3000;  // a server seed that matches neither

			// Row 1: both spawned at T and agree. The object at T is confirmed.
			LogAssert.IsFalse(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: false, havePredicted: true, predictedSeed: clientAfter,
					havePrevious: true, previousSeed: before, serverSeed: clientAfter),
				"Agreeing seeds mean the server spawned what the client spawned; the object at T must survive.");

			// Row 2: the server denied the activation at T. Nothing started, so nothing spawned.
			LogAssert.IsTrue(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: true, havePredicted: true, predictedSeed: clientAfter,
					havePrevious: true, previousSeed: before, serverSeed: before),
				"A denied activation at T means the predicted object spawned at T is a ghost and must be destroyed.");

			// Row 2b: denied, but the client predicted the denial correctly. Nothing to remove.
			LogAssert.IsFalse(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: true, havePredicted: true, predictedSeed: before,
					havePrevious: true, previousSeed: before, serverSeed: before),
				"A denial the client already predicted needs no correction.");

			// Row 3: the server never advanced at T (the input was lost) while the client did.
			LogAssert.IsTrue(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: false, havePredicted: true, predictedSeed: clientAfter,
					havePrevious: true, previousSeed: before, serverSeed: before),
				"A server seed still equal to the client's pre-tick seed means the server spawned nothing at T.");

			// Row 4: the server spawned at T and the client did not. Nothing local to destroy, and
			// removing tick T would be wrong if anything else lived there.
			LogAssert.IsFalse(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: false, havePredicted: true, predictedSeed: before,
					havePrevious: true, previousSeed: before, serverSeed: serverOther),
				"The client advanced nothing at T; tick T must be left alone.");

			// Row 5: divergence began earlier — the server's seed matches neither side of T.
			LogAssert.IsFalse(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: false, havePredicted: true, predictedSeed: clientAfter,
					havePrevious: true, previousSeed: before, serverSeed: serverOther),
				"With the divergence older than T, who spawned at T is unknown; a confirmed object must not be risked.");

			// Row 5b: same, with no previous entry to judge against.
			LogAssert.IsFalse(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: false, havePredicted: true, predictedSeed: clientAfter,
					havePrevious: false, previousSeed: 0, serverSeed: serverOther),
				"Without the pre-tick seed there is no evidence the server skipped T.");

			// Row 6: no history for T at all (first reconciles after spawn, or older than the ring).
			LogAssert.IsFalse(
				AbilityController.ShouldDestroySpawnsAtReconcileTick(
					denied: true, havePredicted: false, predictedSeed: 0,
					havePrevious: false, previousSeed: 0, serverSeed: serverOther),
				"With nothing recorded for T there is nothing to judge, denial or not.");
		}

		// ── Spawn state ──────────────────────────────────────────────────────

		private sealed class ProbeAbilityTemplate : AbilityTemplate { }

		private static void SetPrivate(object target, string field, object value)
		{
			if (AbilityActivationFieldAccess.TrySet(target, field, value))
			{
				return;
			}
			Type t = target.GetType();
			FieldInfo f = null;
			while (t != null && f == null)
			{
				f = t.GetField(field, Instance);
				t = t.BaseType;
			}
			LogAssert.IsNotNull(f, $"{target.GetType().Name}.{field} must exist.");
			f.SetValue(target, value);
		}

		/// <summary>
		/// Builds an AbilityController that is usable outside a live network session.
		/// </summary>
		/// <remarks>
		/// <c>AddComponent</c> never runs <c>Awake</c> in EditMode, so the collections are built
		/// by hand, and the seed generator is pre-seeded so nothing has to ask whether a server is
		/// running on an object that was never spawned.
		/// </remarks>
		private static AbilityController BuildController(GameObject go, ICharacter character)
		{
			AbilityController controller = go.AddComponent<AbilityController>();
			controller.OnAwake();
			SetPrivate(controller, "abilitySeedGenerator", new DeterministicRNG(1));
			SetPrivate(controller, "abilitySeed", 424242);
			SetPrivate(controller, "currentSeed", 777);
			controller.InitializeOnce(character);
			return controller;
		}

		/// <summary>
		/// Only the owner is sent the ability RNG; observers are sent the running cast instead.
		/// </summary>
		/// <remarks>
		/// An observer never runs the seed forward — it is handed the per-cast Seed in each
		/// activation message — and 128 bits of xoshiro state is the entire generator, so anyone
		/// holding it could compute every seed that character will ever cast with. The split is
		/// carried by the component layers: the generator lives on the owner-only layer and the
		/// observed cast on the layer every observer except the owner receives.
		/// </remarks>
		[Test]
		public void SpawnState_OnlyTheOwnerLayerCarriesTheRng()
		{
			LogAssert.AreEqual(ComponentAudience.ControllerOnly,
				typeof(AbilityControllerOwnerComponent).GetCustomAttribute<AudienceAttribute>(false).Audience,
				"The layer carrying the ability RNG must reach the owning client only.");
			LogAssert.AreEqual(ComponentAudience.ObserversExceptController,
				typeof(AbilityControllerObserverComponent).GetCustomAttribute<AudienceAttribute>(false).Audience,
				"The observed cast must reach every observer except the owner, which predicted it.");

			string[] rngMembers = { "AbilitySeed", "CurrentSeed", "RngS0", "RngS1", "RngS2", "RngS3" };
			foreach (string member in rngMembers)
			{
				FieldInfo field = typeof(AbilityControllerComponent).GetField(member, BindingFlags.Instance | BindingFlags.Public);
				LogAssert.IsNotNull(field, $"{member} must be a member of the ability state.");
				LogAssert.AreEqual(typeof(AbilityControllerOwnerComponent), field.DeclaringType,
					$"{member} is generator state and must be declared on the owner-only layer.");
			}

			string[] castMembers = { "CastReferenceID", "CastIsConsumable", "CastServerTick", "CastStarted" };
			foreach (string member in castMembers)
			{
				FieldInfo field = typeof(AbilityControllerComponent).GetField(member, BindingFlags.Instance | BindingFlags.Public);
				LogAssert.IsNotNull(field, $"{member} must be a member of the ability state.");
				LogAssert.AreEqual(typeof(AbilityControllerObserverComponent), field.DeclaringType,
					$"{member} describes the observed cast and must be declared on the observers' layer.");
			}
		}

		[Test]
		public void SpawnState_CarriesInFlightObjects_ToALateJoiner()
		{
			GameObject writerGo = new GameObject("InFlightWriter");
			GameObject projectileGo = new GameObject("InFlightProjectile");
			GameObject expiringGo = new GameObject("ExpiringProjectile");
			List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
			Writer writer = WriterPool.Rent(null);
			Reader reader = ReaderPool.Rent(null, null);
			try
			{
				ProbeAbilityTemplate template = ScriptableObject.CreateInstance<ProbeAbilityTemplate>();
				template.name = "Probe_InFlight_Ability";
				template.LifeTime = 5f;
				template.AddToCache(template.name);
				assets.Add(template);

				AbilityController writerController = BuildController(writerGo, new MockCharacter(1));
				Ability ability = new Ability(9002L, template);
				writerController.LearnAbility(ability);

				/* A projectile mid-flight. Fields are set directly rather than through Spawn:
				 * initialising a real AbilityObject needs a spawned caster with a network loop, and
				 * what is under test is the spawn state, not the spawn path. */
				AbilityObject live = projectileGo.AddComponent<AbilityObject>();
				live.Ability = ability;
				live.SpawnSeed = -424_242;
				live.SpawnTick = new PredictionTick(880u);
				live.ElapsedTicks = 45u;
				live.PreRedirectElapsedTicks = 12u;
				live.RemainingLifeTime = 3.5f;
				live.SpawnPosition = new Vector3(10f, 2f, -3f);
				live.SpawnRotation = Quaternion.Euler(0f, 90f, 0f);

				// About to expire: not worth an Instantiate and a spawn-event chain on arrival.
				AbilityObject expiring = expiringGo.AddComponent<AbilityObject>();
				expiring.Ability = ability;
				expiring.SpawnSeed = 7;
				expiring.SpawnTick = new PredictionTick(900u);
				expiring.RemainingLifeTime = 0.05f;

				ability.Objects = new Dictionary<int, Dictionary<int, AbilityObject>>()
				{
					{ 1, new Dictionary<int, AbilityObject>() { { 0, live } } },
					{ 2, new Dictionary<int, AbilityObject>() { { 0, expiring } } },
				};

				// The server writes the in-flight objects beside every whole serialization of the ability state.
				MethodInfo write = typeof(AbilityController).GetMethod("WriteInFlightAbilityObjects", Instance);
				LogAssert.IsNotNull(write, "AbilityController.WriteInFlightAbilityObjects must exist.");
				write.Invoke(writerController, new object[] { writer });

				List<AbilityController.InFlightAbilityObject> received = new List<AbilityController.InFlightAbilityObject>();
				reader.AddPackedBytes(writer.ToPackedBytes());
				AbilityController.ReadInFlightAbilityObjects(reader, received);

				LogAssert.IsFalse(reader.HasBitsRemaining,
					"The in-flight objects must be consumed exactly; anything left over is read as the next member.");
				LogAssert.AreEqual(1, received.Count,
					"The late joiner must receive the live projectile and not the one about to expire.");

				AbilityController.InFlightAbilityObject entry = received[0];
				LogAssert.AreEqual(9002L, entry.AbilityID, "The entry must name the ability it belongs to.");
				LogAssert.AreEqual(-424_242, entry.Seed, "The seed drives the reproduction and must survive.");
				LogAssert.AreEqual(880u, entry.SpawnTick, "The spawn tick must survive.");
				LogAssert.AreEqual(12u, entry.LifeElapsedBeforeStartTicks,
					"The lifetime flown on legs before a redirect must survive, or the copy outlives the server's.");
				LogAssert.IsTrue(entry.Position == new Vector3(10f, 2f, -3f),
					"The pose travels for every mode — a live object no longer holds the aim a Camera spawn could be re-derived from.");
				LogAssert.IsTrue(Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f), entry.Rotation) < 0.5f,
					"The spawn rotation must survive its quaternion packing.");

				/* The server tick the object's current leg STARTED on, so the joiner can fast-forward
				 * by the difference rather than starting it at its launch point. This harness has no
				 * network loop, so the writer's tick base is 0 and the wrap-safe subtraction is what
				 * is being asserted: 0 - 45 elapsed ticks. */
				LogAssert.AreEqual(unchecked(0u - 45u), entry.ServerStartTick,
					"The start tick must be the current server tick minus the object's elapsed ticks, computed unchecked.");

				// And the fast-forward the joiner will apply from it, less the interpolation it
				// renders its peers behind.
				uint fastForward = AbilityController.ComputeObserverFastForwardTicks(
					estimatedServerTick: 100u, serverSpawnTick: 55u, interpolationTicks: 2u);
				LogAssert.AreEqual(43u, fastForward,
					"A joiner must catch the object up to the server, less the ticks it renders its peers behind.");
			}
			finally
			{
				ReaderPool.Return(reader);
				WriterPool.Return(writer);
				UnityEngine.Object.DestroyImmediate(expiringGo);
				UnityEngine.Object.DestroyImmediate(projectileGo);
				UnityEngine.Object.DestroyImmediate(writerGo);
				foreach (UnityEngine.Object asset in assets)
				{
					UnityEngine.Object.DestroyImmediate(asset);
				}
			}
		}

		private sealed class MockCharacter : ICharacter
		{
			public MockCharacter(long id) => ID = id;
			public long ID { get; set; }
			public string Name => "MockCharacter";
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
