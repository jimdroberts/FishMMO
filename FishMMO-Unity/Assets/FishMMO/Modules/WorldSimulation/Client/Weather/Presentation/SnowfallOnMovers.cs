using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Weather;

namespace FishMMO.Client
{
	/// <summary>
	/// How hard snow falls on somebody standing at a place now, for the caps of what moves (<see cref="CarriedSnow"/>): the
	/// weather of that place, none of it under a roof, in a cave or in the water.
	/// </summary>
	public sealed class SnowfallOnMovers
	{
		/// <summary>How wide and how tall a cell is that shares one reading, metres: a crowd asks once.</summary>
		private const float CellWidth = 48f, CellHeight = 24f;

		/// <summary>Seconds a cell's reading is kept.</summary>
		private const float KeepSeconds = 3f;

		/// <summary>How far over the feet something must be to be a roof, and how deep the water must be to wash snow off, metres.</summary>
		public const float RoofClearance = 2.5f, WashDepth = 1.2f;

		private readonly Dictionary<Vector3Int, float> cells = new Dictionary<Vector3Int, float>();
		private readonly Func<Vector3, float> fallAt, openFall;
		private SkyOcclusionMap roofs;
		private WeatherContext context;
		private bool hasContext;
		private float age;

		/// <param name="openFall">The snow falling under the open sky at a place, 0..1; the weather's own when null.</param>
		public SnowfallOnMovers(Func<Vector3, float> openFall = null)
		{
			this.openFall = openFall ?? Weather;
			fallAt = At;
		}

		/// <summary>One frame: snow falls on what moves, or goes from it.</summary>
		public void Update(float deltaTime, bool known, in WeatherContext weather, SkyOcclusionMap occlusion)
		{
			age += deltaTime;
			if (age >= KeepSeconds || known != hasContext || weather.Scene != context.Scene)
			{
				cells.Clear();
				age = 0f;
			}
			hasContext = known;
			context = weather;
			roofs = occlusion;
			CarriedSnow.Tick(deltaTime, fallAt);
		}

		private float At(Vector3 feet)
		{
			if (!hasContext || (roofs != null && roofs.IsCovered(feet, RoofClearance)) || SurfaceWater.IsUnder(feet + Vector3.up * WashDepth))
			{
				return 0f;
			}
			var cell = new Vector3Int(Mathf.FloorToInt(feet.x / CellWidth), Mathf.FloorToInt(feet.y / CellHeight), Mathf.FloorToInt(feet.z / CellWidth));
			if (!cells.TryGetValue(cell, out float fall))
			{
				fall = openFall(feet);
				cells[cell] = fall;
			}
			return fall;
		}

		private float Weather(Vector3 feet)
		{
			WeatherSample here = WeatherField.Sample(context.Timeline, context.Settings, context.Scene, feet, (uint)Math.Max(0.0, context.Tick));
			return Falls(here.Frame, here.Shelter);
		}

		/// <summary>The snow a frame of weather drops on somebody in it, 0..1, <paramref name="shelter"/> (0..1) of it kept off.</summary>
		public static float Falls(in WeatherFrame frame, float shelter)
		{
			return Mathf.Clamp01(frame[WeatherChannel.SnowCoverRate]) * (1f - Mathf.Clamp01(shelter));
		}
	}
}
