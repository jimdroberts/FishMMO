#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Opens a dungeon's doors in front of the camera while its scene is played by itself in the editor, for a fly through.
	/// Only how they look; the Dungeons page puts it beside the camera's way, and no build has it.
	/// </summary>
	public sealed class DungeonFlightOpener : MonoBehaviour
	{
		[Tooltip("Metres from the camera at which a door opens.")]
		[Min(1f)] public float Reach = 9f;
		[Tooltip("Seconds a door takes to open.")]
		[Min(0.1f)] public float Takes = 1.4f;

		private sealed class Leaf
		{
			public SwitchTargetMover Mover;
			public Vector3 Middle;
			public int Door;
			public float Open;
		}

		private readonly List<Leaf> leaves = new List<Leaf>();
		private DungeonBuilding building;

		private void Update()
		{
			Camera view = Camera.main;
			if (view == null || !Found())
			{
				return;
			}
			float scale = building.transform.lossyScale.y, reach = Reach * scale;
			foreach (Leaf leaf in leaves)
			{
				if (leaf.Mover == null || leaf.Open >= 1f || leaf.Open <= 0f && (leaf.Middle - view.transform.position).sqrMagnitude > reach * reach)
				{
					continue;
				}
				if (leaf.Open <= 0f)
				{
					building.SetDoor(leaf.Door, true);
				}
				leaf.Open = Mathf.Min(1f, leaf.Open + Time.deltaTime / Takes);
				leaf.Mover.PoseAt(Mathf.SmoothStep(0f, 1f, leaf.Open), out Vector3 position, out Quaternion rotation);
				leaf.Mover.Moved.SetLocalPositionAndRotation(position, rotation);
			}
		}

		/// <summary>Looks for the scene's building and its doors, once it stands and its light knows them.</summary>
		private bool Found()
		{
			if (building != null)
			{
				return true;
			}
			foreach (GameObject root in gameObject.scene.GetRootGameObjects())
			{
				if (!root.TryGetComponent(out DungeonBuilding stood) || stood.Lamps == null || !stood.Lamps.Ready)
				{
					continue;
				}
				building = stood;
			}
			if (building == null)
			{
				return false;
			}
			foreach (GameObject root in gameObject.scene.GetRootGameObjects())
			{
				foreach (SwitchTargetMover mover in root.GetComponentsInChildren<SwitchTargetMover>())
				{
					Vector3 middle = DungeonFlightDoors.MiddleOf(mover.Moved);
					leaves.Add(new Leaf { Mover = mover, Middle = middle, Door = building.Lamps.DoorAt(middle) });
				}
			}
			return true;
		}
	}
}
#endif
