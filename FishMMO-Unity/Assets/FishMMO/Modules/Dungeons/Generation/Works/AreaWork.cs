using System;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a great area is filled with besides its rock and its ways.</summary>
	public enum WorkKind : byte
	{
		/// <summary>Six-sided columns of rock up the cliffs, broken off at all heights.</summary>
		Columns,
		/// <summary>Teeth of stone that hang from the roof and from under isles.</summary>
		Teeth,
		/// <summary>Spires that stand in what lies below.</summary>
		Spires,
		/// <summary>Clusters of crystal, with a light in them.</summary>
		Crystals,
		/// <summary>Broken stones that hang in the air.</summary>
		Adrift,
		/// <summary>Boulders along the edges of the walks.</summary>
		Boulders,
		/// <summary>Roots out of the roof and down the cliffs.</summary>
		Roots,
		/// <summary>Thin strands from the roof and from under isles: vines, webs, weed.</summary>
		Strands,
		/// <summary>Mushrooms as tall as houses, a light under their caps.</summary>
		Fungi,
		/// <summary>Pillars from the bottom to the roof, some broken.</summary>
		Giants,
		/// <summary>House fronts, storey over storey, up the cliffs.</summary>
		Fronts,
		/// <summary>Halls of arches cut into the cliffs.</summary>
		Arcades,
		/// <summary>Cases of books up the walls.</summary>
		Shelves,
		/// <summary>Colossal figures in robes that stand in the open.</summary>
		Kings,
		/// <summary>Chains from the roof to the isles.</summary>
		Chains,
		/// <summary>Lamps on chains.</summary>
		Lamps,
		/// <summary>Standing stones at the corners of the walks, with signs of light cut in them.</summary>
		Obelisks,
		/// <summary>Bowls of fire at the corners of the walks.</summary>
		Bowls,
		/// <summary>Hoops of signs that turn in the air.</summary>
		Hoops,
		/// <summary>Ribs of something enormous.</summary>
		Ribs,
		/// <summary>What falls from the cliffs into the depth.</summary>
		Falls,
		/// <summary>Beams of light from the roof.</summary>
		Beams,
		/// <summary>Wheels with teeth, on the cliffs.</summary>
		Wheels,
		/// <summary>Slabs of ice, coral or salt that stand out from the cliffs like shelves.</summary>
		Fans,
		/// <summary>Loose stones on the walks, most of them along their edges. Every area has them (<see cref="AreaDesign.Rubble"/>).</summary>
		Rubble,
		/// <summary>Blocks and drums of what stood here once, fallen.</summary>
		Slabs,
		/// <summary>Grass, ferns and small growth on the walks, in the colour of <see cref="AreaDesign.Leaf"/>.</summary>
		Tufts,
		/// <summary>Bones on the walks.</summary>
		Bones,
		/// <summary>Groups of candles that burn.</summary>
		Candles,
		/// <summary>Jars and pots at the corners of the walks.</summary>
		Urns,
		/// <summary>Cloths that hang down the walls, in the colour of <see cref="AreaDesign.Cloth"/>.</summary>
		Banners,
		/// <summary>Figures a little larger than life on their feet at the corners of the walks.</summary>
		Statues,
		/// <summary>Swords and spears that stick in the ground.</summary>
		Weapons,
		/// <summary>Piles of books.</summary>
		Books,
		/// <summary>Heaps of gold.</summary>
		Gold,
		/// <summary>Tombs of stone along the walls.</summary>
		Tombs,
		/// <summary>Iron cages on chains.</summary>
		Cages,
		/// <summary>Lengths of cloth from the roof into the open, in the colour of <see cref="AreaDesign.Cloth"/>.</summary>
		Drapes,
		/// <summary>The torn ends of broken ways. Every area has them, wherever one can leap.</summary>
		Stubs,
		/// <summary>One that is described by itself (<see cref="AreaPiece"/>).</summary>
		Piece,
	}

	/// <summary>What stands in the middle of a great area, to be seen from everywhere.</summary>
	public enum AreaMark : byte
	{
		None,
		/// <summary>One figure far larger than the others.</summary>
		Colossus,
		/// <summary>A crystal as tall as a tower, smaller ones going round it.</summary>
		Crystal,
		/// <summary>The skull of a beast.</summary>
		Skull,
		/// <summary>A sword driven into the depth.</summary>
		Sword,
		/// <summary>A ball of light with hoops round it.</summary>
		Orb,
		/// <summary>A tree with its roots in the depth.</summary>
		Tree,
		/// <summary>A column of what lies below, out of the roof.</summary>
		Column,
		/// <summary>A standing hoop with a veil of light in it.</summary>
		Portal,
		/// <summary>A pyramid that hangs point down in the air.</summary>
		Pyramid,
		/// <summary>A bell on chains.</summary>
		Bell,
		/// <summary>An hourglass with light running in it.</summary>
		Hourglass,
		/// <summary>An anvil with a hammer over it.</summary>
		Anvil,
		/// <summary>A tower with lit windows that hangs from the roof.</summary>
		Tower,
	}

	/// <summary>What the falls of an area are of.</summary>
	public enum FallKind : byte
	{
		/// <summary>What lies at its bottom.</summary>
		Own,
		Lava,
		Magic,
		Rot,
		Water,
		Sand,
		Mist,
	}

	/// <summary>One kind of thing in a great area: how much of it there is, and how large it is.</summary>
	[Serializable]
	public readonly struct AreaWork
	{
		public readonly WorkKind Kind;
		/// <summary>1 as much as looks right in an ordinary area, 0 none.</summary>
		public readonly float Much;
		public readonly float Size;
		/// <summary>Which one, of <see cref="WorkKind.Piece"/>.</summary>
		public readonly AreaPiece Piece;

		public AreaWork(AreaPiece piece, float much = 1f, float size = 1f)
		{
			Kind = WorkKind.Piece;
			Piece = piece;
			Much = much;
			Size = size;
		}

		/// <summary>The same, more or less of it.</summary>
		public AreaWork(in AreaWork like, float much)
		{
			this = like;
			Much = much;
		}

		public AreaWork(WorkKind kind, float much = 1f, float size = 1f)
		{
			Kind = kind;
			Piece = null;
			Much = much;
			Size = size;
		}
	}
}
