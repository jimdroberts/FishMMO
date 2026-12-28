#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Flights for halls built for somebody larger than people. The building is scaled as a whole, so its own steps grow with
	/// it; down their middle a lane is cut of steps a person can climb. The big steps stay those of the usual flight, so the
	/// same flanks and rails fit it.
	/// </summary>
	internal static class BuiltGiantStairs
	{
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Length = DungeonPlan.CellSize * 2f;
		private const int Big = DungeonMesher.StepsPerFlight;
		private const float Run = Length / Big, Rise = Storey / Big;

		internal static IEnumerable<KitPiece> All(bool far)
		{
			// How many small steps go into a big one, and half the width of the lane: about four metres once it is scaled.
			foreach (bool worn in new[] { false, true })
			{
				yield return Stair(far, DungeonRole.StairPeople18, "Great Stair", 2, 1.25f, worn);
				yield return Stair(far, DungeonRole.StairPeople24, "Greater Stair", 3, 0.95f, worn);
				yield return Stair(far, DungeonRole.StairPeople30, "Giant Stair", 3, 0.75f, worn);
			}
		}

		private static KitPiece Stair(bool far, DungeonRole role, string name, int small, float lane, bool worn)
		{
			var m = new Mason(role, worn ? name + " Worn" : name, far);
			m.Piece.Worn = worn ? 0.9f : -0.4f;
			for (int i = 0; i < Big; i++)
			{
				float z = i * Run, foot = i * Rise;
				// The first ones go down into the floor before them: it lies a little lower between its stones.
				float sunk = i == 0 ? 0.06f : 0f;
				if (far)
				{
					Step(m, -Half, Half, z, z + Run, foot, foot + Rise, 0f, 0f, 0f, sunk);
					continue;
				}
				const float nose = 0.03f;
				var chips = new float[2];
				for (int s = -1; s <= 1; s += 2)
				{
					float chip = chips[(s + 1) / 2] = worn && m.Random.Chance(0.15f) ? 0.08f : nose;
					Step(m, s < 0 ? -Half : lane, s < 0 ? -lane : Half, z, z + Run, foot, foot + Rise, nose, chip, 0f, sunk);
				}
				for (int k = 0; k < small; k++)
				{
					float a = z + k * Run / small, b = a + Run / small, y = foot + (k + 1) * Rise / small;
					Step(m, -lane, lane, a, b, y - Rise / small, y, 0.012f, worn ? 0f : 0.012f, worn ? 0.015f : 0f, k == 0 ? sunk : 0f);
					// The big step's cut side, over the small ones.
					for (int s = -1; s <= 1 && k + 1 < small; s += 2)
					{
						float x = s * lane, chip = chips[(s + 1) / 2];
						Vector3 low = new Vector3(x, y, b), high = new Vector3(x, foot + Rise, b);
						if (k > 0)
						{
							m.Face(DungeonSurface.Steps, Vector3.left * s, Vector3.forward, new Vector3(x, y, a), low, high, new Vector3(x, foot + Rise, a));
							continue;
						}
						// The first goes as far forward as the big step's own front, which leans out to its nose.
						m.Face(DungeonSurface.Steps, Vector3.left * s, Vector3.forward, new Vector3(x, y, z - nose * (y - foot) / (Rise - chip)), low, high, new Vector3(x, foot + Rise, z - nose + chip), new Vector3(x, foot + Rise - chip, z - nose));
					}
				}
			}
			// Down behind the last step, as the first ones go down before them.
			m.Face(DungeonSurface.Steps, Vector3.forward, Vector3.right, new Vector3(-Half, Storey - 0.06f, Length), new Vector3(Half, Storey - 0.06f, Length), new Vector3(Half, Storey, Length), new Vector3(-Half, Storey, Length));
			Ramp(m, Run / small);
			return m.Piece;
		}

		/// <summary>A riser and the tread on it, its nose cut off; trodden hollow along the middle by so much, its foot so far down in what lies before it.</summary>
		private static void Step(Mason m, float x0, float x1, float z0, float z1, float low, float high, float nose, float cut, float dip, float sunk)
		{
			var xs = dip > 0f ? new[] { x0, x0 * 0.45f, x1 * 0.45f, x1 } : new[] { x0, x1 };
			for (int i = 0; i + 1 < xs.Length; i++)
			{
				float a = xs[i], b = xs[i + 1], da = i > 0 ? dip : 0f, db = i + 2 < xs.Length ? dip : 0f;
				m.Facet(DungeonSurface.Steps, Vector3.up, Vector3.right, new Vector3(a, high - da, z0 - nose + cut), new Vector3(b, high - db, z0 - nose + cut), new Vector3(b, high - db * 0.4f, z1), new Vector3(a, high - da * 0.4f, z1));
				if (cut > 0f)
				{
					m.Facet(DungeonSurface.Steps, new Vector3(0f, 1f, -1f), Vector3.right, new Vector3(a, high - da - cut, z0 - nose), new Vector3(b, high - db - cut, z0 - nose), new Vector3(b, high - db, z0 - nose + cut), new Vector3(a, high - da, z0 - nose + cut));
				}
				// Down behind the tread below, so a hollow in that one shows no gap.
				m.Facet(DungeonSurface.Steps, Vector3.back, Vector3.right, new Vector3(a, low - dip - sunk, z0), new Vector3(b, low - dip - sunk, z0), new Vector3(b, high - db - cut, z0 - nose), new Vector3(a, high - da - cut, z0 - nose));
			}
		}

		/// <summary>The slope a body walks up, through the middle of the small steps: an edge as high as a step would stop it.</summary>
		private static void Ramp(Mason m, float run)
		{
			float low = -run * 0.5f, high = Length - run * 0.5f;
			m.SolidFace(new Vector3(-Half, 0f, low), new Vector3(Half, 0f, low), new Vector3(Half, Storey, high), new Vector3(-Half, Storey, high), new Vector3(0f, 2f, -1f));
			m.SolidFace(new Vector3(-Half, Storey, high), new Vector3(Half, Storey, high), new Vector3(Half, Storey, Length), new Vector3(-Half, Storey, Length), Vector3.up);
			m.SolidFace(new Vector3(-Half, 0f, Length), new Vector3(Half, 0f, Length), new Vector3(Half, Storey, Length), new Vector3(-Half, Storey, Length), Vector3.forward);
			for (int s = -1; s <= 1; s += 2)
			{
				m.SolidFace(new Vector3(s * Half, 0f, low), new Vector3(s * Half, 0f, Length), new Vector3(s * Half, Storey, Length), new Vector3(s * Half, Storey, high), Vector3.right * s);
			}
		}
	}
}
#endif
