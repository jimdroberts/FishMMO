#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One kit as plain pieces, by role: what its recipe chose out of the shared shapes, or what its prefabs were read back as.</summary>
	public sealed class KitPieces
	{
		public readonly string Name;
		public readonly SpaceForm Form;
		private readonly List<KitPiece>[] roles = new List<KitPiece>[(int)DungeonRole.Count];
		private readonly List<float>[] weights = new List<float>[(int)DungeonRole.Count];
		public string[] Uses = Array.Empty<string>();
		public Color Fire = Color.white;

		public KitPieces(string name, SpaceForm form)
		{
			Name = name;
			Form = form;
		}

		public void Add(KitPiece piece, float weight)
		{
			(roles[(int)piece.Role] ??= new List<KitPiece>()).Add(piece);
			(weights[(int)piece.Role] ??= new List<float>()).Add(weight);
		}

		public IReadOnlyList<KitPiece> Of(DungeonRole role) => (IReadOnlyList<KitPiece>)roles[(int)role] ?? Array.Empty<KitPiece>();

		public float Weight(DungeonRole role, int variant) => weights[(int)role][variant];

		/// <summary>Fills the roles it has nothing for from another kit.</summary>
		public KitPieces Over(KitPieces under)
		{
			for (int i = 0; i < roles.Length; i++)
			{
				// A barred opening is only ever between two built rooms.
				if (roles[i] == null && i != (int)DungeonRole.Window)
				{
					roles[i] = under.roles[i];
					weights[i] = under.weights[i];
				}
			}
			return this;
		}
	}

	/// <summary>Kits as the placer reads them, from plain pieces. Must not change while it is placed from.</summary>
	public sealed class KitPieceSet : IDungeonPieceSet
	{
		private readonly IReadOnlyList<KitPieces> kits;
		private readonly Func<string, DungeonDressing.Measure?> furnishing;

		/// <param name="furnishing">The size of a piece of furniture by its name; null for a dungeon without any.</param>
		public KitPieceSet(IReadOnlyList<KitPieces> kits, Func<string, DungeonDressing.Measure?> furnishing = null)
		{
			this.kits = kits;
			this.furnishing = furnishing;
		}

		public KitPieces Kit(int kit) => kits[kit];
		public int Variants(int kit, DungeonRole role) => kits[kit].Of(role).Count;
		public float Weight(int kit, DungeonRole role, int variant) => kits[kit].Weight(role, variant);
		public bool Flat(int kit, DungeonRole role, int variant) => kits[kit].Of(role)[variant].Flat;
		public SpaceForm Form(int kit) => kits[kit].Form;
		public DungeonDressing.Measure? Furnishing(int kit, string piece) => furnishing?.Invoke(piece);
		public int FurnishingVariant(int kit, string piece, int variant) => -1;
		public IReadOnlyList<string> Uses(int kit) => kits[kit].Uses;
		public Color Fire(int kit) => kits[kit].Fire;
	}
}
#endif
