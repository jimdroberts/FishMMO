using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// In the scene of a random dungeon: says which design it is and holds the dungeon once it is made. The scene itself is
	/// empty but for a small floor, where a character stands for the moment between two places.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class RandomDungeonHost : MonoBehaviour, ISteppedGround
	{
		public RandomDungeonDesign Design;

		private static readonly List<RandomDungeonHost> open = new List<RandomDungeonHost>();

		/// <summary>A random dungeon's scene has been loaded; nothing stands in it yet.</summary>
		public static event Action<RandomDungeonHost> Opened;
		/// <summary>A random dungeon's scene is being unloaded.</summary>
		public static event Action<RandomDungeonHost> Closed;

		public static IReadOnlyList<RandomDungeonHost> Open => open;

		/// <summary>The dungeon that stands here, or null.</summary>
		public RandomDungeon Dungeon { get; private set; }
		public DungeonBuilding Building { get; private set; }
		/// <summary>Where the corner of its grid stands.</summary>
		public Vector3 Origin { get; private set; }

		/// <summary>How much larger than its plan it stands.</summary>
		public float Scale => Dungeon != null ? Dungeon.Scale : 1f;

		/// <summary>A point of the plan, metres from the grid's corner, in the world.</summary>
		public Vector3 World(Vector3 grid) => Origin + grid * Scale;

		/// <summary>A point of the world in the plan's metres.</summary>
		public Vector3 Grid(Vector3 world) => (world - Origin) / Scale;

		private DungeonLayout layout;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh()
		{
			open.Clear();
			Opened = null;
			Closed = null;
		}

		/// <summary>The one whose dungeon a position is in, or null. No two are in one place.</summary>
		public static RandomDungeonHost At(Vector3 position)
		{
			foreach (RandomDungeonHost host in open)
			{
				if (host != null && host.Holds(position))
				{
					return host;
				}
			}
			return null;
		}

		public static RandomDungeonHost In(Scene scene)
		{
			foreach (RandomDungeonHost host in open)
			{
				if (host != null && host.gameObject.scene == scene)
				{
					return host;
				}
			}
			return null;
		}

		private void Awake()
		{
			if (Application.isPlaying)
			{
				open.Add(this);
				SteppedGround.Add(this);
				Opened?.Invoke(this);
			}
		}

		private void OnDestroy()
		{
			SteppedGround.Remove(this);
			if (open.Remove(this))
			{
				Closed?.Invoke(this);
			}
			Clear();
		}

		/// <summary>Stands a dungeon up: everything solid is there when this returns.</summary>
		public void Stand(RandomDungeon dungeon, Vector3 origin) => Put(dungeon, origin, false, false);

		/// <summary>
		/// Begins to stand one up without holding up whoever is played with meanwhile: call <see cref="StandMore"/> every frame
		/// until it says that everything solid is there.
		/// </summary>
		/// <param name="entire">All of it, as a server needs it; off for a player's own, whose far parts come as they are walked to.</param>
		public void BeginStand(RandomDungeon dungeon, Vector3 origin, bool entire = true) => Put(dungeon, origin, true, entire);

		/// <summary>Goes on for about this long; true once everything solid is there.</summary>
		public bool StandMore(double milliseconds) => Building != null && Building.StandMore(milliseconds);

		/// <summary>
		/// All of it stands and nothing more will be put into it: lets go of what it was laid from. What is asked for as long as it is
		/// open (its plan, its marks, its doors) stays.
		/// </summary>
		public void Rest()
		{
			if (Dungeon != null)
			{
				Dungeon.Rest();
			}
			if (Building != null)
			{
				Building.Rest();
			}
		}

		private void Put(RandomDungeon dungeon, Vector3 origin, bool slowly, bool entire)
		{
			Clear();
			Dungeon = dungeon;
			Origin = origin;
			layout = dungeon.Layout(Design.Variants[dungeon.Variant].Kits);
			var made = new GameObject("Dungeon");
			made.SetActive(false);
			SceneManager.MoveGameObjectToScene(made, gameObject.scene);
			made.transform.position = origin;
			// Built larger for those who live there: everything under it is given in the plan's metres.
			made.transform.localScale = Vector3.one * dungeon.Scale;
			Building = made.AddComponent<DungeonBuilding>();
			Building.Design = layout;
			Building.Slowly = slowly;
			Building.Entire = entire;
			Building.SolidLayer = Mathf.Max(0, LayerMask.NameToLayer("Ground"));
			foreach (DungeonBarrier barrier in dungeon.Build.Barriers)
			{
				var edge = new GameObject("Edge") { layer = Building.SolidLayer };
				edge.transform.SetParent(made.transform, false);
				edge.transform.localPosition = barrier.Centre;
				edge.AddComponent<BoxCollider>().size = barrier.Size;
			}
			made.SetActive(true);
			// Waking it has raised it in play; a test that never plays has not.
			Building.Raise();
		}

		/// <summary>Takes the dungeon down and frees what it was made of.</summary>
		public void Clear()
		{
			if (Building != null)
			{
				Building.Lower();
				Discard(Building.gameObject);
			}
			if (layout != null)
			{
				Discard(layout);
			}
			Building = null;
			layout = null;
			Dungeon = null;
		}

		private static void Discard(UnityEngine.Object made)
		{
			if (Application.isPlaying)
			{
				Destroy(made);
			}
			else
			{
				DestroyImmediate(made);
			}
		}

		/// <summary>The step of a flight drawn at a point of the slope it is walked as (<see cref="DungeonTreads"/>).</summary>
		public bool TryTread(Vector3 point, Vector3 normal, out float tread, out float nose)
		{
			tread = nose = point.y;
			if (!Holds(point) || !DungeonTreads.TryAt(Dungeon.Plan, Grid(point), normal, Scale, out float onStep, out float overEdges))
			{
				return false;
			}
			tread = Origin.y + onStep * Scale;
			nose = Origin.y + overEdges * Scale;
			return true;
		}

		/// <summary>True for a position inside the dungeon, with a little room round it.</summary>
		public bool Holds(Vector3 position)
		{
			if (Dungeon == null)
			{
				return false;
			}
			Bounds box = Dungeon.Bounds;
			box.center += Origin;
			box.Expand(4f);
			return box.Contains(position);
		}
	}
}
