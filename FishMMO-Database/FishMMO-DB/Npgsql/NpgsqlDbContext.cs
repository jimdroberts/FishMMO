using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using FishMMO.Database.Npgsql.Entities;

namespace FishMMO.Database.Npgsql
{
	/// <summary>
	/// Entity Framework Core DbContext for the FishMMO PostgreSQL database.
	/// </summary>
	/// <remarks>
	/// This DbContext is created as a short-lived instance via <see cref="INpgsqlDbContextFactory"/>
	/// and is not pooled.
	/// </remarks>
	public class NpgsqlDbContext : DbContext
	{
		/// <summary>
		/// Default schema name used when no schema is specified.
		/// </summary>
		public const string DefaultSchema = "public";

		private int disposed;

		/// <summary>
		/// Raised when this context is disposed.
		/// Used by <see cref="NpgsqlDbContextFactory"/> to track active context count.
		/// </summary>
		public event EventHandler? Disposed;

		/// <summary>
		/// Gets the database schema name for this context.
		/// </summary>
		public string Schema { get; }

		/// <summary>
		/// Initializes a new instance of the <see cref="NpgsqlDbContext"/> class.
		/// </summary>
		/// <param name="options">The DbContext options.</param>
		/// <param name="schema">The database schema to use; defaults to <see cref="DefaultSchema"/> when empty.</param>
		public NpgsqlDbContext(DbContextOptions options, string schema) : base(options)
		{
			schema = string.IsNullOrWhiteSpace(schema) ? DefaultSchema : schema;

			Schema = schema;
		}

		// The sets are getter-only on purpose. EF Core assigns every DbSet property that has a setter when a context is
		// constructed (DbSetInitializer), and under IL2CPP each assignment runs an interpreted expression: with ~80 sets that
		// was most of what the servers allocated, since every database call builds a context. Getter-only sets are still part
		// of the model (DbSetFinder finds them); Set<T>() builds one only when a query reads it, cached for the context's life.

		/// <summary>Login server registry.</summary>
		public DbSet<LoginServerEntity> LoginServers => Set<LoginServerEntity>();
		/// <summary>World server registry.</summary>
		public DbSet<WorldServerEntity> WorldServers => Set<WorldServerEntity>();
		/// <summary>Scene server registry.</summary>
		public DbSet<SceneServerEntity> SceneServers => Set<SceneServerEntity>();
		/// <summary>Scene instances.</summary>
		public DbSet<SceneEntity> Scenes => Set<SceneEntity>();
		/// <summary>Player accounts.</summary>
		public DbSet<AccountEntity> Accounts => Set<AccountEntity>();
		/// <summary>Kick request records.</summary>
		public DbSet<KickRequestEntity> KickRequests => Set<KickRequestEntity>();
		/// <summary>The one world clock row (id 1). See <see cref="WorldClockControlEntity"/>.</summary>
		public DbSet<WorldClockControlEntity> WorldClockControl => Set<WorldClockControlEntity>();
		/// <summary>Portals opened for the whole world, per (scene, portal index).</summary>
		public DbSet<WorldPortalStateEntity> WorldPortalStates => Set<WorldPortalStateEntity>();
		/// <summary>Settlements held by a race other than the one they were cut with, per (world, scene, site).</summary>
		public DbSet<WorldSettlementEntity> WorldSettlements => Set<WorldSettlementEntity>();
		/// <summary>Every change of a settlement's holder, condition or name (audit).</summary>
		public DbSet<SettlementHistoryEntity> SettlementHistory => Set<SettlementHistoryEntity>();
		/// <summary>Raid pressure of hostile camps, per (world, scene, site).</summary>
		public DbSet<WorldCampEntity> WorldCamps => Set<WorldCampEntity>();
		/// <summary>Every raid on a settlement: the active claim, then the outcome (audit).</summary>
		public DbSet<RaidLogEntity> RaidLog => Set<RaidLogEntity>();
		/// <summary>Login server signing keys.</summary>
		public DbSet<LoginServerSigningKeyEntity> LoginServerSigningKeys => Set<LoginServerSigningKeyEntity>();
		/// <summary>Authentication tokens.</summary>
		public DbSet<AuthTokenEntity> AuthTokens => Set<AuthTokenEntity>();

		/// <summary>
		/// Control Panel browser sessions. Separate from <see cref="AuthTokens"/>, which holds
		/// game tokens issued by a LoginServer.
		/// </summary>
		public DbSet<WebSessionEntity> WebSessions => Set<WebSessionEntity>();

		/// <summary>
		/// The operator audit log. Append-only; see <see cref="AdminAuditEntity"/>.
		/// </summary>
		public DbSet<AdminAuditEntity> AdminAuditLog => Set<AdminAuditEntity>();

		/// <summary>Support tickets filed by players and worked by staff.</summary>
		public DbSet<SupportTicketEntity> SupportTickets => Set<SupportTicketEntity>();

		/// <summary>The messages on those tickets, replies and internal notes alike.</summary>
		public DbSet<SupportTicketMessageEntity> SupportTicketMessages => Set<SupportTicketMessageEntity>();

		/// <summary>Machines running an AppHealthMonitor daemon.</summary>
		public DbSet<DaemonHostEntity> DaemonHosts => Set<DaemonHostEntity>();

		/// <summary>Applications those daemons supervise, as last reported.</summary>
		public DbSet<DaemonAppEntity> DaemonApps => Set<DaemonAppEntity>();

		/// <summary>The daemon command queue. See <see cref="DaemonCommandEntity"/>.</summary>
		public DbSet<DaemonCommandEntity> DaemonCommands => Set<DaemonCommandEntity>();

		/// <summary>
		/// The supervision history: every change a daemon's heartbeat reported in something it
		/// supervises. Append-only; see <see cref="DaemonAppEventEntity"/>.
		/// </summary>
		/// <remarks>
		/// <see cref="DaemonApps"/> is overwritten on every beat and therefore says only what is
		/// true now. This is the only place a restart that has already been recovered from is
		/// recorded at all.
		/// </remarks>
		public DbSet<DaemonAppEventEntity> DaemonAppEvents => Set<DaemonAppEventEntity>();

		/// <summary>
		/// What each server process sent and received, per minute, as its own transport measured
		/// it. Written by the servers; see <see cref="ServerBandwidthMinuteEntity"/>.
		/// </summary>
		public DbSet<ServerBandwidthMinuteEntity> ServerBandwidthMinutes => Set<ServerBandwidthMinuteEntity>();

		/// <summary>
		/// The minutes rolled up per server and hour by the Control Panel, kept 13 months. See
		/// <see cref="ServerBandwidthHourEntity"/>.
		/// </summary>
		public DbSet<ServerBandwidthHourEntity> ServerBandwidthHours => Set<ServerBandwidthHourEntity>();

		/// <summary>Two-factor recovery codes.</summary>
		public DbSet<TwoFactorRecoveryCodeEntity> TwoFactorRecoveryCodes => Set<TwoFactorRecoveryCodeEntity>();

		/// <summary>
		/// Outstanding password reset tokens. Stores hashes only, and resetting a password never
		/// touches the two-factor columns — see <see cref="PasswordResetTokenEntity"/>.
		/// </summary>
		public DbSet<PasswordResetTokenEntity> PasswordResetTokens => Set<PasswordResetTokenEntity>();

		/// <summary>
		/// Delayed two-factor reset requests, for accounts that lost both their authenticator and
		/// their recovery codes. Completing one never satisfies two-factor by itself — see
		/// <see cref="TwoFactorResetRequestEntity"/>.
		/// </summary>
		public DbSet<TwoFactorResetRequestEntity> TwoFactorResetRequests => Set<TwoFactorResetRequestEntity>();

		/// <summary>
		/// Beta codes, minted in batches per test program. Revoked, never deleted — see
		/// <see cref="BetaCodeEntity"/>.
		/// </summary>
		public DbSet<BetaCodeEntity> BetaCodes => Set<BetaCodeEntity>();

		/// <summary>
		/// Which account redeemed which beta code. Permanent, and deliberately without foreign
		/// keys — see <see cref="AccountBetaCodeEntity"/>.
		/// </summary>
		public DbSet<AccountBetaCodeEntity> AccountBetaCodes => Set<AccountBetaCodeEntity>();

		/// <summary>Email queue.</summary>
		public DbSet<EmailQueueEntity> EmailQueue => Set<EmailQueueEntity>();

		/// <summary>
		/// Outbound SMS queue, shaped like <see cref="EmailQueue"/>. No provider is wired yet; the
		/// drain only logs.
		/// </summary>
		public DbSet<SmsQueueEntity> SmsQueue => Set<SmsQueueEntity>();
		/// <summary>Connection token verification keys (per-region HMAC keys).</summary>
		public DbSet<ConnectionTokenKeyEntity> ConnectionTokenKeys => Set<ConnectionTokenKeyEntity>();
		/// <summary>Deployment-global secrets (loaded at startup instead of env files).</summary>
		public DbSet<DeploymentSecretEntity> DeploymentSecrets => Set<DeploymentSecretEntity>();
		/// <summary>Player characters.</summary>
		public DbSet<CharacterEntity> Characters => Set<CharacterEntity>();
		/// <summary>Character abilities.</summary>
		public DbSet<CharacterAbilityEntity> CharacterAbilities => Set<CharacterAbilityEntity>();
		/// <summary>Character known abilities.</summary>
		public DbSet<CharacterKnownAbilityEntity> CharacterKnownAbilities => Set<CharacterKnownAbilityEntity>();
		/// <summary>Character attributes.</summary>
		public DbSet<CharacterAttributeEntity> CharacterAttributes => Set<CharacterAttributeEntity>();
		/// <summary>Character achievements.</summary>
		public DbSet<CharacterAchievementEntity> CharacterAchievements => Set<CharacterAchievementEntity>();
		/// <summary>Per-character dialogue choice bitmasks.</summary>
		public DbSet<CharacterDialogueChoiceEntity> CharacterDialogueChoices => Set<CharacterDialogueChoiceEntity>();
		/// <summary>Per-character discovered-waypoint bitmask pages.</summary>
		public DbSet<CharacterWaypointEntity> CharacterWaypoints => Set<CharacterWaypointEntity>();
		/// <summary>Per-character activated-portal bitmask pages.</summary>
		public DbSet<CharacterPortalEntity> CharacterPortals => Set<CharacterPortalEntity>();
		/// <summary>Per-character marked location (the Mark spell): one row per character.</summary>
		public DbSet<CharacterMarkEntity> CharacterMarks => Set<CharacterMarkEntity>();
		/// <summary>
		/// How far each character is in its race's tutorial.
		/// </summary>
		public DbSet<CharacterTutorialEntity> CharacterTutorials => Set<CharacterTutorialEntity>();
		/// <summary>Per-character hired mercenary (the Mercenaries module): one row per character.</summary>
		public DbSet<CharacterMercenaryEntity> CharacterMercenaries => Set<CharacterMercenaryEntity>();
		/// <summary>Account-wide fog of war: one encoded explored map per account per scene.</summary>
		public DbSet<AccountMapFogEntity> AccountMapFog => Set<AccountMapFogEntity>();
		/// <summary>
		/// Every item a character owns, in whichever container holds it.
		/// </summary>
		/// <remarks>
		/// One table rather than the three it replaces. Three tables meant three identity
		/// sequences, so a row id could not identify an item — see <see cref="CharacterItemEntity"/>.
		/// </remarks>
		public DbSet<CharacterItemEntity> CharacterItems => Set<CharacterItemEntity>();
		/// <summary>Character hotkeys.</summary>
		public DbSet<CharacterHotkeyEntity> CharacterHotkeys => Set<CharacterHotkeyEntity>();
		/// <summary>Character mail.</summary>
		public DbSet<CharacterMailEntity> CharacterMail => Set<CharacterMailEntity>();
		/// <summary>Character item cooldowns.</summary>
		public DbSet<CharacterItemCooldownEntity> CharacterItemCooldowns => Set<CharacterItemCooldownEntity>();
		/// <summary>Character skills.</summary>
		public DbSet<CharacterSkillEntity> CharacterSkills => Set<CharacterSkillEntity>();
		/// <summary>Character buffs.</summary>
		public DbSet<CharacterBuffEntity> CharacterBuffs => Set<CharacterBuffEntity>();
		/// <summary>Character pets.</summary>
		public DbSet<CharacterPetEntity> CharacterPets => Set<CharacterPetEntity>();
		/// <summary>Character pet attributes.</summary>
		public DbSet<CharacterPetAttributeEntity> CharacterPetAttributes => Set<CharacterPetAttributeEntity>();
		/// <summary>Character pet buffs.</summary>
		public DbSet<CharacterPetBuffEntity> CharacterPetBuffs => Set<CharacterPetBuffEntity>();
		/// <summary>Character faction standings.</summary>
		public DbSet<CharacterFactionEntity> CharacterFactions => Set<CharacterFactionEntity>();
		/// <summary>Character quests.</summary>
		public DbSet<CharacterQuestEntity> CharacterQuests => Set<CharacterQuestEntity>();
		/// <summary>Character friends.</summary>
		public DbSet<CharacterFriendEntity> CharacterFriends => Set<CharacterFriendEntity>();
		/// <summary>Character archetypes.</summary>
		public DbSet<CharacterArchetypeEntity> CharacterArchetypes => Set<CharacterArchetypeEntity>();
		/// <summary>Character guild memberships.</summary>
		public DbSet<CharacterGuildEntity> CharacterGuilds => Set<CharacterGuildEntity>();
		/// <summary>Completed currency movements, append-only.</summary>
		public DbSet<CurrencyLedgerEntity> CurrencyLedger => Set<CurrencyLedgerEntity>();
		/// <summary>Guilds.</summary>
		public DbSet<GuildEntity> Guilds => Set<GuildEntity>();
		/// <summary>Guild update records.</summary>
		public DbSet<GuildUpdateEntity> GuildUpdates => Set<GuildUpdateEntity>();
		/// <summary>Guild activity log rows.</summary>
		public DbSet<GuildLogEntity> GuildLogs => Set<GuildLogEntity>();
		/// <summary>Per-guild editable rank rows.</summary>
		public DbSet<GuildRankEntity> GuildRanks => Set<GuildRankEntity>();
		/// <summary>Pending guild recruitment applications.</summary>
		public DbSet<GuildApplicationEntity> GuildApplications => Set<GuildApplicationEntity>();
		/// <summary>Ownership of authored plots of land.</summary>
		public DbSet<PlotEntity> Plots => Set<PlotEntity>();
		/// <summary>Plot update records.</summary>
		public DbSet<PlotUpdateEntity> PlotUpdates => Set<PlotUpdateEntity>();
		/// <summary>Structures built on plots.</summary>
		public DbSet<PlotStructureEntity> PlotStructures => Set<PlotStructureEntity>();
		/// <summary>Who an owner has let into their plot.</summary>
		public DbSet<PlotAccessEntity> PlotAccess => Set<PlotAccessEntity>();
		/// <summary>What was standing on a plot when its owner lost it.</summary>
		public DbSet<PlotVaultEntity> PlotVault => Set<PlotVaultEntity>();
		/// <summary>The auction house's listings (the Auction House module).</summary>
		public DbSet<AuctionListingEntity> AuctionListings => Set<AuctionListingEntity>();
		/// <summary>Character party memberships.</summary>
		public DbSet<CharacterPartyEntity> CharacterParties => Set<CharacterPartyEntity>();
		/// <summary>Parties.</summary>
		public DbSet<PartyEntity> Parties => Set<PartyEntity>();
		/// <summary>Party update records.</summary>
		public DbSet<PartyUpdateEntity> PartyUpdates => Set<PartyUpdateEntity>();
		/// <summary>Characters waiting in, or matched by, the dungeon group finder.</summary>
		public DbSet<GroupFinderQueueEntity> GroupFinderQueue => Set<GroupFinderQueueEntity>();
		/// <summary>Arena matches, live and historical.</summary>
		public DbSet<ArenaMatchEntity> ArenaMatches => Set<ArenaMatchEntity>();
		/// <summary>Seats in arena matches.</summary>
		public DbSet<ArenaMatchMemberEntity> ArenaMatchMembers => Set<ArenaMatchMemberEntity>();
		/// <summary>Ranked arena seasons.</summary>
		public DbSet<ArenaSeasonEntity> ArenaSeasons => Set<ArenaSeasonEntity>();
		/// <summary>Per-season ranked arena ratings.</summary>
		public DbSet<ArenaRatingEntity> ArenaRatings => Set<ArenaRatingEntity>();
		/// <summary>Arena queue locks.</summary>
		public DbSet<ArenaPenaltyEntity> ArenaPenalties => Set<ArenaPenaltyEntity>();
		/// <summary>Every character's duel rating and record (the Duels module).</summary>
		public DbSet<DuelRecordEntity> DuelRecords => Set<DuelRecordEntity>();
		/// <summary>Finished duels (the Duels module).</summary>
		public DbSet<DuelResultEntity> DuelResults => Set<DuelResultEntity>();
		/// <summary>Chat messages.</summary>
		public DbSet<ChatEntity> Chat => Set<ChatEntity>();

		/// <summary>
		/// Keyless entity set for mapping scalar <c>integer</c> results from raw SQL queries via <c>FromSqlRaw</c>.
		/// </summary>
		public DbSet<SqlIntValue> SqlIntValues => Set<SqlIntValue>();

		/// <summary>
		/// Keyless entity set for mapping scalar <c>bigint</c> results from raw SQL queries via <c>FromSqlRaw</c>.
		/// </summary>
		public DbSet<SqlLongValue> SqlLongValues => Set<SqlLongValue>();

		public override void Dispose()
		{
			if (Interlocked.Exchange(ref disposed, 1) == 0)
			{
				Disposed?.Invoke(this, EventArgs.Empty);
				base.Dispose();
			}
		}

		public override async ValueTask DisposeAsync()
		{
			if (Interlocked.Exchange(ref disposed, 1) == 0)
			{
				Disposed?.Invoke(this, EventArgs.Empty);
				await base.DisposeAsync().ConfigureAwait(false);
			}
		}

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			base.OnModelCreating(modelBuilder);

			// Set default schema for all entities
			modelBuilder.HasDefaultSchema(Schema);

			// Apply all configurations in the assembly
			modelBuilder.ApplyConfigurationsFromAssembly(typeof(NpgsqlDbContext).Assembly);


			ApplyLogicalVersionConventions(modelBuilder);
			ApplyTimeCreatedConventions(modelBuilder);
		}

		private static void ApplyLogicalVersionConventions(ModelBuilder modelBuilder)
		{
			foreach (var entityType in modelBuilder.Model.GetEntityTypes())
			{
				var clrType = entityType.ClrType;
				if (clrType == null)
					continue;
				if (!typeof(IVersionedEntity).IsAssignableFrom(clrType))
					continue;

				// Skip keyless/owned types.
				if (entityType.FindOwnership() != null)
					continue;
				if (entityType.FindPrimaryKey() == null)
					continue;

				var versionProperty = entityType.FindProperty(nameof(IVersionedEntity.Version));
				if (versionProperty == null)
				{
					continue;
				}

				var hasExplicitDefault = versionProperty.GetDefaultValue() != null
					|| !string.IsNullOrWhiteSpace(versionProperty.GetDefaultValueSql());

				var versionBuilder = modelBuilder.Entity(clrType)
					.Property<long>(nameof(IVersionedEntity.Version))
					.IsRequired()
					.ValueGeneratedNever()
					.IsConcurrencyToken();

				if (!hasExplicitDefault)
				{
					versionBuilder.HasDefaultValue(1L);
				}
			}
		}

		private static void ApplyTimeCreatedConventions(ModelBuilder modelBuilder)
		{
			foreach (var entityType in modelBuilder.Model.GetEntityTypes())
			{
				var clrType = entityType.ClrType;
				if (clrType == null)
					continue;

				var timeCreatedProperty = entityType.FindProperty("TimeCreated");
				if (timeCreatedProperty?.ClrType != typeof(DateTime))
					continue;

				// Skip properties that already have an explicit default value
				// configured (e.g., QuestEntity sets DateTime.UnixEpoch).
				// Conventions must not silently override explicit configuration.
				if (timeCreatedProperty.GetDefaultValue() != null ||
				    !string.IsNullOrWhiteSpace(timeCreatedProperty.GetDefaultValueSql()))
					continue;

				modelBuilder.Entity(clrType)
					.Property<DateTime>("TimeCreated")
					.IsRequired()
					.ValueGeneratedOnAdd()
					.HasDefaultValueSql("timezone('UTC', CURRENT_TIMESTAMP)");
			}
		}
	}
}