#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A dungeon put together from its kits' prefabs to be looked at, just as the game does it. Nothing of it is saved. Take it
	/// down with <see cref="Dispose"/>.
	/// </summary>
	public sealed class DungeonPreview : IDisposable
	{
		private const string ObjectName = "Dungeon Preview";

		public readonly DungeonPlan Plan;
		public readonly DungeonBuild Build;
		/// <summary>Why a player could not finish it, in plain words; empty when everything is where it has to be.</summary>
		public readonly List<string> Faults;
		/// <summary>How many times larger than usual it stands.</summary>
		public readonly float Scale;
		/// <summary>Who stands beside a player in the entrance room and in the boss's, to judge the size by.</summary>
		public DungeonGuest Living, Boss;
		/// <summary>Its entrance as it looks from outside, unsaved, its opening at the origin and facing +z; it is this preview's from now on.</summary>
		public GameObject Entrance;
		private readonly DungeonLayout layout;
		private DungeonBuilding building;
		private Material playerPaint, guestPaint;
		private readonly List<GameObject> figures = new List<GameObject>();

		/// <param name="kits">In the order the plan counts them.</param>
		/// <param name="build">Its pieces, when they are laid already.</param>
		public DungeonPreview(DungeonPlan plan, List<DungeonKit> kits, DungeonBuild build = null)
		{
			Plan = plan;
			Scale = DungeonScale.Of(plan.Settings);
			Build = build ?? DungeonPlacer.Place(plan, DungeonKit.Snapshot(kits));
			Faults = DungeonProof.Check(Build);
			layout = ScriptableObject.CreateInstance<DungeonLayout>();
			layout.name = ObjectName;
			layout.hideFlags = HideFlags.DontSave;
			layout.SetKits(kits);
			layout.PlanBytes = DungeonPlanCodec.Write(plan);
			layout.Pack(Build.Pieces);
		}

		public DungeonBuilding Building => building;

		/// <summary>The box all of it lies in, from the grid's corner, metres as it stands.</summary>
		public Bounds Bounds
		{
			get
			{
				var size = new Vector3(Plan.SizeX * DungeonPlan.CellSize, Plan.SizeY * DungeonPlan.StoreyHeight, Plan.SizeZ * DungeonPlan.CellSize);
				return new Bounds(size * (0.5f * Scale), size * Scale);
			}
		}

		/// <summary>How it came out, in a line.</summary>
		public string Words => Faults.Count == 0
			? $"Built from {Build.Pieces.Count.ToString("N0", CultureInfo.InvariantCulture)} real pieces: every key, lever and door is where a player needs it"
			: string.Join(" ", Faults);

		/// <summary>Who the figures in it are, in a line.</summary>
		public string Figures
		{
			get
			{
				string words = $"Blue: a player, {DungeonSizes.Metres(DungeonSizes.Player)} m.";
				DungeonGuest boss = Boss.Known ? Boss : Living;
				if (Living.Known)
				{
					words += Living.Name == boss.Name ? $" Orange: {Living.Words}." : $" Orange: {Living.Words} at the entrance, {boss.Words} with the boss.";
				}
				else if (boss.Known)
				{
					words += $" Orange: {boss.Words}.";
				}
				return words;
			}
		}

		/// <summary>Stands it up whole, in the active scene.</summary>
		/// <param name="move">Takes it to another scene before it is built: what is moved later is switched off and on, and its meshes are gone.</param>
		public GameObject Stand(Vector3 origin, Action<GameObject> move = null)
		{
			GameObject shown = StandUp(origin, move);
			building.SettleAll();
			// Seen from so far that all of it is in view, its rooms would be too small on the screen to be drawn.
			foreach (LODGroup levels in shown.GetComponentsInChildren<LODGroup>(true))
			{
				LOD[] each = levels.GetLODs();
				for (int i = 1; i < each.Length; i++)
				{
					foreach (Renderer coarser in each[i].renderers)
					{
						if (coarser != null && Array.IndexOf(each[0].renderers, coarser) < 0)
						{
							coarser.enabled = false;
						}
					}
				}
				levels.enabled = false;
			}
			StandFigures(shown.transform);
			StandEntrance(shown.transform);
			return shown;
		}

		/// <summary>Stands it up as players see it, in the active scene: with its air, its far shapes, and nobody in it.</summary>
		public GameObject StandToFilm(Vector3 origin) => StandUp(origin, null);

		private GameObject StandUp(Vector3 origin, Action<GameObject> move)
		{
			var shown = new GameObject(ObjectName) { hideFlags = HideFlags.DontSave };
			// Off until it knows what to build.
			shown.SetActive(false);
			shown.transform.position = origin;
			shown.transform.localScale = Vector3.one * Scale;
			building = shown.AddComponent<DungeonBuilding>();
			building.Design = layout;
			if (move != null)
			{
				// A picture of all of it: from so far off its own air would hide it.
				building.Plain = true;
				move(shown);
			}
			shown.SetActive(true);
			building.Raise(true);
			return shown;
		}

		// ── Who stands in it ──────────────────────────────────────────

		/// <summary>Leaves out the figures on floors higher than one.</summary>
		public void ShowFigures(int highest)
		{
			foreach (GameObject figure in figures)
			{
				if (figure != null)
				{
					figure.SetActive(Mathf.FloorToInt((figure.transform.localPosition.y + 0.1f) / DungeonPlan.StoreyHeight) <= highest);
				}
			}
		}

		private void StandFigures(Transform parent)
		{
			var player = new DungeonGuest("Player", DungeonSizes.Player);
			foreach (DungeonMark mark in Build.Marks)
			{
				if (mark.Index == 0 && (mark.Kind == DungeonMarkKind.Arrive || mark.Kind == DungeonMarkKind.Boss))
				{
					bool atBoss = mark.Kind == DungeonMarkKind.Boss;
					DungeonGuest guest = atBoss && Boss.Known ? Boss : Living;
					Vector3 across = Vector3.Cross(Vector3.up, mark.Facing).normalized;
					float apart = guest.Known ? (guest.Width + player.Width) * 0.5f + 0.4f : 0f;
					// The larger one where the game puts one, the player beside it.
					if (guest.Known)
					{
						Figure(parent, guest, mark.Position, ref guestPaint, new Color(0.95f, 0.55f, 0.2f));
					}
					Figure(parent, player, mark.Position + across * (apart / Scale), ref playerPaint, new Color(0.35f, 0.65f, 1f));
				}
			}
		}

		/// <summary>A plain body as high and as wide as somebody is, its feet at a point of the dungeon.</summary>
		private void Figure(Transform parent, DungeonGuest guest, Vector3 feet, ref Material paint, Color colour)
		{
			if (paint == null)
			{
				paint = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave, color = colour };
			}
			var figure = new GameObject(guest.Name) { hideFlags = HideFlags.DontSave };
			figures.Add(figure);
			figure.transform.SetParent(parent, false);
			figure.transform.localPosition = feet;
			// Real metres, however large the dungeon is.
			figure.transform.localScale = Vector3.one / Scale;
			float head = Mathf.Min(guest.Height * 0.2f, guest.Width);
			Part(PrimitiveType.Capsule, new Vector3(0f, (guest.Height - head) * 0.5f, 0f), new Vector3(guest.Width, (guest.Height - head) * 0.5f, guest.Width), paint);
			Part(PrimitiveType.Sphere, new Vector3(0f, guest.Height - head * 0.5f, 0f), Vector3.one * head, paint);

			void Part(PrimitiveType kind, Vector3 at, Vector3 size, Material worn)
			{
				GameObject part = GameObject.CreatePrimitive(kind);
				part.hideFlags = HideFlags.DontSave;
				UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
				part.transform.SetParent(figure.transform, false);
				part.transform.localPosition = at;
				part.transform.localScale = size;
				part.GetComponent<MeshRenderer>().sharedMaterial = worn;
			}
		}

		/// <summary>The entrance outside the wall of the first room, where its way out is.</summary>
		private void StandEntrance(Transform parent)
		{
			if (Entrance == null)
			{
				return;
			}
			foreach (DungeonMark mark in Build.Marks)
			{
				if (mark.Kind == DungeonMarkKind.WayOut && mark.Index == 0)
				{
					Vector3 outward = -new Vector3(mark.Facing.x, 0f, mark.Facing.z).normalized;
					Entrance.transform.SetParent(parent, false);
					Entrance.transform.localPosition = mark.Position + outward * DungeonPlan.CellSize;
					Entrance.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
					// It is made as large as its dungeon already.
					Entrance.transform.localScale = Vector3.one / Scale;
					return;
				}
			}
		}

		public void Dispose()
		{
			if (Entrance != null)
			{
				UnityEngine.Object.DestroyImmediate(Entrance);
			}
			TakeDown(building);
			building = null;
			UnityEngine.Object.DestroyImmediate(playerPaint);
			UnityEngine.Object.DestroyImmediate(guestPaint);
			if (layout != null)
			{
				UnityEngine.Object.DestroyImmediate(layout);
			}
		}

		private static void TakeDown(DungeonBuilding stood)
		{
			if (stood != null)
			{
				stood.Lower();
				UnityEngine.Object.DestroyImmediate(stood.gameObject);
			}
		}

		// ── In the Scene view ─────────────────────────────────────────

		/// <summary>Whether one stands in an open scene.</summary>
		public static bool InScene => Standing().Count > 0;

		/// <summary>Stands it in the open scene, in place of the last one, and looks at it.</summary>
		public void ShowInScene()
		{
			ClearScene();
			GameObject shown = Stand(Vector3.zero);
			SceneView view = SceneView.lastActiveSceneView;
			if (view != null)
			{
				Bounds bounds = Bounds;
				view.Frame(new Bounds(shown.transform.position + bounds.center, bounds.size), false);
				view.Focus();
			}
		}

		/// <summary>Takes the one in the open scenes away. It is never saved with them.</summary>
		public static void ClearScene()
		{
			foreach (DungeonBuilding stood in Standing())
			{
				DungeonLayout shown = stood.Layout;
				TakeDown(stood);
				if (shown != null)
				{
					UnityEngine.Object.DestroyImmediate(shown);
				}
			}
		}

		private static List<DungeonBuilding> Standing()
		{
			var found = new List<DungeonBuilding>();
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				Scene scene = SceneManager.GetSceneAt(i);
				if (!scene.isLoaded)
				{
					continue;
				}
				foreach (GameObject root in scene.GetRootGameObjects())
				{
					if (root.name == ObjectName && root.TryGetComponent(out DungeonBuilding stood))
					{
						found.Add(stood);
					}
				}
			}
			return found;
		}
	}
}
#endif
