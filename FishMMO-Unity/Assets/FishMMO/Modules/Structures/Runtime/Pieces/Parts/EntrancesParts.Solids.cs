using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	internal static partial class EntrancesParts
	{
		/// <summary>How far apart the skin is felt for, and how wide a stretch of it one box takes, metres.</summary>
		private const float Feel = 0.08f, Patch = 0.4f;

		/// <summary>
		/// What of a part a body meets: over the ankle, under the head. A part made larger is met lower down, and beside a
		/// raised floor under its own foot; what ends below the ankle is stepped over.
		/// </summary>
		private const float Foot = -0.5f, Ankle = 0.1f, Head = 2f;

		/// <summary>
		/// Makes solid what of a part's skin stands out of its boxes where players come up against it. A part is drawn up to three
		/// times its size: a bulge nobody would notice on a small one could be walked into on a large one.
		/// </summary>
		/// <remarks>
		/// No box reaches farther than what is drawn, so none stands in a way that looks open.
		/// </remarks>
		private static void Hug(PieceBuilder b)
		{
			// Only the nearest level is ever run into.
			if (b.Level > 0) return;
			var found = new SortedDictionary<(int, int), (Vector3 Low, Vector3 High)>();
			int own = b.Model.Solids.Count;
			void Touch(Vector3 at)
			{
				if (at.y < Foot || at.y > Head) return;
				for (int i = 0; i < own; i++)
				{
					if (Inside(b.Model.Solids[i], at)) return;
				}
				var key = ((int)Math.Floor(at.x / Patch), (int)Math.Floor(at.z / Patch));
				found[key] = found.TryGetValue(key, out var box) ? (Vector3.Min(box.Low, at), Vector3.Max(box.High, at)) : (at, at);
			}
			foreach (KeyValuePair<Surface, MeshPart> pair in b.Model.Parts)
			{
				if (Soft(pair.Key)) continue;
				MeshPart part = pair.Value;
				for (int t = 0; t < part.Triangles.Count; t += 3)
				{
					Vector3 p = part.Positions[part.Triangles[t]], q = part.Positions[part.Triangles[t + 1]], r = part.Positions[part.Triangles[t + 2]];
					if (Math.Max(p.y, Math.Max(q.y, r.y)) < Ankle || Math.Min(p.y, Math.Min(q.y, r.y)) > Head) continue;
					float longest = Math.Max(StructureMath.Length(q - p), Math.Max(StructureMath.Length(r - p), StructureMath.Length(r - q)));
					int steps = Math.Max(1, (int)Math.Ceiling(longest / Feel));
					for (int i = 0; i <= steps; i++)
					{
						for (int k = 0; k <= steps - i; k++) Touch(p + (q - p) * (i / (float)steps) + (r - p) * (k / (float)steps));
					}
				}
			}
			foreach ((Vector3 low, Vector3 high) in Joined(found))
			{
				if (high.y < Ankle) continue;
				// A skin seen edge on is still a finger thick.
				Vector3 thin = Vector3.Max(high - low, V(0.06f, 0.06f, 0.06f));
				b.Solid((low + high) * 0.5f, thin);
			}
		}

		/// <summary>Neighbours that lie in one line become one box.</summary>
		private static List<(Vector3 Low, Vector3 High)> Joined(SortedDictionary<(int, int), (Vector3 Low, Vector3 High)> cells)
		{
			var boxes = new List<(Vector3 Low, Vector3 High)>(cells.Values);
			for (int axis = 0; axis < 2; axis++)
			{
				for (int i = 0; i < boxes.Count; i++)
				{
					for (int k = i + 1; k < boxes.Count; k++)
					{
						(Vector3 low, Vector3 high) a = boxes[i], c = boxes[k];
						bool line = axis == 0 ? Near(a.low.z, c.low.z) && Near(a.high.z, c.high.z) && a.low.x <= c.high.x + Feel && c.low.x <= a.high.x + Feel
							: Near(a.low.x, c.low.x) && Near(a.high.x, c.high.x) && a.low.z <= c.high.z + Feel && c.low.z <= a.high.z + Feel;
						if (!line) continue;
						boxes[i] = (Vector3.Min(a.low, c.low), Vector3.Max(a.high, c.high));
						boxes.RemoveAt(k);
						k = i;
					}
				}
			}
			return boxes;
		}

		private static bool Near(float a, float b) => Math.Abs(a - b) < 0.09f;

		private static bool Inside(in SolidBox box, Vector3 at)
		{
			Vector3 own = box.Upright ? at - box.Centre : box.Turn.Undo(at - box.Centre);
			const float skin = 0.04f;
			return Math.Abs(own.x) <= box.Size.x * 0.5f + skin && Math.Abs(own.y) <= box.Size.y * 0.5f + skin && Math.Abs(own.z) <= box.Size.z * 0.5f + skin;
		}

		/// <summary>What gives way to whoever walks into it.</summary>
		private static bool Soft(Surface surface)
		{
			return surface == Surface.Props || surface == Surface.Leaves || surface == Surface.Cloth || surface == Surface.ClothTrim || surface == Surface.Snow || surface == Surface.Rope || surface == Surface.Glow;
		}
	}
}
