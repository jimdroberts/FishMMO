#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Where a piece stands, and which of which kit it is: the kit itself and not its number, which another mix changes.</summary>
	[Serializable]
	public struct DungeonHandPlace
	{
		public DungeonKit Kit;
		public int Slot, Variant;
		/// <summary>The space it is drawn with.</summary>
		public int Space;
		/// <summary>In the plan's metres.</summary>
		public Vector3 At;
		public float Yaw;
		public Vector3 Scale;

		public DungeonHandPlace(in ModularPiece piece, IReadOnlyList<DungeonKit> kits)
		{
			Kit = kits[piece.Kit];
			Slot = piece.Slot;
			Variant = piece.Variant;
			Space = piece.Group;
			At = piece.Position;
			Yaw = piece.Yaw;
			Scale = piece.Scale;
		}

		/// <summary>Whether a piece stands here, to half a centimetre, and is this one.</summary>
		public bool Is(in ModularPiece piece, IReadOnlyList<DungeonKit> kits) => IsPlaceOf(piece, kits) && Variant == piece.Variant;

		/// <summary>Whether a piece of the same slot and kit stands here, whichever variant it is.</summary>
		public bool IsPlaceOf(in ModularPiece piece, IReadOnlyList<DungeonKit> kits)
		{
			return piece.Slot == Slot && kits[piece.Kit] == Kit && (piece.Position - At).sqrMagnitude < 0.000025f
				&& Mathf.Abs(Mathf.DeltaAngle(piece.Yaw, Yaw)) < 0.05f && (piece.Scale - Scale).sqrMagnitude < 0.000025f;
		}

		/// <summary>"the Pillar at 12, 5, 40".</summary>
		public string Words => $"the {(DungeonRole)Slot} at {At.x:0.#}, {At.y:0.#}, {At.z:0.#}";
	}

	/// <summary>One piece somebody changed: what the generator laid, and what stands there now. Only one of them for a piece added or taken out.</summary>
	[Serializable]
	public sealed class DungeonPieceChange
	{
		public bool Had, Has;
		public DungeonHandPlace Was, Now;
	}

	/// <summary>A door, seal, trap, spawner or anything else the builder stood in the scene, as it was when it was built.</summary>
	[Serializable]
	public sealed class DungeonMadeThing
	{
		public string Name;
		/// <summary>Where the builder put it, in the plan's metres: a thing of the same name somewhere else is another one.</summary>
		public Vector3 At;
		/// <summary>What it was like when its scene was saved. Another print says that somebody changed it.</summary>
		public string Print;
		/// <summary>Somebody changed it, or took it out, in this scene or in one before it.</summary>
		public bool Changed, Gone;
	}

	/// <summary>
	/// What somebody changed by hand in a design's built dungeon, kept with the design so that every later build makes the same
	/// changes again.
	/// </summary>
	[Serializable]
	public sealed class DungeonHandBook
	{
		public List<DungeonPieceChange> Pieces = new List<DungeonPieceChange>();
		public List<DungeonMadeThing> Things = new List<DungeonMadeThing>();
		/// <summary>The scene's own root objects as they were built, by name. Any other is somebody's.</summary>
		public List<string> Roots = new List<string>();
		/// <summary>The scene file as the builder left it. Another one was saved by somebody.</summary>
		public string SceneFile;

		public bool Any => Pieces.Count > 0 || Things.Exists(thing => thing.Changed || thing.Gone);

		/// <summary>"3 pieces and 2 other things", or null when nothing was changed.</summary>
		public string Words
		{
			get
			{
				int things = Things.FindAll(thing => thing.Changed || thing.Gone).Count;
				string pieces = Pieces.Count > 0 ? $"{Pieces.Count} {(Pieces.Count == 1 ? "piece" : "pieces")}" : null;
				string other = things > 0 ? $"{things} {(pieces != null ? "other " : string.Empty)}{(things == 1 ? "thing" : "things")}" : null;
				return pieces != null && other != null ? $"{pieces} and {other}" : pieces ?? other;
			}
		}

		// ── What was changed ─────────────────────────────────────────

		/// <summary>
		/// Writes down what became of a dungeon's pieces while it was taken apart. A piece that was changed before is followed back to what the
		/// generator laid, so the book holds one line for it however often it is changed, and none once it is as it was.
		/// </summary>
		/// <param name="was">The pieces before.</param>
		/// <param name="now">For each of them what stands there now, or null when it was taken out.</param>
		public void Note(IReadOnlyList<ModularPiece> was, IReadOnlyList<ModularPiece?> now, IReadOnlyList<ModularPiece> added, IReadOnlyList<DungeonKit> kits)
		{
			for (int i = 0; i < was.Count; i++)
			{
				ModularPiece old = was[i];
				ModularPiece? stands = now[i];
				if (stands.HasValue && new DungeonHandPlace(old, kits).Is(stands.Value, kits))
				{
					continue;
				}
				DungeonPieceChange change = Pieces.Find(one => one.Has && one.Now.Is(old, kits));
				if (change == null)
				{
					change = new DungeonPieceChange { Had = true, Was = new DungeonHandPlace(old, kits) };
					Pieces.Add(change);
				}
				change.Has = stands.HasValue;
				change.Now = stands.HasValue ? new DungeonHandPlace(stands.Value, kits) : default;
				if (!change.Had && !change.Has || change.Had && change.Has && change.Was.Is(stands.Value, kits))
				{
					Pieces.Remove(change);
				}
			}
			foreach (ModularPiece piece in added)
			{
				// Put back where one was taken out.
				DungeonPieceChange back = Pieces.Find(one => one.Had && !one.Has && one.Was.Is(piece, kits));
				if (back != null)
				{
					Pieces.Remove(back);
					continue;
				}
				Pieces.Add(new DungeonPieceChange { Has = true, Now = new DungeonHandPlace(piece, kits) });
			}
		}

		// ── Making the same changes again ─────────────────────────────

		/// <summary>
		/// Changes freshly laid pieces as they were changed by hand. What no longer fits, because the dungeon is laid out differently
		/// or built from other kits, is left alone and said; it stays in the book. All of it is left out when nobody could get
		/// through the dungeon with it.
		/// </summary>
		/// <param name="stuck">Says why nobody could get through with these pieces, or null.</param>
		/// <returns>How many changes were made.</returns>
		public int Apply(DungeonPlan plan, List<ModularPiece> pieces, IReadOnlyList<DungeonKit> kits, Func<List<ModularPiece>, string> stuck, List<string> notes)
		{
			if (Pieces.Count == 0)
			{
				return 0;
			}
			var laid = new List<ModularPiece>(pieces);
			var gone = new HashSet<int>();
			var added = new List<ModularPiece>();
			var left = new List<string>();
			int made = 0;
			// Looked up by slot: a large dungeon has a hundred thousand pieces.
			var bySlot = new Dictionary<int, List<int>>();
			for (int i = 0; i < pieces.Count; i++)
			{
				if (!bySlot.TryGetValue(pieces[i].Slot, out List<int> of))
				{
					bySlot.Add(pieces[i].Slot, of = new List<int>());
				}
				of.Add(i);
			}
			foreach (DungeonPieceChange change in Pieces)
			{
				int at = -1;
				if (change.Had)
				{
					at = bySlot.TryGetValue(change.Was.Slot, out List<int> of) ? of.FindIndex(i => !gone.Contains(i) && change.Was.IsPlaceOf(laid[i], kits)) : -1;
					if (at < 0)
					{
						left.Add(change.Was.Words);
						continue;
					}
					at = of[at];
				}
				if (change.Has)
				{
					ModularPiece? piece = Piece(change.Now, plan, kits);
					if (!piece.HasValue)
					{
						left.Add(change.Now.Words);
						continue;
					}
					added.Add(piece.Value);
				}
				if (at >= 0)
				{
					gone.Add(at);
				}
				made++;
			}
			if (made > 0)
			{
				pieces.Clear();
				for (int i = 0; i < laid.Count; i++)
				{
					if (!gone.Contains(i))
					{
						pieces.Add(laid[i]);
					}
				}
				pieces.AddRange(added);
				string why = stuck?.Invoke(pieces);
				if (why != null)
				{
					pieces.Clear();
					pieces.AddRange(laid);
					notes?.Add($"The {Pieces.Count} pieces changed by hand were left out: with them nobody could get through it any more. {why} They are still kept with the design.");
					return 0;
				}
				notes?.Add($"{made} {(made == 1 ? "piece is" : "pieces are")} as changed by hand.");
			}
			if (left.Count > 0)
			{
				notes?.Add($"{left.Count} {(left.Count == 1 ? "change" : "changes")} made by hand to pieces no longer {(left.Count == 1 ? "fits" : "fit")} and {(left.Count == 1 ? "was" : "were")} left out: {Some(left)}. They are still kept with the design.");
			}
			return made;
		}

		internal static string Some(List<string> of) => string.Join("; ", of.GetRange(0, Mathf.Min(6, of.Count))) + (of.Count > 6 ? $" and {of.Count - 6} more" : string.Empty);

		private static ModularPiece? Piece(in DungeonHandPlace place, DungeonPlan plan, IReadOnlyList<DungeonKit> kits)
		{
			int kit = -1;
			for (int i = 0; i < kits.Count && kit < 0; i++)
			{
				kit = place.Kit != null && kits[i] == place.Kit ? i : -1;
			}
			if (kit < 0 || place.Variant >= kits[kit].Variants(place.Slot) || kits[kit].Prefab(place.Slot, place.Variant) == null)
			{
				return null;
			}
			int space = SpaceAt(plan, place.At, place.Space);
			return space < 0 ? (ModularPiece?)null : new ModularPiece(place.Slot, place.Variant, place.At, place.Yaw, space, kit) { Scale = place.Scale };
		}

		/// <summary>The space a place belongs to: the one it had while that still comes near it, or else any there. A wall stands on the line between two cells.</summary>
		private static int SpaceAt(DungeonPlan plan, Vector3 at, int had)
		{
			var cell = new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt((at.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
			int found = -1;
			for (int y = -1; y <= 1; y++)
			{
				for (int z = -1; z <= 1; z++)
				{
					for (int x = -1; x <= 1; x++)
					{
						var c = new Cell(cell.X + x, cell.Y + y, cell.Z + z);
						if (!plan.Inside(c) || plan[c].Use == CellUse.Empty)
						{
							continue;
						}
						if (plan[c].Space == had)
						{
							return had;
						}
						found = found < 0 || x == 0 && y == 0 && z == 0 ? plan[c].Space : found;
					}
				}
			}
			return found;
		}
	}
}
#endif
