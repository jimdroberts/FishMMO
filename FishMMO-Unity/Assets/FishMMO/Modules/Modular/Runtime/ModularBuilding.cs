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

		/// <summary>
		/// Set before it is woken: nothing solid stands until <see cref="StandMore"/> has been called often enough. For a server
		/// that is being played on, and only where nobody can be yet.
		/// </summary>
		public bool Slowly { get; set; }

		/// <summary>The building's meshes and boxes while it stands, else null.</summary>
		public ModularShape Shape => shared?.Shape;

		/// <summary>True once everything that is seen is there.</summary>
		public bool Complete => look != null;

		/// <summary>Raised once everything that is seen is there.</summary>
		public event Action<ModularBuilding> Completed;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics() => shapes.Clear();

		protected virtual void Awake()
		{
			if (Application.isPlaying)
			{
				Raise();
			}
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
			if (!shapes.TryGetValue(Design, out shared))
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

		/// <summary>Takes the building down; its meshes go with the last copy.</summary>
		public void Lower()
		{
			standing = null;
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

		protected virtual void Update()
		{
			if (shared != null && look == null && standing == null)
			{
				Finish(false);
			}
		}

		private void Finish(bool whole)
		{
#if UNITY_SERVER && !UNITY_EDITOR
			enabled = false;
#else
			if (look != null || shared == null)
			{
				return;
			}
			shared.Work ??= shared.Shape.BuildLook();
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
				IEnumerator<int> work = of.SolidWork ??= slowly ? of.Shape.BuildSolidSlowly() : of.Shape.BuildSolidSteps(false);
				while (work.MoveNext())
				{
					yield return work.Current;
				}
				of.Solid = true;
				of.SolidWork = null;
			}
			solid = Child("Solid");
			solid.layer = SolidLayer;
			foreach (ModularShape.Block block in shared.Shape.Blocks)
			{
				BoxCollider box = solid.AddComponent<BoxCollider>();
				box.center = (block.Low + block.High) * 0.5f;
				box.size = block.High - block.Low;
				yield return 0;
			}
			foreach (ModularShape.Slope slope in shared.Shape.Slopes)
			{
				var ramp = new GameObject("Ramp") { layer = SolidLayer, hideFlags = solid.hideFlags };
				ramp.transform.SetParent(solid.transform, false);
				ramp.transform.localPosition = slope.Centre;
				ramp.transform.localRotation = slope.Turn;
				ramp.AddComponent<BoxCollider>().size = slope.Size;
				yield return 0;
			}
			foreach (Mesh shell in shared.Shape.Shells)
			{
				solid.AddComponent<MeshCollider>().sharedMesh = shell;
				yield return 0;
			}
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
				host.AddComponent<MeshFilter>().sharedMesh = drawn.Mesh;
				MeshRenderer renderer = host.AddComponent<MeshRenderer>();
				renderer.sharedMaterials = drawn.Materials;
				renderer.lightProbeUsage = LightProbeUsage.Off;
				renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				renderer.shadowCastingMode = Design.CastsShadow(drawn.Group) ? ShadowCastingMode.On : ShadowCastingMode.Off;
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
			foreach (ModularPiece piece in shape.Loose)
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
			OnLookStood(look);
		}

		/// <summary>Everything that is seen has just been stood under <paramref name="root"/>.</summary>
		protected virtual void OnLookStood(GameObject root)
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
