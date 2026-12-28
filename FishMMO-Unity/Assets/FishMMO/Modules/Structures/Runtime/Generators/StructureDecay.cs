using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Makes a ruin of a finished building: it falls from the top in patches, what is cut through stands on as a broken twin,
	/// whatever is left without support goes too, and rubble lies where walls came down.
	/// </summary>
	internal static class StructureDecay
	{
		/// <summary>The heap of loose bricks the ruins' family has. By its number: the framework stands without any family's files.</summary>
		internal const PieceRole BrickHeap = (PieceRole)1381;

		public static void Apply(StructureBuilt built, float amount, Func<StructurePiece, PieceModel> models)
		{
			amount = Math.Min(1f, amount);
			if (amount <= 0f) return;
			// Nobody keeps the fires.
			if (built.Cold) built.Marks.RemoveAll(m => m.Kind != MarkKind.Magic);
			if (built.Pieces.Count == 0) return;
			var random = new StructureRandom(built.Spec.Seed, 9203u);
			var whole = new List<StructurePiece>(built.Pieces);
			var wholeMoving = new List<MovingPiece>(built.Moving);
			// What it is made of is what lies about afterwards: no stones under a bamboo house.
			var made = new HashSet<Surface>();
			foreach (StructurePiece piece in built.Everything())
			{
				PieceModel model = models(piece);
				if (model != null) made.UnionWith(model.Parts.Keys);
			}
			int seed = (int)(random.Next() >> 1);
			BuiltinKit kit = BuiltinKit.Instance;
			float top = 0f;
			Vector3 least = new Vector3(1e9f, 0f, 1e9f), most = new Vector3(-1e9f, 0f, -1e9f);
			var low = new Vector3[built.Pieces.Count];
			var high = new Vector3[built.Pieces.Count];
			for (int i = 0; i < built.Pieces.Count; i++)
			{
				PieceModel model = models(built.Pieces[i]);
				if (model == null) continue;
				StructureProbe.Bounds(model, built.Pieces[i], out low[i], out high[i]);
				top = Math.Max(top, high[i].y);
				least = new Vector3(Math.Min(least.x, low[i].x), 0f, Math.Min(least.z, low[i].z));
				most = new Vector3(Math.Max(most.x, high[i].x), 0f, Math.Max(most.z, high[i].z));
			}

			// How high it still stands at a place: patches some five metres wide, from untouched to near the ground.
			float Stands(Vector3 at)
			{
				float patch = PieceBuilder.Noise(new Vector3(at.x * 0.19f, 0.5f, at.z * 0.19f), seed) * 0.75f + PieceBuilder.Noise(new Vector3(at.x * 0.55f, 7.5f, at.z * 0.55f), seed) * 0.25f;
				// Noise keeps near its middle; spread it, then let the amount push it down.
				float whole = Math.Min(1f, Math.Max(0f, (patch - 0.25f) * 2f));
				float left = 1.12f - amount * (0.35f + 1.05f * (1f - whole));
				return Math.Max(0.35f, left * top);
			}

			// Holes rot into a roof where water got in, a couple of metres wide, not a tile here and a tile there.
			float Rot(Vector3 at) => PieceBuilder.Noise(new Vector3(at.x * 0.42f, 3.5f, at.z * 0.42f), seed + 17) * 0.8f + PieceBuilder.Noise(new Vector3(at.x * 1.3f, 5.5f, at.z * 1.3f), seed + 17) * 0.2f;

			bool[] sound = StructureStatics.Stands(built.Pieces, models, at => StructureCheck.Anchor(built, at));
			var kept = new List<StructurePiece>(built.Pieces.Count);
			// Which of them stood by its own weight in the whole building: only those are asked to in the ruin.
			var asked = new List<bool>(built.Pieces.Count);
			var fallen = new List<Fall>();
			var mainly = new Dictionary<PieceModel, Surface>();
			void Falls(StructurePiece piece, Vector3 a, Vector3 b)
			{
				PieceModel model = models(piece);
				if (model == null || model.Empty) return;
				if (!mainly.TryGetValue(model, out Surface of)) mainly.Add(model, of = Mainly(model));
				float size = Math.Max(b.y - a.y, Math.Max(b.x - a.x, b.z - a.z));
				// A stool or a sheet of cloth leaves nothing worth a heap.
				if (size > 0.9f && Heaps(of) != Leaves.Nothing) fallen.Add(new Fall { At = (a + b) * 0.5f, Of = Heaps(of), Size = size });
			}
			for (int i = 0; i < built.Pieces.Count; i++)
			{
				StructurePiece piece = built.Pieces[i];
				Vector3 middle = (low[i] + high[i]) * 0.5f;
				float stands = Stands(middle), tall = high[i].y - low[i].y;
				float chance = random.Value();
				bool ground = low[i].y < 0.45f && tall < 0.6f;
				if (ground || high[i].y <= stands)
				{
					// Small things are carried off or rot long before the walls go.
					bool loose = piece.Role >= PieceRole.Hearth && piece.Role <= PieceRole.KitchenBench;
					bool roof = piece.Role >= PieceRole.RoofSlope && piece.Role <= PieceRole.RoofRidge || piece.Role == PieceRole.ConeRoof || piece.Role == PieceRole.Dormer;
					if (loose && chance < amount * 1.1f) continue;
					if (roof && Rot(middle) < 0.24f + amount * 0.5f)
					{
						if (chance < 0.4f) Falls(piece, low[i], high[i]);
						continue;
					}
					kept.Add(piece);
					asked.Add(sound[i]);
					continue;
				}
				int twin = low[i].y < stands - 0.25f * tall ? kit.BrokenOf(piece.Role, piece.Variant) : -1;
				if (tall > 1f) Falls(piece, low[i], high[i]);
				if (twin >= 0)
				{
					piece.Role += BuiltinPiece.Broken;
					piece.Variant = twin;
					kept.Add(piece);
					asked.Add(sound[i]);
				}
			}
			bool[] held = StructureStatics.Stands(kept, models, at => StructureCheck.Anchor(built, at));
			for (int i = kept.Count - 1; i >= 0; i--)
			{
				if (held[i] || !asked[i]) continue;
				PieceModel model = models(kept[i]);
				StructureProbe.Bounds(model, kept[i], out Vector3 a, out Vector3 b);
				if (b.y - a.y > 0.5f || b.x - a.x > 1.5f) Falls(kept[i], a, b);
				kept.RemoveAt(i);
			}
			built.Pieces.Clear();
			built.Pieces.AddRange(kept);

			// Leaves of doors go first; what turned or swayed stops where it has nothing to hang on.
			for (int i = built.Moving.Count - 1; i >= 0; i--)
			{
				MovingPiece moving = built.Moving[i];
				PieceModel model = models(moving.Piece);
				if (model == null) continue;
				StructureProbe.Bounds(model, moving.Piece, out Vector3 a, out Vector3 b);
				bool gone = b.y > Stands((a + b) * 0.5f) || random.Value() < (moving.Kind == MotionKind.Door ? amount * 1.3f : amount);
				if (gone) built.Moving.RemoveAt(i);
			}
			Settle(built, models);
			if (built.Pieces.Count == 0 && built.Moving.Count == 0) Leave(built, whole, wholeMoving, models, random);

			// Rubble under what came down, on the first floor that caught it. It may close a way: the walk below drops those goals.
			int heaps = Math.Min(fallen.Count, 4 + (int)(fallen.Count * 0.25f));
			var taken = new List<Vector3>();
			// Nothing rolls off the building's own ground.
			float spareX = Math.Max(0f, (built.Lot.x - (most.x - least.x)) * 0.5f), spareZ = Math.Max(0f, (built.Lot.y - (most.z - least.z)) * 0.5f);
			var caught = new StructureProbe(new List<StructurePiece>(built.Pieces), models, (x, z) => StructureCheck.Land(built, x, z));
			for (int i = 0; i < heaps && !built.Afloat; i++)
			{
				Fall fall = fallen[random.Range(fallen.Count)];
				Vector3 at = fall.At + new Vector3(random.Between(-1.4f, 1.4f), 0f, random.Between(-1.4f, 1.4f));
				bool big = fall.Size > 2.2f && random.Chance(0.5f);
				PieceRole role = fall.Of == Leaves.Wood ? PieceRole.Timbers : fall.Of == Leaves.Bricks && made.Contains(Surface.Brick) && made.Contains(Surface.Earth) ? BrickHeap : big && made.Contains(Surface.Rock) ? PieceRole.RubbleHeap : PieceRole.Rubble;
				// A beam leaves a beam's length of splinters, a chair leg a handful.
				float turn = random.Range(24) * 15f, size = random.Between(0.8f, 1.2f) * (role == PieceRole.Timbers ? Math.Max(0.4f, Math.Min(1f, fall.Size / 2.6f)) : 1f);
				uint look = random.Next();
				var heap = new StructurePiece(role, Facing.Any, at, turn, 0) { Variant = Math.Max(0, StructurePicker.Choose(kit, new StructurePiece { Role = role }, 0, look)), Scale = new Vector3(1f, 1f, 1f) * size };
				PieceModel model = models(heap);
				if (model == null || !made.IsSupersetOf(model.Parts.Keys)) continue;
				StructureProbe.Bounds(model, heap, out Vector3 a, out Vector3 b);
				if (a.x < least.x - spareX || b.x > most.x + spareX || a.z < least.z - spareZ || b.z > most.z + spareZ) continue;
				at.y = caught.Ground(at.x, at.z, at.y);
				if (float.IsNegativeInfinity(at.y) || !Level(caught, at, Math.Max(b.x - a.x, b.z - a.z) * 0.36f) || taken.Exists(t => Math.Abs(t.x - at.x) + Math.Abs(t.y - at.y) + Math.Abs(t.z - at.z) < 1.6f)) continue;
				heap.Position = at;
				taken.Add(at);
				built.Pieces.Add(heap);
			}
			Rest(built, taken.Count, models);
			built.Closed.Clear();
			Reach(built, models);
		}

		/// <summary>
		/// A stool, a lamp or a rope bridge has no higher part to lose, and all of it goes at once. What stood by itself is left
		/// then, some of it at least, so a ruin is never bare ground.
		/// </summary>
		private static void Leave(StructureBuilt built, List<StructurePiece> whole, List<MovingPiece> moving, Func<StructurePiece, PieceModel> models, StructureRandom random)
		{
			int best = -1;
			float bestGap = 0f, bestBulk = 0f;
			var stood = new List<int>();
			for (int i = 0; i < whole.Count + moving.Count; i++)
			{
				StructurePiece piece = i < whole.Count ? whole[i] : moving[i - whole.Count].Piece;
				PieceModel model = models(piece);
				if (model == null || model.Empty) continue;
				StructureProbe.Bounds(model, piece, out Vector3 low, out Vector3 high);
				float gap = Math.Max(0f, low.y - StructureCheck.Anchor(built, (low + high) * 0.5f)), bulk = Bulk(low, high);
				if (gap < 0.05f) stood.Add(i);
				if (best >= 0 && (gap > bestGap + 0.05f || gap > bestGap - 0.05f && bulk <= bestBulk)) continue;
				best = i;
				bestGap = gap;
				bestBulk = bulk;
			}
			if (best >= 0 && !stood.Contains(best)) stood.Add(best);
			foreach (int i in stood)
			{
				if (i != best && random.Chance(0.4f)) continue;
				if (i < whole.Count) built.Pieces.Add(whole[i]);
				else built.Moving.Add(moving[i - whole.Count]);
			}
			// What leaned on something that stayed away.
			Settle(built, models);
		}

		private static float Bulk(Vector3 low, Vector3 high) => (high.x - low.x) * (high.y - low.y) * (high.z - low.z);

		/// <summary>True where rubble lies flat: not over an edge or on top of a wall.</summary>
		private static bool Level(StructureProbe ground, Vector3 at, float reach)
		{
			for (int i = 0; i < 16; i++)
			{
				// Half way out and at its rim, all round.
				Vector3 point = at + StructureMath.Turn(new Vector3(0f, 0f, i < 8 ? reach : reach * 0.5f), i * 45f);
				if (Math.Abs(ground.Ground(point.x, point.z, at.y + 0.3f) - at.y) > 0.12f) return false;
			}
			return true;
		}

		/// <summary>What something leaves on the ground when it comes down.</summary>
		private enum Leaves
		{
			Nothing,
			Stones,
			Bricks,
			Wood,
		}

		private struct Fall
		{
			public Vector3 At;
			public Leaves Of;

			/// <summary>Its longest side.</summary>
			public float Size;
		}

		private static Leaves Heaps(Surface of)
		{
			switch (of)
			{
				case Surface.Stone:
				case Surface.StoneTrim:
				case Surface.Flagstone:
				case Surface.Marble:
				case Surface.Sandstone:
				case Surface.Slate:
				case Surface.Plaster:
				case Surface.Adobe:
				case Surface.Obsidian:
				case Surface.Basalt:
				case Surface.Carved:
				case Surface.Rock:
					return Leaves.Stones;
				case Surface.Brick:
				case Surface.RoofTile:
					return Leaves.Bricks;
				case Surface.Timber:
				case Surface.Planks:
				case Surface.Board:
				case Surface.Shingle:
				case Surface.Log:
				case Surface.Paint:
				case Surface.Furniture:
				case Surface.Bamboo:
				case Surface.Tarred:
				case Surface.Wattle:
					return Leaves.Wood;
				default:
					// Cloth, rope, thatch and leaves blow away or rot; glass and metal are carried off.
					return Leaves.Nothing;
			}
		}

		/// <summary>What most of a piece's faces wear.</summary>
		private static Surface Mainly(PieceModel model)
		{
			Surface of = Surface.Props;
			float most = 0f;
			foreach (KeyValuePair<Surface, MeshPart> part in model.Parts)
			{
				float area = 0f;
				List<int> triangles = part.Value.Triangles;
				List<Vector3> corners = part.Value.Positions;
				for (int i = 0; i < triangles.Count; i += 3) area += Vector3.Cross(corners[triangles[i + 1]] - corners[triangles[i]], corners[triangles[i + 2]] - corners[triangles[i]]).magnitude;
				if (area <= most) continue;
				most = area;
				of = part.Key;
			}
			return of;
		}

		/// <summary>Takes away the heaps, the last pieces laid, that lie on nothing one can see: the ground is found by what stops a player.</summary>
		private static void Rest(StructureBuilt built, int heaps, Func<StructurePiece, PieceModel> models)
		{
			if (heaps == 0) return;
			int first = built.Pieces.Count - heaps;
			List<int> hanging = new StructureProbe(new List<StructurePiece>(built.Everything()), models, (x, z) => 0f).Hanging(at => StructureCheck.Anchor(built, at));
			for (int i = hanging.Count - 1; i >= 0; i--)
			{
				if (hanging[i] >= first && hanging[i] < built.Pieces.Count) built.Pieces.RemoveAt(hanging[i]);
			}
		}

		/// <summary>Takes away what hangs on nothing, until nothing does.</summary>
		private static void Settle(StructureBuilt built, Func<StructurePiece, PieceModel> models)
		{
			var all = new List<StructurePiece>(built.Everything());
			int fixedCount = built.Pieces.Count;
			var probe = new StructureProbe(all, models, (x, z) => 0f);
			List<int> hanging = probe.Hanging(at => StructureCheck.Anchor(built, at));
			for (int i = hanging.Count - 1; i >= 0; i--)
			{
				if (hanging[i] >= fixedCount) built.Moving.RemoveAt(hanging[i] - fixedCount);
				else built.Pieces.RemoveAt(hanging[i]);
			}
		}

		/// <summary>Keeps the goals a player can still walk to and back from.</summary>
		private static void Reach(StructureBuilt built, Func<StructurePiece, PieceModel> models)
		{
			if (built.Goals.Count == 0) return;
			var pieces = new List<StructurePiece>(built.Everything());
			var probe = new StructureProbe(pieces, models, (x, z) => StructureCheck.Land(built, x, z), built.Pieces.Count);
			probe.Size(out Vector3 low, out Vector3 high);
			StructureCheck.Tour(built, probe, low, high);
			built.Goals.RemoveAll(goal => probe.Reached(goal.Point, goal.Reach > 0f ? goal.Reach : 0.6f) < 2 || StructureCheck.Stuck(probe, goal, null));
		}
	}
}
