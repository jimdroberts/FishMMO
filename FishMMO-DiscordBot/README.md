# FishMMO Discord Bot

A standalone .NET 8 application that bridges a live FishMMO server with a Discord
guild. The bot relays in-game chat to Discord channels and back, delivers the
**Discord account-verification code** to players who chose Discord at
registration, lets players **link** their Discord account to their FishMMO
account, exposes administrative commands (mute, ban, kick, character lookup),
and dynamically provisions per-world / per-scene channels.

It runs as a long-lived service alongside the rest of the FishMMO server stack.

---

## Table of Contents

- [Description](#description)
- [Supported Platforms](#supported-platforms)
- [Architecture](#architecture)
- [Key Components](#key-components)
  - [Modules (Discord-side commands)](#modules-discord-side-commands)
  - [Services (long-running workers)](#services-long-running-workers)
  - [Data](#data)
- [Account Verification by Discord](#account-verification-by-discord)
- [Account Links](#account-links)
- [Server Status Board](#server-status-board)
- [Chat Bridge](#chat-bridge)
- [Command Limits](#command-limits)
- [Configuration](#configuration)
  - [`appsettings.json` shape](#appsettingsjson-shape)
- [Build & Run](#build--run)
- [Deployment Notes](#deployment-notes)
- [Flow Diagram](#flow-diagram)

---

## Description

The bot is built on the **Discord.Net** client library and the standard
`Microsoft.Extensions.Hosting` generic host. It composes a fixed set of
modules (command handlers) and services (background workers) through DI, reads
its configuration from `appsettings.json`, and talks to the FishMMO PostgreSQL
database directly through the shared `FishMMO-DB` project.

Bridging is two-way:

- **Game → Discord:** `ChatPollingService` periodically reads new rows from the
  game's chat table and forwards the relayable ones to the matching Discord
  channel. It reads through `ChatService.FetchRelayAsync` with a `ChatReadWindow`
  (both in `FishMMO-DB`), the same window the scene servers' chat pump keeps:
  each read starts a commit window behind what it has settled and skips by ID
  what it has already handled, so a row that commits out of ID order is not
  skipped and no row is relayed twice. Each poll reads at most 5 pages of 200
  rows, so a relay that has fallen behind catches up over several polls, and the
  first read starts at the database's "now", so a restarted bot does not replay
  history. A read that fails settles nothing and is read again on the next poll;
  once a batch's reads have succeeded, each row is recorded as handled before it
  is checked for a link code or sent, so a row whose send fails costs that one
  row and is never relayed twice.
- **Discord → Game:** Discord messages in a managed channel are intercepted by
  `CommandHandlingService` and written into the chat table by
  `GameChatBridgeService`, subject to `RateLimiterService` and `BridgeBanService`.
  The write goes through `ChatService.PersistBridgedAsync`, the same `INSERT` the
  scene servers use, so the row is stamped by the database clock the scene
  servers' chat pumps page by, not by the bot host's clock, which could stamp a
  row behind a window the pumps had already passed.

Account verification: the game and the Control Panel issue a code, the player
asks the bot for it in a DM (`/verify <account name>`), and types it back into
the game or the panel. The bot never messages anyone who didn't ask.

---

## Supported Platforms

| Target | Status |
|---|---|
| .NET 8.0 (Linux, Windows, macOS) | Yes |
| Docker / Linux service | Recommended for production |

| Requirement | Version |
|---|---|
| .NET SDK | 8.0+ |
| Discord application + bot token | Required |
| FishMMO PostgreSQL database | Required (chat, accounts, links) |

---

## Architecture

```
FishMMO-DiscordBot/
├── Program.cs                 # Generic host + DI composition + bot startup
├── ChatChannel.cs             # Enum / mapping of FishMMO chat channels
├── Data/                      # Plain DTOs / persisted bot state
├── Modules/                   # Discord text command handlers
│   ├── AdminModule.cs
│   ├── CharacterModule.cs
│   ├── CommandListModule.cs
│   ├── DatabaseModule.cs
│   ├── GeneralModule.cs
│   ├── LinkModule.cs
│   ├── ModerationModule.cs
│   └── VerifyModule.cs
└── Services/                  # Long-running hosted services
    ├── AccountLinkingService.cs
    ├── BotConfigurationService.cs
    ├── BridgeBanService.cs
    ├── ChatPollingService.cs
    ├── ChatRelayPolicy.cs
    ├── CommandHandlingService.cs
    ├── DiscordVerificationRules.cs
    ├── DynamicChannelManagerService.cs
    ├── GameChatBridgeService.cs
    ├── RateLimiterService.cs
    ├── ServerStatusService.cs
    └── VerificationRequestService.cs
```

The generic host wires `IHostedService` implementations for each background
worker; the bot's lifetime is the host's lifetime. Configuration comes from
`FishMMO-Setup/<Environment>/appsettings.DiscordBot.json`, which the build copies
into the output directory as `appsettings.json` / `appsettings.Production.json`.

---

## Key Components

### Modules (Discord-side commands)

| Module | Responsibility |
|---|---|
| `AdminModule` | Owner / admin-only commands (command permissions, diagnostics). |
| `CharacterModule` | `char inspect` / `char whois` — character lookup, and the game account, Discord username and linked-since date of a linked Discord user. |
| `CommandListModule` | `help` — self-documenting command list. |
| `DatabaseModule` | Read-only DB queries gated behind admin permissions. `getaccount` shows the account's Discord username, whether a Discord user is linked, whether Discord is verified, and whether the verification DM went out. |
| `GeneralModule` | Ping, status, help, zone mutes. `echo` is administrators only. |
| `LinkModule` | `/link` issues a short-lived code the player types into game chat; `/unlink` removes the link. Both read and write the link in the database. |
| `ModerationModule` | `mod kick` / `mod ban` / `mod unban` on game accounts, and ban / unban for the chat bridge (uses `BridgeBanService`). The game-account commands need the Discord user linked to a Game Master or Admin game account, apply the Control Panel's guards (not yourself, not a peer or superior), call the same account services the panel does, and write each attempt to the admin audit log with source `discord`. |

### Services (long-running workers)

| Service | Responsibility |
|---|---|
| `BotConfigurationService` | Loads and saves `botconfig.json` (dynamic channels) and `botdata.json` (bridge bans, muted zones, command permissions, and legacy links awaiting import). |
| `AccountLinkingService` | Holds pending `/link` codes in memory, writes confirmed links to the database, caches link lookups for 60 s, and imports old `botdata.json` links on start. |
| `VerificationRequestService` | Answers `/verify` in a DM with the account's Discord verification code, when that account named the asker. See [Account Verification by Discord](#account-verification-by-discord). |
| `ChatPollingService` | Reads new chat rows at a configured interval through `ChatService.FetchRelayAsync` and a `ChatReadWindow`, spots `/link` codes typed in game chat, and relays allowed channels to Discord. |
| `ChatRelayPolicy` | The allowlist of in-game channels that may be republished to Discord. |
| `GameChatBridgeService` | Writes Discord messages from managed channels into the game's chat table through `ChatService.PersistBridgedAsync`, after rate-limit and bridge-ban checks. |
| `DynamicChannelManagerService` | Creates / archives Discord channels for game worlds and scenes. |
| `CommandHandlingService` | Dispatches inbound Discord messages to `Modules/` and handles command results. |
| `BridgeBanService` | Tracks characters and accounts banned from the bridge; consulted before forwarding. A Discord author is checked by their linked account. |
| `RateLimiterService` | Per-user sliding-window rate limiter for the bridge. |
| `ServerStatusService` | Keeps one message per login and world server in `#server-status`, edited in place. See [Server Status Board](#server-status-board). |

### Data

`Data/` holds the bot's own persisted state (`BotPersistentData`, bridge bans,
command permissions, dynamic channel state) and in-memory DTOs such as
`PendingLinkVerification`. `LinkedAccount` survives only so old `botdata.json`
files still load; see [Account Links](#account-links).

---

## Account Verification by Discord

A player can verify their game account by email, SMS or **Discord**, and any one
correct code verifies it. For Discord, they give their Discord username at
registration, in either form Discord uses: `fishfan`, or `FishFan#1234` for a
name that still has its discriminator. The database stores it lowercase.

### The player asks; the bot never messages anyone unasked

The game or the Control Panel issues the code. To get it, the player sends the bot
a **direct message**:

```
/verify <account name>
```

The bot replies in that DM with the code, but only if that account is waiting for
Discord verification and was registered with the asker's own Discord username.
The player then types the code into the game or panel, as for email and SMS.

> **Why it works this way.** An older version DMed the code, unasked, to whichever
> member had the username typed at sign-up. Anyone signing up could type a
> stranger's username, so strangers got verification DMs (one for every account an
> abuser made) and could be talked into reading the code back. Now a Discord user
> only ever receives the code of an account that named them, and only by asking.

- **Same answer for unknown accounts.** An account that doesn't exist gets the same
  answer as one registered under someone else's Discord name, so `/verify` can't be
  used to find out which account names exist.
- **DMs only.** In a server channel, the bot deletes the command (when it may manage
  messages there) and tells the player to DM it: an account name is half a login.
- **Limits.** Each Discord user may ask 5 times an hour. Every code sent is at least
  `MinDmIntervalMs` after the last one.
- **One code per account.** A delivery is *claimed* in the database before the send
  and *marked delivered* after, so a code goes out once per account, even with two
  bot instances.
- **Linked elsewhere.** A Discord user already linked to a different game account is
  refused.

What happens when a send fails:

| Outcome | What the bot does |
|---|---|
| Delivered | Marks it delivered. A later `/verify` for that account says the code is further up the DM. |
| Discord **definitely refused** it (a 4xx) | Releases it with the reason and counts an attempt. After `MaxSendAttempts` (5) it stops. The player may ask again. |
| Discord **rate-limited** it (429) | Releases it uncounted. The player may ask again. |
| **Unknown**: a timeout, a 5xx, a dropped connection | **Leaves it claimed**, logs an error for staff, and tells the player to contact staff. |

> **Why an unclear failure stays claimed.** A timed-out request may already have
> delivered the message, so sending again could hand out a second copy. Staff check
> with the player and resolve the row by hand. For the same reason, the send turns off
> Discord.Net's automatic retry of timeouts and 502s; only rate limits are retried.

A DM to the bot needs the player to share a server with it, so
`Discord:DefaultGuildId` should be the server the game's invite link points to.

---

## Account Links

A game account's linked Discord user is a **database column**, unique across
accounts: one Discord account links one game account. A verified Discord code and
a `/link` are the same link.

- `/link <character>` DMs the player a short-lived code. When that code appears in
  game chat from the named character, the bot links the character's account.
  Only the pending code lives in memory; the link is written to the database. If
  the Discord user is already linked to a different account, nothing changes and
  the player is told why.
- `/unlink` removes the link. The account stays verified — an unlink is not a
  reason to lock a player out — but the Discord channel's own proof goes.
- `char whois` shows the linked game account, Discord username and linked-since
  date. A link names an account, not a character.
- The bridge-ban check on a Discord author uses their linked **account**.

Lookups are cached for 60 seconds, because the bridge checks the link on every
message. Links this bot makes or removes take effect at once. A link made in the
game or Control Panel is seen within the minute.

> **Migrating from `botdata.json`.** Older bots kept links in `botdata.json`. On
> start the bot imports every remaining entry into the database. It removes the
> entries that imported, and the ones the database refused for good (that Discord
> user is linked to another account, the account no longer exists, or the account
> already has a different Discord user), logging each refusal. Entries that failed
> transiently stay in the file and are retried on the next start.

---

## Server Status Board

The bot keeps one message per **login server** and per **world server** in a
read-only `#server-status` channel and edits it in place. It never posts a new
message for a status change. Scene servers are not shown.

- **Where.** The bot uses the channel saved in `botdata.json`, then a text channel
  named `ServerStatus.ChannelName`. If neither exists, it makes one where
  everyone can read and nobody but the bot can post, react or open threads. To
  make the channel, the bot needs **Manage Channels** and **Manage Roles**.
- **What it shows.** Each message shows one of these states:
  - 🟢 Online
  - 🔴 Offline
  - 🟠 Shutting down, with a countdown
  - 🛠️ Maintenance, with the reason

  It also shows a since-time, and 🔒 when a world takes no new logins. A world's
  message also shows the players online. The times are Discord's relative
  timestamps, which count up in the client without any edit.
- **Where the status comes from.** It comes from the database the servers already
  pulse into, measured on the database's clock:
  - A server is **offline** when its pulse is older than `OfflineAfterSeconds`.
  - A stopped login server's row is deleted, so a login server the board knows but
    the database no longer lists is shown offline.
  - **Maintenance** is an active maintenance operation (draining or shutting down)
    that names the world.
- **It cannot flood the channel.**
  - It edits a message only when what it shows changes.
  - A players-count change alone waits `CountEditMinutes`, and status edits to one
    message are at least 15 s apart.
  - Every request is at least 1.25 s apart.
  - A new message is posted only when a server has none: when the server first
    appears, or after its message was deleted. That happens at most once every
    10 minutes per server.
  - If `botdata.json` is lost, the bot finds its own messages again by their footer
    instead of posting a second set.
  - A 403 pauses the board for 15 minutes. Repeated 403s and 404s count toward
    Discord's invalid-request limit, which bans the bot's address.
- **When the database cannot be read**, the board is left as it is rather than
  showing every server offline.
- **When the bot itself is down**, the board keeps showing the last state.
- A server offline for `RemoveAfterOfflineDays` (for example, after a rename) is
  removed from the board. Past `MaxServers`, extra servers are left off, and a
  warning is logged.

---

## Chat Bridge

Game chat in the allowed channels is copied into one Discord channel per world
and scene. Messages typed in those Discord channels are written into game chat.

**Admin switches.** The two directions switch on and off separately. The switches
are saved in `botdata.json` and survive restarts.

| Command | Effect |
|---|---|
| `/admin relay` | Shows both switches. |
| `/admin relay game-to-discord on\|off` | Game chat is (or stops being) posted to Discord. Link codes typed in game still work when it is off. |
| `/admin relay discord-to-game on\|off` | Discord messages are (or stop being) written into game chat. |
| `/admin relay all on\|off` | Both at once. |

**Game to Discord.**
- Each poll's lines for a channel are joined into as few messages as fit (up to
  1,900 characters each). One message carries many chat lines.
- Sends are paced: at least 1.25 s apart in one channel, and 0.3 s apart across
  channels.
- Nothing is dropped for volume. Under a real flood, the Discord copy falls behind
  the game.
- Names and text are markdown-escaped, so a player cannot post masked links,
  headings or spoilers through the bot.
- Mentions are escaped and suppressed, and link previews are off.
- A channel the bot may not post in is skipped for 10 minutes. A deleted channel
  is made again.
- On a restart, every saved channel starts a fresh inactivity period.

**Discord to game.**
- Only Discord users linked to a game account (`/link`) can talk into the game.
  An unlinked user gets a 🔗 reaction at most once every 10 minutes.
- Bridge bans apply to the linked account, so unlinking does not shed a ban.
- Messages are rate-limited per user (`RateLimiting`). An over-limit message gets
  a ⏳ reaction, at most once a minute per user.

---

## Command Limits

- Commands are read from a bounded queue of 256 messages and run one at a time,
  so a slow command never blocks the gateway. If the queue fills, messages are
  dropped, and a warning is logged.
- Each user may run 4 commands per 20 s, and the bot as a whole runs at most 30
  per 30 s. Past either limit, the message gets a ⏳ reaction, at most once a
  minute per user.
- Unknown commands get no reply.
- No reply pings anyone: every module replies through `BotModuleBase`, which
  defaults to no allowed mentions.
- Admin commands cannot be disabled or given a role requirement, so admins
  cannot lock themselves out.
- In DMs, the guild's command settings come from `Discord.DefaultGuildId`.

---

## Configuration

Configuration lives in `FishMMO-Setup/Development/appsettings.DiscordBot.json`
and `FishMMO-Setup/Production/appsettings.DiscordBot.json`. The build copies them
to the output directory as `appsettings.json` and `appsettings.Production.json`,
and `appsettings.json` files in the working directory override them.

### `appsettings.json` shape

```json
{
  "Discord": {
    "DefaultGuildId": 0
  },
  "Npgsql": {
    "Host": "127.0.0.1",
    "Port": "5432",
    "Database": "fishmmo",
    "Schema": "public"
  },
  "ChatPollingIntervalSeconds": 5,
  "ChatRelay": {
    "GameToDiscordChannels": [ "World", "Trade", "Region" ]
  },
  "BridgeMessageMaxLength": 128,
  "DiscordVerification": {
    "MinDmIntervalMs": 1500
  },
  "ServerStatus": {
    "Enabled": true,
    "ChannelName": "server-status",
    "PollSeconds": 30,
    "OfflineAfterSeconds": 60,
    "CountEditMinutes": 5,
    "MaxServers": 10,
    "RemoveAfterOfflineDays": 7
  },
  "RateLimiting": {
    "MaxMessagesPerWindow": 5,
    "WindowSeconds": 10
  }
}
```

| Section | Notes |
|---|---|
| `FISHMMO_DISCORD_TOKEN` (environment) | **Secret.** Not a config key: the bot reads its token only from this environment variable, and refuses to connect without it. |
| `Discord.DefaultGuildId` | The Discord server the bot operates in. **Must be the server the game's invite link points players to** — verification DMs can only reach its members. `0` disables channel creation and verification delivery. |
| `Npgsql` | Database host, port, name and pool settings, read by FishMMO-DB's `NpgsqlDbConfiguration` through the shared `NpgsqlDbContextFactory`, as every other FishMMO process reads them. **No credentials here:** they come from `FISHMMO_DB_USERNAME` / `FISHMMO_DB_PASSWORD` or the platform secrets file (see the FishMMO-DB README). `FISHMMO_DB_HOST` / `FISHMMO_DB_PORT` / `FISHMMO_DB_NAME` override the host, port and name. |
| `ChatPollingIntervalSeconds` | How often `ChatPollingService` reads new chat rows. |
| `ChatRelay.GameToDiscordChannels` | **Allowlist** of in-game channels the bot may republish to Discord. Omit for the default (`World`, `Trade`, `Region`). See the warning below. |
| `BridgeMessageMaxLength` | Caps a Discord message bridged into the game. Keep at or below the game's `ChatBroadcast.MaxTextLength` (**128**) — clients discard anything longer, so a larger value makes long messages vanish rather than arrive truncated. |
| `DiscordVerification.MinDmIntervalMs` | Global minimum gap between any two verification codes sent in reply to `/verify` (default 1500, clamped 250–60000). |
| `ServerStatus` | The [Server Status Board](#server-status-board). `PollSeconds` min 15, `OfflineAfterSeconds` min 30, `MaxServers` 1–25. |
| `RateLimiting` | Sliding-window settings for `RateLimiterService`. |

> **The relay is an allowlist, and private channels are not configurable.**
> The bot used to select every chat row *except* Discord's own and forward it, which meant
> **`[Tell]` whispers were republished to a public Discord channel** — full message body, both
> character names. Relaying is now opt-in per channel. `Tell`, `Guild`, `Party`, `Discord` and
> `Command` are on a `NeverRelayable` set and are refused **even if you name them here**, with an
> error logged; making a private channel relayable is a deliberate code change, not a config edit.
> Inbound Discord messages are sanitised at the bridge and again server-side, and are no longer
> exempt from in-game tab filtering.

> **Production:** set `FISHMMO_DISCORD_TOKEN`, `FISHMMO_DB_USERNAME` and
> `FISHMMO_DB_PASSWORD` through the environment (or the database secrets file)
> rather than committing them to any `appsettings` file.

---

## Build & Run

```bash
# Restore + build
dotnet build FishMMO-DiscordBot.sln -c Release

# Run from source
dotnet run --project FishMMO-DiscordBot/FishMMO-DiscordBot.csproj
```

The process is intended to be supervised — restart on exit. The published
output is a self-contained app suitable for `systemd`, Windows Service, or
Docker.

---

## Deployment Notes

- The bot needs the `MESSAGE CONTENT` and `SERVER MEMBERS` (`GUILD_MEMBERS`)
  privileged intents enabled in the Discord developer portal. Without Server
  Members the gateway refuses the connection, and verification codes cannot be
  delivered at all.
- Required Discord scopes: `bot`, `applications.commands`.
- Required bot permissions:
  - read, send and manage messages in the bridged channels;
  - add reactions;
  - Manage Channels and Manage Roles, to make `#server-status`, the zone
    channels and zone mutes;
  - for moderation commands, timeout and ban members.
- The `GUILD_PRESENCES` intent is not needed.
- **Token.** The bot reads `FISHMMO_DISCORD_TOKEN` from the environment, or from
  a secrets file: the path in `FISHMMO_DISCORD_TOKEN_FILE`, else
  `/etc/fishmmo/discord-bot.env`. The file holds `FISHMMO_DISCORD_TOKEN=...` and,
  optionally, `Discord__DefaultGuildId=...`, and must be `chmod 600` (the bot
  refuses a file other users can read). Until a token is there, the bot waits and
  checks the file every 30 s, so a supervisor keeps one quiet process instead of
  restarting a failing one. Putting the token in the file is enough to start it.
- **Health monitor.** The AppHealthMonitor runs the bot as a process-only app
  (no port): it is restarted if it exits.
- A delivery left claimed after an unclear send is logged at error level with
  the account name. Watch for those; each one needs a person to check with the
  player.
- Run it on the same network as the database so polling stays prompt.

---

## Flow Diagram

```mermaid
flowchart LR
    subgraph Discord
        DUser[Discord users]
        DChan[Bridged channels]
        DDM[Direct messages]
    end
    subgraph Bot["FishMMO-DiscordBot"]
        Host[Generic Host]
        Poll[ChatPollingService]
        Bridge[GameChatBridgeService]
        Cmd[CommandHandlingService]
        Link[AccountLinkingService]
        Verify[VerificationRequestService]
        Status[ServerStatusService]
        Dyn[DynamicChannelManagerService]
        Rate[RateLimiterService]
        Ban[BridgeBanService]
    end
    subgraph Game["FishMMO"]
        DB[(PostgreSQL)]
        Issuers[Game / Control Panel]
        Players[In-game players]
    end

    Players --> DB
    DB -->|poll chat| Poll
    Poll --> DChan

    DUser --> DChan --> Cmd
    Cmd -->|allow?| Rate
    Cmd -->|allow?| Ban
    Cmd --> Bridge --> DB --> Players

    DUser -->|/link| Link -->|code| DDM
    Poll -->|code seen in game chat| Link
    Link -->|link / unlink| DB

    Issuers -->|issue code| DB
    DUser -->|DM: /verify account| Verify
    Verify -->|claim / delivered / released| DB
    Verify -->|code, in the asker's DM| DDM
    DDM -->|player types code| Issuers

    DB -->|server pulses| Status -->|edit one message per server| DChan

    Poll -->|new world / scene| Dyn --> DChan

    Host --- Poll
    Host --- Bridge
    Host --- Cmd
    Host --- Link
    Host --- Verify
    Host --- Dyn
    Host --- Rate
    Host --- Ban
```
