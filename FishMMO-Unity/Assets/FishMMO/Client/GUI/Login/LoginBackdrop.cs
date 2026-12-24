using System.Collections;
using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Client
{
	/// <summary>
	/// The login screen's world: a small generated scene loaded beside the login UI (and unloaded with it on entering
	/// the game). Behind the login form the camera circles in its sky like a soaring bird; signing in sends it down into the
	/// town to the characters (<see cref="Cinematic"/>). Makes its scene the active one so the sky, weather and lighting
	/// follow this world rather than whatever world was left.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The camera belongs to the boot scene and is handed back on Quit To Login with no follow target, after which nothing
	/// moves it; this has it circling each time the backdrop comes up (<see cref="ApplyView"/>).
	/// </para>
	/// <para>
	/// The character select screen lives in another scene and cannot hold a reference into this one, so it finds the
	/// fly-in through <see cref="Current"/>.
	/// </para>
	/// <para>
	/// <b>The rehearsal.</b> The first time a thing is drawn its pipeline is built and its meshes and textures go to the
	/// GPU, and on the web the picture stops while the browser does it. Character select drew half a dozen for the first
	/// time at once (the character's skinned surface, the fires' flames and embers, the trodden ground, the near rocks) and
	/// froze as the player signed in. So while the loading screen still covers this world, the camera is taken round its
	/// circle, along the flight down and stood in front of a character and the bird, everything there is drawn once, and the camera goes back
	/// (<see cref="Rehearse"/>).
	/// </para>
	/// </remarks>
	public sealed class LoginBackdrop : MonoBehaviour
	{
		/// <summary>The backdrop on screen, or null.</summary>
		public static LoginBackdrop Current { get; private set; }

		[Tooltip("The camera's circle over the login screen, and its flight down to the characters.")]
		public CinematicCamera Cinematic;

		/// <summary>The rehearsal's name on the loading screen.</summary>
		private const string RehearsalWork = "character select";

		/// <summary>Views taken round the circle and along the flight down, and frames drawn at each.</summary>
		private const int RehearsalCircleViews = 8, RehearsalFlightViews = 16, RehearsalFramesEach = 2;

		/// <summary>Frames drawn in front of the character: what is near it (grass, props) comes in over a few.</summary>
		private const int RehearsalFramesAtEnd = 30;

		/// <summary>
		/// The longest the rehearsal waits for the loading screen and the races, and again for the character's model,
		/// seconds. Counted from when nothing is arriving any more (<see cref="Arriving"/>): on the web this world's own
		/// content can take longer than this to come in, and a wait counted from the start gave up before it had.
		/// </summary>
		private const float RehearsalPatience = 15f;

		/// <summary>The quality level rehearsed, or -1: what has been drawn stays ready for the run, but each level draws differently.</summary>
		private static int rehearsedQuality = -1;

		private bool rehearsing;
		/// <summary>Whether the rehearsal has the camera.</summary>
		private bool viewing;
		private float rehearsalProgress;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Current = null;
			rehearsedQuality = -1;
		}

		private void OnEnable()
		{
			Current = this;
			SceneManager.sceneLoaded += OnSceneLoaded;
			ApplyView();
			if (rehearsedQuality != QualitySettings.GetQualityLevel() && Cinematic != null &&
				SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
			{
				// Announced now, before the loading screen can find nothing left to wait for.
				rehearsing = true;
				rehearsalProgress = 0f;
				SceneContentLoads.AddWork(RehearsalWork, () => rehearsing, () => rehearsalProgress);
				StartCoroutine(Rehearse());
			}
		}

		/// <summary>
		/// Draws the fly-in and the character select view, with a character standing there, behind the loading screen. Gives
		/// up, leaving the login view as it was, if the loading screen is not up or goes down.
		/// </summary>
		private IEnumerator Rehearse()
		{
			float giveUpAt = Time.realtimeSinceStartup + RehearsalPatience;
			CharacterSelectPreview stand = null;
			CharacterDetails standIn = null;
			while (Time.realtimeSinceStartup < giveUpAt)
			{
				if (Arriving)
				{
					giveUpAt = Time.realtimeSinceStartup + RehearsalPatience;
				}
				stand = CharacterSelectPreview.Current;
				standIn = standIn ?? StandIn();
				if (SceneContentLoads.Covered && SceneContentLoads.Pending == 0 && stand != null && standIn != null)
				{
					break;
				}
				yield return null;
			}
			Camera camera = Camera.main;
			if (SceneContentLoads.Covered && stand != null && standIn != null && camera != null && stand.Count == 0)
			{
				stand.ShowStandIn(standIn);
				giveUpAt = Time.realtimeSinceStartup + RehearsalPatience;
				while (stand.HasStandIn && !stand.Settled && Time.realtimeSinceStartup < giveUpAt)
				{
					yield return null;
				}
				viewing = true;
				int total = (RehearsalCircleViews + RehearsalFlightViews) * RehearsalFramesEach + RehearsalFramesAtEnd;
				for (int frame = 0; frame < total && SceneContentLoads.Covered && stand.HasStandIn; frame++)
				{
					int view = frame / RehearsalFramesEach;
					Vector3 position;
					Quaternion rotation;
					if (view < RehearsalCircleViews)
					{
						Cinematic.GetSoaringView(view / (float)RehearsalCircleViews, out position, out rotation);
						camera.transform.SetPositionAndRotation(position, rotation);
					}
					else if (Cinematic.TryGetView((view - RehearsalCircleViews) / (float)(RehearsalFlightViews - 1), out position, out rotation))
					{
						camera.transform.SetPositionAndRotation(position, rotation);
					}
					Cinematic.RehearseBird(view >= RehearsalCircleViews + RehearsalFlightViews - 1);
					rehearsalProgress = frame / (float)total;
					yield return null;
				}
				viewing = false;
				Cinematic.RehearseBird(false);
				stand.ClearStandIn();
				ApplyView();
				rehearsedQuality = QualitySettings.GetQualityLevel();
			}
			else
			{
				Debug.Log($"[Login backdrop] Character select was not drawn ahead: covered {SceneContentLoads.Covered}, place {stand != null}, character {standIn != null}, camera {camera != null}.");
			}
			rehearsing = false;
			SceneContentLoads.RemoveWork(RehearsalWork);
		}

		/// <summary>
		/// Whether what the rehearsal needs may still be on its way: the load queue is running, or the loading screen is
		/// holding for this world's own content. The loading screen's deadline ends the second.
		/// </summary>
		public static bool Arriving => AddressableLoadProcessor.IsLoading ||
			(SceneContentLoads.Covered && SceneContentLoads.Pending > 0);

		/// <summary>A character of the first race players can be, or null until the races have loaded.</summary>
		private static CharacterDetails StandIn()
		{
			Dictionary<int, RaceTemplate> races = RaceTemplate.GetCache<RaceTemplate>();
			if (races == null)
			{
				return null;
			}
			foreach (KeyValuePair<int, RaceTemplate> pair in races)
			{
				if (pair.Value != null && pair.Value.Playable && pair.Value.Prefab != null)
				{
					// Dressed as a new character is, so what equipment is drawn with is rehearsed too.
					var worn = new List<EquippedItemEntry>();
					if (pair.Value.StartingEquipment != null)
					{
						foreach (EquippableItemTemplate item in pair.Value.StartingEquipment)
						{
							if (item != null)
							{
								worn.Add(new EquippedItemEntry { Slot = item.Slot, TemplateID = item.ID });
							}
						}
					}
					return new CharacterDetails { CharacterName = "Stand-in", RaceTemplateID = pair.Key, EquippedItems = worn };
				}
			}
			return null;
		}

		private void Start()
		{
			// A scene still loading reports itself not loaded while its objects wake, so it is made active from here (and
			// again when another scene of the boot finishes loading and takes the active slot with ActivateOnLoad).
			MakeSceneActive();
			// Again once every scene of the boot has woken: the camera may have arrived after this did.
			ApplyView();
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			viewing = false;
			// Its coroutine stops with this object.
			if (rehearsing)
			{
				rehearsing = false;
				SceneContentLoads.RemoveWork(RehearsalWork);
			}
			if (Current == this)
			{
				Current = null;
			}
		}

		private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			// The login UI loads beside this world and is set active when it finishes; the sky, weather and lighting
			// follow the active scene, so this world takes it back. Never from a world scene: entering the game loads
			// one, which must keep the active slot while this backdrop is being unloaded.
			MakeSceneActive();
			if (scene == gameObject.scene)
			{
				ApplyView();
			}
			ReleaseCollisionIfLeaving();
		}

		/// <summary>
		/// Once a game world loads beside this one (entering the game), this world's colliders are switched off.
		/// </summary>
		/// <remarks>
		/// A client loads world scenes without a local physics scene, so every loaded scene's colliders share the default
		/// one, which is the one the player's motor queries. The backdrop is unloaded asynchronously on entering the game;
		/// until that finishes, its terrain colliders would be solid ground the server's copy of the world does not have,
		/// under a character the server places elsewhere, and any overlap would be predicted against them and corrected.
		/// Nothing here needs them once the login screen is gone.
		/// </remarks>
		private void ReleaseCollisionIfLeaving()
		{
			Scene own = gameObject.scene;
			if (collisionReleased || !own.IsValid() || !own.isLoaded || !AnotherWorldLoaded(own))
			{
				return;
			}
			collisionReleased = true;
			foreach (GameObject root in own.GetRootGameObjects())
			{
				foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
				{
					collider.enabled = false;
				}
			}
		}

		private bool collisionReleased;

		/// <summary>Has the camera circling in the sky; already circling, it carries on.</summary>
		public void ApplyView()
		{
			if (Cinematic != null)
			{
				Cinematic.StartSoaring();
				Soar(0f);
			}
		}

		private void LateUpdate() => Soar(Time.deltaTime);

		/// <summary>Moves the camera on round its circle, while it circles and nothing else has it.</summary>
		private void Soar(float deltaTime)
		{
			Camera camera = Camera.main;
			if (camera != null && !viewing && Cinematic != null && Cinematic.Soaring && !AnotherWorldLoaded(gameObject.scene))
			{
				Cinematic.Soar(camera.transform, deltaTime);
			}
		}

		private void MakeSceneActive()
		{
			Scene scene = gameObject.scene;
			if (!scene.IsValid() || !scene.isLoaded || SceneManager.GetActiveScene() == scene || AnotherWorldLoaded(scene))
			{
				return;
			}
			SceneManager.SetActiveScene(scene);
		}

		/// <summary>Whether a game world is loaded beside this one (entering the game): that world keeps the active slot.</summary>
		private static bool AnotherWorldLoaded(Scene own)
		{
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				Scene other = SceneManager.GetSceneAt(i);
				if (other != own && other.isLoaded && FishMMO.Shared.WorldSceneSettings.TryGetForScene(other, out _))
				{
					return true;
				}
			}
			return false;
		}
	}
}
