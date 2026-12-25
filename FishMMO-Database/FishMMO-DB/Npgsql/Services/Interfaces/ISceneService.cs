using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database.Data;
using FishMMO.Database.Data.Enums;
using FishMMO.Database.Npgsql.Services.Interfaces.Actions;

namespace FishMMO.Database.Npgsql.Services.Interfaces
{
	/// <summary>
	/// Service interface for scene instance lifecycle management operations.
	/// Provides async methods for scene loading, status updates, and retrieval.
	/// All methods return DatabaseResult or DatabaseResult&lt;T&gt; with comprehensive exception handling.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Write operations (Enqueue*, Dequeue*, Update*, Set*, Pulse*, Delete*) in this service use BaseService execution wrappers
	/// to ensure transient database failures are automatically retried and exceptions are mapped to DatabaseResult.
	/// When a write requires multiple database statements, it is wrapped in ExecuteTransactionAsync; single-statement SQL operations
	/// (including CTE-based UPDATE/DELETE/UPSERT) are executed atomically without requiring an explicit transaction wrapper.
	/// </para>
	/// <para>
	/// All methods use the DatabaseResult pattern to provide structured success/failure information:
	/// - Success: Operation completed successfully with optional data
	/// - Failure: Operation failed with error code, safe message, and transient flag for retry logic
	/// Exception handling converts specific database exceptions into appropriate DatabaseResult failures.
	/// </para>
	/// <para>
	/// DequeueAsync uses atomic FOR UPDATE SKIP LOCKED pattern to prevent race conditions during concurrent dequeuing.
	/// Scene rows are stamped and aged by the database clock, never by a caller's host clock: see
	/// <see cref="DequeueAsync"/> and <see cref="FetchWithAgesAsync"/>.
	/// Both enqueues are retry-safe: each takes a request key once, and a retry after a reply lost past the
	/// commit answers with the row its first attempt wrote rather than queueing a second load. The uncapped
	/// EnqueueAsync they replaced (open-world routing and the dungeon finder) had no caller
	/// left and was removed (issue #267): it inserted a row per attempt and per request, without a cap.
	/// </para>
	/// </remarks>
	public interface ISceneService : IFetchByKeyAction<long, SceneData>, IFetchManyByKeyAction<long, SceneData>
	{
		/// <summary>
		/// Enqueues a scene load only while fewer than <paramref name="maxOutstanding"/> loads of
		/// the same scene are already in flight for this world server.
		/// </summary>
		/// <param name="worldServerId">World server requesting the scene.</param>
		/// <param name="sceneName">Scene to load.</param>
		/// <param name="sceneType">Scene type to record on the row.</param>
		/// <param name="maxOutstanding">
		/// How many Pending or Loading rows for this (world, scene, type) may exist at once. The
		/// caller derives this from how many connections are actually waiting, so a single
		/// waiting player produces one load while a login surge that genuinely needs several
		/// instances gets them in parallel. Values below 1 are treated as 1.
		/// </param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// The new row's ID, or <c>0</c> when <paramref name="maxOutstanding"/> loads of the same
		/// (world, scene, type) are already outstanding and no row was created. A retry after a lost
		/// reply returns the ID of the row its first attempt created. Failure results carry the
		/// database error.
		/// </returns>
		/// <remarks>
		/// For the world server's open-world routing, which asks for a scene on every routing
		/// cycle for as long as anyone is still waiting on it. The uncapped enqueue this replaced
		/// inserted unconditionally, so a zone that takes twenty seconds to load — an entirely ordinary
		/// cold start — collected a fresh request every two seconds while it did. Scene servers
		/// dequeue those and load them: ten stacked copies of one open-world zone, each with its
		/// own physics scene, each sitting empty and therefore not eligible for stale unload
		/// until <c>StaleSceneTimeout</c> (an hour by default) elapsed.
		/// <para>
		/// Deliberately not used by the dungeon finder. Concurrent Pending rows for one dungeon
		/// name are correct there — they belong to different parties — and that path already
		/// dedupes per character and per party.
		/// </para>
		/// <para>
		/// The count and the insert are one statement, so a second caller cannot slip between
		/// them.
		/// </para>
		/// </remarks>
		Task<DatabaseResult<long>> EnqueueIfUnderOutstandingLimitAsync(
			long worldServerId,
			string sceneName,
			SceneType sceneType,
			int maxOutstanding = 1,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Enqueues an instance for a character only while no member of their party already holds
		/// a usable one of the same scene.
		/// </summary>
		/// <param name="worldServerId">World server the party belongs to.</param>
		/// <param name="sceneName">Instance scene being requested.</param>
		/// <param name="sceneType">Scene type to record on the row.</param>
		/// <param name="characterId">Character the new row is created for.</param>
		/// <param name="partyCharacterIds">
		/// Every character whose existing instance should block this insert — the party's members,
		/// including the requester. An empty or null list, with no party, makes this an unguarded
		/// insert — still one row per request.
		/// </param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// The new row's ID, or <c>0</c> when a party member already holds a Pending, Loading or
		/// Ready instance — <em>of any scene</em> — and no row was created. The caller must then
		/// look that instance up: join it when it is the dungeon being asked for, refuse otherwise.
		/// </returns>
		/// <remarks>
		/// The dungeon finder searches the party for an existing instance and creates one only if
		/// it finds none, but those are two statements with an await between them — and every
		/// member of a party clicking the same entrance runs that sequence at the same time, on
		/// per-character async workers, potentially on different scene servers. Each one saw no
		/// instance, each one created its own, and a party that pressed the button together was
		/// split across separate copies of the dungeon: precisely the outcome the party search
		/// exists to prevent, in exactly the situation it is needed most.
		/// <para>
		/// The existence check and the insert are one statement here, so the losers of the race
		/// insert nothing and are told to join the winner's instance instead.
		/// </para>
		/// <para>
		/// Ready is included in the blocking states as well as Pending and Loading. Unlike the
		/// open-world limit — where a running instance says nothing about whether another is
		/// needed — a party wants exactly one instance, and a running one is the strongest reason
		/// not to make a second.
		/// </para>
		/// <para>
		/// <b>One instance, not one per dungeon.</b> The blocking check does not match on scene
		/// name. Scoped to the name, a party could hold a live copy of every dungeon on the shard
		/// at once — open one, walk out, open the next — with each abandoned copy holding a full
		/// physics scene and a scene row until its own idle timeout expired.
		/// </para>
		/// </remarks>
		/// <param name="worldServerId">World server the instance belongs to.</param>
		/// <param name="sceneName">Dungeon scene to open.</param>
		/// <param name="sceneType">Instance type, normally <see cref="SceneType.Group"/>.</param>
		/// <param name="characterId">Character opening the instance.</param>
		/// <param name="partyId">
		/// Party that will own the instance, or 0 for an ungrouped character. Recorded on the row
		/// and blocked on in addition to the member ids, so the instance stays resolvable by the
		/// party even after whoever opened it has left or logged out.
		/// </param>
		/// <param name="difficulty">Index into the dungeon's own difficulty list.</param>
		/// <param name="isPrivate">True to open it hidden from the dungeon finder's public list.</param>
		/// <param name="partyCharacterIds">Party roster to block on; duplicates and non-positive ids are ignored.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		Task<DatabaseResult<long>> EnqueueForPartyAsync(
			long worldServerId,
			string sceneName,
			SceneType sceneType,
			long characterId,
			long partyId,
			int difficulty,
			bool isPrivate,
			IReadOnlyList<long> partyCharacterIds,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches every enterable instance owned by any of the given characters on one world
		/// server.
		/// </summary>
		/// <remarks>
		/// The batched form of <see cref="FetchCharacterInstanceAsync"/>, and the query the dungeon
		/// finder actually needs: it has to know whether the party holds an instance <em>at all</em>
		/// before it can decide between joining, refusing, and creating — and it used to answer that
		/// with one round trip per party member, plus another for the requester.
		/// <para>
		/// Only Pending, Loading and Ready rows are returned, matching what
		/// <see cref="EnqueueForPartyAsync"/> blocks on, so a caller cannot be refused a creation by
		/// a row this does not show it.
		/// </para>
		/// </remarks>
		/// <param name="characterIds">Characters to look up; duplicates and non-positive ids are ignored.</param>
		/// <param name="sceneType">Instance type to match, normally <see cref="SceneType.Group"/>.</param>
		/// <param name="worldServerId">World server the characters belong to.</param>
		/// <param name="partyId">
		/// Party to match in addition to the character ids, or 0 to match on characters alone.
		/// This is what makes an instance resolvable after its opener has left the party or logged
		/// out: without it the remaining members see nothing, open a second copy, and split from
		/// anyone still inside — and a member who steps out cannot get back in.
		/// </param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The matching rows, newest first. Empty when the characters hold none.</returns>
		Task<DatabaseResult<IReadOnlyList<SceneData>>> FetchCharacterInstancesAsync(
			IReadOnlyList<long> characterIds,
			SceneType sceneType,
			long worldServerId,
			long partyId = 0,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Lists the instances of one dungeon, at one difficulty, that anybody may join.
		/// </summary>
		/// <remarks>
		/// Backs the dungeon finder's browsable list. Excludes instances the owning party has
		/// marked private and instances already at capacity, because neither can be joined and a
		/// row whose Join is guaranteed to be refused is worse than no row.
		/// <para>
		/// Includes instances that are still Pending or Loading. A party that has just opened a
		/// dungeon spends several seconds in those states, which is exactly when a straggler is
		/// looking for them — hiding it would show an empty list to somebody whose group is right
		/// there, and they would open a second copy.
		/// </para>
		/// </remarks>
		/// <param name="worldServerId">World server to search.</param>
		/// <param name="sceneName">Dungeon scene name.</param>
		/// <param name="difficulty">Difficulty index to match.</param>
		/// <param name="sceneType">Instance type, normally <see cref="SceneType.Group"/>.</param>
		/// <param name="maxClients">Capacity of one instance of this dungeon; rows at or above it are omitted.</param>
		/// <param name="maxRows">Ceiling on rows returned. Clamped to 1..128.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Joinable rows, oldest first. Empty when there are none.</returns>
		Task<DatabaseResult<IReadOnlyList<SceneData>>> FetchJoinableInstancesAsync(
			long worldServerId,
			string sceneName,
			int difficulty,
			SceneType sceneType,
			int maxClients,
			int maxRows = 32,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Shows or hides one instance in the dungeon finder's public list.
		/// </summary>
		/// <remarks>
		/// Ownership is re-asserted inside the UPDATE rather than checked beforehand, so an
		/// authorisation that went stale between the caller's roster read and this write updates
		/// nothing instead of flipping another party's dungeon.
		/// </remarks>
		/// <param name="sceneId">Instance row to change.</param>
		/// <param name="requiredPartyId">Party that must own the row, or 0 for an ungrouped instance.</param>
		/// <param name="requiredCharacterId">Character that must own an ungrouped row.</param>
		/// <param name="isPrivate">True to hide it from the list, false to offer it.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>True when a row was actually updated; false when the caller does not own it.</returns>
		Task<DatabaseResult<bool>> SetInstancePrivacyAsync(
			long sceneId,
			long requiredPartyId,
			long requiredCharacterId,
			bool isPrivate,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Claims the oldest pending scene load request for a scene server and marks it as loading.
		/// </summary>
		/// <param name="sceneServerId">The scene server taking the row, which will host the instance. Must be positive.</param>
		/// <param name="minimumAgeSeconds">
		/// Takes only rows queued at least this long ago; 0 takes any. A busy scene server passes one pulse's length here to
		/// leave a fresh row to a peer with less to do, and still takes it if no peer has.
		/// </param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult containing the claimed scene and its age in seconds by the database
		/// clock, or error information on failure.
		/// </returns>
		/// <remarks>
		/// Uses FOR UPDATE SKIP LOCKED and execution strategy wrapping to ensure transient database
		/// failures are automatically retried. Atomically updates status from Pending to Loading to prevent race conditions.
		/// Returns failure with error code <c>NOT_FOUND</c> when no pending scenes exist.
		/// <para>
		/// The age is how long ago the row was queued, measured by the database clock that stamped
		/// <c>time_created</c>. It is the only form of the row's creation time a scene server can
		/// compare with anything: <c>time_created</c> itself is a database-clock instant, and the
		/// scene server's own clock may disagree with it by any amount. Never negative.
		/// </para>
		/// <para>
		/// <b>Retry-safe.</b> The claim is written onto the row: <c>scene_server_id</c> names the
		/// claimant, and <c>scene_handle</c> carries a claim token taken once per call, outside the
		/// retried statement. A retry after a reply lost past the commit finds the row its first
		/// attempt claimed by (claimant, token, Loading) and returns it, rather than claiming a
		/// second row and leaving the first in Loading, owned by nobody, until the world server
		/// reaped it five minutes later. <c>scene_handle</c> means nothing on a row that is not yet
		/// Ready — the process-local handle does not exist until the scene is loaded — and
		/// <see cref="SetReadyAsync"/> replaces the token with the real handle. The token is
		/// told apart from a handle by the row's status (Loading), not by its value: a 64-bit
		/// scene handle stored bit for bit can be negative too.
		/// </para>
		/// <para>
		/// Naming the claimant at dequeue also means a Loading row is no longer anonymous:
		/// <see cref="DeleteBySceneServerAsync"/> (a scene server's restart and shutdown cleanup)
		/// and <see cref="DeleteByStaleSceneServersAsync"/> (the world server's dead-host sweep)
		/// now remove the loads a stopped scene server had taken, instead of leaving them to the
		/// age-based <see cref="DeleteStaleUnreadyAsync"/>.
		/// </para>
		/// <para>
		/// One row per call on purpose, not a batch: the per-pulse budget is a handful of rows and
		/// is decided by the caller between claims.
		/// </para>
		/// </remarks>
		Task<DatabaseResult<(SceneData Scene, double AgeSeconds)>> DequeueAsync(long sceneServerId, double minimumAgeSeconds = 0.0, CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the status of a scene.
		/// </summary>
		/// <param name="sceneId">Scene ID.</param>
		/// <param name="status">New scene status.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult indicating success or error information on failure.
		/// </returns>
		/// <remarks>
		/// Uses ExecuteSqlRawAsync with execution strategy wrapping to ensure transient database
		/// failures are automatically retried. Returns entity not found exception if scene doesn't exist.
		/// </remarks>
		Task<DatabaseResult> UpdateStatusAsync(long sceneId, SceneStatus status, CancellationToken cancellationToken = default);

		/// <summary>
		/// Sets the status of several scenes in one statement.
		/// </summary>
		/// <param name="sceneIds">Scene rows to update. Non-positive and duplicate ids are ignored.</param>
		/// <param name="status">New scene status.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The number of rows updated. A row that no longer exists is simply not counted.</returns>
		/// <remarks>
		/// For a sweep that fails several expired loads at once, which used to cost one round trip
		/// and one queued work item per row.
		/// </remarks>
		Task<DatabaseResult<int>> UpdateStatusManyAsync(IReadOnlyCollection<long> sceneIds, SceneStatus status, CancellationToken cancellationToken = default);

		/// <summary>
		/// Sets the loading scene identified by <paramref name="sceneId"/> to ready status,
		/// recording which scene server hosts it and under which runtime handle.
		/// </summary>
		/// <param name="sceneId">Database ID of the scene row being made ready. This is the row the caller dequeued.</param>
		/// <param name="sceneServerId">Scene server ID.</param>
		/// <param name="worldServerId">World server ID.</param>
		/// <param name="sceneName">Scene name, validated against the row as a consistency check.</param>
		/// <param name="sceneHandle">The hosting process's scene-manager handle (the 64-bit raw data, stored bit for bit), recorded for diagnostics only. Instances are identified across processes by <paramref name="sceneId"/>.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult indicating success or error information on failure.
		/// </returns>
		/// <remarks>
		/// Only updates the named scene while it is in Loading status; the update is idempotent
		/// for a row already made ready by the same server and handle (in-call retry safety).
		/// <para>
		/// The row is addressed by ID rather than by (world, name) ordering. Ordering was
		/// ambiguous whenever two rows for the same scene name were loading at once, so the
		/// server/handle of one load could be written onto the other row. For instanced scenes
		/// that row also carries <c>character_id</c>, so the mix-up handed a character the
		/// scene instance created for somebody else.
		/// </para>
		/// </remarks>
		Task<DatabaseResult> SetReadyAsync(long sceneId, long sceneServerId, long worldServerId, string sceneName, long sceneHandle, int lane = 0, CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the character count for a scene (heartbeat).
		/// </summary>
		/// <param name="sceneId">Scene row to update.</param>
		/// <param name="characterCount">Current character count.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult indicating success or error information on failure.
		/// </returns>
		/// <remarks>
		/// Uses ExecuteSqlRawAsync with execution strategy wrapping to ensure transient database
		/// failures are automatically retried. Returns entity not found exception if no scene matches.
		/// <para>
		/// Addressed by row id rather than by scene handle. A scene handle is the owning process's
		/// own identifier for a loaded scene and is not unique anywhere else, so two scene servers
		/// that happened to allocate the same handle overwrote each other's population on every
		/// pulse — and that population is the number the world server routes and load-balances on.
		/// </para>
		/// </remarks>
		Task<DatabaseResult> PulseAsync(long sceneId, int characterCount, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes all scenes for a scene server.
		/// </summary>
		/// <param name="sceneServerId">Scene server ID.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult containing number of scenes deleted on success, or error information on failure.
		/// </returns>
		/// <remarks>
		/// Uses ExecuteSqlRawAsync with execution strategy wrapping to ensure transient database
		/// failures are automatically retried. Returns 0 rows deleted if no scenes exist (idempotent).
		/// </remarks>
		Task<DatabaseResult<int>> DeleteBySceneServerAsync(long sceneServerId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes all scenes for a world server.
		/// </summary>
		/// <param name="worldServerId">World server ID.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult containing number of scenes deleted on success, or error information on failure.
		/// </returns>
		/// <remarks>
		/// Uses ExecuteSqlRawAsync with execution strategy wrapping to ensure transient database
		/// failures are automatically retried. Returns 0 rows deleted if no scenes exist (idempotent).
		/// </remarks>
		Task<DatabaseResult<int>> DeleteByWorldServerAsync(long worldServerId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes a single scene row by its database ID.
		/// </summary>
		/// <param name="sceneId">Scene row to delete.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>DatabaseResult indicating success, including when the row is already gone (see remarks).</returns>
		/// <remarks>
		/// The row id is the only identifier for a scene instance that means the same thing in
		/// every process, so it is the only way to address one. A <c>DeleteByHandleAsync</c>
		/// keyed on <c>(scene_server_id, scene_handle)</c> used to sit alongside this: it had no
		/// callers left after scene identity moved to the row id, and leaving it in the interface
		/// only invited a caller to reintroduce a process-local handle as a cross-process key.
		/// <para>
		/// Idempotent — deleting a row that is already gone succeeds, because every caller is
		/// removing something it has already stopped using.
		/// </para>
		/// </remarks>
		Task<DatabaseResult> DeleteAsync(long sceneId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes several scene rows by their database IDs in one statement.
		/// </summary>
		/// <param name="sceneIds">Scene rows to delete. Non-positive and duplicate ids are ignored.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The number of rows deleted.</returns>
		/// <remarks>Idempotent, for the reason given on <see cref="DeleteAsync"/>.</remarks>
		Task<DatabaseResult<int>> DeleteManyAsync(IReadOnlyCollection<long> sceneIds, CancellationToken cancellationToken = default);

		/// <summary>
		/// Reads several scene rows by ID, each with its age in seconds by the database clock.
		/// </summary>
		/// <param name="sceneIds">Scene rows to read. Non-positive and duplicate ids are ignored.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// The rows that exist, in no particular order. An id with no row is absent from the result,
		/// which is the answer "that row is gone" — distinct from a failed result, which answers
		/// nothing.
		/// </returns>
		/// <remarks>
		/// For the world server's instance routing, which used to read one row per waiting connection
		/// even when a whole party waited on the same instance. The age is for the same reason as on
		/// <see cref="DequeueAsync"/>: it is measured by the clock that stamped the row, so the
		/// caller's own clock never enters the comparison.
		/// </remarks>
		Task<DatabaseResult<IReadOnlyList<(SceneData Scene, double AgeSeconds)>>> FetchWithAgesAsync(IReadOnlyCollection<long> sceneIds, CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets the instance a character opened for one particular scene.
		/// </summary>
		/// <param name="characterId">Character ID.</param>
		/// <param name="sceneType">Scene type.</param>
		/// <param name="worldServerId">World server the instance must belong to.</param>
		/// <param name="sceneName">Scene the instance must be of.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult containing scene data if found, or error information on failure.
		/// </returns>
		/// <remarks>
		/// The world and scene are part of the query, not a check the caller applies afterwards.
		/// A character accumulates one instance row per dungeon it has opened — nothing deletes a
		/// Ready row until its scene goes stale — so matching on character and type alone returned
		/// an arbitrary one of them. Asked for dungeon A while holding a row for dungeon B, the
		/// caller saw "no instance", created a second row, and left A's still-running instance
		/// stranded and unreachable; the character then accumulated another row on every
		/// alternation between the two.
		/// <para>
		/// Ordered newest-first so the answer is deterministic even where duplicate rows already
		/// exist from before this filter, and so the most recently opened instance wins.
		/// </para>
		/// <para>
		/// Only rows a character can still be placed in — Pending, Loading or Ready — are
		/// considered. Every caller already discarded anything else, so this does not change what
		/// they see; it changes which row wins the ordering when a character holds several. A
		/// Failed row that happened to be newer used to mask a live instance the character owned,
		/// and <see cref="EnqueueForPartyAsync"/> blocks on that live row — so the caller could
		/// neither be routed to it nor create a replacement until it unloaded on its own.
		/// </para>
		/// Returns entity not found exception if no matching instance exists.
		/// </remarks>
		Task<DatabaseResult<SceneData>> FetchCharacterInstanceAsync(
			long characterId,
			SceneType sceneType,
			long worldServerId,
			string sceneName,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Gets list of ready scenes for a world server and scene name with available capacity.
		/// </summary>
		/// <param name="worldServerId">World server ID.</param>
		/// <param name="sceneName">Scene name.</param>
		/// <param name="maxClients">Maximum client capacity.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// DatabaseResult containing list of available scene data matching criteria, or error information on failure.
		/// </returns>
		/// <remarks>
		/// This method uses LINQ (ToListAsync with AsNoTracking) and automatically benefits from
		/// the retry policy configured on the DbContext without requiring explicit execution strategy wrapping.
		/// Filters by Ready status and character_count less than maxClients. Returns empty list if no scenes match.
		/// </remarks>
		Task<DatabaseResult<IReadOnlyList<SceneData>>> FetchAvailableAsync(
			long worldServerId,
			string sceneName,
			int maxClients,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the character count for multiple scenes in a single batched operation.
		/// </summary>
		/// <param name="pulses">List of (sceneId, characterCount) pairs to update.</param>
		/// <param name="maxBatchSize">Maximum number of scenes per database round-trip (500–2500).</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The total number of rows affected across all batches.</returns>
		/// <remarks>Addressed by row id for the reason given on <see cref="PulseAsync"/>.</remarks>
		Task<DatabaseResult<int>> PulseBatchAsync(List<(long sceneId, int characterCount)> pulses, int maxBatchSize = 1000, CancellationToken cancellationToken = default);

		/// <summary>
		/// Sums the character count of a world server's Ready scenes.
		/// </summary>
		/// <param name="worldServerId">World server whose population to count.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The total, 0 when there are no Ready scenes.</returns>
		/// <remarks>
		/// The same rows <c>FetchManyAsync</c> returns, added up by the database. The world server's
		/// population count needs only the total, and reading every scene row to add it up grew with
		/// the scene count on every routing cycle.
		/// </remarks>
		Task<DatabaseResult<int>> SumCharacterCountAsync(long worldServerId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes scene rows for a world server that never reached <see cref="SceneStatus.Ready"/>
		/// and are at least <paramref name="minAgeSeconds"/> old.
		/// </summary>
		/// <param name="worldServerId">World server whose rows to reap.</param>
		/// <param name="minAgeSeconds">
		/// Rows older than this, by the database clock, are eligible. An age rather than an instant
		/// because <c>time_created</c> is stamped by the database clock, and a cutoff computed from
		/// the caller's own clock would shift by however far that host has drifted from it.
		/// </param>
		/// <param name="maxRows">Upper bound on rows removed in one call, so a large backlog is drained across several sweeps rather than in one long transaction.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>DatabaseResult containing the number of rows deleted.</returns>
		/// <remarks>
		/// Nothing else removes a Pending, Loading or Failed row. That is not merely untidy:
		/// such a row keeps its <c>character_id</c>, and a character pointed at one can never
		/// finish entering the world. A Pending row that no scene server ever takes has no owner
		/// to remove it, and a row that failed to load is left behind by the server that tried.
		/// Reaping by age is what bounds both. (A Loading row now names its claimant — see
		/// <see cref="DequeueAsync"/> — so one orphaned by a scene server that died mid-load is
		/// removed on that server's restart or by <see cref="DeleteByStaleSceneServersAsync"/>
		/// first; this sweep is the backstop.)
		/// <para>
		/// Ready rows are deliberately untouched: they represent live scene instances and are
		/// removed by the scene server that owns them when it unloads them or shuts down.
		/// </para>
		/// </remarks>
		Task<DatabaseResult<int>> DeleteStaleUnreadyAsync(long worldServerId, double minAgeSeconds, int maxRows = 256, CancellationToken cancellationToken = default);

		/// <summary>
		/// Deletes this world server's scene rows whose owning scene server has stopped pulsing,
		/// or is no longer registered at all.
		/// </summary>
		/// <param name="worldServerId">World server whose rows to reap.</param>
		/// <param name="pulseStaleSeconds">
		/// A scene server whose last pulse is at least this many seconds old, by the database clock
		/// that stamped it, is treated as gone. An age rather than an instant for the reason given
		/// on <see cref="DeleteStaleUnreadyAsync"/>: an instant computed from the caller's clock
		/// shifted the cutoff by however far that host had drifted from the database, and a world
		/// server running a minute fast reaped every scene of every healthy scene server.
		/// </param>
		/// <param name="maxRows">Upper bound on rows removed in one call.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>DatabaseResult containing the number of rows deleted.</returns>
		/// <remarks>
		/// A scene server only deletes its own rows on a graceful shutdown, so a crash leaves
		/// every scene it hosted advertised as Ready forever. Those rows are actively harmful
		/// rather than merely stale: the world server routes players to them, sending clients to
		/// an address that either refuses them or — once a replacement scene server reuses the
		/// port — answers as a server that does not have the scene. Either way the client is
		/// bounced back, re-routed from the same row, and bounced again, with nothing in the loop
		/// that ages out.
		/// <para>
		/// Rows whose <c>scene_server_id</c> is 0 are skipped: those are queued scenes that no scene
		/// server has taken yet, and belong to <see cref="DeleteStaleUnreadyAsync"/>. A Loading row
		/// names the server that claimed it (see <see cref="DequeueAsync"/>), so the loads a dead
		/// scene server had taken go with the rest of its scenes.
		/// </para>
		/// </remarks>
		Task<DatabaseResult<int>> DeleteByStaleSceneServersAsync(long worldServerId, double pulseStaleSeconds, int maxRows = 256, CancellationToken cancellationToken = default);
	}
}
