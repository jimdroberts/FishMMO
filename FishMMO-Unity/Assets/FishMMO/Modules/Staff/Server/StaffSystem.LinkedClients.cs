using System.Collections.Generic;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Managers.Server;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Server.Implementation.World.SceneServer.LoadHarness;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/admin simulate &lt;count&gt; ... linked</c>: connected players (StaffSystem.ConnectedSimulation) that each have a
	/// client. The client is Nucleus's own client half (<see cref="HarnessClient"/>), in this process and on a worker thread: it
	/// controls the character, sends its input, and receives and acknowledges its state, so the main thread reads, ranks,
	/// writes and compresses for it as for a player at home.
	/// </summary>
	/// <remarks>
	/// Left out: QUIC's own send and receive calls and its encryption (MsQuic's threads do the latter), scene-placed objects
	/// (a client without a scene cannot bind them), and the character system's messages to a player. The clients take
	/// processor time from the same machine; the report says when they fell behind, and then it measured the machine.
	/// </remarks>
	public partial class StaffSystem
	{
		/// <summary>Worker threads the clients share.</summary>
		private const int LinkedClientThreads = 6;

		/// <summary>How long a run waits for its last clients to come in before it starts without them.</summary>
		private const double LinkedClientJoinSeconds = 120.0;

		private HarnessClients linkedClients;
		private int linkedClientsJoining;
		private long linkedLateAtStart;
		private long linkedFailuresAtStart;
		private IReadOnlyList<CoreManager> linkedInterest;
		private long linkedSpawnsAtStart;

		/// <summary>Has the server and the run's clients take turns from here on, when the run asks for it and nothing is loading any more.</summary>
		private void StartStepping(PendingSimulatedSpawns batch)
		{
			if (batch.Settings.Stepped && !SteppedFrames.IsOn)
			{
				linkedClients.TakesTurns = true;
				SteppedFrames.Start(batch.NetworkManager.NetworkLoopManager.TickRate, TakeClientsTurn);
			}
		}

		/// <summary>The clients' turn of a stepped run: what each player does next, which is theirs to decide and no work of a server's, then their tick.</summary>
		private void TakeClientsTurn()
		{
			Harness_TimedPreTick();
			linkedClients.TakeTurn();
		}

		/// <summary>Lets the server and the clients run side by side again.</summary>
		private void StopStepping()
		{
			SteppedFrames.Stop();
			if (linkedClients != null)
			{
				linkedClients.TakesTurns = false;
			}
		}

		/// <summary>The report's line on a stepped run: what the server's ticks took with the processor to themselves.</summary>
		private static string DescribeStepped(List<float> frames, double tickMilliseconds, double heldSeconds)
		{
			if (frames.Count == 0)
			{
				return "Stepped: no tick was measured (the load never settled).";
			}
			frames.Sort();
			double sum = 0.0;
			foreach (float frame in frames)
			{
				sum += frame;
			}
			double average = sum / frames.Count;
			return $"Stepped: the server took each tick alone, and its clients theirs in between. {frames.Count} ticks after the load, whole frames: {average:0.00} ms each, " +
				$"{100.0 * average / tickMilliseconds:0.0}% of a tick's {tickMilliseconds:0} ms; 19 in 20 under {frames[(int)((frames.Count - 1) * 0.95)]:0.0} ms, the worst {frames[frames.Count - 1]:0.0} ms. " +
				$"The clients' turns took {1000.0 * heldSeconds / frames.Count:0.0} ms each and are in none of it but the processor's total. Rates are by the game's clock.";
		}

		/// <summary>Opens the clients' way in, once a process. Null when ready, else what is wrong.</summary>
		private string PrepareLinkedClients(CoreManager networkManager)
		{
			if (linkedClients == null)
			{
				if (!(Server?.NetworkWrapper?.Authenticator is IClientAuthenticator authenticator))
				{
					return "This server has no authenticator to put the simulated clients in front of.";
				}
				linkedClients = new HarnessClients(networkManager, authenticator, LinkedClientThreads, SystemInfo.processorCount);
			}
			linkedLateAtStart = linkedClients.LateRounds;
			linkedFailuresAtStart = linkedClients.Failures;
			linkedInterest = NetworkLanes.Managers(networkManager);
			return null;
		}

		/// <summary>Brings one client in; its character spawns under its control once it holds the scene.</summary>
		private bool JoinLinkedClient(CoreManager networkManager, Scene scene, Vector3 origin, SimulatedSettings settings, int number, SimulationRun run)
		{
			if (!NetworkScenes.TryGetSceneHandle(scene, out uint sceneHandle))
			{
				return false;
			}
			HideSceneObjects(scene);
			linkedClientsJoining++;
			PendingSimulatedSpawns batch = pendingSpawns;
			linkedClients.Join(NetworkLanes.ManagerOf(scene, networkManager), number, sceneHandle, 1, 1, NetworkSendSchedule.DefaultClientRedundancy, client =>
			{
				linkedClientsJoining--;
				// Its batch was stopped while it came in, or its character could not be made: the client leaves again.
				if (pendingSpawns != batch || !SpawnConnectedPlayer(networkManager, scene, origin, settings, number, run, client))
				{
					client.Leave();
				}
			});
			return true;
		}

		/// <summary>The scenes whose placed objects are kept from the clients already.</summary>
		private readonly HashSet<SceneHandle> scenesHiddenFromClients = new HashSet<SceneHandle>();

		private void HideSceneObjects(Scene scene)
		{
			if (!scenesHiddenFromClients.Add(scene.handle))
			{
				return;
			}
			var placed = new List<NetworkSystemObject>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (NetworkSystemObject networkSystemObject in root.GetComponentsInChildren<NetworkSystemObject>(true))
				{
					if (networkSystemObject.IsSceneObject)
					{
						placed.Add(networkSystemObject);
					}
				}
			}
			linkedClients.HideSceneObjects(placed);
		}

		/// <summary>True while the batch's clients are still coming in: its run starts once they are.</summary>
		private bool WaitForLinkedClients(PendingSimulatedSpawns batch)
		{
			if (!batch.Settings.Linked || linkedClientsJoining <= 0)
			{
				return false;
			}
			if (SteppedFrames.NowSeconds - batch.AllInAt < LinkedClientJoinSeconds)
			{
				return true;
			}
			Reply(batch.Admin, $"{linkedClientsJoining} simulated client(s) did not come in within {LinkedClientJoinSeconds:0} s; the run starts without them.");
			linkedClientsJoining = 0;
			return false;
		}

		/// <summary>Objects sent to clients whole so far: with nobody joining, those that came into somebody's range.</summary>
		private long LinkedSpawns()
		{
			long spawns = 0;
			if (linkedInterest != null)
			{
				foreach (CoreManager coreManager in linkedInterest)
				{
					spawns += System.Convert.ToInt64(coreManager.InterestManager.TotalSpawnsAdmitted);
				}
			}
			return spawns;
		}

		/// <summary>The report's words on the clients: whether they kept up, and what the numbers leave out.</summary>
		private string DescribeLinkedClients(double seconds)
		{
			long late = linkedClients.LateRounds - linkedLateAtStart;
			long failures = linkedClients.Failures - linkedFailuresAtStart;
			return $"{linkedClients.Count} client(s) on {(linkedClients.TakesTurns ? SystemInfo.processorCount : LinkedClientThreads)} threads of this process" +
				(late > 0 ? $", which fell a tick behind {late} time(s): the machine, not the server, was full" : ", all on time") +
				(failures > 0 ? $", with {failures} failure(s) (see the log)" : string.Empty) +
				$". {(LinkedSpawns() - linkedSpawnsAtStart) / seconds:0} object(s) a second came into some player's range and were sent whole." +
				" QUIC's own sending, receiving and encryption are not in it.";
		}
	}
}
