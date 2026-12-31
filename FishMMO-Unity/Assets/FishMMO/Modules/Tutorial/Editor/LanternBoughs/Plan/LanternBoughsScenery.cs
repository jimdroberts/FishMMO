using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>One mesh of the scene, and whether it is only the far forest.</summary>
	internal sealed class BoughPart
	{
		public string Name;
		public readonly BoughMesh Mesh = new BoughMesh();
		public bool Far;
	}

	/// <summary>A light with something to be seen that gives it.</summary>
	internal struct BoughLight
	{
		public Vector3 At;
		public BoughGlow Glow;
		public float Reach;
	}

	/// <summary>Everything that is seen in the Lantern Boughs, made from its plan.</summary>
	internal sealed partial class LanternBoughsScenery
	{
		public readonly List<BoughPart> Parts = new List<BoughPart>();
		public readonly List<BoughLight> Lights = new List<BoughLight>();

		/// <summary>Where the blight smokes: puffs rise there.</summary>
		public readonly List<Vector3> Smokes = new List<Vector3>();
		private readonly List<Tree> trees = new List<Tree>();

		private const float Up = LanternBoughsLand.Up;

		private static LanternBoughsScenery made;

		/// <summary>The scenery, worked out once.</summary>
		public static LanternBoughsScenery Made => made ??= new LanternBoughsScenery();

		private LanternBoughsScenery()
		{
			Forest();
			Run();
			Village();
			Descent();
			Glade();
			Hollow();
			Hall();
			Road();
			Mist();
		}

		private BoughMesh Part(string name, bool far = false)
		{
			foreach (BoughPart part in Parts) if (part.Name == name) return part.Mesh;
			var one = new BoughPart { Name = name, Far = far };
			Parts.Add(one);
			return one.Mesh;
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, Up + y, z);

		private static Vector3 On(float x, float z, float up = 0f) => LanternBoughsPlan.On(x, z, up);

		private static Vector3 Round(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

		private static BoughSkin Mossy(Vector3 at, Vector3 normal, BoughLook under, float level = 0.62f) => new BoughSkin(under, (normal.y + 0.35f * BoughDice.Noise(at.x * 0.9f, at.y * 0.9f, at.z * 0.9f) - level) * 2.5f);

		// ── Trees ──

		/// <summary>One of the great trees.</summary>
		private sealed class Tree
		{
			public float X, Z, Radius, Low, High, LeanX, LeanZ;
			public uint Seed;

			public Vector3 Middle(float y)
			{
				float t = (y - Low) / (High - Low);
				return new Vector3(X + LeanX * t * t + 0.5f * Mathf.Sin(y * 0.09f + Seed), y, Z + LeanZ * t * t + 0.5f * Mathf.Cos(y * 0.08f + Seed * 1.7f));
			}

			public float Wide(float angle, float y)
			{
				float over = y - Low, flare = 1.5f * Mathf.Exp(-over / 5.5f) + 0.35f * Mathf.Exp(-over / 16f), t = Mathf.Clamp01(over / (High - Low));
				float ribs = 0.5f * Mathf.Sin(angle * 5f + Seed + y * 0.03f) + 0.35f * Mathf.Sin(angle * 9f - Seed * 2f - y * 0.05f) + 0.25f * Mathf.Sin(angle * 14f + y * 0.11f);
				float lump = BoughDice.Noise(Mathf.Cos(angle) * 1.6f + Seed, y * 0.16f, Mathf.Sin(angle) * 1.6f);
				return Radius * (1f + flare * (1f + 0.55f * ribs)) * (1f - 0.45f * t) * (1f + 0.055f * ribs + 0.09f * lump);
			}

			public Vector3 Skin(float angle, float y, float off = 0f) => Middle(y) + Round(angle) * (Wide(angle, y) + off);
		}

		private Tree Plant(float x, float z, float radius, float leanX = 0f, float leanZ = 0f, float? low = null, float high = 66f)
		{
			var tree = new Tree { X = x, Z = z, Radius = radius, LeanX = leanX, LeanZ = leanZ, Low = low ?? LanternBoughsPlan.Ground(x, z) - 1.5f, High = Up + high, Seed = (uint)trees.Count + 3u };
			trees.Add(tree);
			return tree;
		}

		private void Trunk(BoughMesh mesh, Tree tree, int round, int along, float blightTo)
		{
			mesh.Sheet(round, along, true, (u, v) => tree.Skin(u * Mathf.PI * 2f, Mathf.Lerp(tree.Low, tree.High, Mathf.Pow(v, 1.35f))),
				new Vector2(Mathf.Round(tree.Radius * 2.2f), (tree.High - tree.Low) / 4.5f), (at, normal) =>
				{
					float patch = BoughDice.Noise(at.x * 0.45f, at.y * 0.28f, at.z * 0.45f);
					return new BoughSkin(BoughLook.Bark, Mathf.Min(Mathf.Max(normal.y * 1.4f - 0.3f, patch - 1f) * 2.2f, (at.y - blightTo) * 0.3f));
				});
		}

		/// <summary>The blight's vines, winding up a trunk out of the fog: dark, with veins that glow.</summary>
		private void Blight(BoughMesh mesh, Tree tree, float to, int count, BoughDice dice)
		{
			float from = Math.Max(tree.Low + 2f, LanternBoughsLand.Fog - 1f);
			for (int k = 0; k < count; k++)
			{
				float a = dice.Next(0f, 6.283f), turn = dice.Next(-0.14f, 0.14f), top = Mathf.Lerp(from + 5f, to, dice.Next(0.35f, 1f)), thick = dice.Next(0.16f, 0.34f), wave = dice.Next(0f, 6f);
				var line = new List<Vector3>();
				int steps = Math.Max(5, (int)((top - from) / 1.6f));
				for (int i = 0; i <= steps; i++)
				{
					float y = Mathf.Lerp(from, top, i / (float)steps), angle = a + turn * (y - from) + 0.22f * Mathf.Sin(y * 0.7f + wave);
					line.Add(tree.Skin(angle, y, thick * 0.3f));
				}
				mesh.Limb(line, (v, _) => thick * (1.05f - v * 0.85f), 6, steps * 2, (_, __) => BoughLook.Blight, 1.2f);
				// Pods that have burst open, and thorns between them.
				for (int i = 2; i < steps; i += 2)
				{
					float y = Mathf.Lerp(from, top, i / (float)steps), angle = a + turn * (y - from) + 0.22f * Mathf.Sin(y * 0.7f + wave);
					Vector3 at = tree.Skin(angle, y, thick), outward = Round(angle);
					if (dice.Next() < 0.4f) mesh.Turned(at + outward * 0.05f, new[] { new Vector2(0f, -0.16f), new Vector2(0.15f, 0f), new Vector2(0.11f, 0.17f), new Vector2(0f, 0.24f) }, 6, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(BoughGlow.Violet));
					else mesh.Limb(BoughLook.Blight, 0.07f, 0.004f, 4, 3, at, at + outward * 0.35f + Vector3.up * 0.1f, at + outward * 0.55f + Vector3.up * 0.42f);
				}
				if (k == 0) Lights.Add(new BoughLight { At = tree.Skin(a + turn * (top - from) * 0.6f, Mathf.Lerp(from, top, 0.6f), 1f), Glow = BoughGlow.Violet, Reach = 9f });
			}
		}

		/// <summary>A tuft of leaves: cards about a point, lit as one round body.</summary>
		private static void Tuft(BoughMesh mesh, Vector3 at, float wide, int cards, BoughDice dice, float flat = 0.6f)
		{
			for (int i = 0; i < cards; i++)
			{
				float a = (i + dice.Next()) / cards * 6.283f, tilt = dice.Next(-0.5f, 0.6f);
				Vector3 out_ = Round(a) * Mathf.Cos(tilt) + Vector3.up * Mathf.Sin(tilt) * flat, side = Vector3.Cross(Vector3.up, out_).normalized;
				Vector3 up = (Vector3.up * dice.Next(0.35f, 1f) + out_ * dice.Next(-0.9f, 0.9f)).normalized;
				up = (up - side * Vector3.Dot(up, side)).normalized;
				float half = wide * dice.Next(0.42f, 0.62f);
				Vector3 middle = at + out_ * wide * dice.Next(0.12f, 0.42f);
				mesh.Card(BoughLook.Leaf, middle, side * half, up * half, ((middle - at).normalized + Vector3.up * 0.7f).normalized, BoughMesh.Spray(dice.Next(3)));
			}
		}

		/// <summary>A bough out of a trunk with twigs, tufts and now and then a string of leaves hanging from it.</summary>
		private void Branch(BoughMesh wood, BoughMesh leaves, Tree tree, float angle, float y, float length, float thick, BoughDice dice, bool strings = true)
		{
			Vector3 on = Round(angle), side = new Vector3(-on.z, 0f, on.x) * dice.Next(-0.35f, 0.35f);
			float rise = dice.Next(0.12f, 0.45f);
			Vector3 from = tree.Middle(y) + on * tree.Wide(angle, y) * 0.55f;
			var line = new List<Vector3> { from, from + (on + Vector3.up * rise * 0.4f) * length * 0.35f, from + (on + side * 0.6f + Vector3.up * rise) * length * 0.68f, from + (on + side + Vector3.up * (rise + 0.1f)) * length };
			wood.Limb(line, (v, a) => thick * (1.25f - v * 1.1f) * (1f + 0.12f * Mathf.Sin(a * 3f + v * 9f)), 7, 8, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.55f));
			for (int i = 0; i < 4; i++)
			{
				float t = 0.42f + i * 0.17f;
				Vector3 at = BoughMesh.Along(line, t), out_ = Round(angle + (i % 2 == 0 ? 0.9f : -0.9f) + dice.Next(-0.3f, 0.3f)) + Vector3.up * dice.Next(0.05f, 0.7f);
				float far = length * dice.Next(0.16f, 0.3f);
				Vector3 end = at + out_ * far;
				wood.Limb(BoughLook.Bark, thick * 0.35f, 0.03f, 5, 3, at, at + out_ * far * 0.5f + Vector3.up * 0.2f, end);
				Tuft(leaves, end, dice.Next(3.4f, 5.2f), 7, dice);
				if (strings && dice.Next() < 0.45f) String(leaves, end - Vector3.up * 0.4f, dice.Next(2.5f, 6f), dice);
			}
			Tuft(leaves, line[3], dice.Next(4f, 6f), 9, dice);
		}

		/// <summary>Leaves on a thread, hanging straight down.</summary>
		private static void String(BoughMesh mesh, Vector3 from, float length, BoughDice dice)
		{
			float a = dice.Next(0f, 3.14f);
			Vector3 side = Round(a) * 0.34f, across = Round(a + 1.57f) * 0.34f;
			mesh.Card(BoughLook.Leaf, from - Vector3.up * length * 0.5f, side, Vector3.up * length * 0.5f, (across + Vector3.up).normalized, BoughMesh.Spray(3));
			mesh.Card(BoughLook.Leaf, from - Vector3.up * length * 0.5f, across, Vector3.up * length * 0.5f, (side + Vector3.up).normalized, BoughMesh.Spray(3));
		}

		private void Forest()
		{
			var dice = new BoughDice(11);
			// The trees of the run.
			(float X, float Z, float Radius)[] run =
			{
				(-130f, 0.6f, 4.8f), (-114f, 9.6f, 4.3f), (-97f, -11f, 4.2f), (-88f, 11.4f, 4.7f), (-81f, -10.4f, 3.9f), (-70f, 10.4f, 4.3f), (-61.5f, -11.6f, 4.8f), (-53f, 10.8f, 4.2f), (-45f, -10.6f, 4.1f), (-37f, 12f, 4.6f),
				(-122f, -21f, 5f), (-107f, 27f, 5.4f), (-92f, 30f, 4.8f), (-77f, -20.5f, 4.6f), (-69f, 28f, 5.2f), (-52f, -27f, 5.4f), (-48f, 31f, 5f), (-133f, 22f, 4.8f), (-33f, -17f, 4.4f),
			};
			foreach ((float x, float z, float radius) in run)
			{
				bool near = Mathf.Abs(z) < 14f;
				int region = x < -84f ? 0 : 1;
				BoughMesh wood = Part("Run Trees " + region), leaves = Part("Run Leaves " + region);
				Tree tree = Plant(x, z, radius, dice.Next(-3f, 3f), dice.Next(-3f, 3f) + Mathf.Sign(z) * 2f);
				Trunk(wood, tree, near ? 34 : 24, near ? 46 : 30, Up + 2f);
				Blight(Part("Run Blight " + region), tree, Up + (near ? 9f : 5f), near ? 5 : 3, dice);
				int boughs = near ? 7 : 6;
				float turn = dice.Next(0f, 6.283f);
				for (int k = 0; k < boughs; k++)
				{
					float angle = turn + k * 2.4f, y = Up + 23f + k * (near ? 4.6f : 5f) + dice.Next(-1f, 1f);
					Branch(wood, leaves, tree, angle, y, dice.Next(10f, 17f), dice.Next(0.5f, 0.85f), dice);
				}
				// Low, away from the way.
				for (int k = 0; k < 2; k++) Branch(wood, leaves, tree, (z > 0f ? 1.57f : -1.57f) + dice.Next(-0.9f, 0.9f), Up + dice.Next(8f, 17f), dice.Next(6f, 9f), 0.4f, dice);
				if (near && x > -125f) LanternBoughsPlan.Post("Solid Trunk", x, z, radius * 1.02f, Up - 6f, Up + 40f);
			}
			// The trees round the hill's glades: they stand on it.
			(float X, float Z, float Radius)[] hill =
			{
				(-23f, 11.6f, 2.9f), (-22.5f, -12.4f, 3.1f), (-8f, 17.6f, 3.2f), (-7f, -16.8f, 2.9f), (7f, 18.4f, 3f), (8.5f, -17f, 3.3f), (17f, 13.2f, 2.6f), (16.5f, -13f, 2.7f),
				(27f, 17.6f, 3f), (32f, -17f, 3.2f), (43f, 17f, 2.8f), (45f, -15f, 2.7f), (78f, 12.4f, 2.7f), (81f, -12.6f, 3f), (92f, 13f, 2.8f), (94f, -12.4f, 2.9f), (111f, 9.6f, 3.4f), (112f, -10.4f, 3.6f),
			};
			foreach ((float x, float z, float radius) in hill)
			{
				string region = x < 15f ? "Glade" : x < 50f ? "Hollow" : "Road";
				BoughMesh wood = Part(region + " Trees"), leaves = Part(region + " Leaves");
				Tree tree = Plant(x, z, radius, dice.Next(-2f, 2f), Mathf.Sign(z) * dice.Next(1f, 4f), null, 48f);
				Trunk(wood, tree, 26, 26, 0f);
				float turn = dice.Next(0f, 6.283f);
				for (int k = 0; k < 6; k++)
				{
					float angle = turn + k * 2.4f, y = Up + 15f + k * 4.6f + dice.Next(-1f, 1f);
					// The hollow's sky stays open for the moon.
					if (region == "Hollow" && Vector3.Dot(Round(angle), new Vector3(0f, 0f, -Mathf.Sign(z))) > 0.3f) angle += Mathf.PI;
					Branch(wood, leaves, tree, angle, y, dice.Next(6f, 11f), dice.Next(0.35f, 0.55f), dice);
				}
				if (x > 70f || x < -20f || region == "Hollow") Blight(Part(region + " Blight"), tree, LanternBoughsPlan.Ground(x, z) + 7f, 2, dice);
			}
			// The forest that goes on out of sight.
			BoughMesh far = Part("Far Forest West", true), farther = Part("Far Forest East", true);
			for (int i = 0; i < 520 && trees.Count < 132; i++)
			{
				float x = dice.Next(-215f, 205f), z = dice.Next(-190f, 190f), away = x < -30f ? Mathf.Abs(z) : Mathf.Abs(z) - 2f;
				if (away < 42f && x > -152f && x < 134f || x > 118f && away < 16f || x * x + z * z > 215f * 215f) continue;
				bool close = false;
				foreach (Tree other in trees) close |= (other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z) < 19f * 19f;
				if (close) continue;
				Tree tree = Plant(x, z, dice.Next(3.8f, 6.4f), dice.Next(-6f, 6f), dice.Next(-6f, 6f), LanternBoughsLand.Floor - 2f, dice.Next(50f, 74f));
				BoughMesh mesh = x < 0f ? far : farther;
				Trunk(mesh, tree, 11, 9, Up + 400f);
				for (int k = 0; k < 5; k++)
				{
					float angle = k * 2.4f + tree.Seed, y = Up + 14f + k * 9f + dice.Next(-2f, 2f), length = dice.Next(9f, 17f);
					Vector3 from = tree.Middle(y), end = from + (Round(angle) + Vector3.up * dice.Next(0.15f, 0.5f)) * length;
					mesh.Limb(BoughLook.Bark, 0.8f, 0.12f, 4, 3, from, Vector3.Lerp(from, end, 0.5f) - Vector3.up * 0.8f, end);
					Tuft(mesh, end, dice.Next(9f, 13f), 6, dice);
					Tuft(mesh, Vector3.Lerp(from, end, 0.6f), dice.Next(6f, 9f), 4, dice);
				}
				// Some of the village's lanterns still burn there.
				if (away < 100f && dice.Next() < 0.55f)
				{
					float angle = Mathf.Atan2(-z, 0.01f) + dice.Next(-0.7f, 0.7f), y = Up + dice.Next(6f, 24f);
					for (int k = 0; k < 3; k++) mesh.Turned(tree.Skin(angle + k * 0.14f, y + dice.Next(-1.2f, 1.2f), 0.5f), new[] { new Vector2(0f, -0.4f), new Vector2(0.3f, 0f), new Vector2(0f, 0.5f) }, 4, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(BoughGlow.Lantern));
				}
			}
		}

		// ── Things that are used everywhere ──

		/// <summary>A lantern grown from a seed: a ribbed pod that glows, in a calyx, on a thread.</summary>
		private void Lantern(BoughMesh mesh, Vector3 at, float size, BoughGlow glow = BoughGlow.Lantern, float thread = 0.5f, float reach = 7f, bool lit = true)
		{
			var outline = new[] { new Vector2(0.005f, -0.34f), new Vector2(0.09f, -0.27f), new Vector2(0.2f, -0.1f), new Vector2(0.215f, 0.06f), new Vector2(0.13f, 0.2f), new Vector2(0.05f, 0.25f) };
			for (int i = 0; i < outline.Length; i++) outline[i] *= size;
			mesh.Turned(at, outline, 12, BoughLook.Glow, Vector2.one, 7, BoughMesh.Cell(glow), a => 1f + 0.07f * Mathf.Cos(a * 6f));
			for (int i = 0; i < 5; i++)
			{
				Vector3 on = Round(i * 1.2566f + 0.3f), side = new Vector3(-on.z, 0f, on.x);
				Vector3 a = at + Vector3.up * 0.27f * size, b = at + (on * 0.235f + Vector3.up * 0.13f) * size, c = at + (on * 0.255f + Vector3.up * 0.0f) * size;
				int n0 = mesh.Add(a, Vector3.up, new Vector2(0f, 0f)), n1 = mesh.Add(b + side * 0.055f * size, on, new Vector2(0.3f, 0.3f)), n2 = mesh.Add(b - side * 0.055f * size, on, new Vector2(0f, 0.3f)), n3 = mesh.Add(c, on, new Vector2(0.15f, 0.5f));
				mesh.Triangle(BoughLook.Wood, n0, n1, n2);
				mesh.Triangle(BoughLook.Wood, n1, n3, n2);
				mesh.Triangle(BoughLook.Wood, n0, n2, n1);
				mesh.Triangle(BoughLook.Wood, n1, n2, n3);
			}
			mesh.Turned(at, new[] { new Vector2(0.07f * size, 0.21f * size), new Vector2(0.035f * size, 0.31f * size), new Vector2(0.012f, 0.4f * size) }, 6, BoughLook.Wood, Vector2.one);
			if (thread > 0f) mesh.Limb(BoughLook.Wood, 0.014f, 0.014f, 4, 1, at + Vector3.up * 0.36f * size, at + Vector3.up * (0.36f * size + thread));
			if (lit) Lights.Add(new BoughLight { At = at, Glow = glow, Reach = reach });
		}

		/// <summary>A lantern on a stalk of its own that bends over.</summary>
		private void Stalk(BoughMesh mesh, Vector3 foot, Vector3 toward, float high, float size = 1f, BoughGlow glow = BoughGlow.Lantern)
		{
			Vector3 top = foot + Vector3.up * high + toward * 0.25f, tip = foot + Vector3.up * (high * 0.93f) + toward * 0.85f;
			mesh.Limb(BoughLook.Silver, 0.075f, 0.022f, 6, 9, foot - Vector3.up * 0.15f, foot + Vector3.up * high * 0.45f - toward * 0.12f, foot + Vector3.up * high * 0.86f, top, tip);
			mesh.Limb(BoughLook.Silver, 0.02f, 0.004f, 4, 4, top, top + Vector3.up * 0.22f - toward * 0.1f, top + Vector3.up * 0.2f - toward * 0.26f);
			Vector3 pod = tip - Vector3.up * (0.36f * size + 0.16f);
			Lantern(mesh, pod, size, glow, 0.16f, 7.5f, false);
			// Its light stands on the far side of the pod from the stalk, or the stalk would take all of it.
			Vector3 away = toward;
			away.y = 0f;
			Lights.Add(new BoughLight { At = pod + away.normalized * 1.1f - Vector3.up * 0.15f, Glow = glow, Reach = 8.5f });
		}

		/// <summary>A rope between two points, hanging by <paramref name="sag"/>.</summary>
		private static void Rope(BoughMesh mesh, Vector3 a, Vector3 b, float sag, float thick = 0.03f, int parts = 8)
		{
			var line = new Vector3[parts + 1];
			for (int i = 0; i <= parts; i++)
			{
				float t = i / (float)parts;
				line[i] = Vector3.Lerp(a, b, t) - Vector3.up * sag * 4f * t * (1f - t);
			}
			mesh.Limb(line, (_, __) => thick, 5, parts, (_, __) => BoughLook.Cloth, 0.35f);
		}

		/// <summary>A house of the village: a pod of pale bark under a roof of leaves, with round windows that are lit.</summary>
		private void Pod(BoughMesh mesh, Vector3 at, float size, float facing, BoughDice dice, bool hangs)
		{
			var body = new[] { new Vector2(hangs ? 0.05f : 1.15f, hangs ? -0.9f : 0f), new Vector2(hangs ? 0.8f : 1.42f, hangs ? -0.45f : 0.5f), new Vector2(1.6f, 0.75f), new Vector2(1.62f, 1.5f), new Vector2(1.42f, 2.2f) };
			for (int i = 0; i < body.Length; i++) body[i] *= size;
			mesh.Turned(at, body, 18, BoughLook.Silver, new Vector2(4f, 1.4f), 9, null, a => 1f + 0.03f * Mathf.Cos(a * 9f));
			// Leaves laid over each other, ring upon ring, to a point that leans.
			for (int ring = 0; ring < 5; ring++)
			{
				float low = 1.95f + ring * 0.5f, wide = Mathf.Lerp(1.95f, 0.36f, Mathf.Pow(ring / 4f, 0.8f)), next = Mathf.Lerp(1.95f, 0.36f, Mathf.Pow(Mathf.Min(1f, (ring + 1.2f) / 4f), 0.8f)) * 0.8f, top = low + 0.78f;
				if (ring == 4) { next = 0.02f; top = low + 1.35f; }
				int teeth = 12 - ring;
				Vector3 lean = new Vector3(0.05f, 0f, 0.03f) * ring * ring * size;
				mesh.Sheet(teeth * 4, 3, true, (u, v) =>
				{
					float a = u * Mathf.PI * 2f, tooth = Mathf.Abs(Mathf.Cos(a * teeth * 0.5f)), r = Mathf.Lerp(wide, next, Mathf.Pow(v, 0.8f)) + 0.06f * tooth * (1f - v), y = Mathf.Lerp(low - 0.24f * tooth, top, v);
					return at + lean + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * size;
				}, new Vector2(4f, 1f), (_, __) => ring % 2 == 0 ? BoughLook.Moss : BoughLook.Bark);
			}
			for (int i = 0; i < 6; i++)
			{
				float a = facing + i * 1.0472f;
				Vector3 on = Round(a), side = new Vector3(-on.z, 0f, on.x);
				bool door = i == 0 && !hangs;
				float wide = door ? 0.42f : 0.27f, high = door ? 0.8f : 0.33f, y = door ? 0.86f : 1.34f, r = door ? 1.5f : 1.6f;
				Vector3 middle = at + (on * r + Vector3.up * y) * size;
				Vector3 Rim(float u, float grow) => middle + (side * Mathf.Cos(u * 6.2832f) * (wide + grow) + Vector3.up * Mathf.Sin(u * 6.2832f) * (high + grow)) * size + on * 0.04f * size;
				bool lit = dice.Next() < 0.8f || door;
				Rect cell = BoughMesh.Cell(lit ? BoughGlow.Window : BoughGlow.Dim);
				mesh.Disc(BoughLook.Glow, middle + on * 0.05f * size, side * wide * size, Vector3.up * high * size, on, cell, 10);
				var frame = new Vector3[11];
				for (int k = 0; k <= 10; k++) frame[k] = Rim(k / 10f, 0.03f);
				mesh.Limb(frame, (_, __) => 0.055f * size, 5, 14, (_, __) => BoughLook.Wood);
				if (lit && i < 2) Lights.Add(new BoughLight { At = middle + on * 0.8f, Glow = BoughGlow.Lantern, Reach = 6f });
			}
		}

		/// <summary>A floor of boards round a trunk, with a rail and lanterns.</summary>
		private void Ring(BoughMesh mesh, Tree tree, float y, float wide, BoughDice dice, float openAt = 99f)
		{
			Vector3 middle = tree.Middle(y);
			float Inner(float a) => tree.Wide(a, y) - 0.25f;
			int boards = 40;
			for (int i = 0; i < boards; i++)
			{
				float a0 = i / (float)boards * 6.2832f, a1 = (i + 0.93f) / boards * 6.2832f, a = (a0 + a1) * 0.5f, r0 = Inner(a), r1 = tree.Radius * 1.1f + wide + dice.Next(-0.1f, 0.12f), lift = dice.Next(-0.02f, 0.02f);
				Vector3 on = Round(a), side = new Vector3(-on.z, 0f, on.x);
				mesh.Box(BoughLook.Wood, middle + on * (r0 + r1) * 0.5f + Vector3.up * (lift - 0.05f), side * r1 * (a1 - a0) * 0.5f, Vector3.up * 0.05f, on * (r1 - r0) * 0.5f, 1.4f);
			}
			float edge = tree.Radius * 1.1f + wide - 0.15f;
			var rail = new List<Vector3>();
			for (int i = 0; i <= 20; i++)
			{
				float a = i / 20f * 6.2832f;
				rail.Add(middle + Round(a) * edge + Vector3.up * (1.05f + 0.05f * Mathf.Sin(a * 7f)));
				if (i == 20) break;
				float off = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, openAt * Mathf.Rad2Deg));
				Vector3 foot = middle + Round(a) * edge;
				mesh.Limb(BoughLook.Silver, 0.06f, 0.035f, 5, 2, foot - Vector3.up * 0.1f, foot + Vector3.up * 0.5f + Round(a) * 0.08f, foot + Vector3.up * 1.05f);
				if (i % 5 == 1 && off > 20f) Stalk(mesh, foot, -Round(a), 2.1f, 0.9f);
			}
			mesh.Limb(rail, (_, __) => 0.045f, 5, 40, (_, __) => BoughLook.Silver);
			// Knees under it.
			for (int i = 0; i < 9; i++)
			{
				float a = i / 9f * 6.2832f + 0.2f;
				mesh.Limb(BoughLook.Bark, 0.3f, 0.12f, 6, 4, tree.Skin(a, y - 3.2f, -0.2f), tree.Skin(a, y - 1.6f, 0.5f), middle + Round(a) * (edge - 0.3f) - Vector3.up * 0.12f);
			}
		}

		/// <summary>A bridge of boards on ropes between two points, hanging.</summary>
		private void Hanging(BoughMesh mesh, Vector3 a, Vector3 b, float sag, BoughDice dice, float half = 0.8f)
		{
			Vector3 on = (b - a).normalized, side = Vector3.Cross(Vector3.up, on).normalized;
			float length = Vector3.Distance(a, b);
			int boards = (int)(length / 0.42f);
			for (int i = 0; i <= boards; i++)
			{
				float t = i / (float)boards;
				if (dice.Next() < 0.05f) continue;
				Vector3 at = Vector3.Lerp(a, b, t) - Vector3.up * sag * 4f * t * (1f - t);
				mesh.Box(BoughLook.Wood, at, side * (half + dice.Next(-0.06f, 0.06f)), Vector3.up * 0.03f, on * 0.17f, 1.4f);
			}
			for (int s = -1; s <= 1; s += 2)
			{
				Rope(mesh, a + side * s * half, b + side * s * half, sag, 0.035f, 14);
				Rope(mesh, a + side * s * (half + 0.05f) + Vector3.up, b + side * s * (half + 0.05f) + Vector3.up, sag * 0.8f, 0.03f, 14);
				for (int i = 1; i < 14; i += 1)
				{
					float t = i / 14f;
					Vector3 at = Vector3.Lerp(a, b, t) + side * s * half;
					mesh.Limb(BoughLook.Cloth, 0.014f, 0.014f, 3, 1, at - Vector3.up * sag * 4f * t * (1f - t), at + Vector3.up * (1f - sag * 3.2f * t * (1f - t)));
				}
			}
			for (int i = 1; i <= 2; i++)
			{
				float t = i / 3f;
				Lantern(mesh, Vector3.Lerp(a, b, t) + side * (half + 0.05f) + Vector3.up * (0.45f - sag * 3.2f * t * (1f - t)), 0.7f, BoughGlow.Lantern, 0.1f, 6f);
			}
		}

		/// <summary>A fern: long leaves out of one point.</summary>
		private static void Fern(BoughMesh mesh, Vector3 at, float size, BoughDice dice)
		{
			int leaves = 6;
			float turn = dice.Next(0f, 6f);
			for (int i = 0; i < leaves; i++)
			{
				Vector3 on = Round(turn + i * 6.2832f / leaves) * dice.Next(0.8f, 1.1f), side = new Vector3(-on.z, 0f, on.x).normalized * 0.2f * size;
				Vector3 a = at, b = at + (on * 0.45f + Vector3.up * 0.5f) * size, c = at + (on * 1f + Vector3.up * 0.42f) * size;
				Rect cell = BoughMesh.Spray(3);
				int first = mesh.Points.Count;
				Vector3 n = (Vector3.up + on * 0.3f).normalized;
				mesh.Add(a - side, n, new Vector2(cell.xMin, cell.yMax));
				mesh.Add(a + side, n, new Vector2(cell.xMax, cell.yMax));
				mesh.Add(b - side, n, new Vector2(cell.xMin, cell.yMin + cell.height * 0.5f));
				mesh.Add(b + side, n, new Vector2(cell.xMax, cell.yMin + cell.height * 0.5f));
				mesh.Add(c - side, n, new Vector2(cell.xMin, cell.yMin));
				mesh.Add(c + side, n, new Vector2(cell.xMax, cell.yMin));
				for (int k = 0; k < 4; k += 2)
				{
					mesh.Triangle(BoughLook.Leaf, first + k, first + k + 2, first + k + 3);
					mesh.Triangle(BoughLook.Leaf, first + k, first + k + 3, first + k + 1);
				}
			}
		}

		/// <summary>A family of toadstools whose caps glow from below.</summary>
		private void Toadstools(BoughMesh mesh, Vector3 at, float size, BoughDice dice, bool lit)
		{
			for (int i = 0; i < 4; i++)
			{
				Vector3 foot = at + Round(dice.Next(0f, 6.28f)) * dice.Next(0f, 0.45f) * size;
				foot.y = Mathf.Max(foot.y - 0.3f, LanternBoughsPlan.Ground(foot.x, foot.z) - 0.02f);
				float high = dice.Next(0.18f, 0.5f) * size, wide = high * dice.Next(0.4f, 0.6f);
				mesh.Limb(BoughLook.Silver, wide * 0.2f, wide * 0.14f, 5, 2, foot, foot + Vector3.up * high);
				mesh.Turned(foot + Vector3.up * high, new[] { new Vector2(wide, -wide * 0.25f), new Vector2(wide * 0.85f, wide * 0.12f), new Vector2(wide * 0.45f, wide * 0.38f), new Vector2(0f, wide * 0.45f) }, 9, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(BoughGlow.Teal));
				mesh.Sheet(9, 1, true, (u, v) => foot + Vector3.up * (high - wide * (0.25f - 0.1f * v)) + Round(u * 6.2832f) * wide * (1f - 0.8f * v), Vector2.one, (_, __) => BoughLook.Glow, true, BoughMesh.Cell(BoughGlow.Teal));
			}
			if (lit) Lights.Add(new BoughLight { At = at + Vector3.up * 0.5f * size, Glow = BoughGlow.Teal, Reach = 4.5f });
		}
	}
}
