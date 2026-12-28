#if UNITY_EDITOR
using System;
using System.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The ground round a dungeon as a function of position: the crag it stands on, the country that falls away from it, and
	/// the limit that keeps all of it out of the rooms and under the views (<see cref="DungeonOutlook.HighestLand"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Positions are scene metres (x, z) from the scene's centre, heights world Y. Built once on the main thread; afterwards
	/// every question may be asked from any thread, since the generator samples its ground on every core.
	/// </para>
	/// <para>
	/// The country of <see cref="DungeonExterior.Canyon"/>, <see cref="DungeonExterior.Peaks"/> and
	/// <see cref="DungeonExterior.Valley"/> goes on for ever, so the horizon is the same land as the foreground. Its low ground
	/// lies about y = 0, where the generator lays the planet's sea (or its lava) when it has one: that is the river in the
	/// canyon and the lake in the valley.
	/// </para>
	/// </remarks>
	public sealed class DungeonLandShape
	{
		/// <summary>How far the lowest floor stands over the ground round the crag on the planet's own ground, metres.</summary>
		public const float CragMetres = 46f;
		/// <summary>How far the lowest floor stands over the low ground of a canyon, a valley or a ring of peaks, metres.</summary>
		public const float FallMetres = 165f;

		private const float Step = 2.5f, Reach = 620f, Round = 490f, Far = 1e5f;
		/// <summary>Kept under the views' own limit, for the bend between two samples of it.</summary>
		private const float Under = 0.75f;

		private readonly DungeonOutlook outlook;
		private readonly DungeonExterior exterior;
		private readonly int width;
		private readonly float corner;
		private readonly float[] limit, crag, distance;
		private readonly float lowest, eye, fall;
		/// <summary>How much farther a canyon's walls stand apart, so that a large dungeon stands in it and not across it, metres.</summary>
		private readonly float broad;
		private readonly float2 offset, axis;

		/// <summary>The lowest floor of the dungeon, world Y.</summary>
		public float LowestFloor => lowest;

		/// <summary>Works the ground out for a placed dungeon. The same seed gives the same land.</summary>
		public DungeonLandShape(DungeonOutlook outlook, DungeonExterior exterior, uint seed)
		{
			this.outlook = outlook ?? throw new ArgumentNullException(nameof(outlook));
			this.exterior = exterior;
			var random = new Unity.Mathematics.Random(seed == 0u ? 1u : seed);
			offset = random.NextFloat2(-20000f, 20000f);

			DungeonPlan plan = outlook.Plan;
			lowest = float.PositiveInfinity;
			var floors = new float[plan.SizeX * plan.SizeZ];
			for (int i = 0; i < floors.Length; i++)
			{
				floors[i] = float.NegativeInfinity;
			}
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use == CellUse.Empty)
				{
					continue;
				}
				float y = outlook.World(c).y;
				lowest = Mathf.Min(lowest, y);
				int i = c.Z * plan.SizeX + c.X;
				floors[i] = float.IsNegativeInfinity(floors[i]) ? y : Mathf.Min(floors[i], y);
			}
			if (float.IsPositiveInfinity(lowest))
			{
				lowest = outlook.Origin.y;
			}

			// The way the country runs: along the way most views look, a little aside, so the eye goes down it and not into its side.
			eye = float.PositiveInfinity;
			var facing = new float[4];
			foreach (DungeonVista vista in plan.Vistas)
			{
				eye = Mathf.Min(eye, outlook.World(vista.Cells[0]).y);
				facing[vista.Side] += vista.Cells.Count;
			}
			if (float.IsPositiveInfinity(eye))
			{
				eye = lowest;
			}
			int most = 0;
			for (int side = 1; side < 4; side++)
			{
				if (facing[side] > facing[most])
				{
					most = side;
				}
			}
			float turn = math.radians(random.NextFloat(14f, 32f) * (random.NextBool() ? 1f : -1f));
			var ahead = new float2(Sides.X[most], Sides.Z[most]);
			axis = new float2(ahead.x * math.cos(turn) - ahead.y * math.sin(turn), ahead.x * math.sin(turn) + ahead.y * math.cos(turn));

			// ── The limit, the crag and the way to the nearest room, as grids ──
			// As far as the crag goes, however large the dungeon in it is.
			float half = Mathf.Max(Mathf.Abs(outlook.Bounds.center.x) + outlook.Bounds.extents.x, Mathf.Abs(outlook.Bounds.center.z) + outlook.Bounds.extents.z);
			broad = Mathf.Max(0f, half - 130f);
			width = Mathf.CeilToInt(2f * Mathf.Max(Reach, half + Round) / Step) + 1;
			corner = -0.5f * (width - 1) * Step;
			var raw = new float[width * width];
			limit = new float[raw.Length];
			distance = new float[raw.Length];
			var steep = new float[raw.Length];
			var apron = new float[raw.Length];
			Parallel.For(0, width, z =>
			{
				for (int x = 0; x < width; x++)
				{
					int i = z * width + x;
					float wx = corner + x * Step, wz = corner + z * Step;
					raw[i] = Mathf.Min(Far, outlook.HighestLand(wx, wz) - Under);
					Vector2Int c = outlook.ColumnAt(wx, wz);
					float floor = c.x >= 0 && c.y >= 0 && c.x < plan.SizeX && c.y < plan.SizeZ ? floors[c.y * plan.SizeX + c.x] : float.NegativeInfinity;
					bool over = !float.IsNegativeInfinity(floor);
					distance[i] = over ? 0f : Far;
					steep[i] = over ? floor - DungeonOutlook.FootMetres * outlook.Scale - 1f : -Far;
					if (Forecourt(wx, wz, out float level) > 0.5f)
					{
						// The way in stands on ground of its own, which the crag has to hold up.
						steep[i] = Mathf.Max(steep[i], level - 0.3f);
					}
					apron[i] = steep[i];
				}
			});
			// Each sample the least of its neighbours too: whatever lies between two samples is then never over the limit.
			Parallel.For(0, width, z =>
			{
				for (int x = 0; x < width; x++)
				{
					float least = Far;
					for (int dz = Mathf.Max(0, z - 1); dz <= Mathf.Min(width - 1, z + 1); dz++)
					{
						for (int dx = Mathf.Max(0, x - 1); dx <= Mathf.Min(width - 1, x + 1); dx++)
						{
							least = Mathf.Min(least, raw[dz * width + dx]);
						}
					}
					limit[z * width + x] = least;
				}
			});
			// No wall of earth where the limit steps: the land comes up from a low stretch no steeper than rock stands.
			Spread(limit, 1.9f, false);
			Spread(distance, 1f, false);
			// The crag: a face for the upper half of the fall, a talus under it, and an apron that runs out into the country.
			const float face = 2.1f, slide = 0.68f, foot = 0.34f;
			fall = exterior == DungeonExterior.Planet ? CragMetres : FallMetres;
			Spread(steep, face, true);
			Spread(apron, slide, true);
			crag = new float[raw.Length];
			float faceEnds = 0.45f * fall / face, talusEnds = faceEnds + 0.35f * fall / slide;
			for (int i = 0; i < crag.Length; i++)
			{
				float talus = apron[i] - (face - slide) * faceEnds;
				float skirt = talus + (slide - foot) * (distance[i] - talusEnds);
				crag[i] = Mathf.Max(steep[i], Mathf.Max(talus, skirt));
			}
		}

		/// <summary>
		/// Where a dungeon's start floor stands, world Y: on the ground at its entrance, or as much higher as its lowest floor
		/// needs to stand over the country round it.
		/// </summary>
		/// <param name="planet">The planet's own ground in scene metres above its sea, at metres from the scene's centre.</param>
		public static float StartHeight(DungeonPlan plan, DungeonExterior exterior, Func<float, float, float> planet, float scale = 1f)
		{
			float below = 0f;
			float start = plan.Spaces[plan.StartSpace].Level * DungeonPlan.StoreyHeight;
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use != CellUse.Empty)
				{
					below = Mathf.Max(below, (start - c.Y * DungeonPlan.StoreyHeight) * scale);
				}
			}
			if (exterior != DungeonExterior.Planet)
			{
				return below + FallMetres;
			}
			var round = new float[96];
			for (int i = 0; i < round.Length; i++)
			{
				float a = i * Mathf.PI * 2f / 32f, r = 130f * scale + 110f * (i / 32);
				round[i] = planet(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
			}
			Array.Sort(round);
			// The country round it, not its deepest hole: and never the sea floor, whose surface is what is seen.
			float country = Mathf.Max(0f, round[round.Length / 2]);
			return Mathf.Max(planet(0f, 0f), country + below + CragMetres);
		}

		/// <summary>
		/// The highest the ground may stand, world Y: never over <see cref="DungeonOutlook.HighestLand"/> anywhere, and without
		/// its steps. Very high where nothing limits it.
		/// </summary>
		public float LimitAt(float x, float z)
		{
			float highest = Inside(x, z) ? Sample(limit, x, z) : Mathf.Min(Far, outlook.HighestLand(x, z) - Under);
			float share = Forecourt(x, z, out float level);
			return share > 0f ? Mathf.Lerp(Mathf.Min(highest, level), level, share) : highest;
		}

		/// <summary>How far a point belongs to the ground in front of the way in, 0 to 1, and how high that lies, world Y.</summary>
		private float Forecourt(float x, float z, out float level)
		{
			level = 0f;
			if (outlook.Gate == null)
			{
				return 0f;
			}
			Vector2 at = outlook.Gate.Value.Local((x - outlook.Origin.x) / outlook.Scale, (z - outlook.Origin.z) / outlook.Scale);
			float? ground = outlook.GroundAtGate(at);
			level = ground.HasValue ? outlook.Origin.y + ground.Value * outlook.Scale : 0f;
			return ground.HasValue ? outlook.GateShare(at) : 0f;
		}

		/// <summary>Metres to the nearest room, over the ground; large where that is far.</summary>
		public float DistanceAt(float x, float z)
		{
			if (Inside(x, z))
			{
				return Sample(distance, x, z);
			}
			Bounds b = outlook.Bounds;
			float dx = Mathf.Max(0f, Mathf.Abs(x - b.center.x) - b.extents.x), dz = Mathf.Max(0f, Mathf.Abs(z - b.center.z) - b.extents.z);
			return Mathf.Sqrt(dx * dx + dz * dz);
		}

		/// <summary>The ground at a point, world Y, given the planet's own ground there.</summary>
		public float GroundAt(float x, float z, float planet)
		{
			var p = new float2(x, z) + offset;
			float away = DistanceAt(x, z);
			float country;
			switch (exterior)
			{
				case DungeonExterior.Canyon: country = Canyon(x, z, p, away); break;
				case DungeonExterior.Peaks: country = Peaks(x, z, p, away); break;
				case DungeonExterior.Valley: country = Valley(x, z, p, away); break;
				default: country = planet; break;
			}

			// The crag, its faces broken: read through a warp that grows as it leaves the rock, and cut by gullies.
			float loose = math.saturate((away - 2.5f - DungeonOutlook.ShellMetres * outlook.Scale) / 30f);
			float2 warp = new float2(noise.snoise(p / 46f), noise.snoise(p / 46f + 91.7f)) * 9f + new float2(noise.snoise(p / 15f), noise.snoise(p / 15f + 37.1f)) * 3f;
			float2 at = new float2(x, z) + warp * loose;
			float stone = Inside(at.x, at.y) ? Sample(crag, at.x, at.y) : -Far;
			if (exterior == DungeonExterior.Canyon)
			{
				// The butte is the canyon's own rock: level beds, worn back unevenly.
				float beds = (stone + 5f * noise.snoise(p / 70f)) / 19f, bed = math.floor(beds), into = beds - bed;
				stone += loose * 19f * (0.8f * math.smoothstep(0.2f, 0.75f, into) + 0.2f * into - into) * 0.9f;
			}
			// Gullies run down it, away from the rock.
			float2 middle = new float2(outlook.Bounds.center.x, outlook.Bounds.center.z);
			float2 round = math.normalizesafe(at - middle, new float2(1f, 0f));
			var down = new float3(round * (2.6f + 0.004f * away), away / 210f + offset.x);
			float gully = 1f - math.abs(noise.snoise(down)), cut = 1f - math.abs(noise.snoise(down * 2.7f + 9f));
			float worn = math.saturate((away - 4f) / 40f) * fall / 100f;
			stone -= worn * (9f * gully * gully * gully + 5f * cut * cut) + loose * 2.2f * Ridged(p / 21f, 4);
			stone = math.lerp(stone, country - 40f, math.smoothstep(260f, 480f, away));
			float ground = SmoothMax(country, stone, 7f);

			// Under the views and the rooms, the cut itself broken so it is not a plane.
			float rough = math.saturate(away / 40f) * (2f + math.min(10f, away * 0.02f)) * (0.35f + 0.65f * Ridged(p / 38f, 3));
			ground = SmoothMin(ground, LimitAt(x, z) - rough, 5f);
			float share = Forecourt(x, z, out float level);
			return share > 0f ? Mathf.Lerp(ground, level, share) : ground;
		}

		// ── The countries ────────────────────────────────────────────

		/// <summary>
		/// A canyon the dungeon's butte stands in the middle of: a river, talus, benches and cliffs up to a rim about level
		/// with the views, side canyons, and beyond it a plateau cut by more of them, with mesas on the horizon.
		/// </summary>
		private float Canyon(float x, float z, float2 p, float away)
		{
			var here = new float2(x, z);
			float along = math.dot(here, axis), across = here.x * axis.y - here.y * axis.x;
			float bend = 95f * noise.snoise(new float2(along / 620f, offset.x)) - 95f * noise.snoise(new float2(0f, offset.x));
			float side = across - bend;
			float half = 215f + broad + 60f * noise.snoise(new float2(along / 380f + 7f, offset.y));
			float wall = (math.abs(side) - half) / 230f;
			// Side canyons and buttresses.
			wall += 0.55f * noise.snoise(p / 330f) + 0.24f * noise.snoise(p / 120f) + 0.09f * noise.snoise(p / 44f);
			// Farther off the plateau is cut by canyons of its own.
			float other = math.abs(noise.snoise(p / 2100f + 3.3f)) * 5.2f - 0.35f + 0.35f * noise.snoise(p / 420f + 11f);
			wall = math.min(wall, math.lerp(3f, other, math.smoothstep(700f + broad, 1500f + broad, away)));

			float rim = eye + 12f;
			float height = Terraces(math.saturate(wall), p);
			float ground = 5f + (rim - 5f) * height;
			// The plateau rolls, and mesas stand on it where they are far enough off to be under the view's line.
			float past = math.saturate(wall - 1f);
			ground += past * (6f * noise.snoise(p / 260f) + 3f * noise.snoise(p / 70f));
			float mesa = math.smoothstep(0.30f, 0.44f, noise.snoise(p / 1250f + 29f) + 0.16f * noise.snoise(p / 260f + 5f));
			ground += past * Terraces(mesa, p + 400f) * math.max(0f, Skyline(x, z, p, away) - rim) * math.smoothstep(450f, 1100f, away) * 0.9f;
			// The river, winding from wall to wall round the butte.
			float river = math.abs(side - half * 0.62f * math.sin(along / 260f + 1.1f + noise.snoise(new float2(along / 500f, 3f))));
			ground -= (1f - math.smoothstep(16f, 46f, river)) * 11f * (1f - math.saturate(wall * 6f));
			return ground + (1f - math.saturate(wall * 8f)) * 2.5f * noise.snoise(p / 60f);
		}

		/// <summary>Rises from 0 to 1 as a cut wall does: talus at its foot, then cliffs with benches between them.</summary>
		private static float Terraces(float t, float2 p)
		{
			const float steps = 5f;
			// The strata are level, but wear back unevenly.
			float s = math.saturate(t + 0.035f * noise.snoise(p / 90f)) * steps;
			float whole = math.floor(s), part = s - whole;
			float stepped = (whole + 0.82f * math.smoothstep(0.30f, 0.62f, part) + 0.18f * part) / steps;
			return math.saturate(math.lerp(t, stepped, math.smoothstep(0.04f, 0.22f, t)));
		}

		/// <summary>Mountains all round: a deep bowl of broken ground, and ridges that stand higher the farther off they are.</summary>
		private float Peaks(float x, float z, float2 p, float away)
		{
			float2 warped = p + 130f * new float2(noise.snoise(p / 900f + 5f), noise.snoise(p / 900f + 50f));
			float ridge = Multifractal(warped / 1500f, 8);
			float low = 26f + 20f * noise.snoise(p / 420f) + 7f * noise.snoise(p / 110f);
			float high = Skyline(x, z, p, away);
			float grows = math.smoothstep(40f, 520f, away);
			return low + (high - low) * grows * math.pow(ridge, 1.25f) + (1f - grows) * 26f * Ridged(p / 170f, 5);
		}

		/// <summary>A wide valley: a lake and a winding river, meadows, wooded hills, and ranges along both sides to the horizon.</summary>
		private float Valley(float x, float z, float2 p, float away)
		{
			var here = new float2(x, z);
			float along = math.dot(here, axis), across = here.x * axis.y - here.y * axis.x;
			float bend = 170f * noise.snoise(new float2(along / 1400f, offset.x)) - 170f * noise.snoise(new float2(0f, offset.x));
			float side = across - bend;
			float open = math.abs(side);
			float floor = 6f + 5f * noise.snoise(p / 340f) + 1.6f * noise.snoise(p / 80f);
			float hills = math.smoothstep(170f, 900f, open) * (48f + 42f * noise.snoise(p / 520f) + 16f * noise.snoise(p / 170f))
				+ math.smoothstep(170f, 500f, open) * 7f * Ridged(p / 90f, 3);
			float range = math.smoothstep(750f, 3200f, open + 260f * noise.snoise(p / 1100f));
			float2 warped = p + 160f * new float2(noise.snoise(p / 1000f + 5f), noise.snoise(p / 1000f + 50f));
			float ground = floor + hills + range * math.pow(Multifractal(warped / 1900f, 8), 1.2f) * Skyline(x, z, p, away);
			// The river and the lakes it opens into.
			float wander = open < 700f ? math.abs(side - 90f * math.sin(along / 310f + 0.6f) - 40f * noise.snoise(new float2(along / 190f, 9f))) : Far;
			float lake = math.smoothstep(0.15f, 0.55f, noise.snoise(new float2(along / 1300f + 0.45f, offset.y)));
			float wet = 1f - math.smoothstep(13f + 150f * lake, 48f + 240f * lake, wander);
			return ground - wet * (floor + hills * 0.8f + 7f);
		}

		/// <summary>
		/// How high a summit may stand at a point, world Y: nearly as high as the views allow where one looks, higher to the
		/// sides of them, up to a great range on the horizon.
		/// </summary>
		private float Skyline(float x, float z, float2 p, float away)
		{
			float open = eye + math.min(1500f, 0.2f * away);
			float most = math.min(open, LimitAt(x, z) - 8f - 0.004f * away);
			// Massifs and the gaps between them: ranges all as high as the line allows would make one level edge of the sky.
			float massif = math.smoothstep(-0.55f, 0.75f, noise.snoise(p / 3100f + 13f) + 0.45f * noise.snoise(p / 1050f + 3f));
			float least = math.min(most, eye - 45f - 0.02f * math.min(away, 3000f));
			return math.lerp(least, most, 0.12f + 0.88f * massif);
		}

		// ── Arithmetic ───────────────────────────────────────────────

		private bool Inside(float x, float z)
		{
			float reach = -corner - Step;
			return Mathf.Abs(x) < reach && Mathf.Abs(z) < reach;
		}

		private float Sample(float[] grid, float x, float z)
		{
			float gx = (x - corner) / Step, gz = (z - corner) / Step;
			int x0 = Mathf.Clamp((int)gx, 0, width - 2), z0 = Mathf.Clamp((int)gz, 0, width - 2);
			float tx = gx - x0, tz = gz - z0;
			int i = z0 * width + x0;
			return Mathf.Lerp(Mathf.Lerp(grid[i], grid[i + 1], tx), Mathf.Lerp(grid[i + width], grid[i + width + 1], tx), tz);
		}

		/// <summary>
		/// Spreads a grid outward at <paramref name="slope"/> metres a metre: the lowest anything near it lets it stand, or
		/// with <paramref name="highest"/> the highest anything near it holds it up to.
		/// </summary>
		private void Spread(float[] grid, float slope, bool highest)
		{
			float sign = highest ? -1f : 1f;
			float straight = slope * Step, slant = straight * 1.41421356f;
			void Take(int i, int from, float rise)
			{
				float reached = sign * grid[from] + rise;
				if (reached < sign * grid[i])
				{
					grid[i] = sign * reached;
				}
			}
			for (int z = 0; z < width; z++)
			{
				for (int x = 0; x < width; x++)
				{
					int i = z * width + x;
					if (x > 0) Take(i, i - 1, straight);
					if (z > 0) Take(i, i - width, straight);
					if (x > 0 && z > 0) Take(i, i - width - 1, slant);
					if (x < width - 1 && z > 0) Take(i, i - width + 1, slant);
				}
			}
			for (int z = width - 1; z >= 0; z--)
			{
				for (int x = width - 1; x >= 0; x--)
				{
					int i = z * width + x;
					if (x < width - 1) Take(i, i + 1, straight);
					if (z < width - 1) Take(i, i + width, straight);
					if (x < width - 1 && z < width - 1) Take(i, i + width + 1, slant);
					if (x > 0 && z < width - 1) Take(i, i + width - 1, slant);
				}
			}
		}

		/// <summary>The larger of two heights, rounded where they meet: never under either.</summary>
		private static float SmoothMax(float a, float b, float round)
		{
			float h = math.max(0f, round - math.abs(a - b)) / round;
			return math.max(a, b) + h * h * round * 0.25f;
		}

		/// <summary>The smaller of two heights, rounded where they meet: never over either.</summary>
		private static float SmoothMin(float a, float b, float round) => -SmoothMax(-a, -b, round);

		/// <summary>Ridge lines, 0 to 1: sharp crests over round floors.</summary>
		private static float Ridged(float2 p, int octaves)
		{
			float sum = 0f, weight = 0.5f, total = 0f;
			for (int i = 0; i < octaves; i++)
			{
				sum += weight * (1f - math.abs(noise.snoise(p)));
				total += weight;
				weight *= 0.5f;
				p = p * 2.03f + 17.3f;
			}
			return sum / total;
		}

		/// <summary>Mountains, 0 to 1: ridges whose fine detail lies on the crests and leaves the valleys smooth.</summary>
		private static float Multifractal(float2 p, int octaves)
		{
			float sum = 0f, weight = 1f, scale = 0.5f, total = 0f;
			for (int i = 0; i < octaves; i++)
			{
				float ridge = 1f - math.abs(noise.snoise(p));
				ridge *= ridge * weight;
				sum += ridge * scale;
				total += scale;
				weight = math.saturate(ridge * 2f);
				scale *= 0.55f;
				p = p * 2.07f + 31.7f;
			}
			return math.saturate(sum / total * 1.25f);
		}
	}
}
#endif
