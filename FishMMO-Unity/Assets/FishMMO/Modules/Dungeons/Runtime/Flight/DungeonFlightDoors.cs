#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The doors a camera passes on its way through a dungeon, opened a little ahead of it. Only how they look: nobody else sees
	/// them open, so it is for films and for looking at a dungeon by oneself, never for a scene that players are in.
	/// </summary>
	public sealed class DungeonFlightDoors
	{
		/// <summary>Seconds before the camera is there that a door begins to open, and that it takes.</summary>
		private const float Ahead = 2.3f, Takes = 1.4f;

		/// <summary>Metres from a leaf's middle within which the camera passes it, and how far over or under.</summary>
		private const float Beside = 1.9f, Over = 2.6f;

		private sealed class Leaf
		{
			public Transform Moved;
			public Vector3 ShutAt, OpenAt;
			public Quaternion ShutTurn, OpenTurn;
			/// <summary>The door of the plan it hangs in, or -1.</summary>
			public int Door;
			public float From;
			public bool Told;
		}

		private readonly DungeonBuilding building;
		private readonly List<Leaf> leaves = new List<Leaf>();

		/// <summary>How many leaves open for this way.</summary>
		public int Count => leaves.Count;

		public DungeonFlightDoors(DungeonBuilding building, CinematicWay way)
		{
			this.building = building;
			float scale = building.transform.lossyScale.y;
			foreach (GameObject root in building.gameObject.scene.GetRootGameObjects())
			{
				foreach (SwitchTargetMover mover in root.GetComponentsInChildren<SwitchTargetMover>())
				{
					Vector3 middle = MiddleOf(mover.Moved);
					float passed = way.Passes(middle, Beside * scale, Over * scale);
					if (passed < 0f)
					{
						continue;
					}
					var leaf = new Leaf { Moved = mover.Moved, From = Mathf.Max(0f, passed - Ahead), Door = building.Lamps != null ? building.Lamps.DoorAt(middle) : -1 };
					mover.PoseAt(0f, out leaf.ShutAt, out leaf.ShutTurn);
					mover.PoseAt(1f, out leaf.OpenAt, out leaf.OpenTurn);
					leaves.Add(leaf);
				}
			}
		}

		/// <summary>Stands every leaf as it is so many seconds along the way; seconds may go back as well as on.</summary>
		public void Pose(float seconds)
		{
			bool light = false;
			foreach (Leaf leaf in leaves)
			{
				if (leaf.Moved == null)
				{
					continue;
				}
				float open = Mathf.SmoothStep(0f, 1f, (seconds - leaf.From) / Takes);
				leaf.Moved.localPosition = Vector3.Lerp(leaf.ShutAt, leaf.OpenAt, open);
				leaf.Moved.localRotation = Quaternion.Slerp(leaf.ShutTurn, leaf.OpenTurn, open);
				if (open > 0f != leaf.Told)
				{
					leaf.Told = open > 0f;
					building.SetDoor(leaf.Door, leaf.Told);
					light = true;
				}
			}
			if (light)
			{
				building.Lamps?.Refresh();
			}
		}

		/// <summary>Shuts them all again.</summary>
		public void Restore()
		{
			if (building != null)
			{
				Pose(float.NegativeInfinity);
			}
		}

		internal static Vector3 MiddleOf(Transform leaf)
		{
			Renderer seen = leaf.GetComponentInChildren<Renderer>();
			return seen != null ? seen.bounds.center : leaf.position;
		}
	}
}
#endif
