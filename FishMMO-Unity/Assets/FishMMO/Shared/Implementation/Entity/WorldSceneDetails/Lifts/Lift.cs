using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// A platform that carries whoever stands on it between two ends: a lift called with a lever, or one that goes back and
	/// forth by itself.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Where it stands is a pure function of the server's tick (<see cref="LiftCourse"/>). A lift that never stops sends
	/// nothing at all; a called one sends only what its switches already carry (<see cref="ITimedSwitchTarget"/>): the end it
	/// goes to, the tick it sets off at and how far along it stood. <see cref="TickPoser"/> stands it where it is before every
	/// tick a character is simulated at, live or replayed, so a rider's prediction meets the platform the server had.
	/// </para>
	/// <para>
	/// A called lift sets off <see cref="DepartTicks"/> after the lever is thrown. That is longer than the news takes to reach
	/// a player, so a rider's own prediction knows of the journey before it reaches the tick it begins at, and is never
	/// corrected as the platform starts to move.
	/// </para>
	/// <para>
	/// Any number of switches may have the lift as their target (one aboard, one at each end). Each tells its own observers of
	/// every journey, whichever of them was thrown. A lever thrown while the lift is under way does nothing.
	/// </para>
	/// </remarks>
	[DisallowMultipleComponent]
	public sealed class Lift : MonoBehaviour, ITimedSwitchTarget, IRestingTickPosed, IParkableSceneBehaviour
	{
		/// <summary>Ticks between the lever and the platform moving.</summary>
		public const uint DepartTicks = 12u;

		/// <summary>How far below the deck a rider's feet may stand and still be aboard, metres (a tick of a fast lift's climb).</summary>
		private const float FeetBelow = 0.45f;

		/// <summary>How far above the deck a rider's feet may stand and still be aboard, metres.</summary>
		private const float FeetAbove = 0.6f;

		[Tooltip("From the near end (where it is placed) to the far end, in the parent's space, metres.")]
		[SerializeField]
		private Vector3 way = new Vector3(0f, 10f, 0f);

		[Tooltip("Full speed, metres a second. Going down faster than five, the deck falls away from under whoever rides it.")]
		[Min(0.1f)]
		[SerializeField]
		private float speed = 2.5f;

		[Tooltip("Seconds it takes to reach full speed, and to stop.")]
		[Min(0f)]
		[SerializeField]
		private float ramp = 0.8f;

		[Tooltip("Goes back and forth by itself. Otherwise it stands until a switch that targets it is thrown.")]
		[SerializeField]
		private bool shuttle;

		[Tooltip("Seconds a lift that goes by itself waits at each end.")]
		[Min(0f)]
		[SerializeField]
		private float wait = 3f;

		[Tooltip("How far into its round a lift that goes by itself is ahead of the others, 0 to 1: a row of platforms to cross.")]
		[Range(0f, 1f)]
		[SerializeField]
		private float phase;

		[Tooltip("The deck in this object's own space: riders are carried while their feet are over it, at its top.")]
		[SerializeField]
		private Bounds deck = new Bounds(new Vector3(0f, -0.15f, 0f), new Vector3(3f, 0.3f, 3f));

		[Tooltip("What is seen, a child holding every renderer (and the lever aboard). It is drawn smoothly between ticks, as the rider is. The colliders stay on this object.")]
		[SerializeField]
		private Transform drawn;

		/// <summary>The journey under way or last made, and the one before it (what a replay of earlier ticks must find).</summary>
		private LiftLeg leg, before;

		private Vector3 nearEnd;
		private float length;

		/// <summary>What is solid of it, and the box round that in its own space.</summary>
		private Collider[] solids = Array.Empty<Collider>();
		private Bounds solid;
		/// <summary>Where it stood in the world at a tick and at the one before: every body near it asks for the same one.</summary>
		private Vector3 now, was;
		private uint placedTick;
		private bool placed;
		private bool ready;
		private bool drawnMoved;

		/// <summary>The near end, in the parent's space, once awake.</summary>
		public Vector3 NearEnd { get { Prepare(); return nearEnd; } }

		/// <summary>From the near end to the far end, in the parent's space.</summary>
		public Vector3 Way => way;

		/// <summary>The deck in the lift's own space.</summary>
		public Bounds Deck => deck;

		/// <summary>True for a lift that goes back and forth by itself.</summary>
		public bool IsShuttle => shuttle;

		/// <inheritdoc />
		public bool IsActivated => leg.Out;

		/// <inheritdoc />
		public uint ChangeTick => leg.From;

		/// <inheritdoc />
		public float ChangeTravel => leg.Travel;

		/// <inheritdoc />
		/// <remarks>Always: a platform carries its riders, so it is solid as it moves.</remarks>
		public uint SolidTick => 1u;

		/// <inheritdoc />
		/// <remarks>Raised on the server for every journey, so each switch of the lift tells its own observers.</remarks>
		public event Action<ITimedSwitchTarget> SolidDecided;

		/// <summary>Sets a lift up in code (a generated dungeon, a builder, a test), before it is enabled.</summary>
		public void Configure(Vector3 way, float speed, float ramp, Bounds deck, Transform drawn, bool shuttle = false, float wait = 3f, float phase = 0f)
		{
			this.way = way;
			this.speed = Mathf.Max(0.1f, speed);
			this.ramp = Mathf.Max(0f, ramp);
			this.deck = deck;
			this.drawn = drawn;
			this.shuttle = shuttle;
			this.wait = Mathf.Max(0f, wait);
			this.phase = phase;
			ready = false;
		}

		private void Prepare()
		{
			if (ready)
			{
				return;
			}
			ready = true;
			nearEnd = transform.localPosition;
			length = way.magnitude;
			placed = false;
			solids = GetComponentsInChildren<Collider>(true);
			solid = deck;
			foreach (Collider one in solids)
			{
				if (!one.isTrigger && TryLocalBox(one, out Vector3 middle, out Vector3 half))
				{
					for (int corner = 0; corner < 8; corner++)
					{
						solid.Encapsulate(transform.InverseTransformPoint(one.transform.TransformPoint(middle + new Vector3(
							(corner & 1) == 0 ? half.x : -half.x, (corner & 2) == 0 ? half.y : -half.y, (corner & 4) == 0 ? half.z : -half.z))));
					}
				}
			}
		}

		private static bool TryLocalBox(Collider collider, out Vector3 middle, out Vector3 half)
		{
			middle = half = Vector3.zero;
			switch (collider)
			{
				case BoxCollider box:
					middle = box.center;
					half = box.size * 0.5f;
					return true;
				case SphereCollider sphere:
					middle = sphere.center;
					half = Vector3.one * sphere.radius;
					return true;
				case CapsuleCollider capsule:
					middle = capsule.center;
					half = Vector3.one * capsule.radius;
					half[capsule.direction] = Mathf.Max(capsule.radius, capsule.height * 0.5f);
					return true;
				case MeshCollider mesh when mesh.sharedMesh != null:
					middle = mesh.sharedMesh.bounds.center;
					half = mesh.sharedMesh.bounds.extents;
					return true;
				default:
					return false;
			}
		}

		/// <summary>Whether a collider is part of the lift.</summary>
		internal bool Owns(Collider collider) => collider is not null && Array.IndexOf(solids, collider) >= 0;

		/// <summary>The box round all that is solid of it, where it stands: its middle in the world and its half size along its own axes.</summary>
		internal void Solid(out Vector3 middle, out Vector3 half)
		{
			middle = transform.TransformPoint(solid.center);
			half = solid.extents * Mathf.Max(0.001f, transform.lossyScale.y);
		}

		/// <summary>Works out where it stands at a tick and at the one before, once for everybody who asks.</summary>
		private void Place(uint tick, double tickDelta)
		{
			if (placed && placedTick == tick)
			{
				return;
			}
			Prepare();
			now = WorldAt(tick, tickDelta);
			was = WorldAt(tick - 1.0, tickDelta);
			placedTick = tick;
			placed = true;
		}

		private void Awake() => Prepare();

		private void OnEnable()
		{
			Prepare();
			Aboard.Add(this);
			placed = false;
			TickPoser.Add(this);
		}

		private void OnDisable()
		{
			TickPoser.Remove(this);
			Aboard.Remove(this);
		}

		/// <summary>How far along the way it stands at a (fractional) server tick, 0 to 1.</summary>
		public double TravelAt(double tick, double tickDelta)
		{
			if (shuttle)
			{
				return LiftCourse.Shuttle(tick, tickDelta, length, speed, ramp, wait, phase);
			}
			return LiftCourse.Travel(tick < leg.From ? before : leg, tick, tickDelta, length, speed, ramp);
		}

		/// <summary>Where its origin stands at a (fractional) server tick, in the parent's space.</summary>
		private Vector3 LocalAt(double tick, double tickDelta) => nearEnd + way * (float)TravelAt(tick, tickDelta);

		private Vector3 WorldAt(double tick, double tickDelta)
		{
			Vector3 local = LocalAt(tick, tickDelta);
			Transform parent = transform.parent;
			return parent != null ? parent.TransformPoint(local) : local;
		}

		/// <inheritdoc />
		public void Activate(IPlayerCharacter activator) => Call(true);

		/// <inheritdoc />
		public void Deactivate(IPlayerCharacter activator) => Call(false);

		/// <summary>Sends the lift to an end (server). Nothing while it is under way, or about to be.</summary>
		private void Call(bool toFarEnd)
		{
			if (shuttle || toFarEnd == leg.Out)
			{
				return;
			}
			CoreManager coreManager = NetworkLanes.Primary(NucleusUnity.CoreManager);
			if (coreManager == null || !coreManager.TryGetServerTick(out uint now))
			{
				SnapTo(toFarEnd);
				return;
			}
			double tickDelta = coreManager.NetworkLoopManager.TickDelta();
			if (now < LiftCourse.Arrival(leg, tickDelta, length, speed, ramp))
			{
				return;
			}
			Depart(toFarEnd, now + DepartTicks, tickDelta);
		}

		/// <summary>Begins a journey at a tick still to come, from wherever the lift will stand at it.</summary>
		private void Depart(bool toFarEnd, uint at, double tickDelta)
		{
			float from = (float)TravelAt(at, tickDelta);
			before = leg;
			leg = new LiftLeg { Out = toFarEnd, From = at, Travel = from };
			Wake();
			SolidDecided?.Invoke(this);
		}

		/// <inheritdoc />
		public void SnapTo(bool activated)
		{
			Prepare();
			leg = new LiftLeg { Out = activated, From = 0u, Travel = activated ? 1f : 0f };
			before = leg;
			Stand(nearEnd + way * leg.Travel);
			Wake();
		}

		/// <inheritdoc />
		public void SetState(bool activated, uint changeTick, float changeTravel, uint solidTick)
		{
			Prepare();
			// Every switch of the lift says the same thing: only the first to arrive changes anything.
			if (activated == leg.Out && changeTick == leg.From && changeTravel == leg.Travel)
			{
				return;
			}
			var next = new LiftLeg { Out = activated, From = changeTick, Travel = Mathf.Clamp01(changeTravel) };
			// Known already: the journey a rider's replay may reach back into. A first state has none, and stands where it began.
			before = leg.From != 0u || leg.Out == (next.Travel >= 0.5f) ? leg : new LiftLeg { Out = next.Travel >= 0.5f, From = 0u, Travel = next.Travel };
			leg = next;
			Wake();
		}

		private void Wake()
		{
			placed = false;
			if (isActiveAndEnabled)
			{
				TickPoser.Add(this);
			}
		}

		/// <inheritdoc />
		public bool PoseForTick(uint tick, double tickDelta)
		{
			Prepare();
			if (!shuttle && way.y > 0f)
			{
				KeepClearBelow(tick, tickDelta);
			}
			return Stand(LocalAt(tick, tickDelta));
		}

		private bool Stand(Vector3 local)
		{
			if ((transform.localPosition - local).sqrMagnitude <= 1e-10f)
			{
				return false;
			}
			transform.localPosition = local;
			return true;
		}

		/// <inheritdoc />
		public bool IsRestingFrom(uint tick, double tickDelta)
			=> !shuttle && tick >= LiftCourse.Arrival(leg, tickDelta, length, speed, ramp);

		private static readonly Collider[] below = new Collider[16];

		/// <summary>
		/// A lift coming down turns back before it meets anyone standing under it (server): it looks as far ahead as it will
		/// travel before it could turn, so the turn is known to everyone before it happens.
		/// </summary>
		private void KeepClearBelow(uint tick, double tickDelta)
		{
			if (leg.Out || leg.From == 0u || tick >= LiftCourse.Arrival(leg, tickDelta, length, speed, ramp))
			{
				return;
			}
			CoreManager coreManager = NetworkLanes.Primary(NucleusUnity.CoreManager);
			if (coreManager == null || !coreManager.TransportManager.IsServerStarted)
			{
				return;
			}
			Vector3 here = WorldAt(tick, tickDelta), there = WorldAt(tick + DepartTicks, tickDelta);
			float drop = here.y - there.y;
			if (drop <= 0.001f)
			{
				return;
			}
			// The space the underside passes through: a hand's breadth inside the deck's edge, for people standing beside it.
			float scale = Mathf.Max(0.001f, transform.lossyScale.y);
			Vector3 middle = there + transform.rotation * new Vector3(deck.center.x, deck.min.y, deck.center.z) * scale;
			middle.y += drop * 0.5f;
			var half = new Vector3(Mathf.Max(0.1f, deck.extents.x * scale - 0.1f), drop * 0.5f, Mathf.Max(0.1f, deck.extents.z * scale - 0.1f));
			Scene scene = gameObject.scene;
			PhysicsScene physics = scene.IsValid() ? scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
			int count = physics.OverlapBox(middle, half, below, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
			bool someone = false;
			for (int i = 0; i < count; i++)
			{
				someone |= below[i] != null && below[i].GetComponentInParent<ICharacter>() != null;
				below[i] = null;
			}
			if (someone)
			{
				Depart(true, tick + DepartTicks, tickDelta);
			}
		}

		/// <summary>Draws the platform where the rider is drawn, between two ticks (a client).</summary>
		private void LateUpdate()
		{
			if (!TickPoser.TryGetDrawnTick(out double tick, out double tickDelta))
			{
				return;
			}
#if !UNITY_SERVER
			LiftPassengers.Draw(tick, tickDelta);
#endif
			if (drawn == null || drawn == transform)
			{
				return;
			}
			Vector3 at = WorldAt(tick, tickDelta);
			bool apart = (at - transform.position).sqrMagnitude > 1e-10f;
			if (apart || drawnMoved)
			{
				drawn.position = at;
				drawnMoved = apart;
			}
		}

		/// <inheritdoc />
		/// <remarks>A lift that goes by itself may be parked at any moment: waking, it stands where the clock says.</remarks>
		bool IParkableSceneBehaviour.CanPark
		{
			get
			{
				if (shuttle)
				{
					return true;
				}
				CoreManager coreManager = NetworkLanes.Primary(NucleusUnity.CoreManager);
				return coreManager == null || !coreManager.TryGetServerTick(out uint now) || IsRestingFrom(now, coreManager.NetworkLoopManager.TickDelta());
			}
		}

		/// <inheritdoc />
		/// <remarks>None here: its switches carry its state.</remarks>
		bool IParkableSceneBehaviour.TryCaptureParkedState(out ParkedSceneState state)
		{
			state = default;
			return false;
		}

		/// <inheritdoc />
		bool IParkableSceneBehaviour.RestoreParkedState(in ParkedSceneState state) => false;

		/// <summary>
		/// The velocity that carries a rider whose feet the last tick left at <paramref name="rider"/> with the lift of
		/// <paramref name="scene"/> it stands on, over the tick up to <paramref name="tick"/>: across only, up and down the
		/// deck does by itself. False, and zero, aboard none.
		/// </summary>
		public static bool TryGetCarry(Scene scene, uint tick, double tickDelta, Vector3 rider, float delta, out Vector3 velocity)
		{
			velocity = Vector3.zero;
			List<Lift> lifts = Aboard.In(scene);
			if (lifts == null || delta <= 0f)
			{
				return false;
			}
			for (int i = 0; i < lifts.Count; i++)
			{
				if (lifts[i].TryCarry(tick, tickDelta, rider, delta, out velocity))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Metres round a body's feet that reach over all of the largest rider.</summary>
		private const float BodyReach = 4f;

		/// <summary>
		/// How the lifts of <paramref name="scene"/> take a body along that is in their way over the tick up to
		/// <paramref name="tick"/> (<see cref="LiftPush"/>): lifted by a deck under its feet, pushed by one that comes from the side
		/// or from above. The lifts stand at that tick, and the body is where the last tick left it.
		/// </summary>
		public static bool TryPush(Scene scene, uint tick, double tickDelta, KinematicCharacterController.KinematicCharacterMotor motor, Vector3 feet, out Vector3 push)
		{
			push = Vector3.zero;
			List<Lift> lifts = Aboard.In(scene);
			if (lifts == null)
			{
				return false;
			}
			for (int i = 0; i < lifts.Count; i++)
			{
				if (lifts[i].IsMovingNear(tick, tickDelta, feet))
				{
					push += LiftPush.Of(lifts[i], lifts[i].now - lifts[i].was, motor, feet + push);
				}
			}
			return push != Vector3.zero;
		}

		private bool IsMovingNear(uint tick, double tickDelta, Vector3 feet)
		{
			Place(tick, tickDelta);
			Vector3 off = feet - now;
			float reach = SolidReach + BodyReach;
			return off.sqrMagnitude < reach * reach && (now - was).sqrMagnitude > 1e-10f;
		}

		/// <summary>From its origin to the farthest corner of what is solid of it, metres of the world.</summary>
		private float SolidReach => (solid.center.magnitude + solid.extents.magnitude) * Mathf.Max(0.001f, transform.lossyScale.y);

		/// <summary>Where it stands in the world at a (fractional) server tick.</summary>
		internal Vector3 PlaceAt(double tick, double tickDelta) => WorldAt(tick, tickDelta);

		/// <summary>The lift of a scene that feet at a place stood on at a tick.</summary>
		internal static bool TryGetStoodOn(Scene scene, uint tick, double tickDelta, Vector3 feet, out Lift lift)
		{
			List<Lift> lifts = Aboard.In(scene);
			for (int i = 0; lifts != null && i < lifts.Count; i++)
			{
				if (lifts[i].Holds(feet, lifts[i].WorldAt(tick, tickDelta)))
				{
					lift = lifts[i];
					return true;
				}
			}
			lift = null;
			return false;
		}

		/// <summary>Whether a lift of a scene is what holds feet at a place up at the moment.</summary>
		public static bool IsUnder(Scene scene, Vector3 feet)
		{
			List<Lift> lifts = Aboard.In(scene);
			for (int i = 0; lifts != null && i < lifts.Count; i++)
			{
				if (lifts[i].Holds(feet, lifts[i].transform.position))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether feet are over the deck, at its top, while the lift stands at <paramref name="at"/>.</summary>
		private bool Holds(Vector3 feet, Vector3 at)
		{
			float scale = Mathf.Max(0.001f, transform.lossyScale.y);
			Vector3 local = Quaternion.Inverse(transform.rotation) * (feet - at) / scale;
			return Mathf.Abs(local.x - deck.center.x) <= deck.extents.x && Mathf.Abs(local.z - deck.center.z) <= deck.extents.z &&
				local.y >= deck.max.y - FeetBelow / scale && local.y <= deck.max.y + FeetAbove / scale;
		}

		private bool TryCarry(uint tick, double tickDelta, Vector3 rider, float delta, out Vector3 velocity)
		{
			velocity = Vector3.zero;
			Place(tick, tickDelta);
			float reach = SolidReach + 1f;
			if ((was - rider).sqrMagnitude > reach * reach || !Holds(rider, was))
			{
				return false;
			}
			velocity = (now - was) / delta;
			// Up, the deck takes a rider along itself (TryPush), and down the step finds it again as it looks for ground. Carried
			// up as well, a rider would stand a tick's climb over it all the way; pressed down into it, a rider would be slowed on
			// the way across.
			velocity.y = 0f;
			return true;
		}

		/// <summary>The lifts of each scene, found by a scan of the scene keys: a server hosts a handful of scenes, and every player asks each tick.</summary>
		private static class Aboard
		{
			private static readonly List<ulong> keys = new List<ulong>();
			private static readonly List<List<Lift>> lifts = new List<List<Lift>>();

			public static List<Lift> In(Scene scene)
			{
				if (keys.Count == 0)
				{
					return null;
				}
				int at = keys.IndexOf(scene.handle.GetRawData());
				return at < 0 ? null : lifts[at];
			}

			public static void Add(Lift lift)
			{
				ulong key = lift.gameObject.scene.handle.GetRawData();
				int at = keys.IndexOf(key);
				if (at < 0)
				{
					at = keys.Count;
					keys.Add(key);
					lifts.Add(new List<Lift>());
				}
				if (!lifts[at].Contains(lift))
				{
					lifts[at].Add(lift);
				}
			}

			public static void Remove(Lift lift)
			{
				for (int i = 0; i < lifts.Count; i++)
				{
					if (lifts[i].Remove(lift))
					{
						if (lifts[i].Count == 0)
						{
							lifts.RemoveAt(i);
							keys.RemoveAt(i);
						}
						return;
					}
				}
			}
		}

#if UNITY_EDITOR
		private void OnDrawGizmosSelected()
		{
			Transform parent = transform.parent;
			Vector3 near = Application.isPlaying && ready ? nearEnd : transform.localPosition;
			Matrix4x4 space = parent != null ? parent.localToWorldMatrix : Matrix4x4.identity;
			Gizmos.color = Color.cyan;
			for (int end = 0; end < 2; end++)
			{
				Gizmos.matrix = Matrix4x4.TRS(space.MultiplyPoint3x4(near + way * end), transform.rotation, Vector3.one);
				Gizmos.DrawWireCube(deck.center, deck.size);
			}
			Gizmos.matrix = Matrix4x4.identity;
			Gizmos.DrawLine(space.MultiplyPoint3x4(near), space.MultiplyPoint3x4(near + way));
		}
#endif
	}
}
