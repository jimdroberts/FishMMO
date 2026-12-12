using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server diagnostic: an NPC's swing that overlaps a player's body where the player's transform stands, yet whose sweep
	/// did not hit that player. Each such step is logged with where the transform puts the body, where physics holds its
	/// collider and its rigidbody, and the swing's box; a few overlapping steps that did hit are logged beside them to compare.
	/// </summary>
	/// <remarks>
	/// The sweep of a server-driven caster asks the live physics scene (no rewind, no per-bone refinement), so a body found by
	/// geometry and missed by the query means physics holds the collider somewhere other than the transform. Only the
	/// caster's observers are looked at (the players who can be near it), and only boxes. Logging stops after
	/// <see cref="MaximumMissLines"/> misses and <see cref="MaximumHitLines"/> hits; the counts go on.
	/// </remarks>
	internal static class NpcSwingMissProbe
	{
		/// <summary>Off: nothing is looked at.</summary>
		public static bool Enabled = true;

		public const int MaximumMissLines = 200;
		public const int MaximumHitLines = 40;

		/// <summary>How far inside the body the box must reach to count as overlapping, in metres: rounding is not a miss.</summary>
		private const float OverlapDepth = 0.05f;

		/// <summary>Points along the body's segment the box is measured to.</summary>
		private const int SegmentSamples = 9;

		public static long Overlapped, Missed;
		private static int missLines, hitLines;

		/// <summary>
		/// Looks at one server sweep of a server-driven caster's box: <paramref name="hits"/> are its first
		/// <paramref name="count"/> results.
		/// </summary>
		public static void Look(ICharacter caster, Ability ability, Collider shape, Transform shapeTransform, Vector3 from, Vector3 to,
			List<AbilitySweepHit> hits, int count, uint tick)
		{
			if (!Enabled || (missLines >= MaximumMissLines && hitLines >= MaximumHitLines) || caster == null || caster is IPlayerCharacter ||
				!(shape is BoxCollider box) || shapeTransform == null)
			{
				return;
			}
			NetworkObject casterObject = caster.NetworkObject;
			if (casterObject == null || casterObject.Observers == null || casterObject.Observers.Count == 0)
			{
				return;
			}
			Vector3 center = from + AbilityObjectSweep.CenterOffset(shape, shapeTransform);
			Vector3 halfExtents = AbilityObjectSweep.WorldHalfExtents(box, shapeTransform);
			Quaternion rotation = shapeTransform.rotation;
			float reach = halfExtents.magnitude + (to - from).magnitude;

			foreach (NetworkConnection connection in casterObject.Observers)
			{
				NetworkObject first = connection != null ? connection.FirstObject : null;
				if (first == null || !first.TryGetComponent(out IPlayerCharacter player) || !(player.Collider is CapsuleCollider capsule))
				{
					continue;
				}
				Transform body = player.Transform;
				Vector3 bodyCenter = body.TransformPoint(capsule.center);
				if ((bodyCenter - center).sqrMagnitude > (reach + capsule.height * 2f) * (reach + capsule.height * 2f))
				{
					continue;
				}
				AbilityObjectSweep.ResolveCapsule(capsule, body, bodyCenter, out Vector3 point0, out Vector3 point1, out float radius);
				float gap = DistanceToBox(point0, point1, center, halfExtents, rotation) - radius;
				if (gap > -OverlapDepth)
				{
					continue;
				}
				bool hit = false;
				for (int i = 0; i < count && i < hits.Count; ++i)
				{
					Collider struck = hits[i].Collider;
					if (struck != null && (struck == capsule || struck.transform.IsChildOf(body)))
					{
						hit = true;
						break;
					}
				}
				Overlapped++;
				if (!hit)
				{
					Missed++;
				}
				if (hit ? hitLines++ >= MaximumHitLines : missLines++ >= MaximumMissLines)
				{
					continue;
				}
				Rigidbody rigidbody = capsule.attachedRigidbody;
				// What the swing met, in the order its hits are applied: what spends a one-hit punch before the player.
				string order = string.Empty;
				for (int i = 0; i < count && i < hits.Count; ++i)
				{
					Collider struck = hits[i].Collider;
					if (struck == null)
					{
						order += " [null]";
						continue;
					}
					TargetOrdering.ResolveHitRoot(struck, out ICharacter struckCharacter);
					string who = struckCharacter == null ? "scenery"
						: ReferenceEquals(struckCharacter, caster) ? "caster"
						: HarmRule.MayHarm(caster, struckCharacter, out _) ? "may harm" : "may NOT harm";
					order += $" [{struck.name} layer {struck.gameObject.layer}: {who}]";
				}
				Debug.LogWarning(
					$"[NpcSwingMissProbe] {(hit ? "hit" : "MISSED")} {player.CharacterName} by {caster.GameObject.name} " +
					$"({(ability != null ? ability.Name : "?")}) tick {tick}: inside the body by {-gap:F3} m. " +
					$"Body: transform {body.position:F3}, collider bounds {capsule.bounds.center:F3}, " +
					$"rigidbody {(rigidbody != null ? rigidbody.position.ToString("F3") : "none")}, enabled {capsule.enabled}, layer {capsule.gameObject.layer}. " +
					$"Swing: from {from:F3} to {to:F3}, centre {center:F3}, half {halfExtents:F3}, yaw {rotation.eulerAngles.y:F1}, " +
					$"{count} hit(s):{order}. Overlapped {Overlapped}, missed {Missed}.");
			}
		}

		/// <summary>The shortest distance from segment <paramref name="a"/>–<paramref name="b"/> to an oriented box, sampled along the segment.</summary>
		private static float DistanceToBox(Vector3 a, Vector3 b, Vector3 center, Vector3 halfExtents, Quaternion rotation)
		{
			Quaternion inverse = Quaternion.Inverse(rotation);
			float best = float.MaxValue;
			for (int i = 0; i < SegmentSamples; ++i)
			{
				Vector3 p = inverse * (Vector3.Lerp(a, b, i / (float)(SegmentSamples - 1)) - center);
				Vector3 outside = new Vector3(
					Mathf.Max(Mathf.Abs(p.x) - halfExtents.x, 0f),
					Mathf.Max(Mathf.Abs(p.y) - halfExtents.y, 0f),
					Mathf.Max(Mathf.Abs(p.z) - halfExtents.z, 0f));
				float distance = outside.magnitude;
				if (distance <= 0f)
				{
					// Inside: how deep, as a negative distance to the nearest face.
					distance = -Mathf.Min(halfExtents.x - Mathf.Abs(p.x), Mathf.Min(halfExtents.y - Mathf.Abs(p.y), halfExtents.z - Mathf.Abs(p.z)));
				}
				best = Mathf.Min(best, distance);
			}
			return best;
		}
	}
}
