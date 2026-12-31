using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	internal sealed partial class LanternBoughsScenery
	{
		private const float Half = LanternBoughsPlan.DeckHalf;

		private Tree Nearest(float x, float z)
		{
			Tree best = trees[0];
			foreach (Tree tree in trees) if ((tree.X - x) * (tree.X - x) + (tree.Z - z) * (tree.Z - z) < (best.X - x) * (best.X - x) + (best.Z - z) * (best.Z - z)) best = tree;
			return best;
		}

		// ── The boughs and bridges of the run ──

		private void Run()
		{
			var dice = new BoughDice(29);
			for (int i = 0; i < LanternBoughsPlan.Decks.Length; i++)
			{
				Vector2 deck = LanternBoughsPlan.Decks[i];
				float high = LanternBoughsPlan.DeckHigh[i], middle = (deck.x + deck.y) * 0.5f;
				BoughMesh mesh = Part("Run " + (i < 3 ? 0 : 1)), leaves = Part("Run Leaves " + (i < 3 ? 0 : 1));
				if (i == 1 || i == 3) Bridge(mesh, deck, high, dice);
				else Bough(mesh, leaves, deck, high, dice);
				// Lanterns on both sides, never at a gap's edge where they would hide the jump.
				int lanterns = i == 0 ? 4 : 2;
				for (int k = 0; k < lanterns; k++)
				{
					float x = Mathf.Lerp(deck.x, deck.y, (k + 0.6f) / lanterns), side = k % 2 == 0 ? 1f : -1f;
					Stalk(mesh, new Vector3(x, high - 0.05f, side * (Half - 0.06f)), new Vector3(0.1f, 0f, -side * 0.35f), dice.Next(2.5f, 2.9f), 1.15f);
				}
			}
			// The great limbs the bridges hang from, from trunk to trunk over the way.
			void Over(float x, float y, Tree a, Tree b)
			{
				BoughMesh mesh = Part("Run Trees " + (x < -84f ? 0 : 1));
				Vector3 from = a.Middle(y), to = b.Middle(y - 1f), mid = new Vector3(x, y + 1.6f, 0f);
				mesh.Limb(new[] { from, Vector3.Lerp(from, mid, 0.6f) + Vector3.up * 0.8f, mid, Vector3.Lerp(to, mid, 0.6f) + Vector3.up * 0.6f, to }, (v, r) => (0.95f - 0.5f * Mathf.Sin(v * 3.14159f)) * (1f + 0.1f * Mathf.Sin(r * 3f + v * 14f)), 10, 22, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.5f));
				for (int k = 0; k < 7; k++) String(Part("Run Leaves " + (x < -84f ? 0 : 1)), Vector3.Lerp(from, to, 0.2f + k * 0.1f) + Vector3.up * 0.9f, dice.Next(1.6f, 3.6f), dice);
			}
			Over(-95f, Up + 28f, Nearest(-97f, -11f), Nearest(-88f, 11f));
			Over(-70f, Up + 27f, Nearest(-81f, -10f), Nearest(-70f, 10f));
			Over(-57f, Up + 29f, Nearest(-61f, -11f), Nearest(-53f, 11f));

			// The great tree the way begins at: its door stands open and lit behind whoever wakes there.
			BoughMesh home = Part("Run 0");
			float floor = LanternBoughsPlan.DeckHigh[0];
			Tree first = Nearest(-130f, 0f);
			Vector3 door = first.Skin(0f, floor + 1.2f, 0.12f);
			Rect cell = BoughMesh.Cell(BoughGlow.Window);
			home.Sheet(14, 1, false, (u, v) =>
			{
				float a = u * 3.14159f;
				return new Vector3(door.x, floor + (v > 0.5f ? 0.02f + 2.6f * Mathf.Sin(a) : 0.02f), Mathf.Cos(a) * 1.15f);
			}, Vector2.one, (_, __) => BoughLook.Glow, true, cell);
			var arch = new Vector3[13];
			for (int k = 0; k <= 12; k++) arch[k] = new Vector3(door.x + 0.1f, floor + 2.75f * Mathf.Sin(k / 12f * 3.14159f), Mathf.Cos(k / 12f * 3.14159f) * 1.35f);
			home.Limb(arch, (v, _) => 0.26f + 0.06f * Mathf.Sin(v * 20f), 8, 24, (at, normal) => Mossy(at, normal, BoughLook.Silver));
			Lights.Add(new BoughLight { At = door + new Vector3(1.4f, 0.4f, 0f), Glow = BoughGlow.Lantern, Reach = 8f });
		}

		/// <summary>A living bough as broad as a road: moss on its level top, broken off at both ends.</summary>
		private void Bough(BoughMesh mesh, BoughMesh leaves, Vector2 deck, float high, BoughDice dice)
		{
			float length = deck.y - deck.x, seed = deck.x;
			const float wide = Half + 0.12f;
			Vector3 Skin(float u, float v)
			{
				float x = Mathf.Lerp(deck.x, deck.y, v), a = u * 6.28318f, c = Mathf.Cos(a), s = Mathf.Sin(a), knots = BoughDice.Noise(x * 0.5f, c * 1.4f + seed, s * 1.4f);
				float side = (s > 0f ? Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.55f) : c) * wide * (1f + 0.05f * knots);
				float top = -0.03f + 0.03f * BoughDice.Noise(x * 1.3f, side * 1.3f, seed) - 0.34f * Mathf.Pow(Mathf.Abs(side) / wide, 9f);
				float deep = (1.35f + 0.25f * Mathf.Sin(x * 0.4f + seed)) * (1f + 0.12f * knots);
				return new Vector3(x, high + (s > 0f ? top : -0.36f + deep * s), side);
			}
			int along = Mathf.RoundToInt(length / 0.34f);
			mesh.Sheet(36, along, true, Skin, new Vector2(4f, length / 2.5f), (at, normal) => new BoughSkin(BoughLook.Bark, Mathf.Min((normal.y - 0.35f) * 3f, 0.6f * BoughDice.Noise(at.x * 0.7f, 3f, at.z * 0.9f) + 0.3f * BoughDice.Noise(at.x * 2.1f, 9f, at.z * 2.3f) + (Mathf.Abs(at.z) - 1.05f) * 0.75f)));
			// The torn ends: pale wood, splintered.
			for (int end = 0; end < 2; end++)
			{
				float sign = end == 0 ? -1f : 1f;
				mesh.Sheet(36, 3, true, (u, v) =>
				{
					Vector3 rim = Skin(u, end), core = new Vector3(rim.x, high - 0.75f, 0f), at = Vector3.Lerp(rim, core, v);
					at.x += sign * (v <= 0f ? 0f : 0.05f + 0.12f * Mathf.Abs(BoughDice.Noise(at.z * 3f, at.y * 3f, seed + end * 7f)));
					return at;
				}, new Vector2(3f, 0.5f), (_, __) => BoughLook.Wood, end == 0);
				for (int k = 0; k < 9; k++)
				{
					float a = dice.Next(3.2f, 6.2f), r = dice.Next(0.3f, 0.95f);
					Vector3 from = new Vector3((end == 0 ? deck.x : deck.y) - sign * 0.1f, high - 0.42f + Mathf.Sin(a) * r, Mathf.Cos(a) * r * 1.5f);
					mesh.Limb(BoughLook.Wood, dice.Next(0.05f, 0.12f), 0.004f, 4, 1, from, from + new Vector3(sign * dice.Next(0.25f, 0.6f), dice.Next(-0.15f, 0.02f), dice.Next(-0.08f, 0.08f)));
				}
			}
			// The limbs that carry it, out of the nearest trunks.
			for (int side = -1; side <= 1; side += 2)
			{
				float best = float.MaxValue;
				Tree tree = null;
				foreach (Tree one in trees)
				{
					if (one.Z * side < 5f || Mathf.Abs(one.Z) > 14f) continue;
					float far = Mathf.Abs(one.X - (deck.x + deck.y) * 0.5f);
					if (far < best) { best = far; tree = one; }
				}
				if (tree == null || best > 13f) continue;
				float x = Mathf.Clamp(tree.X, deck.x + 1.6f, deck.y - 1.6f);
				Vector3 to = new Vector3(x, high - 1.05f, side * 0.3f), from = tree.Middle(high - 6.5f);
				mesh.Limb(new[] { from, Vector3.Lerp(from, to, 0.45f) + Vector3.down * 1.1f, Vector3.Lerp(from, to, 0.78f) + Vector3.down * 0.7f, to }, (v, r) => Mathf.Lerp(1.5f, 0.75f, v) * (1f + 0.08f * Mathf.Sin(r * 4f + v * 9f)), 11, 14, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.5f));
			}
			// Twigs and leaves along its flanks, and strings of leaves under it.
			for (int k = 0; k < length / 2.2f; k++)
			{
				float x = Mathf.Lerp(deck.x + 0.8f, deck.y - 0.8f, dice.Next()), side = dice.Next() < 0.5f ? -1f : 1f;
				Vector3 foot = new Vector3(x, high - 0.5f, side * wide * 0.95f), end = foot + new Vector3(dice.Next(-0.6f, 0.6f), dice.Next(-0.1f, 0.5f), side * dice.Next(0.7f, 1.5f));
				mesh.Limb(BoughLook.Bark, 0.09f, 0.02f, 5, 2, foot, end);
				Tuft(leaves, end, dice.Next(0.9f, 1.5f), 6, dice);
				String(leaves, new Vector3(x + 0.7f, high - 0.9f, -side * wide * 0.8f), dice.Next(1.5f, 4f), dice);
			}
			for (int k = 0; k < length / 3f; k++) Fern(leaves, new Vector3(dice.Next(deck.x + 1.6f, deck.y - 1.6f), high - 0.1f, (dice.Next() < 0.5f ? -1f : 1f) * dice.Next(1.62f, 1.85f)), dice.Next(0.35f, 0.55f), dice);
		}

		/// <summary>A bridge of split logs whose ropes were cut at both ends.</summary>
		private void Bridge(BoughMesh mesh, Vector2 deck, float high, BoughDice dice)
		{
			float length = deck.y - deck.x;
			int boards = Mathf.RoundToInt(length / 0.4f);
			for (int i = 0; i < boards; i++)
			{
				float x = deck.x + (i + 0.5f) * length / boards, half = Half + 0.05f + dice.Next(-0.12f, 0.1f), yaw = dice.Next(-0.025f, 0.025f);
				Vector3 across = new Vector3(yaw, dice.Next(-0.012f, 0.012f), 1f), on = new Vector3(1f, 0f, -yaw);
				mesh.Box(BoughLook.Wood, new Vector3(x, high - 0.07f + dice.Next(-0.015f, 0.01f), dice.Next(-0.05f, 0.05f)), across * half, Vector3.up * 0.06f, on * (length / boards * 0.5f - 0.02f), 1.3f);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * (Half - 0.12f);
				mesh.Limb(new[] { new Vector3(deck.x + 0.05f, high - 0.27f, z * 0.8f), new Vector3((deck.x + deck.y) * 0.5f, high - 0.31f, z * 0.84f), new Vector3(deck.y - 0.05f, high - 0.27f, z * 0.8f) }, (_, a) => 0.15f + 0.01f * Mathf.Sin(a * 3f), 8, 10, (_, __) => BoughLook.Bark);
				// Posts at both ends, a rope between them, what is left of the rope hanging into the gap.
				float[] posts = { deck.x + 0.35f, (deck.x + deck.y) * 0.5f, deck.y - 0.35f };
				foreach (float x in posts)
				{
					mesh.Limb(BoughLook.Silver, 0.085f, 0.06f, 7, 3, new Vector3(x, high - 0.45f, z + side * 0.1f), new Vector3(x, high + 0.5f, z + side * 0.13f), new Vector3(x, high + 1.18f, z + side * 0.1f));
					mesh.Turned(new Vector3(x, high + 1.18f, z + side * 0.1f), new[] { new Vector2(0.09f, -0.02f), new Vector2(0.11f, 0.05f), new Vector2(0f, 0.2f) }, 7, BoughLook.Silver, Vector2.one);
					// Up to the limb it hangs from.
					Rope(mesh, new Vector3(x, high + 1.1f, z + side * 0.1f), new Vector3(Mathf.Lerp(x, (deck.x + deck.y) * 0.5f, 0.75f), high + 14.6f, side * 0.5f), 0f, 0.035f, 2);
				}
				for (int k = 0; k < 2; k++)
				{
					Rope(mesh, new Vector3(posts[k], high + 1.05f, z + side * 0.1f), new Vector3(posts[k + 1], high + 1.05f, z + side * 0.1f), 0.17f, 0.032f, 10);
					Rope(mesh, new Vector3(posts[k], high + 0.55f, z + side * 0.12f), new Vector3(posts[k + 1], high + 0.55f, z + side * 0.12f), 0.12f, 0.022f, 8);
				}
				for (int end = 0; end < 2; end++)
				{
					float x = posts[end * 2], sign = end == 0 ? -1f : 1f;
					mesh.Limb(new[] { new Vector3(x, high + 1.05f, z + side * 0.1f), new Vector3(x + sign * 0.35f, high + 0.4f, z + side * 0.2f), new Vector3(x + sign * 0.42f, high - 0.9f, z + side * 0.2f), new Vector3(x + sign * 0.4f, high - 2.3f, z + side * 0.16f) }, (_, __) => 0.03f, 5, 9, (_, __) => BoughLook.Cloth, 0.35f);
				}
			}
			// Boards that hang by one end.
			for (int end = 0; end < 2; end++)
			{
				float x = end == 0 ? deck.x - 0.12f : deck.y + 0.12f;
				mesh.Box(BoughLook.Wood, new Vector3(x, high - 1.05f, 0.4f), new Vector3(0f, 0.95f, 0.5f), new Vector3(0f, -0.025f, 0.05f), new Vector3(0.17f, 0f, 0f), 1.3f);
			}
		}

		// ── The village beside the run ──

		private void Village()
		{
			var dice = new BoughDice(43);
			(float X, float Z, float Up)[] rings = { (-114f, 9.6f, 17.6f), (-107f, 27f, 14f), (-97f, -11f, 11.4f), (-92f, 30f, 19f), (-81f, -10.4f, 18.4f), (-77f, -20.5f, 9.5f), (-70f, 10.4f, 9.8f), (-69f, 28f, 13f), (-61.5f, -11.6f, 17.4f), (-53f, 10.8f, 17.2f), (-52f, -27f, 14f), (-122f, -21f, 12.6f), (-48f, 31f, 10f), (-133f, 22f, 18f) };
			var stands = new List<(Tree Tree, float High)>();
			foreach ((float x, float z, float up) in rings)
			{
				Tree tree = Nearest(x, z);
				bool near = Mathf.Abs(z) < 14f;
				BoughMesh mesh = Part(x < -84f ? "Village 0" : "Village 1");
				Ring(mesh, tree, Up + up, near ? 1.7f : 2.6f, dice);
				stands.Add((tree, Up + up));
				// Houses on the far floors, and hanging ones by the near trunks, where nobody runs into them.
				int houses = near ? 1 : 2;
				for (int k = 0; k < houses; k++)
				{
					float outward = Mathf.Atan2(z, near ? 0.01f : 2f) + (near ? 0f : k * 2.1f - 0.6f), size = dice.Next(1f, 1.35f);
					Vector3 at = tree.Middle(Up + up) + Round(outward) * (tree.Radius * 1.1f + (near ? 2.4f : 1.9f));
					if (near)
					{
						Vector3 hang = at + Vector3.up * dice.Next(1.2f, 2.5f);
						Pod(mesh, hang, size * 0.95f, outward + 3.14159f + 0.6f, dice, true);
						Rope(mesh, hang + Vector3.up * 5.3f * size, hang + Vector3.up * 13f, 0f, 0.05f, 2);
					}
					else Pod(mesh, at, size, outward + 3.14159f + dice.Next(-0.5f, 0.5f), dice, false);
				}
			}
			void Bind(int a, int b)
			{
				(Tree from, float high0) = stands[a];
				(Tree to, float high1) = stands[b];
				Vector3 p = from.Middle(high0), q = to.Middle(high1), on = q - p;
				on.y = 0f;
				on = on.normalized;
				Hanging(Part(p.x < -84f ? "Village 0" : "Village 1"), p + on * (from.Radius * 1.1f + (Mathf.Abs(from.Z) < 14f ? 1.7f : 2.6f)), q - on * (to.Radius * 1.1f + (Mathf.Abs(to.Z) < 14f ? 1.7f : 2.6f)), 1.5f, dice);
			}
			Bind(0, 1);
			Bind(1, 3);
			Bind(3, 7);
			Bind(7, 9);
			Bind(4, 5);
			Bind(8, 10);
			Bind(12, 7);
			Bind(0, 13);
			Bind(11, 2);
			// Loose lanterns under the leaves, near enough to be seen from the run and too far to run into.
			for (int k = 0; k < 46; k++)
			{
				float x = dice.Next(-128f, -34f), z = dice.Next(4.6f, 24f) * (dice.Next() < 0.5f ? -1f : 1f), y = Up + dice.Next(15.5f, 25f);
				bool inside = false;
				foreach (Tree tree in trees) inside |= (tree.X - x) * (tree.X - x) + (tree.Z - z) * (tree.Z - z) < tree.Radius * tree.Radius * 1.4f;
				if (!inside) Lantern(Part(x < -84f ? "Village 0" : "Village 1"), new Vector3(x, y, z), dice.Next(0.8f, 1.5f), k % 5 == 0 ? BoughGlow.Teal : BoughGlow.Lantern, dice.Next(5f, 9f), 6f, k % 2 == 0);
			}
		}

		// ── Down to the hill ──

		private void Descent()
		{
			var dice = new BoughDice(57);
			BoughMesh mesh = Part("Glade"), leaves = Part("Glade Leaves");
			// Two knuckles of root, each worn level on top.
			void Knuckle(float x, float half, float top, float deep, float wide)
			{
				mesh.Sheet(26, 12, true, (u, v) =>
				{
					float a = u * 6.28318f, down = v * deep, n = BoughDice.Noise(Mathf.Cos(a) * 1.7f + x, down * 0.6f, Mathf.Sin(a) * 1.7f);
					float r = v <= 0f ? 0f : 1f + 0.55f * Mathf.Pow(v, 1.6f) + 0.1f * n + 0.05f * Mathf.Sin(a * 7f + down);
					// Square enough to stand on to its edges.
					float c = Mathf.Cos(a), s = Mathf.Sin(a), square = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 5f) + Mathf.Pow(Mathf.Abs(s), 5f), 0.2f);
					if (v > 0f && v < 0.12f) r = 1.01f;
					return new Vector3(x + c * square * half * r, top - 0.02f - (v < 0.12f ? 0f : down - deep * 0.09f) + (v <= 0f ? 0.03f : 0f), s * square * wide * r);
				}, new Vector2(6f, 3f), (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.5f), true);
			}
			Knuckle((LanternBoughsPlan.UpperFrom + LanternBoughsPlan.UpperTo) * 0.5f, (LanternBoughsPlan.UpperTo - LanternBoughsPlan.UpperFrom) * 0.5f + 0.05f, LanternBoughsPlan.UpperHigh, 9f, 2.15f);
			Knuckle(LanternBoughsPlan.LowerAt, LanternBoughsPlan.LowerHalf + 0.05f, LanternBoughsPlan.LowerHigh, 3.2f, 1.95f);
			Vector3 crest = new Vector3((LanternBoughsPlan.UpperFrom + LanternBoughsPlan.UpperTo) * 0.5f, LanternBoughsPlan.UpperHigh, 0f);
			// Roots that run off it over the cliff and down to the glade.
			for (int k = 0; k < 10; k++)
			{
				float side = k % 2 == 0 ? 1f : -1f, z = side * dice.Next(1.6f, 3f), x = crest.x + dice.Next(-1.5f, 1.8f), east = dice.Next(-1f, 6f);
				Vector3 far = new Vector3(x + east, 0f, z + side * dice.Next(2.5f, 5f));
				far.y = LanternBoughsPlan.Ground(far.x, far.z) - 0.7f;
				Vector3 mid = Vector3.Lerp(new Vector3(x, crest.y, z), far, 0.5f) + Vector3.up * 0.7f;
				mesh.Limb(new[] { new Vector3(x, crest.y - 1.4f, z * 0.6f), mid, far }, (v, a) => Mathf.Lerp(0.6f, 0.22f, v) * (1f + 0.1f * Mathf.Sin(a * 3f + v * 8f)), 8, 9, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.5f));
			}
			for (int side = -1; side <= 1; side += 2)
			{
				Stalk(mesh, new Vector3(crest.x + 1.2f, crest.y - 0.1f, side * 2.1f), new Vector3(0f, 0f, -side * 0.3f), 2.2f, 1.1f);
				Wall(mesh, leaves, dice, 2.1f, 0.45f, false, new Vector2(-27.5f, side * 3.7f), new Vector2(-22.5f, side * 4.8f), new Vector2(-18.6f, side * 5.8f));
			}
			Stalk(mesh, On(-22.6f, 3.4f), new Vector3(0.2f, 0f, -0.3f), 2.7f, 1.2f);
			Stalk(mesh, On(-20.4f, -3.5f), new Vector3(0.2f, 0f, 0.3f), 2.4f, 1.1f);
		}

		/// <summary>A wall of roots grown over each other along a line, with moss, ferns and, where the blight is, thorns.</summary>
		private void Wall(BoughMesh mesh, BoughMesh leaves, BoughDice dice, float high, float thick, bool blight, params Vector2[] line)
		{
			var path = new List<Vector3>();
			foreach (Vector2 p in line) path.Add(new Vector3(p.x, 0f, p.y));
			float length = 0f;
			for (int i = 1; i < line.Length; i++) length += Vector2.Distance(line[i], line[i - 1]);
			int steps = Math.Max(4, Mathf.RoundToInt(length / 1.1f));
			for (int k = 0; k < 5; k++)
			{
				float level = k / 4f, phase = dice.Next(0f, 6.3f), wave = dice.Next(0.55f, 0.95f), r = thick * dice.Next(0.75f, 1.2f) * (1f - level * 0.35f);
				var root = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps, along = t * length;
					Vector3 at = BoughMesh.Along(path, t), next = BoughMesh.Along(path, Mathf.Min(1f, t + 0.02f)), before = BoughMesh.Along(path, Mathf.Max(0f, t - 0.02f)), on = (next - before).normalized, side = new Vector3(-on.z, 0f, on.x);
					at += side * (Mathf.Sin(along * wave + phase) * 0.42f);
					float ends = Mathf.Min(1f, Mathf.Min(t, 1f - t) * length / 1.4f);
					at.y = LanternBoughsPlan.Ground(at.x, at.z) - 0.1f + (level * high + 0.35f * Mathf.Sin(along * wave * 1.35f + phase * 2f)) * ends - (1f - ends) * 0.5f;
					root.Add(at);
				}
				mesh.Limb(root, (v, a) => r * (1f + 0.18f * Mathf.Sin(v * length * 1.1f + phase) + 0.08f * Mathf.Sin(a * 3f + v * 17f)), 8, steps * 2, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.45f));
				if (blight && k % 2 == 0)
				{
					for (int i = 0; i < root.Count; i++) root[i] += Vector3.up * (r + 0.05f) + new Vector3(0.1f * Mathf.Sin(i * 2f), 0f, 0.14f * Mathf.Cos(i * 1.7f));
					mesh.Limb(root, (v, _) => 0.1f + 0.05f * Mathf.Sin(v * 25f), 5, steps * 2, (_, __) => BoughLook.Blight, 0.8f);
					for (int i = 1; i < root.Count - 1; i += 2) mesh.Limb(BoughLook.Blight, 0.06f, 0.004f, 4, 2, root[i], root[i] + new Vector3(dice.Next(-0.3f, 0.3f), 0.4f, dice.Next(-0.3f, 0.3f)), root[i] + new Vector3(dice.Next(-0.5f, 0.5f), 0.75f, dice.Next(-0.5f, 0.5f)));
				}
			}
			for (int i = 0; i < length / 1.3f; i++)
			{
				Vector3 at = BoughMesh.Along(path, dice.Next());
				at += new Vector3(dice.Next(-0.5f, 0.5f), 0f, dice.Next(-0.5f, 0.5f));
				at.y = LanternBoughsPlan.Ground(at.x, at.z) + dice.Next(0.2f, 1f) * high;
				if (dice.Next() < 0.6f) Fern(leaves, at, dice.Next(0.6f, 1f), dice);
				else Tuft(leaves, at, dice.Next(0.8f, 1.4f), 6, dice);
			}
		}

		/// <summary>Two roots that lean together over the way.</summary>
		private void Arch(BoughMesh mesh, BoughMesh leaves, float x, float half, float high, BoughDice dice, BoughGlow glow = BoughGlow.Lantern)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				for (int k = 0; k < 3; k++)
				{
					float dx = (k - 1) * 0.55f, wide = half + 0.45f + 0.25f * k;
					Vector3 foot = On(x + dx * 2.2f, side * (wide + 0.8f), -0.5f), top = On(x + dx * 0.3f, 0f, high + 0.35f - 0.22f * k), over = On(x - dx * 0.6f, -side * half * 0.75f, high - 0.35f - 0.3f * k);
					mesh.Limb(new[] { foot, On(x + dx, side * wide, high * 0.45f), On(x + dx * 0.7f, side * wide * 0.72f, high * 0.86f), top, over }, (v, a) => Mathf.Lerp(0.55f, 0.13f, v) * (1f + 0.1f * Mathf.Sin(a * 3f + v * 12f)), 9, 18, (at, normal) => Mossy(at, normal, k == 1 ? BoughLook.Silver : BoughLook.Bark, 0.5f));
				}
			}
			for (int k = 0; k < 7; k++)
			{
				float z = Mathf.Lerp(-half, half, k / 6f);
				if (k % 3 != 0) String(leaves, On(x, z, high + 0.2f - Mathf.Abs(z) * 0.18f), dice.Next(0.5f, 1.1f), dice);
			}
			Lantern(mesh, On(x, 0f, high - 0.75f), 1.2f, glow, 0.6f, 8f);
			Lantern(mesh, On(x, -half * 0.55f, high - 1f), 0.8f, glow, 0.7f, 5f, false);
			Lantern(mesh, On(x, half * 0.55f, high - 1.1f), 0.85f, glow, 0.8f, 5f, false);
			Tuft(leaves, On(x, half * 0.9f, high), 1.8f, 8, dice);
			Tuft(leaves, On(x, -half * 0.9f, high), 1.8f, 8, dice);
		}

		// ── The seed glade ──

		private void Glade()
		{
			var dice = new BoughDice(71);
			BoughMesh mesh = Part("Glade"), leaves = Part("Glade Leaves");
			Arch(mesh, leaves, LanternBoughsPlan.GladeFrom - 0.3f, 3.2f, 4.6f, dice);
			for (int side = -1; side <= 1; side += 2)
			{
				float h = LanternBoughsPlan.GladeHalf + 1.1f;
				Wall(mesh, leaves, dice, 2.3f, 0.55f, false, new Vector2(-18.4f, side * 6f), new Vector2(-13.6f, side * h), new Vector2(-6f, side * (h + 0.4f)));
				Wall(mesh, leaves, dice, 2.5f, 0.55f, false, new Vector2(-6.4f, side * (h + 0.4f)), new Vector2(2f, side * (h + 0.6f)), new Vector2(10.4f, side * h), new Vector2(14.6f, side * 4.2f));
			}
			// Turf of moss, stones in a ring about the middle, and ferns by the walls.
			for (int k = 0; k < 26; k++)
			{
				float side = k % 2 == 0 ? 1f : -1f, x = dice.Next(-15f, 12f), z = side * dice.Next(7.4f, 9.4f);
				if (z > 0f && x > -3f && x < 11f || z < 0f && x > -1f && x < 8f) continue;
				Fern(leaves, On(x, z, -0.04f), dice.Next(0.6f, 1.15f), dice);
				if (k % 5 == 0) Toadstools(mesh, On(x + 0.8f, z - side * 0.5f), dice.Next(0.8f, 1.3f), dice, true);
			}
			for (int k = 0; k < 16; k++)
			{
				float a = k / 16f * 6.2832f;
				Vector3 at = On(4.2f + Mathf.Cos(a) * 6.6f, Mathf.Sin(a) * 5f, -0.12f);
				Pebble(mesh, at, dice.Next(0.25f, 0.42f), dice);
			}
			Stalk(mesh, On(-9.6f, 5.8f), new Vector3(0.2f, 0f, -0.3f), 2.8f, 1.2f);
			Stalk(mesh, On(-7.5f, -6f), new Vector3(0.1f, 0f, 0.3f), 2.5f, 1.1f);
			Stalk(mesh, On(10.6f, -5.4f), new Vector3(-0.3f, 0f, 0.1f), 2.7f, 1.15f);

			// The silver bough, out of a stem of its own, and the nine seeds.
			float z0 = LanternBoughsPlan.SeedsZ, ground = LanternBoughsPlan.Ground(4.5f, z0);
			var line = new[] { On(-2.6f, z0 + 2.4f, -0.8f), On(-2.9f, z0 + 1.7f, 1.6f), On(-1.7f, z0 + 0.6f, 3.5f), On(1.2f, z0 + 0.1f, 4.35f), On(4.6f, z0, 4.55f), On(8f, z0 + 0.1f, 4.15f), On(10.6f, z0 + 0.4f, 3.2f), On(11.5f, z0 + 0.5f, 2.6f) };
			mesh.Limb(line, (v, a) => Mathf.Lerp(0.5f, 0.05f, Mathf.Pow(v, 0.75f)) * (1f + 0.1f * Mathf.Sin(a * 3f + v * 15f)), 12, 44, (_, __) => BoughLook.Silver, 1.6f);
			for (int k = 0; k < 5; k++)
			{
				float a = k * 1.2566f + 0.4f;
				Vector3 foot = On(-2.6f, z0 + 2.4f, 0.3f), end = foot + Round(a) * 1.7f;
				end.y = LanternBoughsPlan.Ground(end.x, end.z) - 0.25f;
				mesh.Limb(BoughLook.Silver, 0.34f, 0.07f, 8, 6, foot, Vector3.Lerp(foot, end, 0.5f) + Vector3.up * 0.12f, end);
			}
			for (int k = 0; k < 11; k++)
			{
				float t = 0.3f + k * 0.066f;
				Vector3 at = BoughMesh.Along(line, t), end = at + new Vector3(dice.Next(-0.5f, 0.9f), dice.Next(0.3f, 1.1f), dice.Next(-0.7f, 0.9f));
				mesh.Limb(BoughLook.Silver, 0.07f, 0.012f, 5, 3, at, Vector3.Lerp(at, end, 0.5f) + Vector3.up * 0.1f, end);
				Tuft(leaves, end, dice.Next(0.7f, 1.2f), 5, dice);
			}
			for (int i = 0; i < 9; i++)
			{
				float x = LanternBoughsPlan.SeedsFrom + i * LanternBoughsPlan.SeedStep;
				var at = new Vector3(x, ground + LanternBoughsPlan.SeedsUp + 0.16f * Mathf.Sin(i * 1.9f), z0 - 0.02f);
				// The thread goes up to the bough over it.
				float best = float.MaxValue;
				Vector3 over = at;
				for (int k = 0; k <= 60; k++)
				{
					Vector3 on = BoughMesh.Along(line, k / 60f);
					if (Mathf.Abs(on.x - x) < best && on.y > ground + 2.4f) { best = Mathf.Abs(on.x - x); over = on; }
				}
				Lantern(mesh, at, 1.05f, (BoughGlow)i, over.y - at.y - 0.38f, 3.2f, i % 2 == 0);
				Rect cell = BoughMesh.Cell((BoughGlow)i);
				for (int k = 0; k < 3; k++) mesh.Turned(at + Vector3.up * (0.62f + k * 0.3f), new[] { new Vector2(0f, -0.045f), new Vector2(0.035f, 0f), new Vector2(0f, 0.05f) }, 5, BoughLook.Glow, Vector2.one, 0, cell);
			}

			// The guardian who fell here, long ago: roots have grown over him.
			var giant = new BoughMesh();
			Guardian(giant, dice, true);
			Vector3 lie = On(0.2f, -7.1f, 0.7f), head = new Vector3(0.994f, 0.01f, -0.105f).normalized, face = Vector3.up, side_ = Vector3.Cross(head, face).normalized;
			mesh.Append(giant, lie - head * 0.4f, side_, head, face, 4.1f);
			for (int k = 0; k < 6; k++)
			{
				float x = 0.2f + k * 1.25f;
				Vector3 a = On(x + dice.Next(-0.3f, 0.3f), -8.9f, -0.3f), b = On(x + dice.Next(-0.6f, 0.6f), -5.4f + dice.Next(-0.4f, 0.3f), -0.2f);
				mesh.Limb(new[] { a, Vector3.Lerp(a, b, 0.25f) + Vector3.up * dice.Next(1.4f, 1.8f), Vector3.Lerp(a, b, 0.65f) + Vector3.up * dice.Next(1.2f, 1.6f), b }, (v, _) => Mathf.Lerp(0.2f, 0.09f, v), 7, 12, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.55f));
			}
			// Where the sword is: roots like open fingers, and a seed that lights the place.
			Vector3 sword = On(0.9f, -4.3f);
			for (int k = 0; k < 7; k++)
			{
				float a = k / 7f * 6.2832f + 0.3f;
				if (Mathf.Sin(a) > 0.75f) continue;
				Vector3 foot = sword + Round(a) * 1.35f - Vector3.up * 0.25f;
				mesh.Limb(new[] { sword + new Vector3(Mathf.Cos(a) * 2.1f, -0.35f, Mathf.Sin(a) * 2.1f - 0.5f), foot + Vector3.up * 0.2f, sword + Round(a) * 0.95f + Vector3.up * 0.2f, sword + Round(a + 0.35f) * 0.62f + Vector3.up * 0.4f, sword + Round(a + 0.7f) * 0.46f + Vector3.up * 0.12f, sword + Round(a + 0.8f) * 0.44f - Vector3.up * 0.15f }, (v, b) => Mathf.Lerp(0.16f, 0.04f, v) * (1f + 0.12f * Mathf.Sin(b * 3f + v * 11f)), 8, 18, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.75f));
			}
			Stalk(mesh, On(-1.9f, -4.9f), new Vector3(0.5f, 0f, 0.1f), 1.9f, 0.8f, BoughGlow.Moon);

			// The way on: an arch into the hollow.
			Arch(mesh, leaves, 15.6f, 2.7f, 3.9f, dice, BoughGlow.Teal);
		}

		private static void Pebble(BoughMesh mesh, Vector3 at, float size, BoughDice dice)
		{
			float seed = dice.Next(0f, 50f), squash = dice.Next(0.5f, 0.8f);
			mesh.Sheet(9, 5, true, (u, v) =>
			{
				float a = u * 6.28318f, b = (v - 0.5f) * 3.14159f;
				Vector3 on = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
				float n = 1f + 0.22f * BoughDice.Noise(on.x * 1.6f + seed, on.y * 1.6f, on.z * 1.6f);
				on *= size * n;
				on.y *= squash;
				return at + on;
			}, new Vector2(1f, 0.6f), (p, normal) => Mossy(p, normal, BoughLook.Stone, 0.7f));
		}

		/// <summary>
		/// A guardian carved out of one trunk, about as high as 1.8, its feet at the origin and its face to +z: an elf in a
		/// long coat of leaves, a round shield before its breast, antlers of living twigs.
		/// </summary>
		public static void Guardian(BoughMesh mesh, BoughDice dice, bool old)
		{
			BoughSkin Skin(Vector3 at, Vector3 normal) => new BoughSkin(BoughLook.Wood, old ? 0.35f * (BoughDice.Noise(at.x * 5f, at.y * 5f, at.z * 5f) + normal.z * 0.45f - 0.35f) : -1f);
			void Body(Vector2[] outline, float deep, Vector3 at, int round, int steps, float grooves)
			{
				var line = new Vector3[outline.Length];
				for (int i = 0; i < outline.Length; i++) line[i] = outline[i];
				mesh.Sheet(round, steps, true, (u, v) =>
				{
					Vector3 on = BoughMesh.Along(line, v);
					float a = u * 6.28318f, r = Mathf.Max(0f, on.x) * (1f + grooves * Mathf.Cos(a * 10f) * (1f - v * 0.5f));
					return at + new Vector3(Mathf.Cos(a) * r, on.y, Mathf.Sin(a) * r * deep);
				}, new Vector2(2f, 2f), Skin);
			}
			// A stump of roots to stand on, the coat, the breast and shoulders, the neck and head.
			for (int k = 0; k < 7; k++)
			{
				Vector3 on = Round(k / 7f * 6.2832f + 0.2f);
				mesh.Limb(new[] { on * 0.1f + Vector3.up * 0.2f, on * 0.24f + Vector3.up * 0.08f, on * 0.4f + Vector3.up * 0.012f }, (v, _) => Mathf.Lerp(0.09f, 0.02f, v), 6, 5, (at, normal) => Skin(at, normal));
			}
			Body(new[] { new Vector2(0.27f, 0.02f), new Vector2(0.25f, 0.2f), new Vector2(0.2f, 0.5f), new Vector2(0.15f, 0.84f), new Vector2(0.17f, 1.02f), new Vector2(0.235f, 1.24f), new Vector2(0.2f, 1.36f), new Vector2(0.07f, 1.42f), new Vector2(0.06f, 1.47f) }, 0.72f, Vector3.zero, 30, 26, 0.045f);
			Body(new[] { new Vector2(0f, 1.44f), new Vector2(0.075f, 1.48f), new Vector2(0.105f, 1.58f), new Vector2(0.1f, 1.68f), new Vector2(0.05f, 1.76f), new Vector2(0f, 1.78f) }, 1.12f, Vector3.zero, 16, 12, 0f);
			// Brow, nose and two eyes that still hold a little light.
			mesh.Limb(BoughLook.Wood, 0.02f, 0.012f, 5, 3, new Vector3(0f, 1.655f, 0.105f), new Vector3(0f, 1.6f, 0.135f), new Vector3(0f, 1.57f, 0.115f));
			for (int side = -1; side <= 1; side += 2)
			{
				mesh.Limb(BoughLook.Wood, 0.018f, 0.01f, 5, 3, new Vector3(0f, 1.65f, 0.112f), new Vector3(side * 0.045f, 1.655f, 0.11f), new Vector3(side * 0.09f, 1.64f, 0.07f));
				mesh.Turned(new Vector3(side * 0.04f, 1.62f, 0.102f), new[] { new Vector2(0f, -0.014f), new Vector2(0.017f, 0f), new Vector2(0f, 0.014f) }, 6, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(old ? BoughGlow.Teal : BoughGlow.Moon));
				// Long ears, and antlers.
				mesh.Limb(new[] { new Vector3(side * 0.09f, 1.6f, 0f), new Vector3(side * 0.14f, 1.64f, -0.03f), new Vector3(side * 0.2f, 1.71f, -0.07f) }, (v, _) => Mathf.Lerp(0.032f, 0.005f, v), 5, 4, (_, __) => BoughLook.Wood);
				var antler = new[] { new Vector3(side * 0.05f, 1.73f, 0.01f), new Vector3(side * 0.13f, 1.84f, -0.02f), new Vector3(side * 0.17f, 1.96f, 0.01f), new Vector3(side * 0.13f, 2.08f, 0.04f) };
				mesh.Limb(antler, (v, _) => Mathf.Lerp(0.024f, 0.006f, v), 6, 8, (_, __) => BoughLook.Silver);
				for (int k = 1; k < 4; k++)
				{
					Vector3 from = BoughMesh.Along(antler, k * 0.24f);
					mesh.Limb(BoughLook.Silver, 0.013f, 0.003f, 4, 3, from, from + new Vector3(side * 0.05f, 0.05f, 0.03f), from + new Vector3(side * 0.08f, 0.12f, 0.05f));
					Tuft(mesh, from + new Vector3(side * 0.08f, 0.12f, 0.05f), 0.13f, 4, dice);
				}
				// Arms: one bears the shield, the other rests on it.
				mesh.Limb(new[] { new Vector3(side * 0.2f, 1.31f, 0f), new Vector3(side * 0.29f, 1.12f, 0.03f), new Vector3(side * 0.24f, 0.97f, 0.15f), new Vector3(side * 0.1f, 0.99f, 0.215f) }, (v, a) => Mathf.Lerp(0.068f, 0.04f, v) * (1f + 0.07f * Mathf.Cos(a * 5f)), 9, 14, (at, normal) => Skin(at, normal));
				mesh.Turned(new Vector3(side * 0.215f, 1.26f, 0f), new[] { new Vector2(0.09f, -0.03f), new Vector2(0.115f, 0.03f), new Vector2(0.08f, 0.1f), new Vector2(0f, 0.125f) }, 10, BoughLook.Wood, new Vector2(1f, 0.4f));
			}
			// The shield, a slice of a trunk with its rings, which is what a sword is tried on.
			for (int face = 0; face < 2; face++)
			{
				mesh.Sheet(24, 5, true, (u, v) =>
				{
					float a = u * 6.28318f, r = 0.27f * (1f - v);
					return new Vector3(Mathf.Cos(a) * r, 1f + Mathf.Sin(a) * r * 1.12f, 0.27f + (face == 0 ? 0.03f + 0.012f * Mathf.Cos(v * 22f) : -0.03f));
				}, new Vector2(3f, 0.6f), (at, normal) => face == 0 && old ? Skin(at, normal) : (BoughSkin)BoughLook.Wood, face == 1);
			}
			var rim = new Vector3[25];
			for (int k = 0; k <= 24; k++) rim[k] = new Vector3(Mathf.Cos(k / 24f * 6.28318f) * 0.27f, 1f + Mathf.Sin(k / 24f * 6.28318f) * 0.302f, 0.27f);
			mesh.Limb(rim, (_, __) => 0.036f, 7, 24, (_, __) => old ? BoughLook.Bark : BoughLook.Silver);
			// A sash of leaves.
			for (int k = 0; k < 12; k++)
			{
				float a = k / 12f * 6.28318f;
				Vector3 on = new Vector3(Mathf.Cos(a) * 0.17f, 0.86f, Mathf.Sin(a) * 0.125f), n = Round(a);
				mesh.Card(BoughLook.Leaf, on + n * 0.02f - Vector3.up * 0.07f, new Vector3(-n.z, 0f, n.x) * 0.06f, Vector3.up * 0.1f + n * -0.03f, n, BoughMesh.Spray(3));
			}
		}

		// ── The hollow ──

		private void Hollow()
		{
			var dice = new BoughDice(83);
			BoughMesh mesh = Part("Hollow"), leaves = Part("Hollow Leaves");
			for (int side = -1; side <= 1; side += 2)
			{
				float h = LanternBoughsPlan.HollowHalf + 1f;
				Wall(mesh, leaves, dice, 1.9f, 0.55f, true, new Vector2(16.8f, side * 3.7f), new Vector2(19.6f, side * 5.2f), new Vector2(22f, side * (h - 0.2f)), new Vector2(27f, side * (h + 0.4f)));
				Wall(mesh, leaves, dice, 2.1f, 0.6f, true, new Vector2(26.6f, side * (h + 0.4f)), new Vector2(34f, side * (h + 0.5f)), new Vector2(41.6f, side * h), new Vector2(46f, side * 3.9f));
				Wall(mesh, leaves, dice, 1.7f, 0.45f, false, new Vector2(45.6f, side * 3.9f), new Vector2(49f, side * 4.6f));
			}
			for (int k = 0; k < 44; k++)
			{
				float a = dice.Next(0f, 6.2832f), r = dice.Next(0.74f, 1f), x = 32f + Mathf.Cos(a) * r * 12f, z = Mathf.Sin(a) * r * 8.6f;
				if (Mathf.Abs(z) < 3.4f) continue;
				if (k % 4 == 0) Pebble(mesh, On(x, z, 0f), dice.Next(0.3f, 0.7f), dice);
				else Fern(leaves, On(x, z, -0.04f), dice.Next(0.7f, 1.4f), dice);
				if (k % 9 == 0) Toadstools(mesh, On(x, z - Mathf.Sign(z) * 0.7f), dice.Next(0.9f, 1.4f), dice, true);
			}
			// The blight has come up through the moss here and there: what the boars are.
			for (int k = 0; k < 7; k++)
			{
				float a = k * 0.9f + 0.4f, x = 33f + Mathf.Cos(a) * 9.6f, z = Mathf.Sin(a) * 6.4f;
				Vector3 at = On(x, z, -0.12f);
				for (int j = 0; j < 4; j++)
				{
					float b = dice.Next(0f, 6.28f);
					Vector3 end = On(x + Mathf.Cos(b) * 1.5f, z + Mathf.Sin(b) * 1.5f, -0.1f);
					mesh.Limb(BoughLook.Blight, 0.11f, 0.03f, 5, 7, at, Vector3.Lerp(at, end, 0.4f) + Vector3.up * 0.32f, Vector3.Lerp(at, end, 0.75f) + Vector3.up * 0.16f, end);
				}
				mesh.Turned(at + Vector3.up * 0.2f, new[] { new Vector2(0f, -0.1f), new Vector2(0.17f, 0.04f), new Vector2(0.1f, 0.24f), new Vector2(0f, 0.36f) }, 7, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(BoughGlow.Violet));
				Smokes.Add(at + Vector3.up * 0.3f);
				if (k % 2 == 0) Lights.Add(new BoughLight { At = at + Vector3.up * 0.9f, Glow = BoughGlow.Violet, Reach = 5f });
			}
			// A fallen log at the north side, and a lantern still alight on it.
			Vector3 log = On(35f, 6.4f, 0.35f);
			mesh.Limb(new[] { log + new Vector3(-3.6f, -0.1f, 0.9f), log, log + new Vector3(3.4f, 0.1f, -0.5f) }, (v, a) => 0.55f - v * 0.14f + 0.04f * Mathf.Sin(a * 4f), 12, 14, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.4f));
			Stalk(mesh, On(21.4f, 4.6f), new Vector3(0.2f, 0f, -0.3f), 2.4f, 1.1f, BoughGlow.Teal);
			Stalk(mesh, On(44.4f, -3.6f), new Vector3(-0.2f, 0f, 0.3f), 2.5f, 1.15f);
		}

		// ── The hall inside a living trunk ──

		private void Hall()
		{
			var dice = new BoughDice(97);
			BoughMesh shell = Part("Hall Tree"), mesh = Part("Hall"), leaves = Part("Hall Leaves");
			float cx = LanternBoughsPlan.HallAt, inner = LanternBoughsPlan.HallHalf, outer = inner + LanternBoughsPlan.HallWall, ground = LanternBoughsLand.Along(cx);
			const float roof = 8.5f, top = 70f;
			bool Door(Vector3 at, float grow)
			{
				float half = LanternBoughsPlan.DoorHalf + grow, high = LanternBoughsPlan.DoorHigh + grow, y = at.y - ground, spring = high - half;
				return Mathf.Abs(at.z) < half && (y < spring || (y - spring) * (y - spring) + at.z * at.z < half * half);
			}
			float Ribs(float a, float y) => 0.55f * Mathf.Sin(a * 7f + 0.6f) + 0.35f * Mathf.Sin(a * 13f - y * 0.06f) + 0.3f * BoughDice.Noise(Mathf.Cos(a) * 3f, y * 0.12f, Mathf.Sin(a) * 3f);
			shell.Sheet(112, 74, true, (u, v) =>
			{
				float a = u * 6.28318f, y = -4f + (top + 4f) * Mathf.Pow(v, 1.7f), t = Mathf.Max(0f, y) / top;
				float along = Mathf.Abs(Mathf.Sin(a)), flare = 3.6f * Mathf.Exp(-Mathf.Max(0f, y + 1f) / 3.2f) * Mathf.Clamp01(along * 2.2f - 0.5f);
				float r = outer + 0.15f - 4.6f * LanternBoughsLand.Smooth(t * 1.5f) + flare * (1f + 0.6f * Mathf.Sin(a * 7f + 0.6f)) + 0.75f * Ribs(a, y) * Mathf.Clamp01(along * 2.5f - 0.35f + y / 9f);
				return new Vector3(cx + Mathf.Cos(a) * r, ground + y, Mathf.Sin(a) * r);
			}, new Vector2(26f, 20f), (at, normal) => Door(at, 0.12f) ? BoughMesh.None : new BoughSkin(BoughLook.Bark, Mathf.Max(normal.y * 1.4f - 0.4f, BoughDice.Noise(at.x * 0.35f, at.y * 0.22f, at.z * 0.35f) - 0.25f) * 2.2f));
			// Within: smooth, pale, rising to a vault.
			shell.Sheet(96, 34, true, (u, v) =>
			{
				float a = u * 6.28318f, wall = Mathf.Min(1f, v / 0.62f), dome = Mathf.Clamp01((v - 0.62f) / 0.38f), y = -0.4f + (roof + 0.4f) * wall + 5.2f * Mathf.Sin(dome * 1.5708f);
				float r = inner * Mathf.Cos(dome * 1.5708f) * (1f + 0.012f * Mathf.Sin(a * 12f)) + 0.18f * Mathf.Sin(a * 24f + y * 0.2f) * (1f - dome);
				return new Vector3(cx + Mathf.Cos(a) * Mathf.Max(0f, r), ground + y, Mathf.Sin(a) * Mathf.Max(0f, r));
			}, new Vector2(20f, 6f), (at, _) => Door(at, 0.12f) ? BoughMesh.None : (BoughSkin)BoughLook.Silver, true);
			for (int end = -1; end <= 1; end += 2)
			{
				// The door's own walls, and a frame of living wood inside and outside.
				float from = cx + end * (inner - 0.35f), to = cx + end * (outer + 0.5f), spring = LanternBoughsPlan.DoorHigh - LanternBoughsPlan.DoorHalf;
				Vector3 Arc(float u, float x, float grow)
				{
					float half = LanternBoughsPlan.DoorHalf + grow, all = spring * 2f + 3.14159f * half, d = u * all;
					if (d < spring) return new Vector3(x, ground - 0.3f + d * (spring + 0.3f) / spring, -half);
					if (d > all - spring) return new Vector3(x, ground - 0.3f + (all - d) * (spring + 0.3f) / spring, half);
					float a = (d - spring) / half;
					return new Vector3(x, ground + spring + Mathf.Sin(a) * half, -Mathf.Cos(a) * half);
				}
				shell.Sheet(28, 5, false, (u, v) => Arc(u, Mathf.Lerp(from, to, v), 0f), new Vector2(5f, 1.4f), (_, __) => BoughLook.Silver, end < 0);
				foreach (float x in new[] { from, to })
				{
					var frame = new Vector3[25];
					for (int k = 0; k <= 24; k++) frame[k] = Arc(k / 24f, x, 0.42f);
					shell.Limb(frame, (v, a) => 0.52f + 0.09f * Mathf.Sin(v * 26f) + 0.05f * Mathf.Sin(a * 3f + v * 30f), 10, 40, (at, normal) => Mossy(at, normal, BoughLook.Silver, 0.72f));
				}
				Lantern(mesh, new Vector3(cx + end * (outer + 1f), ground + LanternBoughsPlan.DoorHigh - 0.9f, 1.3f), 1.1f, BoughGlow.Lantern, 0.7f, 8f);
				Lantern(mesh, new Vector3(cx + end * (outer + 1f), ground + LanternBoughsPlan.DoorHigh - 0.9f, -1.3f), 0.95f, BoughGlow.Lantern, 0.7f, 8f, false);
				// Windows high in the trunk: the rest of the village lives over the hall.
				for (int k = 0; k < 9; k++)
				{
					float y = 9f + k * 2.6f + dice.Next(-0.6f, 0.6f), a = (end < 0 ? 3.14159f : 0f) + dice.Next(-1f, 1f), t = y / top;
					float r = outer + 0.55f - 4.6f * LanternBoughsLand.Smooth(t * 1.5f) + 0.75f * Ribs(a, y);
					Vector3 on = Round(a), at = new Vector3(cx, ground + y, 0f) + on * r;
					mesh.Turned(at, new[] { new Vector2(0f, -0.55f), new Vector2(0.34f, -0.25f), new Vector2(0.4f, 0.1f), new Vector2(0.2f, 0.5f), new Vector2(0f, 0.75f) }, 10, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(k % 4 == 3 ? BoughGlow.Dim : BoughGlow.Window));
					mesh.Turned(at + Vector3.up * 0.55f, new[] { new Vector2(0.75f, -0.18f), new Vector2(0.45f, 0.12f), new Vector2(0.1f, 0.55f), new Vector2(0f, 0.7f) }, 10, BoughLook.Moss, new Vector2(1f, 0.5f));
				}
			}
			// Its boughs.
			var tree = new Tree { X = cx, Z = 0f, Radius = 7.4f, Low = ground - 2f, High = ground + top, Seed = 77u };
			for (int k = 0; k < 13; k++) Branch(shell, leaves, tree, k * 2.4f, ground + 17f + k * 3.6f, dice.Next(13f, 22f), dice.Next(0.8f, 1.3f), dice);

			// Under the vault: a crown of lanterns.
			Vector3 crown = new Vector3(cx, ground + 6.7f, 0f);
			Rope(mesh, crown + Vector3.up * 0.5f, crown + Vector3.up * 7f, 0f, 0.05f, 2);
			for (int k = 0; k < 9; k++)
			{
				float a = k * 0.6981f, far = k % 3 == 0 ? 0.6f : 1.7f;
				Vector3 end = crown + Round(a) * far - Vector3.up * (k % 3 == 0 ? 0.7f : 0.1f);
				mesh.Limb(BoughLook.Silver, 0.06f, 0.015f, 6, 5, crown + Vector3.up * 0.5f, crown + Round(a) * far * 0.6f + Vector3.up * 0.55f, end);
				Lantern(mesh, end - Vector3.up * 0.55f, k % 3 == 0 ? 1.5f : 1.1f, BoughGlow.Lantern, 0.16f, 11f, k % 3 == 0);
			}
			// Ribs of living wood up the wall and into the vault, a gallery round it, and lit hollows people live in.
			for (int k = 0; k < 14; k++)
			{
				float a = (k + 0.5f) / 14f * 6.28318f;
				if (Mathf.Abs(Mathf.Sin(a)) * inner < LanternBoughsPlan.DoorHalf + 0.9f) continue;
				Vector3 on = Round(a);
				var rib = new List<Vector3> { new Vector3(cx, ground - 0.3f, 0f) + on * (inner - 0.55f) };
				for (int j = 0; j <= 8; j++)
				{
					float d = j / 8f, dome = Mathf.Clamp01((d - 0.5f) / 0.5f);
					rib.Add(new Vector3(cx, ground + 1f + Mathf.Min(d, 0.5f) * 15f + 5f * Mathf.Sin(dome * 1.45f), 0f) + Round(a + 0.05f * Mathf.Sin(j * 1.3f + k)) * ((inner - 0.12f) * Mathf.Cos(dome * 1.45f)));
				}
				mesh.Limb(rib, (v, b) => Mathf.Lerp(0.42f, 0.14f, Mathf.Pow(v, 0.6f)) * (1f + 0.1f * Mathf.Sin(b * 3f + v * 13f)), 9, 26, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.72f));
			}
			const float gallery = 5.15f;
			int boards = 96;
			for (int k = 0; k < boards; k++)
			{
				float a = (k + 0.5f) / boards * 6.28318f, reach = 1.35f + dice.Next(-0.05f, 0.08f);
				Vector3 on = Round(a), side = new Vector3(-on.z, 0f, on.x);
				mesh.Box(BoughLook.Wood, new Vector3(cx, ground + gallery + dice.Next(-0.012f, 0.012f), 0f) + on * (inner - reach * 0.5f), side * (inner * 3.14159f / boards * 0.95f), Vector3.up * 0.05f, on * reach * 0.5f, 1.3f);
			}
			var rail = new List<Vector3>();
			var lip = new List<Vector3>();
			for (int k = 0; k <= 48; k++)
			{
				float a = k / 48f * 6.28318f;
				Vector3 at = new Vector3(cx, ground + gallery, 0f) + Round(a) * (inner - 1.32f);
				rail.Add(at + Vector3.up * (0.98f + 0.05f * Mathf.Sin(a * 9f)));
				lip.Add(at - Vector3.up * 0.1f);
				if (k == 48 || k % 2 != 0) continue;
				mesh.Limb(BoughLook.Silver, 0.05f, 0.03f, 5, 3, at - Vector3.up * 0.1f, at + Vector3.up * 0.5f - Round(a) * 0.09f, at + Vector3.up * 1f);
				if (k % 8 == 4) Lantern(mesh, at - Vector3.up * 0.75f, 0.9f, BoughGlow.Lantern, 0.3f, 8f, k % 16 == 4);
				else String(leaves, at - Vector3.up * 0.05f, dice.Next(0.5f, 1.6f), dice);
			}
			mesh.Limb(rail, (_, __) => 0.045f, 6, 96, (_, __) => BoughLook.Silver);
			mesh.Limb(lip, (_, __) => 0.12f, 7, 96, (at, normal) => Mossy(at, normal, BoughLook.Bark, 0.6f));
			for (int k = 0; k < 12; k++)
			{
				float a = (k + 0.5f) / 12f * 6.28318f;
				bool high = k % 2 == 0;
				if (!high && Mathf.Abs(Mathf.Sin(a)) * inner < LanternBoughsPlan.DoorHalf + 1.2f) continue;
				Vector3 on = Round(a), side = new Vector3(-on.z, 0f, on.x), at = new Vector3(cx, ground + (high ? gallery + 0.95f : 2.45f), 0f) + on * (inner - 0.2f);
				float w = high ? 0.5f : 0.32f, h = high ? 0.86f : 0.45f;
				var oval = new Vector3[17];
				for (int j = 0; j <= 16; j++) oval[j] = at + side * Mathf.Cos(j / 16f * 6.28318f) * w + Vector3.up * Mathf.Sin(j / 16f * 6.28318f) * h - on * 0.05f;
				mesh.Disc(BoughLook.Glow, at, side * w, Vector3.up * h, -on, BoughMesh.Cell(k % 5 == 3 ? BoughGlow.Dim : BoughGlow.Window), 16);
				mesh.Limb(oval, (_, __) => 0.09f, 7, 26, (_, __) => BoughLook.Wood);
			}
			// Mats and blankets where they slept.
			foreach ((float x, float z, float turn) in new[] { (57.2f, 6.9f, 0.4f), (59.4f, 7.4f, 0.1f), (58.6f, -6.9f, -0.3f), (66.2f, 2.9f, 1.4f), (56.6f, -7.6f, 0.9f) })
			{
				Vector3 on = Round(turn), side = new Vector3(-on.z, 0f, on.x), at = new Vector3(x, ground, z);
				mesh.Sheet(10, 14, false, (u, v) =>
				{
					Vector3 p = at + on * (v - 0.5f) * 1.9f + side * (u - 0.5f) * 0.85f;
					p.y = LanternBoughsPlan.Ground(p.x, p.z) + 0.05f + 0.06f * Mathf.Max(0f, BoughDice.Noise(p.x * 3f, 1f, p.z * 3f)) + (v > 0.82f ? 0.09f * Mathf.Sin((v - 0.82f) / 0.18f * 3.14159f) : 0f);
					return p;
				}, new Vector2(1.2f, 2.6f), (_, __) => BoughLook.Cloth, true);
			}
			// Shelves of fungus on the wall.
			for (int k = 0; k < 16; k++)
			{
				float a = dice.Next(0f, 6.283f), y = dice.Next(0.5f, 3.8f), size = dice.Next(0.22f, 0.5f);
				if (Mathf.Abs(Mathf.Sin(a)) * inner < LanternBoughsPlan.DoorHalf + 1f) continue;
				mesh.Turned(new Vector3(cx, ground + y, 0f) + Round(a) * (inner - 0.12f), new[] { new Vector2(0.1f, -0.12f), new Vector2(0.8f, -0.03f), new Vector2(1f, 0.05f), new Vector2(0.7f, 0.13f), new Vector2(0f, 0.17f) }.ScaledBy(size), 12, k % 3 == 0 ? BoughLook.Glow : BoughLook.Silver, Vector2.one, 0, k % 3 == 0 ? BoughMesh.Cell(BoughGlow.Teal) : (Rect?)null);
			}
			// Hammocks along the wall, and what the ones who fled have brought.
			foreach (float a in new[] { 0.75f, 1.35f, 1.95f, 4.0f, 5.45f })
			{
				Vector3 p = new Vector3(cx, ground + 1.55f, 0f) + Round(a - 0.2f) * (inner - 0.35f), q = new Vector3(cx, ground + 1.55f, 0f) + Round(a + 0.2f) * (inner - 0.35f), in_ = -Round(a) * 0.5f;
				mesh.Sheet(8, 12, false, (u, v) =>
				{
					Vector3 at = Vector3.Lerp(p, q, v) + in_ * (0.6f + (u - 0.5f) * 1.5f * Mathf.Sin(v * 3.14159f));
					return at - Vector3.up * (0.75f * Mathf.Sin(v * 3.14159f) * (0.55f + 0.45f * Mathf.Sin(u * 3.14159f)));
				}, new Vector2(1f, 2f), (_, __) => BoughLook.Cloth);
				mesh.Sheet(8, 12, false, (u, v) =>
				{
					Vector3 at = Vector3.Lerp(p, q, v) + in_ * (0.6f + (u - 0.5f) * 1.5f * Mathf.Sin(v * 3.14159f));
					return at - Vector3.up * (0.75f * Mathf.Sin(v * 3.14159f) * (0.55f + 0.45f * Mathf.Sin(u * 3.14159f)) + 0.02f);
				}, new Vector2(1f, 2f), (_, __) => BoughLook.Cloth, true);
			}
			foreach ((float x, float z, float size) in new[] { (56.2f, 7.7f, 0.42f), (56.9f, 8.1f, 0.3f), (58.3f, -8.3f, 0.45f), (57.5f, -8.5f, 0.3f), (66.3f, 5.2f, 0.4f), (67f, 4.4f, 0.32f), (60.4f, 8.7f, 0.36f) })
			{
				Vector3 at = new Vector3(x, ground, z);
				mesh.Turned(at, new[] { new Vector2(0.72f * size, 0f), new Vector2(size, 0.5f * size), new Vector2(0.95f * size, 1.1f * size), new Vector2(1.02f * size, 1.15f * size), new Vector2(0.85f * size, 1.2f * size), new Vector2(0f, 1.32f * size) }, 14, BoughLook.Cloth, new Vector2(5f, 1.5f), 10);
			}

			Herbs(mesh, leaves, dice);
			Pool(mesh, dice);
			Stone(mesh, dice);
		}

		/// <summary>The herbalist's table: a slab on roots, jars, bundles hung to dry.</summary>
		private void Herbs(BoughMesh mesh, BoughMesh leaves, BoughDice dice)
		{
			Vector3 at = On(63.2f, 7.4f), on = Round(-25f * Mathf.Deg2Rad), side = new Vector3(-on.z, 0f, on.x);
			mesh.Box(BoughLook.Wood, at + Vector3.up * 0.86f, on * 1.2f, Vector3.up * 0.045f, side * 0.4f, 1.3f);
			for (int k = 0; k < 4; k++)
			{
				Vector3 foot = at + on * (k < 2 ? 0.95f : -0.95f) + side * (k % 2 == 0 ? 0.26f : -0.26f);
				mesh.Limb(BoughLook.Bark, 0.07f, 0.05f, 7, 4, foot - Vector3.up * 0.1f, foot + Vector3.up * 0.4f + on * (k < 2 ? 0.1f : -0.1f), foot + Vector3.up * 0.83f);
			}
			BoughGlow[] jars = { BoughGlow.SeedA, BoughGlow.Teal, BoughGlow.SeedC, BoughGlow.Earth, BoughGlow.SeedB };
			for (int k = 0; k < 8; k++)
			{
				Vector3 foot = at + Vector3.up * 0.905f + on * (-1f + k * 0.27f) + side * dice.Next(-0.05f, 0.24f);
				float size = dice.Next(0.75f, 1.15f);
				mesh.Turned(foot, new[] { new Vector2(0.05f * size, 0f), new Vector2(0.065f * size, 0.05f * size), new Vector2(0.06f * size, 0.13f * size), new Vector2(0.025f * size, 0.17f * size), new Vector2(0.028f * size, 0.21f * size) }, 9, k % 2 == 0 ? BoughLook.Glow : BoughLook.Stone, Vector2.one, 0, k % 2 == 0 ? BoughMesh.Cell(jars[k % jars.Length]) : (Rect?)null);
				mesh.Turned(foot, new[] { new Vector2(0.03f * size, 0.2f * size), new Vector2(0.03f * size, 0.25f * size), new Vector2(0f, 0.26f * size) }, 7, BoughLook.Wood, Vector2.one);
			}
			// A rail over it with herbs hung head down, and a lantern.
			Vector3 a = at + on * 1.35f + side * 0.35f, b = at - on * 1.35f + side * 0.35f;
			mesh.Limb(BoughLook.Silver, 0.05f, 0.035f, 6, 5, a - Vector3.up * 0.1f, a + Vector3.up * 1.2f, a + Vector3.up * 2.15f);
			mesh.Limb(BoughLook.Silver, 0.05f, 0.035f, 6, 5, b - Vector3.up * 0.1f, b + Vector3.up * 1.2f, b + Vector3.up * 2.15f);
			mesh.Limb(BoughLook.Silver, 0.035f, 0.035f, 6, 6, a + Vector3.up * 2.12f + on * 0.2f, (a + b) * 0.5f + Vector3.up * 2.2f, b + Vector3.up * 2.12f - on * 0.2f);
			for (int k = 0; k < 7; k++) Tuft(leaves, Vector3.Lerp(a, b, 0.1f + k * 0.13f) + Vector3.up * dice.Next(1.74f, 1.86f), 0.34f, 5, dice, 0.3f);
			Lantern(mesh, Vector3.Lerp(a, b, 0.02f) + Vector3.up * 1.72f, 0.8f, BoughGlow.Lantern, 0.12f, 5f);
		}

		/// <summary>The elder's pool: a basin of roots and stone filled with the moon's light.</summary>
		private void Pool(BoughMesh mesh, BoughDice dice)
		{
			Vector3 at = On(64.2f, -7f);
			mesh.Turned(at, new[] { new Vector2(0.8f, -0.1f), new Vector2(0.86f, 0.2f), new Vector2(1.06f, 0.5f), new Vector2(1.08f, 0.57f), new Vector2(0.98f, 0.58f), new Vector2(0.92f, 0.47f), new Vector2(0.85f, 0.4f) }, 26, BoughLook.Stone, new Vector2(4f, 1f), 14);
			mesh.Turned(at, new[] { new Vector2(0.94f, 0.49f), new Vector2(0.5f, 0.495f), new Vector2(0f, 0.5f) }, 26, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(BoughGlow.Moon));
			for (int k = 0; k < 8; k++)
			{
				float a = k * 0.7854f;
				mesh.Limb(new[] { at + Round(a) * 1.5f - Vector3.up * 0.15f, at + Round(a + 0.2f) * 1.12f + Vector3.up * 0.24f, at + Round(a + 0.5f) * 1.02f + Vector3.up * 0.5f, at + Round(a + 0.9f) * 1.04f + Vector3.up * 0.6f }, (v, _) => Mathf.Lerp(0.13f, 0.04f, v), 7, 8, (_, __) => BoughLook.Silver);
			}
			Lights.Add(new BoughLight { At = at + Vector3.up * 1.2f, Glow = BoughGlow.Moon, Reach = 7f });
		}

		/// <summary>The stone that binds: a tall silver stone in a cradle of roots, a moon's sickle alight on it.</summary>
		private void Stone(BoughMesh mesh, BoughDice dice)
		{
			Vector3 at = On(54.2f, 6f), face = new Vector3(0.7071f, 0f, -0.7071f), side = new Vector3(-face.z, 0f, face.x);
			mesh.Sheet(14, 12, true, (u, v) =>
			{
				float a = u * 6.28318f, r = 0.5f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(v, 4f)), 0.5f) * (1f - 0.25f * v), n = 1f + 0.06f * BoughDice.Noise(Mathf.Cos(a) * 2f, v * 5f, Mathf.Sin(a) * 2f);
				return at + side * Mathf.Cos(a) * r * n + face * Mathf.Sin(a) * r * n * 0.6f + Vector3.up * (-0.2f + v * 2.4f);
			}, new Vector2(2f, 1.5f), (p, normal) => p.y < at.y + 0.5f ? Mossy(p, normal, BoughLook.Stone, 0.1f) : (BoughSkin)BoughLook.Stone);
			Rect cell = BoughMesh.Cell(BoughGlow.Moon);
			// The sickle, and a line of small runes under it.
			mesh.Sheet(14, 1, false, (u, v) =>
			{
				float a = (0.18f + u * 0.64f) * 6.28318f, r = v < 0.5f ? 0.21f : 0.21f - 0.085f * Mathf.Sin(u * 3.14159f);
				return at + Vector3.up * (1.5f + Mathf.Sin(a) * r) + side * (Mathf.Cos(a) * r) + face * 0.33f;
			}, Vector2.one, (_, __) => BoughLook.Glow, false, cell);
			mesh.Sheet(14, 1, false, (u, v) =>
			{
				float a = (0.18f + u * 0.64f) * 6.28318f, r = v < 0.5f ? 0.21f : 0.21f - 0.085f * Mathf.Sin(u * 3.14159f);
				return at + Vector3.up * (1.5f + Mathf.Sin(a) * r) + side * (Mathf.Cos(a) * r) + face * 0.33f;
			}, Vector2.one, (_, __) => BoughLook.Glow, true, cell);
			for (int k = 0; k < 5; k++) mesh.Box(BoughLook.Glow, at + Vector3.up * (1.12f - k * 0.13f) + face * 0.305f, side * (k % 2 == 0 ? 0.05f : 0.085f), Vector3.up * 0.014f, face * 0.012f, 400f);
			for (int k = 0; k < 6; k++)
			{
				float a = k * 1.0472f + 0.3f;
				mesh.Limb(new[] { at + Round(a) * 1.1f - Vector3.up * 0.15f, at + Round(a + 0.25f) * 0.68f + Vector3.up * 0.18f, at + Round(a + 0.6f) * 0.5f + Vector3.up * 0.55f }, (v, _) => Mathf.Lerp(0.14f, 0.03f, v), 7, 7, (p, normal) => Mossy(p, normal, BoughLook.Bark, 0.6f));
			}
			Lights.Add(new BoughLight { At = at + face * 1f + Vector3.up * 1.5f, Glow = BoughGlow.Moon, Reach = 6f });
		}

		// ── The road to the moon gate ──

		private void Road()
		{
			var dice = new BoughDice(103);
			BoughMesh mesh = Part("Road"), leaves = Part("Road Leaves");
			for (int side = -1; side <= 1; side += 2)
			{
				Wall(mesh, leaves, dice, 1.4f, 0.42f, false, new Vector2(72f, side * 3.9f), new Vector2(78f, side * 4.5f), new Vector2(86f, side * 4.4f));
				Wall(mesh, leaves, dice, 1.1f, 0.38f, false, new Vector2(85.4f, side * 4.4f), new Vector2(93f, side * 4.4f), new Vector2(100.4f, side * 4.5f));
				for (int k = 0; k < 4; k++) Stalk(mesh, On(75f + k * 6.4f + (side > 0 ? 0f : 3f), side * 3.7f), new Vector3(0.1f, 0f, -side * 0.35f), 2.5f, 1.1f, k == 3 ? BoughGlow.Moon : BoughGlow.Lantern);
			}
			// Flat stones to walk on, sunk in the moss.
			for (int k = 0; k < 30; k++)
			{
				float x = 72.6f + k * 0.9f, z = 0.55f * Mathf.Sin(k * 1.7f), size = dice.Next(0.42f, 0.6f), turn = dice.Next(0f, 6f), ground = LanternBoughsPlan.Ground(x, z);
				float slope = LanternBoughsPlan.Ground(x + 0.5f, z) - LanternBoughsPlan.Ground(x - 0.5f, z);
				int first = mesh.Points.Count;
				mesh.Add(new Vector3(x, ground + 0.035f, z), Vector3.up, new Vector2(0.5f, 0.5f));
				for (int j = 0; j <= 8; j++)
				{
					float a = j % 8 * 0.7854f, r = size * (1f + 0.16f * Mathf.Sin(a * 3f + turn));
					mesh.Add(new Vector3(x + Mathf.Cos(a) * r, ground + 0.03f + slope * Mathf.Cos(a) * r, z + Mathf.Sin(a) * r * 1.15f), Vector3.up, new Vector2(0.5f + Mathf.Cos(a) * 0.4f, 0.5f + Mathf.Sin(a) * 0.4f));
					mesh.Add(new Vector3(x + Mathf.Cos(a) * r * 1.08f, ground - 0.05f + slope * Mathf.Cos(a) * r, z + Mathf.Sin(a) * r * 1.24f), Round(a), new Vector2(0.5f + Mathf.Cos(a) * 0.48f, 0.5f + Mathf.Sin(a) * 0.48f));
				}
				for (int j = 0; j < 8; j++)
				{
					int a = first + 1 + j * 2, b = a + 2;
					mesh.Triangle(BoughLook.Stone, first, b, a);
					mesh.Triangle(BoughLook.Stone, a, b, a + 1);
					mesh.Triangle(BoughLook.Stone, b, b + 1, a + 1);
				}
			}
			// The gate: a ring of stones, grown through with silver roots, on three low steps.
			float gx = LanternBoughsPlan.GateAt, gy = LanternBoughsPlan.GateHigh, radius = 3f, middle = gy + 2.75f;
			for (int step = 0; step < 3; step++)
			{
				float r = 4.1f - step * 0.45f, y = gy + 0.02f + step * 0.13f;
				mesh.Turned(new Vector3(gx + 0.2f, y, 0f), new[] { new Vector2(r + 0.05f, -0.6f), new Vector2(r, 0.1f), new Vector2(r - 0.05f, 0.13f), new Vector2(0f, 0.13f) }, 34, BoughLook.Stone, new Vector2(8f, 2f));
			}
			const int stones = 21;
			for (int k = 0; k < stones; k++)
			{
				float a0 = k / (float)stones * 6.28318f, span = 6.28318f / stones * 0.94f, grow = dice.Next(-0.04f, 0.07f);
				mesh.Sheet(16, 5, true, (u, v) =>
				{
					float b = u * 6.28318f, end = Mathf.Abs(v - 0.5f) * 2f, bevel = end > 0.9f ? 0.86f : 1f, a = a0 + span * v, c = Mathf.Cos(b), s = Mathf.Sin(b), square = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 6f) + Mathf.Pow(Mathf.Abs(s), 6f), 1f / 6f);
					float r = radius + grow + c * square * 0.36f * bevel;
					return new Vector3(gx + s * square * 0.42f * bevel, middle + Mathf.Sin(a) * r, Mathf.Cos(a) * r);
				}, new Vector2(1.6f, 0.6f), (at, normal) => Mossy(at, normal, BoughLook.Stone, 0.85f));
				// A rune on every stone, on both faces.
				Vector3 up = new Vector3(0f, Mathf.Sin(a0 + span * 0.5f), Mathf.Cos(a0 + span * 0.5f)), along = new Vector3(0f, up.z, -up.y), at_ = new Vector3(gx, middle, 0f) + up * (radius + grow);
				Rect cell = BoughMesh.Cell(BoughGlow.Moon);
				for (int f = -1; f <= 1; f += 2)
				{
					for (int j = 0; j < 3; j++)
					{
						Vector3 p = at_ + new Vector3(f * 0.425f, 0f, 0f) + up * ((j - 1) * 0.11f) + along * ((k * 7 + j * 5) % 3 - 1) * 0.06f, w = along * (0.05f + 0.035f * ((k + j) % 3)), h = up * 0.014f;
						mesh.Card(BoughLook.Glow, p, f > 0 ? w : -w, h, new Vector3(f, 0f, 0f), new Rect(cell.center, Vector2.one * 0.01f));
						mesh.Card(BoughLook.Glow, p, f > 0 ? -w : w, h, new Vector3(f, 0f, 0f), new Rect(cell.center, Vector2.one * 0.01f));
					}
				}
			}
			for (int side = -1; side <= 1; side += 2)
			{
				for (int k = 0; k < 4; k++)
				{
					float a = -1.1f, to = 0.5f + k * 0.42f, dx = (k - 1.5f) * 0.3f;
					var line = new List<Vector3> { new Vector3(gx + dx * 3f, gy - 0.4f, side * (3.6f + k * 0.5f)) };
					for (int j = 0; j <= 7; j++)
					{
						float b = Mathf.Lerp(a, to, j / 7f), r = radius + 0.42f + 0.1f * Mathf.Sin(j * 1.9f + k);
						line.Add(new Vector3(gx + dx + 0.42f * Mathf.Sin(j * 1.1f + k), middle + Mathf.Sin(b) * r, side * Mathf.Cos(b) * r));
					}
					mesh.Limb(line, (v, _) => Mathf.Lerp(0.24f, 0.04f, v), 8, 26, (at, normal) => Mossy(at, normal, BoughLook.Silver, 0.7f));
				}
				Fern(leaves, On(gx - 3.4f, side * 3.4f), 1.1f, dice);
				Fern(leaves, On(gx - 2.4f, side * 4.2f), 1.3f, dice);
				Toadstools(mesh, On(gx - 3.6f, side * 4.1f), 1.3f, dice, false);
			}
			Lights.Add(new BoughLight { At = new Vector3(gx - 1.6f, middle, 0f), Glow = BoughGlow.Moon, Reach = 14f });
			Lights.Add(new BoughLight { At = new Vector3(gx + 1.6f, middle, 0f), Glow = BoughGlow.Moon, Reach = 14f });
		}

		/// <summary>The leaf that carries a leaver into the light, its middle at the origin and its tip to +x.</summary>
		public static BoughMesh Leaf()
		{
			var mesh = new BoughMesh();
			Vector3 At(float u, float v, float drop)
			{
				float x = Mathf.Lerp(-1.35f, 1.55f, v), half = 0.82f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v * 0.94f + 0.03f) * 3.14159f), 0.7f), z = (u * 2f - 1f) * half, off = Mathf.Abs(u * 2f - 1f);
				return new Vector3(x, 0.06f + 0.48f * half * off * off + 0.34f * Mathf.Pow(Mathf.Abs(v - 0.45f) * 1.8f, 3f) - 0.03f * Mathf.Abs(Mathf.Cos(v * 28f + off * 5f)) * off - drop, z);
			}
			mesh.Sheet(16, 26, false, (u, v) => At(u, v, 0f), new Vector2(1f, 1.4f), (_, __) => BoughLook.Moss, true);
			mesh.Sheet(16, 26, false, (u, v) => At(u, v, 0.03f), new Vector2(1f, 1.4f), (_, __) => BoughLook.Silver);
			for (int side = -1; side <= 1; side += 2)
			{
				var edge = new Vector3[15];
				for (int k = 0; k <= 14; k++) edge[k] = At(side < 0 ? 0f : 1f, k / 14f, 0.02f);
				mesh.Limb(edge, (_, __) => 0.035f, 5, 28, (_, __) => BoughLook.Silver);
				for (int k = 1; k < 9; k++) mesh.Limb(BoughLook.Silver, 0.018f, 0.006f, 4, 4, At(0.5f, k * 0.1f, 0f), At(0.5f + side * 0.22f, k * 0.1f + 0.05f, -0.005f), At(0.5f + side * 0.46f, k * 0.1f + 0.1f, 0f));
			}
			mesh.Limb(new[] { new Vector3(-1.62f, 0.98f, 0f), new Vector3(-1.72f, 0.62f, 0f), new Vector3(-1.4f, 0.36f, 0f), At(0.5f, 0.3f, 0f), At(0.5f, 0.7f, 0f), At(0.5f, 1f, 0f) }, (v, _) => Mathf.Lerp(0.05f, 0.012f, v), 6, 24, (_, __) => BoughLook.Silver);
			// A seed at its stern, by which it is seen for a boat.
			mesh.Turned(new Vector3(-1.52f, 0.86f, 0f), new[] { new Vector2(0f, -0.16f), new Vector2(0.09f, -0.06f), new Vector2(0.1f, 0.03f), new Vector2(0.03f, 0.12f), new Vector2(0f, 0.13f) }, 10, BoughLook.Glow, Vector2.one, 0, BoughMesh.Cell(BoughGlow.Lantern));
			return mesh;
		}
	}
}
