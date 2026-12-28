#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A cave of something else than broken rock: how its walls, roofs and pillars stand, as reliefs, and what grows on them.
	/// The pieces themselves are put up as those of the usual rock are, so all of them meet on the same lines.
	/// </summary>
	internal abstract class CaveShape
	{
		public abstract KitShape Shape { get; }
		/// <summary>What the names of its pieces begin with.</summary>
		public abstract string Name { get; }
		/// <summary>Degrees past which an edge stays sharp: ice and dripstone are round, columns and cubes are not.</summary>
		public virtual float Crease => 50f;

		/// <summary>Its walls by name; the first <see cref="FlatWalls"/> of them are even enough for torches and furniture.</summary>
		public abstract string[] Walls { get; }
		public virtual int FlatWalls => 2;
		public virtual string[] Roofs => Array.Empty<string>();
		public virtual string[] Grounds => Array.Empty<string>();
		public virtual int Pillars => 1;
		public virtual bool Openings => true;
		public virtual int RoofTriangles => 84;
		public virtual int WallTriangles(int kind) => kind < FlatWalls ? 130 : 150;

		/// <summary>How far a wall stands out of the even line, metres, at a place on it.</summary>
		public abstract float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height);
		/// <summary>How far the face stands out where a wall of <see cref="Wall"/> is put together from things standing before it.</summary>
		public virtual float Behind(int kind, float x, float y, int seed, in BuiltWalls.Height height) => Wall(kind, x, y, seed, height);
		/// <summary>The same for the wall round an opening and for a corner.</summary>
		public virtual float Plain(float x, float y, int seed, in BuiltWalls.Height height) => Wall(0, x, y, seed, height);
		/// <summary>How far a roof rises over the even line, or hangs under it.</summary>
		public virtual float Roof(int kind, float x, float z, int seed) => 0f;
		public virtual float Ground(int kind, float x, float z, int seed) => 0f;
		/// <summary>A pillar's radius by the metres round it, 3.6 in all, and the height.</summary>
		public virtual float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height) => 0.55f;
		public virtual int PillarSides => 8;
		public virtual DungeonSurface PillarSurface => DungeonSurface.Wall;

		/// <summary>Puts on a wall what grows there. <paramref name="on"/> is the place on its face by x and y.</summary>
		public virtual void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
		}

		/// <summary>Beside an opening; the opening itself is never narrowed.</summary>
		public virtual void DressMouth(Mason m, float half, int seed, in BuiltWalls.Height height)
		{
		}

		/// <summary>A corner stands out along the way (-1, 0, -1), and is about 0.55 m deep.</summary>
		public virtual void DressPost(Mason m, in BuiltWalls.Height height)
		{
		}

		public virtual void DressGround(Mason m, int kind)
		{
		}

		public virtual void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
		}

		public virtual void DressPillar(Mason m, int kind, in BuiltWalls.Height height)
		{
		}
	}

	/// <summary>Cuts the pieces of the cave's other shapes: only those that would not look right in the usual rock.</summary>
	internal static class CaveShapes
	{
		private const float Mount = 0.5f, Stand = 0.7f;

		private static readonly CaveShape[] Known = { new CaveIce(), new CaveCoral(), new CaveKarst(), new CaveCrystal(), new CaveBasalt(), new CaveLava(), new CaveSalt(), new CaveRegolith() };

		public static IEnumerable<KitPiece> All(bool far)
		{
			foreach (CaveShape shape in Known)
			{
				for (int h = 0; h < 4; h++)
				{
					var height = new BuiltWalls.Height(h);
					for (int k = 0; k < shape.Walls.Length; k++)
					{
						yield return Face(far, shape, height, k);
					}
					if (shape.Openings)
					{
						yield return Mouth(far, shape, DungeonRole.Arch, height);
						yield return Mouth(far, shape, DungeonRole.Door, height);
						yield return Mouth(far, shape, DungeonRole.Secret, height);
						yield return Post(far, shape, height);
					}
					for (int k = 0; k < shape.Pillars; k++)
					{
						yield return Pillar(far, shape, height, k);
					}
				}
				for (int k = 0; k < shape.Roofs.Length; k++)
				{
					yield return Roof(far, shape, k);
				}
				for (int k = 0; k < shape.Grounds.Length; k++)
				{
					yield return Ground(far, shape, k);
				}
			}
		}

		private static KitPiece Face(bool far, CaveShape shape, BuiltWalls.Height height, int kind)
		{
			bool flat = kind < shape.FlatWalls;
			Mason m = CaveWalls.Begin(far, DungeonRole.Wall + height.Index, $"{shape.Name} Wall {shape.Walls[kind]} {height.Name}", 1f, 0f, shape.Shape);
			m.Piece.Flat = flat;
			int seed = 1040 + kind * 17 + height.Index * 5;
			float Depth(float x, float y) => Held(x, y, shape.Wall(kind, x, y, seed, height));
			float Held(float x, float y, float relief)
			{
				float depth = CaveRock.Even(x, y, height, far) + CaveRock.Loose(x, y, height) * (relief + CaveWalls.Lean(y, height));
				if (flat)
				{
					depth = Mathf.Lerp(Mathf.Min(depth, Mathf.Lerp(Stand - 0.01f, 0.81f, CaveRock.Smooth(2.2f, 2.8f, y))), Mount, CaveRock.Patch(x, y, 0f, 1.85f, 0.48f, 0.67f, 0.3f));
				}
				return Mathf.Clamp(depth, flat ? 0.24f : 0.16f, 1.2f);
			}
			CaveWalls.Raise(m, height, (x, y) => Held(x, y, far ? shape.Wall(kind, x, y, seed, height) : shape.Behind(kind, x, y, seed, height)), shape.WallTriangles(kind), shape.Crease, flat ? CaveWalls.Hung : (Func<float, float, float>)null, Depth);
			shape.DressWall(m, kind, seed, height, (x, y) => new Vector3(x, y, -Depth(x, y)));
			return m.Piece;
		}

		private static KitPiece Mouth(bool far, CaveShape shape, DungeonRole role, BuiltWalls.Height height)
		{
			bool arch = role == DungeonRole.Arch, secret = role == DungeonRole.Secret;
			float half = arch ? DungeonMesher.ArchHalfWidth : DungeonMesher.DoorHalfWidth, spring = arch ? DungeonMesher.ArchSpring : DungeonMesher.DoorSpring, rise = arch ? DungeonMesher.ArchRise : DungeonMesher.DoorRise;
			Mason m = CaveWalls.Begin(far, role + height.Index, $"{shape.Name} {role} {height.Name}", 1f, 0f, shape.Shape);
			int seed = 1300 + (int)role + height.Index * 7;
			CaveWalls.Pierce(m, height, half, spring, rise, (x, y, away) =>
			{
				float depth = CaveRock.Even(x, y, height, far) + CaveRock.Loose(x, y, height) * (shape.Plain(x, y, seed, height) + CaveWalls.Lean(y, height));
				if (!arch)
				{
					// Where a lever hangs beside a door, and the sign over it.
					depth = Mathf.Lerp(depth, Mount, CaveRock.Patch(Mathf.Abs(x), y, 1.78f, 1.25f, 0.16f, 0.36f, 0.3f));
					depth = secret ? depth : Mathf.Lerp(depth, CaveWalls.Sign, CaveRock.Patch(x, y, 0f, 3.86f, 0.3f, 0.26f, 0.5f));
				}
				float t = Mathf.Min(1f, away / 0.42f), round = secret ? CaveRock.Smooth(0f, 0.16f, away) : Mathf.Sqrt(1f - (1f - t) * (1f - t));
				return Mathf.Lerp(DungeonMesher.HalfWall, Mathf.Clamp(depth, 0.32f, 1.1f), round);
			}, arch ? 140 : 150, shape.Crease);
			shape.DressMouth(m, half, seed, height);
			return m.Piece;
		}

		private static KitPiece Post(bool far, CaveShape shape, BuiltWalls.Height height)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Post + height.Index, $"{shape.Name} Corner {height.Name}", 1f, 0f, shape.Shape);
			int seed = 1610 + height.Index;
			CavePosts.Bend(m, height, (s, y) => 0.8f * shape.Plain(s * 1.5f, y, seed, height) + 0.6f * CaveWalls.Lean(y, height), 56, shape.Crease);
			shape.DressPost(m, height);
			return m.Piece;
		}

		private static KitPiece Pillar(bool far, CaveShape shape, BuiltWalls.Height height, int kind)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Pillar + height.Index, $"{shape.Name} Pillar {kind + 1} {height.Name}", 1f, 0f, shape.Shape);
			int seed = 1640 + kind * 9;
			CavePosts.Shaft(m, height, (u, y) => shape.Pillar(kind, u, y, seed, height), 120, shape.Crease, shape.PillarSurface, 0.5f, shape.PillarSides);
			shape.DressPillar(m, kind, height);
			return m.Piece;
		}

		private static KitPiece Roof(bool far, CaveShape shape, int kind)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Ceiling, $"{shape.Name} Ceiling {shape.Roofs[kind]}", 1f, 0f, shape.Shape);
			int seed = 1900 + kind * 19;
			float Relief(float x, float z) => shape.Roof(kind, x, z, seed);
			CaveFloors.Vault(m, Relief, shape.RoofTriangles, shape.Crease);
			shape.DressRoof(m, kind, (x, z) => new Vector3(x, CaveFloors.Over(Relief, x, z, far), z));
			return m.Piece;
		}

		private static KitPiece Ground(bool far, CaveShape shape, int kind)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Floor, $"{shape.Name} Floor {shape.Grounds[kind]}", 1f, 0f, shape.Shape);
			int seed = 1700 + kind * 11;
			CaveFloors.Spread(m, (x, z) => shape.Ground(kind, x, z, seed), 64, shape.Crease);
			shape.DressGround(m, kind);
			return m.Piece;
		}

		// ── What the shapes are made of ───────────────────────────────

		/// <summary>Hollows side by side as wind and water leave them, 0 in the middle of one and 1 on the ridge between two.</summary>
		public static float Dishes(float x, float y, float wide, float tall, int seed)
		{
			float u = x / wide + 20f, v = y / tall + 20f, best = 9f, next = 9f;
			int iu = Mathf.FloorToInt(u), iv = Mathf.FloorToInt(v);
			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					float px = iu + i + 0.2f + 0.6f * CaveRock.Hash(iu + i, iv + j, seed), py = iv + j + 0.2f + 0.6f * CaveRock.Hash(iu + i, iv + j, seed + 1);
					float d = (px - u) * (px - u) + (py - v) * (py - v);
					if (d < best)
					{
						next = best;
						best = d;
					}
					else if (d < next)
					{
						next = d;
					}
				}
			}
			// Wide and round within, sharp where it meets the next.
			float ridge = Mathf.Clamp01(1f - 1.05f * (Mathf.Sqrt(next) - Mathf.Sqrt(best)));
			return ridge * Mathf.Sqrt(ridge);
		}

		/// <summary>Heads side by side, round and of all sizes, 0 between them.</summary>
		public static float Heads(float x, float y, float size, int seed)
		{
			float u = x / size + 20f, v = y / size + 20f, most = 0f;
			int iu = Mathf.FloorToInt(u), iv = Mathf.FloorToInt(v);
			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					float px = iu + i + 0.2f + 0.6f * CaveRock.Hash(iu + i, iv + j, seed), py = iv + j + 0.2f + 0.6f * CaveRock.Hash(iu + i, iv + j, seed + 1), r = 0.45f + 0.42f * CaveRock.Hash(iu + i, iv + j, seed + 2);
					float d = ((px - u) * (px - u) + (py - v) * (py - v)) / (r * r);
					most = d < 1f ? Mathf.Max(most, (0.55f + 0.5f * r) * Mathf.Sqrt(1f - d)) : most;
				}
			}
			return most;
		}

		/// <summary>Folds that run down a wall as water does, 0 to 1, each round in front and sharp between it and the next.</summary>
		public static float Folds(float x, float y, float wide, int seed)
		{
			float u = x / wide + 0.5f * CaveRock.Noise(x * 0.6f, y * 0.35f, seed) + 0.12f * Mathf.Sin(y * 1.3f + seed), t = u - Mathf.Floor(u);
			return Mathf.Sqrt(Mathf.Max(0f, 1f - (2f * t - 1f) * (2f * t - 1f))) * (0.6f + 0.4f * CaveRock.Hash(Mathf.FloorToInt(u), 3, seed));
		}

		/// <summary>Steps of the fine net: what is cut along them keeps its edges when it is thinned out.</summary>
		public static int Net(float x) => Mathf.RoundToInt(x / CaveRock.Fine);
	}
}
#endif
