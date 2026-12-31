using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	internal sealed partial class LanternBoughsScenery
	{
		/// <summary>Where the moon stands: the way its light comes from. The atlas entry's moment is chosen to fit.</summary>
		public static readonly Vector3 Moon = new Vector3(0.72f, 0.5f, 0.42f).normalized;

		/// <summary>How far round the scene's middle the fog reaches, and where the painted forest stands in it.</summary>
		public const float Rim = 236f, RimHigh = 84f;

		/// <summary>
		/// The blight's fog and the lights that are only light. The fog's top is one closed sheet; round every trunk and along
		/// the hill's cliffs it climbs as a skirt that thins upward, so nothing is ever cut off by a line.
		/// </summary>
		private void Mist()
		{
			BoughMesh skirts = Part("Mist Skirts");
			foreach (Tree tree in trees)
			{
				if (tree.Low > LanternBoughsLand.Fog) continue;
				float from = LanternBoughsLand.Fog - 0.6f, high = 11f + 3f * Mathf.Sin(tree.Seed * 1.7f), turn = tree.Seed * 0.31f;
				bool near = tree.Radius > 0f && Mathf.Abs(tree.Z) < 34f && tree.X > -140f && tree.X < 0f;
				skirts.Sheet(near ? 20 : 9, near ? 5 : 2, true, (u, v) => tree.Skin(u * 6.28318f, from + high * v, 0.35f + 0.9f * (1f - v)), new Vector2(3f, 1f), (_, __) => BoughLook.Haze);
				for (int i = skirts.Places.Count - (near ? 21 * 6 : 10 * 3); i < skirts.Places.Count; i++) skirts.Places[i] = new Vector2(skirts.Places[i].x + turn, skirts.Places[i].y * 0.98f + 0.01f);
			}
			// Over the ground where it goes down into the fog.
			BoughMesh cliffs = Part("Mist Cliffs");
			const float cell = 2.4f, x0 = -66f, z0 = -44f;
			const int wide = 85, deep = 37;
			var at = new int[wide + 1, deep + 1];
			var over = new float[wide + 1, deep + 1];
			for (int i = 0; i <= wide; i++)
			{
				for (int j = 0; j <= deep; j++)
				{
					float x = x0 + i * cell, z = z0 + j * cell, y = LanternBoughsPlan.Ground(x, z);
					over[i, j] = y - LanternBoughsLand.Fog;
					Vector3 n = new Vector3(LanternBoughsPlan.Ground(x - 0.5f, z) - LanternBoughsPlan.Ground(x + 0.5f, z), 1f, LanternBoughsPlan.Ground(x, z - 0.5f) - LanternBoughsPlan.Ground(x, z + 0.5f)).normalized;
					at[i, j] = cliffs.Add(new Vector3(x, y, z) + n * 0.55f, n, new Vector2((x + z) * 0.06f, Mathf.Clamp(over[i, j] / 12f, 0.01f, 0.99f)));
				}
			}
			for (int i = 0; i < wide; i++)
			{
				for (int j = 0; j < deep; j++)
				{
					float low = Mathf.Min(Mathf.Min(over[i, j], over[i + 1, j]), Mathf.Min(over[i, j + 1], over[i + 1, j + 1])), high = Mathf.Max(Mathf.Max(over[i, j], over[i + 1, j]), Mathf.Max(over[i, j + 1], over[i + 1, j + 1]));
					if (low > 12f || high < -1f) continue;
					cliffs.Triangle(BoughLook.Haze, at[i, j], at[i, j + 1], at[i + 1, j + 1]);
					cliffs.Triangle(BoughLook.Haze, at[i, j], at[i + 1, j + 1], at[i + 1, j]);
				}
			}
			// The one shaft of moonlight in the hollow: three sheets through each other, along the light.
			Vector3 foot = On(33.2f, 0.4f, -0.4f), along = Moon, side = Vector3.Cross(Vector3.up, along).normalized, up = Vector3.Cross(along, side);
			BoughMesh shaft = Part("Moon Shaft");
			for (int k = 0; k < 3; k++)
			{
				float a = k * 1.0472f + 0.3f;
				Vector3 across = side * Mathf.Cos(a) + up * Mathf.Sin(a);
				for (int f = 0; f < 2; f++) shaft.Sheet(6, 8, false, (u, v) => foot + along * (v * 34f) + across * ((u - 0.5f) * Mathf.Lerp(7.4f, 4.6f, v)), Vector2.one, (_, __) => BoughLook.Shaft, f == 1);
			}
			// What fills the gate, seen from both sides.
			BoughMesh gate = Part("Gate Light");
			var middle = new Vector3(LanternBoughsPlan.GateAt, LanternBoughsPlan.GateHigh + 2.75f, 0f);
			for (int f = -1; f <= 1; f += 2)
			{
				int centre = gate.Add(middle, new Vector3(f, 0f, 0f), new Vector2(0.5f, 0.5f));
				for (int k = 0; k <= 40; k++)
				{
					float a = k / 40f * 6.28318f;
					gate.Add(middle + new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * 2.78f, new Vector3(f, 0f, 0f), new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
					if (k == 0) continue;
					if (f < 0) gate.Triangle(BoughLook.Gate, centre, centre + k, centre + k + 1);
					else gate.Triangle(BoughLook.Gate, centre, centre + k + 1, centre + k);
				}
			}
		}
	}
}
