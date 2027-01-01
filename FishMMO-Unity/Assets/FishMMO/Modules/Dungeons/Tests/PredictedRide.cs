using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Collision;
using FishMMO.Shared;
using FishMMO.Shared.Weather;
using KinematicCharacterController;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using Nucleus.Testing;
using Nucleus.Transports;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>What a player holds down on one tick: a way to go in the world, and the jump and sprint keys.</summary>
	internal struct RideInput
	{
		public Vector3 Way;
		public bool Jump, Sprint;

		public static RideInput Stand => default;
		public static RideInput Go(Vector3 way) => new RideInput { Way = way };
	}

	/// <summary>
	/// A player and a server a network apart, each with its own copy of a place and what moves in it: the player predicts and
	/// replays, the server runs what reaches it, with the game's own movement, members and tick mapping. Counts what was
	/// corrected and how deep the body was ever in something solid.
	/// </summary>
	internal sealed class PredictedRide : IDisposable
	{
		public const float Radius = 0.3f, Height = 1.6f;
		private const uint Rate = 20u;
		private const double Delta = 1.0 / Rate;

		private readonly BridgeNetwork network;
		private readonly NetworkSystem system;
		private readonly Peer server, client;
		private readonly NetworkSystemWatch watch;
		private readonly CoreManager clientManager;
		private readonly MotorKernelMode modeBefore;
		private readonly IMotorKernelRunner runnerBefore;
		private readonly MotorKernelRunner runner;

		/// <summary>What the player does on a tick, from what they see of themselves and the server tick their world stands at.</summary>
		public Func<Peer, uint, RideInput> Play = (_, __) => RideInput.Stand;

		public Peer Server => server;
		public Peer Client => client;
		public int Reconciles => client.Reconciles;
		public Connection AtServer { get; }

		/// <param name="stand">Puts the place into a scene: called once for each of the two copies.</param>
		/// <param name="roundTrip">Milliseconds there and back.</param>
		/// <param name="jitter">Milliseconds a packet may come later than that.</param>
		/// <param name="loss">Share of the packets that never come.</param>
		/// <param name="compiled">The server steps the body with its compiled motor.</param>
		public PredictedRide(Action<Scene> stand, Vector3 start, int roundTrip, int jitter = 0, float loss = 0f, int seed = 7, bool compiled = false, Action<Scene> atServer = null)
		{
			atServer ??= stand;
			modeBefore = MotorKernelBatch.Mode;
			runnerBefore = MotorKernelBatch.Runner;
			if (compiled)
			{
				runner = new MotorKernelRunner();
				MotorKernelBatch.Runner = runner;
				MotorKernelBatch.Mode = MotorKernelMode.On;
			}
			server = new Peer(atServer, start, true) { Compiled = runner };
			client = new Peer(stand, start, false);
			network = new BridgeNetwork(seed);
			Complete(() => network.StartServerAsync(core => Prepare(core, true), Rate));
			clientManager = Complete(() => network.AddClientAsync(core => Prepare(core, false), Rate)).Result;
			var conditions = new NetworkConditions { LatencyMilliseconds = (uint)roundTrip / 2u, JitterMilliseconds = (uint)jitter, PacketLossChance = loss, Seed = seed };
			network.SetNetworkConditions(clientManager, NetworkRole.Client, conditions);
			network.SetNetworkConditions(clientManager, NetworkRole.Server, conditions);
			AtServer = network.GetRemoteClientConnection(clientManager);
			network.AdvanceTicks(40u);
			client.Play = (peer, tick) => Play(peer, tick);
			watch = NetworkSystemPool.Watch<NetworkSystem, CharacterReplicateDataComponent, CharacterReconcileDataComponent, KinematicCharacterMotorStateComponent, CharacterMotorPoseComponent>(clientManager,
				acquired => client.Take(acquired), _ => { });
			Assert.IsTrue(NetworkSystemPool.TryRent<NetworkSystem, CharacterReplicateDataComponent, CharacterReconcileDataComponent, KinematicCharacterMotorStateComponent, CharacterMotorPoseComponent>(network.Server, out system, canStartSystem: false));
			server.Take(system);
			Assert.IsTrue(network.Server.SystemManager.EnsureStartSystem(system));
			Assert.IsTrue(system.TrySetController(AtServer));
			network.RunUntil(() => client.Steps > 0, 20000.0);
			network.AdvanceTicks((uint)(60 + roundTrip / 25));
			Forget();
		}

		private void Prepare(CoreManager core, bool asServer)
		{
			NetworkSendSchedule.EnableDefaultGrouping(core, asServer);
			if (asServer)
			{
				core.NetworkLoopManager.RegisterNetworkLoopStepCallbacks(server);
			}
		}

		public void Run(float seconds) => network.AdvanceTicks((uint)Mathf.CeilToInt(seconds * Rate));

		/// <summary>Loses the next so many of the packets with the player's input.</summary>
		public void LoseInput(int packets) => network.DropNextPackets(clientManager, NetworkRole.Client, packets);

		/// <summary>Begins the counts anew.</summary>
		public void Forget()
		{
			server.Forget();
			client.Forget();
		}

		/// <summary>The counts on one line.</summary>
		/// <summary>The most a tick the server ran in compiled code may differ from the player's own, metres: the last digits of a slide along a wall.</summary>
		private const float Rounding = 0.005f;
		/// <summary>Never corrected by more than the two sides' rounding, and by that only now and then: nobody sees it.</summary>
		public bool Unseen => client.Reconciles == 0 || client.Farthest <= Rounding && client.Reconciles <= client.Steps * 0.03f;
		/// <summary>The most ticks in a row that either of them was more than a little inside something solid.</summary>
		public int LongestIn => Mathf.Max(client.LongestIn, server.LongestIn);

		public string Words => $"{client.Reconciles} corrections in {client.Steps} ticks ({client.Moving} of them moving), at most {client.Farthest:0.000} m; {Astray()} predicted at another tick than the server's; " +
			$"in the solid at most {client.Deepest * 1000f:0} mm (player: {client.DeepestIn}) and {server.Deepest * 1000f:0} mm (server: {server.DeepestIn})" +
			$"{(client.Wrong.Count == 0 ? "" : "; " + string.Join(", ", client.Wrong.OrderByDescending(w => w.Value).Take(4).Select(w => $"{w.Key} {w.Value}")))}";

		/// <summary>How many of the player's ticks were predicted with the world at another tick than the server then ran them at.</summary>
		public int Astray() => client.RanAt.Count(at => server.RanAt.TryGetValue(at.Key, out uint then) && then != at.Value);

		/// <summary>Runs a session's call to its end here: with the editor's own context it would wait for this very thread.</summary>
		private static T Complete<T>(Func<T> start) where T : Task
		{
			SynchronizationContext before = SynchronizationContext.Current;
			SynchronizationContext.SetSynchronizationContext(null);
			try
			{
				T task = start();
				Assert.IsTrue(task.Wait(10000), "the session did not answer in time");
				return task;
			}
			finally
			{
				SynchronizationContext.SetSynchronizationContext(before);
			}
		}

		public void Dispose()
		{
			try
			{
				NetworkSystemPool.TryUnwatch(watch);
				Complete(network.ShutdownAsync);
			}
			finally
			{
				server.Dispose();
				client.Dispose();
				MotorKernelBatch.Mode = modeBefore;
				MotorKernelBatch.Runner = runnerBefore;
				runner?.Dispose();
				MotorCollisionWorlds.DisposeAll();
			}
		}

		/// <summary>One end: a copy of the place, the body in it and the steps the network asks for.</summary>
		internal sealed class Peer : INetworkSimulationCallback, INetworkLoopStepCallback, IDisposable
		{
			private readonly bool isServer;
			private readonly Lift[] lifts;
			private readonly Collider[] solids;
			private readonly CapsuleCollider capsule;
			private readonly Dictionary<uint, Vector3> predicted = new Dictionary<uint, Vector3>();
			private NetworkSystem held;
			private CharacterReplicateDataComponent input;
			private KinematicCharacterMotorStateComponent state;
			private CharacterMotorPoseComponent pose;
			private CharacterReconcileDataComponent frame;
			private uint paired, pairedServer;

			public readonly Scene Scene;
			public readonly DungeonBody Body;
			/// <summary>The server tick each of the player's ticks was simulated at: on the server the one, on the client the live one.</summary>
			public readonly Dictionary<uint, uint> RanAt = new Dictionary<uint, uint>();
			public readonly Dictionary<string, int> Wrong = new Dictionary<string, int>();
			public Func<Peer, uint, RideInput> Play;
			public MotorKernelRunner Compiled;
			/// <summary>The ticks stepped, those of them on which the body moved, and the corrections.</summary>
			public int Steps, Moving, Reconciles;
			private Vector3 last;
			public float Farthest, Deepest;
			/// <summary>Ticks in a row deeper than <see cref="Little"/> in something, now and at most.</summary>
			public int In, LongestIn;
			private const float Little = 0.015f;
			public string DeepestIn = "";

			public Vector3 Feet => Body.Feet;
			public IReadOnlyList<Lift> Lifts => lifts;

			public Peer(Action<Scene> stand, Vector3 start, bool isServer)
			{
				this.isServer = isServer;
				Scene = EditorSceneManager.NewPreviewScene();
				stand(Scene);
				GameObject[] roots = Scene.GetRootGameObjects();
				lifts = roots.SelectMany(root => root.GetComponentsInChildren<Lift>()).ToArray();
				foreach (Lift one in lifts)
				{
					Send(one, "OnEnable");
				}
				solids = roots.SelectMany(root => root.GetComponentsInChildren<Collider>()).Where(c => c.enabled && !c.isTrigger).ToArray();
				Physics.SyncTransforms();
				Body = new DungeonBody(start, Radius, Height, true, Scene);
				capsule = Body.Motor.Capsule;
			}

			private static void Send(MonoBehaviour to, string message) => to.GetType().GetMethod(message, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(to, null);

			public void Take(NetworkSystem taken)
			{
				held = taken;
				Assert.IsTrue(taken.TryGetComponent(out input) && taken.TryGetComponent(out state) && taken.TryGetComponent(out pose) && taken.TryGetComponent(out frame));
				taken.RegisterSimulationCallback(this);
				if (!isServer)
				{
					taken.ReplayStarting += report =>
					{
						Reconciles++;
						Restore(report);
					};
					taken.ServerValuesRestored += Restore;
				}
			}

			public void Forget()
			{
				Steps = Moving = Reconciles = 0;
				Farthest = Deepest = 0f;
				In = LongestIn = 0;
				DeepestIn = "";
				RanAt.Clear();
				Wrong.Clear();
			}

			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate;

			/// <summary>The server's world at its tick's start (<see cref="TickPoser"/>).</summary>
			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Stand(stepDelta.Tick);

			private void Stand(uint tick)
			{
				bool moved = false;
				foreach (Lift lift in lifts)
				{
					moved |= lift.PoseForTick(tick, Delta);
				}
				if (moved)
				{
					Physics.SyncTransforms();
					MotorCollisionTick.Current++;
				}
			}

			private void Restore(ReplayReport report)
			{
				var frame = new KinematicCharacterMotorState();
				state.Read(ref frame);
				frame.Position = pose.Position.Value;
				frame.Rotation = pose.Rotation.Value;
				if (predicted.TryGetValue(report.RewoundTick, out Vector3 was))
				{
					Farthest = Mathf.Max(Farthest, Vector3.Distance(was, frame.Position));
				}
				foreach (PredictionMismatch mismatch in report.Mismatches)
				{
					Wrong[mismatch.MemberName] = Wrong.TryGetValue(mismatch.MemberName, out int count) ? count + 1 : 1;
				}
				Body.Controller.ApplyState(frame);
			}

			public void OnSimulationStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta, SimulationContext context)
			{
				if (context.Type == SimulationType.None || input == null)
				{
					return;
				}
				if (networkLoopStep == NetworkLoopSteps.LateFixedUpdate)
				{
					KinematicCharacterMotorState frame = Body.Controller.GetState();
					state.Write(frame);
					pose.Position.Value = frame.Position;
					pose.Rotation.Value = frame.Rotation;
					return;
				}
				CharacterReplicateData data = default;
				uint at, tick;
				if (isServer)
				{
					if (!held.IsSimulatedOnControllerTicks)
					{
						return;
					}
					at = stepDelta.Tick;
					tick = context.RemoteTick;
					if (stepDelta.IsClientStateMissing && !input.TryCarryForwardLastState(isEveryMemberCarried: false))
					{
						return;
					}
					input.Read(ref data);
					if (stepDelta.IsClientStateMissing)
					{
						KCCMoveFlagsHelper.ClearOneShotFlags(ref data.MoveFlags);
					}
					RanAt[tick] = at;
					frame.TellServerLead(at - tick);
				}
				else
				{
					tick = stepDelta.Tick;
					if (frame.TryGetServerTick(tick, out uint runAt))
					{
						paired = tick;
						pairedServer = runAt;
					}
					else if (context.Type == SimulationType.Replayed)
					{
						paired = tick;
						pairedServer = context.RemoteTick;
					}
					at = WeatherExposureTick.Resolve(false, 0u, context.RemoteTick, paired, pairedServer, tick);
					Stand(at);
					if (context.Type == SimulationType.Forward)
					{
						RideInput wish = Play(this, at);
						Vector3 way = wish.Way;
						way.y = 0f;
						data.MoveAxisForward = way.sqrMagnitude > 1e-6f ? 1f : 0f;
						data.AimDirection = AimDirectionCompression.Quantize(way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.forward);
						data.MoveFlags = 1 << (int)KCCMoveFlags.IsActualData | (wish.Jump ? 1 << (int)KCCMoveFlags.Jump : 0) | (wish.Sprint ? 1 << (int)KCCMoveFlags.Sprint : 0);
						input.Write(data);
						RanAt[tick] = at;
					}
					input.Read(ref data);
				}
				Vector3 feet = Body.Motor.TransientPosition;
				Lift.TryGetCarry(Scene, at, Delta, feet, (float)Delta, out Vector3 carry);
				if (Lift.TryPush(Scene, at, Delta, Body.Motor, feet, out Vector3 push))
				{
					Body.Move(feet + push);
				}
				Body.Run(new KCCMotorStepInput
				{
					MoveAxisForward = data.MoveAxisForward,
					MoveAxisRight = data.MoveAxisRight,
					MoveFlags = data.MoveFlags,
					Eye = CharacterAimOrigin.ResolveLive(Body.Motor),
					AimDirection = data.AimDirection,
					HeadingOffset = data.HeadingOffset,
					DeltaTime = (float)Delta,
					PlatformVelocity = carry,
					Tick = tick,
				}, at, Compiled);
				if (!isServer)
				{
					predicted[tick] = Body.Feet;
				}
				if (context.Type == SimulationType.Forward)
				{
					Steps++;
					Moving += (Body.Feet - last).sqrMagnitude > 1e-6f ? 1 : 0;
					last = Body.Feet;
					Measure();
				}
			}

			/// <summary>How deep the body is in anything solid.</summary>
			private void Measure()
			{
				Vector3 at = Body.Feet;
				Quaternion turn = Body.Motor.TransientRotation;
				Bounds box = new Bounds(at + Vector3.up * (Height * 0.5f), new Vector3(Radius * 2f, Height, Radius * 2f));
				float now = 0f;
				foreach (Collider solid in solids)
				{
					Transform place = solid.transform;
					if (solid.bounds.Intersects(box) && Physics.ComputePenetration(capsule, at, turn, solid, place.position, place.rotation, out _, out float deep))
					{
						now = Mathf.Max(now, deep);
						if (deep > Deepest)
						{
							Deepest = deep;
							DeepestIn = solid.name;
						}
					}
				}
				In = now > Little ? In + 1 : 0;
				LongestIn = Mathf.Max(LongestIn, In);
			}

			public void Dispose()
			{
				foreach (Lift one in lifts)
				{
					if (one != null)
					{
						Send(one, "OnDisable");
					}
				}
				Body.Remove();
				EditorSceneManager.ClosePreviewScene(Scene);
			}
		}
	}
}
