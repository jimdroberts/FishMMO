using System;
using System.Collections.Generic;
using System.IO;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Scened;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// A simulate run requested without a player: the operator (or the bot fleet tool) writes the /admin simulate
	/// arguments into <see cref="SimulationRequestFileName"/> beside the server executable, and the scene server runs them
	/// in the hosted scene with the most players (or, with <c>scene:Name</c>, in a copy of that scene it opens), the report going
	/// to the log. The word <c>heap</c> asks for a heap report instead.
	/// </summary>
	/// <remarks>
	/// Lets a load test with bot clients measure itself with nobody logged in. Only someone who can write into the
	/// server's folder can start one, so no account (bot or otherwise) is given admin rights for it.
	/// </remarks>
	public partial class StaffSystem
	{
		/// <summary>The request file's name, in the folder that holds the server executable.</summary>
		public const string SimulationRequestFileName = "simulate.request";

		/// <summary>Seconds between looks for a request file.</summary>
		private const float SimulationRequestPollSeconds = 2f;

		private float simulationRequestCountdown;

		/// <summary>
		/// The request file's full path: beside the executable (the parent of the player's data folder), named for this process when
		/// several run from one folder (<see cref="FishMMO.Server.Core.ServerInstance"/>).
		/// </summary>
		internal static string SimulationRequestPath()
		{
			string folder = Path.GetDirectoryName(Application.dataPath);
			return Path.Combine(string.IsNullOrEmpty(folder) ? Directory.GetCurrentDirectory() : folder, FishMMO.Server.Core.ServerInstance.FileName(SimulationRequestFileName));
		}

		/// <summary>
		/// Reads a request file's arguments and deletes it, so a request runs once. False when there is none, or it could
		/// not be read (then it is left for the next look, unless it could be read but not deleted).
		/// </summary>
		internal static bool TryTakeSimulationRequest(string path, out string arguments)
		{
			arguments = null;
			if (!File.Exists(path))
			{
				return false;
			}
			try
			{
				arguments = File.ReadAllText(path).Trim();
				File.Delete(path);
				return true;
			}
			catch (Exception ex)
			{
				Log.Warning("StaffSystem", $"Could not take the simulation request '{path}': {ex.Message}");
				return false;
			}
		}

		/// <summary>Looks for a request file every <see cref="SimulationRequestPollSeconds"/> and starts what it asks.</summary>
		private void PollSimulationRequest(float deltaTime)
		{
			simulationRequestCountdown -= deltaTime;
			if (simulationRequestCountdown > 0f)
			{
				return;
			}
			simulationRequestCountdown = SimulationRequestPollSeconds;

			if (!TryTakeSimulationRequest(SimulationRequestPath(), out string arguments))
			{
				return;
			}
			if (string.Equals(arguments, HeapReportRequest, StringComparison.OrdinalIgnoreCase))
			{
				StartHeapReport();
				return;
			}
			if (TryTakeSceneWord(ref arguments, out string anchorScene))
			{
				OpenAnchorCopy(anchorScene, arguments);
				return;
			}
			if (!TryGetBusiestScene(out Scene scene, out Vector3 origin, out int players))
			{
				Log.Warning("SceneServerSystem", $"Simulation request '{arguments}' dropped: no hosted scene has a player in it.");
				return;
			}
			_ = Log.Info("SceneServerSystem", $"Simulation requested by file: '{arguments}' in '{scene.name}' ({players} player(s) there).");
			StartSimulation(null, arguments, scene, origin, "the request file");
		}

		/// <summary>The request word that names the scene to run in: <c>scene:Name</c>, an underscore standing for a space.</summary>
		public const string SceneWord = "scene:";

		/// <summary>
		/// Takes the <see cref="SceneWord"/> out of <paramref name="arguments"/>; false (arguments unchanged) when there is none.
		/// </summary>
		/// <remarks>
		/// A request that names its scene does not need a player in this process: it opens its own copy of the scene and runs
		/// there (<see cref="OpenAnchorCopy"/>). That is how a second scene server started from the same folder, hosting nobody,
		/// is measured.
		/// </remarks>
		internal static bool TryTakeSceneWord(ref string arguments, out string sceneName)
		{
			sceneName = null;
			if (string.IsNullOrEmpty(arguments))
			{
				return false;
			}
			string[] words = arguments.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
			List<string> kept = new List<string>(words.Length);
			foreach (string word in words)
			{
				if (sceneName == null && word.StartsWith(SceneWord, StringComparison.Ordinal) && word.Length > SceneWord.Length)
				{
					sceneName = word.Substring(SceneWord.Length).Replace('_', ' ');
					continue;
				}
				kept.Add(word);
			}
			if (sceneName == null)
			{
				return false;
			}
			arguments = string.Join(" ", kept);
			return true;
		}

		/// <summary>Marks the copy a request opened to run in (second load parameter beside the harness copy's own mark).</summary>
		internal static readonly object AnchorSceneCopy = new object();

		/// <summary>The arguments waiting for the copy <see cref="OpenAnchorCopy"/> asked for.</summary>
		private string anchorArguments;

		/// <summary>
		/// Opens a copy of <paramref name="sceneName"/> as the harness opens its copies, and starts the run in it once it is in
		/// (<see cref="Harness_OnLoadEnd"/>). The copy is the harness's, closed with its others when the run ends.
		/// </summary>
		private void OpenAnchorCopy(string sceneName, string arguments)
		{
			NetworkManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			if (networkManager == null || string.IsNullOrWhiteSpace(sceneName))
			{
				Log.Warning("SceneServerSystem", $"Simulation request '{arguments}' dropped: no network manager or no scene name.");
				return;
			}
			if (anchorArguments != null)
			{
				Log.Warning("SceneServerSystem", $"Simulation request '{arguments}' dropped: a copy for the last one is still loading.");
				return;
			}
			anchorArguments = arguments;
			if (!harnessCopyHandler)
			{
				networkManager.SceneManager.OnLoadEnd += Harness_OnLoadEnd;
				harnessCopyHandler = true;
			}
			_ = Log.Info("SceneServerSystem", $"Simulation requested by file: '{arguments}' in a copy of '{sceneName}' opened for it.");
			networkManager.SceneManager.LoadConnectionScenes(new SceneLoadData(new SceneLookupData(sceneName))
			{
				ReplaceScenes = ReplaceOption.None,
				Options = new LoadOptions
				{
					AllowStacking = true,
					AutomaticallyUnload = false,
					LocalPhysics = LocalPhysicsMode.Physics3D,
				},
				Params = new LoadParams { ServerParams = new object[] { SceneServerSystem.HarnessSceneCopy, AnchorSceneCopy } },
			});
		}

		/// <summary>The copy <see cref="OpenAnchorCopy"/> asked for is in: wired as a harness copy, then the run starts in it.</summary>
		private void OpenAnchoredRun(Scene copy)
		{
			string arguments = anchorArguments;
			anchorArguments = null;
			harnessCopies.Add(copy);
			void Start() => StartSimulation(null, arguments, copy, Vector3.zero, "the request file");
			if (sceneServer != null)
			{
				sceneServer.AdoptHarnessCopy(copy, Start);
			}
			else
			{
				Start();
			}
		}

		/// <summary>
		/// The loaded scene holding the most player characters, and where one of them stands (the spawn origin for a run
		/// that spawns simulated players). False when no scene has a player.
		/// </summary>
		private bool TryGetBusiestScene(out Scene scene, out Vector3 origin, out int players)
		{
			scene = default;
			origin = default;
			players = 0;
			if (!TryGetOnlineCharacterMapping(out ICharacterMappingData<NetworkConnection> mapping))
			{
				return false;
			}
			var counts = new Dictionary<SceneHandle, int>();
			IPlayerCharacter best = null;
			int bestCount = 0;
			foreach (IPlayerCharacter character in mapping.CharactersByID.Values)
			{
				if (character == null || character.GameObject == null)
				{
					continue;
				}
				SceneHandle handle = character.GameObject.scene.handle;
				counts.TryGetValue(handle, out int count);
				counts[handle] = ++count;
				if (count > bestCount)
				{
					bestCount = count;
					best = character;
				}
			}
			if (best == null)
			{
				return false;
			}
			scene = best.GameObject.scene;
			origin = best.Transform.position;
			players = bestCount;
			return true;
		}
	}
}
