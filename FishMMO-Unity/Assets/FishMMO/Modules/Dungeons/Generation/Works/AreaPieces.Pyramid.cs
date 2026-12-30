using System;
using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What a pyramid has on its terraces and over its topmost house.
	public static partial class AreaPieces
	{
		/// <summary>The head of a feathered serpent, looking along the third axis; its chin lies a little over the origin.</summary>
		private static void Serpent(AreaWorks w, Func<float, float, float, Vector3> On, Quaternion turn, float size, bool far)
		{
			Vector3 up = Vector3.up, right = turn * Vector3.right, front = turn * Vector3.forward;
			int sides = far ? 7 : 18;
			// The neck, then the jaw under it and the skull with its brows and its nose.
			w.Stone.Blob(W.Trim, On(0f, 1.05f, -0.52f), turn, sides, way => new Vector3(way.x * 0.56f, way.y * 0.74f, way.z * 0.52f) * size);
			w.Stone.Blob(W.Trim, On(0f, 0.72f, 0.4f), turn, sides, way => new Vector3(way.x * (0.46f - 0.1f * way.z), way.y * 0.17f + 0.08f * way.z * way.z, way.z * 0.78f) * size);
			w.Stone.Blob(W.Trim, On(0f, 1.38f, 0.28f), turn, sides, way =>
			{
				float nose = Mathf.Clamp01(way.z), brow = Mathf.Exp(-Mathf.Pow((way.z - 0.25f) * 4f, 2f)) * Mathf.Clamp01(way.y) * Mathf.Exp(-Mathf.Pow((Mathf.Abs(way.x) - 0.5f) * 3.4f, 2f));
				float tip = Mathf.Exp(-Mathf.Pow((way.z - 0.9f) * 5f, 2f)) * Mathf.Clamp01(way.y + 0.4f);
				return new Vector3(way.x * (0.56f - 0.16f * nose), way.y * (way.y > 0f ? 0.44f - 0.16f * nose : 0.2f) + brow * 0.2f + tip * 0.14f, way.z * 1.02f) * size;
			});
			if (far)
			{
				return;
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				// Eyes in rims, a horn over each, and teeth above and below.
				w.Stone.Blob(W.Trim, On(hand * 0.44f, 1.52f, 0.46f), turn, 10, way => way * (0.15f * size));
				w.Stone.Blob(W.Iron, On(hand * 0.5f, 1.53f, 0.5f), turn, 8, way => way * (0.1f * size));
				w.Stone.Turned(W.Trim, new[] { On(hand * 0.32f, 1.72f, 0.1f), On(hand * 0.42f, 1.96f, -0.14f), On(hand * 0.5f, 2.12f, -0.46f), On(hand * 0.52f, 2.08f, -0.76f) }, new[] { 0.13f * size, 0.11f * size, 0.075f * size, 0.02f * size }, 9);
				for (int k = 0; k < 6; k++)
				{
					float z = 0.08f + 0.19f * k, x = hand * (0.43f - 0.028f * k), fang = k == 4 ? 0.34f : 0.17f;
					w.Stone.Turned(W.Trim, new[] { On(x, 1.24f, z), On(x, 1.24f - fang * 0.6f, z + 0.02f), On(x, 1.24f - fang, z + 0.01f) }, new[] { 0.065f * size, 0.045f * size, 0.008f * size }, 6);
					w.Stone.Turned(W.Trim, new[] { On(x * 0.94f, 0.82f, z - 0.05f), On(x * 0.94f, 0.94f, z - 0.05f), On(x * 0.94f, 1f, z - 0.04f) }, new[] { 0.055f * size, 0.036f * size, 0.008f * size }, 6);
				}
				w.Stone.Blob(W.Trim, On(hand * 0.12f, 1.5f, 1.2f), turn, 8, way => way * (0.075f * size));
			}
			// Its tongue, forked.
			w.Stone.Turned(W.Trim, new[] { On(0f, 0.86f, 0.2f), On(0f, 0.95f, 0.75f), On(0f, 0.86f, 1.2f), On(0f, 0.62f, 1.42f) }, new[] { 0.16f * size, 0.14f * size, 0.1f * size, 0.03f * size }, 8);
			for (int ring = 0; ring < 2; ring++)
			{
				int plumes = 11 + ring * 2;
				for (int k = 0; k < plumes; k++)
				{
					float a = Mathf.Lerp(-0.62f, 0.62f, k / (plumes - 1f)) * Mathf.PI, reach = (0.62f + 0.2f * ring) * size;
					Vector3 way = right * Mathf.Sin(a) + up * Mathf.Cos(a), at = On(0f, 1.12f, -0.34f - 0.16f * ring) + way * reach, across = Vector3.Cross(way, front);
					Vector3 out_ = (front + way * 0.35f).normalized * (0.06f * size);
					w.Stone.Boss(W.Trim, at, across * (0.13f * size), way * (0.3f * size), out_, 0.045f * size, 0.95f);
					w.Stone.Boss(W.Trim, at, across * (0.13f * size), way * (0.3f * size), out_ * -0.7f, 0.045f * size, 0.95f);
				}
			}
		}

		/// <summary>A serpent's head that stands out from a terrace, over the heads of those below.</summary>
		public static readonly AreaPiece SerpentHead = new AreaPiece("Serpent head", PiecePlace.Wall, (s, w, r) =>
		{
			float size = s.Wide, middle = 3.35f;
			w.Block(W.Trim, s, -0.95f * size, 0.95f * size, middle - 1.1f * size, middle + 1.2f * size, 0.3f, 0.62f, 0.08f);
			Serpent(w, (x, y, z) => w.OnCliff(s, x * size, middle + (y - 1.2f) * size, 0.95f + z * size), s.Turn, size, w.Stone.Far);
		});

		/// <summary>A stepped merlon on the edge of a terrace, with room to pass on both sides of it.</summary>
		public static readonly AreaPiece Merlon = new AreaPiece("Merlon", PiecePlace.Open, (s, w, r) =>
		{
			Quaternion turn = s.Turn;
			Vector3 at = s.At - s.Way * 0.3f;
			float size = s.Wide;
			for (int k = 0; k < 3; k++)
			{
				w.Stone.Block(W.Trim, at + Vector3.up * (0.12f + (0.2f + 0.36f * k) * size), new Vector3(0.92f - 0.3f * k, 0.19f, 0.25f - 0.03f * k) * size, turn, w.Stone.Far ? 0f : 0.045f);
			}
			w.Stone.Stop(at + Vector3.up * (0.6f * size), new Vector3(0.75f, 0.6f, 0.25f) * size, turn.eulerAngles.y);
			if (!w.Stone.Far)
			{
				// The sun on both faces.
				for (int hand = -1; hand <= 1; hand += 2)
				{
					w.Stone.Blob(W.Trim, at + Vector3.up * (0.12f + 0.5f * size) + s.Way * (hand * 0.23f * size), turn, 10, way => new Vector3(way.x * 0.2f, way.y * 0.2f, way.z * 0.07f) * size);
				}
			}
		}) { Stops = true };

		/// <summary>A pierced wall of stone over the roof of the topmost house, narrower towards its top, with a great head in its middle.</summary>
		public static readonly AreaPiece RoofComb = new AreaPiece("Roof comb", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Quaternion turn = s.Turn;
			Vector3 right = turn * Vector3.right, up = Vector3.up;
			Vector3 On(float x, float y, float z) => s.At + right * x + up * y + s.Way * z;
			void Block(int list, float x, float y0, float y1, float half, float deep, float cut) => w.Stone.Block(list, On(x, (y0 + y1) * 0.5f, 0f), new Vector3(half, (y1 - y0) * 0.5f, deep), turn, far ? 0f : cut);
			float wide = s.Wide, high = s.High;
			Block(W.Trim, 0f, -0.3f, 0.7f, wide, 1.15f, 0.08f);
			Block(W.Trim, 0f, 0.7f, 1f, wide + 0.18f, 1.33f, 0.06f);
			int rows = Mathf.Max(2, Mathf.RoundToInt((high - 1f) / 2.1f));
			float each = (high - 1f) / rows;
			for (int k = 0; k < rows; k++)
			{
				float low = 1f + k * each, top = low + each, half = wide * (1f - 0.62f * (k + 0.35f) / rows), deep = 0.85f - 0.4f * k / rows;
				int holes = Mathf.Max(2, Mathf.RoundToInt(half * 2f / 1.7f));
				float step = half * 2f / holes;
				// Piers with openings between them, that get narrower by steps, under a shelf.
				for (int i = 0; i <= holes; i++)
				{
					float x = -half + i * step;
					Block(W.Rock, x, low - 0.02f, top - 0.34f, i == 0 || i == holes ? 0.34f : 0.27f, deep, 0.05f);
					if (!far)
					{
						Block(W.Trim, x, top - 0.8f, top - 0.34f, i == 0 || i == holes ? 0.5f : 0.46f, deep - 0.08f, 0.05f);
					}
				}
				Block(W.Trim, 0f, top - 0.36f, top - 0.1f, half + 0.4f, deep + 0.12f, 0.05f);
				Block(W.Trim, 0f, top - 0.1f, top, half + 0.52f, deep + 0.26f, 0.03f);
				for (int hand = -1; hand <= 1; hand += 2)
				{
					// Horns at both ends of the shelf.
					w.Stone.Turned(W.Trim, new[] { On(hand * (half + 0.3f), top, 0f), On(hand * (half + 0.62f), top + 0.42f, 0f), On(hand * (half + 0.5f), top + 0.95f, 0f) }, new[] { 0.2f, 0.15f, 0.02f }, far ? 5 : 9);
				}
			}
			for (int k = -2; k <= 2; k++)
			{
				float tall = 1.5f - 0.3f * Mathf.Abs(k);
				w.Stone.Turned(W.Trim, new[] { On(k * 0.42f, high, 0f), On(k * 0.56f, high + tall * 0.6f, 0f), On(k * 0.66f, high + tall, 0f) }, new[] { 0.2f, 0.19f, 0.03f }, far ? 5 : 9);
			}
			float size = Mathf.Min(1.5f, wide * 0.32f);
			Block(W.Trim, 0f, 1f, 1f + 2.5f * size, 1.05f * size, 1.02f, 0.08f);
			Serpent(w, (x, y, z) => On(x * size, 1.15f + y * size, 1.25f + z * size), turn, size, far);
			w.Stone.Stop(On(0f, high * 0.25f, 0f), new Vector3(wide * 0.9f, high * 0.25f + 0.3f, 1.1f), turn.eulerAngles.y);
			w.Stone.Stop(On(0f, high * 0.75f, 0f), new Vector3(wide * 0.6f, high * 0.25f, 0.7f), turn.eulerAngles.y);
		}) { Stops = true };
	}
}
