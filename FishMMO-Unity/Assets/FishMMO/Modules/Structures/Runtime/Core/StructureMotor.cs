using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// A player's capsule driven through a building the way the game's movement drives it: it slides along walls, climbs what
	/// it can step on, follows the ground down and drops off edges. It follows a way somebody could steer and says where it
	/// got stuck, so a stair that only looks climbable on the grid is found.
	/// </summary>
	internal sealed class StructureMotor
	{
		public readonly struct Body
		{
			public readonly float Radius, Tall;

			public Body(float radius, float tall)
			{
				Radius = radius;
				Tall = tall;
			}
		}

		/// <summary>The bodies of the game: the usual one, and the tallest and widest a player can make.</summary>
		public static readonly Body[] Bodies = { new Body(0.30f, 1.6f), new Body(0.33f, 2.14f) };

		/// <summary>What the movement climbs without a jump, and how far it keeps to ground that falls away.</summary>
		private const float StepUp = 0.25f, Follow = 0.3f;

		/// <summary>The upward part of the steepest ground it stands on: 60 degrees.</summary>
		private const float Steep = 0.5f;

		/// <summary>One tick at a run, and the short moves it is made of.</summary>
		private const float Tick = 0.2f, Bit = 0.025f;

		private const float Skin = 0.002f;

		/// <summary>A solid box in the building's space.</summary>
		public struct Block
		{
			public Vector3 Centre, Half, Low, High;
			public Rotation Turn;
		}

		private readonly List<Block> blocks;
		private readonly Dictionary<(int, int), List<int>> near;
		private readonly Func<float, float, float> land;
		private float radius, tall;

		public StructureMotor(List<Block> blocks, Dictionary<(int, int), List<int>> near, Func<float, float, float> land)
		{
			this.blocks = blocks;
			this.near = near;
			this.land = land;
		}

		/// <summary>Where the body is: the point under its middle, at its feet.</summary>
		public Vector3 At { get; private set; }

		/// <summary>True when the ground fell away further than it follows since it was placed.</summary>
		public bool Fell { get; private set; }

		private static int Bin(float v) => (int)Math.Floor(v);

		// ── Distances ──

		/// <summary>How far a point is outside a box (negative inside), and the way out.</summary>
		private static float Distance(in Block block, Vector3 point, out Vector3 away)
		{
			Vector3 p = block.Turn.Undo(point - block.Centre);
			var q = new Vector3(Math.Abs(p.x) - block.Half.x, Math.Abs(p.y) - block.Half.y, Math.Abs(p.z) - block.Half.z);
			var sign = new Vector3(p.x < 0f ? -1f : 1f, p.y < 0f ? -1f : 1f, p.z < 0f ? -1f : 1f);
			if (q.x <= 0f && q.y <= 0f && q.z <= 0f)
			{
				away = q.x >= q.y && q.x >= q.z ? new Vector3(sign.x, 0f, 0f) : q.y >= q.z ? new Vector3(0f, sign.y, 0f) : new Vector3(0f, 0f, sign.z);
				away = block.Turn.Apply(away);
				return Math.Max(q.x, Math.Max(q.y, q.z));
			}
			var o = new Vector3(Math.Max(q.x, 0f) * sign.x, Math.Max(q.y, 0f) * sign.y, Math.Max(q.z, 0f) * sign.z);
			float length = StructureMath.Length(o);
			away = block.Turn.Apply(o * (1f / length));
			return length;
		}

		/// <summary>How far the capsule standing at <paramref name="feet"/> is from a box, and which way it is pushed.</summary>
		private float Capsule(in Block block, Vector3 feet, out Vector3 away)
		{
			float a = feet.y + radius, b = feet.y + tall - radius;
			// The distance to a box has no second dip along a line, so closing in on the lowest place finds it.
			for (int i = 0; i < 14; i++)
			{
				float u = a + (b - a) * 0.382f, v = a + (b - a) * 0.618f;
				if (Distance(block, new Vector3(feet.x, u, feet.z), out _) <= Distance(block, new Vector3(feet.x, v, feet.z), out _)) b = v;
				else a = u;
			}
			return Distance(block, new Vector3(feet.x, (a + b) * 0.5f, feet.z), out away) - radius;
		}

		private static readonly List<int> none = new List<int>();

		private List<int> Near(float x, float z) => near.TryGetValue((Bin(x), Bin(z)), out List<int> list) ? list : none;

		private bool Beside(in Block block, Vector3 feet)
		{
			return block.High.y >= feet.y && block.Low.y <= feet.y + tall && feet.x >= block.Low.x - radius && feet.x <= block.High.x + radius && feet.z >= block.Low.z - radius && feet.z <= block.High.z + radius;
		}

		/// <summary>True when the capsule touches nothing there but the ground it stands on.</summary>
		private bool Fits(Vector3 feet)
		{
			foreach (int i in Near(feet.x, feet.z))
			{
				Block block = blocks[i];
				if (Beside(block, feet) && Capsule(block, feet, out _) < -0.004f) return false;
			}
			return true;
		}

		/// <summary>Lets the capsule's round foot down from a height until it rests on something.</summary>
		/// <param name="feet">Where the feet come to rest: beside an edge they hang lower than the edge.</param>
		/// <param name="top">How high the spot is it rests on.</param>
		/// <returns>False when it already touches something up there.</returns>
		private bool Rest(float x, float z, float from, out float feet, out float top, out Vector3 normal)
		{
			float ground = land(x, z), y = from + radius;
			normal = new Vector3(0f, 1f, 0f);
			for (int i = 0; i < 80 && y > -60f; i++)
			{
				float least = y - radius - ground;
				var up = new Vector3(0f, 1f, 0f);
				Vector3 away = up, middle = new Vector3(x, y, z);
				foreach (int k in Near(x, z))
				{
					Block block = blocks[k];
					if (block.Low.y > y + radius || x < block.Low.x - radius || x > block.High.x + radius || z < block.Low.z - radius || z > block.High.z + radius) continue;
					float gap = Distance(block, middle, out Vector3 side) - radius;
					// A wall it slides down along holds nothing up.
					if (gap >= least || gap > -Skin && side.y <= 0.05f) continue;
					least = gap;
					away = side;
				}
				if (i == 0 && least < -Skin)
				{
					feet = top = from;
					return false;
				}
				if (least < 5e-4f)
				{
					feet = y - radius;
					top = y - away.y * radius;
					normal = away;
					return true;
				}
				y -= least;
			}
			feet = top = float.NegativeInfinity;
			return true;
		}

		// ── Moving ──

		/// <summary>Puts a body down at a spot, on what is under it there.</summary>
		public void Place(Body body, Vector3 feet)
		{
			radius = body.Radius;
			tall = body.Tall;
			if (Rest(feet.x, feet.z, feet.y + 0.05f, out float y, out _, out _) || Rest(feet.x, feet.z, feet.y + StepUp, out y, out _, out _)) feet.y = Math.Max(y, feet.y - Follow);
			At = feet;
			Fell = false;
		}

		/// <summary>One short move, sliding along what is in the way.</summary>
		private void Shift(Vector3 by)
		{
			Vector3 from = At, to = from + by;
			for (int turn = 0; turn < 6; turn++)
			{
				if (Stand(from, to, out Vector3 at, out Vector3 push))
				{
					Fell |= at.y < from.y - 0.45f;
					At = at;
					Slip();
					return;
				}
				if (push.x == 0f && push.z == 0f) return;
				to = new Vector3(to.x + push.x, from.y, to.z + push.z);
			}
		}

		/// <summary>
		/// With its middle out over an edge a body does not stay: it works its way outward until it drops, unless it is steered
		/// back in.
		/// </summary>
		private void Slip()
		{
			if (Under(At.x, At.z, At.y + 0.1f, out _) > At.y - Follow) return;
			if (!Rest(At.x, At.z, At.y + 0.02f, out float feet, out _, out Vector3 normal) || float.IsInfinity(feet)) return;
			float flat = (float)Math.Sqrt(normal.x * normal.x + normal.z * normal.z);
			if (flat < 0.02f) return;
			Vector3 off = At + new Vector3(normal.x / flat, 0f, normal.z / flat) * (Bit * 0.5f);
			if (!Rest(off.x, off.z, At.y + 0.02f, out feet, out _, out _) || float.IsInfinity(feet)) return;
			off.y = feet;
			if (Fits(off + new Vector3(0f, 0.01f, 0f))) At = off;
		}

		/// <summary>Puts the body down beside where it stands, or says which way it is pushed off.</summary>
		private bool Stand(Vector3 from, Vector3 to, out Vector3 at, out Vector3 push)
		{
			at = new Vector3(to.x, from.y + 0.01f, to.z);
			if (!Rest(to.x, to.z, from.y + StepUp, out float feet, out float top, out Vector3 normal) || float.IsInfinity(feet))
			{
				Blocked(at, true, out push);
				return false;
			}
			float across = StructureMath.Length(new Vector3(to.x - from.x, 0f, to.z - from.z)), climb = feet - from.y;
			if (climb > 0.002f && (climb > across * 1.75f + 0.002f || normal.y < Steep))
			{
				// A step: its top within reach and flat, and room over the head where the body rises and where it goes.
				bool can = top - from.y <= StepUp + 0.005f && Flat(to, normal, top) && Fits(new Vector3(from.x, top + 0.01f, from.z)) && Fits(new Vector3(to.x, top + 0.01f, to.z));
				if (!can)
				{
					Blocked(at, true, out push);
					return false;
				}
			}
			at.y = feet;
			return !Blocked(at, false, out push);
		}

		/// <summary>True when what lies just behind the edge the foot meets is something to stand on, not a rail or a leaning board.</summary>
		private bool Flat(Vector3 to, Vector3 normal, float top)
		{
			float flat = (float)Math.Sqrt(normal.x * normal.x + normal.z * normal.z);
			if (flat < 1e-3f) return true;
			float x = to.x - normal.x * radius, z = to.z - normal.z * radius, inX = -normal.x / flat, inZ = -normal.z / flat;
			for (float reach = 0.02f; reach < 0.11f; reach += 0.04f)
			{
				if (Under(x + inX * reach, z + inZ * reach, top + 0.1f, out Vector3 up) > top - 0.05f && up.y >= Steep) return true;
			}
			return false;
		}

		/// <summary>Two floors that meet leave no gap, whatever the last digit of their measures says.</summary>
		private const float Meet = 0.001f;

		/// <summary>The height of the first thing straight under a point, and which way its face looks.</summary>
		private float Under(float x, float z, float from, out Vector3 normal)
		{
			float best = land(x, z);
			normal = new Vector3(0f, 1f, 0f);
			foreach (int i in Near(x, z))
			{
				Block block = blocks[i];
				if (x < block.Low.x - Meet || x > block.High.x + Meet || z < block.Low.z - Meet || z > block.High.z + Meet) continue;
				Vector3 a = block.Turn.Undo(new Vector3(x, from, z) - block.Centre), d = block.Turn.Undo(new Vector3(0f, -1f, 0f));
				float enter = 0f, leave = 100f;
				int side = -1;
				for (int axis = 0; axis < 3; axis++)
				{
					float half = block.Half[axis] + (Math.Abs(d[axis]) < 0.5f ? Meet : 0f);
					if (Math.Abs(d[axis]) < 1e-6f)
					{
						if (Math.Abs(a[axis]) > half) leave = -1f;
						continue;
					}
					float u = (-half - a[axis]) / d[axis], v = (half - a[axis]) / d[axis];
					if (Math.Min(u, v) > enter)
					{
						enter = Math.Min(u, v);
						side = axis;
					}
					leave = Math.Min(leave, Math.Max(u, v));
				}
				if (leave < enter || side < 0 || from - enter <= best) continue;
				best = from - enter;
				Vector3 face = side == 0 ? block.Turn.X : side == 1 ? block.Turn.Y : block.Turn.Z;
				normal = face.y < 0f ? face * -1f : face;
			}
			return best;
		}

		/// <summary>True when the body is in something there; <paramref name="push"/> leads out of the deepest of them.</summary>
		/// <param name="step">True when it could not step up: even a low edge is in the way then.</param>
		private bool Blocked(Vector3 feet, bool step, out Vector3 push)
		{
			// Where it could not even be let down, the least touch is what stopped it.
			float worst = step ? 0.0006f : -0.003f;
			bool blocked = false;
			push = default;
			foreach (int i in Near(feet.x, feet.z))
			{
				Block block = blocks[i];
				if (!Beside(block, feet)) continue;
				float deep = Capsule(block, feet, out Vector3 away);
				// The ground under the foot carries it; it does not stand in its way.
				if (deep >= worst || !step && away.y >= Steep) continue;
				worst = deep;
				blocked = true;
				float flat = (float)Math.Sqrt(away.x * away.x + away.z * away.z);
				push = flat < 0.05f ? default : new Vector3(away.x / flat, 0f, away.z / flat) * (-deep / flat + 1e-3f);
			}
			return blocked;
		}

		/// <summary>Steers the body along a way as a player does, looking a third of a metre ahead.</summary>
		/// <param name="next">The spot it was going for when it arrived or gave up.</param>
		/// <returns>True when it arrived.</returns>
		public bool Go(IList<Vector3> way, out int next)
		{
			next = 0;
			if (way.Count == 0) return true;
			int stuck = 0;
			for (int tick = 0; tick < way.Count * 6 + 200; tick++)
			{
				while (next < way.Count - 1 && Across(way[next] - At) < 0.32f) next++;
				Vector3 to = way[next] - At;
				if (next == way.Count - 1 && Across(to) < 0.35f) return Math.Abs(to.y) < 0.45f;
				to.y = 0f;
				Vector3 before = At, by = StructureMath.Unit(to) * Bit;
				for (float gone = 0f; gone < Tick - 1e-4f; gone += Bit) Shift(by);
				stuck = Across(At - before) < 0.01f ? stuck + 1 : 0;
				if (stuck >= 25) return false;
			}
			return false;
		}

		/// <summary>What the body touches, for finding out why it is stuck.</summary>
		internal IEnumerable<string> Touching(Vector3 by)
		{
			foreach (int i in Near(At.x, At.z))
			{
				Block block = blocks[i];
				Vector3 at = At + new Vector3(0f, 0.01f, 0f) + by;
				if (!Beside(block, at)) continue;
				float gap = Capsule(block, at, out Vector3 away);
				if (gap < 0.01f) yield return $"{gap:0.000} from {block.Low.x:0.00},{block.Low.y:0.00},{block.Low.z:0.00} to {block.High.x:0.00},{block.High.y:0.00},{block.High.z:0.00}, out {away.x:0.00},{away.y:0.00},{away.z:0.00}";
			}
		}

		private static float Across(Vector3 v) => (float)Math.Sqrt(v.x * v.x + v.z * v.z);
	}
}
