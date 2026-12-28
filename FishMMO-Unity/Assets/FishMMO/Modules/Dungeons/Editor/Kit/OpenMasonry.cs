#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Open ground between walls somebody built: courts, cloisters and halls without a roof. Two storeys of laid stone with a
	/// strip of pilaster at each end, a string between the storeys and merlons on top, as many of them as time has left.
	/// </summary>
	/// <remarks>
	/// They meet each other, and rock, on the line all rock meets on (<see cref="RockProfile.Wall"/>): the wall's face bends
	/// into it over the last hand's breadth, in the slot beside the pilaster.
	/// </remarks>
	internal static partial class OpenCliffs
	{
		private const float Laid = 0.5f, Turn = 2.3f, Pilaster = 2.08f;

		public static IEnumerable<KitPiece> Walls(bool far)
		{
			for (int v = 0; v < 4; v++)
			{
				yield return Standing(far, v, false);
			}
			for (int v = 0; v < 2; v++)
			{
				yield return Standing(far, v == 0 ? 0 : 3, true);
			}
			foreach (bool bank in new[] { false, true })
			{
				yield return Gate(far, false, bank);
				yield return Gate(far, true, bank);
			}
			yield return Quoin(far, false);
			yield return Quoin(far, true);
			yield return OpenGround.HewnStair(far, true);
		}

		// ── What all of them have ─────────────────────────────────────

		/// <summary>The bends at both ends, the pilasters over their joints, the head, and the merlons left on it.</summary>
		private static void Ends(Mason m, DungeonRandom random, float top, float left)
		{
			int by = m.Far ? 2 : 1, rows = Mathf.RoundToInt(top / Step) / by;
			// A terrace's wall may stand on another one's head, over whoever looks up at it.
			Mason.Faces seen = top > Storey ? Mason.Faces.Front | Mason.Faces.Sides | Mason.Faces.Over : All & ~Mason.Faces.Back;
			for (int s = -1; s <= 1; s += 2)
			{
				Vector3 P(int i, int j) => new Vector3(s * (i == 0 ? Half : Turn), j * by * Step, i == 0 ? -RockProfile.Wall(j * by * Step) : -Laid);
				m.Sheet(Wall, 1, rows, P, (i, j) => new Vector2(P(i, j).x, P(i, j).y), Vector3.back, (i, j) => i == 0 ? new Vector3(0f, -RockProfile.WallSlope(j * by * Step), -1f).normalized : Vector3.back);
				float x = s * (Pilaster + 0.17f);
				m.Block(Trim, new Vector3(x - 0.17f, 0f, -Laid - 0.1f), new Vector3(x + 0.17f, top + 0.05f, -0.4f), 0.03f, seen);
				if (!m.Far)
				{
					m.Block(Trim, new Vector3(x - 0.21f, 0f, -Laid - 0.16f), new Vector3(x + 0.21f, 0.5f, -Laid), 0.03f, seen);
				}
			}
			float edge = -RockProfile.Wall(top);
			m.Face(Ground, Vector3.up, Vector3.right, new Vector3(-Half, top, edge), new Vector3(-Turn, top, -Laid), new Vector3(Turn, top, -Laid), new Vector3(Half, top, edge), new Vector3(Half, top, 0f), new Vector3(-Half, top, 0f));
			// Under the head: what throws the rain off the face.
			m.Moulding(Trim, -Pilaster, Pilaster, new[] { new Vector2(-Laid, top - 0.34f), new Vector2(-Laid - 0.12f, top - 0.18f), new Vector2(-Laid - 0.12f, top), new Vector2(-0.36f, top) });
			for (int i = 0; i < 4; i++)
			{
				float x = -1.8f + i * 1.2f, high = 0.52f * (random.Chance(left) ? 1f : random.Range(0f, 0.7f));
				if (high < 0.12f)
				{
					continue;
				}
				m.Block(Trim, new Vector3(x - 0.38f, top, -Laid - 0.1f), new Vector3(x + 0.38f, top + high, -0.3f), 0.035f, All & ~Mason.Faces.Below & ~(m.Far && top > Storey ? Mason.Faces.Back : 0));
			}
		}

		/// <summary>The plinth, and the string where the lower storey ends.</summary>
		private static void Lines(Mason m, float top, float from, float to)
		{
			m.Moulding(Trim, from, to, new[] { new Vector2(-Laid - 0.12f, 0f), new Vector2(-Laid - 0.12f, 0.36f), new Vector2(-Laid, 0.5f) }, m.Far || from > -Pilaster, m.Far || to < Pilaster);
			if (top <= Storey)
			{
				m.Face(Trim, Vector3.down, Vector3.right, new Vector3(from, 0f, -Laid - 0.12f), new Vector3(to, 0f, -Laid - 0.12f), new Vector3(to, 0f, -0.4f), new Vector3(from, 0f, -0.4f));
			}
			if (top > Storey && from <= -Pilaster)
			{
				m.Moulding(Trim, -Pilaster, Pilaster, m.Far
					? new[] { new Vector2(-Laid - 0.06f, Storey - 0.1f), new Vector2(-Laid - 0.06f, Storey + 0.1f) }
					: new[] { new Vector2(-Laid, Storey - 0.16f), new Vector2(-Laid - 0.1f, Storey - 0.06f), new Vector2(-Laid - 0.1f, Storey + 0.05f), new Vector2(-Laid, Storey + 0.14f) }, !m.Far, !m.Far);
			}
		}

		/// <summary>A net as flat as the wall, for what lies against it and hangs over it.</summary>
		private static OpenRelief Even(float top)
		{
			var relief = new OpenRelief(KitShape.Usual, 0, top, true, 1);
			for (int j = 0; j <= relief.Rows; j++)
			{
				for (int i = 1; i < OpenRelief.Columns; i++)
				{
					relief.At[i, j] = new Vector3(i * Step - Half, j * Step, -Laid);
				}
			}
			return relief;
		}

		// ── Walls ─────────────────────────────────────────────────────

		private static KitPiece Standing(bool far, int variant, bool bank)
		{
			string[] names = { "Plain", "Windows", "Buttress", "Ruined" };
			float top = bank ? Storey : Storey * 2f, left = variant == 3 ? 0.1f : 0.8f;
			Mason m = Begin(far, bank ? DungeonRole.OpenBank : DungeonRole.OpenWall, KitShape.Masonry, (bank ? "Terrace Wall " : "Court Wall ") + names[variant], variant == 2 ? 0.6f : 1f, variant == 3 ? 0.9f : -0.2f);
			m.Piece.Flat = variant != 2;
			var random = new DungeonRandom(SeedOf(m.Piece.Name));
			var holes = new List<Rect>();
			if (variant == 1 && !bank)
			{
				holes.Add(Rect.MinMaxRect(-1.6f, 5.9f, -0.55f, 8.5f));
				holes.Add(Rect.MinMaxRect(0.55f, 5.9f, 1.6f, 8.5f));
			}
			else if (variant == 3)
			{
				// Stones gone, on the courses.
				for (int i = 0; i < (bank ? 2 : 4); i++)
				{
					float x = random.Range(0.75f, 1.3f) * ((i & 1) == 0 ? -1f : 1f), y = (bank ? 2f : 1.875f) + i * (bank ? 1.25f : 1.875f), w = random.Range(0.25f, 0.5f);
					holes.Add(Rect.MinMaxRect(x - w, y, x + w, y + 0.625f));
				}
			}
			m.Plane(Wall, -Turn, Turn, 0f, top, -Laid, m.Far ? null : holes);
			foreach (Rect hole in holes)
			{
				if (m.Far)
				{
					m.Plane(Rubble, hole.xMin, hole.xMax, hole.yMin, hole.yMax, -Laid - 0.004f);
					continue;
				}
				m.Pocket(variant == 1 ? Trim : Rubble, variant == 1 ? Wall : Rubble, hole, -Laid, variant == 1 ? 0.24f : 0.16f);
				if (variant == 1)
				{
					// A sill under it, a round head over it, and a bar of stone up its middle.
					float middle = hole.center.x, r = hole.width * 0.5f;
					m.Block(Trim, new Vector3(hole.xMin - 0.12f, hole.yMin - 0.16f, -Laid - 0.13f), new Vector3(hole.xMax + 0.12f, hole.yMin, -Laid), 0.02f, All & ~Mason.Faces.Back);
					m.Block(Trim, new Vector3(middle - 0.055f, hole.yMin, -Laid + 0.04f), new Vector3(middle + 0.055f, hole.yMax, -Laid + 0.2f), 0f, Mason.Faces.Front | Mason.Faces.Sides);
					for (int s = -1; s <= 1; s += 2)
					{
						var corner = new Vector3(middle + s * r, hole.yMax, -Laid + 0.03f);
						Vector3 last = corner + Vector3.down * r;
						for (int i = 1; i <= 3; i++)
						{
							float a = i * Mathf.PI / 6f;
							var next = new Vector3(middle + s * r * Mathf.Cos(a), hole.yMax - r + r * Mathf.Sin(a), corner.z);
							m.Facet(Trim, Vector3.back, Vector3.right, corner, last, next);
							m.Facet(Trim, new Vector3(-s, -1f, 0f), Vector3.forward, last, next, next + Vector3.forward * 0.21f, last + Vector3.forward * 0.21f);
							last = next;
						}
						m.Boss(Trim, s < 0 ? hole.xMin - 0.2f : hole.xMax, s < 0 ? hole.xMin : hole.xMax + 0.2f, hole.yMin, hole.yMax, -Laid, 0.05f, 0.02f);
					}
					m.Boss(Trim, hole.xMin - 0.2f, hole.xMax + 0.2f, hole.yMax, hole.yMax + 0.24f, -Laid, 0.07f, 0.03f);
				}
			}
			Lines(m, top, -Pilaster, Pilaster);
			if (variant == 2)
			{
				// Three steps up, each set back under a slope.
				float y = 0f;
				for (int i = 0; i < 3; i++)
				{
					float w = 0.62f - i * 0.08f, proud = 0.62f - i * 0.18f, next = top * (i == 0 ? 0.3f : i == 1 ? 0.6f : 0.86f);
					m.Block(Trim, new Vector3(-w, y, -Laid - proud), new Vector3(w, next, -Laid), 0.03f, Mason.Faces.Front | Mason.Faces.Sides);
					m.Moulding(Trim, -w - 0.04f, w + 0.04f, new[] { new Vector2(-Laid - proud, next), new Vector2(-Laid - proud - 0.05f, next + 0.05f), new Vector2(-Laid - Mathf.Max(0f, proud - 0.18f), next + 0.36f) }, true, true);
					// The slope is wider than what it lies on.
					m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-w - 0.04f, next, -Laid - proud), new Vector3(w + 0.04f, next, -Laid - proud), new Vector3(w + 0.04f, next, -Laid), new Vector3(-w - 0.04f, next, -Laid));
					m.Solid(-w, w, y, next, -Laid - proud, -Laid);
					y = next;
				}
			}
			Ends(m, random, top, left);
			OpenRelief even = Even(top);
			Drift(m, random, even, variant == 3 ? Rubble : Ground, 0.2f, 0.34f, 0.82f, x => variant != 2 || Mathf.Abs(x) > 0.8f);
			if (variant == 3)
			{
				float from = random.Range(-1.9f, -1f), to = random.Range(0.4f, 1.9f);
				Brow(m, random, even, from, to, top + 0.03f, 0.24f, 0.7f, 0.82f);
				// A terrace may stand on a wall's head, where they would hang in the air.
				for (int i = 0; i < 4 && !bank; i++)
				{
					float size = random.Range(0.26f, 0.42f);
					m.Lump(Rubble, new Vector3(random.Range(-1.9f, 1.9f), size * 0.2f, -0.57f), size, 0.8f);
				}
			}
			m.Solid(-Half, Half, 0f, top, -Stop, 0f);
			return m.Piece;
		}

		/// <summary>A way through the wall in a frame of long and short stones.</summary>
		private static KitPiece Gate(bool far, bool door, bool bank)
		{
			float half = door ? DungeonMesher.DoorHalfWidth : DungeonMesher.ArchHalfWidth, spring = door ? DungeonMesher.DoorSpring : DungeonMesher.ArchSpring, rise = door ? DungeonMesher.DoorRise : DungeonMesher.ArchRise, top = bank ? Storey : Storey * 2f;
			Mason m = Begin(far, bank ? door ? DungeonRole.OpenBankDoor : DungeonRole.OpenBankArch : door ? DungeonRole.OpenDoor : DungeonRole.OpenArch, KitShape.Masonry, (bank ? "Terrace " : "Court ") + (door ? "Door" : "Gate"));
			m.Piece.Flat = false;
			var random = new DungeonRandom(SeedOf(m.Piece.Name));
			m.Plane(Wall, -Turn, -half, 0f, Storey, -Laid);
			m.Plane(Wall, half, Turn, 0f, Storey, -Laid);
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, half, spring, rise), q = KitShapes.Arch(i + 1, half, spring, rise);
				m.Face(Wall, Vector3.back, Vector3.right, new Vector3(p.x, p.y, -Laid), new Vector3(q.x, q.y, -Laid), new Vector3(q.x, Storey, -Laid), new Vector3(p.x, Storey, -Laid));
			}
			m.Plane(Wall, -Turn, Turn, Storey, top, -Laid);
			int jamb = m.Far ? 2 : 4;
			Portal(m, Line(half, spring, rise, jamb), jamb, half, spring, rise);
			Lines(m, top, -Pilaster, -half - 0.6f);
			Lines(m, top, half + 0.6f, Pilaster);
			if (!bank)
			{
				// The string runs over the frame, and over it is a panel whose carving is long gone.
				m.Moulding(Trim, -Pilaster, Pilaster, new[] { new Vector2(-Laid, Storey - 0.16f), new Vector2(-Laid - 0.1f, Storey - 0.06f), new Vector2(-Laid - 0.1f, Storey + 0.05f), new Vector2(-Laid, Storey + 0.14f) });
				m.Boss(Trim, -0.85f, 0.85f, Storey + 0.75f, Storey + 2.1f, -Laid, 0.09f, 0.05f);
				m.Boss(Wall, -0.62f, 0.62f, Storey + 0.98f, Storey + 1.87f, -Laid - 0.09f, 0.04f, 0.16f);
			}
			Ends(m, random, top, 0.85f);
			Pierced(m, top, half, spring, rise);
			return m.Piece;
		}

		/// <summary>The corner of two such walls, its long and short stones taking turns.</summary>
		private static KitPiece Quoin(bool far, bool bank)
		{
			float top = bank ? Storey : Storey * 2f;
			Mason m = Begin(far, bank ? DungeonRole.OpenBankPost : DungeonRole.OpenPost, KitShape.Masonry, bank ? "Terrace Corner" : "Court Corner");
			const float deep = 0.58f, bend = 0.16f;
			int by = m.Far ? 2 : 1, rows = Mathf.RoundToInt(top / Step) / by;
			Vector3 P(int i, int j)
			{
				float y = j * by * Step, d = RockProfile.Wall(y);
				if (m.Far)
				{
					return i == 0 ? new Vector3(0f, y, -d) : i == 1 ? new Vector3(-deep, y, -deep) : new Vector3(-d, y, 0f);
				}
				return i == 0 ? new Vector3(0f, y, -d) : i == 1 ? new Vector3(-bend, y, -deep) : i == 2 ? new Vector3(-deep, y, -deep) : i == 3 ? new Vector3(-deep, y, -bend) : new Vector3(-d, y, 0f);
			}
			int sides = m.Far ? 2 : 4;
			m.Sheet(Wall, sides, rows, P, (i, j) => new Vector2(P(i, j).x - P(i, j).z - deep, P(i, j).y), new Vector3(-1f, 0f, -1f), (i, j) =>
			{
				float s = -RockProfile.WallSlope(j * by * Step);
				return i == 0 ? new Vector3(0f, s, -1f).normalized : i == sides ? new Vector3(-1f, s, 0f).normalized : Vector3.zero;
			}, crease: 40f);
			float high = 0.625f;
			for (int k = 0; k * high < top - 0.4f && !m.Far; k++)
			{
				float x = (k & 1) == 0 ? -0.12f : -0.3f, z = (k & 1) == 0 ? -0.3f : -0.12f;
				m.Block(Trim, new Vector3(-deep - 0.045f, k * high + 0.01f, -deep - 0.045f), new Vector3(x, (k + 1) * high - 0.01f, z), 0f, All);
			}
			m.Block(Trim, new Vector3(-deep - 0.1f, 0f, -deep - 0.1f), new Vector3(-0.02f, 0.5f, -0.02f), 0.03f, bank ? All : All & ~Mason.Faces.Below);
			m.Block(Trim, new Vector3(-deep - 0.1f, top - 0.2f, -deep - 0.1f), new Vector3(-0.02f, top + 0.5f, -0.02f), 0.04f, All);
			var head = new Vector3[sides + 2];
			for (int i = 0; i <= sides; i++)
			{
				head[i] = P(i, rows);
			}
			head[sides + 1] = new Vector3(0f, top, 0f);
			m.Face(Ground, Vector3.up, Vector3.right, head);
			m.Solid(-0.55f, 0f, 0f, top, -0.55f, 0f);
			return m.Piece;
		}
	}
}
#endif
