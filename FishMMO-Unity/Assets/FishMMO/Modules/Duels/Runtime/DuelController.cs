using System;
using Nucleus.Components;
using Nucleus.Connections;
using DuelControllerComponentFlags = FishMMO.Shared.DuelControllerComponent.DuelControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// A player's duel state (issue #250), which its component carries to the player alone: the duel now being fought
	/// (<see cref="LiveDuelID"/>) and the duel record (rating, wins, losses, draws) the character sheet shows. The server
	/// writes it (<c>DuelSystem</c>); the duel HUD subscribes to <see cref="OnDuelLive"/> and <see cref="OnRecordChanged"/>.
	/// </summary>
	/// <remarks>
	/// Was the live and record messages: the countdown's end and the record are state the player holds, so they are members,
	/// and a record that arrives with the character is the opening value rather than a message of its own. The start, the
	/// invitation and the end of a duel stay messages: each is a one-off with more to say than a value.
	/// </remarks>
	public class DuelController : CharacterPart<DuelControllerComponent>
	{
		/// <summary>The duel being fought (past its countdown), or 0 for none.</summary>
		private long liveDuelID;

		/// <summary>The duel rating, or 0 until the record has been read.</summary>
		private int rating;

		private int wins;
		private int losses;
		private int draws;

		/// <summary>The duel being fought (past its countdown), or 0 for none.</summary>
		public long LiveDuelID => liveDuelID;

		/// <summary>Whether the record has been read (a rating is never below 100 once it has).</summary>
		public bool HasRecord => rating > 0;

		/// <summary>The duel rating (Elo); 0 until the record has been read.</summary>
		public int Rating => rating;

		/// <summary>Duels won.</summary>
		public int Wins => wins;

		/// <summary>Duels lost.</summary>
		public int Losses => losses;

		/// <summary>Duels drawn.</summary>
		public int Draws => draws;

		/// <summary>Client: what the last duel did to the rating; 0 for the record the character arrived with.</summary>
		public int RatingChange { get; private set; }

		/// <summary>Client (owner): the countdown of a duel is over, and it is fought. The duel's ID.</summary>
		public event Action<long> OnDuelLive;

		/// <summary>
		/// Client (owner): the record arrived or moved. True when a duel moved it (<see cref="RatingChange"/> is then what
		/// that duel did); false for the record the character arrived with.
		/// </summary>
		public event Action<bool> OnRecordChanged;

		/// <summary>
		/// Server: the opening values, which the spawn carried. The character forwards its server start, after this part's
		/// own system has started; a record read before it is written here.
		/// </summary>
		public override void OnStartServer()
		{
			WriteState();
		}

		/// <summary>Server: the duel this player now fights, past its countdown; 0 when it ends.</summary>
		/// <param name="duelID">The duel, or 0 for none.</param>
		public void SetLiveDuel(long duelID)
		{
			liveDuelID = duelID;
			WriteState();
		}

		/// <summary>Server: the player's duel record as the database holds it.</summary>
		public void SetRecord(int rating, int wins, int losses, int draws)
		{
			this.rating = rating;
			this.wins = wins;
			this.losses = losses;
			this.draws = draws;
			WriteState();
		}

		/// <summary>Server: writes the duel state to the component, which carries it to the player.</summary>
		private void WriteState()
		{
			DuelControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.LiveDuelID.Value = liveDuelID;
			component.Rating.Value = rating;
			component.Wins.Value = wins;
			component.Losses.Value = losses;
			component.Draws.Value = draws;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also installs the state the spawn carried at once: its
		/// values arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadRecord(isChange: false);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reacts to the duel state arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a
		/// change the server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			DuelControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			bool isFullApply = memberFlags == ulong.MaxValue;
			const ulong recordFlags = (ulong)(DuelControllerComponentFlags.Rating | DuelControllerComponentFlags.Wins | DuelControllerComponentFlags.Losses | DuelControllerComponentFlags.Draws);
			if (isFullApply || (memberFlags & recordFlags) != 0)
			{
				ReadRecord(isChange: !isFullApply);
			}

			// A spawn mid-duel is not one: leaving the duel's scene forfeits it.
			if (!isFullApply && (memberFlags & (ulong)DuelControllerComponentFlags.LiveDuelID) != 0)
			{
				liveDuelID = component.LiveDuelID.Value;
				if (liveDuelID != 0)
				{
					OnDuelLive?.Invoke(liveDuelID);
				}
			}
		}

		/// <summary>
		/// Installs the record the component carries and raises <see cref="OnRecordChanged"/>. A change to a record already
		/// held is a duel's result; the first record held is the one the character arrived with.
		/// </summary>
		/// <param name="isChange">True for a change the server made after the spawn.</param>
		private void ReadRecord(bool isChange)
		{
			DuelControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			int previous = rating;
			rating = component.Rating.Value;
			wins = component.Wins.Value;
			losses = component.Losses.Value;
			draws = component.Draws.Value;
			bool afterDuel = isChange && previous > 0;
			RatingChange = afterDuel ? rating - previous : 0;
			OnRecordChanged?.Invoke(afterDuel);
		}

		/// <summary>Forgets the duel state, for reuse from the pool.</summary>
		/// <param name="asServer">Whether the reset is performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			liveDuelID = 0;
			rating = 0;
			wins = 0;
			losses = 0;
			draws = 0;
			RatingChange = 0;
		}
	}

	/// <summary>
	/// A player's duel state (<see cref="DuelController"/>): what the live and record messages carried. The server writes it;
	/// only the player receives it, as only the player was sent them.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class DuelControllerComponent : NetworkComponent, IMemberWriteValidator<long>, IMemberWriteValidator<int>
	{
		/// <summary>The duel being fought (past its countdown), or 0 for none.</summary>
		public readonly NetworkMember<long> LiveDuelID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The duel rating, or 0 until the record has been read.</summary>
		public readonly NetworkMember<int> Rating = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Duels won.</summary>
		public readonly NetworkMember<int> Wins = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Duels lost.</summary>
		public readonly NetworkMember<int> Losses = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Duels drawn.</summary>
		public readonly NetworkMember<int> Draws = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
