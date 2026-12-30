using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What the platforms look like that move by themselves (<see cref="DungeonMover"/>): round their own middle, their top at 0, z the way they were laid.</summary>
	public static class PlatformShapes
	{
		/// <param name="high">How far down one stands on the bottom, metres; 0 for one that hangs in the air.</param>
		/// <param name="built">Whether it is masons' work, or a piece of the rock.</param>
		public static WorkMesh Of(in DungeonMover mover, in MoverDeck deck, float high, bool built)
		{
			var mesh = new WorkMesh(false);
			if (mover.Kind == MoverKinds.Slabs)
			{
				Planks(mesh, deck);
			}
			else if (built)
			{
				Masonry(mesh, deck, high);
			}
			else
			{
				Rock(mesh, deck, high);
			}
			return mesh;
		}

		private static float Rough(int seed, int a, int b) => SculptNoise.Hash(a * 7 + 3, b * 13 + 1, a + b * 3, seed);

		/// <summary>A length of a bridge: planks on two beams, held by iron.</summary>
		private static void Planks(WorkMesh mesh, in MoverDeck deck)
		{
			const int boards = 11;
			float wide = deck.Along * 2f / boards;
			for (int i = 0; i < boards; i++)
			{
				float z = -deck.Along + (i + 0.5f) * wide, off = (Rough(deck.Seed, i, 1) - 0.5f) * 0.14f, sunk = Rough(deck.Seed, i, 2) * 0.02f;
				mesh.Block(WorkMesh.Wood, new Vector3(off, -0.07f - sunk, z), new Vector3(deck.Across - Rough(deck.Seed, i, 3) * 0.1f, 0.07f, wide * 0.5f - 0.012f), (Rough(deck.Seed, i, 4) - 0.5f) * 1.6f, 0.018f);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				float x = side * (deck.Across - 0.34f);
				mesh.Block(WorkMesh.Wood, new Vector3(x, -0.3f, 0f), new Vector3(0.13f, 0.15f, deck.Along - 0.02f), 0f, 0.03f);
				for (int end = -1; end <= 1; end += 2)
				{
					// A strap round the beam's end, and the ring a chain was fast to.
					var at = new Vector3(x, -0.3f, end * (deck.Along - 0.5f));
					mesh.Block(WorkMesh.Iron, at, new Vector3(0.16f, 0.18f, 0.07f), 0f, 0.012f);
					mesh.Block(WorkMesh.Iron, new Vector3(side * (deck.Across - 0.1f), 0.02f, end * (deck.Along - 0.5f)), new Vector3(0.09f, 0.035f, 0.09f), 45f, 0.012f);
				}
			}
			mesh.Block(WorkMesh.Wood, new Vector3(0f, -0.24f, 0f), new Vector3(deck.Across - 0.2f, 0.09f, 0.11f), 0f, 0.02f);
		}

		/// <summary>Flags in a frame on a stepped corbel, or on a shaft that goes down to the bottom.</summary>
		private static void Masonry(WorkMesh mesh, in MoverDeck deck, float high)
		{
			float x = deck.Across, z = deck.Along;
			// The frame, with a stud of iron on each corner.
			const float rim = 0.32f, joint = 0.02f;
			for (int side = -1; side <= 1; side += 2)
			{
				mesh.Block(WorkMesh.Trim, new Vector3(side * (x - rim * 0.5f), -0.24f, 0f), new Vector3(rim * 0.5f, 0.24f, z), 0f, 0.05f);
				mesh.Block(WorkMesh.Trim, new Vector3(0f, -0.24f, side * (z - rim * 0.5f)), new Vector3(x - rim, 0.24f, rim * 0.5f), 0f, 0.05f);
				for (int end = -1; end <= 1; end += 2)
				{
					mesh.Block(WorkMesh.Iron, new Vector3(side * (x - 0.17f), 0.01f, end * (z - 0.17f)), new Vector3(0.1f, 0.035f, 0.1f), 45f, 0.025f);
				}
			}
			int across = Mathf.Max(2, Mathf.RoundToInt((x - rim) * 2f / 1.1f)), along = Mathf.Max(2, Mathf.RoundToInt((z - rim) * 2f / 1.1f));
			float w = (x - rim) / across, d = (z - rim) / along;
			for (int i = 0; i < across; i++)
			{
				for (int k = 0; k < along; k++)
				{
					var at = new Vector3(-x + rim + w * (2 * i + 1), -0.16f - 0.025f * Rough(deck.Seed, i, k + 5), -z + rim + d * (2 * k + 1));
					mesh.Block(WorkMesh.Ground, at, new Vector3(w - joint, 0.15f, d - joint), 0f, 0.03f);
				}
			}
			float top = -0.46f;
			for (int step = 0; step < 3; step++)
			{
				float share = 0.9f - step * 0.17f, thick = 0.24f + step * 0.08f;
				mesh.Block(step == 1 ? WorkMesh.Rock : WorkMesh.Trim, new Vector3(0f, top - thick, 0f), new Vector3(x * share, thick, z * share), 0f, 0.07f);
				top -= thick * 2f;
			}
			if (high <= -top)
			{
				// It ends in the stone that held it.
				mesh.Block(WorkMesh.Rock, new Vector3(0f, top - 0.35f, 0f), new Vector3(x * 0.36f, 0.4f, z * 0.36f), 45f, 0.16f);
				mesh.Block(WorkMesh.Trim, new Vector3(0f, top - 0.95f, 0f), new Vector3(x * 0.15f, 0.36f, z * 0.15f), 0f, 0.09f);
				return;
			}
			// The shaft, in courses, a band of the finer stone every so often.
			for (int course = 0; top > -high && course < 80; course++)
			{
				bool band = course % 4 == 3;
				float tall = Mathf.Min(band ? 0.3f : 1.15f, high + top), share = band ? 0.6f : 0.52f;
				mesh.Block(band ? WorkMesh.Trim : WorkMesh.Rock, new Vector3(0f, top - tall * 0.5f, 0f), new Vector3(x * share, tall * 0.5f, z * share), 0f, band ? 0.06f : 0.035f);
				top -= tall;
			}
		}

		/// <summary>A piece broken out of the rock, flat above: it runs to a point below, or down to the bottom.</summary>
		private static void Rock(WorkMesh mesh, MoverDeck deck, float high)
		{
			const int sides = 18;
			float[] down, share;
			if (high > 0f)
			{
				// A column, thickest at its foot.
				int rings = Mathf.Clamp(Mathf.CeilToInt((high - 1.2f) / 2.6f), 1, 26);
				down = new float[4 + rings];
				share = new float[4 + rings];
				for (int i = 0; i < rings; i++)
				{
					down[4 + i] = 1.2f + (high - 1.2f) * (i + 1) / rings;
					share[4 + i] = 0.84f + 0.1f * (i + 1) / rings;
				}
				(down[3], share[3]) = (1.2f, 0.86f);
			}
			else
			{
				down = new[] { 0f, 0.1f, 0.42f, 0.95f, 1.7f, 2.6f, 3.5f };
				share = new[] { 0f, 0f, 0f, 0.86f, 0.62f, 0.38f, 0.17f };
			}
			(down[0], share[0]) = (0f, 0.95f);
			(down[1], share[1]) = (0.1f, 1f);
			(down[2], share[2]) = (0.42f, 0.985f);
			Vector3 Point(int ring, int k)
			{
				k = (k + sides) % sides;
				float a = (k + (ring > 2 ? (ring & 1) * 0.5f : 0f)) * Mathf.PI * 2f / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
				// Square enough to stand on all of it, its corners struck off.
				float out_ = Mathf.Min(1f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s)), 1.27f), broken = ring < 3 ? 0.035f : 0.16f;
				float r = out_ * share[ring] * (1f - broken * Rough(deck.Seed, k, ring < 3 ? 1 : ring));
				float y = down[ring] * (ring < 2 ? 1f : 0.88f + 0.24f * Rough(deck.Seed, k + 40, ring));
				if (high > 0f && ring == down.Length - 1)
				{
					y = high;
				}
				return new Vector3(c * r * deck.Across, -y, s * r * deck.Along);
			}
			var middle = new Vector3(0f, 0f, 0f);
			for (int k = 0; k < sides; k++)
			{
				mesh.Three(WorkMesh.Ground, middle, Point(0, k), Point(0, k + 1), Vector3.down * 2f);
				for (int ring = 1; ring < down.Length; ring++)
				{
					Vector3 a = Point(ring - 1, k), b = Point(ring - 1, k + 1), c = Point(ring, k + 1), d = Point(ring, k), inside = new Vector3(0f, (a.y + d.y) * 0.5f, 0f);
					int list = ring == 1 ? WorkMesh.Ground : WorkMesh.Rock;
					float shade = ring < 3 ? 1f : 0.86f;
					mesh.Three(list, a, b, c, inside, shade);
					mesh.Three(list, a, c, d, inside, shade);
				}
				if (high <= 0f)
				{
					mesh.Three(WorkMesh.Rock, Point(down.Length - 1, k), Point(down.Length - 1, k + 1), new Vector3(0.2f, -down[down.Length - 1] - 0.7f, 0.1f), Vector3.zero, 0.8f);
				}
			}
			// What still clings to its sides.
			for (int i = 0; i < 7; i++)
			{
				float a = Rough(deck.Seed, i, 90) * 6.28f, wide = 0.28f + 0.5f * Rough(deck.Seed, i, 91), y = high > 0f ? Rough(deck.Seed, i, 92) * Mathf.Min(high, 14f) : 0.5f + Rough(deck.Seed, i, 92) * 1.1f;
				float off = (high > 0f ? 0.86f : 0.92f - 0.2f * y) * 0.95f;
				mesh.Stone(WorkMesh.Rock, new Vector3(Mathf.Cos(a) * off * deck.Across, -y - 0.55f, Mathf.Sin(a) * off * deck.Along), new Vector3(wide, wide * 1.1f, wide), a * 57.3f, deck.Seed + i, 0.34f, false, true);
			}
		}
	}
}
