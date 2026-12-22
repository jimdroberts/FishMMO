using System.Threading.Tasks;
using FishMMO.Logging;
using KinematicCharacterController;
using FishMMO.Shared;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Scenes;
using Nucleus.Managers.Bundles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace FishMMO.Bot
{
	/// <summary>
	/// The bot's scene loader in <see cref="BotWorldMode.Empty"/>: every world scene the server tells it to load is loaded as
	/// <c>BotEmptyWorld</c>, a scene with nothing in it (an Addressable in the Scene_Client group), and given a
	/// <see cref="BotGround"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is where the bot saves its memory. A world scene is terrain, structures and colliders, hundreds of megabytes
	/// even stripped; the bot needs none of it to send what a player sends. The server cannot tell: it is told the scene
	/// loaded, the character spawns into it, and inputs arrive as from any player.
	/// </para>
	/// <para>
	/// The loading is <see cref="UnitySceneLoader"/>'s, as for a world scene: the bot's character and the NPCs near it are
	/// placed in the scene that loads, and the server hears the load finished. Only the entry changes
	/// (<see cref="TryGetSceneEntry"/>): any scene the manifest knows resolves to the empty scene. It is a real scene asset
	/// rather than one created at run time because the loader places objects only in scenes it loaded itself.
	/// </para>
	/// <para>
	/// What the bot loses, all client-side: its own prediction walks on a flat plane rather than the terrain, so it
	/// mispredicts on slopes and the server's reconciles correct it (as they would a laggy player); scene objects the server
	/// spawns from the world scene (doors, switches) have nothing to bind to on this client and are skipped; casts aim through
	/// empty space; and every world scene it holds is named <c>BotEmptyWorld</c>, so client code that looks a scene up by its
	/// Unity name (scene module panels, the boundary boxes) finds nothing. Use <see cref="BotWorldMode.Full"/> when those
	/// matter.
	/// </para>
	/// </remarks>
	public sealed class BotSceneProcessor : UnitySceneLoader
	{
		/// <summary>The empty scene's asset path: what the loader matches the loaded scene against (the group names it by Full Path).</summary>
		internal const string EmptyWorldScenePath = "Assets/FishMMO/Client/Bot/BotEmptyWorld.unity";

		/// <summary>The empty scene's asset GUID, the key it is loaded from Addressables by.</summary>
		internal const string EmptyWorldSceneGuid = "8bae355298234325bb0d0d7d5e3ab890";

		/// <summary>
		/// Adds the loader to the Nucleus manager object, when it is not there already, and makes it the CoreManager's loader
		/// in place of the client's <see cref="AddressableSceneProcessor"/>. Call before the bot signs in.
		/// </summary>
		/// <param name="unityCoreManager">The client's Nucleus manager.</param>
		/// <returns>The loader, or null when the manager has no CoreManager.</returns>
		public static BotSceneProcessor Install(UnityCoreManager unityCoreManager)
		{
			if (unityCoreManager == null || unityCoreManager.CoreManager == null)
			{
				return null;
			}
			if (!unityCoreManager.TryGetComponent(out BotSceneProcessor processor))
			{
				processor = unityCoreManager.gameObject.AddComponent<BotSceneProcessor>();
			}
			// One physics world, as the client's own loader has: the bot's character and its ground share it.
			processor.LocalPhysicsEnabled = false;
			processor.Initialize(unityCoreManager.CoreManager);
			return processor;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// The scene must be one the manifest <see cref="NetworkContent"/> loaded from Addressables knows, as for the client's
		/// own loader; what loads is the empty scene, from Addressables by its GUID, needing no content bundle.
		/// </remarks>
		protected override bool TryGetSceneEntry(ushort sceneId, out NetworkSceneManifest.SceneEntry sceneEntry)
		{
			if (NetworkContent.SceneManifest == null || !NetworkContent.TryGetSceneEntry(sceneId, out NetworkSceneManifest.SceneEntry worldEntry))
			{
				Log.Error("BotSceneProcessor", $"Scene [{sceneId}] is not in the scene manifest (or the manifest is not loaded); nothing is loaded for it.");
				sceneEntry = default;
				return false;
			}
			sceneEntry = new NetworkSceneManifest.SceneEntry
			{
				SceneId = worldEntry.SceneId,
				SceneGuid = EmptyWorldSceneGuid,
				ScenePath = EmptyWorldScenePath,
				RequiredBundleId = BundleManager.BaseBuildBundleId,
				DeliveryMode = SceneDeliveryMode.Addressables,
			};
			return true;
		}

		/// <inheritdoc/>
		/// <remarks>Once the empty scene is in and matched to its instance, it gets the ground the character stands on.</remarks>
		protected override async Task<bool> TryLoadSceneCoreAsync(uint sceneHandle, ushort sceneId)
		{
			bool isLoaded = await base.TryLoadSceneCoreAsync(sceneHandle, sceneId);
			if (isLoaded && NetworkScenes.TryGetScene(sceneHandle, out Scene scene) && !BotGround.IsIn(scene))
			{
				BotGround.Create(scene);
			}
			return isLoaded;
		}
	}

	/// <summary>
	/// A flat ground under the bot's character in an empty world scene: a wide, thin box on the Ground layer that the
	/// character's motor stands on. Each reconcile lays it on the server's ground (<see cref="KCCPlayer.OwnerReconciling"/>):
	/// tilted to the server's ground normal, through where the server stands, raised or lowered by how far the bot's own
	/// prediction for that tick missed. A bot standing still then predicts what the server has and is not corrected, as a
	/// player on the real terrain would not be; a moving bot is corrected only where the ground bends.
	/// </summary>
	/// <remarks>
	/// Without it the plane sat a fixed distance under the character and moved only once the character was half a metre off
	/// it, so every bot, idle or not, was corrected on most ticks: the corrections, and the traffic they cost, were the
	/// stand-in ground's, not the game's.
	/// </remarks>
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
			BotGround made = root.AddComponent<BotGround>();
			current = made;
			if (!subscribed)
			{
				subscribed = true;
				KCCPlayer.OwnerReconciling += OnOwnerReconciling;
			}
			return made;
		}

		/// <summary>The ground of the scene loaded last (one bot per process).</summary>
		private static BotGround current;
		private static bool subscribed;

		/// <summary>How far the plane's top sits from where the server stands, along the server's ground normal, m.</summary>
		private float lift;
		/// <summary>True once a reconcile has laid the plane on the server's ground.</summary>
		private bool aligned;

		/// <summary>The most the learnt <see cref="lift"/> may move from the server's footing, m.</summary>
		private const float MaximumLift = 0.25f;

		/// <summary>Lays the plane on the server's ground as a reconcile lands, before the replay steps on it.</summary>
		private static void OnOwnerReconciling(KinematicCharacterMotorState state, bool hasPredicted, Vector3 predicted)
		{
			BotGround ground = current;
			if (ground == null || !state.GroundingStatus.FoundAnyGround)
			{
				return;
			}
			Vector3 normal = state.GroundingStatus.GroundNormal;
			if (normal.sqrMagnitude < 0.5f)
			{
				return;
			}
			normal.Normalize();
			if (hasPredicted && ground.aligned)
			{
				// The bot settled this far from where the server stands: move the plane by the miss, so it lands on the server's height.
				float miss = Vector3.Dot(state.Position - predicted, normal);
				ground.lift = Mathf.Clamp(ground.lift + miss, -MaximumLift, MaximumLift);
			}
			ground.aligned = true;
			Vector3 top = state.Position + normal * ground.lift;
			ground.transform.SetPositionAndRotation(top - normal * HalfHeight, Quaternion.FromToRotation(Vector3.up, normal));
		}

		private void OnDestroy()
		{
			if (current == this)
			{
				current = null;
			}
		}

		/// <summary>Whether <paramref name="scene"/> already has a ground (an instance the loader was asked for again).</summary>
		public static bool IsIn(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return false;
			}
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.TryGetComponent(out BotGround _))
				{
					return true;
				}
			}
			return false;
		}

		private void LateUpdate()
		{
			Transform target = Target;
			if (target == null || target.gameObject.scene != gameObject.scene)
			{
				return;
			}
			Vector3 at = target.position;
			Vector3 normal = transform.up;
			Vector3 fromTop = at - (transform.position + normal * HalfHeight);
			float above = Vector3.Dot(fromTop, normal);
			Vector3 along = fromTop - normal * above;
			if (above < -BelowMetres || above > AboveMetres)
			{
				// Well off the plane (fell, climbed, spawned high): flat under the character again until the next reconcile lays it.
				aligned = false;
				lift = 0f;
				transform.SetPositionAndRotation(new Vector3(at.x, at.y - HalfHeight - 0.02f, at.z), Quaternion.identity);
			}
			else if (along.sqrMagnitude > RecentreMetres * RecentreMetres)
			{
				// Far from the centre: slide the plane within itself, keeping its height and tilt under the character.
				transform.position += along;
			}
		}
	}
}
