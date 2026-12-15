using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces.Actions;

namespace FishMMO.Database.Npgsql.Services.Interfaces
{
	/// <summary>
	/// Service interface for managing character entities in the database.
	/// Handles core character operations including creation, retrieval, updates, and deletion.
	/// </summary>
	/// <remarks>
	/// <para>
	/// All write operations (Create*, Persist*, Delete*, Set*, Update*) in this service use execution strategies
	/// to ensure transient database failures are automatically retried according to the retry policy configured
	/// on the DbContext. This is critical because ExecuteSqlRawAsync and SaveChangesAsync do not
	/// automatically retry on transient failures without an execution strategy wrapper.
	/// BaseService provides execution wrappers for retry and centralized exception mapping;
	/// explicit transactions are used only when a write requires multiple database statements.
	/// </para>
	/// <para>
	/// All methods return <see cref="DatabaseResult"/> or <see cref="DatabaseResult{T}"/> to provide
	/// structured error information through the DatabaseException system, helping distinguish between:
	/// - Validation failures (invalid parameters)
	/// - Business rule violations (name already exists)
	/// - Database errors (connection issues, constraint violations, timeouts)
	/// - Entity not found errors
	/// - Unexpected runtime errors
	/// </para>
	/// <para>
	/// Write operations prefer single-statement SQL (UPDATE/INSERT/DELETE, UPSERT/CTEs) to preserve atomicity
	/// and avoid race conditions when multiple servers or clients modify data simultaneously. When more than
	/// one database statement is unavoidable, the implementation uses an explicit transaction wrapper.
	/// </para>
	/// </remarks>
	public interface ICharacterService :
		ICountByKeyAction<string>,
		IDeleteByKeyVersionedAction<long>,
		IFetchByKeyAction<long, CharacterData?>,
		IFetchByKeyAction<string, CharacterData?>,
		IFetchManyByKeyAction<string, CharacterData>,
		IPersistAction<CharacterData>
	{
		/// <summary>
		/// Creates a new character in the database.
		/// </summary>
		/// <param name="characterData">The character data to create.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult{T}"/> containing the newly inserted character ID on success,
		/// or a failure with <see cref="DatabaseErrorCodes.AlreadyExists"/> if the name is taken,
		/// <see cref="DatabaseErrorCodes.ValidationError"/> for invalid input,
		/// or <see cref="DatabaseErrorCodes.DatabaseError"/> for unexpected failures.
		/// </returns>
		/// <remarks>
		/// Uses a single-statement SQL insert (CTE-based) with execution strategy wrapping
		/// to ensure transient database failures are automatically retried.
		/// Character names are stored with a lowercase version for case-insensitive uniqueness.
		/// </remarks>
		Task<DatabaseResult<long>> CreateCharacterAsync(CharacterData characterData, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches a character by name with an optional selected filter.
		/// </summary>
		/// <param name="characterName">The character name.</param>
		/// <param name="selected">If provided, filters by the selected status.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult{T}"/> containing the character data, or null if not found.
		/// </returns>
		/// <summary>
		/// Resolves display names for a set of character IDs in one query.
		/// </summary>
		/// <remarks>
		/// For labelling rows in lists shown to other players — the dungeon finder's instance
		/// list, principally. Projects to ID and name only, and is bounded internally as well as
		/// by its caller, because it answers a request a client controls the timing of.
		/// <para>
		/// IDs that do not resolve are simply absent from the result rather than being reported;
		/// a caller showing a list has to cope with a missing name anyway, since a character can
		/// be deleted between the list being built and the names being read.
		/// </para>
		/// </remarks>
		/// <param name="characterIds">Characters to resolve. Duplicates and non-positive IDs are ignored.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>One entry per resolved character, in no particular order.</returns>
		Task<DatabaseResult<IReadOnlyList<CharacterNameData>>> FetchNamesAsync(
			IReadOnlyList<long> characterIds,
			CancellationToken cancellationToken = default);

		Task<DatabaseResult<CharacterData?>> FetchAsync(string characterName, bool? selected, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches a character by account name. Returns the first matching character.
		/// </summary>
		/// <param name="accountName">The account name.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult{T}"/> containing the character data, or null if not found.
		/// </returns>
		Task<DatabaseResult<CharacterData?>> FetchByAccountAsync(string accountName, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches a character by account name with an optional selected filter.
		/// </summary>
		/// <param name="accountName">The account name.</param>
		/// <param name="selected">If provided, filters by the selected status.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult{T}"/> containing the character data, or null if not found.
		/// </returns>
		Task<DatabaseResult<CharacterData?>> FetchByAccountAsync(string accountName, bool? selected, CancellationToken cancellationToken = default);

		/// <summary>
		/// Sets the selected character for an account atomically. Deselects all other characters for the account.
		/// </summary>
		/// <param name="account">The account name.</param>
		/// <param name="characterId">The character ID to select.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult"/> indicating success or containing a <see cref="DatabaseException"/> on failure.
		/// </returns>
		/// <remarks>
		/// Uses a single atomic UPDATE with conditional logic: SET selected = (id = characterId).
		/// This ensures all characters for the account are updated in one operation without race conditions.
		/// Execution strategy wrapping ensures transient database failures are automatically retried.
		/// </remarks>

		/// <summary>
		/// Restores a soft-deleted character.
		/// </summary>
		/// <remarks>
		/// Restoring is not the inverse of deleting. With the login server's <c>KeepDeleteData</c>
		/// on (the shipped setting) deletion leaves the sub-entity rows alone and a restore brings
		/// the whole character back. With it off, deletion hard-deletes the items and tombstones
		/// every other sub-entity row at version <c>long.MaxValue</c>; that data was not kept, and
		/// this method REMOVES those tombstones in the same transaction as the restore. Left in
		/// place they would outrank every later save of those keys, so the restored character's
		/// attributes, buffs, abilities and pets would never be written again and its hotkeys
		/// would fail with STALE_STATE. Tombstones written during play carry their own small
		/// versions and are not touched.
		/// It fails when the name has been taken in the meantime, because
		/// <c>ix_characters_name_lowercase</c> is unique and the row cannot come back under a
		/// name somebody else now holds.
		/// </remarks>
		/// <param name="characterId">The character to restore.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult> RestoreAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches one character in the operator projection, deleted rows included.
		/// </summary>
		/// <remarks>
		/// Unlike every game-facing fetch this does not filter deleted rows out: the whole
		/// point of an operator view is to see the row that a player can no longer see.
		/// </remarks>
		/// <param name="characterId">The character to fetch.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult<CharacterAdminData>> FetchAdminAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Searches characters for an operator, by character name or account name.
		/// </summary>
		/// <remarks>
		/// The match is a case-insensitive prefix on <c>name_lowercase</c> or on the account
		/// name. A prefix, not a contains: <c>name_lowercase</c> carries a unique index that a
		/// prefix can use and a leading wildcard cannot, so a shard with a million characters
		/// still answers from the index.
		/// </remarks>
		/// <param name="query">Name prefix, or null for everything.</param>
		/// <param name="includeDeleted">Whether soft-deleted rows are included.</param>
		/// <param name="online">Filter by lease state, or null for either.</param>
		/// <param name="page">1-based page number.</param>
		/// <param name="pageSize">Rows per page. Clamped to a sane maximum.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <summary>
		/// Applies an operator's edit to a character's stored row.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Refuses any character holding a live session lease, re-checked inside the write so
		/// that a server claiming the character between the operator's read and this call
		/// loses rather than interleaves. A leased character's row is not authoritative: the
		/// persistence pass writes the owning server's memory over it.
		/// </para>
		/// <para>
		/// Only the fields set on <paramref name="edit"/> are written, and the row version is
		/// bumped so that a racing save fails its own <c>version &lt;</c> guard.
		/// </para>
		/// </remarks>
		/// <param name="characterId">The character to edit.</param>
		/// <param name="edit">The fields to change. Nulls are left alone.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult> UpdateAdminAsync(long characterId, CharacterAdminEdit edit, CancellationToken cancellationToken = default);

		/// <summary>
		/// Every character on one account, in the operator projection.
		/// </summary>
		/// <remarks>
		/// An exact match on the account, not a prefix search filtered afterwards. Reusing the
		/// search for this looked equivalent and is not: its match is a prefix, so another
		/// account whose name merely starts the same way shares the result set, and on a page
		/// boundary that pushes the account's own characters out of the page entirely. An
		/// account detail page that quietly omits characters is worse than one that fails.
		/// </remarks>
		/// <param name="accountName">The owning account.</param>
		/// <param name="includeDeleted">Whether soft-deleted characters are included.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult<IReadOnlyList<CharacterAdminData>>> FetchAdminByAccountAsync(
			string accountName,
			bool includeDeleted,
			CancellationToken cancellationToken = default);

		Task<DatabaseResult<CharacterAdminPage>> SearchAdminAsync(
			string query,
			bool includeDeleted,
			bool? online,
			int page,
			int pageSize,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Renames a character.
		/// </summary>
		/// <remarks>
		/// Only <c>name</c> is written: <c>name_lowercase</c> is a generated column
		/// (<c>lower(name)</c>) and carries the unique index, so the database enforces
		/// case-insensitive uniqueness without this method having to check for it first. A
		/// collision surfaces as a unique violation rather than a lost update.
		/// </remarks>
		/// <remarks>
		/// A deleted character can be renamed. Its row still occupies the name in the unique
		/// index, so renaming it is both how an operator frees that name and the only way to
		/// restore a character whose name was taken while it was gone.
		/// </remarks>
		/// <param name="characterId">The character to rename.</param>
		/// <param name="newName">The new name. Validated against the shared character-name rules.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult> RenameAsync(long characterId, string newName, CancellationToken cancellationToken = default);

		Task<DatabaseResult> SetSelectedAsync(string account, long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Returns the account's character that currently holds a session, if any.
		/// </summary>
		/// <remarks>
		/// Unlike <see cref="AnyOnlineAsync"/> this counts combat-logout bodies as well, because
		/// the caller needs to know a body exists in order to refuse switching away from it. An
		/// account may only ever have one character in the world, so at most one row matches.
		/// </remarks>
		/// <param name="account">Account to inspect.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The in-world character, or <c>null</c> when the account has none.</returns>
		Task<DatabaseResult<CharacterData?>> FetchInWorldCharacterAsync(string account, CancellationToken cancellationToken = default);

		/// <summary>
		/// Counts the characters in the world by the live claims their scene servers hold, which is who is actually taking
		/// up a seat right now: a claim is taken as a character starts to load in and handed back when it has left.
		/// </summary>
		/// <remarks>
		/// A scene server's own reported count is as old as its last pulse, so a router that sends players by it alone keeps
		/// sending them to a scene that filled up since. A claim whose lease has lapsed belongs to a server that stopped and
		/// is not counted.
		/// <para>
		/// The characters named in <paramref name="listedCharacterIds"/> come back on rows of their own, so a caller that is
		/// already holding a seat for each can see which have arrived and never counts one twice.
		/// </para>
		/// </remarks>
		/// <param name="listedCharacterIds">Characters to report one by one. May be empty.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// One row per scene server and open-world scene row (<c>SceneID</c>, 0 for characters inside a private instance),
		/// with <c>CharacterID</c> 0 and how many are there; and one row for each listed character that holds a live claim.
		/// </returns>
		Task<DatabaseResult<IReadOnlyList<(long SceneServerID, long SceneID, long CharacterID, int Count)>>> FetchClaimedSeatsAsync(IReadOnlyCollection<long> listedCharacterIds, CancellationToken cancellationToken = default);

		/// <summary>
		/// Frees every claim a scene server's previous run left behind, and the combat-logout mark of each character freed.
		/// </summary>
		/// <remarks>
		/// For a scene server to call as it registers, before it claims anybody. A run that ended without its shutdown flush
		/// (a crash, a kill) leaves its characters claimed until their leases lapse, and for those two minutes no server can
		/// let them in. The starting server is the same owner, so any claim under its id is its dead predecessor's. The
		/// combat-logout mark says a body stands on that server, and the body went with the process.
		/// </remarks>
		/// <param name="ownerServerId">The scene server that is starting.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>How many characters were freed.</returns>
		Task<DatabaseResult<int>> ReleaseAllByOwnerAsync(long ownerServerId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Clears the combat-logout flag on a character.
		/// </summary>
		/// <remarks>
		/// Used when the scene server that held a character's body is judged to be gone, so the
		/// character is no longer waiting for a body that will never be handed back.
		/// </remarks>
		/// <param name="characterId">Character to clear.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult> ClearCombatLoggedAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Mutes one character in chat, leaving the account's other characters able to talk.
		/// </summary>
		/// <remarks>
		/// Replaces any mute already on the character. Not version-gated and not refused while a
		/// session lease is live: the save path's UPDATE never names the mute columns, so a mute
		/// written under a live session is not overwritten by the next save, and refusing it would
		/// leave operators unable to mute exactly the players who are online misbehaving.
		/// </remarks>
		/// <param name="characterId">Character to mute.</param>
		/// <param name="mutedUntilUtc">When the mute lifts, or null for no end.</param>
		/// <param name="mutedBy">Operator account applying the mute.</param>
		/// <param name="reason">The reason recorded with it.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Success, or DB_NOT_FOUND when no such character exists.</returns>
		Task<DatabaseResult> PersistMuteAsync(long characterId, DateTime? mutedUntilUtc, string? mutedBy, string? reason, CancellationToken cancellationToken = default);

		/// <summary>Lifts one character's chat mute.</summary>
		/// <param name="characterId">Character to unmute.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Success, or DB_NOT_FOUND when no such character exists.</returns>
		Task<DatabaseResult> ClearMuteAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Places a staff lock that keeps the character out of the world until <paramref name="lockedUntilUtc"/>.
		/// </summary>
		/// <remarks>
		/// An end is required: a forgotten lock with none strands a player behind a refusal they cannot
		/// act on. A lock over an existing one replaces it. The lock is enforced where a character
		/// enters the world — character select refuses it, and a scene server holding it is told to
		/// kick — not by this write, which only records it.
		/// </remarks>
		Task<DatabaseResult> LockAsync(long characterId, DateTime lockedUntilUtc, string lockedBy, string reason, CancellationToken cancellationToken = default);

		/// <summary>Releases a staff lock. True when there was one to release, lapsed or not.</summary>
		Task<DatabaseResult<bool>> UnlockAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>Reads a character's staff lock.</summary>
		Task<DatabaseResult<CharacterLockState>> FetchLockAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Reads both mutes that apply to a character: its own and its account's.
		/// </summary>
		/// <remarks>
		/// One statement joining the two rows, because either mute silences the character; a caller
		/// that read only the character's would let a muted account talk through a new character.
		/// Deleted characters are excluded.
		/// </remarks>
		/// <param name="characterId">Character to read.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Both mutes, or DB_NOT_FOUND when no such character exists.</returns>
		Task<DatabaseResult<CharacterChatMuteState>> FetchChatMuteAsync(long characterId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Atomically claims a character's channel-switch cooldown window: succeeds and stamps
		/// the character only if it has not switched within <paramref name="cooldown"/>.
		/// </summary>
		/// <remarks>
		/// A channel switch releases the character and drops the connection, so the client comes
		/// back through the world server on a fresh connection id — very possibly to a different
		/// scene server. Any cooldown held in memory is therefore erased by the switch itself,
		/// which left the limit applying only to switches that were refused. The character row
		/// is the only state that survives the hop.
		/// <para>
		/// Check and stamp are one statement so two scene servers cannot both conclude the
		/// cooldown has elapsed. Deliberately not version-gated: this is a rate limit, not
		/// gameplay state, and it must not lose to — or interfere with — a concurrent save.
		/// </para>
		/// </remarks>
		/// <param name="characterId">Character attempting the switch.</param>
		/// <param name="cooldown">Minimum interval between switches.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// The timestamp the claim replaced when the switch may proceed, so a caller that then
		/// fails to perform the transfer can put it back with
		/// <see cref="RollbackChannelSwitchAsync"/>; <c>null</c> when the character is still on
		/// cooldown and nothing was stamped. NotFound when the character does not exist or is deleted.
		/// </returns>
		Task<DatabaseResult<DateTime?>> TryBeginChannelSwitchAsync(long characterId, TimeSpan cooldown, CancellationToken cancellationToken = default);

		/// <summary>
		/// Restores a channel-switch cooldown claimed by <see cref="TryBeginChannelSwitchAsync"/>
		/// for a switch that did not happen.
		/// </summary>
		/// <remarks>
		/// The claim has to be taken before the transfer, because it is the last thing that can
		/// refuse the request — but the transfer can still fail after it: the character enters
		/// combat during the validation, the connection goes away, or the scene server's
		/// main-thread queue rejects the hand-off. Leaving the claim in place then charged a player
		/// the full cooldown for a switch they were refused, and answered their retry with "you are
		/// travelling too often" on top of the refusal they had already been given.
		/// <para>
		/// Restores the exact previous value rather than clearing the column, so a player who
		/// genuinely switched moments ago still serves out the remainder of that cooldown. Nothing
		/// else writes this column, and a character has one session, so the guard below cannot
		/// discard a newer legitimate claim.
		/// </para>
		/// </remarks>
		/// <param name="characterId">Character whose claim is being released.</param>
		/// <param name="previousUtc">The value returned by the claim, restored as-is.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult> RollbackChannelSwitchAsync(long characterId, DateTime previousUtc, CancellationToken cancellationToken = default);

		/// <summary>
		/// Attempts to claim ownership of a character session (Offline → Online).
		/// </summary>
		/// <remarks>
		/// A claim is permitted if the character is offline or the previous owner's lease has expired.
		/// On success, returns a new session owner token that must be presented for subsequent operations.
		/// </remarks>
		Task<DatabaseResult<Guid>> TryClaimAsync(long characterId, long ownerServerId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Releases an online character back to offline and clears ownership in a single step.
		/// </summary>
		Task<DatabaseResult> ReleaseAsync(long characterId, long ownerServerId, Guid ownerToken, CancellationToken cancellationToken = default);

		/// <summary>
		/// Refreshes the session lease for an owned online character.
		/// </summary>
		Task<DatabaseResult> RefreshSessionLeaseAsync(long characterId, long ownerServerId, Guid ownerToken, CancellationToken cancellationToken = default);

		/// <summary>
		/// Refreshes the session lease for many owned online characters in a single round trip.
		/// </summary>
		/// <remarks>
		/// Session liveness must not depend on save throughput. Refreshing one character per
		/// round trip inside the periodic save loop meant that on a busy shard with a slow
		/// database the characters at the tail of the loop could exceed the lease duration
		/// between refreshes and become claimable while still online. This performs the whole
		/// population in one statement, so the cost is independent of how many characters are
		/// resident.
		/// <para>
		/// Each entry is verified against the stored owner server and token, so a server that
		/// no longer owns a session silently refreshes nothing rather than extending the
		/// current owner's lease.
		/// </para>
		/// </remarks>
		/// <param name="leases">Ownership triples to refresh. Invalid entries are skipped.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The number of leases actually refreshed.</returns>
		Task<DatabaseResult<int>> RefreshSessionLeasesAsync(IReadOnlyList<CharacterSessionLeaseData> leases, CancellationToken cancellationToken = default);

		/// <summary>
		/// Persists a character row, requiring that the caller still holds its session claim.
		/// </summary>
		/// <remarks>
		/// The claim taken by <see cref="TryClaimAsync"/> gates who may <em>load</em> a
		/// character. Without this method nothing gated who may <em>write</em> one: the plain
		/// <c>PersistAsync</c> is guarded only by the monotonic <c>Version</c>, so a server
		/// whose lease lapsed while it was still running kept saving a character another server
		/// had legitimately claimed — and reliably won, because its version counter had been
		/// climbing for the whole session while the new owner started again from the persisted
		/// row. The claim was advisory on the write path, which is what made a lease lapse
		/// corrupting rather than merely untidy.
		/// <para>
		/// Ownership is verified in the same statement as the write, so there is no window
		/// between checking and writing. A caller that no longer owns the row gets
		/// <see cref="DatabaseErrorCodes.Forbidden"/> and must stop simulating the character
		/// rather than retrying — the current owner's state is authoritative, and replaying a
		/// stale snapshot over it would destroy exactly the progress this refuses to overwrite.
		/// </para>
		/// <para>
		/// When <see cref="CharacterData.Buffs"/> is not null, the character's stored buffs are
		/// replaced by that set in the same transaction, and only when the row itself is written.
		/// The same holds for <c>PersistAsync</c> and for each row of <see cref="PersistManyAsync"/>.
		/// </para>
		/// </remarks>
		/// <param name="characterData">Snapshot to persist. Its <c>Version</c> must exceed the stored version.</param>
		/// <param name="ownership">The claim this server holds, as returned by <see cref="TryClaimAsync"/>.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// Success when written; <see cref="DatabaseErrorCodes.Forbidden"/> when the claim is no
		/// longer held; <see cref="DatabaseErrorCodes.StaleState"/> when a newer version is
		/// already stored; <see cref="DatabaseErrorCodes.NotFound"/> when the row is gone.
		/// </returns>
		Task<DatabaseResult> PersistOwnedAsync(CharacterData characterData, CharacterSessionLeaseData ownership, CancellationToken cancellationToken = default);

		/// <summary>
		/// Persists many character rows in one transaction, each with the checks
		/// <see cref="PersistOwnedAsync"/> (or, for a request with no claim, the plain version-gated
		/// save) would make, and reports an outcome per row.
		/// </summary>
		/// <remarks>
		/// One row's outcome never decides another's: a lost claim, a stale version or a deleted row
		/// is reported for that row and the rest are written. Callers keep a list to a few hundred
		/// rows, because the row locks are held until the commit.
		/// </remarks>
		/// <param name="requests">The rows to write, each with the claim that authorises it or none.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// One outcome per request, in no particular order. A failed result means the statement
		/// failed and nothing is known to have been written.
		/// </returns>
		Task<DatabaseResult<IReadOnlyList<CharacterPersistResult>>> PersistManyAsync(IReadOnlyList<CharacterPersistRequest> requests, CancellationToken cancellationToken = default);

		/// <summary>
		/// Releases many sessions (Online → Offline) in one transaction, each only while it is still
		/// held under the supplied server and token — <see cref="ReleaseAsync"/> for a batch.
		/// </summary>
		/// <param name="leases">The claims to hand back. Invalid entries are skipped.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// The ids actually released. A claim absent from the result was not this caller's to release
		/// (already released, or claimed away after a lease lapse), which is nothing to retry.
		/// </returns>
		Task<DatabaseResult<IReadOnlyList<long>>> ReleaseManyAsync(IReadOnlyList<CharacterSessionLeaseData> leases, CancellationToken cancellationToken = default);

		/// <summary>
		/// Returns the subset of <paramref name="leases"/> whose sessions the database no longer
		/// attributes to the supplied owner — that is, the claims the caller has lost.
		/// </summary>
		/// <remarks>
		/// <see cref="RefreshSessionLeasesAsync"/> reports only how many rows it refreshed, so a
		/// short count says a claim was lost without saying which. This resolves that, and is
		/// meant to be called only on the short-count path: it is a diagnostic read, not part of
		/// the refresh hot path.
		/// <para>
		/// A character reported here is being simulated by a server that can no longer persist
		/// it. The caller must evict it locally; see <see cref="PersistOwnedAsync"/>.
		/// </para>
		/// </remarks>
		/// <param name="leases">Ownership triples the caller believes it holds.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Character IDs no longer owned by the supplied server/token, including rows that have been deleted.</returns>
		Task<DatabaseResult<IReadOnlyList<long>>> FetchUnownedSessionsAsync(IReadOnlyList<CharacterSessionLeaseData> leases, CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the position and rotation of a character atomically.
		/// </summary>
		/// <param name="characterId">The character ID.</param>
		/// <param name="x">The X coordinate.</param>
		/// <param name="y">The Y coordinate.</param>
		/// <param name="z">The Z coordinate.</param>
		/// <param name="rotX">The rotation X component.</param>
		/// <param name="rotY">The rotation Y component.</param>
		/// <param name="rotZ">The rotation Z component.</param>
		/// <param name="rotW">The rotation W component.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult"/> indicating success or containing a <see cref="DatabaseException"/> on failure.
		/// </returns>
		/// <remarks>
		/// Uses atomic UPDATE to set all position and rotation components in one operation.
		/// Updates last_saved timestamp automatically.
		/// Execution strategy wrapping ensures transient database failures are automatically retried.
		/// </remarks>
		Task<DatabaseResult> UpdatePositionAsync(long characterId, float x, float y, float z, float rotX, float rotY, float rotZ, float rotW, CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the routing information for a character atomically.
		/// </summary>
		/// <param name="characterId">The character ID.</param>
		/// <param name="worldServerId">The world server the character is being routed through.</param>
		/// <param name="sceneName">The scene name.</param>
		/// <param name="sceneHandle">The scene handle.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult"/> indicating success or containing a <see cref="DatabaseException"/> on failure.
		/// </returns>
		/// <remarks>
		/// Uses atomic UPDATE to set world_server_id, scene_name and scene_handle in one operation.
		/// All three are written together because the Scene Server matches an incoming character
		/// against its loaded scene instances on the full (world_server_id, scene_name, scene_handle)
		/// tuple — persisting the scene half while leaving world_server_id stale makes that lookup
		/// reject the character as mismatched.
		/// Updates last_saved timestamp automatically.
		/// Execution strategy wrapping ensures transient database failures are automatically retried.
		/// </remarks>
		Task<DatabaseResult> UpdateSceneAsync(long characterId, long worldServerId, string sceneName, long sceneHandle, CancellationToken cancellationToken = default);

		/// <summary>
		/// Writes the routing information of many characters at once: <see cref="UpdateSceneAsync"/>
		/// for a batch.
		/// </summary>
		/// <param name="worldServerId">The world server every character in the batch is being routed through.</param>
		/// <param name="binds">Each character's scene name and scene handle. A character named twice takes its last entry.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// The ids of the characters whose rows were written. A character with no live row (missing
		/// or deleted) is absent, which is the per-row NotFound of <see cref="UpdateSceneAsync"/>.
		/// A failed result wrote nothing the caller may rely on.
		/// </returns>
		/// <remarks>
		/// For the world server's routing pass, which binds every character it places before
		/// telling the client where to go. After a world server restart every character's
		/// world_server_id is stale, so every one of them needs the write, and one round trip each
		/// held the whole routing cycle for seconds.
		/// </remarks>
		Task<DatabaseResult<IReadOnlyList<long>>> UpdateSceneBatchAsync(long worldServerId, IReadOnlyList<(long CharacterId, string SceneName, long SceneHandle)> binds, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches an account's selected character together with its staff lock, from one read.
		/// </summary>
		/// <param name="accountName">The account name.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>The character and its lock, or null when the account has no selected character.</returns>
		/// <remarks>
		/// What <see cref="FetchByAccountAsync(string, bool?, CancellationToken)"/> followed by
		/// <see cref="FetchLockAsync"/> answers, without reading the same row twice.
		/// </remarks>
		Task<DatabaseResult<(CharacterData Character, CharacterLockState Lock)?>> FetchSelectedWithLockAsync(string accountName, CancellationToken cancellationToken = default);

		/// <summary>
		/// Retrieves the selected character for each of the specified accounts in batches.
		/// </summary>
		/// <param name="accounts">List of account names to query.</param>
		/// <param name="maxBatchSize">Maximum number of accounts per database round-trip (500–2500).</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>A list of selected CharacterData, one per account that has a selected character.</returns>
		Task<DatabaseResult<IReadOnlyList<CharacterData>>> FetchSelectedCharactersByAccountsAsync(List<string> accounts, int maxBatchSize = 1000, CancellationToken cancellationToken = default);

		/// <summary>
		/// Checks whether any non-deleted character on the given account is currently online.
		/// </summary>
		/// <param name="account">The account name.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>
		/// A <see cref="DatabaseResult{T}"/> containing <c>true</c> if at least one character is online,
		/// <c>false</c> otherwise.
		/// </returns>
		Task<DatabaseResult<bool>> AnyOnlineAsync(string account, CancellationToken cancellationToken = default);
	}
}