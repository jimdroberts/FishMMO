using System;
using System.Collections.Generic;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Messages;
using Nucleus.Systems;
using Nucleus.Transports;
using UnityEngine;
using GameClient = FishMMO.Client.Client;

namespace FishMMO.Bot
{
	public sealed partial class BotDriver
	{
		/// <summary>Camera height above the character's feet: about the eye.</summary>
		private const float EyeHeight = 1.6f;
		/// <summary>Camera distance behind the eye, a third-person view's.</summary>
		private const float CameraDistance = 4f;
		/// <summary>Camera pitch while walking, degrees down.</summary>
		private const float CameraPitch = 10f;
		/// <summary>Metres an NPC is looked for within.</summary>
		private const float TargetSearchMetres = 40f;
		/// <summary>Seconds between NPC scans.</summary>
		private const float ScanIntervalSeconds = 1f;
		/// <summary>Seconds a charged or channelled ability is held before release.</summary>
		private const float HoldSeconds = 0.8f;
		/// <summary>Seconds after arriving before an empty hotbar is filled from the known abilities.</summary>
		private const float HotbarFillDelaySeconds = 3f;
		/// <summary>Seconds between tries to fill the hotbar while the character knows no abilities yet.</summary>
		private const float HotbarRetrySeconds = 30f;
		/// <summary>Hotbar slots the bot fills when the bar has no ability on it.</summary>
		private const int HotbarSlotsToFill = 4;

		private Func<KCCInputReplicateData> produceInput;
		private IPlayerCharacter boundCharacter;
		private ICharacterDamageController damage;
		private IAbilityController abilities;
		private IAbilityKnowledgeController knowledge;
		private BotBrain brain;
		private BotBrainSettings brainSettings;
		private float tickDelta = 1f / 30f;
		private float nextBindLookAt;
		private float nextScanAt;
		private float boundAt;
		/// <summary>What it does instead of wandering, for as long as it runs; null for an ordinary bot.</summary>
		private IBotErrand errand;

		private Transform targetTransform;
		private bool hasTarget;
		private Vector3 targetPosition;

		// Actions decided in the input pass, carried out in the next Update (a player's key press, not a mid-tick call).
		private bool pendingCast;
		private int pendingChat = -1;
		private bool pendingRespawn;
		private float releaseAt = -1f;

		// The hotbar as the server last sent it, and the abilities on it.
		private readonly long[] hotbarIds = NewHotbar();
		private readonly byte[] hotbarTypes = new byte[Constants.Configuration.MaximumPlayerHotkeys];
		private readonly long[] castIds = new long[Constants.Configuration.MaximumPlayerHotkeys];
		private int castCount;
		private bool hotbarFilled;
		private float fillHotbarAt;

		// Counters for the status line.
		private int castsTried;
		private int castsStarted;
		private int chatsSent;
		private int respawnsAsked;

		private static long[] NewHotbar()
		{
			var ids = new long[Constants.Configuration.MaximumPlayerHotkeys];
			for (int i = 0; i < ids.Length; ++i)
			{
				ids[i] = HotkeyData.UnsetReferenceID;
			}
			return ids;
		}

		private void UpdateWorld(float now)
		{
			if (boundCharacter != null && (boundCharacter.GameObject == null || !boundCharacter.IsSpawned))
			{
				UnbindCharacter();
			}
			if (boundCharacter == null)
			{
				if ((stage == Stage.EnteringWorld || stage == Stage.InWorld) && now >= nextBindLookAt)
				{
					// The start event is the normal route; this catches one missed because an earlier handler threw.
					nextBindLookAt = now + 0.5f;
					TryFindLocalCharacter();
				}
				return;
			}

			if (options.QuitAfterSeconds > 0 && firstInWorldAt >= 0f && now - firstInWorldAt >= options.QuitAfterSeconds)
			{
				Say($"{options.QuitAfterSeconds} s in the world: signing out and quitting.");
				EnterStage(Stage.Stopped);
				UnbindCharacter();
				client.QuitToLogin();
				Application.Quit(0);
				return;
			}

			if (errand != null)
			{
				errand.Update(now);
				if (errand.Outcome is int code)
				{
					Say($"errand over with {code}: {errand.Describe()}");
					EnterStage(Stage.Stopped);
					UnbindCharacter();
					Application.Quit(code);
				}
				return;
			}

			if (targetTransform != null)
			{
				if (targetTransform.gameObject.activeInHierarchy)
				{
					targetPosition = targetTransform.position;
				}
				else
				{
					ClearTarget();
				}
			}
			if (now >= nextScanAt)
			{
				nextScanAt = now + ScanIntervalSeconds;
				ScanForTarget();
			}

			if (pendingRespawn)
			{
				pendingRespawn = false;
				respawnsAsked++;
				GameClient.Broadcast(new RespawnAtBindPointBroadcast(), Channel.Reliable);
			}
			if (pendingChat >= 0)
			{
				int line = pendingChat;
				pendingChat = -1;
				if (line < BotChatLines.Lines.Length)
				{
					chatsSent++;
					GameClient.Broadcast(new ChatBroadcast() { Text = BotChatLines.Lines[line] }, Channel.Reliable);
				}
			}
			if (pendingCast)
			{
				pendingCast = false;
				CastFromHotbar(now);
			}
			if (releaseAt >= 0f && now >= releaseAt)
			{
				releaseAt = -1f;
				abilities?.Release();
			}
			if (!hotbarFilled && castCount == 0 && now >= fillHotbarAt)
			{
				FillHotbar(now);
			}
		}

		private string DescribeWorld(float now)
		{
			if (boundCharacter == null)
			{
				return "not in the world.";
			}
			Vector3 at = boundCharacter.Transform.position;
			if (errand != null)
			{
				return $"at ({at.x:0.0}, {at.y:0.0}, {at.z:0.0}) in '{boundCharacter.GameObject.scene.name}': {errand.Describe()}";
			}
			return $"in the world {now - boundAt:0} s at ({at.x:0}, {at.y:0}, {at.z:0}), {(damage == null || damage.IsAlive ? "alive" : "dead")}; " +
				$"hotbar abilities {castCount}, casts {castsStarted}/{castsTried}, chat lines {chatsSent}, respawns {respawnsAsked}, " +
				$"target {(hasTarget ? "yes" : "none")}; prediction corrections {PredictionHealth.CorrectionsPerMinute}/min " +
				$"(largest {PredictionHealth.LargestCorrectionMetres * 100f:0.0} cm); since last status {PredictionHealth.TakeCorrectionShape()}; " +
				$"members found wrong {PredictionHealth.TakeMismatchShape()}; input changes {PredictionHealth.TakeInputChangeShape()}; " +
				$"{(FishMMO.Collision.MotorCollisionWorlds.Enabled ? FishMMO.Collision.MotorCollisionWorlds.Describe() : "motor collision on PhysX")}";
		}

		// ── Character binding ───────────────────────────────────────────

		private void OnLocalCharacterStart(IPlayerCharacter character)
		{
			if (stage != Stage.Stopped && options != null)
			{
				Bind(character);
			}
		}

		private void OnLocalCharacterStop(IPlayerCharacter character)
		{
			if (!ReferenceEquals(character, boundCharacter))
			{
				return;
			}
			UnbindCharacter();
			// A scene transfer: the client is taking the character to its next server.
			if (stage == Stage.InWorld)
			{
				EnterStage(Stage.EnteringWorld);
			}
		}

		private void TryFindLocalCharacter()
		{
			// The systems this client controls: its own connection's, as the client's controller index keeps them.
			Connection connection = null;
			IReadOnlyCollection<NetworkSystem> controlledSystems = null;
			if (GameClient.NetworkManager != null)
			{
				GameClient.NetworkManager.TransportManager.TryGetLocalClientConnection(out connection);
			}
			if (connection == null || !GameClient.NetworkManager.InterestManager.TryGetControlledSystems(connection, out controlledSystems))
			{
				return;
			}
			foreach (NetworkSystem controlledSystem in controlledSystems)
			{
				if (controlledSystem == null || !controlledSystem.IsStarted ||
					!NetworkSystemObject.TryGetLinkedObject(controlledSystem, out NetworkSystemObject owned))
				{
					continue;
				}
				IPlayerCharacter character = owned.GetComponent<IPlayerCharacter>();
				if (character != null)
				{
					Bind(character);
					return;
				}
			}
		}

		private void Bind(IPlayerCharacter character)
		{
			if (character == null || ReferenceEquals(character, boundCharacter))
			{
				return;
			}
			UnbindCharacter();
			boundCharacter = character;
			EnsureCameraRig();
			if (character.KCCPlayer != null)
			{
				// Assigned, not added: this is the only input source, as the player's input controller is in a player's client.
				character.KCCPlayer.OnHandleCharacterInput = produceInput;
			}
			character.TryGet(out damage);
			character.TryGet(out abilities);
			character.TryGet(out knowledge);
			// The bar may have arrived before the bind: its slots replicate with the character.
			if (character.TryGet(out IHotkeyController hotkeyController))
			{
				IReadOnlyList<HotkeyData> slots = hotkeyController.Slots;
				for (int i = 0; i < slots.Count; ++i)
				{
					ApplyHotkey(slots[i]);
				}
				RebuildCastList();
			}
			if (GameClient.NetworkManager != null)
			{
				tickDelta = (float)GameClient.NetworkManager.NetworkLoopManager.TickDelta();
			}
			brainSettings ??= new BotBrainSettings { CastEnabled = options.Cast, ChatEnabled = options.Chat };
			brain = new BotBrain(options.Seed, brainSettings);
			errand ??= BotErrands.Make?.Invoke(options);
			errand?.Begin(character);
			BotGround.Target = character.Transform;
			hotbarFilled = false;

			float now = Time.realtimeSinceStartup;
			boundAt = now;
			fillHotbarAt = now + HotbarFillDelaySeconds;
			if (firstInWorldAt < 0f)
			{
				firstInWorldAt = now;
			}
			failuresInARow = 0;
			EnterStage(Stage.InWorld);
			Vector3 at = character.Transform.position;
			Say($"in the world as '{character.CharacterName}' in '{character.GameObject.scene.name}' at ({at.x:0}, {at.y:0}, {at.z:0}).");
		}

		private void UnbindCharacter()
		{
			IPlayerCharacter character = boundCharacter;
			boundCharacter = null;
			if (character != null && character.KCCPlayer != null && character.KCCPlayer.OnHandleCharacterInput == produceInput)
			{
				character.KCCPlayer.OnHandleCharacterInput = null;
			}
			damage = null;
			abilities = null;
			knowledge = null;
			brain = null;
			BotGround.Target = null;
			ClearTarget();
			pendingCast = false;
			pendingChat = -1;
			pendingRespawn = false;
			releaseAt = -1f;
		}

		/// <summary>
		/// A KCCCamera for the character to bind to (KCCPlayer only sends input once it has one). A player's client has
		/// one in its pre-boot scene, which a bot does not load. It never moves: the bot's input carries the pose.
		/// </summary>
		private static void EnsureCameraRig()
		{
			if (UnityEngine.Object.FindAnyObjectByType<KCCCamera>() != null)
			{
				return;
			}
			var rig = new GameObject("Bot Camera");
			UnityEngine.Object.DontDestroyOnLoad(rig);
			rig.AddComponent<KCCCamera>();
		}

		// ── Input ───────────────────────────────────────────────────────

		/// <summary>
		/// The character's input for this tick, called by KCCPlayer.PopulateInput where a player's keys would be read.
		/// </summary>
		private KCCInputReplicateData ProduceInput()
		{
			IPlayerCharacter character = boundCharacter;
			BotBrain mind = brain;
			if (character != null && errand != null)
			{
				return errand.Input(tickDelta);
			}
			if (character == null || mind == null || (options != null && options.Idle))
			{
				BotIntent idle = default;
				return new KCCInputReplicateData(0f, 0f, BotInput.MoveFlags(in idle), Vector3.zero, Quaternion.identity);
			}

			BotSenses senses;
			senses.Position = character.Transform.position;
			senses.Grounded = character.Motor != null && character.Motor.GroundingStatus.IsStableOnGround;
			senses.Alive = damage == null || damage.IsAlive;
			senses.HasTarget = hasTarget;
			senses.TargetPosition = targetPosition;
			mind.Step(in senses, tickDelta, out BotIntent intent);

			if (intent.Cast)
			{
				pendingCast = true;
			}
			if (intent.ChatLine >= 0)
			{
				pendingChat = intent.ChatLine;
			}
			if (intent.Respawn)
			{
				pendingRespawn = true;
			}

			Vector3 eye = senses.Position + Vector3.up * EyeHeight;
			Quaternion rotation = Quaternion.Euler(CameraPitch, intent.Yaw, 0f);
			if (intent.FaceTarget && senses.HasTarget)
			{
				Vector3 toTarget = senses.TargetPosition + Vector3.up - eye;
				if (toTarget.sqrMagnitude > 0.01f)
				{
					rotation = Quaternion.LookRotation(toTarget);
				}
			}
			Vector3 cameraPosition = eye - rotation * Vector3.forward * CameraDistance;
			return new KCCInputReplicateData(intent.Forward, intent.Right, BotInput.MoveFlags(in intent), cameraPosition, rotation);
		}

		// ── Targets ─────────────────────────────────────────────────────

		/// <summary>The nearest live NPC within <see cref="TargetSearchMetres"/>, from the client's scene objects.</summary>
		private void ScanForTarget()
		{
			Vector3 from = boundCharacter.Transform.position;
			float best = TargetSearchMetres * TargetSearchMetres;
			NPC nearest = null;
			foreach (KeyValuePair<long, ISceneObject> pair in SceneObject.Objects)
			{
				// Pooled copies stay registered under their IDs: only a spawned, active NPC counts.
				if (!(pair.Value is NPC npc) || npc == null || !npc.isActiveAndEnabled ||
					!npc.IsSpawned)
				{
					continue;
				}
				if (npc.TryGet(out ICharacterDamageController npcDamage) && !npcDamage.IsAlive)
				{
					continue;
				}
				float distance = (npc.transform.position - from).sqrMagnitude;
				if (distance < best)
				{
					best = distance;
					nearest = npc;
				}
			}
			if (nearest == null)
			{
				ClearTarget();
				return;
			}
			targetTransform = nearest.transform;
			targetPosition = targetTransform.position;
			hasTarget = true;
		}

		private void ClearTarget()
		{
			targetTransform = null;
			hasTarget = false;
		}

		// ── Hotbar and casting ──────────────────────────────────────────

		private void OnHotkeySet(in MessageContext context, HotkeySetBroadcast msg)
		{
			ApplyHotkey(msg.HotkeyData);
			RebuildCastList();
		}

		private void OnHotkeySetMultiple(in MessageContext context, HotkeySetMultipleBroadcast msg)
		{
			if (msg.Hotkeys == null)
			{
				return;
			}
			for (int i = 0; i < msg.Hotkeys.Count; ++i)
			{
				ApplyHotkey(msg.Hotkeys[i].HotkeyData);
			}
			RebuildCastList();
		}

		/// <summary>The bound character's replicated hotkey bar: its slots as they arrive at sign-in and every later change.</summary>
		private void OnHotkeyStateSet(ICharacter character, HotkeyData hotkeyData)
		{
			if (boundCharacter == null || !ReferenceEquals(character, boundCharacter))
			{
				return;
			}
			ApplyHotkey(hotkeyData);
			RebuildCastList();
		}

		/// <summary>Forgets the hotbar: a new sign-in is sent its character's bar afresh.</summary>
		private void ResetHotbar()
		{
			for (int i = 0; i < hotbarIds.Length; ++i)
			{
				hotbarIds[i] = HotkeyData.UnsetReferenceID;
				hotbarTypes[i] = 0;
			}
			castCount = 0;
			hotbarFilled = false;
		}

		private void ApplyHotkey(HotkeyData data)
		{
			if (data.Slot < 0 || data.Slot >= hotbarIds.Length)
			{
				return;
			}
			hotbarTypes[data.Slot] = data.Type;
			hotbarIds[data.Slot] = data.ReferenceID;
		}

		private void RebuildCastList()
		{
			castCount = 0;
			for (int i = 0; i < hotbarIds.Length; ++i)
			{
				if (hotbarTypes[i] == (byte)ReferenceButtonType.Ability && hotbarIds[i] != HotkeyData.UnsetReferenceID)
				{
					castIds[castCount++] = hotbarIds[i];
				}
			}
		}

		/// <summary>
		/// A fresh character's hotbar is empty: put up to four known abilities on it, as a player drags them from the
		/// abilities window (the same broadcast), so the casts that follow go through the hotbar.
		/// </summary>
		private void FillHotbar(float now)
		{
			fillHotbarAt = now + HotbarRetrySeconds;
			if (!options.Cast || knowledge?.KnownAbilities == null || knowledge.KnownAbilities.Count == 0)
			{
				return;
			}
			int filled = 0;
			int slot = 0;
			foreach (long abilityID in knowledge.KnownAbilities.Keys)
			{
				while (slot < hotbarIds.Length && hotbarTypes[slot] != 0)
				{
					slot++;
				}
				if (slot >= hotbarIds.Length || filled >= HotbarSlotsToFill)
				{
					break;
				}
				var data = new HotkeyData() { Type = (byte)ReferenceButtonType.Ability, Slot = slot, ReferenceID = abilityID };
				GameClient.Broadcast(new HotkeySetBroadcast() { HotkeyData = data }, Channel.Reliable);
				ApplyHotkey(data);
				filled++;
				slot++;
			}
			RebuildCastList();
			hotbarFilled = filled > 0;
			if (hotbarFilled)
			{
				Say($"put {filled} known abilities on the hotbar.");
			}
		}

		private void CastFromHotbar(float now)
		{
			castsTried++;
			if (abilities == null || castCount == 0 || !hasTarget)
			{
				return;
			}
			long abilityID = castIds[random.Next(castCount)];
			bool held = abilities.RequiresHeld(abilityID);
			if (abilities.Activate(abilityID, held))
			{
				castsStarted++;
				if (held)
				{
					releaseAt = now + HoldSeconds;
				}
			}
		}
	}
}
