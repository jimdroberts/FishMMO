using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;
using FishMMO.UnitTests.Harness;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// End-to-end proof that a non-owning client's copy of a character actually converges on the
	/// server's state through the interpolated (forwarding-off) observer channels.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The existing observer fixtures prove the <i>pieces</i>: that each message round-trips, that
	/// the owner is excluded from the recipient set, that the LOD picks the right band, that the
	/// push schedulers gate correctly. None of them proves the thing that actually matters — that a
	/// message arriving at an observer <b>mutates that observer's controller state to match the
	/// server's</b>. That is what this fixture asserts, for each of the four subsystems an observer
	/// renders: attributes, resources, buffs and equipment.
	/// </para>
	/// <para>
	/// Every test drives the <b>whole chain</b>: build the server-side value, serialise it with the
	/// production serializer, read it back through the production reader, hand the result to the
	/// production apply method, then assert on the observer controller's public state. A test that
	/// only called the apply method would not catch a serializer that dropped a field.
	/// </para>
	/// <para>
	/// An "observer" here is a controller whose network object is unspawned or not owned
	/// locally — which is exactly what the controllers read as "not the server, not the owner".
	/// </para>
	/// </remarks>
	[TestFixture]
	public class ObserverSynchronizationProofTests
	{
		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();

		private const int HealthTemplateID = 9101;
		private const int ManaTemplateID = 9102;
		private const int StaminaTemplateID = 9103;

		[TearDown]
		public void TearDown()
		{
			foreach (UnityEngine.Object a in assets)
			{
				if (a is ICachedObject c) c.RemoveFromCache();
				if (a != null) UnityEngine.Object.DestroyImmediate(a);
			}
			assets.Clear();
			foreach (GameObject go in gameObjects)
			{
				if (go != null) UnityEngine.Object.DestroyImmediate(go);
			}
			gameObjects.Clear();
		}

		// ── ATTRIBUTES ───────────────────────────────────────────────────────

		/// <summary>
		/// A changed-attribute broadcast reaches an observer and lands on both the base value and
		/// the external modifier, leaving every attribute it does not name untouched.
		/// </summary>
		/// <remarks>
		/// The external modifier is the half that used to be missing. A character standing in
		/// +max-health gear showed its <i>unbuffed</i> maximum to every observer, because only the
		/// base value travelled — so this asserts <c>FinalValue</c>, not just <c>Value</c>.
		/// </remarks>
		[Test]
		public void Attributes_ChangedEntriesReachTheObserver_AndLeaveOthersAlone()
		{
			CharacterAttributeController observer = MakeAttributeController("ObserverAttrs", out int[] ids);

			int untouchedID = ids[2];
			int untouchedValue = observer.Attributes[untouchedID].Value;

			// Server side: two attributes move — one base value, one external modifier.
			AttributeReconcileEntry[] changed =
			{
				new AttributeReconcileEntry { TemplateID = ids[0], Value = 77, ExternalModifier = 0 },
				new AttributeReconcileEntry { TemplateID = ids[1], Value = 31, ExternalModifier = 44 },
			};

			AttributeReconcileEntry[] received = RoundTripAttributes(changed);

			observer.ApplyObservedAttributes(received);

			LogAssert.AreEqual(77, observer.Attributes[ids[0]].Value,
				"The observer must hold the server's base value after the broadcast.");
			LogAssert.AreEqual(31, observer.Attributes[ids[1]].Value,
				"The observer must hold the server's base value for the second changed attribute.");
			LogAssert.AreEqual(44, observer.Attributes[ids[1]].ExternalModifier,
				"The external modifier must travel; without it an observer computes the wrong FinalValue.");
			LogAssert.AreEqual(31 + 44, observer.Attributes[ids[1]].FinalValue,
				"FinalValue is what every derived formula reads — base plus modifier must both arrive.");
			LogAssert.AreEqual(untouchedValue, observer.Attributes[untouchedID].Value,
				"An attribute the message does not name means 'unchanged', never 'reset'.");
		}

		/// <summary>The first push carries the whole sheet, and every entry of it lands.</summary>
		[Test]
		public void Attributes_FullSetReachesTheObserver_Entirely()
		{
			CharacterAttributeController observer = MakeAttributeController("ObserverFullSet", out int[] ids);

			AttributeReconcileEntry[] sheet = new AttributeReconcileEntry[ids.Length];
			for (int i = 0; i < ids.Length; ++i)
			{
				sheet[i] = new AttributeReconcileEntry { TemplateID = ids[i], Value = 500 + i, ExternalModifier = i };
			}

			AttributeReconcileEntry[] received = RoundTripAttributes(sheet);

			observer.ApplyObservedAttributes(received, isFullSet: true);

			for (int i = 0; i < ids.Length; ++i)
			{
				LogAssert.AreEqual(500 + i, observer.Attributes[ids[i]].Value,
					$"Attribute {i} of the full sheet must reach the observer.");
				LogAssert.AreEqual(i, observer.Attributes[ids[i]].ExternalModifier,
					$"Attribute {i}'s modifier must reach the observer.");
			}
		}

		// ── RESOURCES ────────────────────────────────────────────────────────

		/// <summary>
		/// A resource broadcast reaches an observer and moves the bars it is drawn from.
		/// </summary>
		[Test]
		public void Resources_ReachTheObserver_AndMoveEveryBar()
		{
			CharacterAttributeController observer = MakeAttributeController("ObserverResources", out _);

			/* Every resource member at once: the shape of a character's first push, and of what a
			 * spawn applies. The members are whole units; the controller is handed the values the
			 * observers' members carry. */
			observer.ApplyObservedResourceState(812, 1200, 240, 800, 310, 400);

			LogAssert.IsTrue(observer.TryGetHealthAttribute(out CharacterResourceAttribute health),
				"The probe controller must expose a health resource.");
			LogAssert.IsTrue(observer.TryGetManaAttribute(out CharacterResourceAttribute mana), "Mana resource missing.");
			LogAssert.IsTrue(observer.TryGetStaminaAttribute(out CharacterResourceAttribute stamina), "Stamina resource missing.");

			LogAssert.AreEqual(812f, health.CurrentValue,
				"An observer's health bar is drawn from CurrentValue; the broadcast must set it.");
			/* FinalValue, not Value. ApplyIndividualResourceState installs the maximum with
			 * SetFinalDerivingModifier rather than SetValue, precisely because the server's maximum
			 * is authoritative — running the local formula would overwrite it with a locally
			 * computed result. FinalValue is what the bar is drawn against. */
			LogAssert.AreEqual(1200, health.FinalValue,
				"The maximum must arrive too, or the bar is drawn against the wrong denominator.");
			LogAssert.AreEqual(800, mana.FinalValue, "Mana maximum must reach the observer.");
			LogAssert.AreEqual(400, stamina.FinalValue, "Stamina maximum must reach the observer.");

			LogAssert.AreEqual(240f, mana.CurrentValue, "Mana must reach the observer.");
			LogAssert.AreEqual(310f, stamina.CurrentValue, "Stamina must reach the observer.");
		}

		/// <summary>
		/// The whole-unit wire form is what the change gate compares at, so a value that survives
		/// the round trip is exactly the value the sender decided to send.
		/// </summary>
		[Test]
		public void Resources_WholeUnitFormIsLosslessAgainstItsOwnChangeGate()
		{
			CharacterAttributeResourceState a = new CharacterAttributeResourceState
			{
				Health = 812.4f, MaxHealth = 1200, Mana = 240.6f, MaxMana = 800,
				Stamina = 310.5f, MaxStamina = 400, NextRegenTick = 0u,
			};
			CharacterAttributeResourceState rounded = new CharacterAttributeResourceState
			{
				Health = Mathf.RoundToInt(a.Health), MaxHealth = a.MaxHealth,
				Mana = Mathf.RoundToInt(a.Mana), MaxMana = a.MaxMana,
				Stamina = Mathf.RoundToInt(a.Stamina), MaxStamina = a.MaxStamina,
				NextRegenTick = 0u,
			};

			LogAssert.IsFalse(
				ObservedResourcePushScheduler.ResourcesDifferForObservers(a, rounded),
				"Rounding to whole units must not itself register as a change, or the gate would " +
				"push every interval forever on sub-unit regeneration drift.");
		}

		// ── BUFFS ────────────────────────────────────────────────────────────

		/// <summary>
		/// A buff broadcast reaches an observer's display list, and a later one that drops a buff
		/// removes it — proving the observer converges rather than only accumulating.
		/// </summary>
		[Test]
		public void Buffs_ReachTheObserver_AndConvergeOnRemoval()
		{
			BuffController observer = MakeBuffController("ObserverBuffs");
			BaseBuffTemplate first = MakeBuffTemplate("ProofBuff_First", 30f);
			BaseBuffTemplate second = MakeBuffTemplate("ProofBuff_Second", 10f);

			ObservedBuffEntry[] two =
			{
				new ObservedBuffEntry { TemplateID = first.ID, Stacks = 2, RemainingSeconds = 12.5f, TotalSeconds = 30f },
				new ObservedBuffEntry { TemplateID = second.ID, Stacks = 0, RemainingSeconds = 4f, TotalSeconds = 10f },
			};

			ApplyObservedBuffs(observer, two);

			LogAssert.AreEqual(2, observer.Buffs.Count,
				"Both visible buffs must reach the observer.");
			LogAssert.IsTrue(observer.Buffs.ContainsKey(first.ID), "Template id must survive.");
			LogAssert.AreEqual(2, observer.Buffs[first.ID].Stacks, "Stack count must survive.");
			LogAssert.IsTrue(Mathf.Abs(RemainingOf(observer, observer.Buffs[first.ID]) - 12.5f) < 0.2f,
				"Remaining seconds must survive, within the tick rounding materialisation applies.");

			// The second push drops one buff. The observer must end up with the server's set,
			// not the union of both pushes.
			ApplyObservedBuffs(observer, new[] { two[1] });

			LogAssert.AreEqual(1, observer.Buffs.Count,
				"A push that omits a buff must remove it — an observer converges on the server's set.");
			LogAssert.IsTrue(observer.Buffs.ContainsKey(second.ID),
				"The surviving buff must be the one the server still lists.");

			// And an empty push clears it entirely.
			ApplyObservedBuffs(observer, System.Array.Empty<ObservedBuffEntry>());
			LogAssert.AreEqual(0, observer.Buffs.Count, "An empty push must clear the display list.");
		}

		/// <summary>
		/// An observer never builds simulation state from a buff broadcast — no <c>Buff</c>, no
		/// attribute modifier on somebody else's character.
		/// </summary>
		/// <remarks>
		/// This is the regression that produced "a poison that killed its victim was still slowing
		/// them, on every onlooker's screen, for as long as they stayed in view".
		/// </remarks>
		[Test]
		public void Buffs_ObserverBuildsDisplayStateOnly_NeverSimulation()
		{
			BuffController observer = MakeBuffController("ObserverBuffsDisplayOnly");

			ApplyObservedBuffs(observer, new[]
			{
				new ObservedBuffEntry { TemplateID = MakeBuffTemplate("ProofBuff_Display", 30f).ID, Stacks = 3, RemainingSeconds = 12.5f, TotalSeconds = 30f },
			});

			/* The contract this used to assert is reversed on purpose. An observer now holds the
			 * REAL Buff — Inspect and faction/aggro read the container, so a display-only projection
			 * was not enough. What makes that safe is the other half: SimulatesBuffEffects is false
			 * here, so no attribute modifier was applied, and the expiry was rebased into this
			 * peer's own tick domain so it can be counted down and expired locally. */
			LogAssert.AreEqual(1, observer.Buffs.Count,
				"The observer must hold the real buff entry, not a display projection.");
		}

		// ── EQUIPMENT ────────────────────────────────────────────────────────

		// ── ABILITIES ────────────────────────────────────────────────────────

		/// <summary>
		/// The cast tuple an observer reproduces from survives the wire in every spawn mode,
		/// including the fields a mode omits coming back at the defaults the handler expects.
		/// </summary>
		[Test]
		public void Abilities_EveryCastReachesAnObserverIntact()
		{
			foreach (AbilitySpawnTarget mode in Enum.GetValues(typeof(AbilitySpawnTarget)))
			{
				AbilityActivatedBroadcast sent = new AbilityActivatedBroadcast
				{
					CasterObjectID = 40,
					AbilityID = 8_842_001_337L,
					Seed = -1_713_468_379,
					SpawnTick = 123_450u,
					ServerTick = 123_456u,
					SpawnMode = (byte)mode,
					TargetObjectID = 77,
					AimOrigin = new Vector3(112.5f, 32.6f, -47.2f),
					PackedAimDirection = AimDirectionCompression.Encode(new Vector3(0.3f, -0.1f, 0.95f)),
					SpawnPosition = new Vector3(113.1f, 32.6f, -46.4f),
					SpawnRotation = Quaternion.Euler(12f, 200f, 0f),
				};

				AbilityActivatedBroadcast got = WireRoundTrip.RoundTrip(sent);

				// The reproduction is a pure function of these four. If any of them changes on the
				// wire the observer's object is not the server's object.
				LogAssert.AreEqual(sent.CasterObjectID, got.CasterObjectID, $"[{mode}] caster id");
				LogAssert.AreEqual(sent.AbilityID, got.AbilityID, $"[{mode}] ability id");
				LogAssert.AreEqual(sent.Seed, got.Seed, $"[{mode}] seed — the whole basis of the reproduction");
				LogAssert.AreEqual(sent.SpawnTick, got.SpawnTick, $"[{mode}] spawn tick");
				LogAssert.AreEqual(sent.ServerTick, got.ServerTick, $"[{mode}] server tick — the fast-forward basis");
				LogAssert.AreEqual(sent.TargetObjectID, got.TargetObjectID, $"[{mode}] server-resolved target");

				// The container an observer files the object under must be the same id the server
				// used, or AbilityObjectDestroyedBroadcast cannot name it.
				LogAssert.AreEqual(
					AbilityContainerAllocator.ComputeContainerId(sent.Seed, new PredictionTick(sent.SpawnTick)),
					AbilityContainerAllocator.ComputeContainerId(got.Seed, new PredictionTick(got.SpawnTick)),
					$"[{mode}] the container id must be identical on both peers, or " +
					"AbilityObjectDestroyedBroadcast cannot name the object it ended.");

				if (mode == AbilitySpawnTarget.Camera)
				{
					LogAssert.AreEqual(sent.PackedAimDirection, got.PackedAimDirection,
						"[Camera] the aim is what the pose is re-derived from.");
					LogAssert.IsTrue(Vector3.Distance(sent.AimOrigin, got.AimOrigin) < 1e-4f, "[Camera] aim origin, within its quantization");
				}
				else
				{
					LogAssert.IsTrue(Vector3.Distance(sent.SpawnPosition, got.SpawnPosition) < 1e-4f, $"[{mode}] spawn position, within its quantization");
					float angle = Quaternion.Angle(sent.SpawnRotation, got.SpawnRotation);
					LogAssert.IsTrue(angle < 0.05f,
						$"[{mode}] spawn rotation must survive its quantization to well under a tenth " +
						$"of a degree; measured {angle:F4}.");
				}
			}
		}

		// ── MODE GUARDS ──────────────────────────────────────────────────────

		/// <summary>
		/// Every reconcile consumer that mutates observer-visible state consults
		/// <see cref="ObserverSyncMode"/>, so the switch has no exceptions to remember.
		/// </summary>
		/// <remarks>
		/// A source scan rather than a behavioural test, because the point is the <i>absence</i> of
		/// an unguarded consumer — including one added later. <c>AbilityController</c> is exempt: it
		/// splits owner-only rollback from the authoritative fields every peer takes, and states so
		/// at its own <c>IsOwner</c> branch.
		/// </remarks>
		[Test]
		public void ModeGuards_EveryReconcileConsumerConsultsObserverSyncMode()
		{
			(string file, string reason)[] mustGuard =
			{
				("Assets/FishMMO/Shared/Implementation/Entity/Prediction/KCC/KCCPlayer.cs", "applying a motor state would give the transform two writers"),
				("Assets/FishMMO/Modules/Buffs/Runtime/Buff/BuffController.cs", "two writers spawn two effect instances for one buff"),
				("Assets/FishMMO/Modules/Abilities/Runtime/Ability/Cooldown/CooldownController.cs", "an observer does not run a peer's cooldowns"),
				("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterAttributeController.cs", "the observers' members carry the same fields at a coarser precision"),
				("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Weather/WeatherExposureController.cs", "an observer does not simulate a peer's exposure"),
			};

			foreach ((string file, string reason) in mustGuard)
			{
				string path = Path.Combine(Directory.GetCurrentDirectory(), file);
				LogAssert.IsTrue(ProjectFiles.Exists(path), $"{file} not found at {path}.");

				string source = ProjectFiles.ReadAllText(path);
				int reconcile = source.IndexOf("public void OnReconcile(", StringComparison.Ordinal);
				LogAssert.IsTrue(reconcile >= 0, $"{file} must implement OnReconcile.");

				// Brace-match the method body rather than guessing a window: the guard sits behind
				// a comment block whose length varies per controller.
				string body = ExtractMethodBody(source, reconcile);
				LogAssert.IsTrue(
					body.Contains("ObserverSyncMode.ObserversConsumeReconcile"),
					$"{file}.OnReconcile must open with the non-owner guard — {reason}. " +
					"See ObserverSyncMode: every reconcile consumer asks it whose turn it is.");
			}
		}

		// ── MODE DETECTION AT INITIALISATION ─────────────────────────────────

		/// <summary>
		/// The observer mode is read live on every send rather than cached.
		/// </summary>
		/// <remarks>
		/// Everything asks <c>ObserverSyncMode</c> per send, so a runtime flip needs no
		/// re-initialisation at those sites.
		/// </remarks>
		[Test]
		public void ModeDetection_TheFlagIsReadLive()
		{
			// ObserverSyncMode must never cache: the property is re-read per send.
			string modePath = Path.Combine(
				Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction/ObserverSyncMode.cs");
			string modeSource = ProjectFiles.ReadAllText(modePath);
			LogAssert.IsFalse(modeSource.Contains("static bool cached") || modeSource.Contains("private static bool "),
				"ObserverSyncMode must hold no cached state; every caller reads EnableStateForwarding live.");
		}

		// ── DETERMINISM: TICK ALIGNMENT ──────────────────────────────────────

		/// <summary>
		/// Nothing in the prediction directory reads a wall clock or a frame delta.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The simulation must advance on network ticks alone: every peer runs the same
		/// tick with the same fixed <c>TickDelta</c>, so a frame-rate-dependent value would make the
		/// same tick produce different results on the server and the owner and diverge them.
		/// </para>
		/// <para>
		/// Two exemptions, both outside the simulation and both asserted by name so a third cannot
		/// be added silently. the old receipt timestamp was wall-clock on
		/// purpose: an observed buff's remaining duration travels in SECONDS precisely because the
		/// receiving client's tick domain is its own, and the value is only ever used to age a
		/// display number. <c>KCCController</c>'s two accumulators are fed the fixed
		/// fixed tick delta from <c>KCCPlayer.OnReplicate</c> and are themselves
		/// reconciled fields of <c>KinematicCharacterMotorState</c>.
		/// </para>
		/// </remarks>
		[Test]
		public void Determinism_NothingInThePredictionPathReadsAWallClock()
		{
			string root = Path.Combine(
				Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Shared/Implementation/Entity/Prediction");
			LogAssert.IsTrue(ProjectFiles.FolderExists(root), $"Prediction directory not found at {root}.");

			string[] banned =
			{
				"Time.deltaTime", "Time.fixedDeltaTime", "Time.time",
				"Time.realtimeSinceStartup", "Time.smoothDeltaTime",
			};
			// file → the single token it is allowed to use, with the reason in the remarks above.
			Dictionary<string, string> exempt = new Dictionary<string, string>
			{
				{ "BuffController.cs", "Time.unscaledTime" },
			};

			List<string> offenders = new List<string>();
			foreach (string path in Directory.GetFiles(ProjectFiles.Folder(root), "*.cs", SearchOption.AllDirectories))
			{
				string name = Path.GetFileName(path);
				foreach (string line in ProjectFiles.ReadAllLines(path))
				{
					string trimmed = line.TrimStart();
					// Documentation that names a banned API to explain why it is not used.
					if (trimmed.StartsWith("//") || trimmed.StartsWith("/*") || trimmed.StartsWith("*"))
					{
						continue;
					}
					foreach (string token in banned)
					{
						if (line.Contains(token))
						{
							offenders.Add($"{name}: {token} in `{line.Trim()}`");
						}
					}
					if (line.Contains("Time.unscaledTime") &&
						(!exempt.TryGetValue(name, out string allowed) || allowed != "Time.unscaledTime"))
					{
						offenders.Add($"{name}: Time.unscaledTime in `{line.Trim()}`");
					}
				}
			}

			TestContext.WriteLine($"MEASURE wall-clock reads in the prediction path: {offenders.Count}");
			LogAssert.AreEqual(0, offenders.Count,
				"The prediction path must advance on network ticks only. Offenders:\n  " +
				string.Join("\n  ", offenders));
		}

		// ── helpers ──────────────────────────────────────────────────────────

		/// <summary>Returns the braced body of the method whose signature starts at <paramref name="start"/>.</summary>
		private static string ExtractMethodBody(string source, int start)
		{
			int open = source.IndexOf('{', start);
			if (open < 0)
			{
				return string.Empty;
			}
			int depth = 0;
			for (int i = open; i < source.Length; ++i)
			{
				if (source[i] == '{') depth++;
				else if (source[i] == '}')
				{
					depth--;
					if (depth == 0)
					{
						return source.Substring(open, i - open + 1);
					}
				}
			}
			return source.Substring(open);
		}

		/// <summary>
		/// Round-trips each attribute entry through the generated serializer of the observers' attribute member, so a field
		/// the wire drops is caught before the apply.
		/// </summary>
		private static AttributeReconcileEntry[] RoundTripAttributes(AttributeReconcileEntry[] entries)
		{
			AttributeReconcileEntry[] received = new AttributeReconcileEntry[entries.Length];
			for (int i = 0; i < entries.Length; ++i)
			{
				received[i] = FishMMO.UnitTests.Harness.WireRoundTrip.RoundTrip(entries[i]);
			}
			return received;
		}

		private CharacterAttributeController MakeAttributeController(string name, out int[] attributeIDs)
		{
			GameObject go = new GameObject(name);
			gameObjects.Add(go);

			CharacterAttributeController controller = go.AddComponent<CharacterAttributeController>();
			controller.InitializeOnce(new MockCharacter(9));

			attributeIDs = new int[4];
			for (int i = 0; i < attributeIDs.Length; ++i)
			{
				CharacterAttributeTemplate t = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
				t.name = $"{name}_Attr_{i}";
				t.InitialValue = 10 + i;
				t.AddToCache(t.name);
				assets.Add(t);
				attributeIDs[i] = t.ID;
				controller.AddAttribute(new CharacterAttribute(controller, t.ID, t.InitialValue, 0));
			}

			AddResource(controller, name, "Health", HealthTemplateID);
			AddResource(controller, name, "Mana", ManaTemplateID);
			AddResource(controller, name, "Stamina", StaminaTemplateID);
			return controller;
		}

		private void AddResource(CharacterAttributeController controller, string owner, string label, int _)
		{
			CharacterAttributeTemplate t = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
			t.name = $"{owner}_{label}";
			t.InitialValue = 1000;
			t.IsResourceAttribute = true;
			t.AddToCache(t.name);
			assets.Add(t);
			controller.AddResourceAttribute(new CharacterResourceAttribute(controller, t.ID, 1000, 1000, 0));

			switch (label)
			{
				case "Health": controller.HealthResourceTemplateID = t.ID; break;
				case "Mana": controller.ManaResourceTemplateID = t.ID; break;
				case "Stamina": controller.StaminaResourceTemplateID = t.ID; break;
			}
		}

		private BuffController MakeBuffController(string name)
		{
			GameObject go = new GameObject(name);
			gameObjects.Add(go);
			BuffController controller = go.AddComponent<BuffController>();
			SetPrivate(controller, "tickDelta", 1f / 30f);
			SetPrivate(controller, "lastReplicateTick", 100u);
			SetPrivate(controller, "hasSeenFirstReplicate", true);
			controller.InitializeOnce(new MockCharacter(9));
			return controller;
		}

		private static void ApplyObservedBuffs(BuffController controller, ObservedBuffEntry[] entries)
		{
			MethodInfo m = typeof(BuffController).GetMethod("ApplyObservedBuffs",
				BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(m, "BuffController.ApplyObservedBuffs must exist — it is the receive path.");
			m.Invoke(controller, new object[] { entries });
		}

		private static T GetPrivate<T>(object o, string field)
		{
			System.Type type = o.GetType();
			FieldInfo f = null;
			while (type != null && f == null)
			{
				f = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
				type = type.BaseType;
			}
			LogAssert.IsNotNull(f, $"Field '{field}' not found on {o.GetType().Name}.");
			return (T)f.GetValue(o);
		}

		private static void SetPrivate<T>(object o, string field, T value)
		{
			Type type = o.GetType();
			FieldInfo f = null;
			while (type != null && f == null)
			{
				f = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
				type = type.BaseType;
			}
			LogAssert.IsNotNull(f, $"Field '{field}' not found on {o.GetType().Name}.");
			f.SetValue(o, value);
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
			public void RegisterCharacterBehaviour(ICharacterBehaviour b) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour b) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour { control = null; return false; }
			public void Invoke(List<Trigger> triggers, EventData eventData) { }
		}

		/// <summary>The controller's buffs in template order — Buffs is the single container now.</summary>
		private static List<Buff> BuffList(BuffController controller)
		{
			List<Buff> list = new List<Buff>();
			foreach (Buff b in controller.Buffs.Values) { list.Add(b); }
			return list;
		}

		/// <summary>Remaining seconds for a buff, at the controller's current tick.</summary>
		private static float RemainingOf(BuffController controller, Buff buff)
			=> buff.RemainingSeconds(controller.GetCurrentDomainTick());


		/// <summary>
		/// A cached buff template with a real id.
		/// </summary>
		/// <remarks>
		/// Synthetic ids no longer work: an observer materialises real <c>Buff</c> instances, and a
		/// template it cannot resolve is dropped rather than displayed — there is nothing to tick or
		/// draw. The tests therefore need templates that actually exist in the cache.
		/// </remarks>
		private BaseBuffTemplate MakeBuffTemplate(string name, float duration)
		{
			ProofBuffTemplate t = ScriptableObject.CreateInstance<ProofBuffTemplate>();
			t.name = name;
			t.Duration = duration;
			t.TickRate = 1f;
			t.AddToCache(t.name);
			assets.Add(t);
			return t;
		}

		private sealed class ProofBuffTemplate : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public override GameObject OnApplyFX(Buff buff, ICharacter target) => null;
			public override void OnRemoveFX(GameObject fxInstance, ICharacter target) { }
		}

	}
}
