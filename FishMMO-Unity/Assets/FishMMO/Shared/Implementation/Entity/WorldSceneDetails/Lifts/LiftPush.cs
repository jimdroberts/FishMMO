using System;
using KinematicCharacterController;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a platform does to a body in its way: it takes the body along, as far as the world lets it, before the body's own
	/// step. A pure function of the tick, the body's place and the solid world, asked of the same collision the motor uses: the
	/// same answer on the server, for the player's own prediction and in every tick of a replay.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The motor by itself finds the platform already in the body, and presses the body out by the shortest way: over a rim it
	/// goes off sideways, and it goes out of one solid into the next, since it leaves one a step. Here a body goes the way the
	/// platform goes, along whatever slants across that way, and never into a wall.
	/// </para>
	/// <para>
	/// Between the platform and something that does not give, the body is let out at the nearest side of the platform where
	/// there is room for it and nothing between; where there is none, the wall holds and the platform goes through.
	/// </para>
	/// </remarks>
	internal static class LiftPush
	{
		/// <summary>Metres the motor keeps between the body and what it stands on or against.</summary>
		private const float Skin = KinematicCharacterMotor.CollisionOffset;
		/// <summary>The body is this much thinner where it asks for room, so that what it merely touches is not in its way, metres.</summary>
		private const float Slack = 0.02f;
		/// <summary>How square to its way a face of the platform must stand to take a body along: past it (a wall sliding by) it slips off.</summary>
		private const float Takes = 0.2f;
		/// <summary>How far a body may still be in the platform before it is let out at a side; less than that the motor sees to, metres.</summary>
		private const float Pressed = 0.06f;
		private const int Bends = 4;

		private static readonly MotorHit[] hits = new MotorHit[32];
		private static readonly MotorOverlap[] overlaps = new MotorOverlap[32];
		private static readonly Vector3[] outs = new Vector3[6];
		private static readonly float[] far = new float[6];

		/// <summary>A body as the queries know it.</summary>
		private struct Body
		{
			public IMotorCollision World;
			public MotorCapsule Capsule;
			public Quaternion Turn;
			public Vector3 Up;
			public int Layers;

			public readonly void Ends(Vector3 at, out Vector3 bottom, out Vector3 top)
			{
				Vector3 middle = at + Turn * Capsule.Center;
				float half = Mathf.Max(0f, Capsule.Height * 0.5f - Capsule.Radius);
				bottom = middle - Up * half;
				top = middle + Up * half;
			}
		}

		/// <summary>How far the lift takes a body along that stands at <paramref name="at"/> as it goes <paramref name="move"/>; it stands at the end of it already.</summary>
		public static Vector3 Of(Lift lift, Vector3 move, KinematicCharacterMotor motor, Vector3 at)
		{
			float length = move.magnitude;
			if (length < 1e-5f)
			{
				return Vector3.zero;
			}
			Vector3 way = move / length;
			motor.Collision.PrepareForStep();
			var body = new Body { World = motor.Collision, Capsule = motor.StepCapsule, Turn = motor.TransientRotation, Up = motor.CharacterUp, Layers = motor.CollidableLayers };
			// Seen from the platform the body comes the other way: where that meets it is what is left for the body to go.
			body.Ends(at + move, out Vector3 bottom, out Vector3 top);
			int count = body.World.CapsuleCast(bottom, top, body.Capsule.Radius, -way, length + Skin, body.Layers, QueryTriggerInteraction.Ignore, hits);
			float left = 0f;
			for (int i = 0; i < count; i++)
			{
				if (Vector3.Dot(hits[i].Normal, way) > Takes && lift.Owns(body.World.ColliderOf(hits[i].Body)))
				{
					left = Mathf.Max(left, Mathf.Min(length, length - hits[i].Distance + Skin));
				}
			}
			Vector3 gone = left > 0f ? Along(lift, body, at, way, left) : Vector3.zero;
			return In(lift, body, at + gone) > Pressed && TryLetOut(lift, body, at, out Vector3 letOut) ? letOut : gone;
		}

		/// <summary>Goes that far along the way and aside where the world slants across it, as far as there is room.</summary>
		private static Vector3 Along(Lift lift, in Body body, Vector3 at, Vector3 way, float left)
		{
			Vector3 from = at, go = way;
			for (int bend = 0; bend < Bends && left > 1e-4f; bend++)
			{
				float reach = left / Mathf.Max(0.1f, Vector3.Dot(go, way));
				float room = Room(lift, body, at, go, reach, out Vector3 normal);
				at += go * room;
				left -= Vector3.Dot(go, way) * room;
				if (room >= reach - 1e-4f)
				{
					break;
				}
				// On along what is in the way, still at the platform's pace. Square to the way, it does not give.
				go = way - normal * Vector3.Dot(way, normal);
				if (go.sqrMagnitude < 0.05f)
				{
					break;
				}
				go.Normalize();
			}
			return at - from;
		}

		/// <summary>How far there is room that way, the lift itself left out.</summary>
		private static float Room(Lift lift, in Body body, Vector3 at, Vector3 go, float reach, out Vector3 normal)
		{
			normal = Vector3.zero;
			body.Ends(at, out Vector3 bottom, out Vector3 top);
			int count = body.World.CapsuleCast(bottom, top, body.Capsule.Radius - Slack, go, reach + Slack, body.Layers, QueryTriggerInteraction.Ignore, hits);
			float room = reach;
			for (int i = 0; i < count; i++)
			{
				float across = -Vector3.Dot(hits[i].Normal, go);
				if (across < 1e-3f || lift.Owns(body.World.ColliderOf(hits[i].Body)))
				{
					continue;
				}
				// The thinner body may go this far and the whole one still be clear by the skin.
				float free = Mathf.Max(0f, hits[i].Distance - (Slack + Skin) / Mathf.Max(0.25f, across));
				if (free < room)
				{
					room = free;
					normal = hits[i].Normal;
				}
			}
			return room;
		}

		/// <summary>How deep a body is in the lift.</summary>
		private static float In(Lift lift, in Body body, Vector3 at)
		{
			body.Ends(at, out Vector3 bottom, out Vector3 top);
			int count = body.World.OverlapCapsule(bottom, top, body.Capsule.Radius, body.Layers, QueryTriggerInteraction.Ignore, overlaps);
			float deepest = 0f;
			for (int i = 0; i < count; i++)
			{
				if (lift.Owns(body.World.ColliderOf(overlaps[i].Body)) &&
					body.World.ComputePenetration(body.Capsule, at, body.Turn, overlaps[i].Body, out _, out float deep))
				{
					deepest = Mathf.Max(deepest, deep);
				}
			}
			return deepest;
		}

		/// <summary>The shortest way out of the lift at one of its sides, to where the body has room.</summary>
		private static bool TryLetOut(Lift lift, in Body body, Vector3 at, out Vector3 letOut)
		{
			lift.Solid(out Vector3 middle, out Vector3 half);
			Quaternion turn = lift.transform.rotation;
			Vector3 off = at + body.Turn * body.Capsule.Center - middle;
			float tall = Mathf.Max(0f, body.Capsule.Height * 0.5f - body.Capsule.Radius);
			for (int i = 0; i < 6; i++)
			{
				Vector3 side = turn * (i / 2 == 0 ? Vector3.right : i / 2 == 1 ? Vector3.up : Vector3.forward) * (i % 2 == 0 ? 1f : -1f);
				far[i] = half[i / 2] + body.Capsule.Radius + tall * Mathf.Abs(Vector3.Dot(side, body.Up)) + Slack - Vector3.Dot(off, side);
				outs[i] = side * far[i];
			}
			for (int tried = 0; tried < 6; tried++)
			{
				int next = -1;
				for (int i = 0; i < 6; i++)
				{
					next = far[i] > 0f && far[i] < float.MaxValue && (next < 0 || far[i] < far[next]) ? i : next;
				}
				if (next < 0)
				{
					break;
				}
				float reach = far[next];
				far[next] = float.MaxValue;
				if (Room(lift, body, at, outs[next] / reach, reach, out _) >= reach - Skin && IsFree(body, at + outs[next]))
				{
					letOut = outs[next];
					return true;
				}
			}
			letOut = Vector3.zero;
			return false;
		}

		private static bool IsFree(in Body body, Vector3 at)
		{
			body.Ends(at, out Vector3 bottom, out Vector3 top);
			return body.World.OverlapCapsule(bottom, top, body.Capsule.Radius - Slack, body.Layers, QueryTriggerInteraction.Ignore, overlaps) == 0;
		}
	}
}
