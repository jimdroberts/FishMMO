using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What <see cref="DungeonPlacer"/> needs to know of some kits, copied out of the assets: variants, weights, sizes, uses.
	/// Made on the main thread; read from any thread, by any number at once.
	/// </summary>
	public sealed class DungeonPieceSnapshot : IDungeonPieceSet, IDungeonSculptLooks
	{
		private struct Entry
		{
			public float[] Weights;
			public bool[] Flat;
		}

		private sealed class Kit
		{
			public readonly Entry[] Roles = new Entry[(int)DungeonRole.Count];
			public readonly Dictionary<string, DungeonDressing.Measure> Sizes = new Dictionary<string, DungeonDressing.Measure>();
			public readonly Dictionary<(string, int), int> Furnishings = new Dictionary<(string, int), int>();
			public string[] Uses;
			public Color Fire;
			public SpaceForm Form;
		}

		private readonly Kit[] kits;
		private readonly SculptLook[] sculpts;

		/// <summary>Copies the kits in the order a dungeon counts them.</summary>
		public DungeonPieceSnapshot(IReadOnlyList<DungeonKit> from)
		{
			kits = new Kit[from.Count];
			sculpts = new SculptLook[from.Count];
			for (int k = 0; k < kits.Length; k++)
			{
				DungeonKit kit = from[k];
				sculpts[k] = kit.Sculpt;
				var made = new Kit { Fire = kit.Fire, Form = kit.Forms.Count > 0 ? kit.Forms[0] : SpaceForm.Built, Uses = kit.Uses.ToArray() };
				for (int role = 0; role < made.Roles.Length; role++)
				{
					int count = kit.Variants(role);
					var entry = new Entry { Weights = new float[count], Flat = new bool[count] };
					for (int i = 0; i < count; i++)
					{
						entry.Weights[i] = kit.Weight((DungeonRole)role, i);
						entry.Flat[i] = kit.Flat((DungeonRole)role, i);
					}
					made.Roles[role] = entry;
				}
				IReadOnlyList<DungeonFurnishing> pieces = kit.Owner((int)DungeonRole.Furnishing) is DungeonKit owner ? owner.Furnishings : kit.Furnishings;
				for (int i = 0; i < pieces.Count; i++)
				{
					DungeonFurnishing piece = pieces[i];
					if (piece.Prefab == null || made.Furnishings.ContainsKey((piece.Piece, piece.Variant)))
					{
						continue;
					}
					made.Furnishings.Add((piece.Piece, piece.Variant), i);
					made.Sizes.TryGetValue(piece.Piece, out DungeonDressing.Measure size);
					size.Width = Mathf.Max(size.Width, piece.Size.x);
					size.Depth = Mathf.Max(size.Depth, piece.Size.y);
					size.Height = Mathf.Max(size.Height, piece.Size.z);
					size.Collides |= piece.Collides;
					size.Variants = Mathf.Max(size.Variants, piece.Variant + 1);
					System.Array.Resize(ref size.Each, size.Variants);
					size.Each[piece.Variant] = piece.Size;
					made.Sizes[piece.Piece] = size;
				}
				kits[k] = made;
			}
		}

		public int Variants(int kit, DungeonRole role) => kits[kit].Roles[(int)role].Weights.Length;
		public float Weight(int kit, DungeonRole role, int variant) => kits[kit].Roles[(int)role].Weights[variant];
		public bool Flat(int kit, DungeonRole role, int variant) => kits[kit].Roles[(int)role].Flat[variant];
		public SpaceForm Form(int kit) => kits[kit].Form;
		public DungeonDressing.Measure? Furnishing(int kit, string piece) => kits[kit].Sizes.TryGetValue(piece, out DungeonDressing.Measure size) ? size : (DungeonDressing.Measure?)null;
		public int FurnishingVariant(int kit, string piece, int variant) => kits[kit].Furnishings.TryGetValue((piece, variant), out int index) || kits[kit].Furnishings.TryGetValue((piece, 0), out index) ? index : -1;
		public IReadOnlyList<string> Uses(int kit) => kits[kit].Uses;
		public bool Sculpted(int kit) => sculpts[kit].On;
		public IReadOnlyList<SculptLook> Sculpts => sculpts;
		public Color Fire(int kit) => kits[kit].Fire;
	}
}
