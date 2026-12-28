using System;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>How square and eight-sided towers of fortress masonry are put together: walls, corners, tops, floors and the stairs between them.</summary>
	/// <remarks>
	/// Everything is given by the line of the walls, as <see cref="StructureBuild.Room"/> does: a room of n cells is n × 2 m
	/// inside, and the masonry stands <see cref="Out"/> further out.
	/// </remarks>
	internal static class TowersMasonry
	{
		/// <summary>From the line of a wall to its outer face, and to the edge of the foot it stands on.</summary>
		internal const float Out = TowersParts.KeepOut, Foot = Out + 0.24f, High = StructureBuild.High, Cell = StructureBuild.Cell;

		/// <summary>
		/// Fortress walls along a line, a letter for every 2 m, left to right as seen from inside: <c>#</c> wall, <c>s</c> slit,
		/// <c>w</c> window, <c>D</c> door, <c>GG</c> gateway, <c>b</c> belfry arch, <c>.</c> nothing.
		/// </summary>
		internal static void Thick(this StructureBuild b, Vector3 from, Vector3 to, string pattern)
		{
			Vector3 along = to - from, step = along * (1f / pattern.Length);
			float yaw = StructureMath.YawAlong(along), stretch = StructureMath.Length(step) / Cell;
			var scale = new Vector3(stretch, 1f, 1f);
			for (int i = 0; i < pattern.Length; i++)
			{
				Vector3 at = from + step * (i + 0.5f);
				switch (pattern[i])
				{
					case '#': b.Add(TowersPart.KeepWall, at, yaw, Facing.Any, scale); break;
					case 's': b.Add(TowersPart.KeepSlit, at, yaw, Facing.Any, scale); break;
					case 'w': b.Add(TowersPart.KeepWindow, at, yaw, Facing.Any, scale); break;
					case 'b': b.Add(TowersPart.BelfryArch, at, yaw, Facing.Any, scale); break;
					case 'D':
						b.Add(TowersPart.KeepDoor, at, yaw, Facing.Any, scale);
						b.Door(PieceRole.DoorLeaf, at + StructureMath.Turn(new Vector3(-StructureMeasures.DoorWidth * 0.5f * stretch, 0f, 0.42f), yaw), yaw, 100f, scale);
						break;
					case 'G':
						b.Add(TowersPart.KeepGate, from + step * (i + 1f), yaw, Facing.Any, scale);
						i++;
						break;
					case '.': break;
					default: throw new ArgumentException($"Fortress walls know no letter '{pattern[i]}'.");
				}
			}
		}

		/// <summary>One storey of four walls and their corners. A side left out is plain wall; "" leaves the side and its corners' joints open.</summary>
		internal static void ThickRoom(this StructureBuild b, Vector3 middle, int wide, int deep, string front = null, string right = null, string back = null, string left = null)
		{
			using (b.At(middle))
			{
				float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
				b.Thick(new Vector3(-x, 0f, z), new Vector3(x, 0f, z), front ?? new string('#', wide));
				b.Thick(new Vector3(x, 0f, z), new Vector3(x, 0f, -z), right ?? new string('#', deep));
				b.Thick(new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z), back ?? new string('#', wide));
				b.Thick(new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), left ?? new string('#', deep));
				Corners(b, TowersPart.KeepCorner, x, z);
			}
		}

		private static void Corners(StructureBuild b, Enum part, float x, float z, float y = 0f)
		{
			b.Add(part, x, y, z, 0f);
			b.Add(part, x, y, -z, 90f);
			b.Add(part, -x, y, -z, 180f);
			b.Add(part, -x, y, z, 270f);
		}

		/// <summary>Something that runs round a tower on its walls' line: its foot, a band, its top.</summary>
		/// <param name="skip">Leaves out pieces, by side (0 the front, then clockwise) and place from the left as seen from inside.</param>
		internal static void Course(this StructureBuild b, Enum part, Enum corner, Vector3 middle, int wide, int deep, Func<int, int, bool> skip = null)
		{
			using (b.At(middle))
			{
				float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
				for (int side = 0; side < 4; side++)
				{
					int count = side % 2 == 0 ? wide : deep;
					float half = side % 2 == 0 ? x : z, off = side % 2 == 0 ? z : x;
					for (int i = 0; i < count; i++)
					{
						if (skip != null && skip(side, i)) continue;
						b.Add(part, StructureMath.Turn(new Vector3(-half + (i + 0.5f) * Cell, 0f, off), side * 90f), side * 90f);
					}
				}
				if (corner != null) Corners(b, corner, x, z);
			}
		}

		internal static void FootOf(this StructureBuild b, Vector3 middle, int wide, int deep) => b.Course(TowersPart.KeepFoot, TowersPart.KeepFootCorner, middle, wide, deep);
		internal static void BandOf(this StructureBuild b, Vector3 middle, int wide, int deep) => b.Course(TowersPart.KeepBand, TowersPart.KeepBandCorner, middle, wide, deep);

		/// <summary>The top of the walls as a walk behind battlements; the floor inside is the caller's.</summary>
		/// <param name="corbels">Carries the walk half a metre out over the walls.</param>
		internal static void Battlements(this StructureBuild b, Vector3 middle, int wide, int deep, bool corbels, bool merlons = true)
		{
			if (corbels) b.Course(TowersPart.KeepCorbels, TowersPart.KeepCorbelsCorner, middle, wide, deep);
			else b.Course(TowersPart.KeepCap, TowersPart.KeepCapCorner, middle, wide, deep);
			using (b.At(middle)) Ring(b, wide * Cell * 0.5f + Reach(corbels), deep * Cell * 0.5f + Reach(corbels), merlons);
		}

		/// <summary>From the line of the walls to the line of the battlements.</summary>
		internal static float Reach(bool corbels) => Out + (corbels ? 0.5f : 0f) - 0.22f;

		private static void Ring(StructureBuild b, float x, float z, bool merlons)
		{
			var corners = new[] { new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z) };
			for (int i = 0; i < 4; i++)
			{
				b.Run(merlons ? PieceRole.Battlement : PieceRole.Parapet, corners[i], corners[(i + 1) % 4], Cell, merlons ? Facing.Any : Facing.Stone);
				b.Add(merlons ? PieceRole.BattlementCorner : PieceRole.ParapetPost, corners[i], 90f * i);
			}
		}

		// ── The stair round a square tower ──

		/// <summary>
		/// A stair in two half flights round one corner of a room, 3.2 m up. The room is 4 m square with a stair 1 m wide, or 6 m
		/// with one of 2 m. Turned, it climbs round the opposite corner: storey about, each foot stands where the last one ended.
		/// </summary>
		/// <param name="cells">2 or 3: how many cells of 2 m the room measures.</param>
		/// <param name="open">Timber flights with air under them, in place of solid ones.</param>
		internal static void DogLeg(this StructureBuild b, Vector3 floor, int cells, bool turned, bool open = false)
		{
			float w = cells - 1f, side = 1f + w * 0.5f, half = High * 0.5f;
			var narrow = new Vector3(w * 0.5f, 1f, 1f);
			using (b.At(floor, turned ? 180f : 0f))
			{
				if (open)
				{
					b.Add(PieceRole.HalfStairOpen, -side, 0f, 1f, 0f, Facing.Any, narrow);
					b.Add(PieceRole.Landing, new Vector3(-side, half, -side), 0f, Facing.Any, new Vector3(w * 0.5f, 1f, w * 0.5f));
					b.Add(PieceRole.HalfStairOpen, -1f, half, -side, 270f, Facing.Any, narrow);
					// What the landing rests on.
					b.Add(PieceRole.DeckPost, -side - w * 0.5f + 0.12f, 0f, -side - w * 0.5f + 0.12f, 180f, Facing.Any, new Vector3(1f, 0.54f, 1f));
					return;
				}
				b.Add(PieceRole.HalfStairSolid, -side, 0f, 1f, 0f, Facing.Any, narrow);
				b.Add(PieceRole.LandingSolid, new Vector3(-side, half, -side), 0f, Facing.Any, new Vector3(w * 0.5f, 1f, w * 0.5f));
				b.Add(PieceRole.UpperHalfStairSolid, -1f, half, -side, 270f, Facing.Any, narrow);
			}
		}

		/// <summary>Where a <see cref="DogLeg"/> lands, on the floor above.</summary>
		internal static Vector3 Lands(Vector3 floor, int cells, bool turned)
		{
			float side = (1f + (cells - 1f) * 0.5f) * (turned ? -1f : 1f);
			return floor + new Vector3(side, High, -side);
		}

		/// <summary>The floor of such a room, its top on the point.</summary>
		/// <param name="below">0 when no stair comes up, 1 for a plain <see cref="DogLeg"/> below, 2 for a turned one.</param>
		/// <param name="onward">The next stair starts over this one, so its foot stays free of the rail.</param>
		internal static void StairFloor(this StructureBuild b, Vector3 floor, int cells, int below, Facing facing, bool onward = false)
		{
			using (b.At(floor, below == 2 ? 180f : 0f))
			{
				bool open = below > 0;
				b.Add(PieceRole.Floor, Vector3.zero, 0f, facing);
				if (cells == 2)
				{
					// A border of single metres round the middle.
					for (int i = 0; i < 4; i++)
					{
						for (int k = 0; k < 4; k++)
						{
							if (i % 3 != 0 && k % 3 != 0) continue;
							bool well = open && (i == 0 && k < 3 || k == 0 && i < 3);
							if (!well) b.Add(TowersPart.FloorPatch, i - 1.5f, 0f, k - 1.5f, 0f, facing);
						}
					}
				}
				else
				{
					for (int i = -1; i <= 1; i++)
					{
						for (int k = -1; k <= 1; k++)
						{
							if (i == 0 && k == 0 || open && (i < 0 && k < 1 || k < 0 && i < 1)) continue;
							b.Add(PieceRole.Floor, i * Cell, 0f, k * Cell, 0f, facing);
						}
					}
				}
				if (!open) return;
				float w = cells - 1f;
				b.Add(PieceRole.Rail, -1f, 0f, 0f, 90f);
				// It stops short of where the stair arrives, for people to step off sideways.
				b.Add(PieceRole.Rail, -0.4f, 0f, -1f, 0f, Facing.Any, new Vector3(0.6f, 1f, 1f));
				if (!onward) b.Add(PieceRole.Rail, -1f - w * 0.5f, 0f, 1f, 0f, Facing.Any, new Vector3(w * 0.5f, 1f, 1f));
			}
		}

		/// <summary>
		/// A whole square shaft: foot, steps to a door in the front, floors joined by stairs, walls with openings where the seed
		/// wants them, and an open or closed top floor.
		/// </summary>
		/// <param name="cells">2 or 3 cells of 2 m inside.</param>
		/// <param name="storey">The storey it starts on, when it stands on something.</param>
		/// <returns>The middle of the last floor. What stands on it, walls or battlements, is the caller's.</returns>
		internal static Vector3 SquareShaft(this StructureBuild b, int cells, int floors, bool windows, int storey = 0)
		{
			const float plinth = StructureMeasures.Plinth;
			float line = cells * Cell * 0.5f;
			var foot = new Vector3(0f, plinth, 0f);
			b.Storey = storey;
			b.FootOf(foot, cells, cells);
			float door = cells == 2 ? 1f : 0f;
			b.Steps(new Vector3(door, 0f, line + Foot + StructureBuild.StairRun(plinth)), 0f, plinth, 1.8f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, door + k * 1.15f, plinth + 1.75f, line + Out + 0.02f);
			for (int i = 0; i <= floors; i++)
			{
				b.Storey = storey + i;
				var floor = foot + new Vector3(0f, i * High, 0f);
				bool turned = i % 2 == 1, top = i == floors;
				b.StairFloor(floor, cells, i == 0 ? 0 : turned ? 1 : 2, i == 0 || top ? Facing.Stone : Facing.Board);
				if (top) b.Goal("the top", Lands(floor - new Vector3(0f, High, 0f), cells, !turned));
				else b.Goal($"floor {i + 1}", floor + new Vector3(turned ? 0.3f : -0.3f, 0f, turned ? -0.3f : 0.3f), 0.7f);
				if (top) break;
				if (i > 0) b.BandOf(floor, cells, cells);
				var sides = new string[4];
				for (int s = 0; s < 4; s++)
				{
					// The stair climbs along two of the sides: no window there.
					bool stair = turned ? s < 2 : s >= 2;
					char hole = i == 0 || stair ? 's' : windows && (i > 1 || floors < 3) ? 'w' : 's';
					bool any = i == 0 ? s == 1 && b.Chance(0.5f) : !stair || b.Chance(0.6f);
					if (cells == 2) sides[s] = !any ? "##" : b.Chance(0.5f) ? "#" + hole : hole + "#";
					else sides[s] = !any ? "###" : hole == 'w' && b.Chance(0.4f) ? "w#w" : "#" + hole + "#";
				}
				if (i == 0) sides[0] = cells == 2 ? "#D" : "#D#";
				b.ThickRoom(floor, cells, cells, sides[0], sides[1], sides[2], sides[3]);
				if (i < floors - 1) b.Closed(floor + new Vector3(turned ? 0.3f : -0.3f, 1.65f, turned ? -0.3f : 0.3f));
				b.DogLeg(floor, cells, turned);
			}
			return foot + new Vector3(0f, floors * High, 0f);
		}

		/// <summary>
		/// Floors one above another with a real room on each: the stairs keep to the back left corner, all in one well, and the
		/// rest of every floor is free. Foot, front steps, walls, floors and stairs; not what stands on the last floor.
		/// </summary>
		/// <param name="wide">Cells of 2 m from left to right, 3 or more; the stair takes the 3 to the left.</param>
		/// <param name="deep">Cells from front to back, 3 or more; the stair takes the 3 at the back.</param>
		/// <param name="floors">Storeys with walls. The floor over them is laid too.</param>
		/// <param name="walls">The walls of a storey by side, front, right, back and left, in the letters of <see cref="Thick"/>.</param>
		/// <param name="stairAbove">Whether the last storey has a stair to the floor over it.</param>
		/// <returns>The middle of the floor over the last storey.</returns>
		internal static Vector3 Stack(this StructureBuild b, Vector3 foot, int wide, int deep, int floors, Func<int, int, string> walls, bool stairAbove = true, Facing boards = Facing.Board)
		{
			var core = new Vector3(3f - wide, 0f, 3f - deep);
			b.Storey = 0;
			b.FootOf(foot, wide, deep);
			for (int i = 0; i <= floors; i++)
			{
				b.Storey = i;
				Vector3 floor = foot + new Vector3(0f, i * High, 0f);
				Facing laid = i == 0 || i == floors ? Facing.Stone : boards;
				b.StairFloor(floor + core, 3, i == 0 || i == floors && !stairAbove ? 0 : 1, laid, i < floors - 1 || i < floors && stairAbove);
				for (int x = 0; x < wide; x++)
				{
					for (int z = 0; z < deep; z++)
					{
						if (x < 3 && z < 3) continue;
						b.Add(PieceRole.Floor, floor + new Vector3(1f - wide + x * Cell, 0f, 1f - deep + z * Cell), 0f, laid);
					}
				}
				if (i == floors) break;
				if (i > 0) b.BandOf(floor, wide, deep);
				b.ThickRoom(floor, wide, deep, walls(i, 0), walls(i, 1), walls(i, 2), walls(i, 3));
				if (i < floors - 1 || stairAbove) b.DogLeg(floor + core, 3, false, i > 0);
			}
			return foot + new Vector3(0f, floors * High, 0f);
		}

		/// <summary>A block of masonry under a landing, in courses, so that no stone of it is drawn out.</summary>
		/// <param name="top">The middle of its front edge, at the height of its top.</param>
		/// <param name="deep">From that edge towards −z of the yaw.</param>
		internal static void Block(this StructureBuild b, Vector3 top, float yaw, float wide, float deep, float high)
		{
			int rows = Math.Max(1, (int)Math.Ceiling(high / 0.85f)), cuts = Math.Max(1, (int)Math.Round(deep / 1.5f));
			float each = high / rows, part = deep / cuts;
			for (int i = 0; i < rows; i++)
			{
				for (int k = 0; k < cuts; k++) b.Add(PieceRole.StairFill, top + StructureMath.Turn(new Vector3(0f, -each * i, -part * k), yaw), yaw, Facing.Any, new Vector3(wide * 0.5f, each / 0.8f, part / 1.2f));
			}
		}

		/// <summary>A landing one can stand on: masonry in courses with flags over it. The masonry alone is open at its top.</summary>
		/// <param name="top">The middle of its front edge, on the flags.</param>
		/// <param name="deep">From that edge towards −z of the yaw.</param>
		internal static void Landing(this StructureBuild b, Vector3 top, float yaw, float wide, float deep, float high)
		{
			const float slab = 0.2f;
			if (high > slab + 0.01f) b.Block(top - new Vector3(0f, slab, 0f), yaw, wide, deep, high - slab);
			int across = Math.Max(1, (int)Math.Round(wide)), along = Math.Max(1, (int)Math.Round(deep));
			var flag = new Vector3(wide / across, 1f, deep / along);
			for (int i = 0; i < across; i++)
			{
				for (int k = 0; k < along; k++) b.Add(TowersPart.FloorPatch, top + StructureMath.Turn(new Vector3((i + 0.5f) * flag.x - wide * 0.5f, 0f, -(k + 0.5f) * flag.z), yaw), yaw, Facing.Stone, flag);
			}
		}

		/// <summary>A square block of masonry for a fire or a needle to stand on.</summary>
		/// <param name="top">The middle of its top.</param>
		internal static void Pedestal(this StructureBuild b, Vector3 top, float yaw, float wide, float high) => b.Landing(top + StructureMath.Turn(new Vector3(0f, 0f, wide * 0.5f), yaw), yaw, wide, wide, high);

		/// <summary>A flag on a pole that leans in the wind of the seed.</summary>
		internal static void FlagAt(this StructureBuild b, Vector3 at, float scale = 1f)
		{
			using (b.At(at, 0f, scale))
			{
				b.Add(PieceRole.Flagpole, Vector3.zero);
				b.Swaying(PieceRole.Flag, new Vector3(0f, 4f, 0f), b.Random.Range(8) * 45f, 7f, new Vector3(0f, 1f, 0f), 0.25f);
			}
		}

		/// <summary>A four- or eight-sided spire over walls: its eaves on the point.</summary>
		/// <param name="out0">From the middle to the eaves, square on to a side.</param>
		internal static void Spire(this StructureBuild b, Vector3 eaves, float out0, float height, int sides, bool tip = true)
		{
			Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			var scale = new Vector3(out0 / 3f, height / 4f, out0 / 3f);
			for (int i = 0; i < sides; i++) b.Add(sides == 4 ? TowersPart.SquareSpire : TowersPart.OctSpire, eaves, i * 360f / sides, cover, scale);
			if (tip) b.Add(TowersPart.SpireTip, eaves + new Vector3(0f, height, 0f));
		}

		// ── Round and eight-sided towers ──

		/// <summary>What a round or eight-sided shaft leaves for the floor on top of it.</summary>
		internal struct Climbed
		{
			/// <summary>The middle of the last floor.</summary>
			public Vector3 Top;

			/// <summary>Which twelfths of the last floor the stair comes up through.</summary>
			public Func<int, bool> Open;

			/// <summary>The twelfth the stair ended beside.</summary>
			public int Last;

			/// <summary>Where it lands, degrees: 0 is the street side.</summary>
			public float Lands => Last * 30f + 60f;
		}

		/// <summary>
		/// Floors one above another in something round, each with a stair along the wall to the next one. The walls are the
		/// caller's, told by storey, middle and radius.
		/// </summary>
		/// <param name="radius">Of a storey: to the outside of a round wall, or 1.28 times the inside of an eight-sided one.</param>
		/// <param name="first">The twelfth the lowest stair ends beside; the one three further on stays free of stairs on every floor.</param>
		internal static Climbed Climb(this StructureBuild b, Vector3 foot, int floors, Func<int, float> radius, Action<int, Vector3, float> walls, Facing boards = Facing.Board, Func<int, Vector3> shift = null, int first = 6)
		{
			Func<int, bool> open = null;
			int last = first;
			for (int i = 0; i < floors; i++)
			{
				b.Storey = i;
				float r = radius(i);
				Vector3 floor = foot + new Vector3(0f, i * High, 0f) + (shift != null ? shift(i) : Vector3.zero);
				b.RoundFloor(floor, r, i == 0 ? Facing.Stone : boards, open);
				b.Goal($"floor {i + 1}", floor + StructureMath.Turn(new Vector3(0f, 0f, 0.27f * r), last * 30f + 60f));
				walls(i, floor, r);
				if (i < floors - 1) b.Closed(floor + new Vector3(0.4f, 1.65f, 0.3f));
				// Halfway between two floors that do not lie over one another.
				open = b.RoundStair(shift == null ? floor : floor + (shift(i + 1) - shift(i)) * 0.5f, r, last);
				if (i < floors - 1) last = (last + 7) % 12;
			}
			b.Storey = floors;
			return new Climbed { Top = foot + new Vector3(0f, floors * High, 0f) + (shift != null ? shift(floors) : Vector3.zero), Open = open, Last = last };
		}

		/// <summary>One storey of eight walls, each <paramref name="inside"/> from the middle at its line.</summary>
		/// <param name="pick">A letter of <see cref="Thick"/> for each side: 0 faces the street.</param>
		internal static void OctRoom(this StructureBuild b, Vector3 floor, float inside, Func<int, char> pick)
		{
			float half = inside * 0.41421f;
			for (int i = 0; i < 8; i++)
			{
				using (b.At(floor, i * 45f))
				{
					b.Thick(new Vector3(-half, 0f, inside), new Vector3(half, 0f, inside), pick(i).ToString());
					b.Add(TowersPart.KeepOctCorner, StructureMath.Turn(new Vector3(0f, 0f, inside * 1.08239f), 22.5f), 22.5f);
				}
			}
		}

		/// <summary>Something along the eight sides, and something at their corners.</summary>
		internal static void OctCourse(this StructureBuild b, Enum side, Enum corner, Vector3 at, float inside, Func<int, bool> skip = null)
		{
			var scale = new Vector3(inside * 0.41421f, 1f, 1f);
			for (int i = 0; i < 8; i++)
			{
				if (side != null && (skip == null || !skip(i))) b.Add(side, at + StructureMath.Turn(new Vector3(0f, 0f, inside), i * 45f), i * 45f, Facing.Any, scale);
				if (corner != null) b.Add(corner, at + StructureMath.Turn(new Vector3(0f, 0f, inside * 1.08239f), i * 45f + 22.5f), i * 45f + 22.5f);
			}
		}

		/// <summary>The top of eight walls: a walk behind battlements.</summary>
		internal static void OctTop(this StructureBuild b, Vector3 at, float inside)
		{
			b.OctCourse(TowersPart.KeepCap, null, at, inside);
			for (int i = 0; i < 8; i++) b.Add(TowersPart.KeepOctFoot, at + StructureMath.Turn(new Vector3(0f, 0f, inside * 1.08239f), i * 45f + 22.5f), i * 45f + 22.5f, Facing.Any, new Vector3(1f, 0.2f, 1f));
			b.OctCourse(TowersPart.KeepBand, null, at - new Vector3(0f, 0.2f, 0f), inside);
			float line = inside + Reach(false), half = line * 0.41421f;
			for (int i = 0; i < 8; i++)
			{
				b.Add(PieceRole.Battlement, at + StructureMath.Turn(new Vector3(0f, 0f, line), i * 45f), i * 45f, Facing.Any, new Vector3(half, 1f, 1f));
				b.Add(PieceRole.ParapetPost, at + StructureMath.Turn(new Vector3(0f, 0f, line * 1.08239f), i * 45f + 22.5f), i * 45f + 22.5f, Facing.Any, new Vector3(1.6f, 1.2f, 1.6f));
			}
		}
	}
}
