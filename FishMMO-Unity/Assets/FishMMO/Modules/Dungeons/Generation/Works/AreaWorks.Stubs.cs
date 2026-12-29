using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The ends of broken ways. Where one leaps, both ends reach out towards each other, so that what lies between them is a leap
	// a body can make, and is seen to be one from afar.
	public sealed partial class AreaWorks
	{
		/// <summary>How far an end reaches out, in metres: two of them leave about half of a cell between them.</summary>
		internal const float StubLeast = 1.16f, StubMost = 1.34f;
		/// <summary>How far in from the edge an end begins, so that no gap shows where the rock's own edge is worn.</summary>
		private const float StubIn = 0.9f;

		/// <summary>Gives every place one leaps from or to its end.</summary>
		private void Broken()
		{
			var done = new HashSet<(Cell, int)>();
			void End(Cell at, int side)
			{
				if (!done.Add((at, side)))
				{
					return;
				}
				var random = new DungeonRandom(DungeonRandom.Mix(plan.Seed, (ulong)(uint)((at.X * 73 + at.Z) * 419 + at.Y * 4 + side)));
				Vector3 edge = DungeonPlan.World(at) + Vector3.up * (plan[at].Rise * DungeonPlan.Quarter) + Sides.Out(side) * Half;
				things.Add(new Thing { Kind = WorkKind.Stubs, At = edge, Way = Sides.Out(side), High = random.Range(StubLeast, StubMost), Wide = random.Range(1.25f, 1.9f), Seed = random.Range(0, 99999) });
			}
			foreach (Cell deck in sites.Decks)
			{
				for (int side = 0; side < 4; side++)
				{
					if (plan.Leap(deck, side, out Cell to))
					{
						End(deck, side);
						End(to, Sides.Back(side));
					}
				}
			}
		}

		private void Stub(in Thing thing, DungeonRandom random)
		{
			Vector3 out_ = thing.Way, right = Vector3.Cross(Vector3.up, out_), top = thing.At;
			top.y = rock.Ground(thing.At - out_ * 0.6f);
			float reach = thing.High, wide = thing.Wide;
			// What one stands on is the same for everybody, however it is drawn.
			float yaw = Mathf.Atan2(out_.x, out_.z) * Mathf.Rad2Deg, broad = StubIn + reach * 0.72f, long_ = StubIn + reach - 0.06f;
			stone.Stop(top + out_ * (broad * 0.5f - StubIn) - Vector3.up * 0.3f, new Vector3(wide * 0.88f, 0.3f, broad * 0.5f), yaw);
			stone.Stop(top + out_ * (long_ * 0.5f - StubIn) - Vector3.up * 0.2f, new Vector3(wide * 0.5f, 0.2f, long_ * 0.5f), yaw);

			int parts = stone.Far ? 4 : 9, seed = thing.Seed;
			var lines = new Vector3[parts + 1, 7];
			for (int i = 0; i <= parts; i++)
			{
				float t = (float)i / parts * 2f - 1f, off = Mathf.Abs(t);
				// Torn off ragged: whole in the middle, where one lands, worn away at the flanks.
				float worn = off < 0.55f ? 0.05f * SculptNoise.Hash(i, 3, 1, seed) : 0.06f + 0.24f * SculptNoise.Hash(i, 3, 1, seed) + 0.32f * (off - 0.55f);
				float far = reach * (1f - worn), x = t * wide * (1f + 0.05f * (SculptNoise.Hash(i, 5, 2, seed) - 0.5f)), thick = (0.34f + 0.3f * SculptNoise.Hash(i, 7, 3, seed)) * (1f - 0.35f * off), root = 1.55f - 0.6f * off;
				Vector3 At(float along, float down) => top + right * x + out_ * along + Vector3.down * down;
				lines[i, 0] = At(-StubIn, 0.05f);
				lines[i, 1] = At(0f, off > 0.9f ? 0.07f : -0.015f);
				lines[i, 2] = At(far - 0.07f, off > 0.9f ? 0.1f : 0.01f);
				lines[i, 3] = At(far, 0.09f);
				lines[i, 4] = At(far - 0.05f - 0.16f * SculptNoise.Hash(i, 11, 4, seed), thick);
				lines[i, 5] = At(far * 0.45f, thick + 0.35f * root);
				lines[i, 6] = At(-StubIn * 0.6f, 0.4f + root);
			}
			for (int i = 0; i < parts; i++)
			{
				Vector3 inside = (lines[i, 1] + lines[i + 1, 1]) * 0.5f + Vector3.down * 0.25f + out_ * (reach * 0.2f);
				for (int k = 0; k < 6; k++)
				{
					stone.Four(k < 2 ? Ground : Rock, lines[i, k], lines[i + 1, k], lines[i + 1, k + 1], lines[i, k + 1], inside, k < 3 ? 1f : 0.6f, k < 3 ? 1f : 0.85f);
				}
			}
			for (int end = 0; end <= parts; end += parts)
			{
				Vector3 inside = (lines[parts / 2, 1] + lines[parts / 2, 5]) * 0.5f;
				for (int k = 1; k < 6; k++)
				{
					stone.Three(Rock, lines[end, 0], lines[end, k], lines[end, k + 1], inside, 0.8f);
				}
			}
			if (stone.Far)
			{
				return;
			}
			// What still lies on it, and what is about to go.
			for (int i = random.Range(2, 5); i > 0; i--)
			{
				float side = random.Chance(0.5f) ? 1f : -1f, half = random.Range(0.05f, 0.17f);
				stone.Stone(Rock, top + right * (side * wide * random.Range(0.62f, 0.95f)) + out_ * random.Range(-0.5f, reach * 0.6f) + Vector3.up * (half * 0.3f), new Vector3(half, half * 0.8f, half * random.Range(0.8f, 1.5f)), Turn(random), seed + i, 0.36f, false, true);
			}
		}
	}
}
