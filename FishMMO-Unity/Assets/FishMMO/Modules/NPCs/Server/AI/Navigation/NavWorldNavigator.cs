using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.AI;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="INpcNavigator"/> over a slot in <see cref="NpcMovementSystem"/>: the same answers Unity's NavMeshAgent gave
	/// the brain, from data the system steps in batches on the network tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The agent component is only read.</b> The NavMeshAgent the brain requires is where an NPC's agent settings come
	/// from (radius, height, speed, angular speed, acceleration, stopping distance, agent type, areas); they are copied once
	/// and the component is switched off, so Unity's crowd never simulates it.
	/// </para>
	/// <para>
	/// <b>Settings outlive the slot.</b> The navigator lives as long as the pooled NPC; its slot is held only between the
	/// brain's preparation for a spawn and its retirement (<see cref="Acquire"/>, <see cref="Release"/>). Settings written
	/// without a slot are kept here and carried into the next one; anything that needs a slot (a path, a warp) is refused
	/// without one, as an agent off the NavMesh refuses it.
	/// </para>
	/// <para>
	/// <b>Semantics kept.</b> <see cref="PathPending"/> holds from the request until the sliced search ends, and the old path
	/// is followed meanwhile; <see cref="HasPath"/> stays true at the goal until the path is reset; <see cref="RemainingDistance"/>
	/// is the length along the corners, or infinity while they stop short of the goal; <see cref="Velocity"/> is the walk the
	/// last tick stepped; writing <see cref="NextPosition"/> re-seats the agent along the NavMesh; <see cref="Warp"/> places it
	/// and drops its path; parking (<see cref="Enabled"/> off) takes it out of the tick and re-seats it at the body on waking.
	/// </para>
	/// </remarks>
	public sealed class NavWorldNavigator : INpcNavigator
	{
		private readonly NpcMovementSystem system;
		private readonly Transform body;
		private readonly GameObject bodyObject;
		private readonly float[] areaCosts = new float[NpcMovementSystem.AreaCount];
		private NpcAgentConfig config;
		private int avoidancePriority;
		private NpcAgentHandle handle;

		/// <param name="system">The scene server's movement system.</param>
		/// <param name="agent">The NPC's agent component, for its settings; switched off here. Null takes Unity's defaults.</param>
		/// <param name="body">The transform the system moves.</param>
		public NavWorldNavigator(NpcMovementSystem system, NavMeshAgent agent, Transform body)
		{
			this.system = system;
			this.body = body;
			bodyObject = body != null ? body.gameObject : null;
			config = new NpcAgentConfig
			{
				Speed = 3.5f,
				AngularSpeed = 120f,
				Acceleration = 8f,
				StoppingDistance = 0f,
				Radius = 0.5f,
				Height = 2f,
				AgentTypeId = 0,
				AreaMask = NavMesh.AllAreas,
				Enabled = true,
			};
			avoidancePriority = 50;
			if (agent != null)
			{
				config.Speed = agent.speed;
				config.AngularSpeed = agent.angularSpeed;
				config.Acceleration = agent.acceleration;
				config.StoppingDistance = agent.stoppingDistance;
				config.Radius = agent.radius;
				config.Height = agent.height;
				config.AgentTypeId = agent.agentTypeID;
				config.AreaMask = agent.areaMask;
				avoidancePriority = agent.avoidancePriority;
				// Kept on the object (the brain requires it) but never in the crowd: the system moves this NPC.
				agent.enabled = false;
			}
			for (int i = 0; i < areaCosts.Length; i++)
			{
				areaCosts[i] = NavMesh.GetAreaCost(i);
			}
		}

		/// <summary>The movement system this navigator's slots come from.</summary>
		public NpcMovementSystem System => system;

		/// <summary>The live slot's place in the system's arrays and its state, for tests; -1 and empty without one.</summary>
		internal int Dense => TryIndex(out int d) ? d : -1;

		/// <inheritdoc cref="Dense"/>
		internal NpcAgentState State => TryIndex(out int d) ? system.GetState(d) : default;

		/// <summary>True while the navigator holds a live slot.</summary>
		public bool HasSlot => system != null && system.TryGetIndex(handle, out _);

		/// <summary>
		/// Takes a slot for this spawn (keeping the one it holds), carrying the settings into it. The body is placed on the
		/// mesh by the warp that follows.
		/// </summary>
		/// <param name="physics">The scene whose ground the body stands on.</param>
		/// <returns>False when the system is full or gone.</returns>
		public bool Acquire(PhysicsScene physics)
		{
			if (system == null || system.IsDisposed || body == null)
			{
				return false;
			}
			if (system.TryGetIndex(handle, out int d))
			{
				NpcAgentState s = system.GetState(d);
				s.Physics = physics.IsValid() ? physics : Physics.defaultPhysicsScene;
				s.Set(NpcAgentFlags.GroundProbe, physics.IsValid());
				system.SetState(d, s);
				return true;
			}
			handle = system.Acquire(body, physics, config, areaCosts);
			return handle.IsValid;
		}

		/// <summary>Gives the slot back (the NPC left the world). Settings are kept for the next one.</summary>
		public void Release()
		{
			if (system != null && TryIndex(out int d))
			{
				// The live flags are what the next slot starts from.
				NpcAgentState s = system.GetState(d);
				config.Stopped = s.Has(NpcAgentFlags.Stopped);
			}
			system?.Release(handle);
			handle = default;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private bool TryIndex(out int d)
		{
			d = -1;
			return system != null && system.TryGetIndex(handle, out d);
		}

		// --- Inputs from the brain's body step --------------------------------------------------------

		/// <summary>
		/// Hands this tick's inputs to the movement system in place of moving the body: it is stepped, grounded and written
		/// after the tier walk.
		/// </summary>
		/// <param name="bodyPosition">Where the body stands now.</param>
		/// <param name="extraVelocity">Separation and knockback push: moves the body, never turns it.</param>
		/// <param name="holdOwn">Rooted, stunned or knocked back: the walk is set aside this tick.</param>
		/// <param name="mayTurn">The heading follows the walk (no look target owns it).</param>
		/// <param name="minBodyY">A surface swimmer's floor, or negative infinity.</param>
		public void Submit(Vector3 bodyPosition, Vector3 extraVelocity, bool holdOwn, bool mayTurn, float minBodyY, bool passesDoors = false)
		{
			if (TryIndex(out int d))
			{
				system.Submit(d, handle, bodyPosition, extraVelocity, holdOwn, mayTurn, minBodyY, passesDoors);
			}
		}

		/// <summary>Squared speed the body moved at on the last tick, (m/s)²: what the stuck detector reads.</summary>
		public float MeasuredTickSpeedSqr => TryIndex(out int d) ? system.MeasuredSpeedSqr(d) : 0f;

		// --- INpcNavigator ---------------------------------------------------------------------------

		public bool Exists
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get => body != null && system != null && !system.IsDisposed;
		}

		public bool Enabled
		{
			get => config.Enabled;
			set
			{
				if (config.Enabled == value)
				{
					return;
				}
				config.Enabled = value;
				if (!TryIndex(out int d))
				{
					return;
				}
				NpcAgentState s = system.GetState(d);
				s.Set(NpcAgentFlags.Enabled, value);
				system.SetState(d, s);
				if (value && body != null)
				{
					// As enabling an agent does: seated afresh where the body stands, with no path.
					system.Warp(d, body.position);
				}
			}
		}

		public bool IsActiveAndEnabled => config.Enabled && HasSlot && bodyObject != null && bodyObject.activeInHierarchy;

		public bool IsOnNavMesh => TryIndex(out int d) && system.GetState(d).Has(NpcAgentFlags.OnMesh);

		public bool IsUsable
		{
			get
			{
				if (!config.Enabled || !TryIndex(out int d) || !system.GetState(d).Has(NpcAgentFlags.OnMesh))
				{
					return false;
				}
				return bodyObject != null && bodyObject.activeInHierarchy;
			}
		}

		public float Speed
		{
			get => config.Speed;
			set
			{
				config.Speed = value;
				if (TryIndex(out int d))
				{
					NpcAgentState s = system.GetState(d);
					s.Speed = value;
					system.SetState(d, s);
				}
			}
		}

		public float AngularSpeed => config.AngularSpeed;

		public float Radius
		{
			get => config.Radius;
			set
			{
				config.Radius = value;
				if (TryIndex(out int d))
				{
					NpcAgentState s = system.GetState(d);
					s.Radius = value;
					system.SetState(d, s);
				}
			}
		}

		public float Height
		{
			get => config.Height;
			set
			{
				config.Height = value;
				if (TryIndex(out int d))
				{
					NpcAgentState s = system.GetState(d);
					s.Height = value;
					system.SetState(d, s);
				}
			}
		}

		public float StoppingDistance => config.StoppingDistance;

		public bool IsStopped
		{
			get => TryIndex(out int d) ? system.GetState(d).Has(NpcAgentFlags.Stopped) : config.Stopped;
			set
			{
				config.Stopped = value;
				if (TryIndex(out int d))
				{
					NpcAgentState s = system.GetState(d);
					s.Set(NpcAgentFlags.Stopped, value);
					system.SetState(d, s);
				}
			}
		}

		public int AreaMask
		{
			get => config.AreaMask;
			set
			{
				config.AreaMask = value;
				if (TryIndex(out int d))
				{
					NpcAgentState s = system.GetState(d);
					s.AreaMask = value;
					system.SetState(d, s);
				}
			}
		}

		public void SetAreaCost(int area, float cost)
		{
			if ((uint)area >= (uint)areaCosts.Length)
			{
				return;
			}
			areaCosts[area] = cost;
			if (TryIndex(out int d))
			{
				system.SetAreaCost(d, area, cost);
			}
		}

		/// <summary>Kept for the seam: there is no crowd, so nothing reads it (AISeparation and AICombatSlots space NPCs).</summary>
		public int AvoidancePriority
		{
			get => avoidancePriority;
			set => avoidancePriority = value;
		}

		/// <summary>Nothing to set: the system already steps on the tick, writes the body itself and leaves links to the brain.</summary>
		public void ConfigureForTickStepping() { }

		public bool SetDestination(Vector3 destination)
		{
			if (!IsUsable || !TryIndex(out int d))
			{
				return false;
			}
			system.RequestPath(handle, d, destination);
			return true;
		}

		public void ResetPath()
		{
			if (TryIndex(out int d))
			{
				system.ResetPath(d);
			}
		}

		public bool Warp(Vector3 position)
		{
			if (!config.Enabled || !TryIndex(out int d))
			{
				return false;
			}
			return system.Warp(d, position);
		}

		public bool PathPending => TryIndex(out int d) && system.GetState(d).Has(NpcAgentFlags.PathPending);

		public bool HasPath => TryIndex(out int d) && system.GetState(d).Has(NpcAgentFlags.HasPath);

		public NavMeshPathStatus PathStatus => TryIndex(out int d) ? (NavMeshPathStatus)system.GetState(d).PathStatus : NavMeshPathStatus.PathInvalid;

		public bool HeldByDoor => TryIndex(out int d) && system.GetState(d).Has(NpcAgentFlags.HeldByDoor);

		public float RemainingDistance => TryIndex(out int d) ? system.RemainingDistance(d) : 0f;

		public Vector3 Velocity => TryIndex(out int d) ? (Vector3)system.GetState(d).Velocity : Vector3.zero;

		public Vector3 DesiredVelocity => TryIndex(out int d) ? (Vector3)system.GetState(d).DesiredVelocity : Vector3.zero;

		public Vector3 NextPosition
		{
			get
			{
				if (TryIndex(out int d))
				{
					NpcAgentState s = system.GetState(d);
					if (s.Has(NpcAgentFlags.OnMesh))
					{
						return s.Location.position;
					}
				}
				return body != null ? body.position : Vector3.zero;
			}
			set
			{
				if (TryIndex(out int d))
				{
					system.MoveTo(d, value);
				}
			}
		}

		public bool IsOnOffMeshLink => TryIndex(out int d) && system.GetState(d).Has(NpcAgentFlags.OnLink);

		public void GetCurrentOffMeshLink(out Vector3 start, out Vector3 end)
		{
			if (TryIndex(out int d))
			{
				NpcAgentState s = system.GetState(d);
				start = s.LinkStart;
				end = s.LinkEnd;
				return;
			}
			start = Vector3.zero;
			end = Vector3.zero;
		}

		public void CompleteOffMeshLink()
		{
			if (TryIndex(out int d))
			{
				system.CompleteLink(d);
			}
		}
	}
}
