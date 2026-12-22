using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The client's own prediction health over the last minute: how often the server corrected its movement by more than a
	/// centimetre, and what share of the hits it predicted the server rejected. Shown in the network overlay; the numbers
	/// every prediction fix is measured by.
	/// </summary>
	public static class PredictionHealth
	{
		/// <summary>The window the figures cover, seconds.</summary>
		public const float WindowSeconds = 60f;
		/// <summary>A correction counts when the server's position for a tick differs from the prediction by more than this, m.</summary>
		public const float CorrectionThresholdMetres = 0.01f;

		private static readonly Queue<float> corrections = new Queue<float>();
		private static readonly Queue<(float At, bool Rejected)> hits = new Queue<(float, bool)>();
		private static bool subscribed;

		/// <summary>The largest correction in the window, m.</summary>
		public static float LargestCorrectionMetres { get; private set; }
		private static float largestAt = float.NegativeInfinity;

		/// <summary>Records one reconcile's correction: the distance between the server's position for a tick and the prediction.</summary>
		public static void NoteCorrection(float metres)
		{
			float now = Time.unscaledTime;
			if (metres > CorrectionThresholdMetres)
			{
				corrections.Enqueue(now);
			}
			if (metres >= LargestCorrectionMetres || now - largestAt > WindowSeconds)
			{
				LargestCorrectionMetres = metres;
				largestAt = now;
			}
		}

		private static Vector3 shapeSum, shapeAbsSum;
		private static int shapeCount;

		/// <summary>Records one reconcile's correction from both positions, keeping its direction for <see cref="TakeCorrectionShape"/>.</summary>
		public static void NoteCorrection(Vector3 predicted, Vector3 server)
		{
			Vector3 delta = server - predicted;
			float metres = delta.magnitude;
			if (metres > CorrectionThresholdMetres)
			{
				shapeSum += delta;
				shapeAbsSum += new Vector3(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
				shapeCount++;
			}
			NoteCorrection(metres);
		}

		/// <summary>
		/// The corrections over the threshold since the last call: how many, their mean size per axis, and the mean signed
		/// height (server above the prediction is positive). Diagnostics (the bot client's status line).
		/// </summary>
		public static string TakeCorrectionShape()
		{
			if (shapeCount == 0)
			{
				return "none";
			}
			Vector3 mean = shapeAbsSum / shapeCount;
			string text = $"{shapeCount}: mean |x| {mean.x * 100f:0.0} |y| {mean.y * 100f:0.0} |z| {mean.z * 100f:0.0} cm, " +
				$"server higher by {shapeSum.y / shapeCount * 100f:0.0} cm";
			shapeSum = shapeAbsSum = Vector3.zero;
			shapeCount = 0;
			return text;
		}

		/// <summary>Per member and reason: how many reconciles found it wrong since the last take, and the first pair of values.</summary>
		private static readonly Dictionary<string, (int Count, string Example)> mismatches = new Dictionary<string, (int, string)>();

		/// <summary>
		/// Records one predicted member a reconcile found wrong: its name, why (the engine's mismatch reason), and, when the
		/// values could be read, this client's value and the server's.
		/// </summary>
		public static void NoteMismatch(string memberName, string reason, string values)
		{
			string key = memberName + " " + reason;
			mismatches[key] = mismatches.TryGetValue(key, out (int Count, string Example) seen)
				? (seen.Count + 1, seen.Example)
				: (1, values);
		}

		/// <summary>
		/// The members reconciles found wrong since the last call, most often first, each with its first example (client value
		/// then server value). Diagnostics (the bot client's status line).
		/// </summary>
		public static string TakeMismatchShape()
		{
			if (mismatches.Count == 0)
			{
				return "none";
			}
			var ordered = new List<KeyValuePair<string, (int Count, string Example)>>(mismatches);
			ordered.Sort((a, b) => b.Value.Count.CompareTo(a.Value.Count));
			var text = new System.Text.StringBuilder();
			for (int i = 0; i < ordered.Count && i < 8; i++)
			{
				if (i > 0)
				{
					text.Append("; ");
				}
				text.Append(ordered[i].Key).Append(' ').Append(ordered[i].Value.Count);
				if (!string.IsNullOrEmpty(ordered[i].Value.Example))
				{
					text.Append(" (").Append(ordered[i].Value.Example).Append(')');
				}
			}
			mismatches.Clear();
			return text.ToString();
		}

		private static readonly Dictionary<string, int> inputChanges = new Dictionary<string, int>();
		private static int inputTicks;

		/// <summary>Counts one input the owner built (the denominator of <see cref="TakeInputChangeShape"/>).</summary>
		public static void NoteInputTick() => inputTicks++;

		/// <summary>Records that an input field differs from the previous tick's input.</summary>
		public static void NoteInputChange(string field) => inputChanges[field] = inputChanges.TryGetValue(field, out int n) ? n + 1 : 1;

		/// <summary>Which input fields changed since the last call, out of how many inputs. Diagnostics (the bot's status line).</summary>
		public static string TakeInputChangeShape()
		{
			var text = new System.Text.StringBuilder();
			text.Append(inputTicks).Append(" inputs");
			foreach (KeyValuePair<string, int> change in inputChanges)
			{
				text.Append(", ").Append(change.Key).Append(' ').Append(change.Value);
			}
			inputChanges.Clear();
			inputTicks = 0;
			return text.ToString();
		}

		/// <summary>Corrections over <see cref="CorrectionThresholdMetres"/> in the last minute.</summary>
		public static int CorrectionsPerMinute
		{
			get
			{
				Prune(Time.unscaledTime);
				return corrections.Count;
			}
		}

		/// <summary>Predicted hits the server answered in the last minute.</summary>
		public static int HitsAnswered
		{
			get
			{
				Prune(Time.unscaledTime);
				return hits.Count;
			}
		}

		/// <summary>The share of answered predicted hits the server rejected in the last minute; NaN with none.</summary>
		public static double RejectedHitShare
		{
			get
			{
				Prune(Time.unscaledTime);
				if (hits.Count == 0)
				{
					return double.NaN;
				}
				int rejected = 0;
				foreach ((float _, bool r) in hits)
				{
					rejected += r ? 1 : 0;
				}
				return (double)rejected / hits.Count;
			}
		}

		/// <summary>Starts counting predicted hits (idempotent; client only).</summary>
		public static void EnsureSubscribed()
		{
			if (subscribed)
			{
				return;
			}
			subscribed = true;
			PredictedCombatEvents.OnPredictionConfirmed += _ => hits.Enqueue((Time.unscaledTime, false));
			// An evade or immunity is the server answering the hit, not contradicting where it landed.
			PredictedCombatEvents.OnPredictionRefused += (_, _) => hits.Enqueue((Time.unscaledTime, false));
			PredictedCombatEvents.OnPredictionRejected += _ => hits.Enqueue((Time.unscaledTime, true));
		}

		private static void Prune(float now)
		{
			while (corrections.Count > 0 && now - corrections.Peek() > WindowSeconds)
			{
				corrections.Dequeue();
			}
			while (hits.Count > 0 && now - hits.Peek().At > WindowSeconds)
			{
				hits.Dequeue();
			}
		}
	}
}
