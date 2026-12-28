using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// A finished building standing in a scene: a <see cref="ModularBuilding"/> whose doors open, whose sails and signs move, and
	/// whose lamps, fires and chimneys burn, all of it on the client only (<see cref="StructureLife"/>).
	/// </summary>
	public sealed class StructureBuilding : ModularBuilding
	{
		private static readonly HashSet<StructureBuilding> standing = new HashSet<StructureBuilding>();

		public StructureLayout Layout => Design as StructureLayout;

		/// <summary>Stands a building up at a parent's place, on the server as on the client.</summary>
		/// <param name="solidLayer">The layer of what players walk on and against.</param>
		public static StructureBuilding Stand(StructureLayout layout, Transform parent, int solidLayer = 0)
		{
			if (layout == null) throw new System.ArgumentNullException(nameof(layout));
			var home = new GameObject(layout.name);
			// It must know its layout before it wakes.
			home.SetActive(false);
			home.transform.SetParent(parent, false);
			var building = home.AddComponent<StructureBuilding>();
			building.Design = layout;
			building.SolidLayer = solidLayer;
			home.SetActive(true);
			return building;
		}

		/// <summary>The parts that move, in the order of <see cref="StructureLayout.Movers"/>; empty before they stand.</summary>
		public IReadOnlyList<Transform> Parts => parts;
		private readonly List<Transform> parts = new List<Transform>();

		protected override void Awake()
		{
			standing.Add(this);
			base.Awake();
		}

		protected override void OnEnable()
		{
			standing.Add(this);
			base.OnEnable();
			if (Application.isPlaying && Complete) StructureLife.Add(this);
		}

		protected override void OnDisable()
		{
			StructureLife.Remove(this);
			base.OnDisable();
		}

		protected override void OnDestroy()
		{
			StructureLife.Remove(this);
			base.OnDestroy();
			standing.Remove(this);
			if (standing.Count == 0) StructureTints.Forget();
		}

		protected override void OnLookStood(GameObject root)
		{
			parts.Clear();
			StructureLayout layout = Layout;
			if (layout == null) return;
			foreach (StructureMover mover in layout.Movers) parts.Add(Stand(root.transform, layout, mover));
			if (Application.isPlaying && isActiveAndEnabled) StructureLife.Add(this);
		}

		private Transform Stand(Transform root, StructureLayout layout, in StructureMover mover)
		{
			GameObject prefab = layout.PrefabOf(mover.Piece);
			if (prefab == null) return null;
			Transform under = root;
			Quaternion turn = Quaternion.Euler(0f, mover.Piece.Yaw, 0f), back = Quaternion.identity;
			GameObject sails = null;
			if (mover.Wind)
			{
				// The game's own mill rotor turns about its z axis: a windshaft of ours lies along it.
				Quaternion shaft = Quaternion.FromToRotation(Vector3.forward, mover.Axis);
				var hub = new GameObject("Windshaft") { hideFlags = root.gameObject.hideFlags };
				hub.transform.SetParent(root, false);
				hub.transform.localPosition = mover.Piece.Position;
				hub.transform.localRotation = turn * shaft;
				sails = new GameObject("Sails") { hideFlags = root.gameObject.hideFlags };
				sails.transform.SetParent(hub.transform, false);
				under = sails.transform;
				back = Quaternion.Inverse(shaft);
			}
			GameObject stood = Instantiate(prefab, under);
			stood.hideFlags = root.gameObject.hideFlags;
			stood.transform.localPosition = sails != null ? Vector3.zero : mover.Piece.Position;
			stood.transform.localRotation = sails != null ? back : turn;
			stood.transform.localScale = mover.Piece.Scale;
			// The server has none of this, so nothing that moves may stop a body.
			foreach (Collider solid in stood.GetComponentsInChildren<Collider>(true)) solid.enabled = false;
			var size = new Bounds();
			bool any = false;
			ModularKit kit = layout.KitOf(mover.Piece);
			foreach (Renderer renderer in stood.GetComponentsInChildren<Renderer>(true))
			{
				Material[] materials = renderer.sharedMaterials;
				for (int i = 0; i < materials.Length; i++)
				{
					if (materials[i] != null) materials[i] = layout.Dress(kit, materials[i]);
				}
				renderer.sharedMaterials = materials;
				Bounds own = renderer.localBounds;
				if (any) size.Encapsulate(own);
				else size = own;
				any = true;
			}
			if (sails != null)
			{
				var rotor = sails.AddComponent<MillRotor>();
				rotor.WindDriven = true;
				rotor.Rpm = Mathf.Abs(mover.Speed) / 6f;
				rotor.Phase = (mover.Piece.Position.x * 37f + mover.Piece.Position.z * 53f) % 90f;
			}
			else if (mover.Kind == MotionKind.Door && Application.isPlaying)
			{
				// Awake and enabled only once it knows its doorway.
				stood.SetActive(false);
				var door = stood.AddComponent<StructureDoor>();
				door.Swing = mover.Angle;
				door.Doorway = new Vector3(size.center.x, 1f, 0f);
				door.Reach = 1.25f + size.extents.x * Mathf.Abs(mover.Piece.Scale.x);
				stood.SetActive(true);
			}
			return stood.transform;
		}
	}
}
