using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Core;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;
using Unity.Profiling;

namespace FishMMO.Client
{
	/// <summary>
	/// The land's background life, client only and purely visual: flocks wheeling over fields and coasts and settling
	/// in the trees, songbirds and crows on the crowns and the ground, ducks on the ponds, buzzards and vultures
	/// circling in thermals, bats at dusk, and rats, mice, squirrels, rabbits, lizards, shore crabs and frogs about
	/// the player's feet — each where and when its kind would be.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The same life for everyone, with nothing on the wire.</b> Like the sea's (<see cref="SeaLifeSystem"/>):
	/// where each group lives is decided per cell of a grid from the scene's name, the cell, the kind, the ground, the
	/// biome and the painted climate (<see cref="AmbientLifeMotion.TryPlace"/>); what it is doing is a function of the
	/// shared world clock (<see cref="WorldMotion.Seconds"/>, never faster than real time). Every player sees the same
	/// flock land in the same field. Only a fright is local: who startles a bird depends on who walks up to it.
	/// </para>
	/// <para>
	/// <b>Who is about follows the moment.</b> The light, the temperature, rain, snow, wind, storms and the season
	/// (<see cref="AmbientGating.Activity"/>) decide what share of each kind is out; each group has a fixed rank, so
	/// the same bats come out first for everyone at dusk. Under water, nothing.
	/// </para>
	/// <para>
	/// <b>Drawn, not spawned.</b> No GameObjects: one procedural mesh and one material per kind
	/// (<see cref="AmbientCreatureMeshes"/>, FishMMO/Ambient Life), drawn from one instance buffer per camera
	/// (<see cref="LifeInstanceBuffers"/>) by one <c>Graphics.RenderMeshPrimitives</c> per kind, with no property block — the
	/// wing beats and strides done in the vertex shader. The nearest groups are drawn first up to a
	/// budget (<see cref="AmbientLifeSettings.MaxVisible"/>); each family has its own draw distance. Cells are placed
	/// a few a frame, the near families (birds alone, bats, critters) only within their short reach.
	/// </para>
	/// <para>
	/// <b>Dressed for their biome.</b> Each group wears one of the looks of the biome it is placed in (<see cref="AmbientLooks"/>,
	/// from <see cref="FloraPaletteMap"/>): the same twelve the grass and flowers there are drawn in, moved by the world's
	/// star and air, so a rabbit is sandy on the steppe and russet in the beech wood, and a frozen moon's beetles wear its
	/// own colours. One float4 an instance beside the tint; the shader swaps the mesh's colour roles for the look's.
	/// </para>
	/// <para>
	/// <b>And under the hill.</b> A cave's animals are placed from the cut's cave-life spots (<see cref="SceneCaveLife"/>, filed
	/// by the same cells) and kept to them (<see cref="AmbientCaveLife"/>), never from the terrain's height; their moment is the
	/// cave's (no day past the twilight, no weather, the year's mean air). From outside only a mouth's and the twilight's are
	/// evaluated: the deep cave is behind the rock until the camera is in it (<see cref="CaveVisibility"/>).
	/// </para>
	/// <para>
	/// <b>Hooked like the sea life</b>: a static system started after the first scene loads, driven by the render
	/// pipeline's callbacks; its settings on the Weather Render Profile ("Ambient life"), its shader referenced there
	/// so a client build includes it.
	/// </para>
	/// </remarks>
	public static class AmbientLifeSystem
	{
		/// <summary>How far past its rest-pose bounds an animal's draw bounds reach: wing beats, strides, a swarm's insects.</summary>
		private const float BoundsSlack = 1.5f;
		/// <summary>Cell tiers (near or far) decided a frame at most: placement samples the ground.</summary>
		private const int CellsPerFrame = 10;
		/// <summary>Metres within which an off-screen group is still evaluated, so it can be startled before it is seen.</summary>
		private const float OffscreenReach = 20f;
		/// <summary>Characters other than the player counted as threats, nearest first, within this many metres.</summary>
		private const float ThreatReach = 80f;

		private static readonly int InstancesId = Shader.PropertyToID("_LifeInstances");
		private static readonly int InstanceBaseId = Shader.PropertyToID("_LifeInstanceBase");
		private static readonly int ModeId = Shader.PropertyToID("_Mode");
		private static readonly int AmplitudeId = Shader.PropertyToID("_Amplitude");
		private static readonly int DihedralId = Shader.PropertyToID("_Dihedral");
		private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
		private static readonly int ShoulderId = Shader.PropertyToID("_Shoulder");
		private static readonly int MeanLevelId = Shader.PropertyToID("_FishWaterMeanLevel");
		private static readonly int SeasonId = Shader.PropertyToID("_FishSeason");
		private static readonly int SwarmStyleId = Shader.PropertyToID("_SwarmStyle");
		private static readonly int BugSizeId = Shader.PropertyToID("_BugSize");
		private static readonly int GlowColourId = Shader.PropertyToID("_GlowColour");
		private static readonly int LookMixId = Shader.PropertyToID("_LookMix");
		private static readonly int OwnBackId = Shader.PropertyToID("_OwnBack");
		private static readonly int OwnBellyId = Shader.PropertyToID("_OwnBelly");
		private static readonly int OwnAccentId = Shader.PropertyToID("_OwnAccent");
		private static readonly int EmitColourId = Shader.PropertyToID("_EmitColour");
		private static readonly int EmitPatternId = Shader.PropertyToID("_EmitPattern");

		/// <summary>The project's shader, for the editor when the profile does not reference it yet.</summary>
		public const string ShaderPath = "Assets/FishMMO/Modules/AmbientLife/Shaders/FishAmbientLife.shader";
		public const string ShaderName = "FishMMO/Ambient Life";

		private static bool hooked;
		private static int updatedFrame = -1;

		/// <summary>What the system is doing, for the log and the console. Logged when it changes.</summary>
		public static string Status { get; private set; } = "not started";

		/// <summary>The last frame's work, for probes: groups placed, groups chosen and moved, members worked out, drawn, spots remembered.</summary>
		public static string DescribeWork() => $"{lastGroups} groups placed, {candidates.Count} chosen, {lastMembers} members worked out, {drawnCount} drawn, {spotMemo.Count} animals' spots remembered";
		private static int lastGroups, lastMembers;
		private static string loggedReason;
		private static uint countedSeed;

		/// <summary>The kinds (code, not the profile: see <see cref="AmbientLifeSettings"/>).</summary>
		public static readonly AmbientCreatureKind[] Kinds = AmbientLifeCatalogue.Defaults();

		private static Mesh[] meshes = new Mesh[0];
		private static Material[] materials = new Material[0];
		private static Shader builtWith;
		private static readonly float[] activity = new float[Kinds.Length];

		// The placement: decided cells, for one scene and one perch index.
		private sealed class Cell
		{
			public readonly List<AmbientGroup> Groups = new List<AmbientGroup>();
			public AmbientMemberState[] States = Array.Empty<AmbientMemberState>();
			public List<Vector4> Perches;
			/// <summary>The same trees' trunks, index for index with <see cref="Perches"/>.</summary>
			public List<AmbientTrunk> Trunks;
			/// <summary>The cave-life spots in the cell (AmbientCaveLife), indexed from a cave group's <see cref="AmbientGroup.Cave"/> − 1; null for none.</summary>
			public List<SceneCaveLifeSpot> CaveSpots;
			public bool Near, Far;
			/// <summary>
			/// Per family (<see cref="AmbientFamily"/>): the box round its groups' middles and its largest group reach
			/// (<see cref="GroupSphere"/>), as of <see cref="BoundGroups"/> groups (groups are only ever added); bit f of
			/// <see cref="BoundFamilies"/> set where the family has any. What lets a frame pass over a family's groups in a
			/// cell when none can be within its draw distance, without testing each.
			/// </summary>
			public Vector3[] BoundMin, BoundMax;
			public float[] BoundReach;
			public int BoundFamilies;
			public int BoundGroups = -1;
		}

		/// <summary>One cave-life spot filed by cell: the scene it is in (its placement seed) and its index there.</summary>
		private struct CaveSpotRef
		{
			public uint SceneSeed;
			public int Index;
			public SceneCaveLifeSpot Spot;
		}
		private static readonly Dictionary<long, List<CaveSpotRef>> caveCells = new Dictionary<long, List<CaveSpotRef>>();
		private static int caveVersion = -1;
		private static float caveCellMetres;
		/// <summary>Whether the camera is inside a cave this frame (CaveVisibility): from outside, the deep cave's life is behind the hill.</summary>
		private static bool eyeInCave;
		private static readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
		private static uint placedSeed;
		private static float placedCellMetres;
		private static bool scenesChanged = true;
		private static readonly AmbientPerchIndex perches = new AmbientPerchIndex();
		private static readonly TerrainWorld world = new TerrainWorld();
		private static readonly List<AmbientGroup> scratchGroups = new List<AmbientGroup>();

		// This frame's drawing.
		private struct Candidate
		{
			public Cell Cell;
			public int Group;
			public float Distance;
			/// <summary>The share of its kind about where it is (the land's moment, or its cave's).</summary>
			public float About;
			/// <summary>The budget took it last frame (<see cref="drawnLastFrame"/>): it may run over the budget (<see cref="Admits"/>).</summary>
			public bool Held;
			/// <summary>Within <see cref="OffscreenReach"/> of the eye (let in without the view's box, so possibly all behind it).</summary>
			public bool Near;
		}

		/// <summary>
		/// Orders the candidates nearest first, in place and without garbage (a List.Sort with a comparer makes a delegate from it on
		/// every call): insertion sort for the short lists a frame usually has, heap sort beyond.
		/// </summary>
		private static void SortByDistance(List<Candidate> list)
		{
			int n = list.Count;
			if (n <= 24)
			{
				for (int i = 1; i < n; i++)
				{
					Candidate item = list[i];
					int j = i - 1;
					while (j >= 0 && list[j].Distance > item.Distance)
					{
						list[j + 1] = list[j];
						j--;
					}
					list[j + 1] = item;
				}
				return;
			}
			for (int start = n / 2 - 1; start >= 0; start--)
			{
				SiftDown(list, start, n);
			}
			for (int end = n - 1; end > 0; end--)
			{
				Candidate top = list[0];
				list[0] = list[end];
				list[end] = top;
				SiftDown(list, 0, end);
			}
		}

		private static void SiftDown(List<Candidate> list, int root, int count)
		{
			Candidate item = list[root];
			while (true)
			{
				int child = root * 2 + 1;
				if (child >= count)
				{
					break;
				}
				if (child + 1 < count && list[child + 1].Distance > list[child].Distance)
				{
					child++;
				}
				if (list[child].Distance <= item.Distance)
				{
					break;
				}
				list[root] = list[child];
				root = child;
			}
			list[root] = item;
		}
		private static readonly List<Candidate> candidates = new List<Candidate>();
		/// <summary>The groups the budget took last frame (their seeds), held a little nearer this frame (BudgetHoldShare).</summary>
		private static readonly HashSet<uint> drawnLastFrame = new HashSet<uint>();
		/// <summary>How much nearer a group the budget took last frame counts, as a share of its distance, against a newcomer.</summary>
		private const float BudgetHoldShare = 0.15f;
		/// <summary>And in metres more, so near groups (a few metres apart) hold their places too.</summary>
		private const float BudgetHoldMetres = 4f;

		/// <summary>
		/// What a group costs the budget: its members drawn inside the camera's view this frame (<paramref name="seen"/>). A swarm
		/// is one instance however many insects it holds, so it costs one when any of it is seen. Nothing seen costs nothing: a
		/// group behind the camera, or members past their distance, are drawn (or not) free of the budget.
		/// </summary>
		public static int BudgetCost(int seen, AmbientCreatureKind kind) =>
			seen <= 0 ? 0 : kind != null && kind.Behaviour == AmbientBehaviour.Swarm ? 1 : seen;

		/// <summary>Whether a sphere (an animal at <paramref name="at"/>, <paramref name="radius"/> round) is inside the planes.</summary>
		public static bool InView(Plane[] view, Vector3 at, float radius)
		{
			for (int i = 0; i < view.Length; i++)
			{
				if (view[i].GetDistanceToPoint(at) < -radius)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The kind's mesh reach (its bounds' furthest point, widened as the draw's bounds are), 1 m before it has a mesh.</summary>
		private static float KindReach(int kind)
		{
			Mesh mesh = kind < meshes.Length ? meshes[kind] : null;
			if (mesh == null)
			{
				return 1f;
			}
			Bounds b = mesh.bounds;
			return LifeInstancePacking.Reach(b.center, b.extents, BoundsSlack);
		}

		/// <summary>The members of the group being charged, held until the budget takes it.</summary>
		private static readonly List<AmbientInstance> pending = new List<AmbientInstance>();

		/// <summary>How far past the budget, as a share of it, the groups drawn last frame may run (<see cref="Admits"/>).</summary>
		public const float BudgetHoldOver = 0.25f;

		/// <summary>
		/// Whether a group costing <paramref name="cost"/> is drawn with <paramref name="spent"/> of the budget
		/// (<paramref name="maxVisible"/>) already taken by nearer groups. A newcomer must fit inside the budget; a group drawn last
		/// frame (<paramref name="held"/>) may run past it by <see cref="BudgetHoldOver"/> of it. The nearest group, and any group the camera
		/// sees none of (it costs nothing), is always drawn.
		/// </summary>
		/// <remarks>
		/// The groups in reach come and go as the camera moves (a near group steps past its distance, a box past the frustum's
		/// edge), and each that comes takes budget from the farthest. With one limit for all, the farthest drawn group was in one
		/// frame and out the next while its birds stood in plain view, every one of them together (measured in the
		/// browser: a finch flock of 28 lost its draw for single frames as the camera swept, never with the budget lifted). A
		/// group drawn now stays drawn until the load grows by a quarter of the budget, and one refused comes back only once it
		/// fits inside it, so a few groups' coming and going no longer moves the edge.
		/// </remarks>
		public static bool Admits(int cost, int spent, int maxVisible, bool held)
		{
			if (cost <= 0 || spent == 0)
			{
				return true;
			}
			int limit = held ? maxVisible + Mathf.CeilToInt(maxVisible * BudgetHoldOver) : maxVisible;
			return spent + cost <= limit;
		}
		/// <summary>The lone birds' and ground animals' episode spots as worked out (AmbientLifeMotion.SpotMemo).</summary>
		private static readonly AmbientLifeMotion.SpotMemo spotMemo = new AmbientLifeMotion.SpotMemo();
		private static readonly List<AmbientInstance>[] byKind = new List<AmbientInstance>[Kinds.Length];
		private static readonly List<AmbientInstance> scratch = new List<AmbientInstance>();
		// What the shader reads per animal: one buffer for every kind (LifeInstanceRecord), each kind's run start and length,
		// and whether that kind casts shadows from this camera.
		private static readonly LifeInstanceBuffers instanceBuffers = new LifeInstanceBuffers("Ambient life instances");
		private static readonly int[] kindBase = new int[Kinds.Length];
		private static readonly int[] kindCount = new int[Kinds.Length];
		private static readonly bool[] kindShadows = new bool[Kinds.Length];
		// The biome looks the placed groups wear were chosen from: re-placed when they change (a scene's palette is
		// built a frame or so after it loads, and again when the looks are switched off or on).
		private static string placedLooks;
		private static bool placedLooksOn;
		private static readonly Plane[] planes = new Plane[6];
		private static readonly AmbientThreats threats = new AmbientThreats();
		private static readonly Dictionary<long, Vector3> lastThreatPositions = new Dictionary<long, Vector3>();
		private static Vector3 lastEye;
		private static float lastEyeTime = -1f;
		private static Vector3 drawnEye;
		private static int drawnCount;

		/// <summary>The default settings, used when no profile is loaded or it has none.</summary>
		private static readonly AmbientLifeSettings defaults = new AmbientLifeSettings();

		private static AmbientLifeSettings Settings => AmbientLifeRenderProfile.Active?.AmbientLife ?? defaults;

		private static Shader AmbientShader
		{
			get
			{
				Shader shader = AmbientLifeRenderProfile.Active?.AmbientLifeShader;
#if UNITY_EDITOR
				if (shader == null)
				{
					shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
				}
#endif
				return shader != null ? shader : ShaderLookup.Find(ShaderName);
			}
		}

		// ── Hook ──────────────────────────────────────────────────────

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Release();
			Unhook();
			updatedFrame = -1;
			placeFrame = -1;
			placeSettled = true;
			placeLeft = -1;
			loggedReason = null;
			countedSeed = 0;
			Status = "not started";
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Hook()
		{
			if (hooked || !Application.isPlaying)
			{
				return;
			}
			hooked = true;
			scenesChanged = true;
			RenderPipelineManager.beginContextRendering += OnBeginContextRendering;
			RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
			SceneManager.sceneLoaded += OnSceneLoaded;
			SceneManager.sceneUnloaded += OnSceneUnloaded;
			Application.quitting += Shutdown;
			// The loading screen holds until the animals round the camera are placed, so they are not placed in view.
			SceneContentLoads.AddWork("wildlife", Placing, PlaceProgress);
#if UNITY_EDITOR
			UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
			// Scripts recompiled while playing reload in place: the instance buffers must be let go first, or they leak.
			UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
			UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
#endif
		}

		private static void Unhook()
		{
			if (!hooked)
			{
				return;
			}
			hooked = false;
			RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
			RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneUnloaded -= OnSceneUnloaded;
			Application.quitting -= Shutdown;
			SceneContentLoads.RemoveWork("wildlife");
#if UNITY_EDITOR
			UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
			UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
#endif
		}

#if UNITY_EDITOR
		private static void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange change)
		{
			if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode)
			{
				Shutdown();
			}
		}
#endif

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => scenesChanged = true;
		private static void OnSceneUnloaded(Scene scene) => scenesChanged = true;

		private static void Shutdown()
		{
			Release();
			Unhook();
		}

		private static void Release()
		{
			instanceBuffers.Release();
			indirectArgs?.Release();
			indirectArgs = null;
			for (int i = 0; i < meshes.Length; i++)
			{
				Destroy(meshes[i]);
				Destroy(materials[i]);
			}
			meshes = new Mesh[0];
			materials = new Material[0];
			builtWith = null;
			cells.Clear();
			spotMemo.Clear();
			perches.Clear();
			caveCells.Clear();
			caveVersion = -1;
			lastThreatPositions.Clear();
			scenesChanged = true;
			for (int k = 0; k < byKind.Length; k++)
			{
				byKind[k]?.Clear();
			}
		}

		private static void Destroy(UnityEngine.Object o)
		{
			if (o == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(o);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(o);
			}
		}

		// ── Once a frame: who is about, and where ─────────────────────

		/// <summary>This system's once-a-frame work before the cameras render, named in the profiler.</summary>
		private static readonly ProfilerMarker ContextMarker = new ProfilerMarker("AmbientLifeSystem.BeginContext");
		/// <summary>Its two parts that scale with the land and the animals: placing cells round the camera, and moving every group in view.</summary>
		private static readonly ProfilerMarker PlaceMarker = new ProfilerMarker("AmbientLifeSystem.Place");
		private static readonly ProfilerMarker EvaluateMarker = new ProfilerMarker("AmbientLifeSystem.Evaluate");
		/// <summary>Evaluate's halves: choosing the groups in reach (every placed group tested), and moving the chosen ones' members.</summary>
		private static readonly ProfilerMarker CandidatesMarker = new ProfilerMarker("AmbientLifeSystem.Candidates");
		private static readonly ProfilerMarker MotionMarker = new ProfilerMarker("AmbientLifeSystem.Motion");

		/// <summary>The one camera ambient life is worked out for and drawn by: the main game camera.</summary>
		private static bool IsMainCamera(Camera camera)
		{
			return camera != null && camera.cameraType == CameraType.Game && camera == Camera.main;
		}

		private static void OnBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
		{
			using (ContextMarker.Auto())
			{
				/* Only the main game camera ever works out the frame's animals, and only it draws them. Any other game camera
				 * (the minimap's, the equipment preview's) is rendered on its own, before the main camera, on a cadence of its
				 * own: taken as "the first game camera", it worked the frame out from its own eye and view, high over the
				 * player, and the main camera then drew that list. Every frame the minimap rendered (30 a second against a
				 * 60 Hz game: every other frame) the animals in front of the player were missing, perched or flying alike. */
				Camera eye = null;
				foreach (Camera camera in cameras)
				{
					if (IsMainCamera(camera))
					{
						eye = camera;
						break;
					}
				}
				if (eye != null)
				{
					UpdateFrame(eye);
				}
			}
		}

		private static void UpdateFrame(Camera camera)
		{
			// Once a frame, for the main camera, the only one that calls this (IsMainCamera).
			if (updatedFrame == Time.frameCount)
			{
				return;
			}
			updatedFrame = Time.frameCount;
			for (int k = 0; k < byKind.Length; k++)
			{
				(byKind[k] ??= new List<AmbientInstance>()).Clear();
			}
			drawnCount = 0;
			WorkOutFrame(camera);
			AddStagedBird(camera);
		}

		/// <summary>The crow's place among <see cref="Kinds"/>.</summary>
		private static readonly int CrowKind = Array.FindIndex(Kinds, kind => kind.Name == "Crow");

		/// <summary>
		/// The bird a scene directs itself (<see cref="StagedBird"/>), one more crow among the frame's animals. Drawn whether or
		/// not any others are about: it is part of a scene, not of the wildlife a player can switch off.
		/// </summary>
		private static void AddStagedBird(Camera camera)
		{
			Shader shader = StagedBird.Shown && CrowKind >= 0 ? AmbientShader : null;
			if (shader == null || !shader.isSupported)
			{
				return;
			}
			EnsureLooks(shader);
			byKind[CrowKind].Add(new AmbientInstance
			{
				Matrix = Matrix4x4.TRS(StagedBird.Position, StagedBird.Rotation, Vector3.one * StagedBird.Length),
				Anim = new Vector4(StagedBird.WingPhase, StagedBird.Beating, 0f, 0f),
				Tint = Vector4.one,
			});
			drawnCount++;
			drawnEye = camera.transform.position;
		}

		private static void WorkOutFrame(Camera camera)
		{
			bool main = camera.cameraType == CameraType.Game;
			AmbientLifeSettings settings = Settings;
			if (!settings.Enabled || settings.MaxVisible <= 0)
			{
				Report(main, "idle: switched off on the Weather Render Profile (Ambient life)");
				return;
			}
			if (!ClientVisualSettings.Wildlife)
			{
				Report(main, "idle: switched off in the player's options (Wildlife)");
				return;
			}
			Shader shader = AmbientShader;
			if (shader == null || !shader.isSupported)
			{
				Report(main, shader == null ? "idle: no Ambient Life shader (Weather Tools -> Create weather render profile fills the ambient life profile)" : "idle: FishMMO/Ambient Life is not supported on this device");
				return;
			}
			Vector3 eye = camera.transform.position;
			if (SurfaceWater.IsUnder(eye))
			{
				Report(main, "idle: the camera is under water");
				return;
			}
			if (!world.Refresh())
			{
				Report(main, "idle: no terrain is loaded");
				return;
			}
			EnsureLooks(shader);
			float cellMetres = Mathf.Max(16f, settings.CellMetres);
			// Each group takes its look when it is placed: once the scene's biome looks are built (or switched), the
			// cells are placed again so every group wears its biome's. Only the cells: the perches stand.
			bool looksOn = world.LooksAvailable;
			string looksBuilt = FloraPaletteMap.Describe();
			if (looksOn != placedLooksOn || (looksOn && !ReferenceEquals(looksBuilt, placedLooks)))
			{
				placedLooksOn = looksOn;
				placedLooks = looksBuilt;
				cells.Clear();
				countedSeed = 0;
			}
			if (scenesChanged || world.SceneSeed != placedSeed || cellMetres != placedCellMetres)
			{
				scenesChanged = false;
				perches.Build(cellMetres);
				cells.Clear();
				placedSeed = world.SceneSeed;
				placedCellMetres = cellMetres;
				countedSeed = 0;
				Debug.Log($"[Ambient life] indexed {perches.Count:N0} trees as perches.");
			}
			IndexCaves(cellMetres);
			eyeInCave = false;
			// By index: Live is an IReadOnlyList, and foreach over the interface boxed its enumerator every frame.
			IReadOnlyList<CaveVisibility> live = CaveVisibility.Live;
			for (int c = 0; c < live.Count; c++)
			{
				CaveVisibility cave = live[c];
				if (cave != null && cave.Holds(eye))
				{
					eyeInCave = true;
					break;
				}
			}

			AmbientConditions conditions = Conditions();
			for (int k = 0; k < Kinds.Length; k++)
			{
				activity[k] = AmbientGating.Activity(Kinds[k], conditions);
			}
			Threats(camera, eye, settings.Flush && main);
			bool settled;
			using (PlaceMarker.Auto())
			{
				settled = Place(settings, eye, cellMetres);
			}
			if (main)
			{
				placeFrame = Time.frameCount;
				placeSettled = settled;
			}
			using (EvaluateMarker.Auto())
			{
				drawnCount = Evaluate(settings, camera, eye, conditions);
			}
			drawnEye = eye;
			Report(main, "drawing");
			if (main && settled && countedSeed != world.SceneSeed)
			{
				countedSeed = world.SceneSeed;
				Debug.Log($"[Ambient life] {Census()}; {drawnCount} drawn now ({conditions.Light:0.00} light, {conditions.Temperature * 33.1f:0} °C, rain {conditions.Rain:0.00}).");
			}
			// The census above is the spawn's; a cave's is its own, once each time the camera goes in.
			if (!eyeInCave)
			{
				caveCounted = false;
			}
			else if (main && settled && !caveCounted)
			{
				caveCounted = true;
				Debug.Log(CaveCensus(eye, conditions));
			}
		}

		/// <summary>Logs the system's state when it changes (the game camera's only).</summary>
		private static void Report(bool main, string reason)
		{
			if (!main)
			{
				return;
			}
			Status = reason;
			if (reason != loggedReason)
			{
				loggedReason = reason;
				Debug.Log(reason == "drawing" ? "[Ambient life] drawing: placing the land's animals round the camera (a count follows once they are placed)." : $"[Ambient life] {reason}.");
			}
		}

		private static string Census()
		{
			var counts = new int[Kinds.Length];
			int animals = 0, dressed = 0, groups = 0, underground = 0;
			var variants = new int[BiomeLooks.Variants];
			foreach (Cell cell in cells.Values)
			{
				foreach (AmbientGroup g in cell.Groups)
				{
					counts[g.Kind]++;
					animals += g.Count;
					groups++;
					underground += g.Cave > 0 ? 1 : 0;
					if (AmbientLooks.Has(g.Look))
					{
						dressed++;
						variants[Mathf.Min(g.LookVariant, variants.Length - 1)]++;
					}
				}
			}
			var parts = new List<string>();
			for (int k = 0; k < counts.Length; k++)
			{
				parts.Add($"{Kinds[k].Name} {counts[k]} (about: {activity[k]:0.00})");
			}
			string dressing = dressed > 0 ? $"{dressed}/{groups} groups in their biome's looks (by look: {string.Join(" ", variants)})" : "no biome looks (kinds' own colours)";
			return $"{cells.Count} cells placed: {animals} animals in groups of {string.Join(", ", parts)}; {underground} of the groups in caves; {dressing}";
		}

		/// <summary>Whether the cave the camera is in has been counted (<see cref="CaveCensus"/>) since it went in.</summary>
		private static bool caveCounted;

		/// <summary>How far round the camera a cave's census looks, metres.</summary>
		private const float CaveCensusReach = 80f;

		/// <summary>
		/// The cave round the camera, for Editor.log: its spots within <see cref="CaveCensusReach"/> by kind and the cave air's
		/// range there; per cave kind how many of those spots suit it, how many groups were placed, how many of them are about
		/// now (their activity over their rank, with the kind's activity at the first), and how many animals are drawn.
		/// </summary>
		private static string CaveCensus(Vector3 eye, in AmbientConditions conditions)
		{
			var spotKinds = new int[Enum.GetValues(typeof(SceneCaveLifeKind)).Length];
			var suits = new int[Kinds.Length];
			var placed = new int[Kinds.Length];
			var about = new int[Kinds.Length];
			var activityAt = new float[Kinds.Length];
			for (int k = 0; k < activityAt.Length; k++)
			{
				activityAt[k] = -1f;
			}
			int spots = 0, barren = 0;
			float coldest = float.MaxValue, warmest = float.MinValue;
			foreach (Cell cell in cells.Values)
			{
				if (cell.CaveSpots == null)
				{
					continue;
				}
				foreach (SceneCaveLifeSpot spot in cell.CaveSpots)
				{
					if ((spot.Position - eye).sqrMagnitude > CaveCensusReach * CaveCensusReach)
					{
						continue;
					}
					spots++;
					spotKinds[(int)spot.Kind]++;
					world.CaveHabitat(spot.Position, out AmbientHabitat habitat, out float temperature);
					barren += (habitat & AmbientHabitat.Barren) != 0 ? 1 : 0;
					coldest = Mathf.Min(coldest, temperature);
					warmest = Mathf.Max(warmest, temperature);
					for (int k = 0; k < Kinds.Length; k++)
					{
						suits[k] += AmbientCaveLife.Weight(Kinds[k], spot, habitat, temperature) > 0f ? 1 : 0;
					}
				}
				foreach (AmbientGroup g in cell.Groups)
				{
					if (g.Cave <= 0 || g.Cave > cell.CaveSpots.Count)
					{
						continue;
					}
					SceneCaveLifeSpot spot = cell.CaveSpots[g.Cave - 1];
					if ((spot.Position - eye).sqrMagnitude > CaveCensusReach * CaveCensusReach)
					{
						continue;
					}
					placed[g.Kind]++;
					float share = AmbientCaveLife.Activity(Kinds[g.Kind], conditions, g.Steady, spot.Dark);
					about[g.Kind] += share > g.Rank ? 1 : 0;
					if (activityAt[g.Kind] < 0f)
					{
						activityAt[g.Kind] = share;
					}
				}
			}
			var sb = new System.Text.StringBuilder();
			sb.Append("[Ambient life] cave at ").Append(eye.ToString("F0")).Append(": ").Append(spots).Append(" spots within ")
				.Append(CaveCensusReach.ToString("0")).Append(" m (");
			for (int i = 0; i < spotKinds.Length; i++)
			{
				sb.Append(i > 0 ? " " : "").Append((SceneCaveLifeKind)i).Append(' ').Append(spotKinds[i]);
			}
			sb.Append(")");
			if (spots > 0)
			{
				sb.Append(", air ").Append((coldest * 33.1f).ToString("0.0")).Append("..").Append((warmest * 33.1f).ToString("0.0")).Append(" °C");
			}
			sb.Append(", ").Append(barren).Append(" under barren ground; bats ").Append(AmbientCaveLife.BatHours(conditions).Out.ToString("0.00")).Append(" out");
			// The light-makers: how many of the drawn animals near here give off a light of their own.
			int lit = 0;
			for (int k = 0; k < Kinds.Length; k++)
			{
				lit += AmbientGlow.Luminous(Kinds[k]) ? byKind[k]?.Count ?? 0 : 0;
			}
			sb.Append("; ").Append(lit).Append(" glowing animals drawn.");
			for (int k = 0; k < Kinds.Length; k++)
			{
				if (!AmbientCaveLife.LivesInCaves(Kinds[k]))
				{
					continue;
				}
				sb.Append(' ').Append(Kinds[k].Name).Append(AmbientGlow.Luminous(Kinds[k]) ? " (lit)" : "").Append(": suits ").Append(suits[k]).Append(", placed ").Append(placed[k])
					.Append(", about ").Append(about[k]);
				if (activityAt[k] >= 0f)
				{
					sb.Append(" (activity ").Append(activityAt[k].ToString("0.00")).Append(')');
				}
				sb.Append(", drawn ").Append(byKind[k]?.Count ?? 0).Append(';');
			}
			return sb.ToString();
		}

		/// <summary>The moment, from the weather at the viewer (a mild clear day where there is no weather).</summary>
		private static AmbientConditions Conditions()
		{
			WeatherContext context;
			WeatherFrame frame;
			WeatherPresentation presentation = WeatherPresentation.Instance;
			if (presentation != null && presentation.HasContext)
			{
				context = presentation.Context;
				frame = presentation.Shown;
			}
			else
			{
				context = WeatherClient.LastContext;
				frame = WeatherClient.LastFrame;
				if (!context.Scene.IsValid())
				{
					return AmbientConditions.MildDay;
				}
			}
			AmbientConditions.Daylight(context.LocalTime01, context.IsDaylight, out float light, out float twilight, out bool evening);
			float precipitation = frame[WeatherChannel.Precipitation];
			Vector4 season = Shader.GetGlobalVector(SeasonId);
			return new AmbientConditions
			{
				Light = light,
				Twilight = twilight,
				Evening = evening,
				Temperature = context.Temperature,
				Rain = precipitation * frame[WeatherChannel.RainWeight],
				Snow = precipitation * (frame[WeatherChannel.SnowWeight] + frame[WeatherChannel.HailWeight]),
				Storm = frame.StormSeverity,
				Wind = frame[WeatherChannel.WindSpeed],
				Cloud = frame[WeatherChannel.CloudCover],
				Summer = season.w > 0f ? season.y : 0f,
			};
		}

		/// <summary>Who frightens the animals this frame: the camera and the characters near it, each with its speed.</summary>
		private static void Threats(Camera camera, Vector3 eye, bool enabled)
		{
			threats.Clear();
			if (!enabled)
			{
				return;
			}
			float now = Time.time;
			float dt = lastEyeTime >= 0f ? Mathf.Max(1e-3f, now - lastEyeTime) : 0f;
			float eyeSpeed = dt > 0f ? Mathf.Min(12f, Vector3.Distance(eye, lastEye) / dt) : 0f;
			lastEye = eye;
			lastEyeTime = now;
			threats.Add(eye, eyeSpeed);
			float step = Mathf.Max(1e-3f, Time.deltaTime);
			foreach (KeyValuePair<long, ICharacter> pair in BaseCharacter.ClientCharacters)
			{
				ICharacter character = pair.Value;
				Transform t = character?.Transform;
				if (t == null)
				{
					continue;
				}
				Vector3 at = t.position;
				if ((at - eye).sqrMagnitude > ThreatReach * ThreatReach)
				{
					continue;
				}
				float speed = lastThreatPositions.TryGetValue(pair.Key, out Vector3 before) ? Mathf.Min(12f, Vector3.Distance(at, before) / step) : 0f;
				lastThreatPositions[pair.Key] = at;
				threats.Add(at, speed);
			}
			if (lastThreatPositions.Count > 256)
			{
				lastThreatPositions.Clear();
			}
		}

		// ── Looks ─────────────────────────────────────────────────────

		private static void EnsureLooks(Shader shader)
		{
			if (builtWith == shader && meshes.Length == Kinds.Length)
			{
				return;
			}
			for (int i = 0; i < meshes.Length; i++)
			{
				Destroy(meshes[i]);
				Destroy(materials[i]);
			}
			meshes = new Mesh[Kinds.Length];
			materials = new Material[Kinds.Length];
			builtWith = shader;
			for (int k = 0; k < Kinds.Length; k++)
			{
				AmbientCreatureKind kind = Kinds[k];
				meshes[k] = AmbientCreatureMeshes.Build(kind);
				var m = new Material(shader) { name = "Ambient life: " + kind.Name, hideFlags = HideFlags.DontSave, enableInstancing = true };
				Vector3 shoulder = AmbientCreatureMeshes.ShoulderOf(kind.Shape);
				m.SetFloat(ModeId, AmbientCreatureMeshes.ModeOf(kind.Shape));
				m.SetFloat(AmplitudeId, StrokeOf(kind.Shape));
				m.SetFloat(DihedralId, DihedralOf(kind.Shape));
				m.SetFloat(SmoothnessId, kind.Smoothness);
				m.SetVector(ShoulderId, new Vector4(shoulder.x, shoulder.y, shoulder.z, shoulder.z + 0.07f));
				// The biome looks (AmbientLooks): how far this kind takes them, and its own colours the mesh's roles swap out.
				m.SetVector(LookMixId, AmbientLooks.MixOf(kind).Shader);
				m.SetVector(OwnBackId, (Vector4)kind.Back.linear);
				m.SetVector(OwnBellyId, (Vector4)kind.Belly.linear);
				m.SetVector(OwnAccentId, (Vector4)kind.Accent.linear);
				// Its own light (AmbientGlow): the colour at its brightest, and how it runs over the body.
				m.SetVector(EmitColourId, AmbientGlow.EmitColour(kind));
				m.SetVector(EmitPatternId, AmbientGlow.Pattern(kind));
				if (kind.Shape == AmbientShape.Swarm)
				{
					// A swarm's insects are drawn at their own size (no SizeScale: that widens the cloud), and a firefly's light.
					Color glow = kind.Accent.linear * Mathf.Max(0f, kind.Glow);
					m.SetFloat(SwarmStyleId, (float)kind.SwarmStyle);
					m.SetFloat(BugSizeId, (kind.Length.x + kind.Length.y) * 0.5f * Mathf.Max(1f, Settings.SwarmSpeckScale));
					m.SetVector(GlowColourId, new Vector4(glow.r, glow.g, glow.b, kind.Glow > 0f ? 1f : 0f));
				}
				m.renderQueue = (int)RenderQueue.Geometry;
				materials[k] = m;
			}
		}

		/// <summary>
		/// The stroke per body: a bird's beat half-angle in radians (a finch's wings sweep through over a hundred
		/// degrees, a vulture's barely move), a walker's stride as a share of its length.
		/// </summary>
		private static float StrokeOf(AmbientShape shape)
		{
			switch (shape)
			{
				case AmbientShape.Songbird: return 1f;
				case AmbientShape.Crow: return 0.75f;
				case AmbientShape.Gull: return 0.6f;
				case AmbientShape.Raptor: return 0.45f;
				case AmbientShape.Vulture: return 0.35f;
				case AmbientShape.Duck: return 0.9f;
				case AmbientShape.Bat: return 1.1f;
				case AmbientShape.Rat: return 0.16f;
				case AmbientShape.Mouse: return 0.18f;
				case AmbientShape.Squirrel: return 0.22f;
				case AmbientShape.Rabbit: return 0.25f;
				case AmbientShape.Frog: return 0.3f;
				case AmbientShape.Lizard: return 0.14f;
				case AmbientShape.Owl: return 0.7f;
				case AmbientShape.Goose: return 0.65f;
				case AmbientShape.Butterfly: return 1.2f;
				case AmbientShape.Dragonfly: return 0.3f;
				case AmbientShape.Ray: return 0.5f;
				case AmbientShape.Beetle: return 0.14f;
				case AmbientShape.Spider: return 0.1f;
				case AmbientShape.Cricket: return 0.16f;
				case AmbientShape.Millipede: return 0.08f;
				case AmbientShape.Snail: return 0.06f;
				case AmbientShape.Fish: return 0.2f;
				case AmbientShape.Worm: return 0.1f;
				default: return 0.12f;
			}
		}

		/// <summary>The wings' gliding angle: a vulture's deep V, a buzzard's shallow one, a gull's nearly flat.</summary>
		private static float DihedralOf(AmbientShape shape)
		{
			switch (shape)
			{
				case AmbientShape.Vulture: return 0.2f;
				case AmbientShape.Raptor: return 0.12f;
				case AmbientShape.Gull: return 0.08f;
				case AmbientShape.Bat: return 0f;
				default: return 0.05f;
			}
		}

		// ── Placement ─────────────────────────────────────────────────

		/// <summary>The farthest any member of a group of a kind strays from its home, metres.</summary>
		private static float Reach(AmbientCreatureKind kind, in AmbientGroup g)
		{
			switch (kind.Behaviour)
			{
				case AmbientBehaviour.Flock: return g.Radius * 1.4f + kind.Spread * 2f;
				case AmbientBehaviour.Soar: return g.Radius + 60f;
				case AmbientBehaviour.Hawk: return g.Radius + kind.Spread + 60f; // half of a colony may work a tree line out to 60 m
				case AmbientBehaviour.Perch: return g.Radius * 1.6f + 45f; // and the refuge it may fly to
				case AmbientBehaviour.Paddle: return g.Radius + 60f;
				case AmbientBehaviour.Transit: return g.Radius * 1.05f + kind.Spread * g.Count; // its crossing (a chord of its circle, weaving) and a V's arms
				default: return g.Radius + kind.Spread + 8f;
			}
		}

		/// <summary>Whether a group lives in one of its cell's cave spots (its <see cref="AmbientGroup.Cave"/> names one there).</summary>
		private static bool IsUnderground(Cell cell, in AmbientGroup g)
		{
			return g.Cave > 0 && cell.CaveSpots != null && g.Cave <= cell.CaveSpots.Count;
		}

		/// <summary>
		/// A group's middle (its cave spot, or its home raised to its altitude for the birds that fly over it) and its reach
		/// round that middle (<see cref="Reach"/>, <see cref="AmbientCaveLife.Reach"/>); <paramref name="lift"/> the altitude
		/// added. Fixed once the group is placed.
		/// </summary>
		private static float GroupSphere(AmbientCreatureKind kind, in AmbientGroup g, bool underground, in SceneCaveLifeSpot spot, out float lift, out Vector3 middle)
		{
			float reach = underground ? AmbientCaveLife.Reach(kind, g, spot) : Reach(kind, g);
			lift = !underground && (kind.Behaviour == AmbientBehaviour.Flock || kind.Behaviour == AmbientBehaviour.Soar || kind.Behaviour == AmbientBehaviour.Transit) ? g.Altitude : 0f;
			middle = underground ? spot.Position : g.Home + Vector3.up * lift;
			return reach;
		}

		/// <summary>The families (<see cref="AmbientFamily"/>), and each one's draw distance this frame (<see cref="AmbientLifeSettings.DistanceOf"/>).</summary>
		private const int FamilyCount = (int)AmbientFamily.Swarms + 1;
		private static readonly float[] familyDistance = new float[FamilyCount];

		/// <summary>
		/// The families of a cell (a bit each) with a group that may be within its draw distance of the eye (its middle's
		/// distance less its reach): a family's box of middles is nearer than any of its middles and its largest reach is at
		/// least any of its groups', so a family left out has no group Evaluate's own distance test would let through. A metre
		/// more is kept for rounding.
		/// </summary>
		private static int FamiliesInReach(Cell cell, Vector3 eye)
		{
			int count = cell.Groups.Count;
			if (count == 0)
			{
				return 0;
			}
			if (cell.BoundGroups != count)
			{
				cell.BoundMin ??= new Vector3[FamilyCount];
				cell.BoundMax ??= new Vector3[FamilyCount];
				cell.BoundReach ??= new float[FamilyCount];
				cell.BoundFamilies = 0;
				for (int i = 0; i < count; i++)
				{
					AmbientGroup g = cell.Groups[i];
					AmbientCreatureKind kind = Kinds[g.Kind];
					bool underground = IsUnderground(cell, g);
					SceneCaveLifeSpot spot = underground ? cell.CaveSpots[g.Cave - 1] : default;
					float reach = GroupSphere(kind, g, underground, spot, out _, out Vector3 middle);
					int f = (int)kind.Family;
					if ((cell.BoundFamilies & (1 << f)) == 0)
					{
						cell.BoundFamilies |= 1 << f;
						cell.BoundMin[f] = middle;
						cell.BoundMax[f] = middle;
						cell.BoundReach[f] = reach;
					}
					else
					{
						cell.BoundMin[f] = Vector3.Min(cell.BoundMin[f], middle);
						cell.BoundMax[f] = Vector3.Max(cell.BoundMax[f], middle);
						cell.BoundReach[f] = Mathf.Max(cell.BoundReach[f], reach);
					}
				}
				cell.BoundGroups = count;
			}
			int inReach = 0;
			for (int f = 0; f < FamilyCount; f++)
			{
				if ((cell.BoundFamilies & (1 << f)) == 0)
				{
					continue;
				}
				Vector3 nearest = Vector3.Max(cell.BoundMin[f], Vector3.Min(eye, cell.BoundMax[f]));
				if (Vector3.Distance(eye, nearest) - cell.BoundReach[f] <= familyDistance[f] + 1f)
				{
					inReach |= 1 << f;
				}
			}
			return inReach;
		}

		/// <summary>
		/// Decides the cells within reach not decided yet, a few a frame (<see cref="CellsPerFrame"/>); true once all are.
		/// Behind the loading screen (<see cref="SceneContentLoads.Covered"/>) it keeps going for the covered budget's
		/// milliseconds instead, and counts the cells still to do (<see cref="placeLeft"/>) for the overlay's bar: ten cells a
		/// frame placed the login world's 528 over 53 frames, and those frames ran in view after the overlay went down.
		/// </summary>
		private static bool Place(AmbientLifeSettings settings, Vector3 eye, float cellMetres)
		{
			float near = Mathf.Max(Mathf.Max(settings.SoloBirdDistance + 60f, settings.SwarmDistance + 20f), Mathf.Max(settings.BatDistance + 70f, settings.CritterDistance + 12f));
			float far = Mathf.Max(settings.FlockDistance + 180f, settings.RaptorDistance + 400f);
			int nearRange = Mathf.CeilToInt(near / cellMetres), farRange = Mathf.CeilToInt(far / cellMetres);
			int cx = Mathf.FloorToInt(eye.x / cellMetres), cz = Mathf.FloorToInt(eye.z / cellMetres);
			int budget = CellsPerFrame;
			bool covered = SceneContentLoads.Covered;
			double limit = SceneContentLoads.Budget(0.0);
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			bool spent = !world.HolesRead; // none of it to spend until the ground is known whole or cut
			int left = 0;
			bool settled = true;
			foreach (Vector2Int offset in OffsetsWithin(farRange))
			{
				int x = cx + offset.x, z = cz + offset.y;
				bool wantNear = Mathf.Abs(offset.x) <= nearRange && Mathf.Abs(offset.y) <= nearRange;
				long key = AmbientPerchIndex.Key(x, z);
				cells.TryGetValue(key, out Cell cell);
				if (cell != null && cell.Far && (cell.Near || !wantNear))
				{
					continue;
				}
				if (!world.Overlaps(x * cellMetres, z * cellMetres, cellMetres))
				{
					continue;
				}
				// The frame's share is gone once its cells are, or (covered) its milliseconds are, checked after the cells.
				if (!spent && budget <= 0)
				{
					spent = !covered || (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency >= limit;
				}
				if (spent)
				{
					settled = false;
					if (!covered)
					{
						break;
					}
					// Covered: the rest are only counted, for the bar.
					left++;
					continue;
				}
				if (cell == null)
				{
					cell = new Cell { Perches = perches.In(x, z), Trunks = perches.TrunksIn(x, z) };
				}
				bool placed = true;
				if (!cell.Far)
				{
					placed &= PlaceTier(cell, settings, x, z, cellMetres, true);
					cell.Far = placed;
				}
				if (placed && wantNear && !cell.Near)
				{
					placed &= PlaceTier(cell, settings, x, z, cellMetres, false);
					cell.Near = placed;
				}
				budget--;
				if (cell.Far)
				{
					cells[key] = cell;
				}
			}
			// Forget cells well out of reach, so a long walk does not keep the whole land.
			if (cells.Count > (2 * farRange + 3) * (2 * farRange + 3))
			{
				scratchKeys.Clear();
				foreach (long key in cells.Keys)
				{
					int x = (int)(key >> 32), z = (int)(key & 0xFFFFFFFF);
					if (Math.Abs(x - cx) > farRange + 1 || Math.Abs(z - cz) > farRange + 1)
					{
						scratchKeys.Add(key);
					}
				}
				foreach (long key in scratchKeys)
				{
					cells.Remove(key);
				}
			}
			placeLeft = covered ? left : -1;
			return settled;
		}

		// ── Loading screen ────────────────────────────────────────────

		/// <summary>The frame <see cref="Place"/> last ran for the main camera; −1 never.</summary>
		private static int placeFrame = -1;
		/// <summary>Whether that run had decided every cell in reach.</summary>
		private static bool placeSettled = true;
		/// <summary>Cells still to decide after that run, counted only while covered; −1 when not counted.</summary>
		private static int placeLeft = -1;

		/// <summary>
		/// Frames since <see cref="Place"/> last ran that it still counts as placing. Idle (switched off, no terrain, the
		/// camera under water) or no main camera rendering, it never finishes, and must not hold the overlay to its deadline.
		/// </summary>
		private const int PlaceStaleFrames = 4;

		/// <summary>The loading screen's probe (<see cref="SceneContentLoads.AddWork"/>): cells round the camera still to place.</summary>
		private static bool Placing() => placeFrame >= 0 && Time.frameCount - placeFrame <= PlaceStaleFrames && !placeSettled;

		private static float PlaceProgress() => placeLeft < 0 ? -1f : cells.Count + placeLeft > 0 ? (float)cells.Count / (cells.Count + placeLeft) : 1f;

		private static readonly List<long> scratchKeys = new List<long>();

		/// <summary>One tier of a cell's kinds (far: flocks and raptors; near: the rest), with fright states for their members.</summary>
		private static bool PlaceTier(Cell cell, AmbientLifeSettings settings, int x, int z, float cellMetres, bool far)
		{
			scratchGroups.Clear();
			for (int k = 0; k < Kinds.Length; k++)
			{
				AmbientCreatureKind kind = Kinds[k];
				if (AmbientLifeSettings.IsFar(kind.Family) != far)
				{
					continue;
				}
				if (!AmbientLifeMotion.TryPlace(kind, k, settings.DensityOf(kind.Family), world.SceneSeed, x, z, cellMetres, world, cell.Perches, scratchGroups, cell.Trunks))
				{
					return false;
				}
			}
			// The caves under the cell, with the near tier (their life is all near: critters, bats, swarms).
			if (!far && caveCells.TryGetValue(AmbientPerchIndex.Key(x, z), out List<CaveSpotRef> caves))
			{
				cell.CaveSpots ??= new List<SceneCaveLifeSpot>();
				foreach (CaveSpotRef cave in caves)
				{
					cell.CaveSpots.Add(cave.Spot);
					int slot = cell.CaveSpots.Count;
					for (int k = 0; k < Kinds.Length; k++)
					{
						AmbientCreatureKind kind = Kinds[k];
						if (AmbientCaveLife.LivesInCaves(kind))
						{
							AmbientCaveLife.TryPlace(kind, k, settings.DensityOf(kind.Family), cave.SceneSeed, cave.Index, cave.Spot, slot, world, scratchGroups);
						}
					}
				}
			}
			int states = cell.States.Length;
			for (int i = 0; i < scratchGroups.Count; i++)
			{
				AmbientGroup g = scratchGroups[i];
				g.StateFirst = states;
				states += g.Count;
				cell.Groups.Add(g);
			}
			if (states != cell.States.Length)
			{
				Array.Resize(ref cell.States, states);
			}
			return true;
		}

		/// <summary>
		/// Files the loaded scenes' cave-life spots (<see cref="SceneCaveLife"/>) by cell, again whenever they change; the cells are
		/// placed afresh then, so a cave scene loaded after its terrain's cells were placed still gets its life.
		/// </summary>
		private static void IndexCaves(float cellMetres)
		{
			if (SceneCaveLife.Version == caveVersion && cellMetres == caveCellMetres)
			{
				return;
			}
			caveVersion = SceneCaveLife.Version;
			caveCellMetres = cellMetres;
			caveCells.Clear();
			int count = 0;
			foreach (SceneCaveLife.Set set in SceneCaveLife.Sets)
			{
				if (set.Spots == null)
				{
					continue;
				}
				uint seed = SeaLifePlacement.SceneSeed(set.Scene.name);
				for (int i = 0; i < set.Spots.Count; i++)
				{
					SceneCaveLifeSpot spot = set.Spots[i];
					long key = AmbientPerchIndex.Key(Mathf.FloorToInt(spot.Position.x / cellMetres), Mathf.FloorToInt(spot.Position.z / cellMetres));
					if (!caveCells.TryGetValue(key, out List<CaveSpotRef> list))
					{
						caveCells[key] = list = new List<CaveSpotRef>();
					}
					list.Add(new CaveSpotRef { SceneSeed = seed, Index = i, Spot = spot });
					count++;
				}
			}
			cells.Clear();
			countedSeed = 0;
			if (count > 0)
			{
				Debug.Log($"[Ambient life] indexed {count:N0} cave-life spots in {SceneCaveLife.Sets.Count} scene(s).");
			}
		}

		private static readonly List<Vector2Int> offsets = new List<Vector2Int>();
		private static int offsetsRange = -1;

		/// <summary>Every cell offset within a square range, nearest first (cached per range).</summary>
		private static List<Vector2Int> OffsetsWithin(int range)
		{
			if (range != offsetsRange)
			{
				offsetsRange = range;
				offsets.Clear();
				for (int z = -range; z <= range; z++)
				{
					for (int x = -range; x <= range; x++)
					{
						offsets.Add(new Vector2Int(x, z));
					}
				}
				offsets.Sort((a, b) => a.sqrMagnitude != b.sqrMagnitude ? a.sqrMagnitude.CompareTo(b.sqrMagnitude) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
			}
			return offsets;
		}

		// ── Evaluation and drawing ────────────────────────────────────

		/// <summary>Works out every animal in reach, nearest groups first up to the budget; returns how many.</summary>
		private static int Evaluate(AmbientLifeSettings settings, Camera camera, Vector3 eye, in AmbientConditions conditions)
		{
			CandidatesMarker.Begin();
			for (int f = 0; f < FamilyCount; f++)
			{
				familyDistance[f] = settings.DistanceOf((AmbientFamily)f);
			}
			GeometryUtility.CalculateFrustumPlanes(camera, planes);
			candidates.Clear();
			lastGroups = 0;
			lastMembers = 0;
			foreach (Cell cell in cells.Values)
			{
				lastGroups += cell.Groups.Count;
				int inReach = FamiliesInReach(cell, eye);
				if (inReach == 0)
				{
					continue;
				}
				for (int i = 0; i < cell.Groups.Count; i++)
				{
					AmbientGroup g = cell.Groups[i];
					AmbientCreatureKind kind = Kinds[g.Kind];
					// Its family cannot reach the eye from this cell: the distance test below would refuse it.
					if ((inReach & (1 << (int)kind.Family)) == 0)
					{
						continue;
					}
					bool underground = IsUnderground(cell, g);
					SceneCaveLifeSpot spot = underground ? cell.CaveSpots[g.Cave - 1] : default;
					// From outside, the cave past its twilight is behind the hill: only a mouth's and the twilight's life is seen.
					if (underground && !eyeInCave && spot.Kind != SceneCaveLifeKind.Mouth && spot.Dark > 0.35f)
					{
						continue;
					}
					float about = underground ? AmbientCaveLife.Activity(kind, conditions, g.Steady, spot.Dark) : activity[g.Kind];
					if (!kind.Enabled || about <= g.Rank)
					{
						continue;
					}
					float reach = GroupSphere(kind, g, underground, spot, out float lift, out Vector3 middle);
					float distance = Vector3.Distance(eye, middle) - reach;
					if (distance > settings.DistanceOf(kind.Family))
					{
						continue;
					}
					bool near = distance <= OffscreenReach;
					if (!near)
					{
						var box = new Bounds(middle, new Vector3(reach * 2f, reach + lift + 30f, reach * 2f));
						if (!GeometryUtility.TestPlanesAABB(planes, box))
						{
							continue;
						}
					}
					// A group drawn last frame keeps its place against one that only now draws level with it, so two groups
					// near the budget's edge cannot trade places from one frame to the next (see the budget below).
					bool held = drawnLastFrame.Contains(g.Seed);
					if (held)
					{
						distance = distance * (1f - BudgetHoldShare) - BudgetHoldMetres;
					}
					candidates.Add(new Candidate { Cell = cell, Group = i, Distance = Mathf.Max(0f, distance), About = about, Held = held, Near = near });
				}
			}
			SortByDistance(candidates);
			CandidatesMarker.End();
			using var motionScope = MotionMarker.Auto();

			spotMemo.BeginFrame(world.Stamp);
			var frame = new AmbientLifeMotion.Frame
			{
				Seconds = WorldMotion.Seconds,
				Conditions = conditions,
				World = world,
				Threats = threats,
				Spots = spotMemo,
			};
			/* The budget is spent on what the camera sees, in distance order: each group is charged its members that will draw
			 * inside the view (BudgetCost), so a group behind the camera, a member past its distance or under the tide, or one
			 * outside the frustum costs nothing and never pushes a seen group out. Charged its whole head count instead, the
			 * budget ran out with a third of it on screen. The seen count moves from frame to frame (members crossing the
			 * view's edge, the camera turning), so a group drawn last frame may run past the budget by a share of it while a
			 * newcomer must fit inside it (Admits): with one limit for both, the farthest group was in one frame and out the
			 * next, every bird of it together. */
			// The player's Wildlife Amount (ClientVisualSettings): a share of the profile's budget, nearest groups first.
			int maxVisible = Mathf.Max(1, Mathf.RoundToInt(settings.MaxVisible * ClientVisualSettings.WildlifeScale));
			int spent = 0;
			int drawn = 0;
			drawnLastFrame.Clear();
			foreach (Candidate c in candidates)
			{
				AmbientGroup g = c.Cell.Groups[c.Group];
				AmbientCreatureKind kind = Kinds[g.Kind];
				// Past the near reach a group was let in only for being in the view's box, so it has a seen member: once even
				// one more cannot fit, its motion is not worked out at all. Near groups are, being free when all behind.
				if (!c.Near && !Admits(1, spent, maxVisible, c.Held))
				{
					continue;
				}
				frame.Perches = c.Cell.Perches;
				frame.Trunks = c.Cell.Trunks;
				frame.States = c.Cell.States;
				frame.CaveSpots = c.Cell.CaveSpots;
				// A group comes out (and goes back) by dissolving as the moment's share crosses its rank.
				frame.Visible = Mathf.Clamp01((c.About - g.Rank) / 0.06f);
				scratch.Clear();
				AmbientLifeMotion.Evaluate(g, kind, ref frame, scratch);
				lastMembers += scratch.Count;
				float distance = settings.DistanceOf(kind.Family);
				float fadeStart = distance * (1f - Mathf.Clamp(settings.FadeBand, 0.05f, 0.5f));
				// Underground the water is the cave's own (an olm swims under its pool's surface), and a lake on the hill over a
				// cave is not over its floor.
				bool grounded = g.Cave == 0 && (kind.Family == AmbientFamily.Critters || kind.Behaviour == AmbientBehaviour.Perch);
				float reach = KindReach(g.Kind);
				pending.Clear();
				int seen = 0;
				foreach (AmbientInstance instance in scratch)
				{
					Vector3 at = instance.Matrix.GetColumn(3);
					float d = Vector3.Distance(eye, at);
					if (d >= distance)
					{
						continue;
					}
					// The tide and the rivers move: nothing walks about under them.
					if (grounded && SurfaceWater.TryGetSurfaceAt(at.x, at.z, out float water) && water > at.y + 0.03f)
					{
						continue;
					}
					AmbientInstance drawnInstance = instance;
					if (d > fadeStart)
					{
						drawnInstance.Tint.w *= 1f - (d - fadeStart) / Mathf.Max(0.01f, distance - fadeStart);
					}
					pending.Add(drawnInstance);
					if (InView(planes, at, reach * ((Vector3)instance.Matrix.GetColumn(0)).magnitude))
					{
						seen++;
					}
				}
				int cost = BudgetCost(seen, kind);
				if (!Admits(cost, spent, maxVisible, c.Held))
				{
					continue;
				}
				spent += cost;
				drawnLastFrame.Add(g.Seed);
				byKind[g.Kind].AddRange(pending);
				drawn += pending.Count;
			}
			return drawn;
		}

		/// <summary>This hook's own time in the profiler (render-pipeline callbacks otherwise show only as
		/// RenderPipeline.BeginCameraRendering's self time). In a class of its own so the marker, an engine object, is made
		/// when the hook first runs, not when the type is first touched (tests outside Unity use these types' pure parts).</summary>
		private static class HookProfiling
		{
			public static readonly Unity.Profiling.ProfilerMarker Marker = new Unity.Profiling.ProfilerMarker("AmbientLifeSystem.BeginCamera");
		}

		private static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
		{
			using var hookMarkerScope = HookProfiling.Marker.Auto();
			// The main game camera only: not the minimap's or the equipment preview's, nor the editor's scene view.
			if (!IsMainCamera(camera))
			{
				return;
			}
			UpdateFrame(camera);
			if (camera.cameraType == CameraType.Game && DrawCheck.Enabled)
			{
				DrawCheck.Watch(byKind);
			}
			if (drawnCount == 0)
			{
				return;
			}
			AmbientLifeSettings settings = Settings;
			float shadowSq = settings.ShadowDistance * settings.ShadowDistance;
			float grow = Mathf.Max(0.1f, settings.SizeScale) * (settings.DebugHighlight ? settings.DebugScale : 1f);
			if (Mathf.Approximately(grow, 1f))
			{
				grow = 1f;
			}
			int kinds = Mathf.Min(byKind.Length, meshes.Length);
			// Every drawn animal of every kind into one buffer, each kind a run of it at a place that never moves
			// (LifeInstanceBuffers: the start each kind's material holds must not change from frame to frame).
			int longest = 0;
			for (int k = 0; k < kinds; k++)
			{
				List<AmbientInstance> list = byKind[k];
				if (list != null && meshes[k] != null && materials[k] != null)
				{
					longest = Mathf.Max(longest, list.Count);
				}
			}
			instanceBuffers.ReserveRuns(kinds, longest);
			LifeInstanceRecord[] records = instanceBuffers.Records;
			int slot = instanceBuffers.Slot;
			for (int k = 0; k < kinds; k++)
			{
				int packed = LifeInstancePacking.RunStart(k, slot);
				kindBase[k] = packed;
				kindCount[k] = 0;
				List<AmbientInstance> list = byKind[k];
				if (list == null || list.Count == 0 || meshes[k] == null || materials[k] == null)
				{
					continue;
				}
				bool shadows = Kinds[k].CastShadows && settings.ShadowDistance > 0f;
				bool anyNear = false;
				for (int i = 0; i < list.Count; i++)
				{
					AmbientInstance a = list[i];
					Vector4 tint = settings.DebugHighlight ? new Vector4(1f, 0f, 1f, a.Tint.w) : a.Tint;
					Vector4 look = settings.DebugHighlight ? Vector4.zero : a.Look;
					records[packed + i] = LifeInstancePacking.Pack(a.Matrix, grow, a.Anim, tint, look, a.Glow);
					if (shadows && !anyNear && ((Vector3)a.Matrix.GetColumn(3) - drawnEye).sqrMagnitude <= shadowSq)
					{
						anyNear = true;
					}
				}
				kindCount[k] = list.Count;
				kindShadows[k] = anyNear;
			}
			GraphicsBuffer buffer = instanceBuffers.Upload(camera, kinds, kindCount);
			bool indirect = buffer != null && UseIndirect && UploadIndirectArgs(kinds);
			for (int k = 0; buffer != null && k < kinds; k++)
			{
				int count = kindCount[k];
				if (count == 0)
				{
					continue;
				}
				// The bounds round every animal of the kind, as DrawMeshInstanced worked them out from its matrices: what the
				// camera and each shadow cascade cull the kind's one draw by.
				Bounds meshBounds = meshes[k].bounds;
				float reach = LifeInstancePacking.Reach(meshBounds.center, meshBounds.extents, BoundsSlack);
				Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
				Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
				int first = kindBase[k];
				for (int i = 0; i < count; i++)
				{
					LifeInstancePacking.Encapsulate(records[first + i], reach, ref min, ref max);
				}
				// No property block: the buffer and the kind's run in it are the kind's own material's (built per kind in
				// EnsureLooks), set for this camera before it renders; the next camera's hook runs after this one has drawn. The
				// run's start is the same every frame (LifeInstanceBuffers), so setting it again changes nothing the draw reads.
				Material material = materials[k];
				material.SetBuffer(InstancesId, buffer);
				material.SetFloat(InstanceBaseId, first);
				var rp = new RenderParams(material)
				{
					camera = camera,
					layer = 0,
					worldBounds = new Bounds((min + max) * 0.5f, max - min),
					shadowCastingMode = kindShadows[k] ? ShadowCastingMode.On : ShadowCastingMode.Off,
					receiveShadows = true,
				};
				if (indirect)
				{
					Graphics.RenderMeshIndirect(rp, meshes[k], indirectArgs, 1, k);
				}
				else
				{
					Graphics.RenderMeshPrimitives(rp, meshes[k], 0, count);
				}
			}
			if (settings.DebugHighlight && camera.cameraType == CameraType.Game && Time.realtimeSinceStartup >= nextDebugLog)
			{
				nextDebugLog = Time.realtimeSinceStartup + 3f;
				LogWhereTheyAre(camera);
			}
		}

		private static float nextDebugLog;

		// ── Draw path trial ───────────────────────────────────
		//
		// In the browser every critter kind blinked out for a frame or two and back, all its animals together, while terrain, trees,
		// grass and the weather's particles (drawn through RenderMesh and RenderMeshIndirect) never did; only this system and sea life
		// draw through RenderMeshPrimitives. The page's address picks the path, so both can be watched in one build: ?ambientIndirect=1
		// draws every kind through RenderMeshIndirect with CPU-written arguments (start instance 0, so SV_InstanceID counts from 0 as
		// before and the shader is unchanged). DrawCheck says, every few seconds, whether the animals were there to draw every frame.

		private static int useIndirect = -1;

		/// <summary>True when the page asked for the indirect path (?ambientIndirect=1 in its address). Read once.</summary>
		public static bool UseIndirect
		{
			get
			{
				if (useIndirect < 0)
				{
					string url = Application.absoluteURL ?? string.Empty;
					useIndirect = url.IndexOf("ambientIndirect=1", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
					Debug.Log(useIndirect == 1
						? "[Ambient life] drawing through RenderMeshIndirect (?ambientIndirect=1 in the address)."
						: "[Ambient life] drawing through RenderMeshPrimitives (add ?ambientIndirect=1 to the address for RenderMeshIndirect).");
				}
				return useIndirect == 1;
			}
		}

		private static GraphicsBuffer indirectArgs;
		private static readonly GraphicsBuffer.IndirectDrawIndexedArgs[] indirectArgsData = new GraphicsBuffer.IndirectDrawIndexedArgs[Kinds.Length];

		/// <summary>Writes one draw's arguments per kind (its count this frame, start instance 0); false when it cannot.</summary>
		private static bool UploadIndirectArgs(int kinds)
		{
			if (indirectArgs == null || !indirectArgs.IsValid() || indirectArgs.count < kinds)
			{
				indirectArgs?.Release();
				indirectArgs = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, Mathf.Max(1, kinds), GraphicsBuffer.IndirectDrawIndexedArgs.size)
				{
					name = "Ambient life draw arguments",
				};
			}
			for (int k = 0; k < kinds; k++)
			{
				Mesh mesh = meshes[k];
				indirectArgsData[k] = mesh == null ? default : new GraphicsBuffer.IndirectDrawIndexedArgs
				{
					indexCountPerInstance = mesh.GetIndexCount(0),
					instanceCount = (uint)Mathf.Max(0, kindCount[k]),
					startIndex = mesh.GetIndexStart(0),
					baseVertexIndex = mesh.GetBaseVertex(0),
					startInstance = 0,
				};
			}
			indirectArgs.SetData(indirectArgsData, 0, 0, kinds);
			return true;
		}

		/// <summary>
		/// Every few seconds, per kind, the fewest and most animals the game camera had to draw over the frames since, and how often
		/// its hook ran a frame. A kind that blinks on screen while its count here never drops to 0 was dropped after it was submitted.
		/// </summary>
		private static class DrawCheck
		{
			private const float Seconds = 5f;
			private static int enabled = -1;

			/// <summary>
			/// Only in the editor and development builds, or when the page asks (?ambientDrawCheck=1 in its address): it logs
			/// every few seconds, which is noise in a release build once the blink it was written for is fixed. Read once.
			/// </summary>
			public static bool Enabled
			{
				get
				{
					if (enabled < 0)
					{
						string url = Application.absoluteURL ?? string.Empty;
						enabled = Debug.isDebugBuild || url.IndexOf("ambientDrawCheck=1", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
					}
					return enabled == 1;
				}
			}

			private static int[] least = new int[0];
			private static int[] most = new int[0];
			private static int frame = -1;
			private static int frames;
			private static int missed;
			private static int callsThisFrame;
			private static int fewestCalls = int.MaxValue;
			private static int mostCalls;
			private static float nextLog = -1f;
			private static readonly System.Text.StringBuilder line = new System.Text.StringBuilder(512);

			public static void Watch(List<AmbientInstance>[] lists)
			{
				int now = Time.frameCount;
				if (now == frame)
				{
					callsThisFrame++;
					return;
				}
				if (frame >= 0)
				{
					fewestCalls = Mathf.Min(fewestCalls, callsThisFrame);
					mostCalls = Mathf.Max(mostCalls, callsThisFrame);
					missed += Mathf.Max(0, now - frame - 1);
				}
				frame = now;
				callsThisFrame = 1;
				if (least.Length != lists.Length)
				{
					least = new int[lists.Length];
					most = new int[lists.Length];
					Reset();
				}
				frames++;
				for (int k = 0; k < lists.Length; k++)
				{
					int n = lists[k] != null ? lists[k].Count : 0;
					least[k] = Mathf.Min(least[k], n);
					most[k] = Mathf.Max(most[k], n);
				}
				float t = Time.realtimeSinceStartup;
				if (nextLog < 0f)
				{
					nextLog = t + Seconds;
				}
				if (t < nextLog)
				{
					return;
				}
				nextLog = t + Seconds;
				line.Clear();
				line.Append("[Ambient life] draw check, ").Append(frames).Append(" frames (").Append(missed).Append(" without the hook; hook calls a frame ")
					.Append(fewestCalls == int.MaxValue ? 1 : fewestCalls).Append("..").Append(Mathf.Max(1, mostCalls)).Append("; ")
					.Append(UseIndirect ? "RenderMeshIndirect" : "RenderMeshPrimitives").Append("): fewest..most drawn a frame");
				int shown = 0;
				for (int k = 0; k < lists.Length && k < Kinds.Length; k++)
				{
					if (most[k] > 0)
					{
						line.Append(shown++ == 0 ? " " : ", ").Append(Kinds[k].Name).Append(' ').Append(least[k]).Append("..").Append(most[k]);
					}
				}
				if (shown == 0)
				{
					line.Append(" none");
				}
				Debug.Log(line.ToString());
				Reset();
			}

			private static void Reset()
			{
				for (int k = 0; k < least.Length; k++)
				{
					least[k] = int.MaxValue;
					most[k] = 0;
				}
				frames = 0;
				missed = 0;
				fewestCalls = int.MaxValue;
				mostCalls = 0;
			}
		}

		/// <summary>
		/// Debug (<see cref="AmbientLifeSettings.DebugHighlight"/>): how many animals are drawn and where they are against the
		/// camera's view (in it, above, below, to the sides, behind), per kind, with the nearest in-view one's distance and
		/// on-screen length. Read from Editor.log.
		/// </summary>
		private static void LogWhereTheyAre(Camera camera)
		{
			var sb = new System.Text.StringBuilder();
			sb.Append("[Ambient life] debug at camera ").Append(camera.transform.position.ToString("F0"))
				.Append(" pitch ").Append(camera.transform.eulerAngles.x.ToString("F0")).Append(": ");
			float pixelsPerRadian = camera.pixelHeight / Mathf.Max(1e-3f, camera.fieldOfView * Mathf.Deg2Rad);
			for (int k = 0; k < byKind.Length; k++)
			{
				List<AmbientInstance> list = byKind[k];
				if (list == null || list.Count == 0)
				{
					continue;
				}
				int inView = 0, above = 0, below = 0, behind = 0, sides = 0;
				float nearest = float.MaxValue, pixels = 0f;
				foreach (AmbientInstance a in list)
				{
					Vector3 vp = camera.WorldToViewportPoint(a.Matrix.GetColumn(3));
					if (vp.z <= 0f) { behind++; continue; }
					if (vp.y > 1f) { above++; continue; }
					if (vp.y < 0f) { below++; continue; }
					if (vp.x < 0f || vp.x > 1f) { sides++; continue; }
					inView++;
					if (vp.z < nearest)
					{
						nearest = vp.z;
						pixels = Kinds[k].Length.y / Mathf.Max(0.1f, vp.z) * pixelsPerRadian;
					}
				}
				sb.Append(Kinds[k].Name).Append(' ').Append(list.Count).Append(" drawn: ").Append(inView).Append(" in view");
				if (inView > 0)
				{
					sb.Append(" (nearest ").Append(nearest.ToString("F0")).Append(" m, ").Append(pixels.ToString("F0")).Append(" px long)");
				}
				sb.Append(", ").Append(above).Append(" above, ").Append(below).Append(" below, ").Append(sides).Append(" sides, ").Append(behind).Append(" behind; ");
			}
			Debug.Log(sb.ToString());
		}

		// ── The world ─────────────────────────────────────────────────

		/// <summary>The loaded terrains as the ground, the water over them, and the scene's biomes and climate.</summary>
		private sealed class TerrainWorld : IAmbientWorld
		{
			private readonly List<Terrain> terrains = new List<Terrain>();
			// Each terrain's data, corner and size as of this frame's Refresh (null data: skipped), read once a frame: TryGround
			// is asked for every grounded animal every frame, and reading them from the terrain each time was four engine calls
			// per terrain per ask (terrainData, its size, transform, position) before the one SampleHeight that matters.
			private readonly List<TerrainData> datas = new List<TerrainData>();
			private readonly List<Vector3> origins = new List<Vector3>();
			private readonly List<Vector3> sizes = new List<Vector3>();
			/// <summary>The terrains <see cref="last"/> indexed, so it can be found again in the next frame's list.</summary>
			private readonly List<Terrain> answered = new List<Terrain>();
			/// <summary>Each terrain's data, corner and size when <see cref="terrainsVersion"/> last moved.</summary>
			private readonly List<(TerrainData Data, Vector3 Origin, Vector3 Size)> shapes = new List<(TerrainData, Vector3, Vector3)>();
			private readonly Dictionary<BiomeTemplate, AmbientHabitat> habitats = new Dictionary<BiomeTemplate, AmbientHabitat>();
			/// <summary>The terrain that answered last (an index into <see cref="terrains"/>), tried first; -1 none.</summary>
			private int last = -1;
			private Rect extent;
			private WorldSceneSettings settings;
			/// <summary>
			/// Each tile's holes, read once, a few rows a frame (<see cref="ReadHoles"/>); null where it has none. On a cloud
			/// world they are the open sky between the islands and there is no ground in them at all; anywhere else (a cave's
			/// mouth, a wall's bed) the ground's height still stands for what flies over, and nothing walks there
			/// (<see cref="Hole"/>).
			/// </summary>
			private readonly Dictionary<TerrainData, TerrainHoleMask> holes = new Dictionary<TerrainData, TerrainHoleMask>();
			/// <summary>As of this frame's Refresh, per terrain: its holes (null: none, or not all read yet).</summary>
			private readonly List<TerrainHoleMask> tileHoles = new List<TerrainHoleMask>();
			private int holesVersion;
			private bool cloudWorld;
			private bool seaPresent;
			private float seaMean;

			/// <summary>The placement seed: the name of the scene the terrains belong to.</summary>
			public uint SceneSeed { get; private set; }

			/// <summary>
			/// As of this frame's <see cref="Refresh"/>: the terrains (which and where), the water (SurfaceWater.Version, the sea's
			/// mean), the tiles' holes read so far, a cloud world's open sky and the grass cover (GrassBladeSystem.CoverStamp), so it moves whenever the ground,
			/// water or cover answered for a fixed place could.
			/// </summary>
			public int Stamp { get; private set; }
			private int terrainsVersion;

			/// <summary>
			/// What lives on the scene's planet or moon, from its air (<see cref="AmbientGating.WorldOf"/>): nothing on an
			/// airless one, whatever its biomes are called. A scene with no settings is on the home world.
			/// </summary>
			public AmbientWorld World { get; private set; } = AmbientWorld.Earthly;

			/// <summary>Takes this frame's terrains and sea; false when no terrain is loaded.</summary>
			public bool Refresh()
			{
				Terrain.GetActiveTerrains(terrains);
				bool sameTerrains = terrains.Count == answered.Count;
				for (int i = 0; sameTerrains && i < terrains.Count; i++)
				{
					sameTerrains = ReferenceEquals(terrains[i], answered[i]);
				}
				Terrain lastTerrain = last >= 0 && last < answered.Count ? answered[last] : null;
				last = -1;
				datas.Clear();
				origins.Clear();
				sizes.Clear();
				for (int i = 0; i < terrains.Count; i++)
				{
					Terrain t = terrains[i];
					TerrainData data = t != null ? t.terrainData : null;
					datas.Add(data);
					origins.Add(data != null ? t.transform.position : Vector3.zero);
					sizes.Add(data != null ? data.size : Vector3.zero);
					if (lastTerrain != null && ReferenceEquals(t, lastTerrain))
					{
						last = i;
					}
				}
				answered.Clear();
				answered.AddRange(terrains);
				if (terrains.Count == 0 || terrains[0] == null)
				{
					return false;
				}
				Scene scene = terrains[0].gameObject.scene;
				SceneSeed = SeaLifePlacement.SceneSeed(FishMMO.Shared.SceneNames.Of(scene));
				if (settings == null || settings.gameObject.scene != scene)
				{
					WorldSceneSettings.TryGetForScene(scene, out settings);
					habitats.Clear();
					World = settings != null ? AmbientGating.WorldOf(settings.WorldConditions()) : AmbientWorld.Earthly;
				}
				cloudWorld = SceneCloudWorld.Any;
				extent = default;
				bool first = true;
				for (int i = 0; i < terrains.Count; i++)
				{
					if (datas[i] == null)
					{
						continue;
					}
					Vector3 origin = origins[i];
					Vector3 size = sizes[i];
					if (sameTerrains && i < shapes.Count && (shapes[i].Data != datas[i] || shapes[i].Origin != origin || shapes[i].Size != size))
					{
						sameTerrains = false;
					}
					var r = new Rect(origin.x, origin.z, size.x, size.z);
					extent = first ? r : Rect.MinMaxRect(Mathf.Min(extent.xMin, r.xMin), Mathf.Min(extent.yMin, r.yMin), Mathf.Max(extent.xMax, r.xMax), Mathf.Max(extent.yMax, r.yMax));
					first = false;
				}
				// The sea at its mean level (the water publishes it), so placement never depends on the tide.
				seaPresent = SurfaceWater.TryGetLevel(out float level) && !float.IsInfinity(level);
				if (seaPresent)
				{
					seaMean = Shader.GetGlobalFloat(MeanLevelId);
					if (Mathf.Abs(level - seaMean) > SeaLifePlacement.LowTideMetres + 1f)
					{
						seaMean = level;
					}
				}
				if (!sameTerrains || shapes.Count != terrains.Count)
				{
					terrainsVersion++;
					shapes.Clear();
					for (int i = 0; i < terrains.Count; i++)
					{
						shapes.Add((datas[i], origins[i], sizes[i]));
					}
					ForgetHoles();
				}
				ReadHoles();
				unchecked
				{
					int stamp = terrainsVersion;
					stamp = stamp * 31 + holesVersion;
					stamp = stamp * 31 + SurfaceWater.Version;
					stamp = stamp * 31 + (seaPresent ? seaMean.GetHashCode() : 1);
					stamp = stamp * 31 + (cloudWorld ? 2 : 1);
					stamp = stamp * 31 + GroundCoverQuery.CoverStamp;
					Stamp = stamp;
				}
				return !first;
			}

			public bool Overlaps(float x, float z, float side)
			{
				return x + side > extent.xMin && z + side > extent.yMin && x < extent.xMax && z < extent.yMax;
			}

			public bool TryGround(float x, float z, out float y)
			{
				int i = TileAt(x, z);
				if (i < 0)
				{
					// No terrain here: past the scene's edge or in a corner its round cut leaves empty. A scene's tiles
					// load with it, so this is never "not loaded yet".
					y = float.PositiveInfinity;
					return true;
				}
				y = OverSky(i, x, z) ? float.PositiveInfinity : terrains[i].SampleHeight(new Vector3(x, 0f, z)) + origins[i].y;
				return true;
			}

			/// <summary>The terrain holding (x, z), the last one that answered tried first; -1 none.</summary>
			private int TileAt(float x, float z)
			{
				if (last >= 0 && Contains(last, x, z))
				{
					return last;
				}
				for (int i = 0; i < terrains.Count; i++)
				{
					if (i != last && Contains(i, x, z))
					{
						last = i;
						return i;
					}
				}
				return -1;
			}

			/// <summary>
			/// True over a cloud world's open sky: no ground there, as past the scene's edge, so nothing that walks is put
			/// in the air between the islands (where the heightmap holds its islands' rim heights).
			/// </summary>
			private bool OverSky(int i, float x, float z)
			{
				TerrainHoleMask mask = cloudWorld ? tileHoles[i] : null;
				if (mask == null)
				{
					return false;
				}
				Vector3 origin = origins[i];
				Vector3 size = sizes[i];
				return mask.HoleAt((x - origin.x) / size.x, (z - origin.z) / size.z);
			}

			public bool AnyHoles { get; private set; }

			/// <summary>
			/// Whether every tile's holes have been read, a few frames after it loads: nothing is placed before, or a cell would
			/// depend on which tile was read first.
			/// </summary>
			public bool HolesRead { get; private set; }

			/// <summary>Within a plant's margin of a hole (<see cref="TerrainHoleMask.PlantClearMetres"/>): where the grass stops, so do they.</summary>
			public bool Hole(float x, float z)
			{
				if (!AnyHoles)
				{
					return false;
				}
				int i = TileAt(x, z);
				TerrainHoleMask mask = i >= 0 ? tileHoles[i] : null;
				if (mask == null)
				{
					return false;
				}
				Vector3 origin = origins[i];
				Vector3 size = sizes[i];
				return mask.HoleWithin((x - origin.x) / size.x, (z - origin.z) / size.z, TerrainHoleMask.PlantClearMetres);
			}

			/// <summary>Strips of a tile's holes read a frame (<see cref="TerrainHoleMask.StripRows"/> rows each).</summary>
			private const int HoleStripsPerFrame = 4;

			/// <summary>Reads on at the tiles' holes, a few strips a frame, and lists each terrain's for this frame.</summary>
			private void ReadHoles()
			{
				tileHoles.Clear();
				AnyHoles = false;
				HolesRead = true;
				int strips = HoleStripsPerFrame;
				for (int i = 0; i < datas.Count; i++)
				{
					TerrainData data = datas[i];
					TerrainHoleMask mask = null;
					bool read = true;
					if (data != null)
					{
						if (!holes.TryGetValue(data, out mask))
						{
							mask = new TerrainHoleMask(data);
							holes[data] = mask;
						}
						if (mask != null && !mask.Complete)
						{
							while (strips > 0 && !mask.Complete)
							{
								mask.ReadStrip(data);
								strips--;
							}
							read = mask.Complete;
							if (read)
							{
								holesVersion++;
								if (!mask.Any)
								{
									mask = null;
									holes[data] = null;
								}
							}
						}
					}
					tileHoles.Add(read ? mask : null);
					HolesRead &= read;
					AnyHoles |= read && mask != null;
				}
			}

			private static readonly List<TerrainData> goneTiles = new List<TerrainData>();

			/// <summary>Lets go of the holes of tiles no longer loaded, once the terrains have changed.</summary>
			private void ForgetHoles()
			{
				goneTiles.Clear();
				foreach (KeyValuePair<TerrainData, TerrainHoleMask> held in holes)
				{
					if (!datas.Contains(held.Key))
					{
						goneTiles.Add(held.Key);
					}
				}
				foreach (TerrainData gone in goneTiles)
				{
					holes.Remove(gone);
				}
				goneTiles.Clear();
			}

			/// <summary>Whether terrain <paramref name="i"/> (as this frame's Refresh read it, and still alive) holds (x, z).</summary>
			private bool Contains(int i, float x, float z)
			{
				if (datas[i] == null || terrains[i] == null)
				{
					return false;
				}
				Vector3 origin = origins[i];
				Vector3 size = sizes[i];
				return x >= origin.x && z >= origin.z && x <= origin.x + size.x && z <= origin.z + size.z;
			}

			public float WaterAt(float x, float z, out bool sea)
			{
				float inland = SurfaceWater.TryGetInlandSurfaceAt(x, z, out float lake, out bool lava) ? lake : float.NegativeInfinity;
				float level = seaPresent ? seaMean : float.NegativeInfinity;
				// Inland lava is no fresh water: nothing paddles on it or comes to drink, as by a lava sea.
				sea = seaPresent && level >= inland || lava && inland > level;
				return Mathf.Max(level, inland);
			}

			public float LiveWaterAt(float x, float z)
			{
				return SurfaceWater.TryGetSurfaceAt(x, z, out float level) ? level : float.NegativeInfinity;
			}

			/// <summary>The blade grass standing there (GrassBladeSystem's cover map), for open-ground foraging.</summary>
			public float CoverAt(float x, float z) => GroundCoverQuery.CoverAt(x, z);

			/// <summary>Whether the scene's biome looks are built and switched on (<see cref="FloraPaletteMap"/>).</summary>
			public bool LooksAvailable => FloraPaletteMap.Enabled && FloraPaletteMap.LookAt(Vector3.zero, out _);

			/// <summary>The looks of the biome at a place: the same the grass and flowers there are drawn in.</summary>
			public bool LookAt(Vector3 position, out BiomeLooks.Look look)
			{
				look = null;
				return FloraPaletteMap.Enabled && FloraPaletteMap.LookAt(position, out look);
			}

			/// <summary>Metres past a point of interest's radius its people's (or its ruins') animals still count as at home.</summary>
			private const float SiteMargin = 30f;

			/// <summary>The country from the biome (<see cref="GroundHabitat"/>), with what a point of interest standing there adds.</summary>
			public void Habitat(Vector3 position, out AmbientHabitat habitat, out float temperature)
			{
				GroundHabitat(position, out habitat, out temperature);
				if ((habitat & (AmbientHabitat.Barren | AmbientHabitat.Ice)) == 0 && SceneSiteEmitters.SiteAt(position, SiteMargin, out PointOfInterestKindInfo site))
				{
					habitat |= AmbientGating.HabitatOfSite(site.Group, site.Traits);
				}
			}

			public void CaveHabitat(Vector3 position, out AmbientHabitat habitat, out float temperature)
			{
				Habitat(position, out habitat, out temperature);
				ScenePlacementClimate placement = settings != null ? settings.PlacementClimate() : null;
				if (placement != null && placement.Generated)
				{
					ClimateSample sample = placement.SampleAt(position, out _);
					temperature = AmbientCaveLife.CaveAir(sample.Temperature, sample.WarmestSeason, sample.SeasonKnown, sample.Humidity);
				}
			}

			private void GroundHabitat(Vector3 position, out AmbientHabitat habitat, out float temperature)
			{
				temperature = AmbientLifeCatalogue.Celsius(15f);
				float humidity = 0f;
				ScenePlacementClimate placement = settings != null ? settings.PlacementClimate() : null;
				bool climate = placement != null && placement.Generated;
				if (climate)
				{
					// The climate the ground was painted from, without the weather's offsets: placement must not
					// depend on the hour it is first seen.
					ClimateSample sample = placement.SampleAt(position, out _);
					temperature = sample.Temperature;
					humidity = sample.Humidity;
				}
				SceneBiomeMap map = settings != null ? settings.BiomeMap() : null;
				BiomeTemplate template = map != null ? map.Sample(position) : null;
				if (template == null)
				{
					// A hand-made scene with no biome map: ordinary temperate country with people in it.
					habitat = climate ? AmbientGating.HabitatOfClimate(temperature, humidity) : AmbientHabitat.Grassland | AmbientHabitat.Woodland | AmbientHabitat.Farmland | AmbientHabitat.Settlement;
					return;
				}
				if (!habitats.TryGetValue(template, out habitat))
				{
					habitat = AmbientGating.HabitatOfTemplate(template);
					habitats[template] = habitat;
				}
				if (habitat == AmbientHabitat.None)
				{
					habitat = AmbientGating.HabitatOfClimate(temperature, humidity);
				}
			}
		}
	}
}
