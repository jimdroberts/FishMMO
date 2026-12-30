using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One prefab in a slot of a dungeon kit.</summary>
	[Serializable]
	public sealed class DungeonKitPiece
	{
		[Tooltip("The prefab. Its size and pivot have to match the slot's: the Dungeons page checks it.")]
		public GameObject Prefab;
		[Tooltip("How often it is picked next to the slot's other prefabs.")]
		[Min(0f)] public float Weight = 1f;
		/// <summary>What the kit builder last set <see cref="Weight"/> to; below zero for a prefab somebody put in. A weight changed by hand stays.</summary>
		[HideInInspector] public float Made = -1f;
		[Tooltip("For a wall: torches can hang on it and furniture stand against it. Off for one with a niche in its middle or a buttress.")]
		public bool Flat = true;
		/// <summary>The made prefab somebody's own stands in place of, by its GUID, so that making the kit again does not bring it back; a name and no reference, or it would be loaded too.</summary>
		[HideInInspector] public string Instead;
	}

	/// <summary>The prefabs of one slot.</summary>
	[Serializable]
	public sealed class DungeonKitSlot
	{
		public DungeonRole Role;
		public List<DungeonKitPiece> Pieces = new List<DungeonKitPiece>();
	}

	/// <summary>The material of one surface.</summary>
	[Serializable]
	public struct DungeonKitSurface
	{
		public DungeonSurface Surface;
		public Material Material;
		[Tooltip("The material that draws it together with other surfaces; empty for the kit's own.")]
		public Material Together;
	}

	/// <summary>A piece of furniture: a prefab under the name the rooms ask for it by.</summary>
	[Serializable]
	public sealed class DungeonFurnishing
	{
		public string Piece;
		public int Variant;
		public GameObject Prefab;
		[Tooltip("Metres across, deep and high, as drawn.")]
		public Vector3 Size;
		public bool Collides = true;
		/// <summary>The made prefab somebody's own stands in place of, by its GUID.</summary>
		[HideInInspector] public string Instead;
	}

	/// <summary>
	/// One look a dungeon can have: the prefabs its rooms are built from, what they are made of, what its rooms were for, who
	/// lives there and which lands it suits. A dungeon may use several, one after another.
	/// </summary>
	[CreateAssetMenu(fileName = "New Dungeon Kit", menuName = "FishMMO/World/Dungeon Kit", order = 3)]
	public sealed class DungeonKit : ModularKit
	{
		/// <summary>Surfaces from here on are the furniture's and, from <see cref="SignSurface"/> on, the locks' colours: past every <see cref="DungeonSurface"/>.</summary>
		public const int FurnitureSurface = 100, SignSurface = 200;
		/// <summary>Some of the furniture's: whole stone, stone in blocks, yellow stone, marble and slate.</summary>
		public const int Smooth = FurnitureSurface + 4, Blocks = FurnitureSurface + 6, Sandstone = FurnitureSurface + 15, Marble = FurnitureSurface + 16, Slate = FurnitureSurface + 17,
			Timber = FurnitureSurface, Thatch = FurnitureSurface + 11, Bark = FurnitureSurface + 20, Flesh = FurnitureSurface + 21, Cap = FurnitureSurface + 22;
		/// <summary>The colour of the light in a way out, counted with the locks'.</summary>
		public const int WayOutSign = 1000;

		[TextArea(1, 3)] public string About;
		[Tooltip("The kinds of space it can build.")]
		public List<SpaceForm> Forms = new List<SpaceForm> { SpaceForm.Built };
		[Tooltip("What its rooms were for: the names DungeonDressing knows.")]
		public List<string> Uses = new List<string>();
		[Tooltip("Words in the names of the creatures that live there.")]
		public List<string> Races = new List<string>();
		[Tooltip("Words in the names of the biomes it suits.")]
		public List<string> Lands = new List<string>();
		[Tooltip("The colour of its fires over an ordinary flame's.")]
		public Color Fire = Color.white;
		[Tooltip("What floats in its rooms, how far one sees, and the light where no fire reaches.")]
		public DungeonAir Air = DungeonAir.Still;
		[Tooltip("How its caves and open country are sculpted into one skin over a whole room, in this kit's floor, wall and ceiling. Off: they are built from its pieces.")]
		public SculptLook Sculpt;
		public List<DungeonKitSlot> Slots = new List<DungeonKitSlot>();
		public List<DungeonKitSurface> Surfaces = new List<DungeonKitSurface>();
		public List<DungeonFurnishing> Furnishings = new List<DungeonFurnishing>();
		[Tooltip("Models in place of what is carved in great caverns: statues, urns, landmarks. The Dungeons page writes it.")]
		public List<DungeonCarving> Carvings = new List<DungeonCarving>();
		[Tooltip("The one material that draws all of its stonework together.")]
		public Material Shared;

		public override int SlotCount => (int)DungeonRole.Count;

		public override string SlotName(int slot) => ((DungeonRole)slot).ToString();

		public DungeonKitSlot Slot(DungeonRole role)
		{
			foreach (DungeonKitSlot slot in Slots)
			{
				if (slot.Role == role)
				{
					return slot;
				}
			}
			return null;
		}

		/// <summary>How often a variant is picked: the kit's that fills the slot. An empty line is never picked.</summary>
		public float Weight(DungeonRole role, int variant)
		{
			if (!(Owner((int)role) is DungeonKit owner) || role == DungeonRole.Furnishing)
			{
				return 1f;
			}
			DungeonKitPiece piece = owner.Slot(role).Pieces[variant];
			return piece.Prefab != null ? piece.Weight : 0f;
		}

		/// <summary>Whether things can hang on a variant and stand against it.</summary>
		public bool Flat(DungeonRole role, int variant)
		{
			return role == DungeonRole.Furnishing || !(Owner((int)role) is DungeonKit owner) || owner.Slot(role).Pieces[variant].Flat;
		}

		/// <summary>The material that draws one of this kit's or of its bases' together with their others; null when it is none of theirs.</summary>
		public Material TogetherOf(Material material)
		{
			int left = 8;
			for (ModularKit at = this; at != null && left-- > 0; at = at.Base)
			{
				if (!(at is DungeonKit kit))
				{
					continue;
				}
				foreach (DungeonKitSurface entry in kit.Surfaces)
				{
					if (entry.Material == material)
					{
						return entry.Together != null ? entry.Together : kit.Shared;
					}
				}
			}
			return null;
		}

		/// <summary>The model shown in place of a kind of carved thing: this kit's or one of its bases', or null.</summary>
		public DungeonCarving CarvingOf(string name)
		{
			int left = 8;
			for (ModularKit at = this; name != null && at != null && left-- > 0; at = at.Base)
			{
				DungeonCarving found = at is DungeonKit kit ? kit.Carvings.Find(c => c.Name == name && c.Prefab != null) : null;
				if (found != null)
				{
					return found;
				}
			}
			return null;
		}

		/// <summary>Every kind of carved thing this kit or one of its bases shows a model in place of, with that model, as <see cref="CarvingOf"/> gives it.</summary>
		public Dictionary<string, DungeonCarving> CarvingsShown()
		{
			var shown = new Dictionary<string, DungeonCarving>();
			int left = 8;
			for (ModularKit at = this; at != null && left-- > 0; at = at.Base)
			{
				if (!(at is DungeonKit kit))
				{
					continue;
				}
				foreach (DungeonCarving one in kit.Carvings)
				{
					if (one.Name != null && one.Prefab != null && !shown.ContainsKey(one.Name))
					{
						shown.Add(one.Name, one);
					}
				}
			}
			return shown;
		}

		/// <summary>What the placer reads of these kits, as plain numbers: call it on the main thread, place on any.</summary>
		public static DungeonPieceSnapshot Snapshot(IReadOnlyList<DungeonKit> kits) => new DungeonPieceSnapshot(kits);

		/// <summary>Doors swing, seals and levers are thrown: they stay objects of their own, put in the scene with what works them.</summary>
		public override bool IsLoose(int slot)
		{
			return slot >= (int)DungeonRole.LeafLocked && slot <= (int)DungeonRole.Lever;
		}

		protected override int OwnVariants(int slot)
		{
			return slot == (int)DungeonRole.Furnishing ? Furnishings.Count : Slot((DungeonRole)slot)?.Pieces.Count ?? 0;
		}

		protected override GameObject OwnPrefab(int slot, int variant)
		{
			return slot == (int)DungeonRole.Furnishing ? Furnishings[variant].Prefab : Slot((DungeonRole)slot).Pieces[variant].Prefab;
		}

		protected override int OwnSurface(Material material)
		{
			foreach (DungeonKitSurface entry in Surfaces)
			{
				if (entry.Material == material)
				{
					return (int)entry.Surface;
				}
			}
			return -1;
		}

		protected override Material OwnMaterial(int surface)
		{
			foreach (DungeonKitSurface entry in Surfaces)
			{
				if ((int)entry.Surface == surface)
				{
					return entry.Material;
				}
			}
			return null;
		}
	}
}
