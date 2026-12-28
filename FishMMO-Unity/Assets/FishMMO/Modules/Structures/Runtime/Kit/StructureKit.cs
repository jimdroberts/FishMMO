using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Structures
{
	/// <summary>One prefab that can stand in a slot of a kit, and when to pick it.</summary>
	[Serializable]
	public sealed class KitPiece
	{
		[Tooltip("The prefab. Its pivot and size have to match the slot's: see the module's README.")]
		public GameObject Prefab;

		[Tooltip("What it is made of. A house asks for its own; Any suits every house.")]
		public Facing Facing = Facing.Any;

		[Tooltip("How often it is picked next to the slot's other prefabs.")]
		[Min(0f)]
		public float Weight = 1f;

		[Tooltip("The lowest floor it may stand on: 0 is the ground floor.")]
		public int LowestStorey;

		[Tooltip("The highest floor it may stand on. 0 means any.")]
		public int HighestStorey;

		[Tooltip("Do not use it twice side by side while there is another choice.")]
		public bool NotTwiceInARow;
	}

	/// <summary>The prefabs for one place in a building.</summary>
	[Serializable]
	public sealed class KitSlot
	{
		public PieceRole Role;
		public List<KitPiece> Pieces = new List<KitPiece>();
	}

	/// <summary>A material of the kit and the surface it paints, so a palette can lay its colour over it.</summary>
	[Serializable]
	public struct KitSurface
	{
		public Surface Surface;
		public Material Material;
	}

	/// <summary>
	/// The prefabs buildings are put together from: a slot per <see cref="PieceRole"/>, and any number of prefabs in each.
	/// Drop your own into any slot; a slot left empty is filled by the kit this one starts from.
	/// </summary>
	/// <remarks>
	/// The module makes one common kit with every material and the parts all buildings share, and a kit for each family with
	/// that family's parts. A building names only the kits it uses, so nobody downloads ships to see a cottage.
	/// </remarks>
	[CreateAssetMenu(fileName = "New Structure Kit", menuName = "FishMMO/Structures/Structure Kit", order = 1)]
	public sealed class StructureKit : ModularKit, IStructureKit
	{
		public List<KitSlot> Slots = new List<KitSlot>();

		[Tooltip("The kit's own materials by surface: a building's colours are laid over these and nothing else.")]
		public List<KitSurface> Surfaces = new List<KitSurface>();

		private Dictionary<int, KitSlot> byRole;
		private Dictionary<Material, int> byMaterial;
		private int highest;

		/// <summary>Reads the lists again: call it after changing them from code.</summary>
		public void Changed()
		{
			byRole = null;
			byMaterial = null;
		}

		private void OnEnable() => Changed();
		private void OnValidate() => Changed();

		private void Read()
		{
			if (byRole != null && byRole.Count == Slots.Count && byMaterial != null) return;
			byRole = new Dictionary<int, KitSlot>(Slots.Count);
			highest = 0;
			foreach (KitSlot slot in Slots)
			{
				byRole[(int)slot.Role] = slot;
				highest = Math.Max(highest, (int)slot.Role);
			}
			byMaterial = new Dictionary<Material, int>(Surfaces.Count);
			foreach (KitSurface entry in Surfaces)
			{
				if (entry.Material != null) byMaterial[entry.Material] = (int)entry.Surface;
			}
		}

		// ── As the game reads it ──

		/// <inheritdoc />
		public override int SlotCount
		{
			get
			{
				Read();
				int count = highest + 1;
				return Base != null ? Math.Max(count, Base.SlotCount) : count;
			}
		}

		/// <inheritdoc />
		protected override int OwnVariants(int slot) => Slot((PieceRole)slot)?.Pieces.Count ?? 0;

		/// <inheritdoc />
		protected override GameObject OwnPrefab(int slot, int variant) => Slot((PieceRole)slot).Pieces[variant].Prefab;

		/// <inheritdoc />
		protected override int OwnSurface(Material material)
		{
			Read();
			return byMaterial.TryGetValue(material, out int surface) ? surface : -1;
		}

		/// <inheritdoc />
		protected override Material OwnMaterial(int surface)
		{
			foreach (KitSurface entry in Surfaces)
			{
				if ((int)entry.Surface == surface) return entry.Material;
			}
			return null;
		}

		/// <inheritdoc />
		public override string SlotName(int slot) => StructureCheck.Name((PieceRole)slot);

		// ── As the generator reads it ──

		/// <summary>This kit's own slot for a role, or null.</summary>
		public KitSlot Slot(PieceRole role)
		{
			Read();
			return byRole.TryGetValue((int)role, out KitSlot slot) ? slot : null;
		}

		/// <inheritdoc />
		public int VariantCount(PieceRole role) => Variants((int)role);

		/// <inheritdoc />
		public KitVariant Variant(PieceRole role, int index)
		{
			KitPiece piece = Owner((int)role) is StructureKit owner ? owner.Slot(role).Pieces[index] : null;
			if (piece == null) return default;
			return new KitVariant
			{
				Facing = piece.Facing,
				// An empty line in a slot must not be picked.
				Weight = piece.Prefab == null ? 0f : piece.Weight,
				LowestStorey = piece.LowestStorey,
				HighestStorey = piece.HighestStorey,
				NotTwiceInARow = piece.NotTwiceInARow,
			};
		}

		/// <summary>The prefab of a placed piece, or null.</summary>
		public GameObject Prefab(StructurePiece piece) => Prefab((int)piece.Role, piece.Variant);

		/// <summary>True when a material is one of the kit's own; gives its surface.</summary>
		public bool TryGetSurface(Material material, out Surface surface)
		{
			int found = SurfaceOf(material);
			surface = found >= 0 ? (Surface)found : default;
			return found >= 0;
		}
	}

	/// <summary>
	/// Several kits as one: the first that fills a slot fills it. The chosen kit comes first, then one for each family.
	/// </summary>
	public sealed class StructureKitSet : IStructureKit
	{
		private readonly List<StructureKit> kits = new List<StructureKit>();
		private readonly Dictionary<PieceRole, int> owners = new Dictionary<PieceRole, int>();

		/// <param name="main">The kit whose materials every piece wears.</param>
		public StructureKitSet(StructureKit main, IEnumerable<StructureKit> more = null)
		{
			kits.Add(main != null ? main : throw new ArgumentNullException(nameof(main)));
			if (more == null) return;
			foreach (StructureKit kit in more)
			{
				if (kit != null && !kits.Contains(kit)) kits.Add(kit);
			}
		}

		public IReadOnlyList<StructureKit> Kits => kits;

		/// <summary>The kit whose materials every piece wears.</summary>
		public StructureKit Main => kits[0];

		/// <summary>Which of <see cref="Kits"/> fills a role, or −1.</summary>
		public int KitFor(PieceRole role)
		{
			if (owners.TryGetValue(role, out int found)) return found;
			found = -1;
			for (int i = 0; i < kits.Count && found < 0; i++)
			{
				if (kits[i].Variants((int)role) > 0) found = i;
			}
			owners[role] = found;
			return found;
		}

		/// <summary>Looks the slots up again after a kit was changed.</summary>
		public void Changed() => owners.Clear();

		/// <inheritdoc />
		public int VariantCount(PieceRole role)
		{
			int kit = KitFor(role);
			return kit < 0 ? 0 : kits[kit].VariantCount(role);
		}

		/// <inheritdoc />
		public KitVariant Variant(PieceRole role, int index) => kits[KitFor(role)].Variant(role, index);

		/// <summary>The prefab of a placed piece, or null.</summary>
		public GameObject Prefab(StructurePiece piece)
		{
			int kit = KitFor(piece.Role);
			return kit < 0 ? null : kits[kit].Prefab(piece);
		}

		/// <summary>True when a material is one of a kit's; gives its surface.</summary>
		public bool TryGetSurface(Material material, out Surface surface)
		{
			foreach (StructureKit kit in kits)
			{
				if (kit.TryGetSurface(material, out surface)) return true;
			}
			surface = default;
			return false;
		}
	}
}
