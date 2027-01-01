using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Nucleus.Connections;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// Makes the dungeons that are made when they are entered. When the scene of one is loaded, this picks its seed, builds
	/// the dungeon from it, lays the ways its creatures walk, puts in doors and spawners, and only then lets the scene be
	/// opened. Whoever comes in is told the seed and builds the same dungeon.
	/// </summary>
	/// <remarks>
	/// The plan is made on another thread and the navigation mesh by the engine's own; what is solid is stood up a little a frame,
	/// and so are its doors and traps. A server that is being played on loses no tick to any of them. Everything a dungeon took is
	/// given back when its scene closes.
	/// </remarks>
	[CreateAssetMenu(fileName = "RandomDungeonSystem", menuName = "FishMMO/Server/Scene Server/Random Dungeon System", order = 1)]
	public sealed class RandomDungeonSystem : ServerBehaviour, IFrameWork
	{
		private enum Step
		{
			Planning,
			Standing,
			Laying,
			Furnishing,
			/// <summary>The characters' own collision world takes it in.</summary>
			Gathering,
			Peopling,
			Open,
			/// <summary>It could not be made: its instance is closed as soon as the server knows it.</summary>
			Failed,
		}

		private sealed class Run
		{
			public RandomDungeonHost Host;
			public Scene Scene;
			public SceneHandle Handle;
			public Step Step;
			public int Slot = -1;
			public ulong Seed;
			public RandomDungeonSearch Search;
			public Task<RandomDungeon> Making;
			public readonly RandomDungeonNavigation Navigation = new RandomDungeonNavigation();
			public IEnumerator<int> Furnishing;
			public readonly List<string> Problems = new List<string>();
			/// <summary>Networked objects put into it.</summary>
			public int Objects;
			public SceneSpawnTable Table;
			public int Arrivals;
			public double StartedAt, PlannedAt;
			/// <summary>The longest it has kept the server from anything else at one time, seconds.</summary>
			public double Longest;
			public bool Closing;
		}

		/// <summary>Seconds between looks for players who are in a random dungeon's scene but not in the dungeon.</summary>
		private const float LostEverySeconds = 1f;
		/// <summary>How long a frame may work on what is solid, for all dungeons being made together.</summary>
		private const double StandMilliseconds = 2.0;

		/// <summary>Seconds between looks for players who have fallen into the bottom of a great area.</summary>
		private const float PitsEverySeconds = 0.25f;

		[SerializeField, Tooltip("Falling into molten rock or the abyss is the end of whoever falls. Off: they are put back where they last stood.")]
		private bool pitsKill;

		private readonly DungeonPitWatch pits = new DungeonPitWatch();
		/// <summary>The dungeons that were saved in their scenes.</summary>
		private readonly BakedDungeonRaiser baked = new BakedDungeonRaiser();
		private readonly List<Run> runs = new List<Run>();
		private RandomDungeonSlots slots = new RandomDungeonSlots();
		private ICharacterSystem<Connection, Scene> characterSystem;
		private float sinceLost, sincePits;
		/// <summary>Who has been told of a dungeon and may still ask for its plan, once.</summary>
		private readonly Dictionary<Connection, Run> owed = new Dictionary<Connection, Run>();
		/// <summary>A plan larger than this is not sent: the transport takes no message above some 300 kB.</summary>
		private const int LargestPlan = 200_000;

		/// <summary>Random dungeons on this server, open or being made.</summary>
		public int Count => runs.Count;

		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServer;
			}
			runs.Clear();
			owed.Clear();
			slots = new RandomDungeonSlots();
			sinceLost = 0f;
			if (!Server.BehaviourRegistry.TryGet(out characterSystem) || characterSystem == null)
			{
				Log.Error("RandomDungeonSystem", "No character system found: nobody could be told which dungeon they are in.");
				return ServerComponentInitializationStatus.Initialized;
			}
			NetworkScenes.SceneOpened += OnSceneOpened;
			NetworkScenes.SceneClosed += OnSceneClosed;
			RandomDungeonHost.Closed += OnHostClosed;
			characterSystem.OnAfterLoadCharacter += OnCharacterLoaded;
			Server.NetworkWrapper.RegisterBroadcast<RandomDungeonRefusedBroadcast>(OnRefused);
			Server.NetworkWrapper.RegisterBroadcast<RandomDungeonPlanRequestBroadcast>(OnPlanAsked);
			return ServerComponentInitializationStatus.Initialized;
		}

		public override void OnDeinitialize()
		{
			NetworkScenes.SceneOpened -= OnSceneOpened;
			NetworkScenes.SceneClosed -= OnSceneClosed;
			RandomDungeonHost.Closed -= OnHostClosed;
			if (characterSystem != null)
			{
				characterSystem.OnAfterLoadCharacter -= OnCharacterLoaded;
				characterSystem = null;
				Server?.NetworkWrapper?.UnregisterBroadcast<RandomDungeonRefusedBroadcast>(OnRefused);
				Server?.NetworkWrapper?.UnregisterBroadcast<RandomDungeonPlanRequestBroadcast>(OnPlanAsked);
			}
			baked.Clear();
			for (int i = runs.Count - 1; i >= 0; i--)
			{
				End(runs[i]);
			}
		}

		// ── Making one ───────────────────────────────────────────────

		private void OnSceneOpened(Scene scene, uint sceneHandle)
		{
			RandomDungeonHost host = RandomDungeonHost.In(scene);
			if (host == null)
			{
				baked.Open(scene);
				return;
			}
			SceneOpeningHolds.Hold(scene);
			var run = new Run { Host = host, Scene = scene, Handle = scene.handle, StartedAt = Time.realtimeSinceStartupAsDouble };
			runs.Add(run);
			RandomDungeonDesign design = host.Design;
			if (design == null)
			{
				Fail(run, "its scene names no design");
				return;
			}
			if (!slots.TryTake(RandomDungeonSlots.IsBroad(design), out run.Slot))
			{
				Fail(run, $"there is no room left for it: {RandomDungeonSlots.Count - slots.Free} of {RandomDungeonSlots.Count} places are taken");
				return;
			}
			run.Seed = RandomDungeonSeed.Pick(design.Changes, design.Own, DateTime.UtcNow, Fresh());
			run.Search = RandomDungeonSearch.For(design, run.Seed);
			if (run.Search == null)
			{
				Fail(run, "its design has nothing to build from");
				return;
			}
			run.Making = Task.Run(run.Search.Make);
		}

		/// <summary>A number no player can work out beforehand.</summary>
		private static ulong Fresh()
		{
			var bytes = new byte[8];
			using (RandomNumberGenerator source = RandomNumberGenerator.Create())
			{
				source.GetBytes(bytes);
			}
			return BitConverter.ToUInt64(bytes, 0);
		}

		protected override void OnUpdate(float deltaTime)
		{
			Advance();
			sinceLost += deltaTime;
			if (sinceLost >= LostEverySeconds)
			{
				sinceLost = 0f;
				FetchLost();
			}
			sincePits += deltaTime;
			if (sincePits >= PitsEverySeconds)
			{
				sincePits = 0f;
				if (Server.DataContainerRegistry.TryGet(out ICharacterMappingData<Connection> characters))
				{
					// In every dungeon, not only in those made here.
					pits.Look(characters.ConnectionCharacters.Values, pitsKill);
				}
			}
		}

		public void OnFrameBetweenUpdates() => Advance();

		private void Advance()
		{
			baked.Advance(StandMilliseconds);
			bool stood = false;
			for (int i = runs.Count - 1; i >= 0; i--)
			{
				Run run = runs[i];
				// One dungeon a frame is stood up; the others wait their turn.
				bool stands = run.Step == Step.Standing || run.Step == Step.Furnishing || run.Step == Step.Gathering;
				if (run.Step == Step.Open || stands && stood)
				{
					continue;
				}
				stood |= stands;
				double began = Time.realtimeSinceStartupAsDouble;
				try
				{
					Advance(run);
				}
				catch (Exception exception)
				{
					Fail(run, exception.ToString());
				}
				run.Longest = Math.Max(run.Longest, Time.realtimeSinceStartupAsDouble - began);
			}
		}

		private void Advance(Run run)
		{
			switch (run.Step)
			{
				case Step.Planning:
					if (!run.Making.IsCompleted)
					{
						return;
					}
					foreach (string passed in run.Search.PassedOver)
					{
						Log.Error("RandomDungeonSystem", $"{run.Host.Design.name} gave a dungeon that cannot be finished and was passed over: {passed}");
					}
					run.Search = null;
					if (run.Making.Status != TaskStatus.RanToCompletion)
					{
						Fail(run, (run.Making.Exception?.GetBaseException() ?? new InvalidOperationException("the plan was cancelled")).ToString());
						return;
					}
					RandomDungeon dungeon = run.Making.Result;
					run.Making = null;
					// Its players build from the seed that was found, whichever was asked for.
					run.Seed = dungeon.Seed;
					run.PlannedAt = Time.realtimeSinceStartupAsDouble;
					run.Host.BeginStand(dungeon, RandomDungeonSlots.Origin(run.Slot, dungeon.Plan));
					run.Step = Step.Standing;
					return;
				case Step.Standing:
					if (run.Host.StandMore(StandMilliseconds))
					{
						run.Navigation.Begin(run.Host);
						run.Step = Step.Laying;
					}
					return;
				case Step.Laying:
					if (run.Navigation.Ready)
					{
						if (!run.Navigation.Add())
						{
							Log.Error("RandomDungeonSystem", $"{run.Scene.name}: its navigation mesh could not be put in the world; its creatures will stand still.");
						}
						run.Furnishing = RandomDungeonFurniture.Steps(run.Host, run.Problems);
						run.Step = Step.Furnishing;
					}
					return;
				case Step.Furnishing:
					double until = Time.realtimeSinceStartupAsDouble + StandMilliseconds * 0.001;
					do
					{
						if (!run.Furnishing.MoveNext())
						{
							run.Furnishing = null;
							run.Step = Step.Gathering;
							return;
						}
						run.Objects = run.Furnishing.Current;
					}
					while (Time.realtimeSinceStartupAsDouble < until);
					return;
				case Step.Gathering:
					if (FishMMO.Collision.MotorCollisionWorlds.Gather(run.Scene, StandMilliseconds))
					{
						run.Step = Step.Peopling;
					}
					return;
				case Step.Peopling:
					People(run);
					return;
				case Step.Failed:
					Close(run);
					return;
			}
		}

		/// <summary>Everything stands: puts its spawners in, and opens it.</summary>
		private void People(Run run)
		{
			if (run.Problems.Count > 0)
			{
				// The dungeon was proved, so this is the design's fixtures: another seed would fare no better.
				Fail(run, string.Join(" ", run.Problems));
				return;
			}
			run.Table = RandomDungeonPopulation.Table(run.Host.Design, run.Host.Dungeon, run.Host.Origin, run.Scene.name, out List<string> without);
			foreach (string one in without)
			{
				Log.Warning("RandomDungeonSystem", $"{run.Scene.name} (seed {run.Seed}): {one}");
			}
			SceneCapacityLedger.Process.SetSceneClaim(run.Scene.name, SceneSpawnTable.CountSlots(run.Table.Spawners), run.Objects);
			if (Server.BehaviourRegistry.TryGet(out SpawnerSystem spawners) && spawners.Host != null)
			{
				spawners.Host.QueueScene(run.Scene, run.Table);
			}
			else
			{
				Log.Error("RandomDungeonSystem", $"{run.Scene.name}: no spawner system, so nothing lives there.");
			}
			// Every scene that is open keeps its own until the last player has left.
			run.Host.Rest();
			run.Step = Step.Open;
			SceneOpeningHolds.Release(run.Handle);
			double now = Time.realtimeSinceStartupAsDouble;
			_ = Log.Info("RandomDungeonSystem",
				$"{run.Scene.name}: seed {run.Seed}, {run.Host.Dungeon.Plan.Spaces.Count} spaces, {run.Table.Spawners.Count} spawners, place {run.Slot}; planned in {run.PlannedAt - run.StartedAt:0.00} s, ready in {now - run.StartedAt:0.00} s, never more than {run.Longest * 1000.0:0.0} ms at one time before this.");
		}

		private void Fail(Run run, string why)
		{
			Log.Error("RandomDungeonSystem", $"{run.Scene.name} (seed {run.Seed}) could not be made: {why}");
			run.Making = null;
			run.Search = null;
			run.Step = Step.Failed;
		}

		/// <summary>Closes the instance of a dungeon that was not made. Its scene stays held, so nobody was ever sent there.</summary>
		private void Close(Run run)
		{
			if (run.Closing ||
				!Server.DataContainerRegistry.TryGet(out ISceneInstanceMappingData instances) ||
				!instances.SceneInstanceByHandle.TryGetValue(run.Handle, out ISceneInstanceDetails details) ||
				!Server.BehaviourRegistry.TryGet(out ISceneServerSystem<Connection> scenes))
			{
				return;
			}
			run.Closing = true;
			scenes.CloseInstance(details.SceneID, "the dungeon could not be made");
		}

		// ── Taking one down ──────────────────────────────────────────

		private void OnSceneClosed(Scene scene, uint sceneHandle)
		{
			baked.Close(scene.handle);
			End(Of(scene.handle));
		}

		private void OnHostClosed(RandomDungeonHost host)
		{
			for (int i = runs.Count - 1; i >= 0; i--)
			{
				if (ReferenceEquals(runs[i].Host, host))
				{
					End(runs[i]);
				}
			}
		}

		/// <summary>Gives back everything a run took. Safe to call twice: the scene's end is heard of from two sides.</summary>
		private void End(Run run)
		{
			if (run == null || !runs.Remove(run))
			{
				return;
			}
			SceneOpeningHolds.Release(run.Handle);
			run.Navigation.Remove();
			slots.Give(run.Slot);
			run.Slot = -1;
			foreach (Connection connection in new List<Connection>(owed.Keys))
			{
				if (ReferenceEquals(owed[connection], run))
				{
					owed.Remove(connection);
				}
			}
			// A plan still being made is let go of; it holds nothing but memory.
			run.Making = null;
			if (run.Table != null)
			{
				Destroy(run.Table);
			}
		}

		private Run Of(SceneHandle handle)
		{
			foreach (Run run in runs)
			{
				if (run.Handle == handle)
				{
					return run;
				}
			}
			return null;
		}

		// ── Who is in one ────────────────────────────────────────────

		private Run Of(IPlayerCharacter character)
		{
			if (runs.Count == 0 || character == null || !character.IsInInstance() ||
				!Server.DataContainerRegistry.TryGet(out ISceneInstanceMappingData instances) ||
				!instances.SceneInstanceByID.TryGetValue(character.InstanceSceneHandle, out ISceneInstanceDetails details))
			{
				return null;
			}
			Run run = Of(details.Handle);
			return run != null && run.Step == Step.Open ? run : null;
		}

		/// <summary>
		/// A character is about to be sent into a scene: its client is told the dungeon, and it is put at the arrival unless it
		/// comes back to where it stood when it was cut off.
		/// </summary>
		private void OnCharacterLoaded(Connection connection, IPlayerCharacter character)
		{
			Run run = Of(character);
			owed.Remove(connection);
			if (run == null)
			{
				return;
			}
			owed[connection] = run;
			Server.NetworkWrapper.Broadcast(connection, new RandomDungeonBroadcast
			{
				Design = run.Host.Design.Id,
				Seed = run.Seed,
				Hash = run.Host.Dungeon.Hash,
				Origin = run.Host.Origin,
			}, Channel.Reliable);
			if (!run.Host.Holds(character.Transform.position))
			{
				Arrive(run, character);
			}
		}

		private static void Arrive(Run run, IPlayerCharacter character)
		{
			if (character.Motor == null)
			{
				return;
			}
			DungeonMark mark = run.Host.Dungeon.Arrival(run.Arrivals++);
			Vector3 facing = mark.Facing;
			facing.y = 0f;
			character.Motor.SetPositionAndRotationAndVelocity(run.Host.World(mark.Position) + Vector3.up * 0.05f,
				facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity, Vector3.zero);
		}

		/// <summary>
		/// Brings whoever is in the scene but outside the dungeon back to the arrival: everything else that puts a character
		/// somewhere in a scene knows only the marker in the empty scene. It is also what catches somebody who got out of the
		/// walls and falls: the scene has no boundary of its own that would.
		/// </summary>
		private void FetchLost()
		{
			if (runs.Count == 0 || !Server.DataContainerRegistry.TryGet(out ICharacterMappingData<Connection> characters))
			{
				return;
			}
			foreach (IPlayerCharacter character in characters.ConnectionCharacters.Values)
			{
				if (character is UnityEngine.Object made && made == null)
				{
					continue;
				}
				Run run = Of(character);
				if (run != null && !character.IsTeleporting && !run.Host.Holds(character.Transform.position))
				{
					Vector3 at = character.Transform.position - run.Host.Origin;
					if (at.y < 0f)
					{
						// The marker is far above every dungeon, so this one fell: there is a gap somewhere above.
						Log.Warning("RandomDungeonSystem", $"{run.Scene.name} (seed {run.Seed}): a character fell out of the dungeon at {at:0.0} from its corner and is put back at the arrival.");
					}
					Arrive(run, character);
				}
			}
		}

		/// <summary>A browser asks for the plan it was told the number of, so that it need not stand still while it works that out.</summary>
		private void OnPlanAsked(Connection connection, RandomDungeonPlanRequestBroadcast message, Channel channel)
		{
			if (connection == null || !connection.IsUsable || !owed.TryGetValue(connection, out Run run))
			{
				return;
			}
			owed.Remove(connection);
			if (run.Step != Step.Open || run.Host == null || run.Host.Dungeon == null || run.Host.Design.Id != message.Design)
			{
				return;
			}
			byte[] plan = run.Host.Dungeon.PlanBytes;
			Server.NetworkWrapper.Broadcast(connection, new RandomDungeonPlanBroadcast { Seed = run.Seed, Plan = plan.Length <= LargestPlan ? plan : Array.Empty<byte>() }, Channel.Reliable);
		}

		private void OnRefused(Connection connection, RandomDungeonRefusedBroadcast message, Channel channel)
		{
			if (connection == null || !connection.IsUsable)
			{
				return;
			}
			Run run = null;
			foreach (Run open in runs)
			{
				if (open.Step == Step.Open && open.Host.Design.Id == message.Design)
				{
					run = open;
					break;
				}
			}
			Log.Error("RandomDungeonSystem", run != null
				? $"A client built another dungeon than {run.Scene.name}'s and leaves it: {message.Hash:X16} (one that is open: seed {run.Seed}, {run.Host.Dungeon.HashWords})."
				: $"A client could not build a random dungeon (design {message.Design}) and leaves it.");
		}
	}
}
