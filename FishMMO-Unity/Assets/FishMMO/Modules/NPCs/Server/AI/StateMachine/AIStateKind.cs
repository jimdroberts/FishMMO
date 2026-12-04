namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// What an AI state does, as data: the kind a brain row's <see cref="BrainState"/> carries and the state tag its
	/// table holds (<see cref="BrainStateTags"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The <see cref="BaseAIState"/> asset is still the tuning (unchanged on disk); the kind says which logic runs it. A
	/// kind from <see cref="Idle"/> to <see cref="SeekShelter"/> is ported: its Enter, Exit and update are static
	/// functions over the brain's components (<c>StateMachine/Movement</c>), dispatched by kind with no virtual call; so is
	/// <see cref="Attacking"/>, by variant (<c>StateMachine/Attacking</c>). The rest still run their asset's virtual
	/// methods through the adapter (<see cref="AIStateDispatch"/>) until they are ported.
	/// </para>
	/// <para>
	/// A kind is the exact type of the asset: a subclass of a ported state is <see cref="Custom"/>, so overrides it makes
	/// still run (see <see cref="AIStateRegistry.ResolveKind"/>). New kinds go before <see cref="Custom"/>, and each needs a
	/// tag in <see cref="BrainStateTags"/>.
	/// </para>
	/// </remarks>
	public enum AIStateKind : byte
	{
		/// <summary>No state yet (before the first transition, or after the pool reset).</summary>
		None = 0,

		/// <summary><see cref="IdleState"/>: stand, watch the look target, then drift into a movement state.</summary>
		Idle = 1,

		/// <summary><see cref="WanderState"/>: random points around home.</summary>
		Wander = 2,

		/// <summary><see cref="PatrolState"/>: the waypoint ring.</summary>
		Patrol = 3,

		/// <summary><see cref="ReturnHomeState"/>: walk (or warp) home; an evade when a leash sent it.</summary>
		ReturnHome = 4,

		/// <summary><see cref="RetreatState"/>: back away from the target until safe, cornered or out of patience.</summary>
		Retreat = 5,

		/// <summary><see cref="OrbitState"/>: circle the target, then rejoin the fight.</summary>
		Orbit = 6,

		/// <summary><see cref="GetBehindState"/>: flank to the target's back, then rejoin the fight.</summary>
		GetBehind = 7,

		/// <summary><see cref="SeekShelterState"/>: walk into the nearest cover and wait out the weather.</summary>
		SeekShelter = 8,

		/// <summary>
		/// The attacking family (<see cref="BaseAttackingState"/> and every subclass, module ones included); which one is
		/// the row's <see cref="BrainState.Variant"/> (<see cref="AIAttackVariant"/>). Ported: the built-in variants run
		/// <see cref="AttackingStateLogic"/>; a module's variant runs the hooks its module registers.
		/// </summary>
		Attacking = 9,

		/// <summary>The Pets module's idle-and-follow state. Runs through the adapter until ported.</summary>
		PetIdle = 10,

		/// <summary>Any other state, including a subclass of a ported one. Runs through the adapter.</summary>
		Custom = 11,
	}

	/// <summary>
	/// Which attacking state an <see cref="AIStateKind.Attacking"/> row runs: the variant byte of its
	/// <see cref="BrainState"/>. Set from the asset's <see cref="BaseAIState.StateVariant"/>.
	/// </summary>
	public enum AIAttackVariant : byte
	{
		/// <summary><see cref="BaseAttackingState"/> itself, or a subclass with no variant of its own.</summary>
		Base = 0,

		/// <summary><see cref="MeleeAttackingState"/>.</summary>
		Melee = 1,

		/// <summary><see cref="RangedAttackingState"/>.</summary>
		Ranged = 2,

		/// <summary><see cref="CasterAttackingState"/>.</summary>
		Caster = 3,

		/// <summary><see cref="RogueAttackingState"/>.</summary>
		Rogue = 4,

		/// <summary><see cref="DefenderAttackingState"/>.</summary>
		Defender = 5,

		/// <summary><see cref="TownGuardAttackingState"/>.</summary>
		TownGuard = 6,

		/// <summary><see cref="HealerAttackingState"/>.</summary>
		Healer = 7,

		/// <summary><see cref="TownsfolkFleeState"/>.</summary>
		TownsfolkFlee = 8,

		/// <summary>The Pets module's attacking state.</summary>
		PetAttacking = 9,

		/// <summary>The Wildlife module's flee state.</summary>
		WildlifeFlee = 10,
	}
}
