using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// The roofs of a castle's houses and corners.
	public static partial class AreaPieces
	{
		/// <summary>A steep roof of slates over a house: its size is half its width without the eaves, the other end half its length.</summary>
		public static readonly AreaPiece Gable = new AreaPiece("Gable", PiecePlace.Open, (s, w, r) =>
		{
			const float Eaves = 1.15f, Skirt = 0.5f;
			bool far = w.Stone.Far;
			float half = s.Wide + 0.4f, along = s.To.x + 0.4f, high = s.High, pitch = high / half;
			Vector3 up = Vector3.up, way = s.Way, right = s.Turn * Vector3.right, under = s.At + up * (high * 0.3f);
			Vector3 P(float x, float y, float z) => s.At + right * x + up * y + way * z;
			// The rows of slates, each over the one below it, a little uneven.
			int rows = far ? 3 : Mathf.Max(8, Mathf.RoundToInt((half + Eaves) * 1.5f)), parts = far ? 1 : Mathf.Max(4, Mathf.RoundToInt(along * 0.8f));
			float end = along + 0.75f;
			for (int hand = -1; hand <= 1; hand += 2)
			{
				float Down(float x) => (half - x) * pitch + (x > half ? (x - half) * (pitch - Skirt) : 0f);
				for (int row = 0; row < rows; row++)
				{
					float x0 = (half + Eaves) * (1f - (float)row / rows), x1 = (half + Eaves) * (1f - (row + 1f) / rows);
					for (int k = 0; k < parts; k++)
					{
						float z0 = Mathf.Lerp(-end, end, (float)k / parts), z1 = Mathf.Lerp(-end, end, (k + 1f) / parts);
						float lift = far ? 0.12f : 0.15f + 0.07f * Hash(row, k, hand + 2, s.Seed), slip = far || row == 0 ? 0f : 0.1f * Hash(row, k, hand + 5, s.Seed);
						float x = x0 + slip;
						Vector3 a = P(hand * x, Down(x) + lift, z0), b = P(hand * x, Down(x) + lift, z1), c = P(hand * x1, Down(x1) + 0.06f, z1), d = P(hand * x1, Down(x1) + 0.06f, z0);
						w.Stone.Four(W.Roof, a, b, c, d, under);
						if (!far)
						{
							Vector3 fall = up * -(lift + 0.03f);
							w.Stone.Four(W.Roof, a + fall, b + fall, b, a, under);
						}
					}
				}
				// Boards under the eaves, along both sides and at both ends, or one would see the sky through them from below.
				Vector3 over = P(0f, high * 3f + 10f, 0f);
				w.Stone.Four(W.Wood, P(hand * (half + Eaves), Down(half + Eaves) - 0.06f, -end), P(hand * (half + Eaves), Down(half + Eaves) - 0.06f, end), P(hand * (half - 0.3f), Down(half - 0.3f) - 0.12f, end), P(hand * (half - 0.3f), Down(half - 0.3f) - 0.12f, -end), over, 0.6f, 0.6f);
				for (int face = -1; face <= 1; face += 2)
				{
					w.Stone.Four(W.Wood, P(hand * half, Down(half) - 0.06f, face * (along - 0.3f)), P(hand * half, Down(half) - 0.06f, face * end), P(0f, high - 0.06f, face * end), P(0f, high - 0.06f, face * (along - 0.3f)), over, 0.6f, 0.6f);
				}
				// Boards along the gable's edges, and the ends of the rafters under the eaves.
				for (int face = -1; face <= 1; face += 2)
				{
					float z = face * (end - 0.05f);
					Vector3 foot = P(hand * (half + Eaves), Down(half + Eaves) - 0.12f, z), knee = P(hand * half, Down(half) - 0.12f, z), head = P(0f, high + 0.02f, z);
					w.Stone.Turned(W.Wood, new[] { foot, knee, head }, new[] { 0.17f, 0.19f, 0.19f }, 4);
				}
				for (int k = 0; k <= parts * 2 && !far; k++)
				{
					float z = Mathf.Lerp(-along, along, k / (parts * 2f));
					w.Stone.Turned(W.Wood, new[] { P(hand * (half - 0.6f), Down(half - 0.6f) - 0.34f, z), P(hand * (half + Eaves - 0.12f), Down(half + Eaves - 0.12f) - 0.22f, z) }, new[] { 0.1f, 0.1f }, 4);
				}
			}
			// The ridge.
			w.Stone.Block(W.Roof, P(0f, high + 0.12f, 0f), new Vector3(0.3f, 0.14f, end + 0.02f), s.Turn, far ? 0f : 0.09f);
			for (int face = -1; face <= 1; face += 2)
			{
				// The gable: plaster between beams, with a lit window high up.
				float z = face * (along - 0.15f);
				Vector3 behind = P(0f, high * 0.4f, 0f);
				w.Stone.Three(W.Trim, P(-half, 0f, z), P(half, 0f, z), P(0f, high - 0.05f, z), behind);
				w.Stone.Turned(W.Iron, new[] { P(0f, high + 0.2f, face * end), P(0f, high + 1.5f, face * end) }, new[] { 0.07f, 0.02f }, 5);
				if (far)
				{
					continue;
				}
				void Beam(float x0, float y0, float x1, float y1, float thick)
				{
					Vector3 a = P(x0, y0, z + face * 0.06f), b = P(x1, y1, z + face * 0.06f), line = b - a;
					w.Stone.Boss(W.Wood, (a + b) * 0.5f, line * 0.5f, Vector3.Cross(line.normalized, way * face) * thick, way * (face * 0.12f), 0.03f);
				}
				Beam(-half + 0.1f, 0.16f, half - 0.1f, 0.16f, 0.2f);
				for (int tier = 1; tier <= 3; tier++)
				{
					float y = high * tier * 0.26f, x = half * (1f - tier * 0.26f) - 0.15f;
					Beam(-x, y, x, y, 0.14f);
					float below = y - high * 0.26f;
					for (int k = -2; k <= 2; k++)
					{
						float at = k * half * 0.36f, top = Mathf.Min(y, high * (1f - Mathf.Abs(at) / half) - 0.2f);
						if (top > below + 0.5f && !(k == 0 && tier == 2))
						{
							Beam(at, below + 0.1f, at, top - 0.1f, 0.12f);
						}
					}
				}
				float sill = high * 0.26f + 0.35f, tall = Mathf.Min(1.9f, high * 0.26f - 0.7f);
				if (tall > 0.7f)
				{
					Vector3 middle = P(0f, sill + tall * 0.5f, z + face * 0.08f);
					w.Lit.Colour = AreaWorks.Of(Lamplight, 1.3f, 1f);
					w.Lit.Block(middle, new Vector3(0.62f, tall * 0.5f, 0.03f), s.Turn);
					Beam(-0.7f, sill - 0.08f, 0.7f, sill - 0.08f, 0.11f);
					Beam(-0.7f, sill - 0.1f, -0.7f, sill + tall + 0.1f, 0.1f);
					Beam(0.7f, sill - 0.1f, 0.7f, sill + tall + 0.1f, 0.1f);
					Beam(0f, sill, 0f, sill + tall, 0.045f);
					Beam(-0.62f, sill + tall * 0.5f, 0.62f, sill + tall * 0.5f, 0.045f);
				}
			}
			// A chimney of stone on one side.
			float cx = (Hash(1, 2, 3, s.Seed) < 0.5f ? -1f : 1f) * half * 0.34f, cz = along * (Hash(4, 5, 6, s.Seed) - 0.5f) * 1.1f, foot_ = high * 0.5f, crown = high + 1.5f;
			for (int k = 0; k < (far ? 1 : 7); k++)
			{
				float a = Mathf.Lerp(foot_, crown, far ? 0f : k / 7f), b = Mathf.Lerp(foot_, crown, far ? 1f : (k + 1f) / 7f), in_ = far ? 0f : 0.04f * Hash(k, 1, 1, s.Seed);
				w.Stone.Block(W.Rock, P(cx, (a + b) * 0.5f, cz), new Vector3(0.75f - in_, (b - a) * 0.5f, 0.75f - in_), s.Turn, far ? 0f : 0.05f);
			}
			w.Stone.Block(W.Trim, P(cx, crown + 0.12f, cz), new Vector3(0.95f, 0.14f, 0.95f), s.Turn, 0.05f);
			w.Stone.Stop(P(0f, high * 0.22f, 0f), new Vector3(half * 0.8f, high * 0.22f, along), s.Turn.eulerAngles.y);
			w.Stone.Stop(P(0f, high * 0.65f, 0f), new Vector3(half * 0.36f, high * 0.24f, along), s.Turn.eulerAngles.y);
		}) { Stops = true, Shines = true };

		/// <summary>
		/// The low roof of a temple: marble tiles in rows, a rib over every joint between them, and at both ends a pediment with a
		/// carved disc in it. Sized as <see cref="Gable"/>.
		/// </summary>
		public static readonly AreaPiece Pediment = new AreaPiece("Pediment", PiecePlace.Open, (s, w, r) =>
		{
			const float Eaves = 0.8f, Foot = 0.9f;
			bool far = w.Stone.Far;
			float half = s.Wide + 0.35f, along = s.To.x + 0.35f, high = s.High - Foot, edge = half + Eaves, end = along + Eaves, pitch = high / edge;
			Vector3 up = Vector3.up, way = s.Way, right = s.Turn * Vector3.right;
			Vector3 P(float x, float y, float z) => s.At + right * x + up * y + way * z;
			// The frieze it lies on, a row of blocks under the cornice, and the cornice.
			w.Stone.Block(W.Rock, P(0f, 0.22f, 0f), new Vector3(half - 0.1f, 0.24f, along - 0.1f), s.Turn, far ? 0f : 0.03f);
			w.Stone.Block(W.Trim, P(0f, Foot - 0.14f, 0f), new Vector3(edge, 0.15f, end), s.Turn, far ? 0f : 0.05f);
			if (!far)
			{
				for (int face = 0; face < 4; face++)
				{
					bool side = (face & 1) == 0;
					float hand = face < 2 ? 1f : -1f, length = side ? along : half, off = side ? half : along;
					int teeth = Mathf.RoundToInt(length * 2f / 0.62f);
					for (int k = 0; k < teeth; k++)
					{
						float at = Mathf.Lerp(-length, length, (k + 0.5f) / teeth);
						w.Stone.Block(W.Trim, side ? P(hand * (off + 0.18f), Foot - 0.42f, at) : P(at, Foot - 0.42f, hand * (off + 0.18f)), side ? new Vector3(0.24f, 0.13f, 0.17f) : new Vector3(0.17f, 0.13f, 0.24f), s.Turn, 0f);
					}
				}
			}
			int rows = far ? 1 : Mathf.Max(4, Mathf.RoundToInt(edge / 1.2f)), ribs = Mathf.Max(3, Mathf.RoundToInt(end * 2f / (far ? 4f : 1.25f)));
			for (int hand = -1; hand <= 1; hand += 2)
			{
				float Up(float x) => Foot + (edge - x) * pitch;
				for (int row = 0; row < rows; row++)
				{
					float x0 = edge * (1f - (float)row / rows), x1 = edge * (1f - (row + 1f) / rows), lift = far ? 0f : 0.09f;
					Vector3 a = P(hand * x0, Up(x0) + lift, -end), b = P(hand * x0, Up(x0) + lift, end), c = P(hand * x1, Up(x1) + 0.01f, end), d = P(hand * x1, Up(x1) + 0.01f, -end), under = P(0f, 0f, 0f);
					w.Stone.Four(W.Roof, a, b, c, d, under, 0.86f, 1f);
					if (!far)
					{
						w.Stone.Four(W.Roof, a - up * 0.12f, b - up * 0.12f, b, a, under);
					}
				}
				for (int k = 0; k <= ribs; k++)
				{
					float z = Mathf.Lerp(-end + 0.1f, end - 0.1f, (float)k / ribs);
					w.Stone.Turned(W.Roof, new[] { P(hand * (edge + 0.04f), Up(edge) + 0.1f, z), P(0f, Foot + high + 0.08f, z) }, new[] { 0.13f, 0.13f }, far ? 3 : 6);
					if (!far)
					{
						// A small upright leaf where each of them ends.
						w.Stone.Blob(W.Trim, P(hand * edge, Up(edge) + 0.24f, z), s.Turn, 7, v => new Vector3(v.x * 0.1f, v.y * 0.26f, v.z * 0.17f));
					}
				}
				for (int face = -1; face <= 1; face += 2)
				{
					// What one sees of the roof from under its end.
					w.Stone.Four(W.Trim, P(hand * edge, Up(edge) - 0.04f, face * (along - 0.2f)), P(hand * edge, Up(edge) - 0.04f, face * end), P(0f, Foot + high - 0.04f, face * end), P(0f, Foot + high - 0.04f, face * (along - 0.2f)), P(0f, Foot + high * 3f + 10f, 0f), 0.75f, 0.75f);
					// The cornice that climbs both sides of the pediment.
					Vector3 low = P(hand * edge, Up(edge) - 0.02f, face * (end - 0.22f)), top = P(0f, Foot + high - 0.02f, face * (end - 0.22f)), line = top - low;
					w.Stone.Boss(W.Trim, (low + top) * 0.5f, line * 0.5f, Vector3.Cross(line.normalized, way * face) * 0.2f, way * (face * 0.24f), far ? 0f : 0.05f);
				}
			}
			w.Stone.Block(W.Trim, P(0f, Foot + high + 0.1f, 0f), new Vector3(0.26f, 0.14f, end), s.Turn, far ? 0f : 0.07f);
			for (int face = -1; face <= 1; face += 2)
			{
				float z = face * (along - 0.05f);
				w.Stone.Three(W.Rock, P(-edge, Foot, z), P(edge, Foot, z), P(0f, Foot + high, z), P(0f, Foot, 0f));
				// What stands on its corners and over its middle.
				foreach (float x in new[] { -edge + 0.35f, 0f, edge - 0.35f })
				{
					float size = x == 0f ? 1.25f : 0.85f;
					w.Stone.Lathe(W.Trim, P(x, x == 0f ? Foot + high + 0.18f : Foot + 0.2f, face * (end - 0.4f)), far ? 5 : 14, new[] { V(0f, 0.34f * size), V(0.16f * size, 0.34f * size), V(0.24f * size, 0.16f * size), V(0.44f * size, 0.2f * size), V(0.74f * size, 0.42f * size), V(0.98f * size, 0.36f * size), V(1.2f * size, 0.14f * size), V(1.42f * size, 0.02f * size) });
				}
				if (far)
				{
					continue;
				}
				// A disc with rays, and lower down two wreaths beside it.
				Quaternion turn = Quaternion.LookRotation(way * face, up);
				float disc = Mathf.Min(1.5f, high * 0.3f);
				Vector3 heart = P(0f, Foot + high * 0.38f, z);
				w.Stone.Blob(W.Trim, heart, turn, 14, v => new Vector3(v.x * disc * 0.62f, v.y * disc * 0.62f, v.z * 0.2f));
				for (int k = 0; k < 16; k++)
				{
					float a = k / 16f * Mathf.PI * 2f, length = (k & 1) == 0 ? 0.5f : 0.34f;
					Vector3 ray = turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
					w.Stone.Boss(W.Trim, heart + ray * (disc * (0.72f + length * 0.5f)), ray * (disc * length * 0.5f), Vector3.Cross(ray, way * face) * 0.09f, way * (face * 0.12f), 0.03f);
				}
				for (int hand = -1; hand <= 1; hand += 2)
				{
					for (int k = 0; k < 10; k++)
					{
						float a = k / 10f * Mathf.PI * 2f, ring = high * 0.11f;
						w.Stone.Blob(W.Trim, P(hand * edge * 0.5f + Mathf.Cos(a) * ring, Foot + high * 0.2f + Mathf.Sin(a) * ring, z), turn, 6, v => new Vector3(v.x * ring * 0.4f, v.y * ring * 0.4f, v.z * 0.13f));
					}
				}
			}
			w.Stone.Stop(P(0f, Foot * 0.5f, 0f), new Vector3(edge, Foot * 0.5f, end), s.Turn.eulerAngles.y);
			w.Stone.Stop(P(0f, Foot + high * 0.3f, 0f), new Vector3(edge * 0.6f, high * 0.3f, along), s.Turn.eulerAngles.y);
			w.Stone.Stop(P(0f, Foot + high * 0.75f, 0f), new Vector3(edge * 0.2f, high * 0.2f, along), s.Turn.eulerAngles.y);
		}) { Stops = true };

		/// <summary>A pointed roof of slates on a square turret one cell wide, with a cornice under it and a vane on its point.</summary>
		public static readonly AreaPiece Spire = new AreaPiece("Spire", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Vector3 up = Vector3.up;
			w.Stone.Block(W.Trim, s.At + up * 0.14f, new Vector3(3.15f, 0.16f, 3.15f), s.Turn, far ? 0f : 0.06f);
			w.Stone.Block(W.Trim, s.At + up * 0.42f, new Vector3(3.35f, 0.14f, 3.35f), s.Turn, far ? 0f : 0.05f);
			// Four sides that flare out at the foot, in rows.
			int rows = far ? 3 : 12, sides = 4;
			float high = s.High - 1.6f;
			float Wide(float t) => 3.6f * (1f - t) * (1f - 0.42f * t) + 0.04f;
			for (int side = 0; side < sides; side++)
			{
				Quaternion turn = s.Turn * Quaternion.Euler(0f, 90f * side, 0f);
				Vector3 out_ = turn * Vector3.forward, right = turn * Vector3.right;
				for (int row = 0; row < rows; row++)
				{
					float t0 = (float)row / rows, t1 = (row + 1f) / rows, lap = far ? 0f : 0.09f, a = Wide(t0) + lap, b = Wide(t1), y0 = 0.52f + high * t0, y1 = 0.52f + high * t1;
					Vector3 inside = s.At + up * y0;
					w.Stone.Four(W.Roof, inside + (out_ - right) * a, inside + (out_ + right) * a, s.At + up * y1 + (out_ + right) * b, s.At + up * y1 + (out_ - right) * b, inside - up);
					if (!far)
					{
						w.Stone.Four(W.Roof, inside + (out_ - right) * (a - lap) - up * 0.02f, inside + (out_ + right) * (a - lap) - up * 0.02f, inside + (out_ + right) * a, inside + (out_ - right) * a, inside + up);
					}
				}
			}
			Vector3 point = s.At + up * (high + 0.45f);
			w.Stone.Lathe(W.Iron, point, far ? 5 : 10, new[] { V(0f, 0.09f), V(0.16f, 0.26f), V(0.34f, 0.09f), V(1.5f, 0.025f) });
			if (!far)
			{
				w.Stone.Boss(W.Iron, point + up * 1.15f + s.Turn * Vector3.right * 0.38f, s.Turn * Vector3.right * 0.36f, up * 0.17f, s.Way * 0.02f, 0.02f);
			}
		});
	}
}
