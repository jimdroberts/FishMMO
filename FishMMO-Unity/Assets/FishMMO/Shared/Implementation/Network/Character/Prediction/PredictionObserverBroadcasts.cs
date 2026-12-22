using FishMMO.Logging;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;
using UnityEngine;
using CompressionLevel = Nucleus.Serializers.CompressionLevel;

namespace FishMMO.Shared
{
	/// <summary>
	/// Tells observers that a character activated an ability, with everything needed to reproduce it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The ability simulation is deterministic — <c>AbilityObject</c> is a plain MonoBehaviour driven
	/// by the tick delta from a seeded RNG — so an observer given the same spawn tuple produces the
	/// same object the server did, and it costs nothing further on the wire for its whole lifetime.
	/// State forwarding is off for every character, so this message (and the spawn payload, for a
	/// late joiner) is the only way an observer ever learns about a cast.
	/// </para>
	/// <para>
	/// <b>Server authored.</b> The client sends intent through its replicate input; the server
	/// validates it, resolves the target itself, and broadcasts what actually happened. Nothing here
	/// is taken from the client on trust — in particular <see cref="TargetObjectID"/> is the server's
	/// own resolution, never a victim the client named.
	/// </para>
	/// <para>
	/// <b>Wire format</b> is the generated serializer, shaped by the field attributes below.
	/// <see cref="SpawnMode"/> decides between the aim and the pose: a Camera spawn carries the aim
	/// origin and the packed aim direction and the observer re-derives the pose with the server's own
	/// formula; every other mode carries the pose itself and no aim at all. The literal <c>4</c> in
	/// those conditions is <c>AbilitySpawnTarget.Camera</c>, which this assembly cannot name (the enum
	/// lives in <c>FishMMO.Abilities</c>). <see cref="TargetObjectID"/> is skipped at <c>0</c>, and the
	/// two ticks travel one as an offset from the other.
	/// </para>
	/// <para>
	/// Sent <b>reliably</b>: a cast is a rare, event-driven message and a lost one used to be a
	/// projectile an observer never saw. The only unreliable use is the second and later per-tick
	/// spawns of a channelled ability, where the first spawn of the channel is reliable and the rest
	/// are one visual each.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct AbilityActivatedBroadcast : IMessage
	{
		/// <summary>The casting character's <c>NetworkSystem.Id</c>.</summary>
		public uint CasterObjectID;

		/// <summary>Ability that was activated.</summary>
		public long AbilityID;

		/// <summary>Deterministic RNG seed the ability object was spawned with.</summary>
		/// <remarks>
		/// The whole reason an observer can reproduce the cast rather than be told about it every
		/// tick. Must match what the server used or the two simulations diverge immediately. It is
		/// also half of the container id (<c>AbilityContainerAllocator</c>), which is why the
		/// destroy message below can name an object by id alone.
		/// <para>
		/// Uncompressed: a full-range RNG value, which packing cannot make smaller.
		/// </para>
		/// </remarks>
		[Compression(CompressionLevel.Uncompressed)]
		public int Seed;

		/// <summary>Replicate tick the ability was spawned on.</summary>
		public uint SpawnTick;

		/// <summary>The server's <c>NetworkLoopManager.Tick</c> at the moment of the spawn.</summary>
		/// <remarks>
		/// <see cref="SpawnTick"/> is in the OWNER's replicate-tick domain, which an observer has no
		/// way to map. This one is in the server's, so an observer can compare it against its
		/// estimate of the current server tick and fast-forward the object by the transit delay —
		/// otherwise every observed projectile starts one network delay behind the server's and
		/// outlives it by the same amount.
		/// <para>
		/// Sent as its difference from <see cref="SpawnTick"/>, so one tick travels whole and the other
		/// as a small difference. The difference is exact at any distance, so two domains that are
		/// genuinely far apart (a client that has just resynchronised, or an unset tick) need no
		/// full-width fallback.
		/// </para>
		/// </remarks>
		[RelativeTo(nameof(SpawnTick))]
		public uint ServerTick;

		/// <summary>The template's <see cref="AbilitySpawnTarget"/>, which decides what else is carried.</summary>
		public byte SpawnMode;

		/// <summary>
		/// The <c>NetworkSystem.Id</c> of the character the server resolved as the target, or 0
		/// (<c>NetworkSystem.UnsetId</c>) when the ability has none.
		/// </summary>
		/// <remarks>Skipped at 0, and read back as 0.</remarks>
		[SkipIfDefault]
		public uint TargetObjectID;

		/// <summary>World-space point the ability was aimed from. <b>Camera mode only.</b></summary>
		/// <remarks>
		/// Sent rather than derived. An observer could compute the caster's eye position, but it
		/// holds that caster interpolated — several hundred milliseconds behind — so deriving it
		/// would place the ability where the caster used to be. A Camera spawn's pose is a pure
		/// function of this and the aim direction, so for that mode the pose itself is omitted.
		/// <para>
		/// Quantized at Nucleus's finest documented accuracy, a step of ten micrometres: at most five
		/// off, which is under half of a float's own step anywhere past 128 m from the origin.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(SpawnMode), (byte)4)]
		[Accuracy(0.00001f)]
		public Vector3 AimOrigin;

		/// <summary>Aim direction, packed by <see cref="AimDirectionCompression"/>. <b>Camera mode only.</b></summary>
		/// <remarks>Uncompressed: an encoded direction fills all 32 bits.</remarks>
		[WriteIf(nameof(SpawnMode), (byte)4)]
		[Compression(CompressionLevel.Uncompressed)]
		public uint PackedAimDirection;

		/// <summary>World position the server spawned the object at. <b>Every mode except Camera.</b></summary>
		/// <remarks>
		/// PointBlank, Forward and Spawner poses come off the caster's motor and spawner transforms,
		/// which an observer holds several hundred milliseconds behind, and a Target pose is the
		/// server's raycast hit, which an observer cannot reproduce against interpolated colliders.
		/// Since the trajectory is a closed form from the spawn pose, a locally resolved pose would
		/// keep the observer's object on a parallel, offset line for its whole life.
		/// <para>Accuracy as for <see cref="AimOrigin"/>.</para>
		/// </remarks>
		[WriteIf(nameof(SpawnMode), (byte)4, Match = WriteIfMatch.None)]
		[Accuracy(0.00001f)]
		public Vector3 SpawnPosition;

		/// <summary>World rotation the server spawned the object with. <b>Every mode except Camera.</b></summary>
		/// <remarks>
		/// Sent at a step of 5e-7 per component, finer than a 64-bit quaternion packing's finest axis
		/// (21 bits over plus or minus 0.7071, a step of about 6.7e-7). A 32-bit packing (ten bits per
		/// axis) was measured at 0.59 degrees of error on a representative cast rotation — half a metre
		/// of visible drift on a 50 m projectile — which is more than a viewer should see even though
		/// hits are resolved on the server and only the visual is at stake. The owner never reads this:
		/// it predicts with its own exact pose.
		/// <para>
		/// Where Camera mode leaves it unsent it reads back as <c>default</c>, all zeros, not
		/// <c>Quaternion.identity</c>; the handler does not read it in that mode.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(SpawnMode), (byte)4, Match = WriteIfMatch.None)]
		[Accuracy(0.0000005f)]
		public Quaternion SpawnRotation;
	}

	/// <summary>
	/// Tells observers that an ability object ended on the server through a collision.
	/// </summary>
	/// <remarks>
	/// Lifetime expiry is deterministic and needs no message; a collision is not. Only the server
	/// and the caster's own client resolve hits — see <c>AbilityObject.ResolvesHitsLocally</c> — so
	/// an observer cannot work out that a collided object ended, and for the caster the statement
	/// corrects a predicted miss. Sent reliably: it is one small message per collision-ended
	/// object, and a lost one is a ghost that flies on for the rest of its life. The container id
	/// is a pure function of (seed, spawn tick) on every peer, so the pair below names the same
	/// object everywhere.
	/// <para>
	/// <b>Only for an end no hit message precedes.</b> A collision that published a hit states the
	/// end inline through <see cref="AbilityObjectHitBroadcast.Ended"/>, because sending both was
	/// two reliable messages for one event. What is left for this message is every OTHER end a
	/// client cannot reproduce: a shield sweeping nearby projectiles
	/// (<c>ShieldInterceptAction</c>), which destroys with observer notification and publishes no
	/// hit, and a pierce chain whose hit message could not yet know the count would run out.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct AbilityObjectDestroyedBroadcast : IMessage
	{
		/// <summary>The casting character's <c>NetworkSystem.Id</c>.</summary>
		public uint CasterObjectID;

		/// <summary>Ability the object belonged to.</summary>
		public long AbilityID;

		/// <summary>Deterministic container id the object lived in (identical on every peer).</summary>
		/// <remarks>
		/// Uncompressed: <c>seed ^ (tick * 1000003)</c> (<c>AbilityContainerAllocator.ComputeContainerId</c>) is full
		/// entropy by construction.
		/// </remarks>
		[Compression(CompressionLevel.Uncompressed)]
		public int ContainerID;

		/// <summary>Object id within the container (identical on every peer).</summary>
		public int ObjectID;
	}

	/// <summary>
	/// Tells observers which body an ability object hit, so they can draw the impact the server
	/// resolved instead of guessing at one.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why an observer is told rather than left to work it out.</b> An ability object's
	/// trajectory is deterministic and every peer agrees on it; its HIT SET is not. The server
	/// resolves hits inside a rewind to the CASTER'S view, and a third-party observer holds every
	/// character interpolated against its own latency — so an observer running the same query
	/// answered a question nobody asked. It could miss a hit the server landed (corrected, by
	/// <see cref="AbilityObjectDestroyedBroadcast"/>) and it could resolve one the server did not,
	/// which nothing corrected: its copy ended early, played its impact effect where nothing had
	/// happened, and — with a fork — carried on down a heading the server never took.
	/// </para>
	/// <para>
	/// <b>What it costs, and why that is less than it looks.</b> An observer's copy is deliberately
	/// run <c>SpectatorInterpolationTicks</c> behind the server's, so it stays consistent with the
	/// interpolated peers it is drawn against — see <c>ComputeObserverFastForwardTicks</c>. That is
	/// 66&#160;ms at the shipped tick rate, and it is a head start this message already holds: for
	/// an observer inside roughly 133&#160;ms round trip the authoritative answer arrives BEFORE
	/// the local guess would have fired. Only observers past that see the impact late, and by
	/// less than their one-way latency rather than by a round trip.
	/// </para>
	/// <para>
	/// <b>Sent to every observer of the caster, the owner included</b>, exactly like
	/// <see cref="AbilityObjectDestroyedBroadcast"/>. The owner predicts its own hits and normally
	/// has this one already, in which case the receiver's per-object hit set makes the message a
	/// no-op — but an owner that MISPREDICTED A MISS had no correction at all before this, and its
	/// impact effect simply never played.
	/// </para>
	/// <para>
	/// Reliable, and for the same reason its sibling is: there is no repeat behind it. A lost hit
	/// message is an impact nobody outside the server ever sees.
	/// </para>
	/// <para>
	/// <b>Wire format</b> is the generated serializer, in two shapes. A <b>deflection</b> carries the
	/// heading and nothing else: the receiver applies it and returns before it looks at the impact
	/// fields. An ordinary <b>impact</b> carries the point, the packed normal (four bytes), the impact
	/// flags and — only when it is not a scenery hit — the victim, and no heading. Every field that belongs to one
	/// shape only carries <c>[WriteIf(nameof(Deflected))]</c> or its <c>false</c> form, which is why
	/// <see cref="Deflected"/> is declared ahead of them; a field the shape does not carry reads back
	/// at its default.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct AbilityObjectHitBroadcast : IMessage
	{
		/// <summary>The casting character's <c>NetworkSystem.Id</c>.</summary>
		public uint CasterObjectID;

		/// <summary>Ability the object belonged to.</summary>
		public long AbilityID;

		/// <summary>Deterministic container id the object lived in (identical on every peer).</summary>
		/// <remarks>Uncompressed: full entropy by construction (<see cref="AbilityObjectDestroyedBroadcast.ContainerID"/>).</remarks>
		[Compression(CompressionLevel.Uncompressed)]
		public int ContainerID;

		/// <summary>Object id within the container (identical on every peer).</summary>
		public int ObjectID;

		/// <summary>
		/// True when the victim TURNED THIS OBJECT AWAY rather than being struck by it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A deflect is a rejected hit: the server ran no OnHit events, spent no hit count and dealt
		/// no damage, but the projectile changed direction — and a trajectory change is the one
		/// thing an observer cannot reproduce on its own, because the buff that caused it is the
		/// DEFENDER's and the observer never resolves hits. One bit is all this flag needs to be:
		/// it says a deflection happened, and nothing more. The new heading does NOT ride on it —
		/// re-deriving the reflection from <see cref="Normal"/> is not safe, because reflecting
		/// twice about the same normal returns the original vector and the caster's own client
		/// receives this message after predicting the deflection itself. The absolute heading
		/// therefore travels separately in <see cref="PackedDeflectHeading"/>, whose remarks carry
		/// the full argument. See <c>DeflectBuffTemplate.ResolveDeflectedHeading</c>.
		/// </para>
		/// <para>
		/// It is also what lets a receiver act on a hit whose VICTIM it cannot resolve. A character
		/// outside this client's streaming budget is not spawned here, so the hit itself must be
		/// dropped — running the OnHit events target-less would fire impact effects for a body that
		/// is really there — but the redirect must not be, or the observer's copy flies on down a
		/// heading the server never took until the destroy message catches up with it.
		/// </para>
		/// <para>
		/// Declared ahead of the impact fields because it decides which of them are sent, and a
		/// controlling field must come first.
		/// </para>
		/// </remarks>
		public bool Deflected;

		/// <summary>
		/// The <c>NetworkSystem.Id</c> of the character that was hit, or 0 (<c>NetworkSystem.UnsetId</c>)
		/// when the hit resolved to scenery.
		/// </summary>
		/// <remarks>
		/// Zero is a real outcome rather than a failure: a projectile is free to end on a wall, and
		/// the OnHit events still run for it with no target character — which is what an authored
		/// impact decal or sound needs.
		/// <para>
		/// Sent on an impact only, and skipped at zero.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(Deflected), false)]
		[SkipIfDefault]
		public uint VictimObjectID;

		/// <summary>World point of impact, measured on the server inside the rewind scope.</summary>
		/// <remarks>
		/// Sent on an impact only, at the finest documented accuracy, as
		/// <see cref="AbilityActivatedBroadcast.AimOrigin"/> is.
		/// </remarks>
		[WriteIf(nameof(Deflected), false)]
		[Accuracy(0.00001f)]
		public Vector3 Point;

		/// <summary>
		/// Surface normal at <see cref="Point"/>, packed by <see cref="EncodeNormal"/>. <b>Not carried on a
		/// deflection.</b> Read and write it through <see cref="Normal"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Four bytes rather than a quantized vector's three components. It is a unit vector and the
		/// only thing a receiver does with it is orient an impact effect (and, off scenery, mirror a
		/// ricochet's heading, which the server's redirect message then states exactly);
		/// <see cref="AimDirectionCompression"/>'s 0.0055&#176; of yaw and 0.0027&#176; of pitch are
		/// three orders of magnitude finer than either needs. The one caller that reasoned FROM a
		/// normal rather than drawing with it — the deflection — does not read this field at all:
		/// the heading it produced is carried absolute in <see cref="PackedDeflectHeading"/>,
		/// resolved on the server before the message was built.
		/// </para>
		/// <para>
		/// Uncompressed, because an encoded direction fills all 32 bits. Sent on an impact only, so a
		/// deflection reads it back as <c>0</c>, which decodes to <c>Vector3.zero</c>.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(Deflected), false)]
		[Compression(CompressionLevel.Uncompressed)]
		public uint PackedNormal;

		/// <summary>
		/// Surface normal at <see cref="Point"/>, through <see cref="PackedNormal"/>. Not sent itself.
		/// </summary>
		/// <remarks>
		/// A degenerate normal, which a cast that begins already overlapping can report as zero,
		/// arrives as zero rather than as the packer's fallback direction, so a receiver tests it the
		/// way the server did (the ricochet's reflection skips a zero normal on every peer alike).
		/// </remarks>
		[NetworkIgnore]
		public Vector3 Normal
		{
			get => DecodeNormal(PackedNormal);
			set => PackedNormal = EncodeNormal(value);
		}

		/// <summary>
		/// The <see cref="PackedNormal"/> word for "no normal": a zero-length or non-finite vector, and
		/// a struct left at its default.
		/// </summary>
		private const uint NoNormal = 0u;

		/// <summary>
		/// Where straight down goes, since <see cref="AimDirectionCompression.Encode"/> writes it as
		/// <c>0</c>, which <see cref="NoNormal"/> takes. Pitch index 0 (a pole) with yaw 1: the packer
		/// pins the yaw of both poles to 0, so it never writes this word itself.
		/// </summary>
		private const uint StraightDown = 1u;

		/// <summary>Packs a hit normal into the word <see cref="PackedNormal"/> carries.</summary>
		/// <param name="normal">The normal. Need not be normalised; zero or non-finite packs as "no normal".</param>
		/// <returns>The packed word.</returns>
		public static uint EncodeNormal(Vector3 normal)
		{
			float sqrMagnitude = normal.sqrMagnitude;
			if (!(sqrMagnitude >= 1e-12f) || float.IsInfinity(sqrMagnitude))
			{
				return NoNormal;
			}
			uint packed = AimDirectionCompression.Encode(normal);
			return packed == NoNormal ? StraightDown : packed;
		}

		/// <summary>Unpacks a word written by <see cref="EncodeNormal"/>.</summary>
		/// <param name="packed">The packed word.</param>
		/// <returns>A unit normal, or <c>Vector3.zero</c> for "no normal".</returns>
		public static Vector3 DecodeNormal(uint packed)
		{
			if (packed == NoNormal)
			{
				return Vector3.zero;
			}
			return AimDirectionCompression.Decode(packed == StraightDown ? 0u : packed);
		}

		/// <summary>
		/// True when an ECA ACTION resolved this impact rather than the object's own sweep.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A hitscan shot and an area blast run their own lag-compensated query and execute the
		/// OnHit chain directly, so they never touch the object's per-body hit set or its hit
		/// count. Their impacts were published by nobody at all until this flag existed, and a
		/// third party watching a gunfight saw beams appear and nothing be hit by them.
		/// </para>
		/// <para>
		/// The flag is what keeps the two kinds apart on the receiver. A swept hit is applied
		/// through the hit set, which is what makes the message a free no-op for an owner that
		/// predicted it; an action impact is applied straight to the OnHit chain, because an area
		/// effect wired to OnTick pulses the same victims repeatedly and the hit set would silence
		/// every pulse after the first. These are sent to observers EXCEPT the owner for the same
		/// reason — with no hit set to absorb it, the owner would play each impact twice.
		/// </para>
		/// <para>
		/// Sent on an impact only, so a deflection reads it back false.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(Deflected), false)]
		public bool DirectImpact;

		/// <summary>
		/// True when the victim's raised shield ATE this object rather than being struck by it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The third outcome of a collision, and until it travelled the receiver could not tell it
		/// from the first. A block is decided by the peer that resolves hits
		/// (<c>AbilityObject.ResolvesHitsLocally</c>), so the server ran NO OnHit chain for it — it
		/// destroyed the object and played its destroy events and nothing else. The message it sent
		/// was an ordinary impact, and every observer, the blocker's own client included, ran the
		/// ability's entire OnHit chain off the back of it: impact effects for a shot that never
		/// landed, <c>AbilityRicochetHitAction</c> redirecting a copy off a hit the server rejected, and
		/// RNG draws the server never made (<c>AbilityObject</c>'s parity contract).
		/// </para>
		/// <para>
		/// It is the block counterpart of <see cref="Deflected"/>, and the two are exclusive: a
		/// deflect gives the projectile BACK on a new heading, a block consumes it. So this carries
		/// no heading — the object ended — and rides the ordinary impact shape, because the point
		/// and the normal are the shield's and the destroy chain draws the shield impact from them.
		/// </para>
		/// <para>
		/// Sent on an impact only, so a deflection reads it back false.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(Deflected), false)]
		public bool Blocked;

		/// <summary>
		/// True when this hit ENDED the object on the server, so no separate destroy follows.
		/// </summary>
		/// <remarks>
		/// <para>
		/// One collision used to produce two reliable messages describing it: this one, and an
		/// <see cref="AbilityObjectDestroyedBroadcast"/> naming the same caster, ability, container
		/// and object. Every shipped ability carries <c>HitCount 1</c>, so the second was in
		/// practice always implied by the first — ~15-20 bytes and a second reliable slot per
		/// collision-ended object per observer, for one bit of information.
		/// </para>
		/// <para>
		/// <b>Stated, never inferred.</b> An observer must not spend <c>HitCount</c> itself — its
		/// copy is told about the hits the server resolved and never about the ones the server
		/// declined, so counting locally ends the copy early. That argument is against INFERRING
		/// the end, not against the server saying so inline, which is what this is.
		/// </para>
		/// <para>
		/// Set only where the end is certain at the moment the message is WRITTEN, which is before
		/// the OnHit chain runs (see <c>AbilityObject.ApplyHit</c>: a destroyed object cannot
		/// publish, because destruction nulls its ability and caster). A chain that can PIERCE —
		/// one carrying an <c>AbilityHitCountAction</c> — may cancel the decrement this hit would
		/// otherwise apply, so for those the standalone destroy still travels. See
		/// <c>AbilityObject.HitEndsObject</c>.
		/// </para>
		/// <para>
		/// The standalone <see cref="AbilityObjectDestroyedBroadcast"/> remains for every end that
		/// no hit message precedes: a shield sweeping nearby projectiles
		/// (<c>ShieldInterceptAction</c>) destroys with observer notification and publishes no hit
		/// at all.
		/// </para>
		/// <para>
		/// Sent on an impact only, so a deflection reads it back false.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(Deflected), false)]
		public bool Ended;

		/// <summary>
		/// The heading the object left on after a deflection, packed by
		/// <see cref="AimDirectionCompression"/>. Meaningless unless <see cref="Deflected"/> is set.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>An ABSOLUTE heading, not an instruction to mirror.</b> A receiver that recomputed the
		/// reflection from <see cref="Normal"/> would be correct exactly once: reflecting twice about
		/// the same normal returns the original vector, so the caster's own client — which predicts
		/// its deflections and then receives this message like everybody else — would turn the
		/// object straight back at the defender it had just been turned away from. Applying an
		/// absolute heading is idempotent, which is what makes the message safe to send to the peer
		/// that already worked it out.
		/// </para>
		/// <para>
		/// Four bytes, on a message sent once per body per object, and it also removes the
		/// receiver's need to know anything about WHY the object turned — a future deflection that
		/// is not a simple mirror needs no wire change.
		/// </para>
		/// <para>
		/// Sent on a deflection only, so every value that reaches the wire is a full-entropy
		/// <see cref="AimDirectionCompression"/> word, and uncompressed for that reason.
		/// </para>
		/// </remarks>
		[WriteIf(nameof(Deflected))]
		[Compression(CompressionLevel.Uncompressed)]
		public uint PackedDeflectHeading;
	}

	/// <summary>
	/// Tells observers that an ability object's OnHit chain turned it onto a new heading — the
	/// fork case, where the hit was accepted and its events redirected the survivor.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The deflect redirect rides <see cref="AbilityObjectHitBroadcast"/> because a deflection IS
	/// the whole outcome; a fork's redirect happens INSIDE the OnHit events, after that message
	/// has already gone (it is deliberately sent before the events so a hit is reported even when
	/// an authored action destroys the object handling it). So the post-chain heading travels as
	/// its own message, on the same reliable ordered channel, and therefore always lands after
	/// the hit it belongs to.
	/// </para>
	/// <para>
	/// <b>An ABSOLUTE heading, for the same reason the deflect's is.</b> A peer that ran the fork
	/// itself — the owner predicting with its reconciled RNG, or an observer that resolved the hit
	/// locally — already holds this exact heading and applies the message as a no-op (the receiver
	/// compares before re-anchoring, because <c>Redirect</c> resets the trajectory leg). The peer
	/// this exists for is the one that could NOT resolve the victim: it dropped the hit, skipped
	/// the fork's RNG draw, and without this flew the old line until the destroy caught up —
	/// re-deriving the heading there was impossible by construction, its generator having missed
	/// the draw.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct AbilityObjectRedirectBroadcast : IMessage
	{
		/// <summary>The casting character's <c>NetworkSystem.Id</c>.</summary>
		public uint CasterObjectID;

		/// <summary>Ability the object belongs to.</summary>
		public long AbilityID;

		/// <summary>Deterministic container id the object lives in (identical on every peer).</summary>
		/// <remarks>Uncompressed: full entropy by construction (<see cref="AbilityObjectDestroyedBroadcast.ContainerID"/>).</remarks>
		[Compression(CompressionLevel.Uncompressed)]
		public int ContainerID;

		/// <summary>Object id within the container (identical on every peer).</summary>
		public int ObjectID;

		/// <summary>The heading the object left on, packed by <see cref="AimDirectionCompression"/>.</summary>
		/// <remarks>
		/// Uncompressed: this message is only sent when a fork actually turned the object, so it is always
		/// a real encoded direction, which fills all 32 bits.
		/// </remarks>
		[Compression(CompressionLevel.Uncompressed)]
		public uint PackedHeading;

		/// <summary>Server tick the turn happened on.</summary>
		/// <remarks>
		/// <c>AbilityObject.Redirect</c> resets the trajectory leg to zero elapsed ticks, and the
		/// closed-form pose reads that counter — so a receiver applying this message without
		/// advancing it restarts the new leg from the corner at the moment of ARRIVAL, and its
		/// copy trails the server's by the transit delay for the rest of the object's life. The
		/// receiver subtracts its own render lag the same way every other observer clock does; see
		/// <c>AbilityController.ComputeObserverFastForwardTicks</c>.
		/// </remarks>
		public uint ServerTick;
	}

	/// <summary>Bits of the movement mode observers draw (<see cref="CharacterMotorPoseComponent.MovementMode"/>).</summary>
	public static class MovementModeBits
	{
		public const byte Swimming = 1;
		public const byte Climbing = 2;
		public const byte Flying = 4;
		/// <summary>
		/// Not a movement mode: hidden by <c>/gm invis</c> (<see cref="GameMasterInvisibility"/>). Only the owner and staff
		/// observe a hidden character, so only they receive it, and they draw the model half see-through.
		/// </summary>
		public const byte Hidden = 8;
	}
}
