using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// A film in the world: the camera flies through a tutorial stage's shots, smoothly, and comes to rest at the last.
	/// </summary>
	public sealed class TutorialFilm
	{
		private readonly List<Transform> shots = new List<Transform>();
		private readonly float seconds;
		private readonly Camera camera;
		private float time;

		/// <summary>Seconds since it began.</summary>
		public float Time => time;

		/// <summary>How far through it is, 0 to 1.</summary>
		public float Share => Mathf.Clamp01(time / seconds);

		public bool Over => time >= seconds || camera == null;

		/// <summary>Takes the world camera. Null when there is nothing to show or no camera.</summary>
		public static TutorialFilm Begin(List<Transform> shots, float seconds)
		{
			Camera camera = Camera.main;
			var film = new TutorialFilm(camera, seconds);
			foreach (Transform shot in shots)
			{
				if (shot != null)
				{
					film.shots.Add(shot);
				}
			}
			if (camera == null || film.shots.Count == 0)
			{
				return null;
			}
			WorldCameraHold.Take(film);
			film.Place();
			return film;
		}

		private TutorialFilm(Camera camera, float seconds)
		{
			this.camera = camera;
			this.seconds = Mathf.Max(0.5f, seconds);
		}

		/// <summary>Moves it on. A long frame counts as a short one, so that loading does not eat the film.</summary>
		public void Advance(float deltaTime)
		{
			time += Mathf.Min(deltaTime, 0.1f);
			Place();
		}

		/// <summary>Gives the camera back.</summary>
		public void End()
		{
			WorldCameraHold.Release(this);
		}

		private void Place()
		{
			if (camera == null)
			{
				return;
			}
			View(shots, Share, out Vector3 position, out Quaternion rotation);
			camera.transform.SetPositionAndRotation(position, rotation);
		}

		/// <summary>The view a share of the way through <paramref name="shots"/>: a soft start and end, no stop between.</summary>
		public static void View(IReadOnlyList<Transform> shots, float share, out Vector3 position, out Quaternion rotation)
		{
			float eased = Ease(Mathf.Clamp01(share));
			float along = eased * (shots.Count - 1);
			int from = Mathf.Clamp(Mathf.FloorToInt(along), 0, Mathf.Max(0, shots.Count - 2));
			float t = along - from;
			Transform At(int i) => shots[Mathf.Clamp(i, 0, shots.Count - 1)];
			Vector3 a = At(from - 1).position, b = At(from).position, c = At(from + 1).position, d = At(from + 2).position;
			position = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
			rotation = Quaternion.Slerp(At(from).rotation, At(from + 1).rotation, t * t * (3f - 2f * t));
		}

		/// <summary>Even speed with a soft start and end over the first and last eighth.</summary>
		private static float Ease(float x)
		{
			const float edge = 0.125f;
			float whole = 1f - edge;
			if (x < edge)
			{
				return x * x / (2f * edge) / whole;
			}
			if (x > 1f - edge)
			{
				float left = 1f - x;
				return 1f - left * left / (2f * edge) / whole;
			}
			return (x - edge * 0.5f) / whole;
		}

		/// <summary>Which of <paramref name="lines"/> is said at <paramref name="share"/>, and how solid it is drawn, 0 to 1.</summary>
		public static string LineAt(IReadOnlyList<string> lines, float share, out float opacity)
		{
			opacity = 0f;
			if (lines == null || lines.Count == 0)
			{
				return string.Empty;
			}
			// The first tenth is the title's.
			float at = (Mathf.Clamp01(share) - 0.1f) / 0.9f * lines.Count;
			if (at < 0f)
			{
				return string.Empty;
			}
			int line = Mathf.Min((int)at, lines.Count - 1);
			float within = at - line;
			opacity = Mathf.Clamp01(Math.Min(within, 1f - within) * 8f);
			return lines[line] ?? string.Empty;
		}
	}
}
