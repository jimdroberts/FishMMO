using FishMMO.Shared;
using Unity.AI.Navigation.LowLevel;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Steering for every agent stepped this tick, in parallel: keeps the corridor in step with the polygon the body stands
	/// on, pulls the next corners from its portals, accelerates toward the next one (braking for the goal), steps onto a link
	/// it has reached, and writes the point the NavMesh move should aim at.
	/// </summary>
	/// <remarks>
	/// Reads and writes only its own agent's state, corners and output (one agent per index), so the parallel writes to
	/// arrays indexed by agent are disjoint.
	/// </remarks>
	[BurstCompile]
	internal struct NpcSteerJob : IJobParallelFor
	{
		public float TickDelta;
		public int Tick;
		public int MaxCorridor;
		public int ReplanAheadNodes;

		[ReadOnly] public NativeArray<int> Active;
		[ReadOnly] public NativeArray<NpcAgentInput> Inputs;
		[ReadOnly] public NativeArray<NavNode> Corridor;
		[ReadOnly] public NativeArray<float3> PortalLeft;
		[ReadOnly] public NativeArray<float3> PortalRight;
		[ReadOnly] public NativeArray<byte> NodeIsLink;

		[NativeDisableParallelForRestriction] public NativeArray<NpcAgentState> States;
		[NativeDisableParallelForRestriction] public NativeArray<float3> Corners;
		[NativeDisableParallelForRestriction] public NativeArray<NpcAgentOutput> Outputs;

		/// <summary>Per stepped agent: the point to move toward.</summary>
		public NativeArray<float3> StepTargets;
		/// <summary>Per stepped agent: 1 when the body moves this tick.</summary>
		public NativeArray<byte> Moving;
		/// <summary>Per stepped agent: 1 when its corridor needs a fresh search.</summary>
		public NativeArray<byte> Replan;

		public void Execute(int k)
		{
			int d = Active[k];
			NpcAgentState s = States[d];
			NpcAgentInput input = Inputs[d];
			float3 position = s.Location.position;
			int nodeBase = d * MaxCorridor;
			int cornerBase = d * NpcSteering.MaxCorners;
			bool pending = s.Has(NpcAgentFlags.PathPending);
			bool onLink = s.Has(NpcAgentFlags.OnLink);
			bool stopped = s.Has(NpcAgentFlags.Stopped);
			bool hasPath = s.Has(NpcAgentFlags.HasPath);
			byte replan = 0;

			bool reachedEnd = false;
			float remaining = float.PositiveInfinity;
			if (!onLink)
			{
				if (hasPath && s.CorridorCount > 0)
				{
					// Forward along the corridor to the polygon the body stands on.
					int at = NpcSteering.FindNode(Corridor, nodeBase, s.CorridorHead, s.CorridorCount, s.Location.node);
					if (at >= 0)
					{
						s.CorridorHead = at;
					}
					else if (!pending)
					{
						// Pushed off its corridor (a shove, separation, a changed mesh): steer on and find a new one.
						replan = 1;
					}
					if (s.Has(NpcAgentFlags.Truncated) && !pending && s.CorridorCount - s.CorridorHead <= ReplanAheadNodes)
					{
						// A long way's corridor was cut short: search on from here before the body runs out of it.
						replan = 1;
					}
					if (s.Has(NpcAgentFlags.GoalMoved) && !pending &&
						(Tick >= s.KeepRouteUntilTick || s.CorridorCount - s.CorridorHead <= ReplanAheadNodes))
					{
						// The goal moved while the long route to it was kept: now its new place is searched for.
						replan = 1;
					}
				}
				// The link's ends stay as they were while it is walked; otherwise the corners are pulled afresh.
				NpcSteering.PullCorners(ref s, d, MaxCorridor, PortalLeft, PortalRight, NodeIsLink, Corners, out reachedEnd, out remaining);
			}
			bool endAtLink = s.Has(NpcAgentFlags.CornersEndAtLink);

			// Brake only for a goal: not for a link (it is walked from its start) nor a truncated corridor (it goes on).
			bool brake = reachedEnd && !endAtLink && !s.Has(NpcAgentFlags.Truncated);
			float3 desired = float3.zero;
			if (hasPath && !onLink && !stopped && s.CornerCount > 0)
			{
				desired = NpcSteering.DesiredVelocity(position, Corners[cornerBase], remaining, brake, s.Speed, s.Acceleration, s.StoppingDistance);
			}
			s.DesiredVelocity = desired;
			s.Velocity = NpcSteering.Accelerate(s.Velocity, desired, s.Acceleration, TickDelta);
			if (onLink || (hasPath && brake && NpcSteering.HasArrived(remaining, s.StoppingDistance)))
			{
				// There: it stands rather than drifting on what is left of its speed.
				s.Velocity = float3.zero;
			}

			bool hold = (input.Control & NpcAgentInput.HoldOwn) != 0;
			float3 own = hold || onLink ? float3.zero : s.Velocity;
			float3 ownStep = own * TickDelta;
			ownStep.y = 0f;
			if (brake && s.CornerCount == 1)
			{
				ownStep = NpcSteering.ClampStep(ownStep, remaining - math.max(0f, s.StoppingDistance));
			}

			bool enterLink = false;
			if (endAtLink && s.CornerCount == 1 && !hold && !stopped && !onLink)
			{
				float toLink = NpcSteering.GroundDistance(position, s.LinkStart);
				if (NpcSteering.ReachesLink(toLink, math.length(new float2(ownStep.x, ownStep.z))))
				{
					enterLink = true;
				}
			}

			float3 target;
			bool moving;
			if (enterLink)
			{
				// Exactly onto the link's start, where the brain's walk of it begins.
				target = s.LinkStart;
				moving = true;
				s.Set(NpcAgentFlags.OnLink, true);
				s.Velocity = float3.zero;
				s.DesiredVelocity = float3.zero;
				own = float3.zero;
			}
			else if (onLink)
			{
				target = position;
				moving = false;
			}
			else
			{
				float3 step = ownStep + input.ExtraVelocity * TickDelta;
				step.y = 0f;
				moving = NpcSteering.NeedsMove(step, position, input.BodyPosition);
				// From the body, as the agent path did: anything that moved the transform is honoured, then put back on the mesh.
				target = new float3(input.BodyPosition.x + step.x, position.y, input.BodyPosition.z + step.z);
			}

			bool turn = (input.Control & NpcAgentInput.MayTurn) != 0 && !hold;
			Outputs[d] = new NpcAgentOutput
			{
				Tick = Tick,
				Write = turn ? NpcAgentOutput.WriteRotation : (byte)0,
				Position = input.BodyPosition,
				HeadingVelocity = own,
				MeasuredSpeedSqr = 0f,
			};
			StepTargets[k] = target;
			Moving[k] = moving ? (byte)1 : (byte)0;
			Replan[k] = replan;
			States[d] = s;
		}
	}

	/// <summary>
	/// Packs the agents that move this tick into the NavMesh move's batch, and those whose corridor needs a new search into
	/// the replan list. One pass in order, so the batch is the same from run to run.
	/// </summary>
	[BurstCompile]
	internal struct NpcCompactMovesJob : IJob
	{
		public int ActiveCount;
		[ReadOnly] public NativeArray<int> Active;
		[ReadOnly] public NativeArray<byte> Moving;
		[ReadOnly] public NativeArray<byte> Replan;
		[ReadOnly] public NativeArray<float3> StepTargets;
		[ReadOnly] public NativeArray<NpcAgentState> States;

		public NativeArray<int> MoveAgents;
		public NativeArray<NavLocation> MoveLocations;
		public NativeArray<Vector3> MoveTargets;
		public NativeArray<int> MoveMasks;
		public NativeArray<int> ReplanAgents;
		/// <summary>[0] moves, [1] replans.</summary>
		public NativeArray<int> Counts;

		public void Execute()
		{
			int moves = 0;
			int replans = 0;
			for (int k = 0; k < ActiveCount; k++)
			{
				int d = Active[k];
				if (Moving[k] != 0)
				{
					NpcAgentState s = States[d];
					MoveAgents[moves] = d;
					MoveLocations[moves] = s.Location;
					MoveTargets[moves] = StepTargets[k];
					MoveMasks[moves] = s.AreaMask;
					moves++;
				}
				if (Replan[k] != 0)
				{
					ReplanAgents[replans++] = d;
				}
			}
			Counts[0] = moves;
			Counts[1] = replans;
		}
	}

	/// <summary>Stops each step at the shut doors of the body's own scene copy (<see cref="ShutDoors"/>), before the NavMesh takes it.</summary>
	[BurstCompile]
	internal struct NpcDoorJob : IJobParallelFor
	{
		/// <summary>Every shut leaf, those of one scene copy side by side, and where each copy's begin and how many they are.</summary>
		[ReadOnly] public NativeArray<DoorLeaf> Leaves;
		[ReadOnly] public NativeArray<int2> Scenes;
		public int SceneCount;
		[ReadOnly] public NativeArray<int> MoveAgents;
		[ReadOnly] public NativeArray<NavLocation> MoveLocations;
		[ReadOnly] public NativeArray<NpcAgentInput> Inputs;
		public NativeArray<Vector3> MoveTargets;
		[NativeDisableParallelForRestriction] public NativeArray<NpcAgentState> States;

		public void Execute(int j)
		{
			int d = MoveAgents[j];
			NpcAgentState s = States[d];
			bool held = false;
			if ((Inputs[d].Control & NpcAgentInput.PassesDoors) == 0)
			{
				float3 from = MoveLocations[j].position, to = MoveTargets[j];
				for (int c = 0; c < SceneCount; c++)
				{
					int2 range = Scenes[c];
					if (!Leaves[range.x].Scene.Equals(s.Physics))
					{
						continue;
					}
					for (int i = range.x; i < range.x + range.y; i++)
					{
						held |= Leaves[i].Holds(from, ref to, s.Radius, s.Height);
					}
					break;
				}
				if (held)
				{
					MoveTargets[j] = to;
				}
			}
			if (held != s.Has(NpcAgentFlags.HeldByDoor))
			{
				s.Set(NpcAgentFlags.HeldByDoor, held);
				States[d] = s;
			}
		}
	}

	/// <summary>
	/// Takes each moved agent's new NavMesh location and casts its ground probe: from <see cref="NpcGround.ProbeAbove"/>
	/// over the NavMesh point down past <see cref="NpcGround.ProbeBelow"/> under it, the rule <see cref="NpcGround"/> uses.
	/// </summary>
	[BurstCompile]
	internal struct NpcGroundRayJob : IJobParallelFor
	{
		public int GroundMask;
		[ReadOnly] public NativeArray<int> MoveAgents;
		[ReadOnly] public NativeArray<NavLocation> MoveLocations;
		[NativeDisableParallelForRestriction] public NativeArray<NpcAgentState> States;
		public NativeArray<RaycastCommand> Commands;

		public void Execute(int j)
		{
			int d = MoveAgents[j];
			NpcAgentState s = States[d];
			NavLocation moved = MoveLocations[j];
			// A move the NavMesh refused leaves the agent where it was.
			if (!moved.node.IsNull())
			{
				s.Location = moved;
				States[d] = s;
			}
			Vector3 point = s.Location.position;
			Vector3 origin = new Vector3(point.x, point.y + NpcGround.ProbeAbove, point.z);
			Commands[j] = new RaycastCommand(s.Physics, origin, Vector3.down,
				new QueryParameters(GroundMask, false, QueryTriggerInteraction.Ignore, false),
				NpcGround.ProbeAbove + NpcGround.ProbeBelow);
		}
	}

	/// <summary>
	/// Puts each moved body on the ground its probe found (or the NavMesh height with none in reach), lifts a surface
	/// swimmer to its floor, and measures the speed the body really moved at.
	/// </summary>
	[BurstCompile]
	internal struct NpcSettleJob : IJobParallelFor
	{
		public float TickDelta;
		[ReadOnly] public NativeArray<int> MoveAgents;
		[ReadOnly] public NativeArray<RaycastHit> Hits;
		[ReadOnly] public NativeArray<NpcAgentState> States;
		[ReadOnly] public NativeArray<NpcAgentInput> Inputs;
		[NativeDisableParallelForRestriction] public NativeArray<NpcAgentOutput> Outputs;

		public void Execute(int j)
		{
			int d = MoveAgents[j];
			NpcAgentState s = States[d];
			NpcAgentInput input = Inputs[d];
			float3 at = s.Location.position;
			RaycastHit hit = Hits[j];
			/* A batch result with no hit is all zeros, and a real hit always has a unit normal: the normal tells them apart
			 * without reading the collider, which a job cannot. */
			Vector3 normal = hit.normal;
			if (s.Has(NpcAgentFlags.GroundProbe) && (normal.x != 0f || normal.y != 0f || normal.z != 0f))
			{
				at.y = hit.point.y;
			}
			if (input.MinBodyY > at.y)
			{
				at.y = input.MinBodyY;
			}

			NpcAgentOutput output = Outputs[d];
			output.Write |= NpcAgentOutput.WritePosition;
			output.Position = at;
			output.MeasuredSpeedSqr = TickDelta > 0f ? math.lengthsq(at - input.BodyPosition) / (TickDelta * TickDelta) : 0f;
			Outputs[d] = output;
		}
	}

	/// <summary>
	/// Writes every body stepped this tick: its position where it moved, and its heading turned toward its walk at its
	/// angular speed where the walk owns the facing. The transform array is kept in the same order as the agents.
	/// </summary>
	[BurstCompile]
	internal struct NpcWriteBodiesJob : IJobParallelForTransform
	{
		public int Tick;
		public float TickDelta;
		[ReadOnly] public NativeArray<NpcAgentOutput> Outputs;
		[ReadOnly] public NativeArray<NpcAgentState> States;

		public void Execute(int index, TransformAccess body)
		{
			NpcAgentOutput output = Outputs[index];
			if (output.Tick != Tick || output.Write == 0)
			{
				return;
			}
			if ((output.Write & NpcAgentOutput.WritePosition) != 0)
			{
				body.position = output.Position;
			}
			if ((output.Write & NpcAgentOutput.WriteRotation) != 0 &&
				NpcSteering.ResolveHeading(body.rotation, output.HeadingVelocity, States[index].AngularSpeed, TickDelta, out quaternion heading))
			{
				body.rotation = heading;
			}
		}
	}
}
