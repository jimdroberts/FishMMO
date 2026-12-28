using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// A building's flames, lamps and smoke as the game's own site emitters: the same light, flicker, sparks and smoke as the
	/// world's towns have, with the same limits on how many burn at once.
	/// </summary>
	public static class StructureLights
	{
		public static List<SceneEmitter> Of(StructureBuilt built, Vector3 centre, Func<StructurePiece, PieceModel> models)
		{
			var list = new List<SceneEmitter>();
			StructureProbe cover = null;
			for (int i = 0; i < built.Marks.Count; i++)
			{
				StructureMark mark = built.Marks[i];
				Vector3 at = mark.Position - centre;
				uint seed = StructureRandom.Mix((uint)built.Spec.Seed * 7919u + (uint)i * 104729u);
				float size = Math.Max(0.3f, mark.Size);
				void Add(SceneEmitterKind kind, float reach, float up = 0f) => list.Add(new SceneEmitter { Position = at + new Vector3(0f, up, 0f), Kind = kind, Seed = seed, Reach = reach });
				switch (mark.Kind)
				{
					case MarkKind.Lantern:
						Add(SceneEmitterKind.Lamp, 0f);
						break;
					case MarkKind.Torch:
						Add(SceneEmitterKind.Torch, 7f * size);
						break;
					case MarkKind.Candle:
						Add(SceneEmitterKind.Indoor, 3.5f * size);
						break;
					case MarkKind.Fire:
					case MarkKind.Brazier:
						cover = cover ?? new StructureProbe(new List<StructurePiece>(built.Pieces), models, (x, z) => 0f);
						if (cover.Covered(mark.Position + new Vector3(0f, 0.6f, 0f), 9f))
						{
							// Its smoke goes up a chimney, and its light is the room's.
							Add(SceneEmitterKind.Hearth, 0f);
							Add(SceneEmitterKind.Indoor, 6f * size, 0.8f);
						}
						else Add(SceneEmitterKind.Fire, 0f);
						break;
					case MarkKind.Magic:
						seed = SceneGlow.WithFlicker(SceneGlow.WithHue(seed, Hue(mark.Colour.a > 0 ? mark.Colour : (Color32)built.Palette.Glow)), false);
						Add(SceneEmitterKind.Glow, SceneGlow.Range * size);
						break;
					case MarkKind.Smoke:
						Add(SceneEmitterKind.Smoke, 0f);
						break;
					case MarkKind.Embers:
						Add(SceneEmitterKind.Forge, 0f);
						break;
					case MarkKind.Drip:
						Add(SceneEmitterKind.Drip, 0f);
						break;
					// Panes glow by their material.
					case MarkKind.Window:
						break;
				}
			}
			return list;
		}

		/// <summary>The game's glow nearest to a colour.</summary>
		private static SceneGlowHue Hue(Color colour)
		{
			SceneGlowHue best = SceneGlowHue.Rune;
			float least = float.MaxValue;
			foreach (SceneGlowHue hue in (SceneGlowHue[])Enum.GetValues(typeof(SceneGlowHue)))
			{
				Color tint = SceneGlow.Colour(hue);
				float r = tint.r - colour.r, g = tint.g - colour.g, b = tint.b - colour.b, off = r * r + g * g + b * b;
				if (off >= least) continue;
				least = off;
				best = hue;
			}
			return best;
		}
	}
}
