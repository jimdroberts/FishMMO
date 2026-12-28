#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The face of a cliff as a net of points: a column every <see cref="RockProfile.Step"/>, a row at the same heights. Its two
	/// ends lie on the line all rock meets on, and so do its foot and its head; what lies between is broken as the shape breaks.
	/// </summary>
	/// <remarks>
	/// Points are drawn together where rock is cut: two rows over each other are a ledge, two columns side by side a crack. So a
	/// few hundred triangles have hard edges wherever rock has them, and none where it has none.
	/// </remarks>
	internal sealed class OpenRelief
	{
		private const float Step = RockProfile.Step, Half = RockProfile.Half;
		public const int Columns = 8;
		private readonly bool rear;
		/// <summary>Of plain rock that is flat, which of its faces it is; -1 for any other.</summary>
		private readonly int plain;

		public readonly int Rows;
		public readonly float Top;
		/// <summary>The points as they stand in the piece: z = minus how far they come into the cell.</summary>
		public readonly Vector3[,] At;
		/// <summary>Whether furniture and torches may go against it: it stays near the wall's line and is level where a torch hangs.</summary>
		public readonly bool Flat;
		private readonly DungeonRandom random;
		private readonly int seed;

		public OpenRelief(KitShape shape, int variant, float top, bool flat, ulong seed)
		{
			Top = top;
			Flat = flat;
			rear = shape == KitShape.Basalt;
			plain = flat && shape == KitShape.Usual ? variant : -1;
			Rows = Mathf.RoundToInt(top / Step);
			At = new Vector3[Columns + 1, Rows + 1];
			random = new DungeonRandom(DungeonRandom.Mix(seed, (ulong)((int)shape * 101 + variant * 7 + Rows)));
			this.seed = (int)(random.NextULong() & 0xFFFFF);
			for (int j = 0; j <= Rows; j++)
			{
				for (int i = 0; i <= Columns; i++)
				{
					At[i, j] = new Vector3(i * Step - Half, j * Step, -0.55f);
				}
			}
			switch (shape)
			{
				case KitShape.Ice:
					// It breaks off in great smooth slabs.
					Beds(5, 9, 3, 4, flat ? 0.4f : 0.7f, flat ? 0.45f : 0.7f);
					break;
				case KitShape.Karst:
					Flutes();
					break;
				case KitShape.LavaTube:
					Flows();
					break;
				case KitShape.Regolith:
					Slump();
					break;
				case KitShape.Coral:
					Waves(0.7f, 0.8f, flat ? 0.3f : 0.42f, 0f);
					break;
				case KitShape.Crystal:
					Beds(3, 5, 3, 5, 0.2f, 0.2f);
					break;
				case KitShape.Salt:
					Beds(2, 2, 2, 3, 0.34f, 0f);
					break;
				case KitShape.Basalt:
					// Behind the columns that stand before it.
					Waves(0.5f, 0.3f, 0.05f, 0f);
					break;
				case KitShape.Metal:
					Beds(4, 5, 4, 5, 0.1f, 0f);
					break;
				case KitShape.Wood:
					Waves(0.6f, 0.5f, 0.2f, 0.16f);
					break;
				default:
					Beds(2, 4, 2, 5, flat ? 0.5f : 0.75f, flat ? 0.4f : 0.6f);
					break;
			}
			if (shape == KitShape.Usual && variant == 3 || shape == KitShape.Ice && variant == 2)
			{
				Cleft();
			}
			Settle();
		}

		/// <summary>How far it comes into the cell at a place on its face.</summary>
		public float Depth(float x, float y)
		{
			float u = Mathf.Clamp((x + Half) / Step, 0f, Columns - 0.001f), v = Mathf.Clamp(y / Step, 0f, Rows - 0.001f);
			int i = (int)u, j = (int)v;
			return -Mathf.Lerp(Mathf.Lerp(At[i, j].z, At[i + 1, j].z, u - i), Mathf.Lerp(At[i, j + 1].z, At[i + 1, j + 1].z, u - i), v - j);
		}

		private float Noise(float x, float y, int salt) => RockProfile.Noise(x, y, seed + salt) - 0.5f;

		// ── How rock breaks ───────────────────────────────────────────

		/// <summary>
		/// Beds of blocks: every bed with joints of its own, every block standing out as far as it likes and leaning a little, with
		/// a ledge over the ones that stand out farther than the next.
		/// </summary>
		private void Beds(int leastRows, int mostRows, int leastColumns, int mostColumns, float rough, float lean)
		{
			const float gap = 0.035f;
			float dip = random.Range(-0.07f, 0.07f);
			for (int j0 = 0; j0 <= Rows;)
			{
				int j1 = Mathf.Min(Rows, j0 + random.Range(leastRows, mostRows) - 1);
				j1 = Rows - j1 < leastRows ? Rows : j1;
				float low = j0 == 0 ? 0f : (j0 - 0.5f) * Step + gap, high = j1 == Rows ? Top : (j1 + 0.5f) * Step - gap, bed = random.Range(-0.4f, 0.4f) * rough;
				for (int i0 = 0; i0 <= Columns;)
				{
					int i1 = Mathf.Min(Columns, i0 + random.Range(leastColumns, mostColumns) - 1);
					i1 = Columns - i1 < 2 ? Columns : i1;
					float left = i0 == 0 ? -Half : (i0 - 0.5f) * Step - Half + gap, right = i1 == Columns ? Half : (i1 + 0.5f) * Step - Half - gap;
					// Every block looks another way: more than how far they stand out, that is what light shows of rock.
					float deep = 0.6f + bed + random.Range(-0.5f, 0.5f) * rough, turned = random.Range(-lean, lean), over = random.Range(-lean, lean * 0.6f), slant = random.Range(-0.06f, 0.06f);
					for (int j = j0; j <= j1; j++)
					{
						for (int i = i0; i <= i1; i++)
						{
							float u = i1 > i0 ? (i - i0) / (float)(i1 - i0) : 0.5f, v = j1 > j0 ? (j - j0) / (float)(j1 - j0) : 0.5f;
							float x = Mathf.Lerp(left, right, u) + slant * (v - 0.5f), y = Mathf.Lerp(low, high, v) + dip * x;
							At[i, j] = new Vector3(x, y, -(deep + turned * (u - 0.5f) + over * (v - 0.5f) + Noise(x * 1.3f, y * 1.3f, 5) * 0.1f));
						}
					}
					i0 = i1 + 1;
				}
				j0 = j1 + 1;
			}
		}

		/// <summary>A cleft all the way up, narrow and deep, wandering as it goes.</summary>
		private void Cleft()
		{
			float middle = random.Range(-0.5f, 0.5f);
			for (int j = 0; j <= Rows; j++)
			{
				float x = middle + 0.35f * Mathf.Sin(j * 0.55f + seed);
				for (int i = 3; i <= 5; i++)
				{
					Vector3 p = At[i, j];
					At[i, j] = i == 4 ? new Vector3(x, p.y, -0.18f) : new Vector3(x + (i - 4) * (0.42f + 0.12f * Noise(j * 0.8f, i, 9)), p.y, Mathf.Min(p.z, -0.62f));
				}
			}
		}

		/// <summary>Smooth hollows and swells, longer up than across for a stretch over 1.</summary>
		private void Waves(float across, float up, float deep, float sag)
		{
			Each((x, y) =>
			{
				float d = (rear ? 0.36f : 0.58f) + Noise(x * across * 1.7f + 3f, y * up, 1) * deep * 2f + Noise(x * across * 3.6f, y * up * 2.3f, 2) * deep;
				return d + sag * Mathf.Sin(y * 1.9f + Noise(x * 0.5f, 0f, 3) * 5f);
			});
		}

		/// <summary>Sharp upright ribs with round runnels between, deeper the lower.</summary>
		private void Flutes()
		{
			for (int j = 0; j <= Rows; j++)
			{
				for (int i = 0; i <= Columns; i++)
				{
					Vector3 p = At[i, j];
					bool rib = (i & 1) == 0;
					float wander = Noise(i * 3.1f, p.y * 0.35f, 4) * 0.5f;
					float d = rib ? 0.78f + Noise(i * 7.7f, p.y * 0.5f, 5) * 0.45f : 0.38f + Noise(i * 5.3f, p.y * 0.6f, 6) * 0.16f;
					At[i, j] = new Vector3(p.x + wander, p.y, -d);
				}
			}
		}

		/// <summary>Flow over flow: a round front to each, and the ledge it left.</summary>
		private void Flows()
		{
			int from = 0;
			while (from <= Rows)
			{
				int to = Mathf.Min(Rows, from + random.Range(2, 4));
				float bulge = random.Range(0.12f, 0.34f), back = random.Range(0.38f, 0.5f);
				for (int j = from; j <= to; j++)
				{
					float v = (j - from + 0.5f) / (to - from + 1f);
					for (int i = 0; i <= Columns; i++)
					{
						Vector3 p = At[i, j];
						float lobe = 0.75f + 0.5f * Mathf.Abs(Mathf.Sin(p.x * 1.1f + from * 1.7f));
						// Each end of a flow drawn towards the next one.
						float y = p.y + (j == from && from > 0 ? -0.24f : j == to && to < Rows ? 0.24f : 0f);
						At[i, j] = new Vector3(p.x, y, -(back + bulge * lobe * Mathf.Sin(v * Mathf.PI) * 1.25f));
					}
				}
				from = to + 1;
			}
		}

		/// <summary>Loose stuff at the slope it lies at: wide at its foot, soft all over.</summary>
		private void Slump()
		{
			Each((x, y) => 0.36f + 0.42f * Mathf.Pow(Mathf.Clamp01(1f - y / Top), 1.6f) + Noise(x * 0.6f, y * 0.5f, 7) * 0.4f + Noise(x * 1.7f, y * 1.4f, 8) * 0.12f);
		}

		private void Each(Func<float, float, float> depth)
		{
			for (int j = 0; j <= Rows; j++)
			{
				for (int i = 0; i <= Columns; i++)
				{
					Vector3 p = At[i, j];
					At[i, j] = new Vector3(p.x, p.y, -depth(p.x, p.y));
				}
			}
		}

		// ── Where it has to lie ───────────────────────────────────────

		private void Settle()
		{
			float deepest = Flat ? 0.8f : 1.16f;
			for (int j = 0; j <= Rows; j++)
			{
				for (int i = 0; i <= Columns; i++)
				{
					float x = i * Step - Half, y = j * Step;
					Vector3 p = At[i, j];
					float d = Mathf.Clamp(-p.z, 0.16f, deepest);
					if (j == 0 || j == Rows || i == 0 || i == Columns)
					{
						At[i, j] = new Vector3(x, y, -(i == 0 || i == Columns ? RockProfile.Wall(y) : RockProfile.Joint(x)));
						continue;
					}
					if (Flat)
					{
						// Level where a torch or a lever hangs, and nowhere a body cannot see what stops it.
						bool hung = i > 2 && i < 6 && y > 0.7f && y < 3.2f;
						p = hung ? new Vector3(x, y, p.z) : p;
						d = hung && !rear ? 0.5f : d;
						// Of the light one only these are left beside the middle.
						d = (i == 2 || i == 6) && y > 0.7f && y < 3.2f ? Mathf.Clamp(d, 0.4f, 0.6f) : d;
					}
					if (plain >= 0 && j == 1 && !Shelved(i))
					{
						d = 0.5f;
					}
					if (plain == 5 && i > 5 && (j == 6 || j == 7))
					{
						// Where the blocks at its foot broke out.
						d = 0.2f;
					}
					if (y < 2.4f)
					{
						d = Mathf.Clamp(d, rear ? 0.32f : 0.4f, 0.8f);
					}
					if (i == 1 || i == Columns - 1)
					{
						p = Vector3.Lerp(new Vector3(x, y, 0f), p, 0.6f);
						d = Mathf.Lerp(RockProfile.Wall(y), d, 0.7f);
					}
					At[i, j] = new Vector3(p.x, Mathf.Clamp(p.y, y - Step * 0.47f, y + Step * 0.47f), -d);
				}
			}
		}

		/// <summary>Leaves only every other column of it, and the others on the line between those: what stands on it stands on what is drawn.</summary>
		public void Halve()
		{
			for (int j = 0; j <= Rows; j++)
			{
				for (int i = 1; i < Columns; i += 2)
				{
					At[i, j] = (At[i - 1, j] + At[i + 1, j]) * 0.5f;
				}
			}
		}

		/// <summary>
		/// Whether a flat face has its lowest ledge there. Above it such a face is level for a torch, so a ledge all along would
		/// be the same line on every wall, and sand or snow on it would draw that line.
		/// </summary>
		private bool Shelved(int i) => plain == 1 ? i < 4 : plain == 0 && Top <= RockProfile.Storey && i > 5;

		/// <summary>The light on an end of it: as its neighbour's, whatever that is. Nothing for a point that has none beside it.</summary>
		public Vector3 Light(int i, int j)
		{
			return i == 0 || i == Columns ? new Vector3(0f, -RockProfile.WallSlope(j * Step), -1f).normalized : Vector3.zero;
		}
	}
}
#endif
