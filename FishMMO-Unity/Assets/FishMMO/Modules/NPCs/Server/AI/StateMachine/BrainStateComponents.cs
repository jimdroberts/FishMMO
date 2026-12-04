namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A brain's state as data: which state it is in, how that state's updates are scheduled, and since when.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The truth about a brain's state. The row's state tag (<see cref="BrainStateTags"/>) follows it: a transition writes
	/// this component at once, and the row moves to the table of its new kind at the host's next flush point (see
	/// <c>README.md</c>, "States as data"). So a system that needs the state reads <see cref="Kind"/>, never the table.
	/// </para>
	/// <para>
	/// Every brain component is engine-free and blittable; the managed things a state touches (the asset, the character,
	/// the navigator) are reached through <see cref="BrainRef"/> → the brain, by index.
	/// </para>
	/// </remarks>
	public struct BrainState
	{
		/// <summary>The state's kind.</summary>
		public AIStateKind Kind;

		/// <summary>The attacking flavour for <see cref="AIStateKind.Attacking"/> (<see cref="AIAttackVariant"/>); 0 otherwise.</summary>
		public byte Variant;

		/// <summary>1 while the row waits for the host to move it to the table of <see cref="Kind"/>.</summary>
		public byte MovePending;

		/// <summary>The state asset's index in <see cref="AIStateRegistry"/>: its tuning. -1 for none.</summary>
		public int Settings;

		/// <summary>The brain's AI tick index when the state was entered.</summary>
		public uint EnteredTick;

		/// <summary>When the state's next update is due and how much time it covers.</summary>
		public AIStateClock Clock;
	}

	/// <summary>
	/// A brain's per-NPC timers and counters: every one a state or the pipeline advances. Kept here, never on a state
	/// asset, because one asset is shared by every NPC that uses it.
	/// </summary>
	public struct BrainTimers
	{
		/// <summary>The current state's own timer (patience, manoeuvre length, skipped waypoints...).</summary>
		public float SubState;

		/// <summary>Seconds until the next attack may start.</summary>
		public float AttackCooldown;

		/// <summary>Seconds until the next flanking roll.</summary>
		public float Flank;

		/// <summary>The orbit's angle around its target, radians.</summary>
		public float OrbitAngle;

		/// <summary>Seconds the target has been out of reach.</summary>
		public float UnreachableTarget;

		/// <summary>A pet's seconds unable to keep up with its owner.</summary>
		public float PetStuck;

		/// <summary>Seconds until a healer's next ally scan.</summary>
		public float AllyScan;

		/// <summary>Seconds until a pet's next support scan.</summary>
		public float PetSupportScan;

		/// <summary>Seconds waited at the water's edge for a target out in it.</summary>
		public float ShoreWait;

		/// <summary>Seconds until the next leash check.</summary>
		public float NextLeash;

		/// <summary>Seconds until the next enemy sweep.</summary>
		public float NextSweep;

		/// <summary>Seconds until the next weather check.</summary>
		public float NextShelter;

		/// <summary>Seconds until the behaviour tree's next evaluation.</summary>
		public float BehaviourTree;

		/// <summary>Seconds until a throttled destination may be set again.</summary>
		public float RepathCooldown;

		/// <summary>Seconds until the self-scheduled brain's next LOD look.</summary>
		public float LodReevaluate;

		/// <summary>The next ability in a fixed rotation.</summary>
		public int RotationIndex;

		/// <summary>1 when the brain was attacking on its previous update.</summary>
		public byte WasAttackingLastTick;

		/// <summary>When the threat table next decays, and how much time that covers.</summary>
		public AIStateClock AggressionClock;

		/// <summary>Seconds until a town guard's next pursuit check (the ward pursuit phase).</summary>
		public float WardPursuit;

		/// <summary>Seconds a town guard's target has been out of its sight.</summary>
		public float WardLostSight;
	}

	/// <summary>
	/// A brain's fight allowances: how long it may still kite and retreat, and the holds after it turns back. Advanced on
	/// every think whatever the state, so they refill while the NPC is doing something else.
	/// </summary>
	public struct BrainBudgets
	{
		/// <summary>The kiting allowance.</summary>
		public AIKiteBudget Kite;

		/// <summary>The retreat allowance and streak.</summary>
		public AIRetreatBudget Retreat;
	}

	/// <summary>A brain's movement intent: where home is, where it was last sent, and how stuck it is getting there.</summary>
	public struct BrainMovement
	{
		/// <summary>Home, across.</summary>
		public float HomeX;

		/// <summary>Home, height.</summary>
		public float HomeY;

		/// <summary>Home, along.</summary>
		public float HomeZ;

		/// <summary>The patrol's current waypoint.</summary>
		public int WaypointIndex;

		/// <summary>The last accepted destination, across (all three zero for none).</summary>
		public float DestinationX;

		/// <summary>The last accepted destination, height.</summary>
		public float DestinationY;

		/// <summary>The last accepted destination, along.</summary>
		public float DestinationZ;

		/// <summary>Seconds the agent has wanted to move without moving.</summary>
		public float StuckTimer;

		/// <summary>Recovery attempts in the current stuck episode.</summary>
		public int StuckRecoveryAttempts;

		/// <summary>1 when the last accepted request produced only a partial path.</summary>
		public byte LastPathPartial;

		/// <summary>1 while the last request's search had not ended when it was made.</summary>
		public byte AwaitingPathVerdict;
	}

	/// <summary>
	/// A mirror of who the brain is after and watching, kept by the brain's setters so a system can ask "has it a
	/// target" without touching an engine object. The managed <c>Target</c> transform stays the truth: it can be destroyed
	/// without a setter running, which <see cref="AIController.TargetCharacter"/> notices and this mirror cannot.
	/// </summary>
	public struct BrainTargeting
	{
		/// <summary>The target character's id when it was targeted; 0 for none or a target that is not a character.</summary>
		public long TargetId;

		/// <summary>1 while a target transform is set.</summary>
		public byte HasTarget;

		/// <summary>1 while a look target is set.</summary>
		public byte HasLookTarget;
	}

	/// <summary>
	/// This network tick's think, written by the host's walk and read by the phase systems: whether the row thinks, over
	/// how long, and how far its pipeline has got.
	/// </summary>
	public struct BrainThink
	{
		/// <summary>Seconds the think covers (the tier period in network ticks times the tick).</summary>
		public float Dt;

		/// <summary>1 when the row thinks this tick.</summary>
		public byte Due;

		/// <summary>1 when its pipeline ended early (a Far disengage, a brain that stopped running).</summary>
		public byte Done;

		/// <summary>1 when a phase threw: the rest of its pipeline is skipped this tick, as a throw ended it before.</summary>
		public byte Faulted;

		/// <summary>1 when the behaviour tree handled this think, so the state update does not run.</summary>
		public byte BehaviourTreeHandled;

		/// <summary>1 when the think counts as a completed run (its prelude ran), for the fault log's healing.</summary>
		public byte Ran;

		/// <summary>
		/// The tier whose pipeline the think runs (<see cref="BrainTier"/>): the brain's own, written by the prelude. It is
		/// the row's table tier except for a brain that was not running when the LOD pass moved its row (it keeps its tier,
		/// as it always did), which runs its own tier's pipeline as before.
		/// </summary>
		public byte Tier;
	}

	/// <summary>
	/// The state tags: one per <see cref="AIStateKind"/>, so each kind's rows live in their own tables and a state's
	/// system loops over only them. A brain table's signature is the brain components plus one tier tag and one of these.
	/// </summary>
	public static class BrainStateTags
	{
		/// <summary>Tag: <see cref="AIStateKind.None"/>.</summary>
		public struct None { }

		/// <summary>Tag: <see cref="AIStateKind.Idle"/>.</summary>
		public struct Idle { }

		/// <summary>Tag: <see cref="AIStateKind.Wander"/>.</summary>
		public struct Wander { }

		/// <summary>Tag: <see cref="AIStateKind.Patrol"/>.</summary>
		public struct Patrol { }

		/// <summary>Tag: <see cref="AIStateKind.ReturnHome"/>.</summary>
		public struct ReturnHome { }

		/// <summary>Tag: <see cref="AIStateKind.Retreat"/>.</summary>
		public struct Retreat { }

		/// <summary>Tag: <see cref="AIStateKind.Orbit"/>.</summary>
		public struct Orbit { }

		/// <summary>Tag: <see cref="AIStateKind.GetBehind"/>.</summary>
		public struct GetBehind { }

		/// <summary>Tag: <see cref="AIStateKind.SeekShelter"/>.</summary>
		public struct SeekShelter { }

		/// <summary>Tag: <see cref="AIStateKind.Attacking"/>.</summary>
		public struct Attacking { }

		/// <summary>Tag: <see cref="AIStateKind.PetIdle"/>.</summary>
		public struct PetIdle { }

		/// <summary>Tag: <see cref="AIStateKind.Custom"/>.</summary>
		public struct Custom { }

		/// <summary>How many kinds (and tags) there are.</summary>
		public const int Count = (int)AIStateKind.Custom + 1;

		/// <summary><paramref name="signature"/> plus the tag of <paramref name="kind"/>.</summary>
		public static FishMMO.Core.TableSignature With(FishMMO.Core.TableSignature signature, AIStateKind kind)
		{
			switch (kind)
			{
				case AIStateKind.Idle: return signature.With<Idle>();
				case AIStateKind.Wander: return signature.With<Wander>();
				case AIStateKind.Patrol: return signature.With<Patrol>();
				case AIStateKind.ReturnHome: return signature.With<ReturnHome>();
				case AIStateKind.Retreat: return signature.With<Retreat>();
				case AIStateKind.Orbit: return signature.With<Orbit>();
				case AIStateKind.GetBehind: return signature.With<GetBehind>();
				case AIStateKind.SeekShelter: return signature.With<SeekShelter>();
				case AIStateKind.Attacking: return signature.With<Attacking>();
				case AIStateKind.PetIdle: return signature.With<PetIdle>();
				case AIStateKind.Custom: return signature.With<Custom>();
				default: return signature.With<None>();
			}
		}
	}
}
