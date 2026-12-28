using System;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>How barns, workshops, sheds and yards are put together: shared by the farm, the works, the camp and the market.</summary>
	internal static class FarmSites
	{
		internal const float Plinth = StructureMeasures.Plinth, High = StructureBuild.High, Cell = StructureBuild.Cell;

		internal static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		/// <summary>A point given from a circle's middle by degrees (0 is the street side) and metres.</summary>
		internal static Vector3 On(float degrees, float radius, float y = 0f) => StructureMath.Turn(new Vector3(0f, y, radius), degrees);

		/// <summary>
		/// A walled building about the origin on a stone foot 0.4 m high, one storey under a roof, a step before every door and a
		/// ramp before every wide one. Its floor lies on 0.4 m.
		/// </summary>
		internal static void Shell(this StructureBuild b, int wide, int deep, string front, string right = null, string back = null, string left = null, Facing walls = Facing.Any, RoofForm form = RoofForm.Any, float pitch = 0f, bool? ridgeAlongX = null, bool closed = false, bool ties = true, Facing gables = Facing.Any, Facing cover = Facing.Any)
		{
			b.Room(V(0f, Plinth, 0f), wide, deep, front, right, back, left, walls, true, true, false, closed);
			b.Entries(wide, deep, front, right, back, left);
			bool flat = b.Style.RoofForm == RoofForm.Flat && form == RoofForm.Any;
			if (ties && !flat) b.Ties(wide, deep, Plinth + High);
			b.Storey = 1;
			b.Roof(V(0f, Plinth + High, 0f), wide, deep, form, pitch, cover, ridgeAlongX, gables);
			b.Storey = 0;
		}

		/// <summary>The steps and ramps before the doors of a room whose floor lies on 0.4 m.</summary>
		internal static void Entries(this StructureBuild b, int wide, int deep, params string[] sides)
		{
			for (int side = 0; side < sides.Length; side++)
			{
				if (sides[side] == null) continue;
				int count = side % 2 == 0 ? wide : deep;
				float half = count * Cell * 0.5f, off = (side % 2 == 0 ? deep : wide) * Cell * 0.5f, each = 2f * half / sides[side].Length;
				for (int i = 0; i < sides[side].Length; i++)
				{
					char c = sides[side][i];
					if (c == 'D') b.Add(PieceRole.Steps, StructureMath.Turn(V(-half + (i + 0.5f) * each, Plinth, off), side * 90f), side * 90f);
					if (c != 'W') continue;
					b.Add(FarmPart.Ramp, StructureMath.Turn(V(-half + (i + 1f) * each, 0f, off + 0.2f), side * 90f), side * 90f);
					i++;
				}
			}
		}

		/// <summary>Tie beams from front to back over every line of posts.</summary>
		internal static void Ties(this StructureBuild b, int wide, int deep, float y)
		{
			bool across = wide >= deep;
			int lines = across ? wide : deep, span = across ? deep : wide;
			for (int i = 1; i < lines; i++)
			{
				float at = i * Cell - lines * Cell * 0.5f;
				for (int k = 0; k < span; k++)
				{
					float along = (k + 0.5f) * Cell - span * Cell * 0.5f;
					b.Add(PieceRole.Truss, across ? V(at, y, along) : V(along, y, at), across ? 90f : 0f);
				}
			}
		}

		/// <summary>A roof on posts over bare ground, its eaves 2.4 to 3.2 m up.</summary>
		/// <param name="skip">Leaves out posts along a side (0 the front, then clockwise), by number from the left as seen from inside.</param>
		internal static void Shed(this StructureBuild b, int wide, int deep, float eave = 2.7f, RoofForm form = RoofForm.Gable, float pitch = 0f, Facing cover = Facing.Any, bool? ridgeAlongX = null, bool ties = true, Func<int, int, bool> skip = null)
		{
			float x = wide * Cell * 0.5f, z = deep * Cell * 0.5f;
			var tall = V(1f, eave / High, 1f);
			for (int side = 0; side < 4; side++)
			{
				int count = side % 2 == 0 ? wide : deep;
				float half = side % 2 == 0 ? x : z, off = side % 2 == 0 ? z : x, yaw = side * 90f;
				b.Add(FarmPart.CornerPost, StructureMath.Turn(V(half, 0f, off), yaw), yaw, Facing.Any, tall);
				for (int i = 0; i < count; i++)
				{
					b.Add(FarmPart.Plate, StructureMath.Turn(V(-half + (i + 0.5f) * Cell, eave, off), yaw), yaw);
					if (i > 0 && (count <= 3 || i % 2 == 0 || count % 2 == 1) && !(skip != null && skip(side, i))) b.Add(FarmPart.Post, StructureMath.Turn(V(-half + i * Cell, 0f, off), yaw), yaw, Facing.Any, tall);
				}
			}
			if (ties) b.Ties(wide, deep, eave);
			int storey = b.Storey;
			b.Storey = storey + 1;
			b.Roof(V(0f, eave, 0f), wide, deep, form == RoofForm.Any ? RoofForm.Gable : form, pitch, cover, ridgeAlongX, Facing.Board);
			b.Storey = storey;
		}

		/// <summary>Boards between the posts of a shed, on the sides asked for.</summary>
		internal static void Siding(this StructureBuild b, float x0, float z0, float x1, float z1, float high, bool front, bool right, bool back, bool left)
		{
			void Side(bool yes, Vector3 from, Vector3 to)
			{
				if (!yes) return;
				float length = StructureMath.Length(to - from), yaw = StructureMath.YawAlong(to - from);
				int count = Math.Max(1, (int)Math.Round(length / Cell));
				for (int i = 0; i < count; i++) b.Add(WorksPart.Siding, from + (to - from) * ((i + 0.5f) / count), yaw, Facing.Any, V(length / count / Cell, high / 2.6f, 1f));
			}
			Side(front, V(x0, 0f, z1), V(x1, 0f, z1));
			Side(right, V(x1, 0f, z1), V(x1, 0f, z0));
			Side(back, V(x1, 0f, z0), V(x0, 0f, z0));
			Side(left, V(x0, 0f, z0), V(x0, 0f, z1));
		}

		/// <summary>A roof that leans on a wall 3.2 m high and rests on posts 1.9 m before it.</summary>
		/// <param name="floor">The height the wall stands on.</param>
		internal static void Lean(this StructureBuild b, Vector3 from, Vector3 to, float floor)
		{
			foreach (Vector3 at in b.Run(PieceRole.VerandaRoof, V(from.x, floor, from.z), V(to.x, floor, to.z), Cell, b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle))
			{
				float yaw = StructureMath.YawAlong(to - from);
				b.Add(PieceRole.DeckPost, V(at.x, 0f, at.z) + StructureMath.Turn(V(0f, 0f, 1.88f), yaw), yaw, Facing.Any, V(1f, (floor + 2.62f) / 2.62f, 1f));
			}
		}

		/// <summary>Something with its back to a wall of a room, facing in. Along runs to the right as seen from inside.</summary>
		/// <param name="side">0 the front, 1 right, 2 back, 3 left.</param>
		internal static void Against(this StructureBuild b, Enum part, int side, float along, int wide, int deep, float y = Plinth, float off = 0.2f, Facing facing = Facing.Any, Vector3? scale = null)
		{
			float line = (side % 2 == 0 ? deep : wide) * Cell * 0.5f - off;
			b.Add(part, StructureMath.Turn(V(along, y, line), side * 90f), side * 90f + 180f, facing, scale);
		}

		/// <summary>A chimney up the outside of a wall and over the roof, the way houses have theirs. It smokes by itself.</summary>
		/// <param name="line">On the wall's line, on the floor.</param>
		/// <param name="above">From the wall's top to the mouth.</param>
		internal static void Chimney(this StructureBuild b, Vector3 line, float yaw, float above, int storeys = 1)
		{
			b.Add(PieceRole.ChimneyFoot, line, yaw, Facing.Stone);
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				b.Add(PieceRole.ChimneyBase, line + V(0f, i * High, 0f), yaw, Facing.Stone);
			}
			b.Storey = storeys;
			float top = line.y + storeys * High;
			int shafts = Math.Max(1, (int)Math.Ceiling(above));
			for (int i = 0; i < shafts; i++) b.Add(PieceRole.ChimneyShaft, V(line.x, top + above * i / shafts, line.z), yaw, Facing.Stone, V(1f, above / shafts, 1f));
			b.Add(PieceRole.ChimneyTop, V(line.x, top + above, line.z), yaw, Facing.Stone);
			b.Storey = 0;
		}

		/// <summary>A trade's sign on an iron arm out of a wall, swinging a little.</summary>
		/// <param name="trade">Its number in <see cref="MarketParts.Trades"/>.</param>
		/// <param name="at">On the face of the wall, about 2.9 m up.</param>
		internal static void Sign(this StructureBuild b, int trade, Vector3 at, float yaw = 0f)
		{
			b.Add(MarketPart.SignArm, at, yaw);
			b.Swaying(MarketPart.TradeSign, at + StructureMath.Turn(V(0f, 0.02f, 0.62f), yaw), yaw + 90f, 5f, null, 0.3f, MarketParts.Of(trade));
		}

		/// <summary>How far a chimney at a gable must rise over the wall's top to clear the ridge.</summary>
		internal static float Clear(this StructureBuild b, int span, float pitch = 0f) => b.Style.RoofForm == RoofForm.Flat ? 1.6f : span * Cell * 0.5f * (pitch > 0f ? pitch : b.Pitch) + 0.7f;

		/// <summary>The wall of a farm building: boards where there are woods, else what the land builds with.</summary>
		internal static Facing Boards(this StructureBuild b) => b.Is("desert", "mediterranean", "ice", "jungle", "cold", "volcanic") ? b.Ground : Facing.Board;

		/// <summary>Letters for a wall: one letter everywhere but at one place.</summary>
		internal static string Line(int count, char all, params (int At, string What)[] put)
		{
			var letters = new string(all, count).ToCharArray();
			foreach ((int at, string what) in put)
			{
				for (int i = 0; i < what.Length; i++) if (at + i >= 0 && at + i < count) letters[at + i] = what[i];
			}
			return new string(letters);
		}

		/// <summary>A fence round a yard, its gate in the middle of the front.</summary>
		internal static void Yard(this StructureBuild b, float x0, float z0, float x1, float z1, bool front = true, bool back = true)
		{
			void Side(Vector3 from, Vector3 to) => b.Run(PieceRole.Fence, from, to, Cell, Facing.Any, PieceRole.FencePost);
			Side(V(x1, 0f, z1), V(x1, 0f, z0));
			if (back) Side(V(x1, 0f, z0), V(x0, 0f, z0));
			Side(V(x0, 0f, z0), V(x0, 0f, z1));
			b.Add(PieceRole.FencePost, x1, 0f, z1);
			b.Add(PieceRole.FencePost, x0, 0f, z1);
			b.Add(PieceRole.FencePost, x1, 0f, z0);
			b.Add(PieceRole.FencePost, x0, 0f, z0);
			if (!front) return;
			float mid = (x0 + x1) * 0.5f;
			b.Add(FarmPart.BarGate, mid, 0f, z1);
			Side(V(x0, 0f, z1), V(mid - 1f, 0f, z1));
			Side(V(mid + 1f, 0f, z1), V(x1, 0f, z1));
		}
	}
}
