using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The per-bone narrow phase of a lag-compensated hit: after the whole-body colliders have said a shot reached a
	/// character, its baked hitboxes at the rewound tick say whether it reached a bone, and which.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Additive, and switchable.</b> The whole-body query still runs and still finds the candidates; this only rebuilds
	/// hitboxes for the characters a shot is tested against, and only refines or rejects their hits. A character with no
	/// baked tracks, a pose the tracks do not cover, or <see cref="PerBoneHits"/> off answers
	/// <see cref="HitboxTestResult.NoTracks"/>, and the whole-body hit stands exactly as before.
	/// </para>
	/// <para>
	/// <b>What it cannot add.</b> The whole body is the broad phase, so a bone the whole-body collider does not enclose (a
	/// fist at full reach outside the capsule) is never a candidate. Per-bone hits only ever take hits away and move them
	/// onto a bone; they never find a hit the whole body missed.
	/// </para>
	/// <para>
	/// <b>Server only in effect.</b> A client predicting its own shot keeps the whole body: it has no history to rewind,
	/// and the server's answer corrects a predicted hit it rejects as it corrects any other.
	/// </para>
	/// <para>
	/// <b>Allocates nothing.</b> One capsule buffer per thread, sized once for the largest set.
	/// </para>
	/// </remarks>
	public static class HitboxQuery
	{
		/// <summary>The scene-server configuration key: 1 turns per-bone hits on, 0 off.</summary>
		public const string PerBoneHitsKey = "PerBoneHits";

		/// <summary>
		/// Whether hits are refined by baked per-bone hitboxes. On by default: the gate test (<c>HitboxGateTests</c>) holds
		/// the tracks to the animated bones. The configuration's <see cref="PerBoneHitsKey"/> (0) or <c>/admin perbonehits off</c>
		/// falls back to whole-body hits.
		/// </summary>
		/// <remarks>Also what makes the server record poses at all; off, the cost is a branch per recorded character.</remarks>
		public static bool PerBoneHits = true;

		private sealed class Scratch
		{
			public readonly HitboxCapsule[] World = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
		}

		/// <summary>The tracker of the character whose body is <paramref name="body"/>, or null.</summary>
		public static CharacterHitboxTracker TrackerOf(ICharacter character)
		{
			GameObject body = character?.GameObject;
			return body != null && body.TryGetComponent(out CharacterPositionHistory history) ? history.Hitboxes : null;
		}

		/// <summary>
		/// A ray (or a sphere swept along one, with <paramref name="inflate"/> above zero) against a character's hitboxes at
		/// <paramref name="target"/>; an invalid target is the present.
		/// </summary>
		/// <param name="character">The character the whole-body query hit.</param>
		/// <param name="target">The tick the shooter saw, as the rewind scope that surrounds this call resolved it.</param>
		/// <param name="origin">Where the ray starts.</param>
		/// <param name="direction">Unit direction.</param>
		/// <param name="maxDistance">How far the ray reaches.</param>
		/// <param name="inflate">The swept shape's radius; zero for a ray.</param>
		/// <param name="hit">The nearest bone crossed.</param>
		public static HitboxTestResult Raycast(ICharacter character, RewindTarget target, Vector3 origin, Vector3 direction,
			float maxDistance, float inflate, out HitboxHit hit)
		{
			hit = default;
			if (!PerBoneHits)
			{
				return HitboxTestResult.NoTracks;
			}
			return Raycast(TrackerOf(character), target, origin, direction, maxDistance, inflate, out hit);
		}

		/// <summary><see cref="Raycast(ICharacter, RewindTarget, Vector3, Vector3, float, float, out HitboxHit)"/> on a tracker, whatever the switch says. For tests and tools.</summary>
		public static HitboxTestResult Raycast(CharacterHitboxTracker tracker, RewindTarget target, Vector3 origin, Vector3 direction,
			float maxDistance, float inflate, out HitboxHit hit)
		{
			hit = default;
			if (tracker == null)
			{
				return HitboxTestResult.NoTracks;
			}
			HitboxCapsule[] world = CopyScratch<Scratch>.Value.World;
			if (!tracker.TryGetWorldCapsules(target, world, out int count))
			{
				return HitboxTestResult.NoTracks;
			}
			return Nearest(tracker.Set, world, count, origin, direction, maxDistance, inflate, out hit);
		}

		/// <summary>The nearest of <paramref name="count"/> world capsules a ray (grown by <paramref name="inflate"/>) crosses.</summary>
		public static HitboxTestResult Nearest(HitboxTrackSet set, HitboxCapsule[] capsules, int count, Vector3 origin, Vector3 direction,
			float maxDistance, float inflate, out HitboxHit hit)
		{
			hit = default;
			float best = float.MaxValue;
			int bestIndex = -1;
			for (int i = 0; i < count; i++)
			{
				HitboxCapsule c = capsules[i];
				if (RayCapsule(origin, direction, c.A, c.B, c.Radius + inflate, out float t) && t <= maxDistance && t < best)
				{
					best = t;
					bestIndex = i;
				}
			}
			if (bestIndex < 0)
			{
				return HitboxTestResult.Miss;
			}
			HitboxCapsule nearest = capsules[bestIndex];
			Vector3 point = origin + direction * best;
			Vector3 away = point - ClosestOnSegment(nearest.A, nearest.B, point);
			hit.Hitbox = nearest.Hitbox;
			hit.Bone = set != null && nearest.Hitbox >= 0 && nearest.Hitbox < set.Hitboxes.Length ? set.Hitboxes[nearest.Hitbox].From : HumanBodyBones.LastBone;
			hit.Distance = best;
			hit.Point = point;
			hit.Normal = away.sqrMagnitude > 1e-10f ? away.normalized : -direction;
			return HitboxTestResult.Hit;
		}

		/// <summary>
		/// Where a ray from <paramref name="origin"/> along unit <paramref name="direction"/> first meets the capsule
		/// <paramref name="a"/>–<paramref name="b"/> of <paramref name="radius"/>; zero when it starts inside.
		/// </summary>
		public static bool RayCapsule(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, float radius, out float t)
		{
			t = float.MaxValue;
			float r2 = radius * radius;
			if ((origin - ClosestOnSegment(a, b, origin)).sqrMagnitude <= r2)
			{
				t = 0f;
				return true;
			}
			bool found = false;
			Vector3 ba = b - a;
			float baba = Vector3.Dot(ba, ba);
			if (baba > 1e-10f)
			{
				// The side: the infinite cylinder, kept only where the crossing lies between the two ends.
				Vector3 oa = origin - a;
				float bard = Vector3.Dot(ba, direction);
				float baoa = Vector3.Dot(ba, oa);
				float rdoa = Vector3.Dot(direction, oa);
				float oaoa = Vector3.Dot(oa, oa);
				float qa = baba - bard * bard;
				if (qa > 1e-10f)
				{
					float qb = baba * rdoa - baoa * bard;
					float qc = baba * oaoa - baoa * baoa - r2 * baba;
					float h = qb * qb - qa * qc;
					if (h >= 0f)
					{
						float side = (-qb - Mathf.Sqrt(h)) / qa;
						float y = baoa + side * bard;
						if (side >= 0f && y > 0f && y < baba)
						{
							t = side;
							found = true;
						}
					}
				}
			}
			// The two ends.
			if (RaySphere(origin, direction, a, r2, out float ta) && ta < t)
			{
				t = ta;
				found = true;
			}
			if (RaySphere(origin, direction, b, r2, out float tb) && tb < t)
			{
				t = tb;
				found = true;
			}
			return found;
		}

		private static bool RaySphere(Vector3 origin, Vector3 direction, Vector3 center, float r2, out float t)
		{
			Vector3 oc = origin - center;
			float b = Vector3.Dot(oc, direction);
			float c = Vector3.Dot(oc, oc) - r2;
			float h = b * b - c;
			t = 0f;
			if (h < 0f)
			{
				return false;
			}
			t = -b - Mathf.Sqrt(h);
			return t >= 0f;
		}

		/// <summary>The point of segment <paramref name="a"/>–<paramref name="b"/> nearest <paramref name="p"/>.</summary>
		public static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
		{
			Vector3 ab = b - a;
			float length2 = Vector3.Dot(ab, ab);
			if (length2 < 1e-12f)
			{
				return a;
			}
			float u = Mathf.Clamp01(Vector3.Dot(p - a, ab) / length2);
			return a + ab * u;
		}
	}
}
