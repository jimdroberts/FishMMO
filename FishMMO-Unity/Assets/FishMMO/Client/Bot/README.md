# Bot

**Short description:** `FishMMO.Bot`, the headless load-test bot client: a player's client with no screens, signed in
and played by code, so a scene server can be loaded with real connections (login, SRP, hand-offs, inputs, reconciles,
QUIC/TLS) instead of server-side simulated players.

The assembly compiles only in the editor and in a BotClient build (`FISHMMO_BOT_CLIENT`, define constraint
`UNITY_EDITOR || FISHMMO_BOT_CLIENT`, never with `UNITY_SERVER`). A player's client does not contain it.

## How it runs

| Piece | What it does |
|---|---|
| `BotBootstrap` | Before the first scene: reads the command line (`-bot ...`, `BotArgs`), sets `BotMode`, host overrides (`ClientHostOverrides`), frame rate, mutes audio, creates the driver. Without `-bot` it does nothing. |
| `BotMode` (Shared) | Read by the boot: `MainBootstrapSystem` loads `ClientPostboot` directly (no pre-boot UI, no launcher), `ClientPostbootSystem` loads no login GUI or backdrop, `Client` adds no `PlayerInputController`. |
| `BotDriver` | Signs in with the login screens' broadcasts (server list and token from the API host, SRP, character list, create once, select, world server), then lets the client route it to its scene server. In the world it assigns `KCCPlayer.OnHandleCharacterInput`, the player input controller's hook, and feeds it from the brain. Fills an empty hotbar from the known abilities (the hotbar broadcast) and casts from it; chats; asks to respawn; signs in again with back-off when the client returns to login. |
| `BotBrain` | Pure and allocation-free: wander around home (leash 60 m), walk / sprint / strafe / stand, jump, stop and face the nearest NPC to cast every 6-15 s, a chat line every 90-300 s, respawn requests when dead. Same seed and senses, same intents. |
| `BotSceneProcessor`, `BotGround` | `-botWorld empty` (default): every world scene loads as `BotEmptyWorld` (an empty Addressable scene in Scene_Client) with a flat ground that follows the character. Tens of MB a bot instead of a world's worth; the server cannot tell. `-botWorld full` keeps the real (stripped) scenes. |
| `BotCharacterPlan` | Race and starting location for the first sign-in's character: named (`-botRace`, `-botSpawner`) or seeded over sorted options. |

Accounts are `loadbot_NNNNN` (`BotAccounts`, Shared): made only by the dev-only seeder (`FishMMO-Database/FishMMO-BotSeeder`),
refused by account creation, and refused at sign-in unless the login server has `AllowBotAccounts=true`. The bot
itself refuses any other account name.

Build, seed, launch and measure: the fleet script's README (`tools/bots/README.md` beside the deploy scripts).

## Tests

`Tests/`: `BotOptionsTests` (command line), `BotBrainTests` (determinism and behaviour), `BotCharacterPlanTests`.
`Tests/UnitTests/BotAccountsTests.cs` covers the account names, the sign-in rule and the `AllowBotAccounts` switch.

## License

This project is subject to the FishMMO project license.
