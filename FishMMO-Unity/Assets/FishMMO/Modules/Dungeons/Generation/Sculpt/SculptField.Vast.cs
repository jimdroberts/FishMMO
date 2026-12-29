using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What is different about the rock of a great area: one vault over all of it, isles and bridges that are rock through and
	// through, cliffs that stand far out over the walks at their foot, and ribs of rock along drops.
	public sealed partial class SculptField
	{
		/// <summary>Whether the drops of an area have a rib of rock along them where others have a railing.</summary>
		internal static bool Parapet(AreaDesign area) => area != null && !area.Has(AreaWays.Rails);

		/// <summary>The storey a column's highest open stretch ends at, or -1 where there is no such column.</summary>
		private int Head(int x, int z)
		{
			Span[] column = Within(x, z) ? spans[Column(x, z)] : null;
			return column == null || column[column.Length - 1].Slab ? -1 : column[column.Length - 1].High;
		}

		/// <summary>
		/// The roof as one vault: over the corner of four columns it is as high as the lowest of them, and in between it goes
		/// from one corner to the next. It only ever comes down into air nobody walks in, never up into another's floor.
		/// </summary>
		private float Vault(float x, float z, in Post p, in Span span, in Laid at)
		{
			float Over(int cx, int cz)
			{
				int least = 1000, there = 0;
				for (int i = 0; i < 4; i++)
				{
					int head = Head(cx - 1 + (i & 1), cz - 1 + (i >> 1));
					if (head >= 0)
					{
						there++;
						least = least < head ? least : head;
					}
				}
				// It comes down a little towards the walls.
				return (least + 1) * Storey - (4 - there) * 0.55f;
			}
			float fx = Mathf.Clamp01(p.W / Size), fz = Mathf.Clamp01(p.S / Size);
			fx = fx * 0.6f + 0.4f * fx * fx * (3f - 2f * fx);
			fz = fz * 0.6f + 0.4f * fz * fz * (3f - 2f * fz);
			float a = Over(p.Cx, p.Cz), b = Over(p.Cx + 1, p.Cz), c = Over(p.Cx, p.Cz + 1), d = Over(p.Cx + 1, p.Cz + 1);
			float low = a + (b - a) * fx, high = c + (d - c) * fx, roof = low + (high - low) * fz;
			float crag = SculptNoise.Flat(x * 0.21f, z * 0.21f, seed + 51), broad = SculptNoise.Flat(x * 0.07f, z * 0.07f, seed + 52);
			roof -= 0.1f + (1.5f * crag * crag + 1.3f * broad) * Mathf.Max(0.5f, rough) + Hang(x, z, 1) * 0.6f;
			if (span.Use != CellUse.Air)
			{
				roof = Mathf.Max(roof, at.Floor + 4.1f);
			}
			return Mathf.Min(roof, span.Top);
		}

		/// <summary>Whether a column goes on at the height of a slab: a floor about as high, or the rock it hangs on.</summary>
		private bool Bears(int x, int z, int storey)
		{
			Span[] column = Within(x, z) ? spans[Column(x, z)] : null;
			if (column == null)
			{
				return true;
			}
			foreach (Span span in column)
			{
				if (span.Low < storey && span.High >= storey)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The underside of an isle, a bridge or a ledge: thin at its rim and thicker the farther in, down to a keel.</summary>
		private float Underside(float x, float z, in Post p, in Span span, in Laid at)
		{
			int storey = span.High + 1;
			float rim = 9f * 9f;
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					if (Bears(p.Cx + i, p.Cz + j, storey))
					{
						continue;
					}
					float dx = Mathf.Max(0f, Mathf.Max((p.Cx + i) * Size - x, x - (p.Cx + i + 1) * Size)), dz = Mathf.Max(0f, Mathf.Max((p.Cz + j) * Size - z, z - (p.Cz + j + 1) * Size));
					rim = Mathf.Min(rim, dx * dx + dz * dz);
				}
			}
			rim = Mathf.Sqrt(rim);
			float crag = SculptNoise.Flat(x * 0.45f, z * 0.45f, seed + 53), broad = SculptNoise.Flat(x * 0.14f, z * 0.14f, seed + 54), blocks = SculptNoise.Blocks(x * 0.55f, z * 0.55f, seed + 55, out _);
			float deep = rim * (0.45f + 0.75f * broad) + Mathf.Min(1f, rim) * (1.1f * blocks + 0.8f * crag) * Mathf.Max(0.5f, rough);
			float top = storey * Storey - 0.62f, least = span.Use != CellUse.Air ? at.Floor + 4.1f : span.Base + (area.Deadly && span.Low == Low.Y ? area.Surface + 1.5f : 1f);
			// Room under it for whoever goes there.
			return Mathf.Min(top, Mathf.Max(top - deep, least));
		}

		/// <summary>The height of the roof over a place; where there is none of this skin, the given one.</summary>
		internal float RoofAt(float x, float z, float otherwise)
		{
			int cx = Mathf.FloorToInt(x / Size), cz = Mathf.FloorToInt(z / Size);
			if (!Has(cx, cz))
			{
				return otherwise;
			}
			Prepare(x, z, cx, cz, out Post p);
			float top = (Head(cx, cz) + 1) * Storey;
			if (top <= 0f)
			{
				return otherwise;
			}
			for (float down = 0.1f; down < 150f; down += 0.45f)
			{
				if (At(p, top - down) > 0f)
				{
					return top - down;
				}
			}
			return otherwise;
		}
	}
}
