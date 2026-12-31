using System;
using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Runs the tutorials: who is at which step, what each player is given and meets, and the way out.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One scene, everybody alone.</b> A tutorial's scene is loaded once for up to two hundred players. Whoever enters it
	/// becomes private (<see cref="PrivateObjects"/>) before they are spawned, and so does everything made for them here:
	/// nobody else ever hears of it. The scene itself, with its shopkeepers, is everybody's.
	/// </para>
	/// <para>
	/// <b>Goals are looked at, not reported.</b> A few times a second the server looks at the character (where it stands, what
	/// it holds, wears, knows and has on its bar) and moves it on. So a step already done counts, in whatever order, and a
	/// player who comes back picks up from the last checkpoint with what they really have. Only what gains nothing is the
	/// client's word: a film watched, a window opened, a card read.
	/// </para>
	/// <para>
	/// <b>Nobody gets stuck or rich.</b> A fall puts the player back on the last ledge, a last blow is spared, death returns
	/// to the checkpoint, and coins for what must be bought are lent once if they are missing. The sword lies there only
	/// while the player has none, and a beaten enemy carries its goods once.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "TutorialSystem", menuName = "FishMMO/Server/SceneServer/Tutorial System", order = 1)]
	[RequiresDataContainer(typeof(TutorialSystemMainThreadQueueData))]
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public partial class TutorialSystem : ServerBehaviour
	{
		private const string LOG = "TutorialSystem";

		[Tooltip("The enemies the steps speak of.")]
		[SerializeField] private List<TutorialEncounter> encounters = new List<TutorialEncounter>();

		[Tooltip("What an item on the ground is made from (a WorldItem).")]
		[SerializeField] private NetworkSystemObject groundItemPrefab;

		[Tooltip("The currency the shopkeepers take.")]
		[SerializeField] private CharacterAttributeTemplate currencyTemplate;

		[Tooltip("Seconds between the looks at each player.")]
		[SerializeField] private float checkIntervalSeconds = 0.15f;

		[Tooltip("Seconds after a spared blow, or after a practice enemy is beaten, until it stands there again.")]
		[SerializeField] private float standAgainSeconds = 3f;

		[Tooltip("The share of health a player is given back when an enemy backs off.")]
		[Range(0.1f, 1f)]
		[SerializeField] private float mercyHealth = 0.6f;

		[Tooltip("Seconds the crossing may take before the player is sent on without the client's word.")]
		[SerializeField] private float leaveAfterSeconds = 25f;

		[Header("Main Thread Dispatch")]
		[SerializeField] private int maxMainThreadActionsPerFrame = 100;

		/// <summary>One player in a tutorial.</summary>
		private sealed class Run
		{
			public long CharacterID;
			public Connection Connection;
			public IPlayerCharacter Character;
			public Scene Scene;
			public TutorialStage Stage;
			public TutorialTemplate Tutorial;
			public int Step;
			public int Progress;
			public int Ledge = -1;
			public double NextCheckAt;
			public double StepSince;
			public bool Reported;
			public bool Leaving;
			public double LeaveRetryAt;
			public WorldItem GroundItem;
			public readonly Dictionary<string, NPC> Enemies = new Dictionary<string, NPC>(StringComparer.Ordinal);
			public readonly Dictionary<string, double> StandAgainAt = new Dictionary<string, double>(StringComparer.Ordinal);
			public readonly HashSet<string> Beaten = new HashSet<string>(StringComparer.Ordinal);
			public readonly List<NPC> Remains = new List<NPC>();
			public string BackingOff;
		}

		private readonly Dictionary<long, Run> runs = new Dictionary<long, Run>();
		private readonly List<Run> order = new List<Run>();
		private readonly HashSet<long> choosing = new HashSet<long>();
		private readonly List<string> wanted = new List<string>();
		private readonly List<string> due = new List<string>();

		private static double Now => MonotonicClock.NowSeconds;

		/// <summary>Players in a tutorial now, for diagnostics and tests.</summary>
		public int RunCount => runs.Count;

		/// <summary>The enemies, for the checks.</summary>
		public IReadOnlyList<TutorialEncounter> Encounters => encounters;

		/// <summary>Fills the asset: the enemies, what an item on the ground is made from, and the shopkeepers' currency.</summary>
		internal void Author(IEnumerable<TutorialEncounter> enemies, NetworkSystemObject groundItem, CharacterAttributeTemplate currency)
		{
			encounters = new List<TutorialEncounter>(enemies);
			groundItemPrefab = groundItem;
			currencyTemplate = currency;
		}

		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				Log.Error(LOG, "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}
			if (!Server.DataContainerRegistry.TryGet<ITutorialSystemMainThreadQueueData>(out _))
			{
				Log.Error(LOG, "InitializeOnce: its data container is missing");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}
			if (!Server.BehaviourRegistry.TryGet(out ICharacterSystem<Connection, Scene> characterSystem))
			{
				Log.Error(LOG, "InitializeOnce: no character system");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			checkIntervalSeconds = Mathf.Clamp(checkIntervalSeconds, 0.05f, 1f);
			standAgainSeconds = Mathf.Clamp(standAgainSeconds, 0.5f, 30f);
			leaveAfterSeconds = Mathf.Max(1f, leaveAfterSeconds);
			maxMainThreadActionsPerFrame = Mathf.Max(1, maxMainThreadActionsPerFrame);

			Server.NetworkWrapper.RegisterBroadcast<TutorialReadyBroadcast>(OnReady);
			Server.NetworkWrapper.RegisterBroadcast<TutorialReportBroadcast>(OnReport);
			Server.NetworkWrapper.RegisterBroadcast<TutorialChooseAbilityBroadcast>(OnChooseAbility);
			Server.NetworkWrapper.RegisterBroadcast<TutorialLeaveBroadcast>(OnLeave);
			Server.NetworkWrapper.RegisterBroadcast<TutorialTipSeenBroadcast>(OnTipSeen);

			characterSystem.OnAfterLoadCharacter += OnCharacterLoaded;
			characterSystem.OnSpawnCharacter += OnCharacterSpawned;
			characterSystem.OnDespawnCharacter += OnCharacterGone;
			characterSystem.OnDisconnect += OnCharacterGone;

			ICharacterDamageController.OnDamaged += OnDamaged;
			ICharacterDamageController.OnKilled += OnKilled;
			TutorialHarmRelation.Spared += OnSpared;
			BindPointRespawn.FirstRedirector = RespawnAtCheckpoint;

			Log.Debug(LOG, $"Initialized ({encounters.Count} enemies)");
			return ServerComponentInitializationStatus.Initialized;
		}

		public override void OnDeinitialize()
		{
			if (Server == null)
			{
				return;
			}
			for (int i = order.Count - 1; i >= 0; --i)
			{
				EndRun(order[i]);
			}
			DrainMainThreadQueue<ITutorialSystemMainThreadQueueData>(maxMainThreadActionsPerFrame, true);

			Server.NetworkWrapper.UnregisterBroadcast<TutorialReadyBroadcast>(OnReady);
			Server.NetworkWrapper.UnregisterBroadcast<TutorialReportBroadcast>(OnReport);
			Server.NetworkWrapper.UnregisterBroadcast<TutorialChooseAbilityBroadcast>(OnChooseAbility);
			Server.NetworkWrapper.UnregisterBroadcast<TutorialLeaveBroadcast>(OnLeave);
			Server.NetworkWrapper.UnregisterBroadcast<TutorialTipSeenBroadcast>(OnTipSeen);
			if (Server.BehaviourRegistry.TryGet(out ICharacterSystem<Connection, Scene> characterSystem))
			{
				characterSystem.OnAfterLoadCharacter -= OnCharacterLoaded;
				characterSystem.OnSpawnCharacter -= OnCharacterSpawned;
				characterSystem.OnDespawnCharacter -= OnCharacterGone;
				characterSystem.OnDisconnect -= OnCharacterGone;
			}
			ICharacterDamageController.OnDamaged -= OnDamaged;
			ICharacterDamageController.OnKilled -= OnKilled;
			TutorialHarmRelation.Spared -= OnSpared;
			if (BindPointRespawn.FirstRedirector == RespawnAtCheckpoint)
			{
				BindPointRespawn.FirstRedirector = null;
			}
			runs.Clear();
			order.Clear();
			choosing.Clear();
			PrivateObjects.Clear();
		}

		protected override void OnUpdate(float deltaTime)
		{
			DrainMainThreadQueue<ITutorialSystemMainThreadQueueData>(maxMainThreadActionsPerFrame, false);
			if (order.Count == 0)
			{
				return;
			}
			double now = Now;
			for (int i = order.Count - 1; i >= 0; --i)
			{
				Run run = order[i];
				if (now < run.NextCheckAt)
				{
					continue;
				}
				run.NextCheckAt = now + checkIntervalSeconds;
				try
				{
					Check(run, now);
				}
				catch (Exception ex)
				{
					// One player's trouble must not stop the others; looked at again more slowly.
					Log.Error(LOG, $"Checking {run.CharacterID} at step {run.Step} threw: {ex}");
					run.NextCheckAt = now + 5d;
				}
			}
		}

		// ── Coming and going ──────────────────────────────────────────────────────────────

		private static bool IsTutorialScene(string sceneName)
		{
			Dictionary<int, TutorialTemplate> all = TutorialTemplate.GetCache<TutorialTemplate>();
			if (all == null || string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			foreach (TutorialTemplate tutorial in all.Values)
			{
				if (tutorial != null && string.Equals(tutorial.SceneName, sceneName, StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Loaded and not yet spawned: whoever is about to enter a tutorial's scene is private from the first moment. Said of
		/// everyone who loads: a pooled character may still be known as its last player's.
		/// </summary>
		private void OnCharacterLoaded(Connection conn, IPlayerCharacter character)
		{
			if (character?.NetworkObject != null)
			{
				PrivateObjects.SetOwner(character.NetworkObject, IsTutorialScene(character.CurrentSceneName()) ? conn : null);
			}
		}

		private void OnCharacterSpawned(Connection conn, IPlayerCharacter character, Scene scene)
		{
			if (character == null || character.ID <= 0)
			{
				return;
			}
			bool inTutorial = IsTutorialScene(scene.name);
			ref TutorialProgress progress = ref character.Component<TutorialProgress>();
			TutorialTemplate tutorial = TutorialTemplate.ForRace(character.RaceID);
			TutorialStage stage = inTutorial ? TutorialStage.In(scene) : null;

			if (progress.State == TutorialState.Playing)
			{
				if (tutorial != null && stage != null && string.Equals(tutorial.SceneName, scene.name, StringComparison.Ordinal))
				{
					BeginRun(conn, character, scene, stage, tutorial, progress.Step);
					return;
				}
				// Not in its scene (it was not baked in at creation, or staff moved the character): the prologue is over.
				progress.State = TutorialRules.StateOnLeaving(progress.Granted);
				progress.Dirty = true;
				Log.Debug(LOG, $"{character.CharacterName} is not in its tutorial's scene ('{scene.name}'); state {progress.State}.");
			}
			if (inTutorial)
			{
				// Nothing to do here: on to where they belong.
				var run = new Run { CharacterID = character.ID, Connection = conn, Character = character, Scene = scene, Stage = stage, Tutorial = tutorial, Leaving = true };
				runs[character.ID] = run;
				order.Add(run);
			}
		}

		private void BeginRun(Connection conn, IPlayerCharacter character, Scene scene, TutorialStage stage, TutorialTemplate tutorial, int step)
		{
			if (runs.TryGetValue(character.ID, out Run old))
			{
				EndRun(old);
			}
			int from = tutorial.CheckpointFor(Mathf.Clamp(step, 0, tutorial.Steps.Count - 1));
			var run = new Run
			{
				CharacterID = character.ID,
				Connection = conn,
				Character = character,
				Scene = scene,
				Stage = stage,
				Tutorial = tutorial,
			};
			runs[character.ID] = run;
			order.Add(run);
			Transform place = CheckpointPlace(run, from);
			SetDown(run, place);
			// Halfway along the first part the ledges behind them were never stood on this time.
			run.Ledge = place != null ? stage.LedgeAt(place.position) : -1;
			Enter(run, from);
			Log.Debug(LOG, $"{character.CharacterName} plays '{tutorial.Title}' from step {from} ({tutorial.Steps[from].Id}).");
		}

		/// <summary>The character left the world or the scene: everything made for it goes too.</summary>
		private void OnCharacterGone(Connection conn, IPlayerCharacter character)
		{
			if (character == null)
			{
				return;
			}
			choosing.Remove(character.ID);
			if (runs.TryGetValue(character.ID, out Run run))
			{
				EndRun(run);
			}
			if (character.NetworkObject != null)
			{
				PrivateObjects.SetOwner(character.NetworkObject, null);
			}
		}

		private void EndRun(Run run)
		{
			runs.Remove(run.CharacterID);
			order.Remove(run);
			foreach (NPC npc in run.Enemies.Values)
			{
				Dismiss(npc);
			}
			run.Enemies.Clear();
			foreach (NPC npc in run.Remains)
			{
				Dismiss(npc);
			}
			run.Remains.Clear();
			ClearGroundItem(run);
		}

		// ── Messages ──────────────────────────────────────────────────────────────────────

		private bool TryGetCharacter(Connection conn, out IPlayerCharacter character)
		{
			character = null;
			if (conn == null || !conn.IsUsable ||
				!Server.DataContainerRegistry.TryGet(out ICharacterMappingData<Connection> mapping))
			{
				return false;
			}
			return mapping.ConnectionCharacters.TryGetValue(conn, out character) && character != null;
		}

		private void OnReady(Connection conn, TutorialReadyBroadcast msg, Channel channel)
		{
			if (TryGetCharacter(conn, out IPlayerCharacter character))
			{
				SendState(conn, character);
			}
		}

		private void OnReport(Connection conn, TutorialReportBroadcast msg, Channel channel)
		{
			if (TryGetCharacter(conn, out IPlayerCharacter character) &&
				runs.TryGetValue(character.ID, out Run run) && !run.Leaving && msg.Step == run.Step)
			{
				run.Reported = true;
				run.NextCheckAt = 0d;
			}
		}

		private void OnLeave(Connection conn, TutorialLeaveBroadcast msg, Channel channel)
		{
			if (TryGetCharacter(conn, out IPlayerCharacter character) && runs.TryGetValue(character.ID, out Run run))
			{
				Finish(run);
			}
		}

		private void OnTipSeen(Connection conn, TutorialTipSeenBroadcast msg, Channel channel)
		{
			if (msg.Tip > 62 || !TryGetCharacter(conn, out IPlayerCharacter character))
			{
				return;
			}
			ref TutorialProgress progress = ref character.Component<TutorialProgress>();
			long bit = 1L << msg.Tip;
			if (progress.State != TutorialState.None && (progress.TipsSeen & bit) == 0)
			{
				progress.TipsSeen |= bit;
				progress.Dirty = true;
			}
		}

		private void SendState(Connection conn, IPlayerCharacter character)
		{
			TutorialProgress progress = character.Component<TutorialProgress>();
			TutorialTemplate tutorial = TutorialTemplate.ForRace(character.RaceID);
			runs.TryGetValue(character.ID, out Run run);
			Server.NetworkWrapper.Broadcast(conn, new TutorialStateBroadcast
			{
				TemplateID = tutorial != null ? tutorial.ID : 0,
				State = progress.State,
				Step = run != null ? run.Step : progress.Step,
				Progress = run != null ? run.Progress : 0,
				TipsSeen = progress.TipsSeen,
			}, Channel.Reliable);
		}
	}
}
