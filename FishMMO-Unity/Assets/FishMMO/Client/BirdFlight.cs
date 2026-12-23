using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The slow circle a bird soars in on rising air: nearly round, nearly level. Everything about it is a function of how
	/// far round it is, so a flight that leaves it carries on from exactly where and how fast it was going.
	/// </summary>
	public readonly struct SoaringCircle
	{
		/// <summary>How far the circle swells and flattens, as a share of its radius.</summary>
		private const float RadiusSway = 0.06f;

		/// <summary>How far it rises and sinks on the way round, metres.</summary>
		private const float HeightSway = 2.5f;

		/// <summary>The view is turned this far in from the way it flies, and this far down: over the land it circles.</summary>
		private const float LookIn = 24f, LookDown = 13f;

		/// <summary>How far it leans into the circle, degrees.</summary>
		private const float Lean = 8f;

		public readonly Vector3 Centre;
		public readonly float Radius;
		/// <summary>Seconds once round.</summary>
		public readonly float Seconds;

		public SoaringCircle(Vector3 centre, float radius, float seconds)
		{
			Centre = centre;
			Radius = Mathf.Max(1f, radius);
			Seconds = Mathf.Max(1f, seconds);
		}

		/// <summary>Metres a second along it.</summary>
		public float Speed => 2f * Mathf.PI * Radius / Seconds;

		/// <summary>Where it is, <paramref name="turn"/> radians round from north, clockwise as seen from above.</summary>
		public Vector3 At(float turn)
		{
			float r = Radius * (1f + RadiusSway * Mathf.Sin(2f * turn + 0.7f));
			return Centre + new Vector3(Mathf.Sin(turn) * r, HeightSway * Mathf.Sin(2f * turn), Mathf.Cos(turn) * r);
		}

		/// <summary>The way it is flying there.</summary>
		public Vector3 Heading(float turn) => (At(turn + 0.01f) - At(turn - 0.01f)).normalized;

		/// <summary>What the bird sees there: ahead, in over the circle and down, leaning into the turn.</summary>
		public Quaternion View(float turn)
		{
			Vector3 heading = Heading(turn);
			float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
			return Quaternion.Euler(LookDown, yaw + LookIn, -Lean);
		}

		/// <summary>The point round the circle whose view looks most nearly at <paramref name="target"/>.</summary>
		public float TurnFacing(Vector3 target)
		{
			float best = 0f, bestAngle = float.MaxValue;
			for (int i = 0; i < 120; i++)
			{
				float turn = i * Mathf.PI / 60f;
				Vector3 to = target - At(turn);
				Vector3 forward = View(turn) * Vector3.forward;
				float angle = Vector2.Angle(new Vector2(to.x, to.z), new Vector2(forward.x, forward.z));
				if (angle < bestAngle)
				{
					bestAngle = angle;
					best = turn;
				}
			}
			return best;
		}
	}

	/// <summary>
	/// A bird's way from its circle in the sky to its perch: on round the circle until the way down is before it, a dive
	/// onto the start of a low route, the route, and a landing at the end of it. Pure arithmetic: no scene, no camera.
	/// </summary>
	public sealed class BirdFlight
	{
		/// <summary>Metres between the path's points.</summary>
		internal const float Step = 1f;

		/// <summary>It leaves the circle once the way down is no further round than this from the way it is flying, degrees.</summary>
		private const float WidestTurn = 110f;

		/// <summary>The most it gains and loses in speed, metres a second each second.</summary>
		private const float SpeedingUp = 18f, SlowingDown = 8f;

		/// <summary>
		/// The quickest it turns, degrees a second: it slows for a sharp turn, as a bird does, so the view never whips round.
		/// It slows no further than <see cref="SlowestTurning"/> for it, and brakes for it this hard.
		/// </summary>
		private const float QuickestTurn = 60f, SlowestTurning = 7f, BrakingForTurn = 14f;

		/// <summary>The way either side of a point that its turn is judged over, metres.</summary>
		private const int TurnReach = 6;

		/// <summary>Its speed on touching the perch.</summary>
		private const float LandingSpeed = 0.6f;

		/// <summary>The end of the path over which it turns from where it flies to what it came to see, metres.</summary>
		public const float LandingMetres = 26f;

		/// <summary>The share of a true banked turn it leans by, and the most it leans, degrees.</summary>
		private const float LeanShare = 0.55f, MostLean = 24f;

		/// <summary>The least of the way, either side of where it is, that its lean is judged over, metres.</summary>
		private const float LeanMetres = 9f;

		/// <summary>How far ahead it looks: this far when slow, and further by this many seconds of flight.</summary>
		private const float LookAheadMetres = 6f, LookAheadSeconds = 0.4f;

		/// <summary>The most it looks down and up while flying, degrees: down a steep dive the land ahead stays in sight.</summary>
		private const float MostDown = 34f, MostUp = 5f;

		private readonly Vector3[] points;
		private readonly float[] speeds;

		/// <summary>The path's length, metres.</summary>
		public float Length { get; }

		/// <summary>Where along it the low route starts, metres.</summary>
		public float RouteStart { get; }

		/// <summary>How long the flight takes, seconds.</summary>
		public float Seconds { get; }

		/// <param name="circle">The circle it leaves.</param>
		/// <param name="turn">How far round it is on leaving.</param>
		/// <param name="route">The low route, from where the dive comes down to the perch; two points or more.</param>
		/// <param name="diveSpeed">The fastest it flies on the way down.</param>
		/// <param name="routeSpeed">Its speed along the route.</param>
		public BirdFlight(SoaringCircle circle, float turn, IReadOnlyList<Vector3> route, float diveSpeed, float routeSpeed)
		{
			var raw = new List<Vector3>();
			Vector3 join = route[0];
			Vector3 joinHeading = (route[1] - route[0]).normalized;
			float left = Leave(circle, turn, join, raw);
			Curve(raw, circle.Heading(left), 1.2f, join, joinHeading, 1.2f);
			float before = Measure(raw);
			for (int i = 1; i < route.Count; i++)
			{
				raw.Add(route[i]);
			}
			points = Smooth(Even(raw));
			Length = (points.Length - 1) * Step;
			RouteStart = Mathf.Min(before, Length);
			speeds = Speeds(circle.Speed, diveSpeed, routeSpeed);
			float seconds = 0f;
			for (int i = 1; i < speeds.Length; i++)
			{
				seconds += Step / Mathf.Max(LandingSpeed, (speeds[i] + speeds[i - 1]) * 0.5f);
			}
			Seconds = seconds;
		}

		/// <summary>The path <paramref name="metres"/> along it.</summary>
		public Vector3 At(float metres)
		{
			float f = Mathf.Clamp(metres, 0f, Length) / Step;
			int i = Mathf.Min((int)f, points.Length - 2);
			return Vector3.Lerp(points[i], points[i + 1], f - i);
		}

		/// <summary>How fast it flies there, metres a second.</summary>
		public float SpeedAt(float metres)
		{
			float f = Mathf.Clamp(metres, 0f, Length) / Step;
			int i = Mathf.Min((int)f, speeds.Length - 2);
			return Mathf.Max(LandingSpeed, Mathf.Lerp(speeds[i], speeds[i + 1], f - i));
		}

		/// <summary>What it sees there: where it is about to be, leaning into its turns.</summary>
		public Quaternion View(float metres)
		{
			float speed = SpeedAt(metres);
			float reach = LookAheadMetres + speed * LookAheadSeconds;
			Vector3 ahead = Beyond(metres + reach) - At(metres);
			if (ahead.sqrMagnitude < 1e-4f)
			{
				return Quaternion.identity;
			}
			float level = new Vector2(ahead.x, ahead.z).magnitude;
			ahead.y = Mathf.Clamp(ahead.y, -level * Mathf.Tan(MostDown * Mathf.Deg2Rad), level * Mathf.Tan(MostUp * Mathf.Deg2Rad));
			// How sharply the way turns here, for the lean: its heading a little before against a little after.
			// Over a fair stretch even when slow, so it rolls into a turn rather than snapping into it.
			float stretch = Mathf.Max(LeanMetres, reach * 0.5f);
			Vector3 was = Beyond(metres) - Beyond(metres - stretch);
			Vector3 will = Beyond(metres + stretch) - Beyond(metres);
			float turned = Vector2.SignedAngle(new Vector2(will.x, will.z), new Vector2(was.x, was.z));
			float perMetre = turned * Mathf.Deg2Rad / stretch;
			float lean = Mathf.Atan(speed * speed * perMetre / 9.81f) * Mathf.Rad2Deg * LeanShare;
			return Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(lean, -MostLean, MostLean));
		}

		/// <summary>How far into the landing it is there: 0 until its last <see cref="LandingMetres"/>, 1 on the perch.</summary>
		public float Landing(float metres) => Mathf.SmoothStep(0f, 1f, 1f - (Length - metres) / LandingMetres);

		/// <summary>The path, carried on straight past either end.</summary>
		private Vector3 Beyond(float metres)
		{
			if (metres > Length)
			{
				return points[points.Length - 1] + (points[points.Length - 1] - points[points.Length - 2]) * ((metres - Length) / Step);
			}
			return metres < 0f ? points[0] + (points[0] - points[1]) * (-metres / Step) : At(metres);
		}

		/// <summary>On round the circle until the way down is before it; answers how far round it left.</summary>
		private static float Leave(SoaringCircle circle, float turn, Vector3 join, List<Vector3> into)
		{
			float stride = Step / circle.Radius;
			float last = turn + 2f * Mathf.PI;
			for (; ; turn += stride)
			{
				Vector3 at = circle.At(turn);
				into.Add(at);
				Vector3 to = join - at, heading = circle.Heading(turn);
				if (turn >= last || Vector2.Angle(new Vector2(to.x, to.z), new Vector2(heading.x, heading.z)) <= WidestTurn)
				{
					return turn;
				}
			}
		}

		/// <summary>
		/// One curve on from the last point, from one way of flying to another. The pulls are how far either way is held, as
		/// shares of the distance between.
		/// </summary>
		internal static void Curve(List<Vector3> into, Vector3 heading, float pull, Vector3 to, Vector3 toHeading, float toPull)
		{
			Vector3 from = into[into.Count - 1];
			float distance = Vector3.Distance(from, to);
			Vector3 a = heading * (distance * pull), b = toHeading * (distance * toPull);
			int count = Mathf.Max(8, Mathf.CeilToInt(distance / Step));
			for (int i = 1; i <= count; i++)
			{
				float t = i / (float)count, t2 = t * t, t3 = t2 * t;
				into.Add((2f * t3 - 3f * t2 + 1f) * from + (t3 - 2f * t2 + t) * a + (3f * t2 - 2f * t3) * to + (t3 - t2) * b);
			}
		}

		private static float Measure(List<Vector3> line)
		{
			float length = 0f;
			for (int i = 1; i < line.Count; i++)
			{
				length += Vector3.Distance(line[i - 1], line[i]);
			}
			return length;
		}

		/// <summary>The line's points again, <see cref="Step"/> apart (the last a little less, moved out to a whole step).</summary>
		internal static Vector3[] Even(List<Vector3> line)
		{
			int count = Mathf.Max(2, Mathf.RoundToInt(Measure(line) / Step) + 1);
			var even = new Vector3[count];
			float apart = Measure(line) / (count - 1), gone = 0f;
			int segment = 1;
			even[0] = line[0];
			for (int i = 1; i < count - 1; i++)
			{
				float want = i * apart;
				while (segment < line.Count - 1 && gone + Vector3.Distance(line[segment - 1], line[segment]) < want)
				{
					gone += Vector3.Distance(line[segment - 1], line[segment]);
					segment++;
				}
				float length = Vector3.Distance(line[segment - 1], line[segment]);
				even[i] = Vector3.Lerp(line[segment - 1], line[segment], length > 1e-5f ? (want - gone) / length : 0f);
			}
			even[count - 1] = line[line.Count - 1];
			return even;
		}

		/// <summary>Rounds the corners where one part meets the next; the ends stay where they are.</summary>
		internal static Vector3[] Smooth(Vector3[] line)
		{
			const int reach = 4;
			var smooth = new Vector3[line.Length];
			for (int i = 0; i < line.Length; i++)
			{
				int r = Mathf.Min(reach, Mathf.Min(i, line.Length - 1 - i));
				Vector3 sum = Vector3.zero;
				for (int k = -r; k <= r; k++)
				{
					sum += line[i + k];
				}
				smooth[i] = sum / (2 * r + 1);
			}
			return smooth;
		}

		/// <summary>The speed at each point: the dive's, then the route's, never gained or lost faster than a bird could.</summary>
		private float[] Speeds(float start, float diveSpeed, float routeSpeed)
		{
			var v = new float[points.Length];
			for (int i = 0; i < v.Length; i++)
			{
				v[i] = Mathf.Min(i * Step < RouteStart ? diveSpeed : routeSpeed, TurningSpeed(i));
			}
			v[0] = start;
			v[v.Length - 1] = LandingSpeed;
			for (int i = 1; i < v.Length; i++)
			{
				v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[i - 1] * v[i - 1] + 2f * SpeedingUp * Step));
			}
			for (int i = v.Length - 2; i > 0; i--)
			{
				float braking = i * Step < RouteStart ? BrakingForTurn : SlowingDown;
				v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[i + 1] * v[i + 1] + 2f * braking * Step));
			}
			return v;
		}

		/// <summary>The fastest it can take the turn at a point.</summary>
		private float TurningSpeed(int i)
		{
			int before = Mathf.Min(i, TurnReach), after = Mathf.Min(points.Length - 1 - i, TurnReach);
			if (before == 0 || after == 0)
			{
				return float.MaxValue;
			}
			float turned = Vector3.Angle(points[i] - points[i - before], points[i + after] - points[i]);
			float perMetre = turned / ((before + after) * 0.5f * Step);
			return Mathf.Max(SlowestTurning, QuickestTurn / Mathf.Max(perMetre, 1e-3f));
		}
	}
}
