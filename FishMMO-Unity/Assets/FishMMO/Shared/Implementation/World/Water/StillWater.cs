using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.Weather
{
	/// <summary>What fills a body of <see cref="StillWater"/>.</summary>
	[Serializable]
	public struct WaterFill
	{
		[Tooltip("How far under the top of its place the surface stands, metres. 0 fills it to the top.")]
		[Min(0f)] public float Below;

		[Tooltip("Nobody runs out of breath in it: enchanted water. Off: one has to come up for air, as in any lake.")]
		public bool Breathable;

		[Tooltip("The way and speed it carries swimmers along, metres a second (world x and z).")]
		public Vector2 Current;

		[ColorUsage(false)]
		[Tooltip("Its colour, looking through it.")]
		public Color Colour;

		[Tooltip("Metres off at which two thirds of the view is lost in it.")]
		[Range(2f, 200f)] public float SeeMetres;

		/// <summary>Clear blue-green water that has to be come up from to breathe.</summary>
		public static WaterFill Plain => new WaterFill { Colour = new Color(0.05f, 0.28f, 0.36f), SeeMetres = 22f };
	}

	/// <summary>
	/// Water with one flat surface standing somewhere in a scene: a flooded cave, a cistern, a drowned dungeon. Swum in, breathed
	/// or not, and drawn like any other water, because it answers the same questions (<see cref="WaterQuery"/>,
	/// <see cref="SurfaceWater"/>).
	/// </summary>
	/// <remarks>
	/// Its place is worked out once, when it is made: a player's step may ask it from a worker thread, where no transform can be
	/// read, and it must say the same on the server, on the client and in every replayed tick. It never moves.
	/// </remarks>
	public abstract class StillWater : SurfaceWater.IStackedAreaSource, SurfaceWater.IFlowingAreaSource, SurfaceWater.IBreathableSource
	{
		/// <summary>The height of its lowest bed and of its surface, world metres.</summary>
		public readonly float Bottom, Surface;

		/// <summary>What fills it.</summary>
		public readonly WaterFill Fill;

		private static readonly List<StillWater> standing = new List<StillWater>();

		/// <summary>All that stand now, for whoever draws them.</summary>
		public static IReadOnlyList<StillWater> Standing => standing;

		private Scene scene;
		private bool stands;

		protected StillWater(float bottom, float surface, WaterFill fill)
		{
			Bottom = bottom;
			Surface = surface;
			Fill = fill;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void StartAfresh() => standing.Clear();

		/// <summary>Whether its water, however high, is over or under a place at a height. Any thread.</summary>
		protected abstract bool Covers(float x, float y, float z);

		/// <summary>Whether it stands anywhere over or under a place. Any thread.</summary>
		protected abstract bool Covers(float x, float z);

		// ── Its look ──────────────────────────────────────────────────

		/// <summary>What its surface is drawn with; null when it is not to be seen.</summary>
		public virtual Material Look => null;

		/// <summary>Whether the view of an eye under its surface is dimmed by it. Not when its place has an air of its own that does.</summary>
		public virtual bool Dims => true;

		/// <summary>Adds its surface as triangles in the world: nothing for water that fills its place to the top.</summary>
		public virtual void Sheet(List<Vector3> corners, List<int> triangles)
		{
		}

		// ── Its place ─────────────────────────────────────────────────

		/// <summary>Lets it stand in a scene.</summary>
		public void Stand(Scene scene)
		{
			Drain();
			this.scene = scene;
			stands = true;
			standing.Add(this);
			SurfaceWater.Register(this);
			WaterQuery.RegisterInland(scene, this);
		}

		/// <summary>Takes it away.</summary>
		public virtual void Drain()
		{
			if (!stands)
			{
				return;
			}
			stands = false;
			standing.Remove(this);
			SurfaceWater.Unregister(this);
			WaterQuery.UnregisterInland(scene, this);
		}

		// ── What is asked of water ────────────────────────────────────

		/// <summary>True for a point in the water.</summary>
		public bool Holds(Vector3 point) => point.y >= Bottom && point.y < Surface && Covers(point.x, point.y, point.z);

		/// <inheritdoc />
		public float Level => float.NegativeInfinity;

		/// <inheritdoc />
		public float WaveHeight => 0f;

		/// <inheritdoc />
		public bool Breathable => Fill.Breathable;

		/// <inheritdoc />
		public bool IsUnder(Vector3 point) => Holds(point);

		/// <inheritdoc />
		public bool TryGetSurface(float x, float z, out float level)
		{
			bool here = Surface > Bottom && Covers(x, z);
			level = here ? Surface : float.NegativeInfinity;
			return here;
		}

		/// <inheritdoc />
		public bool TryGetSurface(float x, float z, out float level, out bool lava)
		{
			lava = false;
			return TryGetSurface(x, z, out level);
		}

		/// <inheritdoc />
		public bool TryGetSurface(float x, float y, float z, out float level, out bool lava)
		{
			lava = false;
			// Feet stand on the bed, or a little in it.
			bool here = Surface > Bottom && Bottom <= y + SurfaceWater.FloorReach && Covers(x, Mathf.Clamp(y + 0.3f, Bottom, Surface - 0.01f), z);
			level = here ? Surface : float.NegativeInfinity;
			return here;
		}

		/// <inheritdoc />
		public Vector2 CurrentAt(float x, float z) => Fill.Current.sqrMagnitude > 0f && Covers(x, z) ? Fill.Current : Vector2.zero;

		/// <inheritdoc />
		public Vector2 FlowAt(float x, float z, bool lava, float height) => Fill.Current;
	}
}
