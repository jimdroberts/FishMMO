#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// How the rock of a cave stands and breaks: its relief as numbers, for whatever piece is cut from it. Along a cell's
	/// edges it always runs into the lines of <see cref="RockProfile"/>.
	/// </summary>
	internal static class CaveRock
	{
		public const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Under = Storey - DungeonMesher.Slab;
		/// <summary>How far a wall runs down past its floor, which may lie a hand lower.</summary>
		public const float Sunk = -0.25f;
		/// <summary>The fine net the rock is modelled on: four to a sample of the shared lines.</summary>
		public const float Fine = RockProfile.Step * 0.25f;

		public static float Smooth(float from, float to, float x) => RockProfile.Smooth(from, to, x);
		public static float Noise(float x, float y, int seed) => RockProfile.Noise(x, y, seed);
		public static float Hash(int x, int y, int seed) => RockProfile.Hash(x, y, seed);

		/// <summary>From low to high in fine steps, with every sample of the shared lines among them.</summary>
		public static float[] Steps(float low, float high)
		{
			var steps = new List<float> { low };
			for (int k = Mathf.FloorToInt(low / Fine) + 1; k * Fine < high - 0.001f; k++)
			{
				if (k * Fine > low + 0.001f)
				{
					steps.Add(k * Fine);
				}
			}
			steps.Add(high);
			return steps.ToArray();
		}

		/// <summary>Whether a line that two pieces share bends at a place, so that both need a corner there.</summary>
		public static bool Sample(float v)
		{
			float step = v / (RockProfile.Step * 2f);
			return Mathf.Abs(step - Mathf.Round(step)) < 0.01f;
		}

		// ── The lines a wall shares ───────────────────────────────────

		/// <summary>The face of rock where nothing swells: the line of the cell's edges, and between storeys that of the joint.</summary>
		public static float Even(float x, float y, in BuiltWalls.Height h, bool far)
		{
			float bend = h.Foot ? 0f : 1f - Smooth(0f, 0.9f, y);
			bend = h.Crown ? bend : Mathf.Max(bend, 1f - Smooth(0f, 0.9f, Storey - y));
			return RockProfile.Wall(y, far) + (RockProfile.Joint(x, far) - RockProfile.Wall(0f)) * bend;
		}

		/// <summary>How freely the rock may swell at a place: not at all on a line it shares.</summary>
		public static float Loose(float x, float y, in BuiltWalls.Height h)
		{
			float loose = Smooth(0f, 0.42f, Half - Mathf.Abs(x));
			loose *= h.Foot ? 1f : Smooth(0f, 0.42f, y);
			return loose * (h.Crown ? 1f : Smooth(0f, 0.42f, Storey - y));
		}

		/// <summary>The normal a wall has to have on a line it shares, or none.</summary>
		public static Vector3 Light(float x, float y, in BuiltWalls.Height h)
		{
			if (Mathf.Abs(x) > Half - 0.001f)
			{
				return new Vector3(0f, -RockProfile.WallSlope(y), -1f);
			}
			return !h.Foot && y < 0.001f || !h.Crown && y > Storey - 0.001f ? new Vector3(-RockProfile.JointSlope(x), -RockProfile.WallSlope(0f), -1f) : Vector3.zero;
		}

		/// <summary>Whether a corner of a wall's outline has to stay: what lies under the floor or over the ceiling is straight.</summary>
		public static bool Keeps(float x, float y, in BuiltWalls.Height h)
		{
			return Mathf.Abs(x) > Half - 0.001f ? Sample(y) : (!h.Foot && y < 0.001f || !h.Crown && y > Storey - 0.001f) && Sample(x);
		}

		// ── The lines a ceiling shares ────────────────────────────────

		/// <summary>The height of a ceiling where nothing hangs or rises: both its lines at once.</summary>
		public static float Arched(float x, float z, bool far) => RockProfile.Ceiling(x, far) + RockProfile.Ceiling(z, far) - RockProfile.Ceiling(Half);

		public static Vector3 RoofLight(float x, float z)
		{
			bool ends = Mathf.Abs(x) > Half - 0.001f, sides = Mathf.Abs(z) > Half - 0.001f;
			return ends && sides ? Vector3.down : ends ? new Vector3(0f, -1f, RockProfile.CeilingSlope(z)) : sides ? new Vector3(RockProfile.CeilingSlope(x), -1f, 0f) : Vector3.zero;
		}

		// ── Relief ────────────────────────────────────────────────────

		/// <summary>
		/// Beds of rock over one another, 0 to 1: each broken into blocks that stand out or lie back, with a ledge or a brow
		/// where one bed ends and the next begins.
		/// </summary>
		public static float Beds(float x, float y, int seed, float thick = 0.85f, float dip = 0.12f)
		{
			float v = (y + dip * x + 0.45f * (Noise(x * 0.5f, 3.7f, seed) - 0.5f)) / thick + 10f;
			v += 0.2f * Mathf.Sin(v * 2.1f + seed);
			int k = Mathf.FloorToInt(v);
			float t = v - k, here = Block(x, k, seed) + 0.1f * Mathf.Sin(t * 3.14f);
			return t < 0.84f ? here : Mathf.Lerp(here, Block(x, k + 1, seed), Smooth(0.84f, 1f, t));
		}

		private static float Block(float x, int bed, int seed)
		{
			float u = x / (0.75f + 0.85f * Hash(bed, 11, seed)) + 5f * Hash(bed, 12, seed) + 10f;
			int c = Mathf.FloorToInt(u);
			float t = u - c, a = Hash(c, bed, seed + 1) + (t - 0.5f) * 0.5f * (Hash(c, bed, seed + 2) - 0.5f);
			float next = Hash(c + 1, bed, seed + 1) - 0.5f * 0.5f * (Hash(c + 1, bed, seed + 2) - 0.5f);
			return 0.7f * (t < 0.88f ? a : Mathf.Lerp(a, next, Smooth(0.88f, 1f, t))) + 0.2f * Hash(bed, 13, seed) + 0.02f;
		}

		/// <summary>
		/// Rock that broke along joints: blocks as large as a chest, 0 to 1, every one with a slanted face of its own, and
		/// a few smaller ones gone out of them.
		/// </summary>
		public static float Broken(float x, float y, int seed, float size = 1.15f, float dip = 0.25f)
		{
			float u = (x + dip * y) / size + 20f, v = (y - dip * x) / (size * 0.72f) + 20f;
			float large = RockProfile.Blocks(u, v, seed), small = RockProfile.Blocks(u * 1.7f + 3f, v * 1.7f, seed + 9);
			return Mathf.Clamp01(large + (small < 0.24f ? -0.13f : 0f));
		}

		/// <summary>A boulder's face at a place: how far it stands out, or far behind anything where it is not.</summary>
		public static float Boulder(float x, float y, Vector3 at, float r, int seed)
		{
			float dx = (x - at.x) / r, dy = (y - at.y) / (r * 0.85f), d = dx * dx + dy * dy;
			// Broken faces: the sphere is cut by a few planes of its own.
			float cut = 1f - 0.34f * RockProfile.Blocks(x / r * 0.9f + seed, y / r * 0.9f, seed);
			return d >= 1f ? -1f : at.z + r * Mathf.Min(cut, Mathf.Sqrt(1f - d) * 1.12f);
		}

		/// <summary>1 inside a patch, 0 outside it, soft between.</summary>
		public static float Patch(float x, float y, float cx, float cy, float w, float h, float soft)
		{
			return (1f - Smooth(w, w + soft, Mathf.Abs(x - cx))) * (1f - Smooth(h, h + soft, Mathf.Abs(y - cy)));
		}
	}
}
#endif
