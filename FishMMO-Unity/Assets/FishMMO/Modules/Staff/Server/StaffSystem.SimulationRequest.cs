using System;
using System.Collections.Generic;
using System.IO;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Connection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// A simulate run requested without a player: the operator (or the bot fleet tool) writes the /admin simulate
	/// arguments into <see cref="SimulationRequestFileName"/> beside the server executable, and the scene server runs them
	/// in the hosted scene with the most players, the report going to the log. The word <c>heap</c> asks for a heap report instead.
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

		/// <summary>The request file's full path: beside the executable (the parent of the player's data folder).</summary>
		internal static string SimulationRequestPath()
		{
			string folder = Path.GetDirectoryName(Application.dataPath);
			return Path.Combine(string.IsNullOrEmpty(folder) ? Directory.GetCurrentDirectory() : folder, SimulationRequestFileName);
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
			if (!TryGetBusiestScene(out Scene scene, out Vector3 origin, out int players))
			{
				Log.Warning("SceneServerSystem", $"Simulation request '{arguments}' dropped: no hosted scene has a player in it.");
				return;
			}
			_ = Log.Info("SceneServerSystem", $"Simulation requested by file: '{arguments}' in '{scene.name}' ({players} player(s) there).");
			StartSimulation(null, arguments, scene, origin, "the request file");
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
