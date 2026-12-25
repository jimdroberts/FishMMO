using System.Collections.Generic;
using FishMMO.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Keeps the cost of deciding who sees what proportional to what is near each player, instead of to every player times
	/// every networked object in the process.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it replaces.</b> Without it the engine asks every object's rules about every connection, whatever scene copy or
	/// corner of the map either is in. A process holding several copies of a scene then pays, for each player, for the objects
	/// of all of them.
	/// </para>
	/// <para>
	/// <b>How it works.</b> The engine's <see cref="InterestTechnique.SpatialBroadphase"/> skips a pair when the connection
	/// holds nothing of the object and is farther from it than the object's cutoff. It only narrows objects whose distance rule
	/// derives from <see cref="DistanceInterestConditionBase"/>, so <see cref="Wrap"/> puts FishMMO's own rules behind one. The
	/// rule still gives every answer; the wrapper only says how far away a pair is not worth asking about.
	/// </para>
	/// <para>
	/// <b>Scene copies.</b> Copies of a scene stand at the same coordinates, so distance alone does not tell them apart.
	/// <see cref="TryReadPosition"/> gives each copy its own block of space, farther from every other than any cutoff
	/// (<see cref="CopySpacing"/>). Only the broadphase sees these positions: the rules measure with the real ones.
	/// </para>
	/// <para>
	/// <b>Engine editions.</b> One without distance rules keeps answering <see cref="InterestTechnique.Pairwise"/>, and
	/// <see cref="Install"/> then leaves the rules unwrapped: the same answers at the old cost.
	/// </para>
	/// </remarks>
	public static class InterestBroadphase
	{
		/// <summary>Metres between the blocks two scene copies are measured in.</summary>
		public const float CopySpacing = 65536f;

		/// <summary>
		/// A cutoff no two objects of one scene copy are ever beyond, and any two objects of different copies always are. For
		/// rules that must be asked about every player in their own copy.
		/// </summary>
		public const float SceneCutoff = 40000f;

		/// <summary>
		/// Metres added to a rule's widest range for its cutoff: a skipped pair is well outside the rule, whatever rounding the
		/// copy blocks add to a position.
		/// </summary>
		public const float CutoffMargin = 25f;

		/// <summary>
		/// Ticks between two looks at the same pair at <see cref="LookPace.Regular"/>, quicker than the server looks by itself
		/// (<see cref="Pace"/>).
		/// </summary>
		public const uint EvaluationIntervalTicks = 10;

		/// <summary>Copy blocks along each axis before the numbering wraps.</summary>
		private const int BlocksPerAxis = 32;

		/// <summary>The block each scene copy is measured in, by its network handle, numbered as they are first met.</summary>
		private static readonly Dictionary<uint, int> blockByScene = new Dictionary<uint, int>(KeyComparers.UInt);

		/// <summary>How often a pair is looked at again. A load test compares the paces within one run.</summary>
		public enum LookPace
		{
			/// <summary>Every <see cref="EvaluationIntervalTicks"/> ticks.</summary>
			Regular,
			/// <summary>
			/// Once a ranking pass, <see cref="ObserverStreamingPolicy.RescheduleIntervalTicks"/>. The usual pace: the visibility
			/// ranking behind the budget has nothing new to say in between, so a quicker look mostly repeats its answers, and
			/// looking is the largest single cost of a full scene server.
			/// </summary>
			WithRanking,
			/// <summary>Every <see cref="SlowEvaluationIntervalTicks"/> ticks, to see what the looking itself costs.</summary>
			Slow,
		}

		/// <summary>Ticks between two looks at the same pair at <see cref="LookPace.Slow"/>.</summary>
		public const uint SlowEvaluationIntervalTicks = 60;

		private static InterestManager installedOn;
		private static LookPace pace = LookPace.WithRanking;

		/// <summary>The pace the scene server looks at pairs at.</summary>
		public static LookPace Pace
		{
			get => pace;
			set
			{
				pace = value;
				if (installedOn != null)
				{
					installedOn.EvaluationIntervalTicks =
						value == LookPace.Slow ? SlowEvaluationIntervalTicks :
						value == LookPace.WithRanking ? ObserverStreamingPolicy.RescheduleIntervalTicks :
						EvaluationIntervalTicks;
				}
			}
		}

		private static uint lastScene;
		private static Vector3 lastOffset;

		/// <summary>Whether rules built now are wrapped: a scene server whose engine narrows by distance.</summary>
		public static bool IsInstalled { get; private set; }

		/// <summary>Starts a new play session with nothing installed.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState()
		{
			IsInstalled = false;
			installedOn = null;
			pace = LookPace.WithRanking;
			blockByScene.Clear();
			lastScene = NetworkSystem.UnsetSceneHandle;
			lastOffset = Vector3.zero;
		}

		/// <summary>
		/// Chooses the broadphase on a scene server. Call before anything with a distance rule spawns: the engine refuses the
		/// choice afterwards.
		/// </summary>
		/// <param name="networkManager">The scene server.</param>
		/// <returns>True when the engine narrows by distance and rules built from now on are wrapped.</returns>
		public static bool Install(CoreManager networkManager)
		{
			InterestManager interestManager = networkManager?.InterestManager;
			if (interestManager == null)
			{
				return false;
			}
			installedOn = interestManager;
			Pace = pace;
			interestManager.SetInterestTechnique(InterestTechnique.SpatialBroadphase, InterestAxes.Xyz);
			IsInstalled = interestManager.Technique == InterestTechnique.SpatialBroadphase;
			if (IsInstalled)
			{
				interestManager.SetPositionReader(CopyPositionReader.Instance);
			}
			return IsInstalled;
		}

		/// <summary>Stops wrapping rules. Those already wrapped stay so until their systems stop.</summary>
		public static void Uninstall()
		{
			ResetState();
		}

		/// <summary>Puts a rule behind the broadphase when one is installed.</summary>
		/// <param name="rule">The rule, new for one system.</param>
		/// <returns>The rule to register: <paramref name="rule"/> itself without a broadphase.</returns>
		public static IInterestCondition Wrap(IBroadphaseRule rule)
		{
			return IsInstalled ? new BroadphaseInterestCondition(rule) : rule;
		}

		/// <summary>
		/// Where a system's object is for the broadphase: its position, moved to its scene copy's block.
		/// </summary>
		/// <param name="networkSystem">The system.</param>
		/// <param name="networkObject">The object the system belongs to.</param>
		/// <param name="position">The position to measure, when there is one.</param>
		/// <returns>
		/// False for a system in no scene copy, which the engine then asks about for every connection rather than skip.
		/// </returns>
		public static bool TryReadPosition(NetworkSystem networkSystem, NetworkSystemObject networkObject, out System.Numerics.Vector3 position)
		{
			uint scene = networkSystem.SceneHandle;
			if (scene == NetworkSystem.UnsetSceneHandle || networkObject == null)
			{
				position = default;
				return false;
			}
			if (scene != lastScene)
			{
				lastOffset = CopyOffset(BlockOf(scene));
				lastScene = scene;
			}
			Vector3 world = networkObject.transform.position + lastOffset;
			position = new System.Numerics.Vector3(world.x, world.y, world.z);
			return true;
		}

		/// <summary>The block a scene copy is measured in.</summary>
		private static int BlockOf(uint scene)
		{
			if (!blockByScene.TryGetValue(scene, out int block))
			{
				block = blockByScene.Count;
				blockByScene.Add(scene, block);
			}
			return block;
		}

		/// <summary>The offset of a block: any two of the first 32,768 are at least <see cref="CopySpacing"/> apart along an axis.</summary>
		/// <param name="block">The block's number, from zero.</param>
		/// <returns>The offset added to positions in it.</returns>
		public static Vector3 CopyOffset(int block)
		{
			return new Vector3(
				block % BlocksPerAxis,
				block / BlocksPerAxis / BlocksPerAxis % BlocksPerAxis,
				block / BlocksPerAxis % BlocksPerAxis) * CopySpacing;
		}

		/// <summary>The engine's position reader on a scene server, for whatever measures without one of the wrapped rules.</summary>
		private sealed class CopyPositionReader : IInterestPositionReader
		{
			public static readonly CopyPositionReader Instance = new CopyPositionReader();

			/// <inheritdoc/>
			public bool TryReadPosition(NetworkSystem networkSystem, out System.Numerics.Vector3 position)
			{
				if (!NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject))
				{
					position = default;
					return false;
				}
				return InterestBroadphase.TryReadPosition(networkSystem, networkObject, out position);
			}
		}
	}

	/// <summary>A distance rule the broadphase may skip far pairs of; see <see cref="InterestBroadphase"/>.</summary>
	public interface IBroadphaseRule : IInterestCondition
	{
		/// <summary>
		/// The distance past which the object is never held by a connection, in metres. A pair beyond it that holds nothing is
		/// not asked about.
		/// </summary>
		float BroadphaseCutoff { get; }

		/// <summary>
		/// Called once a pass with this rule's own system before its position is read.
		/// </summary>
		/// <param name="networkSystem">The system the rule belongs to.</param>
		/// <param name="networkObject">Its object.</param>
		/// <returns>False when some connection must be asked about at any distance, so none is skipped this pass.</returns>
		bool PrepareBroadphase(NetworkSystem networkSystem, NetworkSystemObject networkObject);
	}

	/// <summary>
	/// A FishMMO rule as the engine's broadphase wants it: a distance rule with a cutoff, answering through the rule itself.
	/// </summary>
	public sealed class BroadphaseInterestCondition : DistanceInterestConditionBase
	{
		/// <summary>The rule behind this one.</summary>
		public IBroadphaseRule Rule { get; }

		/// <summary>The rule's own object, once met.</summary>
		private NetworkSystemObject ownObject;

		/// <summary>Wraps a rule.</summary>
		/// <param name="rule">The rule, new for one system.</param>
		public BroadphaseInterestCondition(IBroadphaseRule rule) : base(0f, rule.BroadphaseCutoff)
		{
			Rule = rule;
		}

		/// <inheritdoc/>
		/// <remarks>Spawn is always declared: the engine narrows only a rule that can take an object away.</remarks>
		public override InterestEffect Effects => Rule.Effects | InterestEffect.Spawn;

		/// <inheritdoc/>
		public override InterestResult Evaluate(NetworkSystem networkSystem, Connection connection) => Rule.Evaluate(networkSystem, connection);

		/// <inheritdoc/>
		/// <remarks>
		/// Asked for this rule's own system, and through whichever rule comes first for the character a connection is measured
		/// from. Only characters are controlled, and they are measured the same through any rule, so an uncontrolled system is
		/// this rule's own.
		/// </remarks>
		protected override bool TryReadPosition(NetworkSystem networkSystem, out System.Numerics.Vector3 position)
		{
			NetworkSystemObject networkObject;
			if (networkSystem.ControllerConnection != null)
			{
				if (!NetworkSystemObject.TryGetLinkedObject(networkSystem, out networkObject))
				{
					position = default;
					return false;
				}
			}
			else
			{
				if (ownObject == null && !NetworkSystemObject.TryGetLinkedObject(networkSystem, out ownObject))
				{
					position = default;
					return false;
				}
				networkObject = ownObject;
				if (!Rule.PrepareBroadphase(networkSystem, networkObject))
				{
					position = default;
					return false;
				}
			}
			return InterestBroadphase.TryReadPosition(networkSystem, networkObject, out position);
		}
	}
}
