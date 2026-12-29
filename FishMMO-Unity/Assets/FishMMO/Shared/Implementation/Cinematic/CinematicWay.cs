using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A camera's way through rooms and passages, as somebody unhurried would walk it: slower round the bends, looking a few
	/// steps ahead, coming to rest at the end and turning round there once to see the place. Pure arithmetic over time, so the
	/// game and a film made in the editor show the very same.
	/// </summary>
	public sealed class CinematicWay
	{
		/// <summary>Poses a second it is worked out for.</summary>
		private const int PerSecond = 60;

		/// <summary>Metres between the line's points.</summary>
		private const float Gap = 0.1f;

		/// <summary>The longest way it is worked out for, seconds.</summary>
		private const int MostSeconds = 900;

		/// <summary>The quickest the view turns round a bend, degrees a second, and the least of its speed it slows to for one.</summary>
		private const float QuickestTurn = 55f, SlowestShare = 0.35f;

		/// <summary>Metres ahead that it looks, metres either side that a bend is judged over, and metres its speed changes over.</summary>
		private const float LooksAhead = 5f, BendReach = 2.5f, SpeedReach = 2f;

		/// <summary>The share of a climb it looks up or down by.</summary>
		private const float Tilt = 0.55f;

		/// <summary>Seconds over which it sets off, over which its view is evened out, and that it rests at the end of the turn.</summary>
		private const float SetsOff = 1.5f, Even = 0.4f, Rests = 0.5f;

		private readonly Vector3[] places, looks;

		/// <summary>Metres along the line.</summary>
		public float Length { get; }

		/// <summary>Seconds until it comes to rest at the end, and in all.</summary>
		public float Arrives { get; }
		public float Seconds => (places.Length - 1) / (float)PerSecond;

		/// <param name="line">Where it goes, in the world; two points or more.</param>
		/// <param name="speed">Metres a second where it is straight.</param>
		/// <param name="size">How many times larger than usual the place is built.</param>
		/// <param name="longest">The most seconds the way itself may take: it hurries to keep to it. 0 for as long as it takes.</param>
		/// <param name="turn">Degrees it turns round at the end; negative to the left.</param>
		/// <param name="turnSeconds">Seconds that takes.</param>
		public CinematicWay(IReadOnlyList<Vector3> line, float speed, float size = 1f, float longest = 0f, float turn = 0f, float turnSeconds = 7f)
		{
			size = Mathf.Max(0.1f, size);
			Vector3[] fine = Steps(line);
			int count = fine.Length;
			Length = (count - 1) * Gap;
			float[] speeds = Speeds(fine, Mathf.Max(0.2f, speed) * size, size, longest);

			var at = new List<Vector3>();
			var view = new List<Vector3>();
			Vector3 last = Along(fine, LooksAhead * size) - fine[0];
			last = last.sqrMagnitude > 1e-6f ? last.normalized : Vector3.forward;
			const float dt = 1f / PerSecond;
			float gone = 0f, off = 0f;
			while (gone < Length - 0.02f && at.Count < MostSeconds * PerSecond)
			{
				Vector3 here = Along(fine, gone), ahead = Along(fine, gone + LooksAhead * size) - here;
				ahead.y *= Tilt;
				if (ahead.magnitude > 1.2f * size)
				{
					last = ahead.normalized;
				}
				at.Add(here);
				view.Add(last);
				off = Mathf.Min(1f, off + dt / SetsOff);
				float now = speeds[Mathf.Clamp((int)(gone / Gap), 0, count - 1)] * Mathf.SmoothStep(0.05f, 1f, off);
				gone += Mathf.Min(now, 0.15f + Mathf.Sqrt(3.5f * size * (Length - gone))) * dt;
			}
			at.Add(fine[count - 1]);
			view.Add(last);
			Arrives = (at.Count - 1) * dt;
			if (turn != 0f && turnSeconds > Rests)
			{
				Vector3 heading = new Vector3(last.x, 0f, last.z).normalized;
				int turning = Mathf.CeilToInt(turnSeconds * PerSecond);
				for (int i = 1; i <= turning; i++)
				{
					float share = Mathf.SmoothStep(0f, 1f, i * dt / (turnSeconds - Rests));
					at.Add(fine[count - 1] + Vector3.up * (Mathf.SmoothStep(0f, 1f, i / (float)turning) * 0.25f * size));
					view.Add(Quaternion.Euler(0f, turn * share, 0f) * heading);
				}
			}
			places = at.ToArray();
			looks = Smooth(view.ToArray(), Even * PerSecond);
		}

		private CinematicWay(Vector3[] places, Vector3[] looks, float length, float arrives)
		{
			this.places = places;
			this.looks = looks;
			Length = length;
			Arrives = arrives;
		}

		/// <summary>The quickest a gliding view turns, degrees a second, and the most a curve pulls sideways, metres a second squared.</summary>
		private const float QuickestSweep = 21f, MostPull = 3.2f;

		/// <summary>The same where it goes round corner after corner, and how much shorter the view is evened out there.</summary>
		private const float CornerSweep = 36f, CornerRound = 0.24f;

		/// <summary>
		/// A long glide through the open, as a bird would make it: it looks to what is worth seeing on the way, and
		/// slows down wherever the view would otherwise turn faster than one can follow.
		/// </summary>
		/// <param name="line">Where it goes, in the world; two points or more, already a smooth curve.</param>
		/// <param name="sights">Which way to look from each point of the line.</param>
		/// <param name="speed">Metres a second where nothing slows it.</param>
		/// <param name="most">In each X how fast it may go at that point of the line, where that differs, and in Y from 0 to 1 how much it is a way of many corners, where the view follows them closely; null for the same all along.</param>
		/// <param name="round">Metres the view is evened out over.</param>
		/// <param name="longest">The most seconds it may take: it hurries a little to keep to it. 0 for as long as it takes.</param>
		public static CinematicWay Glide(IReadOnlyList<Vector3> line, IReadOnlyList<Vector3> sights, float speed, float round, float longest = 0f, IReadOnlyList<Vector3> most = null)
		{
			Vector3[] fine = Steps(line);
			int count = fine.Length, reach = Mathf.Max(1, Mathf.RoundToInt(1f / Gap));
			float length = (count - 1) * Gap;
			var views = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				views[i] = sights[Mathf.Min(sights.Count - 1, (int)((long)i * sights.Count / count))];
			}
			Vector3 Said(int i) => most == null ? new Vector3(speed, 0f, 0f) : most[Mathf.Min(most.Count - 1, (int)((long)i * most.Count / count))];
			// As angles: halfway between two opposite ways lies straight up, and nobody turns round over the top.
			Vector3[] angles = Angles(views), close = most == null ? null : Smooth(Smooth(angles, round * CornerRound / Gap), round * CornerRound / Gap);
			angles = Smooth(Smooth(angles, round * 0.7f / Gap), round * 0.7f / Gap);
			for (int i = 0; i < count; i++)
			{
				angles[i] = close == null ? angles[i] : Vector3.Lerp(angles[i], close[i], Said(i).y);
				views[i] = Way(angles[i]);
			}
			var fast = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				int was = Mathf.Max(0, i - reach), will = Mathf.Min(count - 1, i + reach);
				float turned = Vector3.Angle(views[was], views[will]) / ((will - was) * Gap);
				float bend = Vector3.Angle(fine[i] - fine[was], fine[will] - fine[i]) * Mathf.Deg2Rad / (reach * Gap);
				fast[i].x = Mathf.Clamp(Mathf.Min(Mathf.Lerp(QuickestSweep, CornerSweep, Said(i).y) / Mathf.Max(turned, 0.01f), Mathf.Sqrt(MostPull / Mathf.Max(bend, 1e-4f))), speed * 0.12f, Mathf.Min(speed, Said(i).x));
			}
			// The slowest of all that is near, so that it has slowed down before it gets there.
			int before = Mathf.RoundToInt(round * 0.8f / Gap);
			var slow = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				float least = speed;
				int near = Mathf.RoundToInt(before * Mathf.Lerp(1f, 0.35f, Said(i).y));
				for (int k = Mathf.Max(0, i - near); k <= Mathf.Min(count - 1, i + near); k += 3)
				{
					least = Mathf.Min(least, fast[k].x);
				}
				slow[i].x = least;
			}
			slow = Smooth(slow, round * 0.4f / Gap);
			float seconds = 0f;
			for (int i = 0; i < count; i++)
			{
				seconds += Gap / slow[i].x;
			}
			float quicker = longest > 0f ? Mathf.Clamp(seconds / longest, 1f, 1.5f) : 1f;

			const float dt = 1f / PerSecond;
			var at = new List<Vector3>();
			var view1 = new List<Vector3>();
			float along = 0f, clock = 0f;
			// At rest for a moment, so that even its first step is a soft one.
			for (int i = 0; i < PerSecond / 2; i++)
			{
				at.Add(fine[0]);
				view1.Add(angles[0]);
			}
			while (along < length - 0.03f && at.Count < MostSeconds * PerSecond)
			{
				at.Add(Along(fine, along));
				view1.Add(Along(angles, along));
				float now = slow[Mathf.Clamp((int)(along / Gap), 0, count - 1)].x * quicker * Mathf.SmoothStep(0.03f, 1f, clock / 3f);
				along += Mathf.Min(now, 0.08f + Mathf.Sqrt(3f * (length - along))) * dt;
				clock += dt;
			}
			float arrives = at.Count * dt;
			for (int i = 0; i < PerSecond * 3 / 2; i++)
			{
				at.Add(fine[count - 1]);
				view1.Add(angles[count - 1]);
			}
			return new CinematicWay(Smooth(at, 0.25f * PerSecond), Array.ConvertAll(Smooth(view1, 0.35f * PerSecond), Way), length, arrives);
		}

		/// <summary>Views as how far round and how far up, in degrees; round goes on past a full turn, so that what is next to each other stays so.</summary>
		private static Vector3[] Angles(IReadOnlyList<Vector3> views)
		{
			var angles = new Vector3[views.Count];
			float round = 0f;
			for (int i = 0; i < angles.Length; i++)
			{
				Vector3 view = views[i];
				float flat = Mathf.Sqrt(view.x * view.x + view.z * view.z);
				round = flat > 1e-4f ? round + Mathf.DeltaAngle(round, Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg) : round;
				angles[i] = new Vector3(round, Mathf.Atan2(view.y, flat) * Mathf.Rad2Deg, 0f);
			}
			return angles;
		}

		private static Vector3 Way(Vector3 angles) => Quaternion.Euler(-angles.y, angles.x, 0f) * Vector3.forward;

		/// <summary>From some views over to others, so much of each as is said; round about, never over the top.</summary>
		public static void Over(IList<Vector3> views, int from, IReadOnlyList<Vector3> to, Func<int, float> share)
		{
			var was = new List<Vector3>();
			for (int i = from; i < views.Count; i++)
			{
				was.Add(views[i]);
			}
			Vector3[] a = Angles(was), b = Angles(to);
			// The shorter way round at the end, where it matters, and the same way round all along.
			float turns = Mathf.Round((a[a.Length - 1].x - b[a.Length - 1].x) / 360f) * 360f;
			for (int i = 0; i < a.Length; i++)
			{
				b[i].x += turns;
				views[from + i] = Way(Vector3.Lerp(a[i], b[i], share(i)));
			}
		}

		/// <summary>The most degrees its view turns in any second.</summary>
		public float QuickestTurnSeen()
		{
			float most = 0f;
			for (int i = PerSecond / 4; i < looks.Length; i++)
			{
				most = Mathf.Max(most, Vector3.Angle(looks[i - PerSecond / 4], looks[i]) * 4f);
			}
			return most;
		}

		/// <summary>Where it is and what it sees after so many seconds; at rest before the start and after the end.</summary>
		public void Pose(float seconds, out Vector3 position, out Quaternion rotation)
		{
			float f = Mathf.Clamp(seconds * PerSecond, 0f, places.Length - 1);
			int i = Mathf.Min((int)f, places.Length - 2);
			position = Vector3.Lerp(places[i], places[i + 1], f - i);
			Vector3 look = Vector3.Slerp(looks[i], looks[i + 1], f - i);
			rotation = look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look) : Quaternion.identity;
		}

		/// <summary>The first second at which it is within <paramref name="reach"/> metres of a place, as seen from above, and no more than <paramref name="height"/> over or under it; -1 for never.</summary>
		public float Passes(Vector3 place, float reach, float height)
		{
			for (int i = 0; i < places.Length; i++)
			{
				Vector3 off = places[i] - place;
				if (Mathf.Abs(off.y) <= height && off.x * off.x + off.z * off.z <= reach * reach)
				{
					return i / (float)PerSecond;
				}
			}
			return -1f;
		}

		/// <summary>The line's points again, <see cref="Gap"/> apart.</summary>
		private static Vector3[] Steps(IReadOnlyList<Vector3> line)
		{
			float length = 0f;
			for (int i = 1; i < line.Count; i++)
			{
				length += Vector3.Distance(line[i - 1], line[i]);
			}
			int count = Mathf.Max(2, Mathf.RoundToInt(length / Gap) + 1);
			var fine = new Vector3[count];
			float apart = length / (count - 1), before = 0f;
			int part = 1;
			fine[0] = line[0];
			for (int i = 1; i < count - 1; i++)
			{
				float want = i * apart;
				while (part < line.Count - 1 && before + Vector3.Distance(line[part - 1], line[part]) < want)
				{
					before += Vector3.Distance(line[part - 1], line[part]);
					part++;
				}
				float long1 = Vector3.Distance(line[part - 1], line[part]);
				fine[i] = Vector3.Lerp(line[part - 1], line[part], long1 > 1e-5f ? (want - before) / long1 : 0f);
			}
			fine[count - 1] = line[line.Count - 1];
			return fine;
		}

		private static Vector3 Along(Vector3[] fine, float metres)
		{
			float f = Mathf.Clamp(metres / Gap, 0f, fine.Length - 1);
			int i = Mathf.Min((int)f, fine.Length - 2);
			return Vector3.Lerp(fine[i], fine[i + 1], f - i);
		}

		/// <summary>How fast it goes at each point: slower round bends, so the view never turns faster than one can follow.</summary>
		private static float[] Speeds(Vector3[] fine, float speed, float size, float longest)
		{
			int count = fine.Length, reach = Mathf.Max(1, Mathf.RoundToInt(BendReach * size / Gap));
			var fast = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				Vector3 was = fine[i] - fine[Mathf.Max(0, i - reach)], will = fine[Mathf.Min(count - 1, i + reach)] - fine[i];
				was.y = will.y = 0f;
				float bend = was.sqrMagnitude < 0.01f || will.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(was, will);
				float round = bend < 1f ? speed : QuickestTurn / (bend / (reach * Gap));
				fast[i].x = Mathf.Clamp(round, speed * SlowestShare, speed);
			}
			fast = Smooth(fast, SpeedReach * size / Gap);
			float seconds = 0f;
			for (int i = 0; i < count; i++)
			{
				seconds += Gap / fast[i].x;
			}
			float quicker = longest > 0f ? Mathf.Max(1f, seconds / longest) : 1f;
			var speeds = new float[count];
			for (int i = 0; i < count; i++)
			{
				speeds[i] = fast[i].x * quicker;
			}
			return speeds;
		}

		/// <summary>Evened out over so many points either side, the nearest counting most; the ends stay as they are.</summary>
		public static Vector3[] Smooth(IReadOnlyList<Vector3> from, float over)
		{
			int reach = Mathf.CeilToInt(over * 2.5f), count = from.Count;
			var weight = new float[reach + 1];
			for (int i = 0; i <= reach; i++)
			{
				weight[i] = Mathf.Exp(-i * i / (2f * Mathf.Max(1e-4f, over * over)));
			}
			var to = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				int most = Mathf.Min(reach, Mathf.Min(i, count - 1 - i));
				Vector3 sum = from[i];
				float all = 1f;
				for (int k = 1; k <= most; k++)
				{
					sum += (from[i - k] + from[i + k]) * weight[k];
					all += 2f * weight[k];
				}
				to[i] = sum / all;
			}
			return to;
		}
	}
}
