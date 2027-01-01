using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Shared.Modular
{
	/// <summary>
	/// A building standing in a scene: puts its <see cref="Design"/> together when it is loaded. What is solid is there at
	/// once, on the server and on the client; what is seen follows over the next frames, on the client only. Copies of one
	/// design share their meshes.
	/// </summary>
	[ExecuteAlways, DisallowMultipleComponent]
	public class ModularBuilding : MonoBehaviour
	{
		[Tooltip("The kits and the list of pieces it is built from.")]
		public ModularDesign Design;
		[Tooltip("The layer of what is solid.")]
		public int SolidLayer;
		[Tooltip("Only to be looked at from afar: nothing of it is solid.")]
		public bool Hollow;

		private sealed class Shared
		{
			public ModularShape Shape;
			public IEnumerator<int> Work, SolidWork;
			public bool Solid, Seen;
			public int Uses;
		}

		private static readonly Dictionary<ModularDesign, Shared> shapes = new Dictionary<ModularDesign, Shared>();

		private ModularDesign raised;
		private Shared shared;
		private GameObject solid, look;
		private IEnumerator<int> standing;
		private ModularStream stream;
		/// <summary>For one that is <see cref="Unseen"/>: all of it that is wanted stands.</summary>
		private bool finished;

		/// <summary>
		/// Set before it is woken: nothing solid stands until <see cref="StandMore"/> has been called often enough, so nobody is held
		/// up meanwhile. Only where nobody can be yet.
		/// </summary>
		public bool Slowly { get; set; }

		/// <summary>Set before it is woken: all that is solid stands, wherever anybody is. For a server, on which many are in many places.</summary>
		public bool Entire { get; set; }

		/// <summary>
		/// Set before it is woken: nobody looks at it here, so nothing that is seen is made. A server's always is. It stays switched
		/// on: what a kind of building stands up besides (lifts, water) lives as long as it is enabled.
		/// </summary>
		internal bool Unseen { get; set; }
#if UNITY_SERVER && !UNITY_EDITOR
			= true;
#endif

		/// <summary>The building's meshes and boxes while it stands, else null.</summary>
		public ModularShape Shape => shared?.Shape;

		/// <summary>True once everything that is seen is there; of a very large building, what is near enough to matter.</summary>
		public bool Complete => look != null && (stream == null || stream.Ready);

		/// <summary>What brings the parts of a very large building when somebody comes near, or null for one that stands whole.</summary>
		public ModularStream Stream => stream;

		/// <summary>Raised once everything that is seen is there.</summary>
		public event Action<ModularBuilding> Completed;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			shapes.Clear();
			Rising.Clear();
		}

		protected virtual void Awake()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			if (Unseen && !Entire && !Hollow && Design != null && Design.Parts != null)
			{
				RaiseForAll();
				return;
			}
			Raise();
		}

		/// <summary>
		/// Very large buildings saved in a scene that a server has loaded and nobody stands up yet: whoever takes one from here calls
		/// <see cref="StandMore"/> until it stands, and lets nobody into its scene before.
		/// </summary>
		public static readonly List<ModularBuilding> Rising = new List<ModularBuilding>();

		/// <summary>
		/// On a server: there is no one player whose surroundings would do, so all that is solid stands, and a little at a time
		/// because others are playing meanwhile.
		/// </summary>
		internal void RaiseForAll()
		{
			Entire = true;
			Slowly = true;
			Raise();
			Rising.Add(this);
		}

		protected virtual void OnEnable()
		{
			// In the editor it is a preview, made anew whenever scripts reload.
			if (!Application.isPlaying && !Application.isBatchMode)
			{
				Raise();
			}
		}

		protected virtual void OnDestroy() => Lower();

		protected virtual void OnDisable()
		{
			if (!Application.isPlaying)
			{
				Lower();
			}
		}

		/// <summary>Stands the building up; what is seen comes over the next frames unless <paramref name="whole"/>.</summary>
		public void Raise(bool whole = false)
		{
			if (raised == Design && shared != null)
			{
				while (whole && !StandMore(1000.0))
				{
					Thread.Sleep(0);
				}
				if (standing == null)
				{
					Finish(whole);
				}
				return;
			}
			Lower();
			if (Design == null)
			{
				return;
			}
			raised = Design;
			// The parts of a very large one go with its own player: nothing of it is shared.
			if (Design.Parts != null)
			{
				shared = new Shared { Shape = new ModularShape(Design) };
			}
			else if (!shapes.TryGetValue(Design, out shared))
			{
				shapes.Add(Design, shared = new Shared { Shape = new ModularShape(Design) });
			}
			shared.Uses++;
			if (!Hollow)
			{
				standing = StandSolid(shared, Slowly && !whole);
				if (Slowly && !whole)
				{
					return;
				}
				while (standing.MoveNext())
				{
					if (standing.Current == ModularShape.Waiting)
					{
						Thread.Sleep(0);
					}
				}
				standing = null;
			}
			Finish(whole || !Application.isPlaying);
		}

		/// <summary>
		/// Goes on standing up what is solid, for about this long; true once all of it is there. Only does something for a
		/// building raised <see cref="Slowly"/>.
		/// </summary>
		public bool StandMore(double milliseconds)
		{
			if (standing == null)
			{
				return true;
			}
			long until = Stopwatch.GetTimestamp() + (long)(milliseconds * 0.001 * Stopwatch.Frequency);
			do
			{
				if (!standing.MoveNext())
				{
					standing = null;
					Finish(!Application.isPlaying);
					return true;
				}
			}
			while (standing.Current != ModularShape.Waiting && Stopwatch.GetTimestamp() < until);
			return false;
		}

		/// <summary>
		/// All that is solid stands and nobody will ask for it again: lets go of what it was made from. Only for one whose
		/// <see cref="Design"/> no other building will be raised from.
		/// </summary>
		public void Rest()
		{
			if (shared != null && standing == null && stream == null && (shared.Seen || finished))
			{
				shared.Shape.Rest();
			}
		}

		/// <summary>Takes the building down; its meshes go with the last copy.</summary>
		public void Lower()
		{
			Rising.Remove(this);
			standing = null;
			finished = false;
			stream?.Release();
			stream = null;
			Drop(ref solid);
			Drop(ref look);
			if (shared != null && --shared.Uses <= 0)
			{
				shared.Shape.Release();
				if (shapes.TryGetValue(raised, out Shared known) && known == shared)
				{
					shapes.Remove(raised);
				}
			}
			shared = null;
			raised = null;
		}

		/// <summary>Builds it again after its design or its kits changed.</summary>
		public void Refresh()
		{
			Lower();
			Raise(true);
		}

#if !UNITY_SERVER || UNITY_EDITOR
		protected virtual void Update()
		{
			if (stream != null)
			{
				Follow(Application.isPlaying ? 3.0 : 12.0);
				return;
			}
			if (shared != null && look == null && standing == null && !finished)
			{
				Finish(false);
			}
		}
#endif

		private void Finish(bool whole)
		{
			if (Unseen)
			{
				finished = true;
				// All that was wanted of the kits' own meshes stands now.
				ModularPrefab.Forget();
				return;
			}
#if !UNITY_SERVER || UNITY_EDITOR
			if (look != null || shared == null)
			{
				return;
			}
			if (Design.Parts != null)
			{
				look = Child("Look");
				if (solid == null)
				{
					solid = Child("Solid");
					solid.layer = SolidLayer;
				}
				stream = new ModularStream(shared.Shape, Design, look.transform, Part ? solid.transform : null, SolidLayer, OnPartStood);
				StandLoose();
				OnLookStood(look);
				return;
			}
			shared.Work ??= shared.Shape.BuildLook(true);
			// One mesh a frame for all the copies together would starve the later ones; each copy pushes the same work on.
			bool more = shared.Work.MoveNext();
			while (whole && more)
			{
				if (shared.Work.Current == ModularShape.Waiting)
				{
					Thread.Sleep(0);
				}
				more = shared.Work.MoveNext();
			}
			if (!more)
			{
				shared.Seen = true;
				ForgetPrefabs();
				StandLook();
				Completed?.Invoke(this);
			}
#endif
		}

		/// <summary>Whether what is grown and solid comes part by part as well: only for a player's own copy. A server's stands whole, and so does one that is looked at in the editor.</summary>
		private bool Part => !Hollow && !Entire && Application.isPlaying && Design.Parts != null;

		/// <summary>Where the camera and the player are, in the world; false when there is nobody.</summary>
		protected virtual bool Focus(out Vector3 eye, out Vector3 body)
		{
			Camera camera = Camera.main;
#if UNITY_EDITOR
			if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
			{
				camera = UnityEditor.SceneView.lastActiveSceneView.camera;
			}
#endif
			eye = body = camera != null ? camera.transform.position : transform.position;
			return camera != null;
		}

		private void Follow(double milliseconds)
		{
			if (!Focus(out Vector3 eye, out Vector3 body))
			{
				return;
			}
			bool before = stream.Ready;
			stream.Step(transform.InverseTransformPoint(eye), transform.InverseTransformPoint(body), milliseconds);
			if (!before && stream.Ready)
			{
				Completed?.Invoke(this);
			}
		}

		/// <summary>Brings at once all that belongs round a camera there, for a picture.</summary>
		public void Settle(Vector3 eye)
		{
			Vector3 at = transform.InverseTransformPoint(eye);
			if (stream != null)
			{
				stream.Patient = false;
			}
			while (stream != null && stream.Step(at, at, 1000.0))
			{
				Thread.Sleep(0);
			}
		}

		/// <summary>Brings all of it, as it looks from afar, for somebody who looks at the whole.</summary>
		public void SettleAll()
		{
			if (stream != null)
			{
				stream.Whole = true;
			}
			Settle(transform.position + Vector3.up * 1e5f);
		}

		/// <summary>Shows of a very large building only some parts; false when it is not one, and nothing was done.</summary>
		public bool ShowParts(System.Predicate<ModularPart> wanted)
		{
			stream?.Show(wanted);
			return stream != null;
		}

		/// <summary>Lets go of the arrays read from the kits once no building is still being put together.</summary>
		private static void ForgetPrefabs()
		{
			foreach (Shared other in shapes.Values)
			{
				if (!other.Seen)
				{
					return;
				}
			}
			ModularPrefab.Forget();
		}

		private GameObject Child(string childName)
		{
			var child = new GameObject(childName) { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave | HideFlags.NotEditable };
			child.transform.SetParent(transform, false);
			return child;
		}

		private IEnumerator<int> StandSolid(Shared of, bool slowly)
		{
			if (!of.Solid)
			{
				// Copies raised meanwhile push the same work on.
				IEnumerator<int> work = of.SolidWork ??= slowly ? of.Shape.BuildSolidSlowly(!Part) : of.Shape.BuildSolidSteps(false, !Part);
				while (work.MoveNext())
				{
					yield return work.Current;
				}
				of.Solid = true;
				of.SolidWork = null;
			}
			solid = Child("Solid");
			solid.layer = SolidLayer;
			if (Part)
			{
				// They come with the player, like all that is solid there (ModularStream).
				yield break;
			}
			foreach (ModularShape.Block block in shared.Shape.Blocks)
			{
				StandBlock(solid, block);
				yield return 0;
			}
			foreach (ModularShape.Slope slope in shared.Shape.Slopes)
			{
				StandSlope(solid, slope);
				yield return 0;
			}
			foreach (Mesh shell in shared.Shape.Shells)
			{
				solid.AddComponent<MeshCollider>().sharedMesh = shell;
				yield return 0;
			}
		}

		internal static void StandBlock(GameObject on, in ModularShape.Block block)
		{
			BoxCollider box = on.AddComponent<BoxCollider>();
			box.center = (block.Low + block.High) * 0.5f;
			box.size = block.High - block.Low;
		}

		internal static void StandSlope(GameObject on, in ModularShape.Slope slope)
		{
			var ramp = new GameObject("Ramp") { layer = on.layer, hideFlags = on.hideFlags };
			ramp.transform.SetParent(on.transform, false);
			ramp.transform.localPosition = slope.Centre;
			ramp.transform.localRotation = slope.Turn;
			ramp.AddComponent<BoxCollider>().size = slope.Size;
		}

		private void StandLook()
		{
			look = Child("Look");
			ModularShape shape = shared.Shape;
			var groups = new SortedDictionary<int, List<Renderer>[]>();
			foreach (ModularShape.Drawn drawn in shape.Meshes)
			{
				var host = new GameObject(drawn.Mesh.name) { layer = gameObject.layer, hideFlags = look.hideFlags };
				host.transform.SetParent(look.transform, false);
				drawn.Stand(host.transform);
				host.AddComponent<MeshFilter>().sharedMesh = drawn.Mesh;
				MeshRenderer renderer = host.AddComponent<MeshRenderer>();
				Dress(renderer, drawn, Design.CastsShadow(drawn.Group));
				if (!groups.TryGetValue(drawn.Group, out List<Renderer>[] renderers))
				{
					groups.Add(drawn.Group, renderers = new List<Renderer>[shape.LevelCount]);
				}
				(renderers[drawn.Level] ??= new List<Renderer>()).Add(renderer);
			}
			if (shape.LevelCount > 1)
			{
				// Each group by itself: the room one stands in is near while the far end of the building is not.
				float[] heights = Design.LevelHeights;
				foreach (KeyValuePair<int, List<Renderer>[]> group in groups)
				{
					var lods = new LOD[shape.LevelCount];
					for (int i = 0; i < lods.Length; i++)
					{
						lods[i] = new LOD(heights[i], group.Value[i] != null ? group.Value[i].ToArray() : Array.Empty<Renderer>());
					}
					var host = new GameObject($"Levels {group.Key}") { layer = gameObject.layer, hideFlags = look.hideFlags };
					host.transform.SetParent(look.transform, false);
					LODGroup graded = host.AddComponent<LODGroup>();
					graded.SetLODs(lods);
					graded.RecalculateBounds();
				}
			}
			StandLoose();
			OnLookStood(look);
		}

		internal static void Dress(MeshRenderer renderer, in ModularShape.Drawn drawn, bool shadow)
		{
			renderer.sharedMaterials = drawn.Materials;
			renderer.lightProbeUsage = LightProbeUsage.Off;
			renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
		}

		private void StandLoose()
		{
			foreach (ModularPiece piece in shared.Shape.Loose)
			{
				ModularKit kit = Design.KitOf(piece);
				GameObject prefab = Design.PrefabOf(piece);
				if (prefab == null)
				{
					continue;
				}
				GameObject stood = Instantiate(prefab, look.transform);
				stood.hideFlags = look.hideFlags;
				stood.transform.localPosition = piece.Position;
				stood.transform.localRotation = Quaternion.Euler(0f, piece.Yaw, 0f);
				stood.transform.localScale = piece.Scale;
				foreach (Renderer renderer in stood.GetComponentsInChildren<Renderer>(true))
				{
					Material[] materials = renderer.sharedMaterials;
					for (int i = 0; i < materials.Length; i++)
					{
						materials[i] = materials[i] != null ? Design.Dress(kit, materials[i]) : null;
					}
					renderer.sharedMaterials = materials;
				}
			}
		}

		/// <summary>Everything that is seen has just been stood under <paramref name="root"/>.</summary>
		protected virtual void OnLookStood(GameObject root)
		{
		}

		/// <summary>A mesh of a very large building has just come.</summary>
		protected virtual void OnPartStood(int group, Renderer renderer)
		{
		}

		private static void Drop(ref GameObject made)
		{
			if (made != null)
			{
				ModularShape.Destroy(made);
				made = null;
			}
		}
	}
}
