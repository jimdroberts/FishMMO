using System;
using System.Collections;
using System.Collections.Generic;
using FishMMO.Logging;
using FishNet.Managing.Scened;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace FishMMO.Bot
{
	/// <summary>
	/// The bot's scene processor in <see cref="BotWorldMode.Empty"/>: every world scene the server tells it to load is
	/// created empty under the same name, with the same local physics mode, and given a <see cref="BotGround"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is where the bot saves its memory. A world scene is terrain, structures and colliders, hundreds of megabytes
	/// even stripped; the bot needs none of it to send what a player sends. The server cannot tell: it is told the scene
	/// loaded, the character spawns into it, and inputs arrive as from any player.
	/// </para>
	/// <para>
	/// What the bot loses, all client-side: its own prediction walks on a flat plane rather than the terrain, so it
	/// mispredicts on slopes and the server's reconciles correct it (as they would a laggy player); scene objects the
	/// server spawns by scene ID (doors, switches) have nothing to bind to on this client and are skipped with a FishNet
	/// warning; and casts aim through empty space. Use <see cref="BotWorldMode.Full"/> when those matter.
	/// </para>
	/// </remarks>
	public sealed class BotSceneProcessor : SceneProcessorBase
	{
		private readonly List<Scene> loadedScenes = new List<Scene>(4);
		private Scene lastLoadedScene;
		private AsyncOperation currentUnload;

		/// <inheritdoc/>
		public override void LoadStart(LoadQueueData queueData)
		{
			base.LoadStart(queueData);
			lastLoadedScene = default;
			currentUnload = null;
		}

		/// <inheritdoc/>
		public override void LoadEnd(LoadQueueData queueData)
		{
			base.LoadEnd(queueData);
			lastLoadedScene = default;
		}

		/// <inheritdoc/>
		public override void BeginLoadAsync(string sceneName, LoadSceneParameters parameters)
		{
			currentUnload = null;
			Scene scene = default;
			try
			{
				scene = UnitySceneManager.CreateScene(sceneName, new CreateSceneParameters(parameters.localPhysicsMode));
			}
			catch (Exception ex)
			{
				// A scene of that name still loaded (a transfer racing its unload): use it rather than fail the load.
				scene = UnitySceneManager.GetSceneByName(sceneName);
				Log.Warning("BotSceneProcessor", $"Could not create '{sceneName}' ({ex.Message}); {(scene.IsValid() ? "reusing the loaded one" : "the load will fail")}.");
			}
			lastLoadedScene = scene;
			if (scene.IsValid())
			{
				BotGround.Create(scene);
			}
		}

		/// <inheritdoc/>
		public override void BeginUnloadAsync(Scene scene)
		{
			loadedScenes.Remove(scene);
			currentUnload = scene.IsValid() && scene.isLoaded ? UnitySceneManager.UnloadSceneAsync(scene) : null;
		}

		/// <inheritdoc/>
		public override bool IsPercentComplete() => currentUnload == null || currentUnload.isDone;

		/// <inheritdoc/>
		public override float GetPercentComplete() => currentUnload == null ? 1f : currentUnload.progress;

		/// <inheritdoc/>
		public override Scene GetLastLoadedScene() => lastLoadedScene;

		/// <inheritdoc/>
		public override void AddLoadedScene(Scene scene)
		{
			base.AddLoadedScene(scene);
			if (!loadedScenes.Contains(scene))
			{
				loadedScenes.Add(scene);
			}
		}

		/// <inheritdoc/>
		public override List<Scene> GetLoadedScenes() => loadedScenes;

		/// <inheritdoc/>
		public override void ActivateLoadedScenes()
		{
			// Created scenes are active from the start.
		}

		/// <inheritdoc/>
		public override IEnumerator AsyncsIsDone()
		{
			// Created synchronously: nothing to wait for.
			yield break;
		}
	}

	/// <summary>
	/// A flat ground under the bot's character in an empty world scene: a wide, thin box on the Ground layer that the
	/// character's motor stands on, moved under the character whenever the server's corrections put it well above or
	/// below the plane, or far from its centre.
	/// </summary>
	public sealed class BotGround : MonoBehaviour
	{
		/// <summary>The character to stay under (one bot per process). Set by the driver when the character arrives.</summary>
		public static Transform Target;

		private const float HalfWidth = 200f;
		private const float HalfHeight = 1f;
		/// <summary>A character this far below the surface is re-anchored (fell off a ledge on the server).</summary>
		private const float BelowMetres = 0.5f;
		/// <summary>A character this far above it is re-anchored (climbed, or spawned high); a jump stays under it.</summary>
		private const float AboveMetres = 3f;
		/// <summary>Distance from the centre at which the plane is re-centred, well inside its half width.</summary>
		private const float RecentreMetres = 100f;

		/// <summary>Makes a ground in <paramref name="scene"/>.</summary>
		public static BotGround Create(Scene scene)
		{
			var root = new GameObject("Bot Ground");
			int ground = LayerMask.NameToLayer("Ground");
			root.layer = ground >= 0 ? ground : 0;
			BoxCollider box = root.AddComponent<BoxCollider>();
			box.size = new Vector3(HalfWidth * 2f, HalfHeight * 2f, HalfWidth * 2f);
			UnitySceneManager.MoveGameObjectToScene(root, scene);
			return root.AddComponent<BotGround>();
		}

		private void LateUpdate()
		{
			Transform target = Target;
			if (target == null || target.gameObject.scene != gameObject.scene)
			{
				return;
			}
			Vector3 at = target.position;
			Vector3 centre = transform.position;
			float top = centre.y + HalfHeight;
			float dx = at.x - centre.x;
			float dz = at.z - centre.z;
			if (at.y < top - BelowMetres || at.y > top + AboveMetres || dx * dx + dz * dz > RecentreMetres * RecentreMetres)
			{
				transform.position = new Vector3(at.x, at.y - HalfHeight - 0.02f, at.z);
			}
		}
	}
}
