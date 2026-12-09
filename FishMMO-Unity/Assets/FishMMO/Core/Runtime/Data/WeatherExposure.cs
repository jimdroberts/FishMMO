namespace FishMMO.Core
{
	/// <summary>
	/// When a character's weather exposure is stepped: the sample interval and the sample-tick test the exposure controller
	/// runs on every peer. Pure.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Exposure samples the weather once every <see cref="SampleInterval"/> weather ticks, on a boundary of the weather tick
	/// shifted by the character's own phase (<see cref="SamplePhase"/>), so the server and the owner sample on the same ticks,
	/// a replay repeats the same ones, and a scene's characters do not all sample on one tick. Every other tick
	/// does nothing at all, which is what lets the server's batched step skip the controller on those ticks without asking
	/// anything else (<see cref="IsSampleTick"/>).
	/// </para>
	/// <para>
	/// The arithmetic is the engine's rounding written out (<c>Mathf.RoundToInt</c> is <c>(int)Math.Round</c> on the float,
	/// <c>Mathf.Max</c> is a plain comparison), so the answer is the controller's, bit for bit, on every tick delta.
	/// </para>
	/// </remarks>
	public static class WeatherExposureRules
	{
		/// <summary>The tick delta assumed when there is no clock to read (thirty ticks a second).</summary>
		public const double DefaultTickDelta = 1.0 / 30.0;

		/// <summary>The smallest tick delta the interval divides by, so a zero or negative delta cannot divide by zero.</summary>
		public const float MinimumTickDelta = 1e-4f;

		/// <summary>
		/// Weather ticks between samples: <paramref name="sampleSeconds"/> in ticks of <paramref name="tickDelta"/>,
		/// rounded to the nearest (halves to even), never below one.
		/// </summary>
		public static uint SampleInterval(float sampleSeconds, double tickDelta)
		{
			float delta = (float)tickDelta;
			float divisor = MinimumTickDelta > delta ? MinimumTickDelta : delta;
			float ticks = sampleSeconds / divisor;
			int rounded = (int)System.Math.Round(ticks);
			return (uint)(1 > rounded ? 1 : rounded);
		}

		/// <summary>True when <paramref name="weatherTick"/> is a tick the exposure is sampled and stepped on, with no phase.</summary>
		public static bool IsSampleTick(uint weatherTick, uint interval) => IsSampleTick(weatherTick, interval, 0u);

		/// <summary>
		/// True when <paramref name="weatherTick"/> is a tick a character whose phase is <paramref name="phase"/>
		/// (<see cref="SamplePhase"/>) samples and steps its exposure on: one tick in every <paramref name="interval"/>, that
		/// many ticks before a boundary of the weather tick.
		/// </summary>
		/// <remarks>
		/// The phase spreads a scene's characters over the interval: with one phase for all, every character sampled the
		/// weather on the same tick, once a second, and that one tick carried a second's worth of weather for the whole
		/// scene. The sum wraps with the tick, the same on every peer.
		/// </remarks>
		public static bool IsSampleTick(uint weatherTick, uint interval, uint phase)
		{
			if (interval <= 1u)
			{
				return true;
			}
			return unchecked(weatherTick + phase) % interval == 0u;
		}

		/// <summary>
		/// The phase of a character's exposure samples within <paramref name="interval"/>: its network object id, which the
		/// server and every client already hold, so the phase is never sent. Zero for an object not spawned (a negative id).
		/// </summary>
		public static uint SamplePhase(int objectId, uint interval)
		{
			if (interval <= 1u || objectId <= 0)
			{
				return 0u;
			}
			return (uint)objectId % interval;
		}

		/// <summary>
		/// The weather tick of a server's replicate: its own clock's tick. The server is the authority on when "now" is,
		/// and the input's tick is only the owner's label for it. The unset tick (zero) reads the timeline's first tick,
		/// which is the same number.
		/// </summary>
		public static uint ServerWeatherTick(uint serverTick) => serverTick;
	}
}

namespace FishMMO.Core
{
	/// <summary>
	/// A character's weather exposure: the level of each exposure state, which states and recipes hold their buff, and
	/// which states a recipe is holding the buff for. A component on the character's Core entity, which the exposure
	/// controller is a view onto.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Indexed by the controller's layout: <see cref="Levels"/>, <see cref="Held"/> and <see cref="Suppressed"/> by the
	/// position of a state in its states sorted by template id (the reconcile order), <see cref="RecipesHeld"/> by the
	/// position of a recipe in its recipes sorted the same way. The layout is the character's prefab's and does not change
	/// while it lives; the arrays are made once, when the controller first lays the state out
	/// (<see cref="WeatherExposureStateRules.LayOutStates"/>), never per tick.
	/// </para>
	/// <para>
	/// Main thread: a step reads the scene's weather and applies and removes buffs, so nothing steps this on the workers.
	/// </para>
	/// </remarks>
	public struct WeatherExposureState
	{
		/// <summary>Each state's level, 0 to 1.</summary>
		public float[] Levels;

		/// <summary>True for each state whose buff is held.</summary>
		public bool[] Held;

		/// <summary>True for each state whose buff a holding recipe has taken over.</summary>
		public bool[] Suppressed;

		/// <summary>True for each recipe that holds.</summary>
		public bool[] RecipesHeld;

		/// <summary>Server: the weather tick the last step ran on (<see cref="HasLastServerStep"/> says whether one has).</summary>
		public uint LastServerStepTick;

		/// <summary>Server: true once a step has run.</summary>
		public bool HasLastServerStep;
	}

	/// <summary>Laying out and clearing a <see cref="WeatherExposureState"/>. Allocates only when a layout changes size.</summary>
	public static class WeatherExposureStateRules
	{
		/// <summary>
		/// Gives <paramref name="state"/> room for <paramref name="stateCount"/> states: new, zeroed arrays when it has none or
		/// they are another size, else the arrays as they are.
		/// </summary>
		public static void LayOutStates(ref WeatherExposureState state, int stateCount)
		{
			if (stateCount < 0)
			{
				stateCount = 0;
			}
			if (state.Levels == null || state.Levels.Length != stateCount)
			{
				state.Levels = new float[stateCount];
				state.Held = new bool[stateCount];
				state.Suppressed = new bool[stateCount];
			}
		}

		/// <summary>Gives <paramref name="state"/> room for <paramref name="recipeCount"/> recipes, as <see cref="LayOutStates"/> does.</summary>
		public static void LayOutRecipes(ref WeatherExposureState state, int recipeCount)
		{
			if (recipeCount < 0)
			{
				recipeCount = 0;
			}
			if (state.RecipesHeld == null || state.RecipesHeld.Length != recipeCount)
			{
				state.RecipesHeld = new bool[recipeCount];
			}
		}

		/// <summary>Every level to zero, nothing held or suppressed, no step run; the arrays are kept.</summary>
		public static void Clear(ref WeatherExposureState state)
		{
			if (state.Levels != null)
			{
				System.Array.Clear(state.Levels, 0, state.Levels.Length);
				System.Array.Clear(state.Held, 0, state.Held.Length);
				System.Array.Clear(state.Suppressed, 0, state.Suppressed.Length);
			}
			if (state.RecipesHeld != null)
			{
				System.Array.Clear(state.RecipesHeld, 0, state.RecipesHeld.Length);
			}
			state.LastServerStepTick = 0u;
			state.HasLastServerStep = false;
		}

		/// <summary>True when <paramref name="state"/> holds anything a step or a reconcile would have to carry: a level, a hold.</summary>
		public static bool IsEmpty(in WeatherExposureState state)
		{
			if (state.Levels != null)
			{
				for (int i = 0; i < state.Levels.Length; i++)
				{
					if (state.Levels[i] != 0f || state.Held[i] || state.Suppressed[i])
					{
						return false;
					}
				}
			}
			if (state.RecipesHeld != null)
			{
				for (int i = 0; i < state.RecipesHeld.Length; i++)
				{
					if (state.RecipesHeld[i])
					{
						return false;
					}
				}
			}
			return true;
		}
	}
}
