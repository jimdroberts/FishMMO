using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Modular
{
	/// <summary>
	/// A building as the game stores it: the kits it is built from and a short list of pieces. Everything seen and walked on is
	/// put together from the kits' prefabs when it is loaded, once for every copy of the building.
	/// </summary>
	public abstract class ModularDesign : ScriptableObject
	{
		[SerializeField, HideInInspector] private byte[] packed = Array.Empty<byte>();

		/// <summary>The kits <see cref="ModularPiece.Kit"/> counts.</summary>
		public abstract IReadOnlyList<ModularKit> Kits { get; }

		/// <summary>How many bytes the list takes.</summary>
		public int PackedSize => packed != null ? packed.Length : 0;

		/// <summary>The pieces, unpacked afresh.</summary>
		public List<ModularPiece> Unpack() => ModularPacking.Read(packed);

		public void Pack(IReadOnlyList<ModularPiece> pieces) => packed = ModularPacking.Write(pieces);

		/// <summary>The kit a piece is from, or null.</summary>
		public ModularKit KitOf(in ModularPiece piece) => Kits != null && piece.Kit >= 0 && piece.Kit < Kits.Count ? Kits[piece.Kit] : null;

		/// <summary>The prefab of a piece, or null when its kit has none.</summary>
		public GameObject PrefabOf(in ModularPiece piece)
		{
			ModularKit kit = KitOf(piece);
			return kit != null ? kit.Prefab(piece.Slot, piece.Variant) : null;
		}

		/// <summary>What a prefab's material is drawn with in this building.</summary>
		public virtual Material Dress(ModularKit kit, Material material) => kit.Wear(material);

		/// <summary>
		/// Lets surfaces of different materials be drawn as one: returns true with what the vertices carry of this material and
		/// the one material that reads it. False draws the material by itself.
		/// </summary>
		public virtual bool TryInk(Material material, out ModularInk ink, out Material shared)
		{
			ink = default;
			shared = null;
			return false;
		}

		/// <summary>
		/// Whether the shader of the shared materials reads small points as well (<see cref="ModularShape.Drawn.Place"/>): 20 bytes
		/// for a piece's, 12 for what is grown, instead of 40. Only for meshes made as the game runs, never for saved ones.
		/// </summary>
		public virtual bool Small => false;

		/// <summary>How many levels of detail a very large one is held in: near by, from afar and, when there are three, from very far away.</summary>
		public virtual int StreamLevels => 2;

		/// <summary>
		/// From which of those levels on a piece's pattern lies by its place and not along the piece, for a shader that reads small points
		/// (<see cref="Small"/>): so far away nobody can tell, and a point takes 12 bytes and not 20.
		/// </summary>
		public virtual int StreamPlain => int.MaxValue;

		/// <summary>
		/// For each level a very large one is held in, how long the longest side of a piece has to be to be in it, and the middle
		/// one of its three, in metres: from where that level is seen, smaller and thinner ones would be a few dots. Null for all.
		/// </summary>
		public virtual Vector2[] StreamLeast => null;

		/// <summary>True to keep a mesh per group (rooms that are hidden and lit apart); false joins the whole building.</summary>
		public virtual bool SplitGroups => false;

		/// <summary>
		/// The part a place of a group belongs to. Very large groups are cut into several, each with meshes and colliders of its
		/// own; any other is one part, with the group's number.
		/// </summary>
		public virtual int PartOf(int group, Vector3 at) => group;

		/// <summary>The group a part is of.</summary>
		public virtual int GroupOf(int part) => part;

		/// <summary>All its parts when it is so large that a client only holds what is near (<see cref="ModularStream"/>), else null.</summary>
		public virtual IReadOnlyList<ModularPart> Parts => null;

		/// <summary>The group a place is in, or less than nothing. Main thread.</summary>
		public virtual int GroupAt(Vector3 at) => -1;

		/// <summary>Whether one may come from one group straight into another, so that it has to be there before one does. Main thread.</summary>
		public virtual bool Beside(int group, int other) => true;

		/// <summary>The least part of the screen's height each level of detail is drawn at, nearest first.</summary>
		public virtual float[] LevelHeights => new[] { 0.45f, 0.14f, 0.012f };

		/// <summary>
		/// What it has besides its pieces, afresh and not worked out yet: <see cref="ModularGrowth.Ripen"/> comes first, on whatever
		/// thread there is. Null for nothing. Main thread only, and done in no time.
		/// </summary>
		public virtual ModularGrowth Sow() => null;

		/// <summary>The same worked out at once, for whoever has the time; null when it comes to nothing. Main thread only.</summary>
		public ModularGrowth Growth()
		{
			ModularGrowth growth = Sow();
			growth?.Ripen();
			return growth != null && growth.Count > 0 ? growth : null;
		}

		/// <summary>Whether a group's meshes cast shadows.</summary>
		public virtual bool CastsShadow(int group) => true;
	}

	/// <summary>What a joined mesh's vertices carry of their material, so that many materials draw as one.</summary>
	public struct ModularInk : IEquatable<ModularInk>
	{
		public Color32 Colour;
		/// <summary>Four small numbers, 0 to 255: the layers of the kit's texture arrays (colour, normal, mask, glow).</summary>
		public Color32 Layers;
		public Vector4 Settings;

		public bool Equals(ModularInk other) => Packed(Colour) == Packed(other.Colour) && Packed(Layers) == Packed(other.Layers) && Settings.Equals(other.Settings);

		public override bool Equals(object other) => other is ModularInk ink && Equals(ink);

		public override int GetHashCode() => (Packed(Colour) * 397 ^ Packed(Layers)) * 397 ^ Settings.GetHashCode();

		private static int Packed(Color32 c) => c.r | c.g << 8 | c.b << 16 | c.a << 24;
	}
}
