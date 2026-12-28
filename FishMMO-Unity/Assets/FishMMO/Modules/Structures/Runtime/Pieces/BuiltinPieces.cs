using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>One piece the module can make by itself: its place in a kit and how to build it.</summary>
	public sealed class BuiltinPiece
	{
		public string Name;
		public PieceRole Role;
		public Facing Facing;

		/// <summary>How often it is picked next to the others for the role and facing.</summary>
		public float Weight = 1f;

		public Action<PieceBuilder> Build;

		/// <summary>
		/// True for something that breaks off jagged when a building falls to ruin: walls, posts, parapets. A broken twin is
		/// made of it by itself, at its own number plus <see cref="Broken"/>.
		/// </summary>
		public bool Breaks;

		/// <summary>
		/// What is left of it when a building falls to ruin, for something one piece makes whole: a hull, a bridge arch. Taken
		/// as it is made, in place of breaking the piece by itself.
		/// </summary>
		public Action<PieceBuilder> Ruin;

		/// <summary>True for something laid end to end along its x: both ends have to meet the next one's.</summary>
		public bool Joins;

		/// <summary>What is added to a part's number for its broken twin.</summary>
		public const int Broken = 8192;

		/// <summary>The piece's geometry at a level of detail (0 is the nearest).</summary>
		public PieceModel Make(int level)
		{
			// The seed comes from the name, letter by letter: a runtime's own string hash may differ between runs.
			uint hash = 2166136261u;
			foreach (char c in Name)
			{
				hash = (hash ^ c) * 16777619u;
			}
			var builder = new PieceBuilder(level, (int)hash);
			Build(builder);
			return (int)Role >= Broken && Ruin == null ? PieceBreaker.Break(builder.Model, level, (int)hash) : builder.Model;
		}
	}

	/// <summary>
	/// The pieces the module makes by itself: thick beams, soft edges and matte painted surfaces, sized to the roles'
	/// measures so they close against one another. The built-in kit is these, saved as prefabs.
	/// </summary>
	public static partial class BuiltinPieces
	{
		private static List<BuiltinPiece> all;

		/// <summary>Every built-in piece, in kit order.</summary>
		public static IReadOnlyList<BuiltinPiece> All
		{
			get
			{
				if (all == null)
				{
					var list = new List<BuiltinPiece>();
					Shell(list);
					Inside(list);
					Roofs(list);
					Outside(list);
					Furniture(list);
					Common(list);
					foreach (StructureFamily family in StructureFamilies.All) family.AddParts?.Invoke(list);
					for (int i = 0, count = list.Count; i < count; i++)
					{
						BuiltinPiece whole = list[i];
						if (whole.Breaks || whole.Ruin != null) list.Add(new BuiltinPiece { Role = whole.Role + BuiltinPiece.Broken, Facing = whole.Facing, Name = whole.Name + " Broken", Weight = whole.Weight, Build = whole.Ruin ?? whole.Build, Ruin = whole.Ruin });
					}
					all = list;
				}
				return all;
			}
		}

		private static BuiltinPiece Add(List<BuiltinPiece> list, PieceRole role, Facing facing, string name, float weight, Action<PieceBuilder> build)
		{
			var piece = new BuiltinPiece { Role = role, Facing = facing, Name = name, Weight = weight, Build = build, Breaks = Array.IndexOf(breaking, role) >= 0 };
			list.Add(piece);
			return piece;
		}

		private static readonly PieceRole[] breaking =
		{
			PieceRole.Wall, PieceRole.WallWindow, PieceRole.WallSlit, PieceRole.WallTallWindow, PieceRole.WallShopWindow, PieceRole.InnerWall, PieceRole.CornerPost,
			PieceRole.WallPost, PieceRole.InnerCornerPost, PieceRole.GableFill, PieceRole.RoundWall, PieceRole.RoundSlit, PieceRole.RoundWindow, PieceRole.RoundParapet, PieceRole.Battlement, PieceRole.Parapet,
		};
	}

	/// <summary>For the parts of a family: adds one to the list under the family's own enum.</summary>
	public static class PieceListing
	{
		/// <param name="part">A value of the family's enum.</param>
		/// <param name="facing">The style's facing it is for; Any suits all.</param>
		/// <param name="name">A name no other part has: it is the prefab's file name and the seed of its small differences.</param>
		/// <param name="weight">How often it is picked next to the part's other looks.</param>
		public static BuiltinPiece Add(this List<BuiltinPiece> list, Enum part, Facing facing, string name, Action<PieceBuilder> build, float weight = 1f)
		{
			var piece = new BuiltinPiece { Role = (PieceRole)Convert.ToInt32(part), Facing = facing, Name = name, Weight = weight, Build = build };
			list.Add(piece);
			return piece;
		}
	}

	/// <summary>The built-in pieces as a kit, for planning and checking without any assets.</summary>
	public sealed class BuiltinKit : IStructureKit
	{
		public static readonly BuiltinKit Instance = new BuiltinKit();

		private readonly Dictionary<PieceRole, List<BuiltinPiece>> byRole = new Dictionary<PieceRole, List<BuiltinPiece>>();
		private readonly Dictionary<(BuiltinPiece, int), PieceModel> models = new Dictionary<(BuiltinPiece, int), PieceModel>();

		private BuiltinKit()
		{
			foreach (BuiltinPiece piece in BuiltinPieces.All)
			{
				if (!byRole.TryGetValue(piece.Role, out List<BuiltinPiece> list))
				{
					byRole[piece.Role] = list = new List<BuiltinPiece>();
				}
				list.Add(piece);
			}
		}

		public int VariantCount(PieceRole role) => byRole.TryGetValue(role, out List<BuiltinPiece> list) ? list.Count : 0;

		/// <summary>
		/// The variant that is the broken twin of a whole one, or −1 when that one goes all at once. Looks of one part need not
		/// all break, so a twin's place among the twins is not the whole one's.
		/// </summary>
		public int BrokenOf(PieceRole role, int variant)
		{
			// A twin has no twin of its own: what is broken already goes all at once.
			if ((int)role >= BuiltinPiece.Broken || !byRole.TryGetValue(role, out List<BuiltinPiece> list) || variant < 0) return -1;
			int twin = -1;
			for (int i = 0; i < list.Count; i++)
			{
				bool breaks = list[i].Breaks || list[i].Ruin != null;
				if (breaks) twin++;
				if (i == variant) return breaks ? twin : -1;
			}
			// A look somebody added to their kit falls down like the last of the built-in ones.
			return twin;
		}

		public KitVariant Variant(PieceRole role, int index)
		{
			BuiltinPiece piece = byRole[role][index];
			return new KitVariant { Facing = piece.Facing, Weight = piece.Weight };
		}

		/// <summary>True when a role's parts are laid end to end.</summary>
		public bool Joins(PieceRole role) => byRole.TryGetValue(role, out List<BuiltinPiece> list) && list[0].Joins;

		public BuiltinPiece Piece(StructurePiece piece)
		{
			return byRole.TryGetValue(piece.Role, out List<BuiltinPiece> list) && piece.Variant >= 0 && piece.Variant < list.Count ? list[piece.Variant] : null;
		}

		/// <summary>The geometry of a placed piece at a level of detail, or null when the kit has none for its role.</summary>
		public PieceModel Model(StructurePiece piece, int level)
		{
			BuiltinPiece builtin = Piece(piece);
			if (builtin == null) return null;
			lock (models)
			{
				if (!models.TryGetValue((builtin, level), out PieceModel model))
				{
					models[(builtin, level)] = model = builtin.Make(level);
				}
				return model;
			}
		}
	}

	/// <summary>What the picker needs to know about one variant in a kit.</summary>
	public struct KitVariant
	{
		public Facing Facing;
		public float Weight;

		/// <summary>The lowest and highest storey it may stand on, counted from the street; the highest is ignored below the lowest.</summary>
		public int LowestStorey, HighestStorey;

		/// <summary>True to never use it twice side by side when another variant would do.</summary>
		public bool NotTwiceInARow;
	}

	/// <summary>A set of variants per role, as the picker sees it.</summary>
	public interface IStructureKit
	{
		int VariantCount(PieceRole role);
		KitVariant Variant(PieceRole role, int index);
	}

	/// <summary>Chooses a variant for every piece of a building.</summary>
	public static class StructurePicker
	{
		/// <summary>
		/// Picks variants by weight among those the style's facing and the kit's rules allow. A facing nobody made falls back
		/// to the variants that suit everything, then to any at all, so a half-filled kit still builds a whole house.
		/// </summary>
		public static void Pick(IList<StructurePiece> pieces, IStructureKit kit, int seed, int ground)
		{
			var last = new Dictionary<PieceRole, int>();
			for (int i = 0; i < pieces.Count; i++)
			{
				StructurePiece piece = pieces[i];
				last.TryGetValue(piece.Role, out int before);
				piece.Variant = Choose(kit, piece, piece.Storey - ground, StructureRandom.Mix((uint)seed * 31u + (uint)i * 7919u), before - 1);
				last[piece.Role] = piece.Variant + 1;
				pieces[i] = piece;
			}
		}

		/// <summary>The variant for one piece, −1 when the kit has nothing for its role.</summary>
		public static int Choose(IStructureKit kit, StructurePiece piece, int storey, uint roll, int previous = -1)
		{
			int count = kit.VariantCount(piece.Role);
			if (count == 0) return -1;
			for (int pass = 0; pass < 5; pass++)
			{
				float total = 0f;
				for (int k = 0; k < count; k++)
				{
					total += Weight(kit.Variant(piece.Role, k), piece.Facing, storey, pass, k == previous);
				}
				if (total <= 0f) continue;
				float at = (roll >> 8) / 16777216f * total;
				int fallback = -1;
				for (int k = 0; k < count; k++)
				{
					float weight = Weight(kit.Variant(piece.Role, k), piece.Facing, storey, pass, k == previous);
					if (weight <= 0f) continue;
					fallback = k;
					at -= weight;
					if (at < 0f) return k;
				}
				return fallback;
			}
			return 0;
		}

		/// <summary>The common facing that stands in for a rare one nobody made.</summary>
		private static Facing Nearest(Facing facing)
		{
			switch (facing)
			{
				case Facing.Bamboo:
				case Facing.Reed:
				case Facing.Metal:
				case Facing.Cloth: return Facing.Board;
				case Facing.Thatch: return Facing.Shingle;
				case Facing.Shingle: return Facing.Thatch;
				case Facing.Timber: return Facing.Board;
				default: return Facing.Stone;
			}
		}

		private static float Weight(KitVariant variant, Facing facing, int storey, int pass, bool previous)
		{
			// First exactly what the style asked for, then what suits everything, then what comes nearest, then any facing, then
			// any storey. Without the nearest a wall with no clay variant would be patched together from every other kind.
			bool suits = pass == 0 ? variant.Facing == facing : pass == 1 ? variant.Facing == Facing.Any : pass == 2 ? variant.Facing == Nearest(facing) : true;
			if (!suits) return 0f;
			if (pass < 4 && (storey < variant.LowestStorey || (variant.HighestStorey > variant.LowestStorey && storey > variant.HighestStorey))) return 0f;
			float weight = Math.Max(0f, variant.Weight);
			return previous && variant.NotTwiceInARow ? weight * 0.02f : weight;
		}
	}
}
