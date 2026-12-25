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

		/// <summary>The blocks one CoreManager's scene copies are measured in.</summary>
		private sealed class SceneBlocks
		{
			/// <summary>The block of each copy, by its network handle, numbered as they are first met.</summary>
			public readonly Dictionary<uint, int> ByScene = new Dictionary<uint, int>(KeyComparers.UInt);
			/// <summary>The copy last asked about, and its offset.</summary>
			public uint LastScene = NetworkSystem.UnsetSceneHandle;
			public Vector3 LastOffset;
		}

		/// <summary>The blocks of each lane (<see cref="NetworkLanes"/>), which numbers its scene copies by itself and is asked on its own thread.</summary>
		private static readonly SceneBlocks[] blocksByLane = new SceneBlocks[NetworkLanes.MaximumLanes];

		/// <summary>How often a pair is looked at again. A load test compares the paces within one run.</summary>
		public enum LookPace
		{
			/// <summary>Every <see cref="EvaluationIntervalTicks"/> ticks.</summary>
			Regular,
			/// <summary>
			/// Once a ranking pass, <see cref="ObserverStreamingPolicy.PassIntervalTicks"/>. The usual pace: the visibility
			/// ranking behind the budget has nothing new to say in between, so a quicker look mostly repeats its answers, and
			/// looking is the largest single cost of a full scene server.
			/// </summary>
			WithRanking,
			/// <summary>Every <see cref="SlowEvaluationIntervalTicks"/> ticks, to see what the looking itself costs.</summary>
			Slow,
		}

		/// <summary>Ticks between two looks at the same pair at <see cref="LookPace.Slow"/>.</summary>
		public const uint SlowEvaluationIntervalTicks = 60;

		private static readonly List<InterestManager> installedOn = new List<InterestManager>();
		private static LookPace pace = LookPace.WithRanking;

		/// <summary>The pace the scene server looks at pairs at.</summary>
		public static LookPace Pace
		{
			get => pace;
			set
			{
				pace = value;
				foreach (InterestManager interestManager in installedOn)
				{
					interestManager.EvaluationIntervalTicks =
						value == LookPace.Slow ? SlowEvaluationIntervalTicks :
						value == LookPace.WithRanking ? ObserverStreamingPolicy.PassIntervalTicks :
						EvaluationIntervalTicks;
				}
			}
		}

		/// <summary>Whether rules built now are wrapped: a scene server whose engine narrows by distance.</summary>
		public static bool IsInstalled { get; private set; }

		/// <summary>Starts a new play session with nothing installed.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState()
		{
			IsInstalled = false;
			installedOn.Clear();
			pace = LookPace.WithRanking;
			for (int i = 0; i < blocksByLane.Length; i++)
			{
				blocksByLane[i] = new SceneBlocks();
			}
			unfiled.Clear();
			NetworkLanes.BeforeWriting -= PrepareLanes;
			NetworkLanes.LaneWriting = null;
		}

		/// <summary>Rules the lanes met before the registry had their object, for the main thread to file.</summary>
		private static readonly List<ClassifiedDistanceInterestCondition> unfiled = new List<ClassifiedDistanceInterestCondition>();

		/// <summary>Leaves a rule's object to be filed before the next pass. From any lane.</summary>
		internal static void FileLater(ClassifiedDistanceInterestCondition rule)
		{
			lock (unfiled)
			{
				unfiled.Add(rule);
			}
		}

		/// <summary>
		/// Reads what the lanes' interest rules need of Unity and of the whole server, before they are all asked at once: the
		/// objects met for the first time in the last pass, then the connections the lanes cannot read by themselves.
		/// </summary>
		private static void PrepareLanes()
		{
			for (int i = 0; i < unfiled.Count; i++)
			{
				unfiled[i].FileNow();
			}
			unfiled.Clear();
			InterestViewers.Prepare();
		}

		/// <summary>
		/// Chooses the broadphase on a scene server. Call before anything with a distance rule spawns: the engine refuses the
		/// choice afterwards.
		/// </summary>
		/// <param name="networkManager">The scene server.</param>
		/// <returns>True when the engine narrows by distance and rules built from now on are wrapped.</returns>
		public static bool Install(CoreManager networkManager)
		{
			installedOn.Clear();
			IsInstalled = false;
			foreach (CoreManager coreManager in NetworkLanes.Managers(networkManager))
			{
				InterestManager interestManager = coreManager.InterestManager;
				if (interestManager == null)
				{
					return false;
				}
				installedOn.Add(interestManager);
				interestManager.SetInterestTechnique(InterestTechnique.SpatialBroadphase, InterestAxes.Xyz);
				IsInstalled = interestManager.Technique == InterestTechnique.SpatialBroadphase;
				if (IsInstalled)
				{
					interestManager.SetPositionReader(CopyPositionReader.Instance);
				}
			}
			Pace = pace;
			NetworkLanes.BeforeWriting -= PrepareLanes;
			if (NetworkLanes.IsSplit)
			{
				NetworkLanes.BeforeWriting += PrepareLanes;
				NetworkLanes.LaneWriting = InterestViewers.ReadLane;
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
		/// <param name="standsAt">Where its object stands.</param>
		/// <param name="position">The position to measure, when there is one.</param>
		/// <returns>
		/// False for a system in no scene copy, which the engine then asks about for every connection rather than skip.
		/// </returns>
		public static bool TryMeasure(NetworkSystem networkSystem, Vector3 standsAt, out System.Numerics.Vector3 position)
		{
			uint scene = networkSystem.SceneHandle;
			if (scene == NetworkSystem.UnsetSceneHandle)
			{
				position = default;
				return false;
			}
			SceneBlocks blocks = blocksByLane[NetworkLanes.Current] ??= new SceneBlocks();
			if (scene != blocks.LastScene)
			{
				blocks.LastOffset = CopyOffset(BlockOf(blocks.ByScene, scene));
				blocks.LastScene = scene;
			}
			Vector3 world = standsAt + blocks.LastOffset;
			position = new System.Numerics.Vector3(world.x, world.y, world.z);
			return true;
		}

		/// <summary>The block a scene copy is measured in.</summary>
		private static int BlockOf(Dictionary<uint, int> blockByScene, uint scene)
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
				if (!TryStandsAt(networkSystem, out Vector3 standsAt))
				{
					position = default;
					return false;
				}
				return TryMeasure(networkSystem, standsAt, out position);
			}
		}

		/// <summary>Where any system's object stands.</summary>
		/// <remarks>
		/// While the lanes are at it at once: a character by its connection's record, anything else by its place in the registry,
		/// and nothing for an object in neither.
		/// </remarks>
		internal static bool TryStandsAt(NetworkSystem networkSystem, out Vector3 standsAt)
		{
			standsAt = default;
			if (NetworkLanes.InParallelStep && networkSystem.ControllerConnection is Connection controller)
			{
				ref InterestViewers.Viewer viewer = ref InterestViewers.Prepared(controller);
				standsAt = viewer.Position;
				return viewer.Found;
			}
			if (!NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject))
			{
				return false;
			}
			if (!NetworkLanes.InParallelStep)
			{
				standsAt = networkObject.transform.position;
				return true;
			}
			if (!(ObserverStreamingRegistry.Get(networkObject) is ObserverStreamingEntry entry))
			{
				return false;
			}
			standsAt = entry.PositionNow;
			return true;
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
		/// <param name="standsAt">Where the object stands.</param>
		/// <returns>False when some connection must be asked about at any distance, so none is skipped this pass.</returns>
		bool PrepareBroadphase(NetworkSystem networkSystem, NetworkSystemObject networkObject, out Vector3 standsAt);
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
			Vector3 standsAt;
			if (networkSystem.ControllerConnection != null
				? !InterestBroadphase.TryStandsAt(networkSystem, out standsAt)
				: !TryPrepareOwn(networkSystem, out standsAt))
			{
				position = default;
				return false;
			}
			return InterestBroadphase.TryMeasure(networkSystem, standsAt, out position);
		}

		private bool TryPrepareOwn(NetworkSystem networkSystem, out Vector3 standsAt)
		{
			if (ownObject == null && !NetworkSystemObject.TryGetLinkedObject(networkSystem, out ownObject))
			{
				standsAt = default;
				return false;
			}
			return Rule.PrepareBroadphase(networkSystem, ownObject, out standsAt);
		}
	}
}
