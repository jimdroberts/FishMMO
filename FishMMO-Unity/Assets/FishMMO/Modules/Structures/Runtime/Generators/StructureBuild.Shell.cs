using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Walls, floors, rooms, runs and rings of parts, stairs.</summary>
	public sealed partial class StructureBuild
	{
		// ── Along a line, round a circle ──

		/// <summary>
		/// Lays a part end to end along a line. The part is <paramref name="module"/> long along its x; it is stretched a
		/// little so a whole number of them ends exactly on both points. Looking along the outside (+z of the part) the line
		/// runs from left to right.
		/// </summary>
		/// <param name="between">Stands on every joint between two parts.</param>
		/// <param name="ends">Stands on both end points.</param>
		/// <returns>The joints, both ends included.</returns>
		public List<Vector3> Run(Enum part, Vector3 from, Vector3 to, float module = Cell, Facing facing = Facing.Any, Enum between = null, Enum ends = null)
		{
			Line(from, to, module, out int count, out Vector3 step, out float yaw, out float stretch);
			var joints = new List<Vector3> { from };
			for (int i = 0; i < count; i++)
			{
				if (part != null) Add(part, from + step * (i + 0.5f), yaw, facing, new Vector3(stretch, 1f, 1f));
				joints.Add(from + step * (i + 1f));
				if (between != null && i > 0) Add(between, from + step * i, yaw, facing);
			}
			if (ends != null)
			{
				Add(ends, from, yaw, facing);
				Add(ends, to, yaw, facing);
			}
			return joints;
		}

		private static void Line(Vector3 from, Vector3 to, float module, out int count, out Vector3 step, out float yaw, out float stretch)
		{
			Vector3 along = to - from;
			float length = StructureMath.Length(new Vector3(along.x, 0f, along.z));
			count = Math.Max(1, (int)Math.Round(length / module));
			step = along * (1f / count);
			yaw = StructureMath.YawAlong(along);
			stretch = length / (count * module);
		}

		/// <summary>Parts evenly on a circle, facing out. 0° is the street side and it runs on towards +x.</summary>
		/// <param name="sweep">How much of the circle; less than all of it puts a part on both ends.</param>
		/// <param name="skip">Leaves out the parts it says yes to, by number.</param>
		public void Ring(Enum part, Vector3 centre, float radius, int count, float start = 0f, float sweep = 360f, Facing facing = Facing.Any, Vector3? scale = null, Func<int, bool> skip = null)
		{
			float each = sweep >= 359.9f ? sweep / count : count > 1 ? sweep / (count - 1) : 0f;
			for (int i = 0; i < count; i++)
			{
				if (skip != null && skip(i)) continue;
				float angle = start + each * i;
				Add(part, centre + StructureMath.Turn(new Vector3(0f, 0f, radius), angle), angle, facing, scale);
			}
		}

		// ── Walls with openings ──

		/// <summary>
		/// Walls along a line, a letter for every 2 m from left to right as seen from inside looking out:
		/// <c>#</c> wall, <c>o</c> window, <c>T</c> tall window, <c>s</c> slit, <c>S</c> shop window, <c>L</c> lookout,
		/// <c>D</c> door, <c>WW</c> a wide door, <c>.</c> nothing; <c>|</c> inside wall, <c>d</c> inside door, <c>a</c> arch.
		/// </summary>
		/// <param name="posts">False leaves out the posts that cover the joints.</param>
		public void Walls(Vector3 from, Vector3 to, string pattern, Facing facing = Facing.Any, bool posts = true)
		{
			if (facing == Facing.Any) facing = Walling;
			Vector3 along = to - from;
			float length = StructureMath.Length(new Vector3(along.x, 0f, along.z));
			int count = pattern.Length;
			Vector3 step = along * (1f / count);
			float yaw = StructureMath.YawAlong(along), stretch = length / (count * Cell);
			if (stretch < 0.7f || stretch > 1.4f) throw new ArgumentException($"Walls \"{pattern}\" of {count} letters do not fit on {length:0.0} m.");
			var scale = new Vector3(stretch, 1f, 1f);
			for (int i = 0; i < count; i++)
			{
				Vector3 at = from + step * (i + 0.5f);
				char c = pattern[i];
				PieceRole role = PieceRole.None;
				switch (c)
				{
					case '#': role = PieceRole.Wall; break;
					case 'o': role = PieceRole.WallWindow; break;
					case 'T': role = PieceRole.WallTallWindow; break;
					case 's': role = PieceRole.WallSlit; break;
					case 'S': role = PieceRole.WallShopWindow; break;
					case 'L': role = PieceRole.WallLookout; break;
					case 'D':
						role = PieceRole.WallDoor;
						Door(PieceRole.DoorLeaf, at + StructureMath.Turn(new Vector3(-StructureMeasures.DoorWidth * 0.5f * stretch, 0f, 0f), yaw), yaw, 100f, scale);
						break;
					case 'W':
						if (i > 0 && pattern[i - 1] == 'W') continue;
						if (i + 1 >= count || pattern[i + 1] != 'W') throw new ArgumentException("A wide door takes two letters: WW.");
						at = from + step * (i + 1f);
						Door(PieceRole.WideDoorLeaf, at + StructureMath.Turn(new Vector3(-1.4f * stretch, 0f, 0f), yaw), yaw, 100f, scale);
						Door(PieceRole.WideDoorLeaf, at + StructureMath.Turn(new Vector3(1.4f * stretch, 0f, 0f), yaw), yaw + 180f, -100f, scale);
						role = PieceRole.WallWideDoor;
						break;
					case '|': role = PieceRole.InnerWall; break;
					case 'a': role = PieceRole.InnerArch; break;
					case 'd':
						role = PieceRole.InnerDoor;
						Door(PieceRole.InnerDoorLeaf, at + StructureMath.Turn(new Vector3(-StructureMeasures.InnerDoorWidth * 0.5f * stretch, 0f, 0f), yaw), yaw, 100f, scale);
						break;
					case '.': break;
					default: throw new ArgumentException($"Walls know no letter '{c}'.");
				}
				if (role != PieceRole.None) Add(role, at, yaw, role >= PieceRole.InnerWall && role <= PieceRole.InnerArch ? Facing.Any : facing, scale);
				if (!posts || i == 0) continue;
				char before = pattern[i - 1];
				if (before == 'W' && c == 'W' || before == '.' && c == '.') continue;
				if (!IsInner(before) && !IsInner(c)) Add(PieceRole.WallPost, from + step * i, yaw, facing);
			}
		}

		private static bool IsInner(char c) => c == '|' || c == 'a' || c == 'd';

		/// <summary>
		/// A square room: floor, four walls with their openings (see <see cref="Walls"/>), corner posts and, when asked, what
		/// it stands on and a ceiling. Cells are 2 m; the point is the middle of the floor, which lies on y.
		/// </summary>
		/// <param name="front">The wall towards +z, left to right seen from inside looking out. Null is all wall.</param>
		/// <param name="foundation">Stone under the walls down to the ground: for floors no more than 0.4 m up.</param>
		public void Room(Vector3 middle, int wide, int deep, string front = null, string right = null, string back = null, string left = null, Facing facing = Facing.Any, bool foundation = false, bool floor = true, bool ceiling = false, bool closed = false)
		{
			if (facing == Facing.Any) facing = Walling;
			using (At(middle))
			{
				float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
				if (floor) Floor(-x, -z, wide, deep, 0f);
				if (ceiling)
				{
					Storey++;
					Cells(PieceRole.Ceiling, -x, -z, wide, deep, High, Facing.Any);
					Storey--;
				}
				if (foundation) Foundation(wide, deep);
				Walls(new Vector3(-x, 0f, z), new Vector3(x, 0f, z), front ?? new string('#', wide), facing);
				Walls(new Vector3(x, 0f, z), new Vector3(x, 0f, -z), right ?? new string('#', deep), facing);
				Walls(new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z), back ?? new string('#', wide), facing);
				Walls(new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), left ?? new string('#', deep), facing);
				// The corner post's own corner points out towards (+x, +z).
				Add(PieceRole.CornerPost, x, 0f, z, 0f, facing);
				Add(PieceRole.CornerPost, x, 0f, -z, 90f, facing);
				Add(PieceRole.CornerPost, -x, 0f, -z, 180f, facing);
				Add(PieceRole.CornerPost, -x, 0f, z, 270f, facing);
				if (closed) Closed(new Vector3(wide % 2 == 0 ? 0.9f : 0.1f, 1.65f, deep % 2 == 0 ? 0.9f : 0.1f));
			}
		}

		/// <summary>The stone under the walls of a room, 0.4 m high, and the posts at its corners.</summary>
		public void Foundation(int wide, int deep, float y = 0f)
		{
			float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
			Run(PieceRole.Foundation, new Vector3(-x, y, z), new Vector3(x, y, z), Cell, Facing.Stone);
			Run(PieceRole.Foundation, new Vector3(x, y, z), new Vector3(x, y, -z), Cell, Facing.Stone);
			Run(PieceRole.Foundation, new Vector3(x, y, -z), new Vector3(-x, y, -z), Cell, Facing.Stone);
			Run(PieceRole.Foundation, new Vector3(-x, y, -z), new Vector3(-x, y, z), Cell, Facing.Stone);
			for (int i = 0; i <= wide; i++)
			{
				Add(PieceRole.FoundationPost, i * Cell - x, y, z);
				Add(PieceRole.FoundationPost, i * Cell - x, y, -z);
			}
			for (int i = 1; i < deep; i++)
			{
				Add(PieceRole.FoundationPost, x, y, i * Cell - z);
				Add(PieceRole.FoundationPost, -x, y, i * Cell - z);
			}
		}

		/// <summary>A floor of 2 m cells from a corner (the lowest x and z). Its top lies on y.</summary>
		/// <param name="skip">Leaves cells open, by column and row: for stairs.</param>
		public void Floor(float x, float z, int wide, int deep, float y, Facing facing = Facing.Any, Func<int, int, bool> skip = null)
		{
			Cells(PieceRole.Floor, x, z, wide, deep, y, facing == Facing.Any ? Storey > 0 ? Facing.Board : Facing.Stone : facing, skip);
		}

		/// <summary>A part of 2 × 2 m on every cell of a rectangle.</summary>
		public void Cells(Enum part, float x, float z, int wide, int deep, float y, Facing facing = Facing.Any, Func<int, int, bool> skip = null)
		{
			for (int i = 0; i < wide; i++)
			{
				for (int k = 0; k < deep; k++)
				{
					if (skip != null && skip(i, k)) continue;
					Add(part, x + (i + 0.5f) * Cell, y, z + (k + 0.5f) * Cell, 0f, facing);
				}
			}
		}

		// ── Stairs a player can climb by construction ──

		/// <summary>How high the masonry under a flight is made, metres.</summary>
		internal const float FillHigh = 0.8f;

		/// <summary>How far a stair of stone flights reaches for a rise.</summary>
		public static float StairRun(float rise) => (float)Math.Round(rise / StructureMeasures.Riser) * 0.3f;

		/// <summary>
		/// Stone stairs. They stand with their foot on the point and climb away from the way they face: with a yaw of 0 a
		/// player coming from +z walks up towards −z.
		/// </summary>
		/// <param name="rise">How high, a multiple of 0.2 m.</param>
		/// <param name="solid">Masonry under them down to the foot.</param>
		/// <returns>The middle of the top edge.</returns>
		public Vector3 Steps(Vector3 foot, float yaw, float rise, float width = 2f, bool solid = true)
		{
			int steps = (int)Math.Round(rise / StructureMeasures.Riser);
			if (Math.Abs(steps * StructureMeasures.Riser - rise) > 0.011f) throw new ArgumentException($"Stairs climb in steps of 0.2 m: {rise} m does not work out.");
			using (At(foot, yaw))
			{
				Flights(rise, solid, (role, y, z, height, depth) => Add(role, new Vector3(0f, y, z), 0f, Facing.Any, new Vector3(width * 0.5f, height, depth)));
			}
			return foot + StructureMath.Turn(new Vector3(0f, steps * StructureMeasures.Riser, steps * -0.3f), yaw);
		}

		/// <summary>The parts of a stone stair by role, place (up and along its own z) and stretch (up and along).</summary>
		internal static void Flights(float rise, bool solid, Action<PieceRole, float, float, float, float> add)
		{
			int steps = (int)Math.Round(rise / StructureMeasures.Riser);
			float y = 0f, z = 0f;
			while (steps > 0)
			{
				int now = steps >= 4 ? 4 : 1;
				add(now == 4 ? PieceRole.StoneFlight : PieceRole.StoneStep, y, z, 1f, 1f);
				// One on another as high as they are made: stretched, the courses of the stone would run up in stripes.
				for (float top = y; solid && top > 0.01f; top -= FillHigh)
				{
					add(PieceRole.StairFill, top, z, Math.Min(1f, top / FillHigh), now == 4 ? 1f : 0.25f);
				}
				y += now * StructureMeasures.Riser;
				z -= now * 0.3f;
				steps -= now;
			}
		}

		/// <summary>A newel stair of wedges round a middle, 1.4 m out, one turn to a storey of 3.2 m.</summary>
		/// <param name="start">Where the foot stands, degrees: 0 is the street side.</param>
		/// <returns>The angle of the last step, which lies level with the rise.</returns>
		public float Spiral(Vector3 centre, float rise, float start = 0f, bool clockwise = true)
		{
			int steps = (int)Math.Round(rise / StructureMeasures.Riser);
			float turn = clockwise ? 22.5f : -22.5f;
			for (int i = 0; i < steps; i++) Add(PieceRole.SpiralStep, centre + new Vector3(0f, (i + 1) * StructureMeasures.Riser, 0f), start + turn * i);
			return start + turn * (steps - 1);
		}

		/// <summary>Single steps of stone that climb along a circle: out of a tower's wall, round a pillar.</summary>
		/// <param name="radius">To the middle of the steps, which are <paramref name="width"/> wide.</param>
		/// <returns>The angle where the last step ends.</returns>
		public float RoundSteps(Vector3 centre, float radius, float rise, float start, bool clockwise = true, float width = 1f)
		{
			int steps = (int)Math.Round(rise / StructureMeasures.Riser);
			float each = RoundStep(radius) * (clockwise ? 1f : -1f);
			for (int i = 0; i < steps; i++)
			{
				float angle = start + each * (i + 0.5f);
				// A step's x runs outward here, so its depth lies along the circle; the outer end is stretched to meet its neighbour.
				Vector3 at = centre + StructureMath.Turn(new Vector3(0f, (i + 1) * StructureMeasures.Riser, radius), angle);
				Add(PieceRole.StepBlock, at, angle - 90f, Facing.Any, new Vector3(width, 1f, RoundTread * (radius + width * 0.5f) / radius / 0.4f + 0.06f));
			}
			return start + each * steps;
		}

		/// <summary>How far one step of a round stair goes, metres: a body wide on one step stays clear of the riser after the next.</summary>
		private const float RoundTread = 0.32f;

		/// <summary>The degrees one step of <see cref="RoundSteps"/> takes.</summary>
		public static float RoundStep(float radius) => (float)(RoundTread / radius * 180.0 / Math.PI);
	}
}
