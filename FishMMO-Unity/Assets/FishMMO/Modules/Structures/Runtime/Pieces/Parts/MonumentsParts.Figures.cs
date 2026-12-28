using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	internal enum StatuePose
	{
		Down, SwordDown, SwordHigh, Staff, Open, Praying, Teaching, Weeping, Crossed, Shield, Offering, HandOnHip,
	}

	internal enum StatueSeat
	{
		None, Horse, Throne,
	}

	internal enum StatueHat
	{
		None, Crown, Hood, Helm, CrestedHelm, Pointed, Diadem, Wreath, Horned, Sunburst,
	}

	internal enum StatueHair
	{
		Short, Long, Bun, None,
	}

	/// <summary>What a statue of a person shows.</summary>
	internal sealed class StatueLook
	{
		public StatuePose Pose;
		public StatueHat Hat;

		/// <summary>Seated, the feet hang 0.42 m above where they would stand.</summary>
		public StatueSeat Seat;
		public StatueHair Hair;
		public bool Woman, Robe = true, Armour, Cloak, Mantle, WideSleeves, Bare;

		/// <summary>How far a beard reaches under the chin, metres.</summary>
		public float Beard;

		public float Build = 1f;

		/// <summary>Turns of the head: x bows it, y looks towards +x.</summary>
		public Vector3 Head = new Vector3(6f, 10f, 0f);

		/// <summary>Broken off above this height of a 1.8 m person; more than 2 is whole.</summary>
		public float Until = 9f;

		/// <summary>Nothing under this height: a bust.</summary>
		public float From = float.NegativeInfinity;

		public int Seed = 1;

		/// <summary>How much of the usual number of triangles it may have.</summary>
		public float Detail = 1f;
	}

	/// <summary>Carved people, 1.8 m tall before they are sized, facing +z, feet at the origin.</summary>
	internal static class Statues
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		/// <summary>Stands a statue in a piece. Its right hand is on the +x side.</summary>
		public static void Person(PieceBuilder b, Surface stone, StatueLook look, Vector3 feet, float yaw = 0f, float size = 1f)
		{
			Person(b, stone, look, feet, new Vector3(0f, yaw, 0f), size);
		}

		/// <summary>The same, turned any way: laid on a tomb, toppled in the grass.</summary>
		public static void Person(PieceBuilder b, Surface stone, StatueLook look, Vector3 feet, Vector3 turn, float size)
		{
			bool upright = turn.x == 0f && turn.z == 0f;
			var body = new Sculptor { Seed = look.Seed, Blend = 0.035f };
			body.At(feet, turn, size);
			Body(body, look);
			float detail = look.Detail;
			if (look.Until < 2f) body.Block(V(0f, look.Until + 1f, 0f), V(1f, 1f, 1f), 0.01f, V(9f, 0f, -12f), 0.004f, true);
			if (look.From > 0f) body.Block(V(0f, look.From - 1f, 0f), V(1f, 1f, 1f), 0.01f, default, 0.004f, true);
			if (upright) body.Floor = feet.y + 0.002f * size;
			body.Make(b, stone, 0.0145f * size, (int)(3900 * detail), (int)(1300 * detail), 240);
			if (look.Until < 1.6f) return;

			var head = new Sculptor { Seed = look.Seed + 3, Blend = 0.012f };
			head.At(feet, turn, size);
			head.At(V(0f, 1.545f, 0f), look.Head);
			head.At(V(0f, 0.115f, 0.012f));
			Head(head, look);
			head.Make(b, stone, 0.0078f * size, (int)(1900 * detail), (int)(520 * detail), 110);
			if (look.Hat == StatueHat.Crown || look.Hat == StatueHat.Diadem || look.Hat == StatueHat.Sunburst) Crown(b, look, head);

			if (look.From > 1f) return;
			for (int k = -1; k <= 1; k += 2)
			{
				if (look.Pose == StatuePose.Praying && k > 0) continue;
				var hand = new Sculptor { Seed = look.Seed, Blend = 0.010f };
				hand.At(feet, turn, size);
				Hand(hand, look, k);
				hand.Make(b, stone, 0.0072f * size, (int)((look.Pose == StatuePose.Praying ? 700 : 420) * detail), (int)(110 * detail), 0);
			}
		}

		// ── Joints ──

		private struct Arm
		{
			public Vector3 Shoulder, Elbow, Wrist, Along, Palm;

			/// <summary>Closed round something that runs this way; zero is an open hand.</summary>
			public Vector3 Grip;
		}

		private static Arm ArmOf(StatueLook look, int k)
		{
			float w = look.Build * (look.Woman ? 0.88f : 1f);
			bool right = k > 0;
			var arm = new Arm { Shoulder = V(k * 0.190f * w, right ? 1.405f : 1.418f, -0.012f) };
			void Set(Vector3 elbow, Vector3 wrist, Vector3 along, Vector3 palm, Vector3 grip = default)
			{
				arm.Elbow = V(k * elbow.x, elbow.y, elbow.z);
				arm.Wrist = V(k * wrist.x, wrist.y, wrist.z);
				arm.Along = StructureMath.Unit(V(k * along.x, along.y, along.z));
				arm.Palm = StructureMath.Unit(V(k * palm.x, palm.y, palm.z));
				arm.Grip = grip;
			}
			void Rest() => Set(V(0.262f * w, 1.13f, -0.035f), V(0.268f * w, 0.885f, 0.055f), V(0f, -1f, 0.22f), V(-1f, 0f, 0.15f));
			void Holding() => Set(V(0.325f * w, 1.17f, 0.02f), V(0.365f * w, 1.285f, 0.255f), V(0.05f, 0.35f, 0.9f), V(-1f, 0f, 0f), V(0f, 1f, 0f));
			switch (look.Pose)
			{
				case StatuePose.SwordDown:
					Set(V(0.285f * w, 1.15f, 0.055f), V(0.070f, right ? 1.115f : 1.045f, 0.255f), V(-0.62f, -0.05f, 0.75f), V(-0.55f, -0.2f, -0.6f), V(0f, 1f, 0f));
					break;
				case StatuePose.SwordHigh:
					if (right) Set(V(0.44f * w, 1.50f, 0.03f), V(0.50f * w, 1.755f, 0.02f), V(0.05f, 1f, 0.12f), V(-0.2f, 0f, 1f), V(-0.35f, 0.94f, 0f));
					else Set(V(0.30f * w, 1.17f, 0.01f), V(0.245f, 1.09f, 0.245f), V(-0.45f, -0.05f, 0.9f), V(-0.8f, 0f, -0.45f), V(0f, 1f, 0.1f));
					break;
				case StatuePose.Staff:
					if (right) Holding();
					else Rest();
					break;
				case StatuePose.Open:
					Set(V(0.345f * w, 1.20f, 0.045f), V(0.50f * w, 1.285f, 0.235f), V(0.55f, 0.18f, 0.75f), V(-0.12f, 0.95f, 0.25f));
					break;
				case StatuePose.Praying:
					Set(V(0.235f * w, 1.13f, 0.090f), V(0.030f, 1.215f, 0.245f), V(-0.02f, 0.93f, 0.36f), V(-1f, 0f, 0f));
					break;
				case StatuePose.Teaching:
					if (right) Set(V(0.270f * w, 1.15f, 0.060f), V(0.285f, 1.375f, 0.200f), V(-0.04f, 1f, 0.10f), V(-0.35f, 0f, 1f));
					else Set(V(0.262f * w, 1.14f, 0.045f), V(0.125f, 1.105f, 0.255f), V(-0.55f, 0.05f, 0.85f), V(0f, 1f, 0f));
					break;
				case StatuePose.Weeping:
					Set(V(0.205f * w, 1.17f, 0.150f), V(0.062f, 1.375f, 0.235f), V(-0.12f, 1f, 0.02f), V(-0.1f, 0f, -1f));
					break;
				case StatuePose.Crossed:
					Set(V(0.255f * w, 1.14f, 0.045f), V(0.015f, right ? 1.255f : 1.215f, 0.185f), V(-0.95f, 0.28f, 0f), V(0f, 0f, -1f));
					break;
				case StatuePose.Shield:
					if (right) Holding();
					else Set(V(0.300f * w, 1.17f, 0.03f), V(0.275f, 1.085f, 0.265f), V(-0.35f, 0f, 0.9f), V(-0.8f, 0f, -0.45f), V(0f, 1f, 0f));
					break;
				case StatuePose.Offering:
					Set(V(0.245f * w, 1.13f, 0.065f), V(0.115f, 1.165f, 0.275f), V(-0.30f, 0.15f, 0.92f), V(-0.35f, 0.92f, 0f));
					break;
				case StatuePose.HandOnHip:
					if (right) Rest();
					else Set(V(0.385f * w, 1.17f, -0.06f), V(0.215f, 1.03f, 0.055f), V(-0.75f, -0.35f, 0.5f), V(-0.6f, 0.2f, -0.6f));
					break;
				default:
					Rest();
					break;
			}
			return arm;
		}

		/// <summary>Where a hand that is closed round something holds it, on a person of 1.8 m.</summary>
		public static Vector3 Held(StatueLook look, int k)
		{
			Arm arm = ArmOf(look, k);
			return arm.Wrist + arm.Along * 0.075f + arm.Palm * 0.026f;
		}

		// ── The body ──

		private static void Body(Sculptor s, StatueLook look)
		{
			float w = look.Build, hips = look.Woman ? 1.08f : 1f, chest = look.Woman ? 0.86f : 1f;
			bool armour = look.Armour;
			// The weight rests on the right leg; the left knee comes forward and hips and shoulders tilt against each other.
			Vector3 hipR = V(0.098f * w, 0.945f, 0f), kneeR = V(0.112f * w, 0.515f, 0.028f), footR = V(0.105f * w, 0.085f, -0.018f);
			Vector3 hipL = V(-0.092f * w, 0.925f, 0f), kneeL = V(-0.135f * w, 0.525f, 0.105f), footL = V(-0.160f * w, 0.090f, 0.022f);
			if (look.Seat == StatueSeat.Horse)
			{
				kneeR = V(0.325f, 0.72f, 0.24f);
				footR = V(0.335f, 0.31f, 0.10f);
				kneeL = V(-0.325f, 0.72f, 0.24f);
				footL = V(-0.335f, 0.31f, 0.10f);
			}
			else if (look.Seat == StatueSeat.Throne)
			{
				kneeR = V(0.165f, 0.935f, 0.42f);
				footR = V(0.155f, 0.505f, 0.40f);
				kneeL = V(-0.165f, 0.945f, 0.42f);
				footL = V(-0.170f, 0.505f, 0.46f);
			}
			float cloth = look.Robe ? 0.018f : 0f;
			s.Limb(new[] { hipR, kneeR }, new[] { 0.088f * w + cloth, 0.056f + cloth });
			s.Limb(new[] { hipL, kneeL }, new[] { 0.088f * w + cloth, 0.056f + cloth });
			if (!look.Robe)
			{
				Shin(s, kneeR, footR, 0.20f, armour);
				Shin(s, kneeL, footL, -0.38f, armour);
			}
			else if (look.Seat == StatueSeat.Throne)
			{
				Shoe(s, footR + V(0f, 0f, 0.05f), 0.12f, false);
				Shoe(s, footL + V(0f, 0f, 0.05f), -0.18f, false);
				Lap(s, kneeR, footR, kneeL, footL);
			}
			else
			{
				Shoe(s, V(0.115f, 0.075f, 0.10f), 0.16f, false);
				Shoe(s, V(-0.150f, 0.075f, 0.155f), -0.30f, false);
			}

			// Hips, belly, ribs, shoulders.
			s.Egg(V(0.012f, 0.965f, -0.012f), V(0.158f * w * hips, 0.115f, 0.112f * w), V(0f, 0f, 4f));
			s.Egg(V(0.006f, 1.115f, 0.004f), V(0.128f * w * (look.Woman ? 0.90f : 1f), 0.140f, 0.092f * w));
			s.Egg(V(-0.006f, 1.300f, -0.006f), V(0.158f * w * chest, 0.165f, 0.108f * w), V(-3f, 0f, -3f));
			s.Bone(V(-0.145f * w * chest, 1.408f, -0.018f), V(0.145f * w * chest, 1.396f, -0.018f), 0.056f * w, 0.056f * w, 0.05f);
			for (int k = -1; k <= 1; k += 2)
			{
				if (look.Woman) s.Egg(V(k * 0.070f, 1.292f, 0.082f), V(0.058f, 0.060f, 0.050f), default, 0.03f);
				else if (!armour) s.Egg(V(k * 0.072f * w, 1.335f, 0.066f), V(0.082f * w, 0.058f, 0.042f), V(0f, 0f, k * -8f), 0.04f);
				// From the neck down to the shoulder.
				s.Bone(V(k * 0.035f, 1.485f, -0.022f), V(k * 0.150f * w * chest, 1.425f, -0.022f), 0.034f, 0.036f, 0.05f);
			}
			s.Bone(V(0f, 1.42f, -0.022f), V(0f, 1.60f, 0.006f), look.Woman ? 0.046f : 0.056f, look.Woman ? 0.043f : 0.052f, 0.04f);
			for (int k = -1; k <= 1; k += 2) ArmForms(s, look, k);

			if (look.Seat != StatueSeat.None)
			{
				if (look.Seat == StatueSeat.Horse)
				{
					// The skirt of the coat spreads over the thighs and the horse's back.
					for (int k = -1; k <= 1; k += 2)
					{
						for (int i = 0; i < 4; i++) s.Curve(new[] { V(k * 0.10f, 1.04f, 0.10f - 0.07f * i), V(k * 0.235f, 0.90f, 0.16f - 0.085f * i), V(k * 0.335f, 0.72f, 0.18f - 0.10f * i) }, new[] { 0.045f, 0.050f, 0.032f }, 4, 0.02f);
					}
				}
			}
			else if (look.Robe) Skirt(s, look, 1.075f, 0f, new[] { (0f, 0.140f * w), (0.14f, 0.178f * w * hips), (0.45f, 0.205f * w), (1f, look.Woman ? 0.315f : 0.300f) }, new[] { (0f, 0.105f), (0.14f, 0.130f), (0.45f, 0.170f), (1f, 0.250f) }, 13, 0.150f);
			else if (!look.Bare) Skirt(s, look, 1.075f, armour ? 0.66f : 0.60f, new[] { (0f, 0.142f * w), (0.35f, 0.186f * w), (1f, 0.232f * w) }, new[] { (0f, 0.108f), (0.35f, 0.142f), (1f, 0.186f) }, armour ? 16 : 11, armour ? 0.05f : 0.105f);

			if (armour) Plates(s, w);
			else Folds(s, look, w);

			// The belt sits in the cloth, its end hanging.
			if (!look.Bare)
			{
				Ellipse(s, 1.062f, 0.146f * w * (look.Woman ? 0.96f : 1f), 0.112f, 0.017f, 0.008f);
				s.Block(V(0f, 1.062f, 0.122f), V(0.026f, 0.026f, 0.012f), 0.006f, default, 0.004f);
				if (look.Robe && look.Seat == StatueSeat.None) s.Curve(new[] { V(0.012f, 1.05f, 0.130f), V(0.022f, 0.90f, 0.182f), V(0.012f, 0.66f, 0.218f) }, new[] { 0.014f, 0.015f, 0.020f }, 4, 0.008f);
			}
			if (look.Mantle) Mantle(s, w);
			if (look.Cloak) Cloak(s, look, w);
		}

		/// <summary>A robe over the knees of somebody who sits: it falls between the shins in hanging loops.</summary>
		private static void Lap(Sculptor s, Vector3 kneeR, Vector3 footR, Vector3 kneeL, Vector3 footL)
		{
			for (int i = 0; i <= 8; i++)
			{
				float t = i / 8f, out_ = 0.055f * (2f * t - 1f);
				Vector3 knee = kneeL + (kneeR - kneeL) * t, foot = footL + (footR - footL) * t, sag = V(0f, -0.075f * 4f * t * (1f - t), -0.05f * 4f * t * (1f - t));
				float thick = 0.030f + 0.012f * (i % 2);
				s.Curve(new[] { V(knee.x * 0.62f, 1.02f, 0.10f), knee + sag * 0.7f + V(out_, 0.030f, 0f), knee + sag + V(out_ * 1.2f, -0.09f, 0.040f), foot + V(out_ * 1.7f, 0.035f, 0.035f + 0.02f * (i % 2)) }, new[] { thick, thick * 1.2f, thick, thick * 1.1f }, 4, 0.026f);
			}
			for (int i = 0; i < 3; i++) s.Curve(new[] { kneeL + V(0.02f, 0.01f - 0.085f * i, 0.065f), V(-0.01f, 0.80f - 0.10f * i, 0.375f), kneeR + V(-0.02f, 0.01f - 0.085f * i, 0.065f) }, new[] { 0.014f, 0.022f, 0.014f }, 5, 0.018f);
		}

		private static void Shin(Sculptor s, Vector3 knee, Vector3 foot, float turned, bool armour)
		{
			Vector3 calf = knee + (foot - knee) * 0.30f + V(0f, 0f, -0.022f);
			s.Limb(new[] { knee, foot }, new[] { 0.050f, 0.036f }, 0.03f);
			s.Egg(calf, V(0.052f, 0.115f, 0.052f), default, 0.05f);
			s.Egg(knee + V(0f, 0.005f, 0.026f), V(0.038f, 0.042f, 0.034f), default, 0.03f);
			Shoe(s, foot, turned, armour);
			if (armour)
			{
				// Greaves with a ridge down the shin, and a cop over the knee.
				s.Bone(knee + V(0f, -0.07f, 0.008f), foot + V(0f, 0.045f, 0.006f), 0.066f, 0.050f, 0.012f);
				s.Bone(knee + V(0f, -0.08f, 0.050f), foot + V(0f, 0.05f, 0.036f), 0.022f, 0.018f, 0.012f);
				s.Egg(knee + V(0f, 0.012f, 0.030f), V(0.062f, 0.060f, 0.052f), default, 0.006f);
				s.Egg(knee + V(0f, 0.012f, 0.082f), V(0.018f, 0.030f, 0.012f), default, 0.02f);
			}
			else
			{
				// Boots: a turned cuff under the knee.
				s.Bone(knee + V(0f, -0.12f, -0.006f), knee + V(0f, -0.155f, -0.008f), 0.066f, 0.060f, 0.008f);
			}
		}

		private static void Shoe(Sculptor s, Vector3 ankle, float turned, bool plate)
		{
			float degrees = turned * 57.3f;
			StructureMath.SinCos(degrees, out float sin, out float cos);
			float lift = ankle.y - 0.082f;
			Vector3 Along(float z, float y) => V(ankle.x + z * sin, y + lift, ankle.z + z * cos);
			s.Bone(Along(-0.045f, 0.040f), Along(0.05f, 0.036f), 0.040f, 0.044f, 0.03f);
			s.Bone(Along(0.05f, 0.036f), Along(0.135f, 0.026f), 0.043f, 0.030f, 0.03f);
			s.Bone(ankle, Along(0.04f, 0.05f), 0.040f, 0.038f, 0.03f);
			if (!plate) return;
			for (int i = 0; i < 3; i++) s.Egg(Along(0.02f + i * 0.042f, 0.052f - i * 0.009f), V(0.048f - i * 0.004f, 0.034f, 0.030f), V(0f, degrees, 0f), 0.004f);
		}

		private static void ArmForms(Sculptor s, StatueLook look, int k)
		{
			Arm arm = ArmOf(look, k);
			float w = look.Build * (look.Woman ? 0.86f : 1f), cloth = look.Robe || !look.Bare ? 0.010f : 0f;
			Vector3 upper = arm.Elbow - arm.Shoulder, lower = arm.Wrist - arm.Elbow;
			s.Ball(arm.Shoulder + V(k * 0.004f, -0.012f, 0.004f), 0.064f * w + cloth * 0.6f, 0.05f);
			s.Bone(arm.Shoulder, arm.Elbow, 0.052f * w + cloth, 0.041f * w + cloth, 0.03f);
			// Biceps in front, triceps behind.
			s.Bone(arm.Shoulder + upper * 0.35f + V(0f, 0f, 0.010f), arm.Shoulder + upper * 0.72f + V(0f, 0f, 0.010f), 0.050f * w + cloth * 0.5f, 0.044f * w + cloth * 0.5f, 0.05f);
			s.Bone(arm.Elbow, arm.Wrist, 0.043f * w + cloth, look.Robe ? 0.043f : 0.029f, 0.02f);
			s.Bone(arm.Elbow + lower * 0.15f, arm.Elbow + lower * 0.42f, 0.047f * w, 0.043f * w, 0.05f);
			if (look.WideSleeves)
			{
				// The sleeve hangs from the forearm, longest at the wrist, its mouth open.
				Vector3 along = StructureMath.Unit(lower);
				float level = Math.Min(1f, 1.6f * StructureMath.Length(V(along.x, 0f, along.z)));
				for (int i = 0; i <= 6; i++)
				{
					float t = 0.22f + 0.78f * i / 6f, drop = 0.035f + 0.215f * t * t * (0.65f + 0.35f * level);
					Vector3 from = arm.Elbow + lower * t;
					s.Bone(from, from + V(-along.x * 0.03f, -drop, -along.z * 0.03f), 0.050f + 0.012f * t, 0.020f + 0.007f * (i % 2), 0.035f);
				}
				s.Bone(arm.Wrist + along * 0.05f, arm.Wrist - along * 0.03f + V(0f, -0.03f, 0f), 0.044f, 0.032f, 0.006f, true);
				s.Bone(arm.Wrist - along * 0.06f, arm.Wrist + along * 0.03f, 0.028f, 0.026f, 0.004f);
			}
			else if (look.Robe && !look.Armour)
			{
				// Creases where the elbow bends, and a cuff.
				for (int i = 0; i < 3; i++) s.Egg(arm.Elbow + lower * (0.05f + 0.13f * i), V(0.056f - 0.003f * i, 0.013f, 0.056f - 0.003f * i), V(20f - 14f * i, 0f, k * 24f), 0.02f);
				s.Bone(arm.Wrist - lower * 0.10f, arm.Wrist, 0.048f, 0.051f, 0.006f);
			}
			else if (!look.Bare && !look.Armour)
			{
				// Short sleeves, and bracers laced on.
				s.Bone(arm.Shoulder + upper * 0.42f, arm.Shoulder + upper * 0.52f, 0.062f * w, 0.066f * w, 0.012f);
				s.Bone(arm.Elbow + lower * 0.36f, arm.Wrist - lower * 0.04f, 0.050f * w, 0.040f * w, 0.006f);
			}
			if (!look.Armour) return;
			// Three lames on the shoulder, a cop on the elbow, a flared cuff.
			for (int i = 0; i < 3; i++)
			{
				Vector3 at = arm.Shoulder + upper * (0.02f + 0.17f * i) + V(k * 0.014f, 0.012f, 0f);
				s.Egg(at, V(0.092f - 0.008f * i, 0.052f, 0.094f - 0.008f * i), V(0f, 0f, k * -24f), 0.003f);
			}
			s.Egg(arm.Shoulder + V(k * 0.050f, 0.070f, 0f), V(0.018f, 0.050f, 0.062f), V(0f, 0f, k * -18f), 0.02f);
			s.Ball(arm.Elbow, 0.062f, 0.004f);
			s.Egg(arm.Elbow + V(k * 0.045f, 0f, -0.01f), V(0.012f, 0.046f, 0.046f), default, 0.008f);
			s.Bone(arm.Elbow + lower * 0.35f, arm.Elbow + lower * 0.72f, 0.052f, 0.043f, 0.004f);
			s.Bone(arm.Elbow + lower * 0.72f, arm.Wrist + lower * 0.02f, 0.042f, 0.055f, 0.004f);
		}

		/// <summary>Cloth that hangs round the legs in tubes of its own width, from the belt to the hem.</summary>
		/// <param name="wide">Half widths by how far down, 0 at the belt and 1 at the hem; <paramref name="deep"/> likewise.</param>
		private static void Skirt(Sculptor s, StatueLook look, float top, float hem, (float, float)[] wide, (float, float)[] deep, int folds, float depth)
		{
			int seed = look.Seed * 31;
			float length = top - Math.Max(hem, 0f);
			s.Field(V(0f, (top + hem) * 0.5f, 0f), length * 0.5f + 0.36f, p =>
			{
				float t = Math.Min(1.05f, Math.Max(0f, (top - p.y) / length));
				float rx = Sculptor.Read(t, wide), rz = Sculptor.Read(t, deep);
				float x = (p.x - 0.010f * (1f - t)) / rx, z = (p.z - 0.022f * t) / rz, r = (float)Math.Sqrt(x * x + z * z);
				if (r < 0.2f) return Math.Max(-0.5f * rz, Math.Max(p.y - top, hem - p.y));
				float a = (float)Math.Atan2(x, z);
				float drift = PieceBuilder.Noise(V(x / r * 1.6f + 3f, t * 1.3f, z / r * 1.6f + 5f), seed);
				float tube = (float)Math.Abs(Math.Sin(a * folds * 0.5 + drift * 3.4));
				float strength = PieceBuilder.Noise(V(x / r * 2.3f + 9f, t * 0.8f, z / r * 2.3f), seed + 5);
				// Shallow at the belt, deep at the hem, and stretched flat over the forward knee.
				float knee = 1f - 0.75f * Sculptor.Ease(0.9f, 0.35f, Math.Abs(a + 0.75f)) * Sculptor.Ease(0.98f, 0.45f, t);
				float bend = depth * (0.28f + 0.72f * Sculptor.Ease(0f, 0.7f, t)) * (0.55f + 0.9f * strength) * knee;
				float d = (r - 1f - bend * (tube - 0.62f)) * Math.Min(rx, rz) * 0.82f;
				d = Math.Max(d, p.y - top);
				float edge = hem + (hem > 0f ? 0.012f * (tube - 0.5f) : 0f);
				return Math.Max(d, edge - p.y);
			}, 0.030f);
		}

		/// <summary>A band round the body: a belt, a collar.</summary>
		private static void Ellipse(Sculptor s, float y, float rx, float rz, float thick, float blend, float tip = 0f)
		{
			Vector3 last = Vector3.zero;
			for (int i = 0; i <= 18; i++)
			{
				StructureMath.SinCos(i * 20f, out float sin, out float cos);
				Vector3 at = V(sin * rx + 0.005f, y + cos * tip, cos * rz);
				if (i > 0) s.Bone(last, at, thick, thick, blend);
				last = at;
			}
		}

		/// <summary>The upper garment: it blouses over the belt and pulls in creases from the shoulders to the waist.</summary>
		private static void Folds(Sculptor s, StatueLook look, float w)
		{
			if (look.Bare) return;
			float full = look.Woman ? 0.94f : 1f;
			int seed = look.Seed * 17;
			s.Field(V(0f, 1.14f, 0f), 0.26f, p =>
			{
				float t = (p.y - 1.075f) / 0.13f;
				float swell = 1f + 0.10f * (1f - Math.Min(1f, Math.Abs(t - 0.10f)));
				float rx = 0.150f * w * full * swell, rz = 0.114f * w * swell, x = p.x / rx, z = p.z / rz, r = (float)Math.Sqrt(x * x + z * z);
				if (r < 0.2f) return Math.Max(-0.05f, Math.Max(1.052f - p.y, p.y - 1.22f));
				float a = (float)Math.Atan2(x, z), n = PieceBuilder.Noise(V(x / r * 2f, t * 0.7f, z / r * 2f), seed);
				float d = (r - 1f - 0.050f * ((float)Math.Abs(Math.Sin(a * 9.0 + n * 3.0)) - 0.6f)) * rz * 0.85f;
				return Math.Max(d, Math.Max(1.052f - p.y + 0.012f * n, p.y - 1.22f));
			}, 0.035f);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int i = 0; i < 3; i++)
				{
					float x = 0.120f - i * 0.034f;
					s.Curve(new[] { V(k * x * w, 1.435f - i * 0.005f, 0.040f + i * 0.008f), V(k * (x - 0.016f) * w, 1.33f, 0.098f + i * 0.008f + (look.Woman ? 0.024f : 0f)), V(k * (0.020f + i * 0.022f), 1.16f, 0.106f) }, new[] { 0.004f, 0.009f, 0.004f }, 4, 0.022f, i % 2 == 1);
				}
				s.Curve(new[] { V(k * 0.10f * w, 1.43f, -0.085f), V(k * 0.075f * w, 1.28f, -0.118f), V(k * 0.04f, 1.12f, -0.098f) }, new[] { 0.006f, 0.012f, 0.006f }, 4, 0.024f, true);
			}
			// The neckline.
			Ellipse(s, 1.487f, 0.072f, 0.062f, 0.012f, 0.012f, -0.022f);
		}

		private static void Plates(Sculptor s, float w)
		{
			// A breastplate with a keel, waisted, over three lames of the fauld.
			s.Egg(V(0f, 1.315f, 0.012f), V(0.172f * w, 0.165f, 0.128f * w), V(-3f, 0f, 0f), 0.010f);
			s.Curve(new[] { V(0f, 1.44f, 0.108f), V(0f, 1.32f, 0.150f), V(0f, 1.17f, 0.118f) }, new[] { 0.006f, 0.014f, 0.006f }, 4, 0.03f);
			for (int i = 0; i < 3; i++) Ellipse(s, 1.125f - i * 0.052f, (0.140f + i * 0.014f) * w, 0.110f + i * 0.012f, 0.026f, 0.003f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Curve(new[] { V(k * 0.045f, 1.455f, 0.085f), V(k * 0.115f * w, 1.40f, 0.092f), V(k * 0.150f * w, 1.30f, 0.060f) }, new[] { 0.009f, 0.009f, 0.009f }, 4, 0.006f);
				// Tassets over the thighs.
				s.Egg(V(k * 0.105f * w, 0.865f, 0.115f), V(0.072f, 0.105f, 0.024f), V(-14f, k * 26f, 0f), 0.004f);
				s.Egg(V(k * 0.185f * w, 0.870f, 0.010f), V(0.024f, 0.100f, 0.074f), V(0f, 0f, k * 12f), 0.004f);
			}
			// The gorget.
			s.Bone(V(0f, 1.455f, -0.012f), V(0f, 1.525f, 0f), 0.086f, 0.070f, 0.006f);
			s.Bone(V(0f, 1.525f, 0f), V(0f, 1.532f, 0f), 0.074f, 0.074f, 0.004f);
		}

		/// <summary>A broad cloth over the left shoulder and round the hips, its folds running with it.</summary>
		private static void Mantle(Sculptor s, float w)
		{
			for (int row = 0; row < 6; row++)
			{
				float t = row / 5f, thick = 0.021f + 0.008f * (row % 2);
				Vector3 shoulder = V((-0.165f + 0.105f * t) * w, 1.468f - 0.010f * t, -0.030f + 0.030f * t), hip = V((0.165f + 0.020f * t) * w, 1.075f - 0.175f * t, -0.085f - 0.020f * t);
				s.Curve(new[] { shoulder, V((-0.115f + 0.075f * t) * w, 1.345f - 0.045f * t, 0.112f + 0.010f * t), V((0.030f + 0.020f * t) * w, 1.150f - 0.155f * t, 0.145f + 0.030f * t), V((0.170f + 0.020f * t) * w, 1.045f - 0.200f * t, 0.075f + 0.030f * t), hip }, new[] { thick, thick, thick * 1.15f, thick * 1.1f, thick }, 4, 0.016f);
				s.Curve(new[] { hip, V(0.02f, 1.215f - 0.14f * t, -0.150f), V((-0.12f + 0.06f * t) * w, 1.42f - 0.04f * t, -0.105f), shoulder }, new[] { thick, thick, thick, thick }, 3, 0.016f);
			}
			// What is thrown back over the shoulder falls down behind.
			for (int i = 0; i < 5; i++) s.Curve(new[] { V((-0.185f + 0.035f * i) * w, 1.46f, -0.05f), V((-0.21f + 0.04f * i) * w, 1.1f, -0.165f - 0.01f * (i % 2)), V((-0.23f + 0.045f * i) * w, 0.52f + 0.05f * i, -0.215f) }, new[] { 0.022f, 0.026f, 0.030f }, 4, 0.016f);
		}

		private static void Cloak(Sculptor s, StatueLook look, float w)
		{
			int seed = look.Seed * 13;
			const float top = 1.475f, hem = 0.05f;
			(float, float)[] wide = { (0f, 0.125f * w), (0.07f, 0.212f * w), (0.35f, 0.255f * w), (1f, 0.355f) }, deep = { (0f, 0.085f), (0.07f, 0.110f), (0.35f, 0.165f), (1f, 0.245f) }, spans = { (0f, 2.15f), (0.12f, 1.75f), (0.5f, 1.55f), (1f, 1.75f) };
			s.Field(V(0f, 0.75f, -0.10f), 0.92f, p =>
			{
				float t = Math.Min(1f, Math.Max(0f, (top - p.y) / (top - hem)));
				float rx = Sculptor.Read(t, wide), rz = Sculptor.Read(t, deep);
				float x = p.x / rx, z = -(p.z + 0.030f + 0.045f * t) / rz, r = (float)Math.Sqrt(x * x + z * z);
				if (r < 0.15f) return 0.1f;
				float a = (float)Math.Atan2(x, z), n = PieceBuilder.Noise(V(x / r * 1.7f + 2f, t * 1.4f, z / r * 1.7f), seed);
				float bend = (0.020f + 0.125f * Sculptor.Ease(0.05f, 0.9f, t)) * ((float)Math.Sin(a * 9.0 + n * 5.0) * 0.55f + n - 0.5f);
				float thin = Math.Min(rx, rz), d = Math.Abs(r - 1f - bend) * thin * 0.85f - 0.015f;
				d = Math.Max(d, (Math.Abs(a) - Sculptor.Read(t, spans)) * r * thin);
				return Math.Max(d, Math.Max(p.y - top, hem + 0.02f * n - p.y));
			}, 0.012f);
			// Rolled at the neck and held by two brooches with a cord between.
			for (int k = -1; k <= 1; k += 2)
			{
				s.Curve(new[] { V(0f, 1.482f, -0.095f), V(k * 0.095f * w, 1.478f, -0.055f), V(k * 0.118f * w, 1.435f, 0.055f) }, new[] { 0.024f, 0.022f, 0.016f }, 4, 0.015f);
				s.Egg(V(k * 0.112f * w, 1.418f, 0.090f), V(0.024f, 0.024f, 0.014f), default, 0.004f);
			}
			s.Curve(new[] { V(-0.112f * w, 1.416f, 0.098f), V(0f, 1.372f, look.Armour ? 0.150f : 0.128f), V(0.112f * w, 1.416f, 0.098f) }, new[] { 0.007f, 0.008f, 0.007f }, 4, 0.004f);
		}

		// ── The head: its middle at the origin, the chin 0.105 under it ──

		internal static void Head(Sculptor s, StatueLook look)
		{
			bool woman = look.Woman;
			s.Bone(V(0f, -0.155f, -0.030f), V(0f, -0.050f, -0.018f), woman ? 0.044f : 0.053f, woman ? 0.041f : 0.049f, 0.02f);
			s.Egg(V(0f, 0.040f, -0.016f), V(0.074f, 0.082f, 0.094f), default, 0.02f);
			s.Egg(V(0f, -0.012f, 0.022f), V(woman ? 0.056f : 0.060f, 0.088f, 0.066f), default, 0.03f);
			for (int k = -1; k <= 1; k += 2)
			{
				// Jaw and cheek.
				s.Bone(V(k * 0.052f, -0.040f, 0f), V(k * (woman ? 0.012f : 0.018f), -0.090f, 0.056f), woman ? 0.017f : 0.021f, woman ? 0.015f : 0.019f, 0.025f);
				s.Egg(V(k * 0.040f, -0.012f, 0.058f), V(0.024f, 0.017f, 0.020f), default, 0.022f);
				// The hollow of the eye under the brow, the ball in it, two lids.
				s.Egg(V(k * 0.031f, 0.022f, 0.092f), V(0.022f, 0.014f, 0.022f), default, 0.010f, true);
				s.Ball(V(k * 0.030f, 0.020f, 0.0705f), 0.0145f, 0.002f);
				s.Curve(new[] { V(k * 0.013f, 0.021f, 0.079f), V(k * 0.030f, 0.030f, 0.085f), V(k * 0.047f, 0.019f, 0.074f) }, new[] { 0.0032f, 0.0042f, 0.0034f }, 3, 0.003f);
				s.Curve(new[] { V(k * 0.013f, 0.017f, 0.079f), V(k * 0.030f, 0.0105f, 0.0835f), V(k * 0.047f, 0.017f, 0.074f) }, new[] { 0.0030f, 0.0034f, 0.0030f }, 3, 0.003f);
				s.Curve(new[] { V(k * 0.009f, 0.040f, 0.088f), V(k * 0.030f, 0.048f, 0.088f), V(k * 0.055f, 0.038f, 0.068f) }, new[] { 0.008f, woman ? 0.007f : 0.010f, 0.006f }, 3, 0.012f);
				// The nostril's wing, and the ear.
				s.Ball(V(k * 0.0105f, -0.023f, 0.094f), 0.0078f, 0.006f);
				if (look.Hair == StatueHair.Long && woman) continue;
				s.Egg(V(k * 0.074f, 0.004f, -0.010f), V(0.009f, 0.031f, 0.019f), V(8f, k * 18f, 0f), 0.006f);
				s.Egg(V(k * 0.083f, 0.006f, -0.006f), V(0.007f, 0.018f, 0.010f), V(8f, k * 18f, 0f), 0.004f, true);
			}
			s.Ball(V(0f, -0.092f, 0.066f), woman ? 0.013f : 0.018f, 0.02f);
			s.Limb(new[] { V(0f, 0.036f, 0.086f), V(0f, 0f, 0.100f), V(0f, -0.021f, 0.108f) }, new[] { 0.0078f, 0.0085f, 0.0105f }, 0.010f);
			// Lips over the line between them.
			s.Curve(new[] { V(-0.024f, -0.0525f, 0.0765f), V(-0.008f, -0.0465f, 0.0905f), V(0f, -0.0485f, 0.0920f), V(0.008f, -0.0465f, 0.0905f), V(0.024f, -0.0525f, 0.0765f) }, new[] { 0.0030f, 0.0060f, 0.0058f, 0.0060f, 0.0030f }, 3, 0.006f);
			s.Curve(new[] { V(-0.021f, -0.0560f, 0.0775f), V(0f, -0.0615f, 0.0905f), V(0.021f, -0.0560f, 0.0775f) }, new[] { 0.0035f, 0.0078f, 0.0035f }, 3, 0.006f);
			s.Curve(new[] { V(-0.025f, -0.0535f, 0.0815f), V(0f, -0.0540f, 0.0985f), V(0.025f, -0.0535f, 0.0815f) }, new[] { 0.0014f, 0.0020f, 0.0014f }, 3, 0.003f, true);

			if (look.Beard > 0f) Beard(s, look);
			Hair(s, look);
			switch (look.Hat)
			{
				case StatueHat.Hood: Hood(s); break;
				case StatueHat.Helm: Helm(s, false, false); break;
				case StatueHat.CrestedHelm: Helm(s, true, false); break;
				case StatueHat.Horned: Helm(s, false, true); break;
				case StatueHat.Pointed: PointedHat(s); break;
				case StatueHat.Wreath:
					for (int i = 0; i < 26; i++)
					{
						float a = i * 360f / 26f;
						StructureMath.SinCos(a, out float sin, out float cos);
						s.Egg(V(sin * 0.092f, 0.066f + 0.012f * (i % 2) + cos * 0.012f, cos * 0.106f - 0.014f), V(0.0075f, 0.027f, 0.012f), V(28f * (i % 2 * 2 - 1), a, a < 180f ? 58f : -58f), 0.003f);
					}
					break;
			}
		}

		private static void PointedHat(Sculptor s)
		{
			// A brim with a wave in it and a crown that has slumped back.
			s.Field(V(0f, 0.075f, -0.01f), 0.22f, p =>
			{
				float r = (float)Math.Sqrt(p.x * p.x + (p.z + 0.01f) * (p.z + 0.01f)), a = (float)Math.Atan2(p.x, p.z);
				float y = 0.074f - 0.16f * Math.Max(0f, r - 0.10f) + 0.016f * (float)Math.Sin(a * 3 + 0.7f) * Sculptor.Ease(0.09f, 0.18f, r);
				return Math.Max(Math.Abs(p.y - y) * 0.9f - 0.0085f, r - 0.185f - 0.01f * (float)Math.Sin(a * 2));
			}, 0.012f);
			s.Curve(new[] { V(0f, 0.075f, -0.012f), V(0f, 0.170f, -0.018f), V(0.006f, 0.275f, -0.045f), V(0.030f, 0.345f, -0.105f), V(0.050f, 0.350f, -0.165f) }, new[] { 0.098f, 0.070f, 0.043f, 0.026f, 0.010f }, 4, 0.012f);
			for (int i = 0; i < 3; i++) s.Egg(V(0f, 0.15f + i * 0.055f, -0.018f - i * 0.012f), V(0.088f - i * 0.016f, 0.008f, 0.090f - i * 0.016f), V(-10f - i * 6f, 0f, i * 7f - 6f), 0.012f);
			Ring(s, 0.094f, 0.099f, 0.102f, 0.013f, -0.012f, 0.003f);
		}

		/// <summary>An egg combed into strands that run down from its top.</summary>
		private static void Strands(Sculptor s, Vector3 at, Vector3 radii, int strands, float depth, float blend, int seed, float waves = 0f)
		{
			s.Field(at, Math.Max(radii.x, Math.Max(radii.y, radii.z)) + depth, p =>
			{
				Vector3 q = p - at;
				var u = new Vector3(q.x / radii.x, q.y / radii.y, q.z / radii.z);
				float k = StructureMath.Length(u);
				if (k < 0.3f) return -0.3f * Math.Min(radii.x, radii.z);
				float d = k * (k - 1f) / StructureMath.Length(new Vector3(u.x / radii.x, u.y / radii.y, u.z / radii.z));
				float a = (float)Math.Atan2(q.x, q.z), n = PieceBuilder.Noise(q * 9f + new Vector3(4f, 4f, 4f), seed);
				float strand = (float)Math.Abs(Math.Sin(a * strands * 0.5 + n * 3.0 + waves * Math.Sin(q.y * 60.0)));
				return d - depth * (strand - 0.6f);
			}, blend);
		}

		private static void Hair(Sculptor s, StatueLook look)
		{
			if (look.Hat == StatueHat.Hood || look.Hat == StatueHat.Helm || look.Hat == StatueHat.CrestedHelm || look.Hat == StatueHat.Horned) return;
			if (look.Hair == StatueHair.None) return;
			int seed = look.Seed * 7;
			Strands(s, V(0f, 0.054f, -0.030f), V(0.083f, 0.080f, 0.090f), 22, 0.012f, 0.008f, seed);
			if (look.Hair == StatueHair.Short)
			{
				Strands(s, V(0f, 0f, -0.062f), V(0.066f, 0.070f, 0.052f), 16, 0.010f, 0.010f, seed + 1);
				// A few locks over the brow.
				for (int i = -2; i <= 2; i++) s.Curve(new[] { V(i * 0.018f, 0.112f, 0.030f), V(i * 0.021f, 0.092f, 0.066f), V(i * 0.022f + 0.007f, 0.066f, 0.078f - Math.Abs(i) * 0.004f) }, new[] { 0.011f, 0.012f, 0.004f }, 3, 0.005f);
				return;
			}
			for (int k = -1; k <= 1; k += 2)
			{
				// Parted in the middle and drawn back over the ears.
				for (int i = 0; i < 3; i++) s.Curve(new[] { V(k * 0.004f, 0.118f - i * 0.004f, 0.034f + i * 0.010f), V(k * (0.046f + i * 0.004f), 0.088f - i * 0.010f, 0.056f + i * 0.002f), V(k * 0.078f, 0.034f - i * 0.016f, 0.012f), V(k * 0.066f, -0.010f - i * 0.018f, -0.050f) }, new[] { 0.008f, 0.012f, 0.012f, 0.012f }, 4, 0.004f);
			}
			if (look.Hair == StatueHair.Bun)
			{
				Strands(s, V(0f, 0.030f, -0.128f), V(0.042f, 0.040f, 0.036f), 10, 0.010f, 0.010f, seed + 2, 1.5f);
				s.Curve(new[] { V(-0.030f, 0.030f, -0.105f), V(0f, 0.052f, -0.112f), V(0.030f, 0.030f, -0.105f), V(0f, 0.008f, -0.108f), V(-0.030f, 0.030f, -0.105f) }, new[] { 0.009f, 0.009f, 0.009f, 0.009f, 0.009f }, 4, 0.004f);
				return;
			}
			for (int i = 0; i < 9; i++)
			{
				float t = i / 8f * 2f - 1f, side = 0.070f * t, back = -0.094f + 0.052f * t * t;
				s.Curve(new[] { V(side, 0.045f, back), V(side * 1.15f, -0.075f, back - 0.012f), V(side * 1.35f + 0.008f * (i % 2), -0.175f, back - 0.022f), V(side * 1.30f, -0.255f - 0.030f * (1f - t * t), back - 0.030f) }, new[] { 0.021f, 0.022f, 0.020f, 0.006f }, 4, 0.006f);
			}
			for (int k = -1; k <= 1; k += 2) s.Curve(new[] { V(k * 0.076f, 0.02f, 0.004f), V(k * 0.088f, -0.09f, 0.012f), V(k * 0.092f, -0.17f, 0.062f), V(k * 0.080f, -0.245f, 0.092f) }, new[] { 0.014f, 0.019f, 0.017f, 0.005f }, 4, 0.006f);
		}

		private static void Beard(Sculptor s, StatueLook look)
		{
			float reach = look.Beard * 0.38f;
			for (int row = 0; row < 2; row++)
			{
				for (int i = 0; i < 9; i++)
				{
					float t = i / 8f * 2f - 1f, x = 0.062f * t, round = 1f - t * t, end = -0.105f - reach * (0.35f + 0.65f * round) * (row == 0 ? 1f : 0.62f), wave = 0.007f * (i % 2 * 2 - 1);
					float z = 0.018f + 0.050f * round;
					s.Curve(new[] { V(x * 1.02f, -0.045f - 0.028f * round, z - 0.004f + row * 0.008f), V(x + wave, -0.092f, z + 0.012f + row * 0.010f), V(x * 0.62f - wave, (end - 0.092f) * 0.5f, z + 0.020f + row * 0.010f), V(x * 0.22f, end, 0.066f + 0.012f * row) }, new[] { 0.010f, 0.0145f, 0.0125f, 0.004f }, 3, 0.005f);
				}
			}
			// The moustache parts over the lips.
			for (int k = -1; k <= 1; k += 2) s.Curve(new[] { V(k * 0.003f, -0.036f, 0.096f), V(k * 0.021f, -0.043f, 0.092f), V(k * 0.040f, -0.072f, 0.074f) }, new[] { 0.006f, 0.0085f, 0.004f }, 4, 0.003f);
		}

		private static void Ring(Sculptor s, float y, float rx, float rz, float thick, float z, float blend)
		{
			Vector3 last = Vector3.zero;
			for (int i = 0; i <= 16; i++)
			{
				StructureMath.SinCos(i * 22.5f, out float sin, out float cos);
				Vector3 at = V(sin * rx, y, cos * rz + z);
				if (i > 0) s.Bone(last, at, thick, thick, blend);
				last = at;
			}
		}

		private static void Hood(Sculptor s)
		{
			// A shell open towards the face, drawn forward over the brow and falling on the shoulders.
			s.Field(V(0f, 0f, -0.01f), 0.235f, p =>
			{
				float down = Sculptor.Ease(0.02f, -0.17f, p.y);
				float rx = 0.105f + 0.060f * down, rz = 0.136f + 0.018f * down;
				Vector3 q = p - V(0f, 0.012f, -0.014f);
				float y = (q.y > 0f ? q.y : q.y * 0.35f) / 0.148f, x = q.x / rx, z = q.z / rz;
				float point = 0.10f * Sculptor.Ease(0.4f, 1f, y) * Math.Max(0f, -z);
				float r = (float)Math.Sqrt(x * x + y * y + z * z), a = (float)Math.Atan2(q.x, q.y + 0.05f);
				float crease = 0.045f * (float)Math.Sin(a * 9f + p.z * 26f) * Sculptor.Ease(0.05f, -0.12f, p.y) + 0.018f * (float)Math.Sin(p.z * 70f + a * 3f);
				float d = Math.Abs(r - 1f - crease - point) * 0.100f - 0.0105f;
				// The mouth: a pointed oval in front.
				float mx = p.x / 0.072f, my = (p.y - 0.005f) / (p.y > 0f ? 0.112f : 0.150f), open = (float)Math.Sqrt(mx * mx + my * my);
				if (p.z > 0f) d = Math.Max(d, (1f - open) * 0.070f);
				return Math.Max(d, -0.195f - p.y);
			}, 0.006f);
			s.Curve(new[] { V(-0.072f, -0.10f, 0.088f), V(-0.082f, 0.02f, 0.112f), V(-0.048f, 0.110f, 0.112f), V(0f, 0.142f, 0.108f), V(0.048f, 0.110f, 0.112f), V(0.082f, 0.02f, 0.112f), V(0.072f, -0.10f, 0.088f) }, new[] { 0.010f, 0.011f, 0.011f, 0.011f, 0.011f, 0.011f, 0.010f }, 4, 0.006f);
		}

		private static void Helm(Sculptor s, bool crest, bool horns)
		{
			// A bowl to the nape with cheek pieces and a nose guard; the eyes stay open.
			s.Field(V(0f, 0.01f, -0.01f), 0.20f, p =>
			{
				Vector3 q = p - V(0f, 0.034f, -0.014f);
				float x = q.x / 0.090f, y = q.y / (q.y > 0f ? 0.098f : 0.62f), z = q.z / 0.110f;
				float r = (float)Math.Sqrt(x * x + y * y + z * z), d = Math.Abs(r - 1f) * 0.088f - 0.0068f;
				if (p.z > 0.02f)
				{
					// The opening in front: a T of eyes and mouth.
					float eyes = Math.Max(Math.Abs(p.x) - 0.058f, Math.Abs(p.y - 0.020f) - 0.019f), mouth = Math.Max(Math.Abs(p.x) - 0.017f - 0.10f * Math.Max(0f, -p.y - 0.02f), p.y - 0.02f);
					d = Math.Max(d, -Math.Min(eyes, mouth));
				}
				return Math.Max(d, (p.z > 0f ? -0.098f : -0.080f) - p.y);
			}, 0.004f);
			Ring(s, 0.052f, 0.093f, 0.113f, 0.008f, -0.014f, 0.004f);
			s.Bone(V(0f, 0.052f, 0.104f), V(0f, -0.016f, 0.116f), 0.0095f, 0.0085f, 0.005f);
			s.Curve(new[] { V(0f, 0.052f, 0.098f), V(0f, 0.128f, 0.040f), V(0f, 0.134f, -0.040f), V(0f, 0.052f, -0.126f) }, new[] { 0.0085f, 0.0085f, 0.0085f, 0.0085f }, 4, 0.005f);
			if (crest)
			{
				s.Field(V(0f, 0.08f, -0.05f), 0.24f, p =>
				{
					// A brush of horsehair from the brow to the nape.
					float y = p.y - 0.020f, z = p.z + 0.028f, r = (float)Math.Sqrt(y * y + z * z), a = (float)Math.Atan2(z, y);
					float high = 0.190f + 0.012f * (float)Math.Sin(a * 30f) + 0.02f * Sculptor.Ease(0.2f, -0.6f, a);
					float d = Math.Max(Math.Abs(p.x) - 0.0135f - 0.0025f * (float)Math.Sin(a * 60f), r - high);
					return Math.Max(d, Math.Max(a - 0.95f, -a - 2.25f) * r);
				}, 0.005f);
			}
			if (!horns) return;
			for (int k = -1; k <= 1; k += 2) s.Curve(new[] { V(k * 0.080f, 0.066f, -0.010f), V(k * 0.145f, 0.082f, 0f), V(k * 0.180f, 0.140f, 0.018f), V(k * 0.165f, 0.215f, 0.030f) }, new[] { 0.026f, 0.023f, 0.016f, 0.004f }, 4, 0.006f);
		}

		/// <summary>Crowns and rays have edges a melted skin cannot hold: they are cut of flat stone.</summary>
		private static void Crown(PieceBuilder b, StatueLook look, Sculptor head)
		{
			bool sun = look.Hat == StatueHat.Sunburst, small = look.Hat == StatueHat.Diadem;
			int points = small ? 1 : sun ? 13 : 8, sides = b.Sides(16);
			Vector3 At(float degrees, float r, float y)
			{
				StructureMath.SinCos(degrees, out float sin, out float cos);
				return head.Out(V(sin * 0.088f * r, 0.070f + y, cos * 0.101f * r - 0.022f));
			}
			// The band: out, over and in again.
			var rings = new Vector3[sides + 1, 5];
			for (int i = 0; i <= sides; i++)
			{
				float a = 360f * i / sides, tall = small ? 0.016f : 0.030f;
				rings[i, 0] = At(a, 0.98f, 0f);
				rings[i, 1] = At(a, 1.10f, 0f);
				rings[i, 2] = At(a, 1.12f, tall);
				rings[i, 3] = At(a, 1.02f, tall);
				rings[i, 4] = At(a, 1.00f, 0f);
			}
			b.Net(rings, 40f, true);
			for (int i = 0; i < points && b.Middling; i++)
			{
				bool big = i % 2 == 0;
				float a = small ? 0f : sun ? -96f + i * 16f : i * 45f, half = small ? 14f : sun ? 4.5f : 16f;
				float tall = small ? 0.055f : sun ? (big ? 0.17f : 0.115f) : big ? 0.085f : 0.055f, reach = sun ? (big ? 1.8f : 1.55f) : 1.20f;
				b.Hexa(new[]
				{
					At(a - half, 1.03f, 0.022f), At(a + half, 1.03f, 0.022f), At(a - half * 0.12f, reach - 0.05f, tall), At(a + half * 0.12f, reach - 0.05f, tall),
					At(a - half, 1.12f, 0.022f), At(a + half, 1.12f, 0.022f), At(a - half * 0.12f, reach, tall), At(a + half * 0.12f, reach, tall),
				}, 0.003f);
			}
		}

		// ── Hands ──

		private static void Hand(Sculptor s, StatueLook look, int k)
		{
			Arm arm = ArmOf(look, k);
			float w = look.Woman ? 0.88f : 1f;
			Vector3 along = arm.Along, palm = StructureMath.Unit(arm.Palm - along * Vector3.Dot(arm.Palm, along)), side = Vector3.Cross(along, palm);
			Vector3 P(float a, float u, float n) => arm.Wrist + (along * a + side * u + palm * n) * w;
			// Which edge of the hand the thumb is on follows from which hand it is and the way the palm looks.
			float thumb = k > 0 ? -1f : 1f;
			s.Limb(new[] { P(-0.045f, 0f, 0f), P(0.012f, 0f, 0f) }, new[] { 0.026f, 0.025f }, 0.012f);
			if (arm.Grip != Vector3.zero)
			{
				Vector3 held = Held(look, k), axis = StructureMath.Unit(arm.Grip), out_ = StructureMath.Unit(along - axis * Vector3.Dot(along, axis)), in_ = Vector3.Cross(axis, out_);
				if (Vector3.Dot(in_, palm) < 0f) in_ *= -1f;
				s.Limb(new[] { P(0.02f, 0f, 0f), held - in_ * 0.024f - out_ * 0.012f }, new[] { 0.027f, 0.030f }, 0.02f);
				for (int i = 0; i < 4; i++)
				{
					Vector3 level = held + axis * ((i - 1.5f) * 0.0195f);
					s.Curve(new[] { level - in_ * 0.030f + out_ * 0.006f, level + out_ * 0.030f - in_ * 0.004f, level + in_ * 0.026f + out_ * 0.012f, level + in_ * 0.024f - out_ * 0.016f }, new[] { 0.0125f, 0.0115f, 0.0105f, 0.0085f }, 3, 0.004f);
				}
				Vector3 up = held + axis * 0.034f;
				s.Curve(new[] { P(0.022f, 0f, 0f) + axis * 0.018f, up - out_ * 0.026f, up + in_ * 0.026f - out_ * 0.006f }, new[] { 0.014f, 0.0125f, 0.010f }, 3, 0.006f);
				return;
			}
			s.Limb(new[] { P(0.02f, 0.012f, 0f), P(0.072f, 0.020f, 0.002f) }, new[] { 0.021f, 0.0155f }, 0.016f);
			s.Limb(new[] { P(0.02f, -0.012f, 0f), P(0.070f, -0.020f, 0.002f) }, new[] { 0.021f, 0.0155f }, 0.016f);
			bool flat = look.Pose == StatuePose.Praying || look.Pose == StatuePose.Weeping;
			float curl = look.Pose == StatuePose.Down || look.Pose == StatuePose.Staff || look.Pose == StatuePose.HandOnHip ? 1f : flat ? 0.05f : 0.35f;
			for (int i = 0; i < 4; i++)
			{
				float u = (i - 1.5f) * -0.0185f * thumb, reach = i == 1 ? 0.085f : i == 3 ? 0.062f : 0.077f, bent = curl;
				// Two fingers up, two folded: somebody who explains the world.
				if (look.Pose == StatuePose.Teaching && k > 0) bent = i < 2 ? 0f : 1.9f;
				s.Curve(new[] { P(0.066f, u, 0.001f), P(0.066f + reach * 0.45f, u * 1.05f, 0.003f + 0.012f * bent), P(0.066f + reach * (1f - 0.18f * bent), u * 1.02f, 0.004f + 0.036f * bent) }, new[] { 0.0112f, 0.0102f, 0.0078f }, 3, 0.0035f);
			}
			s.Curve(new[] { P(0.018f, 0.020f * thumb, 0.004f), P(0.050f, 0.042f * thumb, 0.012f), P(0.082f, 0.044f * thumb, 0.018f + 0.01f * curl) }, new[] { 0.0145f, 0.0125f, 0.0085f }, 3, 0.006f);
			if (look.Pose != StatuePose.Praying) return;
			// Both hands are one stone.
			Vector3 Q(float a, float u, float n)
			{
				Vector3 p = P(a, u, n);
				return V(-p.x, p.y, p.z);
			}
			s.Limb(new[] { Q(-0.045f, 0f, 0f), Q(0.012f, 0f, 0f) }, new[] { 0.026f, 0.025f }, 0.012f);
			for (int m = -1; m <= 1; m += 2) s.Limb(new[] { Q(0.02f, m * 0.012f, 0f), Q(0.072f, m * 0.020f, 0.002f) }, new[] { 0.021f, 0.0155f }, 0.016f);
			for (int i = 0; i < 4; i++)
			{
				float u = (i - 1.5f) * 0.0185f, reach = i == 1 ? 0.085f : i == 3 ? 0.062f : 0.077f;
				s.Limb(new[] { Q(0.066f, u, 0.001f), Q(0.066f + reach, u, 0.004f) }, new[] { 0.0112f, 0.0078f }, 0.0035f);
			}
		}
	}
}
