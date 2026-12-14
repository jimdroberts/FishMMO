using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The base of the raid states: the states an NPC runs while it carries a raid order (<see cref="AIController.RaidOrder"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Made at run time, never authored.</b> One instance of each, shared by every brain (<see cref="RaidStates"/>), as
	/// every state asset is: the per-NPC data (route, leg, goal, timers) is the brain's own (<c>AIController.Raid</c>). They
	/// run as <see cref="AIStateKind.Custom"/>, through the adapter.
	/// </para>
	/// <para>
	/// <b>No leash.</b> <see cref="BaseAIState.LeashUpdateRate"/> is 0, and a brain with an order leashes by the order's own
	/// chase rule instead (<see cref="RaidOrderRules.ChaseRange"/>): breaking off back to its errand, never warped home,
	/// never healed. The brain's home follows the order's goal.
	/// </para>
	/// </remarks>
	public abstract class RaidAIState : BaseAIState
	{
		/// <summary>The order this state carries out.</summary>
		public abstract RaidOrder Order { get; }

		/// <summary>No leash, ever; see the class remarks.</summary>
		protected virtual void OnEnable()
		{
			LeashUpdateRate = 0f;
			MinLeashRange = 0f;
			MaxLeashRange = 0f;
		}

		/// <inheritdoc />
		public override float GetUpdateRate()
		{
			return RaidOrderRules.StateUpdateSeconds;
		}

		/// <inheritdoc />
		public override void Exit(AIController controller)
		{
		}
	}

	/// <summary>Walks the route leg by leg in a loose column, fighting what it meets; holds the ground at its end.</summary>
	public sealed class RaidMarchState : RaidAIState
	{
		/// <inheritdoc />
		public override RaidOrder Order => RaidOrder.March;

		/// <inheritdoc />
		public override void Enter(AIController controller) => controller.EnterRaidMarch();

		/// <inheritdoc />
		public override void UpdateState(AIController controller, float deltaTime) => controller.UpdateRaidMarch(deltaTime);
	}

	/// <summary>Wanders the held ground around the route's end, fighting there.</summary>
	public sealed class RaidHoldState : RaidAIState
	{
		/// <inheritdoc />
		public override RaidOrder Order => RaidOrder.Hold;

		/// <inheritdoc />
		public override void Enter(AIController controller) => controller.EnterRaidHold();

		/// <inheritdoc />
		public override void UpdateState(AIController controller, float deltaTime) => controller.UpdateRaidHold(deltaTime);
	}

	/// <summary>Runs the route back to its start, fighting only what attacks it.</summary>
	public sealed class RaidRetreatState : RaidAIState
	{
		/// <inheritdoc />
		public override RaidOrder Order => RaidOrder.Retreat;

		/// <inheritdoc />
		public override void Enter(AIController controller) => controller.EnterRaidRetreat();

		/// <inheritdoc />
		public override void UpdateState(AIController controller, float deltaTime) => controller.UpdateRaidRetreat(deltaTime);
	}

	/// <summary>Runs to a place and stands there, never fighting.</summary>
	public sealed class RaidFleeState : RaidAIState
	{
		/// <inheritdoc />
		public override RaidOrder Order => RaidOrder.Flee;

		/// <inheritdoc />
		public override void Enter(AIController controller) => controller.EnterRaidFlee();

		/// <inheritdoc />
		public override void UpdateState(AIController controller, float deltaTime) => controller.UpdateRaidFlee(deltaTime);
	}

	/// <summary>Stands bound where it is: no movement, no fight.</summary>
	public sealed class RaidCaptiveState : RaidAIState
	{
		/// <inheritdoc />
		public override RaidOrder Order => RaidOrder.Captive;

		/// <inheritdoc />
		public override float GetUpdateRate()
		{
			return RaidOrderRules.CaptiveUpdateSeconds;
		}

		/// <inheritdoc />
		public override void Enter(AIController controller) => controller.EnterRaidCaptive();

		/// <inheritdoc />
		public override void UpdateState(AIController controller, float deltaTime) => controller.UpdateRaidCaptive(deltaTime);
	}

	/// <summary>
	/// The shared raid state instances, made on first use and kept for the process (never saved, never unloaded).
	/// </summary>
	public static class RaidStates
	{
		private static RaidMarchState march;
		private static RaidHoldState hold;
		private static RaidRetreatState retreat;
		private static RaidFleeState flee;
		private static RaidCaptiveState captive;

		/// <summary>The state that carries out <paramref name="order"/>; null for <see cref="RaidOrder.None"/>.</summary>
		public static RaidAIState For(RaidOrder order)
		{
			switch (order)
			{
				case RaidOrder.March: return Make(ref march, "Raid March");
				case RaidOrder.Hold: return Make(ref hold, "Raid Hold");
				case RaidOrder.Retreat: return Make(ref retreat, "Raid Retreat");
				case RaidOrder.Flee: return Make(ref flee, "Raid Flee");
				case RaidOrder.Captive: return Make(ref captive, "Raid Captive");
				default: return null;
			}
		}

		private static T Make<T>(ref T state, string name) where T : RaidAIState
		{
			// Unity's null: an instance destroyed with a domain (an editor test run) is made again.
			if (state == null)
			{
				state = ScriptableObject.CreateInstance<T>();
				state.name = name;
				state.hideFlags = HideFlags.HideAndDontSave;
			}
			return state;
		}
	}
}
