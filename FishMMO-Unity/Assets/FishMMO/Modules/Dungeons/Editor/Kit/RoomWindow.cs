#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A cell's width of wall between two rooms with a barred opening from the waist up: the style's own wall sawn open, framed
	/// in what the style frames with, the same from both sides. Light and sight go through exactly the opening the dungeon is
	/// reckoned with, so nothing here ever opens beyond it.
	/// </summary>
	internal static class RoomWindow
	{
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Face = DungeonMesher.HalfWall;
		private const float Wide = DungeonMesher.WindowHalfWidth, Low = DungeonMesher.WindowLow, Top = DungeonMesher.WindowTop;
		/// <summary>How far the frame stands into the opening, and how far it lies over the wall round it: just short of the posts.</summary>
		private const float In = 0.1f, Lap = 0.12f;
		private const float Clear = Wide - In, Sill = Low + In, Head = Top - In;
		/// <summary>Where the head of an arched one begins to round.</summary>
		private const float Spring = 2.85f;

		private enum Bars { Iron, Grid, Slats, Poles, Mullions, Tracery, Grown }

		/// <summary>From a built form's finished pieces, all shapes together, two for each shape.</summary>
		public static IEnumerable<KitPiece> All(IReadOnlyList<KitPiece> cut, bool far)
		{
			foreach (KitShape shape in RoomParts.Shapes(cut, DungeonRole.WallLow))
			{
				// The one with a foot and no crown: where a ceiling lies its top is not seen, and where none does a wall goes on.
				List<KitPiece> walls = RoomWalls.Even(RoomParts.Of(cut, shape, DungeonRole.WallLow));
				for (int v = 0; v < 2; v++)
				{
					Bars bars = BarsOf(shape, v);
					Mason m = RoomParts.Begin(SpaceForm.Built, shape, far, DungeonRole.Window, "Window " + bars);
					yield return Window(m, walls[Mathf.Min(v, walls.Count - 1)], bars, Arched(shape, v));
				}
			}
		}

		private static Bars BarsOf(KitShape shape, int variant)
		{
			switch (shape)
			{
				case KitShape.Wood: return variant == 0 ? Bars.Slats : Bars.Poles;
				case KitShape.Metal: return variant == 0 ? Bars.Iron : Bars.Grid;
				case KitShape.Regolith: return variant == 0 ? Bars.Grid : Bars.Iron;
				case KitShape.Adobe: return variant == 0 ? Bars.Poles : Bars.Slats;
				case KitShape.Temple:
				case KitShape.Palace: return variant == 0 ? Bars.Tracery : Bars.Mullions;
				case KitShape.Rough: return variant == 0 ? Bars.Iron : Bars.Mullions;
				case KitShape.Ice:
				case KitShape.Coral:
				case KitShape.LavaTube:
				case KitShape.Basalt:
				case KitShape.Crystal:
				case KitShape.Salt: return variant == 0 ? Bars.Grown : Bars.Mullions;
				default: return variant == 0 ? Bars.Iron : Bars.Tracery;
			}
		}

		private static bool Arched(KitShape shape, int variant)
		{
			switch (shape)
			{
				case KitShape.Temple:
				case KitShape.Palace:
				case KitShape.Adobe:
				case KitShape.LavaTube: return true;
				case KitShape.Usual: return variant == 1;
				default: return false;
			}
		}

		private static KitPiece Window(Mason m, KitPiece wall, Bars bars, bool arched)
		{
			KitCast whole = KitCast.Of(wall).Drop(p => p.z > -0.001f);
			whole.Solid.Clear();
			RoomWalls.Rooted(whole, 0f);
			// Seen from a storey below, up through a hole beside it.
			whole.Close(Vector3.down, -whole.Foot(), Vector3.right, Vector3.back, 0f);
			KitCast left = whole.Copy().Keep(Vector3.right, -Wide), right = whole.Copy().Keep(Vector3.left, -Wide);
			KitCast middle = whole.Copy().Keep(Vector3.right, Wide).Keep(Vector3.left, Wide);
			KitCast under = middle.Copy().Keep(Vector3.up, Low), over = middle.Copy().Keep(Vector3.down, -Top);
			// The frame stands out before what the saw cut, as far as the posts beside it do; what stands out more is closed.
			float proud = Face + 0.03f;
			foreach (KitCast part in new[] { left, right, under, over })
			{
				foreach (KitCast.Side side in part.Seen)
				{
					for (int k = 0; k < 3; k++)
					{
						Vector3 p = side[k].At;
						bool beside = Mathf.Abs(p.x) > Wide - 0.001f && Mathf.Abs(p.x) < Wide + Lap && p.y > Low - Lap && p.y < Top + Lap;
						bool along = Mathf.Abs(p.x) < Wide + 0.001f && (p.y > Low - Lap && p.y < Low + 0.001f || p.y > Top - 0.001f && p.y < Top + Lap);
						proud = beside || along ? Mathf.Max(proud, 0.02f - p.z) : proud;
					}
				}
			}
			proud = Mathf.Min(proud, DungeonMesher.HalfPost - 0.03f);
			left.Close(Vector3.right, -Wide, Vector3.up, Vector3.back, proud);
			right.Close(Vector3.left, -Wide, Vector3.up, Vector3.back, proud);
			under.Close(Vector3.up, Low, Vector3.right, Vector3.back, proud);
			over.Close(Vector3.down, -Top, Vector3.right, Vector3.back, proud);
			KitCast half = new KitCast().Add(left).Add(right).Add(under).Add(over);
			half.Copy().Turn(2).Put(m);
			half.Put(m);
			Frame(m, proud, arched);
			Fill(m, bars);
			// Nothing walks, climbs or shoots through, whatever its bars leave open.
			m.Solid(-Half, Half, 0f, Storey, -Face, Face);
			return m.Piece;
		}

		private static void Frame(Mason m, float proud, bool arched)
		{
			DungeonSurface trim = RoomParts.Cope(m.Piece.Shape);
			const float bevel = 0.025f;
			for (int s = -1; s <= 1; s += 2)
			{
				float a = s < 0 ? -Wide - Lap : Clear, b = s < 0 ? -Clear : Wide + Lap;
				m.Block(trim, new Vector3(a, Sill, -proud), new Vector3(b, Head, proud), bevel, Mason.Faces.All & ~(Mason.Faces.Below | Mason.Faces.Over));
			}
			// Its sill stands out a little under the rest, its head goes from side to side over it.
			m.Block(trim, new Vector3(-Wide - Lap, Low - Lap, -proud - 0.025f), new Vector3(Wide + Lap, Sill, proud + 0.025f), bevel);
			m.Block(trim, new Vector3(-Wide - Lap, Head, -proud), new Vector3(Wide + Lap, Top + Lap, proud), bevel);
			if (!arched)
			{
				return;
			}
			float w = proud - 0.03f, rise = Head - Spring;
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, Clear, Spring, rise), q = KitShapes.Arch(i + 1, Clear, Spring, rise);
				const float into = Head + 0.03f;
				for (int s = -1; s <= 1; s += 2)
				{
					m.Face(trim, Vector3.forward * s, Vector3.right, new Vector3(p.x, p.y, s * w), new Vector3(q.x, q.y, s * w), new Vector3(q.x, into, s * w), new Vector3(p.x, into, s * w));
				}
				m.Facet(trim, new Vector3(-(p.x + q.x), -1f, 0f), new Vector3(q.x - p.x, q.y - p.y, 0f), new Vector3(p.x, p.y, -w), new Vector3(q.x, q.y, -w), new Vector3(q.x, q.y, w), new Vector3(p.x, p.y, w));
			}
		}

		// ── What closes it ────────────────────────────────────────────

		/// <summary>So many uprights with even gaps between, none of them wide enough for a body.</summary>
		private static float At(int i, int count) => -Clear + (i + 1) * 2f * Clear / (count + 1);

		private static void Fill(Mason m, Bars bars)
		{
			const float foot = Sill - 0.03f, head = Head + 0.03f, tall = head - foot;
			const Mason.Faces round = Mason.Faces.All & ~(Mason.Faces.Below | Mason.Faces.Over), across = Mason.Faces.All & ~(Mason.Faces.Left | Mason.Faces.Right);
			DungeonSurface trim = RoomParts.Cope(m.Piece.Shape), wood = DungeonSurface.Wood, iron = DungeonSurface.Iron;
			void Uprights(DungeonSurface surface, int count, float wide, float deep, float bevel)
			{
				for (int i = 0; i < count; i++)
				{
					float x = At(i, count);
					m.Block(surface, new Vector3(x - wide * 0.5f, foot, -deep * 0.5f), new Vector3(x + wide * 0.5f, head, deep * 0.5f), bevel, round);
				}
			}
			void Across(DungeonSurface surface, float y, float wide, float deep, float bevel)
			{
				m.Block(surface, new Vector3(-Clear - 0.03f, y - wide * 0.5f, -deep * 0.5f), new Vector3(Clear + 0.03f, y + wide * 0.5f, deep * 0.5f), bevel, across);
			}
			void Rods(DungeonSurface surface, int count, float r, int sides)
			{
				for (int i = 0; i < count; i++)
				{
					m.Turn(surface, new Vector3(At(i, count), foot, 0f), new[] { new Vector2(r, 0f), new Vector2(r, tall) }, m.Far ? 3 : sides, smooth: true);
				}
			}
			switch (bars)
			{
				case Bars.Iron:
					Rods(iron, 9, 0.026f, 6);
					Across(iron, 1.75f, 0.07f, 0.075f, 0.01f);
					Across(iron, 2.95f, 0.07f, 0.075f, 0.01f);
					break;
				case Bars.Grid:
					Uprights(iron, 7, 0.07f, 0.03f, 0.008f);
					for (int i = 1; i <= 4; i++)
					{
						Across(iron, Mathf.Lerp(Sill, Head, i / 5f), 0.07f, 0.05f, 0.008f);
					}
					break;
				case Bars.Slats:
					Uprights(wood, 9, 0.16f, 0.06f, 0.015f);
					Across(wood, 1.6f, 0.14f, 0.13f, 0.015f);
					Across(wood, 2.75f, 0.14f, 0.13f, 0.015f);
					break;
				case Bars.Poles:
					Rods(wood, 8, 0.055f, 7);
					Across(wood, 2.2f, 0.1f, 0.14f, 0.02f);
					break;
				case Bars.Mullions:
					Uprights(trim, 5, 0.15f, 0.26f, 0.045f);
					Across(trim, 2.45f, 0.13f, 0.22f, 0.04f);
					break;
				case Bars.Tracery:
					const int lights = 6;
					Uprights(trim, lights - 1, 0.12f, 0.22f, 0.035f);
					// A pointed head to each of the lights.
					for (int i = 0; i < lights; i++)
					{
						float a = At(i - 1, lights - 1), b = At(i, lights - 1), top = (a + b) * 0.5f;
						const float from = 2.35f, to = 2.8f;
						for (int s = 0; s < 2; s++)
						{
							// Drawn through from side to side, so it is seen from both rooms.
							BuiltFrames.Rail(m, trim, new Vector3(s == 0 ? a : b, from, 0f), new Vector3(top, to, 0f), Vector3.back, 0.09f, -0.08f, 0.08f, Mason.Faces.Front | Mason.Faces.Back | Mason.Faces.Below | Mason.Faces.Over, 0.02f);
						}
						m.Block(trim, new Vector3(top - 0.045f, to - 0.03f, -0.08f), new Vector3(top + 0.045f, head, 0.08f), 0.02f, round);
					}
					break;
				default:
					// Grown together from sill to head, no two alike.
					const int count = 6;
					for (int i = 0; i < count; i++)
					{
						float r = m.Random.Range(0.08f, 0.12f), waist = m.Random.Range(0.3f, 0.7f) * tall, x = At(i, count) + m.Random.Range(-0.05f, 0.05f);
						m.Turn(trim, new Vector3(x, foot, m.Random.Range(-0.04f, 0.04f)), m.Far
							? new[] { new Vector2(r * 1.4f, 0f), new Vector2(r, tall) }
							: new[] { new Vector2(r * 2f, 0f), new Vector2(r * 1.2f, tall * 0.16f), new Vector2(r * 0.7f, waist), new Vector2(r * 1.15f, tall * 0.86f), new Vector2(r * 1.9f, tall) }, m.Far ? 4 : 6, twist: m.Random.Range(0f, 1f));
					}
					break;
			}
		}
	}
}
#endif
