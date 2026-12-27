namespace FishMMO.Shared
{
	/// <summary>
	/// <see cref="CharacterBody"/>'s clip bookkeeping without the body: which clips it blends, how heavily and how far into
	/// each, stepped from the same motion and the same acted-out casts, with no model, no graph and no allocation. What the
	/// server runs per tick to know what each observer's body is showing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>A twin, pinned to the body by a test.</b> The weights ease, the stride is stepped, the one-shots count up and the
	/// arms layer envelopes exactly as <see cref="CharacterBody.Pose"/> does, with the body's own constants and its own
	/// gait and air splits (<see cref="CharacterBody.Gait"/>, <see cref="CharacterBody.AirShares"/>).
	/// <c>HitPoseTwinTests</c> drives this and a real body with the same motion and requires the same key from both, so a
	/// change to one that is not made to the other fails there rather than in a fight.
	/// </para>
	/// <para>
	/// <b>What it is fed, and what both peers hold of it</b> (derive, don't send):
	/// <list type="bullet">
	/// <item>Velocity: the body measures it from how far the model moved; the server from how far the recorded position
	/// moved between ticks. Both smooth it at the body's rate.</item>
	/// <item>Grounded: the server tells observers when a player's motor stands, and both probe the ground under its feet
	/// (<see cref="ObservedMotion.GroundProbeHeight"/>) when it does not; every NPC stands.</item>
	/// <item>Swimming, climbing, riding, death: what the server already tells observers (the movement-mode broadcast, the
	/// mount buff, the death flag). These poses are not covered (the figure is lifted, tilted or seated past its clips), so
	/// the key reads unknown and the whole body decides.</item>
	/// <item>Crouching: never, for someone else: no observer is told, so no observer draws it.</item>
	/// <item>Swings, casts, guards, rolls and parries: the cast broadcast every observer acts out on the tick it names
	/// (<c>AbilityController.ActOut</c>); the server notes the same action on the same tick.</item>
	/// </list>
	/// </para>
	/// <para>
	/// <b>What cannot agree exactly.</b> Free-running clips (the idle's breathing) and the stride start where each peer
	/// first saw the character; the stride is re-anchored every time the character comes to a stop (both sides zero it once
	/// the legs carry no weight), the idle never is. Which hand an observer punches with alternates from the first punch it
	/// saw, so the server tests both (<see cref="HitPoseKey.ArmsAlternate"/>) unless told the side is known.
	/// </para>
	/// <para>
	/// <b>One implementation.</b> The bookkeeping itself is <see cref="HitPoseTwinRules"/>, over a
	/// <see cref="HitPoseTwin"/> and a row of <see cref="HitPoseLanes"/>: this class holds one twin in managed memory (the
	/// gate test, a recording with batching off), and the server's recording pass steps the same rules over its native
	/// rows on the job workers (<see cref="HitPoseRows"/>).
	/// </para>
	/// </remarks>
	public sealed class HitPoseModel
	{
		/// <summary>The share of the blend in uncovered states (swim, climb, sit, ride, death) past which the key reads unknown.</summary>
		public const float UncoveredShare = 0.05f;

		/// <summary>The per-input numbers (<see cref="HitPoseLanes"/>).</summary>
		private readonly float[] lanes = new float[HitPoseLanes.Stride];

		/// <summary>Everything else (<see cref="HitPoseTwin"/>).</summary>
		private HitPoseTwin twin = HitPoseTwin.Initial;

		/// <summary>
		/// True when which hand a punch is thrown with is known to match the viewer's (a test, or a body this model mirrors
		/// from its start); false on the server, where each observer alternates from its own first punch.
		/// </summary>
		public bool PunchSideKnown
		{
			get => twin.PunchSideKnown != 0;
			set => twin.PunchSideKnown = value ? (byte)1 : (byte)0;
		}

		/// <summary>The key for the pose after the last <see cref="Step"/>.</summary>
		public HitPoseKey Key => twin.Key;

		/// <summary>True once <see cref="Configure"/> has read a set.</summary>
		public bool IsConfigured => twin.Configured != 0;

		/// <summary>Reads the clip lengths, which clips the model has, and its gait speeds from a baked set; then resets.</summary>
		public void Configure(HitboxTrackSet set)
		{
			var view = new HitPoseArrayLanes { Values = lanes };
			HitPoseTwinRules.Configure(ref twin, ref view, set);
		}

		/// <summary>Stands it still at idle, nothing in hand: a fresh body, or one seen again after a gap.</summary>
		public void Reset()
		{
			var view = new HitPoseArrayLanes { Values = lanes };
			HitPoseTwinRules.Reset(ref twin, ref view);
		}

		/// <summary>Applies one acted-out cast, as <c>AbilityController.ActOut</c> tells the body.</summary>
		public void Act(HitPoseAction action)
		{
			var view = new HitPoseArrayLanes { Values = lanes };
			HitPoseTwinRules.Act(ref twin, ref view, action);
		}

		/// <summary>
		/// One step of the character's motion, as <see cref="CharacterBody.Pose"/> takes one frame of it, then the graph's
		/// own advance of every free-running clip; <see cref="Key"/> is the pose after it.
		/// </summary>
		/// <param name="motion">The motion: velocity, footing, water, ladder (StillWater is not read).</param>
		/// <param name="isDead">Dead (the death flag).</param>
		/// <param name="isRiding">Astride a mount.</param>
		/// <param name="deltaTime">Seconds stepped.</param>
		public void Step(in CharacterMotion motion, bool isDead, bool isRiding, float deltaTime)
		{
			if (twin.Configured == 0 || deltaTime <= 0f)
			{
				return;
			}
			var view = new HitPoseArrayLanes { Values = lanes };
			HitPoseRates rates = HitPoseRates.For(deltaTime);
			HitPoseTwinRules.Step(ref twin, ref view, in motion, isDead, isRiding, in rates);
		}
	}
}
