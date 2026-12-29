using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What breaks up the high outer walls of castles and towers, so that they read as built from far off.
	public static partial class AreaPieces
	{
		/// <summary>A bay with three lit windows that stands out from a high wall on stepped brackets, under a roof of its own.</summary>
		public static readonly AreaPiece Oriel = new AreaPiece("Oriel", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			const float Face = 0.5f, Deep = 1.9f;
			float half = 1.35f * s.Wide, slant = half * 0.52f, sill = 1f, head = 3.35f, eaves = 4f, inner = Face - 0.3f;
			// Three sides of an eight-sided bay, seen from above.
			Vector3 On(float x, float y, float z) => w.OnCliff(s, x, y, z);
			var plan = new[] { new Vector2(-half, inner), new Vector2(-half, Face + (Deep - Face) * 0.45f), new Vector2(-slant, Deep), new Vector2(slant, Deep), new Vector2(half, Face + (Deep - Face) * 0.45f), new Vector2(half, inner) };
			Vector2 Out(Vector2 p, float by) => new Vector2(p.x + Mathf.Sign(p.x) * by, p.y <= inner ? p.y : p.y + by);
			void Band(int list, float y0, float y1, float by0, float by1)
			{
				for (int i = 0; i + 1 < plan.Length; i++)
				{
					Vector2 a = Out(plan[i], by0), b = Out(plan[i + 1], by0), c = Out(plan[i + 1], by1), d = Out(plan[i], by1);
					w.Stone.Four(list, On(a.x, y0, a.y), On(b.x, y0, b.y), On(c.x, y1, c.y), On(d.x, y1, d.y), On(0f, (y0 + y1) * 0.5f, inner));
				}
			}
			void Shelf(int list, float y, float by0, float by1, bool under)
			{
				for (int i = 0; i + 1 < plan.Length; i++)
				{
					Vector2 a = Out(plan[i], by0), b = Out(plan[i + 1], by0), c = Out(plan[i + 1], by1), d = Out(plan[i], by1);
					w.Stone.Four(list, On(a.x, y, a.y), On(b.x, y, b.y), On(c.x, y, c.y), On(d.x, y, d.y), On(0f, y + (under ? 1f : -1f), inner));
				}
			}
			// Brackets, each course further out than the one under it.
			int steps = far ? 2 : 4;
			for (int k = 0; k < steps; k++)
			{
				float t0 = (float)k / steps, y0 = Mathf.Lerp(-1.9f, 0.1f, t0), y1 = Mathf.Lerp(-1.9f, 0.1f, (k + 1f) / steps), t = 0.28f + 0.72f * (k + 1f) / steps, wide = half * (0.42f + 0.58f * t);
				w.Block(W.Trim, s, -wide, wide, y0, y1, inner, Face + (Deep - Face) * t * 0.92f, far ? 0f : 0.09f);
			}
			Shelf(W.Trim, 0.1f, -0.25f, 0.1f, true);
			Band(W.Trim, 0.1f, 0.34f, 0.1f, 0.1f);
			Shelf(W.Trim, 0.34f, 0.1f, 0f, false);
			Band(W.Rock, 0.34f, sill, 0f, 0f);
			Shelf(W.Trim, sill, 0f, 0.09f, true);
			Band(W.Trim, sill, sill + 0.12f, 0.09f, 0.09f);
			Shelf(W.Trim, sill + 0.12f, 0.09f, -0.12f, false);
			Shelf(W.Trim, head, -0.12f, 0.07f, true);
			Band(W.Trim, head, head + 0.2f, 0.07f, 0.12f);
			Band(W.Rock, head + 0.2f, eaves - 0.18f, 0f, 0f);
			Shelf(W.Trim, eaves - 0.18f, 0f, 0.22f, true);
			Band(W.Trim, eaves - 0.18f, eaves, 0.22f, 0.26f);
			// The panes lie back between posts at the corners.
			w.Lit.Colour = s.Seed % 5 == 4 ? new Vector4(0.035f, 0.045f, 0.06f, 1f) : AreaWorks.Of(Lamplight, 1.35f, 1f);
			for (int i = 0; i + 1 < plan.Length; i++)
			{
				Vector2 a = Out(plan[i], -0.1f), b = Out(plan[i + 1], -0.1f), middle = (a + b) * 0.5f, along = b - a;
				float long_ = along.magnitude;
				if (i == 0 || i + 2 == plan.Length)
				{
					// The cheeks beside the wall are stone.
					w.Stone.Four(W.Rock, On(plan[i].x, sill, plan[i].y), On(plan[i + 1].x, sill, plan[i + 1].y), On(plan[i + 1].x, head, plan[i + 1].y), On(plan[i].x, head, plan[i].y), On(0f, 2f, inner));
					continue;
				}
				Quaternion turn = Quaternion.LookRotation(On(middle.x, 0f, middle.y) - On(middle.x + along.y, 0f, middle.y - along.x), Vector3.up);
				w.Lit.Block(On(middle.x, (sill + head) * 0.5f, middle.y), new Vector3(long_ * 0.5f, (head - sill) * 0.5f, 0.02f), turn);
				if (far)
				{
					continue;
				}
				int panes = Mathf.Max(2, Mathf.RoundToInt(long_ / 0.55f));
				for (int k = 1; k < panes; k++)
				{
					Vector2 at = Vector2.Lerp(a, b, (float)k / panes);
					w.Stone.Block(W.Trim, On(at.x, (sill + head) * 0.5f, at.y), new Vector3(0.04f, (head - sill) * 0.5f, 0.07f), turn, 0.02f);
				}
				w.Stone.Block(W.Trim, On(middle.x, head - 0.7f, middle.y), new Vector3(long_ * 0.5f, 0.045f, 0.07f), turn, 0.02f);
				for (float y = sill + 0.42f; y < head - 0.8f; y += 0.34f)
				{
					w.Stone.Block(W.Iron, On(middle.x, y, middle.y), new Vector3(long_ * 0.5f, 0.014f, 0.035f), turn, 0f);
				}
			}
			for (int i = 1; i + 1 < plan.Length; i++)
			{
				w.Stone.Post(W.Trim, On(plan[i].x * 0.96f, sill + 0.1f, plan[i].y - 0.06f), head - sill - 0.08f, 0.13f, far ? 4 : 8, 0f);
			}
			// A steep roof against the wall, with a knob on it.
			Vector2 ridge = new Vector2(half * 0.3f, inner);
			const float Peak = 6.1f;
			for (int i = 0; i + 1 < plan.Length; i++)
			{
				Vector2 a = Out(plan[i], 0.34f), b = Out(plan[i + 1], 0.34f);
				float xa = Mathf.Clamp(plan[i].x, -ridge.x, ridge.x), xb = Mathf.Clamp(plan[i + 1].x, -ridge.x, ridge.x);
				int rows = far ? 1 : 4;
				for (int k = 0; k < rows; k++)
				{
					// Each course of slates hangs a little over the next, and the whole is drawn in like a bell.
					float t0 = (float)k / rows, t1 = (k + 1f) / rows, b0 = t0 * (1.35f - 0.35f * t0), b1 = t1 * (1.35f - 0.35f * t1), lift = k == 0 || far ? 0f : 0.05f;
					Vector3 p = Vector3.Lerp(On(a.x, eaves, a.y), On(xa, eaves, inner), b0), q = Vector3.Lerp(On(b.x, eaves, b.y), On(xb, eaves, inner), b0);
					Vector3 u = Vector3.Lerp(On(b.x, eaves, b.y), On(xb, eaves, inner), b1), v = Vector3.Lerp(On(a.x, eaves, a.y), On(xa, eaves, inner), b1);
					Vector3 y0 = Vector3.up * ((Peak - eaves) * t0 + lift), y1 = Vector3.up * ((Peak - eaves) * t1);
					w.Stone.Four(W.Roof, p + y0, q + y0, u + y1, v + y1, On(0f, eaves, inner));
				}
			}
			Shelf(W.Trim, eaves, 0.26f, 0.34f, true);
			w.Stone.Lathe(W.Iron, On(0f, Peak - 0.1f, inner + 0.12f), far ? 5 : 9, new[] { V(0f, 0.05f), V(0.12f, 0.13f), V(0.24f, 0.05f), V(0.8f, 0.012f) });
		}) { Shines = true };

		/// <summary>A flat pier up a high wall that begins on brackets over the heads of those who walk below, and ends in a small gable.</summary>
		public static readonly AreaPiece WallShaft = new AreaPiece("Wall shaft", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float half = 0.95f * s.Wide, top = s.High - 0.9f;
			const float In = 0.2f, Deep = 1.25f;
			for (int k = 0; k < 3; k++)
			{
				float t = (k + 1f) / 3f;
				w.Block(W.Trim, s, -half * (0.5f + 0.5f * t), half * (0.5f + 0.5f * t), -1.5f + 0.5f * k, -1f + 0.5f * k, In, Mathf.Lerp(0.6f, Deep + 0.1f, t), far ? 0f : 0.08f);
			}
			int tiers = Mathf.Max(1, Mathf.RoundToInt(top / (Tier * 2f)));
			for (int tier = 0; tier < tiers; tier++)
			{
				float low = top * tier / tiers, high = top * (tier + 1f) / tiers, deep = Deep - 0.1f * tier / tiers;
				int courses = far ? 1 : Mathf.Max(1, Mathf.RoundToInt((high - low - 0.3f) / 1.15f));
				for (int i = 0; i < courses; i++)
				{
					float y0 = Mathf.Lerp(low, high - 0.3f, (float)i / courses), y1 = Mathf.Lerp(low, high - 0.3f, (i + 1f) / courses), in_ = far ? 0f : 0.035f * Hash(i, tier, 5, s.Seed);
					w.Block((i & 1) == 0 ? W.Trim : W.Rock, s, -half + in_, half - in_, y0, y1, In, deep - in_, 0.05f);
				}
				w.Block(W.Trim, s, -half - 0.12f, half + 0.12f, high - 0.3f, high, In, deep + 0.14f, 0.06f);
			}
			// A gable on its head, water runs off it to both sides.
			Vector3 inside = w.OnCliff(s, 0f, top, In);
			float wide = half + 0.2f, front = Deep + 0.2f, peak = top + 1.1f;
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Stone.Four(W.Roof, w.OnCliff(s, hand * wide, top, In), w.OnCliff(s, hand * wide, top, front), w.OnCliff(s, 0f, peak, front), w.OnCliff(s, 0f, peak, In), inside);
			}
			w.Stone.Three(W.Trim, w.OnCliff(s, -wide, top, front - 0.05f), w.OnCliff(s, wide, top, front - 0.05f), w.OnCliff(s, 0f, peak, front - 0.05f), inside);
		});

		/// <summary>A long cloth hung from a bar on a high wall, in the colours of the place, with its sign on it: as long as its height.</summary>
		public static readonly AreaPiece WallBanner = new AreaPiece("Wall banner", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float half = 1.05f * s.Wide, top = s.High - 0.5f, long_ = s.High - 1f, face = 0.72f;
			w.Block(W.Wood, s, -half - 0.22f, half + 0.22f, top - 0.05f, top + 0.05f, face - 0.05f, face + 0.05f, 0.02f);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Block(W.Iron, s, hand * half * 0.8f - 0.05f, hand * half * 0.8f + 0.05f, top - 0.09f, top + 0.09f, 0.2f, face + 0.09f, 0.02f);
				if (!far)
				{
					w.Stone.Blob(W.Iron, w.OnCliff(s, hand * (half + 0.27f), top, face), s.Turn, 8, way => way * 0.09f);
				}
			}
			Color cloth = w.Design.Cloth, pale = Color.Lerp(cloth, new Color(0.66f, 0.54f, 0.3f), 0.85f), deep = cloth * 0.55f;
			int rows = far ? 3 : Mathf.Clamp(Mathf.RoundToInt(long_ * 2.6f), 12, 34), columns = far ? 1 : 12;
			Vector3 out_ = w.OnCliff(s, 0f, 0f, 1f) - w.OnCliff(s, 0f, 0f, 0f);
			Vector3 At(float x, float t)
			{
				float fold = far ? 0f : 0.05f * (0.3f + t) * Mathf.Sin(x * 6f + s.Seed % 7 + t * 2.4f) + 0.07f * t * Mathf.Sin(t * 6f + s.Seed % 5);
				// Three tails, the middle one the longest.
				float end = long_ - 0.9f * Mathf.Abs(Mathf.Repeat(x * 1.5f + 0.5f, 1f) - 0.5f) * 1.2f - 0.5f * Mathf.Abs(x);
				return w.OnCliff(s, x * half * (1f - 0.03f * t), top - 0.05f - t * end, face + 0.1f + fold);
			}
			for (int row = 0; row < rows; row++)
			{
				for (int column = 0; column < columns; column++)
				{
					float x0 = Mathf.Lerp(-1f, 1f, (float)column / columns), x1 = Mathf.Lerp(-1f, 1f, (column + 1f) / columns), t0 = (float)row / rows, t1 = (row + 1f) / rows;
					float x = (x0 + x1) * 0.5f, down = (t0 + t1) * 0.5f * long_ / half, sign = Mathf.Abs(x) + Mathf.Abs(down - 1.5f) * 0.8f;
					bool border = !far && (column == 0 || column == columns - 1 || row == 0), device = !far && (sign < 0.72f && sign > 0.46f || sign < 0.24f), stripe = !far && down > 2.9f && Mathf.Repeat(down, 0.9f) < 0.24f;
					w.Paint.Colour = AreaWorks.Of(border || device ? pale : stripe ? deep : cloth, 1f, 0.03f * (t0 + t1));
					Vector3 a = At(x0, t0), b = At(x1, t0), c = At(x1, t1), d = At(x0, t1);
					w.Paint.Four(a, b, c, d, a - out_ * 5f, 1f, 1f);
				}
			}
		});
	}
}
